using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace JuanCapi
{
    [Serializable] public sealed class KeyBinding { public string action; public KeyCode key; public KeyBinding(string a, KeyCode k) { action = a; key = k; } }
    [Serializable] public sealed class GameSettings
    {
        public float master = .8f, music = .7f, effects = .8f;
        public float ambience=.65f;
        public float uiScale = 1, subtitleScale = 1;
        public bool cameraShake = true, reducedFlashes, fullscreen;
        public int width = 1280, height = 720;
        public bool vsync = true;
        public List<KeyBinding> bindings = Defaults();
        public static List<KeyBinding> Defaults() => new List<KeyBinding>
        {
            new KeyBinding("Izquierda", KeyCode.A), new KeyBinding("Derecha", KeyCode.D),
            new KeyBinding("Saltar", KeyCode.Space), new KeyBinding("Atacar", KeyCode.Mouse0),
            new KeyBinding("Dash", KeyCode.LeftShift), new KeyBinding("Escudo", KeyCode.Mouse1),
            new KeyBinding("Interactuar", KeyCode.E), new KeyBinding("Concentrar", KeyCode.F),
            new KeyBinding("Cambiar arma", KeyCode.Q), new KeyBinding("Nadar arriba", KeyCode.W),
            new KeyBinding("Nadar abajo", KeyCode.S)
        };
        public KeyCode Key(string action) => bindings.Find(b => b.action == action)?.key ?? KeyCode.None;
        public bool Rebind(string action, KeyCode key)
        {
            if (key == KeyCode.None || key == KeyCode.Escape || key == KeyCode.Tab || key == KeyCode.T || key == KeyCode.Return || !Enum.IsDefined(typeof(KeyCode), key)) return false;
            var binding = bindings.Find(b => b.action == action); if (binding == null) return false;
            var duplicate = bindings.Find(b => b.key == key && b != binding);
            if (duplicate != null) duplicate.key = binding.key;
            binding.key = key; return true;
        }
        public void Normalize()
        {
            ambience = float.IsNaN(ambience) ? .65f : Mathf.Clamp01(ambience);
            master = float.IsNaN(master) ? .8f : Mathf.Clamp01(master);
            music = float.IsNaN(music) ? .7f : Mathf.Clamp01(music);
            effects = float.IsNaN(effects) ? .8f : Mathf.Clamp01(effects);
            uiScale = uiScale >= 1.125f ? 1.25f : 1;
            subtitleScale = subtitleScale >= 1.125f ? 1.25f : 1;
            if (width < 800 || width > 7680 || height < 600 || height > 4320) { width = 1280; height = 720; }
            var defaults = Defaults();
            if (bindings == null || bindings.Count != defaults.Count) { bindings = defaults; return; }
            var keys = new HashSet<KeyCode>(); var actions = new HashSet<string>();
            foreach (var b in bindings)
                if (b == null || !defaults.Exists(d => d.action == b.action) || !actions.Add(b.action) || !keys.Add(b.key) ||
                    !Enum.IsDefined(typeof(KeyCode), b.key) || b.key == KeyCode.None || b.key == KeyCode.Escape || b.key == KeyCode.Tab || b.key == KeyCode.Return)
                { bindings = defaults; return; }
        }
        public static GameSettings Load(string folder)
        {
            try { var result = JsonUtility.FromJson<GameSettings>(File.ReadAllText(Path.Combine(folder, "settings.json"))); result.Normalize(); return result; }
            catch { return new GameSettings(); }
        }
        public bool Save(string folder, out string error)
        {
            try
            {
                Normalize(); Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "settings.json");
                File.WriteAllText(path + ".tmp", JsonUtility.ToJson(this, true));
                if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak"); else File.Move(path + ".tmp", path);
                error = null; return true;
            }
            catch (Exception e) { error = "No se guardaron los ajustes: " + e.Message; return false; }
        }
        public void Apply(bool display = false)
        {
            AudioListener.volume = master; QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = vsync ? -1 : 60;
            if (display && !Application.isBatchMode) Screen.SetResolution(fullscreen?Display.main.systemWidth:width, fullscreen?Display.main.systemHeight:height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }
    public static class GameInput
    {
        #if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static System.Func<string,bool> ValidationDown,ValidationHeld;
        public static System.Func<Vector3> ValidationPointer;
        #endif
        // Soporte de mando Xbox (esquema Hollow Knight). Se usa Input System con nombres calificados para no chocar con otros tipos.
        const float StickDead = .35f, TriggerThreshold = .5f;
        private const string ConsumableAction = "Consumible"; // Nombre de la acción para usar consumibles medicinales (mandarinas)
        private const string ConsumablePadLabel = "R3"; // Etiqueta del botón del stick derecho en mando para consumibles
        static readonly string[] PadActions = { "Izquierda", "Derecha", "Saltar", "Atacar", "Dash", "Escudo", "Interactuar", "Concentrar", "Cambiar arma", "Nadar arriba", "Nadar abajo", ConsumableAction };
        static readonly bool[] padNow = new bool[PadActions.Length], padPrev = new bool[PadActions.Length], padBlocked = new bool[PadActions.Length];
        static int padFrame = -1;
        /// <summary>true si el ultimo dispositivo usado fue el mando (no teclado/raton).</summary>
        public static bool UsingGamepad { get; private set; }
        // Estado del mando para una accion.
        static bool PadRaw(UnityEngine.InputSystem.Gamepad pad, string action, bool held)
        {
            var stick = pad.leftStick.ReadValue(); var dpad = pad.dpad;
            bool up = stick.y > StickDead || dpad.up.isPressed;
            switch (action)
            {
                case "Izquierda": return stick.x < -StickDead || dpad.left.isPressed;
                case "Derecha": return stick.x > StickDead || dpad.right.isPressed;
                case "Nadar arriba": return up;
                case "Nadar abajo": return stick.y < -StickDead || dpad.down.isPressed;
                case "Saltar": return pad.buttonSouth.isPressed;
                case "Atacar": return pad.buttonWest.isPressed;
                case "Dash": return pad.rightTrigger.ReadValue() > TriggerThreshold;
                case "Escudo": return pad.rightShoulder.isPressed;
                case "Concentrar": return pad.buttonEast.isPressed;
                case "Interactuar": return pad.buttonNorth.isPressed;
                case "Cambiar arma": return pad.leftTrigger.ReadValue() > TriggerThreshold;
                case ConsumableAction: return pad.rightStickButton.isPressed;
            }
            return false;
        }
        // Se actualiza una sola vez por frame: guarda el estado anterior (para flancos) y decide el ultimo dispositivo usado.
        static void PadRefresh()
        {
            if (padFrame == Time.frameCount) return; padFrame = Time.frameCount;
            var pad = UnityEngine.InputSystem.Gamepad.current; var kb = UnityEngine.InputSystem.Keyboard.current; var mouse = UnityEngine.InputSystem.Mouse.current;
            for (int i = 0; i < PadActions.Length; i++) { padPrev[i] = padNow[i]; padNow[i] = pad != null && PadRaw(pad, PadActions[i], false); if (padBlocked[i] && !padNow[i]) padBlocked[i] = false; }
            bool kbMouse = (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0 || mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame));
            bool padActive = pad != null && (System.Array.IndexOf(padNow, true) >= 0 || pad.startButton.isPressed || pad.selectButton.isPressed || pad.rightStick.ReadValue().magnitude > StickDead || pad.rightStickButton.isPressed);
            if (kbMouse) UsingGamepad = false; else if (padActive) UsingGamepad = true;
        }
        /// <summary>Actualiza la detección de dispositivo activo (mando vs teclado/ratón) también en menús.</summary>
        public static void PollDevice() { PadRefresh(); }
        /// <summary>Bloquea hasta soltar los botones del mando pulsados al cerrar un menú para que no disparen acciones de juego.</summary>
        public static void SuppressUntilRelease()
        {
            padFrame = -1; PadRefresh();
            for (int i = 0; i < PadActions.Length; i++) padBlocked[i] = padNow[i];
        }
        static bool PadDown(string action) { PadRefresh(); int i = System.Array.IndexOf(PadActions, action); return i >= 0 && !padBlocked[i] && padNow[i] && !padPrev[i]; }
        static bool PadHeld(string action) { PadRefresh(); int i = System.Array.IndexOf(PadActions, action); if (i >= 0 && padBlocked[i]) return false; var pad = UnityEngine.InputSystem.Gamepad.current; return pad != null && PadRaw(pad, action, true); }
        /// <summary>Boton Start recien pulsado (pausa).</summary>
        public static bool StartDown() { var pad = UnityEngine.InputSystem.Gamepad.current; return pad != null && pad.startButton.wasPressedThisFrame; }
        /// <summary>Dirección arriba mantenida (W, flecha arriba, stick o cruceta arriba) para ataques direccionales.</summary>
        public static bool UpHeld() => Held("Nadar arriba") || Input.GetKey(KeyCode.UpArrow);
        /// <summary>Dirección abajo mantenida (S, flecha abajo, stick o cruceta abajo) para ataques hacia abajo/pogo.</summary>
        public static bool DownHeld() => Held("Nadar abajo") || Input.GetKey(KeyCode.DownArrow);
        public static bool Down(string action)
        {
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(ValidationDown!=null)return ValidationDown(action);
            #endif
            var key = Key(action);
            return (key != KeyCode.None && Input.GetKeyDown(key)) || PadDown(action);
        }
        public static bool Held(string action)
        {
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(ValidationHeld!=null)return ValidationHeld(action);
            #endif
            var key = Key(action);
            return (key != KeyCode.None && Input.GetKey(key)) || PadHeld(action);
        }
        public static KeyCode Key(string action) => GameRuntime.Instance?.Settings.Key(action) ?? KeyCode.None;
        public static Vector3 PointerWorld(Vector3 plane)
        {
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(ValidationPointer!=null)return ValidationPointer();
            #endif
            PadRefresh();
            if(UsingGamepad)
            {
                // Con mando: apunta con el stick derecho, o al frente del jugador si esta quieto.
                var aim=UnityEngine.InputSystem.Gamepad.current.rightStick.ReadValue();
                if(aim.magnitude>StickDead)return plane+(Vector3)aim.normalized*4;
                var p=GameRuntime.Instance!=null?GameRuntime.Instance.Player:null;
                return plane+new Vector3(p!=null?p.Facing:1,0,0)*4;
            }
            if(Camera.main==null)return plane;
            var mouse=Input.mousePosition;mouse.z=Mathf.Abs(Camera.main.transform.position.z-plane.z);
            var world=Camera.main.ScreenToWorldPoint(mouse);world.z=plane.z;
            return float.IsNaN(world.x)||float.IsNaN(world.y)||float.IsInfinity(world.x)||float.IsInfinity(world.y)?plane:world;
        }
        public static string Label(string action)
        {
            PadRefresh();
            if (UsingGamepad)
                switch (action)
                {
                    case "Saltar": return "A";
                    case "Atacar": return "X";
                    case "Concentrar": return "B";
                    case "Escudo": return "RB";
                    case "Interactuar": return "Y";
                    case "Dash": return "RT";
                    case ConsumableAction: return ConsumablePadLabel;
                    case "Cambiar arma": return "LT";
                    default: return "Stick";
                }
            var key = Key(action);
            if (key == KeyCode.None) return action == ConsumableAction ? "" : "—";
            if (key == KeyCode.Mouse0) return "Clic izq.";
            if (key == KeyCode.Mouse1) return "Clic der.";
            if (key == KeyCode.Space) return "Espacio";
            if (key == KeyCode.LeftShift) return "Shift";
            return key.ToString();
        }
    }
}
