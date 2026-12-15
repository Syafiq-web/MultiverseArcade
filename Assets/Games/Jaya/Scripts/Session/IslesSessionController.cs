using MultiverseArcade.Core;
using TMPro;
using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(IslesRespawn), typeof(IslesBallController), typeof(ElementFormController))]
    public sealed class IslesSessionController : MonoBehaviour
    {
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private IslesResultPanel resultPanel;

        private IslesRespawn respawn;
        private ElementFormController forms;
        private EnergyCore carriedCore;
        private bool isPaused;
        private bool runStopped;
        private string status;
        private float hintUntil;

        internal bool HasCore => carriedCore != null;
        internal bool IsCompleted { get; private set; }
        // Satu sumber durasi untuk HUD, panel hasil, dan laporan GameResult ke Nexus.
        internal float ElapsedSeconds { get; private set; }
        private bool IsPlaying => !runStopped && !isPaused && Time.timeScale > 0f;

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
            if (!IsPlaying)
            {
                return;
            }

            // deltaTime mengikuti laju waktu Unity. hintUntil di bawah hanya untuk masa tampil petunjuk.
            ElapsedSeconds += Time.deltaTime;
            if (hintUntil > 0f && ElapsedSeconds >= hintUntil)
            {
                SetStatus(status);
            }
        }

        internal void SetPaused(bool paused) => isPaused = paused;

        internal void StopRun()
        {
            runStopped = true;
            StopAllCoroutines();
        }

        // Simpan objek inti agar bisa diaktifkan lagi di tempat asal ketika pemain respawn.
        internal void Collect(EnergyCore core)
        {
            if (!IsPlaying || carriedCore != null)
            {
                return;
            }

            carriedCore = core;
            core.gameObject.SetActive(false);
            SetStatus("Inti Energi didapat. Bawa ke gerbang.");
        }

        internal void ReachGate()
        {
            if (!IsPlaying)
            {
                return;
            }

            if (carriedCore == null)
            {
                SetStatus("Ambil Inti Energi dulu.");
                return;
            }

            // Hentikan ronde sebelum menampilkan panel dan mengirim hasil agar sentuhan berikutnya diabaikan.
            IsCompleted = true;
            StopRun();
            GetComponent<IslesBallController>().enabled = false;
            forms.enabled = false;
            Rigidbody body = GetComponent<Rigidbody>();
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            SetStatus("Gerbang terbuka. Elemental Isles selesai!");
            if (resultPanel != null)
            {
                resultPanel.Show(ElapsedSeconds);
            }

            // Hub menerima fakta pertandingan; penghitungan Shards dan Sigil tetap milik Nexus.
            EventBus.RaiseGameResult(new GameResult
            {
                gameId = IslesGameEntry.Id,
                // Nexus mengurutkan skor tertinggi, jadi waktu yang lebih singkat mendapat skor lebih tinggi.
                score = Mathf.Max(1, 1000 - Mathf.CeilToInt(ElapsedSeconds)),
                hasWinState = true,
                won = true,
                completed = true,
                durationSec = ElapsedSeconds
            });
        }

        // Respawn mengembalikan Inti jika sedang dibawa, tanpa mereset durasi ronde.
        private void OnRespawned(IslesCheckpoint checkpoint)
        {
            if (!IsPlaying || carriedCore == null)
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
            if (statusText != null && IsPlaying)
            {
                statusText.text = "Ruang terlalu sempit untuk berubah.";
                // Angka 2 menentukan lama petunjuk, bukan laju timer.
                hintUntil = ElapsedSeconds + 2f;
            }
        }
    }
}
