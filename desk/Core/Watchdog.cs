using System.Diagnostics; using System.Runtime.InteropServices;
namespace Desk;

/// <summary>
/// Vigia de travamento: uma thread à parte confere se a tela, o som do Windows e o motor dos Sons ainda respondem. Passou do limite,
/// escreve no registro quem parou e em que passo, e guarda uma foto do processo (travou-*.dmp, até 3, só neste computador).
/// </summary>
public static class Watchdog {
  sealed class Mark { public string Step = ""; public long At; public bool Told; }
  static readonly Dictionary<string, Mark> busy = new(); static long ui; static bool uiTold; static int dumps;
  /// <summary>Marca o começo de um trabalho que pode não voltar; Dispose marca o fim.</summary>
  public static IDisposable In(string who, string step) { lock (busy) busy[who] = new() { Step = step, At = Environment.TickCount64 }; return new Out(who); }
  sealed class Out(string who) : IDisposable { public void Dispose() { Mark? m; lock (busy) busy.Remove(who, out m); if (m?.Told == true) Log.Info($"VIGIA {who} voltou depois de {(Environment.TickCount64 - m.At) / 1000.0:0.0} s em: {m.Step}"); } }
  public static void Start() {
    ui = Environment.TickCount64; Hub.Every(1, () => { if (uiTold) Log.Info($"VIGIA a tela voltou depois de {(Environment.TickCount64 - ui) / 1000.0:0.0} s"); uiTold = false; Interlocked.Exchange(ref ui, Environment.TickCount64); });
    new Thread(() => { long last = Environment.TickCount64; while (true) { Thread.Sleep(1000); var now = Environment.TickCount64; if (now - last > 5000) { Interlocked.Exchange(ref ui, now); lock (busy) foreach (var m in busy.Values) m.At = now; } last = now; Look(now); } }) { IsBackground = true, Name = "Vigia", Priority = ThreadPriority.AboveNormal }.Start(); // salto grande no relógio é o PC que dormiu
  }
  static void Look(long now) {
    var l = new List<string>(); var u = now - Interlocked.Read(ref ui); if (u > 5000 && !uiTold) { uiTold = true; l.Add($"tela parada há {u / 1000.0:0.0} s"); }
    lock (busy) foreach (var (who, m) in busy) if (now - m.At > 5000 && !m.Told) { m.Told = true; l.Add($"{who} parado há {(now - m.At) / 1000.0:0.0} s em: {m.Step}"); }
    if (l.Count == 0) return; string all; lock (busy) all = string.Join("; ", busy.Select(b => $"{b.Key}: {b.Value.Step}")); Log.Info($"VIGIA {string.Join(" | ", l)} (em curso: {(all == "" ? "nada" : all)})"); Dump();
  }
  static void Dump() {
    if (dumps++ >= 2) return; try {
      foreach (var f in new DirectoryInfo(Paths.Data).GetFiles("travou-*.dmp").OrderByDescending(f => f.LastWriteTime).Skip(2)) f.Delete();
      var path = Path.Combine(Paths.Data, $"travou-{DateTime.Now:MMdd-HHmmss}.dmp"); using var o = File.Create(path); using var p = Process.GetCurrentProcess(); var ok = MiniDumpWriteDump(p.Handle, (uint)p.Id, o.SafeFileHandle.DangerousGetHandle(), 0x1000 | 0x4 | 0x20, 0, 0, 0); Log.Info($"VIGIA foto do processo: {(ok ? path : "não deu, erro " + Marshal.GetLastWin32Error())}");
    } catch (Exception e) { Log.Error("Vigia", "A foto do processo falhou", e); }
  }
  [DllImport("dbghelp.dll", SetLastError = true)] static extern bool MiniDumpWriteDump(nint process, uint id, nint file, uint type, nint exception, nint stream, nint callback);
}
