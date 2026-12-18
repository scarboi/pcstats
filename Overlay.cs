using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace PCMonitor
{
    public class Overlay : Window
    {
        StackPanel panel = new StackPanel();
        Border box = new Border();
        Settings s = new Settings();
        public Overlay()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            box.CornerRadius = new CornerRadius(8); box.Padding = new Thickness(10, 6, 10, 6); box.Child = panel;
            Content = box;
            SizeChanged += (a, b) => Place();
            SourceInitialized += (a, b) =>
            {
                var h = new WindowInteropHelper(this).Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x20 | 0x80 | 0x08000000);
            };
        }
        public void ApplyAll(Settings st)
        {
            s = st;
            box.Background = new SolidColorBrush(Color.FromArgb((byte)(st.Opacity * 255), 10, 12, 18));
            panel.Orientation = st.Vertical ? Orientation.Vertical : Orientation.Horizontal;
            Place();
        }
        void Place()
        {
            var wa = SystemParameters.WorkArea;
            Left = s.Corner % 2 == 0 ? wa.Left + 16 : wa.Right - ActualWidth - 16;
            Top = s.Corner < 2 ? wa.Top + 16 : wa.Bottom - ActualHeight - 16;
        }
        public void Set(List<string> lines)
        {
            panel.Children.Clear();
            foreach (var l in lines)
                panel.Children.Add(new TextBlock
                {
                    Text = l, Foreground = Brushes.White, FontFamily = new FontFamily("Consolas"), FontSize = s.FontSize, FontWeight = FontWeights.SemiBold,
                    Margin = s.Vertical ? new Thickness(0, 1, 0, 1) : new Thickness(0, 0, 18, 0),
                    Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Color = Colors.Black }
                });
        }
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    }
}