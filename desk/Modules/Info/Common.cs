using System.Globalization; using System.Net; using System.Net.NetworkInformation; using System.Text.Json; using System.Text.Json.Nodes;
namespace Desk;

/// <summary>Resposta ruim do serviço (código HTTP e corpo).</summary>
sealed class BadReply(int code, string body) : Exception($"O serviço respondeu {code}") { public int Code => code; public string Body => body; }

/// <summary>Leitura de JSON com limite de tempo. Em teste, DESK_INFO_HOST desvia tudo para outro endereço.</summary>
static class Net {
  static readonly string? detour = Hub.Testing ? Environment.GetEnvironmentVariable("DESK_INFO_HOST") : null;
  static readonly HttpClient http = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = Timeout.InfiniteTimeSpan, DefaultRequestHeaders = { { "User-Agent", "desktop-app/1.0" } } }; // sem identificação, a AwesomeAPI responde 429
  public static async Task<JsonNode> Json(string url, int seconds) {
    if (detour != null) url = detour + new Uri(url).PathAndQuery;
    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds)); using var r = await http.GetAsync(url, stop.Token).ConfigureAwait(false); var body = await r.Content.ReadAsStringAsync(stop.Token).ConfigureAwait(false);
    if (!r.IsSuccessStatusCode) throw new BadReply((int)r.StatusCode, body); return JsonNode.Parse(body) ?? throw new JsonException("Resposta vazia");
  }
  /// <summary>O erro em palavras curtas para a tela.</summary>
  public static string Why(Exception e) => e switch { OperationCanceledException => "O serviço demorou demais", BadReply or JsonException => "Serviço fora do ar", HttpRequestException => "Sem internet", _ => "Resposta inesperada" };
  public static double Num(JsonNode? n) { try { return n == null ? 0 : n.GetValueKind() == JsonValueKind.String ? double.Parse((string)n!, CultureInfo.InvariantCulture) : (double)n; } catch { return 0; } }
}

/// <summary>Atualização de fundo: work devolve quando deve rodar de novo; se falhar, tenta em 1 minuto. Só o primeiro erro da sequência vai para o registro.</summary>
sealed class Refresher(string area, Func<Task<DateTime>> work, Action changed) {
  readonly SemaphoreSlim wake = new(0, 1); volatile bool alive = true; public string? Error { get; private set; } public bool Busy { get; private set; }
  public void Start() { NetworkChange.NetworkAvailabilityChanged += Back; Task.Run(Loop); }
  public void Stop() { alive = false; NetworkChange.NetworkAvailabilityChanged -= Back; Now(); }
  void Back(object? s, NetworkAvailabilityEventArgs e) { if (e.IsAvailable && Error != null) Now(); }
  /// <summary>Confere já se falta algum dado.</summary>
  public void Now() { try { wake.Release(); } catch (SemaphoreFullException) { } }
  async Task Loop() {
    while (alive) {
      DateTime next; Busy = true;
      try { next = await work().ConfigureAwait(false); if (Error != null) Log.Info($"{area}: voltou a responder"); Error = null; }
      catch (Exception e) { if (Error == null) Log.Error(area, Net.Why(e) + ". Tento de novo em 1 min", e); Error = Net.Why(e); next = DateTime.UtcNow.AddSeconds(60); }
      Busy = false; changed(); var wait = next - DateTime.UtcNow; await wake.WaitAsync(wait < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : wait).ConfigureAwait(false);
    }
  }
}

/// <summary>Guarda pequena em arquivo, para o último dado sobreviver ao reinício.</summary>
static class Keep {
  public static T Load<T>(string name) where T : new() { try { var f = Path.Combine(Paths.Data, name); return File.Exists(f) ? JsonSerializer.Deserialize<T>(File.ReadAllText(f), Prefs.Json) ?? new T() : new T(); } catch (Exception e) { Log.Info($"{name} ilegível: {e.Message}"); return new T(); } }
  public static void Save<T>(string name, T v) { try { var f = Path.Combine(Paths.Data, name); File.WriteAllText(f + ".tmp", JsonSerializer.Serialize(v, Prefs.Json)); File.Move(f + ".tmp", f, true); } catch (Exception e) { Log.Info($"{name} não foi salvo: {e.Message}"); } }
}

/// <summary>Grupos e carrossel: item sem grupo tem lugar próprio; os do mesmo grupo se revezam no lugar do primeiro.</summary>
static class Carousel {
  public const int Groups = 3; public static readonly int[] Options = [3, 5, 10, 15, 30, 60];
  public static int? Group(int? g) => g is >= 1 and <= Groups ? g : null;
  public static double Seconds(double s) => double.IsFinite(s) && s > 0 ? Math.Clamp(Math.Round(s), 3, 60) : 10;
  public static List<List<T>> Slots<T>(IEnumerable<T> items, Func<T, int?> group) { var l = new List<List<T>>(); var by = new Dictionary<int, List<T>>(); foreach (var i in items) { if (Group(group(i)) is { } g) { if (by.TryGetValue(g, out var s)) { s.Add(i); continue; } by[g] = s = [i]; l.Add(s); } else l.Add([i]); } return l; }
  /// <summary>O que aparece na volta turn com lines lugares. Quando não cabem todos, vira a página; a cada volta completa os grupos andam.</summary>
  public static List<T> Visible<T>(List<List<T>> slots, int lines, int turn) { if (slots.Count == 0 || lines < 1) return []; var pages = (slots.Count + lines - 1) / lines; var round = turn / pages; return slots.Skip(Math.Max(0, Math.Min(turn % pages * lines, slots.Count - lines))).Take(lines).Select(s => s[round % s.Count]).ToList(); }
  public static bool Moves<T>(List<List<T>> slots, int lines) => slots.Count > lines || slots.Any(s => s.Count > 1);
}
