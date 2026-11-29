using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JuanCapi.Editor
{
    /// <summary>
    /// Fábrica de editor para los mineros de La Mansión (Pico, Dinamitero y Élite):
    /// configura la importación del arte la primera vez (Sprite Single, Point, PPU a escala real y pivote en pies)
    /// y arma el GameObject listo con collider, SpriteRenderer, SpriteFrames y MinerEnemy.
    /// </summary>
    public static class MinerFactory
    {
        private const string MinerArt = "Assets/Art/Mansion/Minero/";
        private const string EliteArt = "Assets/Art/Mansion/MineroJefe/";
        private const int MinerPpu = 90; // 161 px visibles / 90 ≈ 1.79 u (~1.8 u de alto para minero normal)
        private const int ElitePpu = 70; // ~168 px visibles / 70 ≈ 2.40 u (~x1.3 respecto al minero normal)
        private const int DynamitePpu = 64; // 33x25 px / 64 ≈ 0.52x0.39 u para lectura clara en vuelo
        private const int MinerSortingOrder = 20; // Mismo orden base que los demás enemigos del proyecto
        private const int EliteSortingOrder = 21; // Ligeramente por delante de mineros normales en grupos
        private const int PickaxeHealth = 4; // Salud base del minero de pico
        private const int DynamiterHealth = 3; // Salud base del dinamitero
        private const int EliteHealth = 12; // Salud base del minero élite
        private const float PivotEpsilon = 0.0005f; // Tolerancia para evitar reimportar texturas ya configuradas
        private static readonly Vector2 FeetPivot = new Vector2(0.5f, 8f / 260f); // Pies a 8 px del borde inferior del cuadro
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f); // Centro exacto para giro limpio de la dinamita
        private static readonly Vector2 NormalColliderSize = new Vector2(0.95f, 1.75f); // Cuerpo ajustado al minero (~1.8 u)
        private static readonly Vector2 NormalColliderOffset = new Vector2(0f, 0.875f); // Mitad de altura sobre los pies
        private static readonly Vector2 EliteColliderSize = new Vector2(1.45f, 2.3f); // Cuerpo ajustado al élite (~2.4 u)
        private static readonly Vector2 EliteColliderOffset = new Vector2(0f, 1.15f); // Mitad de altura sobre los pies
        private static readonly Color DynamiterTint = new Color(1f, 0.86f, 0.74f, 1f); // Tinte cálido sutil para distinguirlo del de pico

        private static bool artPrepared;

        public static MinerEnemy Create(Transform parent, MinerEnemy.MinerKind kind, Vector3 position, float left, float right, string persistentId)
        {
            EnsureArtPrepared();
            bool elite = kind == MinerEnemy.MinerKind.Elite;
            string label = elite ? "Minero Élite" : kind == MinerEnemy.MinerKind.Dynamiter ? "Minero Dinamitero" : "Minero de Pico";
            var go = new GameObject(string.IsNullOrWhiteSpace(persistentId) ? label : $"{label} · {persistentId}");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;

            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = elite ? EliteColliderSize : NormalColliderSize;
            box.offset = elite ? EliteColliderOffset : NormalColliderOffset;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sortingOrder = elite ? EliteSortingOrder : MinerSortingOrder;
            sr.color = kind == MinerEnemy.MinerKind.Dynamiter ? DynamiterTint : Color.white;

            var frames = go.AddComponent<SpriteFrames>();
            frames.target = sr;

            var miner = go.AddComponent<MinerEnemy>();
            miner.kind = kind;
            miner.left = left;
            miner.right = right;
            miner.persistentId = persistentId;
            miner.health = elite ? EliteHealth : kind == MinerEnemy.MinerKind.Dynamiter ? DynamiterHealth : PickaxeHealth;
            miner.body = sr;
            miner.frames = frames;
            AssignSprites(miner, elite);
            if (miner.idle != null && miner.idle.Length > 0) sr.sprite = miner.idle[0];
            var fit = go.AddComponent<SpriteColliderFit>();
            fit.Configure(sr, box, true);
            return miner;
        }

        private static void EnsureArtPrepared()
        {
            if (artPrepared && Load(MinerArt + "minero_r0_0") != null && Load(EliteArt + "jefe_r0_0") != null) return;
            ConfigureFolder(MinerArt, "minero", FeetPivot, MinerPpu);
            Configure(MinerArt + "dinamita.png", CenterPivot, DynamitePpu);
            ConfigureFolder(EliteArt, "jefe", FeetPivot, ElitePpu);
            artPrepared = true;
        }

        private static void ConfigureFolder(string folder, string prefix, Vector2 pivot, int ppu)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path).StartsWith(prefix + "_r")) Configure(path, pivot, ppu);
            }
        }

        private static void Configure(string path, Vector2 pivot, int ppu)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool same = importer.textureType == TextureImporterType.Sprite &&
                        importer.spriteImportMode == SpriteImportMode.Single &&
                        Mathf.Approximately(importer.spritePixelsPerUnit, ppu) &&
                        importer.filterMode == FilterMode.Point &&
                        !importer.mipmapEnabled &&
                        importer.alphaIsTransparency &&
                        importer.isReadable &&
                        importer.textureCompression == TextureImporterCompression.Uncompressed &&
                        settings.spriteAlignment == (int)SpriteAlignment.Custom &&
                        Vector2.Distance(settings.spritePivot, pivot) < PivotEpsilon &&
                        settings.spriteMeshType == SpriteMeshType.FullRect;
            if (same) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void AssignSprites(MinerEnemy m, bool elite)
        {
            if (elite)
            {
                m.idle = Row(EliteArt, "jefe", 0, 0, 5);
                m.walk = Row(EliteArt, "jefe", 1, 1, 6);
                m.windup = Row(EliteArt, "jefe", 2, 0, 0);
                m.strike = Row(EliteArt, "jefe", 2, 1, 2);
                m.leap = Row(EliteArt, "jefe", 2, 3, 3);
                m.slam = Row(EliteArt, "jefe", 2, 4, 4);
                m.hurt = Row(EliteArt, "jefe", 3, 0, 2);
                m.dead = Row(EliteArt, "jefe", 3, 5, 6);
            }
            else
            {
                m.idle = Row(MinerArt, "minero", 0, 0, 9);
                m.walk = Row(MinerArt, "minero", 1, 0, 9);
                m.windup = Row(MinerArt, "minero", 2, 1, 1);
                m.strike = Row(MinerArt, "minero", 2, 2, 4);
                m.throwClip = Row(MinerArt, "minero", 2, 5, 8);
                m.leap = Row(MinerArt, "minero", 1, 2, 3);
                m.slam = Row(MinerArt, "minero", 2, 2, 4);
                m.hurt = Row(MinerArt, "minero", 3, 1, 2);
                m.dead = Row(MinerArt, "minero", 3, 3, 5);
                m.dynamiteSprite = Load(MinerArt + "dinamita");
            }
        }

        private static Sprite Load(string pathWithoutExt) => AssetDatabase.LoadAssetAtPath<Sprite>(pathWithoutExt + ".png");
        private static Sprite[] Row(string folder, string prefix, int row, int from, int to) =>
            Enumerable.Range(from, to - from + 1).Select(c => Load($"{folder}{prefix}_r{row}_{c}")).Where(s => s != null).ToArray();
    }
}
