using System.Numerics; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media; using Windows.Foundation;
namespace Desk;

/// <summary>Arrumar os blocos de uma cena: arrastar troca, encosta numa borda divide, solta em "Juntar" vira aba; alças mudam o tamanho.</summary>
public sealed class ArrangeView : Grid {
  readonly MainWindow win; readonly string scene; Node tree; readonly Canvas board = new(); readonly Border foot = new() { Height = 92, Margin = new(16), CornerRadius = new(22), Background = Theme.Panel, BorderBrush = Theme.Edge, BorderThickness = new(1), VerticalAlignment = VerticalAlignment.Bottom }; readonly Border hint = new() { CornerRadius = new(22), BorderBrush = Theme.Sel, BorderThickness = new(4), Background = Theme.Hi, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
  public event Action? Closed;
  public ArrangeView(MainWindow w, string id) { win = w; scene = id; tree = Scenes.Find(id)!.Layout.Clone(); Background = Theme.Back; if (Theme.Skin == "ambiente") Children.Add(new Image { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(Paths.Asset("ambient.jpg"))) { DecodePixelWidth = 32 }, Stretch = Stretch.Fill, Opacity = .45 }); Children.Add(board); Children.Add(foot); Loaded += (_, _) => Paint(); SizeChanged += (_, _) => Paint(); }
  Rect Area => new(16, 16, Math.Max(50, ActualWidth - 32), Math.Max(50, ActualHeight - 136));
  static Node Map(Node n, Func<Node, Node?> f) { var r = f(n); if (r != null) return r; return n.IsSplit ? Node.Split(n.Dir!, n.Ratio, Map(n.A!, f), Map(n.B!, f)) : n; }
  static Node? Remove(Node n, string id) { if (!n.IsSplit) { var l = n.Ids().Where(x => x != id).ToList(); return l.Count == 0 ? null : l.Count == 1 ? Node.Leaf(l[0]) : new Node { Stack = l, Active = l.Contains(n.Active ?? "") ? n.Active : l[0] }; } var a = Remove(n.A!, id); var b = Remove(n.B!, id); return a == null ? b : b == null ? a : Node.Split(n.Dir!, n.Ratio, a, b); }
  static Node SwapIds(Node n, string x, string y) { string? R(string? s) => s == x ? y : s == y ? x : s; return Map(n, l => l.IsSplit ? null : new Node { Id = R(l.Id), Stack = l.Stack?.Select(s => R(s)!).ToList(), Active = R(l.Active) }); }
  readonly Dictionary<string, Border> cards = new(); readonly List<(Node N, Grid G)> grips = new();
  /// <summary>Só acerta lugar e tamanho do que já está na tela: é o que faz os blocos acompanharem o dedo.</summary>
  void Fit() {
    var div = new List<(Node, Rect, Rect)>(); foreach (var (leaf, r) in SceneHost.Split(tree, Area, div)) { var ids = leaf.Ids().ToList(); var h = r.Height / ids.Count; for (int i = 0; i < ids.Count; i++) if (cards.TryGetValue(ids[i], out var c)) { Canvas.SetLeft(c, r.X); Canvas.SetTop(c, r.Y + h * i); c.Width = r.Width; c.Height = h; } }
    foreach (var (n, r, _) in div) foreach (var (m, g) in grips) if (ReferenceEquals(m, n)) { Canvas.SetLeft(g, r.X + r.Width / 2 - g.Width / 2); Canvas.SetTop(g, r.Y + r.Height / 2 - g.Height / 2); }
  }
  void Paint() {
    if (ActualWidth < 10) return; board.Children.Clear(); cards.Clear(); grips.Clear(); var div = new List<(Node, Rect, Rect)>(); var leaves = SceneHost.Split(tree, Area, div); var one = tree.Ids().Count() < 2;
    foreach (var (leaf, r) in leaves) { var ids = leaf.Ids().ToList(); var h = r.Height / ids.Count; for (int i = 0; i < ids.Count; i++) Card(ids[i], new(r.X, r.Y + h * i, r.Width, h), ids.Count > 1, one); }
    foreach (var (n, r, whole) in div) Handle(n, r, whole);
    board.Children.Add(hint); Canvas.SetZIndex(hint, 5); hint.Visibility = Visibility.Collapsed;
    var has = tree.Ids().ToHashSet(); var t = Kit.Stack(Kit.Text("Arrumar " + Scenes.Find(scene)!.Name, 20, null, 600), Kit.Text("Arraste um bloco. Puxe as alças para o tamanho.", 15, Theme.Mut)); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new(24, 0, 20, 0);
    var add = Kit.Line(10, Modules.Blocks.Where(b => !has.Contains(b.Id)).Select(b => (UIElement)Kit.Button(b.Name, () => Add(b.Id), "", "plus")).ToArray()); var sv = new ScrollViewer { Content = add, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalAlignment = VerticalAlignment.Center };
    var end = Kit.Line(10, Kit.Button("Cancelar", () => Closed?.Invoke()), Kit.Button("Pronto", Done, "main")); end.Margin = new(12, 0, 14, 0); foot.Child = Kit.Cols("auto,*,auto", 0, t, sv, end);
  }
  void Done() { var name = Scenes.Find(scene)!.Name; Scenes.Edit(scene, $"Blocos de {name} arrumados", s => s.Layout = tree); win.Relayout(false); Closed?.Invoke(); }
  void Add(string id) { var big = SceneHost.Split(tree, Area).MaxBy(x => x.R.Width * x.R.Height); tree = Map(tree, n => ReferenceEquals(n, big.Leaf) ? Node.Split(big.R.Width > big.R.Height * 1.3 ? "v" : "h", .7, n, Node.Leaf(id)) : null); Paint(); }
  void Card(string id, Rect r, bool stacked, bool one) {
    var b = Modules.Block(id); var name = b?.Name ?? id; var c = new Grid(); var info = Kit.Pile(8, Kit.Icon(b?.Icon ?? "blocks", 40), Kit.Text(name, 22, null, 600)); info.HorizontalAlignment = HorizontalAlignment.Center; info.VerticalAlignment = VerticalAlignment.Center; ((FrameworkElement)info.Children[1]).HorizontalAlignment = HorizontalAlignment.Center; var pic = info.Children[0]; void Room(double h) => pic.Visibility = h < 130 ? Visibility.Collapsed : Visibility.Visible; Room(r.Height); c.SizeChanged += (_, e) => Room(e.NewSize.Height); if (stacked) info.Children.Add(Kit.Text("Junto em abas", 15, Theme.Mut)); c.Children.Add(info);
    if (!one) { var x = Kit.IconButton("x", "Tirar " + name, () => { tree = Remove(tree, id)!; Paint(); }, 64, false); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; c.Children.Add(x); }
    var box = new Border { Width = r.Width, Height = r.Height, CornerRadius = new(22), Background = Theme.Panel, BorderBrush = Theme.Edge, BorderThickness = new(1), Child = c, Tag = id }; AutomationProperties.SetName(box, name); Canvas.SetLeft(box, r.X); Canvas.SetTop(box, r.Y); board.Children.Add(box); cards[id] = box;
    Point p0 = default; bool on = false; (string Id, string Zone)? drop = null;
    Kit.Cursor(box, Microsoft.UI.Input.InputSystemCursorShape.SizeAll); box.PointerPressed += (_, e) => { p0 = e.GetCurrentPoint(board).Position; on = box.CapturePointer(e.Pointer); Canvas.SetZIndex(box, 9); };
    box.PointerMoved += (_, e) => { if (!on) return; var p = e.GetCurrentPoint(board).Position; box.Translation = new((float)(p.X - p0.X), (float)(p.Y - p0.Y), 0); if (Math.Abs(p.X - p0.X) + Math.Abs(p.Y - p0.Y) < 12) return; box.Opacity = .85; drop = Hit(p, id); };
    void End(bool ok) { if (!on) return; on = false; hint.Visibility = Visibility.Collapsed; if (ok && drop is { } d) Drop(id, d.Id, d.Zone); else { box.Translation = Vector3.Zero; box.Opacity = 1; Canvas.SetZIndex(box, 0); } }
    box.PointerReleased += (_, _) => End(true); box.PointerCanceled += (_, _) => End(false); box.PointerCaptureLost += (_, _) => End(false);
  }
  (string, string)? Hit(Point p, string me) {
    foreach (var b in board.Children.OfType<Border>()) { if (b.Tag is not string id || id == me) continue; double x = Canvas.GetLeft(b), y = Canvas.GetTop(b), w = b.Width, h = b.Height; if (p.X < x || p.X > x + w || p.Y < y || p.Y > y + h) continue; double fx = (p.X - x) / w, fy = (p.Y - y) / h;
      var z = fx < .2 ? "left" : fx > .8 ? "right" : fy < .2 ? "top" : fy > .8 ? "bottom" : fy > .55 ? "tab" : "swap"; var q = z switch { "left" => new Rect(x, y, w / 2, h), "right" => new(x + w / 2, y, w / 2, h), "top" => new(x, y, w, h / 2), "bottom" => new(x, y + h / 2, w, h / 2), _ => new Rect(x, y, w, h) };
      Canvas.SetLeft(hint, q.X); Canvas.SetTop(hint, q.Y); hint.Width = q.Width; hint.Height = q.Height; var t = Kit.Text(z switch { "swap" => "Trocar de lugar", "tab" => "Juntar em abas", _ => "Pôr deste lado" }, 20, null, 600); t.HorizontalAlignment = HorizontalAlignment.Center; hint.Child = t; hint.Visibility = Visibility.Visible; return (id, z); }
    hint.Visibility = Visibility.Collapsed; return null;
  }
  internal void Drop(string id, string to, string zone) {
    if (zone == "swap") tree = SwapIds(tree, id, to);
    else { var t = Remove(tree, id)!; tree = Map(t, n => n.IsSplit || !n.Ids().Contains(to) ? null : zone == "tab" ? new Node { Stack = n.Ids().Append(id).ToList(), Active = to } : Node.Split(zone is "left" or "right" ? "v" : "h", .5, zone is "left" or "top" ? Node.Leaf(id) : n, zone is "left" or "top" ? n : Node.Leaf(id))); }
    Paint();
  }
  /// <summary>Leva a divisa até ali, sem deixar nenhum lado menor que 96 px.</summary>
  void Pull(Node n, Rect whole, double to) { var v = n.Dir == "v"; var size = (v ? whole.Width : whole.Height) - SceneHost.Gap; var least = Math.Min(.45, 96 / Math.Max(1, size)); n.Ratio = Math.Clamp((to - (v ? whole.X : whole.Y) - SceneHost.Gap / 2) / Math.Max(1, size), least, 1 - least); Fit(); }
  /// <summary>Roteiro de teste: puxa a divisa de número i para a fração x, sem soltar.</summary>
  internal void TestPull(int i, double x) { var div = new List<(Node, Rect, Rect)>(); SceneHost.Split(tree, Area, div); var (n, _, w) = div[i]; Pull(n, w, n.Dir == "v" ? w.X + w.Width * x : w.Y + w.Height * x); }
  void Handle(Node n, Rect r, Rect whole0) {
    var v = n.Dir == "v"; var g = new Grid { Width = v ? 56 : 120, Height = v ? 120 : 56, Background = Kit.Clear }; g.Children.Add(new Border { Width = v ? 7 : 96, Height = v ? 96 : 7, CornerRadius = new(4), Background = Theme.Sel, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); Canvas.SetLeft(g, r.X + r.Width / 2 - g.Width / 2); Canvas.SetTop(g, r.Y + r.Height / 2 - g.Height / 2); Canvas.SetZIndex(g, 4); board.Children.Add(g); grips.Add((n, g)); var on = false; double off = 0; var whole = whole0;
    Kit.Cursor(g, v ? Microsoft.UI.Input.InputSystemCursorShape.SizeWestEast : Microsoft.UI.Input.InputSystemCursorShape.SizeNorthSouth); g.PointerPressed += (_, e) => { var div = new List<(Node, Rect, Rect)>(); SceneHost.Split(tree, Area, div); whole = div.First(d => ReferenceEquals(d.Item1, n)).Item3; var p = e.GetCurrentPoint(board).Position; off = v ? p.X - Canvas.GetLeft(g) - g.Width / 2 : p.Y - Canvas.GetTop(g) - g.Height / 2; on = g.CapturePointer(e.Pointer); e.Handled = true; };
    g.PointerMoved += (_, e) => { if (!on) return; var p = e.GetCurrentPoint(board).Position; Pull(n, whole, v ? p.X - off : p.Y - off); };
    void End() { if (!on) return; on = false; n.Ratio = Math.Round(n.Ratio, 3); Fit(); } g.PointerReleased += (_, _) => End(); g.PointerCaptureLost += (_, _) => End();
  }
}
