using UnityEngine;

namespace JuanCapi
{
    public sealed class RastreadorBoss:SierraDamageTarget
    {
        private const float HitBurstRadius=0.7f; // Radio del pulso de chispas al recibir impacto el jefe
        private const float DeathBurstRadius=1.8f; // Radio del estallido mayor al morir el jefe como en Hollow Knight
        private const float SweepForwardOffset=0.85f; // Adelanto desde el frente del cuerpo visible para centrar el barrido
        private const float SweepHitWidth=2.6f; // Ancho de la hitbox del barrido frontal del Rastreador
        private const float SweepHitMinHeight=1.3f; // Altura mínima de la hitbox del barrido frontal
        private const float SweepHeightRatio=0.42f; // Altura relativa sobre el cuerpo donde barre el Rastreador
        private const float SweepTelegraphHeight=0.32f; // Grosor visual del rectángulo de aviso de barrido
        private const float HeavyLandingRadius=2f; // Radio de impacto al caer del salto pesado
        private const float HeavyTelegraphWidth=4f; // Ancho visual del aviso del salto pesado (diámetro del radio de impacto)
        private const float HeavyTelegraphFloorLift=0.12f; // Elevación mínima del aviso sobre el suelo para legibilidad
        private const float HeavyTelegraphHeight=0.45f; // Grosor visual del aviso de aterrizaje pesado
        private const float ImpulsePadX=0.18f; // Margen horizontal extra sobre el collider ajustado durante el impulso
        private const float ImpulsePadY=0.1f; // Margen vertical extra sobre el collider ajustado durante el impulso
        private const float ImpulseTelegraphOffset=3.2f; // Adelanto desde el frente visible para el rectángulo de aviso del impulso
        private const float ImpulseTelegraphWidth=6.8f; // Ancho del rectángulo de aviso del impulso
        private const float ImpulseTelegraphHeight=0.3f; // Grosor visual del aviso del impulso
        private const int HeavyDamageQuarters=4; // Daño de 1 corazón completo (4 cuartos) en salto pesado
        private const int StandardDamageQuarters=2; // Daño de medio corazón (2 cuartos) en barrido e impulso
        public AnimatedActor actor;
        public GameObject leftGate,rightGate;
        public int health=24;
        public bool Fighting=>state>0&&state<7;
        public bool Resolved=>state==8;
        public string Pattern=>pattern==0?"Barrido":pattern==1?"Salto pesado":"Impulso";
        public float TimeToStrike=>state==3?Mathf.Max(0,until-Time.time):-1;
        public string StateName=>new[]{"Dormant","Intro","Approach","Windup","Strike","Recovery","Defeat","Reward","Resolved"}[state];
        private int state,pattern,cycle;
        private float until,started,facing=-1;
        private Vector3 origin,landing;
        private SierraThreat warning;
        private GameRuntime Game=>GameRuntime.Instance;
        private void Start()
        {
            warning=SierraThreat.Create(transform);EnsureBodyFit(actor!=null?actor.sprite:null,true);
            if(Game.Data.dash){state=8;health=0;gameObject.SetActive(false);Gates(false);return;}
            actor.Face(-1);actor.Play("Idle");Gates(false);
        }
        private void Gates(bool closed){leftGate.SetActive(closed);rightGate.SetActive(closed);}
        private Vector2 SweepHitCenter(float dir)=>BodyFront(dir,SweepForwardOffset,SweepHeightRatio);
        private void Update()
        {
            if(Game?.CanPlay!=true)return;
            Game.UI.BossMeter(health,24,Fighting);
            if(state==0)
            {
                if(Game.Player.transform.position.x>77&&Game.Data.rescues.Contains("MARA"))
                {state=1;until=Time.time+1.4f;Gates(true);actor.Play("Telegraph",true);}
                return;
            }
            if(state==8)return;
            if(state==7){TryReward();return;}
            if(state==6)
            {
                if(Time.time>=until){state=7;TryReward();}
                return;
            }
            if(state==1){if(Time.time>=until)Approach();return;}
            if(Fighting&&state>=2&&health>0)TryContactDamage(Game.Player);
            var player=Game.Player.transform.position;
            if(state==2)
            {
                facing=player.x<BodyCenter.x?-1:1;actor.Face(facing);
                if(Mathf.Abs(player.x-BodyCenter.x)>2.8f&&Time.time<until)
                {var p=transform.position;p.x=Mathf.Clamp(p.x+facing*2.8f*Time.deltaTime,78,93);transform.position=p;actor.Play("Run");}
                else Windup();
            }
            else if(state==3)
            {
                if(Time.time>=until)
                {state=4;started=Time.time;until=Time.time+(pattern==0?.22f:pattern==1?.65f:.5f);actor.Play("Attack",true);}
            }
            else if(state==4)
            {
                float dir=SpriteFacing(facing);
                if(pattern==1)
                {
                    float t=Mathf.Clamp01((Time.time-started)/.65f);transform.position=Vector3.Lerp(origin,landing,t)+Vector3.up*(4*t*(1-t)*3.3f);
                }
                else if(pattern==2)
                {var p=transform.position;p.x=Mathf.Clamp(p.x+dir*15*Time.deltaTime,78,93);transform.position=p;}
                bool contact=pattern==0?OverlapsPlayerBox(Game.Player,SweepHitCenter(dir),new Vector2(SweepHitWidth,Mathf.Max(SweepHitMinHeight,BodySize.y))):
                    pattern==1?Time.time>=until&&OverlapsPlayerCircle(Game.Player,new Vector2(landing.x,BodyCenter.y),HeavyLandingRadius):
                    OverlapsPlayerBody(Game.Player,ImpulsePadX,ImpulsePadY);
                if(contact)Game.Player.DamageQuarters(BodyCenter,pattern==1?HeavyDamageQuarters:StandardDamageQuarters);
                if(Time.time>=until)
                {
                    if(pattern==1){transform.position=landing;PlasmaEffects.Burst(landing,new Color(1,.67f,.25f),2);}
                    state=5;until=Time.time+(pattern==1?1.4f:pattern==2?1.2f:1f);warning.Hide();actor.Play("Recovery",true);
                }
            }
            else if(state==5&&Time.time>=until)Approach();
        }
        private void Approach(){state=2;until=Time.time+1.1f;}
        private void Windup()
        {
            state=3;pattern=cycle++%(health<=12?3:2);origin=transform.position;
            facing=Game.Player.transform.position.x<BodyCenter.x?-1:1;actor.Face(facing);BodyFit?.SyncNow();actor.Play("Telegraph",true);
            float dir=SpriteFacing(facing);
            until=Time.time+(pattern==0?.7f:pattern==1?.9f:.85f);
            landing=new Vector3(Mathf.Clamp(Game.Player.transform.position.x,78,93),0,0);
            if(pattern==0)warning.Show(SweepHitCenter(dir),SweepHitWidth,SweepTelegraphHeight);
            else if(pattern==1)warning.Show((Vector2)landing+Vector2.up*HeavyTelegraphFloorLift,HeavyTelegraphWidth,HeavyTelegraphHeight);
            else warning.Show(BodyFront(dir,ImpulseTelegraphOffset,SweepHeightRatio),ImpulseTelegraphWidth,ImpulseTelegraphHeight);
        }
        protected override void Hit(Vector2 originPoint)
        {
            if(Game?.CanPlay!=true||state<2||state>5||health<=0)return;
            health--;
            GameFeel.Flash(Renderers,HitFlashDuration);
            Vector2 hitCenter=BodyCenter;
            PlasmaEffects.Burst(hitCenter,new Color(.35f,1,1),HitBurstRadius);
            if(health==0)
            {
                state=6;until=Time.time+1.1f;warning.Hide();actor.Defeat();
                transform.position=new Vector3(transform.position.x,0,0);GetComponent<Collider2D>().enabled=false;
                Game.UI.BossMeter(0,24,false);
                PlasmaEffects.Burst(hitCenter,new Color(.35f,1,1),DeathBurstRadius);
                GameFeel.Shake(DeathShakeAmplitude,DeathShakeDuration);
            }
        }
        private void TryReward()
        {
            if(!Game.Transaction(d=>
            {
                if(!d.Grant(CampaignReward.Dash))return false;
                if(!d.defeated.Contains("RASTREADOR"))d.defeated.Add("RASTREADOR");
                d.x=96;d.y=.08f;d.z=0;d.hasPosition=true;return true;
            },"Impulsor recuperado · dash"))return;
            state=8;Gates(false);SierraLevel.Current.ShowDashReward(transform.position+Vector3.up);
            Game.UI.BossMeter(0,24,false);actor.transform.localRotation=Quaternion.Euler(0,0,25);
            EnemyLoot.DropBoss(BodyCenter,"RASTREADOR");
        }
    }
}
