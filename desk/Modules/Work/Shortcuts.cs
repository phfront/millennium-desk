using System.ComponentModel; using System.Diagnostics; using System.Runtime.InteropServices; using System.Text.Json;
namespace Desk;

/// <summary>Atalho. Slot é a posição na grade (linha por linha); -1 fica guardado fora dela.</summary>
public record Shortcut(long Id, string Name, string Type, string Target, List<string> Args, string? Folder, string Color, string Color2, bool Confirm, int Order, int Slot, string? Image, bool ImageOnly);
/// <summary>Grade dos atalhos (chave "shortcuts").</summary>
public class ShortcutPrefs { public ShortcutGrid Grid { get; set; } = new(); }
public class ShortcutGrid { public int Columns { get; set; } = 4; public int Rows { get; set; } = 2; }

public static class Shortcuts {
  /// <summary>Os tipos da 0.1, com o nome que aparece na tela.</summary>
  public static readonly (string Id, string Label, string Icon)[] Types = [("app", "Programa", "look"), ("file", "Pasta ou arquivo", "folder"), ("url", "Site", "globe"), ("batch", "Batch", "bolt"), ("powershell", "PowerShell", "bolt")];
  public const int MaxImage = 2_000_000; public static event Action? Changed;
  public static (int Columns, int Rows) Grid { get { var g = Prefs.Get<ShortcutPrefs>("shortcuts").Grid; return (Math.Clamp(g.Columns, 1, 8), Math.Clamp(g.Rows, 1, 6)); } }
  const string Cols = "id,name,type,target,args_json,working_directory,color,color_2,confirm_before_run,sort_order,grid_slot,icon_data_url,image_only";
  public static List<Shortcut> List() => Db.Query($"SELECT {Cols} FROM shortcuts ORDER BY sort_order,id", r => new Shortcut(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3) is var t && t == Empty ? "" : t, ParseArgs(r.GetString(4)), r.IsDBNull(5) ? null : r.GetString(5), r.GetString(6), r.GetString(7), r.GetInt64(8) == 1, r.GetInt32(9), r.IsDBNull(10) ? r.GetInt32(9) : r.GetInt32(10), r.IsDBNull(11) ? null : r.GetString(11), r.GetInt64(12) == 1));
  public static Shortcut? Find(long id) => List().FirstOrDefault(s => s.Id == id);
  static List<string> ParseArgs(string s) { try { return JsonDocument.Parse(s).RootElement.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList(); } catch { return new(); } }
  /// <summary>O banco vindo da 0.1 não aceita alvo vazio; atalho recém-criado guarda isto.</summary>
  const string Empty = "?";
  static int FreeSlot() { var used = List().Select(s => s.Slot).ToHashSet(); int i = 0; while (used.Contains(i)) i++; return i; }
  public static long Add(int slot = -1) { if (slot < 0 || List().Any(s => s.Slot == slot)) slot = FreeSlot(); var c = Palette[List().Count % Palette.Length]; var id = Db.Insert("INSERT INTO shortcuts(name,type,target,color,color_2,sort_order,grid_slot) VALUES('Novo atalho','app','?',$1,$2,(SELECT COALESCE(MAX(sort_order),-1)+1 FROM shortcuts),$3)", c.Item1, c.Item2, slot); Changed?.Invoke(); return id; }
  /// <summary>Grava o atalho inteiro (cria de novo se tiver sido excluído).</summary>
  public static void Put(Shortcut s) {
    Db.Exec("INSERT INTO shortcuts(id,name,type,target,args_json,working_directory,color,color_2,confirm_before_run,sort_order,grid_slot,icon_data_url,image_only) VALUES($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,$12,$13) ON CONFLICT(id) DO UPDATE SET name=$2,type=$3,target=$4,args_json=$5,working_directory=$6,color=$7,color_2=$8,confirm_before_run=$9,sort_order=$10,grid_slot=$11,icon_data_url=$12,image_only=$13,updated_at=datetime('now')",
      s.Id, s.Name, s.Type, s.Target.Trim() == "" ? Empty : s.Target, JsonSerializer.Serialize(s.Args), s.Folder, s.Color, s.Color2, s.Confirm ? 1 : 0, s.Order, s.Slot, s.Image, s.ImageOnly && s.Image != null ? 1 : 0); Changed?.Invoke();
  }
  /// <summary>Muda um atalho com aviso e Desfazer.</summary>
  public static void Edit(long id, string message, Func<Shortcut, Shortcut> change) { if (Find(id) is not { } old) return; Put(change(old)); Toast.Show(message, () => Put(old)); }
  public static void Delete(long id) { if (Find(id) is not { } s) return; Trash.Delete("shortcut", $"Atalho \"{s.Name}\"", JsonSerializer.Serialize(s, Prefs.Json), () => { Db.Exec("DELETE FROM shortcuts WHERE id=$1", id); Changed?.Invoke(); }); }
  public static void RegisterTrash() => Trash.Register("shortcut", j => { var s = JsonSerializer.Deserialize<Shortcut>(j, Prefs.Json)!; if (s.Slot >= 0 && List().Any(x => x.Slot == s.Slot)) s = s with { Slot = FreeSlot() }; Put(s); });
  /// <summary>Põe no lugar; quem estava lá vai para o lugar de onde este saiu.</summary>
  public static void Place(long id, int slot) {
    var l = List(); if (l.FirstOrDefault(s => s.Id == id) is not { } a || a.Slot == slot || slot < 0) return; var b = l.FirstOrDefault(s => s.Slot == slot);
    void Set(params (long, int)[] v) { Db.Tx(() => { foreach (var (i, s) in v) Db.Exec("UPDATE shortcuts SET grid_slot=$1,updated_at=datetime('now') WHERE id=$2", s, i); }); Changed?.Invoke(); }
    if (b != null) { Set((a.Id, slot), (b.Id, a.Slot)); Toast.Show($"{a.Name} e {b.Name} trocaram de lugar", () => Set((a.Id, a.Slot), (b.Id, b.Slot))); } else { Set((a.Id, slot)); Toast.Show($"{a.Name} mudou de lugar", () => Set((a.Id, a.Slot))); }
  }
  public static void TakeOut(long id) => Edit(id, "Atalho guardado fora da grade", s => s with { Slot = -1 });
  public static readonly (string, string)[] Palette = [("#ff9a76", "#ff5f8f"), ("#6fd6ec", "#5b9dff"), ("#b9a8ff", "#8a7bff"), ("#ffd27a", "#ff9d5c"), ("#9be8a4", "#45c9a4"), ("#ffa3cf", "#d27bff")];
  public static string? Icon(Shortcut s) => Types.FirstOrDefault(t => t.Id == s.Type).Icon;

  // ── abrir
  /// <summary>O que falta para o atalho abrir; null quando está pronto.</summary>
  public static string? Problem(Shortcut s) {
    if (s.Target.Trim() == "") return s.Type == "url" ? "Falta o endereço" : "Falta escolher o que ele abre";
    if (s.Type == "url") return Uri.TryCreate(s.Target, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" ? null : "O endereço precisa começar com http ou https";
    if (s.Folder is { Length: > 0 } f && !Directory.Exists(f)) return "A pasta de trabalho não existe mais"; if (!Path.IsPathRooted(s.Target)) return s.Type is "batch" or "powershell" ? "Escolha o arquivo do script" : null; return File.Exists(s.Target) || Directory.Exists(s.Target) ? null : "Não achei " + Path.GetFileName(s.Target.TrimEnd('\\'));
  }
  /// <summary>Monta o processo sem passar por texto solto: cada argumento vai separado.</summary>
  public static ProcessStartInfo Plan(Shortcut s) {
    var dir = s.Folder is { Length: > 0 } f ? f : s.Type is "batch" or "powershell" ? Path.GetDirectoryName(s.Target) ?? "" : "";
    if (s.Type is "url" or "file" || s.Type == "app" && s.Args.Count == 0) return new(s.Type == "url" ? new Uri(s.Target).AbsoluteUri : s.Target) { UseShellExecute = true, WorkingDirectory = dir };
    if (s.Type == "batch") { // o cmd tem regra própria de aspas: /s tira só o par de fora, o resto vale como está
      static string Q(string a) => "\"" + a.Replace("\"", "\"\"") + "\""; return new(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe") { Arguments = $"/d /s /c \"{string.Join(" ", new[] { s.Target }.Concat(s.Args).Select(Q))}\"", UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir };
    }
    var p = new ProcessStartInfo(s.Type == "powershell" ? "powershell.exe" : s.Target) { UseShellExecute = s.Type == "app" && !s.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase), CreateNoWindow = s.Type == "powershell", WorkingDirectory = dir }; if (s.Type == "powershell") foreach (var a in new[] { "-NoLogo", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", s.Target }) p.ArgumentList.Add(a); foreach (var a in s.Args) p.ArgumentList.Add(a); return p;
  }
  public static string Describe(ProcessStartInfo p) => p.FileName + (p.Arguments != "" ? " " + p.Arguments : string.Concat(p.ArgumentList.Select(a => $" [{a}]"))) + (p.WorkingDirectory != "" ? $" em {p.WorkingDirectory}" : "");
  /// <summary>Abre. Devolve o problema em português, ou null se abriu.</summary>
  public static async Task<string?> Run(Shortcut s) {
    if (Problem(s) is { } bad) return bad; var p = Plan(s); if (Hub.Simulated("abrir atalho " + s.Name + ": " + Describe(p))) return null;
    return await Task.Run(() => { try { try { Process.Start(p)?.Dispose(); } catch (Win32Exception e) when (e.NativeErrorCode == 740 && !p.UseShellExecute) { p.UseShellExecute = true; Process.Start(p)?.Dispose(); } return null; } catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return "Abertura cancelada"; } catch (Exception e) { Log.Error("Atalhos", $"{s.Name} não abriu", e); return $"{s.Name} não abriu: {e.Message}"; } });
  }

  // ── imagens
  public static byte[]? Bytes(string? dataUrl) { try { return dataUrl?.IndexOf(";base64,") is > 0 and var i ? Convert.FromBase64String(dataUrl[(i + 8)..]) : null; } catch { return null; } }
  /// <summary>Imagem de arquivo como data URL. Só png, jpeg, webp e gif, até 2 MB.</summary>
  public static string LoadImage(string file) {
    if (new FileInfo(file).Length > MaxImage) throw new TodoException("A imagem passa de 2 MB"); var b = File.ReadAllBytes(file); string? m = b.Length < 12 ? null : b[0] == 0x89 && b[1] == 'P' ? "png" : b[0] == 0xFF && b[1] == 0xD8 ? "jpeg" : b[0] == 'G' && b[1] == 'I' ? "gif" : b[0] == 'R' && b[8] == 'W' && b[9] == 'E' ? "webp" : null;
    return m == null ? throw new TodoException("Use uma imagem PNG, JPG, WebP ou GIF") : $"data:image/{m};base64,{Convert.ToBase64String(b)}";
  }
  /// <summary>Ícone que o Windows mostra para o arquivo (programa, atalho do menu Iniciar, pasta), em PNG. Rode fora da tela.</summary>
  public static byte[]? FileIcon(string path, int size = 128) {
    nint bmp = 0; try {
      var iid = typeof(IShellItemImageFactory).GUID; if (SHCreateItemFromParsingName(path, 0, iid, out var f) != 0) return null; try { if (f.GetImage(new() { X = size, Y = size }, 4, out bmp) != 0) return null; } finally { Marshal.ReleaseComObject(f); }
      if (GetObject(bmp, Marshal.SizeOf<BITMAP>(), out var i) == 0 || i.Bpp != 32 || i.Bits == 0) return null; var px = new byte[i.W * i.H * 4]; Marshal.Copy(i.Bits, px, 0, px.Length); // de baixo para cima, alfa já multiplicado
      using var b = new System.Drawing.Bitmap(i.W, i.H, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); var d = b.LockBits(new(0, 0, i.W, i.H), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat); for (int y = 0; y < i.H; y++) Marshal.Copy(px, (i.H - 1 - y) * i.W * 4, d.Scan0 + y * d.Stride, i.W * 4); b.UnlockBits(d); using var m = new MemoryStream(); b.Save(m, System.Drawing.Imaging.ImageFormat.Png); return m.ToArray();
    } catch (Exception e) { Log.Error("Atalhos", "Não deu para ler o ícone", e); return null; } finally { if (bmp != 0) DeleteObject(bmp); }
  }
  /// <summary>Programas do menu Iniciar (nome e arquivo .lnk).</summary>
  public static List<(string Name, string File)> Installed() => new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs }.Select(Environment.GetFolderPath).Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })).Select(f => (Path.GetFileNameWithoutExtension(f), f)).Where(x => !x.Item1.Contains("uninstall", StringComparison.OrdinalIgnoreCase) && !x.Item1.Contains("desinstalar", StringComparison.OrdinalIgnoreCase)).DistinctBy(x => x.Item1.ToLowerInvariant()).OrderBy(x => x.Item1, StringComparer.CurrentCultureIgnoreCase).ToList();
  struct SIZE { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public ushort Planes, Bpp; public nint Bits; }
  [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out nint bmp); }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, nint ctx, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
  [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] static extern int GetObject(nint h, int n, out BITMAP b); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint h);
}
