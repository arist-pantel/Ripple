using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ripple
{
    internal sealed partial class Widget
    {
        internal static bool MatchesPreview(bool warmColors, string name)
        {
            var window = new Widget();
            window.Width = 460; window.Height = 160;
            window.ShowPreview(warmColors);
            for (int frame = 0; frame < 60; frame++)
                window.palette.AnimateTowards(window.target);

            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
                window.OnRender(context);

            var actual = new RenderTargetBitmap(460, 160, 96, 96, PixelFormats.Pbgra32);
            actual.Render(visual);
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "docs", name + ".png");
            var expected = new FormatConvertedBitmap(new BitmapImage(new Uri(path)), PixelFormats.Pbgra32, null, 0);
            var baseline = new byte[460 * 160 * 4];
            var rendered = new byte[baseline.Length];
            expected.CopyPixels(baseline, 460 * 4, 0);
            actual.CopyPixels(rendered, 460 * 4, 0);
            double difference = baseline.Zip(rendered, (a, b) => Math.Abs(a - b)).Average();
            Console.WriteLine("{0} mean channel difference: {1:F4}", name, difference);
            // Allow small differences in text rasterization between Windows versions.
            return difference < 2;
        }
    }

    internal static class PreviewTest
    {

        private static void TestStudioRendering()
        {
            var cool = Widget.CreatePreviewCover(false);
            var warm = Widget.CreatePreviewCover(true);
            var settings = new StudioSettings();
            foreach (var visual in StudioSettings.Presets(false))
            {
                settings.Visual = visual;
                foreach (var transition in StudioSettings.Presets(true))
                {
                    settings.Transition = transition;
                    var renderer = new WidgetRenderer {
                        palette = Palette.FromCover(cool), Cover = cool, OldCover = warm,
                        Title = "Studio", Artist = "Test", Playing = true, Phase = 2,
                        Progress = .4, Settings = settings, TransitionProgress = .5,
                        Audio = AudioFrame.Demo(2)
                    };
                    var drawing = new DrawingVisual();
                    using (var context = drawing.RenderOpen()) renderer.Draw(context, 1);
                    var bitmap = new RenderTargetBitmap(460, 160, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(drawing);
                    var pixel = new byte[4];
                    bitmap.CopyPixels(new Int32Rect(230, 80, 1, 1), pixel, 4, 0);
                    if (pixel[3] < 200) throw new InvalidOperationException("Widget preview must be visible");
                }
            }
            var editor = new StudioWindow(new StudioSettings(), value => {}, () => "Off");
            try
            {
                editor.Measure(new Size(1130, 735));
                editor.Arrange(new Rect(0, 0, 1130, 735));
                editor.UpdateLayout();
            }
            finally { editor.CloseForExit(); }
            Console.WriteLine("Studio preset render and editor construction checks passed.");
        }

        [STAThread]
        private static int Main()
        {
            StudioTest.Run();
            TestStudioRendering();
            bool warm = Widget.MatchesPreview(true, "Afterglow");
            bool cool = Widget.MatchesPreview(false, "Undertow");
            return warm && cool ? 0 : 1;
        }
    }
}
