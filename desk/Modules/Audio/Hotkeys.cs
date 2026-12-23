using System.Runtime.InteropServices; using Desk.CoreAudio;
namespace Desk;

/// <summary>Atalhos globais. Uma thread com fila de mensagens registra e escuta; o que falha é tentado de novo a cada 30 s.</summary>
public static class Hotkeys {
  static readonly (string Id, string Name, Func<HotkeyPrefs, string> Get, Action Run)[] all = [("open", "abrir Áudio e voz", h => h.Open, () => Hub.OnUi(() => { App.Main.BringUp(); App.Main.OpenSettings("audio"); })), ("mute", "mutar a voz", h => h.Mute, () => AudioEngine.I.ToggleNow())];
  static readonly Dictionary<string, string> problems = new(); static readonly HashSet<int> live = new(); static uint tid; static volatile bool paused; static string applied = "";
  /// <summary>Na thread da tela.</summary>
  public static event Action? Changed;
  /// <summary>Por que o atalho não está valendo, ou "".</summary>
  public static string Problem(string id) { lock (problems) return problems.GetValueOrDefault(id, ""); }
  public static void Start() {
    var ready = new ManualResetEventSlim(); new Thread(() => { tid = GetCurrentThreadId(); PeekMessage(out _, 0, 0, 0, 0); ready.Set(); Sync(); SetTimer(0, 0, 30000, 0); while (GetMessage(out var m, 0, 0, 0) > 0) { if (m.msg == 0x312 && m.w >= 1 && m.w <= all.Length) all[m.w - 1].Run(); else if (m.msg is 0x8000 || m.msg == 0x113 && problems.Count > 0) Sync(); } foreach (var i in live) UnregisterHotKey(0, i); }) { IsBackground = true, Name = "Atalhos" }.Start(); ready.Wait(1000);
    Prefs.Changed += k => { if (k == "audio") Wake(); };
  }
  public static void Stop() => PostThreadMessage(tid, 0x12, 0, 0);
  static void Wake() => PostThreadMessage(tid, 0x8000, 0, 0);
  /// <summary>Solta as teclas enquanto o Pedro escolhe outras, senão elas agem em vez de serem lidas.</summary>
  public static void Pause(bool on) { paused = on; Wake(); }
  static void Sync() {
    var h = Prefs.Get<AudioPrefs>("audio").Hotkeys; foreach (var i in live) UnregisterHotKey(0, i); live.Clear(); var bad = new Dictionary<string, string>(); var seen = new Dictionary<string, string>();
    if (!paused) for (int i = 0; i < all.Length; i++) {
      var (id, name, get, _) = all[i]; var keys = get(h); if (keys == "") continue; if (seen.TryGetValue(keys, out var other)) { bad[id] = "Estas teclas já servem para " + other; continue; } seen[keys] = name;
      if (Keys.Parse(keys) is not { } k) { bad[id] = "O Desk não entende estas teclas. Escolha outras"; continue; }
      bool ok; if (Hub.Simulated("atalho global " + keys)) ok = !Win.Running("millennium-desk"); else { ok = RegisterHotKey(0, i + 1, k.Mods | 0x4000, k.Vk); if (ok) live.Add(i + 1); }
      if (!ok) bad[id] = Win.Running("millennium-desk") ? "O Desk antigo está aberto e já usa atalhos assim. Feche-o ou escolha outras teclas" : "Outro programa já usa estas teclas. Escolha outras";
    }
    var sig = string.Join("|", bad.Select(b => b.Key + b.Value)); lock (problems) { problems.Clear(); foreach (var (k, v) in bad) problems[k] = v; } if (sig == applied) return; applied = sig; if (sig != "") Log.Info("Atalhos sem efeito: " + sig); Hub.OnUi(() => Changed?.Invoke());
  }
  [StructLayout(LayoutKind.Sequential)] struct MSG { public nint hwnd; public uint msg; public nint w, l; public uint time; public int x, y; public uint priv; }
  [DllImport("user32.dll")] static extern int GetMessage(out MSG m, nint h, uint a, uint b); [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, nint h, uint a, uint b, uint r); [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, nint w, nint l); [DllImport("user32.dll")] static extern nint SetTimer(nint h, nint id, uint ms, nint f);
  [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(nint h, int id, uint mods, uint vk); [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h, int id); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
}
