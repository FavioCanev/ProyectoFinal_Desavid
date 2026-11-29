using UnityEngine;
namespace JuanCapi
{
    public sealed class MansionCamera:MonoBehaviour
    {
        public const float DefaultOrthoSize=5.6f; // Tamaño ortográfico estándar del recorrido (igual que MineCamera)
        public const float ArenaVisibleWidth=24f; // Ancho exacto de la arena entre compuertas (x=172 a x=196)
        public const float ReferenceAspect=16f/9f; // Relación de aspecto 16:9 usada para calcular el encuadre muro a muro
        public const float ArenaOrthoSize=ArenaVisibleWidth/(2f*ReferenceAspect); // Tamaño ortográfico (6.75 u) que encuadra justo 24 u a 16:9
        public const float ArenaCenterX=184f; // Centro horizontal de la arena de Las Capatazas
        public const float ArenaCenterY=5.15f; // Centro vertical de la arena: cubre el suelo inferior (-1.60) y los palcos arriba (11.90)
        public const float StreetWorldMinX=-2f; // Límite izquierdo del encuadre en la calle nocturna
        public const float StreetWorldMaxX=123.5f; // Límite derecho alineado al borde derecho de minertown_fachada para no mostrar cortes
        public const float ArenaWorldMinX=158f; // Límite izquierdo del encuadre en la entrada del salón de Las Capatazas
        public const float ArenaWorldMaxX=212f; // Límite derecho del encuadre hasta la salida del epílogo
        private const float CameraZ=-10f; // Profundidad fija de la cámara ortográfica 2D
        private const float FollowLookAheadX=2.0f; // Adelanto horizontal hacia la derecha para anticipar enemigos y llegada a la fachada
        private const float FollowOffsetY=2.6f; // Altura base de la cámara sobre los pies del jugador al subir balcones o escalera
        private const float MinFollowY=4.1f; // Altura mínima de cámara: mantiene el borde inferior (-1.50) dentro del suelo dibujado del fondo
        private const float MaxFollowY=7.2f; // Altura máxima de cámara en balcones altos sin rebasar el tope del fondo
        private const float SmoothSpeed=5f; // Suavizado exponencial de seguimiento y zoom (estilo Hollow Knight / MineCamera)

        public float worldMinX=StreetWorldMinX;
        public float worldMaxX=StreetWorldMaxX;
        public bool directed;
        private Camera view;

        private void Awake()
        {
            view=GetComponent<Camera>();
            if(gameObject.scene.name==MansionLevel.ArenaSceneId&&worldMaxX<ArenaWorldMinX){worldMinX=ArenaWorldMinX;worldMaxX=ArenaWorldMaxX;}
        }
        public void Cut(Vector3 position,float size=DefaultOrthoSize){directed=true;transform.position=position;if(view!=null)view.orthographicSize=size;}
        public void Snap(Vector3 playerPosition)
        {
            if(directed||view==null)return;
            view.orthographicSize=DefaultOrthoSize;
            transform.position=FollowTarget(playerPosition,view.orthographicSize*view.aspect);
        }
        private void LateUpdate()
        {
            var game=GameRuntime.Instance;var level=MansionLevel.Current;
            if(directed||game?.Player==null||level==null||game.UI.IsOpen||view==null)return;
            bool fight=level.sisters!=null&&level.sisters.Fighting;
            float targetSize=fight?ArenaOrthoSize:DefaultOrthoSize;
            float factor=1f-Mathf.Exp(-SmoothSpeed*Time.deltaTime);
            view.orthographicSize=Mathf.Lerp(view.orthographicSize,targetSize,factor);
            Vector3 target=fight?new Vector3(ArenaCenterX,ArenaCenterY,CameraZ):FollowTarget(game.Player.transform.position,view.orthographicSize*view.aspect);
            transform.position=Vector3.Lerp(transform.position,target,factor);
        }
        private Vector3 FollowTarget(Vector3 playerPosition,float halfWidth)
        {
            float minX=worldMinX+halfWidth,maxX=Mathf.Max(minX,worldMaxX-halfWidth);
            return new Vector3(Mathf.Clamp(playerPosition.x+FollowLookAheadX,minX,maxX),Mathf.Clamp(playerPosition.y+FollowOffsetY,MinFollowY,MaxFollowY),CameraZ);
        }
    }
}
