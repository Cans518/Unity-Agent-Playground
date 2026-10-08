using System.Collections.Generic;
using UnityEngine;
using X02Competition.Protocol;
using X02Competition.Robot;

namespace X02Competition.Bootstrap
{
    /// <summary>
    /// 常驻调试工作台 + 独立场景视口（OnGUI）。
    /// 显示：连接状态 / ASR 与 LLM 字幕 / 技能触发 / 错误；按钮：麦克风开合、重放语料。
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        public CompetitionLauncher Launcher;

        [Tooltip("返回对话页快捷键")]
        public KeyCode ConversationKey = KeyCode.F1;

        const int MaxLines = 48;
        const int EventsTab = 1;
        static readonly string[] Tabs = { "对话", "事件" };
        static readonly string[] CameraLabels = { "全景", "正面", "侧面", "环绕" };
        readonly List<string> _lines = new List<string>();
        readonly List<Texture2D> _textures = new List<Texture2D>();
        VirtualRobotRuntime _runtime;
        string _asrText = "";
        string _llmText = "";
        string _asrPhase = "等待语音";
        bool _replyStarted;
        int _tab;
        float _lastActivity = -1f;
        int _eventCount;
        int _unreadErrors;
        Vector2 _informationScroll;
        Vector2 _operationsScroll;
        static float UiScale => Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), 1f, 1.35f);
        public Rect SceneViewport => WorkbenchLayout.Calculate(Screen.width / UiScale, Screen.height / UiScale).CameraViewport;
        GUIStyle _panel, _card, _title, _body, _muted, _section, _button, _selected, _primary, _danger, _statusValue;
        GUIStyle _windowButton, _windowClose, _windowTitle;
        GUIStyle _headerPanel, _headerSubtitle, _themeTrack, _themeChoice, _themeSelected;
        GUIStyle _themeLabel, _themeActiveLabel;
        GUIStyle _musicSlider, _musicThumb, _musicButton, _musicLabel, _musicValue;
        Texture2D _volumeIcon, _muteIcon;
        bool _musicPopupVisible, _musicDragging;
        float _musicHoverUntil;
        GUISkin _workbenchSkin;
        bool _styledNight;
        Texture2D _statusDot, _closeIcon;
        Font _font;
        public bool IsNight => Launcher != null && Launcher.DayNight != null && Launcher.DayNight.IsNight;
        WorkbenchPalette Palette => IsNight ? WorkbenchPalette.Night : WorkbenchPalette.Day;
        Color Ink => Palette.Ink;
        Color Muted => Palette.Muted;
        Color Accent => Palette.Accent;
        Color SignalReady => Palette.Ready;
        Color SignalWaiting => Palette.Waiting;
        Color SignalOff => Palette.Off;

        // AddComponent invokes Awake/OnEnable before the caller assigns Launcher.
        // Explicit initialization also works before Start and the first gateway event.
        public void Initialize(CompetitionLauncher launcher)
        {
            Launcher = launcher;
            if (isActiveAndEnabled) BindRuntime();
        }

        void OnEnable() { BindRuntime(); }
        void Start() { BindRuntime(); }
        void OnDisable() { UnbindRuntime(); ResetMusicHover(); }
        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            ResetMusicHover();
            Launcher?.Music?.CommitPreferences();
        }

        void ResetMusicHover()
        {
            _musicDragging = _musicPopupVisible = false;
            _musicHoverUntil = 0f;
        }

        void BindRuntime()
        {
            if (Launcher == null) Launcher = GetComponent<CompetitionLauncher>();
            var next = Launcher != null ? Launcher.Runtime : null;
            if (ReferenceEquals(next, _runtime)) return;
            UnbindRuntime();
            if (next == null) return;
            _runtime = next;
            _runtime.AsrTextReceived += OnAsr;
            _runtime.LlmDeltaReceived += OnLlm;
            _runtime.SkillRequested += OnSkill;
            _runtime.SkillStateChanged += OnSkillState;
            _runtime.InterruptReceived += OnInterrupt;
            _runtime.AgentErrorReceived += OnError;
            _runtime.Connected += OnConnected;
            _runtime.Disconnected += OnDisconnected;
            _runtime.RecordingStarted += OnRecordingStarted;
            _runtime.RecordingCommitted += OnRecordingCommitted;
            _runtime.TtsUpdated += Touch;
            _runtime.ResponseTimedOut += OnResponseTimedOut;
            Push("交互控制台已就绪 · 正在接收实时事件");
        }

        void UnbindRuntime()
        {
            if (!ReferenceEquals(_runtime, null))
            {
                _runtime.AsrTextReceived -= OnAsr;
                _runtime.LlmDeltaReceived -= OnLlm;
                _runtime.SkillRequested -= OnSkill;
                _runtime.SkillStateChanged -= OnSkillState;
                _runtime.InterruptReceived -= OnInterrupt;
                _runtime.AgentErrorReceived -= OnError;
                _runtime.Connected -= OnConnected;
                _runtime.Disconnected -= OnDisconnected;
                _runtime.RecordingStarted -= OnRecordingStarted;
                _runtime.RecordingCommitted -= OnRecordingCommitted;
                _runtime.TtsUpdated -= Touch;
                _runtime.ResponseTimedOut -= OnResponseTimedOut;
            }
            _runtime = null;
        }

        void OnAsr(string text, bool isFinal)
        {
            _asrText = LimitText(text);
            _asrPhase = isFinal ? "识别完成" : "正在识别";
            Touch();
            if (isFinal) { _replyStarted = false; Push("ASR · " + _asrText); }
        }

        void OnLlm(string delta)
        {
            if (string.IsNullOrEmpty(delta)) return;
            if (!_replyStarted)
            {
                _llmText = "";
                _replyStarted = true;
                Push("LLM · 开始接收机器人回复");
            }
            _llmText = LimitText(_llmText + delta);
            Touch();
        }

        void OnSkill(string type, string name) { Push("技能请求 · " + type + " / " + name); }
        void OnSkillState(string name, string state) { Push("技能状态 · " + name + " → " + state); }
        void OnInterrupt(string type) { _replyStarted = false; Push("对话打断 · " + type); }
        void OnError(int code, string message)
        {
            if (code == 3101 || code == 3102) _asrPhase = "本轮识别未完成";
            if (_tab != EventsTab) _unreadErrors++;
            Push("Agent 错误 · " + code + " · " + message);
        }
        void OnRecordingStarted()
        {
            _asrText = _llmText = "";
            _asrPhase = "正在收音";
            _replyStarted = false;
            Touch();
        }
        void OnRecordingCommitted() { _asrPhase = "正在识别"; Push("录音已提交 · 等待回复"); }
        void OnResponseTimedOut()
        {
            _asrPhase = "等待语音";
            _replyStarted = false;
            if (_tab != EventsTab) _unreadErrors++;
            Push("本轮回复超时 · 已恢复聆听");
        }
        void OnConnected() { _replyStarted = false; _asrPhase = "等待语音"; Push("Agent 已连接 · 可以开始对话"); }
        void OnDisconnected() { _replyStarted = false; _asrPhase = "等待连接"; Push("Agent 已断开 · 等待重新连接"); }
        void Touch() { _lastActivity = Time.realtimeSinceStartup; }

        static string LimitText(string text)
        {
            const int max = 16000;
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length <= max ? text : "…" + text.Substring(text.Length - max);
        }

        void Push(string line)
        {
            _eventCount++;
            Touch();
            _lines.Insert(0, System.DateTime.Now.ToString("HH:mm:ss") + "   " + LimitText(line));
            if (_lines.Count > MaxLines) _lines.RemoveAt(_lines.Count - 1);
        }

        void TestSkill(string type, string name, Dictionary<string, object> p = null)
        {
            if (_runtime == null) return;
            _runtime.OnAgentSkill(Ids.NewEventId(), Ids.NewItemId(), type, name, p);
        }

        void Update()
        {
            BindRuntime();
            if (Input.GetKeyDown(ConversationKey)) SelectTab(0);
        }

        void SelectTab(int tab)
        {
            _tab = Mathf.Clamp(tab, 0, Tabs.Length - 1);
            _informationScroll = Vector2.zero;
            if (_tab == EventsTab) _unreadErrors = 0;
        }

        bool HasConnection => _runtime != null && _runtime.Port != null;
        bool IsAudioActive => _runtime != null && _runtime.Tts != null && _runtime.Tts.IsStreamingActive;
        bool IsSpeaking => IsAudioActive && _runtime.Tts.Source != null &&
            _runtime.Tts.Source.clip != null && _runtime.Tts.Source.isPlaying;
        bool InputRunning => _runtime != null && _runtime.Input != null && _runtime.Input.IsRunning;
        bool InputGated => _runtime != null && (_runtime.ResponsePending || IsAudioActive);
        bool WaitingForAudioOwner => HasConnection && Launcher != null &&
            ReferenceEquals(_runtime.Port, Launcher.Server) && Launcher.Server.AudioOwner == null;
        bool ActionActive => _runtime != null && _runtime.Router != null &&
            ((_runtime.Router.Gestures != null && _runtime.Router.Gestures.IsPlaying) ||
             (_runtime.Router.Loco != null && _runtime.Router.Loco.IsBusy));
        bool ActionReady => _runtime != null && _runtime.Router != null &&
            ((_runtime.Router.Gestures != null && _runtime.Router.Gestures.isActiveAndEnabled) ||
             (_runtime.Router.Loco != null && _runtime.Router.Loco.isActiveAndEnabled && LocomotionRegistry.Available));
        string ConnectionState => _runtime == null ? "初始化" : HasConnection ? "已连接" : "待连接";
        string InputState
        {
            get
            {
                if (_runtime == null || _runtime.Input == null) return "未就绪";
                if (!InputRunning) return "已暂停";
                if (InputGated) return "暂缓收音";
                if (!HasConnection) return "输入就绪";
                if (WaitingForAudioOwner) return "待语音接入";
                return _runtime.Vad.InSpeech ? "收音中" : "聆听中";
            }
        }
        string DialogueState => _runtime == null ? "未就绪" : IsSpeaking ? "播报中" :
            IsAudioActive ? "音频缓冲" : _runtime.ResponsePending ? "处理中" : HasConnection ? "待机" : "待连接";
        string ActionState => !ActionReady ? "未就绪" : ActionActive ? "执行中" : "待命";

        string Guidance
        {
            get
            {
                if (_runtime == null) return "正在准备对话环境，请稍候。";
                if (_runtime.Port == null) return "可以先体验机器人动作。\n语音对话需另外运行 Agent。";
                if (IsSpeaking) return "机器人正在回答，播报结束后会自动恢复聆听。";
                if (IsAudioActive) return "正在接收语音，准备播报。";
                if (_runtime.ResponsePending) return "正在识别并生成回复，请稍候；回答结束后会自动恢复聆听。";
                if (_runtime.Input == null || !_runtime.Input.IsRunning) return "点击“开始输入”，继续语音对话。";
                if (Launcher != null && Launcher.Mode == CompetitionLauncher.InputMode.TestClip)
                    return "当前使用测试语料；可在输入控制区重放。";
                return "试着说：“你好，介绍一下自己” 或 “向我挥挥手”。";
            }
        }

        void OnGUI()
        {
            EnsureStyles();
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            var oldBackground = GUI.backgroundColor;
            var oldContent = GUI.contentColor;
            var oldEnabled = GUI.enabled;
            var oldSkin = GUI.skin;
            // Preserve readable type in small windows; cap growth on large displays.
            var scale = UiScale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            GUI.color = GUI.backgroundColor = GUI.contentColor = Color.white;
            GUI.skin = _workbenchSkin;
            try
            {
                var width = Screen.width / scale;
                var height = Screen.height / scale;
                var layout = WorkbenchLayout.Calculate(width, height);
                UpdateMusicHover(layout);
                DrawWorkspace(layout, width, height);
                DrawInformation(layout.Information);
                DrawOperations(layout.Operations);
                DrawMusicControl(layout);
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
                GUI.backgroundColor = oldBackground;
                GUI.contentColor = oldContent;
                GUI.enabled = oldEnabled;
                GUI.skin = oldSkin;
            }
        }

        void DrawWorkspace(WorkbenchLayout layout, float width, float height)
        {
            var view = layout.SceneView;
            var background = Palette.Canvas;
            // Paint only outside the rendered viewport, including uncovered screen edges.
            Fill(new Rect(0, 0, width, view.y), background);
            Fill(new Rect(0, view.yMax, width, height - view.yMax), background);
            Fill(new Rect(0, view.y, view.x, view.height), background);
            Fill(new Rect(view.xMax, view.y, width - view.xMax, view.height), background);
            DrawWindowHeader(layout);
            var window = layout.SceneWindow;
            var surface = Palette.Surface;
            Fill(new Rect(window.x, window.y, window.width, view.y - window.y), surface);
            Fill(new Rect(window.x, view.yMax, window.width, window.yMax - view.yMax), surface);
            Fill(new Rect(window.x, view.y, view.x - window.x, view.height), surface);
            Fill(new Rect(view.xMax, view.y, window.xMax - view.xMax, view.height), surface);
            DrawSceneHeader(window, view);
            if (window.yMax - view.yMax >= 22)
                GUI.Label(new Rect(view.x + 6, view.yMax + 2, view.width - 12, window.yMax - view.yMax - 2),
                    "滚轮缩放 · 左键平移 · 右键环绕", _muted);
        }

        void DrawWindowHeader(WorkbenchLayout layout)
        {
            GUI.Box(layout.Header, GUIContent.none, _headerPanel);
            var title = layout.WindowTitle;
            bool showBrand = title.width >= 280 && title.height >= 40 && Launcher != null && Launcher.AppIcon != null;
            if (showBrand)
            {
                var badge = new Rect(title.x, title.center.y - 21, 42, 42);
                GUI.DrawTexture(badge, Launcher.AppIcon, ScaleMode.ScaleToFit, true);
                title.xMin += 56;
            }
            _windowTitle.fontSize = title.width < 180 ? 14 : title.width < 250 ? 18 : 22;
            if (layout.Header.height >= 70 && layout.ThemeSwitch.y == layout.MinimizeButton.y)
            {
                GUI.Label(new Rect(title.x, title.y, title.width, 30), DesktopWindow.Title, _windowTitle);
                GUI.Label(new Rect(title.x, title.y + 31, title.width, 21),
                    IsNight ? "康养客厅 · 暖光夜间" : "康养客厅 · 自然日光", _headerSubtitle);
            }
            else
                GUI.Label(title, DesktopWindow.Title, _windowTitle);
            DrawThemeSwitch(layout.ThemeSwitch);
            if (layout.ThemeSwitch.y > layout.MinimizeButton.y && layout.Header.width >= 420)
                GUI.Label(new Rect(layout.ThemeSwitch.xMax + 14, layout.ThemeSwitch.y,
                    Mathf.Max(0, layout.MusicButton.x - layout.ThemeSwitch.xMax - 22), layout.ThemeSwitch.height),
                    "界面与场景同步", _headerSubtitle);
            if (layout.ThemeSwitch.y == layout.MinimizeButton.y)
                Fill(new Rect(layout.MinimizeButton.x - 12, layout.MinimizeButton.y + 7, 1,
                    layout.MinimizeButton.height - 14), Palette.Border);
            var window = DesktopWindow.Instance;
            var previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && window != null && window.Available;
            if (GUI.Button(layout.MinimizeButton, new GUIContent("", "最小化"), _windowButton)) window.Minimize();
            if (GUI.Button(layout.MaximizeButton, new GUIContent("", window != null && window.IsMaximized ? "还原" : "最大化"), _windowButton))
                window.ToggleMaximize();
            var color = GUI.enabled ? Ink : Muted;
            DrawWindowIcon(layout.MinimizeButton, 0, color);
            DrawWindowIcon(layout.MaximizeButton, window != null && window.IsMaximized ? 2 : 1, color);
            DrawCloseButton(layout.CloseButton, window);
            GUI.enabled = previousEnabled;
            var input = Event.current;
            if (window == null || !window.Available || input.type != EventType.MouseDown ||
                input.button != 0 || !layout.WindowTitle.Contains(input.mousePosition)) return;
            bool doubleClick = input.clickCount == 2;
            input.Use();
            if (doubleClick) window.ToggleMaximize();
            else window.BeginDrag();
        }

        void DrawThemeSwitch(Rect bounds)
        {
            GUI.Box(bounds, GUIContent.none, _themeTrack);
            var previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && Launcher != null && Launcher.DayNight != null;
            for (int i = 0; i < 2; i++)
            {
                bool night = i == 1;
                var choice = new Rect(bounds.x + 3 + i * (bounds.width - 6) * 0.5f, bounds.y + 3,
                    (bounds.width - 6) * 0.5f, bounds.height - 6);
                if (GUI.Button(choice, GUIContent.none, IsNight == night ? _themeSelected : _themeChoice))
                    Launcher.DayNight.SetNight(night);
                Color color = IsNight == night ? Accent : Muted;
                var background = IsNight == night ? Palette.Selected :
                    choice.Contains(Event.current.mousePosition) ? Palette.Hover : Palette.Card;
                DrawModeIcon(new Rect(choice.x + 10, choice.center.y - 8, 16, 16), night, color, background);
                var text = new Rect(choice.x + 31, choice.y, choice.width - 33, choice.height);
                GUI.Label(text, night ? "夜间" : "日间", IsNight == night ? _themeActiveLabel : _themeLabel);
            }
            GUI.enabled = previousEnabled;
        }

        void UpdateMusicHover(WorkbenchLayout layout)
        {
            var music = Launcher != null ? Launcher.Music : null;
            var pointer = Event.current.mousePosition;
            if (_musicDragging && GUIUtility.hotControl == 0) _musicDragging = false;
            if (music == null) { _musicPopupVisible = false; return; }
            if (layout.MusicButton.Contains(pointer) ||
                (_musicPopupVisible && layout.MusicPopup.Contains(pointer)) || _musicDragging)
                _musicHoverUntil = Time.realtimeSinceStartup + 0.3f;
            _musicPopupVisible = Time.realtimeSinceStartup < _musicHoverUntil;
        }

        public bool IsPointerOverMusic(Vector2 screenPosition)
        {
            var layout = WorkbenchLayout.Calculate(Screen.width / UiScale, Screen.height / UiScale);
            var pointer = new Vector2(screenPosition.x, Screen.height - screenPosition.y) / UiScale;
            return _musicPopupVisible && layout.MusicPopup.Contains(pointer);
        }

        void DrawMusicControl(WorkbenchLayout layout)
        {
            var music = Launcher != null ? Launcher.Music : null;
            var enabled = GUI.enabled;
            GUI.enabled = enabled && music != null;
            if (GUI.Button(layout.MusicButton, new GUIContent("",
                music != null && music.IsMuted ? "播放背景音乐 · 悬停调节音量" : "静音背景音乐 · 悬停调节音量"), _musicButton))
                music.ToggleMute();
            var button = layout.MusicButton;
            var iconSize = Mathf.Min(28f, button.height * 0.75f, button.width * 0.4f);
            var icon = new Rect(button.x + (button.width >= 76 ? 10 : (button.width - iconSize) * 0.5f),
                button.center.y - iconSize * 0.5f, iconSize, iconSize);
            DrawMusicIcon(icon, music == null || music.IsMuted, GUI.enabled ? Ink : Muted);
            if (button.width >= 76)
                GUI.Label(new Rect(button.x + 42, button.y, button.width - 48, button.height), "音量", _musicLabel);
            if (music != null && _musicPopupVisible)
            {
                var popup = layout.MusicPopup;
                GUI.Box(popup, GUIContent.none, _card);
                if (popup.height >= 52 && popup.width >= 160)
                {
                    GUI.Label(new Rect(popup.x + 14, popup.y + 4, popup.width - 78, 20),
                        music.IsMuted ? "背景音乐 · 已静音" : "背景音乐", _musicLabel);
                    GUI.Label(new Rect(popup.xMax - 66, popup.y + 4, 52, 20),
                        Mathf.RoundToInt(music.Volume * 100f) + "%", _musicValue);
                }
                var slider = layout.MusicSlider;
                var rawType = Event.current.rawType;
                _musicSlider.fixedHeight = slider.height;
                _musicThumb.fixedHeight = slider.height;
                _musicThumb.fixedWidth = Mathf.Min(22f, slider.width * 0.2f);
                var volume = GUI.HorizontalSlider(slider, music.Volume, 0f, 1f, _musicSlider, _musicThumb);
                if (!Mathf.Approximately(volume, music.Volume)) music.SetVolume(volume);
                DrawMusicSlider(slider, music.Volume);
                if (rawType == EventType.MouseDown && slider.Contains(Event.current.mousePosition) &&
                    GUIUtility.hotControl != 0) _musicDragging = true;
                if (rawType == EventType.MouseUp && _musicDragging)
                {
                    _musicDragging = false;
                    music.CommitPreferences();
                }
            }
            GUI.enabled = enabled;
        }

        void DrawMusicSlider(Rect bounds, float volume)
        {
            if (Event.current.type != EventType.Repaint) return;
            float diameter = Mathf.Min(22f, bounds.width * 0.2f, bounds.height);
            float left = bounds.x + diameter * 0.5f;
            float right = bounds.xMax - diameter * 0.5f;
            float x = Mathf.Lerp(left, right, volume);
            float thickness = Mathf.Min(8f, bounds.height);
            var rail = new Rect(left, bounds.center.y - thickness * 0.5f, right - left, thickness);
            Fill(rail, Palette.Border);
            Fill(new Rect(rail.x, rail.y, Mathf.Max(0, x - left), rail.height), Accent);
            DrawMusicDot(new Vector2(left, bounds.center.y), thickness, Accent);
            DrawMusicDot(new Vector2(right, bounds.center.y), thickness, volume == 1f ? Accent : Palette.Border);
            if (_musicDragging || bounds.Contains(Event.current.mousePosition))
                DrawMusicDot(new Vector2(x, bounds.center.y), diameter + 6, Palette.Selected);
            DrawMusicDot(new Vector2(x, bounds.center.y), diameter, Accent);
            DrawMusicDot(new Vector2(x, bounds.center.y), diameter * 0.55f, Palette.Surface);
        }

        void DrawMusicDot(Vector2 centre, float diameter, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(centre.x - diameter * 0.5f, centre.y - diameter * 0.5f,
                diameter, diameter), _statusDot);
            GUI.color = old;
        }

        void DrawMusicIcon(Rect bounds, bool muted, Color color)
        {
            var icon = muted ? _muteIcon : _volumeIcon;
            if (icon == null) return;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(bounds, icon, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        void DrawModeIcon(Rect rect, bool night, Color color, Color background)
        {
            var old = GUI.color;
            GUI.color = color;
            if (night)
            {
                GUI.DrawTexture(rect, _statusDot);
                GUI.color = background;
                GUI.DrawTexture(new Rect(rect.x + 5, rect.y - 2, 13, 13), _statusDot);
            }
            else
            {
                GUI.DrawTexture(new Rect(rect.center.x - 4, rect.center.y - 4, 8, 8), _statusDot);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI * 0.25f;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    DrawIconLine(rect.center + direction * 6f, rect.center + direction * 8f, color);
                }
            }
            GUI.color = old;
        }

        void DrawCloseButton(Rect bounds, DesktopWindow window)
        {
            int control = GUIUtility.GetControlID("workbench.close".GetHashCode(), FocusType.Passive, bounds);
            var input = Event.current;
            bool hover = GUI.enabled && bounds.Contains(input.mousePosition);
            switch (input.GetTypeForControl(control))
            {
                case EventType.MouseDown:
                    if (!hover || input.button != 0) break;
                    GUIUtility.hotControl = control;
                    input.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != control || input.button != 0) break;
                    GUIUtility.hotControl = 0;
                    input.Use();
                    if (hover) window.Close();
                    break;
                case EventType.Repaint:
                    bool pressed = hover && GUIUtility.hotControl == control;
                    _windowClose.Draw(bounds, new GUIContent("", "关闭"), hover, pressed, false, false);
                    var color = !GUI.enabled ? Muted : pressed ? _windowClose.active.textColor :
                        hover ? _windowClose.hover.textColor : _windowClose.normal.textColor;
                    DrawWindowIcon(bounds, 3, color);
                    break;
            }
        }

        void DrawWindowIcon(Rect button, int icon, Color color)
        {
            var center = button.center;
            float size = Mathf.Min(14f, button.width * 0.4f, button.height * 0.5f);
            var rect = new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
            if (icon == 0) { Fill(new Rect(rect.x, center.y - 0.75f, size, 1.5f), color); return; }
            if (icon == 3)
            {
                var previous = GUI.color;
                GUI.color = color;
                GUI.DrawTexture(rect, _closeIcon);
                GUI.color = previous;
                return;
            }
            if (icon == 2)
            {
                rect = new Rect(rect.x, rect.y + 3, size - 3, size - 3);
                Fill(new Rect(rect.x + 3, rect.y - 3, rect.width, 1.5f), color);
                Fill(new Rect(rect.xMax + 1.5f, rect.y - 3, 1.5f, rect.height), color);
            }
            Fill(new Rect(rect.x, rect.y, rect.width, 1.5f), color);
            Fill(new Rect(rect.x, rect.yMax - 1.5f, rect.width, 1.5f), color);
            Fill(new Rect(rect.x, rect.y, 1.5f, rect.height), color);
            Fill(new Rect(rect.xMax - 1.5f, rect.y, 1.5f, rect.height), color);
        }

        static void DrawIconLine(Vector2 start, Vector2 end, Color color)
        {
            var matrix = GUI.matrix;
            var delta = end - start;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
            Fill(new Rect(start.x, start.y - 0.75f, delta.magnitude, 1.5f), color);
            GUI.matrix = matrix;
        }

        void DrawSceneHeader(Rect window, Rect view)
        {
            var toolbarHeight = view.y - window.y;
            if (toolbarHeight < 30) return;
            var cameras = Launcher != null ? Launcher.Cameras : null;
            var label = cameras != null && cameras.Ready ? "场景展示 · " + RobotCameraRig.ViewNames[cameras.ViewIndex] : "场景展示";
            GUI.Label(new Rect(window.x + 14, window.y + 8, window.width - 28, toolbarHeight - 10), label, _section);
        }

        static void Fill(Rect rect, Color color)
        {
            if (rect.width <= 0 || rect.height <= 0) return;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void DrawInformation(Rect bounds)
        {
            var contentWidth = Mathf.Max(1, bounds.width - _panel.padding.horizontal - 18);
            GUILayout.BeginArea(bounds, _panel);
            // Very short Game views scroll the header too, preserving access to every control.
            var scrollHeader = bounds.height < 600;
            if (scrollHeader) _informationScroll = GUILayout.BeginScrollView(_informationScroll, false, false);
            GUILayout.BeginVertical(GUILayout.Width(contentWidth));
            GUILayout.Label("运行信息", _title, GUILayout.MinWidth(0));
            DrawStatus(contentWidth);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            for (var i = 0; i < Tabs.Length; i++)
                if (GUILayout.Button(Tabs[i], _tab == i ? _selected : _button,
                    GUILayout.Width(contentWidth / Tabs.Length - 4)))
                    SelectTab(i);
            GUILayout.EndHorizontal();
            GUILayout.Space(12);
            GUILayout.EndVertical();
            if (!scrollHeader) _informationScroll = GUILayout.BeginScrollView(_informationScroll, false, false);
            GUILayout.BeginVertical(GUILayout.Width(contentWidth));
            if (_tab == 0) DrawConversation(contentWidth);
            else DrawEvents(contentWidth);
            GUILayout.Space(16);
            WrappedLabel("F1 返回对话  ·  C 轮换视角", _muted, contentWidth);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawConversation(float contentWidth)
        {
            if (!HasConnection && string.IsNullOrEmpty(_asrText) && string.IsNullOrEmpty(_llmText))
            {
                DrawGettingStarted(contentWidth);
                return;
            }
            WrappedLabel(Guidance, _muted, contentWidth);
            GUILayout.Space(8);
            GUILayout.Label("语音对话", _section);
            DrawTranscript("你说", _asrPhase, _asrText, "等待语音输入…", contentWidth);
            DrawTranscript("X2 回复", IsSpeaking ? "正在播报" : "文字回复", _llmText, "回复将在这里显示。", contentWidth);
        }

        void DrawGettingStarted(float width)
        {
            GUILayout.BeginVertical(_card, GUILayout.Width(width));
            var innerWidth = width - _card.padding.horizontal;
            WrappedLabel("从这里开始", _section, innerWidth);
            WrappedLabel("先体验动作，再连接语音。", _body, innerWidth);
            GUILayout.Space(8);
            WrappedLabel("01  让 X2 动起来", _section, innerWidth);
            WrappedLabel("无需 Python 或云服务密钥；也可以使用右侧“动作控制”。", _muted, innerWidth);
            var previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && ActionReady;
            if (GUILayout.Button("试试挥手", _primary, GUILayout.MinHeight(48)))
                TestSkill("gesture", "wave_hands");
            GUI.enabled = previousEnabled;
            GUILayout.Space(16);
            WrappedLabel("02  连接语音客户端", _section, innerWidth);
            WrappedLabel("在 example/x2_agent 中运行 demo.py 检查连接；配置密钥后运行 agent.py 开始对话。", _muted, innerWidth);
            WrappedLabel("客户端接入后，这里会显示识别文字与机器人回复。", _muted, innerWidth);
            GUILayout.EndVertical();
        }

        void DrawOperations(Rect bounds)
        {
            var contentWidth = Mathf.Max(1, bounds.width - _panel.padding.horizontal - 18);
            GUILayout.BeginArea(bounds, _panel);
            _operationsScroll = GUILayout.BeginScrollView(_operationsScroll, false, false);
            GUILayout.BeginVertical(GUILayout.Width(contentWidth));
            GUILayout.Label("操作控制", _title);
            GUILayout.Space(8);
            DrawInputControls(contentWidth);
            GUILayout.Space(16);
            DrawCameraControls(contentWidth);
            GUILayout.Space(16);
            DrawSkills(contentWidth);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawInputControls(float contentWidth)
        {
            GUILayout.Label("语音输入", _section);
            var stackActions = contentWidth < 280;
            if (!stackActions) GUILayout.BeginHorizontal();
            GUI.enabled = _runtime != null && _runtime.Input != null;
            var running = _runtime != null && _runtime.Input != null && _runtime.Input.IsRunning;
            if (GUILayout.Button(running ? "暂停输入" : "开始输入", running ? _button : _primary))
            {
                if (running) _runtime.Input.End();
                else _runtime.Input.Begin();
                Push(_runtime.Input.IsRunning ? "音频输入已启动" : "音频输入已暂停或未能启动");
            }
            GUI.enabled = true;
            if (GUILayout.Button("清空字幕", _button)) { _asrText = _llmText = ""; _asrPhase = "等待语音"; }
            if (!stackActions) GUILayout.EndHorizontal();
            if (Launcher != null && Launcher.ClipSource != null && Launcher.ClipSource.Clip != null)
                if (GUILayout.Button("重放测试语料", _button)) { Launcher.ClipSource.Replay(); Push("重放测试语料"); }
        }

        void DrawCameraControls(float width)
        {
            GUILayout.Label("视角控制", _section);
            var cameras = Launcher != null ? Launcher.Cameras : null;
            GUI.enabled = cameras != null && cameras.Ready;
            var columns = width >= 230 ? 2 : 1;
            for (var i = 0; i < CameraLabels.Length; i++)
            {
                if (i % columns == 0) GUILayout.BeginHorizontal();
                if (GUILayout.Button("F" + (i + 2) + " " + CameraLabels[i],
                    cameras != null && cameras.ViewIndex == i ? _selected : _button,
                    GUILayout.Width(width / columns - 4), GUILayout.MinHeight(48)))
                    cameras.SetView(i);
                if (i % columns == columns - 1 || i == CameraLabels.Length - 1) GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("拉近 +", _button)) cameras.Zoom(1f);
            if (GUILayout.Button("拉远 −", _button)) cameras.Zoom(-1f);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("重置视角  Home", _button)) cameras.SetView(cameras.ViewIndex);
            GUI.enabled = true;
        }

        void DrawEvents(float contentWidth)
        {
            GUILayout.Label("事件记录", _section);
            WrappedLabel("累计 " + _eventCount + " 条 · 保留最近 " + MaxLines + " 条 · 最新在上", _muted, contentWidth);
            for (var i = 0; i < _lines.Count; i++)
            {
                GUILayout.BeginVertical(_card, GUILayout.Width(contentWidth));
                WrappedLabel(_lines[i], _body, contentWidth - _card.padding.horizontal);
                GUILayout.EndVertical();
            }
            GUILayout.Space(8);
            var activity = _lastActivity < 0 ? "尚无事件" : "最近更新 " + Mathf.Max(0, (int)(Time.realtimeSinceStartup - _lastActivity)) + " 秒前";
            WrappedLabel(activity + " / 切换页签后仍会接收事件", _muted, contentWidth);
        }

        void DrawStatus(float width)
        {
            GUILayout.Label("运行状态", _section);
            var cellWidth = Mathf.Max(1, (width - 8) / 2);
            GUILayout.BeginHorizontal();
            DrawIndicator("连接状态", ConnectionState, _runtime == null ? SignalOff : HasConnection ? SignalReady : SignalWaiting, cellWidth);
            GUILayout.Space(8);
            DrawIndicator("语音输入", InputState, !InputRunning ? SignalOff :
                InputGated || WaitingForAudioOwner || !HasConnection ? SignalWaiting : SignalReady, cellWidth);
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            DrawIndicator("对话处理", DialogueState, IsSpeaking ? SignalReady :
                IsAudioActive || (_runtime != null && _runtime.ResponsePending) ? SignalWaiting : SignalOff, cellWidth);
            GUILayout.Space(8);
            DrawIndicator("运动手势", ActionState, ActionReady && ActionActive ? SignalReady : SignalOff, cellWidth);
            GUILayout.EndHorizontal();
            if (_unreadErrors > 0 && GUILayout.Button("未读异常 " + _unreadErrors + " 条 · 查看事件", _danger))
                SelectTab(EventsTab);
        }

        void DrawIndicator(string label, string value, Color signal, float width)
        {
            var rect = GUILayoutUtility.GetRect(width, 72, GUILayout.Width(width), GUILayout.Height(72));
            GUI.Box(rect, GUIContent.none, _card);
            var old = GUI.color;
            GUI.color = signal;
            GUI.DrawTexture(new Rect(rect.x + 12, rect.y + 15, 12, 12), _statusDot);
            GUI.color = old;
            GUI.Label(new Rect(rect.x + 30, rect.y + 4, width - 38, 30), label, _muted);
            GUI.Label(new Rect(rect.x + 11, rect.y + 38, width - 22, 30), value, _statusValue);
        }

        static void WrappedLabel(string text, GUIStyle style, float width)
        {
            width = Mathf.Max(1, width);
            // IMGUI's CalcHeight uses the font's line advance, which can be
            // smaller than the visible CJK glyph bounds (especially at 13/14px).
            // Reserve extra vertical space rather than clipping the descenders.
            var height = Mathf.Ceil(style.CalcHeight(new GUIContent(text), width)) + 8;
            GUILayout.Label(text, style, GUILayout.Width(width),
                GUILayout.Height(height));
        }

        void DrawTranscript(string title, string phase, string text, string placeholder, float width)
        {
            GUILayout.BeginVertical(_card, GUILayout.Width(width));
            var innerWidth = width - _card.padding.horizontal;
            WrappedLabel(title, _section, innerWidth);
            WrappedLabel(phase, _muted, innerWidth);
            GUILayout.Space(6);
            WrappedLabel(string.IsNullOrEmpty(text) ? placeholder : text, string.IsNullOrEmpty(text) ? _muted : _body, innerWidth);
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }

        void DrawSkills(float width)
        {
            GUILayout.Label("动作控制", _section);
            DrawSkillGroup("移动控制", MovementSkills, width);
            WrappedLabel("W/S 前后 · A/D 转向 · Q/E 侧移\n松键减速停止，换向时先站稳。", _muted, width);
            GUILayout.Space(10);
            DrawSkillGroup("手势动作", GestureSkills, width);
            DrawSkillGroup("表情切换", EmotionSkills, width);
        }

        void DrawSkillGroup(string title, int[] skills, float width)
        {
            WrappedLabel(title, _muted, width);
            GUI.enabled = _runtime != null;
            var columns = Mathf.Min(skills.Length, Mathf.Max(1, Mathf.FloorToInt(width / 120)));
            for (var position = 0; position < skills.Length; position++)
            {
                var i = skills[position];
                if (position % columns == 0) GUILayout.BeginHorizontal();
                var buttonWidth = position % columns == 0 && position == skills.Length - 1 ? width - 4 : width / columns - 4;
                if (GUILayout.Button(SkillLabels[i], i == SkillLabels.Length - 1 ? _danger : _button, GUILayout.Width(buttonWidth), GUILayout.MinHeight(48)))
                {
                    if (i < 2) TestSkill("gesture", SkillNames[i]);
                    else if (i < 7) TestSkill("emotion", SkillNames[i]);
                    else if (i == 7) TestSkill("movement", "walk", new Dictionary<string, object> { ["distanceM"] = 1f });
                    else if (i == 8) TestSkill("movement", "turn", new Dictionary<string, object> { ["angleDeg"] = 90f });
                    else TestSkill("movement", "stop");
                }
                if (position % columns == columns - 1 || position == skills.Length - 1) GUILayout.EndHorizontal();
            }
            GUI.enabled = true;
            GUILayout.Space(10);
        }

        static readonly int[] MovementSkills = { 7, 8, 9 };
        static readonly int[] GestureSkills = { 0, 1 };
        static readonly int[] EmotionSkills = { 2, 3, 4, 5, 6 };
        static readonly string[] SkillLabels = { "挥手", "张臂", "开心", "难过", "惊讶", "生气", "爱心", "前进 1m", "右转 90°", "停止运动" };
        static readonly string[] SkillNames = { "wave_hands", "open_arms", "happy", "sad", "surprised", "angry", "love" };

        void EnsureStyles()
        {
            if (_panel != null && _styledNight == IsNight) return;
            ReleaseStyleTextures();
            _styledNight = IsNight;
            if (_font == null)
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 20);
            var palette = Palette;
            _body = TextStyle(20, Ink);
            _muted = TextStyle(16, Muted);
            _section = TextStyle(18, Ink, FontStyle.Bold);
            _title = TextStyle(24, Ink, FontStyle.Bold);
            _windowTitle = new GUIStyle(_title) { wordWrap = false, clipping = TextClipping.Clip,
                alignment = TextAnchor.MiddleLeft, padding = new RectOffset(), margin = new RectOffset() };
            _headerSubtitle = TextStyle(14, Muted);
            _headerSubtitle.alignment = TextAnchor.MiddleLeft;
            _headerSubtitle.padding = new RectOffset();
            _headerSubtitle.wordWrap = false;
            _headerSubtitle.clipping = TextClipping.Clip;
            _headerPanel = new GUIStyle { border = new RectOffset(8, 8, 8, 8) };
            _headerPanel.normal.background = Surface(palette.Header);
            _themeTrack = new GUIStyle(_headerPanel);
            _themeTrack.normal.background = Surface(palette.Card);
            _windowButton = new GUIStyle(GUI.skin.button) { border = new RectOffset(8, 8, 8, 8), padding = new RectOffset() };
            _windowButton.normal.background = null;
            _windowButton.hover.background = Surface(palette.Hover);
            _windowButton.active.background = Surface(palette.Pressed);
            _windowButton.focused.background = _windowButton.hover.background;
            _windowClose = new GUIStyle(_windowButton)
            {
                font = _font, fontSize = 24, fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip
            };
            _windowClose.normal.textColor = Ink;
            _windowClose.hover.background = Surface(new Color32(183, 59, 55, 255));
            _windowClose.active.background = Surface(new Color32(151, 41, 38, 255));
            _windowClose.focused.background = _windowClose.hover.background;
            _windowClose.hover.textColor = _windowClose.active.textColor =
                _windowClose.focused.textColor = Color.white;
            _themeChoice = new GUIStyle(_windowButton) { font = _font, fontSize = 16, alignment = TextAnchor.MiddleLeft,
                wordWrap = false, clipping = TextClipping.Clip };
            _themeChoice.normal.textColor = _themeChoice.hover.textColor = _themeChoice.active.textColor =
                _themeChoice.focused.textColor = Muted;
            _themeSelected = new GUIStyle(_themeChoice) { fontStyle = FontStyle.Bold };
            _themeSelected.normal.background = Surface(palette.Selected);
            _themeSelected.normal.textColor = _themeSelected.hover.textColor = _themeSelected.active.textColor =
                _themeSelected.focused.textColor = Accent;
            _themeLabel = TextStyle(16, Muted);
            _themeLabel.alignment = TextAnchor.MiddleLeft;
            _themeLabel.padding = new RectOffset();
            _themeLabel.wordWrap = false;
            _themeLabel.clipping = TextClipping.Clip;
            _themeActiveLabel = new GUIStyle(_themeLabel) { fontStyle = FontStyle.Bold };
            _themeActiveLabel.normal.textColor = Accent;
            _musicButton = new GUIStyle(_windowButton);
            _musicButton.normal.background = Surface(palette.Button);
            _musicLabel = new GUIStyle(_themeActiveLabel);
            _musicLabel.normal.textColor = Ink;
            _musicValue = new GUIStyle(_musicLabel) { alignment = TextAnchor.MiddleRight };
            // Native slider keeps mouse capture; the painter supplies the visible rail and thumb.
            _musicSlider = new GUIStyle { fixedHeight = 32 };
            _musicThumb = new GUIStyle { fixedWidth = 22, fixedHeight = 32 };
            if (_volumeIcon == null) _volumeIcon = Resources.Load<Texture2D>("Workbench/volume-2");
            if (_muteIcon == null) _muteIcon = Resources.Load<Texture2D>("Workbench/volume-x");
            _statusValue = TextStyle(18, Ink, FontStyle.Bold);
            _statusValue.padding = new RectOffset(2, 2, 0, 0);
            _statusValue.wordWrap = false;
            _statusValue.clipping = TextClipping.Clip;
            _statusDot = StatusDot();
            _closeIcon = CloseIcon();
            _panel = new GUIStyle { padding = new RectOffset(18, 18, 18, 18), border = new RectOffset(8, 8, 8, 8) };
            _panel.normal.background = Surface(palette.Surface);
            _card = new GUIStyle { padding = new RectOffset(12, 12, 12, 12), margin = new RectOffset(0, 0, 3, 3), border = new RectOffset(8, 8, 8, 8) };
            _card.normal.background = Surface(palette.Card);
            _button = new GUIStyle(GUI.skin.button)
            {
                font = _font, fontSize = 18, fixedHeight = 0, wordWrap = true,
                padding = new RectOffset(10, 10, 12, 12), margin = new RectOffset(2, 2, 4, 4),
                border = new RectOffset(8, 8, 8, 8), richText = false,
                alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow,
                contentOffset = Vector2.zero
            };
            _button.normal.background = Surface(palette.Button);
            _button.hover.background = Surface(palette.Hover);
            _button.active.background = Surface(palette.Pressed);
            _button.focused.background = _button.hover.background;
            _button.normal.textColor = _button.hover.textColor = _button.active.textColor = _button.focused.textColor = Ink;
            _selected = new GUIStyle(_button);
            _selected.normal.background = Surface(palette.Selected);
            _selected.normal.textColor = Accent;
            _primary = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _primary.normal.background = Surface(Accent);
            _primary.hover.background = Surface(Color.Lerp(Accent, Ink, 0.12f));
            _primary.focused.background = _primary.hover.background;
            _primary.active.background = Surface(Color.Lerp(Accent, Ink, 0.22f));
            _primary.normal.textColor = _primary.hover.textColor = _primary.focused.textColor = _primary.active.textColor = palette.OnAccent;
            _danger = new GUIStyle(_button);
            _danger.normal.background = Surface(palette.Danger);
            _danger.hover.background = Surface(palette.DangerHover);
            _danger.focused.background = _danger.hover.background;
            _danger.active.background = Surface(palette.DangerPressed);
            _danger.normal.textColor = _danger.hover.textColor = _danger.focused.textColor =
                _danger.active.textColor = palette.DangerText;
            _workbenchSkin = Instantiate(GUI.skin);
            _workbenchSkin.hideFlags = HideFlags.HideAndDontSave;
            _workbenchSkin.verticalScrollbar = new GUIStyle(GUI.skin.verticalScrollbar) { fixedWidth = 9 };
            _workbenchSkin.verticalScrollbar.normal.background = Surface(palette.Card);
            _workbenchSkin.verticalScrollbarThumb = new GUIStyle(GUI.skin.verticalScrollbarThumb)
                { border = new RectOffset(4, 4, 4, 4) };
            var thumb = Surface(palette.Scrollbar);
            _workbenchSkin.verticalScrollbarThumb.normal.background = thumb;
            _workbenchSkin.verticalScrollbarThumb.hover.background = thumb;
            _workbenchSkin.verticalScrollbarThumb.active.background = thumb;
        }

        void ReleaseStyleTextures()
        {
            foreach (var texture in _textures)
                if (texture != null)
                {
                    if (Application.isPlaying) Destroy(texture);
                    else DestroyImmediate(texture);
                }
            _textures.Clear();
            if (_workbenchSkin != null)
            {
                if (Application.isPlaying) Destroy(_workbenchSkin);
                else DestroyImmediate(_workbenchSkin);
            }
        }

        Texture2D StatusDot()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(7.5f - Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f))));
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            _textures.Add(texture);
            return texture;
        }

        Texture2D CloseIcon()
        {
            const int size = 32;
            const float halfStroke = size * 1.5f / 14f * 0.5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Min(Mathf.Abs(x - y), Mathf.Abs(x + y - (size - 1))) * 0.70710678f;
                pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(halfStroke + 0.5f - distance));
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            _textures.Add(texture);
            return texture;
        }

        GUIStyle TextStyle(int size, Color color, FontStyle weight = FontStyle.Normal)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                font = _font, fontSize = size, fontStyle = weight, wordWrap = true,
                richText = false, clipping = TextClipping.Overflow,
                alignment = TextAnchor.UpperLeft, contentOffset = Vector2.zero,
                padding = new RectOffset(2, 2, 4, 6),
                margin = new RectOffset(0, 0, 3, 3)
            };
            style.normal.textColor = color;
            return style;
        }

        Texture2D Surface(Color color)
        {
            const int size = 20;
            const float radius = 7f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = Mathf.Max(radius - x, x - (size - 1 - radius), 0);
                var dy = Mathf.Max(radius - y, y - (size - 1 - radius), 0);
                var pixel = color;
                pixel.a *= Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = pixel;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            _textures.Add(texture);
            return texture;
        }

        void OnDestroy()
        {
            UnbindRuntime();
            ReleaseStyleTextures();
            if (_font != null) Destroy(_font);
        }
    }
}
