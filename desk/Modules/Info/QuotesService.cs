using System.Globalization; using System.Text; using System.Text.Json; using System.Text.Json.Nodes; using System.Text.RegularExpressions;
namespace Desk;

/// <summary>Chave "quotes".</summary>
public class QuotesPrefs {
  public const int Max = 8; public static readonly string[] Bases = ["BRL", "USD", "EUR"];
  public List<string> Assets { get; set; } = ["USD", "EUR", "BTC"];
  /// <summary>Uma ou duas entre BRL, USD e EUR; a primeira é a principal.</summary>
  public List<string> DisplayCurrencies { get; set; } = ["BRL"];
  /// <summary>Código → grupo de 1 a 3.</summary>
  public Dictionary<string, int> Groups { get; set; } = new();
  public double CarouselSeconds { get; set; } = 10;
  public static bool Valid(string? c) => c != null && Regex.IsMatch(c, "^[A-Z0-9]{2,8}$");
  public QuotesPrefs Clean() {
    Assets = (Assets ?? new()).Where(Valid).Distinct().Take(Max).ToList(); if (Assets.Count == 0) Assets = ["USD", "EUR", "BTC"]; DisplayCurrencies = (DisplayCurrencies ?? new()).Where(Bases.Contains).Distinct().Take(2).ToList(); if (DisplayCurrencies.Count == 0) DisplayCurrencies = ["BRL"];
    Groups = (Groups ?? new()).Where(g => Assets.Contains(g.Key) && Carousel.Group(g.Value) != null).ToDictionary(g => g.Key, g => g.Value); CarouselSeconds = Carousel.Seconds(CarouselSeconds); return this;
  }
  public static QuotesPrefs Now => Prefs.Get<QuotesPrefs>("quotes").Clean();
  public static void Edit(string message, Action<QuotesPrefs> change) => Prefs.Edit<QuotesPrefs>("quotes", message, p => { p.Clean(); change(p); p.Clean(); });
  public int? Group(string code) => Groups.TryGetValue(code, out var g) ? g : null;
}
/// <summary>Preço em reais como veio do serviço. Change é a variação do dia em %.</summary>
public record Rate(double Bid, double Change, string Name);
public record DayRate(DateTime Day, double Bid);
public record Quote(string Code, string Name, string Currency, double Value, double Change, (string Currency, double Value)? Second);

/// <summary>AwesomeAPI: tudo é cotado contra o real numa chamada; outra moeda de exibição sai do câmbio cruzado.</summary>
static class Quotes {
  class Store { public Dictionary<string, Rate> Rates { get; set; } = new(); public DateTime At { get; set; } public Dictionary<string, string> Names { get; set; } = new(); public DateTime NamesAt { get; set; } public Dictionary<string, List<DayRate>> Past { get; set; } = new(); public Dictionary<string, DateTime> PastAt { get; set; } = new(); }
  const string File = "quotes-cache.json", Url = "https://economia.awesomeapi.com.br/json/"; static readonly TimeSpan every = TimeSpan.FromMinutes(5); static readonly CultureInfo Br = new("pt-BR");
  static Store store = new(); static readonly object gate = new(); static readonly HashSet<string> gone = new(); static readonly Refresher loop = new("Cotações", Work, () => Hub.OnUi(() => Changed?.Invoke())); static bool force;
  public static event Action? Changed;
  public static string? Error => loop.Error;
  public static DateTime At { get { lock (gate) return store.At; } }
  public static readonly (string Code, string Name)[] Common = [("USD", "Dólar"), ("EUR", "Euro"), ("GBP", "Libra"), ("BTC", "Bitcoin"), ("ETH", "Ethereum"), ("ARS", "Peso argentino"), ("JPY", "Iene"), ("CHF", "Franco suíço"), ("CAD", "Dólar canadense"), ("AUD", "Dólar australiano"), ("CNY", "Yuan"), ("XRP", "XRP"), ("LTC", "Litecoin"), ("DOGE", "Dogecoin")];
  public static string Name(string code) { var n = Common.FirstOrDefault(c => c.Code == code).Name; if (n != null) return n; lock (gate) return store.Names.GetValueOrDefault(code) ?? store.Rates.GetValueOrDefault(code)?.Name ?? code; }
  public static void Start() { store = Keep.Load<Store>(File); loop.Start(); Prefs.Changed += k => { if (k == "quotes") loop.Now(); }; }
  public static void Stop() => loop.Stop();
  /// <summary>Busca já, mesmo com dado recente.</summary>
  public static void Retry() { force = true; loop.Now(); }
  static List<string> Need(QuotesPrefs p) => p.Assets.Concat(p.DisplayCurrencies.Where(c => c != "BRL")).Distinct().ToList();
  static async Task<DateTime> Work() {
    var need = Need(QuotesPrefs.Now); bool due; lock (gate) due = force || Math.Abs((DateTime.UtcNow - store.At).TotalSeconds) >= every.TotalSeconds - 1 || need.Any(c => !store.Rates.ContainsKey(c) && !gone.Contains(c));
    if (due) {
      force = false; lock (gone) gone.Clear(); var ask = need.ToList(); JsonNode? r = null;
      // um código que saiu do ar derruba a chamada inteira: tira só ele e repete
      while (ask.Count > 0) try { r = await Net.Json(Url + "last/" + string.Join(",", ask.Select(c => c + "-BRL")), 10).ConfigureAwait(false); break; } catch (BadReply e) when (e.Code == 404 && ask.FirstOrDefault(c => e.Body.Contains(c + "-BRL")) is { } bad) { ask.Remove(bad); lock (gone) gone.Add(bad); Log.Info($"Cotações: {bad} não existe no serviço"); }
      var got = new Dictionary<string, Rate>(); foreach (var (_, q) in r as JsonObject ?? new()) if ((string?)q?["code"] is { } code && Net.Num(q["bid"]) is > 0 and var bid) got[code] = new(bid, Net.Num(q["pctChange"]), ((string?)q["name"] ?? code).Split('/')[0]);
      if (got.Count == 0) throw new JsonException("Resposta de cotações vazia"); lock (gate) { foreach (var (k, v) in got) store.Rates[k] = v; store.At = DateTime.UtcNow; Keep.Save(File, store); }
    }
    Hub.OnUi(() => Changed?.Invoke()); await Past(need).ConfigureAwait(false); lock (gate) return store.At + every;
  }
  /// <summary>Últimos dias, a cada 6 h. Falha aqui só deixa o minigráfico de fora.</summary>
  static async Task Past(List<string> need) {
    var any = false; foreach (var c in need) {
      lock (gate) if (gone.Contains(c) || store.PastAt.TryGetValue(c, out var t) && Math.Abs((DateTime.UtcNow - t).TotalHours) < 6) continue; any = true; List<DayRate>? l = null;
      try { l = ReadPast(await Net.Json(Url + $"daily/{c}-BRL/15", 10).ConfigureAwait(false)); } catch (Exception e) { Log.Info($"Cotações: sem histórico de {c}: {e.Message}"); }
      lock (gate) { if (l is { Count: > 1 }) store.Past[c] = l; store.PastAt[c] = l != null ? DateTime.UtcNow : DateTime.UtcNow.AddHours(-5.5); }
    }
    if (any) lock (gate) Keep.Save(File, store);
  }
  internal static List<DayRate> ReadPast(JsonNode r) => (r as JsonArray ?? []).Select(x => new DayRate(DateTimeOffset.FromUnixTimeSeconds((long)Net.Num(x?["timestamp"])).UtcDateTime.Date, Net.Num(x?["bid"]))).Where(d => d.Bid > 0).GroupBy(d => d.Day).Select(g => g.First()).OrderBy(d => d.Day).ToList();
  /// <summary>As cotações prontas para mostrar, na ordem dos ajustes.</summary>
  public static List<Quote> List(QuotesPrefs p) { lock (gate) return p.Assets.Select(a => Cross(a, Name(a), p.DisplayCurrencies, store.Rates)).OfType<Quote>().ToList(); }
  internal static Quote? Cross(string code, string name, List<string> show, IReadOnlyDictionary<string, Rate> rates) {
    if (!rates.TryGetValue(code, out var r)) return null; var l = new List<(string C, double V, double P)>();
    foreach (var c in show.Where(c => c != code).DefaultIfEmpty("BRL")) if (c == "BRL") l.Add((c, r.Bid, r.Change)); else if (rates.TryGetValue(c, out var k)) l.Add((c, r.Bid / k.Bid, ((1 + r.Change / 100) / (1 + k.Change / 100) - 1) * 100));
    return l.Count == 0 ? null : new(code, name, l[0].C, l[0].V, l[0].P, l.Count > 1 ? (l[1].C, l[1].V) : null);
  }
  /// <summary>Série dos últimos dias na moeda mostrada, fechando com o preço de agora.</summary>
  public static List<DayRate> Series(Quote q) { lock (gate) return store.Past.TryGetValue(q.Code, out var a) ? Series(a, q.Currency == "BRL" ? null : store.Past.GetValueOrDefault(q.Currency) ?? [], q.Value) : []; }
  internal static List<DayRate> Series(List<DayRate> a, List<DayRate>? by, double now) {
    var l = new List<DayRate>(); foreach (var d in a) { double k = 1; if (by != null) { if (by.LastOrDefault(x => x.Day <= d.Day) is not { } b) continue; k = b.Bid; } l.Add(new(d.Day, d.Bid / k)); }
    if (l.Count == 0) return l; var today = DateTime.UtcNow.Date; if (l[^1].Day == today) l[^1] = new(today, now); else l.Add(new(today, now)); return l;
  }
  static string Plain(string s) => new(s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
  /// <summary>Busca na lista do serviço (guardada por 24 h).</summary>
  public static async Task<List<(string Code, string Name)>> Search(string q) {
    q = Plain(q.Trim()); if (q.Length < 2) return []; bool old; lock (gate) old = store.Names.Count == 0 || Math.Abs((DateTime.UtcNow - store.NamesAt).TotalHours) >= 24;
    if (old) try { var r = await Net.Json(Url + "available", 10).ConfigureAwait(false); var n = new Dictionary<string, string>(); foreach (var (k, v) in r.AsObject()) if (k.EndsWith("-BRL") && QuotesPrefs.Valid(k[..^4])) n.TryAdd(k[..^4], ((string?)v ?? k).Split('/')[0]); lock (gate) { store.Names = n; store.NamesAt = DateTime.UtcNow; Keep.Save(File, store); } } catch when (HasNames) { }
    lock (gate) return store.Names.Where(n => Hit(n.Key) || Hit(n.Value) || Hit(Common.FirstOrDefault(c => c.Code == n.Key).Name ?? "")).OrderByDescending(n => n.Key.Equals(q, StringComparison.OrdinalIgnoreCase)).Take(12).Select(n => (n.Key, n.Value)).ToList(); bool Hit(string s) => Plain(s).Contains(q, StringComparison.OrdinalIgnoreCase);
  }
  static bool HasNames { get { lock (gate) return store.Names.Count > 0; } }
  public static string Symbol(string c) => c switch { "BRL" => "R$", "USD" => "US$", "EUR" => "€", _ => c };
  /// <summary>5,65 · 0,0363 · 266.247: casas suficientes para o número dizer algo.</summary>
  public static string Number(double v) => v.ToString(v >= 1000 ? "N0" : v >= 1 || v <= 0 ? "N2" : v >= .01 ? "N4" : "0.0000#", Br);
  public static string Percent(double v) => Math.Abs(v).ToString("N2", Br) + "%";
}
