using System.Globalization; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Input; using Microsoft.UI.Xaml.Media; using Windows.Foundation;
namespace Desk;

/// <summary>Filhos em linha, quebrando quando não cabem.</summary>
public sealed class Wrap : Panel {
  public double Gap = 8; public Wrap(params UIElement[] c) { foreach (var e in c) Children.Add(e); }
  Size Flow(double w, bool place) { double x = 0, y = 0, row = 0, max = 0; foreach (var c in Children) { var d = c.DesiredSize; var cw = Math.Min(d.Width, w); if (x > 0 && x + cw > w + .5) { x = 0; y += row + Gap; row = 0; } if (place) c.Arrange(new(x, y, cw, d.Height)); x += cw + Gap; max = Math.Max(max, x - Gap); row = Math.Max(row, d.Height); } return new(max, y + row); }
  protected override Size MeasureOverride(Size s) { foreach (var c in Children) c.Measure(new(s.Width, double.PositiveInfinity)); return Flow(s.Width, false); }
  protected override Size ArrangeOverride(Size s) { Flow(s.Width, true); return s; }
}

/// <summary>Peças comuns de Tarefas, Agora, Claude e Atalhos.</summary>
static class WorkUi {
  public static readonly CultureInfo Br = new("pt-BR");
  public static readonly string[] Swatches = ["#8c8dff", "#4f9cf9", "#21b58f", "#e15f9a", "#f08a4b", "#d19a66", "#ffdd00", "#45c9a4", "#e2416b", "#8a93a3"];
  /// <summary>Segurar um item dentro do bloco. Dispara antes do "segurar o bloco" do casco e o cancela, soltando a captura do toque.</summary>
  public static void Hold(Btn b, Action a) => Kit.OnHold(b, () => { b.ReleasePointerCaptures(); a(); }, 420);
  /// <summary>Regra quebrada vira aviso; o resto segue para o registro.</summary>
  public static void Try(Action a) { try { a(); } catch (TodoException e) { Toast.Show(e.Message); } }
  public static string DayName(string key) { var n = (Todos.Day(key) - Todos.Day(Todos.Today)).Days; return n switch { 0 => "Hoje", 1 => "Amanhã", -1 => "Ontem", _ => Cap(Todos.Day(key).ToString("dddd", Br)) }; }
  public static string LongDate(string key) { var d = Todos.Day(key); return d.ToString(d.Year == Todos.Clock().Year ? "d 'de' MMMM" : "d 'de' MMMM 'de' yyyy", Br); }
  public static string ShortDate(string key) => Todos.Day(key).ToString("ddd, d MMM", Br).Replace(".", "");
  public static string Cap(string s) => s == "" ? s : char.ToUpper(s[0]) + s[1..];
  public static Brush HexBrush(string hex) { try { return Theme.Brush(hex); } catch { return Theme.Mut; } }
  public static Border Dot(string hex, double size = 10) => new() { Width = size, Height = size, CornerRadius = new(size / 2), Background = HexBrush(hex), VerticalAlignment = VerticalAlignment.Center };
  public static FrameworkElement Pill(TodoTag g) => Kit.Line(6, Dot(g.Color), Kit.Text(g.Name, 15, Theme.Mut, 500));
  /// <summary>Etiqueta que liga e desliga, com a cor dela.</summary>
  public static Btn TagChip(TodoTag g, bool on, Action a) { Brush k = on ? Theme.SelInk : Theme.Mut; var b = new Btn { Height = 56, Padding = new(16, 0, 18, 0), Background = on ? Theme.Sel : Theme.Fill, Content = Kit.Line(10, Dot(g.Color, 14), Kit.Text(g.Name, 16, k, on ? 600 : 500)) }; AutomationProperties.SetName(b, g.Name); return b.On(a); }
  public static Btn Small(string text, bool on, Action a, string? icon = null) { var b = Kit.Chip(text, on, a, icon); b.Height = 56; b.HorizontalAlignment = HorizontalAlignment.Left; return b; }
  /// <summary>Cores prontas; a escolhida ganha anel.</summary>
  public static Wrap Colors(string label, string value, IEnumerable<string> options, Action<string> pick) => new(options.Select(c => { var on = string.Equals(c, value, StringComparison.OrdinalIgnoreCase); var b = new Btn { Width = 56, Height = 56, CornerRadius = new(28), BorderThickness = new(3), BorderBrush = on ? Theme.Ink : Kit.Clear, Content = new Border { Width = 40, Height = 40, CornerRadius = new(20), Background = HexBrush(c) } }; AutomationProperties.SetName(b, $"{label} {c}"); return (UIElement)b.On(() => pick(c)); }).ToArray());
  public static Border Status(bool ok, string title, string sub, params UIElement[] controls) { var r = Kit.Row(title, sub, true, controls); var g = (Grid)r.Child; var t = (FrameworkElement)g.Children[0]; g.Children.RemoveAt(0); var l = Kit.Cols("12,*", 14, new Border { Width = 12, Height = 12, CornerRadius = new(6), Background = ok ? Theme.Ok : Theme.Warn, VerticalAlignment = VerticalAlignment.Center }, t); Grid.SetColumn(l, 0); g.Children.Insert(0, l); return r; }
  /// <summary>Só endereços deste computador: o Shello dá acesso total aos terminais.</summary>
  public static string? Local(string s) { s = s.Trim(); if (!s.Contains("://")) s = "http://" + s; return Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u!.Host is "127.0.0.1" or "localhost" && u.UserInfo == "" ? u.GetLeftPart(UriPartial.Authority) : null; }
  public static void Browse(string url) { if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) return; if (Hub.Simulated("abrir no navegador " + url)) return; System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
}

/// <summary>Escolha de dia: mês inteiro quando cabe, senão duas semanas em cartões.</summary>
sealed class DayPicker : StackPanel {
  readonly Action<string> pick; readonly double width; readonly string value; readonly bool past; DateTime at;
  public DayPicker(string value, double width, Action<string> pick, bool allowPast = true) { this.value = value; this.width = width; this.pick = pick; past = allowPast; at = Todos.Day(value); Spacing = 8; Draw(); }
  void Draw() {
    Children.Clear(); var month = width >= 7 * 56 + 6 * 4; var today = Todos.Day(Todos.Today); var first = month ? new DateTime(at.Year, at.Month, 1) : at.AddDays(-(int)at.DayOfWeek); void Go(int n) { at = month ? first.AddMonths(n) : at.AddDays(14 * n); Draw(); }
    var t = Kit.Text(WorkUi.Cap(first.ToString(first.Year == today.Year ? "MMMM" : "MMMM yyyy", WorkUi.Br)), 20, null, 600); Children.Add(Kit.Cols("*,auto,auto", 8, t, Kit.IconButton("left", month ? "Mês anterior" : "Duas semanas antes", () => Go(-1), 56), Kit.IconButton("right", month ? "Próximo mês" : "Duas semanas depois", () => Go(1), 56)));
    Btn Cell(DateTime d, string text) { var k = Todos.Key(d); var on = k == value; var off = !past && d < today; var b = new Btn { Height = 56, CornerRadius = new(14), HorizontalAlignment = HorizontalAlignment.Stretch, Background = on ? Theme.Sel : d == today ? Theme.Hi : Kit.Clear, Content = Kit.Text(text, 17, on ? Theme.SelInk : month && d.Month != first.Month ? Theme.Mut : Theme.Ink, on || d == today ? 600 : 450), IsEnabled = !off, Opacity = off ? .35 : 1 }; AutomationProperties.SetName(b, d.ToString("d 'de' MMMM 'de' yyyy", WorkUi.Br)); return b.On(() => pick(k)); }
    if (month) {
      var c = new List<UIElement>(); foreach (var n in new[] { "dom", "seg", "ter", "qua", "qui", "sex", "sáb" }) { var x = Kit.Text(n, 15, Theme.Mut); x.HorizontalAlignment = HorizontalAlignment.Center; c.Add(x); }
      var d0 = first.AddDays(-(int)first.DayOfWeek); var rows = (int)Math.Ceiling(((int)first.DayOfWeek + DateTime.DaysInMonth(first.Year, first.Month)) / 7.0); for (int i = 0; i < rows * 7; i++) c.Add(Cell(d0.AddDays(i), d0.AddDays(i).Day.ToString())); Children.Add(Kit.Tiles(7, 4, c.ToArray()));
    } else Children.Add(Kit.Tiles(3, 6, Enumerable.Range(0, 15).Select(i => (UIElement)Cell(first.AddDays(i), first.AddDays(i).ToString("ddd d", WorkUi.Br).Replace(".", ""))).ToArray()));
  }
}
