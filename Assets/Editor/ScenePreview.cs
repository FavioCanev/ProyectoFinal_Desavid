using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JuanCapi.Editor
{
    /// <summary>
    /// Captura de una escena desde una posición de cámara, sin jugar (para revisar arte y colocación).
    /// Uso en batch: -executeMethod JuanCapi.Editor.ScenePreview.Run -scene Assets/Scenes/MinerTown.unity -at 184,4.6,7.5 -out Logs/arena.png
    /// </summary>
    public static class ScenePreview
    {
        public static void Run()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            string Arg(string key) => a[System.Array.IndexOf(a, key) + 1];
            EditorSceneManager.OpenScene(Arg("-scene"));
            var v = System.Array.ConvertAll(Arg("-at").Split(','), float.Parse);
            foreach (var cage in Object.FindObjectsByType<CapatazaCage>(FindObjectsSortMode.None)) cage.SendMessage("LayoutChains");
            if (a.Length > 0 && System.Array.IndexOf(a, "-showSisters") >= 0)
                foreach (var s in Object.FindObjectsByType<CapatazaSister>(FindObjectsSortMode.None)) { s.body.enabled = true; s.transform.position = new Vector3(s.transform.position.x, 0); }
            foreach (var cage in Object.FindObjectsByType<CapatazaCage>(FindObjectsSortMode.None))
                foreach (var r in cage.GetComponentsInChildren<SpriteRenderer>(true))
                    Debug.Log($"[DIAG] {cage.name}/{r.name} sprite={(r.sprite ? r.sprite.name + " tex=" + r.sprite.texture.name + " " + r.sprite.texture.width + "x" + r.sprite.texture.height : "null")} enabled={r.enabled} active={r.gameObject.activeInHierarchy} draw={r.drawMode} bounds={r.bounds.size}");
            if (System.Array.IndexOf(a, "-noChains") >= 0)
                foreach (var cage in Object.FindObjectsByType<CapatazaCage>(FindObjectsSortMode.None)) foreach (var c in cage.chains) c.gameObject.SetActive(false);
            foreach (var cage in Object.FindObjectsByType<CapatazaCage>(FindObjectsSortMode.None))
            {
                var t = cage.cage.sprite.texture;
                Debug.Log($"[DIAG2] {t.name} fmt={t.format} mips={t.mipmapCount} gfx={t.GetNativeTexturePtr()} mat={cage.cage.sharedMaterial?.name} shader={cage.cage.sharedMaterial?.shader?.name} layer={cage.cage.sortingLayerName} mask={cage.cage.maskInteraction} z={cage.cage.transform.position.z}");
            }
            var cam = Camera.main;
            cam.transform.position = new Vector3(v[0], v[1], -10);
            cam.orthographicSize = v[2];
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            Directory.CreateDirectory(Path.GetDirectoryName(Arg("-out")));
            File.WriteAllBytes(Arg("-out"), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
        }
    }
}
