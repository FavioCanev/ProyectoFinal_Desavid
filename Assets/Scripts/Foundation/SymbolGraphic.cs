using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JuanCapi
{
    public sealed class SymbolGraphic : Image
    {
        public enum Shape { Clock,Lock,Check,Arrow,Mouse,Save,Pack,Mountain,Water,Factory,Pause,Reticle,Medal }
        private const int TextureSize = 64; // Resolución de la textura rasterizada para iconos nítidos en UI
        private const int SupersampleGrid = 2; // Muestreo 2x2 por píxel para antialias simple en bordes
        private const float CenterPivot = 0.5f; // Pivote normalizado del Sprite y desplazamiento de subpíxel
        private const float PixelsPerUnit = 64f; // Escala de píxeles por unidad del Sprite generado
        private const int ArcSegments = 24; // Segmentos poligonales para aproximar arcos y círculos
        private const float ArcStrokeWidth = 0.07f; // Grosor estándar de los trazos curvos en iconos
        private const float ByteMax = 255f; // Máximo de canal en Color32 para conversión de alfa
        private static readonly Color SaveCutoutTint = new Color(0.05f, 0.13f, 0.14f, 1f); // Color oscuro del recorte interior del icono de guardado
        private static readonly Dictionary<int, Sprite> SpriteCache = new Dictionary<int, Sprite>();
        private static bool spriteWarningLogged;
        private readonly struct DrawPoly { public readonly Vector2[] Points; public readonly Color Tint; public DrawPoly(Vector2[] points, Color tint) { Points = points; Tint = tint; } }
        public Shape shape;
        public int mouseButton;
        private Shape appliedShape = (Shape)(-1);
        private int appliedMouseButton = -1;
        public bool HasMesh => sprite != null;
        protected override void Awake() { base.Awake(); ApplySprite(false); }
        protected override void OnEnable() { base.OnEnable(); ApplySprite(false); }
        private void LateUpdate() { if (appliedShape != shape || appliedMouseButton != mouseButton || sprite == null) ApplySprite(false); }
        public void ForceRefresh() => ApplySprite(true);
        public override void SetVerticesDirty() { base.SetVerticesDirty(); ApplySprite(false); }
        private void ApplySprite(bool force)
        {
            if (!force && appliedShape == shape && appliedMouseButton == mouseButton && sprite != null) return;
            appliedShape = shape; appliedMouseButton = mouseButton;
            sprite = GetOrCreateSprite(shape, mouseButton);
        }
        private static Sprite GetOrCreateSprite(Shape s, int button)
        {
            int key = ((int)s << 2) | (s == Shape.Mouse && button != 0 ? 1 : 0);
            if (SpriteCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            var created = RasterizeShape(s, button);
            if (created != null) SpriteCache[key] = created;
            else if (!spriteWarningLogged) { spriteWarningLogged = true; Debug.LogWarning("[SymbolGraphic] No se pudo crear el sprite del símbolo " + s + "."); }
            return created;
        }
        private static Sprite RasterizeShape(Shape s, int button)
        {
            var polys = new List<DrawPoly>();
            System.Action<Vector2[], Color> poly = (points, tint) => polys.Add(new DrawPoly(points, tint));
            System.Action<Vector2, Vector2, float> line = (a, b, w) =>
            { var n = new Vector2(-(b - a).y, (b - a).x).normalized * w * CenterPivot; poly(new[] { a + n, b + n, b - n, a - n }, Color.white); };
            System.Action<float, float, float, float> box = (x, y, w, h) => poly(new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) }, Color.white);
            System.Action<Vector2, float, float, float> arc = (center, radius, start, end) =>
            { for (int i = 0; i < ArcSegments; i++) { float a = Mathf.Lerp(start, end, i / (float)ArcSegments), b = Mathf.Lerp(start, end, (i + 1) / (float)ArcSegments); line(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, ArcStrokeWidth); } };
            switch (s)
            {
                case Shape.Medal:
                    poly(new[] { new Vector2(.22f, .9f), new Vector2(.4f, .9f), new Vector2(.57f, .53f), new Vector2(.39f, .44f) }, Color.white);
                    poly(new[] { new Vector2(.6f, .9f), new Vector2(.78f, .9f), new Vector2(.61f, .44f), new Vector2(.43f, .53f) }, Color.white);
                    arc(new Vector2(.5f, .33f), .25f, 0, Mathf.PI * 2);
                    line(new Vector2(.37f, .34f), new Vector2(.46f, .24f), .05f); line(new Vector2(.46f, .24f), new Vector2(.65f, .44f), .05f); break;
                case Shape.Clock: arc(Vector2.one * CenterPivot, .37f, 0, Mathf.PI * 2); line(new Vector2(.5f, .5f), new Vector2(.5f, .76f), .07f); line(new Vector2(.5f, .5f), new Vector2(.7f, .4f), .07f); break;
                case Shape.Lock: box(.18f, .12f, .64f, .45f); arc(new Vector2(.5f, .58f), .22f, 0, Mathf.PI); box(.25f, .5f, .07f, .1f); box(.68f, .5f, .07f, .1f); break;
                case Shape.Check: line(new Vector2(.12f, .47f), new Vector2(.38f, .2f), .13f); line(new Vector2(.38f, .2f), new Vector2(.88f, .82f), .13f); break;
                case Shape.Arrow: line(new Vector2(.1f, .5f), new Vector2(.86f, .5f), .1f); line(new Vector2(.55f, .8f), new Vector2(.86f, .5f), .1f); line(new Vector2(.55f, .2f), new Vector2(.86f, .5f), .1f); break;
                case Shape.Mouse: arc(new Vector2(.5f, .5f), .35f, 0, Mathf.PI * 2); line(new Vector2(.15f, .52f), new Vector2(.85f, .52f), .04f); line(new Vector2(.5f, .52f), new Vector2(.5f, .84f), .04f); box(button == 0 ? .25f : .54f, .6f, .2f, .17f); break;
                case Shape.Save: box(.16f, .14f, .68f, .7f); poly(new[] { new Vector2(.3f, .55f), new Vector2(.68f, .55f), new Vector2(.68f, .84f), new Vector2(.3f, .84f) }, SaveCutoutTint); break;
                case Shape.Pack: box(.2f, .13f, .6f, .62f); arc(new Vector2(.5f, .75f), .15f, 0, Mathf.PI); line(new Vector2(.22f, .42f), new Vector2(.78f, .42f), .06f); break;
                case Shape.Mountain: line(new Vector2(.06f, .15f), new Vector2(.45f, .85f), .1f); line(new Vector2(.45f, .85f), new Vector2(.85f, .15f), .1f); line(new Vector2(.58f, .6f), new Vector2(.73f, .8f), .08f); line(new Vector2(.73f, .8f), new Vector2(.96f, .15f), .08f); break;
                case Shape.Water: for (int j = 0; j < 3; j++) for (int i = 0; i < 10; i++) { float a = i * .08f + .1f, b = a + .08f; line(new Vector2(a, .2f + j * .28f + Mathf.Sin(i * 1.25f) * .06f), new Vector2(b, .2f + j * .28f + Mathf.Sin((i + 1) * 1.25f) * .06f), .07f); } break;
                case Shape.Factory: box(.15f, .15f, .72f, .38f); box(.2f, .5f, .16f, .4f); box(.56f, .5f, .16f, .23f); break;
                case Shape.Pause: box(.22f, .15f, .18f, .7f); box(.6f, .15f, .18f, .7f); break;
                case Shape.Reticle: box(.46f, .1f, .08f, .22f); box(.46f, .68f, .08f, .22f); box(.1f, .46f, .22f, .08f); box(.68f, .46f, .22f, .08f); box(.47f, .47f, .06f, .06f); break;
            }
            var pixels = new Color32[TextureSize * TextureSize];
            int samples = SupersampleGrid * SupersampleGrid;
            for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                float r = 0f, g = 0f, b = 0f; int hits = 0;
                for (int sy = 0; sy < SupersampleGrid; sy++)
                for (int sx = 0; sx < SupersampleGrid; sx++)
                {
                    Vector2 pt = new Vector2((x + (sx + CenterPivot) / SupersampleGrid) / TextureSize, (y + (sy + CenterPivot) / SupersampleGrid) / TextureSize);
                    bool hit = false; Color sample = Color.clear;
                    for (int p = 0; p < polys.Count; p++) if (PointInPolygon(pt, polys[p].Points)) { hit = true; sample = polys[p].Tint; }
                    if (hit) { r += sample.r; g += sample.g; b += sample.b; hits++; }
                }
                if (hits > 0) pixels[y * TextureSize + x] = new Color32((byte)Mathf.RoundToInt(r / hits * ByteMax), (byte)Mathf.RoundToInt(g / hits * ByteMax), (byte)Mathf.RoundToInt(b / hits * ByteMax), (byte)Mathf.RoundToInt(hits * ByteMax / samples));
                else pixels[y * TextureSize + x] = new Color32(0, 0, 0, 0);
            }
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(CenterPivot, CenterPivot), PixelsPerUnit);
        }
        private static bool PointInPolygon(Vector2 pt, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if (((a.y > pt.y) != (b.y > pt.y)) && (pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y) + a.x)) inside = !inside;
            }
            return inside;
        }
    }
}
