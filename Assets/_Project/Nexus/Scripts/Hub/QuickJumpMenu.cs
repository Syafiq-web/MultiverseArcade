using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Quick Jump (GDD v3.0 bagian 3.3): Tab membuka 5 tombol portal dalam formasi lingkaran.
    /// Klik atau angka 1-5 langsung masuk portal.
    /// </summary>
    public class QuickJumpMenu : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Button[] _buttons;
        [SerializeField] private TextMeshProUGUI[] _labels;

        private Portal[] _portals;
        private Action<Portal> _onPick;

        public bool IsOpen { get; private set; }

        public void Configure(CanvasGroup group, Button[] buttons, TextMeshProUGUI[] labels)
        {
            _group = group;
            _buttons = buttons;
            _labels = labels;
        }

        public void Bind(Portal[] portals, Action<Portal> onPick)
        {
            _portals = portals;
            _onPick = onPick;
            for (int i = 0; i < _buttons.Length; i++)
            {
                int index = i;
                _buttons[i].onClick.RemoveAllListeners();
                _buttons[i].onClick.AddListener(() => Pick(index));
            }
            SetOpen(false, instant: true);
        }

        public void SetOpen(bool open, bool instant = false)
        {
            if (!instant && open != IsOpen) NexusSfx.Play(open ? NexusCue.QuickJumpOpen : NexusCue.PanelClose);
            IsOpen = open;
            if (open) RefreshLabels();
            _group.interactable = open;
            _group.blocksRaycasts = open;
            if (instant) _group.alpha = open ? 1f : 0f;
        }

        private void Update()
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, IsOpen ? 1f : 0f, Time.unscaledDeltaTime * 10f);
            // Skala sedikit membesar saat muncul: terasa "terbuka", bukan sekadar menyala.
            float s = Mathf.Lerp(0.92f, 1f, _group.alpha);
            _group.transform.localScale = new Vector3(s, s, 1f);

            if (!IsOpen) return;
            for (int i = 0; i < _buttons.Length && i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) Pick(i);
        }

        private void RefreshLabels()
        {
            for (int i = 0; i < _buttons.Length; i++)
            {
                Portal p = _portals != null && i < _portals.Length ? _portals[i] : null;
                bool usable = p != null && p.CanEnter;
                _buttons[i].interactable = usable;
                if (i < _labels.Length && _labels[i] != null)
                {
                    string name = p != null && p.Info != null ? p.Info.displayName : "-";
                    string state = p == null ? "" : p.State == PortalState.Sealed ? "\n<size=70%><color=#8A8496>Sealed</color></size>"
                        : p.State == PortalState.Resonating ? "\n<size=70%><color=#E8C77A>Resonating</color></size>" : "";
                    _labels[i].text = $"<size=70%>{i + 1}</size>\n{name}{state}";
                }
            }
        }

        private void Pick(int index)
        {
            if (_portals == null || index >= _portals.Length) return;
            Portal p = _portals[index];
            if (p == null || !p.CanEnter) return;
            _onPick?.Invoke(p);
        }
    }
}
