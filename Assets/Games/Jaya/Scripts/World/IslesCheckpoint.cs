using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class IslesCheckpoint : MonoBehaviour
    {
        [SerializeField] private bool requiresPrism = true;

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
