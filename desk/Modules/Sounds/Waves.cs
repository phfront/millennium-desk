using System.Collections.Concurrent;
namespace Desk;

/// <summary>A forma de onda real de cada arquivo (um valor a cada 10 ms) e a duração exata. Calculada uma vez, fora da tela, e guardada em DESK\waves.</summary>
public static class SoundWaves {
  public record Wave(double Duration, float[] Levels);
  static readonly ConcurrentDictionary<string, Wave?> all = new(); static readonly BlockingCollection<string> queue = new(); static readonly HashSet<string> asked = new(); static Thread? worker;
  /// <summary>Uma onda ficou pronta (nome do arquivo), na thread da tela.</summary>
  public static event Action<string>? Ready;
  public static string CacheFile(string file) => Path.Combine(Paths.Data, "waves", Path.GetFileName(file) + ".onda");
  /// <summary>null enquanto calcula ou se o arquivo não abre (veja Failed).</summary>
  public static Wave? Get(string file) { if (all.TryGetValue(file, out var w)) return w; lock (asked) if (asked.Add(file)) queue.Add(file); if (worker == null) { worker = new(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Sons, ondas" }; worker.Start(); } return null; }
  public static bool Failed(string file) => all.TryGetValue(file, out var w) && w == null;
  static void Loop() { foreach (var f in queue.GetConsumingEnumerable()) { Wave? w = null; try { w = Load(CacheFile(f)); if (w == null) { w = Compute(Path.Combine(Paths.Sounds, Path.GetFileName(f))); Save(CacheFile(f), w); } } catch (Exception e) { Log.Error("Sons", "Não deu para ler o áudio de um som", e); } all[f] = w; Hub.OnUi(() => Ready?.Invoke(f)); } }
  public static Wave Compute(string path) {
    using var d = SoundDecoder.Open(path); const int win = SoundDecoder.Rate / 100; var b = new float[win * 2 * 20]; var l = new List<float>(); double sum = 0; int n = 0; long frames = 0; int k;
    while ((k = d.Read(b, 0, b.Length)) > 0) { for (int i = 0; i + 1 < k; i += 2) { sum += b[i] * b[i] + b[i + 1] * b[i + 1]; frames++; if (++n == win) { l.Add((float)Math.Sqrt(sum / (2 * n))); sum = 0; n = 0; } } } if (n > 0) l.Add((float)Math.Sqrt(sum / (2 * n)));
    if (frames == 0) throw new InvalidDataException("O arquivo não tem áudio"); return new(frames / (double)SoundDecoder.Rate, l.ToArray());
  }
  static void Save(string f, Wave w) { Directory.CreateDirectory(Path.GetDirectoryName(f)!); using var o = new BinaryWriter(File.Create(f)); o.Write(1); o.Write(w.Duration); o.Write(w.Levels.Length); foreach (var x in w.Levels) o.Write(x); }
  static Wave? Load(string f) { try { if (!File.Exists(f)) return null; using var i = new BinaryReader(File.OpenRead(f)); if (i.ReadInt32() != 1) return null; var d = i.ReadDouble(); var l = new float[i.ReadInt32()]; for (int k = 0; k < l.Length; k++) l[k] = i.ReadSingle(); return new(d, l); } catch { return null; } }
  /// <summary>n barras de 0 a 1 do trecho; a potência deixa o trecho baixo visível ao lado do pico.</summary>
  public static double[] Bars(Wave w, int n, double start = 0, double? end = null) {
    double a = start * 100, b = Math.Max(a + 1, Math.Min(end ?? w.Duration, w.Duration) * 100); var r = new double[n];
    for (int i = 0; i < n; i++) { int x = (int)(a + (b - a) * i / n), y = Math.Max(x + 1, (int)(a + (b - a) * (i + 1) / n)); double s = 0; int c = 0; for (; x < y && x < w.Levels.Length; x++, c++) s += w.Levels[x] * w.Levels[x]; r[i] = c > 0 ? Math.Sqrt(s / c) : 0; }
    var max = r.Max(); return max <= 0 ? r : r.Select(v => Math.Pow(v / max, .8)).ToArray();
  }
}
