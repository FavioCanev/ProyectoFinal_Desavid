using UnityEngine;

namespace JuanCapi
{
    public sealed class SierraEnemy:SierraDamageTarget
    {
        private const float KnockbackDistance=0.45f; // Distancia de retroceso horizontal al ser impactado para dar sensación de golpe físico como en Hollow Knight
        private const float HitBurstRadius=0.7f; // Radio del efecto de chispas de plasma al recibir un impacto estándar
        private const float DeathBurstRadius=1.4f; // Radio expandido del estallido al morir para enfatizar la derrota del enemigo
        private const float MeleeForwardOffset=0.7f; // Adelanto desde el borde frontal del cuerpo visible para centrar el zarpazo
        private const float MeleeHitWidth=1.65f; // Ancho de la hitbox del zarpazo frontal
        private const float MeleeHitMinHeight=1.2f; // Altura mínima de la hitbox del zarpazo para cubrir ataques desde tierra o vuelo
        private const float MeleeWindupDuration=0.42f; // Duración del aviso del zarpazo frontal
        private const float SpecialWindupDuration=0.5f; // Duración del aviso del salto o caída en picado
        private const float MeleeStrikeDuration=0.22f; // Duración activa del zarpazo frontal
        private const float DiveStrikeDuration=0.6f; // Duración de la caída en picado de la variante voladora
        private const float AttackRecoverDuration=0.45f; // Duración de la recuperación tras atacar
        private const float SpecialAttackPad=0.14f; // Margen extra sobre el collider ajustado durante salto o picado
        private const float DiveSpeed=11f; // Velocidad de caída en picado de la variante voladora
        private const int AttackDamageQuarters=2; // Daño de medio corazón (2 cuartos) en ataques de enemigos de la sierra
        private const int FloorLayerMask=1<<3; // Capa 3 ("floor") para detectar el suelo real bajo los pies del enemigo
        private const float InitialGroundSnapDrop=2.5f; // Distancia máxima hacia abajo al iniciar para apoyar los pies en la cornisa y no flotar
        private const float GroundProbeLift=0.35f; // Elevación pequeña sobre los pies para lanzar el raycast de suelo sin quedar dentro del piso
        private const float FloorNormalThreshold=0.5f; // Normal mínima en Y para aceptar una superficie como suelo pisable
        private const float SurfaceEpsilon=0.001f; // Margen mínimo para descartar impactos internos del raycast
        private const float LeapGravity=24f; // Gravedad aplicada al arco de salto del bandido saltador
        private const float LeapInitialVy=9f; // Velocidad vertical inicial del salto del bandido
        private const float LeapHorizontalTime=0.6f; // Tiempo base para calcular la velocidad horizontal del salto hacia el jugador
        private const float LeapMaxDuration=1.6f; // Tope de seguridad de vuelo para garantizar que el saltador siempre aterrice
        private const float GroundedFallSpeed=12f; // Velocidad de caída de respaldo si un enemigo terrestre queda sobre el suelo fuera de un salto
        public string persistentId;
        public bool flying;
        [Tooltip("Variante: salta hacia el jugador desde media distancia (con aviso).")]
        public bool leaper;
        [Tooltip("Variante voladora: cae en picado sobre el jugador (con aviso).")]
        public bool diver;
        public float left,right;
        public AnimatedActor actor;
        public int health=3;
        public bool Dead=>health<=0;
        private float homeY,phaseUntil,stunnedUntil;
        private int state;
        private float facing=1;
        private Vector2 attackOrigin,jumpVelocity;
        private int special;   // 0 zarpazo, 1 salto, 2 picado
        private bool hitThisAttack;
        private AttackPose pose;
        private string lootId;
        private void Start()
        {
            lootId=EnemyLoot.ResolveId(gameObject,persistentId);
            pose=AttackPose.Attach(gameObject,actor!=null?actor.sprite:null);
            EnsureBodyFit(actor!=null?actor.sprite:null,!flying);
            if(!flying&&TryFindGround(transform.position.x,transform.position.y,InitialGroundSnapDrop,out float groundY))
                transform.position=new Vector3(transform.position.x,groundY,transform.position.z);
            homeY=transform.position.y;
        }
        private void Update()
        {
            var game=GameRuntime.Instance;if(Dead||game?.CanPlay!=true)return;
            TryContactDamage(game.Player);
            Vector2 bodyCenter=BodyCenter,p=game.Player.Center;float dx=p.x-bodyCenter.x,dy=p.y-bodyCenter.y;
            if(Time.time<stunnedUntil)
            {
                if(!flying&&transform.position.y>homeY){var f=transform.position;f.y=Mathf.MoveTowards(f.y,homeY,GroundedFallSpeed*Time.deltaTime);transform.position=f;}
                actor.Play("Hurt");pose?.Cancel();return;
            }
            if(state==0)
            {
                if(Mathf.Abs(dx)<2.1f&&Mathf.Abs(dy)<2)
                {state=1;special=0;phaseUntil=Time.time+MeleeWindupDuration;facing=dx<0f?-1f:1f;actor.Face(facing);BodyFit?.SyncNow();attackOrigin=BodyCenter;actor.Play("Telegraph",true);pose?.Anticipate(Vector2.right*SpriteFacing(facing),MeleeWindupDuration);}
                else if((leaper||diver)&&Mathf.Abs(dx)<6.5f&&Mathf.Abs(dx)>2.6f&&Mathf.Abs(dy)<(diver?6:2.5f))
                {state=1;special=diver?2:1;phaseUntil=Time.time+SpecialWindupDuration;facing=dx<0f?-1f:1f;actor.Face(facing);BodyFit?.SyncNow();attackOrigin=BodyCenter;actor.Play("Telegraph",true);
                 jumpVelocity=diver?(p-attackOrigin).normalized*DiveSpeed:new Vector2(dx/LeapHorizontalTime,LeapInitialVy);
                 pose?.Anticipate(diver?(p-attackOrigin).normalized:new Vector2(SpriteFacing(facing),1f),SpecialWindupDuration);}
                else
                {
                    if(Mathf.Abs(dx)<7)facing=dx<0f?-1f:1f;
                    else if(transform.position.x<=left+.1f||transform.position.x>=right-.1f)facing*=-1;
                    var v=transform.position;v.x=Mathf.Clamp(v.x+facing*1.35f*Time.deltaTime,left,right);
                    float targetY=homeY+(flying?.22f*Mathf.Sin(Time.time*3):0);
                    if(!flying&&TryFindGround(v.x,v.y,InitialGroundSnapDrop,out float gY)){homeY=gY;targetY=gY;}
                    v.y=Mathf.MoveTowards(v.y,targetY,(flying?4f:GroundedFallSpeed)*Time.deltaTime);transform.position=v;   // tras un salto o picado vuelve a su altura sin teletransportarse
                    actor.Play("Run");
                }
            }
            else if(state==1)
            {
                float dir=SpriteFacing(facing);
                Vector2 meleeCenter=BodyFront(dir,MeleeForwardOffset,BodyHalfRatio);
                if(Time.time>=phaseUntil)
                {
                    float strikeDur=special==0?MeleeStrikeDuration:special==1?LeapMaxDuration:DiveStrikeDuration;
                    state=2;phaseUntil=Time.time+strikeDur;actor.Play("Attack",true);hitThisAttack=false;
                    pose?.Strike(special==2?jumpVelocity.normalized:Vector2.right*dir,strikeDur);
                    float meleeHeight=Mathf.Max(MeleeHitMinHeight,BodySize.y);
                    if(special==0&&OverlapsPlayerBox(game.Player,meleeCenter,new Vector2(MeleeHitWidth,meleeHeight)))game.Player.DamageQuarters(BodyCenter,AttackDamageQuarters);
                }
            }
            else if(special!=0&&Time.time<phaseUntil)
            {
                // Salto en arco (gravedad simple hasta aterrizar) o picado recto: daña al tocar; al terminar vuelve a su altura de patrulla.
                if(special==1)jumpVelocity.y-=LeapGravity*Time.deltaTime;
                var prev=transform.position;
                var v=prev+(Vector3)jumpVelocity*Time.deltaTime;v.x=Mathf.Clamp(v.x,left,right);
                if(special==1&&jumpVelocity.y<=0f)
                {
                    float sweep=Mathf.Max(InitialGroundSnapDrop,prev.y-v.y+GroundProbeLift);
                    float floorY=TryFindGround(v.x,prev.y,sweep,out float gY)?gY:homeY;
                    if(v.y<=floorY){v.y=floorY;homeY=floorY;jumpVelocity=Vector2.zero;phaseUntil=Time.time;}
                }
                transform.position=v;
                if(!hitThisAttack&&OverlapsPlayerBody(game.Player,SpecialAttackPad,SpecialAttackPad)){hitThisAttack=true;game.Player.DamageQuarters(BodyCenter,AttackDamageQuarters);}
            }
            else if(Time.time>=phaseUntil)
            {
                if(special==1&&!flying){var v=transform.position;v.y=homeY;transform.position=v;jumpVelocity=Vector2.zero;}
                pose?.Recover(AttackRecoverDuration);state=0;special=0;stunnedUntil=Time.time+AttackRecoverDuration;
            }
            actor.Face(facing);
        }
        private static bool TryFindGround(float x,float footY,float maxDrop,out float groundY)
        {
            groundY=footY;bool found=false;float best=float.NegativeInfinity;
            foreach(var h in Physics2D.RaycastAll(new Vector2(x,footY+GroundProbeLift),Vector2.down,GroundProbeLift+maxDrop,FloorLayerMask))
            {
                if(h.collider==null||h.collider.isTrigger||h.distance<=SurfaceEpsilon||h.normal.y<FloorNormalThreshold)continue;
                if(h.point.y>best){best=h.point.y;found=true;}
            }
            if(found)groundY=best;
            return found;
        }
        protected override void Hit(Vector2 origin)
        {
            if(Dead||GameRuntime.Instance?.CanPlay!=true)return;
            health--;stunnedUntil=Time.time+.3f;state=0;pose?.Cancel();
            GameFeel.Flash(Renderers,HitFlashDuration);
            Vector2 hitCenter=BodyCenter;
            float knockDir=Mathf.Sign(hitCenter.x-origin.x);if(knockDir==0)knockDir=-SpriteFacing(facing);
            var pos=transform.position;pos.x=Mathf.Clamp(pos.x+knockDir*KnockbackDistance,left,right);
            if(!flying)pos.y=homeY;
            transform.position=pos;
            PlasmaEffects.Burst(hitCenter,new Color(1,.68f,.3f),HitBurstRadius);
            if(Dead)
            {
                actor.Defeat();DisableCombatColliders();
                PlasmaEffects.Burst(hitCenter,new Color(1,.68f,.3f),DeathBurstRadius);
                GameFeel.Shake(DeathShakeAmplitude,DeathShakeDuration);
                if(persistentId=="MARA_GUARD")SierraLevel.Current.GuardDefeated=true;
                EnemyLoot.DropNormal(hitCenter,lootId);
            }
        }
    }
}
