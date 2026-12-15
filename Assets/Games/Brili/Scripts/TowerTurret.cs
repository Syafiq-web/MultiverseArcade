using UnityEngine;

namespace MultiverseArcade.Brili
{
    // FLOW: Mengatur perilaku menara otomatis (deteksi -> bidik -> tembak).
    // 1. READ semua musuh aktif (FindObjectsOfType<EnemyWaypoint>) lalu pilih yang terdekat dalam batas range.
    // 2. UPDATE rotasi kepala menara (turretHead) agar menghadap target.
    // 3. Jika cooldown tembak habis, CREATE objek peluru (Instantiate) dan kirim target serta damage-nya.
    public class TowerTurret : MonoBehaviour
    {
        [Header("Statistik Menara")]
        [SerializeField] private float range = 6f;
        [SerializeField] private float fireRate = 1f; // tembakan per detik
        [SerializeField] private int damage = 15;

        [Header("Referensi")]
        [SerializeField] private Transform turretHead;
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject bulletPrefab;

        private float _fireCooldown;

        // Setiap frame: cari musuh terdekat, putar laras ke arahnya, lalu tembak jika cooldown habis
        private void Update()
        {
            EnemyWaypoint target = FindNearestEnemy();
            if (target == null) return;

            // Putar kepala menara menghadap musuh
            if (turretHead != null)
            {
                Vector3 dir = target.transform.position - turretHead.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    turretHead.rotation = Quaternion.LookRotation(dir);
                }
            }

            // Hitung mundur jeda tembak
            _fireCooldown -= Time.deltaTime;
            if (_fireCooldown <= 0f)
            {
                Shoot(target.transform);
                _fireCooldown = 1f / fireRate;
            }
        }

        // Mencari semua musuh aktif dan memilih satu yang jaraknya paling dekat dalam batas radius range
        private EnemyWaypoint FindNearestEnemy()
        {
            EnemyWaypoint[] enemies = FindObjectsOfType<EnemyWaypoint>();
            EnemyWaypoint nearest = null;
            float shortestDist = range;

            foreach (EnemyWaypoint enemy in enemies)
            {
                float dist = Vector3.Distance(transform.position, enemy.transform.position);
                if (dist <= shortestDist)
                {
                    shortestDist = dist;
                    nearest = enemy;
                }
            }
            return nearest;
        }

        // Memunculkan prefab peluru di FirePoint dan mengirimkan target serta damage ke peluru tersebut
        private void Shoot(Transform target)
        {
            if (bulletPrefab == null) return;

            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + Vector3.up;
            GameObject bulletObj = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);

            ProjectileBullet bullet = bulletObj.GetComponent<ProjectileBullet>();
            if (bullet != null)
            {
                bullet.SetTarget(target, damage);
            }
        }
    }
}