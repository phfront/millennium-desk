using System.Numerics; using System.Runtime.InteropServices; using Microsoft.UI.Windowing; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Media.Imaging;
namespace Desk;

/// <summary>Janela única: fundo, painel (cena + barra), Ajustes, arrumar blocos, descanso e avisos, nessa ordem de camadas.</summary>
public sealed class MainWindow : Window {
  readonly Grid root = new() { Background = Theme.Back }; readonly Image backdrop = new() { Stretch = Stretch.Fill, IsHitTestVisible = false };
  readonly Grid panel = new(); public SceneHost Host { get; } = new(); public Bar Bar { get; } = new(); readonly Canvas menuLayer = new(); Border? menu; string? menuId;
  public SettingsView Settings { get; } readonly RestView rest = new(); ArrangeView? arrange; readonly bool auto;
  public nint Handle { get; } public Grid Root => root; public bool InSettings { get; private set; }
  DateTime lastTouch = DateTime.Now; ImageSource? mediaBack;
  public double W => root.ActualWidth; public double H => root.ActualHeight;

  public MainWindow(bool fresh, string? script) {
    auto = script != null; Title = "Millennium Desk"; Content = root; Handle = WinRT.Interop.WindowNative.GetWindowHandle(this); TouchKeyboard.Hwnd = Handle; AppWindow.SetIcon(Paths.Asset("icon.ico"));
    Settings = new(this) { Visibility = Visibility.Collapsed }; root.Children.Add(backdrop); root.Children.Add(Settings);
    panel.Children.Add(Host); panel.Children.Add(menuLayer); panel.Children.Add(Bar); root.Children.Add(panel);
    var toast = new Border { Height = 72, CornerRadius = new(18), Background = Theme.Sel, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 124), Opacity = 0, IsHitTestVisible = false, Translation = new(0, 140, 0), TranslationTransition = new() { Duration = TimeSpan.FromMilliseconds(300) }, OpacityTransition = new() };
    Toast.Host = toast; root.Children.Add(rest); root.Children.Add(toast); Canvas.SetZIndex(toast, 50);
    root.SizeChanged += (_, _) => Relayout(false); Scenes.Entered += (s, _) => { CloseMenu(); Theme.Apply(Theme.Skin, s.Id); Relayout(true); }; Scenes.Previewed += () => { Theme.Apply(Theme.Skin, Scenes.Current.Id); Relayout(true); }; Scenes.Changed += () => Relayout(true); Theme.Changed += Paint; Paint();
    Prefs.Changed += k => { if (k == "look") Hub.OnUi(() => { var l = Prefs.Get<LookPrefs>("look"); if (l.Skin != Theme.Skin) Theme.Apply(l.Skin, Scenes.Current.Id); if ((l.Fullscreen, l.Monitor) != placed) Place(); Relayout(true); }); };
    root.AddHandler(UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, e) => { lastTouch = DateTime.Now; Finger = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch; }), true);
    root.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.F11) { Prefs.Edit<LookPrefs>("look", "Janela mudou", l => l.Fullscreen = !l.Fullscreen); e.Handled = true; } else if (e.Key == Windows.System.VirtualKey.Escape) { if (MenuOpen) CloseMenu(); else if (InSettings) CloseSettings(); else if (Scenes.Current.Id == "cinema") Scenes.Back(); else return; e.Handled = true; } };
    AppWindow.Closing += (_, e) => { e.Cancel = true; App.Quit(); };
    Place(); if (auto) { ShowWindow(Handle, 4); SetWindowPos(Handle, 1, 0, 0, 0, 0, 0x13); } else Activate();
    Scenes.Entered += (_, _) => rest.Wake(); Pulse.Changed += () => { if (Pulse.Top is { Priority: >= 100 }) rest.Wake(); }; root.AddHandler(UIElement.KeyDownEvent, new Microsoft.UI.Xaml.Input.KeyEventHandler((_, _) => lastTouch = DateTime.Now), true); // reunião e aviso urgente acordam o painel
    Hub.Every(10, () => { if (auto || rest.On || Hub.Media.Playing || Scenes.ActiveId == "reuniao") return; var m = Prefs.Get<LookPrefs>("look").RestMinutes; if (m > 0 && DateTime.Now - lastTouch > TimeSpan.FromMinutes(m)) rest.Show(); });
    screens = Seen(); Hub.Every(3, () => { var s = Seen(); if (s == screens || s == "") return; screens = s; if (!auto) Place(); }); // monitor religado: volta para ele
    if (Scenes.LeftInMeeting) Pulse.Set("scene", new(50, "O Desk fechou na Reunião", "O som pode ter ficado como lá", "Acertar o som", () => { Pulse.Set("scene", null); Hub.Audio.Apply(Scenes.Current); }, () => Pulse.Set("scene", null))); Scenes.Entered += (_, _) => Pulse.Set("scene", null);
    root.Loaded += (_, _) => { if (fresh && !auto) new FirstRun(this).Open(); if (script != null) TestDriver.Run(this, script); };
  }
  [DllImport("user32.dll")] static extern bool IsIconic(nint h);
  public void BringUp() { ShowWindow(Handle, IsIconic(Handle) ? 9 : 5); SetForegroundWindow(Handle); }
  /// <summary>O toque dentro de um site não passa pela janela; o módulo Media avisa por aqui.</summary>
  public void Touched() => lastTouch = DateTime.Now;
  /// <summary>Monitor escolhido, senão o que fica abaixo do principal (o de toque), senão o principal.</summary>
  (bool, string) placed; string screens = ""; static string Seen() => string.Join("|", Displays());
  public void Place() {
    var l = Prefs.Get<LookPrefs>("look"); placed = (l.Fullscreen, l.Monitor); var ds = Displays(); var d = ds.FirstOrDefault(x => x.Name == l.Monitor) ?? ds.FirstOrDefault(x => !x.Primary && x.Y >= ds.First(p => p.Primary).H && x.X < ds.First(p => p.Primary).W && x.X + x.W > 0) ?? ds.First(x => x.Primary);
    AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped); var p = (OverlappedPresenter)AppWindow.Presenter;
    if (l.Fullscreen || auto) { p.SetBorderAndTitleBar(false, false); p.IsResizable = false; AppWindow.MoveAndResize(new(d.X, d.Y, d.W, d.H)); if (!auto) AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen); Frame(false); }
    else { Frame(true); p.SetBorderAndTitleBar(true, true); p.IsResizable = true; AppWindow.MoveAndResize(new(d.X + d.W / 20, d.Y + d.H / 20, d.W * 9 / 10, d.H * 9 / 10)); }
  }
  /// <summary>Na tela cheia o Windows 11 ainda arredonda os cantos e risca 1 px em volta; sem moldura, tira os dois e o estilo que os traz.</summary>
  void Frame(bool on) {
    int corner = on ? 0 : 1, color = on ? -1 : -2; DwmSetWindowAttribute(Handle, 33, ref corner, 4); DwmSetWindowAttribute(Handle, 34, ref color, 4);
    if (on) return; const long edges = 0x00C00000 | 0x00040000 | 0x00800000; SetWindowLongPtrW(Handle, -16, (nint)(GetWindowLongPtrW(Handle, -16) & ~edges)); SetWindowPos(Handle, 0, 0, 0, 0, 0, 0x37); // SWP_FRAMECHANGED sem mover nem ativar
  }
  internal void TestFullscreen() { AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen); Frame(false); SetWindowPos(Handle, 1, 0, 0, 0, 0, 0x13); }
  public record Monitor(string Name, int X, int Y, int W, int H, bool Primary);
  public static List<Monitor> Displays() { var r = new List<Monitor>(); EnumDisplayMonitors(0, 0, (h, _, _, _) => { var i = new MONITORINFOEX { cb = Marshal.SizeOf<MONITORINFOEX>() }; if (GetMonitorInfo(h, ref i)) r.Add(new(i.name, i.l, i.t, i.r - i.l, i.b - i.t, (i.flags & 1) != 0)); return true; }, 0); return r; }

  void Paint() { root.RequestedTheme = Theme.Light ? ElementTheme.Light : ElementTheme.Dark; Backdrop(mediaBack); }
  /// <summary>Fundo do Ambiente. O módulo Media manda a capa já reduzida (32 px) do que toca; null volta à paisagem.</summary>
  public void Backdrop(ImageSource? img) { mediaBack = img; var dark = Scenes.Current.Id == "cinema" && !InSettings; backdrop.Visibility = Theme.Skin == "ambiente" && !dark ? Visibility.Visible : Visibility.Collapsed; root.Background = dark ? new SolidColorBrush(Microsoft.UI.Colors.Black) : Theme.Back; backdrop.Source = img ?? DefaultBack; backdrop.Opacity = .62; }
  static BitmapImage? defaultBack; static BitmapImage DefaultBack => defaultBack ??= new(new Uri(Paths.Asset("ambient.jpg"))) { DecodePixelWidth = 32 };

  /// <summary>Área livre para os blocos, já sem a barra e o menu aberto.</summary>
  public Windows.Foundation.Rect Area { get {
    var pos = Prefs.Get<LookPrefs>("look").Bar; double x = 16, y = 16, w = W - 32, h = H - 32; if (!Bar.Showing) return new(0, 0, W, H);
    if (pos == "bottom") h -= 104; else { w -= 172; if (pos == "left") x += 172; }
    if (menu != null && Scenes.Current.Id == "cinema") { w -= MenuWidth + 12; if (pos != "right") x += MenuWidth + 12; } return new(x, y, Math.Max(50, w), Math.Max(50, h)); } }
  public void Relayout(bool animate) { if (W < 10 || H < 10) return; Backdrop(mediaBack); Bar.Layout(this); Host.Layout(Scenes.Current.Layout, Area, animate, !Bar.Showing); PlaceMenu(); if (InSettings) Shrink(); }

  // ── gavetas da barra (menu, volumes, vídeo, opções de um bloco)
  public bool MenuOpen => menu != null; public string? MenuId => menuId;
  const double MenuWidth = 376; ContentControl? menuBody;
  /// <summary>Abre um menu junto de onde se tocou: título e fechar em cima, altura do conteúdo. O mesmo id fecha; tocar fora também.</summary>
  public void OpenMenu(string id, string title, Func<UIElement> build, bool top = false) {
    if (menuId == id) { CloseMenu(); return; } CloseMenu(); menuId = id; from = top ? new(from.X, 80, from.Width, 1) : Kit.From; // top: no alto, na coluna do menu anterior, para o teclado da tela não cobrir
    var name = Kit.Text(title, 19, null, 600); var close = Kit.IconButton("x", "Fechar", CloseMenu, 56, false); var head = Kit.Cols("*,auto", 8, name, close); head.Margin = new(20, 6, 6, 0);
    menuBody = new() { Content = build(), HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch }; var scroll = Kit.Scroll(menuBody); scroll.Padding = new(16, 4, 16, 16);
    menu = new Border { Width = MenuWidth, CornerRadius = new(24), Background = Theme.Solid, BorderBrush = Theme.Hi, BorderThickness = new(1), Child = Kit.Rows("auto,*", 0, head, scroll), Shadow = new ThemeShadow(), Translation = new(0, 14, 48), Opacity = 0, OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(150) }, TranslationTransition = new() { Duration = TimeSpan.FromMilliseconds(190) } }; var mine = menu; mine.Loaded += (_, _) => Hub.Ui.TryEnqueue(() => { if (menu != mine) return; mine.Opacity = 1; mine.Translation = new(0, 0, 48); });
    var outside = new Border { Width = W, Height = H, Background = Kit.Clear }; outside.PointerPressed += (_, e) => { e.Handled = true; CloseMenu(); };
    menuLayer.Children.Add(outside); menuLayer.Children.Add(menu); menu.SizeChanged += (_, _) => PlaceMenu(); if (Scenes.Current.Id == "cinema") Relayout(true); else { PlaceMenu(); Bar.Refresh(); }
  }
  Windows.Foundation.Rect from; /// <summary>O último toque foi com o dedo.</summary>
  public bool Finger { get; private set; }
  public void RefreshMenu(Func<UIElement> build) { if (menuBody != null) menuBody.Content = build(); }
  public void CloseMenu() { if (menu is not { } old) return; foreach (var x in menuLayer.Children.Where(x => x != old).ToList()) menuLayer.Children.Remove(x); old.IsHitTestVisible = false; old.Opacity = 0; old.Translation = new(0, 8, 48); var t = Hub.Every(.17, () => menuLayer.Children.Remove(old)); t.Tick += (_, _) => t.Stop(); menu = null; menuBody = null; menuId = null; if (Scenes.Current.Id == "cinema") Relayout(true); else Bar.Refresh(); }
  void PlaceMenu() {
    if (menu == null) return; var pos = Prefs.Get<LookPrefs>("look").Bar; double left = pos == "left" ? 188 : 16, right = pos == "right" ? W - 188 : W - 16, low = pos == "bottom" ? H - 120 : H - 16, mh = menu.ActualHeight, cx = from.X + from.Width / 2, cy = from.Y + from.Height / 2; menu.MaxHeight = Math.Max(200, low - 16);
    double In(double v, double a, double b) => Math.Max(a, Math.Min(v, b)); double x, y;
    if (Scenes.Current.Id == "cinema") { x = pos == "right" ? right - MenuWidth : left; y = low - mh; } // ao lado do vídeo, que encolhe
    else if (pos == "bottom" && cy > low) { x = cx - MenuWidth / 2; y = low - mh; } else if (pos == "left" && cx < left || pos == "right" && cx > right) { x = pos == "left" ? left : right - MenuWidth; y = cy - mh / 2; }
    else { x = cx - MenuWidth / 2; y = from.Bottom + 8 + mh <= low ? from.Bottom + 8 : from.Y - 8 - mh; }
    Canvas.SetLeft(menu, In(x, left, right - MenuWidth)); Canvas.SetTop(menu, In(y, 16, low - mh));
  }
  /// <summary>Opções de um bloco (segurar o dedo nele).</summary>
  public void BlockMenu(Block b) => OpenMenu("block:" + b.Id, b.Name, () => Kit.Group([.. b.MenuItems(), Kit.Item("Ajustar", "gear", () => OpenSettings(b.SettingsArea)), Kit.Item("Mudar lugar e tamanho", "blocks", OpenArrange)]));

  // ── Ajustes: o painel encolhe para o canto e continua vivo
  public void OpenSettings(string area = "look") { CloseMenu(); if (!InSettings) { InSettings = true; Settings.Visibility = Visibility.Visible; Backdrop(mediaBack); Bar.Layout(this); Host.Layout(Scenes.Current.Layout, Area, false, !Bar.Showing); } Settings.Open(area); Shrink(); }
  public void CloseSettings() { InSettings = false; Scenes.EndPreview(); Settings.Close(); panel.Scale = Vector3.One; panel.Translation = Vector3.Zero; panel.IsHitTestVisible = true; panel.CornerRadius = new(0); panel.Background = null; Relayout(true); var t = Hub.Every(.55, () => { }); t.Tick += (_, _) => { t.Stop(); if (!InSettings) Settings.Visibility = Visibility.Collapsed; }; }
  void Shrink() { panel.ScaleTransition ??= new() { Duration = TimeSpan.FromMilliseconds(500) }; panel.TranslationTransition ??= new() { Duration = TimeSpan.FromMilliseconds(500) }; var r = Settings.Preview; var k = (float)(r.Width / W); panel.Scale = new(k, k, 1); panel.Translation = new((float)r.X, (float)r.Y, 0); panel.IsHitTestVisible = false; }
  public void OpenArrange() { CloseMenu(); if (arrange != null) return; arrange = new ArrangeView(this, Scenes.Current.Id); arrange.Closed += () => { root.Children.Remove(arrange); arrange = null; }; Canvas.SetZIndex(arrange, 20); root.Children.Add(arrange); }
  public void Rest() => rest.Show();

  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h, int a, ref int v, int size); [DllImport("user32.dll")] static extern nint GetWindowLongPtrW(nint h, int i); [DllImport("user32.dll")] static extern nint SetWindowLongPtrW(nint h, int i, nint v);
  delegate bool MonEnum(nint h, nint dc, nint r, nint p);
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MONITORINFOEX { public int cb, l, t, r, b, wl, wt, wr, wb; public uint flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; }
  [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc, nint clip, MonEnum f, nint p); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(nint h, ref MONITORINFOEX i);
  [DllImport("user32.dll")] static extern bool ShowWindow(nint h, int c); [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h); [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint a, int x, int y, int w, int c, uint f);
}
