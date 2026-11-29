using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuanCapi
{
    /// <summary>HUD propio de Concentración (energía estilo alma de Hollow Knight), ubicado debajo de los corazones.</summary>
    public sealed class FocusMeter : MonoBehaviour
    {
        private const float ReferenceWidth = 1280f; // Ancho de referencia compartido con GameInterface
        private const float ReferenceHeight = 720f; // Alto de referencia compartido con GameInterface
        private const float Aspect16x9 = 16f / 9f; // Relación de aspecto de referencia para el CanvasScaler
        private const int CanvasSortingOrder = 99; // Debajo del orden 100 de menús/toasts de GameInterface para no taparlos nunca

        // Posición y dimensiones en la zona segura 1280x720 (arriba a la izquierda, justo debajo de la caja de corazones y=20..136).
        private const float PanelX = 24f; // Alineado con el borde izquierdo del panel de corazones
        private const float PanelY = 140f; // Debajo del panel de corazones (termina en y = 136)
        private const float PanelWidth = 248f; // Ancho compacto para mostrar los 3 segmentos de energía y el atajo
        private const float PanelHeight = 32f; // Alto compacto del medidor
        private const float BarX = 10f; // Margen izquierdo interno de la barra
        private const float BarY = 9f; // Margen superior interno de la barra
        private const float BarWidth = 178f; // Ancho de la barra principal de energía (0..99)
        private const float BarHeight = 14f; // Alto de la barra principal
        private const float ProgressHeight = 3f; // Alto de la sub-barra de canalización de curación
        private const float ProgressGap = 2f; // Separación vertical entre la barra de energía y el progreso de curación
        private const float FocusSegments = 3f; // Tres cargas de curación en la barra (33, 66, 99)
        private const float DividerWidth = 2f; // Grosor de las marcas en 33 y 66
        private const float LabelX = 194f; // Posición X de la etiqueta de tecla/botón
        private const float LabelWidth = 46f; // Ancho reservado para mostrar F o B
        private const int LabelFontSize = 14; // Tamaño de fuente legible para el indicador de botón
        private const float PulseFrequency = 10f; // Frecuencia de pulso visual mientras se canaliza curación
        private const float PulseMinFactor = 0.72f; // Brillo mínimo del pulso de canalización
        private const float PulseAmplitude = 0.28f; // Amplitud del pulso de canalización

        private static readonly Color PanelBackground = new Color(0.025f, 0.08f, 0.09f, 0.85f); // Mismo fondo oscuro del HUD principal
        private static readonly Color TrackColor = new Color(0.11f, 0.19f, 0.21f, 0.92f); // Fondo vacío de la barra de energía
        private static readonly Color ReadyFillColor = new Color(0.92f, 0.98f, 1f, 0.96f); // Blanco luminoso cuando hay >= 33 para curar
        private static readonly Color LowFillColor = new Color(0.46f, 0.62f, 0.66f, 0.82f); // Tono apagado cuando falta energía (< 33)
        private static readonly Color ChannelProgressColor = new Color(0.39f, 0.95f, 0.88f, 1f); // Cian brillante para el progreso de 1 s
        private static readonly Color DividerColor = new Color(0.03f, 0.09f, 0.11f, 0.95f); // Separador oscuro en cada tercio (33 y 66)
        private static readonly Color KeyReadyColor = new Color(0.91f, 0.76f, 0.43f, 1f); // Dorado cuando se puede concentrar
        private static readonly Color KeyMutedColor = new Color(0.55f, 0.66f, 0.68f, 0.8f); // Gris claro cuando no alcanza energía

        private static FocusMeter instance;
        private CanvasScaler scaler;
        private GameObject rootPanel;
        private Image energyFill, channelFill;
        private Text keyLabel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (instance != null) return;
            var go = new GameObject("Juan Capi • Medidor de Concentración");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FocusMeter>();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            BuildUi();
        }

        private void OnDestroy() { if (instance == this) instance = null; }

        private void BuildUi()
        {
            var canvasGo = new GameObject("Canvas Concentración", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder;
            scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);

            var stageGo = new GameObject("Zona segura", typeof(RectTransform));
            stageGo.transform.SetParent(canvasGo.transform, false);
            var stage = stageGo.GetComponent<RectTransform>();
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.sizeDelta = new Vector2(ReferenceWidth, ReferenceHeight);

            var panelRt = CreateRect("Panel Concentración", stage, PanelX, PanelY, PanelWidth, PanelHeight);
            rootPanel = panelRt.gameObject;
            var bg = panelRt.gameObject.AddComponent<Image>();
            bg.color = PanelBackground;
            bg.raycastTarget = false;
            AdventureFrame.Add(panelRt);

            CreateBox("Fondo barra", panelRt, BarX, BarY, BarWidth, BarHeight, TrackColor);
            energyFill = CreateBox("Energía", panelRt, BarX, BarY, 0f, BarHeight, ReadyFillColor);

            // Marcas en 33 y 66 para indicar las 3 dosis posibles de curación.
            CreateBox("Marca 33", panelRt, BarX + BarWidth / FocusSegments - DividerWidth * 0.5f, BarY, DividerWidth, BarHeight, DividerColor);
            CreateBox("Marca 66", panelRt, BarX + BarWidth * 2f / FocusSegments - DividerWidth * 0.5f, BarY, DividerWidth, BarHeight, DividerColor);

            channelFill = CreateBox("Progreso curación", panelRt, BarX, BarY + BarHeight + ProgressGap, 0f, ProgressHeight, ChannelProgressColor);
            channelFill.gameObject.SetActive(false);

            var labelRt = CreateRect("Atajo", panelRt, LabelX, 0f, LabelWidth, PanelHeight);
            keyLabel = labelRt.gameObject.AddComponent<Text>();
            keyLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            keyLabel.fontSize = LabelFontSize;
            keyLabel.alignment = TextAnchor.MiddleCenter;
            keyLabel.color = KeyMutedColor;
            keyLabel.raycastTarget = false;

            rootPanel.SetActive(false);
        }

        private void Update()
        {
            if (scaler != null)
                scaler.matchWidthOrHeight = Screen.width / (float)Math.Max(1, Screen.height) < Aspect16x9 ? 0f : 1f;

            var game = GameRuntime.Instance;
            var player = game != null ? game.Player : null;
            bool visible = game != null && game.Data != null && player != null && !game.Busy &&
                           game.UI != null && !game.UI.IsOpen && SwampLevel.Current?.Diving != true && !player.isDead;
            if (rootPanel.activeSelf != visible) rootPanel.SetActive(visible);
            if (!visible) return;

            int energy = player.FocusEnergy;
            float fillRatio = Mathf.Clamp01(energy / (float)PlayerController.FocusMax);
            energyFill.rectTransform.sizeDelta = new Vector2(BarWidth * fillRatio, BarHeight);

            bool canHeal = energy >= PlayerController.FocusHealCost;
            Color barColor = canHeal ? ReadyFillColor : LowFillColor;
            if (player.IsFocusing)
            {
                bool reduced = game.Settings != null && game.Settings.reducedFlashes;
                float pulse = reduced ? 1f : PulseMinFactor + PulseAmplitude * Mathf.Sin(Time.unscaledTime * PulseFrequency);
                barColor = new Color(barColor.r, barColor.g, barColor.b, Mathf.Clamp01(pulse));
            }
            energyFill.color = barColor;

            channelFill.gameObject.SetActive(player.IsFocusing);
            if (player.IsFocusing)
                channelFill.rectTransform.sizeDelta = new Vector2(BarWidth * player.FocusProgress, ProgressHeight);

            keyLabel.text = "[" + GameInput.Label("Concentrar") + "]";
            keyLabel.color = canHeal ? KeyReadyColor : KeyMutedColor;
        }

        private static RectTransform CreateRect(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static Image CreateBox(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            var img = CreateRect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}
