using UnityEngine;

namespace X02Competition.Bootstrap
{
    /// <summary>Shared logical-pixel layout for IMGUI chrome and the camera's normalized viewport.</summary>
    public readonly struct WorkbenchLayout
    {
        public readonly Rect Header;
        public readonly Rect WindowTitle;
        public readonly Rect MinimizeButton;
        public readonly Rect MaximizeButton;
        public readonly Rect CloseButton;
        public readonly Rect ThemeSwitch;
        public readonly Rect MusicButton;
        public readonly Rect MusicPopup;
        public readonly Rect MusicSlider;
        public readonly Rect Information;
        public readonly Rect Operations;
        public readonly Rect SceneWindow;
        public readonly Rect SceneView;
        public readonly Rect CameraViewport;

        WorkbenchLayout(Rect header, Rect information, Rect operations, Rect scene, float width, float height)
        {
            Header = header;
            bool compact = width < 760;
            float padding = Mathf.Min(12f, header.width * 0.025f);
            float buttonWidth = Mathf.Min(42f, header.width / 4f);
            float buttonGap = Mathf.Min(4f, header.width * 0.01f);
            float buttonHeight = Mathf.Min(40f, header.height * (compact ? 0.42f : 0.65f));
            if (compact)
                buttonHeight = Mathf.Min(buttonHeight, Mathf.Max(0.001f,
                    (header.height - padding * 2 - Mathf.Min(4f, header.height * 0.08f)) * 0.5f));
            float buttonY = compact ? header.y + padding : header.center.y - buttonHeight * 0.5f;
            float controlsLeft = header.xMax - padding - buttonWidth * 3 - buttonGap * 2;
            MinimizeButton = new Rect(controlsLeft, buttonY, buttonWidth, buttonHeight);
            MaximizeButton = new Rect(controlsLeft + buttonWidth + buttonGap, buttonY, buttonWidth, buttonHeight);
            CloseButton = new Rect(header.xMax - padding - buttonWidth, buttonY, buttonWidth, buttonHeight);
            float musicWidth = Mathf.Min(96f, header.width * 0.28f);
            float musicGap = Mathf.Min(12f, header.width * 0.02f);
            float themeWidth = Mathf.Min(160f, header.width - padding * 2 - musicWidth - musicGap);
            if (compact)
            {
                ThemeSwitch = new Rect(header.x + padding, header.yMax - padding - buttonHeight, themeWidth, buttonHeight);
                MusicButton = new Rect(header.xMax - padding - musicWidth, ThemeSwitch.y, musicWidth, buttonHeight);
                WindowTitle = new Rect(header.x + padding, buttonY, Mathf.Max(0, controlsLeft - header.x - padding * 2), buttonHeight);
            }
            else
            {
                ThemeSwitch = new Rect(controlsLeft - 24 - themeWidth, buttonY, themeWidth, buttonHeight);
                MusicButton = new Rect(ThemeSwitch.x - musicGap - musicWidth, buttonY, musicWidth, buttonHeight);
                WindowTitle = new Rect(header.x + padding, header.y + padding,
                    Mathf.Max(0, MusicButton.x - header.x - padding - 16), header.height - padding * 2);
            }
            Information = information;
            Operations = operations;
            SceneWindow = scene;
            var inset = Mathf.Min(8, scene.width * 0.025f, scene.height * 0.04f);
            var titleHeight = Mathf.Min(56, scene.height * 0.22f);
            var footerHeight = Mathf.Min(36, scene.height * 0.14f);
            SceneView = new Rect(scene.x + inset, scene.y + titleHeight,
                Mathf.Max(0.001f, scene.width - inset * 2), Mathf.Max(0.001f, scene.height - titleHeight - footerHeight));
            float popupWidth = Mathf.Min(260f, scene.width);
            float popupHeight = Mathf.Max(0.001f, Mathf.Min(60f, SceneView.yMin - header.yMax - 8f));
            MusicPopup = new Rect(Mathf.Clamp(MusicButton.xMax - popupWidth, scene.xMin, scene.xMax - popupWidth),
                header.yMax + 4, popupWidth, popupHeight);
            float popupPadding = Mathf.Min(14f, popupWidth * 0.1f);
            float sliderHeight = Mathf.Min(32f, popupHeight * 0.6f);
            MusicSlider = new Rect(MusicPopup.x + popupPadding,
                MusicPopup.yMax - sliderHeight - Mathf.Min(4f, popupHeight * 0.06f),
                popupWidth - popupPadding * 2, sliderHeight);
            // IMGUI starts at the top left; Camera.rect starts at the bottom left.
            CameraViewport = new Rect(SceneView.x / width, (height - SceneView.yMax) / height,
                SceneView.width / width, SceneView.height / height);
        }

        public static WorkbenchLayout Calculate(float width, float height)
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            var margin = Mathf.Min(12, width * 0.04f, height * 0.04f);
            var header = new Rect(margin, margin, width - margin * 2,
                Mathf.Min(width < 760 ? 108f : 76f, height * 0.28f));
            var top = header.yMax + margin;
            var availableWidth = width - margin * 2;
            var availableHeight = height - top - margin;
            var gap = Mathf.Min(12, availableHeight * 0.05f, width * 0.04f);
            Rect information, operations, scene;
            if (width >= 960)
            {
                var informationWidth = Mathf.Clamp(width * 0.25f, 320, 400);
                var operationsWidth = Mathf.Clamp(width * 0.22f, 300, 360);
                information = new Rect(margin, top, informationWidth, availableHeight);
                operations = new Rect(width - margin - operationsWidth, top, operationsWidth, availableHeight);
                scene = new Rect(information.xMax + gap, top, operations.x - information.xMax - gap * 2, availableHeight);
            }
            else
            {
                var sceneHeight = Mathf.Min(Mathf.Clamp(availableHeight * 0.40f, 160, 360), availableHeight * 0.48f);
                scene = new Rect(margin, top, availableWidth, sceneHeight);
                var panelsTop = scene.yMax + gap;
                var panelsHeight = availableHeight - sceneHeight - gap;
                if (width >= 600)
                {
                    var panelWidth = (availableWidth - gap) / 2;
                    information = new Rect(margin, panelsTop, panelWidth, panelsHeight);
                    operations = new Rect(information.xMax + gap, panelsTop, panelWidth, panelsHeight);
                }
                else
                {
                    var panelHeight = (panelsHeight - gap) / 2;
                    information = new Rect(margin, panelsTop, availableWidth, panelHeight);
                    operations = new Rect(margin, information.yMax + gap, availableWidth, panelHeight);
                }
            }
            return new WorkbenchLayout(header, information, operations, scene, width, height);
        }
    }
}
