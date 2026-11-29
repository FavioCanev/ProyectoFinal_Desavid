using UnityEngine;

namespace JuanCapi
{
    /// <summary>Dirección del tajo de espada del jugador (estilo Hollow Knight).</summary>
    public enum SlashDirection { Side, Up, Down }

    /// <summary>Arco de tajo procedural blanco semitransparente creado en runtime para golpes laterales, arriba y abajo.</summary>
    public sealed class SlashEffect : MonoBehaviour
    {
        private const int TextureSize = 128; // Resolución de la textura procedural del arco de tajo
        private const float PixelsPerUnit = 64f; // Escala en píxeles por unidad para que el arco cubra el alcance real
        private const float SlashDuration = 0.11f; // Duración breve del arco visible (~0.1 s como el Caballero)
        private const float SlashBaseScale = 1.25f; // Tamaño base del arco en unidades del mundo
        private const float SlashStartScaleFactor = 0.86f; // Escala inicial al aparecer el tajo
        private const float SlashEndScaleFactor = 1.08f; // Expansión ligera del arco durante el barrido
        private const float SlashSweepAngle = 14f; // Ligero barrido angular para dar sensación de corte
        private const float SlashStartAlpha = 0.88f; // Opacidad inicial semitransparente del tajo blanco
        private const float ReducedFlashAlphaFactor = 0.5f; // Atenuación si el usuario activa Destellos reducidos
        private const int SlashSortingOrder = 32; // Por encima del sprite del jugador (orden 20) y debajo de proyectiles (35)

        // Parámetros geométricos de la media luna del tajo (coordenadas normalizadas [-1, 1]).
        private const float OuterRadius = 0.88f; // Radio exterior del arco de tajo
        private const float InnerRadius = 0.72f; // Radio interior desplazado que afila las puntas
        private const float InnerCenterShiftX = -0.26f; // Desplazamiento horizontal del círculo interior para formar la luna
        private const float ArcHalfAngleCos = -0.18f; // Límite angular para recortar la parte trasera de la media luna
        private const float EdgeSoftness = 0.08f; // Suavizado de los bordes del arco procedural
        private const float CoreBrightnessBoost = 1.35f; // Refuerzo del núcleo blanco en el filo exterior del tajo

        // Parámetros del pulso convergente de Concentración.
        private const float GatherDuration = 0.32f; // Tiempo que tarda el anillo en contraerse hacia Juan
        private const float GatherStartRadius = 1.15f; // Radio inicial del anillo de energía al concentrarse
        private const float GatherEndRadius = 0.14f; // Radio final al llegar al centro del jugador
        private const float GatherLineWidth = 0.045f; // Grosor de línea del anillo convergente
        private const int GatherSegments = 24; // Número de segmentos del anillo de concentración
        private static readonly Color FocusGatherColor = new Color(0.88f, 0.97f, 1f, 0.75f); // Blanco azulado translúcido al concentrar

        private static Sprite cachedArcSprite;
        private static Material gatherLineMaterial;

        private Transform owner;
        private Vector3 worldOffset;
        private SpriteRenderer sr;
        private LineRenderer gatherRing;
        private float age, duration, baseAngle, sweepSign, scaleMultiplier = 1f;
        private bool isGather;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { cachedArcSprite = null; gatherLineMaterial = null; }

        public static void Spawn(Transform owner, Vector3 offsetFromOwner, SlashDirection direction, float facing, float scaleMultiplier = 1f)
        {
            if (owner == null) return;
            var go = new GameObject("Tajo de espada");
            go.transform.position = owner.position + offsetFromOwner;
            var fx = go.AddComponent<SlashEffect>();
            fx.owner = owner;
            fx.worldOffset = offsetFromOwner;
            fx.duration = SlashDuration;
            fx.scaleMultiplier = Mathf.Max(0.1f, scaleMultiplier);
            fx.sr = go.AddComponent<SpriteRenderer>();
            fx.sr.sprite = GetArcSprite();
            fx.sr.sortingOrder = SlashSortingOrder;
            float sign = facing < 0f ? -1f : 1f;
            if (direction == SlashDirection.Up) { fx.baseAngle = 90f; fx.sweepSign = -sign; }
            else if (direction == SlashDirection.Down) { fx.baseAngle = -90f; fx.sweepSign = sign; }
            else { fx.baseAngle = sign > 0f ? 0f : 180f; fx.sweepSign = -sign; }
            fx.ApplySlashState(0f);
        }

        public static void SpawnFocusGather(Transform owner, Vector3 offsetFromOwner)
        {
            if (owner == null) return;
            var go = new GameObject("Pulso de concentración");
            go.transform.position = owner.position + offsetFromOwner;
            var fx = go.AddComponent<SlashEffect>();
            fx.owner = owner;
            fx.worldOffset = offsetFromOwner;
            fx.duration = GatherDuration;
            fx.isGather = true;
            fx.gatherRing = go.AddComponent<LineRenderer>();
            if (gatherLineMaterial == null) gatherLineMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Concentración · líneas" };
            fx.gatherRing.sharedMaterial = gatherLineMaterial;
            fx.gatherRing.useWorldSpace = false;
            fx.gatherRing.loop = true;
            fx.gatherRing.positionCount = GatherSegments;
            fx.gatherRing.sortingOrder = SlashSortingOrder;
            fx.gatherRing.startWidth = fx.gatherRing.endWidth = GatherLineWidth;
            fx.ApplyGatherState(0f);
        }

        private void LateUpdate()
        {
            if (owner != null) transform.position = owner.position + worldOffset;
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            if (isGather) ApplyGatherState(t);
            else ApplySlashState(t);
            if (t >= 1f) Destroy(gameObject);
        }

        private void ApplySlashState(float t)
        {
            if (sr == null) return;
            float scale = SlashBaseScale * scaleMultiplier * Mathf.Lerp(SlashStartScaleFactor, SlashEndScaleFactor, t);
            transform.localScale = new Vector3(scale, scale, 1f);
            float angle = baseAngle + sweepSign * Mathf.Lerp(-SlashSweepAngle, SlashSweepAngle, t);
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            float alpha = SlashStartAlpha * (1f - t * t);
            if (GameRuntime.Instance?.Settings != null && GameRuntime.Instance.Settings.reducedFlashes) alpha *= ReducedFlashAlphaFactor;
            sr.color = new Color(1f, 1f, 1f, alpha);
        }

        private void ApplyGatherState(float t)
        {
            if (gatherRing == null) return;
            float radius = Mathf.Lerp(GatherStartRadius, GatherEndRadius, t);
            Color tint = FocusGatherColor;
            tint.a *= Mathf.Sin(t * Mathf.PI);
            if (GameRuntime.Instance?.Settings != null && GameRuntime.Instance.Settings.reducedFlashes) tint.a *= ReducedFlashAlphaFactor;
            gatherRing.startColor = gatherRing.endColor = tint;
            for (int i = 0; i < GatherSegments; i++)
            {
                float a = i * Mathf.PI * 2f / GatherSegments;
                gatherRing.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius);
            }
        }

        private static Sprite GetArcSprite()
        {
            if (cachedArcSprite != null) return cachedArcSprite;
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "TajoProcedural",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[TextureSize * TextureSize];
            float invHalf = 2f / (TextureSize - 1);
            for (int y = 0; y < TextureSize; y++)
            {
                float ny = y * invHalf - 1f;
                for (int x = 0; x < TextureSize; x++)
                {
                    float nx = x * invHalf - 1f;
                    float distOut = Mathf.Sqrt(nx * nx + ny * ny);
                    float dxIn = nx - InnerCenterShiftX;
                    float distIn = Mathf.Sqrt(dxIn * dxIn + ny * ny);
                    float outerMask = 1f - SmoothStep(OuterRadius - EdgeSoftness, OuterRadius, distOut);
                    float innerMask = SmoothStep(InnerRadius - EdgeSoftness, InnerRadius, distIn);
                    float frontMask = SmoothStep(ArcHalfAngleCos - EdgeSoftness, ArcHalfAngleCos + EdgeSoftness, distOut > 0.0001f ? nx / distOut : 0f);
                    float alpha = Mathf.Clamp01(outerMask * innerMask * frontMask);
                    // Núcleo más denso en el borde cortante exterior y degradado suave hacia el interior.
                    float core = Mathf.Clamp01(alpha * CoreBrightnessBoost);
                    byte a = (byte)Mathf.RoundToInt(core * 255f);
                    pixels[y * TextureSize + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedArcSprite = Sprite.Create(tex, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            return cachedArcSprite;
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
