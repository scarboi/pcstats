using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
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
        Settings st = Settings.Load();
        Overlay ov;
        bool overlay;
        FpsMeter fps = new FpsMeter();
        List<string> devs = new List<string>();
        DateTime devT = DateTime.MinValue;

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
                RegisterHotKey(h, 1, 0x3, 0x4F);
                HwndSource.FromHwnd(h).AddHook(Hook);
            };
            Closing += (s, e) => { if (ov != null) ov.Close(); fps.Stop(); pc.Close(); };
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        { if (msg == 0x0312) { SwitchMode(); handled = true; } return IntPtr.Zero; }

        void Drag(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
        void CloseApp(object s, RoutedEventArgs e) => Close();
        void ToggleMode(object s, RoutedEventArgs e) { SwitchMode(); }
        void OpenSettings(object s, RoutedEventArgs e) { new SettingsWindow(st, ApplySettings) { Owner = this }.ShowDialog(); }
        void ApplySettings() { st.Save(); if (ov != null) ov.ApplyAll(st); }

        void SwitchMode()
        {
            overlay = !overlay;
            if (overlay)
            {
                if (ov == null) ov = new Overlay();
                ov.ApplyAll(st); ov.Show(); Hide(); timer.Interval = TimeSpan.FromSeconds(2);
            }
            else { if (ov != null) ov.Hide(); Show(); Activate(); timer.Interval = TimeSpan.FromSeconds(1); }
        }

        static void Upd(IHardware h) { h.Update(); foreach (var s in h.SubHardware) Upd(s); }
        static IEnumerable<ISensor> All(IHardware h) => h.Sensors.Concat(h.SubHardware.SelectMany(All));
        static string F(float? v, string u, int d = 0) => v.HasValue ? v.Value.ToString("F" + d) + u : "—";
        static string Join(params string[] a) => string.Join("  ", a.Where(x => x != null));

        void Tick()
        {
            foreach (var h in pc.Hardware) Upd(h);
            var cpu = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
            var gpu = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.GpuNvidia) ??
                      pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.GpuAmd) ??
                      pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.GpuIntel);
            var ram = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Memory);
            string cL = "—", cT = "—", gL = "—", gT = "—", rL = "—";

            if (cpu != null)
            {
                var s = All(cpu).ToList();
                var load = s.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Name == "CPU Total")?.Value;
                var t = s.FirstOrDefault(x => x.SensorType == SensorType.Temperature && (x.Name.Contains("Package") || x.Name.Contains("Tctl") || x.Name.Contains("Tdie")))?.Value
                        ?? s.FirstOrDefault(x => x.SensorType == SensorType.Temperature)?.Value;
                var pw = s.FirstOrDefault(x => x.SensorType == SensorType.Power && x.Name.Contains("Package"))?.Value;
                cL = F(load, "%"); cT = F(t, "°C");
                CpuT.Text = cL;
                CpuInfo.Text = cpu.Name + "\n" + cT + "  •  " + F(pw, " Вт");
            }
            if (gpu != null)
            {
                var s = All(gpu).ToList();
                var load = s.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Name == "GPU Core")?.Value;
                var t = s.FirstOrDefault(x => x.SensorType == SensorType.Temperature && x.Name == "GPU Core")?.Value;
                var vu = s.FirstOrDefault(x => x.Name == "GPU Memory Used")?.Value;
                var vt = s.FirstOrDefault(x => x.Name == "GPU Memory Total")?.Value;
                gL = F(load, "%"); gT = F(t, "°C");
                GpuT.Text = gL;
                GpuInfo.Text = gpu.Name + "\n" + gT + "  •  VRAM " + F(vu, "") + "/" + F(vt, " МБ");
            }
            if (ram != null)
            {
                var s = ram.Sensors;
                var load = s.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Name == "Memory")?.Value;
                var used = s.FirstOrDefault(x => x.Name == "Memory Used")?.Value;
                var free = s.FirstOrDefault(x => x.Name == "Memory Available")?.Value;
                rL = F(load, "%");
                RamT.Text = rL;
                RamInfo.Text = F(used, "", 1) + " / " + F(used + free, " ГБ", 1);
            }
            string fL = fps.Fps > 0 ? fps.Fps.ToString("F0") : "—";
            FpsT.Text = fL;
            FpsInfo.Text = fps.Available ? (fps.App ?? "ожидание игры") : "положи PresentMon.exe рядом с программой";

            if ((DateTime.Now - devT).TotalSeconds > 60)
            {
                devT = DateTime.Now;
                System.Threading.Tasks.Task.Run(() => DeviceReader.Read()).ContinueWith(t => { devs = t.Result; });
            }
            var list = devs;
            if (list.Count == 1 && list[0] == "__missing")
            { DevT.Text = "—"; DevInfo.Text = "положи BatteryHub.exe рядом с программой"; }
            else if (list.Count == 0)
            { DevT.Text = "нет устройств"; DevInfo.Text = ""; }
            else { DevT.Text = string.Join("\n", list); DevInfo.Text = ""; }

            if (ov != null && ov.IsVisible)
            {
                var it = new List<string>();
                if (st.CpuLoad || st.CpuTemp) it.Add("CPU  " + Join(st.CpuLoad ? cL : null, st.CpuTemp ? cT : null));
                if (st.GpuLoad || st.GpuTemp) it.Add("GPU  " + Join(st.GpuLoad ? gL : null, st.GpuTemp ? gT : null));
                if (st.Ram) it.Add("RAM  " + rL);
                if (st.Fps) it.Add("FPS  " + fL);
                if (st.Devices && !(list.Count == 1 && list[0] == "__missing")) it.AddRange(list);
                ov.Set(it);
            }
        }

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    }

    static class Embedded
    {
        public static string Get(string name)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCMonitor", "bin");
                Directory.CreateDirectory(dir);
                string target = Path.Combine(dir, name);
                using (var s = typeof(Embedded).Assembly.GetManifestResourceStream(name))
                {
                    if (s != null)
                    {
                        if (!File.Exists(target) || new FileInfo(target).Length != s.Length)
                            using (var f = File.Create(target)) s.CopyTo(f);
                        return target;
                    }
                }
                string side = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath), name);
                return File.Exists(side) ? side : null;
            }
            catch { return null; }
        }
    }

    static class DeviceReader
    {
        public static List<string> Read()
        {
            var res = new List<string>();
            try
            {
                string exe = Embedded.Get("BatteryHub.exe");
                if (exe == null) return new List<string> { "__missing" };
                var p = Process.Start(new ProcessStartInfo(exe, "--json") { RedirectStandardOutput = true, CreateNoWindow = true, UseShellExecute = false });
                string json = p.StandardOutput.ReadToEnd();
                p.WaitForExit(8000);
                int i = json.IndexOf('[');
                if (i < 0) return res;
                using var doc = JsonDocument.Parse(json.Substring(i));
                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    if (el.ValueKind != JsonValueKind.Object) continue;
                    string name = null; int? lvl = null; bool chg = false;
                    foreach (var pr in el.EnumerateObject())
                    {
                        string k = pr.Name.ToLowerInvariant();
                        if (pr.Value.ValueKind == JsonValueKind.String && k.Contains("name") && name == null) name = pr.Value.GetString();
                        else if (pr.Value.ValueKind == JsonValueKind.Number && (k.Contains("battery") || k.Contains("level") || k.Contains("percent")) && lvl == null) lvl = (int)pr.Value.GetDouble();
                        else if (pr.Value.ValueKind == JsonValueKind.True && k.Contains("charg")) chg = true;
                    }
                    res.Add((name ?? "Устройство") + "  " + (lvl.HasValue ? lvl + "%" : "—") + (chg ? " ⚡" : ""));
                }
            }
            catch { }
            return res;
        }
    }

    class FpsMeter
    {
        Process proc; public double Fps; public string App; public bool Available;
        Queue<DateTime> q = new Queue<DateTime>();
        public void Start()
        {
            string path = Embedded.Get("PresentMon.exe");
            if (path == null) return;
            Available = true;
            proc = Process.Start(new ProcessStartInfo(path, "--output_stdout --stop_existing_session --no_console_stats") { RedirectStandardOutput = true, CreateNoWindow = true, UseShellExecute = false });
            System.Threading.Tasks.Task.Run(() =>
            {
                int iApp = -1, iMs = -1; string line;
                while ((line = proc.StandardOutput.ReadLine()) != null)
                {
                    var c = line.Split(',');
                    if (iMs < 0) { iApp = Array.IndexOf(c, "Application"); iMs = Array.IndexOf(c, "msBetweenPresents"); continue; }
                    if (c.Length <= iMs) continue;
                    lock (q)
                    {
                        App = c[iApp]; q.Enqueue(DateTime.Now);
                        while (q.Count > 0 && (DateTime.Now - q.Peek()).TotalSeconds > 1) q.Dequeue();
                        Fps = q.Count;
                    }
                }
            });
        }
        public void Stop() { try { proc?.Kill(); } catch { } }
    }
}