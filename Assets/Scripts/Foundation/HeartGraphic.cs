using UnityEngine;
using UnityEngine.UI;

namespace JuanCapi
{
    // Silueta de corazón rasterizada a Sprite en caché estática, recortada por cuartos de izquierda a derecha.
    public sealed class HeartGraphic : Image
    {
        public const int MaxQuarters = 4; // Cuatro cuartos forman un corazón completo
        private const float FillScale = 0.86f; // Escala interior del relleno para dejar visible el contorno vacío
        private const float CenterPivot = 0.5f; // Pivote normalizado para escalar cada punto desde el centro
        private const int TextureSize = 64; // Resolución de la textura rasterizada para bordes nítidos en HUD
        private const int SupersampleGrid = 2; // Muestreo 2x2 por píxel para antialias simple en bordes
        private const float PixelsPerUnit = 64f; // Escala de píxeles por unidad del Sprite generado
        private const string EmptyChildName = "Vacío"; // Hijo que dibuja la parte vacía (no se solapa con el relleno del padre)
        private static readonly Color EmptyTint = new Color(0.22f, 0.31f, 0.32f, 1f); // Color de la silueta vacía del corazón
        private static readonly Vector2[] Shape =
        {
            new Vector2(.5f,0), new Vector2(.08f,.42f), new Vector2(0,.68f), new Vector2(.07f,.9f),
            new Vector2(.25f,1), new Vector2(.4f,.96f), new Vector2(.5f,.82f),
            new Vector2(.6f,.96f), new Vector2(.75f,1), new Vector2(.93f,.9f), new Vector2(1,.68f), new Vector2(.92f,.42f)
        };
        private static Sprite[] emptySprites; // Silueta completa menos el relleno de cada cuarto 0..4
        private static Sprite[] fillSprites;
        private static bool spriteWarningLogged;
        [Range(0, MaxQuarters)] public int quarters = MaxQuarters;
        private Image emptyImage;
        private int appliedQuarters = -1;
        public bool HasMesh => emptyImage != null && emptyImage.sprite != null;
        protected override void Awake() { base.Awake(); ApplyVisuals(); }
        protected override void OnEnable() { base.OnEnable(); ApplyVisuals(); }
        private void LateUpdate() { if (appliedQuarters != quarters) ApplyVisuals(); }
        public void SetQuarters(int value) { if (quarters == value && appliedQuarters == value) return; quarters = value; ApplyVisuals(); }
        public void ForceRefresh() { appliedQuarters = -1; ApplyVisuals(); }
        private void ApplyVisuals()
        {
            // El padre dibuja el relleno con su propio color (el que asignan los llamadores); el hijo dibuja solo la parte vacía.
            EnsureCache();
            EnsureEmptyImage();
            int clamped = Mathf.Clamp(quarters, 0, MaxQuarters);
            appliedQuarters = quarters;
            sprite = clamped > 0 ? fillSprites[clamped] : null;
            canvasRenderer.SetAlpha(clamped > 0 ? 1f : 0f); // Un Image sin sprite pintaría un rectángulo blanco
            if (emptyImage == null) return;
            emptyImage.sprite = emptySprites[clamped]; emptyImage.color = EmptyTint;
        }
        private void EnsureEmptyImage()
        {
            if (emptyImage != null) return;
            var existing = transform.Find(EmptyChildName);
            if (existing != null) emptyImage = existing.GetComponent<Image>();
            if (emptyImage != null) return;
            var go = new GameObject(EmptyChildName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            emptyImage = go.GetComponent<Image>(); emptyImage.raycastTarget = false;
        }
        private static void EnsureCache()
        {
            if (emptySprites != null && fillSprites != null) return;
            emptySprites = new Sprite[MaxQuarters + 1];
            fillSprites = new Sprite[MaxQuarters + 1];
            for (int q = 0; q <= MaxQuarters; q++)
            {
                float edge = q / (float)MaxQuarters;
                if (q > 0) fillSprites[q] = RasterizeHeart(FillScale, edge, false);
                emptySprites[q] = RasterizeHeart(FillScale, edge, true);
            }
            if (emptySprites[0] == null && !spriteWarningLogged) { spriteWarningLogged = true; Debug.LogWarning("[HeartGraphic] No se pudo crear el sprite del corazón."); }
        }
        // remainder=false: relleno (silueta a 'scale' recortada en x<=maxX). remainder=true: silueta completa menos ese relleno.
        private static Sprite RasterizeHeart(float scale, float maxX, bool remainder)
        {
            var pixels = new Color32[TextureSize * TextureSize];
            int samples = SupersampleGrid * SupersampleGrid;
            for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < SupersampleGrid; sy++)
                for (int sx = 0; sx < SupersampleGrid; sx++)
                {
                    float u = (x + (sx + CenterPivot) / SupersampleGrid) / TextureSize;
                    float v = (y + (sy + CenterPivot) / SupersampleGrid) / TextureSize;
                    float su = (u - CenterPivot) / scale + CenterPivot;
                    float sv = (v - CenterPivot) / scale + CenterPivot;
                    bool inFill = su <= maxX && PointInPolygon(new Vector2(su, sv), Shape);
                    bool inside = remainder ? !inFill && PointInPolygon(new Vector2(u, v), Shape) : inFill;
                    if (inside) hits++;
                }
                byte a = (byte)Mathf.RoundToInt(hits * 255f / samples);
                pixels[y * TextureSize + x] = a > 0 ? new Color32(255, 255, 255, a) : new Color32(0, 0, 0, 0);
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
