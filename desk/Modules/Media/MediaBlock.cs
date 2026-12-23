using System.Numerics; using System.Text.Json; using Microsoft.UI.Composition; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Hosting; using Microsoft.Web.WebView2.Core;
namespace Desk;

/// <summary>Smart TV: um navegador por app, só um na tela; os outros ficam estacionados tocando. Os controles aparecem ao tocar e somem sozinhos.</summary>
public sealed class MediaBlock : Block, IRounded {
  public override string Id => "media"; public override string Name => "Vídeo e música"; public override string Icon => "film"; public override string SettingsArea => "media"; public override bool Bare => true; public override bool KeepAlive => true;
  const int MaxParked = 2, MaxTries = 3; const double SmallPage = 1280;

  /// <summary>Um app carregado: a página, a janela de login por cima (se houver) e o estado da carga.</summary>
  sealed class Tab { public required MediaApp App; public readonly Grid Holder = new(); public WebView2? View; public Grid? Popup; public WebView2? PopupView; public CoreWebView2? Core => View?.CoreWebView2; public bool Loaded, Failed, Filled; public int Tries; public string Want = "", Message = ""; public DispatcherTimer? Retry; public DateTime Used = DateTime.Now; }
  readonly Dictionary<string, Tab> tabs = new(); readonly Dictionary<string, string> urls = new(); readonly HashSet<string> off = new();
  readonly Grid root = new(), stage = new() { Background = Theme.Brush("0b0b0c") }, over = new() { Background = Theme.Brush("0b0b0c"), Visibility = Visibility.Collapsed }, card = new() { Background = Theme.Brush("121212"), Visibility = Visibility.Collapsed }, held = new() { Background = Theme.Brush("06060c", .62), Visibility = Visibility.Collapsed, IsHitTestVisible = false }; readonly Canvas webs = new(); readonly Btn catcher = new() { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, CornerRadius = new(0), Visibility = Visibility.Collapsed };
  readonly Border dock = new() { CornerRadius = new(22), Background = Theme.Solid, BorderBrush = Theme.Edge, BorderThickness = new(1), Padding = new(6), Opacity = 0, IsHitTestVisible = false, OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(180) } };
  double w, h; bool shown, round = true, ready, external, rebuilding; DispatcherTimer? hide, sweep, leave; string active = "", hiddenKey = ""; DateTime lastExternal;
  static readonly Microsoft.UI.Xaml.Media.SolidColorBrush White = Theme.Brush("ffffff"), Soft = Theme.Brush("ffffff", .7);
  bool Small => w < 560 || h < 260; Tab? Top => tabs.GetValueOrDefault(active);

  protected override FrameworkElement Create() {
    AutomationProperties.SetName(catcher, "Mostrar os controles"); catcher.On(() => { if (dock.IsHitTestVisible) HideDock(); else ShowDock(); });
    foreach (var e in new UIElement[] { webs, card, catcher, held, over }) stage.Children.Add(e); root.Children.Add(stage); root.Children.Add(dock); stage.SizeChanged += (_, _) => { Clip(); Fit(); };
    root.Loaded += (_, _) => { ready = true; Sync(); }; return root;
  }
  /// <summary>Ligado no início do app, antes de o bloco existir na tela.</summary>
  internal void Listen() {
    active = MediaPrefs.Now.Current().Id; hiddenKey = string.Join(",", MediaPrefs.Now.Hidden);
    Prefs.Changed += k => { if (k == "media") Hub.OnUi(Apply); }; MediaModule.Control.Changed += () => { if (Small) DrawDock(); DrawCard(); MediaModule.RefreshDrawer(); };
    Scenes.Entered += (n, o) => { if (n.Sound.PauseMedia && !o!.Sound.PauseMedia) MediaModule.Control.Remember(); else if (!n.Sound.PauseMedia && o!.Sound.PauseMedia) { if (MediaPrefs.Now.Resume) After(.7, MediaModule.Control.ResumeAfterScene); else MediaModule.Control.Forget(); } DrawDock(); DrawCard(); After(.75, FillPlayer); };
    Windows.Networking.Connectivity.NetworkInformation.NetworkStatusChanged += _ => Hub.OnUi(() => { foreach (var t in tabs.Values.Where(t => t.Failed).ToArray()) { t.Tries = 0; After(1.5, () => { if (t.Failed) Go(t, t.Want); }); } });
  }
  static void After(double s, Action a) { var t = Hub.Every(s, a); t.Tick += (_, _) => t.Stop(); }

  // ── lugar, tamanho e cantos
  public override void Resize(double width, double height) { (w, h) = (width, height); Arrange(); DrawDock(); DrawCard(); After(.3, FillPlayer); }
  public void Round(bool on) { round = on; Clip(); }
  string Side { get { var s = MediaPrefs.Now.Side; if (!MediaModule.InCinema) return s; var bar = Prefs.Get<LookPrefs>("look").Bar; return s != bar ? s : s switch { "right" => "left", "left" => "right", _ => "top" }; } } // no Cinema a aba da barra fica no mesmo lado
  bool Strip => MediaPrefs.Now.Fixed && !Small && !MediaModule.InCinema;
  void Arrange() {
    var s = Side; stage.Margin = !Strip ? new(0) : s switch { "left" => new(90, 0, 0, 0), "top" => new(0, 90, 0, 0), "bottom" => new(0, 0, 0, 90), _ => new(0, 0, 90, 0) }; var side = Small ? "bottom" : s; var gap = Strip ? 0 : Small ? 10 : 16; dock.Margin = new(gap);
    dock.HorizontalAlignment = side == "right" ? HorizontalAlignment.Right : side == "left" ? HorizontalAlignment.Left : HorizontalAlignment.Center; dock.VerticalAlignment = side == "top" ? VerticalAlignment.Top : side == "bottom" ? VerticalAlignment.Bottom : VerticalAlignment.Center; Fit();
  }
  void Clip() { if (stage.ActualWidth < 1) return; var v = ElementCompositionPreview.GetElementVisual(stage); var r = new Vector2(round ? 22 : 0); v.Clip = v.Compositor.CreateRectangleClip(0, 0, (float)stage.ActualWidth, (float)stage.ActualHeight, r, r, r, r); }
  /// <summary>No bloco pequeno a página mantém 1280 px de largura e é reduzida inteira: nada se rearruma e o vídeo cabe.</summary>
  void Fit() {
    double sw = w - stage.Margin.Left - stage.Margin.Right, sh = h - stage.Margin.Top - stage.Margin.Bottom; if (sw < 1 || sh < 1) return; var k = Small ? Math.Min(1, sw / SmallPage) : 1; catcher.Visibility = Small ? Visibility.Visible : Visibility.Collapsed;
    foreach (var t in tabs.Values) { t.Holder.Width = sw / k; t.Holder.Height = sh / k; t.Holder.RenderTransform = k == 1 ? null : new Microsoft.UI.Xaml.Media.ScaleTransform { ScaleX = k, ScaleY = k }; }
  }
  public override void Shown(bool on) {
    shown = on; leave?.Stop(); leave = null; if (on) { Sync(); return; } if (Top is { } t) t.Used = DateTime.Now; HideDock(); if (MediaPrefs.Now.WhenHidden == "pause" && MediaModule.Control is { Playing: true, Own: true }) Hub.Run("Vídeo e música", PausePages);
    var x = leave = Hub.Every(.4, () => { leave?.Stop(); Sync(); }); x.Tick += (_, _) => x.Stop();
  }

  // ── apps
  public bool IsOpen(string id) => tabs.ContainsKey(id);
  public void Switch(string id) { off.Remove(id); if (id == active) { Sync(); ShowDock(); return; } if (Top is { } t) { t.Used = DateTime.Now; Remember(t); } MediaPrefs.Quiet(p => p.Active = id); ShowDock(); }
  public void Back() { if (Top is not { } t) return; if (t.Popup != null) { ClosePopup(t); return; } if (t.Core?.CanGoBack == true) t.Core.GoBack(); ShowDock(); }
  public void Reload(string id) { if (!tabs.TryGetValue(id, out var t)) { if (id == active) { off.Remove(id); Sync(); } return; } t.Tries = 0; if (t.Failed || !t.Loaded || t.Core == null) Go(t, t.Want); else t.Core.Reload(); ShowDock(); }
  public void Home(string id) { urls.Remove(id); off.Remove(id); if (tabs.TryGetValue(id, out var t)) { t.Tries = 0; ClosePopup(t); Go(t, t.App.Home); } else Sync(); ShowDock(); }
  /// <summary>Fecha a página: para o som e libera a memória. A conta fica.</summary>
  public void PowerOff(string id) { off.Add(id); Hub.Run("Vídeo e música", async () => { await Close(id); Sync(); }); }
  public void SetVolume(string id, double v) { if (tabs.TryGetValue(id, out var t)) Js(t, Gain(v)); }
  static string Gain(double v) => FormattableString.Invariant($"window.__desk?.gain({v:0.##})");
  /// <summary>Limpa o perfil do app: cookies, dados e cache. Se ele estiver fechado, abre em branco só para limpar.</summary>
  public async Task<bool> SignOut(string id) {
    var a = MediaApp.Find(id)!; urls.Remove(id); if (!root.IsLoaded) { Toast.Show("Mostre o bloco de vídeo numa cena e tente de novo"); return false; } var open = tabs.TryGetValue(id, out var t); Grid? tmp = null; WebView2? v = null;
    try {
      if (open) { ClosePopup(t!); v = t!.View; if (v?.CoreWebView2 == null) return false; v.CoreWebView2.Navigate("about:blank"); await Task.Delay(300); }
      else { v = new WebView2(); tmp = new Grid { Width = 8, Height = 8, Opacity = 0, IsHitTestVisible = false }; tmp.Children.Add(v); webs.Children.Insert(0, tmp); await Web.Start(v, a.Id); }
      await v.CoreWebView2.Profile.ClearBrowsingDataAsync(); return true;
    } catch (Exception e) { Log.Error("Vídeo e música", $"Não deu para sair da conta de {a.Name}", e); return false; }
    finally { if (tmp != null) { try { v?.Close(); } catch { } webs.Children.Remove(tmp); } else if (tabs.ContainsKey(id)) Home(id); }
  }
  void Apply() {
    var p = MediaPrefs.Now; var key = string.Join(",", p.Hidden); if (key != hiddenKey) { hiddenKey = key; foreach (var id in p.Hidden.Where(tabs.ContainsKey).ToArray()) Hub.Run("Vídeo e música", () => Close(id)); }
    active = p.Current().Id; Arrange(); Sync(); DrawDock(); Fit(); FillPlayer(); MediaModule.RefreshDrawer();
  }
  /// <summary>Põe na tela o que deve estar: um app visível, os outros estacionados.</summary>
  void Sync() {
    if (!ready) return; if (shown && !tabs.ContainsKey(active) && !off.Contains(active)) Open(MediaApp.Find(active)!);
    foreach (var t in tabs.Values) { var on = shown && t.App.Id == active; if (on) t.Used = DateTime.Now; t.Holder.Visibility = on ? Visibility.Visible : Visibility.Collapsed; } Evict(); DrawState(); DrawCard(); MediaModule.RefreshDrawer();
  }
  /// <summary>Até 2 apps fora da tela, por alguns minutos. Quem está tocando nunca é fechado.</summary>
  void Evict() {
    var mins = MediaPrefs.Now.ParkMinutes; var parked = tabs.Values.Where(t => !(shown && t.App.Id == active)).ToList(); var extra = parked.Count - MaxParked;
    foreach (var t in parked.Where(t => !Audible(t)).OrderBy(t => t.Used)) { var idle = DateTime.Now - t.Used; if (extra-- > 0 || (mins == 0 ? idle.TotalSeconds > 3 : idle.TotalMinutes >= mins)) { Log.Info($"{t.App.Name} fechado para liberar memória"); Hub.Run("Vídeo e música", () => Close(t.App.Id)); } }
    if (parked.Count > 0) sweep ??= Hub.Every(mins == 0 ? 5 : 30, Evict); else { sweep?.Stop(); sweep = null; }
  }
  /// <summary>Trecho em silêncio conta como mudo para o navegador; o controle do Windows ainda diz que está tocando.</summary>
  static bool Audible(Tab t) { try { return t.Core?.IsDocumentPlayingAudio == true || MediaModule.Control is { Own: true, Now: { Playing: true } n } && n.App == t.App.Name; } catch { return false; } }
  void Remember(Tab t) { try { if (t.Core?.Source is { } u && t.App.Allows(u) && !MediaApp.IsLogin(u)) urls[t.App.Id] = u; } catch { } }
  async Task Close(string id) {
    if (!tabs.Remove(id, out var t)) return; t.Retry?.Stop(); Remember(t);
    try { if (t.Loaded && !t.Failed && t.Core != null && id == "youtube" && urls.GetValueOrDefault(id) is { } u && u.Contains("/watch?") && int.TryParse(await t.Core.ExecuteScriptAsync("window.__desk?.time()").AsTask().WaitAsync(TimeSpan.FromSeconds(1)), out var s) && s > 5) urls[id] = System.Text.RegularExpressions.Regex.Replace(u, @"([&?])t=[^&]*&?", "$1").TrimEnd('&') + $"&t={s}s"; } catch { }
    Drop(t); DrawState(); DrawCard(); MediaModule.RefreshDrawer();
  }
  void Drop(Tab t) { t.Retry?.Stop(); foreach (var v in new[] { t.PopupView, t.View }) try { v?.Close(); } catch { } t.PopupView = t.View = null; webs.Children.Remove(t.Holder); }

  // ── abrir e carregar
  async void Open(MediaApp a) {
    var t = tabs[a.Id] = new Tab { App = a, Want = urls.GetValueOrDefault(a.Id, a.Home) }; var v = t.View = new WebView2 { DefaultBackgroundColor = Theme.Hex("0b0b0c") }; t.Holder.Children.Add(v); webs.Children.Add(t.Holder); Fit();
    try {
      await Web.Start(v, a.Id); if (tabs.GetValueOrDefault(a.Id) != t) return; var c = v.CoreWebView2; Setup(t, c, false); await c.AddScriptToExecuteOnDocumentCreatedAsync(MediaScript.Page);
      c.NavigationCompleted += (_, e) => Finished(t, e); c.ProcessFailed += (_, e) => Crashed(t, e); c.SourceChanged += (_, _) => Remember(t); c.IsDocumentPlayingAudioChanged += (_, _) => { t.Used = DateTime.Now; MediaModule.Control.Kick(); }; c.ContainsFullScreenElementChanged += (_, _) => { if (!c.ContainsFullScreenElement) t.Filled = false; };
      Go(t, t.Want);
    } catch (Exception e) { if (tabs.GetValueOrDefault(a.Id) != t) return; Log.Error("Vídeo e música", $"O navegador do {a.Name} não abriu", e); t.Failed = true; t.Message = "O navegador interno não abriu"; tabs.Remove(a.Id); Drop(t); off.Add(a.Id); DrawState(t.Message); }
  }
  void Setup(Tab t, CoreWebView2 c, bool popup) {
    var s = c.Settings; s.AreDevToolsEnabled = false; s.AreDefaultContextMenusEnabled = false; s.IsStatusBarEnabled = false; s.IsPasswordAutosaveEnabled = false; s.IsGeneralAutofillEnabled = false; s.AreBrowserAcceleratorKeysEnabled = false; s.IsSwipeNavigationEnabled = false; s.IsPinchZoomEnabled = false; s.IsZoomControlEnabled = false;
    c.NavigationStarting += (_, e) => { if (e.Uri.StartsWith("about:") || t.App.Allows(e.Uri)) { if (!popup && !e.Uri.StartsWith("about:")) t.Want = e.Uri; return; } e.Cancel = true; if (e.Uri.StartsWith("http://") && t.App.Allows("https://" + e.Uri[7..])) { var u = "https://" + e.Uri[7..]; Hub.Ui.TryEnqueue(() => c.Navigate(u)); return; } Outside(t, e.Uri, e.IsUserInitiated); };
    c.NewWindowRequested += (_, e) => NewWindow(t, c, e); c.DownloadStarting += (_, e) => { e.Cancel = true; e.Handled = true; };
    // tudo negado; filme protegido não pede permissão no Windows, só a de tocar sozinho passa
    c.PermissionRequested += (_, e) => { e.State = e.PermissionKind == CoreWebView2PermissionKind.Autoplay ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny; e.SavesInProfile = false; e.Handled = true; };
    c.LaunchingExternalUriScheme += (_, e) => { e.Cancel = true; if (e.IsUserInitiated && e.Uri.StartsWith("spotify:")) MediaModule.OpenSpotify(); };
    c.WebMessageReceived += (_, e) => { string m; try { m = e.TryGetWebMessageAsString(); } catch { return; } if (t.App.Allows(e.Source)) Said(m); }; c.DOMContentLoaded += (_, _) => { if (!popup && WantFill && t.App.Id == "youtube") Js(t, Filling(true)); var g = MediaPrefs.Now.Volume(t.App.Id); if (g < 1) Hub.Run("Vídeo e música", async () => await c.ExecuteScriptAsync(Gain(g))); };
  }
  void Said(string m) {
    App.Main.Touched(); if (m == "tap" && Small) ShowDock();
    else if (m == "esc") { if (App.Main.MenuOpen) App.Main.CloseMenu(); else if (MediaModule.InCinema) Scenes.Back(); }
    else if (m == "f11") { Prefs.Edit<LookPrefs>("look", "Janela mudou", l => l.Fullscreen = !l.Fullscreen); }
  }
  void Go(Tab t, string url) { t.Retry?.Stop(); t.Failed = false; t.Message = ""; t.Want = url; try { if (t.Core != null) t.Core.Navigate(url); } catch (Exception e) { Log.Error("Vídeo e música", $"{t.App.Name} não navegou", e); Fail(t, "não abriu"); return; } DrawState(); }
  void Finished(Tab t, CoreWebView2NavigationCompletedEventArgs e) {
    if (t.Core?.Source is "about:blank" && e.IsSuccess) return; var bad = e.HttpStatusCode >= 500; if (e.IsSuccess && !bad) { t.Loaded = true; t.Failed = false; t.Tries = 0; DrawState(); return; }
    if (!bad && e.WebErrorStatus is CoreWebView2WebErrorStatus.OperationCanceled or CoreWebView2WebErrorStatus.ConnectionAborted && t.Loaded) return;
    if (!bad && e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) { if (t.Want != "" && t.Tries == 0) return; }
    Fail(t, bad ? "está fora do ar" : e.WebErrorStatus is CoreWebView2WebErrorStatus.Disconnected or CoreWebView2WebErrorStatus.HostNameNotResolved || Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile() == null ? "sem internet" : "não respondeu");
  }
  void Fail(Tab t, string why) {
    t.Failed = true; var head = why == "sem internet" ? "Sem internet" : $"O {t.App.Name} {why}";
    if (t.Tries >= MaxTries) { t.Message = head + ". Tento de novo quando a rede voltar"; if (why != "sem internet") t.Message = head; Log.Error("Vídeo e música", $"{t.App.Name}: {why} depois de {MaxTries} tentativas"); DrawState(); return; }
    t.Tries++; var s = 2 * t.Tries; t.Message = $"{head}. Tento de novo em {s} s ({t.Tries} de {MaxTries})"; t.Retry?.Stop(); t.Retry = Hub.Every(s, () => { t.Retry!.Stop(); if (tabs.GetValueOrDefault(t.App.Id) == t) Go(t, t.Want); }); DrawState();
  }
  void Crashed(Tab t, CoreWebView2ProcessFailedEventArgs e) {
    switch (e.ProcessFailedKind) {
      case CoreWebView2ProcessFailedKind.BrowserProcessExited: if (rebuilding) return; rebuilding = true; Log.Error("Vídeo e música", "O navegador interno caiu; abri de novo"); // não dá para recriar de dentro do próprio aviso
        After(1, () => { rebuilding = false; foreach (var x in tabs.Values.ToArray()) { if (x.Want != "" && !urls.ContainsKey(x.App.Id)) urls[x.App.Id] = x.Want; Drop(x); } tabs.Clear(); Sync(); }); break;
      case CoreWebView2ProcessFailedKind.RenderProcessExited: Log.Error("Vídeo e música", $"A página do {t.App.Name} caiu"); t.Loaded = false; After(.5, () => { if (tabs.GetValueOrDefault(t.App.Id) == t) { if (t.Tries++ < MaxTries) Go(t, t.Want); else { t.Failed = true; t.Message = $"O {t.App.Name} caiu várias vezes"; DrawState(); } } }); break;
      case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive: Log.Info(t.App.Name + " não responde"); if (t.App.Id == active && shown) Toast.Show($"O {t.App.Name} travou. Se continuar, recarregue"); break;
    }
  }

  // ── links para fora e janelas de login
  void Outside(Tab t, string url, bool asked) {
    if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http")) return; Log.Info($"{t.App.Name}: saída para {u.Host}, {(asked ? "a pedido" : "sozinha")}"); if (!asked) { Toast.Show($"Bloqueei uma saída para {u.Host}"); return; }
    if (DateTime.Now - lastExternal < TimeSpan.FromSeconds(1.5)) return; lastExternal = DateTime.Now; Toast.Show($"{u.Host} abriu no navegador do computador"); if (Hub.Simulated("abrir no navegador " + u.Host)) return; System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
  }
  /// <summary>Login abre uma janela de verdade por cima da página (o site precisa do window.opener para receber a resposta). Outro link do próprio site fica na mesma página.</summary>
  async void NewWindow(Tab t, CoreWebView2 c, CoreWebView2NewWindowRequestedEventArgs e) {
    e.Handled = true; var url = e.Uri; if (Uri.TryCreate(url, UriKind.Absolute, out var r) && r.Host.EndsWith("youtube.com") && r.AbsolutePath == "/redirect" && System.Web.HttpUtility.ParseQueryString(r.Query)["q"] is { } q) url = q;
    var blank = url is "" or "about:blank"; if (!blank && !t.App.Allows(url)) { Outside(t, url, e.IsUserInitiated); return; } if (!e.IsUserInitiated && !MediaApp.IsLogin(url)) return; if (!blank && !MediaApp.IsLogin(url) && !e.WindowFeatures.HasSize) { c.Navigate(url); return; }
    var d = e.GetDeferral(); try {
      ClosePopup(t); var v = new WebView2 { DefaultBackgroundColor = Microsoft.UI.Colors.White }; var host = Kit.Text("Abrindo", 17, White, 500); var close = Kit.IconButton("x", "Fechar a janela de login", () => ClosePopup(t), 64, false); close.Content = Kit.Icon("x", 26, White); host.Margin = new(20, 0, 0, 0);
      t.PopupView = v; t.Popup = Kit.Rows("64,*", 0, Kit.Cols("*,64", 0, host, close), v); t.Popup.Background = Theme.Brush("1c1c1e"); t.Holder.Children.Add(t.Popup); await Web.Start(v, t.App.Id); if (t.PopupView != v) return;
      var p = v.CoreWebView2; Setup(t, p, true); p.SourceChanged += (_, _) => host.Text = Uri.TryCreate(p.Source, UriKind.Absolute, out var s) && s.Host != "" ? s.Host : "Abrindo"; p.WindowCloseRequested += (_, _) => Hub.Ui.TryEnqueue(() => { if (t.PopupView == v) ClosePopup(t); }); e.NewWindow = p;
    } catch (Exception x) { Log.Error("Vídeo e música", "A janela de login não abriu", x); ClosePopup(t); } finally { d.Complete(); }
  }
  static void ClosePopup(Tab t) { if (t.Popup == null) return; t.Holder.Children.Remove(t.Popup); try { t.PopupView?.Close(); } catch { } t.Popup = null; t.PopupView = null; try { t.View?.Focus(FocusState.Programmatic); } catch { } }

  // ── conversa com as páginas
  static void Js(Tab t, string s) => Hub.Run("Vídeo e música", async () => { if (t.Core != null) await t.Core.ExecuteScriptAsync(s); });
  /// <summary>Página travada não segura as outras nem a pausa da reunião: cada uma tem 1 s.</summary>
  internal Task PausePages() => Task.WhenAll(tabs.Values.ToArray().Select(async t => { try { if (t.Core != null) await t.Core.ExecuteScriptAsync("window.__desk?.pause()").AsTask().WaitAsync(TimeSpan.FromSeconds(1)); } catch { } }));
  /// <summary>Manda um comando para a página do app; false se ela não tem o que comandar.</summary>
  internal async Task<bool> Ask(string app, string js) { var t = tabs.Values.FirstOrDefault(t => t.App.Name == app); if (t?.Core == null) return false; try { return await t.Core.ExecuteScriptAsync(js).AsTask().WaitAsync(TimeSpan.FromSeconds(2)) == "true"; } catch { return false; } }
  internal void PlayActive() { if (Top is { } t) Js(t, "window.__desk?.play()"); }
  /// <summary>Nome do app do Desk dono desta sessão do Windows, ou null se ela é de outro programa.</summary>
  internal async Task<string?> OwnerOf(string source, string title) {
    if (!source.Contains("webview2", StringComparison.OrdinalIgnoreCase) && !source.Contains("MillenniumDesk")) return null; // outros programas com WebView2 têm o mesmo nome; o título desempata
    foreach (var t in tabs.Values.OrderByDescending(Audible).ToArray()) try { if (t.Core == null) continue; var s = JsonSerializer.Deserialize<string>(await t.Core.ExecuteScriptAsync("window.__desk?.title()??''").AsTask().WaitAsync(TimeSpan.FromSeconds(1))) ?? ""; if (s.Contains(title.Trim(), StringComparison.OrdinalIgnoreCase)) return t.App.Name; } catch { }
    return null;
  }
  bool WantFill => MediaPrefs.Now.Fill && (Small || MediaModule.InCinema); static string Filling(bool on) => $"window.__desk?.fill({(on ? "true" : "false")})";
  /// <summary>Cinema e bloco pequeno: só o player. Ao voltar, desfaz apenas o que o Desk fez.</summary>
  void FillPlayer() {
    if (Top is not { Loaded: true, Popup: null } t || !shown) return; var want = WantFill; if (t.App.Id == "youtube") { Js(t, Filling(want)); return; } if (want == t.Filled) return;
    Hub.Run("Vídeo e música", async () => { var r = await t.Core!.CallDevToolsProtocolMethodAsync("Runtime.evaluate", JsonSerializer.Serialize(new { expression = want ? MediaScript.Fill : MediaScript.Unfill, userGesture = true })); t.Filled = want && r.Contains("\"value\":true"); });
  }

  // ── o que fica por cima
  void DrawState(string? problem = null) {
    if (!ready) return; var t = Top; var a = MediaApp.Find(active)!; if (problem == null && t is { Loaded: true, Failed: false }) { over.Visibility = Visibility.Collapsed; if (external) { external = false; HideDock(); } return; }
    var isOff = t == null && off.Contains(active); var text = problem ?? (isOff ? $"{a.Name} desligado" : t?.Message is { Length: > 0 } m ? m : $"Abrindo o {a.Name}"); var tight = h < 220; var msg = Kit.Text(text, tight ? 15 : 19, White, 500, true); msg.TextAlignment = TextAlignment.Center; msg.MaxWidth = Math.Max(120, w - 40);
    var p = Kit.Pile(tight ? 10 : 18); p.HorizontalAlignment = HorizontalAlignment.Center; p.VerticalAlignment = VerticalAlignment.Center; if (h > 200) p.Children.Add(a.Logo(h < 320 ? 56 : 84)); p.Children.Add(msg);
    if (isOff || t is { Failed: true }) { var b = Kit.Button(isOff ? "Ligar" : "Tentar agora", () => { off.Remove(active); if (Top is { } x) { x.Tries = 0; Go(x, x.Want); } else Sync(); }); b.Background = Theme.Brush("ffffff", .16); ((TextBlock)b.Content).Foreground = White; b.HorizontalAlignment = HorizontalAlignment.Center; if (tight) b.Height = 56; p.Children.Add(b); }
    over.Children.Clear(); over.Children.Add(p); over.Visibility = Visibility.Visible; external = true;
  }
  /// <summary>Pequeno: o Spotify vira capa e título, e a pausa da reunião aparece escrita.</summary>
  void DrawCard() {
    if (!ready || w < 1) return; var n = Hub.Media.Now; var mine = MediaModule.Control.Own; var stopped = Scenes.Current.Sound.PauseMedia && mine && n is { Playing: false }; var why = Scenes.Current.Id == "reuniao" ? "Pausado na reunião" : "Pausado nesta cena"; held.Visibility = Small && stopped && active != "spotify" && n!.App == MediaApp.Find(active)?.Name ? Visibility.Visible : Visibility.Collapsed;
    if (held.Children.Count == 0) { var p = Kit.Pile(8, Kit.Icon("pause", 34, White), Kit.Text("", 17, White, 600)); p.HorizontalAlignment = HorizontalAlignment.Center; p.VerticalAlignment = VerticalAlignment.Center; held.Children.Add(p); } ((TextBlock)((StackPanel)held.Children[0]).Children[1]).Text = why;
    var on = Small && active == "spotify" && Top is { Loaded: true, Failed: false }; card.Visibility = on ? Visibility.Visible : Visibility.Collapsed; card.Children.Clear(); if (!on) return;
    var song = mine ? n : null; var size = Math.Clamp(Math.Min(h - 36, w * .4), 56, 220); var t = Kit.Stack(Kit.Text(song?.Title ?? "Spotify", h < 150 ? 17 : 21, White, 600, h >= 150), Kit.Text(stopped ? why : song?.Artist ?? "Nada tocando", 16, Soft)); t.VerticalAlignment = VerticalAlignment.Center; if (t.Children[0] is TextBlock b) b.MaxLines = 2;
    var g = Kit.Cols("auto,*", 18, song != null ? MediaModule.Cover(song, size) : MediaApp.Find("spotify")!.Logo(size), t); g.Margin = new(18); card.Children.Add(g);
  }

  // ── controles
  /// <summary>Por cima do vídeo só no bloco pequeno; no grande, só a faixa fixa (se ligada). O resto mora na barra do Desk.</summary>
  void ShowDock() { if (!shown || !Small && !Strip) return; dock.Opacity = 1; dock.IsHitTestVisible = true; hide?.Stop(); hide = Hub.Every(5, () => { hide?.Stop(); HideDock(); }); }
  void HideDock() { if (shown && Strip) return; hide?.Stop(); dock.Opacity = 0; dock.IsHitTestVisible = false; }
  void DrawDock() {
    if (w < 1) return; var p = MediaPrefs.Now; var apps = p.Apps(); var cur = p.Current(); var vertical = !Small && Side is "left" or "right"; var cinema = Scenes.Find("cinema") != null; var list = new List<UIElement>();
    Btn Key(string icon, string name, Action a) { var b = Kit.IconButton(icon, name, () => { a(); if (dock.IsHitTestVisible) ShowDock(); }, 64, false); b.CornerRadius = new(16); return b; }
    Btn Logo(MediaApp a, string name, bool on, Action act) { var b = new Btn { Width = 64, Height = 64, Background = on ? Theme.Hi : Kit.Clear, Content = a.Logo(44) }; AutomationProperties.SetName(b, name); return b.On(act); }
    var big = Key(cinema && MediaModule.InCinema ? "x" : "expand", MediaModule.InCinema ? "Sair do Cinema" : "Ver em Cinema", MediaModule.Cinema);
    if (Small) { list.Add(Logo(cur, "Trocar de app", false, MediaModule.OpenDrawer)); list.Add(Key(Hub.Media.Playing ? "pause" : "play", Hub.Media.Playing ? "Pausar" : "Tocar", Hub.Media.PlayPause)); list.Add(Key("next", "Próxima", Hub.Media.Next)); if (cinema) list.Add(big); }
    else {
      var room = (int)(((vertical ? h : w) - 46) / 68); var keys = new List<(int Rank, Btn B)> { (2, Key("back", "Voltar uma página", Back)), (4, Key("reload", "Recarregar", () => Reload(cur.Id))), (3, Key("home", "Ir ao início", () => Home(cur.Id))) }; if (cinema) keys.Add((1, big)); var all = apps.Count > 1 && apps.Count + keys.Count + 1 <= room;
      if (all) { foreach (var a in apps) list.Add(Logo(a, a.Name, a.Id == cur.Id, () => Switch(a.Id))); keys.Add((0, Key("menu", "Mais opções", MediaModule.OpenDrawer))); } else list.Add(Logo(cur, "Trocar de app", false, MediaModule.OpenDrawer));
      foreach (var (_, b) in keys.Where(k => k.Rank < 5 && keys.Count(x => x.Rank < k.Rank) < room - list.Count).ToList()) list.Add(b);
    }
    var s = new StackPanel { Spacing = 4, Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal }; foreach (var e in list) s.Children.Add(e); dock.Child = s; if (Strip) ShowDock(); else if (!external && hide?.IsEnabled != true) HideDock();
  }
}
