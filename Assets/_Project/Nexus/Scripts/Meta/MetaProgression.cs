using System;
using System.Collections.Generic;
using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Nexus.Meta
{
    /// <summary>
    /// Penghubung EventBus.OnGameResult ke MetaLedger + SaveManager.
    /// Dipasang di Bootstrap (_GLOBAL_MANAGERS) agar hadiah tercatat dari game mana pun.
    /// </summary>
    public class MetaProgression : MonoBehaviour
    {
        public static MetaProgression Instance { get; private set; }

        /// <summary>Dipicu setelah hadiah tersimpan. Return Sequence berlangganan ke sini.</summary>
        public static event Action<RewardReceipt> OnRewardGranted;

        /// <summary>Hadiah terakhir yang belum ditampilkan di Nexus. Dikosongkan lewat ConsumePendingReceipt.</summary>
        public RewardReceipt? PendingReceipt { get; private set; }

        private readonly List<string> _enabledIds = new List<string>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable() => EventBus.OnGameResult += HandleGameResult;
        private void OnDisable() => EventBus.OnGameResult -= HandleGameResult;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public string GetResonatingGameId(DateTime today)
        {
            var registry = GameManager.Instance != null ? GameManager.Instance.Registry : null;
            _enabledIds.Clear();
            if (registry != null && registry.games != null)
                foreach (var g in registry.games)
                    if (g != null && g.isEnabled) _enabledIds.Add(g.id);
            return ResonanceService.Pick(today, _enabledIds);
        }

        public RewardReceipt? ConsumePendingReceipt()
        {
            var receipt = PendingReceipt;
            PendingReceipt = null;
            return receipt;
        }

        private void HandleGameResult(GameResult result)
        {
            var save = SaveManager.Instance;
            if (save == null || string.IsNullOrEmpty(result.gameId))
            {
                Debug.LogWarning("[MetaProgression] GameResult diabaikan: SaveManager belum siap atau gameId kosong.");
                return;
            }

            var registry = GameManager.Instance != null ? GameManager.Instance.Registry : null;
            GameInfo info = registry != null ? registry.GetGame(result.gameId) : null;
            if (info == null)
                Debug.LogWarning($"[MetaProgression] GameInfo '{result.gameId}' tidak ditemukan; Sigil tidak dihitung.");

            DateTime today = DateTime.Now.Date;
            RewardReceipt receipt = MetaLedger.Apply(save.Data, result, info != null ? info.sigilThresholds : null,
                GetResonatingGameId(today), today);

            // SetHighScore memanggil Save() bila skor baru lebih tinggi; Save() ulang di bawah menjamin Shards tersimpan.
            save.Data.RecordScore(result.gameId, result.score, ResonanceService.DateKey(today));
            save.SetHighScore(result.gameId, result.score);
            save.Save();

            PendingReceipt = receipt;
            OnRewardGranted?.Invoke(receipt);
            Debug.Log($"[MetaProgression] {result.gameId}: +{receipt.breakdown.total} Shards (total {receipt.shardsAfter}), " +
                      $"Sigil {receipt.sigilBefore}->{receipt.sigilAfter}, Restorasi {receipt.restorationBefore}->{receipt.restorationAfter}.");
        }
    }
}
