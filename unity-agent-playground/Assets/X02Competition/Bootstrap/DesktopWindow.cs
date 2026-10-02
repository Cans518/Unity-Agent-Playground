using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace X02Competition.Bootstrap
{
    /// <summary>Own the desktop window size, custom title bar and native window actions.</summary>
    public sealed class DesktopWindow : MonoBehaviour
    {
        public const string Title = "X2 养老仿真工作台";
        public const int DefaultWidth = 1920;
        public const int DefaultHeight = 1080;
        public static DesktopWindow Instance { get; private set; }
        public bool Available { get; private set; }
        public bool IsMaximized
        {
            get
            {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                return Available && Native.IsZoomed(_window);
#else
                return false;
#endif
            }
        }
        IntPtr _window;
        int _originalStyle;
        bool _quitting;
        float _nextWindowCheck;
        static readonly string[] WindowOptions = { "-screen-width", "-screen-height", "-screen-fullscreen",
            "-window-mode", "-popupwindow", "-parentHWND" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
#if UNITY_STANDALONE
            if (!Application.isEditor && !Application.isBatchMode &&
                !HasParentWindow(Environment.GetCommandLineArgs()))
                new GameObject("Desktop window setup").AddComponent<DesktopWindow>();
#endif
        }

        IEnumerator Start()
        {
            if (Instance != null) { Destroy(gameObject); yield break; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (!HasWindowOverride(Environment.GetCommandLineArgs()))
            {
                var display = Screen.mainWindowDisplayInfo;
                var workArea = display.workArea;
                if (workArea.width <= 0 || workArea.height <= 0)
                    workArea = new RectInt(0, 0, Mathf.Max(1, display.width), Mathf.Max(1, display.height));
                var size = PreferredSize(workArea.width, workArea.height);
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
                // Unity applies resolution changes at the end of the frame.
                yield return null;
                var position = new Vector2Int(workArea.x + (workArea.width - size.x) / 2,
                    workArea.y + (workArea.height - size.y) / 2);
                yield return Screen.MoveMainWindowTo(in display, position);
            }
            yield return null;
            RefreshWindow();
        }

        void Update()
        {
            if (Instance != this || Time.unscaledTime < _nextWindowCheck) return;
            _nextWindowCheck = Time.unscaledTime + 0.5f;
            // Unity can recreate its frame when switching display modes.
            RefreshWindow();
        }

        void RefreshWindow()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (_window == IntPtr.Zero || !Native.IsWindow(_window))
            {
                _window = Native.FindPlayerWindow();
                if (_window == IntPtr.Zero) { Available = false; return; }
                _originalStyle = Native.GetWindowLong(_window, Native.StyleIndex);
                if (!Native.SetWindowText(_window, Title))
                    Debug.LogWarning("[DesktopWindow] Unable to set window title: " + Marshal.GetLastWin32Error());
            }
            int style = Native.GetWindowLong(_window, Native.StyleIndex);
            if ((style & Native.Caption) != 0 && !Screen.fullScreen)
            {
                // Keep the sizing frame and system commands (Alt+F4/taskbar),
                // while removing the native caption and its visible buttons.
                int customStyle = style & ~Native.Caption;
                Native.GetClientRect(_window, out var client);
                Native.SetWindowLong(_window, Native.StyleIndex, customStyle);
                if (Native.GetWindowLong(_window, Native.StyleIndex) != customStyle)
                {
                    Debug.LogWarning("[DesktopWindow] Unable to remove native caption: " + Marshal.GetLastWin32Error());
                    Available = false;
                    return;
                }
                uint flags = Native.FrameChanged | Native.NoMove | Native.NoZOrder | Native.NoActivate;
                if (Native.IsZoomed(_window) || Native.IsIconic(_window))
                    flags |= Native.NoSize;
                else
                    Native.AdjustWindowRectEx(ref client, customStyle, false,
                        Native.GetWindowLong(_window, Native.ExStyleIndex));
                if (!Native.SetWindowPos(_window, IntPtr.Zero, 0, 0,
                    client.Right - client.Left, client.Bottom - client.Top, flags))
                    Debug.LogWarning("[DesktopWindow] Unable to refresh window frame: " + Marshal.GetLastWin32Error());
            }
            Available = true;
#endif
        }

        public void Minimize()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (Available) Native.ShowWindow(_window, 6);
#endif
        }

        public void ToggleMaximize()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (Available) Native.ShowWindow(_window, IsMaximized ? 9 : 3);
#endif
        }

        public void BeginDrag()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!Available) return;
            Native.ReleaseCapture();
            Native.SendMessage(_window, 0x00A1, new IntPtr(2), IntPtr.Zero); // WM_NCLBUTTONDOWN / HTCAPTION
#endif
        }

        public void Close()
        {
            if (Available) Application.Quit();
        }

        void OnApplicationQuit() => _quitting = true;

        void OnDestroy()
        {
            if (Instance != this) return;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!_quitting && _window != IntPtr.Zero && Native.IsWindow(_window))
            {
                Native.SetWindowLong(_window, Native.StyleIndex, _originalStyle);
                Native.SetWindowPos(_window, IntPtr.Zero, 0, 0, 0, 0,
                    Native.FrameChanged | Native.NoMove | Native.NoSize | Native.NoZOrder | Native.NoActivate);
            }
#endif
            Instance = null;
        }

        public static Vector2Int PreferredSize(int availableWidth, int availableHeight)
        {
            availableWidth = Mathf.Max(1, availableWidth);
            availableHeight = Mathf.Max(1, availableHeight);
            var horizontalMargin = Mathf.Min(48, availableWidth / 10);
            var verticalMargin = Mathf.Min(80, availableHeight / 10);
            return new Vector2Int(Mathf.Min(DefaultWidth, availableWidth - horizontalMargin),
                Mathf.Min(DefaultHeight, availableHeight - verticalMargin));
        }

        public static bool HasWindowOverride(string[] arguments)
        {
            foreach (var argument in arguments)
            foreach (var option in WindowOptions)
                if (string.Equals(argument, option, StringComparison.OrdinalIgnoreCase) ||
                    argument.StartsWith(option + "=", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static bool HasParentWindow(string[] arguments)
        {
            foreach (var argument in arguments)
                if (string.Equals(argument, "-parentHWND", StringComparison.OrdinalIgnoreCase) ||
                    argument.StartsWith("-parentHWND=", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        static class Native
        {
            public const int StyleIndex = -16, ExStyleIndex = -20, Caption = 0x00C00000;
            public const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 0x10, FrameChanged = 0x20;
            [StructLayout(LayoutKind.Sequential)]
            public struct WindowRect { public int Left, Top, Right, Bottom; }
            delegate bool EnumWindowCallback(IntPtr window, IntPtr context);

            public static IntPtr FindPlayerWindow()
            {
                var result = IntPtr.Zero;
                uint process = GetCurrentProcessId();
                EnumWindows((window, context) =>
                {
                    GetWindowThreadProcessId(window, out var owner);
                    if (owner != process) return true;
                    var name = new StringBuilder(64);
                    GetClassName(window, name, name.Capacity);
                    if (name.ToString() != "UnityWndClass") return true;
                    result = window;
                    return false;
                }, IntPtr.Zero);
                return result;
            }

            // GWL_STYLE / GWL_EXSTYLE are 32-bit values on both Windows architectures.
            [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr window, int index);
            [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)] public static extern int SetWindowLong(IntPtr window, int index, int value);
            [DllImport("user32.dll", EntryPoint = "SetWindowTextW", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetWindowText(IntPtr window, string text);
            [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
            [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
            [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
            [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr window);
            [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
            [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out WindowRect rect);
            [DllImport("user32.dll")] public static extern bool AdjustWindowRectEx(ref WindowRect rect, int style, bool menu, int extendedStyle);
            [DllImport("user32.dll")] public static extern bool ReleaseCapture();
            [DllImport("user32.dll", EntryPoint = "SendMessageW")] public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
            [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowCallback callback, IntPtr context);
            [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
            [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int count);
            [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        }
#endif
    }
}
