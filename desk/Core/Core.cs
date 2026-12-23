using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace Desk;

/// <summary>Pastas do app. DESK_DATA troca a pasta de dados (testes).</summary>
public static class Paths {
  public static readonly string Data = Environment.GetEnvironmentVariable("DESK_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MillenniumDesk2");
  public static string Sounds => Path.Combine(Data, "sounds");
  public static string Browser => Path.Combine(Data, "browser");
  public static string Backups => Path.Combine(Data, "backups");
  public static string DbFile => Path.Combine(Data, "desk.sqlite");
  public static string Asset(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name);
}

/// <summary>Registro de problemas: arquivo + últimos 200 em memória (Ajustes → Sistema).</summary>
public static class Log {
  public record Entry(DateTime At, string Area, string Message, string Detail);
  static readonly List<Entry> items = new();
  static readonly object gate = new();
  public static event Action? Changed;
  public static IReadOnlyList<Entry> Recent { get { lock (gate) return items.ToArray(); } }
  public static void Error(string area, string message, Exception? e = null) {
    lock (gate) { items.Insert(0, new(DateTime.Now, area, message, e?.ToString() ?? "")); if (items.Count > 200) items.RemoveAt(200); }
    Write($"ERRO [{area}] {message} {e}"); Changed?.Invoke();
  }
  public static void Info(string text) => Write(text);
  static void Write(string s) { try { lock (gate) { var f = Path.Combine(Paths.Data, "desk.log"); if (File.Exists(f) && new FileInfo(f).Length > 2_000_000) File.Move(f, f + ".1", true); File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {s}\n"); } } catch { } }
}

/// <summary>Banco próprio da 2.0. As tabelas tasks, tags, task_tags, shortcuts e sounds têm o mesmo formato da 0.1.</summary>
public static class Db {
  static readonly object gate = new();
  static SqliteConnection? cn;
  public static void Open() {
    cn = new SqliteConnection($"Data Source={Paths.DbFile}"); cn.Open();
    Exec("PRAGMA journal_mode=WAL"); Exec("PRAGMA foreign_keys=ON");
    Exec("""
      CREATE TABLE IF NOT EXISTS tasks (id INTEGER PRIMARY KEY AUTOINCREMENT, task_date TEXT NOT NULL, text TEXT NOT NULL, done INTEGER NOT NULL DEFAULT 0, sort_order INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL DEFAULT (datetime('now')), updated_at TEXT NOT NULL DEFAULT (datetime('now')), persistent INTEGER NOT NULL DEFAULT 0, completed_on TEXT, rollover INTEGER NOT NULL DEFAULT 0);
      CREATE TABLE IF NOT EXISTS tags (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL UNIQUE, color TEXT NOT NULL, created_at TEXT NOT NULL DEFAULT (datetime('now')));
      CREATE TABLE IF NOT EXISTS task_tags (task_id INTEGER NOT NULL REFERENCES tasks(id) ON DELETE CASCADE, tag_id INTEGER NOT NULL REFERENCES tags(id) ON DELETE CASCADE, PRIMARY KEY (task_id, tag_id));
      CREATE TABLE IF NOT EXISTS shortcuts (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, type TEXT NOT NULL, target TEXT NOT NULL, args_json TEXT NOT NULL DEFAULT '[]', working_directory TEXT, color TEXT NOT NULL DEFAULT '#8c8dff', confirm_before_run INTEGER NOT NULL DEFAULT 0, sort_order INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL DEFAULT (datetime('now')), updated_at TEXT NOT NULL DEFAULT (datetime('now')), icon_data_url TEXT, grid_slot INTEGER, image_only INTEGER NOT NULL DEFAULT 0, color_2 TEXT NOT NULL DEFAULT '#5a67ff');
      CREATE TABLE IF NOT EXISTS sounds (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, emoji TEXT NOT NULL DEFAULT '', color TEXT NOT NULL DEFAULT '#ff8a5c', color_2 TEXT NOT NULL DEFAULT '#e2416b', volume REAL NOT NULL DEFAULT 1, file_name TEXT NOT NULL, grid_slot INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL DEFAULT (datetime('now')), updated_at TEXT NOT NULL DEFAULT (datetime('now')), icon_data_url TEXT, active INTEGER NOT NULL DEFAULT 1, trim_start REAL NOT NULL DEFAULT 0, trim_end REAL);
      CREATE TABLE IF NOT EXISTS prefs (key TEXT PRIMARY KEY, json TEXT NOT NULL);
      CREATE TABLE IF NOT EXISTS trash (id INTEGER PRIMARY KEY AUTOINCREMENT, kind TEXT NOT NULL, title TEXT NOT NULL, payload TEXT NOT NULL, deleted_at TEXT NOT NULL DEFAULT (datetime('now')));
      """);
    if (Scalar<long>("SELECT COUNT(*) FROM pragma_table_info('sounds') WHERE name='favorite'") == 0) {
      Exec("ALTER TABLE sounds ADD COLUMN favorite INTEGER NOT NULL DEFAULT 0");
      Exec("UPDATE sounds SET favorite=1 WHERE id IN (SELECT id FROM sounds WHERE active=1 ORDER BY grid_slot,id LIMIT 10)");
    }
  }
  static SqliteCommand Cmd(string sql, object?[] p) { var c = cn!.CreateCommand(); c.CommandText = sql; for (int i = 0; i < p.Length; i++) c.Parameters.AddWithValue("$" + (i + 1), p[i] ?? DBNull.Value); return c; }
  /// <summary>Parâmetros posicionais: $1, $2...</summary>
  public static int Exec(string sql, params object?[] p) { lock (gate) { using var c = Cmd(sql, p); return c.ExecuteNonQuery(); } }
  public static long Insert(string sql, params object?[] p) { lock (gate) { using var c = Cmd(sql, p); c.ExecuteNonQuery(); using var i = Cmd("SELECT last_insert_rowid()", []); return (long)i.ExecuteScalar()!; } }
  public static T? Scalar<T>(string sql, params object?[] p) { lock (gate) { using var c = Cmd(sql, p); var v = c.ExecuteScalar(); return v is null or DBNull ? default : (T)Convert.ChangeType(v, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T)); } }
  public static List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params object?[] p) { lock (gate) { using var c = Cmd(sql, p); using var r = c.ExecuteReader(); var l = new List<T>(); while (r.Read()) l.Add(map(r)); return l; } }
  /// <summary>Tudo ou nada. Pode chamar Exec/Insert/Query dentro.</summary>
  public static void Tx(Action body) { lock (gate) { Exec("BEGIN"); try { body(); Exec("COMMIT"); } catch { Exec("ROLLBACK"); throw; } } }
  public static void BackupTo(string file) { lock (gate) { using var d = new SqliteConnection($"Data Source={file};Pooling=False"); d.Open(); cn!.BackupDatabase(d); } }
  public static void RestoreFrom(string file) { lock (gate) { using var s = new SqliteConnection($"Data Source={file};Mode=ReadOnly;Pooling=False"); s.Open(); s.BackupDatabase(cn!); } Prefs.Reload(); }
}

/// <summary>Ajustes: um JSON (camelCase) por chave. Get devolve uma cópia nova; mude e chame Set.</summary>
public static class Prefs {
  public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
  static readonly Dictionary<string, string> cache = new();
  static readonly object gate = new();
  /// <summary>Dispara com a chave que mudou, na thread de quem chamou Set.</summary>
  public static event Action<string>? Changed;
  static string? Raw(string key) {
    lock (gate) if (cache.TryGetValue(key, out var s)) return s;
    var v = Db.Scalar<string>("SELECT json FROM prefs WHERE key=$1", key); // fora da trava: quem está numa transação do banco também lê ajustes
    lock (gate) { if (cache.TryGetValue(key, out var n)) return n; if (v != null) cache[key] = v; return v; }
  }
  public static bool Has(string key) => Raw(key) != null;
  public static T Get<T>(string key) where T : new() { try { return Raw(key) is { } s ? JsonSerializer.Deserialize<T>(s, Json) ?? new T() : new T(); } catch (Exception e) { Log.Error("Ajustes", $"Ajuste {key} ilegível, usando o padrão", e); return new T(); } }
  public static T Get<T>(string key, T def) { try { return Raw(key) is { } s ? JsonSerializer.Deserialize<T>(s, Json)! : def; } catch (Exception e) { Log.Error("Ajustes", $"Ajuste {key} ilegível, usando o padrão. O texto ficou guardado", e); Db.Exec("INSERT OR REPLACE INTO prefs(key,json) SELECT key||'.ilegivel',json FROM prefs WHERE key=$1", key); return def; } }
  public static void Set<T>(string key, T value) { var s = JsonSerializer.Serialize(value, Json); lock (gate) { if (cache.TryGetValue(key, out var o) && o == s) return; cache[key] = s; } Db.Exec("INSERT INTO prefs(key,json) VALUES($1,$2) ON CONFLICT(key) DO UPDATE SET json=$2", key, s); Changed?.Invoke(key); }
  /// <summary>Muda o ajuste, avisa na tela e oferece Desfazer.</summary>
  public static void Edit<T>(string key, string message, Action<T> change) where T : new() { var old = Get<T>(key); var now = Get<T>(key); change(now); Set(key, now); Toast.Show(message, () => Undo(key, old, now)); }
  /// <summary>Desfaz só o que aquela mudança mexeu; o que veio depois fica.</summary>
  static void Undo<T>(string key, T old, T mine) where T : new() {
    var a = JsonSerializer.SerializeToNode(old, Json); var b = JsonSerializer.SerializeToNode(mine, Json); var c = JsonSerializer.SerializeToNode(Get<T>(key), Json); var same = System.Text.Json.Nodes.JsonNode.DeepEquals; var skipped = false;
    if (a is System.Text.Json.Nodes.JsonObject x && b is System.Text.Json.Nodes.JsonObject y && c is System.Text.Json.Nodes.JsonObject z) {
      foreach (var p in x.Concat(y).Select(k => k.Key).Distinct().ToList()) { if (same(x[p], y[p])) continue; if (!same(z[p], y[p])) { skipped = true; continue; } if (x[p] == null) z.Remove(p); else z[p] = x[p]!.DeepClone(); } Set(key, z.Deserialize<T>(Json)!);
    } else if (same(b, c)) Set(key, old); else skipped = true;
    if (skipped) throw new UndoStale();
  }
  internal static void Reload() { string[] k; lock (gate) { k = cache.Keys.ToArray(); cache.Clear(); } foreach (var x in k) Changed?.Invoke(x); }
}

/// <summary>O ajuste mudou de novo depois; desfazer apagaria a mudança mais nova.</summary>
public class UndoStale : Exception;

/// <summary>Excluídos: 30 dias para voltar atrás. Cada módulo registra como restaurar o seu tipo.</summary>
public static class Trash {
  public record Item(long Id, string Kind, string Title, string Payload, DateTime At);
  static readonly Dictionary<string, Action<string>> restore = new();
  static readonly Dictionary<string, Action<string>> purge = new();
  public static event Action? Changed;
  /// <param name="onPurge">Limpeza definitiva após 30 dias (ex.: apagar o arquivo do som).</param>
  public static void Register(string kind, Action<string> onRestore, Action<string>? onPurge = null) { restore[kind] = onRestore; if (onPurge != null) purge[kind] = onPurge; }
  public static long Add(string kind, string title, string payload) { var id = Db.Insert("INSERT INTO trash(kind,title,payload) VALUES($1,$2,$3)", kind, title, payload); Changed?.Invoke(); return id; }
  public static List<Item> List() => Db.Query("SELECT id,kind,title,payload,deleted_at FROM trash ORDER BY id DESC", r => new Item(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), DateTime.SpecifyKind(DateTime.Parse(r.GetString(4)), DateTimeKind.Utc).ToLocalTime()));
  public static void Restore(long id) { var i = List().FirstOrDefault(x => x.Id == id); if (i == null) return; try { restore[i.Kind](i.Payload); Db.Exec("DELETE FROM trash WHERE id=$1", id); } catch (Exception e) { Log.Error("Excluídos", $"Não deu para restaurar {i.Title}", e); Toast.Show($"Não deu para restaurar {i.Title}"); } Changed?.Invoke(); }
  /// <summary>Exclui com aviso e Desfazer. remove faz a exclusão; payload é o que o restore recebe.</summary>
  public static void Delete(string kind, string title, string payload, Action remove) { var id = Add(kind, title, payload); remove(); Toast.Show($"{title} foi para Excluídos", () => Restore(id)); }
  internal static void Purge() { foreach (var i in List().Where(i => i.At < DateTime.Now.AddDays(-30))) { try { if (purge.TryGetValue(i.Kind, out var p)) p(i.Payload); } catch (Exception e) { Log.Error("Excluídos", "Limpeza falhou", e); } Db.Exec("DELETE FROM trash WHERE id=$1", i.Id); } }
}

/// <summary>Cópia diária do banco; guarda as últimas 14.</summary>
public static class Backup {
  public static List<FileInfo> List() => Directory.Exists(Paths.Backups) ? new DirectoryInfo(Paths.Backups).GetFiles("desk-*.sqlite").OrderByDescending(f => f.Name).ToList() : new();
  public static string Now() { Directory.CreateDirectory(Paths.Backups); var f = Path.Combine(Paths.Backups, $"desk-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite"); var part = f + ".tmp"; Db.BackupTo(part); File.Move(part, f, true); foreach (var o in List().Skip(14)) o.Delete(); return f; }
  public static void Daily() { try { if (List().FirstOrDefault()?.LastWriteTime.Date != DateTime.Today) Now(); } catch (Exception e) { Log.Error("Cópia", "A cópia de segurança falhou", e); } }
}
