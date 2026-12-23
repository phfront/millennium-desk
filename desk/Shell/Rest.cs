using System.Globalization; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Media.Imaging;
namespace Desk;

/// <summary>Descanso: relógio grande sobre a paisagem. Qualquer toque volta.</summary>
public sealed class RestView : Btn {
  /// <summary>Texto do clima no descanso ("33°", "Florianópolis"). O módulo Weather preenche.</summary>
  public static Func<(string Temp, string City)?>? Weather;
  readonly TextBlock clock = Kit.Text("", 330, Theme.Brush("ffffff"), 250), date = Kit.Text("", 44, Theme.Brush("ffffff")), temp = Kit.Text("", 140, Theme.Brush("ffffff"), 250), city = Kit.Text("", 28, Theme.Brush("ffffff")), msg = Kit.Text("", 26, Theme.Brush("ffffff")); Image? img; DispatcherTimer? timer; public bool On { get; private set; }
  public RestView() { Visibility = Visibility.Collapsed; HorizontalAlignment = HorizontalAlignment.Stretch; VerticalAlignment = VerticalAlignment.Stretch; HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch; CornerRadius = new(0); Canvas.SetZIndex(this, 30); AutomationProperties.SetName(this, "Voltar ao painel"); On(Hide); }
  public void Show() {
    if (On) return; On = true; clock.CharacterSpacing = -45; img ??= new Image { Stretch = Stretch.UniformToFill, Source = new BitmapImage(new Uri(Paths.Asset("rest.jpg"))) }; if (Content == null) { var l = Kit.Stack(clock, date); l.Margin = new(90, 40, 0, 0); l.VerticalAlignment = VerticalAlignment.Top; l.HorizontalAlignment = HorizontalAlignment.Left; temp.HorizontalAlignment = city.HorizontalAlignment = HorizontalAlignment.Right; var r = Kit.Stack(temp, city); r.Margin = new(0, 80, 96, 0); r.HorizontalAlignment = HorizontalAlignment.Right; r.VerticalAlignment = VerticalAlignment.Top; var f = Kit.Cols("*,auto", 20, msg, Kit.Text("Toque para voltar", 26, Theme.Brush("ffffff"))); f.VerticalAlignment = VerticalAlignment.Bottom; f.Margin = new(96, 0, 96, 60); var g = new Grid { Background = Theme.Brush("04070f") }; foreach (var e in new UIElement[] { img, l, r, f }) g.Children.Add(e); Content = g; }
    Tick(); timer = Hub.Every(1, Tick); Visibility = Visibility.Visible;
  }
  void Tick() { var n = DateTime.Now; clock.Text = n.ToString("HH:mm"); date.Text = n.ToString("dddd, d 'de' MMMM", new CultureInfo("pt-BR")); msg.Text = Pulse.Top?.Title ?? "Tudo em dia"; var w = Weather?.Invoke(); temp.Text = w?.Temp ?? ""; city.Text = w?.City ?? ""; }
  public void Wake() { if (On) Hide(); }
  void Hide() { On = false; timer?.Stop(); Visibility = Visibility.Collapsed; App.Main.Touched(); }
}
/// <summary>Primeira abertura: o que veio do Desk 0.1 e as contas que faltam.</summary>
public sealed class FirstRun(MainWindow win) {
  public void Open() {
    var r = Importer.Last; var g = new Grid { Background = Theme.Back }; Canvas.SetZIndex(g, 40); void Go(Action? then = null) { win.Root.Children.Remove(g); then?.Invoke(); }
    var l = Kit.Stack(Kit.Text(r.Imported ? "Seu Desk veio junto" : "Bem-vindo ao Desk", 60, null, 600, true)); var p = Kit.Text(r.Imported ? "Copiei tudo do Desk atual. Ele continua instalado e do mesmo jeito." : r.Error != null ? "Não consegui copiar os dados do Desk atual. O detalhe está em Ajustes, Sistema." : "Tudo pronto para começar.", 21, Theme.Mut, 400, true); p.Margin = new(0, 24, 0, 34); l.Children.Add(p); var b = Kit.Button("Abrir o painel", () => Go(), "main"); b.Height = 80; b.HorizontalAlignment = HorizontalAlignment.Left; l.Children.Add(b); l.VerticalAlignment = VerticalAlignment.Center;
    Border Ok(string t, string s, bool f = false) => Kit.Row(t, s, f, Kit.Icon("check")); var list = Kit.Stack(); if (r.Imported) { list.Children.Add(Ok($"{r.Sounds} sons", "com cores, volumes e recortes", true)); list.Children.Add(Ok($"{r.Tasks} tarefas", "com tags e datas")); list.Children.Add(Ok($"{r.Scenes} cenas de áudio", "aparelhos, volumes e Não perturbe")); list.Children.Add(Ok("Clima, cotações e atalhos", $"cidades, moedas e {r.Shortcuts} atalhos")); }
    list.Children.Add(Kit.H2("Falta entrar nas contas")); list.Children.Add(Kit.Row("YouTube e Spotify", "Uma vez só. A senha vai direto para o site.", true, Kit.Button("Entrar", () => Go(() => Scenes.Go("cinema"))))); var box = new Border { CornerRadius = new(22), Background = Theme.Panel, BorderBrush = Theme.Edge, BorderThickness = new(1), Padding = new(32, 20, 32, 20), Child = list, VerticalAlignment = VerticalAlignment.Center };
    var c = Kit.Cols("560,*", 100, l, box); c.MaxWidth = 1560; c.Margin = new(40); g.Children.Add(c); win.Root.Children.Add(g);
  }
}
