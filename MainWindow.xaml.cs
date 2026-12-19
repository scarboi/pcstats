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
        DateTime devT = DateTime.MinValue; bool devBusy;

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
        { if (msg == 0x0312) { SwitchMode(); handled = true; } if (msg == 0x0219) devT = DateTime.Now.AddSeconds(-7); return IntPtr.Zero; }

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
            string cL = "—", cT = "—", gL = "—", gT = "—", rL = "—", rG = "—";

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
                rG = F(used, "", 1) + "/" + F(used + free, " ГБ", 1); RamInfo.Text = F(used, "", 1) + " / " + F(used + free, " ГБ", 1);
            }
            var fs = fps.Snapshot();
            string fL = fs.fps > 0 ? fs.fps.ToString("F0") : "—";
            FpsT.Text = fL;
            FpsInfo.Text = fps.Available ? (fs.app ?? "ожидание игры") : "PresentMon не найден";

            if (!devBusy && (DateTime.Now - devT).TotalSeconds > 10)
            {
                devBusy = true; devT = DateTime.Now;
                System.Threading.Tasks.Task.Run(() => DeviceReader.Read()).ContinueWith(t =>
                { if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) devs = t.Result; devBusy = false; });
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
                if (st.Ram) it.Add("RAM  " + Join(rL, st.RamGb ? rG : null));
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
        Process proc; string path; DateTime lastLaunch = DateTime.MinValue;
        public bool Available;
        Dictionary<string, Queue<DateTime>> q = new Dictionary<string, Queue<DateTime>>();
        static readonly string[] Ignore = { "dwm.exe", "explorer.exe", "PCMonitor.exe", "PresentMon.exe", "SearchHost.exe", "ShellExperienceHost.exe", "StartMenuExperienceHost.exe", "TextInputHost.exe", "LockApp.exe", "msedgewebview2.exe" };

        public void Start()
        {
            path = Embedded.Get("PresentMon.exe");
            if (path == null) return;
            Available = true;
            Launch();
        }

        void Launch()
        {
            lastLaunch = DateTime.Now;
            try
            {
                foreach (var o in Process.GetProcessesByName("PresentMon")) { try { o.Kill(); o.WaitForExit(2000); } catch { } }
                var p = Process.Start(new ProcessStartInfo(path, "--output_stdout --stop_existing_session --no_console_stats")
                { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, UseShellExecute = false });
                proc = p;
                p.ErrorDataReceived += (s, e) => { };
                p.BeginErrorReadLine();
                System.Threading.Tasks.Task.Run(() =>
                {
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        if (line.StartsWith("Application,")) continue;
                        int i = line.IndexOf(',');
                        if (i <= 0) continue;
                        string app = line.Substring(0, i);
                        lock (q)
                        {
                            if (!q.TryGetValue(app, out var d)) { d = new Queue<DateTime>(); q[app] = d; }
                            d.Enqueue(DateTime.Now);
                        }
                    }
                });
            }
            catch { }
        }

        public (double fps, string app) Snapshot()
        {
            if (!Available) return (0, null);
            if ((proc == null || proc.HasExited) && (DateTime.Now - lastLaunch).TotalSeconds > 5) Launch();
            lock (q)
            {
                string best = null; int bc = 0; var now = DateTime.Now;
                foreach (var kv in q)
                {
                    while (kv.Value.Count > 0 && (now - kv.Value.Peek()).TotalSeconds > 1) kv.Value.Dequeue();
                    if (Ignore.Contains(kv.Key, StringComparer.OrdinalIgnoreCase)) continue;
                    if (kv.Value.Count > bc) { bc = kv.Value.Count; best = kv.Key; }
                }
                return (bc, best);
            }
        }
        public void Stop() { try { proc?.Kill(); } catch { } }
    }
}