#if UNITY_EDITOR
using System;
using UnityEngine;
using X02Competition.Bootstrap;

public static class DesktopWindowVerification
{
    public static void Run()
    {
        if (DesktopWindow.PreferredSize(2560, 1600) != new Vector2Int(2400, 1440))
            throw new Exception("Large desktop did not receive the 2400x1440 default.");
        foreach (var area in new[] { new Vector2Int(1920, 1040), new Vector2Int(1366, 728),
            new Vector2Int(800, 560), new Vector2Int(1, 1) })
        {
            var size = DesktopWindow.PreferredSize(area.x, area.y);
            if (size.x <= 0 || size.y <= 0 || size.x > area.x || size.y > area.y)
                throw new Exception("Default window escaped the desktop work area.");
        }
        foreach (var option in new[] { "-screen-width", "-screen-height", "-screen-fullscreen",
            "-window-mode", "-popupwindow", "-parentHWND", "-SCREEN-WIDTH=1280" })
            if (!DesktopWindow.HasWindowOverride(new[] { "player.exe", option, "1280" }))
                throw new Exception("Explicit window option ignored: " + option);
        if (DesktopWindow.HasWindowOverride(new[] { "player.exe", "-logFile", "player.log", "-monitor", "2" }))
            throw new Exception("Unrelated options suppressed the window default.");
        if (!DesktopWindow.HasParentWindow(new[] { "player.exe", "-PARENTHWND=123" }) ||
            DesktopWindow.HasParentWindow(new[] { "player.exe", "-screen-width", "1280" }))
            throw new Exception("Embedded window detection confused sizing overrides with a parent window.");
        foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 900),
            new Vector2Int(800, 600), new Vector2Int(480, 800), new Vector2Int(320, 240) })
        {
            var layout = WorkbenchLayout.Calculate(size.x, size.y);
            var buttons = new[] { layout.ThemeSwitch, layout.MusicButton, layout.MinimizeButton, layout.MaximizeButton, layout.CloseButton };
            foreach (var button in buttons)
                if (button.width <= 0 || button.xMin < layout.Header.xMin || button.xMax > layout.Header.xMax ||
                    button.yMin < layout.Header.yMin || button.yMax > layout.Header.yMax ||
                    button.Overlaps(layout.WindowTitle) || button.Overlaps(layout.SceneView))
                    throw new Exception("Window controls escaped their header or covered title/scene.");
            for (int i = 0; i < buttons.Length; i++)
            for (int j = i + 1; j < buttons.Length; j++)
                if (buttons[i].Overlaps(buttons[j])) throw new Exception("Theme/window buttons overlap.");
        }
        WorkbenchLayoutVerification.Run();
        Debug.Log("DESKTOP_WINDOW_VERIFICATION_PASSED: defaults, overrides, embedding and custom title-bar layout.");
    }
}
#endif
