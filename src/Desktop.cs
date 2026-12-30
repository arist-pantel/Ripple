using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Ripple")]
[assembly: AssemblyProduct("Ripple")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Ripple
{
    internal sealed partial class Widget
    {
        private const string ShowEvent = @"Local\Ripple.AristPantel.Show";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private static readonly string LayoutPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Ripple", "layout.txt");
        private double selectedScale = 1;
        private Forms.NotifyIcon tray;
        private EventWaitHandle showSignal;
        private RegisteredWaitHandle listener;

        private void AddDesktopItems()
        {
            var startup = new MenuItem { Header = "Launch at sign-in", IsCheckable = true };
            ContextMenu.Items.Add(startup);
            ContextMenu.Opened += (sender, args) =>
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    startup.IsChecked = key != null && key.GetValue("Ripple") != null;
            };
            startup.Click += (sender, args) =>
            {
                try
                {
                    using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (startup.IsChecked)
                            key.SetValue("Ripple", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                        else
                            key.DeleteValue("Ripple", false);
                    }
                }
                catch (Exception error)
                {
                    startup.IsChecked = !startup.IsChecked;
                    MessageBox.Show(error.Message, "Could not change startup");
                }
            };
            AddItem("Hide to tray", Hide);
        }

        private const int ExtendedStyle = -20;
        private const long ToolWindow = 0x00000080L;
        private const long AppWindow = 0x00040000L;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
        private static extern int GetWindowLong32(IntPtr handle, int index);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr GetWindowLong64(IntPtr handle, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        private static extern int SetWindowLong32(IntPtr handle, int index, int value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr SetWindowLong64(IntPtr handle, int index, IntPtr value);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);

        internal static long ReadExtendedStyle(IntPtr handle)
        {
            return IntPtr.Size == 8 ? GetWindowLong64(handle, ExtendedStyle).ToInt64() : GetWindowLong32(handle, ExtendedStyle);
        }

        // WPF's ShowInTaskbar alone is not sufficient for every Windows switcher.
        // Mark only the floating widget as a tool window; do not make it non-activating.
        private void KeepOutOfSwitcher()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;
            long previous = ReadExtendedStyle(handle);
            long next = (previous | ToolWindow) & ~AppWindow;
            if (next == previous) return;
            if (IntPtr.Size == 8) SetWindowLong64(handle, ExtendedStyle, new IntPtr(next));
            else SetWindowLong32(handle, ExtendedStyle, unchecked((int)next));

            // Flush cached shell/frame styles without moving, resizing or activating the widget.
            const uint frameChanged = 0x0020, noMove = 0x0002, noSize = 0x0001, noZOrder = 0x0004, noActivate = 0x0010;
            SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, frameChanged | noMove | noSize | noZOrder | noActivate);
            if ((ReadExtendedStyle(handle) & (ToolWindow | AppWindow)) != ToolWindow)
                System.Diagnostics.Debug.WriteLine("Could not apply Ripple tool-window style.");
        }

        private void Reveal()
        {
            Show();
            WindowState = WindowState.Normal;
            KeepVisible();
            KeepOutOfSwitcher();
            Activate();
        }

        private void InitializeDesktop()
        {
            WatchDisplays();
            var icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Show Ripple", null, (sender, args) => Reveal());
            menu.Items.Add("Ripple Studio…", null, (sender, args) => OpenStudio());
            menu.Items.Add("Hide Ripple", null, (sender, args) => Hide());
            menu.Items.Add("Exit Ripple", null, (sender, args) => Close());
            tray = new Forms.NotifyIcon { Text = "Ripple", Icon = icon, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (sender, args) =>
            {
                if (args.Button != Forms.MouseButtons.Left) return;
                if (IsVisible) Hide();
                else Reveal();
            };

            // A second launch restores the existing window, even when hidden.
            showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEvent);
            listener = ThreadPool.RegisterWaitForSingleObject(showSignal,
                (state, timedOut) => Dispatcher.BeginInvoke(new Action(Reveal)), null, Timeout.Infinite, false);
            Closed += (sender, args) =>
            {
                listener.Unregister(null);
                showSignal.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                icon.Dispose();
            };
        }
    }
}
