using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Menskalakan volume AudioSource dunia-nyata (mis. musik portal) sesuai pengaturan Master dan Music/SFX.
    /// </summary>
    public class SettingsScaledAudio : MonoBehaviour
    {
        public enum Channel { Music, Sfx }

        [SerializeField] private AudioSource _source;
        [SerializeField] private float _baseVolume = 1f;
        [SerializeField] private Channel _channel = Channel.Music;

        public void Configure(AudioSource source, float baseVolume, Channel channel)
        {
            _source = source;
            _baseVolume = Mathf.Clamp01(baseVolume);
            _channel = channel;
            ApplyVolume();
        }

        public void SetBaseVolume(float baseVolume)
        {
            _baseVolume = Mathf.Clamp01(baseVolume);
            ApplyVolume();
        }

        private void OnEnable()
        {
            EventBus.OnSettingsChanged += ApplyVolume;
            ApplyVolume();
        }

        private void OnDisable() => EventBus.OnSettingsChanged -= ApplyVolume;

        private void ApplyVolume()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null) return;

            var sm = SettingsManager.Instance;
            float scale = sm == null ? 1f : sm.MasterVolume * (_channel == Channel.Music ? sm.MusicVolume : sm.SFXVolume);
            _source.volume = Mathf.Clamp01(_baseVolume) * scale;
        }
    }
}
