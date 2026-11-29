using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Botín de oro y chatarra soltado al morir enemigos normales, élites y jefes.
    /// Reutiliza CampaignPickup y CampaignData.Collect para evitar duplicados y persistencia paralela.
    /// </summary>
    public static class EnemyLoot
    {
        public const int NormalGoldMin = 6; // Oro mínimo por enemigo normal según balance de campaña
        public const int NormalGoldMax = 12; // Oro máximo por enemigo normal según balance de campaña
        public const float NormalScrapChance = 0.5f; // Probabilidad (50 %) de que un enemigo normal suelte chatarra
        public const int NormalScrapMin = 1; // Chatarra mínima cuando un enemigo normal la suelta
        public const int NormalScrapMax = 3; // Chatarra máxima cuando un enemigo normal la suelta
        public const int EliteGold = 15; // Oro fijo soltado por el Minero Élite
        public const int EliteScrap = 5; // Chatarra fija soltada por el Minero Élite
        public const int BossGold = 40; // Oro fijo soltado al vencer a un jefe
        public const int BossScrap = 15; // Chatarra fija soltada al vencer a un jefe

        private const int EliteGoldChunks = 3; // Cantidad de piezas visuales en las que se reparte el oro del élite
        private const int EliteScrapChunks = 2; // Cantidad de piezas visuales en las que se reparte la chatarra del élite
        private const int BossGoldChunks = 4; // Cantidad de piezas visuales de oro en el estallido de un jefe
        private const int BossScrapChunks = 3; // Cantidad de piezas visuales de chatarra en el estallido de un jefe
        private const string GoldItem = "gold"; // Clave de oro en CampaignData.Collect y CampaignArt.Icon
        private const string ScrapItem = "scrap"; // Clave de chatarra en CampaignData.Collect y CampaignArt.Icon
        private const string GoldIdPrefix = "LOOT_GOLD:"; // Prefijo único de oro de enemigos (no colisiona con SEC_*)
        private const string ScrapIdPrefix = "LOOT_SCRAP:"; // Prefijo único de chatarra de enemigos (no colisiona con SEC_*)
        private const int MaxBaseIdLength = 120; // Longitud máxima base para cumplir el tope de 160 caracteres de CampaignData.IsValid
        private const int HashSliceReserve = 9; // Espacio reservado para ":XXXXXXXX" al acortar identificadores largos
        private const uint FnvOffsetBasis = 2166136261u; // Semilla determinista FNV-1a para acortar IDs sin depender del proceso
        private const uint FnvPrime = 16777619u; // Primo multiplicador FNV-1a para acortar IDs largos

        private const float HalfChance = 0.5f; // Probabilidad equitativa para elegir dirección inicial del salto
        private const float SpawnLiftY = 0.25f; // Elevación inicial al aparecer para no quedar incrustado en el suelo
        private const float NormalSpreadMinX = 1.1f; // Velocidad horizontal mínima de salto en enemigos normales
        private const float NormalSpreadMaxX = 2.4f; // Velocidad horizontal máxima de salto en enemigos normales
        private const float MajorSpreadX = 3.2f; // Amplitud horizontal del abanico de piezas en élites y jefes
        private const float HopMinVy = 4.6f; // Impulso vertical mínimo de salto del botín al aparecer
        private const float HopMaxVy = 6.8f; // Impulso vertical máximo de salto del botín al aparecer
        private const float MajorHopBonusVy = 0.7f; // Impulso extra en élites y jefes para destacar la lluvia de botín
        private const float NormalPickupRadius = 0.48f; // Radio de recogida al tocar botín normal
        private const float MajorPickupRadius = 0.56f; // Radio ligeramente mayor en piezas de élite/jefe
        private const float NormalIconSize = 0.52f; // Tamaño en mundo del icono de oro/chatarra normal
        private const float MajorIconSize = 0.64f; // Tamaño en mundo del icono en piezas de élite y jefe
        private const int LootSortingOrder = 24; // Orden de dibujo consistente con CampaignPickup en builders
        private const float SizeEpsilon = 0.0001f; // Umbral mínimo para escalar sprites sin división por cero
        private const float NormalBurstRadius = 0.65f; // Radio del destello al soltar botín normal
        private const float MajorBurstRadius = 1.25f; // Radio del destello al soltar botín de élite o jefe
        private static readonly Color GoldBurstColor = new Color(1f, 0.84f, 0.32f, 1f); // Color dorado del destello de botín

        public static string ResolveId(GameObject target, string persistentId)
        {
            if (target == null) return string.Empty;
            string raw = !string.IsNullOrWhiteSpace(persistentId)
                ? target.scene.name + ":" + persistentId.Trim()
                : WorldInteraction.StableId(target);
            if (raw.Length <= MaxBaseIdLength) return raw;
            uint hash = FnvOffsetBasis;
            for (int i = 0; i < raw.Length; i++) hash = (hash ^ raw[i]) * FnvPrime;
            return raw.Substring(0, MaxBaseIdLength - HashSliceReserve) + ":" + hash.ToString("X8");
        }

        public static void DropNormal(Vector2 origin, string enemyId, bool aquatic = false)
        {
            if (!CanDrop(enemyId)) return;
            int gold = Random.Range(NormalGoldMin, NormalGoldMax + 1);
            float dir = Random.value < HalfChance ? -1f : 1f;
            SpawnChunk(origin, GoldId(enemyId, 0), GoldItem, gold, dir * Random.Range(NormalSpreadMinX, NormalSpreadMaxX), Random.Range(HopMinVy, HopMaxVy), aquatic, false);
            if (Random.value < NormalScrapChance)
            {
                int scrap = Random.Range(NormalScrapMin, NormalScrapMax + 1);
                SpawnChunk(origin, ScrapId(enemyId, 0), ScrapItem, scrap, -dir * Random.Range(NormalSpreadMinX, NormalSpreadMaxX), Random.Range(HopMinVy, HopMaxVy), aquatic, false);
            }
            PlasmaEffects.Burst(origin, GoldBurstColor, NormalBurstRadius);
        }

        public static void DropElite(Vector2 origin, string enemyId, bool aquatic = false)
        {
            if (!CanDrop(enemyId)) return;
            DropBatch(origin, enemyId, EliteGold, EliteGoldChunks, EliteScrap, EliteScrapChunks, aquatic, true);
            PlasmaEffects.Burst(origin, GoldBurstColor, MajorBurstRadius);
        }

        public static void DropBoss(Vector2 origin, string bossId, bool aquatic = false)
        {
            if (!CanDrop(bossId)) return;
            DropBatch(origin, bossId, BossGold, BossGoldChunks, BossScrap, BossScrapChunks, aquatic, true);
            PlasmaEffects.Burst(origin, GoldBurstColor, MajorBurstRadius);
        }

        private static bool CanDrop(string enemyId)
        {
            var game = GameRuntime.Instance;
            return game != null && game.Data != null && !game.IsTrial && !string.IsNullOrWhiteSpace(enemyId);
        }

        private static string GoldId(string enemyId, int index) => GoldIdPrefix + enemyId + ":" + index;
        private static string ScrapId(string enemyId, int index) => ScrapIdPrefix + enemyId + ":" + index;

        private static void DropBatch(Vector2 origin, string enemyId, int totalGold, int goldChunks, int totalScrap, int scrapChunks, bool aquatic, bool major)
        {
            int totalPieces = goldChunks + scrapChunks;
            int pieceIndex = 0;
            SpawnSplit(origin, enemyId, GoldItem, totalGold, goldChunks, totalPieces, ref pieceIndex, aquatic, major);
            SpawnSplit(origin, enemyId, ScrapItem, totalScrap, scrapChunks, totalPieces, ref pieceIndex, aquatic, major);
        }

        private static void SpawnSplit(Vector2 origin, string enemyId, string item, int totalAmount, int chunkCount, int totalPieces, ref int pieceIndex, bool aquatic, bool major)
        {
            int baseAmount = totalAmount / chunkCount;
            int remainder = totalAmount % chunkCount;
            for (int i = 0; i < chunkCount; i++)
            {
                int chunkAmount = baseAmount + (i < remainder ? 1 : 0);
                float t = totalPieces > 1 ? (float)pieceIndex / (totalPieces - 1) * 2f - 1f : 0f;
                float vx = t * MajorSpreadX;
                float vy = Random.Range(HopMinVy, HopMaxVy) + (major ? MajorHopBonusVy : 0f);
                string lootId = item == GoldItem ? GoldId(enemyId, i) : ScrapId(enemyId, i);
                SpawnChunk(origin, lootId, item, chunkAmount, vx, vy, aquatic, major);
                pieceIndex++;
            }
        }

        private static void SpawnChunk(Vector2 origin, string lootId, string item, int amount, float vx, float vy, bool aquatic, bool major)
        {
            var data = GameRuntime.Instance?.Data;
            if (data == null || amount <= 0 || data.collected.Contains(lootId)) return;
            var go = new GameObject("Botín · " + item);
            go.transform.position = new Vector3(origin.x, origin.y + SpawnLiftY, 0f);
            var pickup = go.AddComponent<CampaignPickup>();
            pickup.persistentId = lootId;
            pickup.item = item;
            pickup.amount = amount;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = major ? MajorPickupRadius : NormalPickupRadius;
            col.enabled = false;
            var art = CampaignArt.Current;
            Sprite icon = art != null ? art.Icon(item) : null;
            if (icon != null)
            {
                var visual = new GameObject("Objeto");
                visual.transform.SetParent(go.transform, false);
                var sr = visual.AddComponent<SpriteRenderer>();
                sr.sprite = icon;
                sr.sortingOrder = LootSortingOrder;
                float targetSize = major ? MajorIconSize : NormalIconSize;
                float sx = icon.bounds.size.x > SizeEpsilon ? targetSize / icon.bounds.size.x : 1f;
                float sy = icon.bounds.size.y > SizeEpsilon ? targetSize / icon.bounds.size.y : 1f;
                visual.transform.localScale = new Vector3(sx, sy, 1f);
            }
            var drop = go.AddComponent<EnemyLootDrop>();
            drop.Configure(lootId, col, new Vector2(vx, vy), origin.y, aquatic, major);
        }
    }

    /// <summary>Física ligera de salto, rebote en suelo y recogida magnética cercana para el botín soltado.</summary>
    public sealed class EnemyLootDrop : MonoBehaviour
    {
        private const int FloorLayerMask = 1 << 3; // Capa 3 ("floor") de suelos, plataformas y muros
        private const float DropGravity = 20f; // Gravedad del arco de caída del botín en tierra
        private const float FloorBounceFactor = 0.38f; // Rebote suave al tocar el suelo estilo Hollow Knight
        private const float GroundFriction = 0.55f; // Amortiguación horizontal tras rebotar en el suelo
        private const float WallBounceFactor = 0.5f; // Rebote horizontal si choca contra una pared
        private const float MinBounceSpeed = 1.6f; // Velocidad vertical mínima para ejecutar un rebote antes de posarse
        private const float GroundRestOffset = 0.28f; // Altura de reposo sobre el suelo para que el icono flote legible
        private const float GroundProbeLift = 0.25f; // Elevación mínima del raycast vertical para no quedar dentro del piso
        private const float MinGroundSweep = 0.2f; // Barrido vertical mínimo al detectar aterrizaje
        private const float GroundSweepPad = 0.12f; // Holgura adicional del barrido vertical para evitar atravesar cornisas
        private const float FloorNormalThreshold = 0.5f; // Normal mínima en Y para aceptar una superficie como suelo
        private const float WallNormalThreshold = 0.5f; // Normal mínima en X para considerar una pared bloqueante
        private const float WallCheckDistance = 0.22f; // Margen horizontal para evitar incrustarse en paredes
        private const float SurfaceEpsilon = 0.001f; // Margen mínimo para descartar impactos internos del raycast
        private const float MaxFallWithoutFloor = 8f; // Tope de caída si un dron muere sobre un abismo para no perder el botín
        private const float WaterVelocityScale = 0.55f; // Impulso amortiguado al soltar botín bajo el agua
        private const float WaterDrag = 7.5f; // Freno hidrodinámico del botín sumergido
        private const float WaterSettleDuration = 0.45f; // Tiempo tras el cual el botín acuático queda flotando en reposo
        private const float PickupEnableDelay = 0.18f; // Breve espera para ver saltar el botín antes de poder recogerlo
        private const float MagnetDelay = 0.42f; // Espera antes de activar el imán cercano hacia el jugador
        private const float NormalMagnetRadius = 2.0f; // Distancia de atracción cercana para botín normal
        private const float MajorMagnetRadius = 4.2f; // Radio amplio en élites y jefes para no dejar piezas rezagadas
        private const float MagnetSpeed = 10.5f; // Velocidad de atracción magnética hacia Juan
        private const float IdleBobAmplitude = 0.06f; // Amplitud de flotación suave una vez posado
        private const float IdleBobFrequency = 3f; // Frecuencia de flotación en reposo
        private const float BobPhaseStep = 0.73f; // Desfase espacial entre piezas para que no oscilen al unísono
        private const string CollectSoundName = "purchase"; // Sonido de transacción existente en CampaignAudio al recoger oro/chatarra

        private string lootId;
        private CircleCollider2D pickupCollider;
        private Vector2 velocity;
        private float originY, restY, age, bobPhase;
        private bool aquaticDrop, isMajor, settled, magnetized, soundPlayed;

        public void Configure(string id, CircleCollider2D col, Vector2 initialVelocity, float spawnY, bool aquatic, bool major)
        {
            lootId = id;
            pickupCollider = col;
            aquaticDrop = aquatic;
            isMajor = major;
            velocity = aquatic ? initialVelocity * WaterVelocityScale : initialVelocity;
            originY = spawnY;
            restY = spawnY;
            bobPhase = transform.position.x * BobPhaseStep;
        }

        private void Update()
        {
            var game = GameRuntime.Instance;
            if (game == null || !game.CanPlay) return;
            float dt = Time.deltaTime;
            age += dt;
            if (pickupCollider != null && !pickupCollider.enabled && age >= PickupEnableDelay) pickupCollider.enabled = true;
            if (age >= MagnetDelay && game.Player != null)
            {
                Vector2 playerCenter = game.Player.Center;
                float radius = isMajor ? MajorMagnetRadius : NormalMagnetRadius;
                if (((Vector2)transform.position - playerCenter).sqrMagnitude <= radius * radius) magnetized = true;
                if (magnetized)
                {
                    transform.position = Vector3.MoveTowards(transform.position, new Vector3(playerCenter.x, playerCenter.y, 0f), MagnetSpeed * dt);
                    return;
                }
            }
            if (!settled)
            {
                bool inWater = aquaticDrop || MineLevel.Current?.IsWater(transform.position) == true || SwampLevel.Current?.aquatic == true;
                if (inWater) TickWater(dt);
                else TickLand(dt);
                return;
            }
            transform.position = new Vector3(transform.position.x, restY + Mathf.Sin(Time.time * IdleBobFrequency + bobPhase) * IdleBobAmplitude, 0f);
        }

        private void TickWater(float dt)
        {
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, WaterDrag * dt);
            Vector3 prev = transform.position;
            float dx = velocity.x * dt;
            if (HasWall(prev, dx)) { velocity.x = -velocity.x * WallBounceFactor; dx = 0f; }
            Vector3 next = prev + new Vector3(dx, velocity.y * dt, 0f);
            if (velocity.y <= 0f && TryFindGround(next.x, prev.y, GroundProbeLift, out float floorY) && next.y < floorY + GroundRestOffset)
            {
                next.y = floorY + GroundRestOffset;
                velocity.y = 0f;
            }
            transform.position = next;
            if (age >= WaterSettleDuration) { settled = true; restY = transform.position.y; }
        }

        private void TickLand(float dt)
        {
            velocity.y -= DropGravity * dt;
            Vector3 prev = transform.position;
            float dx = velocity.x * dt;
            if (HasWall(prev, dx)) { velocity.x = -velocity.x * WallBounceFactor; dx = 0f; }
            float nextX = prev.x + dx;
            float nextY = prev.y + velocity.y * dt;
            if (velocity.y <= 0f)
            {
                float sweep = Mathf.Max(MinGroundSweep, prev.y - nextY + GroundSweepPad);
                if (TryFindGround(nextX, prev.y, sweep, out float floorY) && nextY <= floorY + GroundRestOffset)
                {
                    nextY = floorY + GroundRestOffset;
                    if (Mathf.Abs(velocity.y) > MinBounceSpeed)
                    {
                        velocity.y = -velocity.y * FloorBounceFactor;
                        velocity.x *= GroundFriction;
                    }
                    else
                    {
                        velocity = Vector2.zero;
                        settled = true;
                        restY = nextY;
                    }
                }
            }
            if (!settled && nextY < originY - MaxFallWithoutFloor)
            {
                nextY = originY;
                velocity = Vector2.zero;
                settled = true;
                restY = nextY;
            }
            transform.position = new Vector3(nextX, nextY, 0f);
        }

        private static bool HasWall(Vector2 pos, float dx)
        {
            if (Mathf.Abs(dx) <= SurfaceEpsilon) return false;
            float dir = Mathf.Sign(dx);
            foreach (var h in Physics2D.RaycastAll(pos, Vector2.right * dir, Mathf.Abs(dx) + WallCheckDistance, FloorLayerMask))
                if (h.collider != null && !h.collider.isTrigger && !h.collider.usedByEffector && Mathf.Abs(h.normal.x) > WallNormalThreshold) return true;
            return false;
        }

        private static bool TryFindGround(float x, float y, float maxDrop, out float groundY)
        {
            groundY = y;
            bool found = false;
            float best = float.NegativeInfinity;
            foreach (var h in Physics2D.RaycastAll(new Vector2(x, y + GroundProbeLift), Vector2.down, GroundProbeLift + maxDrop, FloorLayerMask))
            {
                if (h.collider == null || h.collider.isTrigger || h.distance <= SurfaceEpsilon || h.normal.y < FloorNormalThreshold) continue;
                if (h.point.y > best) { best = h.point.y; found = true; }
            }
            if (found) groundY = best;
            return found;
        }

        private void OnDisable()
        {
            if (soundPlayed || string.IsNullOrEmpty(lootId)) return;
            var game = GameRuntime.Instance;
            if (game?.CanPlay == true && game.Data?.collected.Contains(lootId) == true)
            {
                soundPlayed = true;
                CampaignAudio.Play(CollectSoundName);
            }
        }
    }
}
