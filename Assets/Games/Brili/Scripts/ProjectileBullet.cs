using UnityEngine;

namespace MultiverseArcade.Brili
{
    public class ProjectileBullet : MonoBehaviour
    {
        [SerializeField] private float speed = 15f;

        private Transform _target;
        private int _damage;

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