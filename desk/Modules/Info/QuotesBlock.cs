using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media;
namespace Desk;

/// <summary>Cotações: uma linha por moeda ou grupo; o que não couber entra no carrossel. Toque passa para as próximas.</summary>
sealed class QuotesBlock : Block {
  public override string Id => "quotes"; public override string Name => "Cotações"; public override string Icon => "chart"; public override string SettingsArea => "weather";
  double w = 392, h = 124; bool on; int turn; DispatcherTimer? spin; Btn root = null!; readonly Border body = new();
  protected override FrameworkElement Create() { root = Parts.Tap("Cotações", () => { if (Quotes.Error != null) Quotes.Retry(); else if (Carousel.Moves(Slots(), Room().Lines)) { turn++; Timer(); Paint(true); } }); root.Content = body; Quotes.Changed += () => { if (on) Paint(); }; Prefs.Changed += k => { if (k == "quotes") Hub.OnUi(() => { turn = 0; if (on) { Timer(); Paint(); } }); }; return root; }
  public override void Resize(double width, double height) { w = width; h = height; _ = View; if (on) { Timer(); Paint(); } }
  public override void Shown(bool visible) { on = visible; _ = View; Timer(); if (on) Paint(); }
  static List<List<Quote>> Slots() { var p = QuotesPrefs.Now; return Carousel.Slots(Quotes.List(p), q => p.Group(q.Code)); }
  /// <summary>Quantas linhas e colunas cabem e quanto cada linha mede.</summary>
  (int Lines, int Cols, double Row, double Pad) Room() { var n = Math.Max(1, Slots().Count); var pad = h < 150 ? 12 : 18; var free = h - 2 - 2 * pad - (Quotes.Error != null ? 24 : 0); var cols = w >= 760 && n > Math.Max(1, (int)(free / 64)) ? 2 : 1; var min = h < 200 ? 38 : 60; var rows = Math.Clamp((int)(free / min), 1, (n + cols - 1) / cols); return (rows * cols, cols, Math.Min(free / rows, 112), pad); }
  void Timer() { var p = QuotesPrefs.Now; Parts.Restart(ref spin, on, p.CarouselSeconds, () => { if (Carousel.Moves(Slots(), Room().Lines)) { turn++; Paint(true); } }); }
  void Paint(bool fade = false) {
    var slots = Slots(); if (slots.Count == 0) { body.Child = Kit.Pile(4, Kit.Text(Quotes.Error ?? "Buscando cotações", 19, null, 600).At(HorizontalAlignment.Center), Kit.Text(Quotes.Error != null ? "Tento de novo em 1 min" : "", 16, Theme.Mut).At(HorizontalAlignment.Center)).At(HorizontalAlignment.Center); return; }
    var (lines, cols, row, pad) = Room(); body.Padding = new(w < 330 ? 18 : 24, pad, w < 330 ? 18 : 24, pad); var each = (w - 50 - (cols - 1) * 48) / cols; var tiles = Kit.Tiles(cols, 0, Carousel.Visible(slots, lines, turn).Select(q => (UIElement)Row(q, each, row)).ToArray()); tiles.ColumnSpacing = 48; tiles.VerticalAlignment = VerticalAlignment.Center;
    body.Child = Quotes.Error is { } e ? Kit.Rows("*,auto", 4, tiles, Kit.Text($"{e}. Dados das {Quotes.At.ToLocalTime():HH:mm}", 15, Theme.Mut)) : tiles; if (fade) Parts.Fade(body);
  }
  /// <summary>Variação do dia: a seta leva a cor, o número fica na cor de texto.</summary>
  public static FrameworkElement Change(double v, double size) { var up = v > .004; var down = v < -.004; var n = Kit.Text((down ? "−" : up ? "+" : "") + Quotes.Percent(v), size, Theme.Mut); return up || down ? Kit.Line(5, Kit.Icon(up ? "up" : "down", 14, up ? Theme.Ok : Theme.Bad, 3), n) : n; }
  public static FrameworkElement Row(Quote q, double wide, double height) {
    var big = height >= 56; var sym = q.Currency != "BRL" || big ? Quotes.Symbol(q.Currency) + " " : ""; var value = Kit.Text(sym + Quotes.Number(q.Value), big ? 26 : 28, null, 400); var second = q.Second is { } s ? Kit.Text($"{Quotes.Symbol(s.Currency)} {Quotes.Number(s.Value)}", big ? 15 : 16, Theme.Mut) : null; Grid g;
    if (!big) { var mid = second != null && wide > 300 ? Kit.Line(12, value, second) : (FrameworkElement)value; g = Kit.Cols("60,*,auto", 10, Kit.Text(q.Code, 17), mid, Change(q.Change, 16)); }
    else {
      var name = Kit.Stack(Kit.Text(q.Code, 19, null, 600), Kit.Text(q.Name, 15, Theme.Mut)); var price = Kit.Stack(value.At(HorizontalAlignment.Right)); price.MinWidth = wide < 420 ? 140 : 190; var low = Kit.Line(10); if (second != null) low.Children.Add(second); low.Children.Add(Change(q.Change, 15)); low.HorizontalAlignment = HorizontalAlignment.Right; price.Children.Add(low); name.VerticalAlignment = price.VerticalAlignment = VerticalAlignment.Center;
      var past = wide >= 300 ? Quotes.Series(q) : []; if (past.Count > 2) { var line = new Spark { Height = Math.Min(56, height - 16) }; line.Fit(past.Select(d => d.Bid).ToList()); AutomationProperties.SetName(line, $"Últimos {past.Count} dias"); g = Kit.Cols(wide < 420 ? "84,*,auto" : "130,*,auto", 16, name, line, price); } else g = Kit.Cols("*,auto", 16, name, price);
    }
    g.Height = height; return g;
  }
}
