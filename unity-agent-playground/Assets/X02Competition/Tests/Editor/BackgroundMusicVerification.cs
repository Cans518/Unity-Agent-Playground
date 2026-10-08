#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using X02Competition.Bootstrap;

/// <summary>Verifies the saved clips and real playback, crossfades, volume and mute lifecycle.</summary>
[InitializeOnLoad]
public static class BackgroundMusicVerification
{
    const string Pending = "X2.BackgroundMusicVerification.Pending";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static CompetitionLauncher _launcher;
    static BackgroundMusicController _music;
    static AudioSource _day, _night;
    static double _deadline, _phaseStart;
    static int _phase;
    static bool _finished;

    static BackgroundMusicVerification()
    {
        if (SessionState.GetBool(Pending, false)) EditorApplication.update += Tick;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate batch editor.");
        // Decoded durations, verified with ffmpeg; the VBR container estimate for sun.mp3 is longer.
        CheckClip("Assets/Audio/sun.mp3", 182.784f);
        CheckClip("Assets/Audio/moon.mp3", 199.981f);
        Require(Resources.Load<Texture2D>("Workbench/volume-2") != null &&
            Resources.Load<Texture2D>("Workbench/volume-x") != null, "Lucide volume/mute textures are missing.");
        foreach (var key in new[] { DayNightController.PreferenceKey,
            BackgroundMusicController.VolumePreference, BackgroundMusicController.MutePreference,
            BackgroundMusicController.LastVolumePreference })
        {
            SessionState.SetBool(Pending + key + ".exists", PlayerPrefs.HasKey(key));
            SessionState.SetFloat(Pending + key + ".value", PlayerPrefs.GetFloat(key));
            SessionState.SetInt(Pending + key + ".int", PlayerPrefs.GetInt(key));
        }
        PlayerPrefs.SetInt(DayNightController.PreferenceKey, 0);
        PlayerPrefs.SetFloat(BackgroundMusicController.VolumePreference, 0.35f);
        PlayerPrefs.SetInt(BackgroundMusicController.MutePreference, 0);
        EditorSceneManager.OpenScene("Assets/X02Competition/Scenes/scene.unity");
        var launcher = UnityEngine.Object.FindObjectOfType<CompetitionLauncher>();
        Require(launcher != null, "Saved scene has no launcher.");
        launcher.Port = 0;
        launcher.AutoBeginInput = false;
        launcher.Mode = CompetitionLauncher.InputMode.TestClip;
        SessionState.SetBool(Pending, true);
        SessionState.SetFloat(Pending + ".deadline", (float)EditorApplication.timeSinceStartup + 60f);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void CheckClip(string path, float duration)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Debug.Log("BACKGROUND_MUSIC_CLIP: " + path + (clip == null ? " missing" :
            " channels=" + clip.channels + " length=" + clip.length + " load=" + clip.loadState));
        Require(clip != null && clip.channels == 2 && clip.frequency == 48000 &&
            Mathf.Abs(clip.length - duration) < 0.05f,
            "Missing or invalid stereo music: " + path);
        Require(clip.loadType == AudioClipLoadType.Streaming, "Long music must stream: " + path);
    }

    static void Tick()
    {
        if (_finished || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (_music == null)
            {
                Require(EditorApplication.timeSinceStartup < SessionState.GetFloat(Pending + ".deadline", 0),
                    "Playback initialization timed out.");
                _launcher = UnityEngine.Object.FindObjectOfType<CompetitionLauncher>();
                if (_launcher == null || _launcher.Music == null) return;
                _music = _launcher.Music;
                _day = Source("_day");
                _night = Source("_night");
                _deadline = EditorApplication.timeSinceStartup + 30;
                _phaseStart = EditorApplication.timeSinceStartup;
            }
            Require(EditorApplication.timeSinceStartup < _deadline, "Playback verification timed out.");
            if (EditorApplication.timeSinceStartup - _phaseStart < 0.7) return;
            if (_phase == 0)
            {
                Require(_music.SelectedClip == _day.clip && _day.isPlaying && _day.time > 0,
                    "Day music did not actually play.");
                Require(_day.loop && _night.loop && _day.spatialBlend == 0 && _night.spatialBlend == 0,
                    "Music is not a two-dimensional loop.");
                Require(!_night.isPlaying && Mathf.Approximately(_day.volume, 0.35f),
                    "Initial music mix is incorrect.");
                _launcher.DayNight.SetNight(true);
                Advance(0.2f);
                Require(_music.IsTransitioning && _day.volume > 0 && _night.volume > 0 &&
                    Mathf.Abs(_day.volume + _night.volume - _music.Volume) < 0.0001f,
                    "Day/night music did not crossfade.");
                _launcher.DayNight.SetNight(false);
                Advance(0.1f);
                _launcher.DayNight.SetNight(true);
                Advance(1f);
                Require(_music.SelectedClip == _night.clip && !_music.IsTransitioning && !_day.isPlaying,
                    "Rapid music reversal lost the latest night selection.");
                _phase = 1;
                _phaseStart = EditorApplication.timeSinceStartup;
                return;
            }
            Require(_night.isPlaying && _night.time > 0, "Night music did not actually play.");
            var tts = _launcher.Runtime.Tts.Source;
            var ttsVolume = tts.volume;
            var ttsMute = tts.mute;
            var listenerVolume = AudioListener.volume;
            _music.ToggleMute();
            Require(_music.IsMuted && _day.mute && _night.mute, "Speaker click did not mute music.");
            _music.ToggleMute();
            Require(!_music.IsMuted && Mathf.Approximately(_music.Volume, 0.35f),
                "Speaker click did not restore the previous music volume.");
            _music.SetVolume(0.6f);
            Require(Mathf.Approximately(_night.volume, 0.6f), "Slider did not set the music volume.");
            _music.SetVolume(0f);
            Require(_music.IsMuted, "Zero volume did not report silence.");
            var zeroOwner = new GameObject("Zero-volume restore verification");
            try
            {
                var zero = zeroOwner.AddComponent<BackgroundMusicController>();
                zero.enabled = false;
                zero.Initialize(_launcher.DayNight, _day.clip, _night.clip);
                foreach (var source in zeroOwner.GetComponentsInChildren<AudioSource>())
                    Require(!source.isPlaying, "Disabled initialization started music.");
                zero.ToggleMute();
                Require(Mathf.Approximately(zero.Volume, 0.6f), "Restart from zero lost the last audible volume.");
                zero.enabled = true;
                zero.enabled = false;
                foreach (var source in zeroOwner.GetComponentsInChildren<AudioSource>())
                    Require(!source.isPlaying, "Disabled music continued playing.");
            }
            finally { UnityEngine.Object.DestroyImmediate(zeroOwner); }
            _music.ToggleMute();
            Require(!_music.IsMuted && Mathf.Approximately(_music.Volume, 0.6f),
                "Playing from zero volume did not restore the last audible level.");
            _music.ToggleMute();
            _launcher.DayNight.SetNight(false);
            Advance(1f);
            Require(_music.IsMuted && _day.mute && _night.mute, "Mode switch lost music mute.");
            Require(tts.volume == ttsVolume && tts.mute == ttsMute && AudioListener.volume == listenerVolume,
                "Music controls changed speech or global output.");
            var restoredOwner = new GameObject("Restored music verification");
            try
            {
                var restored = restoredOwner.AddComponent<BackgroundMusicController>();
                restored.Initialize(_launcher.DayNight, _day.clip, _night.clip);
                Require(restored.IsMuted && Mathf.Approximately(restored.Volume, 0.6f),
                    "Saved volume/mute were not restored.");
            }
            finally { UnityEngine.Object.DestroyImmediate(restoredOwner); }
            DesktopWindowVerification.Run();
            Debug.Log("BACKGROUND_MUSIC_VERIFICATION_PASSED: saved stereo streams, actual day/night playback, " +
                "crossfade/reversal, slider/zero-volume restore, mute persistence and isolated speech output.");
            Finish(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish(1);
        }
    }

    static AudioSource Source(string field) =>
        (AudioSource)typeof(BackgroundMusicController).GetField(field, Private).GetValue(_music);

    static void Advance(float seconds) =>
        typeof(BackgroundMusicController).GetMethod("Advance", Private).Invoke(_music, new object[] { seconds });

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("Background music verification: " + message);
    }

    static void Finish(int code)
    {
        _finished = true;
        EditorApplication.update -= Tick;
        SessionState.SetBool(Pending, false);
        if (_music != null) UnityEngine.Object.DestroyImmediate(_music);
        foreach (var key in new[] { DayNightController.PreferenceKey,
            BackgroundMusicController.VolumePreference, BackgroundMusicController.MutePreference,
            BackgroundMusicController.LastVolumePreference })
        {
            if (!SessionState.GetBool(Pending + key + ".exists", false)) PlayerPrefs.DeleteKey(key);
            else if (key == BackgroundMusicController.VolumePreference || key == BackgroundMusicController.LastVolumePreference)
                PlayerPrefs.SetFloat(key, SessionState.GetFloat(Pending + key + ".value", 0));
            else PlayerPrefs.SetInt(key, SessionState.GetInt(Pending + key + ".int", 0));
        }
        PlayerPrefs.Save();
        _launcher?.Server?.Stop();
        if (Unity.MLAgents.Academy.IsInitialized) Unity.MLAgents.Academy.Instance.Dispose();
        Lightmapping.Cancel();
        EditorApplication.Exit(code);
    }
}
#endif
