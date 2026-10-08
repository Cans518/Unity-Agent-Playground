using UnityEngine;

namespace X02Competition.Bootstrap
{
    /// <summary>Four views with bounds-based framing, independent of robot control.</summary>
    [DefaultExecutionOrder(300)]
    public sealed class RobotCameraRig : MonoBehaviour
    {
        public static readonly string[] ViewNames = { "全景观察", "正面跟随", "侧面跟随", "自由环绕" };
        public int ViewIndex { get; private set; } = 1;
        public Camera ActiveCamera => _cameras[ViewIndex];
        public Rect SafeFrame { get; private set; }
        public Bounds RobotBounds { get; private set; }
        public bool Ready => _target != null && ActiveCamera != null;

        readonly Camera[] _cameras = new Camera[4];
        readonly AudioListener[] _listeners = new AudioListener[4];
        Renderer[] _renderers;
        Transform _target;
        DebugHud _hud;
        Camera _original;
        AudioListener _originalListener;
        Behaviour _oldFollow;
        bool _oldFollowEnabled, _originalEnabled, _originalListenerEnabled;
        float _originalFar;
        Bounds _startBounds;
        Vector3 _focus;
        float _frontYaw, _orbitYaw, _orbitPitch = 18f, _zoom = 1f, _distance;
        bool _orbitDragging, _panDragging;
        Vector3 _panOffset;
        Vector2 _previousPointer;

        public void Initialize(Transform target, DebugHud hud)
        {
            if (_original != null || target == null) return;
            var source = Camera.main;
            if (source == null) { Debug.LogWarning("[CameraRig] 缺少 MainCamera，无法创建观察视角。"); return; }
            _target = target;
            _hud = hud;
            _renderers = target.GetComponentsInChildren<Renderer>(true);
            _original = source;
            _originalFar = source.farClipPlane;
            _originalEnabled = source.enabled;
            _startBounds = MeasureRobot();
            _focus = _startBounds.center;
            var facing = source.transform.position - _focus;
            _frontYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            _orbitYaw = _frontYaw - 35f;

            foreach (var behaviour in source.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().FullName == "Unity.MLAgentsExamples.CameraFollow")
                { _oldFollow = behaviour; _oldFollowEnabled = behaviour.enabled; behaviour.enabled = false; }

            // All four views use clones so the source keeps its automatic/custom
            // projection state intact, including after this rig is destroyed.
            _originalListener = source.GetComponent<AudioListener>();
            _originalListenerEnabled = _originalListener != null && _originalListener.enabled;
            source.enabled = false;
            if (_originalListener != null) _originalListener.enabled = false;
            for (var i = 0; i < _cameras.Length; i++)
            {
                var go = new GameObject("X2 Camera / " + ViewNames[i]);
                go.transform.SetParent(transform, false);
                go.tag = "MainCamera";
                var camera = go.AddComponent<Camera>();
                camera.CopyFrom(source);
                camera.enabled = false;
                // Preserve URP renderer settings without introducing an assembly dependency.
                foreach (var component in source.GetComponents<MonoBehaviour>())
                    if (component.GetType().Name == "UniversalAdditionalCameraData")
                        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(component), go.AddComponent(component.GetType()));
                _cameras[i] = camera;
                if (_originalListener != null) { _listeners[i] = go.AddComponent<AudioListener>(); _listeners[i].enabled = false; }
            }
            foreach (var camera in _cameras)
            {
                camera.orthographic = false;
                camera.fieldOfView = 48f;
                camera.nearClipPlane = 0.05f;
                camera.rect = new Rect(0, 0, 1, 1);
            }
            SetView(ViewIndex);
        }

        public void SetView(int index)
        {
            if (_original == null) return;
            ViewIndex = Mathf.Clamp(index, 0, _cameras.Length - 1);
            for (var i = 0; i < _cameras.Length; i++)
            {
                _cameras[i].enabled = i == ViewIndex;
                if (_listeners[i] != null) _listeners[i].enabled = i == ViewIndex && _originalListenerEnabled;
            }
            _focus = MeasureRobot().center;
            _zoom = 1f;
            _panOffset = Vector3.zero;
            _orbitYaw = _frontYaw - 35f;
            _orbitPitch = 18f;
            _distance = 0;
            _orbitDragging = false;
            _panDragging = false;
            ApplyViewport();
            UpdateFraming(0);
        }

        void Update()
        {
            if (!Ready) return;
            ApplyViewport();
            if (Input.GetKeyDown(KeyCode.C)) SetView((ViewIndex + 1) % _cameras.Length);
            if (Input.GetKeyDown(KeyCode.F2)) SetView(0);
            if (Input.GetKeyDown(KeyCode.F3)) SetView(1);
            if (Input.GetKeyDown(KeyCode.F4)) SetView(2);
            if (Input.GetKeyDown(KeyCode.F5)) SetView(3);
            if (Input.GetKeyDown(KeyCode.Home)) SetView(ViewIndex);
            Vector2 pointer = Input.mousePosition;
            var delta = pointer - _previousPointer;
            UpdateOrbitInput(pointer, Input.GetMouseButtonDown(1), Input.GetMouseButton(1),
                Input.GetMouseButtonDown(1) ? Vector2.zero : delta, Input.mouseScrollDelta.y);
            UpdatePanInput(pointer, Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(2),
                Input.GetMouseButton(0) || Input.GetMouseButton(2),
                Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(2) ? Vector2.zero : delta);
            _previousPointer = pointer;
        }

        void UpdateOrbitInput(Vector2 pointer, bool pressed, bool held, Vector2 delta, float scroll)
        {
            var pointerInside = IsPointerInScene(pointer);
            if (pressed && pointerInside)
            {
                if (ViewIndex != 3)
                {
                    // Enter orbit from the current view without jumping to its preset.
                    var angles = ActiveCamera.transform.eulerAngles;
                    var focus = _focus;
                    var pan = _panOffset;
                    var zoom = _zoom;
                    var distance = _distance;
                    SetView(3);
                    _orbitYaw = angles.y - 180f;
                    _orbitPitch = Mathf.DeltaAngle(0f, angles.x);
                    _focus = focus;
                    _panOffset = pan;
                    _zoom = zoom;
                    _distance = distance;
                }
                _orbitDragging = true;
            }
            if (!held || !pointerInside) _orbitDragging = false;
            if (!pointerInside) return;
            if (_orbitDragging)
            {
                _orbitYaw += delta.x * 0.25f;
                _orbitPitch = Mathf.Clamp(_orbitPitch - delta.y * 0.2f, -15f, 80f);
            }
            Zoom(scroll);
        }

        public void Zoom(float steps)
        {
            _zoom = Mathf.Clamp(_zoom * Mathf.Exp(-steps * 0.12f), 0.35f, 3f);
        }

        void UpdatePanInput(Vector2 pointer, bool pressed, bool held, Vector2 delta)
        {
            var inside = IsPointerInScene(pointer);
            if (pressed) _panDragging = inside;
            if (!held || !inside || _orbitDragging) _panDragging = false;
            if (!_panDragging) return;
            var camera = ActiveCamera;
            var unitsPerPixel = 2f * _distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f) /
                                Mathf.Max(1f, camera.pixelHeight);
            _panOffset -= (camera.transform.right * delta.x + camera.transform.up * delta.y) * unitsPerPixel;
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            _orbitDragging = _panDragging = false;
        }

        void LateUpdate()
        {
            if (!Ready) return;
            ApplyViewport();
            UpdateFraming(Time.unscaledDeltaTime);
        }

        public bool IsPointerInScene(Vector2 position) => Ready && ActiveCamera.pixelRect.Contains(position) &&
            (_hud == null || !_hud.isActiveAndEnabled || !_hud.IsPointerOverMusic(position));

        void ApplyViewport()
        {
            var viewport = _hud != null && _hud.isActiveAndEnabled ? _hud.SceneViewport : new Rect(0, 0, 1, 1);
            var aspect = Mathf.Max(1, Screen.width) * viewport.width / (Mathf.Max(1, Screen.height) * viewport.height);
            foreach (var camera in _cameras)
            {
                if (camera == null) continue;
                camera.rect = viewport;
                camera.aspect = aspect;
            }
        }

        Bounds MeasureRobot()
        {
            var bounds = new Bounds(_target.position + Vector3.up, new Vector3(1, 2, 1));
            var found = false;
            foreach (var renderer in _renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer is ParticleSystemRenderer || renderer is LineRenderer) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            bounds.Expand(0.12f);
            return bounds;
        }

        void UpdateFraming(float deltaTime)
        {
            var camera = ActiveCamera;
            RobotBounds = MeasureRobot();
            var framedBounds = RobotBounds;
            if (ViewIndex == 0) framedBounds.Encapsulate(_startBounds);
            var centre = framedBounds.center;
            var smoothing = 1f - Mathf.Exp(-5f * deltaTime);
            if (deltaTime <= 0 || Vector3.Distance(_focus, centre) > RobotBounds.size.magnitude * 4f)
                _focus = centre;
            else
            {
                // The robot may travel inside a small dead zone before the camera
                // pans. Ground parallax and a fixed world heading retain motion cues.
                var displacement = centre - _focus;
                var deadZone = ViewIndex == 0 ? 0 : Mathf.Max(0.15f, RobotBounds.size.y * 0.15f);
                var destination = centre - Vector3.ClampMagnitude(displacement, deadZone);
                destination.y = centre.y;
                _focus = Vector3.Lerp(_focus, destination, smoothing);
            }

            var yaw = ViewIndex == 0 ? _frontYaw - 40f : ViewIndex == 2 ? _frontYaw + 90f : ViewIndex == 3 ? _orbitYaw : _frontYaw;
            var pitch = ViewIndex == 0 ? 38f : ViewIndex == 2 ? 16f : ViewIndex == 3 ? _orbitPitch : 12f;
            var outward = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;
            var rotation = Quaternion.LookRotation(-outward, Vector3.up);
            camera.transform.rotation = rotation;
            // Framing is relative to the scene viewport; the workbench never covers it.
            SafeFrame = Rect.MinMaxRect(0.08f, 0.10f, 0.92f, 0.90f);
            var tanY = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            var tanX = tanY * camera.aspect;
            var l = (SafeFrame.xMin * 2 - 1) * tanX;
            var r = (SafeFrame.xMax * 2 - 1) * tanX;
            var b = (SafeFrame.yMin * 2 - 1) * tanY;
            var t = (SafeFrame.yMax * 2 - 1) * tanY;
            var midX = (l + r) * 0.5f;
            var midY = (b + t) * 0.5f;
            var inverse = Quaternion.Inverse(rotation);
            var required = Mathf.Max(2f, RobotBounds.size.y * (ViewIndex == 0 ? 3f : 2.1f));
            // Solve all eight bounds corners against the asymmetric safe frustum.
            // This also compensates immediately for walking, turns and episode resets.
            for (var i = 0; i < 8; i++)
            {
                var point = framedBounds.center + Vector3.Scale(framedBounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = inverse * (point - _focus);
                required = Mathf.Max(required, (l * p.z - p.x) / (midX - l), (p.x - r * p.z) / (r - midX));
                required = Mathf.Max(required, (b * p.z - p.y) / (midY - b), (p.y - t * p.z) / (t - midY));
                required = Mathf.Max(required, camera.nearClipPlane - p.z + 0.2f);
            }
            required = Mathf.Max(camera.nearClipPlane + 0.2f, required * _zoom);
            // Zoom out immediately for safety; only the return inward is smoothed.
            _distance = Mathf.Max(required, Mathf.Lerp(_distance, required, smoothing));
            camera.transform.position = _focus + _panOffset + outward * _distance -
                camera.transform.right * (midX * _distance) - camera.transform.up * (midY * _distance);
            camera.farClipPlane = Mathf.Max(_originalFar, _distance + framedBounds.size.magnitude + 100);
        }

        void OnDestroy()
        {
            for (var i = 0; i < _cameras.Length; i++)
            {
                if (_cameras[i] == null) continue;
                _cameras[i].gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(_cameras[i].gameObject);
                else DestroyImmediate(_cameras[i].gameObject);
            }
            if (_original != null)
            {
                _original.enabled = _originalEnabled;
                if (_originalListener != null) _originalListener.enabled = _originalListenerEnabled;
            }
            if (_oldFollow != null) _oldFollow.enabled = _oldFollowEnabled;
        }
    }
}
