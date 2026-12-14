using MultiverseArcade.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Terminal hub (GDD v3.0 bagian 2.1): Settings, Credits, Lanjut, Keluar. Menggantikan menu Esc sementara M2
    /// dan tombol Settings/Credits/Quit dari MainMenu lama.
    /// </summary>
    public class TerminalUI : MonoBehaviour
    {
        public enum Tab { Settings, Credits }

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Button _settingsTab;
        [SerializeField] private Button _creditsTab;
        [SerializeField] private GameObject _settingsPage;
        [SerializeField] private GameObject _creditsPage;
        [SerializeField] private Slider _master;
        [SerializeField] private Slider _music;
        [SerializeField] private Slider _sfx;
        [SerializeField] private Button _quality;
        [SerializeField] private TextMeshProUGUI _qualityLabel;
        [SerializeField] private Button _resume;
        [SerializeField] private Button _quit;

        private bool _dirty;
        private bool _binding;

        public bool IsOpen { get; private set; }
        public Tab CurrentTab { get; private set; }

        public void Configure(CanvasGroup group, Button settingsTab, Button creditsTab, GameObject settingsPage, GameObject creditsPage,
            Slider master, Slider music, Slider sfx, Button quality, TextMeshProUGUI qualityLabel, Button resume, Button quit)
        {
            _group = group;
            _settingsTab = settingsTab;
            _creditsTab = creditsTab;
            _settingsPage = settingsPage;
            _creditsPage = creditsPage;
            _master = master;
            _music = music;
            _sfx = sfx;
            _quality = quality;
            _qualityLabel = qualityLabel;
            _resume = resume;
            _quit = quit;
        }

        private void Awake()
        {
            _settingsTab.onClick.AddListener(() => ShowTab(Tab.Settings));
            _creditsTab.onClick.AddListener(() => ShowTab(Tab.Credits));
            _resume.onClick.AddListener(() => SetOpen(false));
            _quit.onClick.AddListener(Quit);
            _quality.onClick.AddListener(CycleQuality);

            // Simpan ke disk saat panel ditutup, bukan di setiap event drag slider.
            _master.onValueChanged.AddListener(v => { if (_binding) return; SettingsManager.Instance?.SetMasterVolume(v, false); _dirty = true; });
            _music.onValueChanged.AddListener(v => { if (_binding) return; SettingsManager.Instance?.SetMusicVolume(v, false); _dirty = true; });
            _sfx.onValueChanged.AddListener(v => { if (_binding) return; SettingsManager.Instance?.SetSFXVolume(v, false); _dirty = true; });
            SetOpenInstant(false);
        }

        public void SetOpen(bool open, Tab tab = Tab.Settings)
        {
            if (open != IsOpen) NexusSfx.Play(open ? NexusCue.PanelOpen : NexusCue.PanelClose);
            if (open) { LoadValues(); ShowTab(tab); }
            else if (_dirty && SaveManager.Instance != null) { SaveManager.Instance.Save(); _dirty = false; }
            IsOpen = open;
            _group.interactable = open;
            _group.blocksRaycasts = open;
        }

        private void SetOpenInstant(bool open)
        {
            SetOpen(open);
            _group.alpha = open ? 1f : 0f;
        }

        public void ShowTab(Tab tab)
        {
            CurrentTab = tab;
            _settingsPage.SetActive(tab == Tab.Settings);
            _creditsPage.SetActive(tab == Tab.Credits);
            Highlight(_settingsTab, tab == Tab.Settings);
            Highlight(_creditsTab, tab == Tab.Credits);
        }

        // ColorTint mengalikan warna Image; tab aktif cukup memakai warna normal yang lebih terang.
        private static void Highlight(Button button, bool active)
        {
            var c = button.colors;
            c.normalColor = active ? new Color(0.35f, 0.29f, 0.17f) : new Color(0.165f, 0.137f, 0.22f);
            c.selectedColor = c.normalColor;
            button.colors = c;
        }

        private void LoadValues()
        {
            var s = SettingsManager.Instance;
            _binding = true;
            _master.value = s != null ? s.MasterVolume : 0.8f;
            _music.value = s != null ? s.MusicVolume : 0.7f;
            _sfx.value = s != null ? s.SFXVolume : 0.9f;
            _binding = false;
            WriteQuality();
        }

        private void CycleQuality()
        {
            var s = SettingsManager.Instance;
            if (s == null) return;
            int next = (s.GraphicQuality + 1) % Mathf.Max(1, QualitySettings.names.Length);
            s.SetGraphicQuality(next, false);
            _dirty = true;
            WriteQuality();
        }

        private void WriteQuality()
        {
            int q = SettingsManager.Instance != null ? SettingsManager.Instance.GraphicQuality : QualitySettings.GetQualityLevel();
            string name = q >= 0 && q < QualitySettings.names.Length ? QualitySettings.names[q] : q.ToString();
            _qualityLabel.text = $"Kualitas grafis  <color=#E8C77A>{name}</color>";
        }

        private void Quit()
        {
            if (_dirty && SaveManager.Instance != null) SaveManager.Instance.Save();
            if (GameManager.Instance != null) GameManager.Instance.QuitApplication();
            else Application.Quit();
        }

        private void Update()
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, IsOpen ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            // Group = scrim layar penuh; yang membesar hanya kartu (anak pertama).
            float sc = Mathf.Lerp(0.95f, 1f, _group.alpha);
            (_group.transform.childCount > 0 ? _group.transform.GetChild(0) : _group.transform).localScale = new Vector3(sc, sc, 1f);
        }
    }
}
