using UnityEngine;
namespace JuanCapi
{
    public sealed class SwampEnemy:SierraDamageTarget
    {
        private const float KnockbackDistance=0.45f; // Distancia de retroceso horizontal al recibir daño para retroceder ante el impacto como en Hollow Knight
        private const float KnockbackCheckRadius=0.4f; // Radio de verificación de colisión contra paredes (capa 3) para evitar atravesar muros al retroceder
        private const float HitBurstRadius=0.6f; // Radio de chispas de plasma estándar al recibir daño
        private const float DeathBurstRadius=1.3f; // Radio del estallido aumentado al ser destruido como en Hollow Knight
        private const float TelegraphOriginPad=0.1f; // Separación desde el contorno visible para iniciar la flecha de aviso
        private const float ChargerTelegraphLength=4f; // Largo de la flecha de aviso en embestida de la anguila
        private const float ShotTelegraphLength=3f; // Largo de la flecha de aviso antes de disparar proyectil
        private const float ProjectileSpawnPad=0.25f; // Separación desde el contorno visible para lanzar proyectiles sin rozar al emisor
        private const float ChargeHitPad=0.14f; // Margen extra sobre el collider ajustado durante la embestida
        private const float MinWallCastRadius=0.35f; // Radio mínimo de detección de muros al embestir
        private const int AttackDamageQuarters=2; // Daño de medio corazón (2 cuartos) en ataques de enemigos del pantano
        public bool aquatic,charger;
        [Tooltip("Variante: dispara una ráfaga de 3 proyectiles en abanico.")]
        public bool burst;
        public AnimatedActor actor;
        public int health=3;
        public bool Dead=>health<=0;
        private int state;
        private float until,stunned;
        private Vector2 direction,home;
        private bool hit;
        private AttackTelegraph warning;
        private string lootId;
        private void Start(){lootId=EnemyLoot.ResolveId(gameObject,null);home=transform.position;warning=AttackTelegraph.Create(transform);EnsureBodyFit(actor!=null?actor.sprite:null,!aquatic);}
        private void Update()
        {
            var game=GameRuntime.Instance;if(Dead||game?.CanPlay!=true)return;
            TryContactDamage(game.Player);
            Vector2 bodyCenter=BodyCenter,delta=game.Player.Center-bodyCenter;
            if(Time.time<stunned){actor.Play("Hurt");return;}
            if(state==0)
            {
                actor.Play("Idle");actor.Face(delta.x);
                if(delta.magnitude<10&&!Physics2D.Linecast(bodyCenter,game.Player.Center,1<<3))
                {state=1;until=Time.time+.55f;direction=delta.normalized;actor.Face(direction.x);actor.Play("Telegraph",true);}
            }
            else if(state==1)
            {
                actor.Face(direction.x);
                warning.Arrow(BodyEdge(direction,TelegraphOriginPad),direction,charger?ChargerTelegraphLength:ShotTelegraphLength);
                if(Time.time>=until)
                {
                    state=2;until=Time.time+(charger?.65f:.2f);hit=false;actor.Play("Attack",true);warning.Hide();
                    if(!charger)for(int i=burst?-1:0;i<=(burst?1:0);i++){Vector2 d=Quaternion.Euler(0,0,i*14)*direction;CampaignProjectile.Launch(BodyEdge(d,ProjectileSpawnPad),d*(aquatic?6:8),true,false,false,gameObject,AttackDamageQuarters);}
                }
            }
            else if(state==2)
            {
                if(charger)
                {
                    Vector2 movement=direction*8.5f*Time.deltaTime;
                    float wallRadius=Mathf.Max(MinWallCastRadius,Mathf.Min(StableBodyBounds.extents.x,StableBodyBounds.extents.y));
                    var wall=Physics2D.CircleCast(bodyCenter,wallRadius,direction,movement.magnitude,1<<3);
                    if(!wall)transform.position+=(Vector3)movement;
                    if(!hit&&OverlapsPlayerBody(game.Player,ChargeHitPad,ChargeHitPad)){hit=true;game.Player.DamageQuarters(BodyCenter,AttackDamageQuarters,true);}
                    if(wall)until=Time.time;
                }
                if(Time.time>=until){state=3;until=Time.time+.85f;actor.Play("Idle");}
            }
            else if(Time.time>=until){state=0;if(charger)transform.position=Vector2.MoveTowards(transform.position,home,.15f);}
        }
        protected override void Hit(Vector2 origin){if(!aquatic)Damage(origin,1);}
        public override void PlasmaHit(Vector2 origin,int amount){Damage(origin,amount);}
        private void Damage(Vector2 origin,int amount)
        {
            if(Dead||GameRuntime.Instance?.CanPlay!=true)return;health-=amount;stunned=Time.time+.25f;state=0;warning.Hide();
            GameFeel.Flash(Renderers,HitFlashDuration);
            Vector2 hitCenter=BodyCenter;
            float knockDir=Mathf.Sign(hitCenter.x-origin.x);if(knockDir==0)knockDir=hitCenter.x>=home.x?1:-1;
            Vector2 targetPos=new Vector2(transform.position.x+knockDir*KnockbackDistance,aquatic?transform.position.y:home.y);
            if(!Physics2D.CircleCast(hitCenter,KnockbackCheckRadius,Vector2.right*knockDir,KnockbackDistance,1<<3))transform.position=new Vector3(targetPos.x,targetPos.y,transform.position.z);
            PlasmaEffects.Burst(hitCenter,Color.cyan,HitBurstRadius);
            if(Dead)
            {
                DisableCombatColliders();actor.Defeat();
                PlasmaEffects.Burst(hitCenter,Color.cyan,DeathBurstRadius);
                GameFeel.Shake(DeathShakeAmplitude,DeathShakeDuration);
                EnemyLoot.DropNormal(hitCenter,lootId,aquatic);
            }
        }
    }
}
