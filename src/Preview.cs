using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ripple
{
    internal sealed partial class Widget : Window
    {
        private bool preview;
        private bool warm;

        private void ShowPreview(bool useWarmColors)
        {
            generation++;
            preview = true;
            warm = useWarmColors;
            playing = true;
            progress = .35;
            title = warm ? "Afterglow" : "Undertow";
            artist = warm ? "June Vale" : "Finn Lane";

            pendingCover = null;
            SetArtwork(CreatePreviewCover(warm), cover);
            InvalidateVisual();
        }

        internal static BitmapSource CreatePreviewCover(bool warm)
        {
            // Generate sample covers locally and use the same palette pipeline as live music.
            Color shadow = Palette.Hex(warm ? "391128" : "022F40");
            Color sky = Palette.Hex(warm ? "FFBE98" : "D2FFF9");
            Color sun = Palette.Hex(warm ? "FF6821" : "00D5BD");
            var visual = new DrawingVisual();
            using (var canvas = visual.RenderOpen())
            {
                canvas.DrawRectangle(new LinearGradientBrush(sky, sun, 90), null, new Rect(0, 0, 160, 160));
                canvas.DrawEllipse(Solid(sun), null, new Point(87, 58), 32, 32);
                for (int layer = 0; layer < 5; layer++)
                {
                    var fill = Solid(Palette.Mix(shadow, sun, .09 * (4 - layer)));
                    string ridge = String.Format(CultureInfo.InvariantCulture,
                        "M0,{0} Q45,{1} 90,{0} T180,{0} V180 H0Z", 82 + layer * 12, 32 + layer * 18);
                    canvas.DrawGeometry(fill, null, Geometry.Parse(ridge));
                }
            }

            var bitmap = new RenderTargetBitmap(160, 160, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
    }
}
