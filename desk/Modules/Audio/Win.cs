using System.Diagnostics; using System.Runtime.InteropServices; using Microsoft.Win32;
namespace Desk.CoreAudio;

[StructLayout(LayoutKind.Sequential)] public struct PropertyKey { public Guid fmtid; public int pid; }
[StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort vt, r1, r2, r3; public nint p, p2; }

[ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore { [PreserveSig] int GetCount(out int count); [PreserveSig] int GetAt(int i, out PropertyKey key); [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection { [PreserveSig] int GetCount(out int count); [PreserveSig] int Item(int i, out IMMDevice device); }
[ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMMNotificationClient {
  void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state); void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id); void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
  void OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string id); void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
}
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devices); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device); [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client); [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient client); }
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume {
  [PreserveSig] int RegisterControlChangeNotify(nint p); [PreserveSig] int UnregisterControlChangeNotify(nint p); [PreserveSig] int GetChannelCount(out int count); [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid c); [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid c); [PreserveSig] int GetMasterVolumeLevel(out float level); [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
  [PreserveSig] int SetChannelVolumeLevel(int ch, float level, ref Guid c); [PreserveSig] int SetChannelVolumeLevelScalar(int ch, float level, ref Guid c); [PreserveSig] int GetChannelVolumeLevel(int ch, out float level); [PreserveSig] int GetChannelVolumeLevelScalar(int ch, out float level); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid c); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2 { [PreserveSig] int GetAudioSessionControl(nint a, int b, nint c); [PreserveSig] int GetSimpleAudioVolume(nint a, int b, nint c); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions); }
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int count); [PreserveSig] int GetSession(int i, out IAudioSessionControl2 session); }
[ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2 {
  [PreserveSig] int GetState(out int state); [PreserveSig] int GetDisplayName(nint a); [PreserveSig] int SetDisplayName(nint a, nint b); [PreserveSig] int GetIconPath(nint a); [PreserveSig] int SetIconPath(nint a, nint b); [PreserveSig] int GetGroupingParam(nint a); [PreserveSig] int SetGroupingParam(nint a, nint b); [PreserveSig] int RegisterAudioSessionNotification(nint a); [PreserveSig] int UnregisterAudioSessionNotification(nint a);
  [PreserveSig] int GetSessionIdentifier(nint a); [PreserveSig] int GetSessionInstanceIdentifier(nint a); [PreserveSig] int GetProcessId(out uint pid); [PreserveSig] int IsSystemSoundsSession();
}
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume { [PreserveSig] int SetMasterVolume(float level, ref Guid c); [PreserveSig] int GetMasterVolume(out float level); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid c); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute); }
// Interno do painel de Som: só a ordem dos métodos importa
[ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicyConfig {
  [PreserveSig] int GetMixFormat(nint a, nint b); [PreserveSig] int GetDeviceFormat(nint a, int b, nint c); [PreserveSig] int ResetDeviceFormat(nint a); [PreserveSig] int SetDeviceFormat(nint a, nint b, nint c); [PreserveSig] int GetProcessingPeriod(nint a, int b, nint c, nint d); [PreserveSig] int SetProcessingPeriod(nint a, nint b); [PreserveSig] int GetShareMode(nint a, nint b); [PreserveSig] int SetShareMode(nint a, nint b); [PreserveSig] int GetPropertyValue(nint a, int b, nint c, nint d);
  [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fxStore, ref PropertyKey key, ref PropVariant value); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
}
[ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClient { }
[ComImport, Guid("6bff4732-81ec-4ffb-ae67-b6c1bc29631f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IQuietHoursSettings { [PreserveSig] int GetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] out string profile); [PreserveSig] int SetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] string profile); }
[ComImport, Guid("f53321fa-34f8-4b7f-b9a3-361877cb94cf")] class QuietHoursSettings { }

/// <summary>O som do Windows. Chame só da thread do áudio (MTA). Toda escrita passa por Write, que não faz nada em teste.</summary>
public static class Win {
  const int Render = 0, Capture = 1, Active = 1, All = 23; const string DndOn = "Microsoft.QuietHoursProfile.PriorityOnly", DndOff = "Microsoft.QuietHoursProfile.Unrestricted", DuckingKey = @"Software\Microsoft\Multimedia\Audio", ConsentKey = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
  static readonly PropertyKey friendly = new() { fmtid = new("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 }, driver = new() { fmtid = new("026e516e-b814-414b-83cd-856d6fef4822"), pid = 2 };
  // "Escutar este dispositivo": pid 1 liga (VT_BOOL), pid 0 é a saída que toca (vazio = padrão)
  static readonly PropertyKey listen = new() { fmtid = new("24dbb0fc-9311-4b3d-9cf0-18ff155639d4"), pid = 1 }, listenTarget = new() { fmtid = new("24dbb0fc-9311-4b3d-9cf0-18ff155639d4"), pid = 0 };
  static Guid ctx; static readonly List<object> held = new();
  [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);
  static T Keep<T>(T o) where T : class { held.Add(o); return o; }
  /// <summary>Solta os objetos COM da operação: a releitura de 4 s criaria centenas até o coletor passar.</summary>
  static void Release() { foreach (var o in held) try { Marshal.ReleaseComObject(o); } catch { } held.Clear(); }
  static IMMDeviceEnumerator Enum() => Keep((IMMDeviceEnumerator)new MMDeviceEnumerator());
  static void Check(int hr, string what) { if (hr != 0) throw new Refused($"o Windows recusou {what} (0x{hr:x8})"); }

  public static Sound Read() {
    try {
      var en = Enum(); var outs = Devices(en, Render); var ins = Devices(en, Capture); string? od = Default(en, Render, 0), oc = Default(en, Render, 2), id = Default(en, Capture, 0), ic = Default(en, Capture, 2);
      var profile = Profile(); return new() { Available = true, Outputs = outs.Select(d => Describe(d, od, oc, false)).ToList(), Inputs = ins.Select(d => Describe(d, id, ic, true)).ToList(), Apps = Apps(outs), MicUsers = MicUsers(ins), DndAvailable = profile != null, Dnd = profile != null && profile != DndOff, Ducking = Ducking() };
    } finally { Release(); }
  }
  static List<IMMDevice> Devices(IMMDeviceEnumerator en, int flow) { var l = new List<IMMDevice>(); Check(en.EnumAudioEndpoints(flow, Active, out var col), "listar os aparelhos"); Keep(col); col.GetCount(out var n); for (int i = 0; i < n; i++) if (col.Item(i, out var d) == 0) l.Add(Keep(d)); return l; }
  static string? Default(IMMDeviceEnumerator en, int flow, int role) { if (en.GetDefaultAudioEndpoint(flow, role, out var d) != 0) return null; Keep(d).GetId(out var id); return id; }
  static Dev Describe(IMMDevice d, string? def, string? comm, bool capture) {
    d.GetId(out var id); d.OpenPropertyStore(0, out var st); if (st != null) Keep(st); float level = 0; bool muted = false, on = false; try { var v = Volume(d); v.GetMasterVolumeLevelScalar(out level); v.GetMute(out muted); } catch (Refused) { }
    if (capture && st != null) { var k = listen; if (st.GetValue(ref k, out var v) == 0) { on = v.vt == 11 && (v.p & 0xffff) != 0; PropVariantClear(ref v); } }
    return new(id, Str(st, friendly), Str(st, driver), id == def, id == comm, Math.Round(level, 3), muted, on, capture ? Str(st, listenTarget) : "");
  }
  static string Str(IPropertyStore? st, PropertyKey key) { if (st == null || st.GetValue(ref key, out var v) != 0) return ""; var s = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : ""; PropVariantClear(ref v); return s ?? ""; }
  static IAudioEndpointVolume Volume(IMMDevice d) { var iid = typeof(IAudioEndpointVolume).GUID; Check(d.Activate(ref iid, All, 0, out var o), "abrir o volume"); return (IAudioEndpointVolume)Keep(o); }
  static IEnumerable<IAudioSessionControl2> Sessions(IMMDevice d) { var iid = typeof(IAudioSessionManager2).GUID; if (d.Activate(ref iid, All, 0, out var o) != 0) yield break; if (((IAudioSessionManager2)Keep(o)).GetSessionEnumerator(out var l) != 0) yield break; Keep(l).GetCount(out var n); for (int i = 0; i < n; i++) if (l.GetSession(i, out var s) == 0) yield return Keep(s); }

  // ── programas: uma linha por processo, somando as saídas em que ele toca
  record Proc(string Key, string Name, DateTime Start, DateTime Seen); static readonly Dictionary<uint, Proc?> procs = new(); static DateTime procsAt;
  static Proc? Named(uint pid) {
    if (DateTime.Now - procsAt > TimeSpan.FromMinutes(1)) { procs.Clear(); procsAt = DateTime.Now; } if (procs.TryGetValue(pid, out var hit)) return hit; Proc? r = null;
    try { using var p = Process.GetProcessById((int)pid); var name = p.ProcessName; var start = DateTime.MinValue; try { start = p.StartTime; } catch { } try { if (p.MainModule?.FileVersionInfo.FileDescription is { Length: > 0 } d) name = d.Trim(); } catch { } r = new(p.ProcessName.ToLowerInvariant(), name, start, DateTime.Now); } catch { } return procs[pid] = r;
  }
  static readonly Dictionary<uint, Proc> owners = new(); static DateTime ownersAt;
  /// <summary>Dono do som: Teams e outros tocam por um processo do Edge, e cada um tem a sua linha. O vídeo do próprio Desk também.</summary>
  static Proc? Player(uint pid) {
    if (Named(pid) is not { } p || p.Key != "msedgewebview2") return Named(pid); if (DateTime.Now - ownersAt > TimeSpan.FromMinutes(1)) { owners.Clear(); ownersAt = DateTime.Now; } if (owners.TryGetValue(pid, out var hit)) return hit;
    var o = Owner(pid); return owners[pid] = o == null ? p : o.Key == "millenniumdesk" ? p with { Name = "Vídeo do Desk" } : o;
  }
  static List<AppSound> Apps(List<IMMDevice> outs) {
    var l = new List<AppSound>(); foreach (var d in outs) foreach (var s in Sessions(d)) {
      if (s.IsSystemSoundsSession() == 0) continue; s.GetState(out var state); if (state == 2 || s.GetProcessId(out var pid) != 0 || pid == 0 || Player(pid) is not { } p) continue; var v = (ISimpleAudioVolume)s; v.GetMasterVolume(out var level); v.GetMute(out var muted);
      var i = l.FindIndex(a => a.Key == p.Key); if (i < 0) l.Add(new(p.Key, p.Name, Math.Round(level, 3), muted, state == 1)); else if (state == 1) l[i] = l[i] with { Volume = Math.Round(level, 3), Muted = muted, Active = true }; } return l;
  }

  // ── quem está com o microfone aberto
  static List<MicUser> MicUsers(List<IMMDevice> ins) {
    var l = new List<MicUser>(); foreach (var d in ins) { d.GetId(out var id); foreach (var s in Sessions(d)) { s.GetState(out var state); if (state != 1 || s.GetProcessId(out var pid) != 0 || pid == 0 || Named(pid) is not { } p) continue; if (p.Key == "msedgewebview2") { if (Owner(pid) is not { } o) continue; p = o; } if (!l.Any(u => u.Key == p.Key && u.Device == id)) l.Add(new(p.Key, p.Name, id, default)); } }
    foreach (var (key, since) in Consent()) { var had = false; for (int i = 0; i < l.Count; i++) if (l[i].Key == key) { l[i] = l[i] with { Since = since }; had = true; } if (!had) l.Add(new(key, key, "", since)); } return l;
  }
  /// <summary>O registro que o Windows usa para o ícone de microfone. Programa que caiu fica "em uso" para sempre; por isso confere o processo.</summary>
  static IEnumerable<(string Key, DateTime Since)> Consent() {
    using var root = Registry.CurrentUser.OpenSubKey(ConsentKey); if (root == null) yield break;
    foreach (var n in root.GetSubKeyNames().Where(n => n != "NonPackaged")) if (InUse(root, n) is { } at) { var k = n.StartsWith("MSTeams", StringComparison.OrdinalIgnoreCase) ? "ms-teams" : n.Contains("slack", StringComparison.OrdinalIgnoreCase) ? "slack" : n.Contains("WhatsApp", StringComparison.OrdinalIgnoreCase) ? "whatsapp" : ""; if (k != "" && Alive(k, at, true)) yield return (k, at); }
    using var plain = root.OpenSubKey("NonPackaged"); if (plain == null) yield break; foreach (var n in plain.GetSubKeyNames()) if (InUse(plain, n) is { } at) { var k = Path.GetFileNameWithoutExtension(n.Split('#')[^1]).ToLowerInvariant(); if (Alive(k, at, false)) yield return (k, at); }
  }
  static DateTime? InUse(RegistryKey k, string name) { using var a = k.OpenSubKey(name); return a?.GetValue("LastUsedTimeStart") is long s && s > 0 && a.GetValue("LastUsedTimeStop") is long e && e == 0 ? DateTime.FromFileTime(s) : null; }
  static bool Alive(string key, DateTime at, bool prefix) { var l = prefix ? Process.GetProcesses().Where(p => p.ProcessName.StartsWith(key, StringComparison.OrdinalIgnoreCase)).ToArray() : Process.GetProcessesByName(key); try { return l.Any(p => { try { return p.StartTime < at; } catch { return true; } }); } finally { foreach (var p in l) p.Dispose(); } }
  /// <summary>Dono do WebView2: o Teams novo grava por um processo do Edge.</summary>
  static Proc? Owner(uint pid) { var up = new Dictionary<uint, uint>(); var h = CreateToolhelp32Snapshot(2, 0); try { var e = new PROCESSENTRY32 { size = (uint)Marshal.SizeOf<PROCESSENTRY32>() }; for (var ok = Process32First(h, ref e); ok; ok = Process32Next(h, ref e)) up[e.pid] = e.parent; } finally { CloseHandle(h); } for (int i = 0; i < 8 && up.TryGetValue(pid, out pid) && pid != 0; i++) if (Named(pid) is { } p && p.Key != "msedgewebview2") return p; return null; }
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PROCESSENTRY32 { public uint size, usage, pid; public nint heap; public uint module, threads, parent; public int pri; public uint flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe; }
  [DllImport("kernel32.dll")] static extern nint CreateToolhelp32Snapshot(uint f, uint pid); [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(nint h, ref PROCESSENTRY32 e); [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(nint h, ref PROCESSENTRY32 e); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
  public static bool Running(string process) { var l = Process.GetProcessesByName(process); foreach (var p in l) p.Dispose(); return l.Length > 0; }

  static string? Profile() { try { var q = Keep((IQuietHoursSettings)new QuietHoursSettings()); return q.GetUserSelectedProfile(out var p) == 0 ? p : null; } catch (Exception e) when (e is COMException or InvalidCastException) { return null; } }
  // Aba Comunicações do painel de Som: 0 emudece os outros, 1 (padrão) e 2 abaixam, 3 não faz nada
  static bool Ducking() { using var k = Registry.CurrentUser.OpenSubKey(DuckingKey); return k?.GetValue("UserDuckingPreference") is not 3; }

  /// <summary>Única porta de escrita.</summary>
  public static void Write(Cmd c) {
    if (Hub.Simulated("áudio: " + c)) return;
    try { switch (c.Op) {
      case "setDefault": { var pc = Keep((IPolicyConfig)new PolicyConfigClient()); foreach (var role in new[] { 0, 1, 2 }) Check(pc.SetDefaultEndpoint(c.Id, role), "trocar o aparelho padrão"); break; }
      case "setVolume": Check(Endpoint(c.Id).SetMasterVolumeLevelScalar((float)Math.Clamp(c.Volume, 0, 1), ref ctx), "mudar o volume"); break;
      case "setMute": Check(Math.Min(0, Endpoint(c.Id).SetMute(c.On, ref ctx)), "mudar o mudo"); break; // S_FALSE: já estava assim
      case "setListen": Listen(c); break;
      case "setAppVolume": ForApp(c.Id, v => v.SetMasterVolume((float)Math.Clamp(c.Volume, 0, 1), ref ctx)); break;
      case "setAppMute": ForApp(c.Id, v => v.SetMute(c.On, ref ctx)); break;
      case "setDnd": Check(Keep((IQuietHoursSettings)new QuietHoursSettings()).SetUserSelectedProfile(c.On ? DndOn : DndOff), "mudar o Não perturbe"); break;
      case "setDucking": { using var k = Registry.CurrentUser.CreateSubKey(DuckingKey); k.SetValue("UserDuckingPreference", c.On ? 1 : 3, RegistryValueKind.DWord); break; }
      default: throw new Refused("comando desconhecido: " + c.Op); } } finally { Release(); }
  }
  static IAudioEndpointVolume Endpoint(string id) { Check(Enum().GetDevice(id, out var d), "achar o aparelho"); return Volume(Keep(d)); }
  static void Listen(Cmd c) {
    var pc = Keep((IPolicyConfig)new PolicyConfigClient()); if (c.On && c.Target != "") { var tk = listenTarget; var tv = new PropVariant { vt = 31, p = Marshal.StringToCoTaskMemUni(c.Target) }; try { Check(pc.SetPropertyValue(c.Id, 0, ref tk, ref tv), "escolher a saída do Escutar"); } finally { Marshal.FreeCoTaskMem(tv.p); } }
    var lk = listen; var lv = new PropVariant { vt = 11, p = c.On ? 0xffff : 0 }; Check(pc.SetPropertyValue(c.Id, 0, ref lk, ref lv), c.On ? "ligar o Escutar" : "desligar o Escutar");
  }
  static void ForApp(string key, Func<ISimpleAudioVolume, int> f) { var done = 0; foreach (var d in Devices(Enum(), Render)) foreach (var s in Sessions(d)) { if (s.IsSystemSoundsSession() == 0 || s.GetProcessId(out var pid) != 0 || pid == 0 || Player(pid)?.Key != key) continue; if (f((ISimpleAudioVolume)s) >= 0) done++; } if (done == 0) throw new Refused("o programa não está com som aberto"); }

  // ── avisos do Windows
  sealed class Notifier(Action changed) : IMMNotificationClient {
    public void OnDeviceStateChanged(string id, int state) => changed(); public void OnDeviceAdded(string id) => changed(); public void OnDeviceRemoved(string id) => changed(); public void OnDefaultDeviceChanged(int flow, int role, string id) => changed();
    public void OnPropertyValueChanged(string id, PropertyKey key) { if (key.fmtid == listen.fmtid || key.fmtid == friendly.fmtid) changed(); }
  }
  static IMMDeviceEnumerator? watcher; static Notifier? notifier;
  public static void Watch(Action changed) { watcher = (IMMDeviceEnumerator)new MMDeviceEnumerator(); notifier = new(changed); Check(watcher.RegisterEndpointNotificationCallback(notifier), "avisar das mudanças"); }
  public static void Unwatch() { if (watcher != null && notifier != null) watcher.UnregisterEndpointNotificationCallback(notifier); watcher = null; }
}
