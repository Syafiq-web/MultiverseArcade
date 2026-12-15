using UnityEngine;

namespace MultiverseArcade.Jaya
{
    public sealed class BurnableRoot : MonoBehaviour
    {
        // Pisahkan model yang terlihat dan collider solid agar keduanya bisa dimatikan saat terbakar.
        [SerializeField] private GameObject rootVisual;
        [SerializeField] private BoxCollider rootCollider;
        [SerializeField] private IslesRespawn playerRespawn;
        // Isi dengan checkpoint area; kosong berarti akar pulih jika pemain respawn di titik awal.
        [SerializeField] private IslesCheckpoint resetCheckpoint;

        private bool isBurned;

        private void OnEnable()
        {
            if (playerRespawn != null)
            {
                playerRespawn.Respawned += Restore;
            }
        }

        private void OnDisable()
        {
            if (playerRespawn != null)
            {
                playerRespawn.Respawned -= Restore;
            }
        }

        internal void TryBurn(Collider contact)
        {
            // Bola sudah mengecek bentuk Api. Cocokkan collider supaya hanya akar yang disentuh yang hilang.
            if (!isActiveAndEnabled || isBurned || contact != rootCollider || rootVisual == null)
            {
                return;
            }

            // Biarkan komponen ini aktif agar masih bisa menerima pemberitahuan respawn.
            isBurned = true;
            rootCollider.enabled = false;
            rootVisual.SetActive(false);
        }

        private void Restore(IslesCheckpoint spawnCheckpoint)
        {
            if (!isBurned || resetCheckpoint != spawnCheckpoint)
            {
                return;
            }

            isBurned = false;
            rootVisual.SetActive(true);
            rootCollider.enabled = true;
        }
    }
}
