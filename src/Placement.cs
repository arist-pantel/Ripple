using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Screen = System.Windows.Forms.Screen;

namespace Ripple
{
    internal sealed partial class Widget
    {
        private string preferredMonitor;
        private double horizontal, vertical;
        private bool temporarilyRelocated;
        private readonly DispatcherTimer displayTimer =
            new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string name, int index, ref DisplayDevice device, int flags);

        private static string MonitorId(Screen screen)
        {
            // Prefer a monitor interface path because Windows can renumber DISPLAY1, DISPLAY2, etc.
            var device = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
            if (EnumDisplayDevices(screen.DeviceName, 0, ref device, 1) && !String.IsNullOrEmpty(device.DeviceId))
                return device.DeviceId;
            return screen.DeviceName;
        }

        private Rect WorkArea(Screen screen)
        {
            var bounds = screen.WorkingArea;
            var transform = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            return new Rect(transform.Transform(new Point(bounds.Left, bounds.Top)),
                            transform.Transform(new Point(bounds.Right, bounds.Bottom)));
        }

        private static double Clamp(double value)
        {
            return Math.Max(0, Math.Min(1, value));
        }

        private void RestoreLayout()
        {
            try
            {
                if (!File.Exists(LayoutPath)) return;
                var values = File.ReadAllLines(LayoutPath);
                if (values.Length != 4 && values.Length != 5) return;
                var culture = CultureInfo.InvariantCulture;
                double x = double.Parse(values[0], culture);
                double y = double.Parse(values[1], culture);
                double scale = double.Parse(values[2], culture);
                if (Array.IndexOf(new[] { .8, 1, 1.25, 1.5 }, scale) < 0) return;
                if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y)) return;
                selectedScale = scale;
                Width = DesignWidth * scale;
                Height = DesignHeight * scale;
                Topmost = values[3] == "True";
                if (values.Length == 5)
                {
                    preferredMonitor = values[4];
                    horizontal = Clamp(x);
                    vertical = Clamp(y);
                }
                else
                {
                    // Older installations stored absolute WPF coordinates.
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Left = x;
                    Top = y;
                }
            }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
        }

        private void SaveLayout(bool moved = false)
        {
            try
            {
                if (!temporarilyRelocated || moved)
                {
                    var screen = Screen.FromHandle(new WindowInteropHelper(this).Handle);
                    var area = WorkArea(screen);
                    preferredMonitor = MonitorId(screen);
                    horizontal = Clamp((Left - area.Left) / Math.Max(1, area.Width - Width));
                    vertical = Clamp((Top - area.Top) / Math.Max(1, area.Height - Height));
                    temporarilyRelocated = false;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(LayoutPath));
                var culture = CultureInfo.InvariantCulture;
                File.WriteAllLines(LayoutPath, new[] {
                    horizontal.ToString("R", culture), vertical.ToString("R", culture),
                    selectedScale.ToString("R", culture), Topmost.ToString(), preferredMonitor
                });
            }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
        }

        private void KeepVisible()
        {
            var area = WorkArea(Screen.FromHandle(new WindowInteropHelper(this).Handle));
            Left = Math.Max(area.Left, Math.Min(Left, area.Right - Width));
            Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
        }

        private void PlaceOnMonitor()
        {
            if (String.IsNullOrEmpty(preferredMonitor))
            {
                KeepVisible();
                SaveLayout();
                return;
            }

            var match = Screen.AllScreens.FirstOrDefault(screen =>
                String.Equals(MonitorId(screen), preferredMonitor, StringComparison.OrdinalIgnoreCase));
            temporarilyRelocated = match == null;
            var area = WorkArea(match ?? Screen.PrimaryScreen);
            Left = area.Left + horizontal * Math.Max(0, area.Width - Width);
            Top = area.Top + vertical * Math.Max(0, area.Height - Height);
        }

        private void DisplaysChanged(object sender, EventArgs args)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                displayTimer.Stop();
                displayTimer.Start();
            }));
        }

        private void WatchDisplays()
        {
            PlaceOnMonitor();
            displayTimer.Tick += (sender, args) =>
            {
                displayTimer.Stop();
                if (IsLoaded) PlaceOnMonitor();
            };
            SystemEvents.DisplaySettingsChanged += DisplaysChanged;
            Closed += (sender, args) =>
            {
                SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
                displayTimer.Stop();
            };
        }
    }
}
