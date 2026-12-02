using TMPro;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>HUD hub: saldo Shards, prompt interaksi, dan toast singkat.</summary>
    public class NexusHUD : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _shards;
        [SerializeField] private CanvasGroup _promptGroup;
        [SerializeField] private TextMeshProUGUI _prompt;
        [SerializeField] private CanvasGroup _toastGroup;
        [SerializeField] private TextMeshProUGUI _toast;

        private float _promptTarget;
        private float _toastUntil;
        private int _shownShards;
        private int _targetShards;
        private float _shardTick;
        private float _punch;

        public RectTransform ShardsTarget => _shards != null ? _shards.rectTransform : null;

        /// <summary>Denyut skala counter Shards saat partikel hadiah tiba.</summary>
        public void Punch() => _punch = 1f;

        public void Configure(TextMeshProUGUI shards, CanvasGroup promptGroup, TextMeshProUGUI prompt,
            CanvasGroup toastGroup, TextMeshProUGUI toast)
        {
            _shards = shards;
            _promptGroup = promptGroup;
            _prompt = prompt;
            _toastGroup = toastGroup;
            _toast = toast;
        }

        /// <summary>animateFrom &lt; value: angka dihitung naik, memberi rasa "dapat hadiah".</summary>
        public void SetShards(int value, int animateFrom = -1)
        {
            _targetShards = value;
            _shownShards = animateFrom >= 0 ? animateFrom : value;
            WriteShards();
        }

        public void SetPrompt(string text)
        {
            _promptTarget = string.IsNullOrEmpty(text) ? 0f : 1f;
            if (!string.IsNullOrEmpty(text) && _prompt != null) _prompt.text = text;
        }

        public void ShowToast(string text, float seconds = 3f)
        {
            if (_toast != null) _toast.text = text;
            _toastUntil = Time.unscaledTime + seconds;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_promptGroup != null)
                _promptGroup.alpha = Mathf.MoveTowards(_promptGroup.alpha, _promptTarget, dt * 8f);
            if (_toastGroup != null)
                _toastGroup.alpha = Mathf.MoveTowards(_toastGroup.alpha, Time.unscaledTime < _toastUntil ? 1f : 0f, dt * 3f);

            if (_shards != null)
            {
                _punch = Mathf.MoveTowards(_punch, 0f, dt * 5f);
                float s = 1f + _punch * _punch * 0.18f;
                _shards.rectTransform.localScale = new Vector3(s, s, 1f);
            }

            if (_shownShards != _targetShards)
            {
                _shardTick += dt;
                if (_shardTick >= 0.03f)
                {
                    _shardTick = 0f;
                    // Tiap tick menutup ~12% selisih: cepat di awal, melambat di akhir (ease-out).
                    int step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(_targetShards - _shownShards) * 0.12f));
                    _shownShards = (int)Mathf.MoveTowards(_shownShards, _targetShards, step);
                    WriteShards();
                }
            }
        }

        private void WriteShards()
        {
            if (_shards != null) _shards.text = $"<color=#E8C77A>Shards</color>  {_shownShards}";
        }
    }
}
