using UnityEngine;
namespace JuanCapi
{
    public sealed class MineCamera:MonoBehaviour
    {
        private const float DefaultOrthoSize=5.6f; // Encuadre estándar del recorrido en MinerTown
        private const float DirectorOrthoSize=7f; // Encuadre ampliado para la arena del Director
        private const float FollowSmoothing=5f; // Suavizado exponencial del seguimiento de cámara
        private const float DirectorCameraX=142f; // Centro horizontal de la arena del Director
        private const float DirectorCameraY=4f; // Altura de encuadre de la arena del Director
        private const float LevelRightBound=176f; // Límite este de MinerTown tras mover Las Capatazas a La Mansión
        private const float LookAheadX=2f; // Anticipación horizontal al avanzar por la cantera
        private const float LandCameraY=3.1f; // Altura estándar de cámara en tierra
        private const float WaterCameraY=-2f; // Altura de cámara dentro del conducto inundado
        private const float CameraZ=-10f; // Profundidad fija de cámara ortográfica 2D
        public bool directed;private Camera view;
        private void Awake(){view=GetComponent<Camera>();}
        public void Cut(Vector3 position,float size=DefaultOrthoSize){directed=true;transform.position=position;view.orthographicSize=size;}
        private void LateUpdate()
        {
            var game=GameRuntime.Instance;var level=MineLevel.Current;if(directed||game?.Player==null||level==null||game.UI.IsOpen)return;
            bool fight=level.boss!=null&&level.boss.Fighting;float size=fight?DirectorOrthoSize:DefaultOrthoSize;
            view.orthographicSize=Mathf.Lerp(view.orthographicSize,size,1-Mathf.Exp(-FollowSmoothing*Time.deltaTime));float half=view.orthographicSize*view.aspect;
            var p=game.Player.transform.position;Vector3 target=fight?new Vector3(DirectorCameraX,DirectorCameraY,CameraZ):new Vector3(Mathf.Clamp(p.x+LookAheadX,half,LevelRightBound-half),game.Player.aquatic?WaterCameraY:LandCameraY,CameraZ);
            transform.position=Vector3.Lerp(transform.position,target,1-Mathf.Exp(-FollowSmoothing*Time.deltaTime));
        }
    }
}
