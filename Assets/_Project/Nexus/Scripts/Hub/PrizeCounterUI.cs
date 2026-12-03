using System;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Panel Prize Counter (GDD v3.0 bagian 4.5). Klik kartu: beli bila belum punya, pakai bila sudah punya,
    /// lepas bila sedang dipakai.
    /// </summary>
    public class PrizeCounterUI : MonoBehaviour
    {
        [Serializable]
        public struct Card
        {
            public Button button;
            public Image swatch;
            public Outline frame;
            public TextMeshProUGUI name;
            public TextMeshProUGUI status;
        }

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Card[] _cards;
        [SerializeField] private TextMeshProUGUI _balance;
        [SerializeField] private TextMeshProUGUI _message;

        private static readonly Color Gold = new Color(0.91f, 0.78f, 0.48f);
        private static readonly Color Muted = new Color(0.54f, 0.52f, 0.59f);
        private static readonly string[] CategoryNames = { "Warna", "Jejak", "Headgear" };

        private CosmeticCatalog _catalog;
        private Action _onChanged;
        private float _messageUntil;
        private float _pulse;

        public bool IsOpen { get; private set; }

        public void Configure(CanvasGroup group, Card[] cards, TextMeshProUGUI balance, TextMeshProUGUI message)
        {
            _group = group;
            _cards = cards;
            _balance = balance;
            _message = message;
        }

        /// <param name="onChanged">Dipanggil setelah beli/pakai: simpan save, terapkan penampilan, update HUD.</param>
        public void Bind(CosmeticCatalog catalog, Action onChanged)
        {
            _catalog = catalog;
            _onChanged = onChanged;
            for (int i = 0; i < _cards.Length; i++)
            {
                int index = i;
                _cards[i].button.onClick.RemoveAllListeners();
                _cards[i].button.onClick.AddListener(() => Activate(index));
            }
            SetOpen(false);
        }

        public void SetOpen(bool open)
        {
            if (open != IsOpen) NexusSfx.Play(open ? NexusCue.PanelOpen : NexusCue.PanelClose);
            IsOpen = open;
            _group.interactable = open;
            _group.blocksRaycasts = open;
            if (open)
            {
                _message.text = "";
                Refresh();
            }
        }

        /// <summary>Dipakai UI dan test: aksi kartu untuk item dengan id tertentu.</summary>
        public void Activate(string itemId)
        {
            if (_catalog == null) return;
            int index = _catalog.items.FindIndex(i => i != null && i.id == itemId);
            if (index >= 0) Activate(index);
        }

        private void Activate(int index)
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data == null || _catalog == null || index >= _catalog.items.Count) return;
            SO_Cosmetic item = _catalog.items[index];

            if (WalletService.IsEquipped(data, item))
            {
                WalletService.Unequip(data, item);
                NexusSfx.Play(NexusCue.Equip);
                Say($"{item.displayName} dilepas.");
            }
            else if (WalletService.IsOwned(data, item))
            {
                WalletService.Equip(data, _catalog, item);
                NexusSfx.Play(NexusCue.Equip);
                Say($"{item.displayName} dipakai.");
            }
            else
            {
                switch (WalletService.TryBuy(data, item))
                {
                    case PurchaseResult.Purchased:
                        WalletService.Equip(data, _catalog, item);
                        NexusSfx.Play(NexusCue.Purchase);
                        Say($"<color=#E8C77A>{item.displayName}</color> dibeli dan dipakai.");
                        break;
                    case PurchaseResult.NotEnoughShards:
                        NexusSfx.Play(NexusCue.PurchaseDenied);
                        Say($"Shards kurang {item.price - data.shards} lagi untuk {item.displayName}.");
                        return;
                    case PurchaseResult.NotForSale:
                        NexusSfx.Play(NexusCue.PurchaseDenied);
                        Say("Item eksklusif: kumpulkan 15 Sigil untuk membukanya.");
                        return;
                    default:
                        return;
                }
            }

            _onChanged?.Invoke();
            Refresh();
        }

        private void Refresh()
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int shards = data != null ? data.shards : 0;
            _balance.text = $"<color=#E8C77A>Shards</color>  {shards}";

            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                SO_Cosmetic item = _catalog != null && i < _catalog.items.Count ? _catalog.items[i] : null;
                card.button.gameObject.SetActive(item != null);
                if (item == null) continue;

                bool owned = WalletService.IsOwned(data, item);
                bool equipped = WalletService.IsEquipped(data, item);
                card.name.text = $"{item.displayName}\n<size=70%><color=#8A8496>{CategoryNames[(int)item.category]}</color></size>";
                card.swatch.color = item.color;
                // Outline emas = sedang dipakai; isi kartu tetap gelap agar swatch dan status terbaca.
                card.frame.enabled = equipped;
                card.frame.effectColor = Gold;

                if (equipped) card.status.text = "<color=#E8C77A>Dipakai</color>";
                else if (owned) card.status.text = "Dimiliki  <color=#8A8496>(klik untuk pakai)</color>";
                else if (item.exclusive) card.status.text = "<color=#8A8496>Eksklusif  15 Sigil</color>";
                else card.status.text = shards >= item.price
                    ? $"<color=#E8C77A>{item.price}</color> Shards"
                    : $"<color=#8A8496>{item.price} Shards</color>";
            }
        }

        private void Say(string text)
        {
            _message.text = text;
            _messageUntil = Time.unscaledTime + 3f;
            _pulse = 1f;
        }

        private void Update()
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, IsOpen ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            // Group = scrim layar penuh; yang membesar hanya kartu (anak pertama).
            float s = Mathf.Lerp(0.95f, 1f, _group.alpha);
            (_group.transform.childCount > 0 ? _group.transform.GetChild(0) : _group.transform).localScale = new Vector3(s, s, 1f);

            if (_message == null) return;
            _pulse = Mathf.MoveTowards(_pulse, 0f, Time.unscaledDeltaTime * 4f);
            float ms = 1f + _pulse * _pulse * 0.08f;
            _message.rectTransform.localScale = new Vector3(ms, ms, 1f);
            _message.alpha = Time.unscaledTime < _messageUntil ? 1f : Mathf.MoveTowards(_message.alpha, 0f, Time.unscaledDeltaTime * 2f);
        }
    }
}
