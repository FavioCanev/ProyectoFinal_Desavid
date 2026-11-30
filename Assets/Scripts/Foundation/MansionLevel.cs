using System;
using System.Collections;
using UnityEngine;
namespace JuanCapi
{
    [DefaultExecutionOrder(-50)]
    public sealed class MansionLevel:MonoBehaviour
    {
        public const string SceneId="LaMansion"; // Identificador exacto de la calle nocturna en Build Settings y CampaignData
        public const string ArenaSceneId="MansionArena"; // Identificador exacto de la escena de arena final de Las Capatazas
        public const string StreetRegionName="La Mansión · calle"; // Nombre visible en HUD y guardados para la calle nocturna
        public const string ArenaRegionName="La Mansión"; // Nombre visible en HUD y guardados para el interior y la arena final
        public const string RegionName=ArenaRegionName; // Alias compatible para referencias generales a La Mansión
        public const string CpEntranceId="CP_X01"; // Checkpoint inicial al entrar a la calle nocturna
        public const string CpMidStreetId="CP_X02"; // Checkpoint intermedio de la calle nocturna
        public const string CpMansionEntryId="CP_X03"; // Checkpoint previo al grupo del Minero Élite al final de la calle
        public const string CpPreArenaId="CP_X04"; // Checkpoint de entrada dentro de MansionArena
        public const float CpEntranceX=2f; // Posición X del checkpoint CP_X01 en LaMansion
        public const float CpMidStreetX=50f; // Posición X del checkpoint CP_X02 en LaMansion
        public const float CpMansionEntryX=84f; // Posición X del checkpoint CP_X03 antes del grupo del Élite
        public const float CpPreArenaX=162f; // Posición X del checkpoint CP_X04 en la entrada de MansionArena
        public const float ArenaBoundaryX=170f; // Límite previo a la compuerta (x=172): impide reaparecer dentro si el jefe sigue vivo
        public const float ArenaCenterX=184f; // Centro horizontal de la arena para el indicador de rumbo
        public const float PostVictorySpawnX=201f; // Posición segura tras la salida de la arena al vencer a Las Capatazas
        public const float EpilogueTriggerX=205f; // Coordenada X que dispara el cierre de campaña y epílogo
        public const float SafeFloorY=0.08f; // Altura sobre el suelo base y=0 para colocar a Juan sin atravesar el piso
        private const int FloorLayer=3; // Capa física "floor" de suelo y plataformas
        private const float FallKillY=-7.5f; // Altura de caída de seguridad que devuelve a Juan al último apoyo firme
        private const float SafeAnchorOffsetY=0.05f; // Margen vertical para el ancla de reaparición tras caída
        private const float GroundCheckOriginY=0.15f; // Elevación del raycast para verificar suelo firme bajo los pies
        private const float GroundCheckDistance=0.5f; // Alcance vertical del raycast de suelo firme
        private const float GroundNormalMin=0.5f; // Normal mínima para considerar una superficie plana caminable
        private const float SafeLedgeMinWidth=1.2f; // Ancho mínimo de superficie para ajustar borde seguro
        private const float SafeLedgeEdgeMargin=0.6f; // Margen interior desde bordes al guardar posición
        private const float StreetValidMinX=-3f; // Límite izquierdo válido para posiciones guardadas en LaMansion
        private const float StreetValidMaxX=114.5f; // Límite derecho válido en LaMansion antes de la fachada dibujada
        private const float ArenaValidMinX=158f; // Límite izquierdo válido para posiciones guardadas en MansionArena
        private const float ArenaValidMaxX=212f; // Límite derecho válido para posiciones guardadas en MansionArena
        private const float StreetObjectiveX=119.5f; // Coordenada X de la puerta dibujada en minertown_fachada para el rumbo en calle
        private const int PracticeMaxHearts=5; // Corazones máximos al entrar en sesión de práctica directa
        private const int PracticeHealthQuarters=20; // Vida completa en cuartos para práctica directa (5 corazones)
        private const float EpilogueCameraX=203f; // Encuadre de cámara al salir de la mansión antes del epílogo
        private const float EpilogueTableauX=240f; // Coordenada X donde vive el diorama del epílogo fuera del recorrido
        private const float EpilogueCameraY=4.1f; // Altura de cámara en la salida del salón para cubrir el suelo dibujado
        private const float EpilogueTableauCameraY=3.1f; // Altura de cámara centrada en el diorama del epílogo
        private const float EpilogueCameraZ=-10f; // Profundidad de cámara durante la secuencia final
        private const float EpilogueIntroDuration=2f; // Pausa dramática en la salida antes de pasar al diorama del epílogo
        private const float EpilogueCaption1End=7f; // Fin del primer subtítulo del epílogo
        private const float EpilogueCaption2End=12f; // Fin del segundo subtítulo del epílogo
        private const float EpilogueTotalDuration=17f; // Duración total de la secuencia del epílogo antes de resultados
        private const float ObjectiveMarkerY=1f; // Altura del punto objetivo en el indicador de rumbo del HUD
        private const float EntranceSettleSpeed=7.5f; // Velocidad suave para apoyar a Juan en el pie de la escalera si llegó saltando
        private const float EntranceClimbSpeed=4.2f; // Velocidad de subida automática por los peldaños con alfombra roja
        private const float EntranceStepSoundInterval=0.28f; // Cadencia de pasos al subir la escalera de la mansión
        private const float EntranceDoorOpenDuration=0.55f; // Duración de apertura y oscurecimiento de la puerta principal
        private const float EntranceDoorSlideDistance=1.15f; // Desplazamiento lateral de cada hoja al abrirse la puerta
        private const float EntranceDoorDarkFactor=0.22f; // Oscurecimiento de las hojas abiertas frente al interior sombrío
        private const float EntranceFadeOutDuration=0.72f; // Duración del fundido a negro al cruzar el umbral
        private const float EntranceBlackHoldDuration=0.14f; // Pausa breve en negro antes de iniciar la carga de MansionArena
        private const float EntranceWaypointEpsilon=0.03f; // Tolerancia de llegada a cada punto del recorrido de entrada
        private const float EntranceAirborneThresholdY=0.18f; // Altura sobre el primer punto para detectar llegada en salto
        private const float EntranceFallbackFadeIn=0.35f; // Duración de retorno visual si falla la carga de MansionArena
        private const float FallbackStairFootX=117.99f; // Posición X de respaldo del pie de la escalera dibujada si faltan waypoints
        private const float FallbackLandingX=119.58f; // Posición X de respaldo del rellano superior ante la puerta dibujada
        private const float FallbackDoorX=119.98f; // Posición X de respaldo del umbral de la puerta dibujada
        private const float FallbackLandingY=1.60f; // Altura de respaldo del rellano superior sobre la fachada dibujada
        private const float PropInteractRange=2.4f; // Distancia máxima de interacción con props (igual que MineLevel y MineProp)
        private const string InteractActionName="Interactuar"; // Acción de entrada para usar el banco (tecla/botón Y)

        public static MansionLevel Current;
        public bool isArena;
        public CapatazasBoss sisters;
        public MansionCamera view;
        public GameObject epilogueRoot;
        public MansionEntranceTrigger entranceTrigger;
        public MineProp[] props;
        public bool EndingRunning {get;private set;}
        public bool EnteringMansion {get;private set;}

        private bool endingDone;
        private float endingClock;
        private Vector3 fallAnchor=new Vector3(CpEntranceX,SafeFloorY,0f);
        private GameRuntime Game=>GameRuntime.Instance;
        private bool IsArena=>isArena||gameObject.scene.name==ArenaSceneId;

        private void Awake(){Current=this;}
        private void OnDestroy(){if(Current==this)Current=null;}

        public void Prepare(CampaignData data,bool practice)
        {
            Current=this;
            bool arena=IsArena;
            data.region=arena?ArenaRegionName:StreetRegionName;
            if(practice)
            {
                data.sword=data.dash=data.gun=data.shield=data.doubleJump=data.introSeen=data.sierraFinished=data.swampFinished=data.maintenanceKey=true;
                data.maxHearts=PracticeMaxHearts;data.healthQuarters=PracticeHealthQuarters;
                foreach(string id in new[]{"MARA","TICO","LUMA"})if(!data.rescues.Contains(id))data.rescues.Add(id);
                if(!data.defeated.Contains("DIRECTOR"))data.defeated.Add("DIRECTOR");
            }
            if(arena)
            {
                bool sistersWon=data.defeated.Contains(CapatazasBoss.DefeatedId)||data.completed;
                if(!data.hasPosition||data.x<ArenaValidMinX||data.x>ArenaValidMaxX)
                {
                    data.x=sistersWon?PostVictorySpawnX:CpPreArenaX;data.y=SafeFloorY;data.z=0f;data.hasPosition=true;
                }
                data.checkpoint=CpPreArenaId;
                if(!sistersWon&&data.x>ArenaBoundaryX){data.x=CpPreArenaX;data.y=SafeFloorY;data.z=0f;data.checkpoint=CpPreArenaId;}
                fallAnchor=new Vector3(data.x,data.y,data.z);
                if(sisters!=null)sisters.ResetArena();
            }
            else
            {
                if(data.checkpoint!=CpEntranceId&&data.checkpoint!=CpMidStreetId&&data.checkpoint!=CpMansionEntryId)data.checkpoint=CpEntranceId;
                if(!data.hasPosition||data.x<StreetValidMinX||data.x>StreetValidMaxX)
                {
                    data.x=StreetCheckpointX(data.checkpoint);data.y=SafeFloorY;data.z=0f;data.hasPosition=true;
                }
                fallAnchor=new Vector3(data.x,data.y,data.z);
                SyncEnemies(data);
            }
        }

        private static float StreetCheckpointX(string checkpoint)
        {
            if(checkpoint==CpMansionEntryId)return CpMansionEntryX;
            if(checkpoint==CpMidStreetId)return CpMidStreetX;
            return CpEntranceX;
        }

        private void SyncEnemies(CampaignData data)
        {
            foreach(var enemy in FindObjectsByType<MinerEnemy>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(enemy==null)continue;
                bool gone=data.completed||(!string.IsNullOrEmpty(enemy.persistentId)&&data.defeated.Contains(enemy.persistentId));
                enemy.gameObject.SetActive(!gone);
            }
        }

        private IEnumerator Start()
        {
            while(Game==null||Game.Busy||Game.Data==null)yield return null;
            if(epilogueRoot!=null)epilogueRoot.SetActive(false);
            SyncCheckpoints(Game.Player.transform.position.x);
            if(view!=null)view.Snap(Game.Player.transform.position);
            if(IsArena&&Game.Data.completed)
            {
                ClearThreats();
                if(Game.Data.epilogueSeen)Game.UI.CampaignResults();
                else StartEnding(true);
            }
        }

        private void SyncCheckpoints(float playerX)
        {
            foreach(var cp in FindObjectsByType<CampaignCheckpoint>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(cp==null)continue;
                // Evita reactivar checkpoints ya superados o el inicial al cargar partida.
                if(cp.transform.position.x<=playerX+SafeLedgeEdgeMargin)
                {
                    var col=cp.GetComponent<Collider2D>();
                    if(col!=null)col.enabled=false;
                }
            }
        }

        public Vector3 SafeSavePosition(Vector3 position)
        {
            if(IsArena&&sisters!=null&&sisters.Fighting)return new Vector3(CpPreArenaX,SafeFloorY,0f);
            if(!IsArena&&EnteringMansion)return new Vector3(CpMansionEntryX,SafeFloorY,0f);
            var ground=Physics2D.Raycast(position+Vector3.up*GroundCheckOriginY,Vector2.down,GroundCheckDistance,1<<FloorLayer);
            if(ground.collider!=null&&ground.normal.y>GroundNormalMin&&ground.collider.bounds.size.x>SafeLedgeMinWidth)
                position.x=Mathf.Clamp(position.x,ground.collider.bounds.min.x+SafeLedgeEdgeMargin,ground.collider.bounds.max.x-SafeLedgeEdgeMargin);
            return position;
        }

        private void Update()
        {
            if(Game?.CanPlay!=true)return;
            var d=Game.Data;var p=Game.Player.transform.position;
            if(p.y<FallKillY)
            {
                if(d.completed){Game.Player.transform.position=fallAnchor;Game.Player.GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;}
                else Game.Player.RespawnAt(fallAnchor);
                return;
            }
            if(Game.Player.EnSuelo&&!Game.Player.InDanger)
            {
                var support=Physics2D.Raycast(p+Vector3.up*GroundCheckOriginY,Vector2.down,GroundCheckDistance,1<<FloorLayer);
                if(support.collider!=null&&support.normal.y>GroundNormalMin&&support.collider.bounds.size.x>SafeLedgeMinWidth)
                    fallAnchor=SafeSavePosition(p)+Vector3.up*SafeAnchorOffsetY;
            }
            if(!IsArena)
            {
                Game.UI.Lesson(null,null);
                if(entranceTrigger!=null&&!entranceTrigger.Triggered&&p.x>=entranceTrigger.fallbackTriggerX){Game.UI.PromptIcon(null);entranceTrigger.ActivateNow();return;}
                TickStreetProps();
                Game.UI.Objective("director",new Vector3(StreetObjectiveX,ObjectiveMarkerY,0f)-p);
                return;
            }
            Game.UI.Lesson(null,null);
            if(d.completed){Game.UI.Objective(null,Vector3.zero);return;}
            bool sistersWon=d.defeated.Contains(CapatazasBoss.DefeatedId);
            if(sistersWon&&p.x>=EpilogueTriggerX&&!EndingRunning){TriggerEnding();return;}
            string icon=sistersWon?"valve":"director";
            Vector3 objective=new Vector3(sistersWon?EpilogueTriggerX:ArenaCenterX,ObjectiveMarkerY,0f);
            Game.UI.Objective(icon,objective-p);
        }

        private void TickStreetProps()
        {
            MineProp nearest=null;float distance=PropInteractRange;
            if(props!=null)foreach(var prop in props)
            {
                if(prop==null||!prop.Usable)continue;
                float value=Vector2.Distance(Game.Player.Center,prop.transform.position);
                if(value<distance){nearest=prop;distance=value;}
            }
            Game.UI.PromptIcon(nearest!=null?nearest.icon:null);
            if(nearest!=null&&GameInput.Down(InteractActionName))nearest.Use();
        }

        public void BeginMansionEntrance(MansionEntranceTrigger trigger)
        {
            if(EnteringMansion||IsArena||Game?.Player==null)return;
            StartCoroutine(EntranceSequence(trigger));
        }

        private IEnumerator EntranceSequence(MansionEntranceTrigger trigger)
        {
            EnteringMansion=true;
            Game.SetTransitionLock(true);
            Game.UI.Lesson(null,null);Game.UI.PromptIcon(null);Game.UI.Objective(null,Vector3.zero);
            CampaignProjectile.ClearHostile();

            var player=Game.Player;
            var driver=player.GetComponent<PlayerArtDriver>();
            var rb=player.GetComponent<Rigidbody2D>();
            player.GetComponent<PlayerEmotes>()?.Cancel();
            if(rb!=null){rb.linearVelocity=Vector2.zero;rb.simulated=false;}
            var scale=player.transform.localScale;
            scale.x=Mathf.Abs(scale.x);
            player.transform.localScale=scale;
            if(driver!=null)driver.DirectedState="Run";

            var points=trigger!=null&&trigger.stairWaypoints!=null&&trigger.stairWaypoints.Length>0
                ?trigger.stairWaypoints
                :new[]{new Vector3(FallbackStairFootX,SafeFloorY,0f),new Vector3(FallbackLandingX,FallbackLandingY,0f),new Vector3(FallbackDoorX,FallbackLandingY,0f)};
            int doorIndex=trigger!=null?Mathf.Clamp(trigger.doorPauseWaypointIndex,0,points.Length-1):Mathf.Max(0,points.Length-2);
            float stepClock=0f;

            for(int i=0;i<=doorIndex;i++)
            {
                bool settling=i==0&&player.transform.position.y>points[0].y+EntranceAirborneThresholdY;
                float speed=settling?EntranceSettleSpeed:EntranceClimbSpeed;
                yield return MovePlayerTo(player.transform,points[i],speed,!settling,()=>stepClock,v=>stepClock=v);
            }

            if(driver!=null)driver.DirectedState="Idle";
            yield return AnimateDoorOpening(trigger);

            if(driver!=null)driver.DirectedState="Run";
            Coroutine fadeTask=StartCoroutine(MansionTransitionFade.FadeToBlack(EntranceFadeOutDuration));
            for(int i=doorIndex+1;i<points.Length;i++)
                yield return MovePlayerTo(player.transform,points[i],EntranceClimbSpeed,true,()=>stepClock,v=>stepClock=v);
            yield return fadeTask;
            yield return new WaitForSecondsRealtime(EntranceBlackHoldDuration);

            if(driver!=null)driver.DirectedState=null;
            if(rb!=null)rb.simulated=true;

            bool ok=Game.TravelSeamless(ArenaSceneId,CpPreArenaId,ArenaRegionName,new Vector3(CpPreArenaX,SafeFloorY,0f));
            if(!ok)
            {
                yield return MansionTransitionFade.FadeFromBlack(EntranceFallbackFadeIn);
                EnteringMansion=false;
                Game.SetTransitionLock(false);
                Game.UI.Toast("MansionArena aún no está registrada en Build Settings.");
            }
        }

        private static IEnumerator MovePlayerTo(Transform target,Vector3 destination,float speed,bool playSteps,Func<float> getClock,Action<float> setClock)
        {
            while(Vector3.Distance(target.position,destination)>EntranceWaypointEpsilon)
            {
                target.position=Vector3.MoveTowards(target.position,destination,speed*Time.deltaTime);
                if(playSteps)
                {
                    float next=getClock()+Time.deltaTime;
                    if(next>=EntranceStepSoundInterval){next=0f;CampaignAudio.Play("step",true);}
                    setClock(next);
                }
                yield return null;
            }
            target.position=destination;
        }

        private static IEnumerator AnimateDoorOpening(MansionEntranceTrigger trigger)
        {
            CampaignAudio.Play("valve",true);
            if(trigger==null){yield return new WaitForSeconds(EntranceDoorOpenDuration);yield break;}
            Vector3 leftStart=trigger.doorLeftLeaf!=null?trigger.doorLeftLeaf.transform.localPosition:Vector3.zero;
            Vector3 rightStart=trigger.doorRightLeaf!=null?trigger.doorRightLeaf.transform.localPosition:Vector3.zero;
            Color leftColor=trigger.doorLeftLeaf!=null?trigger.doorLeftLeaf.color:Color.white;
            Color rightColor=trigger.doorRightLeaf!=null?trigger.doorRightLeaf.color:Color.white;
            Color voidStart=trigger.doorVoid!=null?trigger.doorVoid.color:Color.black;
            Color voidEnd=new Color(0f,0f,0f,1f);
            float elapsed=0f;
            while(elapsed<EntranceDoorOpenDuration)
            {
                elapsed+=Time.deltaTime;
                float k=Mathf.SmoothStep(0f,1f,elapsed/EntranceDoorOpenDuration);
                if(trigger.doorLeftLeaf!=null)
                {
                    trigger.doorLeftLeaf.transform.localPosition=leftStart+Vector3.left*(EntranceDoorSlideDistance*k);
                    trigger.doorLeftLeaf.color=Color.Lerp(leftColor,new Color(leftColor.r*EntranceDoorDarkFactor,leftColor.g*EntranceDoorDarkFactor,leftColor.b*EntranceDoorDarkFactor,leftColor.a),k);
                }
                if(trigger.doorRightLeaf!=null)
                {
                    trigger.doorRightLeaf.transform.localPosition=rightStart+Vector3.right*(EntranceDoorSlideDistance*k);
                    trigger.doorRightLeaf.color=Color.Lerp(rightColor,new Color(rightColor.r*EntranceDoorDarkFactor,rightColor.g*EntranceDoorDarkFactor,rightColor.b*EntranceDoorDarkFactor,rightColor.a),k);
                }
                if(trigger.doorVoid!=null)trigger.doorVoid.color=Color.Lerp(voidStart,voidEnd,k);
                yield return null;
            }
        }

        private void ClearThreats()
        {
            CampaignProjectile.ClearHostile();
            foreach(var e in FindObjectsByType<MinerEnemy>(FindObjectsSortMode.None))if(e!=null){e.Retire();e.gameObject.SetActive(false);}
        }

        public bool TriggerEnding()
        {
            if(!Game.CanPlay||EndingRunning||!Game.Data.defeated.Contains(CapatazasBoss.DefeatedId))return false;
            CampaignAudio.Play("valve");
            ClearThreats();
            if(Game.IsTrial){Game.CompleteTrial();return true;}
            StartEnding(false);
            return true;
        }

        private void StartEnding(bool alreadyCompleted)
        {
            EndingRunning=true;endingDone=false;endingClock=alreadyCompleted?EpilogueIntroDuration:0f;
            Game.Cinematic=true;
            Game.Player.GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;
            StartCoroutine(Ending());
        }

        private IEnumerator Ending()
        {
            bool tableau=false;
            while(!endingDone)
            {
                if(Game.UI.ScreenName=="cinematic"||endingClock==0f||Game.UI.ScreenName=="game")
                {
                    endingClock+=Time.deltaTime;
                    if(!Game.Data.completed)
                    {
                        if(view!=null)view.Cut(new Vector3(EpilogueCameraX,EpilogueCameraY,EpilogueCameraZ));
                        Game.UI.CinematicFrame("Las Capatazas se retiran. La mansión queda en silencio y el río vuelve a respirar.",()=>endingClock=EpilogueIntroDuration,"FIN DE LA MANSIÓN");
                        if(endingClock>=EpilogueIntroDuration)
                        {
                            if(!Game.Transaction(d=>
                            {
                                if(!d.Grant(CampaignReward.Director))return false;
                                d.scene=ArenaSceneId;d.region=ArenaRegionName;
                                d.checkpoint=CpPreArenaId;
                                d.mineSeconds=d.mineSeconds>0?d.mineSeconds:Math.Max(0,d.activeSeconds-d.mineStarted);
                                d.campaignSeconds=d.activeSeconds;
                                d.x=PostVictorySpawnX;d.y=SafeFloorY;d.z=0f;d.hasPosition=true;
                                return true;
                            },"La Mansión superada · campaña guardada"))yield return null;
                        }
                    }
                    else
                    {
                        if(!tableau)
                        {
                            tableau=true;
                            if(epilogueRoot!=null)epilogueRoot.SetActive(true);
                            Game.Player.gameObject.SetActive(false);
                            if(view!=null)view.Cut(new Vector3(EpilogueTableauX,EpilogueTableauCameraY,EpilogueCameraZ));
                        }
                        string caption=endingClock<EpilogueCaption1End?"Semanas después, el agua comenzó a aclararse. Los refugios siguieron trabajando.":
                            endingClock<EpilogueCaption2End?"Las pruebas salieron de MinerTown y de La Mansión. Mara, Tico y Luma ayudaron a recuperar las orillas.":
                            "Juan: Todavía queda trabajo. Pero el río vuelve a tener una oportunidad.";
                        Game.UI.CinematicFrame(caption,FinishEpilogue,"SEMANAS DESPUÉS");
                        if(endingClock>=EpilogueTotalDuration)FinishEpilogue();
                    }
                }
                yield return null;
            }
        }

        public void FinishEpilogue()
        {
            if(!EndingRunning||!Game.Data.completed||Game.Busy)return;
            if(!Game.Data.epilogueSeen&&!Game.Transaction(d=>{d.epilogueSeen=true;return true;},"Epílogo completado"))return;
            endingDone=true;EndingRunning=false;Game.Cinematic=false;
            if(epilogueRoot!=null)epilogueRoot.SetActive(false);
            Game.Player.transform.position=new Vector3(PostVictorySpawnX,SafeFloorY,0f);
            Game.Player.gameObject.SetActive(true);
            if(view!=null){view.directed=false;view.transform.position=new Vector3(EpilogueCameraX,EpilogueCameraY,EpilogueCameraZ);}
            Game.UI.CampaignResults();
        }
    }
}
