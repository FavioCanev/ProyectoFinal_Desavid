using UnityEngine;

namespace JuanCapi
{
    public abstract class SierraDamageTarget:MonoBehaviour
    {
        protected const int ContactDamageQuarters=4; // Daño de 1 corazón completo (4 cuartos) por contacto directo estilo Hollow Knight
        protected const float HitFlashDuration=0.08f; // Duración del destello blanco al recibir impacto (~0.08 s) estilo Hollow Knight
        protected const float DeathShakeAmplitude=0.12f; // Amplitud del temblor de cámara al morir el enemigo según especificación (0.12)
        protected const float DeathShakeDuration=0.12f; // Duración del temblor de cámara al morir según especificación (0.12 s)
        protected const float BodyHalfRatio=0.5f; // Proporción media (50 %) para centrar orígenes de ataque y efectos sobre el cuerpo visible
        private const float DirectionEpsilonSq=0.0001f; // Umbral cuadrático mínimo para normalizar direcciones de ataque sin división por cero
        private const string HurtboxChildName="Hurtbox"; // Nombre del objeto hijo trigger que sigue el contorno del sprite animado sin alterar la física
        private int lastSwing=-1;
        private Collider2D cachedBodyCollider;
        private Collider2D cachedHurtboxCollider;
        private SpriteRenderer[] cachedRenderers;
        private SpriteColliderFit cachedBodyFit;
        protected Collider2D BodyCollider=>cachedBodyCollider!=null?cachedBodyCollider:(cachedBodyCollider=GetComponent<Collider2D>());
        protected Collider2D HurtboxCollider=>cachedHurtboxCollider;
        protected SpriteRenderer[] Renderers=>cachedRenderers!=null?cachedRenderers:(cachedRenderers=GetComponentsInChildren<SpriteRenderer>());
        protected SpriteColliderFit BodyFit=>cachedBodyFit!=null?cachedBodyFit:(cachedBodyFit=GetComponent<SpriteColliderFit>());
        protected Bounds BodyBounds=>BodyFit!=null&&BodyFit.HasValidFit?BodyFit.WorldBounds:(BodyCollider!=null&&BodyCollider.enabled?BodyCollider.bounds:new Bounds(transform.position,Vector3.zero));
        protected Bounds StableBodyBounds=>BodyFit!=null&&BodyFit.HasStableBodyFit?BodyFit.StableWorldBounds:(BodyCollider!=null&&BodyCollider.enabled?BodyCollider.bounds:new Bounds(transform.position,Vector3.zero));
        protected Vector2 BodyCenter=>BodyBounds.center;
        protected Vector2 BodySize=>BodyBounds.size;
        protected SpriteColliderFit EnsureBodyFit(SpriteRenderer targetRenderer,bool anchorFeet=true)
        {
            var fit=GetComponent<SpriteColliderFit>();
            if(fit==null)fit=gameObject.AddComponent<SpriteColliderFit>();
            var hurtbox=EnsureHurtboxTrigger();
            fit.Configure(targetRenderer,BodyCollider,anchorFeet,SpriteColliderFit.DefaultWidthScale,SpriteColliderFit.DefaultHeightScale,hurtbox);
            cachedBodyFit=fit;return fit;
        }
        private Collider2D EnsureHurtboxTrigger()
        {
            if(cachedHurtboxCollider!=null)return cachedHurtboxCollider;
            Transform existing=transform.Find(HurtboxChildName);
            GameObject go=existing!=null?existing.gameObject:new GameObject(HurtboxChildName);
            if(existing==null){go.transform.SetParent(transform,false);go.layer=gameObject.layer;}
            var box=go.GetComponent<BoxCollider2D>();
            if(box==null)box=go.AddComponent<BoxCollider2D>();
            box.isTrigger=true;
            cachedHurtboxCollider=box;
            return box;
        }
        protected void DisableCombatColliders()
        {
            if(BodyCollider!=null)BodyCollider.enabled=false;
            if(cachedHurtboxCollider!=null)cachedHurtboxCollider.enabled=false;
            if(BodyFit!=null)BodyFit.enabled=false;
        }
        protected float SpriteFacing(float fallback=1f)
        {
            var sr=BodyFit!=null?BodyFit.Target:null;
            if(sr!=null)return sr.flipX?-1f:1f;
            return fallback<0f?-1f:1f;
        }
        protected Vector2 BodyPoint(float normalizedX,float normalizedY)
        {Bounds b=BodyBounds;return new Vector2(Mathf.Lerp(b.min.x,b.max.x,normalizedX),Mathf.Lerp(b.min.y,b.max.y,normalizedY));}
        protected Vector2 BodyFront(float dir,float extraForward=0f,float normalizedY=BodyHalfRatio)
        {Bounds b=BodyBounds;float s=dir<0f?-1f:1f;return new Vector2(b.center.x+s*(b.extents.x+extraForward),Mathf.Lerp(b.min.y,b.max.y,normalizedY));}
        protected Vector2 BodyEdge(Vector2 dir,float extraPad=0f)
        {
            Bounds b=BodyBounds;if(dir.sqrMagnitude<=DirectionEpsilonSq)return b.center;
            Vector2 n=dir.normalized;float reach=Mathf.Sqrt(n.x*n.x*b.extents.x*b.extents.x+n.y*n.y*b.extents.y*b.extents.y);
            return (Vector2)b.center+n*(reach+extraPad);
        }
        protected static bool TryGetPlayerBounds(PlayerController player,out Bounds bounds)
        {
            if(player==null){bounds=default;return false;}
            var pCol=player.GetComponent<Collider2D>();
            if(pCol!=null&&pCol.enabled&&pCol.bounds.size.sqrMagnitude>0f){bounds=pCol.bounds;return true;}
            bounds=new Bounds(player.Center,Vector3.zero);return true;
        }
        protected static bool Overlaps2D(Bounds a,Bounds b)=>a.min.x<=b.max.x&&a.max.x>=b.min.x&&a.min.y<=b.max.y&&a.max.y>=b.min.y;
        protected bool OverlapsPlayerBody(PlayerController player,float padX=0f,float padY=0f)
        {
            bool active=(cachedHurtboxCollider!=null&&cachedHurtboxCollider.enabled)||(BodyCollider!=null&&BodyCollider.enabled);
            if(player==null||!active||!TryGetPlayerBounds(player,out Bounds pb))return false;
            Bounds b=BodyBounds;b.extents+=new Vector3(padX,padY,0f);return Overlaps2D(b,pb);
        }
        protected bool OverlapsPlayerBox(PlayerController player,Vector2 center,Vector2 size)
        {
            if(!TryGetPlayerBounds(player,out Bounds pb))return false;
            return Overlaps2D(new Bounds(center,new Vector3(size.x,size.y,0f)),pb);
        }
        protected bool OverlapsPlayerCircle(PlayerController player,Vector2 center,float radius)
        {
            if(!TryGetPlayerBounds(player,out Bounds pb))return false;
            Vector2 closest=new Vector2(Mathf.Clamp(center.x,pb.min.x,pb.max.x),Mathf.Clamp(center.y,pb.min.y,pb.max.y));
            return (center-closest).sqrMagnitude<=radius*radius;
        }
        public void SwordHit(int sequence,Vector2 origin)
        {if(lastSwing==sequence)return;lastSwing=sequence;Hit(origin);CampaignAudio.Play("impact");}
        protected abstract void Hit(Vector2 origin);
        public virtual void PlasmaHit(Vector2 origin,int damage){Hit(origin);}
        protected void TryContactDamage(PlayerController player)
        {if(OverlapsPlayerBody(player))player.DamageQuarters(BodyCenter,ContactDamageQuarters);}
    }
}
