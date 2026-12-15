using UnityEngine;

namespace MultiverseArcade.Brili
{
    // FLOW: Menggerakkan peluru menuju target dan memberi damage saat mengenai musuh.
    // 1. READ posisi target; jika target sudah hilang/mati (_target == null), DELETE peluru agar tidak error.
    // 2. UPDATE posisi peluru mendekati target tiap frame dengan Vector3.MoveTowards.
    // 3. Saat OnTriggerEnter menyentuh musuh: panggil TakeDamage() untuk UPDATE HP musuh, lalu DELETE peluru.
    public class ProjectileBullet : MonoBehaviour
    {
        [SerializeField] private float speed = 15f;

        private Transform _target;
        private int _damage;

        // Menerima target dan besar damage dari menara yang menembakkannya
        public void SetTarget(Transform target, int damage)
        {
            _target = target;
            _damage = damage;
        }

        private void Update()
        {
            // Jika musuh sudah mati/hilang sebelum peluru sampai, hapus peluru
            if (_target == null)
            {
                Destroy(gameObject);
                return;
            }

            transform.position = Vector3.MoveTowards(
                transform.position,
                _target.position,
                speed * Time.deltaTime
            );
            transform.LookAt(_target);
        }

        // Saat peluru menyentuh collider musuh, kurangi HP musuh lalu hancurkan peluru
        private void OnTriggerEnter(Collider other)
        {
            EnemyWaypoint enemy = other.GetComponentInParent<EnemyWaypoint>();
            if (enemy != null)
            {
                enemy.TakeDamage(_damage);
                Destroy(gameObject);
            }
        }
    }
}