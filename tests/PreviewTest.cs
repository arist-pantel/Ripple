using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace Ripple
{
    internal sealed partial class Widget
    {
        internal static void TestSwitcherStyle()
        {
            var widget = new Widget();
            try
            {
                IntPtr handle = new WindowInteropHelper(widget).EnsureHandle();
                long style = ReadExtendedStyle(handle);
                if (widget.ShowInTaskbar || (style & (ToolWindow | AppWindow)) != ToolWindow)
                    throw new InvalidOperationException("Widget must have tool-window style and no app-window flag.");
                if ((style & 0x08000000) != 0)
                    throw new InvalidOperationException("Widget must remain interactive (not WS_EX_NOACTIVATE).");
                Console.WriteLine("Widget shell style verified: 0x{0:X}", style);
            }
            finally { widget.Close(); }

            var editor = new StudioWindow(new StudioSettings(), value => {}, () => "Off");
            try
            {
                IntPtr handle = new WindowInteropHelper(editor).EnsureHandle();
                long style = ReadExtendedStyle(handle);
                if (!editor.ShowInTaskbar || (style & ToolWindow) != 0)
                    throw new InvalidOperationException("Studio must remain a normal switchable window.");
                Console.WriteLine("Studio shell style verified: 0x{0:X}", style);
            }
            finally { editor.CloseForExit(); }
        }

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
            var editorSettings = new StudioSettings { Visual = StudioSettings.Presets(false).First(t => t.Name == "Wave"),
                Transition = StudioSettings.Presets(true).First(t => t.Name == "Ripple") };
            var editor = new StudioWindow(editorSettings, value => {}, () => "Off");
            try
            {
                editor.Measure(new Size(1130, 735));
                editor.Arrange(new Rect(0, 0, 1130, 735));
                editor.UpdateLayout();
                var root = (FrameworkElement)editor.Content;
                LayoutStudio(root);
                ClickStudioButton(root, "Wave lines");
                LayoutStudio(root);
                CheckStudioTemplates(root);
                SaveStudioPreview(root, "StudioVisualiser.png");
                ClickStudioButton(root, "Track transitions");
                LayoutStudio(root);
                ClickStudioButton(root, "Ripple sweep");
                LayoutStudio(root);
                CheckStudioTemplates(root);
                SaveStudioPreview(root, "StudioTransitions.png");
            }
            finally { editor.CloseForExit(); }
            Console.WriteLine("Studio preset render and editor construction checks passed.");
        }

        private static IEnumerable<DependencyObject> LogicalDescendants(DependencyObject parent)
        {
            yield return parent;
            foreach (object child in LogicalTreeHelper.GetChildren(parent))
                if (child is DependencyObject)
                    foreach (var item in LogicalDescendants((DependencyObject)child)) yield return item;
        }

        private static void LayoutStudio(FrameworkElement root)
        {
            root.Measure(new Size(1090, 685));
            root.Arrange(new Rect(0, 0, 1090, 685));
            root.UpdateLayout();
        }

        private static void ClickStudioButton(FrameworkElement root, string text)
        {
            var button = LogicalDescendants(root).OfType<Button>().FirstOrDefault(b => (b.Content as string) == text);
            if (button == null) throw new InvalidOperationException("Missing Studio button: " + text);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private static void CheckStudioTemplates(FrameworkElement root)
        {
            var combo = LogicalDescendants(root).OfType<ComboBox>().First();
            var slider = LogicalDescendants(root).OfType<Slider>().First();
            var scroll = LogicalDescendants(root).OfType<ScrollViewer>().First();
            combo.ApplyTemplate(); slider.ApplyTemplate(); scroll.ApplyTemplate();
            if (combo.Template.FindName("PART_Popup", combo) == null ||
                slider.Template.FindName("PART_Track", slider) == null ||
                scroll.Template.FindName("PART_VerticalScrollBar", scroll) == null)
                throw new InvalidOperationException("Studio custom control template is incomplete");
        }

        private static void SaveStudioPreview(FrameworkElement root, string name)
        {
            // Render the full arranged area, including the root's outer margins.
            int width = (int)Math.Ceiling(root.ActualWidth + root.Margin.Left + root.Margin.Right);
            int height = (int)Math.Ceiling(root.ActualHeight + root.Margin.Top + root.Margin.Bottom);
            if (width < 700 || height < 400) throw new InvalidOperationException("Studio preview did not lay out");
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name))) encoder.Save(stream);
        }

        private static byte[] RenderBeatEffect(string kind, bool reactive, AudioFrame audio)
        {
            var settings = new StudioSettings();
            settings.Visual.Reactive = reactive;
            settings.Visual.Effects.Clear();
            settings.Visual.Effects.Add(Effect.Of(kind));
            var cover = Widget.CreatePreviewCover(false);
            var renderer = new WidgetRenderer {
                palette = Palette.FromCover(cover), Cover = cover, Title = "Studio", Artist = "Test",
                Playing = true, Phase = 2, Progress = .4, Settings = settings, Audio = audio
            };
            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen()) renderer.Draw(context, 1);
            var bitmap = new RenderTargetBitmap(460, 160, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            var pixels = new byte[460 * 160 * 4];
            bitmap.CopyPixels(pixels, 460 * 4, 0);
            return pixels;
        }

        private static void TestBeatRendering()
        {
            var hit = new AudioFrame(new double[12], .65, .5, 1);
            foreach (string kind in new[] { "Original ribbon", "Wave lines", "Beat pulse" })
            {
                var quiet = RenderBeatEffect(kind, true, AudioFrame.Silent);
                var loud = RenderBeatEffect(kind, true, hit);
                double difference = quiet.Zip(loud, (a, b) => Math.Abs(a - b)).Average();
                Console.WriteLine("{0} reactive hit pixel change: {1:F3}", kind, difference);
                if (difference < .25) throw new InvalidOperationException(kind + " does not visibly react");
                if (!RenderBeatEffect(kind, false, AudioFrame.Silent).SequenceEqual(RenderBeatEffect(kind, false, hit)))
                    throw new InvalidOperationException(kind + " reacts when audio mode is off");
            }
        }

        [STAThread]
        private static int Main()
        {
            StudioTest.Run();
            Widget.TestSwitcherStyle();
            TestStudioRendering();
            TestBeatRendering();
            bool warm = Widget.MatchesPreview(true, "Afterglow");
            bool cool = Widget.MatchesPreview(false, "Undertow");
            return warm && cool ? 0 : 1;
        }
    }
}
