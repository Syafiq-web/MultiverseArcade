using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ElementalPrism : MonoBehaviour
    {
        // Saat bola masuk trigger, buka tombol perubahan bentuk dan sembunyikan pickup sampai scene dimuat ulang.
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
