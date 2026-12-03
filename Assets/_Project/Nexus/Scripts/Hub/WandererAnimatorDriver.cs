using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Menggerakkan parameter Speed pada Animator Wanderer berdasarkan kecepatan WandererController.
    /// Dipisah dari WandererController agar logika gerak tidak berubah.
    /// </summary>
    public class WandererAnimatorDriver : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [SerializeField] private WandererController _controller;
        [SerializeField] private Animator _animator;

        private void Awake()
        {
            if (_controller == null) _controller = GetComponent<WandererController>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
        }

        private void Update()
        {
            if (_animator == null || _controller == null) return;

            // Saat sinematik aktif (mis. Portal Dive), paksa idle agar tidak berlari di tempat.
            float speed = _controller.Scripted ? 0f : Mathf.Clamp01(_controller.Velocity.magnitude / 5f);
            _animator.SetFloat(SpeedHash, speed, 0.08f, Time.deltaTime);
        }
    }
}
