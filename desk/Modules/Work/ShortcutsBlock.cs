using System.Runtime.InteropServices.WindowsRuntime; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Media.Imaging;
namespace Desk;

/// <summary>Desenho do atalho, igual no bloco e nos Ajustes.</summary>
static class ShortcutTile {
  static readonly Dictionary<string, BitmapImage?> images = new();
  /// <summary>Tinta que se lê sobre as duas cores.</summary>
  public static Brush Ink(Shortcut s) { double L(string h) { try { var c = Theme.Hex(h); return (.299 * c.R + .587 * c.G + .114 * c.B) / 255; } catch { return 0; } } return Theme.Brush((L(s.Color) + L(s.Color2)) / 2 > .58 ? "14161f" : "ffffff"); }
  public static Brush Back(Shortcut s) { try { return Theme.Gradient(s.Color, s.Color2); } catch { return Theme.Gradient("8c8dff", "5a67ff"); } }
  /// <summary>Imagem escolhida, senão o ícone do Windows, senão um símbolo.</summary>
  public static FrameworkElement Picture(Shortcut s, double size) {
    var host = new Grid { Width = size, Height = size, IsHitTestVisible = false }; var key = s.Image ?? (s.Type is "app" or "file" && Path.IsPathRooted(s.Target) ? s.Target : null); void Glyph() => host.Children.Add(Kit.Icon(Shortcuts.Icon(s) ?? "bolt", Math.Min(size, 40), Ink(s)));
    if (key == null) { Glyph(); return host; } if (images.TryGetValue(key, out var hit)) { if (hit != null) host.Children.Add(new Image { Source = hit, Stretch = Stretch.Uniform }); else Glyph(); return host; }
    Hub.Run("Atalhos", async () => { var b = await Task.Run(() => s.Image != null ? Shortcuts.Bytes(s.Image) : Shortcuts.FileIcon(s.Target)); BitmapImage? i = null; if (b != null) try { i = new(); using var m = new MemoryStream(b); await i.SetSourceAsync(m.AsRandomAccessStream()); } catch (Exception e) { i = null; Log.Error("Atalhos", "Imagem ilegível em " + s.Name, e); } images[key] = i; host.Children.Clear(); if (i != null) host.Children.Add(new Image { Source = i, Stretch = Stretch.Uniform }); else Glyph(); }); return host;
  }
  /// <summary>Miolo do botão no tamanho dado; note troca o nome por um aviso curto.</summary>
  public static FrameworkElement Face(Shortcut s, double w, double h, string? note = null) {
    var only = s.ImageOnly && s.Image != null && note == null; if (only) return Picture(s, Math.Max(24, Math.Min(w, h) - 16)); var t = Kit.Text(note ?? s.Name, note != null ? 15 : w < 90 ? 15 : 16, Ink(s), 600, true); t.TextAlignment = TextAlignment.Center; t.MaxLines = 2; t.LineHeight = 19; t.HorizontalAlignment = HorizontalAlignment.Center; if (note != null) t.MaxLines = 3;
    var free = h - 48; if (free < 28 || note != null) { if (w > 150 && note == null) { var l = Kit.Line(10, Picture(s, Math.Min(32, h - 16)), t); t.MaxWidth = w - 66; t.TextAlignment = TextAlignment.Left; return l; } t.MaxWidth = w - 8; return t; } t.MaxWidth = w - 8; return Kit.Pile(6, Center(Picture(s, Math.Clamp(free - 8, 28, 72))), t);
  }
  static FrameworkElement Center(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Center; return e; }
}

public sealed class ShortcutsBlock : Block {
  public override string Id => "shortcuts"; public override string Name => "Atalhos"; public override string Icon => "bolt"; public override string SettingsArea => "shortcuts";
  readonly Grid root = new(); double w = 390, h = 250; bool shown, dirty = true; long asking, opening; DispatcherTimer? wait;
  public ShortcutsBlock() { Shortcuts.Changed += () => Hub.OnUi(Draw); Prefs.Changed += k => { if (k == "shortcuts") Hub.OnUi(Draw); }; Theme.Changed += Draw; }
  protected override FrameworkElement Create() => root;
  public override void Resize(double width, double height) { w = width; h = height; Draw(); }
  public override void Shown(bool v) { shown = v; if (v) { if (dirty) Draw(); } else { wait?.Stop(); asking = opening = 0; dirty = true; } }
  void After(double s) { wait?.Stop(); wait = Hub.Every(s, () => { wait!.Stop(); asking = opening = 0; Draw(); }); }
  void Draw() {
    if (!shown) { dirty = true; return; } dirty = false; var (cols, rows) = Shortcuts.Grid; var pad = h < 130 ? 8.0 : 14; var gap = 8.0; var title = h >= 300; var top = title ? 40.0 : 0; double cw = Math.Max(56, (w - 2 - pad * 2 - gap * (cols - 1)) / cols), ch = Math.Max(56, (h - 2 - pad * 2 - top - gap * (rows - 1)) / rows);
    var all = Shortcuts.List(); var g = new Grid { ColumnSpacing = gap, RowSpacing = gap }; for (int i = 0; i < cols; i++) g.ColumnDefinitions.Add(new() { Width = new(cw) }); for (int i = 0; i < rows; i++) g.RowDefinitions.Add(new() { Height = new(ch) });
    for (int i = 0; i < cols * rows; i++) { var slot = i; var s = all.FirstOrDefault(x => x.Slot == slot); var b = new Btn { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, CornerRadius = new(Math.Min(16, ch / 4)) };
      if (s == null) { b.Background = Theme.Fill; b.Content = Kit.Icon("plus", 22, Theme.Mut); b.Opacity = .6; AutomationProperties.SetName(b, $"Adicionar atalho no lugar {slot + 1}"); b.On(() => { ShortcutsPage.NewAt = slot; App.Main.OpenSettings("shortcuts"); }); }
      else { b.Background = ShortcutTile.Back(s); b.Content = ShortcutTile.Face(s, cw, ch, asking == s.Id ? "Toque de novo para abrir" : opening == s.Id ? "Abrindo" : null); if (asking == s.Id) { b.BorderThickness = new(3); b.BorderBrush = Theme.Ink; } AutomationProperties.SetName(b, s.Name); b.On(() => Tap(s)); WorkUi.Hold(b, () => Menu(s)); }
      Grid.SetColumn(b, i % cols); Grid.SetRow(b, i / cols); g.Children.Add(b); }
    var view = new ScrollViewer { Content = g, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden }; root.Padding = new(pad); root.Children.Clear(); root.Children.Add(title ? Kit.Rows("30,*", 10, Kit.Text("Atalhos", 19, null, 600), view) : view);
  }
  void Tap(Shortcut s) {
    if (opening == s.Id) return; if (s.Confirm && asking != s.Id) { asking = s.Id; opening = 0; Draw(); After(4); return; } asking = 0; opening = s.Id; Draw(); After(1.5);
    Hub.Run("Atalhos", async () => { if (await Shortcuts.Run(s) is { } bad) { opening = 0; Draw(); Toast.Show(bad); } });
  }
  static void Menu(Shortcut s) { App.Main.CloseMenu(); App.Main.OpenMenu("shortcut", s.Name, () => Kit.Pile(10, Kit.Group(Kit.Item("Editar", "edit", () => { ShortcutsPage.Selected = s.Id; App.Main.OpenSettings("shortcuts"); }), Kit.Item("Tirar da grade", "minus", () => { App.Main.CloseMenu(); Shortcuts.TakeOut(s.Id); })), Kit.Group(Kit.Item("Excluir", "trash", () => { App.Main.CloseMenu(); Shortcuts.Delete(s.Id); }, "bad")))); }
}
