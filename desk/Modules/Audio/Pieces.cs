using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Markup; using Microsoft.UI.Xaml.Media;
namespace Desk;

/// <summary>Peças de som que se atualizam sozinhas enquanto estão na tela.</summary>
static class Pieces {
  static AudioEngine A => AudioEngine.I;
  /// <summary>Chama refresh ao aparecer e a cada mudança do som, sem deixar a peça presa depois de sair da tela.</summary>
  public static T Bind<T>(T e, Action refresh) where T : FrameworkElement {
    var on = false; e.Loaded += (_, _) => { if (!on) { on = true; A.Changed += refresh; Hub.Sounds.Changed += refresh; } refresh(); };
    e.Unloaded += (_, _) => { if (!on || e.IsLoaded) return; on = false; A.Changed -= refresh; Hub.Sounds.Changed -= refresh; }; return e;
  }
  /// <summary>Conteúdo que só é refeito quando sig muda, e nunca no meio de um arraste.</summary>
  public static Border Live(Func<string> sig, Func<UIElement?> build) {
    var b = new Border(); string? was = null; void Go() { var s = sig(); if (s == was || TestDriver.Find<Fader>(b).Any(f => f.Dragging)) return; was = s; b.Child = build(); b.Visibility = b.Child == null ? Visibility.Collapsed : Visibility.Visible; } Go(); return Bind(b, Go);
  }
  static FrameworkElement Speaker(bool muted, Brush ink) { if (!muted) return Kit.Icon("speaker", 24, ink); var p = new Microsoft.UI.Xaml.Shapes.Path { Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), "M4,9v6h4l5,4V5L8,9zM16.5,9.5l5,5M21.5,9.5l-5,5"), Stroke = ink, StrokeThickness = 1.7, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; var c = new Canvas { Width = 24, Height = 24 }; c.Children.Add(p); return new Viewbox { Width = 24, Height = 24, Child = c, IsHitTestVisible = false }; }
  /// <summary>Volume ao vivo. labelWidth 0 põe o nome em cima do controle. value null: sem aparelho.</summary>
  public static Grid Volume(string label, string? sub, double labelWidth, Func<double?> value, Action<double> set, Func<bool>? muted = null, Action<bool>? mute = null) {
    var n = Kit.Text("", 17, null, 500); n.HorizontalAlignment = HorizontalAlignment.Right; n.MinWidth = 44; n.TextAlignment = TextAlignment.Right; var f = new Fader("Volume: " + label, value() ?? 0); var hold = DateTime.MinValue; void Num(double v) => n.Text = muted?.Invoke() == true ? "mudo" : value() == null ? "" : $"{v * 100:0}"; f.Changed += v => { Num(v); set(v); }; f.Committed += _ => hold = DateTime.Now.AddMilliseconds(600);
    var name = Kit.Stack(Kit.Text(label, 17, null, 500)); if (sub != null) name.Children.Add(Kit.Text(sub, 15, Theme.Mut)); name.VerticalAlignment = VerticalAlignment.Center; Btn? m = null; if (mute != null) m = Kit.IconButton("speaker", "Mutar " + label, () => mute(!(muted?.Invoke() ?? false)), 56);
    Grid g; if (labelWidth > 0) { g = m == null ? Kit.Cols($"{labelWidth},*,44", 14, name, f, n) : Kit.Cols($"{labelWidth},*,44,56", 14, name, f, n, m); g.MinHeight = 64; }
    else { var top = Kit.Cols("*,auto", 10, name, n); var low = m == null ? Kit.Cols("*", 0, f) : Kit.Cols("*,56", 12, f, m); g = Kit.Rows("auto,auto", 0, top, low); }
    void Go() { var v = value(); var off = muted?.Invoke() ?? false; f.IsHitTestVisible = v != null; f.Opacity = v == null || off ? .45 : 1; if (!f.Dragging && DateTime.Now > hold) { f.Value = v ?? 0; Num(v ?? 0); } if (m != null) { m.Background = off ? Theme.Brush("d93a35") : Theme.Fill; m.Content = Speaker(off, off ? Theme.Brush("ffffff") : Theme.Ink); AutomationProperties.SetName(m, (off ? "Abrir som de " : "Mutar ") + label); } }
    Go(); return Bind(g, Go);
  }
  public static Grid OutVolume(double w, string? sub = null) => Volume("Saída", sub, w, () => A.Set.Out?.Volume, v => { if (A.Set.Out is { } o) A.SetVolume(o.Id, v); }, () => A.Set.Out?.Muted == true, on => { if (A.Set.Out is { } o) A.SetMute(o.Id, on); });
  public static Grid MicVolume(double w, string? sub = null) => Volume("Microfone", sub, w, () => A.Set.Mic?.Volume, v => { if (A.Set.Mic is { } o) A.SetVolume(o.Id, Math.Max(.01, v)); });
  public static Grid SoundsVolume(double w, string label, string? sub = null) => Volume(label, sub, w, () => Hub.Sounds.Volume, v => Hub.Sounds.SetVolumes(v, Hub.Sounds.MonitorVolume));
  public static Grid MonitorVolume(double w, string label, string? sub = null) => Volume(label, sub, w, () => Hub.Sounds.MonitorVolume, v => Hub.Sounds.SetVolumes(Hub.Sounds.Volume, v));
  /// <summary>Um controle por programa com som aberto.</summary>
  public static Border Programs(double w, bool sub) => Live(() => string.Join("|", Sonic.Visible(A.State).Select(a => a.Key + (sub ? a.Active : ""))), () => {
    var l = Sonic.Visible(A.State); if (l.Count == 0) return Kit.Note("Nenhum programa com som aberto."); AppSound? Of(string k) => A.State.Apps.FirstOrDefault(a => a.Key == k);
    return Kit.Pile(w > 0 ? 8 : 10, l.Select(a => (UIElement)Volume(a.Name, sub ? a.Active ? "Tocando" : "Em silêncio" : null, w, () => Of(a.Key)?.Volume, v => A.SetAppVolume(a.Key, v), () => Of(a.Key)?.Muted == true, on => A.SetAppMute(a.Key, on))).ToArray()); });
  /// <summary>Saídas físicas, uma por linha ou em colunas; depois de escolher chama done.</summary>
  public static Border OutputList(int cols, Action? done = null) => Live(() => string.Join("|", A.State.Outputs.Where(o => !o.Cable).Select(o => o.Id + o.Short + (o.Id == A.Set.Out?.Id))), () => { var l = A.State.Outputs.Where(o => !o.Cable).ToList(); return l.Count == 0 ? Kit.Note("Nenhuma saída de som encontrada.") : cols == 1 ? Kit.Group(l.Select(o => { var on = o.Id == A.Set.Out?.Id; var b = Kit.Item(o.Short, on ? "check" : "speaker", () => { if (o.Id != A.Set.Out?.Id) A.SetOutput(o); done?.Invoke(); }, "", on ? "Em uso" : null); if (on) b.Background = Theme.Hi; return (UIElement)b; }).ToArray()) : Kit.Tiles(cols, 10, l.Select(o => (UIElement)Kit.Chip(o.Short, o.Id == A.Set.Out?.Id, () => { if (o.Id != A.Set.Out?.Id) A.SetOutput(o); done?.Invoke(); }, o.Id == A.Set.Out?.Id ? "check" : "speaker")).ToArray()); });
  public static Border RouteSeg() => Live(() => A.Set.Route + (A.Set.CableIn != null) + Theme.Skin, () => Kit.Seg([("cable", "Voz + Sons"), ("direct", "Só a voz")], A.Set.Route, A.SetRoute, true));
  /// <summary>Gaveta da barra: saída, volumes, programas e Não perturbe.</summary>
  public static UIElement Drawer() => Kit.Pile(8, Kit.Label("Ouvir em"), OutputList(1), Kit.Label("Volumes"), OutVolume(0), MicVolume(0), SoundsVolume(0, "Sons na reunião"), MonitorVolume(0, "Sons no meu fone"), Kit.Label("Programas"), Programs(0, false), Dnd(true), Kit.Group(Kit.Item("Ajustes de áudio e voz", "gear", () => App.Main.OpenSettings("audio"))));
  public static Border Dnd(bool wide) => Live(() => $"{A.State.Dnd}{A.State.DndAvailable}", () => { var on = A.State.Dnd; if (wide) { var c = Kit.Chip("Não perturbe", on, () => A.SetDnd(!on), "moon"); c.IsEnabled = A.State.DndAvailable; return c; } var b = new Btn { Width = 64, Height = 64, Background = on ? Theme.Sel : Theme.Fill, Content = Kit.Icon("moon", 26, on ? Theme.SelInk : Theme.Ink), IsEnabled = A.State.DndAvailable }; AutomationProperties.SetName(b, on ? "Não perturbe ligado" : "Não perturbe desligado"); return b.On(() => A.SetDnd(!on)); });
}

/// <summary>Medidor de barrinhas. Tick redesenha; sobe na hora e desce devagar.</summary>
sealed class Vu : Grid {
  readonly Border[] bars; double level; int lit = -1; Brush? hue;
  public Vu(string name, int count = 32, double height = 28) { Height = height; ColumnSpacing = 5; AutomationProperties.SetName(this, name); bars = new Border[count]; for (int i = 0; i < count; i++) { ColumnDefinitions.Add(new()); bars[i] = new Border { CornerRadius = new(3), Background = Theme.Hi }; SetColumn(bars[i], i); Children.Add(bars[i]); } }
  public void Tick(double target, Brush? color = null) { level = target > level ? target : level * .8 + target * .2; if (level < .01) level = 0; var n = (int)Math.Round(level * bars.Length); color ??= Theme.Accent; if (n == lit && color == hue) return; lit = n; hue = color; for (int i = 0; i < bars.Length; i++) bars[i].Background = i < n ? color : Theme.Hi; }
}
