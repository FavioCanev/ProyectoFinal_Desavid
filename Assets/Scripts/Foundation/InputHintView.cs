using UnityEngine;
using UnityEngine.UI;

namespace JuanCapi
{
    public sealed class InputHintView : MonoBehaviour
    {
        public string action;
        public Text label;
        public SymbolGraphic mouse;
        private const int LeftMouseButtonIndex = 0; // Índice de botón izquierdo del ratón para SymbolGraphic
        private const int RightMouseButtonIndex = 1; // Índice de botón derecho del ratón para SymbolGraphic
        private const string FallbackLabel = "—"; // Texto de reserva si una acción no tiene botón o tecla asignada
        private const string ConsumableAction = "Consumible"; // Acción de uso rápido de fruta medicinal con mando
        private const string ConcentrarAction = "Concentrar"; // Acción canónica de curación estilo Hollow Knight
        private const string R3GamepadLabel = "R3"; // Etiqueta visible del stick derecho en el mando para la fruta
        private string previousAction;
        private KeyCode previousKey = (KeyCode)(-1);
        private bool previousGamepad;
        private void Update()
        {
            string act = action;
            bool pad = GameInput.UsingGamepad;
            var key = GameInput.Key(act);
            if (act == previousAction && pad == previousGamepad && (pad || key == previousKey)) return;
            previousAction = act; previousGamepad = pad; previousKey = key;
            if (pad)
            {
                if (mouse != null) mouse.gameObject.SetActive(false);
                if (label != null)
                {
                    label.gameObject.SetActive(true);
                    string text = GameInput.Label(act);
                    label.text = string.IsNullOrEmpty(text) || text == FallbackLabel ? (act == ConcentrarAction ? "B" : act == ConsumableAction ? R3GamepadLabel : FallbackLabel) : text;
                }
                return;
            }
            bool pointer = key == KeyCode.Mouse0 || key == KeyCode.Mouse1;
            if (mouse != null)
            {
                mouse.gameObject.SetActive(pointer);
                if (pointer) { mouse.mouseButton = key == KeyCode.Mouse0 ? LeftMouseButtonIndex : RightMouseButtonIndex; mouse.SetVerticesDirty(); }
            }
            if (label != null)
            {
                label.gameObject.SetActive(!pointer);
                if (!pointer)
                {
                    string text = key == KeyCode.LeftControl ? "Ctrl" : key == KeyCode.None ? (act == ConsumableAction ? "" : FallbackLabel) : GameInput.Label(act);
                    label.text = string.IsNullOrEmpty(text) ? (act == ConsumableAction ? "" : FallbackLabel) : text;
                }
            }
        }
    }
}
