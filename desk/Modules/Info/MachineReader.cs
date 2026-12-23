using System.Diagnostics; using System.Net.NetworkInformation; using System.Runtime.InteropServices; using System.Text.Json.Serialization;
namespace Desk;

/// <summary>Chave "system".</summary>
public class MachinePrefs { public int AlertPercent { get; set; } = 85; [JsonIgnore] public double Limit => Math.Clamp(AlertPercent, 1, 100); }
/// <summary>Uma leitura. Percentuais de 0 a 100; null quando o computador não informa.</summary>
public record Reading(DateTime At, double Cpu, double Memory, double MemoryUsed, double MemoryTotal, double? Gpu, double? GpuTemp, double? GpuMemory, double? Disk, double DiskRead, double DiskWrite, double Down, double Up);
/// <summary>Um programa (todos os processos de mesmo nome somados).</summary>
public record Usage(string File, string Name, double Cpu, double Memory, double Gpu);

/// <summary>Passou do limite por 30 s: avisa. Só desarma 5 pontos abaixo por 15 s, para não piscar.</summary>
public sealed class Alarm {
  DateTime? over, under, last; bool on, quiet; public DateTime Since => over ?? DateTime.UtcNow; public bool Near => over != null;
  public bool Step(DateTime now, double? value, double limit) {
    if (last is { } l && (now - l).TotalSeconds is > 40 or < 0) { over = under = null; on = quiet = false; } last = now; var v = value ?? 0;
    if (v >= limit) { under = null; over ??= now; if ((now - over.Value).TotalSeconds >= 30) on = true; }
    else if (!on) over = null; else if (v >= limit - 5) under = null; else { under ??= now; if ((now - under.Value).TotalSeconds >= 15) { over = under = null; on = quiet = false; } }
    return on && !quiet;
  }
  /// <summary>Cala até a próxima vez.</summary>
  public void Hush() => quiet = true;
}

/// <summary>Lê a máquina numa thread própria, sem abrir processos: a cada 2 s com alguém olhando, a cada 10 s só para o aviso.</summary>
static class Machine {
  static readonly HashSet<object> eyes = new(), listeners = new(); static readonly object gate = new(); static readonly AutoResetEvent wake = new(false); static volatile bool alive; static readonly List<Reading> past = new(); static Reading? now; static List<Usage> programs = new();
  static readonly (string Name, Alarm Alarm)[] alarms = [("CPU", new()), ("Memória", new()), ("Placa de vídeo", new())]; static double limit = 85; static Native? native;
  /// <summary>Leitura nova, na thread da tela; só quando alguém está olhando.</summary>
  public static event Action? Changed;
  public static Reading? Now => now; public static double Limit => limit; public static string GpuName { get; private set; } = "";
  public static IReadOnlyList<Usage> Programs { get { lock (gate) return programs; } }
  /// <summary>Últimos 2 minutos.</summary>
  public static Reading[] Past { get { lock (gate) return past.ToArray(); } }
  public static void Start() { limit = Prefs.Get<MachinePrefs>("system").Limit; Prefs.Changed += k => { if (k == "system") { limit = Prefs.Get<MachinePrefs>("system").Limit; wake.Set(); } }; alive = true; new Thread(Loop) { IsBackground = true, Name = "Máquina", Priority = ThreadPriority.BelowNormal }.Start(); }
  public static void Stop() { alive = false; wake.Set(); }
  /// <summary>Quem está olhando os medidores; withPrograms também mede cada programa.</summary>
  public static void Watch(object who, bool on, bool withPrograms = false) { lock (gate) { var had = eyes.Count; var hadList = listeners.Count; if (on) eyes.Add(who); else eyes.Remove(who); if (on && withPrograms) listeners.Add(who); else listeners.Remove(who); if (listeners.Count == 0) programs = new(); if (had == 0 && eyes.Count > 0 || hadList == 0 && listeners.Count > 0) wake.Set(); } }
  static void Loop() {
    try { native = new Native(); GpuName = native.GpuName; } catch (Exception e) { Log.Error("Sistema", "Não deu para ler a máquina", e); return; }
    var bad = false; var firstList = true; native.Read(); wake.WaitOne(1000);
    while (alive) {
      bool look, list; lock (gate) { look = eyes.Count > 0; list = listeners.Count > 0; } var wait = look ? 2000 : 10000;
      try {
        var r = native.Read(); if (r != null) {
          lock (gate) { now = r; past.Add(r); past.RemoveAll(x => x.At < r.At.AddSeconds(-125) || x.At > r.At); }
          var near = r.Cpu >= limit || r.Memory >= limit || r.Gpu >= limit || alarms.Any(a => a.Alarm.Near); if (list || near) { var p = native.Programs(); if (p == null) { if (firstList && list) wait = 700; firstList = false; } else lock (gate) programs = p; } else { native.Forget(); firstList = true; }
          Judge(r); if (look) Hub.OnUi(() => Changed?.Invoke());
        } bad = false;
      } catch (Exception e) { if (!bad) Log.Error("Sistema", "Uma leitura da máquina falhou", e); bad = true; }
      wake.WaitOne(wait);
    }
    native.Dispose();
  }
  static string? said; static int saidMinutes; static DateTime saidAt;
  static void Judge(Reading r) {
    var v = new[] { r.Cpu, r.Memory, r.Gpu }; int hit = -1; for (int i = 0; i < 3; i++) if (alarms[i].Alarm.Step(r.At, v[i], limit) && hit < 0) hit = i;
    if (hit < 0) { if (said != null) Pulse.Set("system", null); said = null; return; }
    // o texto só muda quando troca o motivo ou vira o minuto; nome do programa entra assim que medido
    var (name, alarm) = alarms[hit]; var min = (int)(r.At - alarm.Since).TotalMinutes; var who = Culprit(hit); if (said == name && saidMinutes == min && (r.At - saidAt).TotalSeconds < 20) return; said = name; saidMinutes = min; saidAt = r.At;
    Pulse.Set("system", new(60, $"{name} em {v[hit]:0}% há {(min < 1 ? "30 segundos" : min == 1 ? "1 minuto" : min < 120 ? $"{min} minutos" : $"{min / 60} horas")}", who, "Entendi", () => { alarm.Hush(); wake.Set(); Pulse.Set("system", null); }));
  }
  static string Culprit(int what) { lock (gate) { var p = what switch { 0 => programs.MaxBy(x => x.Cpu), 1 => programs.MaxBy(x => x.Memory), _ => programs.MaxBy(x => x.Gpu) }; return p == null ? "" : what switch { 0 => p.Cpu < 10 ? "Vários programas somados" : $"{p.Name} usa {p.Cpu:0}%", 1 => $"{p.Name} usa {Bytes(p.Memory)}", _ => p.Gpu < 5 ? "" : $"{p.Name} usa {p.Gpu:0}%" }; } }
  static readonly System.Globalization.CultureInfo Br = new("pt-BR");
  public static string Bytes(double b) => b >= 1L << 30 ? (b / (1L << 30)).ToString(b >= 100d * (1L << 30) ? "0" : "0.0", Br) + " GB" : b >= 1 << 20 ? $"{b / (1 << 20):0} MB" : $"{b / 1024:0} KB";
  public static string Rate(double b) => b >= 1 << 20 ? (b / (1 << 20)).ToString("0.0", Br) + " MB/s" : $"{b / 1024:0} KB/s";

  /// <summary>As chamadas do Windows: contadores (PDH), DXGI e lista de processos numa chamada só.</summary>
  internal sealed unsafe class Native : IDisposable {
    readonly nint query, gpu, gpuMem, idle, read, write; readonly string luid = ""; readonly uint adapter; public string GpuName { get; } = ""; nint buf; uint cap;
    long lastIdle, lastBusy, lastTick; long netDown, netUp, netTick; NetworkInterface[]? nics; volatile bool nicsOld = true; Dictionary<int, double> gpuByPid = new();
    Dictionary<(int Pid, long Born), long>? cpuBefore; long cpuTick; readonly Dictionary<string, string> friendly = new(); byte[] list = new byte[1 << 20];
    public Native() {
      if (PdhOpenQuery(null, 0, out query) != 0) throw new InvalidOperationException("PDH não abriu");
      nint Add(string path) => PdhAddEnglishCounter(query, path, 0, out var c) == 0 ? c : 0;
      (GpuName, luid, adapter) = PickGpu(); if (luid != "") { gpu = Add(@"\GPU Engine(*engtype_3D)\Utilization Percentage"); gpuMem = Add(@"\GPU Adapter Memory(*)\Dedicated Usage"); }
      idle = Add(@"\PhysicalDisk(*)\% Idle Time"); read = Add(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec"); write = Add(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec"); NetworkChange.NetworkAddressChanged += NetMoved;
    }
    void NetMoved(object? s, EventArgs e) => nicsOld = true;
    /// <summary>null na primeira vez: CPU e contadores precisam de duas.</summary>
    public Reading? Read() {
      GetSystemTimes(out var i, out var k, out var u); PdhCollectQueryData(query); var busy = k + u; var first = lastBusy == 0; var cpu = busy > lastBusy ? 100d * (1 - (double)(i - lastIdle) / (busy - lastBusy)) : 0; lastIdle = i; lastBusy = busy; lastTick = Environment.TickCount64; var (down, up) = Net(); if (first) return null;
      var m = new MEMORYSTATUSEX { Length = (uint)sizeof(MEMORYSTATUSEX) }; GlobalMemoryStatusEx(ref m); double total = m.TotalPhys, used = total - m.AvailPhys;
      double? g = null, gm = null; if (gpu != 0) { var engines = new Dictionary<string, double>(); gpuByPid = new(); foreach (var (n, v) in Values(gpu)) { var at = n.IndexOf("luid", StringComparison.Ordinal); if (at < 0 || !n.AsSpan(at).StartsWith(luid, StringComparison.OrdinalIgnoreCase)) continue; var e = n[at..]; engines[e] = engines.GetValueOrDefault(e) + v; if (v > 0 && int.TryParse(n.AsSpan(4, at - 5), out var pid)) gpuByPid[pid] = gpuByPid.GetValueOrDefault(pid) + v; } g = engines.Count > 0 ? Math.Clamp(engines.Values.Max(), 0, 100) : 0; }
      if (gpuMem != 0) gm = Values(gpuMem).Where(x => x.Name.StartsWith(luid, StringComparison.OrdinalIgnoreCase)).Select(x => (double?)x.Value).Sum();
      double? d = null; if (idle != 0) { var l = Values(idle).Where(x => x.Name != "_Total").ToList(); if (l.Count > 0) d = Math.Clamp(100 - l.Min(x => x.Value), 0, 100); }
      return new(DateTime.UtcNow, Math.Clamp(cpu, 0, 100), 100 * used / Math.Max(1, total), used, total, g, Temp(), gm, d, One(read), One(write), down, up);
    }
    double One(nint c) => c != 0 && PdhGetFormattedCounterValue(c, 0x200, 0, out var v) == 0 ? Math.Max(0, v.Value) : 0;
    List<(string Name, double Value)> Values(nint c) {
      var l = new List<(string, double)>(); uint size = cap; var r = PdhGetFormattedCounterArray(c, 0x8200, ref size, out var n, buf); if (r == 0x800007D2) { cap = size + 16384; buf = Marshal.ReAllocHGlobal(buf, (nint)cap); size = cap; r = PdhGetFormattedCounterArray(c, 0x8200, ref size, out n, buf); }
      if (r == 0) { var p = (PDHITEM*)buf; for (uint i = 0; i < n; i++) if (p[i].Status <= 1) l.Add((new string(p[i].Name), p[i].Value)); } return l;
    }
    /// <summary>Só as conexões com saída (gateway), para não contar duas vezes redes virtuais.</summary>
    (double, double) Net() {
      if (nicsOld || nics == null) { nicsOld = false; netTick = 0; try { nics = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Count > 0).ToArray(); } catch { nics = []; } }
      long a = 0, b = 0; try { foreach (var n in nics) { var s = n.GetIPStatistics(); a += s.BytesReceived; b += s.BytesSent; } } catch { nicsOld = true; return (0, 0); }
      var t = Environment.TickCount64; var dt = (t - netTick) / 1000d; var o = netTick == 0 || dt < .2 ? (0, 0) : (Math.Max(0, (a - netDown) / dt), Math.Max(0, (b - netUp) / dt)); netDown = a; netUp = b; netTick = t; return o;
    }
    double? Temp() { if (adapter == 0) return null; PERFDATA p = default; var q = new QUERYADAPTER { Adapter = adapter, Type = 62, Data = &p, Size = (uint)sizeof(PERFDATA) }; return D3DKMTQueryAdapterInfo(ref q) == 0 && p.Temperature is > 0 and < 1500 ? p.Temperature / 10d : null; }
    public void Forget() => cpuBefore = null;
    /// <summary>null na primeira vez: o uso de CPU é a diferença entre duas listas.</summary>
    public List<Usage>? Programs() {
      uint need; int st; while ((st = Query(out need)) == unchecked((int)0xC0000004)) list = new byte[need + (256 << 10)]; if (st != 0) throw new InvalidOperationException($"Lista de processos: 0x{st:x8}");
      var tick = Stopwatch.GetTimestamp(); var before = cpuBefore; var dt = Stopwatch.GetElapsedTime(cpuTick, tick).TotalSeconds * 1e7 * Environment.ProcessorCount; var after = new Dictionary<(int, long), long>(); var sum = new Dictionary<string, (double Cpu, double Mem, double Gpu, int Pid)>(StringComparer.OrdinalIgnoreCase);
      fixed (byte* b = list) for (var p = b; ;) {
        var pid = (int)*(nint*)(p + 80); if (pid != 0) {
          var len = *(ushort*)(p + 56); var name = pid == 4 || len == 0 ? "System" : new string(*(char**)(p + 64), 0, len / 2); var time = *(long*)(p + 40) + *(long*)(p + 48); var key = (pid, *(long*)(p + 32)); after[key] = time; var s = sum.GetValueOrDefault(name);
          var use = before != null ? Math.Max(0, time - before.GetValueOrDefault(key, before.Count > 0 ? 0 : time)) * 100d / dt : 0; sum[name] = (s.Cpu + use, s.Mem + *(long*)(p + 8), s.Gpu + gpuByPid.GetValueOrDefault(pid), s.Pid == 0 ? pid : s.Pid);
        } var next = *(uint*)p; if (next == 0) break; p += next;
      }
      cpuBefore = after; cpuTick = tick; if (before == null) return null; double total = Math.Max(1, now?.MemoryTotal ?? 1);
      return sum.Select(x => (x.Key, x.Value, Score: x.Value.Cpu + x.Value.Gpu + 100 * x.Value.Mem / total)).OrderByDescending(x => x.Score).Take(14).Select(x => new Usage(x.Key, Friendly(x.Key, x.Value.Pid), Math.Min(100, x.Value.Cpu), x.Value.Mem, Math.Min(100, x.Value.Gpu))).ToList();
    }
    int Query(out uint need) { fixed (byte* b = list) return NtQuerySystemInformation(5, b, (uint)list.Length, out need); }
    /// <summary>Nome como no Gerenciador de Tarefas: a descrição do executável.</summary>
    string Friendly(string file, int pid) {
      if (friendly.TryGetValue(file, out var n)) return n; n = file switch { "System" => "Windows", "svchost.exe" => "Serviços do Windows", "Memory Compression" => "Memória compactada", "dwm.exe" => "Tela do Windows", "node.exe" => "Node.js", "MsMpEng.exe" => "Antivírus do Windows", _ => "" };
      if (n == "") { var h = OpenProcess(0x1000, false, pid); if (h != 0) { var c = stackalloc char[1024]; uint len = 1024; if (QueryFullProcessImageName(h, 0, c, ref len)) try { n = FileVersionInfo.GetVersionInfo(new string(c, 0, (int)len)).FileDescription?.Trim() ?? ""; } catch { } CloseHandle(h); } if (n.Length is 0 or > 40) n = file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file; } return friendly[file] = n;
    }
    /// <summary>A placa de mais memória dedicada, fora as de software.</summary>
    static (string, string, uint) PickGpu() {
      try {
        var iid = typeof(IFactory1).GUID; if (CreateDXGIFactory1(ref iid, out var f) != 0) return ("", "", 0); DESC1 best = default; var any = false;
        for (uint i = 0; f.EnumAdapters1(i, out var a) == 0; i++) { if (a.GetDesc1(out var d) == 0 && (d.Flags & 2) == 0 && (!any || d.DedicatedVideoMemory > best.DedicatedVideoMemory)) { best = d; any = true; } Marshal.ReleaseComObject(a); } Marshal.ReleaseComObject(f); if (!any) return ("", "", 0);
        var o = new OPENADAPTER { Low = best.LuidLow, High = best.LuidHigh }; return (best.Description, $"luid_0x{best.LuidHigh:x8}_0x{best.LuidLow:x8}", D3DKMTOpenAdapterFromLuid(ref o) == 0 ? o.Adapter : 0);
      } catch (Exception e) { Log.Info("Placa de vídeo não encontrada: " + e.Message); return ("", "", 0); }
    }
    public void Dispose() { NetworkChange.NetworkAddressChanged -= NetMoved; PdhCloseQuery(query); Marshal.FreeHGlobal(buf); buf = 0; if (adapter != 0) { var a = adapter; D3DKMTCloseAdapter(ref a); } }

    [StructLayout(LayoutKind.Sequential)] struct MEMORYSTATUSEX { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, Extended; }
    [StructLayout(LayoutKind.Sequential)] struct PDHITEM { public char* Name; public uint Status, Pad; public double Value; }
    [StructLayout(LayoutKind.Sequential)] struct PDHVALUE { public uint Status, Pad; public double Value; }
    [StructLayout(LayoutKind.Sequential)] struct OPENADAPTER { public uint Low; public int High; public uint Adapter; }
    [StructLayout(LayoutKind.Sequential)] struct QUERYADAPTER { public uint Adapter; public int Type; public void* Data; public uint Size; }
    [StructLayout(LayoutKind.Sequential)] struct PERFDATA { public uint Index; public ulong MemoryHz, MemoryMax, MemoryMaxOc, MemoryBand, PcieBand; public uint Fan, Power, Temperature; public byte State; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] internal struct DESC1 { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description; public uint VendorId, DeviceId, SubSysId, Revision; public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory; public uint LuidLow; public int LuidHigh; public uint Flags; }
    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IAdapter1 { void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); [PreserveSig] int GetDesc1(out DESC1 d); }
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IFactory1 { void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); [PreserveSig] int EnumAdapters1(uint i, out IAdapter1 a); }
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IFactory1 f);
    [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromLuid(ref OPENADAPTER o); [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref QUERYADAPTER q); [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint a);
    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string? src, nint user, out nint q); [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(nint q, string path, nint user, out nint c); [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint q); [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint q);
    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")] static extern uint PdhGetFormattedCounterArray(nint c, uint fmt, ref uint size, out uint n, nint buf); [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(nint c, uint fmt, nint type, out PDHVALUE v);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user); [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m); [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, byte* b, uint size, out uint need);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint access, bool inherit, int pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h); [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")] static extern bool QueryFullProcessImageName(nint h, uint flags, char* name, ref uint size);
  }
}
