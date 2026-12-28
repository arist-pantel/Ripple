using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Ripple
{
    internal sealed partial class Widget : Window
    {
        private const double DesignWidth = 460;
        private const double DesignHeight = 160;
        private readonly Palette palette = Palette.Default();
        private Palette target = Palette.Default();
        private BitmapSource cover;
        private string title;
        private string artist;
        private string notice;
        private DateTime noticeUntil;
        private bool playing;
        private double phase;
        private double progress;

        [STAThread]
        private static void Main()
        {
            bool first;
            using (var instance = new System.Threading.Mutex(true, @"Local\Ripple.AristPantel.Widget", out first))
            {
                if (!first)
                {
                    System.Threading.EventWaitHandle signal;
                    if (System.Threading.EventWaitHandle.TryOpenExisting(ShowEvent, out signal))
                        using (signal) signal.Set();
                    return;
                }
                new Application().Run(new Widget());
            }
        }

        private Widget()
        {
            Title = "Ripple";
            WindowStyle = WindowStyle.None;
            // Ripple is controlled through its notification-area icon.
            ShowInTaskbar = false;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = DesignWidth;
            Height = DesignHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            RestoreLayout();
            ResetTrack();
            BuildMenu();
            MouseLeftButtonDown += HandleClick;
            KeyDown += (sender, e) =>
            {
                if (e.Key == Key.Space) Send(Command.Toggle);
                if (e.Key == Key.Escape) Close();
            };
            Loaded += (sender, e) =>
            {
                InitializeDesktop();
                StartTimer(1000, Poll);
                StartTimer(40, Animate);
                Poll();
            };
        }

        private static void StartTimer(int milliseconds, Action callback)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += (sender, e) => callback();
            timer.Start();
        }

        private void Animate()
        {
            if (playing)
            {
                phase += .032;
                if (preview) progress = (progress + .0002) % 1;
            }
            if (palette.AnimateTowards(target) || playing) InvalidateVisual();
        }

        private void Notify(string message)
        {
            notice = message;
            noticeUntil = DateTime.Now.AddSeconds(3);
            InvalidateVisual();
        }

        private void AddItem(string label, Action action)
        {
            var item = new MenuItem { Header = label };
            item.Click += (sender, e) => action();
            ContextMenu.Items.Add(item);
        }

        private void BuildMenu()
        {
            ContextMenu = new ContextMenu();
            AddItem("Connect to Spotify", () =>
            {
                generation++;
                preview = false;
                manager = null;
                ResetTrack();
                Poll();
            });
            AddItem("Preview warm palette", () => ShowPreview(true));
            AddItem("Preview cool palette", () => ShowPreview(false));
            AddItem("Toggle always on top", () => { Topmost = !Topmost; SaveLayout(); });
            foreach (double scale in new[] { .8, 1, 1.25, 1.5 })
            {
                AddItem("Size " + scale * 100 + "%", () =>
                {
                    selectedScale = scale;
                    Width = DesignWidth * scale;
                    Height = DesignHeight * scale;
                    KeepVisible();
                    SaveLayout();
                });
            }
            AddDesktopItems();
            AddItem("Exit Ripple", Close);
        }

        private void HandleClick(object sender, MouseButtonEventArgs e)
        {
            // Match the drawing coordinates at every menu size.
            Point point = e.GetPosition(this);
            double x = point.X * DesignWidth / Width;
            double y = point.Y * DesignHeight / Height;

            if (x > 417 && y < 42)
                ContextMenu.IsOpen = true;
            else if (x >= 165 && x <= 439 && y > 72 && y < 96)
                Send(Command.Seek, Math.Max(0, Math.Min(1, (x - 167) / 270)));
            else if (y >= 96 && y < 149 && x > 184 && x < 420)
                Send(x < 262 ? Command.Previous : x < 342 ? Command.Toggle : Command.Next);
            else
            {
                DragMove();
                KeepVisible();
                SaveLayout(true);
            }
        }
    }
}
