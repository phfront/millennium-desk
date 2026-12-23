using System.Text.Json; using System.Text.RegularExpressions;
namespace Desk;

public record SoundItem(long Id, string Name, string Color, string Color2, double Volume, string File, int Slot, bool Active, double TrimStart, double? TrimEnd, bool Favorite) {
  [System.Text.Json.Serialization.JsonIgnore] public string FilePath => Path.Combine(Paths.Sounds, Path.GetFileName(File));
}
public class GridSize { public int Columns { get; set; } = 4; public int Rows { get; set; } = 2; }
/// <summary>Ajustes dos Sons (chave "sounds"), no formato da 0.1. Rótulo vazio = automático.</summary>
public class SoundPrefs {
  public string OutputDeviceId { get; set; } = ""; public string OutputDeviceLabel { get; set; } = ""; public bool MonitorEnabled { get; set; } = true; public string MonitorDeviceId { get; set; } = ""; public string MonitorDeviceLabel { get; set; } = "";
  public double Volume { get; set; } = 1; public double MonitorVolume { get; set; } = .6; public GridSize Grid { get; set; } = new(); public int AutoLockSeconds { get; set; }
  public static SoundPrefs Now { get { var p = Prefs.Get<SoundPrefs>("sounds"); p.Grid ??= new(); p.Grid.Columns = Math.Clamp(p.Grid.Columns, 1, 16); p.Grid.Rows = Math.Clamp(p.Grid.Rows, 1, 6); p.Volume = Math.Clamp(p.Volume, 0, 1); p.MonitorVolume = Math.Clamp(p.MonitorVolume, 0, 1); p.AutoLockSeconds = Math.Clamp(p.AutoLockSeconds, 0, 3600); return p; } }
  [System.Text.Json.Serialization.JsonIgnore] public int Count => Grid.Columns * Grid.Rows;
}

/// <summary>Regras da grade, sem banco nem tela. Encolher a grade não mexe em nenhum som: quem passa do último lugar só deixa de aparecer.</summary>
public static class SoundGrid {
  /// <summary>O som de cada lugar. Dois no mesmo lugar: vale o mais antigo, o outro fica no catálogo.</summary>
  public static SoundItem?[] Cells(IEnumerable<SoundItem> all, int count) { var r = new SoundItem?[count]; foreach (var s in all.OrderBy(s => s.Id)) if (s.Active && s.Slot >= 0 && s.Slot < count) r[s.Slot] ??= s; return r; }
  public static List<SoundItem> Outside(IEnumerable<SoundItem> all, int count) { var on = Cells(all, count).Where(s => s != null).Select(s => s!.Id).ToHashSet(); return all.Where(s => !on.Contains(s.Id)).OrderBy(s => s.Active ? 0 : 1).ThenBy(s => s.Slot).ThenBy(s => s.Id).ToList(); }
  /// <summary>O lugar preferido, se livre; senão o primeiro livre; -1 com a grade cheia.</summary>
  public static int Free(IEnumerable<SoundItem> all, int count, int preferred = -1) { var c = Cells(all, count); return preferred >= 0 && preferred < count && c[preferred] == null ? preferred : Array.IndexOf(c, null); }
  /// <summary>Põe o som no lugar. Ocupado: quem já estava na grade troca; quem veio do catálogo tira o ocupante. Devolve só o que mudou.</summary>
  public static List<SoundItem> Place(IReadOnlyList<SoundItem> all, long id, int slot, int count) {
    var s = all.First(x => x.Id == id); if (slot < 0 || slot >= count) return []; var there = Cells(all, count)[slot]; if (there?.Id == id) return [];
    var r = new List<SoundItem> { s with { Slot = slot, Active = true } }; if (there != null) r.Add(s.Active ? there with { Slot = s.Slot } : there with { Active = false }); return r;
  }
  /// <summary>Recorte válido: dentro do arquivo e com pelo menos 0,1 s; encostado no fim vira "até o fim".</summary>
  public static (double Start, double? End) Trim(double start, double? end, double duration) {
    const double min = .1; if (duration <= min) return (0, null); start = Math.Clamp(start, 0, duration - min); var e = Math.Clamp(end ?? duration, start + min, duration); return (Math.Round(start, 3), e >= duration - .005 ? null : Math.Round(e, 3));
  }
}

public static class SoundColors {
  public static readonly (string A, string B)[] Palette = [("#ff8a5c", "#e2416b"), ("#ffd166", "#f28c28"), ("#8c8dff", "#5a67ff"), ("#4cc9a0", "#1f8f7a"), ("#ff6fb5", "#a64dff"), ("#5ec8f2", "#3a6fd8"), ("#b4e05a", "#4caf50"), ("#c084fc", "#7c3aed"), ("#f87171", "#b91c1c"), ("#fbbf24", "#ef6c00"), ("#38bdf8", "#0e7490"), ("#f9a8d4", "#ec4899"), ("#86efac", "#16a34a"), ("#4a7fc8", "#6b4a6e")];
  static double[] Rgb(string h) { h = h.TrimStart('#'); return [.. new[] { 0, 2, 4 }.Select(i => Convert.ToByte(h.Substring(i, 2), 16) / 255.0)]; }
  static string Hex(IEnumerable<double> c) => "#" + string.Concat(c.Select(v => ((int)Math.Round(Math.Clamp(v, 0, 1) * 255)).ToString("x2")));
  public static bool Valid(string? h) => h != null && Regex.IsMatch(h, "^#[0-9a-fA-F]{6}$");
  public static double Lum(string h) { var c = Rgb(h).Select(v => v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4)).ToArray(); return .2126 * c[0] + .7152 * c[1] + .0722 * c[2]; }
  public static string Mix(string a, string b, double t) { var x = Rgb(a); var y = Rgb(b); return Hex(x.Select((v, i) => v + (y[i] - v) * t)); }
  /// <summary>A mesma cor, clareada ou escurecida só até dar para ler sobre o fundo.</summary>
  public static string Readable(string h, bool light) { var r = h; for (var t = .1; t < 1 && (light ? Lum(r) > .15 : Lum(r) < .3); t += .1) r = Mix(h, light ? "#10131a" : "#ffffff", t); return r; }
  /// <summary>Letra sobre o botão cheio de cor.</summary>
  public static string Ink(string a, string b) { var l = (Lum(a) + Lum(b)) / 2; return 1.05 / (l + .05) > (l + .05) / .055 ? "#ffffff" : "#14110f"; }
  public static string FromHue(double hue) => Hsl(hue, .88, .67);
  static string Hsl(double h, double s, double l) { var c = (1 - Math.Abs(2 * l - 1)) * s; double F(double o) { var k = (o + h / 30) % 12; return l - c / 2 * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)); } return Hex([F(0), F(8), F(4)]); }
  public static double Hue(string hex) { var c = Rgb(hex); double r = c[0], g = c[1], b = c[2], max = c.Max(), d = max - c.Min(); if (d == 0) return 0; return 60 * (max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4); }
  /// <summary>O par da paleta ou, para cor livre, a vizinha mais quente e mais escura.</summary>
  public static string Second(string a) { foreach (var p in Palette) if (p.A == a.ToLowerInvariant()) return p.B; var c = Rgb(a); double max = c.Max(), min = c.Min(), l = (max + min) / 2, s = max == min ? 0 : (max - min) / (l > .5 ? 2 - max - min : max + min); return Hsl((Hue(a) - 18 + 360) % 360, Math.Min(1, s + .08), Math.Max(.12, l - .14)); }
}

/// <summary>A tabela sounds em memória. Tudo na thread da tela.</summary>
public static class SoundStore {
  const string Cols = "id,name,color,color_2,volume,file_name,grid_slot,active,trim_start,trim_end,favorite";
  static List<SoundItem> all = new(); public static IReadOnlyList<SoundItem> All => all; public static event Action? Changed;
  public static SoundItem? Find(long id) => all.FirstOrDefault(s => s.Id == id);
  public static void Load() {
    all = Db.Query($"SELECT {Cols} FROM sounds ORDER BY active DESC, grid_slot, id", r => { var a = r.GetString(2); var b = r.GetString(3); return new SoundItem(r.GetInt64(0), r.GetString(1), SoundColors.Valid(a) ? a : "#ff8a5c", SoundColors.Valid(b) ? b : "#e2416b", Math.Clamp(r.GetDouble(4), 0, 1), r.GetString(5), r.GetInt32(6), r.GetInt32(7) == 1, r.GetDouble(8), r.IsDBNull(9) ? null : r.GetDouble(9), r.GetInt32(10) == 1); });
    Changed?.Invoke();
  }
  static void Write(SoundItem s) => Db.Exec("UPDATE sounds SET name=$2,color=$3,color_2=$4,volume=$5,file_name=$6,grid_slot=$7,active=$8,trim_start=$9,trim_end=$10,favorite=$11,updated_at=datetime('now') WHERE id=$1", s.Id, s.Name, s.Color, s.Color2, s.Volume, s.File, s.Slot, s.Active ? 1 : 0, s.TrimStart, s.TrimEnd, s.Favorite ? 1 : 0);
  static long Insert(SoundItem s) => Db.Insert($"INSERT INTO sounds({(s.Id > 0 ? "id," : "")}name,color,color_2,volume,file_name,grid_slot,active,trim_start,trim_end,favorite) VALUES({(s.Id > 0 ? "$11," : "")}$1,$2,$3,$4,$5,$6,$7,$8,$9,$10)", [s.Name, s.Color, s.Color2, s.Volume, s.File, s.Slot, s.Active ? 1 : 0, s.TrimStart, s.TrimEnd, s.Favorite ? 1 : 0, .. s.Id > 0 ? new object?[] { s.Id } : []]);
  /// <summary>Grava os sons mudados, avisa e oferece Desfazer.</summary>
  public static void Save(string? message, params SoundItem[] changed) {
    var old = changed.Select(c => Find(c.Id)).OfType<SoundItem>().ToArray(); if (changed.Length == 0 || old.SequenceEqual(changed)) return;
    Db.Tx(() => { foreach (var s in changed) Write(s); }); Load(); if (message != null) Toast.Show(message, () => { Db.Tx(() => { foreach (var s in old) Write(s); }); Load(); });
  }
  static int Count => SoundPrefs.Now.Count;
  public static void Place(long id, int slot) { var c = SoundGrid.Place(all, id, slot, Count); if (c.Count == 0) return; var s = c[0]; Save(c.Count == 1 ? $"{s.Name} foi para o lugar {slot + 1}" : c[1].Active && c[1].Slot < Count ? $"{s.Name} trocou com {c[1].Name}" : $"{s.Name} entrou no lugar de {c[1].Name}", c.ToArray()); }
  public static bool OnGrid(SoundItem s) => SoundGrid.Cells(all, Count).Any(x => x?.Id == s.Id);
  public static void SetOnGrid(SoundItem s, bool on) {
    if (!on) { Save($"{s.Name} saiu da grade", s with { Active = false }); return; }
    var slot = SoundGrid.Free(all, Count, s.Slot); if (slot < 0) { Toast.Show("A grade está cheia. Aumente a grade ou tire outro som."); return; } Save($"{s.Name} entrou na grade", s with { Active = true, Slot = slot });
  }
  /// <summary>Entra com sons já copiados para a pasta; cheia a grade, ficam no catálogo.</summary>
  public static List<SoundItem> Add(IEnumerable<(string Name, string File)> files, int slot = -1) {
    var ids = new List<long>(); var count = Count; Db.Tx(() => { var now = all.ToList(); foreach (var (name, file) in files) {
      var used = now.Select(s => s.Color.ToLowerInvariant()).ToHashSet(); var c = SoundColors.Palette.FirstOrDefault(p => !used.Contains(p.A)); if (c.A == null) c = SoundColors.Palette[now.Count % SoundColors.Palette.Length];
      var at = SoundGrid.Free(now, count, slot); slot = -1; var s = new SoundItem(0, name, c.A, c.B, 1, file, Math.Max(0, at), at >= 0, 0, null, false); s = s with { Id = Insert(s) }; now.Add(s); ids.Add(s.Id); } });
    Load(); return ids.Select(i => Find(i)!).ToList();
  }
  /// <summary>Desfaz a entrada: tira do banco e apaga os arquivos.</summary>
  public static void Forget(IEnumerable<SoundItem> l) { foreach (var s in l) { Db.Exec("DELETE FROM sounds WHERE id=$1", s.Id); DropFile(s.File); } Load(); }
  public static void Delete(SoundItem s) { Ledger(l => l.Add(new() { File = s.File, At = DateTime.Now })); Trash.Delete("sound", $"Som \"{s.Name}\"", JsonSerializer.Serialize(s), () => { Db.Exec("DELETE FROM sounds WHERE id=$1", s.Id); Load(); }); }
  public static void Restore(string payload) {
    var s = JsonSerializer.Deserialize<SoundItem>(payload)!; if (Find(s.Id) != null) s = s with { Id = 0 };
    if (s.Active && all.Any(x => x.Active && x.Slot == s.Slot)) { var f = SoundGrid.Free(all, Count); s = f >= 0 ? s with { Slot = f } : s with { Active = false }; }
    Insert(s); Ledger(l => l.RemoveAll(g => g.File == s.File)); Load();
  }

  // ── arquivos de sons excluídos: vivem 30 dias, junto com o item de Excluídos
  public class Gone { public string File { get; set; } = ""; public DateTime At { get; set; } }
  static void Ledger(Action<List<Gone>> f) { var l = Prefs.Get("sounds.gone", new List<Gone>()); f(l); Prefs.Set("sounds.gone", l); }
  static bool InUse(string file) => Db.Scalar<long>("SELECT COUNT(*) FROM sounds WHERE file_name=$1", file) > 0 || Db.Query("SELECT payload FROM trash WHERE kind='sound'", r => r.GetString(0)).Any(p => p.Contains(file, StringComparison.Ordinal));
  public static void DropFile(string file) { if (file == "" || InUse(file)) return; foreach (var f in new[] { Path.Combine(Paths.Sounds, Path.GetFileName(file)), SoundWaves.CacheFile(file) }) try { if (File.Exists(f)) File.Delete(f); } catch (Exception e) { Log.Error("Sons", "Não deu para apagar o arquivo de um som", e); } }
  /// <summary>A fundação limpa Excluídos antes de os módulos começarem, quando ainda não há quem apague o arquivo; esta lista cuida disso.</summary>
  public static void Sweep(DateTime now) { var l = Prefs.Get("sounds.gone", new List<Gone>()); var old = l.Where(g => g.At < now.AddDays(-30) && !InUse(g.File)).ToList(); if (old.Count == 0) return; foreach (var g in old) DropFile(g.File); Ledger(x => x.RemoveAll(g => old.Any(o => o.File == g.File))); }
  /// <summary>Troca o áudio mantendo o resto; o arquivo antigo fica guardado para o Desfazer.</summary>
  public static void Replace(SoundItem s, string file) { Ledger(l => { l.Add(new() { File = s.File, At = DateTime.Now }); l.Add(new() { File = file, At = DateTime.Now }); }); Save($"{s.Name} tem outro áudio", s with { File = file, TrimStart = 0, TrimEnd = null }); }
}

/// <summary>Entrada de arquivos: confere, copia para a pasta dos sons e registra.</summary>
public static class SoundImport {
  public static readonly string[] Types = [".mp3", ".wav", ".ogg", ".oga", ".opus", ".m4a", ".aac", ".flac", ".webm"]; public const long MaxBytes = 20 * 1024 * 1024;
  /// <summary>Por que o arquivo não serve; null se serve.</summary>
  public static string? Problem(string path) {
    if (!Types.Contains(Path.GetExtension(path).ToLowerInvariant())) return "formato não aceito"; var i = new FileInfo(path); if (!i.Exists) return "arquivo não encontrado"; if (i.Length == 0) return "arquivo vazio"; if (i.Length > MaxBytes) return "passa de 20 MB";
    try { using var d = SoundDecoder.Open(path); if (d.Read(new float[9600], 0, 9600) <= 0) return "não tem áudio"; return null; } catch (Exception e) { Log.Info($"Som recusado {Path.GetExtension(path)}: {e.Message}"); return "não consegui abrir"; }
  }
  public static string CleanName(string path) { var n = Regex.Replace(Path.GetFileNameWithoutExtension(path), @"[_\-\s]+", " ").Trim(); if (n == "") n = "Som"; return n.Length > 60 ? n[..60].Trim() : n; }
  public static string Copy(string path) { Directory.CreateDirectory(Paths.Sounds); var f = Guid.NewGuid() + Path.GetExtension(path).ToLowerInvariant(); File.Copy(path, Path.Combine(Paths.Sounds, f)); return f; }
  public static async Task<List<SoundItem>> Add(IEnumerable<string> paths, int slot = -1) {
    var good = new List<(string, string)>(); var bad = new List<string>();
    await Task.Run(() => { foreach (var p in paths) { try { if (Problem(p) is { } why) bad.Add($"{Path.GetFileName(p)}: {why}"); else good.Add((CleanName(p), Copy(p))); } catch (Exception e) { Log.Error("Sons", "Não deu para copiar " + Path.GetFileName(p), e); bad.Add($"{Path.GetFileName(p)}: não consegui copiar"); } } });
    var l = good.Count > 0 ? SoundStore.Add(good, slot) : []; var ok = l.Count switch { 0 => "", 1 => $"{l[0].Name} adicionado", _ => $"{l.Count} sons adicionados" }; var no = bad.Count switch { 0 => "", 1 => bad[0], _ => $"{bad.Count} não entraram ({bad[0]})" };
    if (ok + no != "") Toast.Show(ok != "" && no != "" ? $"{ok}. {no}" : ok + no, l.Count > 0 ? () => SoundStore.Forget(l) : null); return l;
  }
}
