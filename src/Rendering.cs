using System;
using System.Globalization;
using System.Linq;
using System.Windows.Media.Imaging;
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
            new WidgetRenderer {
                palette = palette, Cover = cover ?? pendingCover, OldCover = previousCover, Title = title,
                Artist = DateTime.Now < noticeUntil ? notice : artist, Playing = playing,
                Phase = phase, Progress = progress, Settings = studioSettings,
                TransitionProgress = transitionProgress, Audio = CurrentAudio()
            }.Draw(canvas, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            canvas.Pop();
        }
    }

    internal sealed class WidgetRenderer
    {
        internal Palette palette;
        internal BitmapSource Cover, OldCover;
        internal string Title, Artist;
        internal bool Playing;
        internal double Phase, Progress, TransitionProgress = 1;
        internal StudioSettings Settings;
        internal AudioFrame Audio;
        private double dpi, flashOpacity;
        private static SolidColorBrush Solid(Color color) { return new SolidColorBrush(color); }

        internal void Draw(DrawingContext canvas, double pixelsPerDip)
        {
            dpi = pixelsPerDip;
            DrawBackground(canvas);
            DrawCover(canvas);
            DrawLabel(canvas, Title, 165, 11, 24, true);
            DrawLabel(canvas, Artist, 166, 45, 16, false);
            DrawLabel(canvas, "...", 426, 6, 18, false);
            DrawControls(canvas);
        }

        private void DrawLabel(DrawingContext canvas, string value, double x, double y, double size, bool bold)
        {
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
            var label = new FormattedText(value ?? "", CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, face, size, Solid(palette.Text), dpi);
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

            flashOpacity = 0;
            foreach (var effect in Settings.Visual.Effects)
                if (effect.Enabled) DrawEffect(canvas, effect, false);
            if (TransitionProgress < 1)
                foreach (var effect in Settings.Transition.Effects)
                    if (effect.Enabled) DrawEffect(canvas, effect, true);
            if (flashOpacity > 0)
            {
                var flash = Solid(palette.Accent); flash.Opacity = flashOpacity;
                canvas.DrawRectangle(flash, null, new Rect(150, 0, 310, 160));
            }
            canvas.Pop();
            var border = Solid(Palette.Mix(palette.Surface, palette.Text, .25));
            canvas.DrawGeometry(null, new Pen(border, 1), frame);
        }

        private void OriginalRibbon(DrawingContext canvas, Effect effect)
        {
            int layers = Math.Max(1, Math.Min(Settings.LowPower ? 6 : 24, effect.Count * 2));
            // Audio-reactive mode makes the classic ribbon visibly flex, widen and breathe on hits.
            double beat = Settings.Visual.Reactive && Playing ? Audio.Beat * Math.Min(1, effect.Strength / .55) : 0;
            double bass = Settings.Visual.Reactive && Playing ? Audio.Bass * effect.Strength : 0;
            double swell = 1 + .35 * bass + 1.35 * beat;
            double spread = 1 + .55 * beat;
            for (int layer = 0; layer < layers; layer++)
            {
                var path = new StreamGeometry();
                using (var curve = path.Open())
                {
                    curve.BeginFigure(new Point(120, 98 + layer * 2 * spread), false, false);
                    double offset = Math.Sin(Phase * effect.Speed + layer * .19) * 29 * effect.Strength / .55 * swell;
                    curve.BezierTo(new Point(250, 204 + offset), new Point(339, 33 - offset),
                        new Point(480, 79 + layer * 3 * spread), true, false);
                }
                var brush = Solid(palette.Accent);
                brush.Opacity = Math.Min(1, (.055 + layer * .012) * effect.Opacity / .65 * (1 + .85 * beat));
                canvas.DrawGeometry(null, new Pen(brush, Math.Max(.5, (12 - layer) * effect.Thickness / 2 * (1 + .55 * beat))), path);
            }
        }

        private void DrawEffect(DrawingContext canvas, Effect e, bool transition)
        {
            double t = StudioSettings.Ease(TransitionProgress, Settings.Transition.Easing);
            double envelope = transition ? Math.Sin(Math.PI * t) : 1;
            double p = Phase * e.Speed;
            double strength = e.Strength * envelope, opacity = e.Opacity * envelope;
            int count = Settings.LowPower ? Math.Min(e.Count, 8) : e.Count;
            var brush = Solid(palette.Accent);
            switch (e.Kind)
            {
                case "Original ribbon": OriginalRibbon(canvas, e); break;
                case "Wave lines":
                    double lineBeat = Settings.Visual.Reactive && Playing ? Audio.Beat * Math.Min(1, e.Strength / .55) : 0;
                    double lineBass = Settings.Visual.Reactive && Playing ? Audio.Bass * e.Strength : 0;
                    double waveScale = 1 + .35 * lineBass + 1.50 * lineBeat;
                    double lineSpread = 1 + .60 * lineBeat;
                    for (int line = 0; line < count; line++)
                    {
                        var path = new StreamGeometry();
                        using (var curve = path.Open())
                        {
                            curve.BeginFigure(new Point(140, 80 + line * 3 * lineSpread), false, false);
                            for (int x = 140; x <= 480; x += Settings.LowPower ? 16 : 8)
                            {
                                double y = 80 + (line - count / 2.0) * 4 * lineSpread + Math.Sin(x / 45.0 + p + line * .35) *
                                    (9 + 25 * strength) * waveScale;
                                curve.LineTo(new Point(x, y), true, false);
                            }
                        }
                        brush = Solid(palette.Accent); brush.Opacity = Math.Min(.90, opacity * .45 * (1 + 1.3 * lineBeat));
                        canvas.DrawGeometry(null, new Pen(brush, e.Thickness * (1 + .65 * lineBeat)), path);
                    }
                    break;
                case "Spectrum":
                    for (int i = 0; i < count; i++)
                    {
                        int band = i * Audio.Bands.Length / count;
                        double height = 4 + 66 * Audio.Bands[band] * strength;
                        brush = Solid(palette.Accent); brush.Opacity = opacity * .5;
                        double step = 305.0 / count;
                        canvas.DrawRoundedRectangle(brush, null, new Rect(150 + i * step, 153 - height,
                            Math.Min(step - .5, Math.Max(1, step * e.Thickness / 3)), height), 3, 3);
                    }
                    break;
                case "Soft glow":
                    var glow = new RadialGradientBrush(palette.Accent, Color.FromArgb(0, palette.Accent.R, palette.Accent.G, palette.Accent.B));
                    glow.Opacity = Math.Min(.5, opacity * strength * (.45 + .15 * Math.Sin(p)));
                    canvas.DrawEllipse(glow, null, new Point(320, 80), 165, 74);
                    break;
                case "Beat pulse":
                    // A localized expanding ring makes bass hits legible even with subtle album colours.
                    // This is a geometric pulse with a soft decay, not a full-widget flash.
                    double hit = !Playing ? 0 : Settings.Visual.Reactive ? Audio.Beat :
                        Math.Pow(.5 + .5 * Math.Sin(p * 3), 4);
                    double impact = hit * Math.Min(1, strength / .55);
                    if (impact > .01 && opacity > 0)
                    {
                        var pulseGlow = new RadialGradientBrush(palette.Accent, Color.FromArgb(0, palette.Accent.R, palette.Accent.G, palette.Accent.B));
                        pulseGlow.Opacity = Math.Min(.42, opacity * impact * .6);
                        canvas.DrawEllipse(pulseGlow, null, new Point(318, 82), 125 + 45 * impact, 52 + 20 * impact);
                        var pulseBrush = Solid(Palette.Mix(palette.Accent, palette.Text, .18));
                        pulseBrush.Opacity = Math.Min(.75, opacity * impact);
                        double radius = 72 + 70 * impact;
                        canvas.DrawEllipse(null, new Pen(pulseBrush, 1 + 4 * impact), new Point(318, 82), radius, radius * .43);
                        var echo = Solid(palette.Accent); echo.Opacity = pulseBrush.Opacity * .28;
                        canvas.DrawEllipse(null, new Pen(echo, 1 + 2 * impact), new Point(318, 82), radius + 16, (radius + 16) * .43);
                    }
                    break;
                case "Particles":
                    brush.Opacity = opacity * .45;
                    for (int i = 0; i < count; i++)
                    {
                        double x = 151 + ((i * 97.31 + p * 22) % 304);
                        double y = 15 + ((i * 43.7 + 16 * Math.Sin(p + i)) % 125 + 125) % 125;
                        double radius = .6 + e.Thickness * (.2 + strength * .7);
                        canvas.DrawEllipse(brush, null, new Point(x, y), radius, radius);
                    }
                    break;
                case "Ripple sweep":
                    brush.Opacity = opacity * .45;
                    for (int i = 0; i < count; i++)
                    {
                        double radius = Math.Max(0, (t * 1.4 - i * .06) * 380);
                        if (radius > 0) canvas.DrawEllipse(null, new Pen(brush, e.Thickness), new Point(80, 80), radius, radius);
                    }
                    break;
                case "Soft flash":
                    // Soft low-frequency accent pulse, never a bright or full-screen strobe.
                    double wave = transition ? envelope : .5 + .5 * Math.Sin(Phase * Math.Min(2, e.Speed));
                    flashOpacity = StudioSettings.CombineFlash(flashOpacity, opacity * strength * wave * .15);
                    break;
            }
        }

        private void DrawCover(DrawingContext canvas)
        {
            var bounds = new Rect(13, 13, 134, 134);
            canvas.PushClip(new RectangleGeometry(bounds, 13, 13));
            if (Cover != null)
            {
                if (OldCover != null && TransitionProgress < 1)
                {
                    double t = StudioSettings.Ease(TransitionProgress, Settings.Transition.Easing);
                    bool fade = HasTransition("Artwork crossfade"), slide = HasTransition("Artwork slide"), dissolve = HasTransition("Dissolve");
                    if (fade || slide || dissolve)
                    {
                        canvas.DrawImage(OldCover, bounds);
                        if (slide) canvas.PushTransform(new TranslateTransform((1 - t) * bounds.Width, 0));
                        if (fade) canvas.PushOpacity(t);
                        if (dissolve)
                        {
                            var tiles = new GeometryGroup();
                            const int cells = 8;
                            for (int y = 0; y < cells; y++)
                                for (int x = 0; x < cells; x++)
                                    if (((x * 19 + y * 37) % 64) / 64.0 < t)
                                        tiles.Children.Add(new RectangleGeometry(new Rect(bounds.X + x * bounds.Width / cells,
                                            bounds.Y + y * bounds.Height / cells, bounds.Width / cells, bounds.Height / cells)));
                            canvas.PushClip(tiles);
                        }
                        canvas.DrawImage(Cover, bounds);
                        if (dissolve) canvas.Pop();
                        if (fade) canvas.Pop();
                        if (slide) canvas.Pop();
                    }
                    else canvas.DrawImage(Cover, bounds);
                }
                else canvas.DrawImage(Cover, bounds);
            }
            else
            {
                var tint = Palette.Mix(palette.Surface, palette.Accent, .4);
                canvas.DrawRectangle(new LinearGradientBrush(tint, palette.Surface, 65), null, bounds);
                for (int bar = 0; bar < 19; bar++)
                {
                    double height = 7 + Math.Abs(Math.Sin(bar * .55 + Phase)) * 30;
                    var rect = new Rect(24 + bar * 6, 80 - height, 3, height * 2);
                    canvas.DrawRoundedRectangle(Solid(palette.Accent), null, rect, 2, 2);
                }
            }
            canvas.Pop();
        }

        private bool HasTransition(string kind)
        {
            return Settings.Transition.Effects.Any(e => e.Enabled && e.Kind == kind);
        }

        private static readonly Geometry PlayIcon = Geometry.Parse("M296,112 L311,122 296,132Z");
        private static readonly Geometry SkipIcons = Geometry.Parse(
            "M212,113 H215 V131 H212Z M216,122 L231,113 V131Z M389,113 H392 V131 H389Z M388,122 L373,113 V131Z");

        private void DrawControls(DrawingContext canvas)
        {
            var track = Solid(Palette.Mix(palette.Surface, palette.Text, .29));
            var accent = Solid(palette.Accent);
            canvas.DrawRoundedRectangle(track, null, new Rect(167, 81, 270, 5), 3, 3);
            canvas.DrawRoundedRectangle(accent, null, new Rect(167, 81, 270 * Progress, 5), 3, 3);
            canvas.DrawEllipse(accent, null, new Point(302, 122), 22, 22);
            var ink = Solid(Palette.Brightness(palette.Accent) > 140 ? Colors.Black : Colors.White);
            if (Playing)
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
