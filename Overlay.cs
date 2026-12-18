using System;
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
        public Overlay()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight; Left = 16; Top = 16;
            Content = new Border { Background = new SolidColorBrush(Color.FromArgb(150, 10, 12, 18)), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 6), Child = panel };
            SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(h, -20);
                SetWindowLong(h, -20, ex | 0x20 | 0x80 | 0x08000000);
            };
        }
        public void Set(string[] lines)
        {
            panel.Children.Clear();
            foreach (var l in lines)
                panel.Children.Add(new TextBlock { Text = l, Foreground = Brushes.White, FontFamily = new FontFamily("Consolas"), FontSize = 14, FontWeight = FontWeights.SemiBold,
                    Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Color = Colors.Black } });
        }
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    }
}