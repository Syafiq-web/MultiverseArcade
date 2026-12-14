using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>Label world-space yang selalu menghadap kamera agar tidak pernah terbaca terbalik.</summary>
    public class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
