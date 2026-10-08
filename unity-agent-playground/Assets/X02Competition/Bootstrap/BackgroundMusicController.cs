using System;
using UnityEngine;

namespace X02Competition.Bootstrap
{
    /// <summary>Loops the lounge music with independent volume and a reversible day/night crossfade.</summary>
    public sealed class BackgroundMusicController : MonoBehaviour
    {
        public const string VolumePreference = "X2.Music.Volume";
        public const string MutePreference = "X2.Music.Muted";
        public const string LastVolumePreference = "X2.Music.LastAudibleVolume";
        const float DefaultVolume = 0.25f;
        const float FadeSeconds = 0.8f;
        public float Volume { get; private set; }
        public bool IsMuted => _muted || Volume <= 0f;
        public AudioClip SelectedClip => _mode.IsNight ? _night.clip : _day.clip;
        public bool IsTransitioning => !Mathf.Approximately(_blend, _mode.IsNight ? 1f : 0f);
        DayNightController _mode;
        AudioSource _day, _night;
        GameObject _sources;
        float _blend, _lastAudibleVolume = DefaultVolume;
        bool _muted;

        public void Initialize(DayNightController mode, AudioClip day, AudioClip night)
        {
            if (_mode != null) return;
            if (mode == null || day == null || night == null)
                throw new ArgumentException("Background music requires a day/night controller and both clips.");
            _mode = mode;
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, DefaultVolume));
            _lastAudibleVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(LastVolumePreference, DefaultVolume));
            if (_lastAudibleVolume <= 0f) _lastAudibleVolume = DefaultVolume;
            if (Volume > 0) _lastAudibleVolume = Volume;
            _muted = PlayerPrefs.GetInt(MutePreference, 0) == 1;
            _blend = mode.IsNight ? 1f : 0f;
            _sources = new GameObject("Lounge background music");
            _sources.transform.SetParent(transform, false);
            _day = CreateSource("Day music", day);
            _night = CreateSource("Night music", night);
            ApplyVolume();
            _mode.ModeChanged += OnModeChanged;
            Debug.Log("[BackgroundMusic] initialized: day=" + day.name + ", night=" + night.name +
                ", volume=" + Volume + ", muted=" + IsMuted);
        }

        AudioSource CreateSource(string label, AudioClip clip)
        {
            var owner = new GameObject(label);
            owner.transform.SetParent(_sources.transform, false);
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = clip;
            if (isActiveAndEnabled) source.Play();
            return source;
        }

        void OnModeChanged(bool night)
        {
            if (!isActiveAndEnabled) return;
            ApplyVolume();
            Resume(night ? _night : _day);
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        void Advance(float seconds)
        {
            if (_mode == null || !IsTransitioning) return;
            _blend = Mathf.MoveTowards(_blend, _mode.IsNight ? 1f : 0f,
                Mathf.Max(0f, seconds) / FadeSeconds);
            ApplyVolume();
        }

        public void SetVolume(float volume)
        {
            if (float.IsNaN(volume) || float.IsInfinity(volume)) return;
            Volume = Mathf.Clamp01(volume);
            if (Volume > 0f)
            {
                _lastAudibleVolume = Volume;
                _muted = false;
            }
            StorePreferences();
            ApplyVolume();
        }

        public void ToggleMute()
        {
            if (IsMuted)
            {
                _muted = false;
                if (Volume <= 0f) Volume = _lastAudibleVolume;
            }
            else _muted = true;
            StorePreferences();
            PlayerPrefs.Save();
            ApplyVolume();
        }

        void ApplyVolume()
        {
            _day.volume = Volume * (1f - _blend);
            _night.volume = Volume * _blend;
            _day.mute = _night.mute = IsMuted;
            if (_blend == 0f && !_mode.IsNight) _night.Pause();
            if (_blend == 1f && _mode.IsNight) _day.Pause();
        }

        void StorePreferences()
        {
            PlayerPrefs.SetFloat(VolumePreference, Volume);
            PlayerPrefs.SetInt(MutePreference, _muted ? 1 : 0);
            PlayerPrefs.SetFloat(LastVolumePreference, _lastAudibleVolume);
        }

        public void CommitPreferences()
        {
            if (_mode == null) return;
            StorePreferences();
            PlayerPrefs.Save();
        }

        static void Resume(AudioSource source)
        {
            source.UnPause();
            if (!source.isPlaying) source.Play();
        }

        void OnEnable()
        {
            if (_mode == null) return;
            if (_blend < 1f || !_mode.IsNight) Resume(_day);
            if (_blend > 0f || _mode.IsNight) Resume(_night);
        }

        void OnDisable()
        {
            if (_mode == null) return;
            _day.Pause();
            _night.Pause();
            CommitPreferences();
        }

        void OnDestroy()
        {
            if (_mode != null) _mode.ModeChanged -= OnModeChanged;
            if (_sources == null) return;
            if (Application.isPlaying) Destroy(_sources);
            else DestroyImmediate(_sources);
        }
    }
}
