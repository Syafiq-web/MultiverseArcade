using UnityEngine;

namespace MultiverseArcade.Risa
{
    /// <summary>
    /// Satu mobil yang melaju lurus di satu lajur. Posisi di-wrap supaya arus lalu lintas
    /// tidak pernah kosong; kecepatan mengikuti level dari NyebrangGameManager.
    /// </summary>
    public class NyebrangCar : MonoBehaviour
    {
        private NyebrangGameManager _manager;
        private float _speed;
        private float _direction;
        private float _minX;
        private float _maxX;

        public void Configure(NyebrangGameManager manager, float speed, float direction, float minX, float maxX)
        {
            _manager = manager;
            _speed = speed;
            _direction = Mathf.Sign(direction);
            _minX = minX;
            _maxX = maxX;
        }

        private void Update()
        {
            if (_manager == null || !_manager.IsRunning) return;

            Vector3 p = transform.position;
            p.x += _direction * (_speed * _manager.SpeedFactor) * Time.deltaTime;

            if (_direction > 0f && p.x > _maxX) p.x = _minX;
            else if (_direction < 0f && p.x < _minX) p.x = _maxX;

            transform.position = p;
        }
    }
}
