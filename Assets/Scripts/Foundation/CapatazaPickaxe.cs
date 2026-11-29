using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Pico lanzado como bumerán: sale rápido, frena, vuelve a la capataza y desaparece al atraparlo.
    /// Daña al jugador una vez por pasada (ida y vuelta); el escudo de Edward lo puede bloquear.
    /// </summary>
    public sealed class CapatazaPickaxe : MonoBehaviour
    {
        // Tiempos, velocidades y límites del bumerán dentro de la arena compacta (x 172–196)
        public const float OutSpeed = 19f;            // Velocidad base de ida para cruzar hasta el centro de la arena
        public const float Brake = 17f;               // Frenado lineal de ida (~10.6 u de alcance, deja hueco esquivable en el lado opuesto)
        public const float ReturnSpeed = 22f;         // Velocidad base de regreso hacia la capataza tras invertir el sentido
        public const float SpinFps = 28f;             // Frecuencia base de giro del sprite del pico
        public const float DefaultMinX = 172.8f;      // Límite izquierdo dentro del muro x=172 respetando el radio del pico
        public const float DefaultMaxX = 195.2f;      // Límite derecho dentro del muro x=196 respetando el radio del pico
        private const float Radius = 0.75f;           // Radio de colisión propio del pico contra el jugador
        private const float PlayerBodyMargin = 0.5f;  // Margen aproximado del cuerpo de Juan para detectar el golpe
        private const float SpriteScale = 0.9f;       // Escala visual del pico giratorio respecto al arte base
        private const int SortingOrder = 32;          // Orden de dibujo sobre personajes y bajo las flechas de aviso
        private const float ReverseVelocityEpsilon = 0.05f; // Velocidad mínima antes de iniciar el regreso hacia la capataza
        private const float OwnerCatchHeight = 1.2f;  // Altura de la mano de la capataza al atrapar el pico de vuelta
        private const float CatchDistance = 0.4f;     // Distancia máxima para considerar atrapado el pico
        private const int DamageQuarters = 4;         // Daño de 1 corazón completo (4 cuartos) por impacto del pico
        private const float SinglePassCooldown = 99f; // Espera larga para golpear solo una vez por pasada hasta volver
        private const float MinSpeedMultiplier = 0.5f; // Mínimo seguro para evitar multiplicadores nulos o negativos

        private Transform owner;
        private float velocity, brake, returnSpeed, hitCooldown, minX, maxX;
        private bool returning;

        public bool Caught { get; private set; }

        public static CapatazaPickaxe Throw(Sprite[] spin, Vector3 origin, float direction, Transform owner, float speedMultiplier = 1f, float minX = DefaultMinX, float maxX = DefaultMaxX)
        {
            float mult = Mathf.Max(MinSpeedMultiplier, speedMultiplier);
            origin.x = Mathf.Clamp(origin.x, minX, maxX);
            var go = new GameObject("Pico bumerán");
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * SpriteScale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = SortingOrder;
            var frames = go.AddComponent<SpriteFrames>();
            frames.target = renderer;
            frames.Play(spin, SpinFps * mult, true);
            var pick = go.AddComponent<CapatazaPickaxe>();
            pick.owner = owner;
            pick.velocity = OutSpeed * mult * Mathf.Sign(direction);
            pick.brake = Brake * mult * mult;
            pick.returnSpeed = ReturnSpeed * mult;
            pick.minX = minX;
            pick.maxX = maxX;
            return pick;
        }

        private void Update()
        {
            var game = GameRuntime.Instance;
            if (game?.CanPlay != true) return;
            if (!returning)
            {
                velocity = Mathf.MoveTowards(velocity, 0f, brake * Time.deltaTime);
                Vector3 nextPos = transform.position + Vector3.right * velocity * Time.deltaTime;
                if (nextPos.x <= minX || nextPos.x >= maxX) { nextPos.x = Mathf.Clamp(nextPos.x, minX, maxX); returning = true; hitCooldown = 0f; }
                else if (Mathf.Abs(velocity) < ReverseVelocityEpsilon) { returning = true; hitCooldown = 0f; }
                transform.position = nextPos;
            }
            else
            {
                if (owner == null || !owner.gameObject.activeInHierarchy) { Caught = true; Destroy(gameObject); return; }
                Vector3 to = owner.position + Vector3.up * OwnerCatchHeight;
                to.x = Mathf.Clamp(to.x, minX, maxX);
                transform.position = Vector3.MoveTowards(transform.position, to, returnSpeed * Time.deltaTime);
                if (Vector3.Distance(transform.position, to) < CatchDistance) { Caught = true; Destroy(gameObject); return; }
            }
            hitCooldown -= Time.deltaTime;
            if (hitCooldown <= 0f && Vector2.Distance(game.Player.Center, transform.position) < Radius + PlayerBodyMargin)
            {
                game.Player.DamageQuarters(transform.position, DamageQuarters, true);
                hitCooldown = SinglePassCooldown;
            }
        }
    }
}
