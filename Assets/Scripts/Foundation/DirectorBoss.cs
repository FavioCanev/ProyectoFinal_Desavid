using System.Collections.Generic;
using UnityEngine;
namespace JuanCapi
{
    public sealed class DirectorBoss:SierraDamageTarget
    {
        private const int MaxHealth=42; // Vida total del Director en el encuentro de MinerTown
        private const int Phase1Threshold=28; // Umbral de vida sobre el cual el Director pelea en fase 1
        private const int Phase2Threshold=14; // Umbral de vida (~33 %) por debajo del cual entra en fase final agresiva
        private const int HalfHealthThreshold=21; // Mitad de la vida (50 %) a partir de la cual encadena combinaciones
        private const int PatternCount=8; // Total de patrones de ataque disponibles (5 clásicos + 3 nuevos)
        private const int PatternMelee=0; // Golpe cuerpo a cuerpo frontal con el brazo del exotraje
        private const int PatternWave=1; // Onda terrestre rasante hacia el jugador
        private const int PatternReflector=2; // Disparo reflectable para abrir el núcleo blindado en fase 2
        private const int PatternBurst=3; // Ráfaga de 3 disparos dirigidos al jugador
        private const int PatternCharge=4; // Embestida veloz a ras de suelo cruzando la arena
        private const int PatternFan=5; // Ráfaga en abanico de proyectiles con huecos esquivables
        private const int PatternSlam=6; // Salto alto y caída en picado con doble onda de choque terrestre
        private const int PatternDebris=7; // Lluvia de escombros desde el techo con sombras de aviso en el suelo
        private const float ArenaTriggerX=131f; // Coordenada X del jugador que inicia el combate en la arena
        private const float ArenaMinX=133f; // Límite izquierdo transitable de la arena del Director
        private const float ArenaMaxX=153f; // Límite derecho transitable de la arena del Director
        private const float IntroDuration=1.2f; // Duración de la presentación inicial antes de actuar
        private const float HitBurstRadius=0.6f; // Radio de chispas de plasma al impactar al Director
        private const float DeathBurstRadius=1.8f; // Radio del estallido culminante al destruir el exotraje
        private const float DeathResolveDelay=0.8f; // Espera tras la derrota antes de entregar la recompensa
        private const float CoreHeightRatio=0.55f; // Altura relativa del núcleo blindado en fase 2
        private const float CoreOpenDuration=3f; // Tiempo que permanece abierto el núcleo tras reflejar un disparo
        private const float ArmorRingRadiusX=1.5f; // Semieje horizontal del anillo visual del blindaje
        private const float ArmorRingRadiusY=1.65f; // Semieje vertical del anillo visual del blindaje
        private const float ArmorRingWidth=0.045f; // Grosor del trazo del anillo visual del blindaje
        private const int ArmorRingSegments=40; // Segmentos del anillo del blindaje para curva suave
        private const int ArmorRingSortingOrder=28; // Orden de dibujado del anillo del blindaje
        private const float CannonHeightRatio=0.56f; // Altura relativa del cañón sobre el cuerpo visible para disparos
        private const float MeleeForwardOffset=1f; // Adelanto desde el frente del cuerpo visible para el golpe cuerpo a cuerpo
        private const float MeleeHitWidth=2.6f; // Ancho de la hitbox del golpe cuerpo a cuerpo
        private const float MeleeHitMinHeight=1.6f; // Altura mínima de la hitbox del golpe cuerpo a cuerpo
        private const float WaveOriginPadX=0.25f; // Separación frontal desde el cuerpo para lanzar ondas terrestres
        private const float WaveOriginHeightRatio=0.14f; // Altura baja relativa para emitir ondas rasantes
        private const float CannonOriginPadX=0.3f; // Separación frontal desde el cuerpo para disparos del cañón
        private const float ChargePadX=0.22f; // Margen horizontal extra sobre el collider durante la embestida
        private const float ChargePadY=0.12f; // Margen vertical extra sobre el collider durante la embestida
        private const float SlamPadX=0.45f; // Margen horizontal del impacto al caer en picado
        private const float SlamPadY=0.25f; // Margen vertical del impacto al caer en picado
        private const int MeleeDamageQuarters=4; // Daño de 1 corazón completo (4 cuartos) en el golpe cuerpo a cuerpo
        private const int ChargeDamageQuarters=2; // Daño de medio corazón (2 cuartos) en la embestida y caída
        private const int ProjectileDamageQuarters=2; // Daño de medio corazón (2 cuartos) de los proyectiles
        private const float RunSpeed=4.8f; // Velocidad de desplazamiento táctico al reposicionarse por la arena
        private const float MoveArriveTolerance=0.45f; // Margen de llegada al punto objetivo durante el reposicionamiento
        private const float RepositionDuration=0.95f; // Tiempo máximo de carrera antes de iniciar el siguiente aviso
        private const float ComboRepositionDuration=0.48f; // Reposicionamiento rápido en combinaciones de la segunda mitad
        private const float RepositionLeapDuration=0.58f; // Duración del salto parabólico para cambiar de lado
        private const float RepositionLeapHeight=3.1f; // Altura máxima del salto de reposicionamiento
        private const float RepositionLeapChance=0.42f; // Probabilidad de reposicionarse con salto en lugar de carrera
        private const float ClosePreferredDist=3.2f; // Distancia objetivo cuando el Director decide presionar de cerca
        private const float FarPreferredDist=8.4f; // Distancia objetivo cuando el Director toma distancia para disparar
        private const float SideSwapOffset=5.6f; // Desplazamiento al otro lado del jugador al saltar para cambiar de lado
        private const float TelegraphFlashDuration=0.09f; // Destello breve en el cuerpo al iniciar el aviso del ataque
        private const float WindupPullback=0.34f; // Retroceso visual del cuerpo durante la pose de carga
        private const float TelegraphShakeAmp=0.09f; // Amplitud del temblor corporal durante la carga del ataque
        private const float TelegraphShakeFreq=48f; // Frecuencia del temblor corporal para aviso claro sin flechas
        private const float CrouchSquashX=1.14f; // Ensanchamiento horizontal al agacharse antes de saltar o embestir
        private const float CrouchSquashY=0.84f; // Compresión vertical al agacharse antes de saltar o embestir
        private const float WindupBurstRadius=0.55f; // Radio del destello corporal que anticipa el tipo de ataque
        private const float WaveSpeed=7.6f; // Velocidad horizontal de la onda terrestre estándar
        private const float SlamWaveSpeed=8.4f; // Velocidad horizontal de las ondas dobles tras la caída sísmica
        private const float ReflectableSpeed=4.2f; // Velocidad del proyectil reflectable para dar ventana justa al escudo
        private const float FastShotSpeed=7.8f; // Velocidad de los proyectiles de ráfaga dirigida
        private const float FanShotSpeed=6.6f; // Velocidad de los proyectiles del abanico para permitir esquive limpio
        private const int BurstShotCount=3; // Cantidad de disparos en la ráfaga dirigida
        private const float BurstShotInterval=0.17f; // Separación temporal entre disparos de la ráfaga
        private const int FanShotCount=5; // Cantidad de proyectiles en el abanico (deja huecos esquivables)
        private const float FanTotalAngle=56f; // Apertura angular total en grados del abanico de proyectiles
        private const float ChargeSpeed=13.5f; // Velocidad horizontal de la embestida cruzando la arena
        private const float ChargeDuration=0.82f; // Duración de la embestida a ras de suelo
        private const float BurstDuration=0.62f; // Duración del estado de ataque durante la ráfaga
        private const float QuickAttackDuration=0.32f; // Duración de ataques instantáneos (golpe, onda, reflector, abanico, lluvia)
        private const float SlamRiseDuration=0.34f; // Duración del ascenso en la caída sísmica
        private const float SlamHangDuration=0.16f; // Pausa breve en el aire para que el jugador lea el punto de caída
        private const float SlamFallDuration=0.2f; // Duración de la caída vertical en picado
        private const float SlamApexHeight=5.2f; // Altura máxima del salto antes de caer en picado
        private const float SlamShakeAmplitude=0.14f; // Temblor de cámara al impactar el suelo en la caída sísmica
        private const float SlamShakeDuration=0.14f; // Duración del temblor de cámara en el impacto sísmico
        private const float SlamBurstRadius=1.25f; // Radio del estallido al impactar el suelo en la caída sísmica
        private const int DebrisCountBase=4; // Cantidad de escombros en fases 1 y 2 (deja amplios huecos seguros)
        private const int DebrisCountPhase3=5; // Cantidad de escombros en fase final agresiva
        private const float DebrisWarningDelay=0.85f; // Tiempo de aviso de la sombra en el suelo antes de caer el escombro
        private const float DebrisJitterX=0.7f; // Variación horizontal leve para que las columnas no sean idénticas
        private const float BaseTelegraphTime=0.72f; // Tiempo base de aviso corporal antes de ejecutar un ataque
        private const float HeavyTelegraphTime=0.86f; // Tiempo de aviso extendido para ataques pesados (embestida, caída, reflector)
        private const float StandardRecoveryTime=1.18f; // Ventana de recuperación estándar para castigar al jefe
        private const float ReflectorRecoveryTime=2.75f; // Ventana amplia tras el reflector para devolverlo y aprovechar el núcleo
        private const float Phase3SpeedMult=1.28f; // Multiplicador de velocidad de movimiento y embestida en fase final
        private const float Phase3TelegraphMult=0.78f; // Reducción del tiempo de aviso en fase final (< 35 % vida)
        private const float Phase3RecoveryMult=0.72f; // Reducción de recuperación en fase final para mayor presión
        private const float HalfHealthComboChance=0.38f; // Probabilidad de encadenar movimiento+ataque al bajar del 50 % de vida
        private const float Phase3ComboChance=0.58f; // Probabilidad aumentada de combinación en fase final
        private const float CloseRangeLimit=4.6f; // Distancia por debajo de la cual se priorizan ataques cercanos
        private const float DroneLeftX=136f; // Posición X del dron izquierdo invocado en fase 3
        private const float DroneRightX=150f; // Posición X del dron derecho invocado en fase 3
        private const float DroneSpawnY=2.7f; // Altura de aparición de los drones del Director
        private const int DroneHealth=3; // Vida de cada dron invocado en fase 3
        private const float DroneCooldown=20f; // Tiempo mínimo entre invocaciones de drones en fase 3
        private const string DirectorDefeatedId="DIRECTOR"; // Identificador persistente del Director derrotado
        private const string PostDirectorCheckpoint="CP_M06"; // Checkpoint guardado al derrotar al Director
        private const float PostDirectorSafeX=157f; // Posición X segura fuera de la arena tras vencer al Director
        private const float SafeGroundY=0.08f; // Altura estándar de apoyo sobre el suelo base
        private const string DoubleJumpRewardText="Doble salto: pulsa Saltar en el aire"; // Aviso de recompensa al desbloquear el doble salto
        private static readonly string[] PatternNames={"Golpe","Onda","Reflector","Ráfaga","Embestida","Abanico","Caída sísmica","Lluvia de escombros"};
        public AnimatedActor actor;public GameObject entrance,exit;public int health=MaxHealth;
        public int Phase=>health>Phase1Threshold?1:health>Phase2Threshold?2:3;
        public bool Fighting=>state>0&&state<6;
        public bool Resolved=>state==7;
        public bool CoreOpen=>Phase!=2||Time.time<coreUntil;
        public float CoreRemaining=>Mathf.Max(0,coreUntil-Time.time);
        public string StateName=>new[]{"Waiting","Introduction","Approach","Telegraph","Attack","Recovery","Defeated","Resolved"}[state];
        public string Pattern=>pattern>=0&&pattern<PatternNames.Length?PatternNames[pattern]:PatternNames[0];
        public float TimeToStrike=>state==3?Mathf.Max(0,until-Time.time):-1;
        public int ReflectedHits {get;private set;}
        public int ArmorBlocks {get;private set;}
        public int SummonPeak {get;private set;}
        private int state,pattern,lastPattern=-1,shots;private float until,started,facing=-1,coreUntil,nextSummon;private bool hit,comboActive,moveLeap;
        private float groundY,moveStartX,moveTargetX,moveDuration,telegraphDuration,slamStartX,slamTargetX;
        private Vector2 locked;private Vector3 baseActorScale=Vector3.one;private LineRenderer armor;private Material armorMaterial;
        private readonly List<MineEnemy> drones=new List<MineEnemy>();
        private GameRuntime Game=>GameRuntime.Instance;
        private void Start()
        {
            groundY=transform.position.y;if(actor!=null)baseActorScale=actor.transform.localScale;
            EnsureBodyFit(actor!=null?actor.sprite:null,true);actor.Face(-1);actor.Play("Idle");Gates(false);
            var ring=new GameObject("Núcleo · blindaje");ring.transform.SetParent(transform,false);ring.transform.localPosition=Vector3.up*1.7f;
            armor=ring.AddComponent<LineRenderer>();armorMaterial=new Material(Shader.Find("Sprites/Default"));armor.sharedMaterial=armorMaterial;
            armor.useWorldSpace=false;armor.loop=true;armor.positionCount=ArmorRingSegments;armor.startWidth=armor.endWidth=ArmorRingWidth;armor.sortingOrder=ArmorRingSortingOrder;
            for(int i=0;i<ArmorRingSegments;i++){float a=i*Mathf.PI*2f/ArmorRingSegments;armor.SetPosition(i,new Vector3(Mathf.Cos(a)*ArmorRingRadiusX,Mathf.Sin(a)*ArmorRingRadiusY));}
            if(Game.Data.defeated.Contains(DirectorDefeatedId)||Game.Data.completed){health=0;state=7;GetComponent<Collider2D>().enabled=false;actor.Play("Death",true);}
        }
        private void OnDestroy(){if(armorMaterial!=null)Destroy(armorMaterial);}
        private void Gates(bool on){entrance.SetActive(on);exit.SetActive(on);}
        private void Update()
        {
            if(Game?.CanPlay!=true)return;
            Game.UI.EncounterMeter(health,MaxHealth,Fighting,"DIRECTOR · EXOTRAJE",CampaignArt.Current.directorPortrait);
            Game.UI.DirectorCore(Fighting&&Phase==2,CoreOpen,CoreRemaining);
            armor.enabled=Fighting&&Phase==2;armor.startColor=armor.endColor=CoreOpen?new Color(.2f,1,1,.7f):new Color(1,.75f,.2f,.85f);
            if(armor.enabled)armor.transform.position=BodyPoint(BodyHalfRatio,CoreHeightRatio);
            if(state==7)return;
            if(state==6){if(Time.time>=until)Resolve();return;}
            Vector2 delta=Game.Player.Center-BodyCenter;
            if(state==0)
            {if(Game.Player.transform.position.x>ArenaTriggerX&&Game.Data.maintenanceKey&&Game.Data.rescues.Contains("LUMA")){state=1;until=Time.time+IntroDuration;Gates(true);actor.Play("Telegraph",true);}return;}
            if(state==1){if(Time.time>=until)Approach(false);return;}
            if(Fighting&&state>=2&&health>0)TryContactDamage(Game.Player);
            if(state==2)UpdateReposition(delta);
            else if(state==3)UpdateTelegraph();
            else if(state==4)UpdateAttack();
            else if(state==5&&Time.time>=until)Approach(false);
        }
        private void Approach(bool fastCombo)
        {
            state=2;started=Time.time;ResetActorVisual();
            float playerX=Game.Player.Center.x,selfX=transform.position.x,distX=Mathf.Abs(playerX-selfX);
            float speedMult=Phase==3?Phase3SpeedMult:1f;
            moveStartX=selfX;
            moveLeap=!fastCombo&&Random.value<RepositionLeapChance;
            if(moveLeap)
            {
                float otherSide=playerX+(selfX<playerX?SideSwapOffset:-SideSwapOffset);
                if(otherSide<ArenaMinX+1f||otherSide>ArenaMaxX-1f)otherSide=selfX<((ArenaMinX+ArenaMaxX)*0.5f)?ArenaMaxX-2f:ArenaMinX+2f;
                moveTargetX=Mathf.Clamp(otherSide,ArenaMinX,ArenaMaxX);
                moveDuration=RepositionLeapDuration/speedMult;until=Time.time+moveDuration;actor.Play("Run");
            }
            else
            {
                bool approachClose=distX>FarPreferredDist||Random.value<0.55f;
                float sign=selfX<playerX?-1f:1f;
                float desired=approachClose?playerX+sign*ClosePreferredDist:playerX+sign*FarPreferredDist;
                moveTargetX=Mathf.Clamp(desired,ArenaMinX,ArenaMaxX);
                moveDuration=(fastCombo?ComboRepositionDuration:RepositionDuration)/speedMult;until=Time.time+moveDuration;actor.Play("Run");
            }
            facing=moveTargetX<selfX?-1f:1f;actor.Face(facing);
        }
        private void UpdateReposition(Vector2 delta)
        {
            if(moveLeap)
            {
                float t=Mathf.Clamp01((Time.time-started)/Mathf.Max(0.05f,moveDuration));
                float x=Mathf.Lerp(moveStartX,moveTargetX,t),y=groundY+Mathf.Sin(t*Mathf.PI)*RepositionLeapHeight;
                transform.position=new Vector3(x,y,transform.position.z);
                if(t>=1f){transform.position=new Vector3(moveTargetX,groundY,transform.position.z);facing=delta.x<0?-1:1;actor.Face(facing);Windup();}
                return;
            }
            float diff=moveTargetX-transform.position.x;
            float speed=RunSpeed*(Phase==3?Phase3SpeedMult:1f);
            if(Mathf.Abs(diff)>MoveArriveTolerance&&Time.time<until)
            {
                float dir=Mathf.Sign(diff);facing=dir;actor.Face(facing);
                var p=transform.position;p.x=Mathf.Clamp(p.x+dir*speed*Time.deltaTime,ArenaMinX,ArenaMaxX);p.y=groundY;transform.position=p;actor.Play("Run");
            }
            else{facing=delta.x<0?-1:1;actor.Face(facing);Windup();}
        }
        private void Windup()
        {
            float distX=Mathf.Abs(Game.Player.Center.x-BodyCenter.x);
            pattern=SelectNextPattern(distX);lastPattern=pattern;
            bool heavy=pattern==PatternCharge||pattern==PatternSlam||pattern==PatternReflector;
            float mult=Phase==3?Phase3TelegraphMult:1f;
            telegraphDuration=(heavy?HeavyTelegraphTime:BaseTelegraphTime)*mult;
            state=3;started=Time.time;until=Time.time+telegraphDuration;
            locked=Game.Player.Center;facing=locked.x<BodyCenter.x?-1f:1f;actor.Face(facing);BodyFit?.SyncNow();actor.Play("Telegraph",true);
            GameFeel.Flash(Renderers,TelegraphFlashDuration);
            Color cueColor=pattern==PatternReflector?Color.cyan:(pattern==PatternMelee||pattern==PatternCharge||pattern==PatternSlam)?Color.yellow:new Color(1f,0.55f,0.2f);
            PlasmaEffects.Burst(BodyPoint(BodyHalfRatio,pattern==PatternSlam?0.2f:CannonHeightRatio),cueColor,WindupBurstRadius);
        }
        private void UpdateTelegraph()
        {
            float t=Mathf.Clamp01((Time.time-started)/Mathf.Max(0.05f,telegraphDuration));
            if(actor!=null)
            {
                float dir=SpriteFacing(facing);
                float shake=Mathf.Sin(Time.time*TelegraphShakeFreq)*TelegraphShakeAmp*t;
                bool crouch=pattern==PatternSlam||pattern==PatternCharge||pattern==PatternDebris;
                actor.transform.localPosition=new Vector3(-dir*WindupPullback*t+shake,crouch?-0.08f*t:0f,0f);
                actor.transform.localScale=crouch?Vector3.Scale(baseActorScale,new Vector3(Mathf.Lerp(1f,CrouchSquashX,t),Mathf.Lerp(1f,CrouchSquashY,t),1f)):baseActorScale;
            }
            if(Time.time<until)return;
            ResetActorVisual();state=4;started=Time.time;hit=false;shots=0;actor.Play("Attack",true);
            if(pattern==PatternSlam){slamStartX=transform.position.x;slamTargetX=Mathf.Clamp(Game.Player.Center.x,ArenaMinX,ArenaMaxX);until=Time.time+SlamRiseDuration+SlamHangDuration+SlamFallDuration;}
            else if(pattern==PatternCharge)until=Time.time+ChargeDuration/(Phase==3?Phase3SpeedMult:1f);
            else if(pattern==PatternBurst)until=Time.time+BurstDuration;
            else until=Time.time+QuickAttackDuration;
        }
        private void UpdateAttack()
        {
            float dir=SpriteFacing(facing);
            if(pattern==PatternMelee&&!hit&&OverlapsPlayerBox(Game.Player,BodyFront(dir,MeleeForwardOffset,BodyHalfRatio),new Vector2(MeleeHitWidth,Mathf.Max(MeleeHitMinHeight,BodySize.y))))
            {hit=true;Game.Player.DamageQuarters(BodyCenter,MeleeDamageQuarters,true);}
            else if(pattern==PatternWave&&!hit)
            {hit=true;CampaignProjectile.Launch(BodyFront(dir,WaveOriginPadX,WaveOriginHeightRatio),Vector2.right*dir*WaveSpeed,true,false,false,gameObject,ProjectileDamageQuarters);}
            else if(pattern==PatternReflector&&!hit)
            {hit=true;FireAimed(true);}
            else if(pattern==PatternBurst&&shots<BurstShotCount&&Time.time-started>=shots*BurstShotInterval)
            {shots++;locked=Game.Player.Center;FireAimed(false);}
            else if(pattern==PatternCharge)
            {
                float speed=ChargeSpeed*(Phase==3?Phase3SpeedMult:1f);
                var p=transform.position;p.x=Mathf.Clamp(p.x+dir*speed*Time.deltaTime,ArenaMinX,ArenaMaxX);p.y=groundY;transform.position=p;
                if(!hit&&OverlapsPlayerBody(Game.Player,ChargePadX,ChargePadY)){hit=true;Game.Player.DamageQuarters(BodyCenter,ChargeDamageQuarters,true);}
            }
            else if(pattern==PatternFan&&!hit)
            {hit=true;FireFan();}
            else if(pattern==PatternSlam)
            {UpdateSlam();}
            else if(pattern==PatternDebris&&!hit)
            {hit=true;SpawnDebrisRain();}
            if(Time.time>=until)FinishAttack();
        }
        private void UpdateSlam()
        {
            float elapsed=Time.time-started;
            if(elapsed<SlamRiseDuration)
            {
                float t=elapsed/SlamRiseDuration;
                transform.position=new Vector3(Mathf.Lerp(slamStartX,slamTargetX,t),groundY+Mathf.Sin(t*Mathf.PI*0.5f)*SlamApexHeight,transform.position.z);
            }
            else if(elapsed<SlamRiseDuration+SlamHangDuration)
            {
                transform.position=new Vector3(slamTargetX,groundY+SlamApexHeight,transform.position.z);
            }
            else
            {
                float t=Mathf.Clamp01((elapsed-SlamRiseDuration-SlamHangDuration)/SlamFallDuration);
                transform.position=new Vector3(slamTargetX,Mathf.Lerp(groundY+SlamApexHeight,groundY,t*t),transform.position.z);
                if(t>=1f&&!hit)
                {
                    hit=true;transform.position=new Vector3(slamTargetX,groundY,transform.position.z);
                    GameFeel.Shake(SlamShakeAmplitude,SlamShakeDuration);
                    PlasmaEffects.Burst(new Vector2(slamTargetX,groundY+0.2f),new Color(1f,0.65f,0.2f),SlamBurstRadius);
                    if(OverlapsPlayerBody(Game.Player,SlamPadX,SlamPadY))Game.Player.DamageQuarters(BodyCenter,ChargeDamageQuarters,true);
                    Vector2 leftOrigin=BodyFront(-1f,WaveOriginPadX,WaveOriginHeightRatio),rightOrigin=BodyFront(1f,WaveOriginPadX,WaveOriginHeightRatio);
                    CampaignProjectile.Launch(leftOrigin,Vector2.left*SlamWaveSpeed,true,false,false,gameObject,ProjectileDamageQuarters);
                    CampaignProjectile.Launch(rightOrigin,Vector2.right*SlamWaveSpeed,true,false,false,gameObject,ProjectileDamageQuarters);
                }
            }
        }
        private void FireAimed(bool reflectable)
        {
            float dir=SpriteFacing(facing);
            Vector2 origin=BodyFront(dir,CannonOriginPadX,CannonHeightRatio),direction=(locked-origin).normalized;
            CampaignProjectile.Launch(origin,direction*(reflectable?ReflectableSpeed:FastShotSpeed),true,reflectable,false,gameObject,ProjectileDamageQuarters);
        }
        private void FireFan()
        {
            float dir=SpriteFacing(facing);
            Vector2 origin=BodyFront(dir,CannonOriginPadX,CannonHeightRatio),toPlayer=(Game.Player.Center-origin).normalized;
            float baseAngle=Mathf.Atan2(toPlayer.y,toPlayer.x)*Mathf.Rad2Deg;
            float step=FanTotalAngle/(FanShotCount-1);
            for(int i=0;i<FanShotCount;i++)
            {
                float rad=(baseAngle-FanTotalAngle*0.5f+step*i)*Mathf.Deg2Rad;
                CampaignProjectile.Launch(origin,new Vector2(Mathf.Cos(rad),Mathf.Sin(rad))*FanShotSpeed,true,false,false,gameObject,ProjectileDamageQuarters);
            }
        }
        private void SpawnDebrisRain()
        {
            int count=Phase==3?DebrisCountPhase3:DebrisCountBase;
            float span=(ArenaMaxX-ArenaMinX)/count;
            for(int i=0;i<count;i++)
            {
                float x=Mathf.Clamp(ArenaMinX+span*(i+0.5f)+Random.Range(-DebrisJitterX,DebrisJitterX),ArenaMinX+0.8f,ArenaMaxX-0.8f);
                DirectorDebrisShadow.Spawn(x,groundY,DebrisWarningDelay*(Phase==3?Phase3TelegraphMult:1f),gameObject,ProjectileDamageQuarters);
            }
        }
        private void FinishAttack()
        {
            transform.position=new Vector3(transform.position.x,groundY,transform.position.z);
            bool allowCombo=health<=HalfHealthThreshold&&!comboActive&&!(Phase==2&&pattern==PatternReflector);
            float chance=Phase==3?Phase3ComboChance:HalfHealthComboChance;
            if(allowCombo&&Random.value<chance){comboActive=true;Approach(true);return;}
            comboActive=false;Recovery();
        }
        private int SelectNextPattern(float distX)
        {
            float[] weights=new float[PatternCount];
            if(Phase==1)
            {
                weights[PatternMelee]=distX<CloseRangeLimit?3.2f:0.8f;
                weights[PatternWave]=2.2f;
                weights[PatternCharge]=2.0f;
                weights[PatternFan]=2.0f;
                weights[PatternSlam]=1.8f;
                weights[PatternDebris]=1.2f;
            }
            else if(Phase==2)
            {
                weights[PatternReflector]=CoreOpen?1.2f:4.5f;
                weights[PatternBurst]=2.0f;
                weights[PatternFan]=2.2f;
                weights[PatternDebris]=2.0f;
                weights[PatternSlam]=1.8f;
                weights[PatternCharge]=1.4f;
            }
            else
            {
                weights[PatternCharge]=2.8f;
                weights[PatternSlam]=2.6f;
                weights[PatternFan]=2.2f;
                weights[PatternDebris]=2.2f;
                weights[PatternBurst]=1.8f;
                weights[PatternWave]=1.6f;
                weights[PatternMelee]=distX<CloseRangeLimit?2.4f:0.6f;
            }
            if(lastPattern>=0&&lastPattern<PatternCount)weights[lastPattern]=0f;
            float total=0f;for(int i=0;i<PatternCount;i++)total+=weights[i];
            if(total<=0f)return PatternWave;
            float roll=Random.Range(0f,total),acc=0f;
            for(int i=0;i<PatternCount;i++){acc+=weights[i];if(roll<=acc)return i;}
            return PatternWave;
        }
        private void ResetActorVisual()
        {if(actor!=null){actor.transform.localPosition=Vector3.zero;actor.transform.localScale=baseActorScale;}}
        private void Recovery()
        {
            ResetActorVisual();state=5;
            float baseRec=pattern==PatternReflector?ReflectorRecoveryTime:StandardRecoveryTime;
            until=Time.time+baseRec*(Phase==3?Phase3RecoveryMult:1f);actor.Play("Recovery",true);
            if(Phase==3&&Time.time>=nextSummon)
            {
                drones.RemoveAll(d=>d==null||d.Dead);if(drones.Count==0)
                {drones.Add(CreateDrone(DroneLeftX));drones.Add(CreateDrone(DroneRightX));SummonPeak=Mathf.Max(SummonPeak,drones.Count);nextSummon=Time.time+DroneCooldown;}
            }
        }
        private MineEnemy CreateDrone(float x)
        {
            var go=new GameObject("Dron del Director");go.transform.position=new Vector3(x,DroneSpawnY);
            var d=go.AddComponent<MineEnemy>();d.drone=d.summoned=true;d.health=DroneHealth;
            var art=CampaignArt.Current;d.actor=AnimatedActor.Create("Dron",go.transform,art.enemyControllers[1],art.enemies[1],.8f);d.actor.sprite.sharedMaterial=art.enemyMaterial;
            var c=go.AddComponent<BoxCollider2D>();c.isTrigger=true;c.size=new Vector2(1.3f,1);return d;
        }
        protected override void Hit(Vector2 origin){Damage(1,false);}
        public override void PlasmaHit(Vector2 origin,int damage){Damage(damage,damage>=3);}
        private void Damage(int amount,bool reflected)
        {
            if(!Fighting||state==1||Game?.CanPlay!=true)return;
            Vector2 coreCenter=BodyPoint(BodyHalfRatio,CoreHeightRatio);
            if(Phase==2)
            {
                if(reflected){ReflectedHits++;coreUntil=Time.time+CoreOpenDuration;PlasmaEffects.Burst(coreCenter,Color.cyan,1.2f);}
                else if(!CoreOpen){ArmorBlocks++;PlasmaEffects.Burst(coreCenter,Color.yellow,.3f);return;}
            }
            health=Mathf.Max(0,health-amount);
            GameFeel.Flash(Renderers,HitFlashDuration);
            Vector2 hitCenter=BodyCenter;
            PlasmaEffects.Burst(hitCenter,Color.cyan,HitBurstRadius);
            if(health==0)
            {
                ResetActorVisual();transform.position=new Vector3(transform.position.x,groundY,transform.position.z);
                state=6;until=Time.time+DeathResolveDelay;actor.Defeat();GetComponent<Collider2D>().enabled=false;armor.enabled=false;
                PlasmaEffects.Burst(hitCenter,Color.cyan,DeathBurstRadius);
                GameFeel.Shake(DeathShakeAmplitude,DeathShakeDuration);
                foreach(var drone in drones)if(drone!=null&&!drone.Dead)drone.Retire();
                CampaignProjectile.ClearHostile();DirectorDebrisShadow.ClearAll();
            }
        }
        private void Resolve()
        {
            if(!Game.Transaction(d=>{if(d.defeated.Contains(DirectorDefeatedId))return false;d.defeated.Add(DirectorDefeatedId);d.doubleJump=true;d.checkpoint=PostDirectorCheckpoint;d.x=PostDirectorSafeX;d.y=SafeGroundY;d.z=0;d.hasPosition=true;return true;},DoubleJumpRewardText))return;
            state=7;Gates(false);MineLevel.Current?.ShowDoubleJumpReward(transform.position+Vector3.up);
            Game.UI.EncounterMeter(0,MaxHealth,false,"",CampaignArt.Current.directorPortrait);Game.UI.DirectorCore(false,false,0);
            EnemyLoot.DropBoss(BodyCenter,DirectorDefeatedId);
        }
    }
}
