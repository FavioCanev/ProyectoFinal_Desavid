using UnityEngine;
namespace JuanCapi
{
    public sealed class DirectorDebrisShadow:MonoBehaviour
    {
        private const int ShadowSegments=20; // Segmentos del óvalo de sombra en el suelo para una silueta limpia
        private const float ShadowRadiusX=0.72f; // Semieje horizontal de la sombra de aviso en el suelo
        private const float ShadowRadiusY=0.16f; // Semieje vertical de la sombra de aviso para perspectiva 2D
        private const float ShadowLineWidth=0.1f; // Grosor del trazo de la sombra de aviso
        private const int ShadowSortingOrder=26; // Orden de dibujado sobre el suelo y debajo del personaje
        private const float ShadowGroundPadY=0.06f; // Elevación mínima sobre el suelo para evitar solapamiento
        private const float MinPulseScale=0.45f; // Escala inicial de la sombra al aparecer el aviso
        private const float MaxPulseScale=1.12f; // Escala máxima justo antes de caer el escombro
        private const float SpawnHeight=8.2f; // Altura sobre el suelo desde la que cae el escombro
        private const float InitialFallSpeed=3.4f; // Velocidad vertical inicial del escombro al desprenderse
        private const float BurstRadius=0.35f; // Radio del destello al liberarse el escombro
        private static Material shadowMaterial;
        private LineRenderer ring;
        private float started,delay,groundY;
        private int damage;
        private GameObject owner;
        public static DirectorDebrisShadow Spawn(float x,float groundY,float delay,GameObject owner,int damage)
        {
            var go=new GameObject("Sombra de escombro");go.transform.position=new Vector3(x,groundY+ShadowGroundPadY,0f);
            var s=go.AddComponent<DirectorDebrisShadow>();s.started=Time.time;s.delay=delay;s.groundY=groundY;s.owner=owner;s.damage=damage;
            if(shadowMaterial==null)shadowMaterial=new Material(Shader.Find("Sprites/Default"));
            s.ring=go.AddComponent<LineRenderer>();s.ring.sharedMaterial=shadowMaterial;s.ring.useWorldSpace=false;s.ring.loop=true;
            s.ring.positionCount=ShadowSegments;s.ring.startWidth=s.ring.endWidth=ShadowLineWidth;s.ring.sortingOrder=ShadowSortingOrder;
            for(int i=0;i<ShadowSegments;i++){float a=i*Mathf.PI*2f/ShadowSegments;s.ring.SetPosition(i,new Vector3(Mathf.Cos(a)*ShadowRadiusX,Mathf.Sin(a)*ShadowRadiusY,0f));}
            return s;
        }
        private void Update()
        {
            if(GameRuntime.Instance?.CanPlay!=true)return;
            float t=Mathf.Clamp01((Time.time-started)/Mathf.Max(0.05f,delay));
            float scale=Mathf.Lerp(MinPulseScale,MaxPulseScale,t);transform.localScale=new Vector3(scale,scale,1f);
            Color c=Color.Lerp(new Color(1f,0.65f,0.2f,0.45f),new Color(1f,0.28f,0.12f,0.92f),t);
            ring.startColor=ring.endColor=c;
            if(Time.time>=started+delay)
            {
                Vector2 origin=new Vector2(transform.position.x,groundY+SpawnHeight);
                CampaignProjectile.Launch(origin,Vector2.down*InitialFallSpeed,true,false,true,owner,damage);
                PlasmaEffects.Burst(transform.position,new Color(1f,0.55f,0.2f),BurstRadius);
                Destroy(gameObject);
            }
        }
        public static void ClearAll()
        {foreach(var s in FindObjectsByType<DirectorDebrisShadow>(FindObjectsSortMode.None))if(s!=null)Destroy(s.gameObject);}
    }
}
