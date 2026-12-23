using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Input; using Microsoft.UI.Xaml.Markup; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Media.Animation; using Microsoft.UI.Xaml.Shapes; using Windows.Foundation; using Path = Microsoft.UI.Xaml.Shapes.Path;
namespace Desk;

/// <summary>Linha de 2 px com ponto no fim. Uma série, um eixo; quem usa põe o rótulo.</summary>
sealed class Spark : Canvas {
  readonly Polyline line = new() { StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round, Stroke = Theme.Accent }; readonly Ellipse dot = new() { Width = 8, Height = 8, Fill = Theme.Accent }; readonly Line baseLine = new() { StrokeThickness = 1, Stroke = Theme.Hi }; List<Point> pts = new();
  public Spark() { MinWidth = 20; IsHitTestVisible = false; Children.Add(baseLine); Children.Add(line); Children.Add(dot); SizeChanged += (_, _) => Draw(); }
  /// <summary>x e y já de 0 a 1.</summary>
  public void Set(IEnumerable<(double X, double Y)> p) { pts = p.Select(a => new Point(a.X, Math.Clamp(a.Y, 0, 1))).ToList(); Draw(); }
  /// <summary>Preços: a escala vai do menor ao maior.</summary>
  public void Fit(IReadOnlyList<double> v) { if (v.Count < 2) { Set([]); return; } double lo = v.Min(), hi = v.Max(), d = hi - lo; Set(v.Select((x, i) => ((double)i / (v.Count - 1), d <= 0 ? .5 : (x - lo) / d))); baseLine.Visibility = Visibility.Collapsed; }
  void Draw() { double w = ActualWidth - 8, h = ActualHeight - 8; var ok = pts.Count > 1 && w > 4 && h > 4; line.Visibility = dot.Visibility = ok ? Visibility.Visible : Visibility.Collapsed; baseLine.X2 = Math.Max(0, ActualWidth); baseLine.Y1 = baseLine.Y2 = Math.Max(0, ActualHeight - 1); if (!ok) return; var c = new PointCollection(); foreach (var p in pts) c.Add(new(4 + p.X * w, 4 + (1 - p.Y) * h)); line.Points = c; SetLeft(dot, c[^1].X - 4); SetTop(dot, c[^1].Y - 4); }
}

static class Parts {
  /// <summary>Toque no bloco inteiro; o que virou "segurar" não conta.</summary>
  public static Btn Tap(string name, Action a) { var b = new Btn { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, CornerRadius = new(21) }; AutomationProperties.SetName(b, name); long at = 0; b.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => at = Environment.TickCount64), true); return b.On(() => { var held = at != 0 && Environment.TickCount64 - at > 480; at = 0; if (!held) a(); }); }
  public static void Fade(UIElement e) { var a = new DoubleAnimation { From = 0, To = 1, Duration = TimeSpan.FromMilliseconds(320) }; Storyboard.SetTarget(a, e); Storyboard.SetTargetProperty(a, "Opacity"); var s = new Storyboard(); s.Children.Add(a); s.Begin(); }
  /// <summary>Texto sem a folga de cima e de baixo, para números grandes.</summary>
  public static TextBlock Big(string s, double size, Brush? k = null, int weight = 250) { var t = Kit.Text(s, size, k, weight); t.TextLineBounds = TextLineBounds.Tight; t.TextTrimming = TextTrimming.None; t.CharacterSpacing = size >= 40 ? -35 : 0; return t; }
  public static T At<T>(this T e, HorizontalAlignment h = HorizontalAlignment.Stretch, VerticalAlignment v = VerticalAlignment.Center) where T : FrameworkElement { e.HorizontalAlignment = h; e.VerticalAlignment = v; return e; }
  public static Path Draw(string data, Brush k, double stroke = 1.7) => new() { Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), data), Stroke = k, StrokeThickness = stroke, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
  const string Cloud = "M7,15a3.5,3.5 0 0 1 0,-7a5,5 0 0 1 9.6,-1a4,4 0 0 1 .4,8z";
  /// <summary>Desenho do tempo no traço dos ícones do Kit.</summary>
  public static FrameworkElement SkyIcon(int code, bool day, double size, Brush k) {
    var tone = Weather.Tone(code); if (tone == Sky.Clear) return Kit.Icon(day ? "sun" : "moon", size, k);
    var c = new Canvas { Width = 24, Height = 24 }; c.Children.Add(Draw(tone switch { Sky.Cloud when code == 2 => Cloud.Replace("M7,15", "M7,19") + (day ? "M14,3v1.5M20,5l-1,1M22,10.5h-1.2M17.8,8a3.6,3.6 0 0 0 -5.6,-1" : ""), Sky.Cloud => Cloud.Replace("M7,15", "M7,18"), Sky.Rain => Cloud + "M8,18l-1,3M12.5,18l-1,3M17,18l-1,3", Sky.Storm => Cloud + "M13,14l-3,4h3.5l-2,4", Sky.Snow => Cloud + "M8,19h.1M12,21h.1M16,19h.1", _ => Cloud + "M5,18.5h14M7,21.5h10" }, k)); return new Viewbox { Width = size, Height = size, Child = c, IsHitTestVisible = false };
  }
  /// <summary>Recomeça a contagem do carrossel quando o tempo ou a visibilidade muda.</summary>
  public static void Restart(ref DispatcherTimer? t, bool on, double seconds, Action a) { t?.Stop(); t = on ? Hub.Every(seconds, a) : null; }
}
