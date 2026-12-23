using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media;
namespace Desk;

/// <summary>Medidores vivos. Os elementos são montados uma vez por tamanho e só mudam de valor.</summary>
sealed class Meters : Grid {
  sealed record Item(Func<Reading, double?> Value, Func<Reading, string> Detail, bool Judged, TextBlock Number, TextBlock? Low, Grid? Bar, Spark? Line); readonly List<Item> items = new(); Spark? cpu; TextBlock? down, up; Border[] fills = [];
  static string Gpu(Reading r) => string.Join(" · ", new[] { Machine.GpuName.Replace("NVIDIA GeForce ", "").Replace("AMD ", ""), r.GpuTemp is { } t ? $"{t:0} °C" : "" }.Where(s => s != ""));
  static readonly (string Name, Func<Reading, double?> Value, Func<Reading, string> Detail, bool Judged)[] kinds = [("CPU", r => r.Cpu, _ => $"{Environment.ProcessorCount} núcleos lógicos", true), ("RAM", r => r.Memory, r => $"{Machine.Bytes(r.MemoryUsed)} de {Machine.Bytes(r.MemoryTotal)}", true), ("GPU", r => r.Gpu, Gpu, true), ("Disco", r => r.Disk, r => $"lê {Machine.Rate(r.DiskRead)}, grava {Machine.Rate(r.DiskWrite)}", false)];
  /// <param name="wide">Largura e altura livres, sem respiro.</param>
  public void Build(double wide, double high) {
    Children.Clear(); RowDefinitions.Clear(); ColumnDefinitions.Clear(); items.Clear(); cpu = null; down = up = null; if (high >= 270) Large(wide, high); else Small(wide, high); Update();
  }
  static (Grid, Border) Bar(double h) { var g = new Grid { Height = h, VerticalAlignment = VerticalAlignment.Center }; g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new()); var back = new Border { CornerRadius = new(h / 2), Background = Theme.Hi }; SetColumnSpan(back, 2); var fill = new Border { CornerRadius = new(h / 2), Background = Theme.Ink, Opacity = .78 }; g.Children.Add(back); g.Children.Add(fill); return (g, fill); }
  static TextBlock Right(string s, double size) { var t = Kit.Text(s, size, null, 450); t.HorizontalAlignment = HorizontalAlignment.Right; return t; }
  void Small(double wide, double high) {
    var net = high >= 140; var cols = high < 100 ? 2 : 1; var rows = new List<UIElement>(); var fillList = new List<Border>(); foreach (var k in kinds) { var (b, f) = Bar(6); fillList.Add(f); var n = Right("", 19); if (cols == 2) b.Visibility = Visibility.Collapsed; rows.Add(Kit.Cols(cols == 2 ? "50,*,50" : "56,*,52", cols == 2 ? 6 : 12, Kit.Text(k.Name, 16, Theme.Mut), b, n)); items.Add(new(k.Value, k.Detail, k.Judged, n, null, b, null)); }
    fills = fillList.ToArray(); if (cols == 2) { var t = Kit.Tiles(2, 0, rows.ToArray()); t.ColumnSpacing = 28; foreach (var r in t.RowDefinitions) r.Height = new(1, GridUnitType.Star); Children.Add(t); return; }
    if (net) { cpu = new Spark(); AutomationProperties.SetName(cpu, "CPU nos últimos 2 minutos"); down = Kit.Text("", 15, Theme.Mut); up = Kit.Text("", 15, Theme.Mut); var foot = Kit.Cols("*,104", 16, Kit.Cols("auto,*", 8, Kit.Text("CPU 2 min", 15, Theme.Mut), cpu), Kit.Stack(down, up).At()); Children.Add(Kit.Rows("*,*,*,*,42", 0, [.. rows, foot])); } else Children.Add(Kit.Rows("*,*,*,*", 0, rows.ToArray()));
  }
  /// <summary>Estreito: nome, detalhe e valor em cima, a barra logo embaixo; o vão entre um medidor e outro é sempre maior que o de dentro. Só há linha do tempo quando sobra altura para ela.</summary>
  void Large(double wide, double high) {
    var rows = new List<UIElement>(); var fillList = new List<Border>(); var narrow = wide < 420; var graph = !narrow || (high - 44 - 4 * 14) / 4 >= 92; var size = narrow && !graph ? 21 : 26;
    foreach (var k in kinds) {
      var n = Right("", size); var low = Kit.Text("", 15, Theme.Mut); var name = Kit.Text(k.Name, 17, null, 600); Spark? line = null; Grid? bar = null;
      if (graph) { line = new Spark(); AutomationProperties.SetName(line, k.Name + " nos últimos 2 minutos"); } else { (bar, var f) = Bar(6); fillList.Add(f); }
      if (!narrow) rows.Add(Kit.Cols("240,*,72", 18, Kit.Stack(name, low).At(), line!, n));
      else { low.HorizontalAlignment = HorizontalAlignment.Right; var head = Kit.Cols("auto,*,auto", 12, name, low, n); if (graph) rows.Add(Kit.Rows("auto,*", 4, head, line!)); else { var one = Kit.Rows("auto,6", 5, head, bar!); one.VerticalAlignment = VerticalAlignment.Center; rows.Add(one); } }
      items.Add(new(k.Value, k.Detail, k.Judged, n, low, bar, line));
    }
    fills = fillList.ToArray(); down = Kit.Text("", 16); up = Kit.Text("", 16); rows.Add(Kit.Cols("*,auto,auto", 20, Kit.Text("Rede", 17, null, 600), down, up)); Children.Add(Kit.Rows("*,*,*,*," + (graph ? 44 : 32), graph ? 14 : 4, rows.ToArray()));
  }
  public void Update() {
    if (Machine.Now is not { } r) { foreach (var i in items) i.Number.Text = "–"; return; } var past = Machine.Past; double X(Reading p) => 1 - Math.Clamp((r.At - p.At).TotalSeconds / 120, 0, 1); for (int n = 0; n < items.Count; n++) {
      var i = items[n]; var v = i.Value(r); i.Number.Text = v is { } a ? $"{a:0}%" : "–"; var hot = i.Judged && v >= Machine.Limit; i.Number.Foreground = hot ? Theme.Bad : Theme.Ink; if (i.Low != null) i.Low.Text = i.Detail(r); if (n < fills.Length) { fills[n].Background = hot ? Theme.Bad : Theme.Ink; i.Bar!.ColumnDefinitions[0].Width = new(Math.Max(.01, v ?? 0), GridUnitType.Star); i.Bar.ColumnDefinitions[1].Width = new(Math.Max(.01, 100 - (v ?? 0)), GridUnitType.Star); }
      i.Line?.Set(past.Where(p => i.Value(p) != null).Select(p => (X(p), i.Value(p)!.Value / 100)));
    } cpu?.Set(past.Select(p => (X(p), p.Cpu / 100))); if (down != null) down.Text = "↓ " + Machine.Rate(r.Down); if (up != null) up.Text = "↑ " + Machine.Rate(r.Up);
  }
}

/// <summary>Os programas que mais pesam agora.</summary>
sealed class ProgramList : Grid {
  double high = 200, wide = 340; public void Fit(double w, double h) { wide = w; high = h; Update(); }
  public void Update() {
    Children.Clear(); RowDefinitions.Clear(); var l = Machine.Programs; if (l.Count == 0) { Children.Add(Kit.Text("Medindo os programas", 17, Theme.Mut).At(HorizontalAlignment.Center)); return; }
    var step = high < 260 ? 27 : 44; var n = Math.Clamp((int)((high - 26) / step), 1, l.Count); var cols = wide < 330 ? "*,46,72" : "*,44,44,68"; TextBlock R(string s, Brush? k = null, double size = 16) { var t = Kit.Text(s, size, k); t.HorizontalAlignment = HorizontalAlignment.Right; return t; } bool g = wide >= 330;
    UIElement Line(UIElement a, UIElement b, UIElement c, UIElement d) => g ? Kit.Cols(cols, 8, a, b, c, d) : Kit.Cols(cols, 8, a, b, d); var rows = new List<UIElement> { Line(Kit.Text("O que mais pesa", 16, null, 600), R("CPU", Theme.Mut, 15), R("GPU", Theme.Mut, 15), R("RAM", Theme.Mut, 15)) };
    foreach (var p in l.Take(n)) rows.Add(Line(Kit.Text(p.Name, 16), R($"{p.Cpu:0}%"), R($"{p.Gpu:0}%"), R(Machine.Bytes(p.Memory)))); Children.Add(Kit.Rows("26," + string.Join(",", Enumerable.Repeat(step.ToString(), n)), 0, rows.ToArray()).At(v: VerticalAlignment.Top));
  }
}

/// <summary>Sistema: medidores e linha dos últimos 2 min; o toque mostra os programas que mais pesam e volta sozinho. Alto, mostra os dois.</summary>
sealed class MachineBlock : Block, IHasAlerts {
  public override string Id => "system"; public override string Name => "Sistema"; public override string Icon => "chip"; public override string SettingsArea => "system";
  public int AlertPercent { get => Prefs.Get<MachinePrefs>("system").AlertPercent; set => Prefs.Edit<MachinePrefs>("system", $"Aviso a partir de {value}%", p => p.AlertPercent = value); }
  readonly Meters meters = new(); readonly ProgramList list = new() { Visibility = Visibility.Collapsed }; readonly Grid body = new(); Btn root = null!; double w = 392, h = 176; bool on, programs, both; DateTime since;
  protected override FrameworkElement Create() { body.Children.Add(meters); body.Children.Add(list); root = Parts.Tap("Sistema", () => { if (!both) Flip(!programs); }); root.Content = body; Machine.Changed += () => { if (!on) return; if (programs && DateTime.UtcNow > since.AddSeconds(60)) Flip(false); if (programs || both) list.Update(); if (!programs) meters.Update(); }; return root; }
  void Flip(bool p) { programs = p; since = DateTime.UtcNow; Machine.Watch(this, on, programs); meters.Visibility = p ? Visibility.Collapsed : Visibility.Visible; list.Visibility = p ? Visibility.Visible : Visibility.Collapsed; if (p) list.Update(); else meters.Update(); Parts.Fade(body); }
  public override void Resize(double width, double height) { w = width; h = height; _ = View; var x = w < 330 ? 16 : 24; var y = h < 190 ? 11 : h < 260 ? 14 : 20; body.Padding = new(x, y, x, y); double iw = w - 2 - 2 * x, ih = h - 2 - 2 * y;
    both = ih >= 580; body.RowDefinitions.Clear(); var top = both ? Math.Clamp(ih * .5, 330, 460) : ih; if (both) { programs = false; body.RowDefinitions.Add(new() { Height = new(top + 24) }); body.RowDefinitions.Add(new()); } Grid.SetRow(list, both ? 1 : 0); meters.Margin = new(0, 0, 0, both ? 24 : 0);
    meters.Visibility = programs ? Visibility.Collapsed : Visibility.Visible; list.Visibility = programs || both ? Visibility.Visible : Visibility.Collapsed; meters.Build(iw, top); list.Fit(iw, both ? ih - top - 24 : ih); Machine.Watch(this, on, programs || both); }
  public override void Shown(bool visible) { on = visible; _ = View; if (!on && programs) { programs = false; meters.Visibility = Visibility.Visible; list.Visibility = both ? Visibility.Visible : Visibility.Collapsed; } Machine.Watch(this, on, programs || both); if (on) meters.Update(); }
}
