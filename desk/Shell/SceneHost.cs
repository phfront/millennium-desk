using System.Numerics; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Hosting; using Windows.Foundation;
namespace Desk;

/// <summary>Coloca os blocos da cena. O layout muda uma vez só; o movimento é do compositor (vídeo e painéis juntos).</summary>
public sealed class SceneHost : Canvas {
  public const double Gap = 12; public const double TabsHeight = 60;
  sealed class Slot { public required Block Block; public required Border Box; public Rect Rect; public bool On; public int Turn; }
  readonly Dictionary<string, Slot> slots = new(); readonly List<UIElement> tabs = new();
  /// <summary>Divide a área entre as folhas; pilhas devolvem o nó inteiro.</summary>
  public static List<(Node Leaf, Rect R)> Split(Node n, Rect r, List<(Node, Rect, Rect)>? dividers = null) {
    var l = new List<(Node, Rect)>();
    void Go(Node t, Rect q) {
      if (!t.IsSplit) { if (t.Ids().Any()) l.Add((t, q)); return; }
      if (t.Dir == "v") { var a = Math.Max(0, (q.Width - Gap) * t.Ratio); dividers?.Add((t, new(q.X + a, q.Y, Gap, q.Height), q)); Go(t.A!, new(q.X, q.Y, a, q.Height)); Go(t.B!, new(q.X + a + Gap, q.Y, Math.Max(0, q.Width - a - Gap), q.Height)); }
      else { var a = Math.Max(0, (q.Height - Gap) * t.Ratio); dividers?.Add((t, new(q.X, q.Y + a, q.Width, Gap), q)); Go(t.A!, new(q.X, q.Y, q.Width, a)); Go(t.B!, new(q.X, q.Y + a + Gap, q.Width, Math.Max(0, q.Height - a - Gap))); }
    }
    Go(n, r); return l;
  }
  Slot Get(Block b) {
    if (slots.TryGetValue(b.Id, out var s)) return s;
    var box = new Border { CornerRadius = new(b.Bare ? 0 : 22), Child = b.View }; if (!b.Bare) { box.Background = Theme.Panel; box.BorderBrush = Theme.Edge; box.BorderThickness = new(1); }
    ElementCompositionPreview.SetIsTranslationEnabled(box, true); Kit.OnHold(box, () => App.Main.BlockMenu(b)); box.Visibility = Visibility.Collapsed; Children.Add(box); return slots[b.Id] = new Slot { Block = b, Box = box };
  }
  public void Layout(Node tree, Rect area, bool animate, bool square) {
    var want = new Dictionary<string, Rect>(); foreach (var t in tabs) Children.Remove(t); tabs.Clear();
    foreach (var (leaf, r) in Split(tree, area)) {
      if (leaf.Stack is { Count: > 1 } st) {
        var act = st.Contains(leaf.Active ?? "") ? leaf.Active! : st[0]; var scene = Scenes.Current.Id;
        var seg = Kit.Seg(st.Select(i => (i, Modules.Block(i)?.Name ?? i)), act, i => Scenes.Quiet(scene, s => { foreach (var n in Leaves(s.Layout)) if (n.Stack != null && n.Stack.SequenceEqual(st)) n.Active = i; }), true);
        seg.Width = r.Width; SetLeft(seg, r.X); SetTop(seg, r.Y); SetZIndex(seg, 3); Children.Add(seg); tabs.Add(seg); want[act] = new(r.X, r.Y + 72, r.Width, Math.Max(40, r.Height - 72));
      } else want[leaf.Ids().First()] = r;
    }
    foreach (var id in want.Keys.ToArray()) if (Modules.Block(id) is { } b) Place(Get(b), want[id], animate);
    foreach (var s in slots.Values) if (!want.ContainsKey(s.Block.Id)) Hide(s, animate);
    if (slots.TryGetValue("media", out var m)) (m.Block as IRounded)?.Round(!square);
  }
  static IEnumerable<Node> Leaves(Node n) => n.IsSplit ? Leaves(n.A!).Concat(Leaves(n.B!)) : [n];
  void Place(Slot s, Rect r, bool animate) {
    var old = s.Rect; var was = s.On; s.On = true; s.Turn++; s.Box.Visibility = Visibility.Visible; s.Box.IsHitTestVisible = true;
    if (!was || old != r) { SetLeft(s.Box, r.X); SetTop(s.Box, r.Y); s.Box.Width = r.Width; s.Box.Height = r.Height; s.Rect = r; Safe(s, () => s.Block.Resize(r.Width, r.Height)); }
    if (!was) Safe(s, () => s.Block.Shown(true));
    var v = ElementCompositionPreview.GetElementVisual(s.Box); var c = v.Compositor;
    if (!animate) { v.StopAnimation("Opacity"); v.StopAnimation("Translation"); v.StopAnimation("Scale"); v.Opacity = 1; v.Scale = Vector3.One; v.Properties.InsertVector3("Translation", Vector3.Zero); return; }
    if (was && old != r && old.Width > 0) {
      var ez = c.CreateCubicBezierEasingFunction(new(.3f, .9f), new(.25f, 1f)); var d = TimeSpan.FromMilliseconds(550);
      var t = c.CreateVector3KeyFrameAnimation(); t.InsertKeyFrame(0, new((float)(old.X - r.X), (float)(old.Y - r.Y), 0)); t.InsertKeyFrame(1, Vector3.Zero, ez); t.Duration = d; v.StartAnimation("Translation", t);
      var k = c.CreateVector3KeyFrameAnimation(); k.InsertKeyFrame(0, new((float)(old.Width / r.Width), (float)(old.Height / r.Height), 1)); k.InsertKeyFrame(1, Vector3.One, ez); k.Duration = d; v.StartAnimation("Scale", k);
    } else if (!was) v.Properties.InsertVector3("Translation", Vector3.Zero);
    Fade(v, 1);
  }
  void Hide(Slot s, bool animate) {
    if (!s.On) return; s.On = false; var turn = ++s.Turn; s.Box.IsHitTestVisible = false; Safe(s, () => s.Block.Shown(false)); var v = ElementCompositionPreview.GetElementVisual(s.Box);
    void End() { if (s.Turn != turn) return; if (s.Block.KeepAlive) SetLeft(s.Box, -5000); else s.Box.Visibility = Visibility.Collapsed; }
    if (!animate) { v.Opacity = 0; End(); return; } Fade(v, 0); var t = Hub.Every(.3, End); t.Tick += (_, _) => t.Stop();
  }
  static void Fade(Microsoft.UI.Composition.Visual v, float to) { var o = v.Compositor.CreateScalarKeyFrameAnimation(); o.InsertKeyFrame(1, to); o.Duration = TimeSpan.FromMilliseconds(280); v.StartAnimation("Opacity", o); }
  static void Safe(Slot s, Action a) { try { a(); } catch (Exception e) { Log.Error(s.Block.Name, "O bloco falhou", e); } }
}
/// <summary>Bloco que arredonda o próprio conteúdo (vídeo): reto no Cinema.</summary>
public interface IRounded { void Round(bool on); }
