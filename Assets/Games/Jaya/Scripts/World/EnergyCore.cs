using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class EnergyCore : MonoBehaviour
    {
        // Inti mendeteksi sentuhan; sesi memutuskan apakah inti bisa diambil dan kapan harus muncul kembali.
        private void OnTriggerEnter(Collider other)
        {
            Rigidbody player = other.attachedRigidbody;
            if (player != null && player.TryGetComponent(out IslesSessionController session))
            {
                session.Collect(this);
            }
        }
    }
}
