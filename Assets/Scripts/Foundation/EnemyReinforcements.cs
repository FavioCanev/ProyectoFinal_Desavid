using UnityEngine;
using UnityEngine.SceneManagement;

namespace JuanCapi
{
    /// <summary>
    /// Más enemigos y más variados sin regenerar las escenas de Edward: al cargar cada nivel se activan variantes
    /// en algunos enemigos existentes y se clonan otros (con su arte y su IA) en posiciones nuevas, siempre fuera
    /// de las arenas de jefe. Cada variante tiene un patrón claro y avisado (salto, picado, ráfaga, embestida).
    /// </summary>
    public static class EnemyReinforcements
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            switch (scene.name)
            {
                case "LV1": Sierra(); break;
                case "AmazoniaTerrestre": SwampLand(); break;
                case "AmazoniaAcuatica": SwampWater(); break;
                case "MinerTown": Mine(); break;
            }
        }

        // ---------- Quebrada de la sierra (arena del Rastreador desde x=77) ----------
        private static void Sierra()
        {
            var guard = Find<SierraEnemy>(e => !e.flying && e.persistentId == "GUARD_B04_A");
            var drone = Find<SierraEnemy>(e => e.flying);
            if (guard != null) guard.leaper = true;
            if (drone != null) drone.diver = true;
            var walker = guard ?? Find<SierraEnemy>(e => !e.flying && e.persistentId != "MARA_GUARD");
            if (walker != null)
            {
                Clone(walker, 9, 3, 12, e => e.leaper = true);
                Clone(walker, 40, 36, 44, e => e.leaper = true);
                Clone(walker, 73, 70, 75.5f, null);
            }
            if (drone != null) Clone(drone, 27, 22, 33, e => e.diver = true, keepY: true);
        }

        private static void Clone(SierraEnemy source, float x, float left, float right, System.Action<SierraEnemy> setup, bool keepY = false)
        {
            var copy = Object.Instantiate(source, Place(source.transform.position, x, keepY), source.transform.rotation, source.transform.parent);
            copy.persistentId = null; copy.left = left; copy.right = right; copy.leaper = copy.diver = false;
            setup?.Invoke(copy);
        }

        // ---------- Pantano: orilla (arena del caimán desde x=81) ----------
        private static void SwampLand()
        {
            var shooter = Find<SwampEnemy>(e => !e.aquatic);
            if (shooter == null) return;
            shooter.burst = true;
            Clone(shooter, 22, false, true);
            Clone(shooter, 52, false, false);
        }

        // ---------- Pantano acuático (arena desde x=65.5) ----------
        private static void SwampWater()
        {
            var shooter = Find<SwampEnemy>(e => e.aquatic && !e.charger);
            var eel = Find<SwampEnemy>(e => e.aquatic && e.charger);
            if (eel != null) Clone(eel, 34, true, false, keepY: true);
            if (shooter != null) Clone(shooter, 58, false, true, keepY: true);
        }

        private static void Clone(SwampEnemy source, float x, bool charger, bool burst, bool keepY = false)
        {
            var copy = Object.Instantiate(source, Place(source.transform.position, x, keepY), source.transform.rotation, source.transform.parent);
            copy.charger = charger; copy.burst = burst;
        }

        // ---------- MinerTown (Director 129–155, Las Capatazas 168–200; compuertas en 18, 84 y 94) ----------
        private static void Mine()
        {
            var guard = Find<MineEnemy>(e => !e.drone && !e.summoned);
            var drone = Find<MineEnemy>(e => e.drone && !e.summoned);
            if (guard != null)
            {
                Clone(guard, 11, e => e.charger = true);
                Clone(guard, 78, e => e.charger = true);
                Clone(guard, 120, null);
            }
            if (drone != null)
            {
                Clone(drone, 29, null, keepY: true);
                Clone(drone, 100, null, keepY: true);
                Clone(drone, 162, null, keepY: true);
            }
        }

        private static void Clone(MineEnemy source, float x, System.Action<MineEnemy> setup, bool keepY = false)
        {
            var copy = Object.Instantiate(source, Place(source.transform.position, x, keepY), source.transform.rotation, source.transform.parent);
            setup?.Invoke(copy);
        }

        // ---------- Utilidades ----------

        private static T Find<T>(System.Predicate<T> match) where T : Object
        {
            foreach (var e in Object.FindObjectsByType<T>(FindObjectsSortMode.None)) if (match(e)) return e;
            return null;
        }

        /// <summary>Posición en x sobre el suelo real (capa 3). Los voladores y acuáticos conservan su altura.</summary>
        private static Vector3 Place(Vector3 source, float x, bool keepY)
        {
            if (keepY) return new Vector3(x, source.y, source.z);
            var hit = Physics2D.Raycast(new Vector2(x, source.y + 6), Vector2.down, 14, 1 << 3);
            return new Vector3(x, hit.collider != null ? hit.point.y : source.y, source.z);
        }
    }
}
