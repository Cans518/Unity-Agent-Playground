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
        public readonly Rect Information;
        public readonly Rect Operations;
        public readonly Rect SceneWindow;
        public readonly Rect SceneView;
        public readonly Rect CameraViewport;

        WorkbenchLayout(Rect header, Rect information, Rect operations, Rect scene, float width, float height)
        {
            Header = header;
            float buttonWidth = Mathf.Min(46f, header.width / 3f);
            MinimizeButton = new Rect(header.xMax - buttonWidth * 3, header.y, buttonWidth, header.height);
            MaximizeButton = new Rect(header.xMax - buttonWidth * 2, header.y, buttonWidth, header.height);
            CloseButton = new Rect(header.xMax - buttonWidth, header.y, buttonWidth, header.height);
            WindowTitle = new Rect(header.x, header.y, Mathf.Max(0, header.width - buttonWidth * 3 - 12), header.height);
            Information = information;
            Operations = operations;
            SceneWindow = scene;
            var inset = Mathf.Min(8, scene.width * 0.025f, scene.height * 0.04f);
            var titleHeight = Mathf.Min(56, scene.height * 0.22f);
            var footerHeight = Mathf.Min(36, scene.height * 0.14f);
            SceneView = new Rect(scene.x + inset, scene.y + titleHeight,
                Mathf.Max(0.001f, scene.width - inset * 2), Mathf.Max(0.001f, scene.height - titleHeight - footerHeight));
            // IMGUI starts at the top left; Camera.rect starts at the bottom left.
            CameraViewport = new Rect(SceneView.x / width, (height - SceneView.yMax) / height,
                SceneView.width / width, SceneView.height / height);
        }

        public static WorkbenchLayout Calculate(float width, float height)
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            var margin = Mathf.Min(12, width * 0.04f, height * 0.04f);
            var header = new Rect(margin, margin, width - margin * 2, Mathf.Min(44, height * 0.12f));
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
