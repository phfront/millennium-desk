using System.Globalization; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls;
namespace Desk;

/// <summary>Barra embaixo ou na lateral: relógio, cenas, aviso, até três itens, voz e menu.</summary>
public sealed class Bar : Grid {
  readonly Border box = new() { CornerRadius = new(22), Background = Theme.Panel, BorderBrush = Theme.Edge, BorderThickness = new(1) }; readonly Btn tab;
  TextBlock clock = new(), date = new(); Btn voice = new(); Border pulse = new(); string pos = "bottom"; MainWindow? win; bool peek; DateTime peekUntil;
  bool Vertical => pos != "bottom"; static readonly CultureInfo Br = new("pt-BR");
  public Bar() {
    tab = Kit.IconButton("up", "Mostrar a barra", () => { peek = true; peekUntil = DateTime.Now.AddSeconds(7); win?.Relayout(true); }); tab.Background = Theme.Brush("000000", .62); tab.Visibility = Visibility.Collapsed; Children.Add(tab); Children.Add(box); TranslationTransition = null; box.TranslationTransition = new() { Duration = TimeSpan.FromMilliseconds(400) };
    Pulse.Changed += PaintPulse; Theme.Changed += Refresh; Hub.Every(1, Tick); Prefs.Changed += k => { if (k == "media") Hub.OnUi(Refresh); };
  }
  bool hooked;
  /// <summary>No Cinema a barra some e volta pela aba, com aviso urgente ou com menu aberto.</summary>
  public bool Showing => Scenes.Current.Id != "cinema" || peek || win?.MenuOpen == true || win?.InSettings == true || Pulse.Top is { Priority: >= 100 };
  public void Layout(MainWindow w) {
    win = w; if (!hooked) { hooked = true; Hub.Voice.Changed += PaintVoice; } if (Scenes.Current.Id != "cinema") peek = false; pos = Prefs.Get<LookPrefs>("look").Bar; box.Margin = new(16);
    box.HorizontalAlignment = pos == "left" ? HorizontalAlignment.Left : pos == "right" ? HorizontalAlignment.Right : HorizontalAlignment.Stretch; box.VerticalAlignment = Vertical ? VerticalAlignment.Stretch : VerticalAlignment.Bottom; box.Width = Vertical ? 160 : double.NaN; box.Height = Vertical ? double.NaN : 92;
    box.Translation = Showing ? new(0, 0, 0) : pos == "left" ? new(-200, 0, 0) : pos == "right" ? new(200, 0, 0) : new(0, 130, 0); box.IsHitTestVisible = Showing;
    tab.Visibility = Showing ? Visibility.Collapsed : Visibility.Visible; tab.Width = Vertical ? 64 : 200; tab.Height = Vertical ? 200 : 64; tab.HorizontalAlignment = pos == "left" ? HorizontalAlignment.Left : pos == "right" ? HorizontalAlignment.Right : HorizontalAlignment.Center; tab.VerticalAlignment = Vertical ? VerticalAlignment.Center : VerticalAlignment.Bottom; tab.CornerRadius = pos == "left" ? new(0, 16, 16, 0) : pos == "right" ? new(16, 0, 0, 16) : new(16, 16, 0, 0); tab.Content = Kit.Icon(pos == "left" ? "right" : pos == "right" ? "left" : "up", 26, Theme.Brush("ffffff")); Refresh();
  }
  void Tick() { var n = DateTime.Now; clock.Text = n.ToString("HH:mm"); date.Text = n.ToString(Vertical ? "ddd, d MMM" : "ddd, d\nMMMM", Br).Replace(".", ""); if (peek && n > peekUntil && win is { MenuOpen: false, InSettings: false }) { peek = false; win.Relayout(true); } }
  public void Refresh() {
    if (win == null) return; var v = Vertical; var parts = new List<UIElement>(); var spec = new List<string>(); void Add(UIElement e, string size = "auto") { parts.Add(e); spec.Add(size); }
    clock = Kit.Text("", 44, null, 350); clock.FontFamily = Kit.Disp; date = Kit.Text("", 15, Theme.Mut); date.TextAlignment = v ? TextAlignment.Center : TextAlignment.Left;
    if (v) { clock.HorizontalAlignment = date.HorizontalAlignment = HorizontalAlignment.Center; var c = Kit.Stack(clock, date); c.Margin = new(0, 12, 0, 10); Add(c); } else { var c = Kit.Line(14, clock, date); c.Margin = new(20, 0, 14, 0); Add(c); }
    var scenes = Scenes.All.Select(s => { var on = s.Id == Scenes.Current.Id; var ink = on ? Theme.SelInk : Theme.Mut; var t = Kit.Text(s.Name, 15, ink, on ? 600 : 500); t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = v ? 68 : 90; var ic = Kit.Icon(s.Icon, 25, ink); var b = new Btn { Width = v ? 70 : double.NaN, MinWidth = v ? 0 : 84, Height = 72, Padding = new(v ? 0 : 6, 0, v ? 0 : 6, 0), CornerRadius = new(14), Background = on ? Theme.Sel : Kit.Clear, Content = Kit.Pile(4, ic, t) }; AutomationProperties.SetName(b, s.Name); return (UIElement)b.On(() => Scenes.Go(s.Id)); }).ToArray();
    if (v) { var g = Kit.Tiles(2, 2, scenes); g.HorizontalAlignment = HorizontalAlignment.Center; Add(g); } else Add(Kit.Line(2, scenes));
    pulse = new Border { Padding = new(v ? 8 : 18, 8, v ? 8 : 18, 8) }; Add(pulse, "*");
    var here = SceneHost.Split(Scenes.Current.Layout, win.Area).Where(l => !(l.Leaf.Ids().Contains("media") && l.R.Width < 600)).SelectMany(l => l.Leaf.Ids()).ToHashSet(); // vídeo pequeno não dispensa os controles na barra
    var look = Prefs.Get<LookPrefs>("look");
    foreach (var i in look.Items.Select(Modules.BarItem).OfType<BarItem>().Where(i => i.CoveredBy == null || !here.Contains(i.CoveredBy)).Take(3)) try { Add(Part(i.Build(v))); } catch (Exception e) { Log.Error("Barra", i.Name, e); }
    if (here.Contains("media")) Add(Part(MediaModule.BarButton(v))); // o vídeo grande fica limpo: app, voltar e recarregar moram aqui
    voice = new Btn { CornerRadius = new(0), Width = v ? double.NaN : 118, Height = v ? 84 : double.NaN, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }; voice.On(() => Hub.Voice.Toggle()); Kit.OnHold(voice, () => win.OpenSettings("audio")); PaintVoice(); Add(voice);
    var menu = Kit.IconButton("menu", "Menu", () => win.OpenMenu("menu", "Menu", Menu), 72, win.MenuId == "menu"); menu.HorizontalAlignment = HorizontalAlignment.Center; menu.Margin = new(v ? 0 : 4, 0, v ? 0 : 8, v ? 6 : 0); Add(menu);
    var body = v ? Kit.Rows(string.Join(",", spec), 0, parts.ToArray()) : Kit.Cols(string.Join(",", spec), 0, parts.ToArray()); box.Child = new Border { CornerRadius = new(21), Child = body }; Tick(); PaintPulse();
  }
  Border Part(FrameworkElement e) { e.VerticalAlignment = VerticalAlignment.Center; return new Border { BorderBrush = Theme.Edge, BorderThickness = Vertical ? new(0, 1, 0, 0) : new(1, 0, 0, 0), Margin = Vertical ? new(10, 0, 10, 0) : new(0), Padding = Vertical ? new(0, 6, 0, 6) : new(10, 0, 10, 0), Child = e }; }
  void PaintVoice() { var m = Hub.Voice.Muted; var k = m ? Theme.Brush("ffffff") : Theme.Ink; voice.Background = m ? Theme.Brush("d93a35") : Kit.Clear; voice.Opacity = Hub.Voice.Available ? 1 : .5; var t = Kit.Text(m ? "Voz muda" : "Voz aberta", 15, k, 600); voice.Content = Kit.Pile(6, Kit.Icon(m ? "micoff" : "mic", 28, k), t); AutomationProperties.SetName(voice, m ? "Voz muda" : "Voz aberta"); }
  void PaintPulse() {
    var showing = box.IsHitTestVisible; if (win != null && showing != Showing) { win.Relayout(true); return; }
    var m = Pulse.Top; if (m == null) { var t0 = Kit.Text("Tudo em dia", 17, Theme.Mut); t0.HorizontalAlignment = HorizontalAlignment.Center; pulse.Child = t0; return; }
    var t = Kit.Stack(Kit.Text(m.Title, 17, null, 600, Vertical)); if (m.Sub != "") t.Children.Add(Kit.Text(m.Sub, 15, Theme.Mut, 400, Vertical)); t.VerticalAlignment = VerticalAlignment.Center; if (Vertical) foreach (var x in t.Children.OfType<TextBlock>()) x.TextAlignment = TextAlignment.Center;
    if (m.Button == null) { t.HorizontalAlignment = HorizontalAlignment.Center; pulse.Child = t; return; }
    var b = Kit.Button(m.Button, () => m.Act?.Invoke()); b.Background = Theme.Brush("ffb648"); ((TextBlock)b.Content).Foreground = Theme.Brush("2a1a00"); if (Vertical) { b.Padding = new(8, 0, 8, 0); b.Width = 140; var bt = (TextBlock)b.Content; bt.TextWrapping = TextWrapping.Wrap; bt.TextAlignment = TextAlignment.Center; bt.LineHeight = 21; }
    if (m.Dismiss != null) { var x = Kit.IconButton("x", "Dispensar o aviso", m.Dismiss, 64, false); if (Vertical) { x.HorizontalAlignment = HorizontalAlignment.Center; var q = Kit.Pile(6, t, b, x); q.VerticalAlignment = VerticalAlignment.Center; pulse.Child = q; } else { var q = Kit.Cols("auto,auto,auto", 12, t, b, x); q.HorizontalAlignment = HorizontalAlignment.Center; pulse.Child = q; } return; }
    if (Vertical) { var p = Kit.Pile(10, t, b); p.VerticalAlignment = VerticalAlignment.Center; pulse.Child = p; } else { var p = Kit.Cols("auto,auto", 18, t, b); p.HorizontalAlignment = HorizontalAlignment.Center; pulse.Child = p; }
  }
  UIElement Menu() { var w = win!; var look = Prefs.Get<LookPrefs>("look");
    return Kit.Pile(10, Kit.Group(Kit.Item("Ajustes", "gear", () => w.OpenSettings()), Kit.Item("Arrumar os blocos", "blocks", w.OpenArrange), Kit.Item("Descansar a tela", "moon", () => { w.CloseMenu(); w.Rest(); }), Kit.Item(look.Fullscreen ? "Sair da tela cheia" : "Usar a tela cheia", "expand", () => { w.CloseMenu(); Prefs.Edit<LookPrefs>("look", "Janela mudou", l => l.Fullscreen = !l.Fullscreen); })),
      Kit.Label("Lugar da barra"), Kit.Seg([("left", "Esquerda"), ("bottom", "Embaixo"), ("right", "Direita")], look.Bar, p => { w.CloseMenu(); Prefs.Edit<LookPrefs>("look", "Barra mudou de lugar", l => l.Bar = p); }, true),
      Kit.Label("Visual"), Kit.Seg([("ambiente", "Ambiente"), ("grafite", "Grafite"), ("claro", "Claro")], look.Skin, p => { w.CloseMenu(); Prefs.Edit<LookPrefs>("look", "Visual trocado", l => l.Skin = p); }, true)); }
}
