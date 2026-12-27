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
        [STAThread]
        private static int Main()
        {
            bool warm = Widget.MatchesPreview(true, "Afterglow");
            bool cool = Widget.MatchesPreview(false, "Undertow");
            return warm && cool ? 0 : 1;
        }
    }
}
