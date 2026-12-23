using System.Net.Http; using System.Text.RegularExpressions; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media; using Microsoft.Web.WebView2.Core;
namespace Desk;

/// <summary>Ajustes do Shello (chave "shello", formato da 0.1).</summary>
public class ShelloPrefs {
  /// <summary>Onde o Shello inteiro abre: "grid" no meio da tela, "drawer" na gaveta ao lado.</summary>
  public string Mode { get; set; } = "grid";
  /// <summary>O que o bloco mostra: "summary" (sessões e limites) ou "limits".</summary>
  public string GridView { get; set; } = "summary";
  public string Url { get; set; } = "http://127.0.0.1:7681"; public double Zoom { get; set; } = 1.15;
}

/// <summary>O Desk só exibe o Shello: confere se ele está no ar, conta quem espera e abre as telas dele.</summary>
public static class Shello {
  static readonly HttpClient http = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(3) }; static ShelloLayer? layer; static ShelloPage? watcher; static bool busy;
  /// <summary>null até a primeira resposta.</summary>
  public static bool? Online { get; private set; } public static int Waiting { get; private set; }
  /// <summary>Na thread da tela.</summary>
  public static event Action? Changed;
  public static ShelloPrefs P => Prefs.Get<ShelloPrefs>("shello"); public static string Url => WorkUi.Local(P.Url) ?? "http://127.0.0.1:7681";
  public static string BlockUrl => $"{Url}/?embed#{(P.GridView == "limits" ? "limites-mini" : "resumo")}";
  public static bool Trusted(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && x.GetLeftPart(UriPartial.Authority) == new Uri(Url).GetLeftPart(UriPartial.Authority);
  public static void Start() { Hub.Every(5, () => Hub.Run("Claude", Probe)); Hub.Run("Claude", Probe); var url = Url; Prefs.Changed += k => { if (k == "shello") Hub.OnUi(() => { if (Url != url) { url = Url; Online = null; Hub.Run("Claude", Probe); } Changed?.Invoke(); }); };
    var t = Hub.Every(8, () => { if (ShelloBlock.Page.Started) return; watcher = new(BlockUrl, true) { Width = 320, Height = 320, Opacity = 0, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; App.Main.Root.Children.Insert(0, watcher); watcher.Open(); }); t.Tick += (_, _) => t.Stop(); } // cena sem o bloco: a contagem precisa de uma página aberta
  /// <summary>Qualquer resposta HTTP vale como no ar.</summary>
  public static async Task Probe() { if (busy) return; busy = true; bool up; try { using var r = await http.SendAsync(new(HttpMethod.Head, Url + "/")); up = true; } catch { up = false; } finally { busy = false; } Mark(up); }
  internal static void Mark(bool up) { if (Online == up) return; Online = up; if (!up) Count(0); Changed?.Invoke(); }
  /// <summary>O Shello põe "(n)" no título quando há sessão esperando.</summary>
  internal static void Title(ShelloPage from, string title) { if (watcher != null && ShelloBlock.Page.Started) { App.Main.Root.Children.Remove(watcher); watcher.Drop(); watcher = null; } if (from != ShelloBlock.Page && from != watcher) return; Count(Regex.Match(title, @"^\((\d+)\)") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0); }
  /// <summary>true quando a página pede o token do Shello.</summary>
  public static bool Locked { get; private set; }
  internal static void Door(ShelloPage from, bool shut) { if (from != ShelloBlock.Page && from != watcher || shut == Locked) return; Locked = shut; Changed?.Invoke(); }
  public static string Status => Online switch { false => "Fora do ar", null => "Conectando", _ => Locked ? "Entre com o token do Shello" : Waiting switch { 0 => "Ninguém esperando", 1 => "1 sessão espera você", var n => $"{n} sessões esperam você" } };
  static void Count(int n) { if (n == Waiting) return; Waiting = n; Pulse.Set("claude", n == 0 ? null : new(40, "Claude está esperando", n == 1 ? "1 sessão espera você" : $"{n} sessões esperam você", "Abrir", () => Open())); Changed?.Invoke(); }
  /// <summary>O Shello inteiro, no lugar escolhido nos Ajustes.</summary>
  public static void Open(string? url = null, bool panel = false) { if (layer == null) { layer = new(); Canvas.SetZIndex(layer, 12); App.Main.Root.Children.Add(layer); } layer.Show(url ?? Url + "/", !panel && P.Mode == "drawer"); }
  public static void Reload() { ShelloBlock.Page.Reload(); layer?.Page.Reload(); Hub.Run("Claude", Probe); }

  static string Css(SolidColorBrush b) => $"rgba({b.Color.R},{b.Color.G},{b.Color.B},{(b.Color.A / 255.0).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)})";
  /// <summary>Veste as páginas embutidas com as cores do painel. O repositório do Shello não muda.</summary>
  internal static string Look(bool strip, bool one) => $$"""
    html,body{background:{{Css(Theme.Solid)}}!important}#toast:not(.show),#update:not(.show){box-shadow:none!important}{{(Theme.Light ? ".glance-who{filter:brightness(.6)}" : "")}}html{color-scheme:{{(Theme.Light ? "light" : "dark")}};zoom:{{P.Zoom.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}
    :root{--bg:{{Css(Theme.Solid)}};--surface:{{Css(Theme.Fill)}};--surface2:{{Css(Theme.Hi)}};--line:{{Css(Theme.Hi)}};--hair:{{Css(Theme.Edge)}};--fg:{{Css(Theme.Ink)}};--muted:{{Css(Theme.Mut)}};--faint:{{Css(Theme.Mut)}};--ok:{{Css(Theme.Ok)}};--warn:{{Css(Theme.Warn)}};--bad:{{Css(Theme.Bad)}}}
    .sheet{background:{{Css(Theme.Solid)}}!important}.embed .view{padding:{{(strip ? "8px" : "0")}}}.embed .glance-head,.embed .glance-lhead{display:none!important}.embed .glance{gap:0}
    .embed .glance-scroll,.embed .glance-limits,.embed .glance-empty{{(strip ? "" : ",.embed .glance-sessions")}}{background:none!important;border-radius:0!important}.embed .glance-limits{padding:8px 16px 10px!important}{{(strip ? ".embed .glance-limits:not(.limits-only){border-left:1px solid var(--hair)}" : ".embed .glance-scroll + .glance-limits{border-top:1px solid var(--hair)}")}}
    .embed .limits-only{flex:1 1 auto!important;align-content:safe center}.embed .view,.embed .glance-scroll,.embed .glance-limits{scrollbar-width:none}.embed .view::-webkit-scrollbar,.embed .glance-scroll::-webkit-scrollbar,.embed .glance-limits::-webkit-scrollbar{display:none}
    .embed .glance-row{min-height:60px}
    .glance-limits{row-gap:8px!important}.glance-pct{font-size:15px!important}.glance-when{font-size:14px!important}.glance-ring{width:22px!important;height:22px!important}.glance-limits{grid-template-columns:14px 22px minmax(0,1fr) auto auto!important}.glance-bar{height:8px!important}.glance-who span{font-size:10.5px!important;letter-spacing:0!important;text-transform:none!important}
    {{(!one ? "" : Waiting > 0 ? ".glance-limits:not(.limits-only){display:none}" : ".glance-scroll{display:none}.glance-limits{width:100%!important}")}}
    main input,main button{font-size:16px}main form input{background:var(--surface)!important;color:var(--fg)!important;border-color:var(--line)!important}body{color:var(--fg)}
    """;
}

/// <summary>Uma página do Shello: só navega nele, avisa título e queda, e volta sozinha quando ele volta.</summary>
sealed class ShelloPage : Grid {
  WebView2? web; readonly bool embed; string target, look = "", scriptId = ""; bool starting, broken; public bool Strip { get; set; } /* cabe um painel só: quem espera, ou os limites */ public bool One { get; set; }
  /// <summary>O mouse andou na página ou o dedo tocou nela (true); o mouse saiu (false).</summary>
  public event Action<bool>? Near;
  public bool Started => web?.CoreWebView2 != null || starting;
  public ShelloPage(string url, bool embed) { target = url; this.embed = embed; Shello.Changed += Sync; Theme.Changed += Dress; KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Escape) e.Handled = true; }; } // Esc é do Shello (interrompe o Claude)
  public void Open(string? url = null) { if (url != null && url != target) { target = url; if (web?.CoreWebView2 != null) Go(); } if (!Started) Hub.Run("Claude", Begin); }
  public void Focus() => web?.Focus(FocusState.Programmatic);
  bool resting;
  /// <summary>Fora da cena: a página para de desenhar e devolve memória, mas segue contando quem espera.</summary>
  public void Rest(bool on) { resting = on; if (web is not { } w) return; w.Visibility = on ? Visibility.Collapsed : Visibility.Visible; try { if (w.CoreWebView2 is { } c) c.MemoryUsageTargetLevel = on ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal; } catch { } }
  /// <summary>Fecha o navegador para liberar memória; Open recria.</summary>
  public void Drop() { if (web == null) return; Children.Clear(); try { web.Close(); } catch { } web = null; starting = false; }
  async Task Begin() {
    starting = true; var w = new WebView2 { DefaultBackgroundColor = embed ? Theme.Solid.Color : Theme.Hex("0f1115") }; web = w; Children.Add(w); try { await Web.Start(w, "shello"); } catch { starting = false; web = null; Children.Remove(w); throw; } starting = false; if (web != w) return; var c = w.CoreWebView2; if (resting) Rest(true);
    c.Settings.IsStatusBarEnabled = false; c.Settings.AreDefaultContextMenusEnabled = !embed; await c.AddScriptToExecuteOnDocumentCreatedAsync("(()=>{const say=m=>chrome.webview.postMessage(m);let last=0;addEventListener('pointerdown',()=>say('toque'),true);let key=0;addEventListener('keydown',()=>{if(Date.now()-key>5000){key=Date.now();say('tecla')}},true);addEventListener('pointermove',e=>{if(e.pointerType==='mouse'&&Date.now()-last>300){last=Date.now();say('mouse')}},true);document.addEventListener('mouseleave',()=>{last=0;say('fora')})})()");
    c.WebMessageReceived += (_, e) => { string m; try { m = e.TryGetWebMessageAsString(); } catch { return; } if (m is "toque" or "tecla") App.Main.Touched(); if (m != "tecla") Near?.Invoke(m != "fora"); };
    c.SourceChanged += (_, _) => Shello.Door(this, new Uri(c.Source).AbsolutePath == "/login");
    c.DocumentTitleChanged += (_, _) => Shello.Title(this, c.DocumentTitle);
    c.NewWindowRequested += (_, e) => { e.Handled = true; if (Shello.Trusted(e.Uri)) Shello.Open(e.Uri, true); else WorkUi.Browse(e.Uri); };
    c.NavigationStarting += (_, e) => { if (Shello.Trusted(e.Uri) || e.Uri == "about:blank") return; e.Cancel = true; if (e.IsUserInitiated) WorkUi.Browse(e.Uri); };
    c.NavigationCompleted += (_, e) => { broken = !e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled; if (broken) Shello.Mark(false); };
    c.ProcessFailed += (_, e) => { Log.Error("Claude", "A página do Shello caiu: " + e.ProcessFailedKind); if (e.ProcessFailedKind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)) return; Hub.OnUi(() => { if (web != w) return; Drop(); var again = Hub.Every(5, () => { }); again.Tick += (_, _) => { again.Stop(); if (!Started) Hub.Run("Claude", Begin); }; }); };
    look = ""; scriptId = ""; await DressAsync(); if (Shello.Online != false) Go(); else broken = true;
  }
  void Go() { broken = false; var c = web!.CoreWebView2; if (c.Source == target) c.Reload(); else c.Navigate(target); }
  public void Reload() { if (web?.CoreWebView2 != null && Shello.Online != false) Go(); }
  void Sync() { if (web?.CoreWebView2 == null) return; if (embed) { var u = Shello.BlockUrl; var moved = u != target; target = u; if (moved && Shello.Online == true) Go(); else if (Shello.Online == true && broken) Go(); else if (Shello.Online == false) broken = true; Dress(); } else if (Shello.Online == false) broken = true; else if (Shello.Online == true && broken) Go(); }
  public void Dress() => Hub.Run("Claude", DressAsync);
  async Task DressAsync() {
    if (!embed || web?.CoreWebView2 is not { } c) return; var css = Shello.Look(Strip, One); if (css == look) return; look = css; web.DefaultBackgroundColor = Theme.Solid.Color; var js = "(()=>{const s=window.__desk||(window.__desk=new CSSStyleSheet());s.replaceSync(" + System.Text.Json.JsonSerializer.Serialize(css) + ");if(!document.adoptedStyleSheets.includes(s))document.adoptedStyleSheets=[...document.adoptedStyleSheets,s]})()";
    if (scriptId != "") c.RemoveScriptToExecuteOnDocumentCreated(scriptId); scriptId = await c.AddScriptToExecuteOnDocumentCreatedAsync(js); await c.ExecuteScriptAsync(js);
  }
  /// <summary>Abre a escolha de limites da própria página; o botão dela fica escondido no bloco.</summary>
  public void PickLimits() { if (web?.CoreWebView2 is { } c) Hub.Run("Claude", async () => await c.ExecuteScriptAsync("document.querySelector('.view.on .glance-gear')?.click()")); }
  internal void TestHover() { if (web?.CoreWebView2 is { } c) _ = c.ExecuteScriptAsync("dispatchEvent(new PointerEvent('pointermove',{pointerType:'mouse'}))"); }
  /// <summary>Toca no "+" da própria página; é ela que sabe abrir sessão.</summary>
  public void NewSession() { if (web?.CoreWebView2 is { } c) Hub.Run("Claude", async () => await c.ExecuteScriptAsync("document.querySelectorAll('.glance-actions button')[1]?.click()")); }
}

/// <summary>Bloco Claude: só a página do Shello, sem moldura nem título. Os botões aparecem com o mouse ou o toque.</summary>
public sealed class ShelloBlock : Block {
  public override string Id => "claude"; public override string Name => "Claude"; public override string Icon => "chat"; public override string SettingsArea => "claude"; public override bool KeepAlive => true; public override bool Bare => true;
  static ShelloPage? page; internal static ShelloPage Page => page ??= new(Shello.BlockUrl, true);
  /* No WinUI o WebView2 não deixa ver o que está atrás dele: o bloco inteiro usa o fundo sólido do tema. */ readonly Grid root = new() { Background = Theme.Solid }; readonly Border state = new(); double w = 392, h = 388; DispatcherTimer? hide;
  readonly Border dock = new() { CornerRadius = new(20), Background = Theme.Solid, BorderBrush = Theme.Hi, BorderThickness = new(1), Padding = new(4), Margin = new(10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0, IsHitTestVisible = false, OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(180) } };
  protected override FrameworkElement Create() {
    root.Children.Add(Page); root.Children.Add(state); root.Children.Add(dock); Shello.Changed += Draw; Theme.Changed += Draw; root.Loaded += (_, _) => Page.Open(); root.SizeChanged += (_, _) => Clip();
    Page.Near += on => { if (on) Reveal(4); else if (dock.IsHitTestVisible) Reveal(.5); }; dock.PointerEntered += (_, _) => hide?.Stop(); dock.PointerExited += (_, _) => Reveal(1); return root;
  }
  void Clip() { if (root.ActualWidth < 1) return; var v = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(root); var r = new System.Numerics.Vector2(22); v.Clip = v.Compositor.CreateRectangleClip(0, 0, (float)root.ActualWidth, (float)root.ActualHeight, r, r, r, r); }
  bool Tiny => h < 170 && !(h < 300 && w >= 640);
  void Reveal(double seconds) { if (Shello.Online != true || Tiny) { Conceal(); return; } dock.Opacity = 1; dock.IsHitTestVisible = true; hide?.Stop(); hide = Hub.Every(seconds, Conceal); }
  void Conceal() { hide?.Stop(); dock.Opacity = 0; dock.IsHitTestVisible = false; }
  public override void Shown(bool visible) { if (!visible) Conceal(); Page.Rest(!visible); }
  public override IEnumerable<UIElement> MenuItems() {
    if (Shello.Online != true) yield break;
    if (!Shello.Locked && !Tiny) yield return Kit.Item("Escolher os limites", "chart", () => { App.Main.CloseMenu(); Page.PickLimits(); });
    yield return Kit.Item("Recarregar", "reload", () => { App.Main.CloseMenu(); Shello.Reload(); });
  }
  public override void Resize(double width, double height) { w = width; h = height; Draw(); }
  void Draw() {
    var up = Shello.Online == true; var strip = h < 300 && w >= 640; Page.Strip = strip; Page.One = !strip && h < 300; Page.Dress(); Page.IsHitTestVisible = !Tiny; Page.Opacity = Tiny ? 0 : 1; Page.Visibility = up ? Visibility.Visible : Visibility.Collapsed; state.Visibility = up && !Tiny ? Visibility.Collapsed : Visibility.Visible; state.Child = null;
    if (!up || Tiny) Conceal();
    var line = Kit.Line(2, Kit.IconButton("expand", "Abrir o Shello inteiro", () => Shello.Open(), 56, false)); if (!Shello.Locked && Shello.P.GridView != "limits") line.Children.Add(Kit.IconButton("plus", "Nova sessão do Claude", Page.NewSession, 56, false)); line.Children.Add(Kit.IconButton("gear", "Opções do Claude", () => App.Main.BlockMenu(this), 56, false)); dock.Child = line;
    if (Tiny) { // não cabe a página: só o nome e quantas sessões esperam
      var t = new Btn { UseSystemFocusVisuals = false, Height = 56, Padding = new(12, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Content = Kit.Stack(Kit.Text("Claude", 19, null, 600), Kit.Text(Shello.Status, 15, Shello.Waiting > 0 ? Theme.Warn : Theme.Mut, Shello.Waiting > 0 ? 600 : 400)) }; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(t, "Abrir o Claude"); t.On(() => { if (Shello.Online == true) Shello.Open(); });
      var g = Shello.Online == false ? Kit.Cols("*,auto", 2, t, Kit.IconButton("reload", "Tentar agora", () => Hub.Run("Claude", Shello.Probe), 56, false)) : Kit.Cols("*", 0, t); g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new(8, 0, 8, 0); state.Child = g; return;
    }
    if (up) return; var m = Kit.Text(Shello.Online == null ? "Abrindo o Shello" : "O Shello não respondeu", 18, null, 600, true); m.TextAlignment = TextAlignment.Center; var p = Kit.Pile(10, m); p.VerticalAlignment = VerticalAlignment.Center; p.HorizontalAlignment = HorizontalAlignment.Center; p.Margin = new(16, 0, 16, 0);
    if (Shello.Online == false) { if (h >= 220) { var n = Kit.Text("Tento de novo a cada 5 s.", 16, Theme.Mut, 400, true); n.TextAlignment = TextAlignment.Center; p.Children.Add(n); } var b = Kit.Button("Tentar agora", () => Hub.Run("Claude", async () => { await Shello.Probe(); if (Shello.Online == false) Toast.Show("O Shello continua fora do ar"); })); b.Height = 56; b.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(b); } state.Child = p;
  }
}

/// <summary>O Shello inteiro por cima do painel: gaveta à direita ou painel no meio.</summary>
sealed class ShelloLayer : Grid {
  public ShelloPage Page { get; } = new(Shello.Url + "/", false); readonly Border dim = new() { Background = Theme.Brush("05060a", .66) }, frame; readonly TextBlock sub = Kit.Text("", 15, Theme.Mut), lost = Kit.Text("O Shello não respondeu. Tento de novo a cada 5 s.", 18, Theme.Mut, 400, true); bool drawer; DispatcherTimer? idle; string url = "";
  public ShelloLayer() {
    var ext = Kit.Button("Abrir no navegador", () => WorkUi.Browse(url), "", "globe"); ext.Height = 56; var x = Kit.Button("Fechar", Hide, "", "x"); x.Height = 56; tools = [Kit.IconButton("reload", "Recarregar o Shello", Page.Reload, 56), ext, x]; lost.HorizontalAlignment = HorizontalAlignment.Center;
    var head = Kit.Cols("*,auto", 12, Kit.Stack(Kit.Text("Claude", 19, null, 600), sub), Kit.Line(8, tools)); head.Padding = new(22, 8, 8, 8); frame = new Border { CornerRadius = new(22), Background = Theme.Solid, BorderBrush = Theme.Edge, BorderThickness = new(1), Child = Kit.Rows("72,*", 0, head, new Grid { Children = { lost, Page } }) };
    Children.Add(dim); Children.Add(frame); dim.Tapped += (_, _) => Hide(); Shello.Changed += State; App.Main.Root.SizeChanged += (_, _) => Fit(); Visibility = Visibility.Collapsed; KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Escape) { e.Handled = true; Page.Focus(); } }; State();
  }
  readonly UIElement[] tools;
  void State() { sub.Text = Shello.Status; Page.Visibility = Shello.Online == false ? Visibility.Collapsed : Visibility.Visible; }
  /// <summary>Gaveta: 42% da largura, de 420 a 760 px. Painel: até 1320 px.</summary>
  void Fit() { double w = App.Main.W, h = App.Main.H; dim.Visibility = drawer ? Visibility.Collapsed : Visibility.Visible; frame.HorizontalAlignment = drawer ? HorizontalAlignment.Right : HorizontalAlignment.Center; frame.Margin = new(16); frame.Width = drawer ? Math.Min(w - 32, Math.Clamp(w * .42, 420, 760)) : Math.Min(1320, w - 64); frame.Height = Math.Max(200, h - (drawer ? 32 : 64)); ((TextBlock)((StackPanel)((Btn)tools[1]).Content).Children[1]).Visibility = frame.Width < 640 ? Visibility.Collapsed : Visibility.Visible; }
  public void Show(string to, bool asDrawer) { idle?.Stop(); url = to; drawer = asDrawer; Fit(); Visibility = Visibility.Visible; Page.Open(to); Page.Focus(); }
  /// <summary>Esconde; depois de 5 min fechado, solta a memória do navegador.</summary>
  void Hide() { Visibility = Visibility.Collapsed; idle?.Stop(); idle = Hub.Every(300, () => { idle!.Stop(); Page.Drop(); }); }
}
