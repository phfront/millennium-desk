using System.Net; using System.Net.Http; using System.Text; using System.Text.Json; using System.Text.RegularExpressions;
namespace Desk;

public record TrabaiaProject(string Slug, string Name, string Color);
public record TrabaiaCard(string Project, string Slug, string Code, string Title, string Status, string? Blocked, string? Waiting) { public string Ref => Project + "/" + Slug; }
/// <summary>O que só o card aberto diz: os itens de lista e as colunas do projeto dele.</summary>
public record TrabaiaDetail(List<(string Text, bool Done)> Items, List<(string Id, string Label)> Flow, List<(string Id, string Label)> Parked);
/// <summary>Quadro e cronômetro (chave "focus").</summary>
public class FocusPrefs {
  public string Url { get; set; } = "http://127.0.0.1:5290";
  /// <summary>Projetos escolhidos; vazio vale todos.</summary>
  public List<string> Projects { get; set; } = new();
  /// <summary>Card posto como atual quando há mais de um em andamento.</summary>
  public string Current { get; set; } = "";
  /// <summary>25, 50 ou 0 (livre, conta para cima).</summary>
  public int Minutes { get; set; } = 25;
}

/// <summary>Lê o quadro do trabaia pelo serviço local e acompanha as mudanças pelo canal dele. Só grava com toque do Pedro.</summary>
public static class Trabaia {
  static readonly HttpClient http = new(new SocketsHttpHandler { UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(4), AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
  /// <summary>null enquanto não houve resposta nenhuma.</summary>
  public static bool? Online { get; private set; }
  public static List<TrabaiaProject> Projects { get; private set; } = new();
  static List<TrabaiaCard> cards = new(); static readonly Dictionary<string, string> simulated = new(); static readonly Dictionary<string, TrabaiaDetail> details = new(); static CancellationTokenSource? stop; static CancellationTokenSource? turn;
  /// <summary>Sempre na thread da tela.</summary>
  public static event Action? Changed;
  public static FocusPrefs P => Prefs.Get<FocusPrefs>("focus"); static string Url => WorkUi.Local(P.Url) ?? "http://127.0.0.1:5290";
  static IEnumerable<TrabaiaCard> Mine(string status) { var p = P.Projects; return cards.Where(c => c.Status == status && (p.Count == 0 || p.Contains(c.Project))); }
  /// <summary>Em andamento, com o escolhido na frente.</summary>
  public static List<TrabaiaCard> Doing { get { var now = P.Current; return Mine("doing").OrderBy(c => c.Ref == now ? 0 : 1).ToList(); } }
  /// <summary>"Pronto para fazer", na ordem do quadro.</summary>
  public static List<TrabaiaCard> Ready => Mine("ready").ToList();
  public static void Start() { stop = new(); Hub.Run("trabaia", () => Task.Run(() => Loop(stop.Token))); var url = P.Url; Prefs.Changed += k => { if (k != "focus") return; if (P.Url != url) { url = P.Url; Retry(); } Tell(); }; }
  public static void Stop() => stop?.Cancel();
  /// <summary>Tenta de novo agora.</summary>
  public static void Retry() { try { turn?.Cancel(); } catch (ObjectDisposedException) { } }
  static void Tell() => Hub.OnUi(() => Changed?.Invoke());
  static async Task Loop(CancellationToken end) {
    while (!end.IsCancellationRequested) {
      var t = turn = CancellationTokenSource.CreateLinkedTokenSource(end);
      try {
        using var r = await Get("/events", t.Token, true); await Load(t.Token); using var s = new StreamReader(await r.Content.ReadAsStreamAsync(t.Token));
        while (await s.ReadLineAsync(t.Token) is { } line) if (line.StartsWith("data:")) { await Task.Delay(600, t.Token); await Load(t.Token); }
        throw new IOException("O canal fechou");
      } catch (Exception e) { if (end.IsCancellationRequested) return; if (Online != false && !t.IsCancellationRequested) { Log.Info("trabaia fora do ar: " + e.Message); Online = false; Tell(); } if (t.IsCancellationRequested) { t.Dispose(); continue; } }
      try { await Task.Delay(10_000, t.Token); } catch (OperationCanceledException) { } finally { t.Dispose(); }
    }
  }
  static async Task<HttpResponseMessage> Get(string path, CancellationToken ct, bool stream = false) { using var c = CancellationTokenSource.CreateLinkedTokenSource(ct); c.CancelAfter(30_000); var r = await http.GetAsync(Url + path, stream ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, c.Token); r.EnsureSuccessStatusCode(); return r; }
  static async Task Load(CancellationToken ct) { using var r = await Get("/", ct); var (p, c) = Parse(await r.Content.ReadAsStringAsync(ct)); if (p.Count == 0) throw new InvalidDataException("O quadro veio sem projetos"); Projects = p; lock (simulated) cards = c.Select(x => simulated.TryGetValue(x.Ref, out var s) ? x with { Status = s } : x).ToList(); lock (details) details.Clear(); Online = true; Tell(); }

  static string Plain(string html) => WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", "")).Trim();
  /// <summary>Projetos e cards de todas as colunas, na ordem do quadro geral.</summary>
  public static (List<TrabaiaProject>, List<TrabaiaCard>) Parse(string html) {
    var projects = Regex.Matches(html, "data-filter=\"([a-z0-9-]+)\"[^>]*--project: ([^\";]+)\"[^>]*><span class=\"tb-dot\"></span>([^<]*)<").Select(m => new TrabaiaProject(m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[3].Value), m.Groups[2].Value)).ToList(); var cards = new List<TrabaiaCard>();
    foreach (Match col in Regex.Matches(html, "<section class=\"tb-col\" data-status=\"([^\"]+)\"(.*?)</section>", RegexOptions.Singleline)) foreach (var a in col.Groups[2].Value.Split("<article ").Skip(1)) {
      string At(string n) => Regex.Match(a, $" data-{n}=\"([^\"]*)\"") is { Success: true } m ? WebUtility.HtmlDecode(m.Groups[1].Value) : ""; string? In(string c) => Regex.Match(a, $"<p class=\"{c}\">(.*?)</p>", RegexOptions.Singleline) is { Success: true } m ? Plain(m.Groups[1].Value) : null; var title = Regex.Match(a, "class=\"tb-card__title\"[^>]*>(.*?)</a>", RegexOptions.Singleline);
      if (At("slug") is { Length: > 0 } slug) cards.Add(new(At("project"), slug, At("code") is { Length: > 0 } c ? c : At("project"), Plain(title.Groups[1].Value), col.Groups[1].Value, In("tb-card__blocked"), In("tb-card__waiting")));
    } return (projects, cards);
  }
  public static TrabaiaDetail ParseDetail(string html) {
    var items = Regex.Matches(html, "<li[^>]*>\\s*(?:<p>)?\\s*<input([^>]*type=\"checkbox\"[^>]*)>(.*?)(?=</li>|<ul|<ol|</p>)", RegexOptions.Singleline).Select(m => (Plain(m.Groups[2].Value), m.Groups[1].Value.Contains("checked"))).Where(x => x.Item1 != "").ToList();
    List<(string, string)> Cols(string label) => Regex.Match(html, $"<optgroup label=\"{label}\">(.*?)</optgroup>", RegexOptions.Singleline) is { Success: true } g ? Regex.Matches(g.Groups[1].Value, "<option value=\"([^\"]+)\"[^>]*>([^<]*)<").Select(m => (m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[2].Value))).ToList() : new(); return new(items, Cols("Fluxo"), Cols("Estacionados"));
  }
  /// <summary>Lê o card aberto; guardado até o quadro mudar.</summary>
  public static async Task<TrabaiaDetail?> Detail(TrabaiaCard c) {
    lock (details) if (details.TryGetValue(c.Ref, out var hit)) return hit; try { using var r = await Get($"/c/{c.Ref}?part=1", CancellationToken.None); var d = ParseDetail(JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("html").GetString()!); lock (details) details[c.Ref] = d; return d; } catch (Exception e) { Log.Info($"trabaia: {c.Code} não abriu: {e.Message}"); return null; }
  }
  public static string Link(TrabaiaCard c) => $"{Url}/c/{c.Ref}";
  /// <summary>Muda o card de coluna (toque do Pedro), com Desfazer que devolve a ordem antiga. Em teste só muda na tela.</summary>
  public static void Move(TrabaiaCard c, string status, string label, bool top = false) => Hub.Run("trabaia", async () => {
    var order = cards.Where(x => x.Project == c.Project && x.Status == c.Status).Select(x => x.Slug).ToArray(); if (!await Send(c, status, "/api/place", new { project = c.Project, slug = c.Slug, status, position = top ? "top" : "bottom" })) return;
    Toast.Show($"{c.Code} foi para {label}", () => Hub.Run("trabaia", () => Send(c, c.Status, "/api/move", new { project = c.Project, slug = c.Slug, status = c.Status, orderedSlugs = order })));
  });
  static async Task<bool> Send(TrabaiaCard c, string status, string path, object body) {
    if (Hub.Simulated($"trabaia: {c.Code} para {status} ({path})")) lock (simulated) simulated[c.Ref] = status;
    else try { using var cut = new CancellationTokenSource(20_000); using var r = await http.PostAsync(Url + path, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"), cut.Token); if (!r.IsSuccessStatusCode) throw new IOException(await r.Content.ReadAsStringAsync()); } catch (Exception e) { Log.Error("trabaia", $"{c.Code} não mudou de coluna", e); Toast.Show($"O trabaia não respondeu. {c.Code} ficou onde estava."); return false; }
    cards = cards.Select(x => x.Ref == c.Ref ? x with { Status = status } : x).ToList(); Tell(); return true;
  }
}
