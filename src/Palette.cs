using System;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ripple
{
    internal sealed class Palette
    {
        public Color Surface;
        public Color Text;
        public Color Accent;

        public static Palette Default()
        {
            return new Palette { Surface = Hex("082633"), Text = Hex("E1FBFF"), Accent = Hex("35E5CE") };
        }

        public static Color Hex(string rgb)
        {
            return (Color)ColorConverter.ConvertFromString("#" + rgb);
        }

        public static double Brightness(Color color)
        {
            return .299 * color.R + .587 * color.G + .114 * color.B;
        }

        public static Color Mix(Color from, Color to, double amount)
        {
            return Color.FromRgb(
                (byte)Math.Round(from.R + (to.R - from.R) * amount),
                (byte)Math.Round(from.G + (to.G - from.G) * amount),
                (byte)Math.Round(from.B + (to.B - from.B) * amount));
        }

        private static int DistanceSquared(Color a, Color b)
        {
            int red = a.R - b.R;
            int green = a.G - b.G;
            int blue = a.B - b.B;
            return red * red + green * green + blue * blue;
        }

        private static Color Step(Color current, Color target)
        {
            // Snap the last few levels so byte rounding cannot stall the transition.
            return DistanceSquared(current, target) < 35 ? target : Mix(current, target, .16);
        }

        public bool AnimateTowards(Palette target)
        {
            if (Surface == target.Surface && Text == target.Text && Accent == target.Accent)
                return false;

            Surface = Step(Surface, target.Surface);
            Text = Step(Text, target.Text);
            Accent = Step(Accent, target.Accent);
            return true;
        }

        private static Color[] Sample(BitmapSource cover)
        {
            var scale = new ScaleTransform(40.0 / cover.PixelWidth, 40.0 / cover.PixelHeight);
            var thumbnail = new TransformedBitmap(cover, scale);
            var bitmap = new FormatConvertedBitmap(thumbnail, PixelFormats.Bgra32, null, 0);
            var pixels = new int[bitmap.PixelWidth * bitmap.PixelHeight];
            bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            return pixels.Select(p => Color.FromRgb((byte)(p >> 16), (byte)(p >> 8), (byte)p)).ToArray();
        }

        private static Color[] Cluster(Color[] pixels, out Color dominant)
        {
            const int groups = 5;
            var centers = new Color[groups];
            var counts = new int[groups];

            // Seed k-means with distant colors so small, vivid details get a chance.
            centers[0] = pixels[0];
            for (int i = 1; i < groups; i++)
            {
                var existing = centers.Take(i).ToArray();
                centers[i] = pixels.OrderByDescending(pixel =>
                    existing.Min(center => DistanceSquared(pixel, center))).First();
            }

            for (int pass = 0; pass < 8; pass++)
            {
                var red = new int[groups];
                var green = new int[groups];
                var blue = new int[groups];
                Array.Clear(counts, 0, groups);

                foreach (Color pixel in pixels)
                {
                    int nearest = 0;
                    for (int i = 1; i < groups; i++)
                    {
                        if (DistanceSquared(pixel, centers[i]) < DistanceSquared(pixel, centers[nearest]))
                            nearest = i;
                    }

                    counts[nearest]++;
                    red[nearest] += pixel.R;
                    green[nearest] += pixel.G;
                    blue[nearest] += pixel.B;
                }

                for (int i = 0; i < groups; i++)
                {
                    int count = counts[i];
                    if (count == 0) continue;
                    centers[i] = Color.FromRgb((byte)(red[i] / count),
                        (byte)(green[i] / count), (byte)(blue[i] / count));
                }
            }

            dominant = centers[Array.IndexOf(counts, counts.Max())];
            return centers;
        }

        private static double AccentScore(Color color, Color surface, Color text)
        {
            int brightest = Math.Max(color.R, Math.Max(color.G, color.B));
            int darkest = Math.Min(color.R, Math.Min(color.G, color.B));
            return .35 * Math.Sqrt(DistanceSquared(color, surface))
                 + .25 * Math.Sqrt(DistanceSquared(color, text)) + brightest - darkest;
        }

        public static Palette FromCover(BitmapSource cover)
        {
            Color surface;
            var colors = Cluster(Sample(cover), out surface);
            bool light = Brightness(surface) > 165;
            Color text = colors.OrderByDescending(c => Math.Abs(Brightness(c) - Brightness(surface))).First();
            Color accent = colors.OrderByDescending(c => AccentScore(c, surface, text)).First();

            surface = Mix(surface, light ? Colors.White : Colors.Black, light ? .52 : .64);
            text = Mix(text, light ? Colors.Black : Colors.White, .83);
            if (Math.Abs(Brightness(accent) - Brightness(surface)) < 75)
                accent = Mix(accent, text, .53);

            return new Palette { Surface = surface, Text = text, Accent = accent };
        }
    }
}
