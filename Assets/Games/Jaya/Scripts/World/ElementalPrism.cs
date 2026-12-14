using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ElementalPrism : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            Rigidbody playerBody = other.attachedRigidbody;
            if (playerBody != null && playerBody.TryGetComponent(out ElementFormController forms))
            {
                forms.AcquirePrism();
                gameObject.SetActive(false);
            }
        }
    }
}
