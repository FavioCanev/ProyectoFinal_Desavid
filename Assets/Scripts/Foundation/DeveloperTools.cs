using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JuanCapi
{
    /// <summary>Opciones de desarrollador: interruptores, selector de nivel y atajo para derrotar jefes. No existe en el juego final.</summary>
    public static class DeveloperTools
    {
        public sealed class Spot { public string label, scene, cp; public float x, y; }
        public sealed class Row { public string name; public Spot[] spots; }
        // Interruptores globales y estado de sesión de trucos (solo activa al entrar desde el menú Trucos).
        public static bool InfiniteLife, InfiniteAmmo, AllAbilities, SessionActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { SessionActive = false; }

        private const float MansionStartX = 2f; // Posición X de CP_X01 al inicio de la calle nocturna
        private const float MansionStreetX = 50f; // Posición X de CP_X02 a mitad de la calle nocturna
        private const float MansionEntryX = 84f; // Posición X de CP_X03 antes del grupo del Minero Élite
        private const float MansionPreBossX = 162f; // Posición X de CP_X04 en la entrada de MansionArena
        private const float CapatazasShortcutX = 162f; // Posición X del atajo directo en la entrada de MansionArena
        private const float SafeGroundY = 0.08f; // Altura estándar de apoyo sobre suelo base
        private const string LaMansionSceneId = "LaMansion"; // Identificador de la calle nocturna de La Mansión
        private const string MansionArenaSceneId = "MansionArena"; // Identificador de la arena final de Las Capatazas
        private const string LaMansionStreetRegionName = "La Mansión · calle"; // Nombre visible de la región de la calle nocturna
        private const string LaMansionRegionName = "La Mansión"; // Nombre visible de la región La Mansión
        private const string FinalValveFlag = "M06_VALVE"; // Bandera de válvula de MinerTown ya cerrada al entrar en La Mansión

        private static Spot S(string scene, string cp, float x, float y = SafeGroundY, string label = null) => new Spot { scene = scene, cp = cp, x = x, y = y, label = label ?? cp };
        public static readonly Row[] Rows =
        {
            new Row { name = "LV1 · Sierra", spots = new[] { S("LV1","CP_B01",2,label:"Inicio"), S("LV1","CP_B02",11,label:"Espada"), S("LV1","CP_B03",34,label:"Mara"), S("LV1","CP_B04",73,label:"Rastreador"), S("LV1","CP_B05",96,label:"Tras el jefe") } },
            new Row { name = "Pantano terrestre", spots = new[] { S("AmazoniaTerrestre","CP_P01",3,label:"Inicio"), S("AmazoniaTerrestre","CP_P04",79,label:"Caimán"), S("AmazoniaTerrestre","CP_P05",104,label:"Tras el caimán") } },
            new Row { name = "Pantano acuático", spots = new[] { S("AmazoniaAcuatica","CP_A01",3,9,"Inicio"), S("AmazoniaAcuatica","CP_A03",40,10,"Tico"), S("AmazoniaAcuatica","CP_A04",64,9,"Guardián"), S("AmazoniaAcuatica","CP_A05",93,9,"Tras el guardián") } },
            new Row { name = "MinerTown", spots = new[] { S("MinerTown","CP_M01",3,label:"Inicio"), S("MinerTown","CP_M02",20,label:"Cintas"), S("MinerTown","CP_M03",74,label:"Conducto"), S("MinerTown","CP_M04",90,label:"Luma"), S("MinerTown","CP_M05",127,label:"Control"), S("MinerTown","CP_M06",158,label:"Doble salto") } },
            new Row { name = LaMansionRegionName, spots = new[] { S(LaMansionSceneId,"CP_X01",MansionStartX,label:"Calle"), S(LaMansionSceneId,"CP_X02",MansionStreetX,label:"Media calle"), S(LaMansionSceneId,"CP_X03",MansionEntryX,label:"Élite"), S(MansionArenaSceneId,"CP_X04",MansionPreBossX,label:"Capatazas") } },
        };
        public static readonly Spot Capatazas = S(MansionArenaSceneId, "CP_X04", CapatazasShortcutX, SafeGroundY, "La Mansión · Las Capatazas");

        /// <summary>Campaña de práctica con el progreso que tendría el jugador justo antes de ese punto. En las arenas de jefe (B04, P04, A04) la recompensa del jefe NO se concede, para poder pelear.</summary>
        public static CampaignData Build(Spot s)
        {
            var d = new CampaignData { scene = s.scene, checkpoint = s.cp, x = s.x, y = s.y, hasPosition = true, introSeen = true, maxHearts = 5, healthQuarters = 20, sword = true,
                sierraLayout = 5, swampLayout = 6, mineLayout = 7 };   // layouts al día: los Prepare de cada nivel no reubican al jugador
            int n = s.cp[5] - '0';
            switch (s.cp[3])
            {
                case 'B':
                    d.region = "Quebrada de la sierra"; d.dash = n >= 5;
                    if (n >= 3) d.rescues.Add("MARA");
                    if (n >= 5) d.defeated.Add("RASTREADOR");
                    break;
                case 'P':
                    d.region = "Pantano · orilla de los vertidos"; d.dash = d.sierraFinished = true; d.rescues.Add("MARA"); d.gun = n >= 5;
                    if (d.gun) d.defeated.Add("CAIMAN_LAND");
                    break;
                case 'A':
                    d.region = "Pantano · aguas profundas"; d.dash = d.gun = d.sierraFinished = true; d.rescues.Add("MARA"); d.equippedWeapon = "gun";
                    if (n >= 3) d.rescues.Add("TICO");
                    d.shield = n >= 5;   // CAIMAN_LAND lo añade SwampLevel.Prepare en práctica
                    if (d.shield) d.defeated.Add("CAIMAN_WATER");
                    break;
                case 'X':
                    d.region = s.scene == MansionArenaSceneId ? LaMansionRegionName : LaMansionStreetRegionName;
                    d.dash = d.gun = d.shield = d.doubleJump = d.sierraFinished = d.swampFinished = true;
                    d.rescues.Add("MARA"); d.rescues.Add("TICO"); d.rescues.Add("LUMA"); d.maintenanceKey = true;
                    d.defeated.Add("DIRECTOR"); d.collected.Add(FinalValveFlag);
                    break;
                default:
                    d.region = "MinerTown · cantera industrial"; d.dash = d.gun = d.shield = d.sierraFinished = d.swampFinished = true; d.rescues.Add("MARA"); d.rescues.Add("TICO");
                    if (n >= 4) { d.rescues.Add("LUMA"); d.maintenanceKey = true; }
                    if (n >= 6) { d.defeated.Add("DIRECTOR"); d.doubleJump = true; }
                    break;
            }
            return d;
        }
        public static void Play(Spot s) { SessionActive = true; GameRuntime.Instance.StartDeveloperSession(Build(s)); }
    }

    /// <summary>Comportamiento en juego: habilidades permanentes y F10 / Select para derrotar jefes (solo en sesión de trucos).</summary>
    public sealed class DeveloperRunner : MonoBehaviour
    {
        private static int sequence = 1000000;   // golpes de espada con número único para no ser descartados como repetidos
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create() { var go = new GameObject("Juan Capi • Trucos"); DontDestroyOnLoad(go); go.AddComponent<DeveloperRunner>(); }
        private void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
        private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            if (scene.name == "Menu") DeveloperTools.SessionActive = false;
        }
        private void Update()
        {
            var game = GameRuntime.Instance;
            if (game == null || game.Busy) return;
            if (game.Data == null || !game.IsPractice || game.IsTrial) { DeveloperTools.SessionActive = false; return; }
            if (!DeveloperTools.SessionActive || game.Player == null) return;
            if (DeveloperTools.AllAbilities) GrantAbilities(game);
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (Input.GetKeyDown(KeyCode.F10) || pad != null && pad.selectButton.isPressed && pad.startButton.isPressed && (pad.selectButton.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) KillBosses(game);
        }
        // Solo sube banderas. La recompensa de cada jefe se retiene hasta vencerlo: sus Start() saltan la pelea si ya la tienes.
        private static void GrantAbilities(GameRuntime game)
        {
            var d = game.Data; string s = d.scene; bool changed = false;
            if (!d.sword) { d.sword = changed = true; }
            if (!d.dash && !(s == "LV1" && !d.defeated.Contains("RASTREADOR"))) { d.dash = changed = true; }
            if (!d.gun && !(s == "AmazoniaTerrestre" && !d.defeated.Contains("CAIMAN_LAND"))) { d.gun = changed = true; }
            if (!d.shield && !(s == "AmazoniaAcuatica" && !d.defeated.Contains("CAIMAN_WATER"))) { d.shield = changed = true; }
            if (!d.doubleJump && !(s == "MinerTown" && !d.defeated.Contains("DIRECTOR"))) { d.doubleJump = changed = true; }
            if (changed) game.NotifyChanged();
        }
        private static void KillBosses(GameRuntime game)
        {
            int n = 0;
            foreach (var b in FindObjectsByType<DirectorBoss>(FindObjectsSortMode.None)) if (b.Fighting) { Strike(b, () => b.Fighting); n++; }
            foreach (var b in FindObjectsByType<RastreadorBoss>(FindObjectsSortMode.None)) if (b.Fighting) { Strike(b, () => b.Fighting); n++; }
            foreach (var b in FindObjectsByType<CaimanEncounter>(FindObjectsSortMode.None)) if (b.Fighting) { Strike(b, () => b.Fighting); n++; }
            foreach (var b in FindObjectsByType<CapatazasBoss>(FindObjectsSortMode.None))
                if (b.Fighting) { foreach (var sister in b.sisters) if (sister != null && !sister.Defeated) sister.PlasmaHit(sister.transform.position, 999); n++; }
            game.UI.Toast(n > 0 ? "Jefe derrotado (modo trucos)." : "No hay un jefe activo.");
        }
        // PlasmaHit(999) basta para el Director, el Caimán acuático y las Capatazas; el Rastreador y el Caimán terrestre solo reciben golpes de espada.
        private static void Strike(SierraDamageTarget target, Func<bool> alive)
        {
            Vector2 at = target.transform.position;
            target.PlasmaHit(at, 999);
            for (int i = 0; i < 80 && alive(); i++) target.SwordHit(sequence++, at);
        }
    }
}

namespace JuanCapi
{
    public sealed partial class GameRuntime
    {
        /// <summary>Entra a una escena con una campaña de práctica: IsPractice bloquea el guardado en la campaña real.</summary>
        public void StartDeveloperSession(CampaignData data)
        {
            if (Busy || data == null) return;
            if (!Application.CanStreamedLevelBeLoaded(data.scene)) { DeveloperTools.SessionActive = false; UI.Message("Esta escena no está en el build: " + data.scene); return; }
            CancelTrial(); IsPractice = true; DeveloperTools.SessionActive = true; Data = data; LoadScene(data.scene);
        }
    }

    public sealed partial class GameInterface
    {
        private const float DevMarginX = 66f; // Margen izquierdo del menú Trucos en coordenadas 1280x720
        private const float DevRowLabelWidth = 200f; // Ancho de cada etiqueta de región para no invadir los botones
        private const int DevRowLabelFontSize = 19; // Tamaño de fuente de las etiquetas de región y atajo
        private const float DevRowStartY = 148f; // Altura inicial de la tabla de niveles en el menú Trucos
        private const float DevRowStepY = 48f; // Separación vertical ajustada para 5 filas de niveles
        private const float DevRowHeight = 40f; // Alto de los botones de checkpoints
        private const float DevSpotStartX = 270f; // Coordenada X inicial de los botones de puntos de control y atajo
        private const float DevToggleAmmoX = 462f; // Posición X del interruptor de munición y escudo infinitos
        private const float DevToggleAllX = 878f; // Posición X del interruptor de todas las habilidades
        private const float DevToggleLifeWidth = 380f; // Ancho del interruptor de vida infinita
        private const float DevToggleAmmoWidth = 400f; // Ancho del interruptor de munición y escudo infinitos
        private const float DevToggleAllWidth = 336f; // Ancho del interruptor de todas las habilidades
        private const float DevTogglesRightEdgeX = DevToggleAllX + DevToggleAllWidth; // Borde derecho de los interruptores que no deben rebasar las filas
        private const int DevMaxSpotsPerRow = 6; // Máximo de botones de puntos de control en una fila (MinerTown)
        private const float DevSpotGapX = 8f; // Separación horizontal entre botones de puntos de control
        private const float DevSpotWidth = (DevTogglesRightEdgeX - DevSpotStartX - (DevMaxSpotsPerRow - 1) * DevSpotGapX) / DevMaxSpotsPerRow; // Ancho por botón calculado hasta el borde derecho de los interruptores
        private const float DevSpotStepX = DevSpotWidth + DevSpotGapX; // Paso horizontal entre botones consecutivos de puntos de control
        private const int DevSpotMinFontSize = 12; // Tamaño mínimo legible para ajustar textos largos sin que salgan del botón
        private const float DevShortcutY = 396f; // Altura de la fila del atajo directo a Las Capatazas
        private const float DevShortcutWidth = 450f; // Ancho del botón de atajo directo a Las Capatazas
        private const float DevShortcutHeight = 42f; // Alto de la fila del atajo directo a Las Capatazas
        private const float DevTogglesY = 454f; // Altura de los interruptores globales de trucos
        private const float DevToggleHeight = 48f; // Alto de los botones de interruptores globales
        private const float DevHelpY = 516f; // Altura de la leyenda explicativa inferior
        private const float DevHelpWidth = 940f; // Ancho del texto de ayuda sin invadir el botón Volver
        private const float DevHelpHeight = 165f; // Alto del texto de ayuda sin solaparse con Volver
        private const int DevHelpFontSize = 15; // Tamaño de fuente de la leyenda explicativa inferior

        private Action developerBack; // Pantalla a la que vuelve "Volver": menú principal o pausa

        private void DeveloperPage(int focus = 0)
        {
            Begin("developer", "TRUCOS", "Sesión de prueba: elige un nivel y un punto de control. Nunca modifica la campaña guardada.", developerBack ?? MainMenu);
            var buttons = new List<Button>();
            for (int r = 0; r < DeveloperTools.Rows.Length; r++)
            {
                var row = DeveloperTools.Rows[r]; float y = DevRowStartY + r * DevRowStepY;
                Label(page, row.name, DevMarginX, y, DevRowLabelWidth, DevRowHeight, DevRowLabelFontSize, TextAnchor.MiddleLeft, Gold);
                for (int i = 0; i < row.spots.Length; i++)
                {
                    var spot = row.spots[i];
                    var button = Button(page, spot.label, DevSpotStartX + i * DevSpotStepX, y, DevSpotWidth, DevRowHeight, () => DeveloperTools.Play(spot));
                    var label = button.GetComponentInChildren<Text>();
                    if (label != null) { label.resizeTextForBestFit = true; label.resizeTextMinSize = DevSpotMinFontSize; label.resizeTextMaxSize = Mathf.Max(DevSpotMinFontSize, label.fontSize); }
                    buttons.Add(button);
                }
            }
            Label(page, "Atajo", DevMarginX, DevShortcutY, DevRowLabelWidth, DevShortcutHeight, DevRowLabelFontSize, TextAnchor.MiddleLeft, Gold);
            buttons.Add(Button(page, DeveloperTools.Capatazas.label, DevSpotStartX, DevShortcutY, DevShortcutWidth, DevShortcutHeight, () => DeveloperTools.Play(DeveloperTools.Capatazas)));
            int lifeIndex = buttons.Count; buttons.Add(Button(page, "Vida infinita: " + (DeveloperTools.InfiniteLife ? "Sí" : "No"), DevMarginX, DevTogglesY, DevToggleLifeWidth, DevToggleHeight, () => { DeveloperTools.InfiniteLife = !DeveloperTools.InfiniteLife; DeveloperPage(lifeIndex); }));
            int ammoIndex = buttons.Count; buttons.Add(Button(page, "Munición y escudo infinitos: " + (DeveloperTools.InfiniteAmmo ? "Sí" : "No"), DevToggleAmmoX, DevTogglesY, DevToggleAmmoWidth, DevToggleHeight, () => { DeveloperTools.InfiniteAmmo = !DeveloperTools.InfiniteAmmo; DeveloperPage(ammoIndex); }));
            int allIndex = buttons.Count; buttons.Add(Button(page, "Todas las habilidades: " + (DeveloperTools.AllAbilities ? "Sí" : "No"), DevToggleAllX, DevTogglesY, DevToggleAllWidth, DevToggleHeight, () => { DeveloperTools.AllAbilities = !DeveloperTools.AllAbilities; DeveloperPage(allIndex); }));
            Label(page, "En las arenas (B04, P04, A04) no se entrega la recompensa del jefe para poder pelear.\n" +
                "En juego: F10 o Select + Start (a la vez) derrota al jefe activo (púlsalo otra vez si las Capatazas aún no aparecen todas).", DevMarginX, DevHelpY, DevHelpWidth, DevHelpHeight, DevHelpFontSize);
            Focus(buttons[Mathf.Clamp(focus, 0, buttons.Count - 1)]);
        }
    }
}
