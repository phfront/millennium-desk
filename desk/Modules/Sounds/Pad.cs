using System.Globalization; using System.Numerics; using Microsoft.UI.Input; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Hosting; using Microsoft.UI.Xaml.Input; using Microsoft.UI.Xaml.Markup; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Shapes; using Path = Microsoft.UI.Xaml.Shapes.Path;
namespace Desk;

/// <summary>
/// Toque, segurar e arrastar num botão, sem acordar o "segurar" do bloco inteiro (SceneHost).
/// Kit.Claim: quem está mais dentro fica com o toque, e o contorno do bloco não conta o tempo dele.
/// </summary>
sealed class SoundPress {
  readonly Btn b; readonly DispatcherTimer timer = new(); Pointer? finger; Windows.Foundation.Point from; bool down, held, dead, drag; long upAt;
  public Action? Down, Tap, Hold, Dropped, DragCanceled; public Action<PointerRoutedEventArgs>? DragStart, DragMove; /// <summary>Começou (true) ou desistiu (false) de segurar.</summary>
  public Action<bool>? Holding; public Func<int> HoldMs = () => 450; /// <summary>O mouse arrasta sem precisar segurar.</summary>
  public bool MouseDrags;
  public SoundPress(Btn b) {
    this.b = b; timer.Tick += (_, _) => { timer.Stop(); if (!down || dead) return; held = true; Kit.Mark(b); b.CancelDirectManipulations(); if (finger != null && DragStart != null) b.CapturePointer(finger); Hold?.Invoke(); };
    void On(RoutedEvent e, Action<PointerRoutedEventArgs> a) => b.AddHandler(e, new PointerEventHandler((_, x) => a(x)), true);
    On(UIElement.PointerPressedEvent, x => {
      if (x.GetCurrentPoint(b).Properties.IsRightButtonPressed || down) return; Kit.Claim(x); down = true; held = dead = drag = false; finger = x.Pointer; from = x.GetCurrentPoint(null).Position; Down?.Invoke();
      if (Hold != null) { timer.Interval = TimeSpan.FromMilliseconds(HoldMs()); timer.Start(); Holding?.Invoke(true); }
    });
    On(UIElement.PointerMovedEvent, x => {
      if (!down || dead) return; if (drag) { DragMove?.Invoke(x); return; } var q = x.GetCurrentPoint(null).Position; if (Math.Abs(q.X - from.X) + Math.Abs(q.Y - from.Y) <= 10) return;
      if (DragStart != null && (held || MouseDrags && x.Pointer.PointerDeviceType == PointerDeviceType.Mouse)) { drag = held = true; timer.Stop(); b.CapturePointer(x.Pointer); DragStart(x); } else if (!held) Kill();
    });
    On(UIElement.PointerReleasedEvent, _ => { if (!down) return; var tap = !held && !dead; if (drag) Dropped?.Invoke(); End(); if (tap) { Kit.Mark(b); Safe(Tap); } }); On(UIElement.PointerExitedEvent, x => { var q = x.GetCurrentPoint(b).Position; if (down && !held && (q.X < 0 || q.Y < 0 || q.X > b.ActualWidth || q.Y > b.ActualHeight)) Kill(); }); On(UIElement.PointerCanceledEvent, _ => Lost()); On(UIElement.PointerCaptureLostEvent, _ => { if (held) Lost(); });
    b.RightTapped += (_, x) => { x.Handled = true; if (x.PointerDeviceType == PointerDeviceType.Mouse && !down) { Kit.Mark(b); Safe(Hold); } };
    b.On(() => { if (!down && Environment.TickCount64 - upAt > 60) Tap?.Invoke(); }); // teclado e leitor de tela; o dedo já foi tratado acima
  }
  static void Safe(Action? a) { try { a?.Invoke(); } catch (Exception e) { Log.Error("Sons", e.Message, e); Toast.Show("Algo deu errado. Veja em Ajustes, Sistema."); } }
  void Kill() { dead = true; timer.Stop(); b.Scale = Vector3.One; Holding?.Invoke(false); }
  void Lost() { if (!down) return; if (drag) DragCanceled?.Invoke(); End(); }
  void End() { var h = !held && !dead; down = drag = false; timer.Stop(); upAt = Environment.TickCount64; b.Scale = Vector3.One; if (h) Holding?.Invoke(false); }
}

enum PadStyle { Strip, Tall, Mini }

/// <summary>Um som: cartaz com o nome em degradê e a onda; tocando, a cor enche o botão da esquerda para a direita.</summary>
sealed class SoundTile : Btn {
  static readonly Dictionary<string, double> widths = new(); static readonly CultureInfo Pt = new("pt-BR"); public SoundItem SoundItem { get; private set; } public SoundPress Press { get; }
  readonly Grid root = new(); Grid? fill; PadStyle style; double w, h; bool selected, dim, playing;
  public SoundTile(SoundItem s) { SoundItem = s; Content = root; HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch; BorderThickness = new(1); OpacityTransition = new(); Press = new(this); }
  static double WordAt100(string word) { if (widths.TryGetValue(word, out var x)) return x; var t = new TextBlock { Text = word, FontFamily = Kit.Anton, FontSize = 100, FontWeight = Microsoft.UI.Text.FontWeights.Normal }; t.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); return widths[word] = t.DesiredSize.Width; }
  static string[] Words(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(p => System.Text.RegularExpressions.Regex.Split(p, "(?<=-)")).Where(p => p != "").ToArray();
  /// <summary>Palavra que nem a 15 px cabe na largura: parte ao meio com hífen, para não sobrar uma letra sozinha na linha.</summary>
  static string Split(string text, double w) { bool Fits(string x) => WordAt100(x) * .15 <= w || x.Length < 4; IEnumerable<string> Cut(string x) => Fits(x) ? [x] : Cut(x[..((x.Length + 1) / 2)] + "-").Concat(Cut(x[((x.Length + 1) / 2)..])); return string.Join(' ', text.Split(' ').SelectMany(p => { var parts = Words(p); return parts.All(Fits) ? [p] : parts.SelectMany(Cut); })); }
  /// <summary>Maior letra em que o nome cabe sem partir palavra; o piso é 15 px.</summary>
  static (double Size, int Lines) Fit(string text, double w, double h, double max) {
    var ws = Words(text).Select(WordAt100).ToArray(); var space = WordAt100("A A") - WordAt100("AA"); int Lines(double s) { int n = 1; double x = 0; foreach (var v in ws) { var y = v * s / 100; if (x > 0 && x + space * s / 100 + y > w) { n++; x = 0; } n += (int)Math.Max(0, Math.Ceiling(y / w) - 1); x += (x > 0 ? space * s / 100 : 0) + y; } return n; }
    for (var s = Math.Floor(max); s > 15; s--) { var n = Lines(s); if (ws.All(v => v * s / 100 <= w) && n * s * 1.16 <= h) return (s, n); } return (15, Lines(15));
  }
  public void Set(SoundItem s, PadStyle st, double width, double height, bool sel, bool dimmed) {
    var same = SoundItem == s && style == st && w == width && h == height && selected == sel && root.Children.Count > 0; SoundItem = s; style = st; w = width; h = height; selected = sel; Width = w; Height = h; CornerRadius = new(st == PadStyle.Mini ? 12 : 14); AutomationProperties.SetName(this, s.Name);
    if (dim != dimmed) { dim = dimmed; Dim(); } if (!same) Paint(); else Sync();
  }
  void Dim() => Opacity = dim && !playing ? .72 : 1;
  public void Paint() { root.Children.Clear(); fill = null; Background = selected ? Theme.Gradient(SoundItem.Color, SoundItem.Color2) : style == PadStyle.Mini ? Theme.Fill : Theme.Panel; BorderBrush = style == PadStyle.Mini ? Kit.Clear : Theme.Edge; root.Children.Add(Face(selected ? Theme.Brush(SoundColors.Ink(SoundItem.Color, SoundItem.Color2)) : null)); playing = false; Sync(); }
  /// <summary>Nome e onda. ink null: nas cores do som.</summary>
  Grid Face(Brush? ink) {
    var s = SoundItem; string a = SoundColors.Readable(s.Color, Theme.Light), b = SoundColors.Readable(s.Color2, Theme.Light); var pad = w < 90 ? 5 : style == PadStyle.Mini ? 7 : 12; double iw = Math.Max(10, w - 2 - pad * 2), ih = h - 2 - pad * 2; var text = Split(s.Name.ToUpper(Pt), iw - 1);
    var (size, _) = Fit(text, iw - 1, ih, style switch { PadStyle.Mini => 17, PadStyle.Strip => Math.Clamp(w / 5.6, 16, 24), _ => Math.Clamp(Math.Min(w / 5.2, h * .34), 17, 48) }); var center = style == PadStyle.Strip;
    var t = new TextBlock { Text = text, FontFamily = Kit.Anton, FontWeight = Microsoft.UI.Text.FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = size, LineHeight = size * 1.16, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextWrapping = TextWrapping.Wrap, MaxLines = Math.Max(1, (int)(ih / (size * 1.16))), Foreground = ink ?? (Theme.Light ? Theme.Brush(a) : Theme.Gradient(a, b)), VerticalAlignment = center ? VerticalAlignment.Center : VerticalAlignment.Bottom, HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left, TextAlignment = center ? TextAlignment.Center : TextAlignment.Left };
    var g = new Grid { Padding = new(pad), IsHitTestVisible = false }; t.Measure(new(iw, double.PositiveInfinity)); var free = ih - t.DesiredSize.Height; if (style == PadStyle.Tall && free >= 24) { var p = WavePath(s, iw, Math.Min(free - 6, ih * .32), ink ?? Theme.Brush(a)); p.Opacity = ink != null || Theme.Light ? .7 : .42; g.Children.Add(p); } g.Children.Add(t); return g;
  }
  static Path WavePath(SoundItem s, double w, double h, Brush ink) { var n = Math.Clamp((int)(w / 4), 8, 40); var wave = SoundWaves.Get(s.File); return Draw(wave == null ? Enumerable.Repeat(.08, n).ToArray() : SoundWaves.Bars(wave, n, s.TrimStart, s.TrimEnd), w, h, ink); }
  /// <summary>Barras como um traço só: um objeto por onda.</summary>
  public static Path Draw(double[] v, double w, double h, Brush ink) {
    var step = w / v.Length; var th = Math.Clamp(step * .55, 1.5, 4); var d = new System.Text.StringBuilder(); string F(double x) => x.ToString("0.##", CultureInfo.InvariantCulture); for (int i = 0; i < v.Length; i++) { var l = Math.Max(.5, v[i] * (h - th)) / 2; var x = F(step * (i + .5)); d.Append($"M{x},{F(h / 2 - l)}V{F(h / 2 + l)}"); }
    return new Path { Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), d.ToString()), Stroke = ink, StrokeThickness = th, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = w, Height = h, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
  }
  /// <summary>Acerta o botão com o que está tocando. O enchimento é do compositor: não gasta a thread da tela e não pula quando outro som começa.</summary>
  public void Sync() {
    var on = style != PadStyle.Mini && SoundPlayer.Now.IsPlaying(SoundItem.Id); if (on != playing) { playing = on; Dim(); AutomationProperties.SetItemStatus(this, on ? "tocando" : ""); if (!on) { Background = Theme.Panel; if (fill != null) root.Children.Remove(fill); fill = null; return; } } if (!on) return;
    var (at, length) = SoundPlayer.Now.Progress(SoundItem.Id); if (length <= 0 && SoundWaves.Get(SoundItem.File) is { } wv) length = (SoundItem.TrimEnd ?? wv.Duration) - SoundItem.TrimStart; double iw = w - 2, left = Math.Max(.02, length - at);
    if (fill == null) { Background = Theme.Brush(SoundItem.Color, .3); fill = Face(Theme.Brush(SoundColors.Ink(SoundItem.Color, SoundItem.Color2))); fill.Background = Theme.Gradient(SoundItem.Color, SoundItem.Color2); fill.CornerRadius = new(13); fill.Width = iw; fill.Height = h - 2; root.Children.Add(fill); } else if (Math.Abs(shown + (DateTime.Now - shownAt).TotalSeconds - at) < .15) return;
    shown = at; shownAt = DateTime.Now; var v = ElementCompositionPreview.GetElementVisual(fill); var c = v.Compositor; var clip = c.CreateInsetClip(); v.Clip = clip; if (length <= 0) return;
    var k = c.CreateScalarKeyFrameAnimation(); k.InsertKeyFrame(0, (float)(iw * (1 - Math.Clamp(at / length, .03, 1)))); k.InsertKeyFrame(1, 0, c.CreateLinearEasingFunction()); k.Duration = TimeSpan.FromSeconds(left); clip.StartAnimation("RightInset", k);
  }
  double shown; DateTime shownAt;
}

/// <summary>Grade de sons. Alvo nunca abaixo de 56 px: se não cabe, rola.</summary>
sealed class SoundPad : Grid {
  readonly ScrollViewer scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden }; readonly Canvas canvas = new(); readonly Dictionary<long, SoundTile> tiles = new(); readonly List<Btn> holes = new();
  readonly Border target = new() { BorderThickness = new(3), CornerRadius = new(14), BorderBrush = Theme.Sel, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; int cols, count; double tw, th, gap; int over = -1; Windows.Foundation.Point grab;
  public Action<SoundItem>? Tap, Hold, Down; public Action<int>? Empty; public Action<long, int>? Drop; public Action<bool>? Holding; public Action? DragBegan; public Func<int>? HoldMs; public bool MouseDrags;
  public SoundPad() { scroll.Content = canvas; Children.Add(scroll); canvas.HorizontalAlignment = HorizontalAlignment.Left; canvas.VerticalAlignment = VerticalAlignment.Top; Canvas.SetZIndex(target, 20); canvas.Children.Add(target); }
  /// <summary>Desenha e devolve a altura usada (importa no Mini, que cresce com as linhas).</summary>
  public double Show(SoundItem?[] cells, int columns, double w, double h, PadStyle style, long selected = 0, bool dim = false) {
    cols = Math.Max(1, columns); count = cells.Length; gap = style == PadStyle.Mini ? 6 : 8; var rows = (count + cols - 1) / cols; double minW = style switch { PadStyle.Strip => Math.Min(w, 104), PadStyle.Mini => 84, _ => 56 }; tw = (w - gap * (cols - 1)) / cols; if (tw < minW) tw = style == PadStyle.Tall ? 96 : minW; th = style == PadStyle.Mini ? 70 : (h - gap * (rows - 1)) / Math.Max(1, rows); if (th < 56) th = 84;
    double cw = tw * cols + gap * (cols - 1), ch = Math.Max(0, th * rows + gap * (rows - 1)); canvas.Width = cw; canvas.Height = ch; bool sx = cw > w + 1, sy = style != PadStyle.Mini && ch > h + 1; scroll.HorizontalScrollMode = sx ? ScrollMode.Enabled : ScrollMode.Disabled; scroll.VerticalScrollMode = sy ? ScrollMode.Enabled : ScrollMode.Disabled; scroll.Width = w; scroll.Height = style == PadStyle.Mini ? ch : h; Width = w; Height = scroll.Height;
    var keep = cells.OfType<SoundItem>().Select(s => s.Id).ToHashSet(); foreach (var id in tiles.Keys.Where(k => !keep.Contains(k)).ToArray()) { canvas.Children.Remove(tiles[id]); tiles.Remove(id); } int hole = 0;
    for (int i = 0; i < count; i++) {
      FrameworkElement e; if (cells[i] is { } s) { if (!tiles.TryGetValue(s.Id, out var t)) { tiles[s.Id] = t = New(s); canvas.Children.Add(t); } t.Set(s, style, tw, th, s.Id == selected, dim); e = t; }
      else { if (hole == holes.Count) { var n = holes.Count; var b = new Btn { CornerRadius = new(14), BorderThickness = new(1), BorderBrush = Theme.Edge, Content = Kit.Icon("plus", 22, Theme.Mut) }; b.On(() => Empty?.Invoke((int)b.Tag)); holes.Add(b); canvas.Children.Add(b); } var o = holes[hole++]; o.Tag = i; o.Width = tw; o.Height = th; o.Opacity = dim ? .3 : .7; o.Visibility = Visibility.Visible; AutomationProperties.SetName(o, $"Lugar {i + 1} vazio"); e = o; }
      var (x, y) = At(i); Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
    }
    for (int i = hole; i < holes.Count; i++) holes[i].Visibility = Visibility.Collapsed; return scroll.Height;
  }
  (double, double) At(int i) => (i % cols * (tw + gap), i / cols * (th + gap));
  public void Sync() { foreach (var t in tiles.Values) t.Sync(); } public void Repaint(string? file = null) { foreach (var t in tiles.Values) if (file == null || t.SoundItem.File == file) t.Paint(); }
  SoundTile New(SoundItem s) {
    var t = new SoundTile(s); var p = t.Press; p.MouseDrags = MouseDrags; if (HoldMs != null) p.HoldMs = HoldMs; p.Down = () => Down?.Invoke(t.SoundItem); p.Tap = () => Tap?.Invoke(t.SoundItem); p.Hold = () => Hold?.Invoke(t.SoundItem); p.Holding = on => Holding?.Invoke(on); if (Drop == null) return t;
    void Reset() { t.Translation = Vector3.Zero; Canvas.SetZIndex(t, 0); target.Visibility = Visibility.Collapsed; over = -1; }
    p.DragStart = x => { DragBegan?.Invoke(); grab = x.GetCurrentPoint(canvas).Position; Canvas.SetZIndex(t, 30); target.Width = tw; target.Height = th; }; p.DragCanceled = Reset; p.Dropped = () => { var to = over; Reset(); if (to >= 0) Drop(t.SoundItem.Id, to); };
    p.DragMove = x => { var q = x.GetCurrentPoint(canvas).Position; t.Translation = new((float)(q.X - grab.X), (float)(q.Y - grab.Y), 0); int cx = (int)Math.Floor(q.X / (tw + gap)), cy = (int)Math.Floor(q.Y / (th + gap)), i = cy * cols + cx; over = q.X >= 0 && q.Y >= 0 && cx < cols && i < count ? i : -1; target.Visibility = over >= 0 ? Visibility.Visible : Visibility.Collapsed; if (over >= 0) { var (l, u) = At(over); Canvas.SetLeft(target, l); Canvas.SetTop(target, u); }
      var v = x.GetCurrentPoint(scroll).Position; if (scroll.HorizontalScrollMode == ScrollMode.Enabled && (v.X < 40 || v.X > scroll.ActualWidth - 40)) scroll.ChangeView(scroll.HorizontalOffset + (v.X < 40 ? -30 : 30), null, null, true); if (scroll.VerticalScrollMode == ScrollMode.Enabled && (v.Y < 40 || v.Y > scroll.ActualHeight - 40)) scroll.ChangeView(null, scroll.VerticalOffset + (v.Y < 40 ? -30 : 30), null, true); };
    return t;
  }
}
