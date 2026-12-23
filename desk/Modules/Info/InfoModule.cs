using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls;
namespace Desk;

/// <summary>Clima, cotações e máquina.</summary>
public class InfoModule : DeskModule {
  public override IEnumerable<Block> Blocks => [new WeatherBlock(), new QuotesBlock(), new MachineBlock()];
  public override IEnumerable<BarItem> BarItems => [new("machine", "Máquina", "system", MachineItem), new("dollar", "Dólar", "quotes", DollarItem)];
  public override IEnumerable<SettingsPage> Pages => [new InfoPage()];
  public override void Start() {
    InfoPage.Register(); Weather.Start(); Quotes.Start(); Machine.Start();
    RestView.Weather = () => { var p = WeatherPrefs.Now; return p.Location is { } c && Weather.Get(c, p.Unit) is { } f && DateTime.UtcNow - f.At < TimeSpan.FromHours(6) ? ($"{Math.Round(f.Temp, MidpointRounding.AwayFromZero) + 0:0}°", c.Title) : null; };
  }
  public override void Stop() { Weather.Stop(); Quotes.Stop(); Machine.Stop(); }

  /// <summary>Duas linhas de rótulo e número. A barra é refeita com frequência: assina ao entrar na tela e solta ao sair.</summary>
  static Btn Pair(string name, bool vertical, Action<TextBlock[]> fill, Action<Action> hook, Action<Action> unhook, Action open) {
    var t = Enumerable.Range(0, 4).Select(i => Kit.Text("", i % 2 == 0 ? 15 : 19, i % 2 == 0 ? Theme.Mut : null, i % 2 == 0 ? 400 : 450)).ToArray(); t[1].HorizontalAlignment = t[3].HorizontalAlignment = HorizontalAlignment.Right; var g = Kit.Tiles(2, 2, t); g.ColumnSpacing = 12; g.ColumnDefinitions[0].Width = g.ColumnDefinitions[1].Width = GridLength.Auto; g.VerticalAlignment = VerticalAlignment.Center;
    var b = new Btn { Height = 72, MinWidth = vertical ? 136 : 116, Padding = new(8, 0, 8, 0), CornerRadius = new(14), Content = g }; AutomationProperties.SetName(b, name); void Paint() => fill(t); b.Loaded += (_, _) => { hook(Paint); Paint(); }; b.Unloaded += (_, _) => unhook(Paint); return b.On(open);
  }
  static FrameworkElement MachineItem(bool vertical) { var me = new object();
    return Pair("Máquina", vertical, t => { var r = Machine.Now; t[0].Text = "CPU"; t[2].Text = "RAM"; void N(TextBlock x, double? v) { x.Text = v is { } a ? $"{a:0}%" : "–"; x.Foreground = v >= Machine.Limit ? Theme.Bad : Theme.Ink; } N(t[1], r?.Cpu); N(t[3], r?.Memory); }, p => { Machine.Changed += p; Machine.Watch(me, true); }, p => { Machine.Changed -= p; Machine.Watch(me, false); }, () => App.Main.OpenMenu("machine", "Máquina", MachineMenu)); }
  static FrameworkElement DollarItem(bool vertical) => Pair("Dólar", vertical, t => { var l = Quotes.List(QuotesPrefs.Now); if (l.Count == 0) { t[0].Text = Quotes.Error ?? "Buscando"; t[1].Text = t[2].Text = t[3].Text = ""; return; } for (int i = 0; i < 2; i++) { var q = i < l.Count ? l[i] : null; t[i * 2].Text = q?.Code ?? ""; t[i * 2 + 1].Text = q == null ? "" : (q.Currency != "BRL" ? Quotes.Symbol(q.Currency) + " " : "") + Quotes.Number(q.Value); } }, p => Quotes.Changed += p, p => Quotes.Changed -= p, () => App.Main.OpenMenu("dollar", "Cotações", QuotesMenu));
  static UIElement MachineMenu() {
    var m = new Meters { Height = 380 }; var l = new ProgramList { Height = 330 }; m.Build(340, 380); l.Fit(340, 330); var s = Kit.Pile(16, m, l, Kit.Group(Kit.Item("Ajustar avisos", "gear", () => App.Main.OpenSettings("system")))); void Paint() { m.Update(); l.Update(); }
    s.Loaded += (_, _) => { Machine.Changed += Paint; Machine.Watch(s, true, true); }; s.Unloaded += (_, _) => { Machine.Changed -= Paint; Machine.Watch(s, false); }; return s;
  }
  static UIElement QuotesMenu() { var s = Kit.Pile(10); foreach (var q in Quotes.List(QuotesPrefs.Now)) s.Children.Add(QuotesBlock.Row(q, 342, 72)); s.Children.Add(Kit.Note(Quotes.At == default ? Quotes.Error ?? "Buscando cotações" : $"{(Quotes.Error is { } e ? e + ". Dados" : "Dados")} das {Quotes.At.ToLocalTime():HH:mm}")); s.Children.Add(Kit.Group(Kit.Item("Ajustar cotações", "gear", () => App.Main.OpenSettings("weather")))); return s; }
}
