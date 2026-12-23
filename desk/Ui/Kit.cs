using System.Numerics; using Microsoft.UI.Input; using Microsoft.UI.Text; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Input; using Microsoft.UI.Xaml.Markup; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Shapes; using Windows.UI.Text; using Path = Microsoft.UI.Xaml.Shapes.Path;
namespace Desk;

/// <summary>Botão sem o visual padrão do Windows: fundo, canto e conteúdo são seus; afunda ao toque.</summary>
public class Btn : Button {
  static readonly ControlTemplate T = (ControlTemplate)XamlReader.Load("""<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"><Grid><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="CommonStates"><VisualState x:Name="Normal"/><VisualState x:Name="PointerOver"><VisualState.Setters><Setter Target="Over.Opacity" Value="1"/></VisualState.Setters></VisualState><VisualState x:Name="Pressed"/><VisualState x:Name="Disabled"/></VisualStateGroup></VisualStateManager.VisualStateGroups><Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="{TemplateBinding CornerRadius}" Padding="{TemplateBinding Padding}"><ContentPresenter Content="{TemplateBinding Content}" Foreground="{TemplateBinding Foreground}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}"/></Border><Border x:Name="Over" Opacity="0" IsHitTestVisible="False" Background="#1f8a8f99" CornerRadius="{TemplateBinding CornerRadius}"/></Grid></ControlTemplate>""");
  internal bool Suppress;
  /// <summary>Um "segurar" acabou de agir: soltar o dedo não pode virar clique em nenhum botão de dentro.</summary>
  internal static bool Held;
  public Btn() {
    ProtectedCursor = Kit.Hand; Template = T; Background = Kit.Clear; BorderThickness = new(0); CornerRadius = new(16); Padding = new(0); Foreground = Theme.Ink; FontFamily = Kit.Txt; FontSize = 17; FontWeight = FontWeights.SemiBold; MinWidth = 0; MinHeight = 0; UseSystemFocusVisuals = true;
    HorizontalContentAlignment = HorizontalAlignment.Center; VerticalContentAlignment = VerticalAlignment.Center; ScaleTransition = new Vector3Transition { Duration = TimeSpan.FromMilliseconds(110) };
    SizeChanged += (_, e) => CenterPoint = new((float)e.NewSize.Width / 2, (float)e.NewSize.Height / 2, 0);
    void Up(object s, PointerRoutedEventArgs e) => Scale = Vector3.One;
    AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => { Suppress = Held = false; if (IsEnabled) Scale = new(.97f, .97f, 1); }), true);
    foreach (var ev in new[] { PointerReleasedEvent, PointerCanceledEvent, PointerCaptureLostEvent, PointerExitedEvent }) AddHandler(ev, new PointerEventHandler(Up), true);
    IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : .42; Loaded += (_, _) => { if (!IsEnabled) Opacity = .42; };
  }
  /// <summary>Clique que ignora o toque que virou "segurar".</summary>
  public Btn On(Action a) { Click += (_, _) => { if (Suppress || Held) { Suppress = Held = false; return; } Kit.Mark(this); try { a(); } catch (Exception e) { Log.Error("Toque", e.Message, e); Toast.Show("Algo deu errado. Veja em Ajustes, Sistema."); } }; return this; }
}

/// <summary>Controle deslizante para dedo, de 0 a 1. Só o arraste muda o valor: esbarrar no trilho não faz nada.</summary>
public class Fader : Grid {
  readonly Border fill = new() { Height = 8, CornerRadius = new(4), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
  readonly Ellipse thumb = new() { Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Fill = new SolidColorBrush(Microsoft.UI.Colors.White), StrokeThickness = 1 };
  double v, from, x0; bool drag, moved;
  /// <summary>Durante o arraste.</summary>
  public event Action<double>? Changed;
  /// <summary>Ao soltar.</summary>
  public event Action<double>? Committed;
  public bool Dragging => drag;
  public double Value { get => v; set { if (drag) return; v = Math.Clamp(value, 0, 1); Draw(); } }
  public Fader(string name, double value = 0) {
    Height = 64; MinWidth = 100; Background = Kit.Clear; ManipulationMode = ManipulationModes.None; AutomationProperties.SetName(this, name);
    ProtectedCursor = Kit.Hand; fill.Background = Theme.Ink; thumb.Stroke = Theme.Hi; Children.Add(new Border { Height = 8, CornerRadius = new(4), Background = Theme.Hi, VerticalAlignment = VerticalAlignment.Center }); Children.Add(fill); Children.Add(thumb); v = Math.Clamp(value, 0, 1);
    SizeChanged += (_, _) => Draw();
    PointerPressed += (_, e) => { Kit.Claim(e); drag = true; moved = false; from = v; x0 = e.GetCurrentPoint(this).Position.X; CapturePointer(e.Pointer); e.Handled = true; }; PointerMoved += (_, e) => { if (drag) { Move(e); e.Handled = true; } };
    void End() { if (!drag) return; drag = false; if (moved) Committed?.Invoke(v); } PointerReleased += (_, e) => { End(); e.Handled = true; }; PointerCanceled += (_, _) => End(); PointerCaptureLost += (_, _) => End();
  }
  void Move(PointerRoutedEventArgs e) => To(e.GetCurrentPoint(this).Position.X);
  void To(double x) { if (!moved) { if (Math.Abs(x - x0) < 6) return; moved = true; x0 = x; } var n = Math.Round(Math.Clamp(from + (x - x0) / Math.Max(1, ActualWidth - 32), 0, 1), 2); if (n == v) return; v = n; Draw(); Changed?.Invoke(v); }
  /// <summary>Roteiro: encosta em x (0 a 1 do trilho) e, se pedido, arrasta.</summary>
  internal void Test(double at, double by) { drag = true; moved = false; from = v; x0 = at * ActualWidth; To(x0 + 2); if (by != 0) { To(x0 + Math.Sign(by) * 7); To(x0 + by * (ActualWidth - 32)); } drag = false; if (moved) Committed?.Invoke(v); }
  void Draw() { var x = Math.Max(0, ActualWidth - 32) * v; thumb.Margin = new(x, 0, 0, 0); fill.Width = x + 16; }
}

/// <summary>Peças da interface. Tudo que é tocável tem pelo menos 56 px; texto nunca abaixo de 15 px.</summary>
public static class Kit {
  internal static readonly InputCursor Hand = InputSystemCursor.Create(InputSystemCursorShape.Hand);
  static readonly System.Reflection.PropertyInfo? CursorOf = typeof(UIElement).GetProperty("ProtectedCursor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
  /// <summary>Cursor do mouse em peça que não é Btn (arrastar, redimensionar).</summary>
  public static void Cursor(UIElement e, InputSystemCursorShape s) => CursorOf?.SetValue(e, InputSystemCursor.Create(s));
  internal static bool HasCursor(UIElement e) => CursorOf?.GetValue(e) != null;
  /// <summary>Lugar do último toque que agiu, na janela: a gaveta abre junto dele.</summary>
  internal static Windows.Foundation.Rect From;
  internal static void Mark(FrameworkElement e) { try { if (e.IsLoaded) From = e.TransformToVisual(null).TransformBounds(new(0, 0, e.ActualWidth, e.ActualHeight)); } catch { } }
  public static readonly SolidColorBrush Clear = new(Microsoft.UI.Colors.Transparent);
  public static readonly FontFamily Txt = new("Segoe UI Variable Text, Segoe UI"), Disp = new("Segoe UI Variable Display, Segoe UI"), Anton = new("ms-appx:///Assets/Anton.ttf#Anton");
  static readonly Dictionary<string, string> IconData = new() {
    ["sun"] = "M8,12a4,4 0 1 0 8,0a4,4 0 1 0 -8,0M12,2v2M12,20v2M2,12h2M20,12h2M5,5l1.4,1.4M17.6,17.6L19,19M5,19l1.4,-1.4M17.6,6.4L19,5", ["headset"] = "M4,14v-2a8,8 0 0 1 16,0v2M4,14h3v6H6a2,2 0 0 1 -2,-2zM20,14h-3v6h1a2,2 0 0 0 2,-2z", ["target"] = "M3,12a9,9 0 1 0 18,0a9,9 0 1 0 -18,0M8,12a4,4 0 1 0 8,0a4,4 0 1 0 -8,0",
    ["film"] = "M4,5h16a2,2 0 0 1 2,2v10a2,2 0 0 1 -2,2H4a2,2 0 0 1 -2,-2V7a2,2 0 0 1 2,-2zM10,9l5,3l-5,3z", ["mic"] = "M12,2a3,3 0 0 1 3,3v6a3,3 0 0 1 -6,0V5a3,3 0 0 1 3,-3zM5,11a7,7 0 0 0 14,0M12,18v4", ["micoff"] = "M9,9v2a3,3 0 0 0 5,2.2M15,10V5a3,3 0 0 0 -5.8,-1M5,11a7,7 0 0 0 11.5,5.4M19,11a7,7 0 0 1 -.6,2.8M12,18v4M3,3l18,18",
    ["moon"] = "M20,14.5A8.5,8.5 0 1 1 9.5,4a7,7 0 0 0 10.5,10.5z", ["menu"] = "M4,7h16M4,12h16M4,17h16", ["stop"] = "M8,6h8a2,2 0 0 1 2,2v8a2,2 0 0 1 -2,2H8a2,2 0 0 1 -2,-2V8a2,2 0 0 1 2,-2z", ["up"] = "M5,15l7,-7l7,7", ["down"] = "M5,9l7,7l7,-7", ["left"] = "M15,5l-7,7l7,7", ["right"] = "M9,5l7,7l-7,7", ["check"] = "M4,12l6,6L20,6",
    ["pause"] = "M8,5v14M16,5v14", ["play"] = "M7,4l13,8l-13,8z", ["music"] = "M9,18V5l11,-2v13M3,18a3,3 0 1 0 6,0a3,3 0 1 0 -6,0M14,16a3,3 0 1 0 6,0a3,3 0 1 0 -6,0", ["speaker"] = "M4,9v6h4l5,4V5L8,9zM16.5,9a4,4 0 0 1 0,6M19,6.5a8,8 0 0 1 0,11", ["next"] = "M5,5l10,7l-10,7zM19,5v14", ["prev"] = "M19,5l-10,7l10,7zM5,5v14",
    ["chat"] = "M4,4h16v11l-4,4h-4l-3,3v-3H4z", ["look"] = "M6,4h12a3,3 0 0 1 3,3v10a3,3 0 0 1 -3,3H6a3,3 0 0 1 -3,-3V7a3,3 0 0 1 3,-3zM3,15h18", ["blocks"] = "M5,4h4a2,2 0 0 1 2,2v12a2,2 0 0 1 -2,2H5a2,2 0 0 1 -2,-2V6a2,2 0 0 1 2,-2zM15,4h5v6h-6v-5zM14,13h7v7h-7z", ["sounds"] = "M4,10v4M8,6v12M12,9v6M16,4v16M20,10v4", ["bolt"] = "M13,2L5,14h6l-1,8l8,-12h-6z", ["gear"] = "M4,7h10M18,7h2M4,17h2M10,17h10M14,7a2,2 0 1 0 4,0a2,2 0 1 0 -4,0M6,17a2,2 0 1 0 4,0a2,2 0 1 0 -4,0",
    ["back"] = "M19,12H5M11,6l-6,6l6,6", ["plus"] = "M12,5v14M5,12h14", ["minus"] = "M5,12h14", ["x"] = "M6,6l12,12M18,6L6,18", ["spark"] = "M12,3l2,7l7,2l-7,2l-2,7l-2,-7l-7,-2l7,-2z", ["chart"] = "M4,19V5M4,19h16M8,15l4,-5l3,3l5,-7", ["chip"] = "M7,7h10v10H7zM10,3v4M14,3v4M10,17v4M14,17v4M3,10h4M3,14h4M17,10h4M17,14h4", ["trash"] = "M4,7h16M9,7V4h6v3M6,7l1,13h10l1,-13", ["edit"] = "M4,20l1,-4L16,5l3,3L8,19z", ["calendar"] = "M4,6h16v14H4zM4,10h16M8,3v4M16,3v4", ["repeat"] = "M4,12a8,8 0 0 1 14,-5l2,2M20,4v5h-5M20,12a8,8 0 0 1 -14,5l-2,-2M4,20v-5h5", ["lock"] = "M6,11h12v9H6zM8,11V8a4,4 0 0 1 8,0v3", ["star"] = "M12,3l2.8,5.8l6.2,.9l-4.5,4.4l1,6.2L12,17.4l-5.5,2.9l1,-6.2L3,9.7l6.2,-.9z", ["reload"] = "M20,12a8,8 0 1 1 -2.5,-5.8M20,3v5h-5", ["home"] = "M4,11l8,-7l8,7v9h-5v-6H9v6H4z", ["expand"] = "M4,9V4h5M20,9V4h-5M4,15v5h5M20,15v5h-5", ["tag"] = "M4,4h8l8,8l-8,8l-8,-8zM8,8h.1", ["filter"] = "M4,5h16l-6,8v6l-4,-2v-4z", ["power"] = "M12,3v9M7,6a8,8 0 1 0 10,0", ["folder"] = "M3,6h6l2,2h10v11H3z", ["globe"] = "M3,12a9,9 0 1 0 18,0a9,9 0 1 0 -18,0M3,12h18M12,3c-5,5 -5,13 0,18c5,-5 5,-13 0,-18" };
  public static FrameworkElement Icon(string name, double size = 26, Brush? brush = null, double stroke = 1.7) {
    var p = new Path { Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.TryGetValue(name, out var d) ? d : IconData["spark"]), Stroke = brush ?? Theme.Ink, StrokeThickness = stroke, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    var c = new Canvas { Width = 24, Height = 24 }; c.Children.Add(p); return new Viewbox { Width = size, Height = size, Child = c, IsHitTestVisible = false };
  }
  public static TextBlock Text(string s, double size = 17, Brush? brush = null, int weight = 400, bool wrap = false) => new() { Text = s, FontSize = size, Foreground = brush ?? Theme.Ink, FontWeight = new FontWeight((ushort)weight), FontFamily = size >= 24 ? Disp : Txt, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
  public static TextBlock H1(string s) { var t = Text(s, 32, null, 600); t.Margin = new(0, 0, 0, 22); return t; }
  public static TextBlock H2(string s, bool first = false) { var t = Text(s, 19, null, 600); t.Margin = new(0, first ? 0 : 30, 0, 12); return t; }
  public static TextBlock Note(string s) { var t = Text(s, 16, Theme.Mut, 400, true); t.Margin = new(0, -4, 0, 14); return t; }
  public static StackPanel Stack(params UIElement[] c) => Pile(0, c);
  public static StackPanel Pile(double gap, params UIElement[] c) { var p = new StackPanel { Spacing = gap }; foreach (var e in c) p.Children.Add(e); return p; }
  public static StackPanel Line(double gap, params UIElement[] c) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = gap }; foreach (var e in c) { if (e is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(e); } return p; }
  /// <summary>Colunas em Grid. spec: "*,auto,200".</summary>
  public static Grid Cols(string spec, double gap, params UIElement[] c) { var g = new Grid { ColumnSpacing = gap }; foreach (var s in spec.Split(',')) g.ColumnDefinitions.Add(new() { Width = Len(s) }); for (int i = 0; i < c.Length; i++) { Grid.SetColumn((FrameworkElement)c[i], i % g.ColumnDefinitions.Count); g.Children.Add(c[i]); } return g; }
  public static Grid Rows(string spec, double gap, params UIElement[] c) { var g = new Grid { RowSpacing = gap }; foreach (var s in spec.Split(',')) g.RowDefinitions.Add(new() { Height = Len(s) }); for (int i = 0; i < c.Length; i++) { Grid.SetRow((FrameworkElement)c[i], i); g.Children.Add(c[i]); } return g; }
  static GridLength Len(string s) => s == "auto" ? GridLength.Auto : s.EndsWith('*') ? new(s.Length > 1 ? double.Parse(s[..^1], System.Globalization.CultureInfo.InvariantCulture) : 1, GridUnitType.Star) : new(double.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
  /// <summary>Grade de colunas iguais que quebra em linhas.</summary>
  public static Grid Tiles(int cols, double gap, params UIElement[] c) { var g = new Grid { ColumnSpacing = gap, RowSpacing = gap }; for (int i = 0; i < cols; i++) g.ColumnDefinitions.Add(new()); for (int i = 0; i < (c.Length + cols - 1) / cols; i++) g.RowDefinitions.Add(new() { Height = GridLength.Auto }); for (int i = 0; i < c.Length; i++) { var f = (FrameworkElement)c[i]; Grid.SetColumn(f, i % cols); Grid.SetRow(f, i / cols); g.Children.Add(f); } return g; }
  /// <summary>Botão comum de 64 px. kind: "" neutro, "main" principal, "bad" destrutivo.</summary>
  public static Btn Button(string text, Action a, string kind = "", string? icon = null) {
    Brush ink = kind == "main" ? Theme.SelInk : kind == "bad" ? Theme.Bad : Theme.Ink; var t = Text(text, 17, ink, 600);
    var b = new Btn { Height = 64, Padding = new(22, 0, 22, 0), Background = kind == "main" ? Theme.Sel : Theme.Fill, Content = icon != null ? Line(10, Icon(icon, 24, ink), t) : t }; AutomationProperties.SetName(b, text); return b.On(a);
  }
  /// <summary>Linha de menu: ícone, texto e, à direita, um detalhe opcional. kind "bad" para o que exclui.</summary>
  public static Btn Item(string text, string icon, Action a, string kind = "", string? note = null) {
    Brush ink = kind == "bad" ? Theme.Bad : Theme.Ink; var g = Cols("24,*,auto", 16, Icon(icon, 22, kind == "bad" ? Theme.Bad : Theme.Mut), Text(text, 17, ink, 500), Text(note ?? "", 15, Theme.Mut));
    var b = new Btn { Height = 56, Padding = new(16, 0, 16, 0), CornerRadius = new(14), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = g }; AutomationProperties.SetName(b, text); return b.On(a);
  }
  /// <summary>Linhas de menu juntas num cartão só.</summary>
  public static Border Group(params UIElement[] items) => new() { CornerRadius = new(18), Background = Theme.Fill, Padding = new(4), Child = Pile(0, items) };
  /// <summary>Título pequeno de uma parte do menu.</summary>
  public static TextBlock Label(string s) { var t = Text(s, 15, Theme.Mut, 600); t.Margin = new(4, 8, 0, -2); return t; }
  public static Btn IconButton(string icon, string name, Action a, double size = 64, bool filled = true) { var b = new Btn { Width = size, Height = size, Background = filled ? Theme.Fill : Clear, Content = Icon(icon) }; AutomationProperties.SetName(b, name); return b.On(a); }
  /// <summary>Opções lado a lado, uma escolhida.</summary>
  public static Border Seg<T>(IEnumerable<(T Value, string Label)> options, T value, Action<T> pick, bool stretch = false) {
    var g = new Grid { ColumnSpacing = 4 }; int i = 0;
    foreach (var (v, l) in options) { var on = EqualityComparer<T>.Default.Equals(v, value); g.ColumnDefinitions.Add(new() { Width = stretch ? new(1, GridUnitType.Star) : GridLength.Auto }); var b = new Btn { Height = 56, MinWidth = stretch ? 0 : 84, Padding = stretch ? new(6, 0, 6, 0) : new(18, 0, 18, 0), CornerRadius = new(14), Background = on ? (Theme.Light ? Theme.Sel : Theme.Hi) : Clear, HorizontalAlignment = HorizontalAlignment.Stretch, Content = Text(l, 17, on ? (Theme.Light ? Theme.SelInk : Theme.Ink) : Theme.Mut, on ? 600 : 500) }; AutomationProperties.SetName(b, l); if (!on) b.On(() => pick(v)); else Kit.Cursor(b, InputSystemCursorShape.Arrow); Grid.SetColumn(b, i++); g.Children.Add(b); }
    return new Border { CornerRadius = new(18), Background = Theme.Fill, Padding = new(4), Child = g };
  }
  public static Btn Toggle(string name, bool on, Action<bool> set) {
    var dot = new Ellipse { Width = 28, Height = 28, Fill = on ? Theme.SelInk : new SolidColorBrush(Microsoft.UI.Colors.White), HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new(5) };
    var b = new Btn { Width = 72, Height = 64, Content = new Border { Width = 68, Height = 38, CornerRadius = new(19), Background = on ? Theme.Sel : Theme.Hi, Child = dot } }; AutomationProperties.SetName(b, name); return b.On(() => set(!on));
  }
  /// <summary>Linha de ajuste de 80 px: título, explicação curta e controle(s) à direita.</summary>
  public static Border Row(string title, string? sub, params UIElement[] controls) => Row(title, sub, false, controls);
  public static Border Row(string title, string? sub, bool first, params UIElement[] controls) {
    var t = Stack(Text(title, 17, null, 500, true)); if (!string.IsNullOrEmpty(sub)) t.Children.Add(Text(sub, 15, Theme.Mut, 400, true)); t.VerticalAlignment = VerticalAlignment.Center;
    return new Border { MinHeight = 80, BorderBrush = Theme.Edge, BorderThickness = new(0, first ? 0 : 1, 0, 0), Child = Cols("*,auto", 20, t, Line(12, controls)) };
  }
  /// <summary>Linha com volume: rótulo, deslizante e número. changed a cada movimento, done ao soltar.</summary>
  public static Grid Volume(string label, string? sub, double value, Action<double> changed, Action<double>? done = null) {
    var n = Text($"{value * 100:0}", 17, null, 500); n.HorizontalAlignment = HorizontalAlignment.Right; var f = new Fader(label, value); f.Changed += v => { n.Text = $"{v * 100:0}"; changed(v); }; if (done != null) f.Committed += done;
    var t = Stack(Text(label, 17, null, 500)); if (sub != null) t.Children.Add(Text(sub, 15, Theme.Mut)); t.VerticalAlignment = VerticalAlignment.Center; var g = Cols("190,*,44", 18, t, f, n); g.MinHeight = 72; return g;
  }
  /// <summary>Opção que liga e desliga, com fundo cheio quando ligada.</summary>
  public static Btn Chip(string label, bool on, Action a, string? icon = null, bool center = false) { Brush k = on ? Theme.SelInk : Theme.Mut; var t = Text(label, 17, k, on ? 600 : 500); var b = new Btn { Height = 64, Padding = new(18, 0, 18, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left, Background = on ? Theme.Sel : Theme.Fill, Content = icon != null ? Line(12, Icon(icon, 24, k), t) : t }; AutomationProperties.SetName(b, label); return b.On(a); }
  /// <summary>Campo de texto de 64 px. Salva ao sair ou no Enter; Esc volta; vazio volta ao anterior (a não ser que allowEmpty).</summary>
  public static TextBox Input(string name, string value, Action<string>? save, string placeholder = "", int max = 200, bool allowEmpty = false) {
    var b = new TextBox { Text = value, PlaceholderText = placeholder, MaxLength = max, Height = 64, FontSize = 17, FontFamily = Txt, Padding = new(18, 20, 18, 0), CornerRadius = new(16), BorderThickness = new(0), Background = Theme.Fill, Foreground = Theme.Ink, PlaceholderForeground = Theme.Mut };
    foreach (var (k, v) in new (string, Brush)[] { ("TextControlBackgroundPointerOver", Theme.Fill), ("TextControlBackgroundFocused", Theme.Hi), ("TextControlForegroundFocused", Theme.Ink), ("TextControlForegroundPointerOver", Theme.Ink), ("TextControlPlaceholderForegroundFocused", Theme.Mut), ("TextControlPlaceholderForegroundPointerOver", Theme.Mut), ("TextControlBorderBrushFocused", Clear), ("TextControlBorderBrushPointerOver", Clear) }) b.Resources[k] = v;
    b.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0); AutomationProperties.SetName(b, name); var last = value;
    b.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) => { if (e.Pointer.PointerDeviceType == PointerDeviceType.Touch) TouchKeyboard.Show(); }), true);
    if (save != null) { b.LostFocus += (_, _) => { var v = b.Text.Trim(); if (v == last) return; if (v == "" && !allowEmpty) { b.Text = last; return; } last = v; save(v); }; b.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Escape) { b.Text = last; e.Handled = true; } if (e.Key == Windows.System.VirtualKey.Enter && !b.AcceptsReturn) { e.Handled = true; var v = b.Text.Trim(); if (v != last && (v != "" || allowEmpty)) { last = v; save(v); } } }; }
    return b;
  }
  static (uint Id, ulong At) claimed;
  /// <summary>O elemento mais de dentro fica com o "segurar"; os de fora ignoram o mesmo toque.</summary>
  internal static bool Claim(PointerRoutedEventArgs x) { var q = x.GetCurrentPoint(null); var k = (q.PointerId, q.Timestamp); if (claimed == k) return false; claimed = k; return true; }
  /// <summary>Botão em que toque demorado continua sendo toque: o "segurar" de quem está em volta não age.</summary>
  public static void NoHold(FrameworkElement e) => e.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, x) => Claim(x)), true);
  /// <summary>Segurar o dedo (ou botão direito). Cancela se mover mais de 10 px. O clique do Btn é ignorado.</summary>
  public static void OnHold(FrameworkElement e, Action a, int ms = 500) {
    var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; Windows.Foundation.Point p = default;
    t.Tick += (_, _) => { t.Stop(); Btn.Held = true; From = new(p.X, p.Y, 0, 0); a(); };
    e.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, x) => { if (x.OriginalSource is WebView2 || !Claim(x)) return; p = x.GetCurrentPoint(null).Position; if (!x.GetCurrentPoint(e).Properties.IsRightButtonPressed) t.Start(); }), true);
    e.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, x) => { var q = x.GetCurrentPoint(null).Position; if (Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) > 10) t.Stop(); }), true);
    foreach (var ev in new[] { UIElement.PointerReleasedEvent, UIElement.PointerCanceledEvent, UIElement.PointerCaptureLostEvent, UIElement.PointerExitedEvent }) e.AddHandler(ev, new PointerEventHandler((_, _) => t.Stop()), true);
    e.RightTapped += (_, x) => { if (x.OriginalSource is WebView2) return; x.Handled = true; if (x.PointerDeviceType != PointerDeviceType.Mouse) return; t.Stop(); var q = x.GetPosition(null); From = new(q.X, q.Y, 0, 0); a(); };
  }
  /// <summary>Medidor fino: rótulo, barra e valor.</summary>
  public static Grid Meter(string label, double value, string? text = null, bool alert = false, double labelWidth = 86) {
    var bar = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center }; bar.ColumnDefinitions.Add(new() { Width = new(Math.Max(.001, value), GridUnitType.Star) }); bar.ColumnDefinitions.Add(new() { Width = new(Math.Max(.001, 1 - value), GridUnitType.Star) });
    var bg = new Border { CornerRadius = new(3), Background = Theme.Hi }; Grid.SetColumnSpan(bg, 2); bar.Children.Add(bg); bar.Children.Add(new Border { CornerRadius = new(3), Background = alert ? Theme.Bad : Theme.Accent }); var n = Text(text ?? $"{value * 100:0}%", 17, null, 450); n.HorizontalAlignment = HorizontalAlignment.Right; return Cols($"{labelWidth},*,auto", 12, Text(label, 16, Theme.Mut), bar, n);
  }
  public static ScrollViewer Scroll(UIElement c, double pad = 0) => new() { Content = c, Padding = new(pad), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollMode = ScrollMode.Disabled };
}
public static class TouchKeyboard { internal static nint Hwnd; public static void Show() { try { Windows.UI.ViewManagement.InputPaneInterop.GetForWindow(Hwnd).TryShow(); } catch { } } }

/// <summary>Aviso de baixo, com Desfazer opcional. Some em 6 s.</summary>
public static class Toast {
  internal static Border? Host; static DispatcherTimer? timer;
  public static string? LastText { get; private set; }
  public static void Show(string message, Action? undo = null) => Hub.OnUi(() => {
    if (message == "") return; LastText = message; if (Host == null) return; var t = Kit.Text(message, 17, Theme.SelInk, 500); t.MaxWidth = 700; var line = Kit.Line(22, t);
    if (undo != null) { var b = new Btn { Height = 60, Padding = new(22, 0, 22, 0), CornerRadius = new(14), Background = Theme.Brush("7f7f7f", .22), Content = Kit.Text("Desfazer", 17, Theme.SelInk, 700) }; AutomationProperties.SetName(b, "Desfazer"); b.On(() => { try { undo(); Show("Desfeito"); } catch (UndoStale) { Show("Isso já mudou de novo. Mantive o mais novo."); } }); line.Children.Add(b); }
    Host.Child = line; Host.Padding = new(24, 0, undo != null ? 6 : 24, 0); Host.Translation = new(0, 0, 0); Host.Opacity = 1; Host.IsHitTestVisible = true; timer?.Stop(); timer = Hub.Every(6, () => { timer!.Stop(); Host.Translation = new(0, 140, 0); Host.Opacity = 0; Host.IsHitTestVisible = false; });
  });
}
