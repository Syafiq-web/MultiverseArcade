using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FreezablePond : MonoBehaviour
    {
        [SerializeField] private IslesRespawn playerRespawn;
        [SerializeField] private Material iceMaterial;
        [SerializeField] private IslesCheckpoint resetCheckpoint;
        [SerializeField] private Collider frozenSurface;

        private Collider solidSurface;
        private MeshRenderer pondRenderer;
        private Material waterMaterial;

        private void Awake()
        {
            BoxCollider detectionBounds = GetComponent<BoxCollider>();
            solidSurface = frozenSurface != null ? frozenSurface : detectionBounds;
            solidSurface.isTrigger = false;
            solidSurface.enabled = false;
            detectionBounds.enabled = false;

            // Deteksi bola di atas permukaan air sebelum mulai jatuh ke kolam.
            float localDetectionHeight = 0.5f / Mathf.Max(Mathf.Abs(transform.lossyScale.y), 0.001f);
            BoxCollider waterTrigger = gameObject.AddComponent<BoxCollider>();
            waterTrigger.isTrigger = true;
            waterTrigger.center = detectionBounds.center + Vector3.up * (detectionBounds.size.y * 0.5f);
            waterTrigger.size = new Vector3(detectionBounds.size.x, localDetectionHeight, detectionBounds.size.z);

            pondRenderer = GetComponent<MeshRenderer>();
            if (pondRenderer != null)
            {
                waterMaterial = pondRenderer.sharedMaterial;
            }
        }

        private void OnEnable()
        {
            if (playerRespawn != null)
            {
                playerRespawn.Respawned += Thaw;
            }
        }

        private void OnDisable()
        {
            if (playerRespawn != null)
            {
                playerRespawn.Respawned -= Thaw;
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (!isActiveAndEnabled || solidSurface.enabled)
            {
                return;
            }

            Rigidbody playerBody = other.attachedRigidbody;
            if (playerBody != null && playerBody.TryGetComponent(out ElementFormController forms) && forms.IsIce)
            {
                solidSurface.enabled = true;
                if (pondRenderer != null && iceMaterial != null)
                {
                    pondRenderer.sharedMaterial = iceMaterial;
                }
            }
        }

        private void Thaw(IslesCheckpoint spawnCheckpoint)
        {
            if (resetCheckpoint != spawnCheckpoint)
            {
                return;
            }

            solidSurface.enabled = false;
            if (pondRenderer != null)
            {
                pondRenderer.sharedMaterial = waterMaterial;
            }
        }
    }
}
