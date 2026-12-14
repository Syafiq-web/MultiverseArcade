using UnityEngine;
using UnityEngine.AI;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Menghubungkan kecepatan gerak NavMeshAgent dengan Animator karakter Kenney
    /// sehingga animasi berpindah halus antara diam (Idle) dan berjalan (Walk).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CharacterAnimationDriver : MonoBehaviour
    {
        [Header("Komponen")]
        [SerializeField] private Animator _animator;

        [Header("Pengaturan Kehalusan Animasi")]
        [Tooltip("Waktu jeda peralihan agar perubahan kecepatan animasi terasa halus")]
        [SerializeField] private float _dampTime = 0.1f;

        // Mengubah nama parameter string menjadi angka ID (Hash) agar lebih cepat & hemat performa
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        private NavMeshAgent _agent;

        private void Awake()
        {
            // Mengambil komponen NavMeshAgent di objek ini
            _agent = GetComponent<NavMeshAgent>();

            // Jika slot Animator di Inspector kosong, cari otomatis di objek anak (CharacterModel)
            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
            }

            // Matikan Root Motion agar pergerakan posisi murni dikendalikan NavMeshAgent
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
            }
        }

        private void Update()
        {
            if (_animator == null || _agent == null) return;

            // Mengambil kecepatan gerak karakter saat ini (0 saat diam, > 0 saat berjalan)
            float currentSpeed = _agent.velocity.magnitude;

            // Mengirim angka kecepatan ke parameter "Speed" di Animator Controller secara halus
            _animator.SetFloat(SpeedHash, currentSpeed, _dampTime, Time.deltaTime);
        }

        /// <summary>
        /// Fungsi tambahan untuk memicu animasi sekali jalan (misal saat mengambil makanan).
        /// </summary>
        public void TriggerAnimation(string triggerName)
        {
            if (_animator != null && !string.IsNullOrEmpty(triggerName))
            {
                _animator.SetTrigger(triggerName);
            }
        }
    }
}