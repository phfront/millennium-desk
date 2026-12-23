using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Windows.Foundation;
namespace Desk;

/// <summary>Ajustes: áreas à esquerda, controles no meio, painel vivo no canto e o detalhe abaixo dele.</summary>
public sealed class SettingsView : Grid {
  public static readonly (string Id, string Name, string Icon)[] Areas = [("look", "Aparência e barra", "look"), ("scenes", "Cenas", "blocks"), ("sounds", "Sons", "sounds"), ("audio", "Áudio e voz", "speaker"), ("media", "Vídeo e música", "film"), ("weather", "Clima e cotações", "sun"), ("shortcuts", "Atalhos", "bolt"), ("claude", "Claude e tarefas", "chat"), ("system", "Sistema", "gear")];
  readonly MainWindow win; readonly Border nav = Panel(), main = Panel(), side = Panel(), see = Panel(); readonly Btn cover = new(); SettingsPage? page; string area = ""; string Shown => area; ScrollViewer? ms, ss;
  static Border Panel() => new() { CornerRadius = new(22), Background = Theme.Panel, BorderBrush = Theme.Edge, BorderThickness = new(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
  public SettingsView(MainWindow w) { win = w; AutomationProperties.SetName(cover, "Voltar ao painel pela miniatura"); cover.On(win.CloseSettings); cover.HorizontalAlignment = HorizontalAlignment.Left; cover.VerticalAlignment = VerticalAlignment.Top; foreach (var e in new UIElement[] { nav, main, side, see, cover }) Children.Add(e); SizeChanged += (_, _) => Arrange(); Theme.Changed += () => { if (page != null) Draw(); }; Scenes.Entered += (_, _) => { if (page != null) Draw(); }; Scenes.Previewed += () => { if (page != null) Draw(); }; Scenes.Changed += () => { if (page != null) Draw(); }; Prefs.Changed += k => { if (page != null && k is "look") Hub.OnUi(Draw); }; }
  /// <summary>Onde o painel encolhido fica.</summary>
  public Rect Preview { get { var x = ColX; var w = Math.Max(200, win.W - x - 16); return new(x, 16, w, w * win.H / Math.Max(1, win.W)); } }
  double ColX => 292 + Math.Clamp(win.W * .4, 620, 1100) + 12;
  void Arrange() { if (win.W < 10) return; var p = Preview; var h = win.H; void At(FrameworkElement e, double x, double y, double w, double t) { e.Margin = new(x, y, 0, 0); e.Width = Math.Max(0, w); e.Height = Math.Max(0, t); } var hide = page?.HideScenePicker == true; see.Visibility = hide ? Visibility.Collapsed : Visibility.Visible; At(nav, 16, 16, 264, h - 32); At(main, 292, 16, p.X - 304, h - 32); At(cover, p.X, p.Y, p.Width, p.Height); At(see, p.X, p.Y + p.Height + 12, p.Width, 64); var y = p.Y + p.Height + (hide ? 12 : 88); At(side, p.X, y, p.Width, h - y - 16); }
  public void Open(string id) { if (Areas.All(a => a.Id != id)) id = "look"; page?.Closed(); area = id; page = Modules.Page(id); page.RedrawRequested = Draw; page.Opened(); ms = ss = null; Draw(); }
  public void Close() { page?.Closed(); page = null; }
  void Draw() {
    if (page == null) return; Hub.Voice.Changed -= Nav; Hub.Voice.Changed += Nav; Nav(); UIElement m, s;
    try { m = page.Main(); s = page.Side() ?? new Grid(); } catch (Exception e) { Log.Error("Ajustes", "A página falhou", e); m = Kit.Note("Esta página não abriu. O detalhe está em Sistema."); s = new Grid(); }
    double a = ms?.VerticalOffset ?? 0, b = ss?.VerticalOffset ?? 0; ms = Kit.Scroll(new Border { Child = m, Margin = new(32, 30, 32, 32) }); ss = Kit.Scroll(new Border { Child = s, Margin = new(30, 26, 30, 26) }); main.Child = ms; side.Child = ss; void Back(ScrollViewer v, double y) => v.Loaded += (_, _) => v.ChangeView(null, y, null, true); Back(ms, a); Back(ss, b);
    see.Padding = new(0); var many = Scenes.All.Count > 5; var pick = Kit.Seg(Scenes.All.Select(x => (x.Id, x.Name)), Scenes.Current.Id, Scenes.Preview, !many);
    see.Child = many ? new ScrollViewer { Content = pick, HorizontalScrollMode = ScrollMode.Enabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled } : pick; see.BorderThickness = new(0); see.CornerRadius = new(18); Arrange();
  }
  void Nav() {
    if (page == null) return; var top = Kit.Pile(2, Areas.Select(a => Item(a.Name, a.Icon, a.Id == Shown, () => Open(a.Id))).ToArray<UIElement>()); var muted = Hub.Voice.Muted; var v = Item(muted ? "Voz muda" : "Voz aberta", muted ? "micoff" : "mic", false, () => Hub.Voice.Toggle()); if (muted) v.Background = Theme.Brush("d93a35"); var back = Item("Voltar ao painel", "back", false, win.CloseSettings); back.Background = Theme.Fill;
    var g = Kit.Rows("*,auto,auto", 2, Kit.Scroll(top), v, back); nav.Child = g; nav.Padding = new(12);
  }
  static Btn Item(string name, string icon, bool on, Action a) { var k = on ? Theme.SelInk : Theme.Ink; var b = new Btn { Height = 72, CornerRadius = new(14), Padding = new(16, 0, 10, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Background = on ? Theme.Sel : Kit.Clear, Content = Kit.Line(14, Kit.Icon(icon, 26, k), Kit.Text(name, 17, k, on ? 600 : 500)) }; AutomationProperties.SetName(b, name); return b.On(a); }
}
