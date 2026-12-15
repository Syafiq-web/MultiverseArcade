using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class IslesBallController : MonoBehaviour
    {
        [SerializeField] private Transform movementCamera;
        [SerializeField, Min(0f)] private float moveSpeed = 5f;
        [SerializeField, Min(0f)] private float elementalMoveSpeed = 4f;
        [SerializeField, Min(0f)] private float acceleration = 20f;

        private Rigidbody body;
        private ElementFormController forms;
        private Vector2 moveInput;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            forms = GetComponent<ElementFormController>();
        }

        private void Update()
        {
            moveInput = Vector2.ClampMagnitude(new Vector2(
                Input.GetAxisRaw("Horizontal"),
                Input.GetAxisRaw("Vertical")), 1f);
        }

        private void FixedUpdate()
        {
            if (movementCamera == null)
            {
                return;
            }

            // Proyeksi arah kanan menjaga kontrol tetap sejajar layar, bahkan saat kamera tegak lurus ke bawah.
            Vector3 right = Vector3.ProjectOnPlane(movementCamera.right, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            float speed = forms != null && forms.CurrentForm != ElementFormController.Form.Normal
                ? elementalMoveSpeed : moveSpeed;
            Vector3 targetVelocity = (right * moveInput.x + forward * moveInput.y) * speed;

            // Pertahankan kecepatan vertikal agar gravitasi tetap mengatur jatuhnya bola.
            Vector3 velocity = body.velocity;
            Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity, targetVelocity, acceleration * Time.fixedDeltaTime);

            body.velocity = new Vector3(horizontalVelocity.x, velocity.y, horizontalVelocity.z);
        }
    }
}
