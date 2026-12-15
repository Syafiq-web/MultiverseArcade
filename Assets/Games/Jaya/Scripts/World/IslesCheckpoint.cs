using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class IslesCheckpoint : MonoBehaviour
    {
        // Jika aktif, menyentuh checkpoint sebelum mengambil Prisma tidak mengganti titik respawn.
        [SerializeField] private bool requiresPrism = true;

        // Selama bola di dalam trigger, cek apakah checkpoint boleh menjadi tujuan respawn.
        private void OnTriggerStay(Collider other)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            Rigidbody playerBody = other.attachedRigidbody;
            if (playerBody == null || !playerBody.TryGetComponent(out IslesRespawn playerRespawn))
            {
                return;
            }

            if (requiresPrism &&
                (!playerBody.TryGetComponent(out ElementFormController forms) || !forms.HasPrism))
            {
                return;
            }

            playerRespawn.ActivateCheckpoint(this);
        }
    }
}
