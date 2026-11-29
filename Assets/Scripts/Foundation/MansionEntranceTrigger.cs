using UnityEngine;
namespace JuanCapi
{
    /// <summary>Trigger al pie de la escalera con alfombra roja de LaMansion: dispara una sola vez la cinemática de entrada hacia MansionArena.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class MansionEntranceTrigger:MonoBehaviour
    {
        public const float DefaultFallbackTriggerX=117.5f; // Coordenada X de respaldo al pie de la escalera dibujada en minertown_fachada
        public const int DefaultDoorPauseIndex=5; // Índice del punto en el rellano frente a la puerta dibujada antes de cruzar

        public Vector3[] stairWaypoints;
        public int doorPauseWaypointIndex=DefaultDoorPauseIndex;
        public float fallbackTriggerX=DefaultFallbackTriggerX;
        public SpriteRenderer doorLeftLeaf;
        public SpriteRenderer doorRightLeaf;
        public SpriteRenderer doorVoid;

        private bool triggered;

        public bool Triggered=>triggered;

        private void OnTriggerEnter2D(Collider2D other){TryActivate(other);}
        private void OnTriggerStay2D(Collider2D other){TryActivate(other);}

        private void TryActivate(Collider2D other)
        {
            if(triggered||other==null||!other.CompareTag("Player"))return;
            ActivateNow();
        }

        public void ActivateNow()
        {
            if(triggered)return;
            var game=GameRuntime.Instance;
            var level=MansionLevel.Current;
            if(game==null||!game.CanPlay||level==null||level.EnteringMansion)return;
            triggered=true;
            var col=GetComponent<Collider2D>();
            if(col!=null)col.enabled=false;
            level.BeginMansionEntrance(this);
        }
    }
}
