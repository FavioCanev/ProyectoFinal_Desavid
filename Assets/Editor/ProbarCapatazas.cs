using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JuanCapi.Editor
{
    /// <summary>
    /// Atajo de prueba: abre MinerTown, entra en Play (sesión de prueba: no toca ninguna partida guardada)
    /// y deja al jugador justo antes de la arena de Las Capatazas, con el Director ya vencido.
    /// Menú: Juan Capi / Probar Las Capatazas.
    /// </summary>
    public static class ProbarCapatazas
    {
        private const string Pending = "JuanCapi.ProbarCapatazas";

        [MenuItem("Juan Capi/Probar Las Capatazas")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/MinerTown.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Hook() => EditorApplication.update += Tick;

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Pending, false)) return;
            var game = GameRuntime.Instance;
            if (game?.Player == null || game.Data == null || game.Busy) return;
            SessionState.SetBool(Pending, false);
            var d = game.Data;
            d.maintenanceKey = true;
            if (!d.defeated.Contains("DIRECTOR")) d.defeated.Add("DIRECTOR");
            if (!d.rescues.Contains("LUMA")) d.rescues.Add("LUMA");
            d.maxHearts = 5; d.healthQuarters = 20;
            game.Player.transform.position = new Vector3(160, .08f, 0);
            game.NotifyChanged();
            Debug.Log("Probar Las Capatazas: camina a la derecha para entrar en la arena.");
        }
    }
}
