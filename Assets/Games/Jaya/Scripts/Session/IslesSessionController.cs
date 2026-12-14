using TMPro;
using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(IslesRespawn), typeof(IslesBallController), typeof(ElementFormController))]
    public sealed class IslesSessionController : MonoBehaviour
    {
        [SerializeField] private TMP_Text statusText;

        private IslesRespawn respawn;
        private ElementFormController forms;
        private EnergyCore carriedCore;
        private bool completed;
        private string status;
        private float hintUntil;

        internal bool HasCore => carriedCore != null;
        internal float ElapsedSeconds { get; private set; }

        private void Awake()
        {
            respawn = GetComponent<IslesRespawn>();
            forms = GetComponent<ElementFormController>();
            SetStatus("Elemental Isles");
        }

        private void OnEnable()
        {
            respawn.Respawned += OnRespawned;
            forms.TransformationBlocked += ShowBlockedHint;
        }

        private void OnDisable()
        {
            respawn.Respawned -= OnRespawned;
            forms.TransformationBlocked -= ShowBlockedHint;
        }

        private void Update()
        {
            if (completed || Time.timeScale <= 0f)
            {
                return;
            }

            ElapsedSeconds += Time.deltaTime;
            if (hintUntil > 0f && ElapsedSeconds >= hintUntil)
            {
                SetStatus(status);
            }
        }

        internal void Collect(EnergyCore core)
        {
            if (completed || carriedCore != null)
            {
                return;
            }

            carriedCore = core;
            core.gameObject.SetActive(false);
            SetStatus("Inti Energi didapat. Bawa ke gerbang.");
        }

        internal void ReachGate()
        {
            if (completed)
            {
                return;
            }

            if (carriedCore == null)
            {
                SetStatus("Ambil Inti Energi dulu.");
                return;
            }

            completed = true;
            GetComponent<IslesBallController>().enabled = false;
            forms.enabled = false;
            Rigidbody body = GetComponent<Rigidbody>();
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            SetStatus("Gerbang terbuka. Elemental Isles selesai!");
        }

        private void OnRespawned(IslesCheckpoint checkpoint)
        {
            if (completed || carriedCore == null)
            {
                return;
            }

            EnergyCore lostCore = carriedCore;
            carriedCore = null;
            lostCore.gameObject.SetActive(true);
            SetStatus("Inti Energi kembali ke tempat asal.");
        }

        private void SetStatus(string message)
        {
            status = message;
            hintUntil = 0f;
            if (statusText != null)
            {
                statusText.text = message;
            }
        }

        private void ShowBlockedHint()
        {
            if (statusText != null && !completed)
            {
                statusText.text = "Ruang terlalu sempit untuk berubah.";
                hintUntil = ElapsedSeconds + 2f;
            }
        }
    }
}
