using System;
using System.IO;
using System.Reflection;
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

        private void Reveal()
        {
            Show();
            WindowState = WindowState.Normal;
            KeepVisible();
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
