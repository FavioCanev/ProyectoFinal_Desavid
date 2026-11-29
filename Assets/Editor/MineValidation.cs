using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace JuanCapi.Editor
{
    public static class MineValidation
    {
        [Serializable] private class Report{public List<string> passed=new List<string>();public List<string> failed=new List<string>();public string build;}
        [Serializable] private class LegacyEnvelope{public int version=3;public string payload,sha256;}
        private const string LaMansionScenePath="Assets/Scenes/LaMansion.unity"; // Ruta de la nueva escena final para validarla cuando esté construida
        private const string DirectorDefeatedId="DIRECTOR"; // Identificador persistente del Director derrotado
        [MenuItem("Juan Capi/Nivel 3/Verificar y compilar")]
        public static void RunAndBuild()
        {
            string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Entregas/Fase7"));Directory.CreateDirectory(output);
            FoundationValidation.RunAndBuild();MineBuilder.Build();EnvironmentArtUpgrade.ApplyToMinerTown();var report=new Report();Action<bool,string> check=(ok,name)=>(ok?report.passed:report.failed).Add(name);
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/MinerTown.unity");var level=UnityEngine.Object.FindFirstObjectByType<MineLevel>();
            foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"Script: "+t.name);
            check(level!=null&&level.boss!=null&&level.view!=null&&level.valve!=null&&level.mansionGate!=null,"Director, cámara, válvula y compuerta hacia La Mansión conectados");
            check(level.props.All(p=>p!=null)&&level.props.Count(p=>p.kind==MinePropKind.Luma)==1&&level.props.Count(p=>p.kind==MinePropKind.FinalValve)==1&&level.props.Count(p=>p.kind==MinePropKind.MansionDoor)==1,"Rescate, válvula y puerta hacia La Mansión únicos");
            check(level.boss.health==42,"Director comienza con 42 puntos");
            check(UnityEngine.Object.FindFirstObjectByType<CapatazasBoss>()==null,"Las Capatazas ya no pertenecen a MinerTown");
            check(UnityEngine.Object.FindObjectsByType<MineEnemy>(FindObjectsSortMode.None).Length==3,"Dos guardias industriales y un dron de recorrido");
            check(UnityEngine.Object.FindObjectsByType<MinePress>(FindObjectsSortMode.None).Length==1,"Prensa con aviso y retorno seguro");
            check(UnityEngine.Object.FindObjectsByType<MineEmitter>(FindObjectsSortMode.None).Length==3,"Tres emisores conectados sin scripts faltantes");
            var pickups=UnityEngine.Object.FindObjectsByType<CampaignPickup>(FindObjectsSortMode.None);
            check(pickups.Select(p=>p.persistentId).Distinct().Count()==pickups.Length,"Recursos con identificadores únicos");
            check(pickups.Count(p=>p.persistentId.EndsWith("_GOLD"))==3&&pickups.Count(p=>p.item=="record")==2,"Tres secretos y dos registros");
            check(pickups.Where(p=>p.item=="gold").Sum(p=>p.amount)==70&&pickups.Where(p=>p.item=="scrap").Sum(p=>p.amount)==15,"Presupuesto opcional: 70 oro y 15 chatarra");
            check(level.IsWater(new Vector3(58,-4))&&!level.IsWater(new Vector3(74,0)),"Límites de movimiento acuático y terrestre");
            check(level.BeltAt(new Vector3(36,.05f))==1.8f&&level.BeltAt(new Vector3(36,1))==0,"Cinta afecta solo contacto con suelo");
            var d=new CampaignData{sword=true,dash=true,gun=true,shield=true,scene="MinerTown",checkpoint="CP_M01",hasPosition=true,x=-30};level.Prepare(d,false);
            check(d.x==3&&d.mineLayout==7&&!d.doubleJump&&d.IsValid(out _),"Migración de posición a acceso seguro sin doble salto previo");
            var mansionData=new CampaignData{sword=true,dash=true,gun=true,shield=true,doubleJump=true,scene="LaMansion",checkpoint="CP_X01"};
            check(mansionData.IsValid(out _),"Escena LaMansion, CP_X01 y doble salto son válidos");
            var invalidDoubleJump=new CampaignData{sword=true,doubleJump=true};check(!invalidDoubleJump.IsValid(out _),"Doble salto exige escudo previo");
            var invalid=d.Clone();invalid.epilogueSeen=true;check(!invalid.IsValid(out _),"Epílogo visto exige campaña completada");
            string legacy=Path.Combine(output,"PruebasDatos",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(legacy);
            var legacyData=new CampaignData{sword=true,dash=true,gun=true,shield=true,swampFinished=true,swampLayout=6};legacyData.defeated.Add(DirectorDefeatedId);
            var archive=new CampaignArchive{schemaVersion=3,revision=1};archive.automatic.Add(new SaveRecord{id="old-swamp",kind="Autoguardado",revision=1,label="Pantano",savedUtc=DateTime.UtcNow.ToString("o"),data=legacyData});
            string payload=JsonUtility.ToJson(archive);foreach(string field in new[]{"mineLayout","mineStarted","mineSeconds","campaignSeconds","epilogueSeen","doubleJump"})payload=System.Text.RegularExpressions.Regex.Replace(payload,"\\\""+field+"\\\":[^,}]+,?","");
            string hash;using(var sha=System.Security.Cryptography.SHA256.Create())hash=Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload)));
            File.WriteAllText(Path.Combine(legacy,"campaign.json"),JsonUtility.ToJson(new LegacyEnvelope{payload=payload,sha256=hash}));
            var store=new CampaignStore(legacy);check(!store.IsBlocked&&store.Records()[0].data.shield&&store.Records()[0].data.mineLayout==0&&store.Records()[0].data.doubleJump,"Formato 3 migra doble salto para partidas con Director vencido");
            check(store.Save(store.Records()[0].data,false,"Actualización",null,out _)&&File.ReadAllText(store.FilePath).Contains("\"version\":4"),"Nueva escritura actualiza a formato 4");
            if(File.Exists(LaMansionScenePath))
            {
                var mansionScene=EditorSceneManager.OpenScene(LaMansionScenePath);var mansion=UnityEngine.Object.FindFirstObjectByType<MansionLevel>();
                foreach(var root in mansionScene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"Script LaMansion: "+t.name);
                check(mansion!=null&&mansion.sisters!=null&&mansion.sisters.sisters.All(x=>x!=null&&!x.body.enabled)&&mansion.sisters.cages.All(c=>c!=null&&c.chains.Length==2),"La Mansión: Las Capatazas y sus palcos conectados");
                check(mansion!=null&&mansion.sisters!=null&&mansion.sisters.entrance!=null&&mansion.sisters.exit!=null&&!mansion.sisters.entrance.activeSelf,"La Mansión: puertas de la arena abiertas antes de la pelea");
            }
            else Debug.LogWarning("MINE VALIDATION: LaMansion.unity aún no existe; ejecuta 'Juan Capi/Nivel 4/Construir La Mansión' para validarla.");
            File.WriteAllText(Path.Combine(output,"validacion-escena.json"),JsonUtility.ToJson(report,true));if(report.failed.Count>0)throw new Exception(string.Join("\n",report.failed));
            EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity");var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),locationPathName=Path.Combine(output,"Juego/Windows/JuanCapi.exe"),target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
            report.build=build.summary.result.ToString();File.WriteAllText(Path.Combine(output,"validacion-escena.json"),JsonUtility.ToJson(report,true));if(build.summary.result!=BuildResult.Succeeded)throw new Exception("MinerTown build failed: "+build.summary.result);
            Debug.Log("MINE VALIDATION: "+report.passed.Count+" PASS, "+report.failed.Count+" FAIL");
        }
    }
}
