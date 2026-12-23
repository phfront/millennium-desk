using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media.Imaging;
namespace Desk;

/// <summary>Um app de vídeo ou música. Domains: onde a página pode navegar; fora deles o link abre no navegador do computador.</summary>
public record MediaApp(string Id, string Name, string Color, string Home, params string[] Domains) {
  public static readonly MediaApp[] All = [
    new("youtube", "YouTube", "1c1c1e", "https://www.youtube.com/", "youtube.com", "google.com", "googleusercontent.com", "gstatic.com", "ytimg.com"),
    new("spotify", "Spotify", "121212", "https://open.spotify.com/", "spotify.com", "spotifycdn.com", "scdn.co", "spotify.net", "google.com", "googleusercontent.com", "gstatic.com", "apple.com", "facebook.com", "cloudflare.com"),
    new("netflix", "Netflix", "1c1c1e", "https://www.netflix.com/", "netflix.com", "nflxext.com", "nflximg.net", "nflxso.net", "nflxvideo.net"),
    new("prime", "Prime Video", "0b79b8", "https://www.primevideo.com/", "primevideo.com", "amazon.com", "amazon.com.br", "media-amazon.com", "aiv-cdn.net", "ssl-images-amazon.com", "google.com", "googleusercontent.com"),
    new("disney", "Disney+", "113ccf", "https://www.disneyplus.com/", "disneyplus.com", "disney.com", "mydisney.com", "go.com", "bamgrid.com", "dssott.com"),
    new("hbomax", "HBO Max", "5b0bf2", "https://play.hbomax.com/", "hbomax.com", "max.com", "hbo.com", "warnermediacdn.com", "wbd.com", "brightline.tv", "google.com", "googleusercontent.com"),
    new("twitch", "Twitch", "9146ff", "https://www.twitch.tv/", "twitch.tv", "ttvnw.net", "jtvnw.net", "twitchcdn.net"),
    new("globoplay", "Globoplay", "1c1c1e", "https://globoplay.globo.com/", "globo.com", "glbimg.com") ];
  /// <summary>Páginas de entrada valem em todos os apps; o Google passa pelo .com.br e pelo youtube.com no meio do caminho.</summary>
  static readonly string[] Login = ["accounts.google.com", "accounts.google.com.br", "accounts.youtube.com", "appleid.apple.com", "facebook.com", "accounts.spotify.com"];
  public static MediaApp? Find(string? id) => All.FirstOrDefault(a => a.Id == id);
  static bool In(string host, IEnumerable<string> l) => l.Any(d => host == d || host.EndsWith("." + d));
  public bool Allows(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" && (In(u.Host, Domains) || In(u.Host, Login));
  public static bool IsLogin(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && (In(u.Host, Login) || u.AbsolutePath.Contains("oauth", StringComparison.OrdinalIgnoreCase) || u.AbsolutePath.Contains("login", StringComparison.OrdinalIgnoreCase));
  static readonly Dictionary<string, BitmapImage> logos = new();
  BitmapImage Image() { if (logos.TryGetValue(Id, out var b)) return b; b = logos[Id] = new(); var img = b; Hub.Run("Vídeo", () => MediaControl.Fill(img, Convert.FromBase64String(MediaLogos.Png[Id]))); return b; }
  /// <summary>Logo num azulejo da cor do app; alguns são brancos e sumiriam no visual claro.</summary>
  public FrameworkElement Logo(double size) => new Border { Width = size, Height = size, CornerRadius = new(size * .27), Background = Theme.Brush(Color), IsHitTestVisible = false, Child = new Image { Source = Image(), Margin = new(size * (Id is "disney" or "globoplay" or "prime" ? .08 : .16)) } };
}

/// <summary>Chave "media". active e hidden vêm da 0.1.</summary>
public class MediaPrefs {
  public string Active { get; set; } = "youtube";
  public List<string> Hidden { get; set; } = new();
  /// <summary>Ordem no menu; o que faltar entra no fim.</summary>
  public List<string> Order { get; set; } = new();
  /// <summary>App ao abrir o Desk; vazio = o último usado.</summary>
  public string Start { get; set; } = "";
  public bool Backdrop { get; set; } = true;
  /// <summary>Minutos que um app fora da tela fica carregado sem tocar; 0 fecha na troca.</summary>
  public int ParkMinutes { get; set; } = 5;
  /// <summary>No Cinema e no bloco pequeno, o player ocupa tudo.</summary>
  public bool Fill { get; set; } = true;
  /// <summary>Lado dos controles: "right" | "left" | "top" | "bottom".</summary>
  public string Side { get; set; } = "right";
  /// <summary>true: controles numa faixa própria, fora do vídeo.</summary>
  public bool Fixed { get; set; }
  /// <summary>Volta a tocar ao sair da cena que pausou.</summary>
  public bool Resume { get; set; } = true;
  /// <summary>Numa cena sem o bloco: "play" segue tocando, "pause" pausa.</summary>
  public string WhenHidden { get; set; } = "play";
  public Dictionary<string, double> Volumes { get; set; } = new();
  public static MediaPrefs Now => Prefs.Get<MediaPrefs>("media");
  public IEnumerable<MediaApp> Sorted() => MediaApp.All.OrderBy(a => Order.IndexOf(a.Id) is var i && i < 0 ? 99 : i);
  /// <summary>Os ligados, na ordem. Sempre pelo menos um.</summary>
  public List<MediaApp> Apps() { var l = Sorted().Where(a => !Hidden.Contains(a.Id)).ToList(); return l.Count > 0 ? l : [MediaApp.All[0]]; }
  public MediaApp Current() { var l = Apps(); return l.FirstOrDefault(a => a.Id == Active) ?? l[0]; }
  public double Volume(string id) => Math.Clamp(Volumes.GetValueOrDefault(id, 1), 0, 1);
  /// <summary>Muda sem aviso (app aberto, volume).</summary>
  public static void Quiet(Action<MediaPrefs> change) { var p = Now; change(p); Prefs.Set("media", p); }
}

public class MediaModule : DeskModule {
  internal static readonly MediaBlock Tv = new(); internal static readonly MediaControl Control = new();
  public override IEnumerable<Block> Blocks => [Tv];
  public override IEnumerable<BarItem> BarItems => [new BarItem("media", "O que toca", "media", v => new NowItem(v))];
  public override IEnumerable<SettingsPage> Pages => [new MediaPage()];
  public override void Start() {
    Hub.Media = Control; var p = MediaPrefs.Now; if (MediaApp.Find(p.Start) is { } a && a.Id != p.Active && !p.Hidden.Contains(a.Id)) MediaPrefs.Quiet(x => x.Active = a.Id);
    Tv.Listen(); Hub.Run("Vídeo e música", Control.Start);
  }

  public static bool InCinema => Scenes.Current.Id == "cinema";
  public static void Cinema() { if (InCinema) Scenes.Back(); else Scenes.Go("cinema"); }
  /// <summary>Gaveta: o que toca, apps ligados e as ações do app aberto.</summary>
  public static void OpenDrawer() => App.Main.OpenMenu("media", "Vídeo e música", Drawer);
  /// <summary>Com o vídeo grande na cena, a barra mostra o app aberto; tocar abre troca de app, voltar, início, recarregar e Cinema.</summary>
  internal static FrameworkElement BarButton(bool vertical) {
    var a = MediaPrefs.Now.Current(); var t = Kit.Text(a.Name, 15, null, 600); t.MaxWidth = 96; var c = Kit.Line(12, a.Logo(36), t); if (!vertical) c.Children.Add(Kit.Icon("up", 18, Theme.Mut));
    var b = new Btn { Height = vertical ? 56 : 72, Padding = new(8, 0, 8, 0), HorizontalAlignment = HorizontalAlignment.Center, Content = c }; AutomationProperties.SetName(b, "Controles do vídeo"); b.On(OpenDrawer);
    var play = Kit.IconButton("play", "Tocar", Hub.Media.PlayPause, 56, false); void Draw() { var n = Hub.Media.Now; play.IsEnabled = n != null; play.Content = Kit.Icon(n?.Playing == true ? "pause" : "play"); AutomationProperties.SetName(play, n?.Playing == true ? "Pausar" : "Tocar"); } play.Loaded += (_, _) => { Hub.Media.Changed -= Draw; Hub.Media.Changed += Draw; Draw(); }; play.Unloaded += (_, _) => Hub.Media.Changed -= Draw; Draw();
    play.HorizontalAlignment = HorizontalAlignment.Center; return vertical ? Kit.Stack(b, play) : Kit.Line(2, b, play);
  }
  internal static void RefreshDrawer() { if (App.Main is { MenuId: "media" } m) m.RefreshMenu(Drawer); }
  static UIElement Drawer() {
    var p = MediaPrefs.Now; var cur = p.Current(); var s = Kit.Pile(10); var now = Hub.Media.Now;
    if (now != null) { var t = Kit.Stack(Title(now.Title), Kit.Text(now.Artist != "" ? now.Artist : now.App, 15, Theme.Mut)); t.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Kit.Cols("64,*", 14, Cover(now, 64), t)); s.Children.Add(Kit.Tiles(3, 10, Stretch(Kit.IconButton("prev", "Anterior", Hub.Media.Previous)), Stretch(Kit.IconButton(now.Playing ? "pause" : "play", now.Playing ? "Pausar" : "Tocar", Hub.Media.PlayPause)), Stretch(Kit.IconButton("next", "Próxima", Hub.Media.Next))));
      if (!now.App.Contains("Spotify") && now.App != "Netflix") { // música não precisa, e a Netflix trava com pulo de fora
        double[] steps = [1, 1.25, 1.5, 2]; var x = Hub.Media.Speed; var next = steps[(Array.IndexOf(steps, x) + 1) % steps.Length]; Btn K(string t, string name, Action a) { var b = Kit.Button(t, a); AutomationProperties.SetName(b, name); b.Padding = new(0); return Stretch(b); }
        s.Children.Add(Kit.Tiles(3, 10, K("−10 s", "Voltar 10 segundos", () => Hub.Media.Skip(-10)), K(x.ToString("0.##", new System.Globalization.CultureInfo("pt-BR")) + "×", "Velocidade", () => Hub.Media.SetSpeed(next)), K("+10 s", "Avançar 10 segundos", () => Hub.Media.Skip(10)))); } }
    var apps = p.Apps().Select(a => { var on = a.Id == cur.Id; var sub = now?.App == a.Name && now.Playing ? "Tocando" : on ? "Na tela" : Tv.IsOpen(a.Id) ? "Aberto" : "";
      var b = new Btn { Height = 60, Padding = new(12, 0, 16, 0), CornerRadius = new(14), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = on ? Theme.Hi : Kit.Clear, Content = Kit.Cols("36,*,auto", 14, a.Logo(36), Kit.Text(a.Name, 17, null, on ? 600 : 500), Kit.Text(sub, 15, Theme.Mut)) }; AutomationProperties.SetName(b, a.Name); return (UIElement)b.On(() => { App.Main.CloseMenu(); Tv.Switch(a.Id); }); }).ToArray();
    s.Children.Add(Kit.Group(apps)); s.Children.Add(Kit.Tiles(3, 10, Stretch(Kit.IconButton("back", "Voltar uma página", Tv.Back)), Stretch(Kit.IconButton("home", "Ir ao início", () => Tv.Home(cur.Id))), Stretch(Kit.IconButton("reload", "Recarregar", () => Tv.Reload(cur.Id)))));
    var more = new List<UIElement>(); if (Scenes.Find("cinema") != null) more.Add(Kit.Item(InCinema ? "Sair do Cinema" : "Ver em Cinema", "film", () => { App.Main.CloseMenu(); Cinema(); }));
    if (cur.Id == "spotify") more.Add(Kit.Item("Abrir o do computador", "music", OpenSpotify)); if (Tv.IsOpen(cur.Id)) more.Add(Kit.Item("Desligar o " + cur.Name, "power", () => Tv.PowerOff(cur.Id))); more.Add(Kit.Item("Ajustes de vídeo e música", "gear", () => App.Main.OpenSettings("media"))); s.Children.Add(Kit.Group(more.ToArray())); return s;
  }
  static TextBlock Title(string s) { var t = Kit.Text(s, 17, null, 600, true); t.MaxLines = 2; return t; }
  internal static Btn Stretch(Btn b) { b.Width = double.NaN; b.HorizontalAlignment = HorizontalAlignment.Stretch; return b; }
  internal static FrameworkElement Cover(NowPlaying n, double size) => new Border { Width = size, Height = size, CornerRadius = new(size > 90 ? 16 : 12), Background = Theme.Fill, Child = n.Cover != null ? new Image { Source = n.Cover, Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill } : Kit.Icon("music", size * .45, Theme.Mut) };
  /// <summary>O programa instalado, pela pasta ou pela loja; sem ele, o endereço spotify:.</summary>
  public static void OpenSpotify() {
    if (Hub.Simulated("abrir o Spotify do computador")) return; string F(Environment.SpecialFolder f, params string[] p) => Path.Combine([Environment.GetFolderPath(f), .. p]);
    var exe = new[] { F(Environment.SpecialFolder.ApplicationData, "Spotify", "Spotify.exe"), F(Environment.SpecialFolder.LocalApplicationData, "Microsoft", "WindowsApps", "Spotify.exe") }.FirstOrDefault(File.Exists);
    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe ?? "spotify:") { UseShellExecute = true }); } catch (Exception e) { Log.Error("Vídeo e música", "O Spotify do computador não abriu", e); Toast.Show("Não achei o Spotify neste computador"); }
  }
}

/// <summary>Item da barra: capa, título, artista e controles. Na lateral, só o título e os controles.</summary>
sealed class NowItem : Grid {
  readonly bool vertical; NowPlaying? last; bool drawn;
  public NowItem(bool v) { vertical = v; Loaded += (_, _) => { Hub.Media.Changed -= Draw; Hub.Media.Changed += Draw; Draw(); }; Unloaded += (_, _) => Hub.Media.Changed -= Draw; Draw(); }
  void Draw() {
    var n = Hub.Media.Now; if (drawn && Equals(n, last)) return; drawn = true; last = n; Children.Clear(); var app = MediaPrefs.Now.Current();
    var title = Kit.Text(n?.Title ?? app.Name, vertical ? 15 : 17, null, 600); var sub = Kit.Text(n == null ? "Nada tocando" : n.Artist != "" ? n.Artist : n.App, 15, Theme.Mut); var t = Kit.Stack(title, sub); t.VerticalAlignment = VerticalAlignment.Center; if (vertical) title.TextAlignment = sub.TextAlignment = TextAlignment.Center;
    Btn I(string i, string name, Action a) { var b = Kit.IconButton(i, name, a, 56, false); b.IsEnabled = n != null; b.Opacity = n != null ? 1 : .4; return b; } var play = I(n?.Playing == true ? "pause" : "play", n?.Playing == true ? "Pausar" : "Tocar", Hub.Media.PlayPause); var next = I("next", "Próxima", Hub.Media.Next);
    Btn Info(FrameworkElement c, double w) { var b = new Btn { Width = w, Height = vertical ? 56 : 72, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = c }; AutomationProperties.SetName(b, "O que toca"); return b.On(MediaModule.OpenDrawer); }
    if (vertical) { var keys = Kit.Line(8, play, next); keys.HorizontalAlignment = HorizontalAlignment.Center; Children.Add(Kit.Stack(Info(t, 136), keys)); }
    else Children.Add(Kit.Line(0, Info(Kit.Cols("56,*", 12, n != null ? MediaModule.Cover(n, 56) : app.Logo(56), t), 256), I("prev", "Anterior", Hub.Media.Previous), play, next));
  }
}
