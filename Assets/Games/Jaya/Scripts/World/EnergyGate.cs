using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class EnergyGate : MonoBehaviour
    {
        // Gerbang meneruskan sentuhan ke sesi, yang mengecek syarat menang: pemain membawa Inti Energi.
        private void OnTriggerEnter(Collider other)
        {
            Rigidbody player = other.attachedRigidbody;
            if (player != null && player.TryGetComponent(out IslesSessionController session))
            {
                session.ReachGate();
            }
        }
    }
}
