using UnityEngine;

namespace JuanCapi
{
    [DefaultExecutionOrder(50)]
    public sealed class PlayerArtDriver : MonoBehaviour
    {
        private const float InvulnBlinkSpeed = 28f; // Frecuencia del parpadeo de invulnerabilidad estilo Hollow Knight
        private const float InvulnMinAlpha = 0.35f; // Transparencia mínima en el parpadeo para indicar i-frames claramente
        private const float InvulnMaxAlpha = 1f; // Opacidad máxima durante el parpadeo
        private const float InvulnReducedAlpha = 0.72f; // Transparencia constante si están activos Destellos reducidos
        private const float FocusGlowSpeed = 12f; // Pulso suave del sprite mientras se concentra energía para curar
        private const float FocusTintBlend = 0.35f; // Intensidad del tinte luminoso durante la concentración
        private static readonly Color InvulnTint = new Color(1f, 0.88f, 0.8f, 1f); // Tinte cálido leve durante los i-frames
        private static readonly Color FocusTint = new Color(0.82f, 0.98f, 1f, 1f); // Brillo blanco-celeste durante la concentración

        public AnimatedActor actor;
        public SpriteRenderer BodySprite => actor != null ? actor.sprite : null;
        private PlayerController player;
        private string previous;
        private int lastAttackSequence;
        private SpriteRenderer gun;
        private Transform shoulder;
        private float lastDoubleJump = -1f;
        private Vector3 baseActorScale = Vector3.one;
        public string DirectedState {get;set;}

        public Vector2 AimDirection { get; private set; } = Vector2.right;
        public Vector3 Muzzle => shoulder!=null?shoulder.TransformPoint(new Vector3(.72f,0,0)):transform.position;
        public Vector3 Shoulder => shoulder!=null?shoulder.position:transform.position+Vector3.up*.78f;
        private void Awake(){player=GetComponent<PlayerController>();}
        public void Install(CampaignArt art)
        {
            if(GetComponent<PlayerEmotes>()==null)gameObject.AddComponent<PlayerEmotes>();
            if(actor!=null)
            {
                shoulder=actor.transform.Find("Hombro · apuntado libre");
                gun=shoulder!=null?shoulder.GetComponentInChildren<SpriteRenderer>(true):null;
                if(player==null)player=GetComponent<PlayerController>();
                actor.animator.runtimeAnimatorController=player!=null&&player.aquatic?art.playerWater:art.playerLand;
                return;
            }
            foreach(var r in GetComponentsInChildren<SpriteRenderer>())r.enabled=false;
            var old=GetComponent<Animator>();if(old!=null)old.enabled=false;
            if(player==null)player=GetComponent<PlayerController>();
            actor=AnimatedActor.Create("Arte de Juan",transform,player!=null&&player.aquatic?art.playerWater:art.playerLand,art.playerPortrait,1.35f);
            baseActorScale=actor.transform.localScale;
            actor.transform.localPosition=new Vector3(0,1.25f,0);
            shoulder=new GameObject("Hombro · apuntado libre").transform;shoulder.SetParent(actor.transform,false);
            shoulder.localPosition=new Vector3(.16f,.03f,0);
            gun=new GameObject("Disparador y brazos").AddComponent<SpriteRenderer>();gun.transform.SetParent(shoulder,false);
            gun.sprite=art.Icon("gun");gun.sortingOrder=23;
            if(gun.sprite!=null)
            {
                float scale=.95f/gun.sprite.bounds.size.x;gun.transform.localScale=Vector3.one*scale;
                gun.transform.localPosition=new Vector3(.36f,-.04f,0);
            }
            gun.gameObject.SetActive(false);
        }
        private void LateUpdate()
        {
            if(actor==null||player==null)return;
            var game=GameRuntime.Instance;var data=game?.Data;
            var emotes=GetComponent<PlayerEmotes>();
            string state=DirectedState??(emotes!=null&&emotes.Active?emotes.State:player.VisualState);
            if(player.DoubleJumpTime>lastDoubleJump)
            {
                lastDoubleJump=player.DoubleJumpTime;
                actor.Play("Jump",true);
            }
            else
            {
                bool restartMelee = state == "Melee" && (previous != "Melee" || player.AttackSequence != lastAttackSequence);
                if (state == "Melee") lastAttackSequence = player.AttackSequence;
                actor.Play(state, restartMelee);
            }
            // La animación del ataque dura exactamente lo mismo que el ataque (acelerada por Filo veloz y escalada por Hoja larga).
            if(state=="Melee"&&actor.animator!=null)
            {
                var clip=actor.animator.GetCurrentAnimatorClipInfo(0);
                float length=clip.Length>0?clip[0].clip.length:0;
                actor.animator.speed=length>0?length/player.CurrentAttackDuration:player.SwordSpeedMultiplier;
            }
            else if(actor.animator!=null)
            {
                actor.animator.speed=1;
                actor.transform.localScale=baseActorScale;
            }
            actor.groundFeet=!player.aquatic;actor.groundOffset=-actor.transform.localPosition.y/actor.transform.localScale.y;
            bool armed=DirectedState==null&&data!=null&&data.gun&&data.equippedWeapon=="gun"&&!player.isDead&&emotes?.Active!=true;
            gun.gameObject.SetActive(armed);
            if(armed&&CampaignArt.Current.aimBodies!=null&&CampaignArt.Current.aimBodies.Length>=4)
            {
                int pose=player.aquatic?4+(state=="Idle"||state=="Reload"?0:1+Mathf.FloorToInt(Time.time*7)%3):!player.EnSuelo?3:state=="Run"?1+Mathf.FloorToInt(Time.time*8)%2:0;
                actor.sprite.sprite=CampaignArt.Current.aimBodies[pose];
            }
            if(armed&&Camera.main!=null)
            {
                AimAt(GameInput.PointerWorld(shoulder.position));
            }
            if(state!=previous)
            {
                if(state=="Dash")PlasmaEffects.Burst(transform.position,new Color(.4f,1,1),.45f);
                if(state=="Hurt")PlasmaEffects.Burst(actor.sprite.bounds.center,new Color(1,.65f,.32f),.7f);
                if(state=="Land")PlasmaEffects.Burst(transform.position,new Color(.84f,.74f,.5f,.5f),.45f);
                previous=state;
            }

            bool reduced = game != null && game.Settings.reducedFlashes;
            if (player.IsInvulnerable)
            {
                float alpha = reduced ? InvulnReducedAlpha : Mathf.Lerp(InvulnMinAlpha, InvulnMaxAlpha, 0.5f + 0.5f * Mathf.Sin(Time.time * InvulnBlinkSpeed));
                actor.sprite.color = new Color(InvulnTint.r, InvulnTint.g, InvulnTint.b, alpha);
            }
            else if (player.IsFocusing)
            {
                float glow = reduced ? FocusTintBlend : FocusTintBlend * (0.6f + 0.4f * Mathf.Sin(Time.time * FocusGlowSpeed));
                actor.sprite.color = Color.Lerp(Color.white, FocusTint, glow);
            }
            else actor.sprite.color = Color.white;
        }
        public void AimAt(Vector3 worldPoint)
        {
            if(float.IsNaN(worldPoint.x)||float.IsNaN(worldPoint.y)||float.IsInfinity(worldPoint.x)||float.IsInfinity(worldPoint.y))return;
            if(shoulder==null)return;
            Vector3 world=worldPoint-shoulder.position;if(world.sqrMagnitude<.0001f)return;
            AimDirection=((Vector2)world).normalized;
            // Convert through mirrored parent, keeping muzzle direction correct on both sides.
            Vector3 local=shoulder.parent.InverseTransformVector(world);
            shoulder.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(local.y,local.x)*Mathf.Rad2Deg);
            gun.flipY=local.x<0;
        }
    }
}
