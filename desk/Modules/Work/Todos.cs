using System.Globalization; using System.Text.Json;
namespace Desk;

/// <summary>Tarefa do módulo Tarefas. Datas são chaves "aaaa-mm-dd".</summary>
public record Todo(long Id, string Date, string Text, bool Done, int Order, bool Persistent, bool Rollover, string? CompletedOn, List<long> Tags);
public record TodoTag(long Id, string Name, string Color);
/// <summary>As 9 opções da lista (chave "tasks", mesmo formato da 0.1) e as tags escondidas pelo filtro.</summary>
public class TodoPrefs {
  public bool PendingFirst { get; set; } = true; public bool ShowProgress { get; set; } = true; public bool InlineTags { get; set; } = true; public bool DenseRows { get; set; } = true; public bool FlatList { get; set; } = true;
  public bool TruncateText { get; set; } = true; public bool CompactHeaders { get; set; } = true; public bool TextBelow { get; set; } = true; public bool TagsRight { get; set; }
  public List<long> HiddenTags { get; set; } = new();
}
/// <summary>Regra que o Pedro lê na tela (data passada, nome repetido...).</summary>
public class TodoException(string m) : Exception(m);

/// <summary>Regras das tarefas, portadas da 0.1: datadas ficam no dia delas; recorrentes aparecem todo dia até concluir; "migra sozinha" traz a pendente para hoje.</summary>
public static class Todos {
  internal static Func<DateTime> Clock = () => DateTime.Now;
  /// <summary>Tarefa ou tag mudou. Dispara na thread de quem mudou.</summary>
  public static event Action? Changed;
  public static string Today => Key(Clock());
  public static string Key(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
  public static DateTime Day(string key) => DateTime.ParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture);
  public static string Shift(string key, int days) => Key(Day(key).AddDays(days));
  public static bool IsPast(string key) => string.CompareOrdinal(key, Today) < 0;
  static bool Valid(string key) => DateTime.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
  static void Editable(string date) { if (!Valid(date)) throw new TodoException("Data inválida"); if (IsPast(date)) throw new TodoException("Dias passados são só leitura"); }
  const string Cols = "id,task_date,text,done,sort_order,persistent,rollover,completed_on";
  static Todo Map(Microsoft.Data.Sqlite.SqliteDataReader r) => new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt64(3) == 1, r.GetInt32(4), r.GetInt64(5) == 1, r.GetInt64(6) == 1, r.IsDBNull(7) ? null : r.GetString(7), new());
  static List<Todo> Read(string where, params object?[] p) {
    var l = Db.Query($"SELECT {Cols} FROM tasks {where}", Map, p); if (l.Count == 0) return l; var by = l.ToDictionary(t => t.Id);
    foreach (var (t, g) in Db.Query("SELECT task_id,tag_id FROM task_tags ORDER BY rowid", r => (r.GetInt64(0), r.GetInt64(1)))) if (by.TryGetValue(t, out var x)) x.Tags.Add(g);
    return l;
  }
  public static Todo? Find(long id) => Read("WHERE id=$1", id).FirstOrDefault();
  static Todo Need(long id) => Find(id) ?? throw new TodoException("Esta tarefa não existe mais");
  static int NextOrder(string? date) => Db.Scalar<int>(date == null ? "SELECT COALESCE(MAX(sort_order),-1)+1 FROM tasks WHERE persistent=1" : "SELECT COALESCE(MAX(sort_order),-1)+1 FROM tasks WHERE task_date=$1 AND persistent=0", date == null ? [] : [date]);

  /// <summary>Traz para hoje as datadas com migração ligada que viraram o dia sem concluir. Cobre o app fechado por vários dias.</summary>
  public static int RollOver() {
    var today = Today; var ids = Db.Query("SELECT id FROM tasks WHERE rollover=1 AND persistent=0 AND done=0 AND task_date<$1 ORDER BY task_date,sort_order,id", r => r.GetInt64(0), today); if (ids.Count == 0) return 0;
    Db.Tx(() => { var o = NextOrder(today); foreach (var id in ids) Db.Exec("UPDATE tasks SET task_date=$1,sort_order=$2,updated_at=datetime('now') WHERE id=$3", today, o++, id); }); return ids.Count;
  }
  /// <summary>O que aparece no dia: as datadas dele e as recorrentes, da criação até o dia da conclusão (inclusive).</summary>
  public static List<Todo> List(string date) {
    if (!Valid(date)) throw new TodoException("Data inválida"); RollOver();
    return Read("WHERE (persistent=0 AND task_date=$1) OR (persistent=1 AND task_date<=$1 AND (completed_on IS NULL OR completed_on>=$1)) ORDER BY persistent,done,sort_order,id", date);
  }
  public static List<Todo> Recurring() => Read("WHERE persistent=1 AND completed_on IS NULL ORDER BY sort_order,id");
  /// <summary>Primeira pendente de hoje; é o que o bloco Agora mostra sem o trabaia.</summary>
  public static Todo? Next() => List(Today).FirstOrDefault(t => !t.Done);

  public static Todo Create(string date, string text, bool persistent = false, bool rollover = false, IEnumerable<long>? tags = null) {
    text = text.Trim(); if (text == "") throw new TodoException("Escreva a tarefa"); Editable(date);
    var id = Db.Insert("INSERT INTO tasks(task_date,text,done,sort_order,persistent,rollover) VALUES($1,$2,0,$3,$4,$5)", date, text, NextOrder(persistent ? null : date), persistent ? 1 : 0, !persistent && rollover ? 1 : 0);
    if (tags != null) SetTags(id, tags); Changed?.Invoke(); return Need(id);
  }
  /// <summary>Só muda o que vier preenchido. Virar recorrente desliga a migração; concluir recorrente guarda o dia real.</summary>
  public static Todo Update(long id, string? text = null, bool? done = null, string? date = null, bool? persistent = null, bool? rollover = null, IEnumerable<long>? tags = null) {
    var t = Need(id); var per = persistent ?? t.Persistent; if (!t.Persistent) Editable(t.Date);
    var day = !per && date != null ? date : t.Date; if (!per && (t.Persistent || day != t.Date)) Editable(day);
    var txt = text != null ? text.Trim() : t.Text; if (txt == "") throw new TodoException("Escreva a tarefa");
    var dn = done ?? t.Done; var roll = !per && (rollover ?? t.Rollover); var on = !per || !dn ? null : t.CompletedOn ?? Today; var order = day != t.Date ? NextOrder(day) : t.Order;
    Db.Exec("UPDATE tasks SET task_date=$1,text=$2,done=$3,sort_order=$4,persistent=$5,rollover=$6,completed_on=$7,updated_at=datetime('now') WHERE id=$8", day, txt, dn ? 1 : 0, order, per ? 1 : 0, roll ? 1 : 0, on, id);
    if (tags != null) SetTags(id, tags); Changed?.Invoke(); return Need(id);
  }
  /// <summary>Devolve a tarefa exatamente como estava (Desfazer).</summary>
  public static void Put(Todo t) {
    Db.Tx(() => { Db.Exec("INSERT INTO tasks(id,task_date,text,done,sort_order,persistent,rollover,completed_on) VALUES($1,$2,$3,$4,$5,$6,$7,$8) ON CONFLICT(id) DO UPDATE SET task_date=$2,text=$3,done=$4,sort_order=$5,persistent=$6,rollover=$7,completed_on=$8,updated_at=datetime('now')", t.Id, t.Date, t.Text, t.Done ? 1 : 0, t.Order, t.Persistent ? 1 : 0, t.Rollover ? 1 : 0, t.CompletedOn);
      var known = Tags().Select(g => g.Id).ToHashSet(); SetTags(t.Id, t.Tags.Where(known.Contains)); }); Changed?.Invoke();
  }
  /// <summary>Vai para Excluídos, com Desfazer.</summary>
  public static void Delete(long id) { var t = Need(id); if (!t.Persistent) Editable(t.Date); Trash.Delete("task", $"Tarefa \"{Short(t.Text)}\"", JsonSerializer.Serialize(t, Prefs.Json), () => { Remove(id); Changed?.Invoke(); }); }
  internal static void Remove(long id) { Db.Exec("DELETE FROM task_tags WHERE task_id=$1", id); Db.Exec("DELETE FROM tasks WHERE id=$1", id); }
  public static string Short(string s, int max = 40) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
  /// <summary>Nova ordem das datadas de um dia, ou das recorrentes. Quem não veio na lista (escondido pelo filtro) mantém o lugar relativo.</summary>
  public static void Reorder(IReadOnlyList<Todo> all, long moved, long? before) {
    var l = all.OrderBy(t => t.Order).ThenBy(t => t.Id).Select(t => t.Id).Where(i => i != moved).ToList(); var at = before is { } b ? l.IndexOf(b) : l.Count; l.Insert(at < 0 ? l.Count : at, moved);
    Db.Tx(() => { for (int i = 0; i < l.Count; i++) Db.Exec("UPDATE tasks SET sort_order=$1 WHERE id=$2", i, l[i]); }); Changed?.Invoke();
  }

  // ── tags
  public static List<TodoTag> Tags() => Db.Query("SELECT id,name,color FROM tags ORDER BY name", r => new TodoTag(r.GetInt64(0), r.GetString(1), r.GetString(2)));
  static void SetTags(long task, IEnumerable<long> tags) { Db.Exec("DELETE FROM task_tags WHERE task_id=$1", task); foreach (var g in tags.Distinct()) Db.Exec("INSERT INTO task_tags(task_id,tag_id) VALUES($1,$2)", task, g); }
  /// <summary>Cria (id nulo) ou muda uma tag. O nome é único, sem diferenciar maiúsculas.</summary>
  public static long SaveTag(long? id, string name, string color) {
    name = name.Trim(); if (name == "") throw new TodoException("Dê um nome à tag"); if (Tags().Any(g => g.Id != id && string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase))) throw new TodoException($"Já existe a tag {name}");
    if (id is { } i) Db.Exec("UPDATE tags SET name=$1,color=$2 WHERE id=$3", name, color, i); else id = Db.Insert("INSERT INTO tags(name,color) VALUES($1,$2)", name, color); Changed?.Invoke(); return id.Value;
  }
  record TagBin(TodoTag Tag, List<long> Tasks);
  public static void DeleteTag(TodoTag g) { var used = Db.Query("SELECT task_id FROM task_tags WHERE tag_id=$1", r => r.GetInt64(0), g.Id); Trash.Delete("tag", $"Tag {g.Name}", JsonSerializer.Serialize(new TagBin(g, used), Prefs.Json), () => { Db.Exec("DELETE FROM task_tags WHERE tag_id=$1", g.Id); Db.Exec("DELETE FROM tags WHERE id=$1", g.Id); Changed?.Invoke(); }); }
  public static void RegisterTrash() {
    Trash.Register("task", s => Put(JsonSerializer.Deserialize<Todo>(s, Prefs.Json)!));
    Trash.Register("tag", s => { var b = JsonSerializer.Deserialize<TagBin>(s, Prefs.Json)!; if (Tags().Any(g => string.Equals(g.Name, b.Tag.Name, StringComparison.OrdinalIgnoreCase))) throw new TodoException($"Já existe outra tag {b.Tag.Name}"); Db.Tx(() => { Db.Exec("INSERT INTO tags(id,name,color) VALUES($1,$2,$3)", b.Tag.Id, b.Tag.Name, b.Tag.Color); foreach (var t in b.Tasks) Db.Exec("INSERT OR IGNORE INTO task_tags(task_id,tag_id) SELECT id,$2 FROM tasks WHERE id=$1", t, b.Tag.Id); }); Changed?.Invoke(); });
  }
  /// <summary>Tag sugerida pela palavra no cursor ("#clo" ou "clo" viram Cloqui). Devolve também o texto sem a palavra.</summary>
  public static (TodoTag Tag, string Text)? Suggest(string text, int cursor, IEnumerable<TodoTag> tags, ICollection<long> chosen) {
    cursor = Math.Clamp(cursor, 0, text.Length); int a = cursor, b = cursor; while (a > 0 && !char.IsWhiteSpace(text[a - 1])) a--; while (b < text.Length && !char.IsWhiteSpace(text[b])) b++;
    var q = text[a..b].TrimStart('#').ToLowerInvariant(); if (q == "") return null;
    var hit = tags.Where(t => !chosen.Contains(t.Id) && t.Name.ToLowerInvariant().StartsWith(q, StringComparison.Ordinal)).OrderBy(t => t.Name.ToLowerInvariant() == q ? 0 : 1).ThenBy(t => t.Name.Length).FirstOrDefault(); if (hit == null) return null;
    string l = text[..a].TrimEnd(), r = text[b..].TrimStart(); return (hit, l != "" && r != "" ? l + " " + r : l + r);
  }
  /// <summary>Tudo em JSON, para guardar fora do Desk.</summary>
  public static string Export() => JsonSerializer.Serialize(new { exportedAt = DateTime.UtcNow, today = Today, tags = Tags(), tasks = Read("ORDER BY task_date,sort_order,id") }, new JsonSerializerOptions(Prefs.Json) { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
