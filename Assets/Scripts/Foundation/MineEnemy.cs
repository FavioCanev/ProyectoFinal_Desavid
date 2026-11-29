using UnityEngine;
namespace JuanCapi
{
    public sealed class MineEnemy:SierraDamageTarget
    {
        private const float KnockbackDistance=0.45f; // Distancia de retroceso horizontal al ser impactado para simular empuje como en Hollow Knight
        private const float HitBurstRadius=0.5f; // Radio del pulso de chispas al recibir un golpe
        private const float DeathBurstRadius=1.3f; // Radio mayor del estallido al ser destruido para mayor impacto visual
        private const float TelegraphOriginPad=0.1f; // Separación desde el contorno visible para iniciar la flecha de aviso
        private const float DroneTelegraphLength=2f; // Largo de la flecha de aviso del picado del dron
        private const float ChargerTelegraphLength=6f; // Largo de la flecha de aviso del guardia embestidor
        private const float GuardTelegraphLength=3.5f; // Largo de la flecha de aviso del tajo frontal del guardia
        private const float BodyAttackPad=0.12f; // Margen extra sobre el collider ajustado en picado de dron o embestida
        private const float GuardMeleeOffset=0.9f; // Adelanto desde el borde frontal del cuerpo visible para el tajo del guardia
        private const float GuardMeleeWidth=2.1f; // Ancho de la hitbox del tajo frontal del guardia
        private const float GuardMeleeMinHeight=1.35f; // Altura mínima de la hitbox del tajo frontal del guardia
        private const float ShieldBlockBurstRadius=0.3f; // Radio de chispas al bloquear un golpe por el frente del guardia
        private const int DroneAttackDamageQuarters=2; // Daño de medio corazón (2 cuartos) en picado del dron
        private const int GuardAttackDamageQuarters=4; // Daño de 1 corazón completo (4 cuartos) en ataques del guardia minero
        public bool drone,summoned;public AnimatedActor actor;public int health=9;
        [Tooltip("Variante: en vez del golpe corto, embiste a lo largo de su zona de patrulla.")]
        public bool charger;
        // Vida real: las escenas guardan 9 y 3 del diseño anterior (eran "esponjas de daño").
        private const int GuardHealth=4,DroneHealth=2;
        public bool Dead=>health<=0;public string StateName=>new[]{"Patrol","Telegraph","Attack","Recovery"}[state];
        public float TimeToStrike=>state==1?Mathf.Max(0,until-Time.time):-1;
        private int state;private float until,started,facing=1;private bool hit;private Vector3 home,origin,target;private AttackTelegraph warning;private string lootId;
        private GameRuntime Game=>GameRuntime.Instance;
        private void Start(){lootId=EnemyLoot.ResolveId(gameObject,null);home=transform.position;warning=AttackTelegraph.Create(transform);if(!summoned)health=Mathf.Min(health,drone?DroneHealth:GuardHealth);EnsureBodyFit(actor!=null?actor.sprite:null,!drone);}
        private void Update()
        {
            if(Dead||Game?.CanPlay!=true)return;
            if(Game.Data.completed){Retire();return;}
            TryContactDamage(Game.Player);
            Vector2 bodyCenter=BodyCenter;var p=Game.Player.Center;var delta=p-bodyCenter;
            if(state==0)
            {
                actor.Play("Idle");facing=delta.x<0?-1:1;actor.Face(facing);
                if(delta.magnitude>10||Camera.main==null||Mathf.Abs(bodyCenter.x-Camera.main.transform.position.x)>Camera.main.orthographicSize*Camera.main.aspect)return;
                if(!drone&&Mathf.Abs(delta.x)>3)
                {var pos=transform.position;pos.x=Mathf.Clamp(pos.x+facing*2*Time.deltaTime,home.x-3,home.x+3);transform.position=pos;actor.Play("Run");return;}
                state=1;until=Time.time+(drone?.5f:.6f);actor.Face(facing);actor.Play("Telegraph",true);origin=transform.position;
                target=new Vector3(Mathf.Clamp(p.x,home.x-3,home.x+3),home.y-(drone?2:0));
            }
            else if(state==1)
            {
                float dir=SpriteFacing(facing);
                Vector2 diveDir=(Vector2)(target-origin);
                warning.Arrow(drone?BodyEdge(diveDir,TelegraphOriginPad):BodyFront(dir,TelegraphOriginPad,BodyHalfRatio),drone?diveDir:Vector2.right*dir,drone?DroneTelegraphLength:charger?ChargerTelegraphLength:GuardTelegraphLength);
                if(Time.time>=until){state=2;started=Time.time;until=Time.time+(drone?.65f:charger?.55f:.3f);hit=false;warning.Hide();actor.Play("Attack",true);}
            }
            else if(state==2)
            {
                if(drone)transform.position=Vector3.Lerp(origin,target,Mathf.Clamp01((Time.time-started)/.55f));
                float dir=SpriteFacing(facing);
                if(charger){var pos=transform.position;pos.x=Mathf.Clamp(pos.x+dir*11*Time.deltaTime,home.x-5,home.x+5);transform.position=pos;}
                bool contact=drone||charger?OverlapsPlayerBody(Game.Player,BodyAttackPad,BodyAttackPad):OverlapsPlayerBox(Game.Player,BodyFront(dir,GuardMeleeOffset,BodyHalfRatio),new Vector2(GuardMeleeWidth,Mathf.Max(GuardMeleeMinHeight,BodySize.y)));
                if(!hit&&contact){hit=true;Game.Player.DamageQuarters(BodyCenter,drone?DroneAttackDamageQuarters:GuardAttackDamageQuarters,true);}
                if(Time.time>=until){state=3;until=Time.time+.8f;actor.Play("Idle");}
            }
            else
            {if(drone)transform.position=Vector3.MoveTowards(transform.position,home,2*Time.deltaTime);if(Time.time>=until)state=0;}
        }
        protected override void Hit(Vector2 origin){Damage(origin,1);}
        public override void PlasmaHit(Vector2 origin,int amount){Damage(origin,amount);}
        private void Damage(Vector2 source,int amount)
        {
            if(Dead||Game?.CanPlay!=true)return;
            Vector2 hitCenter=BodyCenter;float dir=SpriteFacing(facing);
            if(!drone&&state!=3&&Mathf.Sign(source.x-hitCenter.x)==dir){PlasmaEffects.Burst(BodyFront(dir,0f,BodyHalfRatio),Color.yellow,ShieldBlockBurstRadius);return;}
            health=Mathf.Max(0,health-amount);
            GameFeel.Flash(Renderers,HitFlashDuration);
            float knockDir=Mathf.Sign(hitCenter.x-source.x);if(knockDir==0)knockDir=-dir;
            var pos=transform.position;pos.x=Mathf.Clamp(pos.x+knockDir*KnockbackDistance,home.x-(charger?5:3),home.x+(charger?5:3));
            if(!drone)pos.y=home.y;
            transform.position=pos;
            PlasmaEffects.Burst(hitCenter,Color.cyan,HitBurstRadius);
            if(Dead)
            {
                Retire();
                PlasmaEffects.Burst(hitCenter,Color.cyan,DeathBurstRadius);
                GameFeel.Shake(DeathShakeAmplitude,DeathShakeDuration);
                if(!summoned)EnemyLoot.DropNormal(hitCenter,lootId);
            }
        }
        public void Retire(){health=0;if(warning!=null)warning.Hide();DisableCombatColliders();actor.Defeat();enabled=false;}
    }
}
