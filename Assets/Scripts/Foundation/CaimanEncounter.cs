using UnityEngine;

namespace JuanCapi
{
    public sealed class CaimanEncounter:SierraDamageTarget
    {
        private const float HitBurstRadius=0.65f; // Radio del pulso de chispas al recibir impacto el caimán
        private const float DeathBurstRadius=1.6f; // Radio del estallido mayor al morir el jefe como en Hollow Knight
        private const float AquaticStrikeDuration=0.8f; // Duración activa de la embestida acuática
        private const float ClawStrikeDuration=0.22f; // Duración activa del ataque de garra terrestre
        private const float PushStrikeDuration=0.45f; // Duración activa del empujón terrestre
        private const float RockStrikeDuration=0.7f; // Duración total de la animación al lanzar la piedra
        private const float RockRecoilDuration=0.25f; // Duración del retroceso del cuerpo al soltar la piedra
        private const float AquaticChargePadX=0.18f; // Margen horizontal extra sobre el collider ajustado en embestida acuática
        private const float AquaticChargePadY=0.14f; // Margen vertical extra sobre el collider ajustado en embestida acuática
        private const float ClawForwardOffset=0.85f; // Adelanto desde el borde frontal del cuerpo visible para centrar la garra
        private const float ClawHitWidth=2.4f; // Ancho de la hitbox del zarpazo terrestre
        private const float ClawHitMinHeight=1.4f; // Altura mínima de la hitbox del zarpazo terrestre
        private const float ClawHeightRatio=0.48f; // Altura relativa sobre el cuerpo donde golpea la garra
        private const float PushPadX=0.2f; // Margen horizontal extra sobre el collider ajustado durante el empujón
        private const float PushPadY=0.1f; // Margen vertical extra sobre el collider ajustado durante el empujón
        private const float RockOriginPadX=0.25f; // Separación frontal desde el cuerpo visible al soltar la piedra
        private const float RockOriginHeightRatio=0.78f; // Altura relativa del brazo levantado al lanzar la piedra
        private const int AttackDamageQuarters=2; // Daño de medio corazón (2 cuartos) en los ataques del caimán
        public bool aquatic;
        public AnimatedActor actor;
        public GameObject entrance,exit;
        public int health;
        public int Maximum=>aquatic?24:30;
        public bool Fighting=>state>=1&&state<=5;
        public bool Resolved=>state==8;
        public string StateName=>new[]{"Waiting","Introduction","Approach","Telegraph","Attack","Recovery","Defeated","Retreat","Resolved"}[state];
        public string Pattern=>aquatic?"Embestida":pattern==0?"Garra":pattern==1?"Empujón":"Piedra";
        public float TimeToStrike=>state==3?Mathf.Max(0,until-Time.time):-1;
        public Vector2 ChargeDirection { get; private set; }
        private int state,pattern,cycle,charges;
        private float until,started,facing=-1;
        private bool hit,thrown,diving;
        private Vector2 lockedTarget;
        private AttackPose pose;
        private GameRuntime Game=>GameRuntime.Instance;
        private void Start()
        {
            health=Maximum;pose=AttackPose.Attach(gameObject,actor!=null?actor.sprite:null);EnsureBodyFit(actor!=null?actor.sprite:null,!aquatic);actor.Face(-1);actor.Play("Idle");Gates(false);
            string flag=aquatic?"CAIMAN_WATER":"CAIMAN_LAND";
            if(Game.Data.defeated.Contains(flag)||aquatic&&Game.Data.shield||!aquatic&&Game.Data.gun)
            {state=8;health=0;gameObject.SetActive(false);return;}
        }
        private void Gates(bool active){entrance.SetActive(active);exit.SetActive(active);}
        private void Update()
        {
            if(Game==null||Game.Busy||Game.UI.IsOpen||!Game.CanPlay&&state!=7)return;
            Game.UI.EncounterMeter(health,Maximum,Fighting,aquatic?"CAIMÁN · AGUAS PROFUNDAS":"CAIMÁN · GUARDIÁN DEL PANTANO",CampaignArt.Current.caimanPortrait);
            if(state==8)return;
            if(state==6){if(Time.time>=until)ConfirmVictory();return;}
            if(state==7)
            {
                actor.Face(1);
                if(!diving)
                {
                    actor.Play("Escape");transform.position=Vector3.MoveTowards(transform.position,new Vector3(SwampLevel.ShoreX-.1f,0,0),7*Time.deltaTime);
                    if(transform.position.x>=SwampLevel.ShoreX-.11f){diving=true;started=Time.time;actor.Play("Death",true);PlasmaEffects.Burst(new Vector3(SwampLevel.ShoreX+.2f,-.15f),new Color(.4f,.8f,.75f),1.3f);CampaignAudio.Play("swim");}
                }
                else
                {
                    float t=Time.time-started;transform.position+=new Vector3(1.5f,-2,0)*Time.deltaTime;
                    actor.sprite.color=new Color(1,1,1,1-Mathf.Clamp01((t-.45f)/.4f));
                    if(t>=.85f){state=8;gameObject.SetActive(false);}
                }
                return;
            }
            Vector2 player=Game.Player.Center,position=BodyCenter,delta=player-position;
            if(state==0)
            {
                bool arrived=aquatic?player.x>66&&Game.Data.rescues.Contains("TICO"):player.x>82&&Game.Data.collected.Contains("P03_CABLE");
                if(arrived){state=1;until=Time.time+1.1f;Gates(true);actor.Play("Appear",true);}return;
            }
            if(state==1){if(Time.time>=until)Approach();return;}
            if(Fighting&&state>=2&&health>0)TryContactDamage(Game.Player);
            if(state==2)
            {
                Face(delta);actor.Play(aquatic?health<=12?"Enraged":"Swim":"Run");
                if(aquatic)
                {
                    Vector2 desired=delta.magnitude<5?-delta.normalized:delta.normalized;
                    MoveWater(Steer(desired)*3.1f*Time.deltaTime);
                    if(Time.time>=until||delta.magnitude<8){charges=health<=12?2:1;Windup();}
                }
                else
                {
                    var p=transform.position;p.x=Mathf.Clamp(p.x+Mathf.Sign(delta.x)*2.8f*Time.deltaTime,84,102);transform.position=p;
                    if(Time.time>=until||Mathf.Abs(delta.x)<3.2f)Windup();
                }
            }
            else if(state==3)
            {
                if(aquatic)
                {
                    if(until-Time.time>.2f)ChargeDirection=delta.normalized;
                    Face(ChargeDirection);BodyFit?.SyncNow();
                }
                if(Time.time>=until)
                {
                    float strikeDur=aquatic?AquaticStrikeDuration:pattern==0?ClawStrikeDuration:pattern==1?PushStrikeDuration:RockStrikeDuration;
                    state=4;started=Time.time;until=Time.time+strikeDur;hit=thrown=false;
                    actor.Play(aquatic?health<=12?"ChargeAlt":"Charge":pattern==0?"Claw":pattern==1?"Push":"Rock",true);
                    if(aquatic||pattern!=2)pose?.Strike(aquatic?ChargeDirection:Vector2.right*SpriteFacing(facing),strikeDur);
                }
            }
            else if(state==4)
            {
                if(aquatic)
                {
                    bool blocked=MoveWater(ChargeDirection*11*Time.deltaTime);
                    if(!hit&&OverlapsPlayerBody(Game.Player,AquaticChargePadX,AquaticChargePadY)){hit=true;Game.Player.DamageQuarters(BodyCenter,AttackDamageQuarters,true);}
                    if(blocked||Time.time>=until)Recovery();
                }
                else
                {
                    float dir=SpriteFacing(facing);
                    if(pattern==1){var p=transform.position;p.x=Mathf.Clamp(p.x+dir*8*Time.deltaTime,84,102);transform.position=p;}
                    if(pattern==2&&!thrown&&Time.time-started>.22f)
                    {
                        thrown=true;Vector2 origin=BodyFront(dir,RockOriginPadX,RockOriginHeightRatio);
                        Vector2 travel=lockedTarget-origin;float flight=Mathf.Clamp(Mathf.Abs(travel.x)/8,.6f,1.5f);
                        CampaignProjectile.Launch(origin,new Vector2(travel.x/flight,travel.y/flight+.5f*9.81f*1.3f*flight),true,false,true,gameObject,AttackDamageQuarters);
                        pose?.Strike(Vector2.right*dir,RockRecoilDuration,true);
                    }
                    bool landHit=pattern==0?OverlapsPlayerBox(Game.Player,BodyFront(dir,ClawForwardOffset,ClawHeightRatio),new Vector2(ClawHitWidth,Mathf.Max(ClawHitMinHeight,BodySize.y))):
                        pattern==1&&OverlapsPlayerBody(Game.Player,PushPadX,PushPadY);
                    if(pattern!=2&&!hit&&landHit){hit=true;Game.Player.DamageQuarters(BodyCenter,AttackDamageQuarters,true);}
                    if(Time.time>=until)Recovery();
                }
            }
            else if(state==5&&Time.time>=until)
            {if(aquatic&&charges>1){charges--;Windup();}else Approach();}
        }
        private void Approach(){state=2;until=Time.time+(aquatic?1.2f:health<=15?1.1f:1.3f);}
        private void Windup()
        {
            state=3;var delta=Game.Player.Center-BodyCenter;ChargeDirection=delta.normalized;
            facing=delta.x<0?-1:1;Face(delta);BodyFit?.SyncNow();lockedTarget=Game.Player.Center;
            pattern=cycle++%3;float preparation=aquatic?(health<=12?.75f:.9f):pattern==0?.7f:pattern==1?.85f:1;
            until=Time.time+preparation;actor.Play(!aquatic&&pattern==2?"RockPrepare":"Telegraph",true);
            float dir=SpriteFacing(facing);
            pose?.Anticipate(aquatic?ChargeDirection:Vector2.right*dir,preparation);
        }
        private void Recovery()
        {float recoverDur=aquatic?(charges>1?.25f:health<=12?1.7f:1.4f):pattern==0?1:pattern==1?1.3f:1.4f;state=5;actor.Play("Recovery",true);pose?.Recover(recoverDur);until=Time.time+recoverDur;}
        private void Face(Vector2 direction)
        {
            if(direction.sqrMagnitude<.001f)return;actor.Face(direction.x);
            if(aquatic)actor.transform.localRotation=Quaternion.Euler(0,0,Mathf.Clamp(Mathf.Atan2(direction.y,Mathf.Abs(direction.x))*Mathf.Rad2Deg*Mathf.Sign(direction.x),-32,32));
        }
        private Vector2 Steer(Vector2 direction)
        {
            if(!Physics2D.CircleCast(transform.position,1,direction,2,1<<3))return direction;
            Vector2 best=direction;float score=-100;
            foreach(float a in new[]{-80f,-40,40,80,120,-120,180})
            {
                Vector2 d=Quaternion.Euler(0,0,a)*direction;var h=Physics2D.CircleCast(transform.position,1,d,3,1<<3);
                float value=(h.collider!=null?h.distance:3)+Vector2.Dot(direction,d)*.4f;if(value>score){score=value;best=d;}
            }
            return best;
        }
        private bool MoveWater(Vector2 movement)
        {
            Vector2 current=transform.position;var cast=Physics2D.CircleCast(current,1,movement.normalized,movement.magnitude,1<<3);
            bool blocked=cast.collider!=null;if(blocked)movement=movement.normalized*Mathf.Max(0,cast.distance-.03f);
            Vector2 next=current+movement,clamped=new Vector2(Mathf.Clamp(next.x,67.5f,89),Mathf.Clamp(next.y,2.3f,16.5f));
            transform.position=clamped;return blocked||(clamped-next).sqrMagnitude>.0001f;
        }
        protected override void Hit(Vector2 origin){if(!aquatic)Damage(1);}
        public override void PlasmaHit(Vector2 origin,int amount){if(aquatic)Damage(amount);}
        private void Damage(int amount)
        {
            if(Game?.CanPlay!=true||!Fighting||state==1||health<=0)return;
            health=Mathf.Max(0,health-amount);
            GameFeel.Flash(Renderers,HitFlashDuration);
            Vector2 hitCenter=BodyCenter;
            PlasmaEffects.Burst(hitCenter,Color.cyan,HitBurstRadius);
            if(health==0)
            {
                if(!aquatic)CampaignAudio.Play("hit",false,true);state=6;until=Time.time+.65f;actor.Play("Hurt",true);pose?.Cancel();CampaignProjectile.ClearHostile();GetComponent<Collider2D>().enabled=false;
                PlasmaEffects.Burst(hitCenter,Color.cyan,DeathBurstRadius);
                GameFeel.Shake(DeathShakeAmplitude,DeathShakeDuration);
            }
        }
        private void ConfirmVictory()
        {
            string id=aquatic?"CAIMAN_WATER":"CAIMAN_LAND";
            if(!Game.Transaction(d=>{if(d.defeated.Contains(id))return false;d.defeated.Add(id);d.x=aquatic?92:104;d.y=aquatic?8:.08f;d.z=0;d.hasPosition=true;return true;},aquatic?"La abrazadera se ha desprendido":"El caimán huye hacia el agua"))return;
            Gates(false);Game.UI.EncounterMeter(0,Maximum,false,"",CampaignArt.Current.caimanPortrait);
            EnemyLoot.DropBoss(BodyCenter,id,aquatic);
            if(aquatic){state=8;actor.Defeat();GetComponent<Collider2D>().enabled=false;}
            else {state=7;started=Time.time;actor.Play("Escape",true);}
        }
    }
}
