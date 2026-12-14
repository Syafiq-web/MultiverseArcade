using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ElementStation : MonoBehaviour
    {
        [SerializeField] private ElementFormController.Form element;

        private void OnTriggerEnter(Collider other)
        {
            Rigidbody playerBody = other.attachedRigidbody;
            if (playerBody != null && playerBody.TryGetComponent(out ElementFormController forms))
            {
                forms.TrySelectForm(element);
            }
        }
    }
}
