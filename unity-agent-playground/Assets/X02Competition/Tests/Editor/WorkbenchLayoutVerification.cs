#if UNITY_EDITOR
using System;
using UnityEngine;
using X02Competition.Bootstrap;

public static class WorkbenchLayoutVerification
{
    public static void Run()
    {
        var checks = 0;
        foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(1440, 900), new Vector2(1280, 720),
            new Vector2(1024, 768), new Vector2(960, 600), new Vector2(959, 600), new Vector2(800, 600),
            new Vector2(600, 800), new Vector2(599, 800),
            new Vector2(640, 320), new Vector2(480, 800), new Vector2(320, 240), new Vector2(64, 64),
            new Vector2(720, 6000), new Vector2(640, 2000) })
        foreach (var scale in new[] { 1f, 1.35f })
        {
            var width = size.x / scale;
            var height = size.y / scale;
            var layout = WorkbenchLayout.Calculate(width, height);
            var screen = new Rect(0, 0, width, height);
            RequireInside(layout.Header, screen);
            RequireInside(layout.MusicButton, layout.Header);
            RequireInside(layout.MusicPopup, screen);
            RequireInside(layout.MusicSlider, layout.MusicPopup);
            if (width >= 760 && layout.MusicButton.width < 90)
                throw new Exception("Audio button must fit a visible icon and label.");
            if (width >= 960 && height >= 500 &&
                (layout.MusicSlider.height < 28 || layout.MusicSlider.width < 190))
                throw new Exception("Volume slider has an insufficient click/drag area.");
            if (layout.MusicPopup.Overlaps(layout.SceneView) || layout.MusicPopup.Overlaps(layout.Information) ||
                layout.MusicPopup.Overlaps(layout.Operations))
                throw new Exception("Music popup must stay above the viewport and outside the side panels.");
            RequireInside(layout.Information, screen);
            RequireInside(layout.Operations, screen);
            RequireInside(layout.SceneWindow, screen);
            RequireInside(layout.SceneView, layout.SceneWindow);
            RequireInside(layout.CameraViewport, new Rect(0, 0, 1, 1));
            if (layout.Information.Overlaps(layout.SceneWindow) || layout.Operations.Overlaps(layout.SceneWindow) ||
                layout.Information.Overlaps(layout.Operations) || layout.Header.Overlaps(layout.SceneView))
                throw new Exception("Information, operations or scene regions overlap.");
            if (width >= 960 && (layout.Information.xMax >= layout.SceneWindow.xMin ||
                layout.SceneWindow.xMax >= layout.Operations.xMin))
                throw new Exception("Desktop layout must place information left, scene centre, and operations right.");
            if (width < 960 && (layout.SceneWindow.yMax >= layout.Information.yMin ||
                layout.SceneWindow.yMax >= layout.Operations.yMin))
                throw new Exception("Compact layouts must keep both panels below the scene.");
            if (width >= 600 && width < 960 && layout.Information.xMax >= layout.Operations.xMin)
                throw new Exception("Compact information and operations columns overlap.");
            if (width < 600 && layout.Information.yMax >= layout.Operations.yMin)
                throw new Exception("Portrait information and operations regions overlap.");
            var viewport = layout.CameraViewport;
            var mapped = new Rect(viewport.x * width, (1 - viewport.yMax) * height, viewport.width * width, viewport.height * height);
            if (Vector2.Distance(mapped.position, layout.SceneView.position) > 0.001f ||
                Vector2.Distance(mapped.size, layout.SceneView.size) > 0.001f)
                throw new Exception("Camera and GUI coordinate systems disagree.");
            checks++;
        }
        Debug.Log("WORKBENCH_LAYOUT_VERIFICATION_PASSED: " + checks + " three-column/compact/portrait/DPI layouts, independent information and operations bounds, non-overlap and camera coordinate conversion.");
    }

    static void RequireInside(Rect inner, Rect outer)
    {
        const float tolerance = 0.001f;
        if (inner.width <= 0 || inner.height <= 0 || inner.xMin < outer.xMin - tolerance ||
            inner.yMin < outer.yMin - tolerance || inner.xMax > outer.xMax + tolerance || inner.yMax > outer.yMax + tolerance)
            throw new Exception("Invalid workbench bounds: " + inner + " within " + outer);
    }
}
#endif
