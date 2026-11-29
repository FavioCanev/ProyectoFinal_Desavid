using System;
using System.Collections.Generic;
using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Ajusta en LateUpdate el Collider2D de cuerpo de un enemigo o jefe al contorno opaco real
    /// del sprite actual (respetando flipX, escala y transformación relativa), con margen interior
    /// estilo Hollow Knight para evitar impactos injustos en bordes transparentes o capas.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class SpriteColliderFit : MonoBehaviour
    {
        public const float DefaultWidthScale = 0.85f; // Margen horizontal interior (85 %) para que los bordes de capas/armas no den golpes injustos estilo Hollow Knight
        public const float DefaultHeightScale = 0.92f; // Margen vertical interior (92 %) para dar holgura superior justa estilo Hollow Knight
        private const float AlphaThreshold = 0.1f; // Opacidad mínima para considerar un píxel como parte del cuerpo visible
        private const float WhiteKeyLow = 0.86f; // Umbral inferior del recorte de fondo blanco en el shader WhiteKeySprite
        private const float WhiteKeyHigh = 0.96f; // Umbral superior del recorte de fondo blanco en el shader WhiteKeySprite
        private const float SmoothstepScale = 3f; // Coeficiente cúbico de smoothstep para replicar exactamente el shader WhiteKeySprite
        private const float SmoothstepSlope = 2f; // Pendiente cúbica de smoothstep para replicar exactamente el shader WhiteKeySprite
        private const float DefaultPixelsPerUnit = 100f; // PPU de respaldo si un sprite reporta valor no positivo
        private const float MinColliderExtent = 0.12f; // Tamaño mínimo del collider en unidades de mundo para evitar geometría degenerada en Physics2D
        private const float ChangeEpsilon = 0.002f; // Tolerancia mínima de variación para no reconstruir el collider cada fotograma sin cambio real
        private const float HalfFactor = 0.5f; // Factor de mitad para calcular centros y semiejes
        private const int FullRectVertexCount = 4; // Cantidad de vértices de una malla FullRect sin recorte Tight
        private const int InitialShapeCapacity = 32; // Capacidad inicial de la lista reutilizable para leer physics shapes sin asignaciones repetidas
        private const int HashMultiplier = 397; // Primo multiplicador para combinar el código hash del sprite y el modo WhiteKey

        private readonly struct SpriteCacheKey : IEquatable<SpriteCacheKey>
        {
            private readonly Sprite sprite;
            private readonly bool whiteKey;
            public SpriteCacheKey(Sprite sprite, bool whiteKey) { this.sprite = sprite; this.whiteKey = whiteKey; }
            public bool Equals(SpriteCacheKey other) => ReferenceEquals(sprite, other.sprite) && whiteKey == other.whiteKey;
            public override bool Equals(object obj) => obj is SpriteCacheKey other && Equals(other);
            public override int GetHashCode() => ((sprite != null ? sprite.GetHashCode() : 0) * HashMultiplier) ^ (whiteKey ? 1 : 0);
        }

        private static readonly Dictionary<SpriteCacheKey, Rect> VisibleRectCache = new Dictionary<SpriteCacheKey, Rect>();
        private static readonly List<Vector2> ReusableShapePoints = new List<Vector2>(InitialShapeCapacity);

        public SpriteRenderer target;
        public Collider2D bodyCollider;
        public Collider2D hurtboxCollider;
        public float widthScale = DefaultWidthScale;
        public float heightScale = DefaultHeightScale;
        public bool anchorFeet = true;

        private AnimatedActor animatedActor;
        private bool bodyFitted;
        private bool hurtboxFitted;
        private Vector2 bodyAppliedOffset;
        private Vector2 bodyAppliedSize;
        private Vector2 hurtboxAppliedOffset;
        private Vector2 hurtboxAppliedSize;

        public SpriteRenderer Target => target;
        public Collider2D BodyCollider => bodyCollider;
        public Collider2D HurtboxCollider => hurtboxCollider;
        public bool HasStableBodyFit => bodyFitted;
        public bool HasValidFit { get; private set; }

        public Bounds WorldBounds => hurtboxFitted && hurtboxCollider != null
            ? ComputeWorldBounds(hurtboxCollider.transform, hurtboxAppliedOffset, hurtboxAppliedSize)
            : StableWorldBounds;

        public Bounds StableWorldBounds
        {
            get
            {
                if (bodyFitted && bodyCollider != null) return ComputeWorldBounds(bodyCollider.transform, bodyAppliedOffset, bodyAppliedSize);
                return bodyCollider != null && bodyCollider.enabled ? bodyCollider.bounds : new Bounds(transform.position, Vector3.zero);
            }
        }

        private static Bounds ComputeWorldBounds(Transform t, Vector2 offset, Vector2 size)
        {
            Vector2 half = size * HalfFactor;
            Vector3 c0 = t.TransformPoint(new Vector3(offset.x - half.x, offset.y - half.y, 0f));
            Vector3 c1 = t.TransformPoint(new Vector3(offset.x + half.x, offset.y - half.y, 0f));
            Vector3 c2 = t.TransformPoint(new Vector3(offset.x + half.x, offset.y + half.y, 0f));
            Vector3 c3 = t.TransformPoint(new Vector3(offset.x - half.x, offset.y + half.y, 0f));
            float minX = Mathf.Min(Mathf.Min(c0.x, c1.x), Mathf.Min(c2.x, c3.x));
            float maxX = Mathf.Max(Mathf.Max(c0.x, c1.x), Mathf.Max(c2.x, c3.x));
            float minY = Mathf.Min(Mathf.Min(c0.y, c1.y), Mathf.Min(c2.y, c3.y));
            float maxY = Mathf.Max(Mathf.Max(c0.y, c1.y), Mathf.Max(c2.y, c3.y));
            return new Bounds(new Vector3((minX + maxX) * HalfFactor, (minY + maxY) * HalfFactor, t.position.z), new Vector3(maxX - minX, maxY - minY, 0f));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { VisibleRectCache.Clear(); ReusableShapePoints.Clear(); }

        public void Configure(SpriteRenderer spriteRenderer, Collider2D col, bool feetAnchored, float wScale = DefaultWidthScale, float hScale = DefaultHeightScale, Collider2D hurtbox = null)
        {
            if (spriteRenderer != null) target = spriteRenderer;
            if (col != null) bodyCollider = col;
            if (hurtbox != null) hurtboxCollider = hurtbox;
            anchorFeet = feetAnchored;
            widthScale = wScale;
            heightScale = hScale;
            bodyFitted = false;
            hurtboxFitted = false;
            animatedActor = target != null ? target.GetComponentInParent<AnimatedActor>() : GetComponentInChildren<AnimatedActor>();
            SyncNow();
        }

        private void Awake() { ResolveReferences(); SyncNow(); }
        private void OnEnable() { ResolveReferences(); SyncNow(); }
        private void LateUpdate() { SyncNow(); }

        public void SyncNow()
        {
            ResolveReferences();
            if (target == null || !target.enabled || target.sprite == null) return;
            if (bodyCollider == null && hurtboxCollider == null) return;
            if (animatedActor != null) animatedActor.AlignFeetNow();

            bool whiteKey = UsesWhiteKeyShader(target);
            Rect vis = GetVisibleLocalRect(target.sprite, whiteKey);

            // Collider sólido de física: se calcula una sola vez con el sprite inicial (anclado a los pies) y no cambia con la animación
            if (bodyCollider != null && (!bodyFitted || (hurtboxCollider == null && bodyCollider.isTrigger)))
            {
                ComputeLocalBox(vis, bodyCollider.transform, out Vector2 nextOffset, out Vector2 nextSize);
                if (!bodyFitted || HasSignificantChange(nextOffset, bodyAppliedOffset, nextSize, bodyAppliedSize))
                {
                    ApplyToCollider(bodyCollider, nextOffset, nextSize);
                    bodyAppliedOffset = nextOffset;
                    bodyAppliedSize = nextSize;
                    bodyFitted = true;
                }
            }

            // Hurtbox trigger separada: se ajusta al fotograma animado sin alterar la física del cuerpo
            if (hurtboxCollider != null)
            {
                ComputeLocalBox(vis, hurtboxCollider.transform, out Vector2 nextOffset, out Vector2 nextSize);
                if (!hurtboxFitted || HasSignificantChange(nextOffset, hurtboxAppliedOffset, nextSize, hurtboxAppliedSize))
                {
                    ApplyToCollider(hurtboxCollider, nextOffset, nextSize);
                    hurtboxAppliedOffset = nextOffset;
                    hurtboxAppliedSize = nextSize;
                    hurtboxFitted = true;
                }
            }

            HasValidFit = hurtboxFitted || bodyFitted;
        }

        private void ComputeLocalBox(Rect vis, Transform colTransform, out Vector2 nextOffset, out Vector2 nextSize)
        {
            float xMin = target.flipX ? -vis.xMax : vis.xMin;
            float xMax = target.flipX ? -vis.xMin : vis.xMax;
            float yMin = target.flipY ? -vis.yMax : vis.yMin;
            float yMax = target.flipY ? -vis.yMin : vis.yMax;

            float cMinX, cMaxX, cMinY, cMaxY;
            if (target.transform == colTransform)
            {
                cMinX = xMin; cMaxX = xMax; cMinY = yMin; cMaxY = yMax;
            }
            else
            {
                Matrix4x4 toCollider = colTransform.worldToLocalMatrix * target.transform.localToWorldMatrix;
                Vector3 p0 = toCollider.MultiplyPoint3x4(new Vector3(xMin, yMin, 0f));
                Vector3 p1 = toCollider.MultiplyPoint3x4(new Vector3(xMax, yMin, 0f));
                Vector3 p2 = toCollider.MultiplyPoint3x4(new Vector3(xMax, yMax, 0f));
                Vector3 p3 = toCollider.MultiplyPoint3x4(new Vector3(xMin, yMax, 0f));
                cMinX = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
                cMaxX = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
                cMinY = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
                cMaxY = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));
            }

            float w = Mathf.Max(MinColliderExtent, (cMaxX - cMinX) * widthScale);
            float h = Mathf.Max(MinColliderExtent, (cMaxY - cMinY) * heightScale);
            float cx = (cMinX + cMaxX) * HalfFactor;
            float cy = anchorFeet ? cMinY + h * HalfFactor : (cMinY + cMaxY) * HalfFactor;
            nextOffset = new Vector2(cx, cy);
            nextSize = new Vector2(w, h);
        }

        private static bool HasSignificantChange(Vector2 nextOffset, Vector2 prevOffset, Vector2 nextSize, Vector2 prevSize) =>
            Mathf.Abs(nextOffset.x - prevOffset.x) >= ChangeEpsilon ||
            Mathf.Abs(nextOffset.y - prevOffset.y) >= ChangeEpsilon ||
            Mathf.Abs(nextSize.x - prevSize.x) >= ChangeEpsilon ||
            Mathf.Abs(nextSize.y - prevSize.y) >= ChangeEpsilon;

        private static void ApplyToCollider(Collider2D col, Vector2 offset, Vector2 size)
        {
            if (col is BoxCollider2D box) { box.offset = offset; box.size = size; }
            else if (col is CapsuleCollider2D cap)
            {
                cap.offset = offset; cap.size = size;
                cap.direction = size.x > size.y ? CapsuleDirection2D.Horizontal : CapsuleDirection2D.Vertical;
            }
        }

        private void ResolveReferences()
        {
            if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
            if (target == null)
            {
                if (animatedActor == null) animatedActor = GetComponentInChildren<AnimatedActor>();
                target = animatedActor != null && animatedActor.sprite != null ? animatedActor.sprite : GetComponentInChildren<SpriteRenderer>();
            }
            else if (animatedActor == null)
            {
                animatedActor = target.GetComponentInParent<AnimatedActor>();
            }
        }

        private static bool UsesWhiteKeyShader(SpriteRenderer sr)
        {
            var mat = sr.sharedMaterial;
            return mat != null && mat.shader != null && mat.shader.name.IndexOf("WhiteKey", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Rect GetVisibleLocalRect(Sprite sprite, bool whiteKey)
        {
            var key = new SpriteCacheKey(sprite, whiteKey);
            if (VisibleRectCache.TryGetValue(key, out Rect cached)) return cached;

            Rect computed;
            if (TryComputeFromPixels(sprite, whiteKey, out computed))
            {
                if (TryComputeMeshRect(sprite, out Rect meshRect, out int vertCount) && vertCount > FullRectVertexCount)
                {
                    float ixMin = Mathf.Max(computed.xMin, meshRect.xMin);
                    float iyMin = Mathf.Max(computed.yMin, meshRect.yMin);
                    float ixMax = Mathf.Min(computed.xMax, meshRect.xMax);
                    float iyMax = Mathf.Min(computed.yMax, meshRect.yMax);
                    if (ixMax > ixMin && iyMax > iyMin) computed = Rect.MinMaxRect(ixMin, iyMin, ixMax, iyMax);
                }
            }
            else if (!TryComputeFromGeometry(sprite, out computed))
            {
                Bounds b = sprite.bounds;
                computed = Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
            }

            VisibleRectCache[key] = computed;
            return computed;
        }

        private static bool TryComputeFromPixels(Sprite sprite, bool whiteKey, out Rect rect)
        {
            rect = default;
            var tex = sprite.texture;
            if (tex == null || !tex.isReadable) return false;
            Rect tr = sprite.textureRect;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(tr.x), 0, tex.width);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(tr.y), 0, tex.height);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(tr.xMax), x0, tex.width);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(tr.yMax), y0, tex.height);
            int rw = x1 - x0, rh = y1 - y0;
            if (rw <= 0 || rh <= 0) return false;

            Color[] pixels;
            try { pixels = tex.GetPixels(x0, y0, rw, rh); }
            catch (UnityException) { return false; }

            int minX = rw, minY = rh, maxX = -1, maxY = -1;
            float keyRange = WhiteKeyHigh - WhiteKeyLow;
            for (int py = 0; py < rh; py++)
            {
                int row = py * rw;
                for (int px = 0; px < rw; px++)
                {
                    Color c = pixels[row + px];
                    float a = c.a;
                    if (whiteKey && a > AlphaThreshold)
                    {
                        float minRgb = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                        float t = Mathf.Clamp01((minRgb - WhiteKeyLow) / keyRange);
                        a *= 1f - t * t * (SmoothstepScale - SmoothstepSlope * t);
                    }
                    if (a <= AlphaThreshold) continue;
                    if (px < minX) minX = px;
                    if (px > maxX) maxX = px;
                    if (py < minY) minY = py;
                    if (py > maxY) maxY = py;
                }
            }
            if (maxX < minX || maxY < minY) return false;

            float ppu = sprite.pixelsPerUnit > 0f ? sprite.pixelsPerUnit : DefaultPixelsPerUnit;
            Vector2 originOffset = new Vector2(x0 - tr.x, y0 - tr.y) + sprite.textureRectOffset - sprite.pivot;
            rect = Rect.MinMaxRect(
                (minX + originOffset.x) / ppu,
                (minY + originOffset.y) / ppu,
                (maxX + 1 + originOffset.x) / ppu,
                (maxY + 1 + originOffset.y) / ppu);
            return true;
        }

        private static bool TryComputeFromGeometry(Sprite sprite, out Rect rect)
        {
            bool hasPhysics = TryComputePhysicsShapeRect(sprite, out Rect physicsRect);
            bool hasMesh = TryComputeMeshRect(sprite, out Rect meshRect, out int vertCount);
            if (hasPhysics && hasMesh)
            {
                if (vertCount <= FullRectVertexCount) { rect = physicsRect; return true; }
                float physArea = physicsRect.width * physicsRect.height;
                float meshArea = meshRect.width * meshRect.height;
                rect = physArea < meshArea ? physicsRect : meshRect;
                return true;
            }
            if (hasPhysics) { rect = physicsRect; return true; }
            if (hasMesh) { rect = meshRect; return true; }
            rect = default;
            return false;
        }

        private static bool TryComputeMeshRect(Sprite sprite, out Rect rect, out int vertCount)
        {
            rect = default;
            var verts = sprite.vertices;
            vertCount = verts != null ? verts.Length : 0;
            if (vertCount == 0) return false;
            float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
            for (int i = 0; i < vertCount; i++)
            {
                Vector2 v = verts[i];
                if (v.x < minX) minX = v.x;
                if (v.x > maxX) maxX = v.x;
                if (v.y < minY) minY = v.y;
                if (v.y > maxY) maxY = v.y;
            }
            if (maxX <= minX || maxY <= minY) return false;
            rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        private static bool TryComputePhysicsShapeRect(Sprite sprite, out Rect rect)
        {
            rect = default;
            int shapeCount = sprite.GetPhysicsShapeCount();
            if (shapeCount <= 0) return false;
            float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
            bool found = false;
            for (int i = 0; i < shapeCount; i++)
            {
                ReusableShapePoints.Clear();
                int count = sprite.GetPhysicsShape(i, ReusableShapePoints);
                for (int j = 0; j < count; j++)
                {
                    Vector2 p = ReusableShapePoints[j];
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;
                    found = true;
                }
            }
            if (!found || maxX <= minX || maxY <= minY) return false;
            rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }
    }
}
