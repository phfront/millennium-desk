using System.Net.Http; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions;
namespace Desk;

/// <summary>Chave "agenda". O link dá acesso à agenda inteira: fica cifrado para este usuário do Windows e nunca vai para o registro.</summary>
public class AgendaPrefs { public string Secret { get; set; } = ""; public int Minutes { get; set; } = 5; }
public record Meeting(string Key, string Title, DateTime Start, DateTime End, string Link, string Where);

/// <summary>Próxima reunião, lida de um link iCal (Google, Outlook). Só leitura.</summary>
public static class Agenda {
  static readonly HttpClient http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = 40_000_000 };
  static List<Meeting> today = new(); static readonly HashSet<string> gone = new(); static bool busy; static DateTime read;
  public static bool On => Prefs.Get<AgendaPrefs>("agenda").Secret != ""; public static string Error { get; private set; } = ""; public static event Action? Changed;
  /// <summary>De ontem a depois de amanhã, em ordem, sem as de dia inteiro.</summary>
  public static IReadOnlyList<Meeting> List => today;
  public static string Next => read == default ? "Lendo" : today.FirstOrDefault(m => m.End > DateTime.Now) is { } m ? $"Próxima: {m.Title}, {(m.Start.Date == DateTime.Today ? "" : m.Start.ToString("dd/MM "))}{m.Start:HH:mm}" : "Nada marcado até amanhã";
  public static void Start() { Hub.Every(600, Refresh); Hub.Every(10, Tick); Refresh(); }
  /// <summary>Guarda o link; devolve o motivo se não servir.</summary>
  public static void Use(string link) {
    link = Regex.Replace(link.Trim(), "^webcals?://", "https://", RegexOptions.IgnoreCase); if (!Uri.TryCreate(link, UriKind.Absolute, out var u) || u.Scheme != "https" && !(Hub.Testing && u.IsLoopback)) { Toast.Show("Esse link não serve. Ele começa com https:// e termina em .ics"); return; }
    var p = Prefs.Get<AgendaPrefs>("agenda"); p.Secret = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(link), null, DataProtectionScope.CurrentUser)); read = default; Error = ""; Prefs.Set("agenda", p); Toast.Show("Link guardado. Lendo a agenda."); Refresh();
  }
  public static void Remove() { var p = Prefs.Get<AgendaPrefs>("agenda"); var old = p.Secret; void Set(string s) { var q = Prefs.Get<AgendaPrefs>("agenda"); q.Secret = s; today = new(); read = default; Error = ""; Prefs.Set("agenda", q); Tick(); Refresh(); } Set(""); Toast.Show("Agenda removida", () => Set(old)); }
  public static void Refresh() { if (!On || busy) return; busy = true; Hub.Run("Agenda", async () => {
    try {
      var secret = Prefs.Get<AgendaPrefs>("agenda").Secret; var url = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(secret), null, DataProtectionScope.CurrentUser)); using var r = await http.GetAsync(url);
      if (!r.IsSuccessStatusCode) throw new Refused(r.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized ? "O link não vale mais. Copie de novo na agenda" : $"O servidor respondeu {(int)r.StatusCode}"); var text = await r.Content.ReadAsStringAsync();
      var l = await Task.Run(() => Parse(text, DateTime.Now)); if (secret != Prefs.Get<AgendaPrefs>("agenda").Secret) return; today = l; read = DateTime.Now; Error = "";
    } catch (Exception e) { Error = e switch { Refused => e.Message, HttpRequestException or TaskCanceledException => "Sem resposta do servidor. Tento de novo em 10 min", CryptographicException => "O link foi guardado em outro computador. Cole de novo", _ => "O link não devolveu uma agenda" }; Log.Error("Agenda", $"{Error} ({e.GetType().Name})"); } // sem a exceção inteira: ela pode trazer o link
    finally { busy = false; } Tick(); Changed?.Invoke(); }); }

  /// <summary>Repetições, exceções e fusos resolvidos para a hora daqui.</summary>
  public static List<Meeting> Parse(string text, DateTime now) {
    if (!text.Contains("BEGIN:VCALENDAR")) throw new Refused("O link não devolveu uma agenda"); var cal = Ical.Net.Calendar.Load(text); var l = new List<Meeting>();
    foreach (var o in cal.GetOccurrences<Ical.Net.CalendarComponents.CalendarEvent>(now.Date.AddDays(-1), now.Date.AddDays(2))) {
      if (o.Source is not Ical.Net.CalendarComponents.CalendarEvent e || e.IsAllDay || string.Equals(e.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase)) continue; var a = o.Period.StartTime.AsUtc.ToLocalTime(); var b = o.Period.EndTime?.AsUtc.ToLocalTime() ?? a.AddMinutes(30);
      var all = string.Join("\n", e.Properties.Where(p => p.Name.StartsWith("X-") || p.Name is "URL").Select(p => p.Value?.ToString()).Prepend(e.Description).Prepend(e.Location)); var link = Link(all); l.Add(new($"{e.Uid}|{a:O}", string.IsNullOrWhiteSpace(e.Summary) ? "Reunião" : e.Summary.Trim(), a, b, link, Service(link)));
    }
    return l.DistinctBy(m => m.Key).OrderBy(m => m.Start).ToList();
  }
  static readonly Regex call = new(@"https://(?:meet\.google\.com/[a-z]{3}-[a-z]{4}-[a-z]{3}|teams\.(?:microsoft|live)\.com/(?:l/meetup-join|meet)/[^\s""<>\\]+|[\w.-]*zoom\.us/(?:j|my|w)/[^\s""<>\\]+|[\w.-]+\.webex\.com/[^\s""<>\\]+|whereby\.com/[^\s""<>\\]+)", RegexOptions.IgnoreCase);
  static string Link(string s) => call.Match(System.Net.WebUtility.HtmlDecode(s)) is { Success: true } m ? m.Value.TrimEnd('.', ',', ')', '>') : "";
  static string Service(string l) => l == "" ? "" : l.Contains("meet.google") ? "Google Meet" : l.Contains("teams.") ? "Teams" : l.Contains("zoom") ? "Zoom" : l.Contains("webex") ? "Webex" : "Whereby";

  /// <summary>Da antecedência escolhida até 5 min depois do começo. Já em reunião, cala as que começaram.</summary>
  static void Tick() {
    var now = DateTime.Now; var ahead = Prefs.Get<AgendaPrefs>("agenda").Minutes; var m = !On ? null : today.FirstOrDefault(m => !gone.Contains(m.Key) && now >= m.Start.AddMinutes(-ahead) && now < m.Start.AddMinutes(5) && now < m.End && !(now >= m.Start && AudioEngine.I.InCall));
    if (m == null) { Pulse.Set("agenda", null); return; } var left = (int)Math.Ceiling((m.Start - now).TotalMinutes); var when = left > 0 ? $"em {left} min" : left > -1 ? "agora" : $"começou há {-left} min"; void Done() { gone.Add(m.Key); Pulse.Set("agenda", null); } var name = m.Title.Length > 42 ? m.Title[..41] + "…" : m.Title;
    Pulse.Set("agenda", new(105, $"{name} {when}", m.Start.ToString("HH:mm") + (m.Where != "" ? ", " + m.Where : ""), m.Link != "" ? "Entrar" : null, m.Link != "" ? () => { Done(); WorkUi.Browse(m.Link); if (Scenes.Find("reuniao") != null) Scenes.Go("reuniao"); } : null, Done));
  }
}
