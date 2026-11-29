using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Animación simple por listas de cuadros (sin Animator): la usan Las Capatazas, sus palcos y sus efectos.
    /// </summary>
    public sealed class SpriteFrames : MonoBehaviour
    {
        public SpriteRenderer target;
        private Sprite[] frames;
        private float fps, started;
        private bool loop;

        public bool Finished => frames != null && !loop && (Time.time - started) * fps >= frames.Length;

        public void Play(Sprite[] clip, float framesPerSecond, bool repeat, bool restart = false)
        {
            if (clip == null || clip.Length == 0) return;
            if (!restart && clip == frames) return;
            frames = clip; fps = framesPerSecond; loop = repeat; started = Time.time;
            target.sprite = frames[0];
        }

        private void Update()
        {
            if (frames == null) return;
            int i = Mathf.FloorToInt((Time.time - started) * fps);
            target.sprite = frames[loop ? i % frames.Length : Mathf.Min(i, frames.Length - 1)];
        }

        /// <summary>Efecto de una sola pasada (polvo, chispa, estela) que se destruye al terminar.</summary>
        public static void OneShot(Sprite[] clip, Vector3 position, float fps, float scale = 1, bool flip = false, int order = 30)
        {
            if (clip == null || clip.Length == 0) return;
            var go = new GameObject("Efecto · " + clip[0].name);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * scale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order; renderer.flipX = flip;
            var frames = go.AddComponent<SpriteFrames>();
            frames.target = renderer;
            frames.Play(clip, fps, false);
            Destroy(go, clip.Length / fps + 0.05f);
        }
    }
}
