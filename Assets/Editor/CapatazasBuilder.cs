using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JuanCapi.Editor
{
    /// <summary>
    /// Arena final de Las Capatazas (x 168–200 de MansionArena). La llama MansionBuilder.Build:
    /// prepara la importación del arte (Assets/Art/Capatazas), cuelga los tres palcos con sus cadenas del techo
    /// y crea las tres hermanas con sus animaciones. Las puertas las crea MansionBuilder con el estilo de la mansión.
    /// </summary>
    public static class CapatazasBuilder
    {
        private const string Art = "Assets/Art/Capatazas/"; // Carpeta base del arte de Las Capatazas y sus palcos
        private const int SisterPpu = 85; // Píxeles por unidad de las hermanas para ajustar su estatura a Juan
        private const int CagePpu = 150; // Píxeles por unidad de los palcos colgantes
        private const int FxPpu = 100; // Píxeles por unidad de polvo, chispas y estelas
        private static readonly float[] CageX = { 176f, 184f, 192f }; // Posiciones X fijas de los tres palcos en la arena
        private const float CageRestY = 8.4f; // Altura de reposo de los palcos observando la arena
        private const float CageRaisedY = 17f; // Altura fuera de cámara al retirarse con honor
        private const float ChainAnchorY = 16.5f; // Altura del techo de la mansión donde se enganchan las cadenas
        private const int CenterSisterHealth = 14; // Vida de la hermana central que pelea sola en fase 1
        private const int SideSisterHealth = 10; // Vida de cada hermana lateral que pelean juntas en fase 2
        private const float ArenaLeftX = 171f; // Límite izquierdo jugable de ataques dentro de la arena
        private const float ArenaRightX = 197f; // Límite derecho jugable de ataques dentro de la arena
        private const float ArenaFloorY = 0f; // Altura del suelo base de la arena
        private const float ArenaWallTopY = 6.2f; // Altura desde la que se aferran a la pared para el picado

        public static void Build(Transform root, MansionLevel level, GameObject entrance, GameObject exit)
        {
            PrepareArt();
            var arena = new GameObject("Las Capatazas · arena final");
            arena.transform.SetParent(root, false);
            var boss = arena.AddComponent<CapatazasBoss>();
            boss.entrance = entrance; boss.exit = exit;
            if (entrance != null) entrance.SetActive(false);
            if (exit != null) exit.SetActive(false);
            boss.portrait = Frame(2, 0);

            for (int i = 0; i < 3; i++)
            {
                boss.cages[i] = Cage(arena.transform, i);
                boss.sisters[i] = Sister(arena.transform, i, i == 1 ? CenterSisterHealth : SideSisterHealth);
            }
            if (level != null) level.sisters = boss;
        }

        // ---------- Arte ----------

        private static void PrepareArt()
        {
            foreach (string path in Paths("capataza")) Configure(path, new Vector2(0.5f, 8f / 264f), SisterPpu, FilterMode.Point);
            foreach (string path in Paths("efectos")) Configure(path, new Vector2(0.5f, path.Contains("polvo") ? 0.05f : 0.5f), FxPpu, FilterMode.Point);
            foreach (string path in Paths("palcos")) Configure(path, new Vector2(0.5f, 0.5f), CagePpu, FilterMode.Point);
        }

        private static string[] Paths(string folder) =>
            AssetDatabase.FindAssets("t:Texture2D", new[] { Art + folder }).Select(AssetDatabase.GUIDToAssetPath).ToArray();

        private static void Configure(string path, Vector2 pivot, int ppu, FilterMode filter)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = filter;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;   // necesario para la cadena en mosaico
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + path + ".png");
        private static Sprite Frame(int row, int col) => Load($"capataza/capataza_r{row}_{col}");
        private static Sprite[] Row(int row, int from, int to) => Enumerable.Range(from, to - from + 1).Select(c => Frame(row, c)).ToArray();
        private static Sprite[] Fx(string name, int count) => Enumerable.Range(0, count).Select(i => Load($"efectos/{name}_{i}")).ToArray();

        // ---------- Palcos ----------

        private static CapatazaCage Cage(Transform parent, int index)
        {
            var go = new GameObject($"Palco {index + 1}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(CageX[index], CageRestY, 1);
            var cage = go.AddComponent<CapatazaCage>();
            cage.cage = Renderer(go.transform, "Jaula", Load($"palcos/palco_{index}"), Vector2.zero, -6);
            float half = cage.cage.sprite.bounds.extents.y;
            cage.topOffset = half - 0.1f;
            cage.restY = CageRestY; cage.raisedY = CageRaisedY; cage.anchorY = ChainAnchorY;

            Sprite chain = Load("palcos/cadena");
            float width = cage.cage.sprite.bounds.extents.x * 0.62f;
            // Cada cadena: una pila de tramos (los necesarios para llegar al techo aun con el palco abajo del todo).
            int links = Mathf.CeilToInt((ChainAnchorY - (CageRestY - 4f)) / chain.bounds.size.y) + 2;
            cage.chains = new[] { -width, width }.Select(x =>
            {
                var holder = new GameObject("Cadena").transform;
                holder.SetParent(go.transform, false);
                holder.localPosition = new Vector3(x, half, 0);
                for (int k = 0; k < links; k++) Renderer(holder, "Tramo", chain, Vector2.up * k * chain.bounds.size.y, -7);
                return holder;
            }).ToArray();

            // La capataza sentada dentro, en el banco (detrás de los barrotes).
            // Sentada sobre el piso de la jaula, delante del fondo de la jaula (el piso ocupa ~1/6 inferior del dibujo).
            cage.seated = Renderer(go.transform, "Capataza sentada", Frame(0, 0), new Vector2(0.35f, -half + half * 0.42f), -5);
            cage.seated.transform.localScale = Vector3.one * 0.85f;
            cage.seatedFrames = go.AddComponent<SpriteFrames>();
            cage.seatedFrames.target = cage.seated;
            cage.sitting = Row(0, 0, 3);
            cage.standing = Row(0, 4, 7);
            cage.seated.flipX = index == 2;   // la de la derecha mira hacia el centro
            return cage;
        }

        // ---------- Hermanas ----------

        private static CapatazaSister Sister(Transform parent, int index, int health)
        {
            var go = new GameObject($"Capataza {index + 1}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(CageX[index], CageRestY, 0);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.offset = new Vector2(0, 1.2f);
            box.size = new Vector2(1.2f, 2.3f);

            var s = go.AddComponent<CapatazaSister>();
            s.maxHealth = health;
            s.body = Renderer(go.transform, "Visual", Frame(2, 0), Vector2.zero, 21);
            s.body.enabled = false;   // fuera de la pelea no se ve (ya están sentadas en sus palcos)
            s.frames = go.AddComponent<SpriteFrames>();
            s.frames.target = s.body;

            s.guard = Row(2, 0, 7); s.jump = Row(1, 4, 7);
            s.lungeWindup = Row(3, 0, 2); s.lunge = Row(3, 3, 4); s.lungeStop = Row(3, 5, 6);
            s.cling = Row(4, 0, 1); s.diveWindup = Row(4, 2, 3); s.dive = Row(4, 4, 5); s.land = Row(4, 6, 7);
            s.throwWindup = Row(5, 0, 2); s.throwing = Row(5, 3, 4); s.waitCatch = Row(5, 4, 4); s.catching = Row(5, 5, 6);
            s.hurt = Row(6, 0, 1); s.kneel = Row(6, 2, 4); s.bow = Row(6, 5, 7); s.retreat = Row(7, 0, 4);
            s.spin = Fx("pico_giro", 8); s.dust = Fx("polvo", 6); s.spark = Fx("chispa", 4); s.trail = Fx("estela", 6);
            s.leftX = ArenaLeftX; s.rightX = ArenaRightX; s.floorY = ArenaFloorY; s.wallTopY = ArenaWallTopY;
            return s;
        }

        private static SpriteRenderer Renderer(Transform parent, string name, Sprite sprite, Vector2 local, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            return r;
        }
    }
}

namespace JuanCapi.Editor
{
    public static class MinerTownWithCapatazas
    {
        /// <summary>
        /// Reconstruye MinerTown con su decoración de entornos V2 (conservado por compatibilidad con MineValidation).
        /// Las Capatazas ahora viven en La Mansión (ver MansionBuilder.Build).
        /// </summary>
        [UnityEditor.MenuItem("Juan Capi/Nivel 3/Construir MinerTown (entornos V2)")]
        public static void Build()
        {
            MineBuilder.Build();
            EnvironmentArtUpgrade.ApplyToMinerTown();
        }
    }
}
