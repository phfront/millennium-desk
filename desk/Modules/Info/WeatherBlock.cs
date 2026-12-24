using System.Globalization; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Media.Imaging;
namespace Desk;

/// <summary>Clima: a cidade ativa em destaque e as outras embaixo. Pequeno, o toque alterna horas, dias e detalhes; grande mostra tudo.</summary>
sealed class WeatherBlock : Block {
  public override string Id => "weather"; public override string Name => "Clima"; public override string Icon => "sun"; public override string SettingsArea => "weather"; public override bool Bare => true;
  static readonly CultureInfo Br = new("pt-BR"); static readonly SolidColorBrush White = Theme.Brush("ffffff"), Soft = Theme.Brush("ffffff", .86), Line = Theme.Brush("ffffff", .22), Drops = Theme.Brush("ffffff", .3), None = Theme.Brush("ffffff", 0);
  readonly Border photo = new() { CornerRadius = new(22) }, shade = new() { CornerRadius = new(22) }, body = new(); readonly Canvas sky = new() { IsHitTestVisible = false }; Btn root = null!;
  double w = 392, h = 220; bool on; int turn, face; DateTime faceAt; DispatcherTimer? clock, spin; string look = "", drawn = "";
  protected override FrameworkElement Create() {
    photo.Background = new ImageBrush { ImageSource = new BitmapImage(new Uri(Paths.Asset("weather.jpg"))), Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom }; var g = new Grid(); foreach (var e in new UIElement[] { photo, shade, sky, body }) g.Children.Add(e); root = Parts.Tap("Clima", Tapped); root.CornerRadius = new(22); root.Foreground = White; root.Content = g;
    Weather.Changed += () => { if (on) Paint(); }; Prefs.Changed += k => { if (k == "weather") Hub.OnUi(() => { turn = 0; if (on) { Timers(); Paint(); } }); }; return root;
  }
  public override void Resize(double width, double height) { w = width; h = height; _ = View; if (on) { Timers(); Paint(); } }
  public override void Shown(bool visible) { on = visible; _ = View; Timers(); if (on) Paint(); }
  double Room => h - (w <= 370 ? 30 : 34); /// <summary>Só cabe uma cidade: elas se revezam no bloco inteiro.</summary>
  bool Lone => Room < 96; /// <summary>Sem lugar para horas e dias: o toque troca de cidade.</summary>
  bool Low => Room < 150;
  bool Compact => h < 330; bool Wide => w >= 820 && h >= 300;
  List<List<City>> Slots(WeatherPrefs p) { var l = Carousel.Slots(p.Locations, c => c.Group); if (l.FirstOrDefault(s => s.Any(c => c.Id == p.Location!.Id)) is { } a) { l.Remove(a); var i = a.FindIndex(c => c.Id == p.Location!.Id); l.Insert(0, a.Skip(i).Concat(a.Take(i)).ToList()); } return l; }
  void Timers() { clock?.Stop(); clock = null; var p = WeatherPrefs.Now; if (on) { var min = DateTime.Now.Minute; clock = Hub.Every(1, () => { if (face != 0 && DateTime.UtcNow > faceAt.AddSeconds(20)) { face = 0; Paint(true); } else if (DateTime.Now.Minute != min) { min = DateTime.Now.Minute; Paint(); } }); } var s = Slots(p); Parts.Restart(ref spin, on && (s.Count > (Lone ? 1 : 2) || s.Any(x => x.Count > 1)), p.CarouselSeconds, () => { turn++; Paint(true); }); }
  void Tapped() {
    var p = WeatherPrefs.Now; if (p.Location == null) { App.Main.OpenSettings("weather"); return; } if (Weather.Error != null) Weather.Retry();
    if (Compact && !Low) { face = (face + 1) % 3; faceAt = DateTime.UtcNow; Paint(true); } else { var s = Slots(p); if (s.Count > 1 || s[0].Count > 1) { turn++; Timers(); Paint(true); } }
  }
  static string T(double v) => $"{Math.Round(v, MidpointRounding.AwayFromZero) + 0:0}°"; static TextBlock Say(string s, double size = 16, int weight = 400) => Kit.Text(s, size, White, weight);
  static string Clock(City c) { var t = c.Clock(); return t.Date == DateTime.Today ? t.ToString("HH:mm") : t.ToString("ddd, HH:mm", Br).Replace(".", ""); }
  static bool Elsewhere(City c) => Math.Abs((c.Clock() - DateTime.Now).TotalMinutes) > 2;

  void Paint(bool fade = false) {
    var p = WeatherPrefs.Now; if (p.Location == null) { Sky(null); body.Child = Kit.Pile(8, Say("Escolha sua cidade", 24, 600), Say("Toque para abrir os Ajustes", 17)).At(HorizontalAlignment.Center); AutomationProperties.SetName(root, "Escolher cidade do clima"); return; }
    var slots = Slots(p); var all = slots.SelectMany(s => s).ToList(); var main = Lone ? all[turn % all.Count] : slots[0][turn % slots[0].Count]; var others = slots.Skip(1).ToList(); var f = Weather.Get(main, p.Unit); Sky(f); AutomationProperties.SetName(root, "Clima em " + main.Title);
    var pad = w <= 370 ? new Thickness(20, 16, 20, 14) : new Thickness(24, 18, 24, 16); body.Padding = pad; double room = h - pad.Top - pad.Bottom, wide = w - pad.Left - pad.Right; body.Child = Wide ? WideView(p, main, f, others, wide, room) : Compact ? Small(p, main, f, others, wide, room) : Tall(p, main, f, others, wide, room); if (fade) Parts.Fade(body);
  }
  FrameworkElement Head(City c, Forecast? f, double size, bool tiny = false) {
    var now = c.Clock(); var d = f?.Today(now); var left = Kit.Stack(Say(c.Title + (Elsewhere(c) ? $" · {Clock(c)}" : ""), 17, 600), Say(f != null ? Weather.Say(f.Code) : Weather.Error ?? "Buscando a previsão", 17)); if (!tiny) left.Children.Add(Say(d != null ? $"máx. {T(d.Max)} · mín. {T(d.Min)}" : f == null && Weather.Error != null ? "Tento de novo em 1 min" : ""));
    left.VerticalAlignment = VerticalAlignment.Top; var t = Parts.Big(f != null ? T(f.Temp) : "–", size, White); t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new(0, 6, 0, 0); return Kit.Cols("*,auto", 12, left, t);
  }
  /// <summary>Faixa de colunas iguais: rótulo, número e, com espaço, desenho e chuva.</summary>
  static Grid Strip(IEnumerable<(string Top, string Big, string? Low, FrameworkElement? Art)> cells) { var l = cells.Select(c => { var s = Kit.Pile(2, Say(c.Top, 15).At(HorizontalAlignment.Center)); if (c.Art != null) { c.Art.Margin = new(0, 6, 0, 4); s.Children.Add(c.Art); } s.Children.Add(Say(c.Big, 20, 500).At(HorizontalAlignment.Center)); if (c.Low != null) s.Children.Add(Say(c.Low, 15).At(HorizontalAlignment.Center)); return (UIElement)s; }).ToArray(); return Kit.Cols(string.Join(",", Enumerable.Repeat("*", Math.Max(1, l.Length))), 2, l); }
  static Grid Hours(City c, Forecast f, int n, bool rich) => Strip(f.Next(c.Clock()).Take(n).Select(x => ($"{x.Time:%H}h", T(x.Temp), rich ? $"{x.Rain:0}%" : null, rich ? Parts.SkyIcon(x.Code, x.Day, 26, White) : null)));
  static string DayName(DateTime d, DateTime today) => d == today ? "Hoje" : d == today.AddDays(1) ? "Amanhã" : Br.TextInfo.ToTitleCase(d.ToString("ddd", Br).TrimEnd('.'));
  static Grid DaysStrip(City c, Forecast f, int n) { var t = c.Clock().Date; return Strip(f.Days.Where(d => d.Date > t).Take(n).Select(d => (d.Date.ToString("ddd", Br).TrimEnd('.'), T(d.Max), (string?)null, (FrameworkElement?)null))); }
  static (string, string)[] Facts(City c, Forecast f) => [("Sensação", T(f.Feels)), ("Chuva", $"{f.RainNow(c.Clock()):0}%"), ("Vento", $"{f.Wind:0} {f.WindUnit}"), ("Umidade", $"{f.Humidity:0}%")];
  static Grid FactStrip(City c, Forecast f) => Strip(Facts(c, f).Select(x => (x.Item1, x.Item2, (string?)null, (FrameworkElement?)null)));
  static string? Late(Forecast? f) => f == null ? null : Weather.Error != null ? $"{Weather.Error}. Dados das {f.At.ToLocalTime():HH:mm}" : null;
  static string Other(City c, string unit) { var f = Weather.Get(c, unit); return $"{Clock(c)}" + (f != null ? $" · {T(f.Temp)}, {Weather.Say(f.Code).ToLower(Br)}" : ""); }
  TextBlock Foot(WeatherPrefs p, City main, Forecast? f, List<List<City>> others) { if (Late(f) is { } late) return Say(late); if (Carousel.Visible(others, 1, turn).FirstOrDefault() is { } o) return Say($"{o.Title} {Other(o, p.Unit)}"); return Say(f == null ? "" : face == 2 ? main.Place : $"Sensação {T(f.Feels)} · chuva {f.RainNow(main.Clock()):0}%"); }

  FrameworkElement Small(WeatherPrefs p, City c, Forecast? f, List<List<City>> others, double wide, double room) {
    if (room < 150) return Kit.Rows(room < 96 ? "*" : "*,auto", 6, room < 96 ? [Head(c, f, Math.Min(62, room * .7), true).At(v: VerticalAlignment.Center)] : [Head(c, f, 58, true), Foot(p, c, f, others)]);
    var n = wide < 520 ? 6 : wide < 760 ? 8 : 12; FrameworkElement mid = f == null ? new Grid() : face == 1 ? DaysStrip(c, f, 6) : face == 2 ? FactStrip(c, f) : Hours(c, f, n, room > 230); mid.VerticalAlignment = VerticalAlignment.Center; return Kit.Rows("auto,*,auto", 4, Head(c, f, wide < 330 ? 62 : 80), mid, Foot(p, c, f, others));
  }
  static Border Ruled(UIElement e) => new() { BorderBrush = Line, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 10, 0, 0), Child = e };
  static UIElement[] DayRows(City c, Forecast f, int n, double wide) { var t = c.Clock().Date; return f.Days.Where(d => d.Date >= t).Take(n).Select(d => (UIElement)Kit.Cols(wide < 330 ? "76,30,*,auto" : "90,34,*,auto", 10, Say(DayName(d.Date, t), 17, 500), Parts.SkyIcon(d.Code, true, 26, White), Say(d.Rain >= 5 ? $"{d.Rain:0}% de chuva" : "", 15), Say($"{T(d.Max)}  {T(d.Min)}", 17, 500)).At()).ToArray(); }
  UIElement[] OtherRows(WeatherPrefs p, List<List<City>> others, int n) => Carousel.Visible(others, n, turn).Select(o => (UIElement)Kit.Cols("*,auto", 12, Say(o.Title, 17, 500), Say(Other(o, p.Unit))).At()).ToArray();
  static Grid Even(UIElement[] rows) => Kit.Rows(string.Join(",", Enumerable.Repeat("*", Math.Max(1, rows.Length))), 0, rows);

  FrameworkElement Tall(WeatherPrefs p, City c, Forecast? f, List<List<City>> others, double wide, double room) {
    if (f == null) return Kit.Rows("auto,*,auto", 8, Head(c, f, 96), new Grid(), Foot(p, c, f, others)); var parts = new List<UIElement> { Head(c, f, 96), Hours(c, f, wide < 420 ? 6 : wide < 640 ? 8 : 12, true) }; var spec = new List<string> { "auto", "auto" }; var left = room - 96 - 14 - 116; void Add(UIElement e, string size, double used) { parts.Add(e); spec.Add(size); left -= used + 14; }
    var late = Late(f); if (late != null) left -= 34; if (left > 72) Add(Ruled(FactStrip(c, f)), "auto", 62); var lines = others.Count == 0 ? 0 : Math.Clamp((int)((left - 5 * 38) / 38), 1, others.Count); var tail = lines > 0 ? lines * 38 + 24 : 0; var days = (int)((left - tail) / 38);
    if (days >= 3) Add(Ruled(Even(DayRows(c, f, Math.Min(7, days), wide))), $"{Math.Min(7, days)}*", Math.Min(7, days) * 38); if (lines > 0 && left > 30) Add(Ruled(Even(OtherRows(p, others, lines))), days >= 3 ? $"{lines}*" : "auto", lines * 38); if (late != null) { parts.Add(Say(late)); spec.Add("auto"); } if (days < 3) { parts.Insert(1, new Grid()); spec.Insert(1, "*"); } return Kit.Rows(string.Join(",", spec), 14, parts.ToArray());
  }
  FrameworkElement WideView(WeatherPrefs p, City c, Forecast? f, List<List<City>> others, double wide, double room) {
    if (f == null) return Tall(p, c, f, others, wide, room); var half = (wide - 48) / 2; var l = new List<UIElement> { Head(c, f, room > 420 ? 130 : 96), new Grid(), Hours(c, f, half < 420 ? 6 : 8, true) }; var spec = "auto,*,auto"; if (room > 330) { l.Add(Ruled(FactStrip(c, f))); spec += ",auto"; } if (Late(f) is { } late) { l.Add(Say(late)); spec += ",auto"; }
    var all = Math.Max(4, (int)(room / 42)); var lines = Math.Min(others.Count, Math.Max(1, all - 7)); var days = Math.Min(7, all - lines); var right = lines == 0 ? Even(DayRows(c, f, days, half)) : Kit.Rows($"{days}*,{lines}*", 12, Even(DayRows(c, f, days, half)), Ruled(Even(OtherRows(p, others, lines)))); right.MaxHeight = (days + lines) * 72; return Kit.Cols("*,*", 48, Kit.Rows(spec, 14, l.ToArray()), right);
  }

  /// <summary>Céu sobre a foto: degradê pelo tempo e pela hora, com poucos traços parados. À noite o sol da foto vira lua.</summary>
  void Sky(Forecast? f) {
    var tone = f == null ? Desk.Sky.Cloud : Weather.Tone(f.Code); var day = f?.Day ?? DateTime.Now.Hour is >= 6 and < 18; var key = $"{tone}{day}{w:0}x{h:0}"; if (key == drawn) return; drawn = key;
    if (look != $"{tone}{day}{Compact}") { look = $"{tone}{day}{Compact}"; var (a, b, c) = (tone, day) switch { (Desk.Sky.Clear, true) => (("081e3e", .46), ("081e3e", Compact ? .24 : .44), ("08182e", .54)), (Desk.Sky.Cloud, true) => (("1a2c42", .66), ("2b3f55", .46), ("101d2e", .64)), (Desk.Sky.Fog, true) => (("3c4954", .74), ("4a5761", .7), ("323d47", .72)), (Desk.Sky.Rain, true) => (("1b2835", .86), ("2a3947", .7), ("111c27", .74)), (Desk.Sky.Storm, _) => (("10141f", .92), ("1f2533", .82), ("0a0e17", .84)), (Desk.Sky.Snow, true) => (("35475a", .74), ("465a6d", .68), ("2a3b4c", .7)), (Desk.Sky.Clear, _) => (("060d24", .88), ("0d1a3c", .76), ("050a1a", .8)), _ => (("0b111f", .92), ("161f31", .84), ("080d18", .84)) };
      var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) }; int i = 0; foreach (var (hex, o) in new[] { a, b, c }) g.GradientStops.Add(new() { Color = Theme.Hex(hex, o), Offset = i++ * .5 }); shade.Background = g; }
    sky.Children.Clear(); var r = new Random(7); int N(double per) => Math.Clamp((int)(w * h / per), 6, 160); double X() => 16 + r.NextDouble() * Math.Max(1, w - 32); double Y(double top = 1) => 14 + r.NextDouble() * Math.Max(1, (h - 44) * top); string S(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    if (tone is Desk.Sky.Rain or Desk.Sky.Storm) sky.Children.Add(Parts.Draw(string.Concat(Enumerable.Range(0, N(2600)).Select(_ => S($"M{X():0.0},{Y():0.0}l-3,13"))), Drops, 1.2)); else if (tone == Desk.Sky.Snow) sky.Children.Add(Parts.Draw(string.Concat(Enumerable.Range(0, N(2600)).Select(_ => S($"M{X():0.0},{Y():0.0}h.1"))), Drops, 4)); else if (!day && tone == Desk.Sky.Clear) sky.Children.Add(Parts.Draw(string.Concat(Enumerable.Range(0, N(3600)).Select(_ => S($"M{X():0.0},{Y(.6):0.0}h.1"))), Drops, 2.4));
  }
}
