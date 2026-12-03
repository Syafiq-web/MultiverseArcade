using System;
using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>Momen hub yang punya suara (GDD v3.0 bagian 6, audio).</summary>
    public enum NexusCue
    {
        PortalDive,
        Blink,
        ReturnLand,
        RewardOpen,
        ShardArrive,
        Purchase,
        PurchaseDenied,
        Equip,
        PanelOpen,
        PanelClose,
        QuickJumpOpen,
    }

    /// <summary>
    /// Titik tunggal SFX hub. Kode gameplay cukup memanggil <see cref="Play"/>; klip dan volume diisi builder.
    /// Diputar lewat AudioManager agar mengikuti volume SFX dan Master di Settings.
    /// Bila instance atau klip belum ada, pemanggilan diam tanpa error.
    /// </summary>
    public class NexusSfx : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public NexusCue cue;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

        private static NexusSfx s_instance;

        public void Configure(Entry[] entries) => _entries = entries ?? Array.Empty<Entry>();

        private void Awake() => s_instance = this;

        private void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
        }

        public static void Play(NexusCue cue)
        {
            if (s_instance == null || AudioManager.Instance == null) return;
            foreach (var e in s_instance._entries)
            {
                if (e.cue != cue || e.clip == null) continue;
                AudioManager.Instance.PlaySFX(e.clip, e.volume <= 0f ? 1f : e.volume);
                return;
            }
        }
    }
}
