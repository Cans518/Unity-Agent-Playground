using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace X02Competition.Bootstrap
{
    /// <summary>One day/night selection for the UI and the lounge's runtime lighting.</summary>
    public sealed class DayNightController : MonoBehaviour
    {
        public const string PreferenceKey = "X2.Workbench.Night";
        public bool IsNight { get; private set; }
        public event System.Action<bool> ModeChanged;
        public bool IsTransitioning => _initialized && !Mathf.Approximately(_blend, IsNight ? 1f : 0f);
        bool _initialized;
        float _blend;
        AmbientMode _ambientMode;
        Color _daySky, _dayEquator, _dayGround;
        float _dayReflection;
        Material _originalSky, _runtimeSky;
        Color _skyZenith, _skyHorizon, _skyGround;
        GameObject _nightLights;
        Light _roomLight, _readingLight;
        readonly List<DirectionalState> _directionals = new List<DirectionalState>();
        readonly List<SurfaceState> _surfaces = new List<SurfaceState>();

        struct DirectionalState
        {
            public Light Light;
            public Color DayColor, NightColor;
            public float DayIntensity, NightIntensity;
        }

        sealed class SurfaceState
        {
            public Renderer Renderer;
            public Material Original, Runtime;
            public Color DayColor, NightColor, DayEmission, NightEmission;
        }

        public void Initialize()
        {
            if (_initialized) return;
            _ambientMode = RenderSettings.ambientMode;
            _daySky = RenderSettings.ambientSkyColor;
            _dayEquator = RenderSettings.ambientEquatorColor;
            _dayGround = RenderSettings.ambientGroundColor;
            _dayReflection = RenderSettings.reflectionIntensity;
            _originalSky = RenderSettings.skybox;
            if (_originalSky != null && _originalSky.HasProperty("_Zenith") &&
                _originalSky.HasProperty("_Horizon") && _originalSky.HasProperty("_Ground"))
            {
                _runtimeSky = new Material(_originalSky) { name = "Workbench sky", hideFlags = HideFlags.DontSave };
                _skyZenith = _originalSky.GetColor("_Zenith");
                _skyHorizon = _originalSky.GetColor("_Horizon");
                _skyGround = _originalSky.GetColor("_Ground");
                RenderSettings.skybox = _runtimeSky;
            }
            foreach (var light in FindObjectsOfType<Light>())
            {
                bool sun = light == RenderSettings.sun;
                if (!sun && light.name != "Soft daylight fill") continue;
                _directionals.Add(new DirectionalState
                {
                    Light = light, DayColor = light.color, DayIntensity = light.intensity,
                    NightColor = sun ? new Color(0.48f, 0.62f, 0.94f) : new Color(0.51f, 0.65f, 0.85f),
                    NightIntensity = sun ? 0.12f : 0.07f
                });
            }
            var lounge = GameObject.Find("CareLounge");
            if (lounge != null) PrepareLounge(lounge.transform);
            _initialized = true;
            IsNight = PlayerPrefs.GetInt(PreferenceKey, 0) == 1;
            _blend = IsNight ? 1f : 0f;
            ApplyLighting(_blend);
            DesktopWindow.Instance?.SetNight(IsNight);
            DynamicGI.UpdateEnvironment();
            Debug.Log("[DayNight] mode=" + (IsNight ? "night" : "day") + " (restored)");
        }

        void PrepareLounge(Transform lounge)
        {
            _nightLights = new GameObject("Night interior lighting");
            _nightLights.transform.SetParent(transform, false);
            _roomLight = CreateLight("Warm room light", lounge.TransformPoint(new Vector3(0f, 2.7f, -1.2f)), 7f);
            foreach (var item in lounge.GetComponentsInChildren<Transform>())
            {
                if (item.name == "Reading lamp")
                    _readingLight = CreateLight("Reading lamp light", item.TransformPoint(new Vector3(0, 1.35f, 0)), 3.6f);
                if (item.name == "Garden sky")
                    CaptureSurface(item.GetComponent<Renderer>(), new Color(0.065f, 0.10f, 0.20f),
                        new Color(0.015f, 0.025f, 0.06f));
                if (item.name == "Linen shade")
                    CaptureSurface(item.GetComponent<Renderer>(), new Color(0.92f, 0.76f, 0.52f),
                        new Color(0.50f, 0.29f, 0.10f));
            }
        }

        Light CreateLight(string label, Vector3 position, float range)
        {
            var lamp = new GameObject(label);
            lamp.transform.SetParent(_nightLights.transform, false);
            lamp.transform.position = position;
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.79f, 0.54f);
            light.range = range;
            light.renderMode = LightRenderMode.ForcePixel;
            light.shadows = LightShadows.None;
            light.intensity = 0f;
            light.enabled = false;
            return light;
        }

        void CaptureSurface(Renderer renderer, Color nightColor, Color nightEmission)
        {
            if (renderer == null || renderer.sharedMaterial == null) return;
            var original = renderer.sharedMaterial;
            if (!original.HasProperty("_Color") || !original.HasProperty("_EmissionColor")) return;
            var runtime = new Material(original) { name = original.name + " (day/night)", hideFlags = HideFlags.DontSave };
            runtime.EnableKeyword("_EMISSION");
            renderer.sharedMaterial = runtime;
            _surfaces.Add(new SurfaceState
            {
                Renderer = renderer, Original = original, Runtime = runtime,
                DayColor = original.color, DayEmission = original.GetColor("_EmissionColor"),
                NightColor = nightColor, NightEmission = nightEmission
            });
        }

        public void SetNight(bool night)
        {
            if (!_initialized) Initialize();
            if (IsNight == night) return;
            IsNight = night;
            PlayerPrefs.SetInt(PreferenceKey, night ? 1 : 0);
            PlayerPrefs.Save();
            DesktopWindow.Instance?.SetNight(night);
            ModeChanged?.Invoke(night);
            Debug.Log("[DayNight] mode=" + (night ? "night" : "day"));
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        void Advance(float seconds)
        {
            if (!IsTransitioning) return;
            _blend = Mathf.MoveTowards(_blend, IsNight ? 1f : 0f, Mathf.Max(0f, seconds) / 0.35f);
            ApplyLighting(Mathf.SmoothStep(0f, 1f, _blend));
            if (!IsTransitioning) DynamicGI.UpdateEnvironment();
        }

        void ApplyLighting(float amount)
        {
            RenderSettings.ambientMode = amount == 0f ? _ambientMode : AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(_daySky, new Color(0.13f, 0.17f, 0.24f), amount);
            RenderSettings.ambientEquatorColor = Color.Lerp(_dayEquator, new Color(0.12f, 0.145f, 0.17f), amount);
            RenderSettings.ambientGroundColor = Color.Lerp(_dayGround, new Color(0.065f, 0.08f, 0.10f), amount);
            RenderSettings.reflectionIntensity = Mathf.Lerp(_dayReflection, 0.28f, amount);
            foreach (var state in _directionals)
            {
                if (state.Light == null) continue;
                state.Light.color = Color.Lerp(state.DayColor, state.NightColor, amount);
                state.Light.intensity = Mathf.Lerp(state.DayIntensity, state.NightIntensity, amount);
            }
            if (_runtimeSky != null)
            {
                _runtimeSky.SetColor("_Zenith", Color.Lerp(_skyZenith, new Color(0.015f, 0.025f, 0.065f), amount));
                _runtimeSky.SetColor("_Horizon", Color.Lerp(_skyHorizon, new Color(0.08f, 0.11f, 0.18f), amount));
                _runtimeSky.SetColor("_Ground", Color.Lerp(_skyGround, new Color(0.03f, 0.045f, 0.06f), amount));
            }
            foreach (var state in _surfaces)
            {
                state.Runtime.color = Color.Lerp(state.DayColor, state.NightColor, amount);
                state.Runtime.SetColor("_EmissionColor", Color.Lerp(state.DayEmission, state.NightEmission, amount));
            }
            if (_roomLight != null) { _roomLight.enabled = amount > 0; _roomLight.intensity = 2.2f * amount; }
            if (_readingLight != null) { _readingLight.enabled = amount > 0; _readingLight.intensity = 1.1f * amount; }
        }

        void OnDestroy()
        {
            if (!_initialized) return;
            ApplyLighting(0f);
            RenderSettings.ambientMode = _ambientMode;
            if (_runtimeSky != null && RenderSettings.skybox == _runtimeSky) RenderSettings.skybox = _originalSky;
            foreach (var state in _surfaces)
            {
                if (state.Renderer != null && state.Renderer.sharedMaterial == state.Runtime)
                    state.Renderer.sharedMaterial = state.Original;
                Release(state.Runtime);
            }
            Release(_runtimeSky);
            Release(_nightLights);
            _initialized = false;
        }

        static void Release(Object resource)
        {
            if (resource == null) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }
    }
}
