using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Ripple
{
    internal sealed partial class Widget : Window
    {
        private static SolidColorBrush Solid(Color color)
        {
            return new SolidColorBrush(color);
        }

        protected override void OnRender(DrawingContext canvas)
        {
            base.OnRender(canvas);
            canvas.PushTransform(new ScaleTransform(Width / DesignWidth, Height / DesignHeight));
            DrawBackground(canvas);
            DrawCover(canvas);
            DrawLabel(canvas, title, 165, 11, 24, true);
            DrawLabel(canvas, DateTime.Now < noticeUntil ? notice : artist, 166, 45, 16, false);
            DrawLabel(canvas, "...", 426, 6, 18, false);
            DrawControls(canvas);
            canvas.Pop();
        }

        private void DrawLabel(DrawingContext canvas, string value, double x, double y, double size, bool bold)
        {
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
            var label = new FormattedText(value ?? "", CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, face, size, Solid(palette.Text), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            label.MaxTextWidth = bold ? 254 : 282;
            label.MaxLineCount = 1;
            label.Trimming = TextTrimming.CharacterEllipsis;
            canvas.DrawText(label, new Point(x, y));
        }

        private void DrawBackground(DrawingContext canvas)
        {
            var frame = new RectangleGeometry(new Rect(1, 1, 458, 158), 21, 21);
            var tint = Palette.Mix(palette.Surface, palette.Accent, .13);
            canvas.PushClip(frame);
            canvas.DrawGeometry(new LinearGradientBrush(palette.Surface, tint, 45), null, frame);

            // Offset translucent curves to form the soft ribbon behind the controls.
            for (int layer = 0; layer < 10; layer++)
            {
                var path = new StreamGeometry();
                using (var curve = path.Open())
                {
                    curve.BeginFigure(new Point(120, 98 + layer * 2), false, false);
                    double offset = Math.Sin(phase + layer * .19) * 29;
                    curve.BezierTo(new Point(250, 204 + offset), new Point(339, 33 - offset),
                        new Point(480, 79 + layer * 3), true, false);
                }
                var brush = Solid(palette.Accent);
                brush.Opacity = .055 + layer * .012;
                canvas.DrawGeometry(null, new Pen(brush, 12 - layer), path);
            }
            canvas.Pop();
            var border = Solid(Palette.Mix(palette.Surface, palette.Text, .25));
            canvas.DrawGeometry(null, new Pen(border, 1), frame);
        }

        private void DrawCover(DrawingContext canvas)
        {
            var bounds = new Rect(13, 13, 134, 134);
            canvas.PushClip(new RectangleGeometry(bounds, 13, 13));
            if (cover != null)
            {
                canvas.DrawImage(cover, bounds);
            }
            else
            {
                var tint = Palette.Mix(palette.Surface, palette.Accent, .4);
                canvas.DrawRectangle(new LinearGradientBrush(tint, palette.Surface, 65), null, bounds);
                for (int bar = 0; bar < 19; bar++)
                {
                    double height = 7 + Math.Abs(Math.Sin(bar * .55 + phase)) * 30;
                    var rect = new Rect(24 + bar * 6, 80 - height, 3, height * 2);
                    canvas.DrawRoundedRectangle(Solid(palette.Accent), null, rect, 2, 2);
                }
            }
            canvas.Pop();
        }

        private static readonly Geometry PlayIcon = Geometry.Parse("M296,112 L311,122 296,132Z");
        private static readonly Geometry SkipIcons = Geometry.Parse(
            "M212,113 H215 V131 H212Z M216,122 L231,113 V131Z M389,113 H392 V131 H389Z M388,122 L373,113 V131Z");

        private void DrawControls(DrawingContext canvas)
        {
            var track = Solid(Palette.Mix(palette.Surface, palette.Text, .29));
            var accent = Solid(palette.Accent);
            canvas.DrawRoundedRectangle(track, null, new Rect(167, 81, 270, 5), 3, 3);
            canvas.DrawRoundedRectangle(accent, null, new Rect(167, 81, 270 * progress, 5), 3, 3);
            canvas.DrawEllipse(accent, null, new Point(302, 122), 22, 22);
            var ink = Solid(Palette.Brightness(palette.Accent) > 140 ? Colors.Black : Colors.White);
            if (playing)
            {
                canvas.DrawRoundedRectangle(ink, null, new Rect(295, 113, 5, 18), 1, 1);
                canvas.DrawRoundedRectangle(ink, null, new Rect(305, 113, 5, 18), 1, 1);
            }
            else
            {
                canvas.DrawGeometry(ink, null, PlayIcon);
            }
            canvas.DrawGeometry(Solid(palette.Text), null, SkipIcons);
        }
    }
}
