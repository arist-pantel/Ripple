using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Media.Imaging;

namespace Ripple
{
    internal sealed partial class Widget
    {
        private StudioSettings studioSettings = new StudioSettings();
        private StudioWindow studio;
        private readonly Loopback audio = new Loopback();
        private BitmapSource previousCover, pendingCover;
        private double transitionProgress = 1;
        private readonly Stopwatch transitionClock = new Stopwatch();
        private Palette previousPalette;

        private void OpenStudio()
        {
            if (studio != null) { studio.Activate(); return; }
            studio = new StudioWindow(studioSettings.Copy(), ApplyStudioSettings, () => audio.Status);
            studio.Closed += (sender, args) => studio = null;
            studio.Show(); studio.Activate();
        }

        private void ApplyStudioSettings(StudioSettings settings)
        {
            var next = settings.Copy();
            next.Save();
            studioSettings = next;
            FinishTransition();
            if (animationTimer != null) animationTimer.Interval = TimeSpan.FromMilliseconds(next.LowPower ? 80 : 40);
            if (!next.Visual.Reactive) audio.SetActive(false);
            InvalidateVisual();
        }

        private AudioFrame CurrentAudio()
        {
            if (studioSettings.Visual.Reactive && !preview && playing)
            {
                var current = audio.Current;
                if (current != null) return current;
            }
            return playing ? AudioFrame.Demo(phase) : AudioFrame.Silent;
        }

        private void SetArtwork(BitmapSource image, BitmapSource old)
        {
            FinishTransition(); cover = image; target = Palette.FromCover(image);
            if (old != null && studioSettings.Transition.Effects.Any(e => e.Enabled))
            {
                previousCover = old;
                previousPalette = new Palette { Surface = palette.Surface, Accent = palette.Accent, Text = palette.Text };
                transitionProgress = 0; transitionClock.Restart();
            }
        }

        private bool UpdateTransition()
        {
            if (!transitionClock.IsRunning) return false;
            transitionProgress = Math.Min(1, transitionClock.Elapsed.TotalSeconds / studioSettings.Transition.Duration);
            if (previousPalette != null && studioSettings.Transition.Effects.Any(e => e.Enabled && e.Kind == "Accent morph"))
            {
                double t = StudioSettings.Ease(transitionProgress, studioSettings.Transition.Easing);
                palette.Surface = Palette.Mix(previousPalette.Surface, target.Surface, t);
                palette.Accent = Palette.Mix(previousPalette.Accent, target.Accent, t);
                palette.Text = Palette.Mix(previousPalette.Text, target.Text, t);
            }
            if (transitionProgress >= 1) FinishTransition();
            return true;
        }

        private void FinishTransition()
        {
            transitionClock.Reset(); transitionProgress = 1; previousCover = null; previousPalette = null;
        }
    }
}
