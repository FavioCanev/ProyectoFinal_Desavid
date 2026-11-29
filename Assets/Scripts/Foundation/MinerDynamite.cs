using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Dinamita lanzada en arco por el minero dinamitero: predice la trayectoria del jugador, muestra mecha encendida
    /// con radio de explosión visible (~0.7 s) y detona en 1.6 u causando 1 corazón completo (bloqueable con escudo).
    /// </summary>
    public sealed class MinerDynamite : MonoBehaviour
    {
        private const int FloorLayerMask = 1 << 3; // Capa 3 ("floor") para colisionar con suelos y muros
        private const float Gravity = 22f; // Gravedad parabólica de la dinamita para un arco legible
        private const float SpinSpeed = 540f; // Velocidad angular visual del cartucho en vuelo (grados/s)
        private const float FuseDuration = 0.7f; // Duración de la mecha encendida antes de explotar (~0.7 s)
        private const float MaxFlightDuration = 2.4f; // Tope de vuelo por si cae a un hueco sin tocar suelo
        private const float ExplosionRadius = 1.6f; // Radio de daño y del anillo de aviso de la explosión (~1.6 u)
        private const int ExplosionDamageQuarters = 4; // Daño de explosión: 1 corazón completo (4 cuartos)
        private const float CastRadius = 0.16f; // Radio de barrido para no atravesar plataformas ni muros delgados
        private const float DirectHitRadius = 0.58f; // Distancia de contacto aéreo con el centro del jugador
        private const float DirectHitBounceY = 2.4f; // Rebote vertical corto al rozar al jugador antes de activar mecha
        private const float DirectHitHorizontalDamping = -0.25f; // Rebote horizontal suave al rozar al jugador en vuelo
        private const float SurfaceOffset = 0.14f; // Separación sobre el suelo para no hundir el cartucho
        private const float FloorNormalThreshold = 0.45f; // Normal mínima en Y para considerar suelo de aterrizaje
        private const float WallBounceFactor = -0.22f; // Amortiguación horizontal al rebotar en una pared vertical
        private const float FuseSparkInterval = 0.16f; // Cadencia de chispas visuales mientras arde la mecha
        private const float FuseSparkRadius = 0.28f; // Radio de cada chispa de mecha encendida
        private const float FlightSparkScale = 0.7f; // Escala más discreta de chispas mientras aún vuela
        private const int RingSegments = 28; // Segmentos del círculo de aviso de explosión
        private const float RingBaseWidth = 0.055f; // Grosor inicial del anillo de aviso
        private const float RingMaxWidth = 0.13f; // Grosor final justo antes de detonar para marcar urgencia
        private const float RingPulseSpeed = 18f; // Frecuencia de parpadeo del aviso circular
        private const float RingProgressBlendWeight = 0.7f; // Peso del avance de la mecha en el tono rojo de urgencia
        private const float RingBlinkBlendWeight = 0.45f; // Peso del parpadeo visual en el aviso circular
        private const float ReducedFlashAlphaFactor = 0.5f; // Atenuación de brillo cuando está activo Destellos reducidos
        private const float ShakeAmplitude = 0.14f; // Amplitud de sacudida de cámara al detonar
        private const float ShakeDuration = 0.14f; // Duración de la sacudida al detonar
        private const float SpriteScale = 1.15f; // Escala visual del cartucho para legibilidad en combate
        private const int SortingOrder = 35; // Orden de dibujo por encima de personajes y escenario
        private const int RingSortingOrder = 34; // Orden del anillo de peligro justo debajo del cartucho
        private const float FuseTailOffset = 0.24f; // Distancia desde el centro del cartucho hasta la punta de la mecha
        private const float FuseFlashScale = 1.18f; // Pulso de escala del cartucho justo antes de explotar
        private const float ArcNominalSpeed = 10f; // Velocidad nominal para calcular el tiempo de vuelo del arco
        private const float PredictionMinFlight = 0.55f; // Tiempo mínimo de vuelo para el arco balístico
        private const float PredictionMaxFlight = 0.95f; // Tiempo máximo de vuelo para no lanzar arcos interminables
        private const float PredictionSpeedFactor = 0.72f; // Factor de predicción sobre la velocidad del jugador
        private const float PredictionMaxLeadX = 3.5f; // Adelanto horizontal máximo predicho para un tiro justo
        private const float PredictionMaxHorizontalSpeed = 12f; // Límite horizontal de lanzamiento
        private const float PredictionMinApexLift = 1.4f; // Elevación mínima del arco sobre el punto más alto
        private const float ApexLiftElevationTolerance = 0.5f; // Margen vertical para exigir arco elevado en tiros horizontales
        private const float MinMoveEpsilon = 0.0001f; // Umbral mínimo de desplazamiento para normalizar dirección
        private static readonly Color RingWarningColor = new Color(1f, 0.45f, 0.12f, 0.85f); // Naranja del aviso de radio
        private static readonly Color RingUrgentColor = new Color(1f, 0.18f, 0.1f, 0.96f); // Rojo vivo al final de la mecha
        private static readonly Color SparkColor = new Color(1f, 0.78f, 0.22f, 0.95f); // Chispa brillante de la mecha
        private static readonly Color BlastColor = new Color(1f, 0.48f, 0.14f, 0.95f); // Pulso expansivo de explosión

        private static Material lineMaterial;
        private Vector2 velocity;
        private GameObject owner;
        private SpriteRenderer visual;
        private LineRenderer blastRing;
        private bool grounded, fuseLit;
        private float flightAge, fuseRemaining, sparkClock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { lineMaterial = null; }

        public static Vector2 CalculateArcVelocity(Vector2 origin, Vector2 targetPos, Vector2 targetVel)
        {
            float dist = Vector2.Distance(origin, targetPos);
            float flight = Mathf.Clamp(dist / ArcNominalSpeed, PredictionMinFlight, PredictionMaxFlight);
            float leadX = Mathf.Clamp(targetVel.x * flight * PredictionSpeedFactor, -PredictionMaxLeadX, PredictionMaxLeadX);
            Vector2 aim = new Vector2(targetPos.x + leadX, targetPos.y);
            float vx = Mathf.Clamp((aim.x - origin.x) / flight, -PredictionMaxHorizontalSpeed, PredictionMaxHorizontalSpeed);
            float vy = (aim.y - origin.y + 0.5f * Gravity * flight * flight) / flight;
            float minVy = Mathf.Sqrt(2f * Gravity * PredictionMinApexLift);
            if (aim.y >= origin.y - ApexLiftElevationTolerance && vy < minVy) vy = minVy;
            return new Vector2(vx, vy);
        }

        public static MinerDynamite Launch(Sprite sprite, Vector2 origin, Vector2 launchVelocity, GameObject thrower)
        {
            var go = new GameObject("Dinamita · minero"); go.transform.position = origin; go.transform.localScale = Vector3.one * SpriteScale;
            var dyn = go.AddComponent<MinerDynamite>(); dyn.velocity = launchVelocity; dyn.owner = thrower; dyn.fuseRemaining = FuseDuration;
            dyn.visual = go.AddComponent<SpriteRenderer>(); dyn.visual.sprite = sprite; dyn.visual.sortingOrder = SortingOrder;
            dyn.blastRing = CreateRing(go.transform); dyn.blastRing.enabled = false;
            CampaignAudio.Play("enemyshot");
            return dyn;
        }

        public static void ClearAll()
        {
            foreach (var d in FindObjectsByType<MinerDynamite>(FindObjectsSortMode.None)) if (d != null) Destroy(d.gameObject);
            MinerShockwave.ClearAll();
        }

        private static LineRenderer CreateRing(Transform parent)
        {
            if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Dinamita · aviso" };
            var go = new GameObject("Radio de explosión"); go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>(); lr.sharedMaterial = lineMaterial; lr.useWorldSpace = true; lr.loop = true;
            lr.positionCount = RingSegments; lr.sortingOrder = RingSortingOrder; lr.startWidth = lr.endWidth = RingBaseWidth;
            lr.startColor = lr.endColor = RingWarningColor; return lr;
        }

        private void Update()
        {
            var game = GameRuntime.Instance; if (game?.CanPlay != true) return;
            float dt = Time.deltaTime;
            if (!grounded) TickFlight(dt, game.Player);
            if (fuseLit) TickFuse(dt, game.Player);
            else { sparkClock += dt; if (sparkClock >= FuseSparkInterval) { sparkClock = 0f; PlasmaEffects.Burst(transform.position + transform.right * FuseTailOffset, SparkColor, FuseSparkRadius * FlightSparkScale); } }
        }

        private void TickFlight(float dt, PlayerController player)
        {
            flightAge += dt; if (flightAge >= MaxFlightDuration) { LandAt(transform.position); return; }
            velocity.y -= Gravity * dt;
            Vector2 start = transform.position, delta = velocity * dt;
            float dist = delta.magnitude;
            if (dist > MinMoveEpsilon)
            {
                Vector2 dir = delta / dist;
                foreach (var hit in Physics2D.CircleCastAll(start, CastRadius, dir, dist, FloorLayerMask))
                {
                    var col = hit.collider; if (col == null || col.isTrigger) continue;
                    if (owner != null && (col.gameObject == owner || col.transform.IsChildOf(owner.transform))) continue;
                    if (col.usedByEffector && velocity.y > 0f) continue;
                    if (hit.normal.y >= FloorNormalThreshold) { LandAt(hit.point + hit.normal * SurfaceOffset); return; }
                    velocity.x *= WallBounceFactor; transform.position = hit.point + hit.normal * SurfaceOffset; return;
                }
            }
            transform.position = start + delta;
            transform.Rotate(0f, 0f, -Mathf.Sign(velocity.x == 0f ? 1f : velocity.x) * SpinSpeed * dt);
            if (!fuseLit && player != null && Vector2.Distance(player.Center, transform.position) <= DirectHitRadius)
            {
                velocity = new Vector2(velocity.x * DirectHitHorizontalDamping, DirectHitBounceY);
                IgniteFuse();
            }
        }

        private void LandAt(Vector2 point) { grounded = true; velocity = Vector2.zero; transform.position = point; transform.rotation = Quaternion.identity; IgniteFuse(); }

        private void IgniteFuse()
        {
            if (fuseLit) return;
            fuseLit = true; fuseRemaining = FuseDuration; sparkClock = 0f;
            CampaignAudio.Play("warning", false, true);
            UpdateRingVisual(0f);
        }

        private void TickFuse(float dt, PlayerController player)
        {
            fuseRemaining -= dt;
            float progress = 1f - Mathf.Clamp01(fuseRemaining / FuseDuration);
            UpdateRingVisual(progress);
            float pulse = 1f + Mathf.Sin(Time.time * RingPulseSpeed) * (FuseFlashScale - 1f) * progress;
            transform.localScale = Vector3.one * (SpriteScale * pulse);
            sparkClock += dt;
            if (sparkClock >= FuseSparkInterval) { sparkClock = 0f; PlasmaEffects.Burst(transform.position + Vector3.up * FuseTailOffset, SparkColor, FuseSparkRadius); }
            if (fuseRemaining <= 0f) Detonate(player);
        }

        private void UpdateRingVisual(float progress)
        {
            if (blastRing == null) return;
            blastRing.enabled = true;
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * RingPulseSpeed);
            Color c = Color.Lerp(RingWarningColor, RingUrgentColor, Mathf.Clamp01(progress * RingProgressBlendWeight + blink * RingBlinkBlendWeight));
            if (GameRuntime.Instance?.Settings?.reducedFlashes == true) c.a *= ReducedFlashAlphaFactor;
            blastRing.startColor = blastRing.endColor = c;
            blastRing.startWidth = blastRing.endWidth = Mathf.Lerp(RingBaseWidth, RingMaxWidth, progress);
            Vector3 center = transform.position;
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                blastRing.SetPosition(i, center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * ExplosionRadius);
            }
        }

        private void Detonate(PlayerController player)
        {
            CampaignAudio.Play("impact", false, true);
            PlasmaEffects.Burst(transform.position, BlastColor, ExplosionRadius);
            GameFeel.Shake(ShakeAmplitude, ShakeDuration);
            if (player != null && Vector2.Distance(player.Center, transform.position) <= ExplosionRadius)
                player.DamageQuarters(transform.position, ExplosionDamageQuarters, true);
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Onda de choque terrestre lanzada por el minero élite al caer de su salto: corre pegada al suelo y se salta por encima.
    /// </summary>
    internal sealed class MinerShockwave : MonoBehaviour
    {
        private const int FloorLayerMask = 1 << 3; // Capa 3 ("floor") para seguir el suelo y frenarse en muros o vacíos
        private const float WaveSpeed = 8.5f; // Velocidad de avance horizontal sobre el suelo (legible y saltable)
        private const float WaveLifetime = 1.25f; // Duración total de viaje (~10.6 u)
        private const float WaveFadeDuration = 0.25f; // Tramo final de desvanecimiento suave de la onda
        private const float WaveHalfWidth = 0.65f; // Semiancho horizontal de daño de la cresta
        private const float WaveJumpHeight = 0.95f; // Altura máxima sobre el suelo para permitir saltarla con claridad
        private const float WaveBelowMargin = 0.45f; // Margen inferior por ligeras diferencias de altura
        private const int WaveDamageQuarters = 4; // Daño de 1 corazón completo (4 cuartos), bloqueable con escudo
        private const float GroundProbeUp = 0.55f; // Altura sobre el suelo desde donde buscar piso continuo
        private const float GroundProbeDown = 1.15f; // Profundidad máxima de escalón que sigue la onda
        private const float WallProbeHeight = 0.45f; // Altura del chequeo de muro frontal
        private const float WallProbeDistance = 0.5f; // Distancia frontal para frenar la onda contra paredes
        private const float FloorNormalThreshold = 0.5f; // Normal mínima en Y para considerarlo piso
        private const float WallNormalThreshold = 0.5f; // Normal mínima en X para considerarlo muro
        private const float SurfaceEpsilon = 0.001f; // Margen mínimo para descartar impactos internos al rayo
        private const int ArcPoints = 9; // Puntos de la cresta luminosa de la onda
        private const float ArcWidth = 0.72f; // Ancho visual de la cresta
        private const float ArcHeight = 0.92f; // Alto visual de la cresta, fiel a su hitbox saltable
        private const float LineWidth = 0.14f; // Grosor del trazo de la onda de choque
        private const float LineEndWidthRatio = 0.45f; // Estrechamiento en el extremo trasero de la cresta
        private const int SortingOrder = 34; // Orden de dibujo por delante del suelo y los personajes
        private const float TrailInterval = 0.14f; // Cadencia de chispas de tierra al avanzar
        private const float TrailBurstRadius = 0.36f; // Radio del pulso de polvo al ras del suelo
        private const float TrailBurstOffsetY = 0.15f; // Altura del polvo sobre el suelo
        private const float ReducedFlashAlphaFactor = 0.55f; // Atenuación de brillo en modo Destellos reducidos
        private static readonly Color WaveColor = new Color(1f, 0.56f, 0.16f, 0.95f); // Ámbar ardiente muy visible en noche/mansión

        private static Material waveMaterial;
        private float direction, remaining, trailClock;
        private bool hitPlayer;
        private LineRenderer line;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { waveMaterial = null; }

        public static MinerShockwave Spawn(Vector2 origin, float dir, GameObject owner)
        {
            if (waveMaterial == null) waveMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Onda de choque · minero" };
            var go = new GameObject("Onda de choque · minero"); go.transform.position = origin;
            var w = go.AddComponent<MinerShockwave>(); w.direction = dir >= 0f ? 1f : -1f; w.remaining = WaveLifetime;
            w.line = go.AddComponent<LineRenderer>(); w.line.sharedMaterial = waveMaterial; w.line.useWorldSpace = false;
            w.line.positionCount = ArcPoints; w.line.sortingOrder = SortingOrder; w.line.startWidth = LineWidth; w.line.endWidth = LineWidth * LineEndWidthRatio;
            w.line.startColor = w.line.endColor = WaveColor; w.BuildCrest();
            return w;
        }

        public static void ClearAll()
        {
            foreach (var w in FindObjectsByType<MinerShockwave>(FindObjectsSortMode.None)) if (w != null) Destroy(w.gameObject);
        }

        private void BuildCrest()
        {
            for (int i = 0; i < ArcPoints; i++)
            {
                float t = i / (float)(ArcPoints - 1);
                float x = (t - 0.5f) * ArcWidth * 2f * direction;
                float y = Mathf.Sin(t * Mathf.PI) * ArcHeight;
                line.SetPosition(i, new Vector3(x, y, 0f));
            }
        }

        private void Update()
        {
            var game = GameRuntime.Instance; if (game?.CanPlay != true) return;
            float dt = Time.deltaTime; remaining -= dt; if (remaining <= 0f) { Destroy(gameObject); return; }
            float step = WaveSpeed * dt;
            Vector2 pos = transform.position;
            if (HitsWall(pos, step)) { PlasmaEffects.Burst(pos + Vector2.up * WallProbeHeight, WaveColor, TrailBurstRadius); Destroy(gameObject); return; }
            float nextX = pos.x + direction * step;
            if (!TryFloorY(nextX, pos.y, out float floorY)) { Destroy(gameObject); return; }
            transform.position = new Vector3(nextX, floorY, transform.position.z);
            Color c = WaveColor; c.a *= Mathf.Clamp01(remaining / WaveFadeDuration);
            if (game.Settings?.reducedFlashes == true) c.a *= ReducedFlashAlphaFactor;
            line.startColor = line.endColor = c;
            trailClock += dt; if (trailClock >= TrailInterval) { trailClock = 0f; PlasmaEffects.Burst(transform.position + Vector3.up * TrailBurstOffsetY, WaveColor, TrailBurstRadius); }
            if (!hitPlayer && game.Player != null)
            {
                var p = game.Player;
                float dy = p.transform.position.y - floorY;
                if (Mathf.Abs(p.Center.x - nextX) < WaveHalfWidth && dy >= -WaveBelowMargin && dy < WaveJumpHeight)
                { hitPlayer = true; p.DamageQuarters(transform.position, WaveDamageQuarters, true); }
            }
        }

        private bool HitsWall(Vector2 pos, float step)
        {
            foreach (var h in Physics2D.RaycastAll(pos + Vector2.up * WallProbeHeight, Vector2.right * direction, WallProbeDistance + step, FloorLayerMask))
                if (h.collider != null && !h.collider.isTrigger && !h.collider.usedByEffector && Mathf.Abs(h.normal.x) > WallNormalThreshold) return true;
            return false;
        }

        private static bool TryFloorY(float x, float refY, out float floorY)
        {
            floorY = refY; bool found = false; float best = float.NegativeInfinity;
            foreach (var h in Physics2D.RaycastAll(new Vector2(x, refY + GroundProbeUp), Vector2.down, GroundProbeUp + GroundProbeDown, FloorLayerMask))
            {
                if (h.collider == null || h.collider.isTrigger || h.distance <= SurfaceEpsilon || h.normal.y < FloorNormalThreshold) continue;
                if (h.point.y > best) { best = h.point.y; found = true; }
            }
            if (found) floorY = best;
            return found;
        }
    }
}
