using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JuanCapi
{
    /// <summary>
    /// Mejora en tiempo de ejecución la lectura de los niveles (estilo Hollow Knight):
    /// fondo más oscuro y frío, y borde claro + sombras en lo pisable.
    /// Solo agrega sprites decorativos sin colliders: no cambia la física.
    /// </summary>
    public static class LevelContrast
    {
        const int FloorLayer = 3;            // capa "floor"
        const int BackgroundOrder = -20;     // por debajo de esto se considera fondo
        const float MinWidth = 0.8f;         // ancho mínimo del collider para decorarlo
        const float ThinMaxHeight = 1.2f;    // plataformas delgadas reciben sombra inferior
        static readonly Color BackgroundTint = new Color(0.62f, 0.66f, 0.72f, 1f);

        static Sprite whiteSprite;
        // Evita aplicar dos veces sobre la misma escena (el handle es único por escena cargada).
        static readonly HashSet<int> done = new HashSet<int>();

        public static void Apply(Scene scene)
        {
            if (!scene.IsValid() || !done.Add(scene.GetHashCode())) return;
            TintBackgrounds(scene);
            DecorateFloors(scene);
        }

        static void TintBackgrounds(Scene scene)
        {
            // HashSet: un mismo renderer solo se oscurece una vez aunque lo alcancen varias reglas.
            var seen = new HashSet<SpriteRenderer>();
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sr.gameObject.scene != scene) continue;
                if (sr.sortingOrder > BackgroundOrder && sr.GetComponentInParent<ParallaxArt>() == null) continue;
                if (seen.Add(sr)) sr.color *= BackgroundTint;
            }
        }

        static void DecorateFloors(Scene scene)
        {
            foreach (var col in Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                if (col.gameObject.scene != scene || col.isTrigger || !col.enabled) continue;
                if (!col.gameObject.activeInHierarchy || col.gameObject.layer != FloorLayer) continue;
                var b = col.bounds;
                if (b.size.x < MinWidth) continue;

                // Sorting 9: sobre los sprites del suelo (-3..3) y bajo los personajes (20+).
                AddStrip(col.transform, "Contraste · borde", b.center.x, b.max.y - 0.035f, b.size.x, 0.07f,
                    new Color(1f, 0.92f, 0.75f, 0.55f), 9);
                AddStrip(col.transform, "Contraste · sombra", b.center.x, b.max.y - 0.27f, b.size.x, 0.45f,
                    new Color(0f, 0f, 0f, 0.35f), -2);
                if (b.size.y <= ThinMaxHeight)
                    AddStrip(col.transform, "Contraste · sombra inferior", b.center.x, b.min.y - 0.25f, b.size.x, 0.5f,
                        new Color(0f, 0f, 0f, 0.3f), -4);
            }
        }

        // Crea un hijo sin collider con tamaño y posición en coordenadas de mundo.
        static void AddStrip(Transform parent, string name, float x, float y, float width, float height, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, y, parent.position.z);
            go.transform.SetParent(parent, true);
            // Compensa la escala del padre para que el tamaño final en mundo sea el pedido.
            var s = parent.lossyScale;
            go.transform.localScale = new Vector3(width / Mathf.Max(Mathf.Abs(s.x), 1e-4f), height / Mathf.Max(Mathf.Abs(s.y), 1e-4f), 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhiteSprite();
            sr.color = color;
            sr.sortingOrder = order;
        }

        static Sprite WhiteSprite()
        {
            if (whiteSprite != null) return whiteSprite;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            // PPU 1: el sprite mide exactamente 1x1 unidad, así la escala = tamaño en mundo.
            whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            return whiteSprite;
        }
    }
}
