using UnityEngine;

namespace X02Competition.Bootstrap
{
    /// <summary>Semantic colors shared by the workbench and its custom title bar.</summary>
    public sealed class WorkbenchPalette
    {
        public Color Canvas { get; private set; }
        public Color Surface { get; private set; }
        public Color Header { get; private set; }
        public Color Card { get; private set; }
        public Color Border { get; private set; }
        public Color Ink { get; private set; }
        public Color Muted { get; private set; }
        public Color Accent { get; private set; }
        public Color OnAccent { get; private set; }
        public Color Button { get; private set; }
        public Color Hover { get; private set; }
        public Color Pressed { get; private set; }
        public Color Selected { get; private set; }
        public Color Scrollbar { get; private set; }
        public Color Danger { get; private set; }
        public Color DangerHover { get; private set; }
        public Color DangerPressed { get; private set; }
        public Color DangerText { get; private set; }
        public Color Ready { get; private set; }
        public Color Waiting { get; private set; }
        public Color Off { get; private set; }

        public static readonly WorkbenchPalette Day = new WorkbenchPalette
        {
            Canvas = Rgb(233, 239, 232), Surface = Rgb(251, 252, 248), Header = Rgb(250, 253, 248),
            Card = Rgb(239, 244, 237), Border = Rgb(212, 225, 211),
            Ink = Rgb(38, 55, 46), Muted = Rgb(92, 110, 99),
            Accent = Rgb(52, 101, 76), OnAccent = Color.white,
            Button = Rgb(231, 238, 228), Hover = Rgb(218, 231, 215), Pressed = Rgb(196, 216, 194),
            Selected = Rgb(213, 233, 214), Scrollbar = Rgb(153, 177, 155),
            Danger = Rgb(246, 231, 224), DangerHover = Rgb(239, 211, 202),
            DangerPressed = Rgb(224, 188, 177), DangerText = Rgb(139, 53, 44),
            Ready = Rgb(51, 126, 77), Waiting = Rgb(164, 110, 28), Off = Rgb(106, 125, 113)
        };

        public static readonly WorkbenchPalette Night = new WorkbenchPalette
        {
            Canvas = Rgb(14, 24, 30), Surface = Rgb(24, 39, 46), Header = Rgb(25, 43, 48),
            Card = Rgb(32, 51, 58), Border = Rgb(48, 73, 79),
            Ink = Rgb(230, 240, 237), Muted = Rgb(168, 189, 187),
            Accent = Rgb(154, 214, 184), OnAccent = Rgb(19, 42, 33),
            Button = Rgb(39, 61, 66), Hover = Rgb(49, 78, 80), Pressed = Rgb(63, 97, 94),
            Selected = Rgb(48, 79, 68), Scrollbar = Rgb(83, 117, 119),
            Danger = Rgb(76, 45, 45), DangerHover = Rgb(96, 51, 50),
            DangerPressed = Rgb(118, 58, 55), DangerText = Rgb(255, 184, 168),
            Ready = Rgb(136, 213, 164), Waiting = Rgb(234, 193, 120), Off = Rgb(146, 171, 167)
        };

        static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}
