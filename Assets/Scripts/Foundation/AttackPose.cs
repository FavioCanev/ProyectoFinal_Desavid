using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Animación procedural reutilizable de ataque sobre el transform del sprite (nunca sobre el collider sólido):
    /// anticipación (squash + retroceso + temblor + destello breve), golpe (stretch + impulso o retroceso a distancia) y recuperación.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class AttackPose : MonoBehaviour
    {
        private enum Phase { Idle, Anticipate, Strike, Recover }

        private const float MinPhaseDuration = 0.05f; // Duración mínima segura para evitar divisiones por cero en fases muy breves
        private const float DefaultRecoverDuration = 0.18f; // Duración por defecto de retorno a la pose neutra al terminar un golpe
        private const float AnticipateFlashDuration = 0.07f; // Destello blanco breve al iniciar el aviso estilo Hollow Knight
        private const float AnticipatePullback = 0.18f; // Retroceso del sprite en dirección opuesta al ataque durante el aviso
        private const float AnticipateCrouch = 0.07f; // Ligero agachado vertical del sprite durante el aviso
        private const float AnticipateSquashX = 0.14f; // Ensanchamiento horizontal (squash) al cargar el golpe
        private const float AnticipateSquashY = 0.16f; // Compresión vertical (squash) al cargar el golpe
        private const float AnticipateTiltDeg = 10f; // Inclinación hacia atrás en grados durante la anticipación
        private const float JitterFrequency = 52f; // Frecuencia del temblor sutil de tensión en el aviso
        private const float JitterAmplitude = 0.035f; // Amplitud del temblor sutil de tensión en el aviso
        private const float StrikeLungeOffset = 0.28f; // Desplazamiento frontal del sprite al lanzar el golpe cuerpo a cuerpo
        private const float StrikeStretchX = 0.22f; // Estiramiento horizontal (stretch) al impactar cuerpo a cuerpo
        private const float StrikeStretchY = 0.14f; // Estrechamiento vertical (stretch) al impactar cuerpo a cuerpo
        private const float StrikeTiltDeg = 14f; // Inclinación frontal en grados durante el golpe cuerpo a cuerpo
        private const float RecoilOffset = 0.22f; // Retroceso del cuerpo al disparar o lanzar un proyectil
        private const float RecoilSquashX = 0.15f; // Compresión horizontal del cuerpo por retroceso de disparo
        private const float RecoilStretchY = 0.14f; // Estiramiento vertical compensatorio por retroceso de disparo
        private const float RecoilTiltDeg = 12f; // Inclinación hacia atrás por retroceso de disparo
        private const float StrikePeakRatio = 0.25f; // Fracción inicial del golpe donde alcanza su máxima extensión
        private const float StrikeDecayWeight = 0.35f; // Suavizado parcial tras el pico del golpe antes de recuperar
        private const float DirectionEpsilonSq = 0.0001f; // Umbral cuadrático mínimo para normalizar la dirección del ataque

        private SpriteRenderer target;
        private Transform targetTransform;
        private AnimatedActor hostActor;
        private SpriteRenderer[] renderers;
        private Vector3 baseLocalPos, baseScale;
        private Quaternion baseRotation;
        private bool canTransform;

        private Phase phase;
        private Vector2 attackDir = Vector2.right;
        private bool isRanged;
        private float elapsed, duration;
        private Vector2 curOffset, fromOffset;
        private Vector3 curScale = Vector3.one, fromScale = Vector3.one;
        private float curAngle, fromAngle;

        public static AttackPose Attach(GameObject host, SpriteRenderer spriteRenderer)
        {
            if (host == null) return null;
            var pose = host.GetComponent<AttackPose>();
            if (pose == null) pose = host.AddComponent<AttackPose>();
            pose.Bind(spriteRenderer);
            return pose;
        }

        public void Bind(SpriteRenderer spriteRenderer)
        {
            target = spriteRenderer;
            targetTransform = spriteRenderer != null ? spriteRenderer.transform : null;
            hostActor = GetComponent<AnimatedActor>();
            if (hostActor == null) hostActor = GetComponentInChildren<AnimatedActor>();
            renderers = spriteRenderer != null ? new[] { spriteRenderer } : GetComponentsInChildren<SpriteRenderer>();
            canTransform = targetTransform != null && targetTransform != transform;
            if (!canTransform) return;
            baseLocalPos = targetTransform.localPosition;
            baseScale = targetTransform.localScale;
            baseRotation = targetTransform.localRotation;
        }

        public void Anticipate(Vector2 direction, float seconds)
        {
            attackDir = NormalizeDir(direction);
            phase = Phase.Anticipate; elapsed = 0f; duration = Mathf.Max(MinPhaseDuration, seconds); isRanged = false;
            if (renderers != null && renderers.Length > 0) GameFeel.Flash(renderers, AnticipateFlashDuration);
        }

        public void Strike(Vector2 direction, float seconds, bool ranged = false)
        {
            attackDir = NormalizeDir(direction);
            phase = Phase.Strike; elapsed = 0f; duration = Mathf.Max(MinPhaseDuration, seconds); isRanged = ranged;
        }

        public void Recover(float seconds)
        {
            if (phase == Phase.Idle) return;
            fromOffset = curOffset; fromScale = curScale; fromAngle = curAngle;
            phase = Phase.Recover; elapsed = 0f; duration = Mathf.Max(MinPhaseDuration, seconds);
        }

        public void Cancel()
        {
            phase = Phase.Idle; curOffset = Vector2.zero; curScale = Vector3.one; curAngle = 0f;
            ApplyNeutral();
        }

        private void LateUpdate()
        {
            if (!canTransform || target == null) return;
            if (phase == Phase.Idle) return;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (phase == Phase.Anticipate)
            {
                float ease = Mathf.SmoothStep(0f, 1f, t);
                float jitter = Mathf.Sin(Time.time * JitterFrequency) * JitterAmplitude * t;
                curOffset = -attackDir * (AnticipatePullback * ease) + Vector2.down * (AnticipateCrouch * ease) + new Vector2(jitter, 0f);
                curScale = new Vector3(1f + AnticipateSquashX * ease, 1f - AnticipateSquashY * ease, 1f);
                curAngle = attackDir.x * AnticipateTiltDeg * ease;
            }
            else if (phase == Phase.Strike)
            {
                float peak = t < StrikePeakRatio ? t / StrikePeakRatio : 1f - ((t - StrikePeakRatio) / (1f - StrikePeakRatio)) * StrikeDecayWeight;
                if (isRanged)
                {
                    curOffset = -attackDir * (RecoilOffset * peak);
                    curScale = new Vector3(1f - RecoilSquashX * peak, 1f + RecoilStretchY * peak, 1f);
                    curAngle = attackDir.x * RecoilTiltDeg * peak;
                }
                else
                {
                    curOffset = attackDir * (StrikeLungeOffset * peak);
                    curScale = new Vector3(1f + StrikeStretchX * peak, 1f - StrikeStretchY * peak, 1f);
                    curAngle = -attackDir.x * StrikeTiltDeg * peak;
                }
                if (elapsed >= duration) Recover(DefaultRecoverDuration);
            }
            else if (phase == Phase.Recover)
            {
                float ease = Mathf.SmoothStep(0f, 1f, t);
                curOffset = Vector2.Lerp(fromOffset, Vector2.zero, ease);
                curScale = Vector3.Lerp(fromScale, Vector3.one, ease);
                curAngle = Mathf.Lerp(fromAngle, 0f, ease);
                if (elapsed >= duration) { Cancel(); return; }
            }

            ApplyCurrent();
        }

        private void ApplyCurrent()
        {
            bool groundedByActor = hostActor != null && hostActor.groundFeet && target.sprite != null;
            Vector3 anchor = groundedByActor ? targetTransform.localPosition : baseLocalPos;
            targetTransform.localPosition = anchor + (Vector3)curOffset;
            targetTransform.localScale = Vector3.Scale(baseScale, curScale);
            targetTransform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, curAngle);
        }

        private void ApplyNeutral()
        {
            if (!canTransform) return;
            bool groundedByActor = hostActor != null && hostActor.groundFeet && target != null && target.sprite != null;
            if (!groundedByActor) targetTransform.localPosition = baseLocalPos;
            targetTransform.localScale = baseScale;
            targetTransform.localRotation = baseRotation;
        }

        private Vector2 NormalizeDir(Vector2 direction)
        {
            if (direction.sqrMagnitude > DirectionEpsilonSq) return direction.normalized;
            return target != null && target.flipX ? Vector2.left : Vector2.right;
        }
    }
}
