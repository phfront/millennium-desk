using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.Win32;
namespace Desk;
/// <summary>Páginas do próprio casco: Aparência e barra, Sistema.</summary>
public class ShellModule : DeskModule { public override IEnumerable<SettingsPage> Pages => [new LookPage(), new ScenesPage(), new SystemPage()]; public override void Start() => ScenesPage.Register(); }

class LookPage : SettingsPage {
  public override string Area => "look"; static LookPrefs L => Prefs.Get<LookPrefs>("look");
  static Btn Card(string name, bool on, FrameworkElement thumb, Action a) { thumb.Height = 104; var t = Kit.Text(name, 17, null, on ? 600 : 500); t.Margin = new(4, 12, 4, 2); var b = new Btn { CornerRadius = new(18), Background = Theme.Fill, Padding = new(12), BorderThickness = new(3), BorderBrush = on ? Theme.Sel : Kit.Clear, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = Kit.Stack(thumb, t) }; AutomationProperties.SetName(b, name); return b.On(a); }
  static Border Thumb(string skin, string pos) {
    var (bg, pn, ac) = skin switch { "grafite" => ((Microsoft.UI.Xaml.Media.Brush)Theme.Brush("0b0b0c"), Theme.Brush("25272a"), Theme.Brush("54585c")), "claro" => (Theme.Brush("dfe3e8"), Theme.Brush("ffffff"), Theme.Brush("aeb8c4")), _ => (Theme.Gradient("3b4478", "a86e72"), Theme.Brush("111320", .6), Theme.Brush("ffffff", .35)) }; Border P(Microsoft.UI.Xaml.Media.Brush b) => new() { CornerRadius = new(5), Background = b }; var body = Kit.Cols("*,3.4*", 6, P(pn), P(ac));
    UIElement c = pos == "bottom" ? Kit.Rows("*,16", 6, body, P(pn)) : pos == "left" ? Kit.Cols("16,*", 6, P(pn), body) : Kit.Cols("*,16", 6, Kit.Cols("3.4*,*", 6, P(ac), P(pn)), P(pn)); return new Border { CornerRadius = new(12), Background = bg, Padding = new(7), Child = c };
  }
  public override UIElement Main() { var l = L;
    return Kit.Stack(Kit.H1("Aparência e barra"), Kit.H2("Visual", true), Kit.Tiles(3, 12, new[] { ("ambiente", "Ambiente"), ("grafite", "Grafite"), ("claro", "Claro") }.Select(x => (UIElement)Card(x.Item2, l.Skin == x.Item1, Thumb(x.Item1, "bottom"), () => { if (L.Skin != x.Item1) Prefs.Edit<LookPrefs>("look", "Visual " + x.Item2, p => p.Skin = x.Item1); })).ToArray()),
      Kit.H2("Lugar da barra"), Kit.Tiles(3, 12, new[] { ("left", "À esquerda"), ("bottom", "Embaixo"), ("right", "À direita") }.Select(x => (UIElement)Card(x.Item2, l.Bar == x.Item1, Thumb(l.Skin, x.Item1), () => { if (L.Bar != x.Item1) Prefs.Edit<LookPrefs>("look", "Barra " + x.Item2.ToLower(), p => p.Bar = x.Item1); })).ToArray()),
      Kit.H2("Descanso"), Kit.Row("Virar relógio", "Sem toque e sem nada tocando", true, Kit.Seg([(0, "Nunca"), (5, "5 min"), (15, "15 min"), (30, "30 min")], l.RestMinutes, m => Prefs.Edit<LookPrefs>("look", m == 0 ? "Descanso desligado" : $"Descanso em {m} min", p => p.RestMinutes = m)))); }
  public override UIElement Side() { var l = L; var chips = Modules.BarItems.Select(i => { var on = l.Items.Contains(i.Id); var c = Kit.Chip(i.Name, on, () => Prefs.Edit<LookPrefs>("look", "Barra atualizada", p => { if (!p.Items.Remove(i.Id)) p.Items.Add(i.Id); }), on ? "check" : "plus"); c.IsEnabled = on || l.Items.Count(x => Modules.BarItem(x) != null) < 3; return (UIElement)c; }).ToArray(); return Kit.Stack(Kit.H2("O que a barra mostra", true), Kit.Note("Cabem três. Um item sai sozinho quando a cena já mostra a mesma coisa."), Kit.Tiles(2, 12, chips)); }
}

class SystemPage : SettingsPage {
  public override string Area => "system"; bool restoring, quitting;
  public override UIElement Main() {
    var l = Prefs.Get<LookPrefs>("look"); var ds = MainWindow.Displays(); double minX = ds.Min(d => d.X), minY = ds.Min(d => d.Y), k = Math.Min(660 / (ds.Max(d => d.X + d.W) - minX), 210 / (ds.Max(d => d.Y + d.H) - minY)); var map = new Canvas { Height = (ds.Max(d => d.Y + d.H) - minY) * k + 4 }; var now = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(App.Main.AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).OuterBounds;
    foreach (var d in ds) { var on = d.X == now.X && d.Y == now.Y; var b = new Btn { Width = d.W * k - 6, Height = d.H * k - 6, CornerRadius = new(10), Background = on ? Theme.Sel : Theme.Fill, Content = Kit.Text(d.Primary ? "Principal" : d.Name.Replace(@"\\.\DISPLAY", ""), 16, on ? Theme.SelInk : Theme.Mut, on ? 600 : 500) }; AutomationProperties.SetName(b, "Monitor " + d.Name.Replace(@"\\.\DISPLAY", "")); b.On(() => { var old = Prefs.Get<LookPrefs>("look").Monitor; void Set(string n) { var p = Prefs.Get<LookPrefs>("look"); p.Monitor = n; Prefs.Set("look", p); App.Main.Place(); Redraw(); } Set(d.Name); Toast.Show("Painel mudou de monitor", () => Set(old)); }); Canvas.SetLeft(b, (d.X - minX) * k); Canvas.SetTop(b, (d.Y - minY) * k); map.Children.Add(b); }
    var last = Backup.List(); var s = Kit.Stack(Kit.H1("Sistema"), Kit.H2("Monitor do painel", true), map, Kit.H2("Abertura"), Kit.Row("Abrir com o Windows", null, true, Kit.Toggle("Abrir com o Windows", Startup.On, v => { Startup.Set(v); Redraw(); })), Kit.Row("Ocupar a tela inteira", null, Kit.Toggle("Ocupar a tela inteira", l.Fullscreen, v => { Prefs.Edit<LookPrefs>("look", v ? "Tela inteira" : "Janela comum", p => p.Fullscreen = v); })));
    if (Modules.Block("system") is IHasAlerts a) s.Children.Add(Kit.Row("Avisar quando a máquina passar de", "CPU, memória ou placa de vídeo", Kit.Seg([(75, "75%"), (85, "85%"), (95, "95%")], a.AlertPercent, v => { a.AlertPercent = v; Redraw(); })));
    s.Children.Add(Kit.H2("Cópia de segurança")); s.Children.Add(Kit.Row(last.Count == 0 ? "Nenhuma ainda" : "Última: " + last[0].LastWriteTime.ToString("dd/MM 'às' HH:mm"), "Automática, uma por dia, guarda as últimas 14", true, Kit.Button("Fazer agora", () => { Backup.Now(); Toast.Show("Cópia feita"); Redraw(); }), Kit.Button("Restaurar", () => { restoring = !restoring; Redraw(); })));
    if (restoring) foreach (var f in last.Take(6)) s.Children.Add(Kit.Row(f.LastWriteTime.ToString("dd/MM/yyyy 'às' HH:mm"), "O estado de agora é copiado antes e o Desk reabre", Kit.Button("Usar esta", () => { Backup.Now(); Db.RestoreFrom(f.FullName); restoring = false; Redraw(); App.Restart(); })));
    s.Children.Add(quitting ? Kit.Row("Fechar o Desk?", "O vídeo e os sons param", Kit.Button("Cancelar", () => { quitting = false; Redraw(); }), Kit.Button("Fechar", App.Quit, "bad")) : Kit.Row("Millennium Desk 2.0", null, Kit.Button("Fechar o Desk", () => { quitting = true; Redraw(); }))); return s;
  }
  public override UIElement Side() {
    var s = Kit.Stack(Kit.H2("Excluídos", true), Kit.Note("Ficam 30 dias aqui antes de sumir.")); var t = Trash.List(); if (t.Count == 0) s.Children.Add(Kit.Text("Nada excluído.", 17, Theme.Mut)); foreach (var i in t.Take(30)) s.Children.Add(Kit.Row(i.Title, i.At.ToString("dd/MM 'às' HH:mm"), Kit.Button("Restaurar", () => { Trash.Restore(i.Id); Toast.Show(i.Title + " voltou"); Redraw(); })));
    s.Children.Add(Kit.H2("Problemas recentes")); var l = Log.Recent; if (l.Count == 0) s.Children.Add(Kit.Text("Nenhum desde que o Desk abriu.", 17, Theme.Mut)); else { foreach (var e in l.Take(8)) s.Children.Add(Kit.Row(e.Message, $"{e.Area}, {e.At:HH:mm}")); s.Children.Add(Kit.Button("Copiar detalhes", () => { var d = new Windows.ApplicationModel.DataTransfer.DataPackage(); d.SetText(string.Join("\n\n", l.Select(e => $"{e.At} [{e.Area}] {e.Message}\n{e.Detail}"))); Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(d); Toast.Show("Copiado"); })); } return s;
  }
}
/// <summary>Bloco Sistema expõe o limite de aviso para a página Sistema.</summary>
public interface IHasAlerts { int AlertPercent { get; set; } }
/// <summary>Abrir com o Windows.</summary>
static class Startup {
  const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "MillenniumDesk2";
  public static bool On { get { using var k = Registry.CurrentUser.OpenSubKey(Key); return k?.GetValue(Name) != null; } }
  public static void Set(bool on) { if (Hub.Simulated("abrir com o Windows: " + on)) return; using var k = Registry.CurrentUser.CreateSubKey(Key); if (on) k.SetValue(Name, $"\"{Environment.ProcessPath}\""); else k.DeleteValue(Name, false); }
  /// <summary>O programa mudou de pasta: acerta o caminho.</summary>
  public static void Refresh() { try { if (On) Set(true); } catch { } }
}
