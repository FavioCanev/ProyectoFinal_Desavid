using UnityEngine;

namespace JuanCapi
{
    public enum CapatazaAttack { Lunge, Dive, Throw }

    /// <summary>
    /// Una de Las Capatazas (inspirada en Sisters of Battle de Hollow Knight): entre ataques no está en la arena;
    /// aparece en un costado, avisa (destello + flecha), ataca y vuelve a saltar fuera. Ataques: embestida por el suelo,
    /// picado en diagonal desde lo alto de una pared y pico lanzado como bumerán. Recibe golpes de espada y plasma.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class CapatazaSister : SierraDamageTarget
    {
        public enum State { Seated, Hidden, Drop, Appear, Telegraph, Attack, Recover, Leave, RetreatPose, RetreatAscend, Kneel, Bow }

        [Header("Arte")]
        public SpriteRenderer body;
        public SpriteFrames frames;
        public Sprite[] guard, jump, lungeWindup, lunge, lungeStop, cling, diveWindup, dive, land, throwWindup, throwing, waitCatch, catching,
                        hurt, kneel, bow, retreat, spin, dust, spark, trail;

        // Límites de la arena compacta (contrato: muros en x=172 y x=196, suelo y=0)
        public const float ArenaWallLeftX = 172f;        // Posición del muro izquierdo físico de la arena
        public const float ArenaWallRightX = 196f;       // Posición del muro derecho físico de la arena
        public const float DefaultLeftX = 173.5f;        // Límite izquierdo jugable de ataques con margen respecto al muro x=172
        public const float DefaultRightX = 194.5f;       // Límite derecho jugable de ataques con margen respecto al muro x=196
        public const int NoPreviousAttack = -1;          // Marca que la hermana aún no ejecutó ningún ataque previo
        private const float DefaultFloorY = 0f;          // Altura del suelo base de la arena
        private const float DefaultWallTopY = 6.2f;      // Altura superior de pared para iniciar el picado diagonal
        private const int DefaultMaxHealth = 12;         // Salud base por defecto si no se sobreescribe en escena

        [Header("Arena")]
        public float leftX = DefaultLeftX, rightX = DefaultRightX, floorY = DefaultFloorY, wallTopY = DefaultWallTopY;
        public int maxHealth = DefaultMaxHealth;

        // Constantes de combate, hitboxes y avisos
        private const float HitBurstRadius = 0.5f;       // Radio de chispas de plasma al recibir un golpe
        private const float DeathBurstRadius = 1.4f;     // Radio del estallido al ser derrotada o retirarse en fase 1
        private const float TelegraphOriginPad = 0.12f;  // Separación desde el contorno visible para iniciar la flecha de aviso
        private const float LungeTelegraphLength = 6f;   // Largo de la flecha de aviso en la embestida por el suelo
        private const float DiveTelegraphLength = 5f;    // Largo de la flecha de aviso en el picado diagonal
        private const float ThrowTelegraphLength = 5f;   // Largo de la flecha de aviso al preparar el lanzamiento del pico
        private const float ThrowOriginPadX = 0.25f;     // Separación frontal desde el cuerpo visible al soltar el pico bumerán
        private const float ThrowHeightRatio = 0.62f;    // Altura relativa de la mano sobre el cuerpo al lanzar el pico
        private const float ThrowEdgeInset = 0.5f;       // Desplazamiento hacia dentro al pararse a lanzar el pico
        private const float DiveEdgeMargin = 2f;         // Margen interior desde las paredes al fijar el objetivo del picado para dejar hueco
        private const float KneelEdgeMargin = 1f;        // Margen desde los límites laterales al arrodillarse
        private const float PickaxeWallMargin = 0.8f;    // Margen respecto a muros 172/196 para que el pico nunca salga de la arena
        private const float LungeHitPadX = 0.22f;        // Margen horizontal extra por alcance del pico en embestida
        private const float LungeHitPadY = 0.08f;        // Margen vertical extra ligero en embestida
        private const float DiveHitPadX = 0.18f;         // Margen horizontal extra durante el picado
        private const float DiveHitPadY = 0.15f;         // Margen vertical extra por la punta del pico durante el picado
        private const int AttackDamageQuarters = 4;      // Daño de 1 corazón completo (4 cuartos) en ataques directos
        private const int SwordDamageAmount = 1;         // Daño base de un golpe de espada de Juan
        private const int CheatKillDamageThreshold = 500; // Umbral de daño masivo del truco KillBosses (999) para derrotar en cualquier estado

        // Tiempos y velocidades base (estilo Sisters of Battle / Mantis Lords de Hollow Knight)
        public const float AppearDuration = 0.15f;       // Aparición rápida en la arena antes de avisar (~0.15 s)
        public const float LungeTelegraphTime = 0.35f;   // Aviso de la embestida por el suelo (~0.35 s)
        public const float DiveTelegraphTime = 0.4f;     // Aviso del picado aferrada a la pared (~0.4 s)
        public const float ThrowTelegraphTime = 0.35f;   // Aviso del lanzamiento del pico (~0.35 s)
        public const float LungeSpeed = 23f;             // Velocidad horizontal base de embestida (u/s)
        public const float DiveSpeed = 27f;              // Velocidad base de caída en picado (u/s)
        public const float RecoverDuration = 0.25f;      // Pausa base de recuperación tras el ataque (~0.25 s)
        public const float LeaveDuration = 0.15f;        // Duración base del salto de salida de la arena (~0.15 s)
        public const float LeaveSpeed = 48f;             // Impulso vertical base para salir de la pantalla
        private const float MinTelegraphTime = 0.22f;    // Piso mínimo de aviso al enfurecerse para mantener lectura justa estilo Hollow Knight
        private const float ThrowSafetyTimeout = 3f;     // Tope de seguridad por si el pico no vuelve a la mano
        private const float BaseMultiplier = 1f;         // Multiplicador neutro de velocidad y pausas
        private const float MinMultiplier = 0.35f;       // Límite inferior seguro para multiplicadores de velocidad/pausa

        // Tiempos de caída desde palco, retirada de fase 1 y reverencia
        private const float DropHorizontalTime = 0.9f;   // Tiempo de arco horizontal al bajar desde el palco a la arena
        private const float DropInitialUpVelocity = 4f;  // Impulso inicial hacia arriba al saltar fuera del palco
        private const float DropGravity = 22f;           // Gravedad del descenso desde el palco hasta el suelo
        private const float DropSafetyTimeout = 2f;      // Límite de seguridad para concluir la caída desde el palco
        private const float DropGuardDuration = 0.75f;   // Guardia breve al aterrizar antes de iniciar la secuencia de ataques
        private const float Phase1RetreatPoseDuration = 0.75f; // Pose de retirada en el suelo al llegar a 0 vida en fase 1
        private const float RetreatAscendSpeed = 24f;    // Velocidad de ascenso de regreso a su palco al retirarse en fase 1
        private const float RetreatAscendTimeout = 0.85f; // Tope de seguridad del ascenso hacia el palco
        private const float SeatArrivalDistance = 0.2f;  // Distancia mínima al palco para completar la subida
        private const float BowDuration = 1.4f;          // Duración de la reverencia final antes de retirarse

        // GameFeel y realimentación visual (sin números mágicos)
        private const float HitImpactHitstop = 0.035f;   // Breve pausa de impacto al golpear a una hermana (estilo Hollow Knight)
        private const float DeathHitstop = 0.085f;       // Pausa de impacto mayor al derrotar o forzar la retirada de una hermana
        private const float DiveLandShakeAmplitude = 0.05f; // Temblor sutil al caer en picado sobre el suelo
        private const float DiveLandShakeDuration = 0.08f; // Duración del temblor al aterrizar el picado
        private const float HurtTintDuration = 0.12f;    // Duración del tinte cálido de daño sobre el sprite
        private const float TelegraphBlinkRate = 16f;    // Frecuencia del parpadeo rojo durante el aviso de ataque
        private static readonly Color HurtTintColor = new Color(1f, 0.55f, 0.5f); // Tinte de impacto recibido
        private static readonly Color TelegraphBlinkColor = new Color(1f, 0.45f, 0.35f); // Destello rojo intermitente del aviso
        private static readonly Color HitSparkColor = new Color(1f, 0.8f, 0.4f); // Color cálido de chispas al recibir daño o caer

        // Frecuencias de animación y escalas de efectos
        private const float GuardFps = 8f;               // Cuadros por segundo de la pose de guardia
        private const float JumpFps = 10f;               // Cuadros por segundo al saltar desde el palco
        private const float WindupFps = 14f;             // Cuadros por segundo de preparación de embestida y lanzamiento
        private const float ClingFps = 8f;               // Cuadros por segundo aferrada a la pared antes del picado
        private const float AttackFps = 15f;             // Cuadros por segundo de embestida y picado activos
        private const float StopLandFps = 12f;           // Cuadros por segundo de frenado, aterrizaje y captura del pico
        private const float WaitCatchFps = 8f;           // Cuadros por segundo esperando el regreso del pico
        private const float KneelFps = 6f;               // Cuadros por segundo de la pose de rodillas / retirada
        private const float BowFps = 5f;                 // Cuadros por segundo de la reverencia final
        private const float LeaveFps = 18f;              // Cuadros por segundo del salto rápido de salida o subida al palco
        private const float DustDropFps = 14f;           // Cuadros por segundo del polvo al caer desde el palco
        private const float DustImpactFps = 16f;         // Cuadros por segundo del polvo al frenar o aterrizar un ataque
        private const float SparkFps = 16f;              // Cuadros por segundo de las chispas al recibir golpe
        private const float TrailFps = 18f;              // Cuadros por segundo de la estela al embestir
        private const float DropDustScale = 0.5f;        // Escala del polvo al aterrizar desde el palco
        private const float ImpactDustScale = 0.25f;     // Escala del polvo en frenado de embestida o aterrizaje de picado
        private const float SparkScale = 0.4f;           // Escala del efecto de chispa por golpe
        private const float TrailScale = 0.4f;           // Escala de la estela de embestida

        public State Current { get; private set; } = State.Seated;
        public int Health { get; private set; }
        public bool RetreatingFromPhase1 { get; private set; }
        public bool Defeated => !RetreatingFromPhase1 && Health <= 0;
        public bool ReadyAtCageAfterRetreat => RetreatingFromPhase1 && Current == State.Seated;
        public bool Busy => Current == State.Drop || Current == State.Appear || Current == State.Telegraph || Current == State.Attack || Current == State.Recover || Current == State.Leave;
        public bool OccupyingAttack => Current == State.Appear || Current == State.Telegraph || Current == State.Attack || Current == State.Recover;
        public CapatazaAttack CurrentAttack => attack;
        public int LastAttackIndex => lastAttackIndex;

        private CapatazaAttack attack;
        private int lastAttackIndex = NoPreviousAttack;
        private float side, until, flashUntil, speedMultiplier = BaseMultiplier, pauseMultiplier = BaseMultiplier;
        private Vector2 diveTarget, velocity;
        private Vector3 retreatSeatTarget;
        private bool hitThisAttack, retreatOnZeroHealth;
        private AttackTelegraph warning;
        private CapatazaPickaxe pickaxe;
        private BoxCollider2D box;
        private GameRuntime Game => GameRuntime.Instance;

        private void Awake()
        {
            box = GetComponent<BoxCollider2D>();
            warning = AttackTelegraph.Create(transform);
            EnsureBodyFit(body, true);
            EnforceArenaBounds();
            Health = maxHealth;
            retreatSeatTarget = transform.position;
            Hide();
        }

        private void EnforceArenaBounds()
        {
            leftX = Mathf.Clamp(leftX, DefaultLeftX, DefaultRightX);
            rightX = Mathf.Clamp(rightX, DefaultLeftX, DefaultRightX);
            if (rightX <= leftX) { leftX = DefaultLeftX; rightX = DefaultRightX; }
        }

        // ---------- Órdenes del controlador ----------

        public void ResetForEncounter(Vector3 homeSeat)
        {
            EnforceArenaBounds();
            retreatSeatTarget = homeSeat;
            Health = maxHealth;
            retreatOnZeroHealth = false;
            RetreatingFromPhase1 = false;
            lastAttackIndex = NoPreviousAttack;
            speedMultiplier = BaseMultiplier;
            pauseMultiplier = BaseMultiplier;
            velocity = Vector2.zero;
            if (pickaxe != null) Destroy(pickaxe.gameObject);
            gameObject.SetActive(true);
            transform.position = homeSeat;
            Current = State.Seated;
            if (body != null) body.enabled = false;
            if (box != null) box.enabled = false;
            warning?.Hide();
        }

        public void PrepareForPhase1(Vector3 homeSeat)
        {
            retreatSeatTarget = homeSeat;
            Health = maxHealth;
            retreatOnZeroHealth = true;
            RetreatingFromPhase1 = false;
            lastAttackIndex = NoPreviousAttack;
            speedMultiplier = BaseMultiplier;
            pauseMultiplier = BaseMultiplier;
        }

        public void PrepareForPhase2()
        {
            gameObject.SetActive(true);
            Health = maxHealth;
            retreatOnZeroHealth = false;
            RetreatingFromPhase1 = false;
            lastAttackIndex = NoPreviousAttack;
            speedMultiplier = BaseMultiplier;
            pauseMultiplier = BaseMultiplier;
        }

        public void RestoreForPhase2()
        {
            if (pickaxe != null) Destroy(pickaxe.gameObject);
            PrepareForPhase2();
            Hide();
        }

        public void SetAggression(float speedMult, float pauseMult)
        {
            speedMultiplier = Mathf.Max(MinMultiplier, speedMult);
            pauseMultiplier = Mathf.Max(MinMultiplier, pauseMult);
        }

        public void ForceDefeat()
        {
            retreatOnZeroHealth = false;
            RetreatingFromPhase1 = false;
            Health = 0;
            Kneel();
        }

        /// <summary>Salta desde su palco hasta el suelo de la arena (presentación o fase 2).</summary>
        public void DropFrom(Vector3 seat, float landX)
        {
            EnforceArenaBounds();
            float clampedLandX = Mathf.Clamp(landX, leftX, rightX);
            gameObject.SetActive(true);
            transform.position = seat;
            side = clampedLandX < seat.x ? 1f : -1f;
            Show(true);
            Current = State.Drop;
            velocity = new Vector2((clampedLandX - seat.x) / DropHorizontalTime, DropInitialUpVelocity);
            frames.Play(jump, JumpFps, false, true);
            until = Time.time + DropSafetyTimeout;
        }

        public void Begin(CapatazaAttack next, float preferredSide, float speedMult = BaseMultiplier, float pauseMult = BaseMultiplier)
        {
            EnforceArenaBounds();
            attack = next;
            lastAttackIndex = (int)next;
            side = preferredSide < 0f ? -1f : 1f;
            SetAggression(speedMult, pauseMult);
            hitThisAttack = false;
            velocity = Vector2.zero;
            Show(true);
            switch (attack)
            {
                case CapatazaAttack.Lunge:
                    Place(new Vector2(side < 0f ? leftX : rightX, floorY));
                    frames.Play(lungeWindup, WindupFps * speedMultiplier, false, true);
                    break;
                case CapatazaAttack.Dive:
                    Place(new Vector2(side < 0f ? leftX : rightX, wallTopY));
                    frames.Play(cling, ClingFps, true, true);
                    diveTarget = ComputeDiveTarget();
                    break;
                case CapatazaAttack.Throw:
                    Place(new Vector2(side < 0f ? leftX + ThrowEdgeInset : rightX - ThrowEdgeInset, floorY));
                    frames.Play(throwWindup, WindupFps * speedMultiplier, false, true);
                    break;
            }
            Current = State.Appear;
            until = Time.time + AppearDuration * pauseMultiplier;
        }

        private Vector2 ComputeDiveTarget()
        {
            float px = Game?.Player != null ? Game.Player.transform.position.x : (leftX + rightX) * BodyHalfRatio;
            return new Vector2(Mathf.Clamp(px, leftX + DiveEdgeMargin, rightX - DiveEdgeMargin), floorY);
        }

        private void StartTelegraph()
        {
            switch (attack)
            {
                case CapatazaAttack.Lunge:
                    Telegraph(Mathf.Max(MinTelegraphTime, LungeTelegraphTime * pauseMultiplier));
                    float lungeDir = SpriteFacing(-side);
                    warning.Arrow(BodyFront(lungeDir, TelegraphOriginPad, BodyHalfRatio), Vector2.right * lungeDir, LungeTelegraphLength);
                    break;
                case CapatazaAttack.Dive:
                    diveTarget = ComputeDiveTarget();
                    Telegraph(Mathf.Max(MinTelegraphTime, DiveTelegraphTime * pauseMultiplier));
                    Vector2 diveVec = diveTarget - BodyCenter;
                    warning.Arrow(BodyEdge(diveVec, TelegraphOriginPad), diveVec, DiveTelegraphLength);
                    break;
                case CapatazaAttack.Throw:
                    Telegraph(Mathf.Max(MinTelegraphTime, ThrowTelegraphTime * pauseMultiplier));
                    float throwDir = SpriteFacing(-side);
                    warning.Arrow(BodyFront(throwDir, TelegraphOriginPad, ThrowHeightRatio), Vector2.right * throwDir, ThrowTelegraphLength);
                    break;
            }
        }

        /// <summary>Vencida en fase 2: queda de rodillas hasta retirarse o hacer la reverencia.</summary>
        public void Kneel()
        {
            gameObject.SetActive(true);
            Show(true);
            Current = State.Kneel;
            box.enabled = false;
            warning.Hide();
            velocity = Vector2.zero;
            if (pickaxe != null) Destroy(pickaxe.gameObject);
            Place(new Vector2(Mathf.Clamp(transform.position.x, leftX + KneelEdgeMargin, rightX - KneelEdgeMargin), floorY));
            frames.Play(kneel, KneelFps, false, true);
        }

        public void Bow() { Current = State.Bow; frames.Play(bow, BowFps, false, true); until = Time.time + BowDuration; }

        /// <summary>Sale de la arena saltando hacia arriba (entre ataques o al ser vencida).</summary>
        public void LeaveNow()
        {
            Current = State.Leave;
            box.enabled = false;
            warning.Hide();
            frames.Play(retreat, LeaveFps * speedMultiplier, false, true);
            velocity = new Vector2(0f, LeaveSpeed * speedMultiplier);
            until = Time.time + LeaveDuration / speedMultiplier;
        }

        private void BeginPhase1Retreat(Vector2 hitCenter)
        {
            retreatOnZeroHealth = false;
            RetreatingFromPhase1 = true;
            Current = State.RetreatPose;
            Show(true);
            box.enabled = false;
            warning.Hide();
            velocity = Vector2.zero;
            if (pickaxe != null) Destroy(pickaxe.gameObject);
            Place(new Vector2(Mathf.Clamp(transform.position.x, leftX + KneelEdgeMargin, rightX - KneelEdgeMargin), floorY));
            frames.Play(kneel, KneelFps, false, true);
            until = Time.time + Phase1RetreatPoseDuration;
            PlasmaEffects.Burst(hitCenter, HitSparkColor, DeathBurstRadius);
            GameFeel.Hitstop(DeathHitstop);
            GameFeel.Shake(DeathShakeAmplitude, DeathShakeDuration);
        }

        // ---------- Comportamiento ----------

        private void Update()
        {
            if (Game?.CanPlay != true) return;
            bool canContact = !Defeated && !RetreatingFromPhase1 && body != null && body.enabled && Current != State.Hidden && Current != State.Seated
                && Current != State.Kneel && Current != State.Bow && Current != State.Leave && Current != State.RetreatPose && Current != State.RetreatAscend;
            if (canContact) TryContactDamage(Game.Player);
            body.color = Time.time < flashUntil ? HurtTintColor : Color.white;
            switch (Current)
            {
                case State.Drop: TickDrop(); break;
                case State.Appear: if (Time.time >= until) StartTelegraph(); break;
                case State.Telegraph:
                    if (Mathf.FloorToInt(Time.time * TelegraphBlinkRate) % 2 == 0) body.color = TelegraphBlinkColor;
                    if (Time.time >= until) StartAttack();
                    break;
                case State.Attack: TickAttack(); break;
                case State.Recover: if (Time.time >= until) LeaveNow(); break;
                case State.Leave:
                    transform.position += (Vector3)velocity * Time.deltaTime;
                    if (Time.time >= until) Hide();
                    break;
                case State.RetreatPose:
                    if (Time.time >= until)
                    {
                        Current = State.RetreatAscend;
                        frames.Play(retreat, LeaveFps, false, true);
                        CampaignAudio.Play("dash");
                        until = Time.time + RetreatAscendTimeout;
                    }
                    break;
                case State.RetreatAscend:
                    transform.position = Vector3.MoveTowards(transform.position, retreatSeatTarget, RetreatAscendSpeed * Time.deltaTime);
                    if (Vector3.Distance(transform.position, retreatSeatTarget) <= SeatArrivalDistance || Time.time >= until)
                    {
                        transform.position = retreatSeatTarget;
                        Hide();
                    }
                    break;
                case State.Bow: if (Time.time >= until) LeaveNow(); break;
            }
        }

        private void TickDrop()
        {
            velocity.y -= DropGravity * Time.deltaTime;
            Vector3 nextPos = transform.position + (Vector3)velocity * Time.deltaTime;
            nextPos.x = Mathf.Clamp(nextPos.x, leftX, rightX);
            transform.position = nextPos;
            if ((transform.position.y <= floorY && velocity.y < 0f) || Time.time >= until)
            {
                Place(new Vector2(Mathf.Clamp(transform.position.x, leftX, rightX), floorY));
                SpriteFrames.OneShot(dust, transform.position, DustDropFps, DropDustScale);
                CampaignAudio.Play("land");
                frames.Play(guard, GuardFps, true, true);
                Current = State.Recover;
                until = Time.time + DropGuardDuration;
                velocity = Vector2.zero;
                box.enabled = true;
            }
        }

        private void StartAttack()
        {
            warning.Hide();
            Current = State.Attack;
            float dir = SpriteFacing(-side);
            switch (attack)
            {
                case CapatazaAttack.Lunge:
                    frames.Play(lunge, AttackFps * speedMultiplier, true, true);
                    velocity = Vector2.right * dir * (LungeSpeed * speedMultiplier);
                    CampaignAudio.Play("dash");
                    SpriteFrames.OneShot(trail, BodyCenter, TrailFps, TrailScale, dir < 0f);
                    break;
                case CapatazaAttack.Dive:
                    frames.Play(dive, AttackFps * speedMultiplier, true, true);
                    velocity = (diveTarget - (Vector2)transform.position).normalized * (DiveSpeed * speedMultiplier);
                    CampaignAudio.Play("dash");
                    break;
                case CapatazaAttack.Throw:
                    frames.Play(throwing, WindupFps * speedMultiplier, false, true);
                    pickaxe = CapatazaPickaxe.Throw(spin, BodyFront(dir, ThrowOriginPadX, ThrowHeightRatio), dir, transform, speedMultiplier, ArenaWallLeftX + PickaxeWallMargin, ArenaWallRightX - PickaxeWallMargin);
                    CampaignAudio.Play("sword");
                    until = Time.time + ThrowSafetyTimeout;
                    break;
            }
        }

        private void TickAttack()
        {
            switch (attack)
            {
                case CapatazaAttack.Lunge:
                    transform.position += (Vector3)velocity * Time.deltaTime;
                    TouchPlayer(LungeHitPadX, LungeHitPadY);
                    if ((velocity.x > 0f && transform.position.x >= rightX) || (velocity.x < 0f && transform.position.x <= leftX))
                    {
                        Place(new Vector2(Mathf.Clamp(transform.position.x, leftX, rightX), floorY));
                        frames.Play(lungeStop, StopLandFps * speedMultiplier, false, true);
                        SpriteFrames.OneShot(dust, transform.position, DustImpactFps, ImpactDustScale);
                        Recover(RecoverDuration * pauseMultiplier);
                    }
                    break;
                case CapatazaAttack.Dive:
                    Vector3 divePos = transform.position + (Vector3)velocity * Time.deltaTime;
                    divePos.x = Mathf.Clamp(divePos.x, leftX, rightX);
                    transform.position = divePos;
                    TouchPlayer(DiveHitPadX, DiveHitPadY);
                    if (transform.position.y <= floorY)
                    {
                        Place(new Vector2(Mathf.Clamp(transform.position.x, leftX, rightX), floorY));
                        frames.Play(land, StopLandFps * speedMultiplier, false, true);
                        SpriteFrames.OneShot(dust, transform.position, DustImpactFps, ImpactDustScale);
                        CampaignAudio.Play("land");
                        GameFeel.Shake(DiveLandShakeAmplitude, DiveLandShakeDuration);
                        Recover(RecoverDuration * pauseMultiplier);
                    }
                    break;
                case CapatazaAttack.Throw:
                    if (frames.Finished && pickaxe != null) frames.Play(waitCatch, WaitCatchFps, true);
                    if (pickaxe == null || Time.time >= until)
                    {
                        frames.Play(catching, StopLandFps * speedMultiplier, false, true);
                        Recover(RecoverDuration * pauseMultiplier);
                    }
                    break;
            }
        }

        private void Recover(float seconds) { Current = State.Recover; until = Time.time + seconds; velocity = Vector2.zero; }

        private void TouchPlayer(float padX, float padY)
        {
            if (hitThisAttack) return;
            if (OverlapsPlayerBody(Game.Player, padX, padY))
            {
                hitThisAttack = true;
                Game.Player.DamageQuarters(BodyCenter, AttackDamageQuarters, true);
            }
        }

        // ---------- Daño recibido ----------

        protected override void Hit(Vector2 origin) => Damage(SwordDamageAmount);
        public override void PlasmaHit(Vector2 origin, int damage) => Damage(damage);

        private void Damage(int amount)
        {
            bool cheatKill = amount >= CheatKillDamageThreshold;
            if (Game?.CanPlay != true) return;
            if (!cheatKill && (Defeated || RetreatingFromPhase1 || !box.enabled)) return;
            if (cheatKill && Defeated) return;
            Health = Mathf.Max(0, Health - amount);
            flashUntil = Time.time + HurtTintDuration;
            GameFeel.Flash(Renderers, HitFlashDuration);
            Vector2 hitCenter = BodyCenter;
            SpriteFrames.OneShot(spark, hitCenter, SparkFps, SparkScale);
            PlasmaEffects.Burst(hitCenter, HitSparkColor, HitBurstRadius);
            if (Health > 0) { GameFeel.Hitstop(HitImpactHitstop); return; }
            if (retreatOnZeroHealth && !cheatKill) { BeginPhase1Retreat(hitCenter); return; }
            retreatOnZeroHealth = false;
            RetreatingFromPhase1 = false;
            Kneel();
            PlasmaEffects.Burst(hitCenter, HitSparkColor, DeathBurstRadius);
            GameFeel.Hitstop(DeathHitstop);
            GameFeel.Shake(DeathShakeAmplitude, DeathShakeDuration);
        }

        // ---------- Utilidades ----------

        private void Telegraph(float seconds)
        {
            Current = State.Telegraph;
            until = Time.time + seconds;
            body.flipX = side > 0f;   // el dibujo mira a la derecha; desde la pared derecha mira a la izquierda
            BodyFit?.SyncNow();
        }

        private void Place(Vector2 p) => transform.position = new Vector3(p.x, p.y, transform.position.z);

        private void Show(bool visible)
        {
            body.enabled = visible;
            box.enabled = visible && !Defeated && !RetreatingFromPhase1;
            body.flipX = side > 0f;
            if (visible) BodyFit?.SyncNow();
        }

        private void Hide()
        {
            Current = Defeated ? State.Kneel : (RetreatingFromPhase1 ? State.Seated : State.Hidden);
            body.enabled = false;
            box.enabled = false;
            warning?.Hide();
            if (Defeated) gameObject.SetActive(false);
        }
    }
}
