using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Palco (jaula de montacargas) de una capataza: cuelga de dos cadenas que se alargan o acortan al subir o bajar,
    /// así nunca se ven cortadas. Puede mostrar a su capataza sentada dentro.
    /// </summary>
    public sealed class CapatazaCage : MonoBehaviour
    {
        public SpriteRenderer cage, seated;
        [Tooltip("Una pila de eslabones por cadena (hijos con el sprite del tramo). Se muestran los necesarios para llegar al techo.")]
        public Transform[] chains;
        public SpriteFrames seatedFrames;
        public Sprite[] sitting, standing;
        [Tooltip("Altura del mundo donde se enganchan las cadenas (fuera de la vista).")]
        public float anchorY = 16f;
        [Tooltip("Distancia desde el origen del palco hasta su borde superior.")]
        public float topOffset = 2.4f;
        public float restY, raisedY;
        private float targetY, speed = 3f;

        public bool Moving => Mathf.Abs(transform.position.y - targetY) > 0.01f;
        public Vector3 SeatPosition => seated.transform.position;

        private void Awake() => targetY = transform.position.y;

        public void SetSeated(bool visible, bool standingUp = false)
        {
            seated.enabled = visible;
            if (visible) seatedFrames.Play(standingUp ? standing : sitting, standingUp ? 8 : 4, !standingUp, true);
        }

        public void MoveTo(float y, float unitsPerSecond = 3f) { targetY = y; speed = unitsPerSecond; }
        public void Snap(float y) { targetY = y; var p = transform.position; p.y = y; transform.position = p; LayoutChains(); }

        private void Update()
        {
            var p = transform.position;
            p.y = Mathf.MoveTowards(p.y, targetY, speed * Time.deltaTime);
            transform.position = p;
            LayoutChains();
        }

        // Cadenas: tramos apilados desde el borde superior del palco hasta el techo; se muestran solo los necesarios.
        // (No se usa el modo "Tiled" de Unity: al agruparse con otros sprites dibujaba el palco con la textura de la cadena.)
        public void LayoutChains()
        {
            float top = transform.position.y + topOffset, length = Mathf.Max(0f, anchorY - top);
            foreach (var chain in chains)
            {
                if (chain == null || chain.childCount == 0) continue;
                float step = chain.GetChild(0).GetComponent<SpriteRenderer>().sprite.bounds.size.y * 0.98f;
                for (int i = 0; i < chain.childCount; i++)
                {
                    var link = chain.GetChild(i);
                    float y = top + step * (i + 0.5f);
                    link.gameObject.SetActive(y - step * 0.5f < anchorY);
                    link.position = new Vector3(chain.position.x, y, chain.position.z);
                }
            }
        }
    }
}
