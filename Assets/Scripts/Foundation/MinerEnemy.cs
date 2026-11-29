using System.Collections.Generic;
using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Enemigo minero de La Mansión: Pico (cuerpo a cuerpo ágil que persigue, salta plataformas y bloquea el paso),
    /// Dinamitero (mantiene distancia 5-8 u y lanza dinamita predictiva en arco) y Élite (embestida, combo de 2 garras
    /// y salto con onda de choque, sin barra de jefe). Comparte token global de ataque para grupos justos.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class MinerEnemy : SierraDamageTarget
    {
        public enum MinerKind { Pickaxe, Dynamiter, Elite }
        private enum State { Patrol, Chase, JumpWindup, JumpAir, Windup, Attack, ComboPause, LeapAir, Recover, Hurt, Dead }
        private enum AttackMode { PickaxeForward, PickaxeUp, DynamiteThrow, EliteCharge, EliteClawCombo, EliteLeapSlam }

        // Salud, detección, persecución y coordinación grupal
        private const int PickaxeMaxHealth = 4; // Vida del minero de pico según diseño
        private const int DynamiterMaxHealth = 3; // Vida del dinamitero según diseño
        private const int EliteMaxHealth = 12; // Vida del minero élite (más resistente, sin ser jefe)
        private const float DetectRange = 9f; // Radio de detección al jugador (~9 u)
        private const float DetectHeight = 4.5f; // Diferencia vertical máxima para detectar al jugador
        private const float KeepAlertFactor = 1.25f; // Margen extra mientras ya está en alerta para evitar cortes bruscos
        private const float ChaseLeash = 14f; // Distancia máxima de persecución desde el origen (~14 u)
        private const float KeepAlertLeashMargin = 2f; // Margen extra al comprobar si el jugador sigue cerca de la zona
        private const float ChaseLeashTolerance = 0.5f; // Holgura pequeña en el borde de la correa de persecución
        private const float LoseTargetDuration = 3f; // Segundos sin ver al jugador antes de volver a su patrulla (~3 s)
        private const float DefaultPatrolHalfWidth = 3f; // Semiancho por defecto si left/right no fueron separados
        private const float PatrolTurnMargin = 0.12f; // Margen interior antes de dar la vuelta en los extremos de patrulla
        private const float CoordinationRadius = 8f; // Radio de coordinación entre mineros cercanos (<8 u)
        private const int MaxSimultaneousAttackers = 2; // Tope global de atacantes simultáneos en el mismo grupo

        // Velocidades, distancias y tiempos de combate por variante
        private const float PickaxePatrolSpeed = 1.9f; // Velocidad de patrulla tranquila del minero de pico
        private const float PickaxeChaseSpeed = 5.5f; // Velocidad rápida de persecución para que no se pase de largo
        private const float PickaxeBlockDistance = 1.55f; // Distancia a la que se planta delante para cortar el paso
        private const float PickaxeStandDeadzone = 0.28f; // Margen para no vibrar al plantarse frente al jugador
        private const float PickaxeInterceptLead = 0.22f; // Pequeño adelanto al interceptar a un jugador corriendo
        private const float PickaxeInterceptMaxLead = 1.2f; // Límite del adelanto de intercepción para no pasarse
        private const float PickaxeDropChaseThreshold = -0.8f; // Desnivel inferior del jugador que autoriza bajar de plataforma
        private const float PickaxeSafeDropChase = 5.2f; // Caída máxima segura al bajar a perseguir desde una plataforma
        private const float PickaxeMeleeRangeX = 2.15f; // Alcance horizontal para iniciar golpe de pico
        private const float PickaxeMeleeRangeY = 1.35f; // Tolerancia vertical para el golpe de pico frontal
        private const float PickaxeUpRangeX = 1.45f; // Alcance horizontal si el jugador salta encima del minero
        private const float PickaxeUpMinY = 0.7f; // Altura mínima sobre el minero para disparar golpe hacia arriba
        private const float PickaxeUpMaxY = 2.9f; // Altura máxima sobre el minero para golpe hacia arriba
        private const float PickaxeWindupTime = 0.4f; // Aviso claro antes del golpe de pico (0.4 s)
        private const float PickaxeStrikeDuration = 0.22f; // Ventana activa del golpe de pico
        private const float PickaxeLungeStep = 4.5f; // Avance breve durante el golpe para presionar al jugador
        private const float PickaxeRecoverTime = 0.42f; // Recuperación breve tras golpear (estilo Hollow Knight)
        private const float PickaxeCooldown = 0.65f; // Enfriamiento entre golpes de pico

        private const float DynamiterPatrolSpeed = 1.5f; // Patrulla moderada del dinamitero
        private const float DynamiterMoveSpeed = 3.2f; // Velocidad de reposicionamiento al alejarse o seguir
        private const float DynamiterMinRange = 5f; // Distancia mínima preferida: retrocede si te acercas (<5 u)
        private const float DynamiterMaxRange = 8f; // Distancia máxima preferida: avanza si te alejas (>8 u)
        private const float DynamiterThrowMaxRange = 11.5f; // Alcance máximo de lanzamiento en arco
        private const float DynamiterThrowHeightMargin = 1.5f; // Altura adicional permitida para lanzar arcos
        private const float DynamiterAimArcLift = 2.2f; // Elevación visual de la flecha de aviso del arco
        private const float DynamiterWindupTime = 0.42f; // Aviso legible antes de lanzar la dinamita
        private const float DynamiterThrowDuration = 0.28f; // Duración de la animación de lanzamiento
        private const float DynamiterRecoverTime = 0.35f; // Breve pausa tras soltar el cartucho
        private const float DynamiterCadence = 1.6f; // Cadencia entre lanzamientos de dinamita (~1.6 s)
        private const float DynamiterHandPadX = 0.12f; // Separación desde el frente del cuerpo visible al soltar la dinamita
        private const float DynamiterHandHeightRatio = 0.72f; // Altura relativa sobre el cuerpo visible desde donde lanza la mano

        private const float ElitePatrolSpeed = 1.7f; // Patrulla pesada del élite
        private const float EliteChaseSpeed = 3.6f; // Persecución firme del élite
        private const float EliteClawRangeX = 3.2f; // Alcance para iniciar el combo de 2 garras
        private const float EliteClawMaxDy = 1.5f; // Diferencia vertical máxima para elegir combo de garra
        private const float EliteApproachFactor = 0.72f; // Fracción del alcance de garra a la que se acerca al perseguir
        private const float EliteChargeMinRange = 3.1f; // Distancia mínima preferida para embestida
        private const float EliteChargeMaxRange = 10.5f; // Distancia máxima para embestida
        private const float EliteChargeWindup = 0.45f; // Aviso exacto de embestida (0.45 s)
        private const float EliteChargeSpeed = 13.5f; // Velocidad de embestida para cruzar ~8 u en 0.6 s
        private const float EliteChargeDuration = 0.6f; // Duración de embestida (~8.1 u recorridos)
        private const float EliteChargeRecover = 0.55f; // Pausa tras frenar la embestida
        private const float EliteChargeDustInterval = 0.12f; // Cadencia de polvo al ras del suelo durante embestida
        private const float EliteClawWindup = 0.38f; // Aviso del primer zarpazo de garra
        private const float EliteClawDuration = 0.22f; // Duración de cada golpe del combo
        private const float EliteClawComboPause = 0.24f; // Pausa intermedia con giro hacia el jugador antes del segundo golpe
        private const float EliteClawStepSpeed = 5.2f; // Impulso corto en cada zarpazo del combo
        private const float EliteClawRecover = 0.58f; // Recuperación tras completar los 2 golpes
        private const float EliteLeapMinRange = 2.6f; // Distancia mínima para el salto con onda de choque
        private const float EliteLeapMaxRange = 9.5f; // Distancia máxima de salto del élite
        private const float EliteLeapWindup = 0.42f; // Aviso antes del salto de aplastamiento
        private const float EliteLeapFlight = 0.68f; // Tiempo de vuelo del salto del élite
        private const float EliteLeapMinHeight = 3.1f; // Altura mínima de arco del salto aplastante
        private const float EliteLeapSlamRadius = 1.9f; // Radio de impacto directo al aterrizar el élite
        private const float EliteLeapRecover = 0.65f; // Pausa con pose de impacto al aterrizar
        private const float EliteCooldown = 0.75f; // Respiro breve entre patrones del élite

        // Hitboxes y longitudes de aviso (AttackTelegraph)
        private const int AttackDamageQuarters = 4; // Daño de 1 corazón completo (4 cuartos) por ataque
        private const float TelegraphArrowPickaxeForward = 2.2f; // Largo de flecha de aviso del golpe frontal de pico
        private const float TelegraphArrowPickaxeUp = 2.3f; // Largo de flecha de aviso del golpe hacia arriba
        private const float TelegraphArrowDynamite = 2.6f; // Largo de flecha de aviso del arco de dinamita
        private const float TelegraphArrowEliteCharge = 8f; // Largo de flecha de aviso que muestra el recorrido de embestida
        private const float TelegraphArrowEliteClaw = 3.1f; // Largo de flecha de aviso de garra
        private const float TelegraphArrowEliteLeap = 3.4f; // Largo de flecha de aviso del salto aplastante
        private const float TelegraphArrowJump = 2.1f; // Largo de flecha de aviso corto de salto a plataforma
        private const float TelegraphOriginPad = 0.1f; // Separación desde el contorno visible para iniciar las flechas de aviso
        private const float TorsoHeightRatio = 0.55f; // Altura relativa del torso sobre el collider ajustado para golpes y avisos horizontales
        private const float TopEdgeRatio = 1f; // Borde superior relativo del cuerpo visible para el golpe vertical anti-salto
        private const float JumpArrowAimLift = 1.4f; // Elevación visual del vector de flecha de salto
        private const float EliteLeapArrowLift = 2.5f; // Elevación visual de la flecha del salto del élite
        private const float PickaxeFwdReach = 0.72f; // Adelanto desde el borde frontal del cuerpo visible para el centro del tajo de pico
        private static readonly Vector2 PickaxeFwdSize = new Vector2(1.95f, 1.5f); // Tamaño de hitbox del tajo frontal
        private const float PickaxeUpForwardPad = 0.08f; // Pequeño sesgo frontal del golpe vertical anti-salto
        private const float PickaxeUpLiftRatio = 0.3f; // Fracción de la altura de la hitbox elevada por encima de la cabeza visible
        private static readonly Vector2 PickaxeUpSize = new Vector2(1.95f, 2.2f); // Tamaño de hitbox del golpe vertical
        private const float EliteChargePadX = 0.25f; // Margen horizontal extra sobre el collider ajustado durante la embestida del élite
        private const float EliteChargePadY = 0.1f; // Margen vertical extra sobre el collider ajustado durante la embestida del élite
        private const float EliteClaw1Reach = 0.85f; // Adelanto desde el frente visible para el primer golpe de garra
        private static readonly Vector2 EliteClaw1Size = new Vector2(2.6f, 2.25f); // Tamaño del primer golpe de garra
        private const float EliteClaw2Reach = 1.05f; // Adelanto desde el frente visible para el segundo golpe (más largo)
        private static readonly Vector2 EliteClaw2Size = new Vector2(2.9f, 2.25f); // Tamaño del segundo golpe del combo

        // Física en capa 3 ("floor"), saltos y retroceso
        private const int FloorLayerMask = 1 << 3; // Capa 3 ("floor") de suelos, muros y plataformas
        private const float AirGravity = 26f; // Gravedad para saltos a plataformas y salto del élite
        private const float InitialGroundSnapDrop = 2f; // Búsqueda inicial hacia abajo para apoyar los pies al iniciar
        private const float StepUpAllowance = 0.35f; // Altura máxima de desnivel pequeño que se sube al caminar
        private const float FloorNormalThreshold = 0.5f; // Normal mínima en Y para considerar superficie pisable
        private const float WallNormalThreshold = 0.5f; // Normal mínima en X para considerar pared bloqueante
        private const float WallProbeLowY = 0.45f; // Altura inferior del rayo detector de paredes
        private const float WallProbeHighY = 1.25f; // Altura superior del rayo detector de paredes
        private const float SurfaceEpsilon = 0.001f; // Margen mínimo para ignorar colisiones internas al rayo
        private const float BodyHalfWidthNormal = 0.48f; // Semiancho físico de colisión contra paredes (minero normal)
        private const float BodyHalfWidthElite = 0.72f; // Semiancho físico del minero élite
        private const float LedgeProbeOffset = 0.58f; // Adelanto horizontal para comprobar si queda piso adelante
        private const float LedgeSafeDrop = 1.6f; // Caída máxima segura al perseguir
        private const float LedgeStrictDrop = 0.5f; // Caída máxima permitida al retroceder o patrullar sin caer
        private const float JumpTelegraphTime = 0.18f; // Aviso corto antes de saltar una plataforma o hueco
        private const float JumpCooldownTime = 0.9f; // Espera mínima entre saltos de persecución
        private const float PlatformJumpMinDy = 0.85f; // Altura mínima del jugador arriba para buscar plataforma
        private const float PlatformJumpMaxDy = 3.8f; // Altura máxima alcanzable por el salto del minero
        private const float PlatformJumpMaxDx = 6.5f; // Distancia horizontal máxima para buscar salto a plataforma
        private const float PlatformProbeMinDist = 1.1f; // Primera distancia horizontal de sondeo de plataforma superior
        private const float PlatformProbeMaxDist = 4.8f; // Última distancia horizontal de sondeo de plataforma superior
        private const float PlatformProbeStep = 1.1f; // Paso de sondeo para plataformas alcanzables
        private const float PlatformProbeTop = 4.2f; // Altura desde la que se sondean plataformas superiores
        private const float PlatformMinRise = 0.6f; // Elevación mínima respecto a los pies para considerar plataforma alta
        private const float GapWallClearance = 0.25f; // Margen para verificar que no hay muro antes de saltar un hueco
        private const float GapMinJumpDist = 1.9f; // Distancia mínima al otro lado de un hueco saltable
        private const float GapMaxJumpDist = 5.4f; // Distancia máxima de salto de hueco para no caer al vacío
        private const float GapProbeStep = 0.85f; // Paso horizontal de sondeo al buscar suelo tras un hueco
        private const float GapProbeHeadroom = 1.5f; // Altura desde la que se busca suelo al otro lado de un hueco
        private const float GapProbeMaxDrop = 3.6f; // Profundidad máxima aceptable del suelo al otro lado del hueco
        private const float EliteLandingHeadroom = 1.6f; // Altura de sondeo del suelo destino del salto del élite
        private const float EliteLandingMaxDrop = 4.2f; // Profundidad máxima para validar el aterrizaje del élite
        private const float JumpArcMinLift = 1.4f; // Elevación extra sobre el destino para superar bordes con holgura
        private const float JumpFlightTime = 0.52f; // Tiempo objetivo del arco de salto de persecución
        private const float JumpMinTimeFactor = 0.7f; // Fracción mínima de duración para evitar arcos horizontales bruscos
        private const float JumpMinVerticalRise = 0.4f; // Altura mínima de subida para calcular velocidad vertical válida
        private const float JumpMinFallSpan = 0.1f; // Margen mínimo de descenso al calcular tiempo de caída
        private const float AirLandMinSweep = 0.25f; // Barrido vertical mínimo al comprobar aterrizaje aéreo
        private const float AirLandSweepPad = 0.15f; // Holgura extra de barrido para no atravesar plataformas rápidas
        private const float AirLandToleranceAbove = 0.2f; // Tolerancia superior al detectar superficie de aterrizaje
        private const float AirLandToleranceBelow = 0.08f; // Tolerancia inferior al detectar superficie de aterrizaje
        private const float VoidFallbackDrop = 12f; // Caída de emergencia por debajo del origen para evitar fuga infinita

        // Feedback de golpes, efectos visuales y animaciones
        private const float KnockbackNormal = 0.45f; // Retroceso horizontal al golpear a un minero normal
        private const float KnockbackElite = 0.15f; // Retroceso mínimo del élite por su peso/aplomo estilo Hollow Knight
        private const float HurtStunNormal = 0.22f; // Breve aturdimiento al recibir daño en mineros normales
        private const float HitBurstRadiusNormal = 0.6f; // Radio de chispas al golpear un minero normal
        private const float HitBurstRadiusElite = 0.85f; // Radio de chispas al golpear al élite
        private const float DeathBurstRadiusNormal = 1.35f; // Estallido al derrotar un minero normal
        private const float DeathBurstRadiusElite = 1.8f; // Estallido mayor al derrotar al élite
        private const float JumpDustRadius = 0.38f; // Radio del polvo al saltar o aterrizar un minero normal
        private const float EliteDustRadius = 0.55f; // Radio del polvo de carrera/despegue del élite
        private const float EliteSlamDustRadius = 1.15f; // Radio del pulso de impacto al caer el salto del élite
        private const float EliteDeathShakeAmplitude = 0.2f; // Sacudida más contundente al vencer al élite
        private const float EliteDeathShakeDuration = 0.18f; // Duración de la sacudida al vencer al élite
        private const float EliteSlamShakeAmplitude = 0.18f; // Sacudida al aterrizar el salto del élite
        private const float EliteSlamShakeDuration = 0.16f; // Duración de la sacudida del aterrizaje
        private const float DeathFadeStart = 0.65f; // Tiempo mostrando el cadáver antes de desvanecer
        private const float DeathFadeDuration = 0.55f; // Duración del desvanecimiento final del cadáver
        private const float TelegraphFlashHz = 16f; // Frecuencia del parpadeo rojo durante el aviso de ataque
        private const float IdleFps = 8f; // Cadencia de cuadros de reposo
        private const float WalkFps = 10f; // Cadencia de patrulla
        private const float ChaseFps = 15f; // Cadencia acelerada al perseguir
        private const float ChargeFps = 18f; // Cadencia rápida durante embestida del élite
        private const float StrikeFps = 14f; // Cadencia de golpe de pico o garra
        private const float ThrowFps = 12f; // Cadencia de lanzamiento de dinamita
        private const float HurtFps = 10f; // Cadencia de reacción al golpe
        private const float DeadFps = 7f; // Cadencia de caída al morir
        private static readonly Color TelegraphTint = new Color(1f, 0.45f, 0.35f, 1f); // Destello rojo de aviso (consistente con Capatazas)
        private static readonly Color HitSparkColor = new Color(1f, 0.74f, 0.32f, 1f); // Chispas cálidas de impacto metálico
        private static readonly Color DustColor = new Color(0.84f, 0.76f, 0.62f, 0.7f); // Polvo al saltar, frenar o aterrizar

        private static readonly List<MinerEnemy> ActiveMiners = new List<MinerEnemy>();

        [Header("Identidad y patrulla")]
        public MinerKind kind = MinerKind.Pickaxe;
        public float left, right;
        public string persistentId;
        public int health;

        [Header("Arte asignado por el editor")]
        public SpriteRenderer body;
        public SpriteFrames frames;
        public Sprite[] idle, walk, windup, strike, throwClip, leap, slam, hurt, dead;
        public Sprite dynamiteSprite;

        public bool Dead => health <= 0;

        private State state = State.Patrol;
        private AttackMode attackMode;
        private Vector3 originPos;
        private Vector2 jumpVel, plannedLanding;
        private Sprite[] throwWindupClip;
        private float facing = 1f, stateTimer, lostTimer, attackReadyAt, jumpReadyAt, hitFlashUntil, dustClock, deathClock;
        private int eliteCycle;
        private bool alerted, hitThisAttack, comboSecondHit, retiring;
        private Color baseColor = Color.white;
        private AttackTelegraph warning;
        private string lootId;
        private GameRuntime Game => GameRuntime.Instance;
        private float BodyHalfWidth => kind == MinerKind.Elite ? BodyHalfWidthElite : BodyHalfWidthNormal;
        private bool IsAttackingState => state == State.Windup || state == State.Attack || state == State.ComboPause || state == State.LeapAir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ActiveMiners.Clear(); }

        private void OnEnable() { if (!ActiveMiners.Contains(this)) ActiveMiners.Add(this); }
        private void OnDisable() { ActiveMiners.Remove(this); }

        private void Start()
        {
            lootId = EnemyLoot.ResolveId(gameObject, persistentId);
            if (body == null) body = GetComponentInChildren<SpriteRenderer>();
            if (frames == null) frames = GetComponent<SpriteFrames>();
            if (body != null) baseColor = body.color;
            if (throwClip != null && throwClip.Length > 0) throwWindupClip = new[] { throwClip[0] };
            if (health <= 0) health = kind == MinerKind.Elite ? EliteMaxHealth : kind == MinerKind.Dynamiter ? DynamiterMaxHealth : PickaxeMaxHealth;
            if (!string.IsNullOrWhiteSpace(persistentId) && Game?.Data?.defeated != null && Game.Data.defeated.Contains(persistentId))
            { health = 0; gameObject.SetActive(false); return; }
            if (TryFindGround(transform.position.x, transform.position.y, InitialGroundSnapDrop, out float gY)) transform.position = new Vector3(transform.position.x, gY, transform.position.z);
            originPos = transform.position;
            if (right <= left + PatrolTurnMargin) { left = originPos.x - DefaultPatrolHalfWidth; right = originPos.x + DefaultPatrolHalfWidth; }
            warning = AttackTelegraph.Create(transform);
            PlayClip(idle, IdleFps, true);
            EnsureBodyFit(body, true);
        }

        private void Update()
        {
            if (Game?.CanPlay != true) return;
            if (retiring) { TickDeathFade(); return; }
            if (Dead) return;
            var player = Game.Player;
            TryContactDamage(player);
            UpdateBodyTint();
            float dt = Time.deltaTime;
            float dx = player.transform.position.x - transform.position.x, dy = player.transform.position.y - transform.position.y;
            UpdateAlertState(dx, dy, dt);

            switch (state)
            {
                case State.Patrol: TickPatrol(dt); break;
                case State.Chase: TickChase(dt, player, dx, dy); break;
                case State.JumpWindup: TickJumpWindup(dt); break;
                case State.JumpAir: TickAirborne(dt, false); break;
                case State.Windup: TickWindup(dt, player); break;
                case State.Attack: TickAttack(dt, player); break;
                case State.ComboPause: TickComboPause(dt, dx); break;
                case State.LeapAir: TickAirborne(dt, true); break;
                case State.Recover: TickRecover(dt); break;
                case State.Hurt: stateTimer -= dt; if (stateTimer <= 0f) state = alerted ? State.Chase : State.Patrol; break;
            }
            if (body != null) body.flipX = facing < 0f;
        }

        private void UpdateAlertState(float dx, float dy, float dt)
        {
            float absDx = Mathf.Abs(dx), absDy = Mathf.Abs(dy);
            float distFromOrigin = Mathf.Abs(transform.position.x - originPos.x);
            bool inDetect = absDx <= DetectRange && absDy <= DetectHeight;
            bool inKeep = absDx <= DetectRange * KeepAlertFactor && absDy <= DetectHeight * KeepAlertFactor && Mathf.Abs(Game.Player.transform.position.x - originPos.x) <= ChaseLeash + KeepAlertLeashMargin;
            if (!alerted && inDetect) { alerted = true; lostTimer = 0f; if (state == State.Patrol) state = State.Chase; }
            else if (alerted)
            {
                if (inKeep && distFromOrigin <= ChaseLeash + ChaseLeashTolerance) lostTimer = 0f;
                else
                {
                    lostTimer += dt;
                    if (lostTimer >= LoseTargetDuration && state == State.Chase) { alerted = false; lostTimer = 0f; state = State.Patrol; }
                }
            }
        }

        private void TickPatrol(float dt)
        {
            if (alerted) { state = State.Chase; return; }
            float speed = kind == MinerKind.Elite ? ElitePatrolSpeed : kind == MinerKind.Dynamiter ? DynamiterPatrolSpeed : PickaxePatrolSpeed;
            if (transform.position.x <= left + PatrolTurnMargin) facing = 1f;
            else if (transform.position.x >= right - PatrolTurnMargin) facing = -1f;
            bool moved = MoveOnGround(facing, speed * dt, LedgeStrictDrop, false);
            if (!moved) facing = -facing;
            PlayClip(moved ? walk : idle, moved ? WalkFps : IdleFps, true);
        }

        private void TickChase(float dt, PlayerController player, float dx, float dy)
        {
            float dirToPlayer = dx < 0f ? -1f : 1f;
            facing = dirToPlayer;
            float absDx = Mathf.Abs(dx);
            if (kind == MinerKind.Pickaxe) TickPickaxeChase(dt, player, dy, absDx, dirToPlayer);
            else if (kind == MinerKind.Dynamiter) TickDynamiterChase(dt, dy, absDx, dirToPlayer);
            else TickEliteChase(dt, dy, absDx, dirToPlayer);
        }

        private void TickPickaxeChase(float dt, PlayerController player, float dy, float absDx, float dir)
        {
            // Golpe hacia arriba si el jugador salta justo encima del minero
            if (Time.time >= attackReadyAt && absDx <= PickaxeUpRangeX && dy >= PickaxeUpMinY && dy <= PickaxeUpMaxY && HasAttackToken())
            { BeginWindup(AttackMode.PickaxeUp, PickaxeWindupTime, Vector2.up, TelegraphArrowPickaxeUp); return; }
            // Golpe frontal si está a alcance
            if (Time.time >= attackReadyAt && absDx <= PickaxeMeleeRangeX && Mathf.Abs(dy) <= PickaxeMeleeRangeY && HasAttackToken())
            { BeginWindup(AttackMode.PickaxeForward, PickaxeWindupTime, Vector2.right * facing, TelegraphArrowPickaxeForward); return; }
            // Salto a plataforma superior para perseguir al jugador
            if (Time.time >= jumpReadyAt && dy >= PlatformJumpMinDy && dy <= PlatformJumpMaxDy && absDx <= PlatformJumpMaxDx && TryFindPlatformJump(dir, out Vector2 platSpot))
            { BeginJump(platSpot); return; }
            // Se planta delante del jugador para bloquear el paso (con ligero adelanto si viene corriendo)
            var prb = player.GetComponent<Rigidbody2D>();
            float lead = prb != null ? Mathf.Clamp(prb.linearVelocity.x * PickaxeInterceptLead, -PickaxeInterceptMaxLead, PickaxeInterceptMaxLead) : 0f;
            float desiredX = Mathf.Clamp(player.transform.position.x + lead - dir * PickaxeBlockDistance, originPos.x - ChaseLeash, originPos.x + ChaseLeash);
            float moveDelta = desiredX - transform.position.x;
            if (Mathf.Abs(moveDelta) <= PickaxeStandDeadzone) { PlayClip(idle, IdleFps, true); return; }
            float moveDir = Mathf.Sign(moveDelta);
            bool allowDrop = dy < PickaxeDropChaseThreshold;
            if (MoveOnGround(moveDir, PickaxeChaseSpeed * dt, allowDrop ? PickaxeSafeDropChase : LedgeSafeDrop, true))
            { facing = dir; PlayClip(walk, ChaseFps, true); }
            else if (Time.time >= jumpReadyAt && !HasWallAhead(moveDir, GapWallClearance) && TryFindGapJump(moveDir, out Vector2 gapSpot))
            { BeginJump(gapSpot); }
            else PlayClip(idle, IdleFps, true);
        }

        private void TickDynamiterChase(float dt, float dy, float absDx, float dir)
        {
            if (Time.time >= attackReadyAt && absDx <= DynamiterThrowMaxRange && Mathf.Abs(dy) <= DetectHeight + DynamiterThrowHeightMargin && HasAttackToken())
            {
                SyncFacing();
                Vector2 hand = DynamiteHandOrigin();
                Vector2 aimDir = (Game.Player.Center + Vector2.up * DynamiterAimArcLift - hand).normalized;
                BeginWindup(AttackMode.DynamiteThrow, DynamiterWindupTime, aimDir, TelegraphArrowDynamite);
                return;
            }
            bool moved = false;
            if (absDx < DynamiterMinRange) moved = MoveOnGround(-dir, DynamiterMoveSpeed * dt, LedgeStrictDrop, true);
            else if (absDx > DynamiterMaxRange) moved = MoveOnGround(dir, DynamiterMoveSpeed * dt, LedgeSafeDrop, true);
            facing = dir;
            PlayClip(moved ? walk : idle, moved ? WalkFps : IdleFps, true);
        }

        private void TickEliteChase(float dt, float dy, float absDx, float dir)
        {
            if (Time.time >= attackReadyAt && Mathf.Abs(dy) <= DetectHeight && HasAttackToken())
            {
                AttackMode chosen = ChooseEliteAttack(absDx, dy);
                if (chosen == AttackMode.EliteLeapSlam && TryFindEliteLanding(Game.Player.transform.position.x, out plannedLanding))
                {
                    Vector2 aimDir = ((plannedLanding + Vector2.up * EliteLeapArrowLift) - (Vector2)transform.position).normalized;
                    BeginWindup(AttackMode.EliteLeapSlam, EliteLeapWindup, aimDir, TelegraphArrowEliteLeap); return;
                }
                if (chosen == AttackMode.EliteClawCombo || absDx <= EliteClawRangeX)
                { BeginWindup(AttackMode.EliteClawCombo, EliteClawWindup, Vector2.right * facing, TelegraphArrowEliteClaw); return; }
                BeginWindup(AttackMode.EliteCharge, EliteChargeWindup, Vector2.right * facing, TelegraphArrowEliteCharge); return;
            }
            float desiredDist = EliteClawRangeX * EliteApproachFactor;
            if (absDx > desiredDist)
            {
                bool moved = MoveOnGround(dir, EliteChaseSpeed * dt, LedgeSafeDrop, true);
                PlayClip(moved ? walk : idle, moved ? ChaseFps : IdleFps, true);
            }
            else PlayClip(idle, IdleFps, true);
        }

        private AttackMode ChooseEliteAttack(float absDx, float dy)
        {
            int roll = eliteCycle++;
            if (absDx <= EliteClawRangeX && dy < EliteClawMaxDy) return roll % 3 == 2 ? AttackMode.EliteLeapSlam : AttackMode.EliteClawCombo;
            if (absDx >= EliteChargeMinRange && absDx <= EliteChargeMaxRange) return roll % 2 == 0 ? AttackMode.EliteCharge : AttackMode.EliteLeapSlam;
            if (absDx >= EliteLeapMinRange && absDx <= EliteLeapMaxRange) return AttackMode.EliteLeapSlam;
            return AttackMode.EliteCharge;
        }

        private void BeginJump(Vector2 landing)
        {
            plannedLanding = landing;
            facing = landing.x >= transform.position.x ? 1f : -1f;
            SyncFacing();
            state = State.JumpWindup; stateTimer = JumpTelegraphTime; jumpReadyAt = Time.time + JumpCooldownTime;
            PlayClip(windup, StrikeFps, false, true);
            Vector2 origin = BodyCenter;
            Vector2 dir = ((landing + Vector2.up * JumpArrowAimLift) - origin).normalized;
            warning?.Arrow(origin, dir, TelegraphArrowJump);
        }

        private void TickJumpWindup(float dt)
        {
            stateTimer -= dt;
            if (stateTimer > 0f) return;
            warning?.Hide();
            LaunchBallisticJump(plannedLanding, JumpFlightTime, JumpArcMinLift);
            state = State.JumpAir;
            PlayClip(leap != null && leap.Length > 0 ? leap : walk, ChaseFps, true, true);
            PlasmaEffects.Burst(transform.position, DustColor, JumpDustRadius);
            CampaignAudio.Play("jump");
        }

        private void BeginWindup(AttackMode mode, float duration, Vector2 arrowDir, float arrowLen)
        {
            attackMode = mode; state = State.Windup; stateTimer = duration; hitThisAttack = false; comboSecondHit = false;
            SyncFacing();
            PlayClip(mode == AttackMode.DynamiteThrow && throwWindupClip != null ? throwWindupClip : windup, StrikeFps, false, true);
            float dir = SpriteFacing(facing);
            Vector2 arrowOrigin = mode == AttackMode.DynamiteThrow ? DynamiteHandOrigin()
                : mode == AttackMode.PickaxeUp ? BodyPoint(BodyHalfRatio, TopEdgeRatio)
                : mode == AttackMode.EliteLeapSlam ? BodyCenter
                : BodyFront(dir, TelegraphOriginPad, TorsoHeightRatio);
            Vector2 finalDir = (mode == AttackMode.PickaxeForward || mode == AttackMode.EliteCharge || mode == AttackMode.EliteClawCombo) ? Vector2.right * dir : arrowDir;
            warning?.Arrow(arrowOrigin, finalDir, arrowLen);
        }

        private void TickWindup(float dt, PlayerController player)
        {
            stateTimer -= dt;
            if (stateTimer > 0f) return;
            warning?.Hide();
            if (attackMode == AttackMode.EliteLeapSlam)
            {
                TryFindEliteLanding(player.transform.position.x, out plannedLanding);
                LaunchBallisticJump(plannedLanding, EliteLeapFlight, EliteLeapMinHeight);
                state = State.LeapAir;
                PlayClip(leap, StrikeFps, false, true);
                PlasmaEffects.Burst(transform.position, DustColor, EliteDustRadius);
                CampaignAudio.Play("jump");
                return;
            }
            state = State.Attack; hitThisAttack = false; dustClock = 0f;
            switch (attackMode)
            {
                case AttackMode.PickaxeForward:
                case AttackMode.PickaxeUp:
                    stateTimer = PickaxeStrikeDuration; PlayClip(strike, StrikeFps, false, true); CampaignAudio.Play("sword"); break;
                case AttackMode.DynamiteThrow:
                    stateTimer = DynamiterThrowDuration; PlayClip(throwClip, ThrowFps, false, true); ThrowDynamite(player); break;
                case AttackMode.EliteCharge:
                    stateTimer = EliteChargeDuration; PlayClip(walk, ChargeFps, true, true); CampaignAudio.Play("dash"); break;
                case AttackMode.EliteClawCombo:
                    stateTimer = EliteClawDuration; PlayClip(strike, StrikeFps, false, true); CampaignAudio.Play("sword"); break;
            }
        }

        private void TickAttack(float dt, PlayerController player)
        {
            stateTimer -= dt;
            float dir = SpriteFacing(facing);
            switch (attackMode)
            {
                case AttackMode.PickaxeForward:
                    MoveOnGround(dir, PickaxeLungeStep * dt, LedgeStrictDrop, true);
                    CheckMeleeHit(player, BodyFront(dir, PickaxeFwdReach, TorsoHeightRatio), PickaxeFwdSize);
                    if (stateTimer <= 0f) FinishAttack(PickaxeRecoverTime, PickaxeCooldown);
                    break;
                case AttackMode.PickaxeUp:
                    Vector2 upCenter = BodyFront(dir, PickaxeUpForwardPad, TopEdgeRatio) + Vector2.up * (PickaxeUpSize.y * PickaxeUpLiftRatio);
                    CheckMeleeHit(player, upCenter, PickaxeUpSize);
                    if (stateTimer <= 0f) FinishAttack(PickaxeRecoverTime, PickaxeCooldown);
                    break;
                case AttackMode.DynamiteThrow:
                    if (stateTimer <= 0f) FinishAttack(DynamiterRecoverTime, DynamiterCadence);
                    break;
                case AttackMode.EliteCharge:
                    bool moved = MoveOnGround(dir, EliteChargeSpeed * dt, LedgeStrictDrop, true);
                    dustClock += dt; if (dustClock >= EliteChargeDustInterval) { dustClock = 0f; PlasmaEffects.Burst(transform.position, DustColor, EliteDustRadius); }
                    CheckBodyAttackHit(player, EliteChargePadX, EliteChargePadY);
                    if (!moved || stateTimer <= 0f) { PlasmaEffects.Burst(transform.position, DustColor, EliteDustRadius); FinishAttack(EliteChargeRecover, EliteCooldown); }
                    break;
                case AttackMode.EliteClawCombo:
                    MoveOnGround(dir, EliteClawStepSpeed * dt, LedgeStrictDrop, true);
                    float reach = comboSecondHit ? EliteClaw2Reach : EliteClaw1Reach;
                    Vector2 sz = comboSecondHit ? EliteClaw2Size : EliteClaw1Size;
                    CheckMeleeHit(player, BodyFront(dir, reach, TorsoHeightRatio), sz);
                    if (stateTimer <= 0f)
                    {
                        if (!comboSecondHit)
                        {
                            comboSecondHit = true; state = State.ComboPause; stateTimer = EliteClawComboPause;
                            facing = player.transform.position.x < BodyCenter.x ? -1f : 1f;
                            SyncFacing();
                            PlayClip(windup, StrikeFps, false, true);
                            float nextDir = SpriteFacing(facing);
                            warning?.Arrow(BodyFront(nextDir, TelegraphOriginPad, TorsoHeightRatio), Vector2.right * nextDir, TelegraphArrowEliteClaw);
                        }
                        else FinishAttack(EliteClawRecover, EliteCooldown);
                    }
                    break;
            }
        }

        private void TickComboPause(float dt, float dx)
        {
            facing = dx < 0f ? -1f : 1f;
            stateTimer -= dt;
            if (stateTimer > 0f) return;
            SyncFacing();
            warning?.Hide();
            state = State.Attack; stateTimer = EliteClawDuration; hitThisAttack = false;
            PlayClip(strike, StrikeFps, false, true); CampaignAudio.Play("sword");
        }

        private void TickAirborne(float dt, bool isEliteSlam)
        {
            Vector3 prev = transform.position;
            jumpVel.y -= AirGravity * dt;
            float moveX = jumpVel.x * dt;
            if (Mathf.Abs(moveX) > SurfaceEpsilon && HasWallAhead(Mathf.Sign(moveX), Mathf.Abs(moveX))) { moveX = 0f; jumpVel.x = 0f; }
            float nextX = Mathf.Clamp(prev.x + moveX, originPos.x - ChaseLeash, originPos.x + ChaseLeash);
            float nextY = prev.y + jumpVel.y * dt;
            if (jumpVel.y <= 0f)
            {
                float sweep = Mathf.Max(AirLandMinSweep, prev.y - nextY + AirLandSweepPad);
                if (TryFindGround(nextX, prev.y, sweep, out float landY) && landY <= prev.y + AirLandToleranceAbove && landY >= nextY - AirLandToleranceBelow)
                {
                    transform.position = new Vector3(nextX, landY, prev.z);
                    jumpVel = Vector2.zero;
                    if (isEliteSlam) ExecuteEliteSlam();
                    else { PlasmaEffects.Burst(transform.position, DustColor, JumpDustRadius); CampaignAudio.Play("land"); state = alerted ? State.Chase : State.Patrol; }
                    return;
                }
            }
            transform.position = new Vector3(nextX, nextY, prev.z);
            if (nextY < originPos.y - VoidFallbackDrop) { transform.position = originPos; jumpVel = Vector2.zero; state = State.Patrol; alerted = false; }
        }

        private void ExecuteEliteSlam()
        {
            PlayClip(slam, StrikeFps, false, true);
            CampaignAudio.Play("land", false, true);
            PlasmaEffects.Burst(transform.position, DustColor, EliteSlamDustRadius);
            GameFeel.Shake(EliteSlamShakeAmplitude, EliteSlamShakeDuration);
            var player = Game.Player;
            if (player != null && OverlapsPlayerCircle(player, BodyCenter, EliteLeapSlamRadius))
                player.DamageQuarters(BodyCenter, AttackDamageQuarters, true);
            MinerShockwave.Spawn(transform.position, -1f, gameObject);
            MinerShockwave.Spawn(transform.position, 1f, gameObject);
            FinishAttack(EliteLeapRecover, EliteCooldown);
        }

        private void TickRecover(float dt) { stateTimer -= dt; if (stateTimer <= 0f) state = alerted ? State.Chase : State.Patrol; }

        private void FinishAttack(float recoverTime, float cooldown)
        {
            warning?.Hide();
            state = State.Recover; stateTimer = recoverTime;
            attackReadyAt = Time.time + cooldown;
            if (attackMode != AttackMode.EliteLeapSlam) PlayClip(idle, IdleFps, true);
        }

        private Vector2 DynamiteHandOrigin() => BodyFront(SpriteFacing(facing), DynamiterHandPadX, DynamiterHandHeightRatio);

        private void SyncFacing() { if (body != null) body.flipX = facing < 0f; BodyFit?.SyncNow(); }

        private void ThrowDynamite(PlayerController player)
        {
            Vector2 hand = DynamiteHandOrigin();
            var prb = player.GetComponent<Rigidbody2D>();
            Vector2 pVel = prb != null ? prb.linearVelocity : Vector2.zero;
            Vector2 arcVel = MinerDynamite.CalculateArcVelocity(hand, player.Center, pVel);
            MinerDynamite.Launch(dynamiteSprite, hand, arcVel, gameObject);
        }

        private void CheckMeleeHit(PlayerController player, Vector2 worldCenter, Vector2 size)
        {
            if (hitThisAttack || player == null) return;
            if (OverlapsPlayerBox(player, worldCenter, size))
            { hitThisAttack = true; player.DamageQuarters(BodyCenter, AttackDamageQuarters, true); }
        }

        private void CheckBodyAttackHit(PlayerController player, float padX, float padY)
        {
            if (hitThisAttack || player == null) return;
            if (OverlapsPlayerBody(player, padX, padY))
            { hitThisAttack = true; player.DamageQuarters(BodyCenter, AttackDamageQuarters, true); }
        }

        // ---------- Daño recibido y muerte ----------

        protected override void Hit(Vector2 origin) => Damage(origin, 1);
        public override void PlasmaHit(Vector2 origin, int damage) => Damage(origin, damage);

        private void Damage(Vector2 source, int amount)
        {
            if (Dead || Game?.CanPlay != true) return;
            health = Mathf.Max(0, health - amount);
            alerted = true; lostTimer = 0f;
            if (body != null) body.color = baseColor;
            hitFlashUntil = Time.unscaledTime + HitFlashDuration;
            GameFeel.Flash(Renderers, HitFlashDuration);
            Vector2 hitCenter = BodyCenter;
            float knockDir = Mathf.Sign(hitCenter.x - source.x);
            if (knockDir == 0f) knockDir = -SpriteFacing(facing);
            MoveOnGround(knockDir, kind == MinerKind.Elite ? KnockbackElite : KnockbackNormal, LedgeStrictDrop, true);
            PlasmaEffects.Burst(hitCenter, HitSparkColor, kind == MinerKind.Elite ? HitBurstRadiusElite : HitBurstRadiusNormal);
            if (Dead) { Die(); return; }
            // El élite tiene aplomo durante sus ataques (como los enemigos pesados de Hollow Knight); los normales retroceden
            if (kind != MinerKind.Elite && state != State.JumpAir)
            {
                warning?.Hide();
                state = State.Hurt; stateTimer = HurtStunNormal;
                PlayClip(hurt, HurtFps, true, true);
            }
        }

        private void Die()
        {
            retiring = true; deathClock = 0f; state = State.Dead; warning?.Hide();
            ActiveMiners.Remove(this);
            Vector2 deathCenter = BodyCenter;
            DisableCombatColliders();
            PlayClip(dead, DeadFps, false, true);
            CampaignAudio.Play("death", false, true);
            bool elite = kind == MinerKind.Elite;
            PlasmaEffects.Burst(deathCenter, HitSparkColor, elite ? DeathBurstRadiusElite : DeathBurstRadiusNormal);
            GameFeel.Shake(elite ? EliteDeathShakeAmplitude : DeathShakeAmplitude, elite ? EliteDeathShakeDuration : DeathShakeDuration);
            if (!string.IsNullOrWhiteSpace(persistentId) && Game?.Data?.defeated != null && !Game.Data.defeated.Contains(persistentId))
                Game.Data.defeated.Add(persistentId);
            if (elite) EnemyLoot.DropElite(deathCenter, lootId);
            else EnemyLoot.DropNormal(deathCenter, lootId);
        }

        public void Retire()
        {
            health = 0; warning?.Hide(); ActiveMiners.Remove(this);
            DisableCombatColliders();
            gameObject.SetActive(false);
        }

        private void TickDeathFade()
        {
            deathClock += Time.deltaTime;
            if (body != null && Time.unscaledTime >= hitFlashUntil)
            {
                Color c = baseColor; c.a = 1f - Mathf.Clamp01((deathClock - DeathFadeStart) / DeathFadeDuration); body.color = c;
            }
            if (deathClock >= DeathFadeStart + DeathFadeDuration) gameObject.SetActive(false);
        }

        // ---------- Coordinación y navegación sobre capa 3 ----------

        private bool HasAttackToken()
        {
            int busy = 0; Vector2 self = transform.position;
            for (int i = 0; i < ActiveMiners.Count; i++)
            {
                var other = ActiveMiners[i];
                if (other == null || other == this || other.Dead || !other.IsAttackingState) continue;
                if (Vector2.Distance(other.transform.position, self) < CoordinationRadius && ++busy >= MaxSimultaneousAttackers) return false;
            }
            return true;
        }

        private bool MoveOnGround(float dir, float step, float maxDrop, bool leashToOrigin)
        {
            if (step <= SurfaceEpsilon || HasWallAhead(dir, step)) return false;
            float nextX = transform.position.x + dir * step;
            if (leashToOrigin && Mathf.Abs(nextX - originPos.x) > ChaseLeash) return false;
            if (!TryFindGround(nextX + dir * LedgeProbeOffset, transform.position.y, maxDrop, out _)) return false;
            if (!TryFindGround(nextX, transform.position.y, maxDrop, out float groundY)) return false;
            transform.position = new Vector3(nextX, groundY, transform.position.z);
            return true;
        }

        private bool HasWallAhead(float dir, float dist)
        {
            float halfW = BodyFit != null && BodyFit.HasStableBodyFit ? Mathf.Max(BodyHalfWidth, StableBodyBounds.extents.x) : BodyHalfWidth;
            float castDist = halfW + dist;
            for (int i = 0; i < 2; i++)
            {
                Vector2 origin = (Vector2)transform.position + Vector2.up * (i == 0 ? WallProbeLowY : WallProbeHighY);
                foreach (var h in Physics2D.RaycastAll(origin, Vector2.right * dir, castDist, FloorLayerMask))
                    if (h.collider != null && !h.collider.isTrigger && !h.collider.usedByEffector && Mathf.Abs(h.normal.x) > WallNormalThreshold) return true;
            }
            return false;
        }

        private static bool TryFindGround(float x, float footY, float maxDrop, out float groundY)
        {
            groundY = footY; bool found = false; float best = float.NegativeInfinity;
            foreach (var h in Physics2D.RaycastAll(new Vector2(x, footY + StepUpAllowance), Vector2.down, StepUpAllowance + maxDrop, FloorLayerMask))
            {
                if (h.collider == null || h.collider.isTrigger || h.distance <= SurfaceEpsilon || h.normal.y < FloorNormalThreshold) continue;
                if (h.point.y > best) { best = h.point.y; found = true; }
            }
            if (found) groundY = best;
            return found;
        }

        private bool TryFindPlatformJump(float dir, out Vector2 landing)
        {
            landing = Vector2.zero;
            for (float d = PlatformProbeMinDist; d <= PlatformProbeMaxDist; d += PlatformProbeStep)
            {
                float probeX = transform.position.x + dir * d;
                if (Mathf.Abs(probeX - originPos.x) > ChaseLeash) break;
                foreach (var h in Physics2D.RaycastAll(new Vector2(probeX, transform.position.y + PlatformProbeTop), Vector2.down, PlatformProbeTop - PlatformMinRise, FloorLayerMask))
                {
                    if (h.collider == null || h.collider.isTrigger || h.distance <= SurfaceEpsilon || h.normal.y < FloorNormalThreshold) continue;
                    float rise = h.point.y - transform.position.y;
                    if (rise >= PlatformMinRise && rise <= PlatformJumpMaxDy) { landing = new Vector2(probeX, h.point.y); return true; }
                }
            }
            return false;
        }

        private bool TryFindGapJump(float dir, out Vector2 landing)
        {
            landing = Vector2.zero;
            for (float d = GapMinJumpDist; d <= GapMaxJumpDist; d += GapProbeStep)
            {
                float probeX = transform.position.x + dir * d;
                if (Mathf.Abs(probeX - originPos.x) > ChaseLeash) break;
                if (TryFindGround(probeX, transform.position.y + GapProbeHeadroom, GapProbeMaxDrop, out float gY)) { landing = new Vector2(probeX, gY); return true; }
            }
            return false;
        }

        private bool TryFindEliteLanding(float desiredX, out Vector2 landing)
        {
            float clampedX = Mathf.Clamp(desiredX, originPos.x - ChaseLeash, originPos.x + ChaseLeash);
            float dir = clampedX >= transform.position.x ? 1f : -1f;
            float dist = Mathf.Min(Mathf.Abs(clampedX - transform.position.x), EliteLeapMaxRange);
            float probeX = transform.position.x + dir * dist;
            if (TryFindGround(probeX, transform.position.y + EliteLandingHeadroom, EliteLandingMaxDrop, out float gY)) { landing = new Vector2(probeX, gY); return true; }
            landing = transform.position; return false;
        }

        private void LaunchBallisticJump(Vector2 landing, float flight, float minLift)
        {
            Vector2 start = transform.position;
            float peakY = Mathf.Max(start.y, landing.y) + minLift;
            float vy = Mathf.Sqrt(2f * AirGravity * Mathf.Max(JumpMinVerticalRise, peakY - start.y));
            float tUp = vy / AirGravity;
            float tDown = Mathf.Sqrt(2f * Mathf.Max(JumpMinFallSpan, peakY - landing.y) / AirGravity);
            float totalTime = Mathf.Max(flight * JumpMinTimeFactor, tUp + tDown);
            jumpVel = new Vector2((landing.x - start.x) / totalTime, vy);
        }

        private void UpdateBodyTint()
        {
            if (body == null || Time.unscaledTime < hitFlashUntil) return;
            bool telegraphing = state == State.Windup || state == State.JumpWindup || state == State.ComboPause;
            body.color = telegraphing && Mathf.FloorToInt(Time.time * TelegraphFlashHz) % 2 == 0 ? TelegraphTint : baseColor;
        }

        private void PlayClip(Sprite[] clip, float fps, bool repeat, bool restart = false)
        {
            if (frames != null && clip != null && clip.Length > 0) frames.Play(clip, fps, repeat, restart);
        }
    }
}
