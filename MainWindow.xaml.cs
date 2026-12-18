using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;

namespace PCMonitor
{
    public partial class MainWindow : Window
    {
        Computer pc = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true };
        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        bool overlay;
        int rawCount; DateTime rawT = DateTime.Now; int pollMax; DateTime pollSeen = DateTime.MinValue;
        MouseData mouse = new MouseData(); DateTime mouseT = DateTime.MinValue;
        FpsMeter fps = new FpsMeter();

        public MainWindow()
        {
            InitializeComponent();
            pc.Open();
            timer.Tick += (s, e) => Tick();
            timer.Start();
            fps.Start();
            SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(this).Handle;
                var d = new RID[] { new RID { page = 1, usage = 2, flags = 0x100, hwnd = h } };
                RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf<RID>()); RegisterHotKey(h, 1, 0x3, 0x4F);
                HwndSource.FromHwnd(h).AddHook(Hook);
            };
            Closing += (s, e) => { if (ov != null) ov.Close(); fps.Stop(); pc.Close(); };
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        { if (msg == 0x00FF) rawCount++; if (msg == 0x0312) { SwitchMode(); handled = true; } return IntPtr.Zero; }

        void Drag(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
        void CloseApp(object s, RoutedEventArgs e) => Close();

        void ToggleMode(object s, RoutedEventArgs e) { SwitchMode(); }
        Overlay ov; string oCpu = "—", oGpu = "—";
        void SwitchMode()
        {
            overlay = !overlay;
            if (overlay) { if (ov == null) ov = new Overlay(); ov.Show(); Hide(); timer.Interval = TimeSpan.FromSeconds(2); }
            else { if (ov != null) ov.Hide(); Show(); Activate(); timer.Interval = TimeSpan.FromSeconds(1); }
        }

        static void Upd(IHardware h) { h.Update(); foreach (var s in h.SubHardware) Upd(s); }
        static System.Collections.Generic.IEnumerable<ISensor> All(IHardware h) =>
            h.Sensors.Concat(h.SubHardware.SelectMany(All));
        static string F(float? v, string u, int d = 0) => v.HasValue ? v.Value.ToString("F" + d) + u : "—";

        void Tick()
        {
            foreach (var h in pc.Hardware) Upd(h);
            var cpu = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
            var gpu = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.GpuNvidia) ??
                      pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.GpuAmd) ??
                      pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.GpuIntel);
            var ram = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Memory);

            if (cpu != null)
            {
                var s = All(cpu).ToList();
                var load = s.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Name == "CPU Total")?.Value;
                var t = s.FirstOrDefault(x => x.SensorType == SensorType.Temperature && (x.Name.Contains("Package") || x.Name.Contains("Tctl") || x.Name.Contains("Tdie")))?.Value
                        ?? s.FirstOrDefault(x => x.SensorType == SensorType.Temperature)?.Value;
                var pw = s.FirstOrDefault(x => x.SensorType == SensorType.Power && x.Name.Contains("Package"))?.Value;
                CpuT.Text = F(load, "%");
                oCpu = F(load, "%") + "  " + F(t, "°C"); CpuInfo.Text = $"{cpu.Name}\n{F(t, " °C")}  •  {F(pw, " Вт")}";
            }
            if (gpu != null)
            {
                var s = All(gpu).ToList();
                var load = s.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Name == "GPU Core")?.Value;
                var t = s.FirstOrDefault(x => x.SensorType == SensorType.Temperature && x.Name == "GPU Core")?.Value;
                var vu = s.FirstOrDefault(x => x.Name == "GPU Memory Used")?.Value;
                var vt = s.FirstOrDefault(x => x.Name == "GPU Memory Total")?.Value;
                GpuT.Text = F(load, "%");
                oGpu = F(load, "%") + "  " + F(t, "°C"); GpuInfo.Text = $"{gpu.Name}\n{F(t, " °C")}  •  VRAM {F(vu, "")}/{F(vt, " МБ")}";
            }
            if (ram != null)
            {
                var s = ram.Sensors;
                var load = s.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Name == "Memory")?.Value;
                var used = s.FirstOrDefault(x => x.Name == "Memory Used")?.Value;
                var free = s.FirstOrDefault(x => x.Name == "Memory Available")?.Value;
                RamT.Text = F(load, "%");
                RamInfo.Text = $"{F(used, "", 1)} / {F(used + free, " ГБ", 1)}";
            }
            FpsT.Text = fps.Fps > 0 ? fps.Fps.ToString("F0") : "—";
            FpsInfo.Text = fps.Available ? (fps.App ?? "ожидание игры") : "положи PresentMon.exe рядом с программой";

            double sec = (DateTime.Now - rawT).TotalSeconds;
            if (sec >= 1)
            {
                int hz = (int)(rawCount / sec);
                if (hz > 50) { pollMax = Math.Max(hz, (DateTime.Now - pollSeen).TotalSeconds > 5 ? 0 : pollMax); pollSeen = DateTime.Now; }
                rawCount = 0; rawT = DateTime.Now;
            }
            if ((DateTime.Now - mouseT).TotalSeconds > 30)
            {
                mouseT = DateTime.Now;
                System.Threading.Tasks.Task.Run(() => MouseData.Query()).ContinueWith(t => { mouse = t.Result; }, System.Threading.Tasks.TaskScheduler.Default);
            }
            if (ov != null && ov.IsVisible) ov.Set(new[] { "CPU  " + oCpu, "GPU  " + oGpu, "RAM  " + RamT.Text, "FPS  " + FpsT.Text, "MOUSE  " + (mouse.Battery.HasValue ? mouse.Battery + "%" : "—") });
            MouseT.Text = mouse.Battery.HasValue ? mouse.Battery + "%" : "—";
            string hzTxt = (DateTime.Now - pollSeen).TotalSeconds < 6 ? pollMax + " Гц (измерено)" : "двигай мышь для замера Гц";
            MouseDetails.Text = $"{mouse.Name ?? "мышь не найдена"}\nПодключение: {mouse.Connection}\nЧастота: {hzTxt}\nDPI: {mouse.Dpi ?? "нужен SDK производителя"}";
        }

        [StructLayout(LayoutKind.Sequential)] struct RID { public ushort page, usage; public uint flags; public IntPtr hwnd; }
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RID[] d, uint n, uint size);
    }

    class MouseData
    {
        public string Name, Connection = "—", Dpi; public int? Battery;
        public static MouseData Query()
        {
            var r = new MouseData();
            try
            {
                string ps = "$d=Get-PnpDevice -Class Mouse -Status OK -EA 0 | ?{$_.InstanceId -match '^(BTH|USB|HID)'};" +
                    "foreach($x in $d){$b=(Get-PnpDeviceProperty -InstanceId $x.InstanceId -KeyName '{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2' -EA 0).Data;" +
                    "\"$($x.FriendlyName)|$($x.InstanceId)|$b\"}";
                string enc = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(ps));
                var p = Process.Start(new ProcessStartInfo("powershell", "-NoProfile -EncodedCommand " + enc) { RedirectStandardOutput = true, CreateNoWindow = true, UseShellExecute = false });
                var lines = p.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
                foreach (var l in lines)
                {
                    var a = l.Trim().Split('|');
                    if (a.Length < 3) continue;
                    if (a[1].Contains("BTHENUM") || a[1].Contains("BTHLE") || a[1].Contains("BTH")) r.Connection = "Bluetooth";
                    else if (a[1].StartsWith("HID\\{")) r.Connection = "Bluetooth";
                    else if (r.Connection == "—") r.Connection = "USB / донгл 2.4 ГГц";
                    if (r.Name == null) r.Name = a[0];
                    if (int.TryParse(a[2], out int b)) r.Battery = b;
                }
            }
            catch { }
            return r;
        }
    }

    class FpsMeter
    {
        Process proc; public double Fps; public string App; public bool Available;
        System.Collections.Generic.Queue<(DateTime, double)> q = new();
        public void Start()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "PresentMon.exe");
            if (!File.Exists(path)) return;
            Available = true;
            proc = Process.Start(new ProcessStartInfo(path, "--output_stdout --stop_existing_session --no_console_stats") { RedirectStandardOutput = true, CreateNoWindow = true, UseShellExecute = false });
            System.Threading.Tasks.Task.Run(() =>
            {
                int iApp = -1, iMs = -1; string line;
                while ((line = proc.StandardOutput.ReadLine()) != null)
                {
                    var c = line.Split(',');
                    if (iMs < 0) { iApp = Array.IndexOf(c, "Application"); iMs = Array.IndexOf(c, "msBetweenPresents"); continue; }
                    if (c.Length <= iMs || !double.TryParse(c[iMs], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ms) || ms <= 0) continue;
                    lock (q)
                    {
                        App = c[iApp]; q.Enqueue((DateTime.Now, ms));
                        while (q.Count > 0 && (DateTime.Now - q.Peek().Item1).TotalSeconds > 1) q.Dequeue();
                        Fps = q.Count;
                    }
                }
            });
        }
        public void Stop() { try { proc?.Kill(); } catch { } }
    }
}