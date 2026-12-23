using System.Text.Json; using System.Text.Json.Nodes; using Microsoft.Data.Sqlite;
namespace Desk;

/// <summary>Traz tudo do Desk 0.1 na primeira abertura. O banco antigo é aberto só para leitura e nada nele muda.</summary>
public static class Importer {
  public record Result(bool Imported, int Sounds, int Tasks, int Shortcuts, int Scenes, string? Error);
  static string Old => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "millennium-desk");
  public static Result Last { get; private set; } = new(false, 0, 0, 0, 0, null);
  /// <summary>Roda antes de Db.Open, só se ainda não houver banco novo.</summary>
  public static bool CopyFiles() {
    Directory.CreateDirectory(Paths.Data); Directory.CreateDirectory(Paths.Sounds);
    if (File.Exists(Paths.DbFile)) return false;
    var src = Path.Combine(Old, "dashboard.sqlite"); if (!File.Exists(src)) return true;
    var tmp = Paths.DbFile + ".tmp";
    try {
      File.Delete(tmp);
      using (var a = new SqliteConnection($"Data Source={src};Mode=ReadOnly;Pooling=False")) using (var b = new SqliteConnection($"Data Source={tmp};Pooling=False")) { a.Open(); b.Open(); a.BackupDatabase(b); }
      foreach (var f in Directory.Exists(Path.Combine(Old, "sounds")) ? Directory.GetFiles(Path.Combine(Old, "sounds")) : []) try { File.Copy(f, Path.Combine(Paths.Sounds, Path.GetFileName(f)), true); } catch (Exception e) { Log.Error("Importação", "Não copiei o som " + Path.GetFileName(f), e); }
      File.Move(tmp, Paths.DbFile);
    } catch (Exception e) { Log.Error("Importação", "Não deu para copiar o Desk atual", e); Last = Last with { Error = e.Message }; try { File.Delete(tmp); } catch { } throw new IOException("Não consegui copiar os dados do Desk atual: " + e.Message, e); }
    return true;
  }
  /// <summary>Converte o JSON único de ajustes da 0.1 nas chaves da 2.0. Roda depois de Db.Open.</summary>
  public static void Convert() {
    if (Prefs.Has("imported")) return;
    try {
      var raw = Db.Scalar<long>("SELECT COUNT(*) FROM sqlite_master WHERE name='app_settings'") > 0 ? Db.Scalar<string>("SELECT payload FROM app_settings WHERE id=1") : null;
      var o = raw != null ? JsonNode.Parse(raw)!.AsObject() : new JsonObject();
      JsonNode? P(string k) => o[k]?.DeepClone();
      JsonObject Obj(params (string, JsonNode?)[] f) { var r = new JsonObject(); foreach (var (k, v) in f) if (v != null) r[k] = v; return r; }
      // Uma chave ruim não derruba as outras, e o que já foi ajustado na 2.0 não é sobrescrito
      void Put(string k, Func<object?> f) { try { if (!Prefs.Has(k) && f() is { } v) Prefs.Set(k, v); } catch (Exception e) { Log.Error("Importação", $"Os ajustes de {k} não vieram", e); } }
      if (raw != null) {
        Put("weather", () => Obj(("location", P("weatherLocation")), ("locations", P("weatherSavedLocations")), ("unit", P("weatherTemperatureUnit")), ("carouselSeconds", P("weatherCarouselSeconds"))));
        Put("quotes", () => Obj(("assets", P("quoteAssets")), ("displayCurrencies", P("quoteDisplayCurrencies")), ("groups", P("quoteAssetGroups")), ("carouselSeconds", P("quoteCarouselSeconds"))));
        Put("media", () => Obj(("active", P("activeMediaApp")), ("hidden", P("hiddenMediaAppIds"))));
        Put("shortcuts", () => P("shortcutGrid") is { } g ? Obj(("grid", g)) : null);
        Put("tasks", () => P("taskList")); Put("shello", () => P("shello")); Put("sounds", () => P("soundboard"));
        if (o["audioControl"] is JsonObject ac) {
          Put("audio", () => Obj(("mic", ac["mic"]?.DeepClone()), ("hotkeys", ac["hotkeys"]?.DeepClone()), ("warnings", ac["warnings"]?.DeepClone())));
          Put("scenes", () => ConvertScenes(ac["scenes"] as JsonArray));
        }
      }
      Last = new(raw != null, (int)Db.Scalar<long>("SELECT COUNT(*) FROM sounds"), (int)Db.Scalar<long>("SELECT COUNT(*) FROM tasks"), (int)Db.Scalar<long>("SELECT COUNT(*) FROM shortcuts"), (o["audioControl"]?["scenes"] as JsonArray)?.Count ?? 0, null);
      Prefs.Set("imported", new { at = DateTime.Now, Last.Sounds, Last.Tasks });
    } catch (Exception e) { Log.Error("Importação", "Ajustes antigos não foram convertidos", e); Last = Last with { Error = e.Message }; }
  }
  static List<Scene> ConvertScenes(JsonArray? old) {
    var l = Scenes.Defaults();
    foreach (var x in old ?? []) {
      if (x is not JsonObject s) continue;
      bool Ch(string k) => (bool?)s["changes"]?[k] ?? false; double V(string k, double d) => (double?)s["volumes"]?[k] ?? d;
      var name = ((string?)s["name"] ?? "Cena").Trim(); var hit = l.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
      if (hit == null) l.Insert(Math.Max(0, l.Count - 1), hit = new Scene { Id = "a" + ((string?)s["id"] ?? Guid.NewGuid().ToString("N")), Name = name, Icon = "speaker", Layout = Scenes.Defaults()[0].Layout });
      hit.Sound = new() {
        Output = Ch("output") && s["output"] is JsonObject d ? new() { Id = (string?)d["id"] ?? "", Name = (string?)d["name"] ?? "" } : null,
        Voice = Ch("voice") ? (string?)s["voice"] ?? "" : "", Dnd = Ch("dnd") ? ((bool?)s["dnd"] == true ? "on" : "off") : "", PauseMedia = hit.Id == "reuniao", SetVolumes = Ch("volumes"),
        OutputVolume = V("output", .5), MicVolume = V("mic", .8), SoundsVolume = V("sons", 1), MonitorVolume = V("monitor", .6),
        Apps = Ch("apps") ? (s["apps"] as JsonArray ?? []).Select(a => new SceneApp { Key = (string?)a?["key"] ?? "", Name = (string?)a?["name"] ?? "", Volume = (double?)a?["volume"] ?? 1 }).ToList() : new() };
    }
    return l;
  }
}
