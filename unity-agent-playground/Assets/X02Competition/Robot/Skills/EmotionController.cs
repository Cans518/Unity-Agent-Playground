using System.Collections.Generic;
using UnityEngine;

namespace X02Competition.Robot
{
    /// <summary>
    /// 头部表情屏控制器：在机器人头部运行时生成一块"屏幕"（Quad + 程序化贴图），
    /// 按表情名绘制平滑眼睛/嘴巴；TTS 播放时嘴巴随音频能量张合（口型）。
    /// 零美术资产依赖。
    /// </summary>
    public class EmotionController : MonoBehaviour
    {
        [Header("屏幕（头部局部偏移/朝向，方向反了就调这里）")]
        public Vector3 ScreenLocalPosition = new Vector3(0f, 0.006f, 0.078f);
        public Vector3 ScreenLocalEuler = new Vector3(0f, 180f, 180f);
        public Vector2 ScreenSize = new Vector2(0.118f, 0.074f);

        [Header("配色")]
        public Color Background = new Color(0.012f, 0.017f, 0.022f, 1f);
        public Color Foreground = new Color(0.36f, 0.86f, 0.90f);

        [Tooltip("日志开关")]
        public bool Verbose = true;

        const int FaceWidth = 64, FaceHeight = 40, PixelScale = 4;
        public const int W = FaceWidth * PixelScale;
        public const int H = FaceHeight * PixelScale;

        Transform _head;
        GameObject _screen;
        Texture2D _tex;
        Mesh _mesh;
        Material _material;
        readonly Color32[] _pixels = new Color32[W * H];

        string _emotion = "neutral";
        float _holdUntil;          // 定时回 neutral
        float _mouthLevel;         // 0~1（TTS 能量驱动）
        float _mouthSmooth;
        float _lastRedraw;
        float _lastMouthInput = float.NegativeInfinity;
        float _blink;
        bool _dirty = true;

        static readonly HashSet<string> KnownEmotions = new HashSet<string>
        {
            "neutral", "happy", "sad", "surprised", "angry", "love",
        };

        /// <summary>是否正在显示非 neutral 表情（含说话口型）。</summary>
        public bool IsShowing => _emotion != "neutral" || _mouthSmooth > 0.02f;

        void Start()
        {
            _head = FindHead();
            if (_head == null)
            {
                Debug.LogWarning("[Emotion] 未找到头部（层级内名字含 'head'），表情屏挂到本物体");
                _head = transform;
            }
            BuildScreen();
            if (Verbose)
                Debug.Log("[Emotion] 头部=" + _head.name + " 世界位置=" +
                    _head.position.ToString("F3") + " lossyScale=" +
                    _head.lossyScale.ToString("F3") + " 屏世界位置=" +
                    _screen.transform.position.ToString("F3"));
            Redraw();
        }

        Transform FindHead()
        {
            // 优先真实头部连杆（head_pitch_link > head_yaw_link），
            // 排除相机/传感器（rgb/depth/camera/depth/lidar）——
            // 之前误挂到 rgb_head_center 的 Visuals 深层，位置/尺度不可控
            Transform pitch = null, yaw = null;
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                var n = t.name.ToLowerInvariant();
                if (!n.Contains("head")) continue;
                if (n.Contains("rgb") || n.Contains("camera") ||
                    n.Contains("depth") || n.Contains("lidar")) continue;
                if (n.Contains("head_pitch_link")) { if (pitch == null) pitch = t; }
                else if (n.Contains("head_yaw_link")) { if (yaw == null) yaw = t; }
            }
            return pitch ?? yaw ?? transform;
        }

        void BuildScreen()
        {
            // 手工建 Mesh（不用 CreatePrimitive：其自带非凸 MeshCollider
            // 挂在 ArticulationBody 层级下会触发物理不兼容警告）
            _screen = new GameObject("EmotionScreen");
            _screen.transform.SetParent(_head, false);
            // Quad 正面朝局部 +Z（实测指向脑后），绕 Y 转 180° 朝外
            _screen.transform.localPosition = ScreenLocalPosition;
            _screen.transform.localRotation = Quaternion.Euler(ScreenLocalEuler);
            // 头链若有缩放（URDF Visuals 常见 0.01），补偿到期望世界尺寸
            var s = _head.lossyScale;
            _screen.transform.localScale = new Vector3(
                ScreenSize.x / Mathf.Max(Mathf.Abs(s.x), 1e-4f),
                ScreenSize.y / Mathf.Max(Mathf.Abs(s.y), 1e-4f),
                1f / Mathf.Max(Mathf.Abs(s.z), 1e-4f));

            _mesh = EmotionScreenSurface.Create(_head, _screen.transform, ScreenSize);
            _screen.AddComponent<MeshFilter>().sharedMesh = _mesh;

            _tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
            };
            _tex.wrapMode = TextureWrapMode.Clamp;

            // 按项目实际渲染管线选 shader：装了 URP 包但 GraphicsSettings
            // 未启用 SRP（Built-in）时，URP Unlit 会渲染成粉色
            var srp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            var shader = srp != null
                ? Shader.Find("Universal Render Pipeline/Unlit")
                : Shader.Find("Unlit/Texture");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _material = new Material(shader)
            {
                mainTexture = _tex,
            };
            var renderer = _screen.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Verbose)
                Debug.Log("[Emotion] 管线=" + (srp != null ? srp.name : "Built-in") +
                    " shader=" + shader.name);
        }

        /// <summary>设置表情。durationSec &lt;= 0 持续显示；&gt; 0 到时回 neutral。</summary>
        public bool SetEmotion(string emotion, float durationSec)
        {
            if (!KnownEmotions.Contains(emotion))
            {
                Debug.LogWarning("[Emotion] 未知表情: " + emotion + "，支持: " +
                    string.Join("/", KnownEmotions));
                return false;
            }
            _emotion = emotion;
            _holdUntil = durationSec > 0f ? Time.time + durationSec : float.MaxValue;
            _dirty = true;
            if (Verbose) Debug.Log("[Emotion] " + emotion + " " + durationSec.ToString("F1") + "s");
            return true;
        }

        /// <summary>TTS 口型能量驱动（0~1）。0 持续一小段时间后自动闭嘴。</summary>
        public void SetMouthLevel(float level)
        {
            _mouthLevel = Mathf.Clamp01(level);
            _lastMouthInput = Time.time;
        }

        void Update()
        {
            if (_holdUntil != float.MaxValue && Time.time >= _holdUntil && _emotion != "neutral")
            {
                _emotion = "neutral";
                _dirty = true;
            }

            var target = Time.time - _lastMouthInput <= 0.08f ? _mouthLevel : 0f;
            var previousMouth = _mouthSmooth;
            _mouthSmooth = Mathf.Lerp(_mouthSmooth, target,
                1f - Mathf.Exp(-Time.deltaTime * (target > _mouthSmooth ? 18f : 10f)));
            if (target == 0f && _mouthSmooth < 0.005f) _mouthSmooth = 0f;
            if (!Mathf.Approximately(previousMouth, _mouthSmooth)) _dirty = true;
            float blinkTime = Time.time % 4.6f;
            float blink = _emotion == "neutral" && blinkTime > 4.42f
                ? Mathf.Sin((blinkTime - 4.42f) / 0.18f * Mathf.PI) : 0f;
            if (!Mathf.Approximately(_blink, blink)) { _blink = blink; _dirty = true; }

            // 限频重绘（口型变化才画）
            if ((Time.time - _lastRedraw) > 0.033f &&
                (_dirty || _mouthSmooth > 0.02f || IsShowing))
            {
                Redraw();
            }
        }

        // ---------------- 像素绘制 ----------------

        void Redraw()
        {
            _lastRedraw = Time.time;
            _dirty = false;

            var px = _pixels;
            Fill(px, Background);

            bool speaking = _mouthSmooth > 0.05f;
            string face = _emotion;

            switch (face)
            {
                case "happy":
                    // Broad closed smiling eyes remain recognizable during speech.
                    Arch(px, 16, 25, 8, 5);
                    Arch(px, 47, 25, 8, 5);
                    Mouth(px, curve: +1f, open: speaking ? _mouthSmooth : 0f);
                    break;
                case "sad":
                    Eyes(px, squint: 0.65f, tilt: 0);
                    ThickLine(px, 7, 29, 23, 34);
                    ThickLine(px, 40, 34, 56, 29);
                    Mouth(px, curve: -1f, open: speaking ? _mouthSmooth : 0f);
                    DrawOval(px, 10, 16, 4, 7);
                    break;
                case "surprised":
                    Eyes(px, squint: 0f, tilt: 0, big: true);
                    Mouth(px, curve: 0f, open: speaking ? Mathf.Max(_mouthSmooth, 0.6f) : 0.6f, round: true);
                    break;
                case "angry":
                    // Inner brow ends point down toward the nose.
                    ThickLine(px, 6, 35, 24, 27);
                    ThickLine(px, 39, 27, 57, 35);
                    Eyes(px, squint: 0.85f, tilt: 0);
                    Mouth(px, curve: -0.6f, open: speaking ? _mouthSmooth : 0f);
                    break;
                case "love":
                    Heart(px, 16, 26);
                    Heart(px, FaceWidth - 17, 26);
                    Mouth(px, curve: +1f, open: speaking ? _mouthSmooth : 0f);
                    break;
                default: // neutral
                    Eyes(px, squint: _blink, tilt: 0);
                    Mouth(px, curve: 0f, open: speaking ? _mouthSmooth : 0f);
                    break;
            }

            _tex.SetPixels32(px);
            _tex.Apply();
        }

        static void Fill(Color32[] px, Color c)
        {
            var cc = (Color32)c;
            for (int i = 0; i < px.Length; i++) px[i] = cc;
        }

        void Eyes(Color32[] px, float squint, int tilt, bool big = false)
        {
            // 两只眼：椭圆，squint 压扁，tilt 1=右眼高（疑惑眉）
            var eyeW = big ? 14 : 10;
            var eyeH = Mathf.RoundToInt((big ? 12 : 11) * (1f - squint * 0.8f));
            var cy = 24;
            DrawOval(px, 14, cy + (tilt != 0 ? tilt * 2 : 0), eyeW, eyeH);
            DrawOval(px, FaceWidth - 15, cy, eyeW, eyeH);
        }

        void Mouth(Color32[] px, float curve, float open, bool round = false)
        {
            var cx = FaceWidth / 2;
            var cy = 10;
            if (round)
            {
                var h = Mathf.RoundToInt(7 + open * 5);
                DrawOval(px, cx, cy, 10, h);
                DrawOval(px, cx, cy, 5, h - 5, Background);
                return;
            }
            // 弧线嘴：curve +1 上弯（笑）/ -1 下弯
            var openH = open * (curve > 0f ? 4 : 6);
            var halfW = 12;
            for (int dx = -halfW; dx < halfW; dx++)
            {
                var t = dx / (float)halfW;
                var bend = -curve * 4f * (1f - t * t); // smiling center below corners
                float next = (dx + 1f) / halfW;
                Stroke(px, new Vector2(cx + dx, cy + bend - openH * 0.5f),
                    new Vector2(cx + dx + 1, cy - curve * 4f * (1f - next * next) - openH * 0.5f),
                    0.8f + openH * 0.5f);
            }
        }

        void ThickLine(Color32[] px, int x0, int y0, int x1, int y1)
        {
            Stroke(px, new Vector2(x0, y0), new Vector2(x1, y1), 1.1f);
        }

        void Arch(Color32[] px, int cx, int cy, int radius, int height)
        {
            for (int dx = -radius; dx < radius; dx++)
            {
                float t = dx / (float)radius;
                float next = (dx + 1f) / radius;
                Stroke(px, new Vector2(cx + dx, cy + height * (1f - t * t)),
                    new Vector2(cx + dx + 1, cy + height * (1f - next * next)), 1f);
            }
        }

        void DrawOval(Color32[] px, int cx, int cy, int w, int h, Color? color = null)
        {
            if (w <= 0 || h <= 0) return;
            for (int x = (cx - w / 2 - 1) * PixelScale; x <= (cx + w / 2 + 1) * PixelScale; x++)
                for (int y = (cy - h / 2 - 1) * PixelScale; y <= (cy + h / 2 + 1) * PixelScale; y++)
                {
                    float dx = (x + 0.5f) / PixelScale - cx, dy = (y + 0.5f) / PixelScale - cy;
                    float distance = (Mathf.Sqrt(dx * dx * 4f / (w * w) + dy * dy * 4f / (h * h)) - 1f) *
                                     Mathf.Min(w, h) * 0.5f;
                    BlendPixel(px, x, y, color ?? Foreground, Mathf.Clamp01(0.5f - distance * PixelScale));
                }
        }

        /// <summary>Smooth heart silhouette in the same logical face coordinates.</summary>
        void Heart(Color32[] px, int cx, int cy)
        {
            for (int x = (cx - 9) * PixelScale; x <= (cx + 9) * PixelScale; x++)
                for (int y = (cy - 7) * PixelScale; y <= (cy + 8) * PixelScale; y++)
                {
                    float dx = ((x + 0.5f) / PixelScale - cx) / 7f;
                    float dy = ((y + 0.5f) / PixelScale - cy) / 6f;
                    float a = dx * dx + dy * dy - 1f;
                    float f = a * a * a - dx * dx * dy * dy * dy;
                    float gx = 6f * dx * a * a - 2f * dx * dy * dy * dy;
                    float gy = 6f * dy * a * a - 3f * dx * dx * dy * dy;
                    float distance = f / Mathf.Max(0.01f, Mathf.Sqrt(gx * gx + gy * gy)) * 6f;
                    BlendPixel(px, x, y, Foreground, Mathf.Clamp01(0.5f - distance * PixelScale));
                }
        }

        void Stroke(Color32[] px, Vector2 a, Vector2 b, float radius)
        {
            var ab = b - a;
            for (int x = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - radius - 1f) * PixelScale);
                 x <= Mathf.CeilToInt((Mathf.Max(a.x, b.x) + radius + 1f) * PixelScale); x++)
                for (int y = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - radius - 1f) * PixelScale);
                     y <= Mathf.CeilToInt((Mathf.Max(a.y, b.y) + radius + 1f) * PixelScale); y++)
                {
                    var point = new Vector2((x + 0.5f) / PixelScale, (y + 0.5f) / PixelScale);
                    float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                    float distance = Vector2.Distance(point, a + ab * t) - radius;
                    BlendPixel(px, x, y, Foreground, Mathf.Clamp01(0.5f - distance * PixelScale));
                }
        }

        static void BlendPixel(Color32[] px, int x, int y, Color color, float coverage)
        {
            if (x < 0 || x >= W || y < 0 || y >= H || coverage <= 0f) return;
            int index = (H - 1 - y) * W + x;
            px[index] = Color.Lerp(px[index], color, coverage);
        }

        void OnDestroy()
        {
            // The display is parented to the head, not this component's object.
            Release(_screen);
            Release(_mesh);
            Release(_material);
            Release(_tex);
        }

        static void Release(Object resource)
        {
            if (resource == null) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }
    }
}
