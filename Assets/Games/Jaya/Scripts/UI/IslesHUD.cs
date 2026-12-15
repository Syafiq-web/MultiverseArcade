using TMPro;
using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class IslesHUD : MonoBehaviour
    {
        [SerializeField] private ElementFormController forms;
        [SerializeField] private IslesSessionController session;
        // Referensi teks timer di tengah bawah. Posisi dan ukuran huruf diatur pada objek TMP di scene.
        [SerializeField] private TMP_Text timerText;

        private TMP_Text display;
        private (int seconds, ElementFormController.Form form, bool prism, bool core) displayed;

        private void Awake()
        {
            display = GetComponent<TextMeshProUGUI>();
            displayed.seconds = -1;
        }

        private void LateUpdate()
        {
            if (forms == null || session == null)
            {
                return;
            }

            // HUD membaca status dari pemain dan sesi; pemformatan detik tidak mengubah durasi asli.
            var next = (seconds: Mathf.FloorToInt(session.ElapsedSeconds),
                form: forms.CurrentForm, prism: forms.HasPrism, core: session.HasCore);
            if (timerText != null && next.seconds != displayed.seconds)
            {
                timerText.text = $"Waktu: {next.seconds / 60:00}:{next.seconds % 60:00}";
            }

            // Perbarui petunjuk kiri atas hanya saat bentuk, Prisma, atau Inti berubah.
            bool infoChanged = displayed.seconds < 0 || next.form != displayed.form ||
                               next.prism != displayed.prism || next.core != displayed.core;
            displayed = next;
            if (!infoChanged)
            {
                return;
            }

            string element = next.form switch
            {
                ElementFormController.Form.Fire => "Api - Bakar akar kering",
                ElementFormController.Form.Ice => "Es - Bekukan kolam",
                _ => "Normal - Lewati celah sempit"
            };
            string instructions = next.prism
                ? "Prisma aktif: tekan angka untuk berubah\n[1] Normal   [2] Api   [3] Es"
                : "Sentuh stasiun untuk mengubah bentuk.\nAmbil Prisma untuk membuka tombol 1-3.";
            string core = next.core ? "dibawa" : "belum dibawa";
            display.text = $"Elemen aktif: {element}\n{instructions}\nInti Energi: {core}";
        }
    }
}
