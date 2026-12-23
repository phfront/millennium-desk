using System.Globalization; using System.Text.Json.Nodes; using System.Text.Json.Serialization;
namespace Desk;

public class City {
  public long Id { get; set; } public string Name { get; set; } = ""; public string Region { get; set; } = ""; public string Country { get; set; } = "";
  public double Latitude { get; set; } public double Longitude { get; set; } public string Timezone { get; set; } = "";
  /// <summary>Apelido; vazio usa o nome.</summary>
  public string? Label { get; set; }
  /// <summary>1 a 3; vazio tem lugar próprio.</summary>
  public int? Group { get; set; }
  [JsonIgnore] public string Title => string.IsNullOrWhiteSpace(Label) ? Name : Label.Trim();
  [JsonIgnore] public string Place => string.Join(", ", new[] { Region, Country }.Where(s => !string.IsNullOrEmpty(s)));
  /// <summary>Hora de agora na cidade.</summary>
  public DateTime Clock() { try { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(Timezone)); } catch { return DateTime.Now; } }
}
/// <summary>Chave "weather". Location é a cidade ativa; Locations, as salvas em ordem.</summary>
public class WeatherPrefs {
  public City? Location { get; set; } public List<City> Locations { get; set; } = new();
  /// <summary>"celsius" | "fahrenheit"</summary>
  public string Unit { get; set; } = "celsius";
  public double CarouselSeconds { get; set; } = 10;
  /// <summary>Conserta o que veio torto e mantém a ativa entre as salvas.</summary>
  public WeatherPrefs Clean() {
    Locations = (Locations ?? new()).Where(c => c != null && !string.IsNullOrEmpty(c.Name)).DistinctBy(c => c.Id).ToList(); if (Locations.Count == 0 && Location != null) Locations.Add(Location);
    foreach (var c in Locations) { c.Group = Carousel.Group(c.Group); if (string.IsNullOrWhiteSpace(c.Label) || c.Label == c.Name) c.Label = null; }
    Location = Locations.FirstOrDefault(c => c.Id == Location?.Id) ?? Locations.FirstOrDefault(); if (Unit != "fahrenheit") Unit = "celsius"; CarouselSeconds = Carousel.Seconds(CarouselSeconds); return this;
  }
  public static WeatherPrefs Now => Prefs.Get<WeatherPrefs>("weather").Clean();
  public static void Edit(string message, Action<WeatherPrefs> change) => Prefs.Edit<WeatherPrefs>("weather", message, p => { p.Clean(); change(p); p.Clean(); });
}

public record HourCast(DateTime Time, double Temp, double Rain, int Code, bool Day);
public record DayCast(DateTime Date, double Max, double Min, double Rain, int Code);
/// <summary>Horários no relógio da cidade; At em UTC.</summary>
public record Forecast(DateTime At, double Temp, double Feels, double Humidity, double Wind, string WindUnit, int Code, bool Day, List<HourCast> Hours, List<DayCast> Days) {
  /// <summary>As próximas horas, a partir da seguinte.</summary>
  public IEnumerable<HourCast> Next(DateTime clock) => Hours.Where(h => h.Time > clock);
  public double RainNow(DateTime clock) => (Hours.LastOrDefault(h => h.Time <= clock) ?? Hours.FirstOrDefault())?.Rain ?? 0;
  public DayCast? Today(DateTime clock) => Days.FirstOrDefault(d => d.Date == clock.Date);
}
public enum Sky { Clear, Cloud, Rain, Storm, Snow, Fog }

/// <summary>Open-Meteo: busca de cidades e previsão de todas as salvas numa chamada só.</summary>
static class Weather {
  const string File = "weather-cache.json"; static readonly TimeSpan every = TimeSpan.FromMinutes(30), fresh = TimeSpan.FromMinutes(15); static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
  static Dictionary<string, Forecast> cache = new(); static readonly object gate = new(); static readonly Refresher loop = new("Clima", Work, () => Hub.OnUi(() => Changed?.Invoke()));
  /// <summary>Previsão nova ou erro novo, na thread da tela.</summary>
  public static event Action? Changed;
  public static string? Error => loop.Error;
  static string Key(City c, string unit) => string.Create(Inv, $"{c.Latitude}:{c.Longitude}:{unit}");
  public static void Start() { cache = Keep.Load<Dictionary<string, Forecast>>(File); loop.Start(); Prefs.Changed += k => { if (k == "weather") loop.Now(); }; }
  public static void Stop() => loop.Stop();
  public static void Retry() => loop.Now();
  public static Forecast? Get(City c, string unit) { lock (gate) return cache.GetValueOrDefault(Key(c, unit)); }
  static async Task<DateTime> Work() {
    var p = WeatherPrefs.Now; if (p.Locations.Count == 0) return DateTime.UtcNow + every;
    List<City> old; lock (gate) old = p.Locations.Where(c => !cache.TryGetValue(Key(c, p.Unit), out var f) || Math.Abs((DateTime.UtcNow - f.At).TotalMinutes) >= fresh.TotalMinutes).ToList();
    if (old.Count > 0) { var got = await Fetch(old, p.Unit).ConfigureAwait(false); lock (gate) { for (int i = 0; i < old.Count; i++) cache[Key(old[i], p.Unit)] = got[i]; foreach (var k in cache.Where(x => x.Value.At < DateTime.UtcNow.AddDays(-2)).Select(x => x.Key).ToList()) cache.Remove(k); Keep.Save(File, cache); } }
    lock (gate) return p.Locations.Min(c => cache[Key(c, p.Unit)].At) + every;
  }
  static async Task<List<Forecast>> Fetch(List<City> cs, string unit) {
    var f = unit == "fahrenheit"; string J(Func<City, double> v) => string.Join(",", cs.Select(c => v(c).ToString(Inv)));
    var r = await Net.Json($"https://api.open-meteo.com/v1/forecast?latitude={J(c => c.Latitude)}&longitude={J(c => c.Longitude)}&timezone=auto&forecast_days=7&forecast_hours=26&temperature_unit={unit}&wind_speed_unit={(f ? "mph" : "kmh")}&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,is_day,wind_speed_10m&hourly=temperature_2m,precipitation_probability,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max", 12).ConfigureAwait(false);
    var l = (r is JsonArray a ? a.ToList() : [r]).Select(x => Read(x!, f)).ToList(); return l.Count == cs.Count ? l : throw new System.Text.Json.JsonException("Faltou cidade na resposta");
  }
  static Forecast Read(JsonNode r, bool f) {
    if (r["current"] is not { } c || r["hourly"] is not { } h || r["daily"] is not { } d) throw new System.Text.Json.JsonException("Previsão incompleta"); DateTime T(JsonNode? n) => DateTime.TryParse((string?)n, Inv, DateTimeStyles.None, out var t) ? t : default; double N(JsonNode x, string k, int i) => x[k] is JsonArray a && i < a.Count ? Net.Num(a[i]) : 0;
    return new(DateTime.UtcNow, Net.Num(c["temperature_2m"]), Net.Num(c["apparent_temperature"]), Net.Num(c["relative_humidity_2m"]), Net.Num(c["wind_speed_10m"]), f ? "mph" : "km/h", (int)Net.Num(c["weather_code"]), Net.Num(c["is_day"]) == 1,
      h["time"]!.AsArray().Select((t, i) => new HourCast(T(t), N(h, "temperature_2m", i), N(h, "precipitation_probability", i), (int)N(h, "weather_code", i), N(h, "is_day", i) == 1)).ToList(),
      d["time"]!.AsArray().Select((t, i) => new DayCast(T(t), N(d, "temperature_2m_max", i), N(d, "temperature_2m_min", i), N(d, "precipitation_probability_max", i), (int)N(d, "weather_code", i))).ToList());
  }
  public static async Task<List<City>> Search(string q) {
    if (q.Trim().Length < 2) return []; var r = await Net.Json($"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(q.Trim())}&count=8&language=pt&format=json", 12).ConfigureAwait(false);
    return (r["results"] as JsonArray ?? []).Where(x => x?["id"] != null && x["timezone"] != null && x["latitude"] != null && x["longitude"] != null).Select(x => new City { Id = (long)x!["id"]!, Name = (string?)x["name"] ?? "", Region = (string?)x["admin1"] ?? (string?)x["admin2"] ?? "", Country = (string?)x["country"] ?? "", Latitude = (double)x["latitude"]!, Longitude = (double)x["longitude"]!, Timezone = (string)x["timezone"]! }).Where(c => c.Name != "").ToList();
  }
  public static Sky Tone(int code) => code switch { 0 or 1 => Sky.Clear, <= 3 => Sky.Cloud, 45 or 48 => Sky.Fog, >= 71 and <= 77 or 85 or 86 => Sky.Snow, >= 95 => Sky.Storm, >= 51 and <= 82 => Sky.Rain, _ => Sky.Cloud };
  public static string Say(int code) => code switch { 0 => "Céu limpo", 1 => "Poucas nuvens", 2 => "Parcialmente nublado", 3 => "Nublado", 45 or 48 => "Neblina", >= 51 and <= 57 => "Garoa", 61 => "Chuva fraca", 63 => "Chuva", 65 => "Chuva forte", 66 or 67 => "Chuva congelante", >= 71 and <= 77 => "Neve", >= 80 and <= 82 => "Pancadas de chuva", 85 or 86 => "Pancadas de neve", 95 => "Tempestade", 96 or 99 => "Tempestade com granizo", _ => "Tempo variável" };
}
