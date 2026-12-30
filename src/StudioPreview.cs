using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ripple
{
    internal sealed class StudioPreview : FrameworkElement
    {
        private readonly StudioSettings settings;
        private readonly BitmapSource warmCover, coolCover;
        private readonly Palette warmPalette, coolPalette;
        private readonly Stopwatch clock = new Stopwatch();
        private bool warm = true;
        private double phase, time = 1;
        internal bool Running { get; private set; }

        internal StudioPreview(StudioSettings draft)
        {
            settings = draft;
            warmCover = Widget.CreatePreviewCover(true); coolCover = Widget.CreatePreviewCover(false);
            warmPalette = Palette.FromCover(warmCover); coolPalette = Palette.FromCover(coolCover);
            Running = true;
        }
        internal void Toggle() { Running = !Running; InvalidateVisual(); }
        internal void StartChange() { warm = !warm; time = 0; clock.Restart(); InvalidateVisual(); }
        internal void StopChange() { clock.Reset(); time = 1; InvalidateVisual(); }
        internal void Tick()
        {
            if (clock.IsRunning)
            {
                time = Math.Min(1, clock.Elapsed.TotalSeconds / settings.Transition.Duration);
                if (time >= 1) clock.Reset();
                InvalidateVisual();
            }
            if (Running) { phase += settings.LowPower ? .064 : .032; InvalidateVisual(); }
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double scale = Math.Min(Math.Max(0, ActualWidth - 26) / 460, Math.Max(0, ActualHeight - 20) / 160);
            if (scale <= 0) return;
            dc.PushTransform(new TranslateTransform((ActualWidth - 460 * scale) / 2, (ActualHeight - 160 * scale) / 2));
            dc.PushTransform(new ScaleTransform(scale, scale));
            Palette from = warm ? coolPalette : warmPalette, to = warm ? warmPalette : coolPalette;
            double t = StudioSettings.Ease(time, settings.Transition.Easing);
            var palette = new Palette { Surface = Palette.Mix(from.Surface, to.Surface, t),
                Accent = Palette.Mix(from.Accent, to.Accent, t), Text = Palette.Mix(from.Text, to.Text, t) };
            new WidgetRenderer { palette = palette, Cover = warm ? warmCover : coolCover, OldCover = warm ? coolCover : warmCover,
                Title = warm ? "Afterglow" : "Undertow", Artist = warm ? "June Vale" : "Finn Lane",
                Playing = Running, Phase = phase, Progress = .35, Settings = settings, TransitionProgress = time,
                Audio = Running ? AudioFrame.Demo(phase) : AudioFrame.Silent }.Draw(dc, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.Pop(); dc.Pop();
        }
    }

    internal sealed class TemplateThumbnail : FrameworkElement
    {
        private readonly AnimationTemplate template;
        private readonly bool transition;
        private static readonly BitmapSource Cover = Widget.CreatePreviewCover(false), Old = Widget.CreatePreviewCover(true);
        private static readonly Palette Colorset = Palette.FromCover(Cover);
        internal TemplateThumbnail(AnimationTemplate value, bool transitions) { template = value; transition = transitions; }
        protected override void OnRender(DrawingContext dc)
        {
            double scale = Math.Min(ActualWidth / 460, ActualHeight / 160);
            if (scale <= 0) return;
            dc.PushTransform(new TranslateTransform((ActualWidth - 460 * scale) / 2, (ActualHeight - 160 * scale) / 2));
            dc.PushTransform(new ScaleTransform(scale, scale));
            var settings = new StudioSettings();
            if (transition) settings.Transition = template; else settings.Visual = template;
            new WidgetRenderer { palette = Colorset, Cover = Cover, OldCover = Old, Title = template.Name,
                Artist = "Ripple", Phase = 2, Playing = true, Progress = .35, Settings = settings,
                TransitionProgress = transition ? .5 : 1, Audio = AudioFrame.Demo(2) }.Draw(dc, 1);
            dc.Pop(); dc.Pop();
        }
    }
}
