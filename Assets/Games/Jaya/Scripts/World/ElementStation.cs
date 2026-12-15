using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ElementStation : MonoBehaviour
    {
        // Pilih Normal, Api, atau Es di Inspector untuk menentukan bentuk yang diberikan stasiun.
        [SerializeField] private ElementFormController.Form element;

        private void OnTriggerEnter(Collider other)
        {
            // Gunakan Rigidbody pemilik collider supaya hanya bola dengan controller bentuk yang bereaksi.
            Rigidbody playerBody = other.attachedRigidbody;
            if (playerBody != null && playerBody.TryGetComponent(out ElementFormController forms))
            {
                forms.TrySelectForm(element);
            }
        }
    }
}
