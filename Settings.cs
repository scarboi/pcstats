using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace PCMonitor
{
    public class Settings
    {
        public bool CpuLoad = true, CpuTemp = true, GpuLoad = true, GpuTemp = true, Ram = true, Fps = true, Devices = true, Vertical = true, RamGb = true;
        public int Corner = 0;
        public double Opacity = 0.6, FontSize = 14;
        static string P => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PCMonitor", "settings.json");
        static JsonSerializerOptions O = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };
        public static Settings Load()
        {
            try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(P), O) ?? new Settings(); } catch { return new Settings(); }
        }
        public void Save()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(P)); File.WriteAllText(P, JsonSerializer.Serialize(this, O)); } catch { }
        }
    }

    public class SettingsWindow : Window
    {
        const string SwitchXaml = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
<Grid Background='Transparent' Margin='0,5'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
<ContentPresenter VerticalAlignment='Center' TextElement.Foreground='White'/>
<Border x:Name='T' Grid.Column='1' Width='40' Height='20' CornerRadius='10' Background='#2C3040'><Ellipse x:Name='K' Width='14' Height='14' Fill='White' HorizontalAlignment='Left' Margin='3,0'/></Border></Grid>
<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='T' Property='Background' Value='#8B7CFF'/><Setter TargetName='K' Property='HorizontalAlignment' Value='Right'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style>";
        static readonly string[] Corners = { "Левый верхний", "Правый верхний", "Левый нижний", "Правый нижний" };
        Settings s; Action changed; StackPanel root = new StackPanel { Margin = new Thickness(18) };

        public SettingsWindow(Settings st, Action onChange)
        {
            s = st; changed = onChange;
            Title = "Настройки оверлея"; Width = 340; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(15, 17, 23)); WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Resources.Add(typeof(CheckBox), XamlReader.Parse(SwitchXaml));
            Content = root;
            Head("Что показывать");
            Sw("Загрузка CPU", () => s.CpuLoad, v => s.CpuLoad = v);
            Sw("Температура CPU", () => s.CpuTemp, v => s.CpuTemp = v);
            Sw("Загрузка GPU", () => s.GpuLoad, v => s.GpuLoad = v);
            Sw("Температура GPU", () => s.GpuTemp, v => s.GpuTemp = v);
            Sw("Оперативная память", () => s.Ram, v => s.Ram = v);
            Sw("ОЗУ в ГБ (занято / всего)", () => s.RamGb, v => s.RamGb = v);
            Sw("FPS", () => s.Fps, v => s.Fps = v);
            Sw("Беспроводные устройства", () => s.Devices, v => s.Devices = v);
            Head("Вид");
            Sw("Столбиком (выкл — в строку)", () => s.Vertical, v => s.Vertical = v);
            var b = new Button { Content = "Положение: " + Corners[s.Corner], Margin = new Thickness(0, 8, 0, 4), Padding = new Thickness(8, 5, 8, 5), Background = new SolidColorBrush(Color.FromRgb(35, 39, 53)), Foreground = Brushes.White, BorderThickness = new Thickness(0) };
            b.Click += (x, y) => { s.Corner = (s.Corner + 1) % 4; b.Content = "Положение: " + Corners[s.Corner]; changed(); };
            root.Children.Add(b);
            Slide("Прозрачность фона", 0, 1, s.Opacity, v => s.Opacity = v);
            Slide("Размер текста", 10, 28, s.FontSize, v => s.FontSize = v);
        }
        void Head(string t) => root.Children.Add(new TextBlock { Text = t, Foreground = new SolidColorBrush(Color.FromRgb(139, 124, 255)), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 4) });
        void Sw(string text, Func<bool> get, Action<bool> set)
        {
            var c = new CheckBox { Content = text, IsChecked = get() };
            c.Click += (x, y) => { set(c.IsChecked == true); changed(); };
            root.Children.Add(c);
        }
        void Slide(string text, double min, double max, double val, Action<double> set)
        {
            root.Children.Add(new TextBlock { Text = text, Foreground = Brushes.White, Margin = new Thickness(0, 8, 0, 0) });
            var sl = new Slider { Minimum = min, Maximum = max, Value = val };
            sl.ValueChanged += (x, y) => { set(sl.Value); changed(); };
            root.Children.Add(sl);
        }
    }
}