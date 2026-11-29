using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JuanCapi
{
    /// <summary>API compartida de sensación de impacto: hitstop, sacudida de cámara y destello blanco de sprites.</summary>
    public static class GameFeel
    {
        // Congelación casi total sin usar exactamente 0 para distinguirlo internamente, o 0 controlado con bandera de pausa.
        private const float PauseTimeScaleEpsilon = 0.001f; // Umbral para detectar si el juego ya está pausado en menú (timeScale == 0)
        private const float HitstopTimeScale = 0f; // Escala de tiempo aplicada durante el hitstop
        private const float MinEffectDuration = 0.001f; // Duración mínima válida para disparar cualquier efecto
        private const float ReducedShakeFactor = 0f; // Factor de sacudida cuando el ajuste de vibración de cámara está desactivado
        private const float FlashOverbright = 2.6f; // Multiplicador de brillo para sprites con shader personalizado (WhiteKeySprite)
        private const float ReducedFlashBlend = 0.45f; // Intensidad suavizada del destello cuando está activo Destellos reducidos
        private static readonly Color WhiteFlashColor = Color.white; // Color blanco puro para material de silueta de destello
        private static readonly Color FallbackFlashColor = new Color(FlashOverbright, FlashOverbright, FlashOverbright, 1f); // Tinte claro sobreexpuesto de respaldo
        private static readonly Color ReducedFlashColor = new Color(1f, 0.96f, 0.9f, 1f); // Tinte suave para accesibilidad con destellos reducidos

        private static GameFeelRunner runner;
        private static Material whiteFlashMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { runner = null; whiteFlashMaterial = null; }

        public static void Hitstop(float seconds)
        {
            if (seconds < MinEffectDuration) return;
            EnsureRunner().TriggerHitstop(seconds);
        }

        public static void Shake(float amplitude, float seconds)
        {
            if (amplitude <= 0f || seconds < MinEffectDuration) return;
            if (GameRuntime.Instance?.Settings != null && !GameRuntime.Instance.Settings.cameraShake)
            {
                if (ReducedShakeFactor <= 0f) return;
                amplitude *= ReducedShakeFactor;
            }
            EnsureRunner().TriggerShake(amplitude, seconds);
        }

        public static void Flash(SpriteRenderer[] renderers, float seconds)
        {
            if (renderers == null || renderers.Length == 0 || seconds < MinEffectDuration) return;
            EnsureRunner().TriggerFlash(renderers, seconds);
        }

        private static GameFeelRunner EnsureRunner()
        {
            if (runner != null) return runner;
            var go = new GameObject("Juan Capi • GameFeel");
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<GameFeelRunner>();
            return runner;
        }

        private static Material GetWhiteFlashMaterial()
        {
            if (whiteFlashMaterial != null) return whiteFlashMaterial;
            var shader = Shader.Find("GUI/Text Shader");
            if (shader != null) whiteFlashMaterial = new Material(shader) { name = "GameFeel · Flash" };
            return whiteFlashMaterial;
        }

        // Orden 500: LateUpdate se ejecuta después de CameraFollow, SierraCamera, SwampCamera, MineCamera, PlayerArtDriver y AnimatedActor.
        [DefaultExecutionOrder(500)]
        private sealed class GameFeelRunner : MonoBehaviour
        {
            private sealed class FlashEntry
            {
                public SpriteRenderer renderer;
                public Material originalMaterial;
                public Color originalColor;
                public bool useWhiteMaterial;
                public float remaining;
            }

            private bool hitstopActive;
            private float hitstopRemaining, savedTimeScale = 1f;
            private float shakeRemaining, shakeDuration, shakeAmplitude;
            private Camera shakeCamera;
            private Vector3 appliedShakeOffset;
            private readonly List<FlashEntry> flashes = new List<FlashEntry>();

            private static bool IsMenuPaused => GameRuntime.Instance != null && (GameRuntime.Instance.Busy || (GameRuntime.Instance.UI != null && GameRuntime.Instance.UI.IsOpen));

            private void OnEnable() { SceneManager.sceneUnloaded += OnSceneUnloaded; }
            private void OnDisable() { SceneManager.sceneUnloaded -= OnSceneUnloaded; ClearShakeOffset(); RestoreAllFlashes(); EndHitstopIfSafe(); }
            private void OnDestroy() { if (runner == this) runner = null; }
            private void OnSceneUnloaded(Scene scene) { ClearShakeOffset(); shakeCamera = null; shakeRemaining = 0f; }

            public void TriggerHitstop(float seconds)
            {
                if (IsMenuPaused) return;
                // Si el juego ya está pausado en menú (timeScale == 0 sin hitstop activo), nunca lo tocamos.
                if (!hitstopActive && Time.timeScale <= PauseTimeScaleEpsilon) return;
                if (!hitstopActive)
                {
                    savedTimeScale = Time.timeScale;
                    hitstopActive = true;
                    hitstopRemaining = seconds;
                    Time.timeScale = HitstopTimeScale;
                }
                else
                {
                    // No acumular hitstops: conservamos la duración mayor pendiente.
                    if (seconds > hitstopRemaining) hitstopRemaining = seconds;
                }
            }

            public void TriggerShake(float amplitude, float seconds)
            {
                if (IsMenuPaused) return;
                if (shakeRemaining <= 0f)
                {
                    shakeAmplitude = amplitude;
                    shakeDuration = seconds;
                    shakeRemaining = seconds;
                }
                else
                {
                    shakeAmplitude = Mathf.Max(shakeAmplitude, amplitude);
                    shakeRemaining = Mathf.Max(shakeRemaining, seconds);
                    shakeDuration = Mathf.Max(shakeDuration, shakeRemaining);
                }
            }

            public void TriggerFlash(SpriteRenderer[] renderers, float seconds)
            {
                var mat = GetWhiteFlashMaterial();
                for (int i = 0; i < renderers.Length; i++)
                {
                    var sr = renderers[i];
                    if (sr == null) continue;
                    FlashEntry existing = null;
                    for (int j = 0; j < flashes.Count; j++) if (flashes[j].renderer == sr) { existing = flashes[j]; break; }
                    if (existing != null)
                    {
                        existing.remaining = Mathf.Max(existing.remaining, seconds);
                        ApplyFlashVisual(existing);
                        continue;
                    }
                    bool isCustomKeyShader = sr.sharedMaterial != null && sr.sharedMaterial.shader != null && sr.sharedMaterial.shader.name.Contains("WhiteKey");
                    var entry = new FlashEntry
                    {
                        renderer = sr,
                        originalMaterial = sr.sharedMaterial,
                        originalColor = sr.color,
                        useWhiteMaterial = mat != null && !isCustomKeyShader,
                        remaining = seconds
                    };
                    flashes.Add(entry);
                    ApplyFlashVisual(entry);
                }
            }

            private void Update()
            {
                // Retiramos el offset de cámara antes de que las cámaras de nivel ejecuten su LateUpdate en este frame.
                ClearShakeOffset();
                if (hitstopActive)
                {
                    if (IsMenuPaused) { hitstopActive = false; hitstopRemaining = 0f; }
                    else
                    {
                        hitstopRemaining -= Time.unscaledDeltaTime;
                        if (hitstopRemaining <= 0f) EndHitstopIfSafe();
                    }
                }
            }

            private void LateUpdate()
            {
                UpdateShake();
                UpdateFlashes();
            }

            private void UpdateShake()
            {
                if (shakeRemaining <= 0f) return;
                if (IsMenuPaused) { shakeRemaining = 0f; return; }
                shakeRemaining -= Time.unscaledDeltaTime;
                if (shakeRemaining <= 0f) { shakeRemaining = 0f; return; }
                var cam = Camera.main;
                if (cam == null) return;
                float decay = shakeDuration > 0f ? Mathf.Clamp01(shakeRemaining / shakeDuration) : 0f;
                Vector2 random = Random.insideUnitCircle * (shakeAmplitude * decay);
                appliedShakeOffset = new Vector3(random.x, random.y, 0f);
                shakeCamera = cam;
                cam.transform.position += appliedShakeOffset;
            }

            private void ClearShakeOffset()
            {
                if (shakeCamera != null && appliedShakeOffset != Vector3.zero)
                    shakeCamera.transform.position -= appliedShakeOffset;
                appliedShakeOffset = Vector3.zero;
            }

            private void UpdateFlashes()
            {
                for (int i = flashes.Count - 1; i >= 0; i--)
                {
                    var entry = flashes[i];
                    if (entry.renderer == null) { flashes.RemoveAt(i); continue; }
                    entry.remaining -= Time.unscaledDeltaTime;
                    if (entry.remaining <= 0f)
                    {
                        RestoreFlash(entry);
                        flashes.RemoveAt(i);
                    }
                    else
                    {
                        ApplyFlashVisual(entry);
                    }
                }
            }

            private static void ApplyFlashVisual(FlashEntry entry)
            {
                bool reduced = GameRuntime.Instance?.Settings != null && GameRuntime.Instance.Settings.reducedFlashes;
                if (entry.useWhiteMaterial && !reduced)
                {
                    entry.renderer.sharedMaterial = GetWhiteFlashMaterial();
                    entry.renderer.color = WhiteFlashColor;
                }
                else
                {
                    entry.renderer.sharedMaterial = entry.originalMaterial;
                    entry.renderer.color = reduced ? Color.Lerp(entry.originalColor, ReducedFlashColor, ReducedFlashBlend) : FallbackFlashColor;
                }
            }

            private static void RestoreFlash(FlashEntry entry)
            {
                if (entry.renderer == null) return;
                entry.renderer.sharedMaterial = entry.originalMaterial;
                entry.renderer.color = entry.originalColor;
            }

            private void RestoreAllFlashes()
            {
                for (int i = 0; i < flashes.Count; i++) RestoreFlash(flashes[i]);
                flashes.Clear();
            }

            private void EndHitstopIfSafe()
            {
                if (!hitstopActive) return;
                hitstopActive = false;
                hitstopRemaining = 0f;
                if (!IsMenuPaused) Time.timeScale = savedTimeScale;
            }
        }
    }
}
