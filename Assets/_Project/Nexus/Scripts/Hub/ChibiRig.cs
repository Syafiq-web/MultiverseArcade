using System;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Animasi prosedural chibi: model aslinya tanpa rig, tulangnya dibuat ChibiRigBuilder dari pose T.
    /// Fase langkah mengikuti jarak tempuh, jadi kaki melambat dan berhenti bersama badan.
    /// Akhiran L berarti sisi +X model, R sisi -X.
    /// Semua satuan panjang relatif terhadap tinggi model (1 = tinggi badan).
    /// </summary>
    public class ChibiRig : MonoBehaviour
    {
        [SerializeField] private Transform _hips;
        [SerializeField] private Transform _spine;
        [SerializeField] private Transform _head;
        [SerializeField] private Transform _armL;
        [SerializeField] private Transform _armR;
        [SerializeField] private Transform _legL;
        [SerializeField] private Transform _legR;
        [Tooltip("Sudut lengan turun dari pose T. Badan chibi lebar, jadi lengan tidak bisa lurus ke bawah.")]
        [SerializeField] private float _armDrop = 58f;

        private Vector3 _hipsRest, _legLRest, _legRRest;
        private float _phase;
        private float _speed;
        private float _turn;
        private float _air;
        private float _time;

        /// <summary>Telapak menyentuh lantai; dipakai untuk suara langkah.</summary>
        public event Action Stepped;

        public Transform Head => _head;
        public float Phase => _phase;

        public void Configure(Transform hips, Transform spine, Transform head, Transform armL, Transform armR, Transform legL, Transform legR)
        {
            _hips = hips; _spine = spine; _head = head;
            _armL = armL; _armR = armR; _legL = legL; _legR = legR;
        }

        private void Awake()
        {
            _hipsRest = _hips.localPosition;
            _legLRest = _legL.localPosition;
            _legRRest = _legR.localPosition;
            Pose();
        }

        /// <param name="speed01">0 = diam, 1 = kecepatan penuh.</param>
        /// <param name="turn">Kecepatan belok -1..1; badan dan kepala condong ke arah belokan.</param>
        /// <param name="airborne">True saat terlempar keluar portal.</param>
        public void Tick(float speed01, float turn, bool airborne, float dt)
        {
            _time += dt;
            _speed = Mathf.Lerp(_speed, speed01, 1f - Mathf.Exp(-14f * dt));
            _turn = Mathf.Lerp(_turn, Mathf.Clamp(turn, -1f, 1f), 1f - Mathf.Exp(-8f * dt));
            _air = Mathf.Lerp(_air, airborne ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));

            // Dua langkah per siklus. Langkah pelan tetap punya irama, lari pendek-pendek khas chibi.
            float before = _phase;
            if (_speed > 0.02f) _phase += Mathf.Lerp(1.1f, 2.5f, _speed) * dt;
            if (!airborne && _speed > 0.15f && Mathf.Floor(before * 2f) != Mathf.Floor(_phase * 2f)) Stepped?.Invoke();
            Pose();
        }

        private void Pose()
        {
            float walk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_speed * 2.5f));
            float a = _phase * Mathf.PI * 2f;
            float s = Mathf.Sin(a);
            float c = Mathf.Cos(a); // +1 = kaki L paling depan
            float breath = Mathf.Sin(_time * 2.1f);
            float idle = 1f - walk;

            // Pinggul: naik di tengah langkah, bergoyang ke kaki tumpuan.
            float bounce = Mathf.Abs(s) * 0.035f * walk;
            _hips.localPosition = _hipsRest + new Vector3(s * 0.008f * walk, bounce, 0f);
            _hips.localRotation = Quaternion.Euler(0f, -c * 7f * walk, -s * 3.5f * walk);

            _spine.localRotation = Quaternion.Euler(
                Mathf.Lerp(0f, 9f, _speed) + breath * 0.8f * idle - 10f * _air,
                c * 12f * walk,
                -_turn * 7f);
            _spine.localScale = new Vector3(1f, 1f + breath * 0.008f * idle, 1f);

            // Kepala melawan ayunan badan agar pandangan stabil, dan menoleh lebih dulu ke arah belokan.
            _head.localRotation = Quaternion.Euler(
                -Mathf.Lerp(0f, 7f, _speed) + Mathf.Sin(a * 2f) * 1.5f * walk + breath * 0.6f * idle,
                -c * 5f * walk + _turn * 14f + Mathf.Sin(_time * 0.55f) * 7f * idle,
                _turn * 3f + Mathf.Sin(_time * 0.8f) * 1.2f * idle);

            PoseLeg(_legL, _legLRest, a, walk);
            PoseLeg(_legR, _legRRest, a + Mathf.PI, walk);

            float swing = Mathf.Lerp(22f, 42f, _speed) * walk;
            float drop = Mathf.Lerp(_armDrop + breath * 2f * idle, -15f, _air);
            PoseArm(_armL, 1f, drop, c * swing);
            PoseArm(_armR, -1f, drop, -c * swing);
        }

        // Kaki chibi sangat pendek: langkah dibentuk dari ayunan + geseran + angkatan telapak, bukan ayunan saja.
        private void PoseLeg(Transform leg, Vector3 rest, float a, float walk)
        {
            float forward = Mathf.Cos(a);
            float lift = Mathf.Max(0f, -Mathf.Sin(a));
            float reach = Mathf.Lerp(0.03f, 0.06f, _speed) * walk;
            leg.localPosition = rest + new Vector3(0f, lift * 0.045f * walk - 0.02f * _air, forward * reach);
            leg.localRotation = Quaternion.Euler(-forward * Mathf.Lerp(16f, 30f, _speed) * walk + 18f * _air, 0f, 0f);
        }

        // side: +1 = lengan di sisi +X model.
        private static void PoseArm(Transform arm, float side, float drop, float swing) =>
            arm.localRotation = Quaternion.AngleAxis(swing, Vector3.right) * Quaternion.AngleAxis(-drop * side, Vector3.forward);
    }
}
