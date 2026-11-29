using System.Collections;
using UnityEngine;
namespace JuanCapi
{
    [DefaultExecutionOrder(-50)]
    public sealed class MineLevel:MonoBehaviour
    {
        private const string DirectorDefeatedId="DIRECTOR"; // Identificador persistente del Director derrotado
        private const string FinalValveFlag="M06_VALVE"; // Bandera persistente de descarga cerrada en MinerTown
        private const string MansionSceneId="LaMansion"; // Escena de destino tras superar MinerTown
        private const string MansionCheckpointId="CP_X01"; // Primer punto de control al entrar en La Mansión
        private const string MansionRegionName="La Mansión"; // Región visible al llegar a La Mansión
        private const float MansionSpawnX=2f; // Posición X inicial en CP_X01 de La Mansión
        private const float SafeGroundY=0.08f; // Altura estándar de apoyo sobre el suelo base
        private const float PreDirectorSafeX=127f; // Posición segura de CP_M05 antes de la arena del Director
        private const float DirectorArenaTriggerX=131f; // Coordenada X que dispara la pelea con el Director
        private const float DirectorArenaCenterX=142f; // Centro de la arena del Director para el indicador de objetivo
        private const float PostDirectorSafeX=158f; // Posición segura de CP_M06 tras vencer al Director
        private const float FinalValveX=163f; // Posición X de la válvula principal de descarga
        private const float MansionDoorX=172f; // Posición X de la puerta hacia La Mansión
        private const float DoubleJumpLessonMinX=155f; // Inicio del tramo de recordatorio de doble salto tras el Director
        private const float DoubleJumpLessonMaxX=170f; // Fin del tramo de recordatorio de doble salto antes de la puerta
        private const float RewardFloatSeconds=4f; // Duración del icono flotante de recompensa (igual que el impulsor)
        private const float RewardBurstRadius=1.8f; // Radio del pulso luminoso al obtener el doble salto
        private const float ValveClosedAngle=-90f; // Rotación visual de la válvula cuando la descarga está cerrada
        private const float ValveBurstRadius=1.2f; // Radio del destello al cerrar la descarga y abrir la compuerta
        public static MineLevel Current {get;private set;}
        public DirectorBoss boss;public MineCamera view;public MineProp[] props;
        public GameObject entryGate,waterGate,lumaGate,controlGate,mansionGate;
        public AnimatedActor luma;public Transform valve;public SpriteRenderer[] dischargeLights;
        public int Reflections {get;private set;}
        private bool checkpoint2,checkpoint3,checkpoint5;private Vector3 fallAnchor;
        private GameRuntime Game=>GameRuntime.Instance;
        private void Awake(){Current=this;}
        private void OnDestroy(){if(Game!=null)Game.Changed-=Refresh;if(Current==this)Current=null;}
        public bool IsWater(Vector3 p)=>p.x>46&&p.x<72&&p.y<-.3f;
        public Vector2 CurrentAt(Vector3 p)=>IsWater(p)&&p.y<-2?Vector2.right*.45f:Vector2.zero;
        public float BeltAt(Vector3 p)=>p.x>33&&p.x<40&&p.y<.3f?1.8f:0;
        public void ReflectedShot(){Reflections++;}
        public void Prepare(CampaignData d,bool practice)
        {
            Current=this;d.region="MinerTown · cantera industrial";
            if(practice){d.sword=d.dash=d.gun=d.shield=d.introSeen=d.sierraFinished=d.swampFinished=true;d.maxHearts=5;d.healthQuarters=20;foreach(var id in new[]{"MARA","TICO"})if(!d.rescues.Contains(id))d.rescues.Add(id);}
            if(!d.doubleJump&&d.defeated.Contains(DirectorDefeatedId))d.doubleJump=true;
            if(d.mineLayout<7||!d.hasPosition)
            {
                d.mineLayout=7;d.hasPosition=true;d.x=d.defeated.Contains(DirectorDefeatedId)?PostDirectorSafeX:d.maintenanceKey?95:3;d.y=SafeGroundY;d.z=0;
                d.checkpoint=d.x>155?"CP_M06":d.maintenanceKey?"CP_M04":"CP_M01";
            }
            if(!d.defeated.Contains(DirectorDefeatedId)&&!d.completed&&d.x>DirectorArenaTriggerX){d.x=PreDirectorSafeX;d.y=SafeGroundY;d.z=0;}
            if(d.x>MansionDoorX){d.x=PostDirectorSafeX;d.y=SafeGroundY;d.z=0;}
            if(IsWater(new Vector3(d.x,d.y)))d.equippedWeapon="gun";
            checkpoint2=d.x>19;checkpoint3=d.x>72||d.maintenanceKey;checkpoint5=d.checkpoint=="CP_M05"||d.defeated.Contains(DirectorDefeatedId)||d.completed;
            fallAnchor=new Vector3(d.x,d.y,d.z);
        }
        private IEnumerator Start()
        {
            while(Game==null||Game.Busy||Game.Data==null)yield return null;
            Game.Changed+=Refresh;Refresh();
            if(Game.Data.collected.Contains(FinalValveFlag)||Game.Data.completed)ClearThreats();
        }
        public void Refresh()
        {
            if(Game?.Data==null)return;var d=Game.Data;bool dischargeClosed=d.collected.Contains(FinalValveFlag)||d.completed;
            foreach(var p in props)if(p!=null)p.Refresh();
            entryGate.SetActive(!d.collected.Contains("M01_REFLECT")&&!d.completed);
            waterGate.SetActive(!d.collected.Contains("M03_TARGET")&&!d.completed);
            lumaGate.SetActive(!(d.collected.Contains("M04_CABLE")&&d.collected.Contains("M04_REFLECT"))&&!d.completed);
            controlGate.SetActive(!d.maintenanceKey&&!d.completed);
            if(mansionGate!=null)mansionGate.SetActive(!dischargeClosed);
            if(valve!=null)valve.localRotation=Quaternion.Euler(0,0,dischargeClosed?ValveClosedAngle:0);
            luma.Play(d.rescues.Contains("LUMA")?"Celebrate":"Idle");
            foreach(var light in dischargeLights)light.color=dischargeClosed?new Color(.2f,.55f,.5f):new Color(1,.64f,.2f);
        }
        public Vector3 SafeSavePosition(Vector3 p)
        {
            if(boss!=null&&boss.Fighting)return new Vector3(PreDirectorSafeX,SafeGroundY,0);
            if(IsWater(p))return new Vector3(Mathf.Clamp(p.x,47,71),Mathf.Clamp(p.y,-6.5f,.8f),0);
            var ground=Physics2D.Raycast(p+Vector3.up*.15f,Vector2.down,.5f,1<<3);
            if(ground.collider!=null&&ground.normal.y>.5f&&ground.collider.bounds.size.x>1.2f)p.x=Mathf.Clamp(p.x,ground.collider.bounds.min.x+.6f,ground.collider.bounds.max.x-.6f);
            return p;
        }
        private void Update()
        {
            if(Game?.CanPlay!=true)return;var d=Game.Data;var p=Game.Player.transform.position;
            Game.Player.SetAquatic(IsWater(p));
            if(p.y<-10)
            {
                if(d.completed||d.collected.Contains(FinalValveFlag)){Game.Player.transform.position=fallAnchor;Game.Player.GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;}
                else Game.Player.RespawnAt(fallAnchor);return;
            }
            if(!Game.Player.aquatic&&Game.Player.EnSuelo&&!Game.Player.InDanger)fallAnchor=SafeSavePosition(p)+Vector3.up*.05f;
            if(!checkpoint2&&p.x>19)checkpoint2=Checkpoint("CP_M02",20,"Patio de cintas");
            if(!checkpoint3&&p.x>73)checkpoint3=Checkpoint("CP_M03",74,"Salida del conducto");
            if(!checkpoint5&&p.x>125&&d.maintenanceKey)checkpoint5=Checkpoint("CP_M05",PreDirectorSafeX,"Acceso al centro de control");
            MineProp nearest=null;float distance=2.4f;
            foreach(var prop in props){if(prop==null||!prop.Usable)continue;float value=Vector2.Distance(Game.Player.Center,prop.transform.position);if(value<distance){nearest=prop;distance=value;}}
            Game.UI.PromptIcon(nearest!=null?nearest.icon:null);if(nearest!=null&&GameInput.Down("Interactuar"))nearest.Use();
            if(!d.collected.Contains("M01_REFLECT")||p.x>78&&p.x<85&&!d.collected.Contains("M04_REFLECT"))Game.UI.Lesson("Escudo","shield");
            else if(p.x>21&&p.x<33)Game.UI.Lesson("Dash","dash");
            else if(d.doubleJump&&p.x>DoubleJumpLessonMinX&&p.x<DoubleJumpLessonMaxX)Game.UI.Lesson("Saltar","jump");
            else if(Game.Player.aquatic)Game.UI.Lesson("Nadar abajo","swim");else Game.UI.Lesson(null,null);
            if(d.completed){Game.UI.Objective(null,Vector3.zero);return;}
            string icon;Vector3 objective;
            if(!d.collected.Contains("M01_REFLECT")){icon="shield";objective=new Vector3(14,1);}
            else if(p.x<72&&!d.collected.Contains("M03_TARGET")){icon="gun";objective=new Vector3(67,-5);}
            else if(!d.maintenanceKey){icon=!d.collected.Contains("M04_CABLE")?"sword":!d.collected.Contains("M04_REFLECT")?"shield":"key";objective=new Vector3(84,1);}
            else {bool won=d.defeated.Contains(DirectorDefeatedId),valveClosed=d.collected.Contains(FinalValveFlag);icon=won?"valve":"director";objective=new Vector3(!won?DirectorArenaCenterX:!valveClosed?FinalValveX:MansionDoorX,1);}
            Game.UI.Objective(icon,objective-p);
        }
        private bool Checkpoint(string id,float x,string label)=>Game.Transaction(d=>{d.checkpoint=id;d.x=x;d.y=SafeGroundY;d.z=0;d.hasPosition=true;return true;},label);
        private void ClearThreats()
        {
            CampaignProjectile.ClearHostile();foreach(var e in FindObjectsByType<MineEnemy>(FindObjectsSortMode.None))if(!e.Dead)e.Retire();
            foreach(var e in FindObjectsByType<SwampEnemy>(FindObjectsSortMode.None))e.gameObject.SetActive(false);
        }
        public void ShowDoubleJumpReward(Vector3 position)
        {
            var sprite=CampaignArt.Current?.Icon("dash");
            if(sprite!=null)
            {
                var go=new GameObject("Doble salto desbloqueado");go.transform.position=position;
                var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.color=new Color(.4f,.95f,1f);sr.sortingOrder=40;
                go.transform.localScale=Vector3.one*(1/sr.sprite.bounds.size.y);go.AddComponent<FloatingArtwork>();Destroy(go,RewardFloatSeconds);
            }
            PlasmaEffects.Burst(position,new Color(.3f,1,1),RewardBurstRadius);
        }
        public bool CloseDischarge()
        {
            if(!Game.CanPlay||!Game.Data.defeated.Contains(DirectorDefeatedId)||!Game.Data.maintenanceKey||Game.Data.collected.Contains(FinalValveFlag))return false;
            CampaignAudio.Play("valve");ClearThreats();
            if(Game.IsTrial){Game.CompleteTrial();return true;}
            bool ok=Game.Transaction(d=>{if(d.collected.Contains(FinalValveFlag))return false;d.collected.Add(FinalValveFlag);d.mineSeconds=System.Math.Max(0,d.activeSeconds-d.mineStarted);d.checkpoint="CP_M06";d.x=FinalValveX;d.y=SafeGroundY;d.z=0;d.hasPosition=true;return true;},"Descarga cerrada · paso hacia La Mansión abierto");
            if(ok)PlasmaEffects.Burst(valve!=null?valve.position:(Vector3)Game.Player.Center,Color.cyan,ValveBurstRadius);
            return ok;
        }
        public bool EnterMansion()
        {
            if(!Game.CanPlay||!Game.Data.defeated.Contains(DirectorDefeatedId)||!Game.Data.doubleJump||!Game.Data.collected.Contains(FinalValveFlag))return false;
            if(!Application.CanStreamedLevelBeLoaded(MansionSceneId)){Game.UI.Toast("La Mansión aún no está en Build Settings.");return false;}
            Game.UI.Lesson(null,null);Game.UI.PromptIcon(null);
            Game.UI.MineResults();return true;
        }
    }
}
