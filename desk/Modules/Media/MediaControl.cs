using System.Runtime.InteropServices.WindowsRuntime; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Media.Imaging; using Windows.Media.Control; using Windows.Storage.Streams;
namespace Desk;
using Session = GlobalSystemMediaTransportControlsSession; using Status = GlobalSystemMediaTransportControlsSessionPlaybackStatus;

/// <summary>O que toca no computador, pelo controle de mídia do Windows (SMTC): primeiro o próprio Desk, depois o Spotify instalado, depois o resto.</summary>
public sealed class MediaControl : IMedia {
  sealed class Item { public required Session S; public string App = "", Title = "", Artist = ""; public bool Own, Playing; public int Rank; public IRandomAccessStreamReference? Thumb; }
  GlobalSystemMediaTransportControlsSessionManager? manager; List<Session> live = new(); Item? cur; bool busy, again, newCover = true; DispatcherTimer? soon, fade; string coverOf = ""; int coverHash; BitmapImage? cover, back, shown; readonly List<Session> resume = new();
  public NowPlaying? Now { get; private set; } public bool Playing => Now?.Playing == true; public event Action? Changed;
  /// <summary>A sessão atual nasceu dentro do Desk.</summary>
  public bool Own => cur?.Own == true;

  public async Task Start() {
    Prefs.Changed += k => { if (k == "media") Hub.OnUi(Paint); };
    manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); manager.SessionsChanged += (_, _) => Hub.OnUi(Attach); Attach();
  }
  void Attach() { foreach (var s in live) { s.MediaPropertiesChanged -= OnProps; s.PlaybackInfoChanged -= OnState; } live = manager!.GetSessions().ToList(); foreach (var s in live) { s.MediaPropertiesChanged += OnProps; s.PlaybackInfoChanged += OnState; } Kick(); }
  void OnProps(Session s, MediaPropertiesChangedEventArgs e) { newCover = true; Hub.OnUi(Kick); } void OnState(Session s, PlaybackInfoChangedEventArgs e) => Hub.OnUi(Kick);
  /// <summary>Os avisos do Windows vêm em rajada; leio uma vez só.</summary>
  internal void Kick() { if (soon == null) { soon = new() { Interval = TimeSpan.FromMilliseconds(150) }; soon.Tick += (_, _) => { soon.Stop(); Hub.Run("Vídeo e música", Read); }; } soon.Start(); }
  async Task Read() { if (busy) { again = true; return; } busy = true; try { do { again = false; await Once(); } while (again); } finally { busy = false; } }
  async Task<List<Item>> Look() {
    var l = new List<Item>();
    foreach (var s in live.ToArray()) try { var i = await s.TryGetMediaPropertiesAsync(); if (string.IsNullOrWhiteSpace(i?.Title)) continue; var id = s.SourceAppUserModelId ?? ""; var mine = await MediaModule.Tv.OwnerOf(id, i.Title); var pc = id.Contains("spotify", StringComparison.OrdinalIgnoreCase);
        l.Add(new() { S = s, App = mine ?? (pc ? "Spotify" : Pretty(id)), Title = i.Title.Trim(), Artist = (i.Artist ?? "").Trim(), Own = mine != null, Rank = mine != null ? 0 : pc ? 1 : 2, Playing = s.GetPlaybackInfo()?.PlaybackStatus == Status.Playing, Thumb = i.Thumbnail }); }
      catch (Exception e) { Log.Info("Sessão de mídia sumiu no meio da leitura: " + e.Message); }
    return l;
  }
  async Task Once() {
    var l = await Look(); var key = cur?.S.SourceAppUserModelId; var was = cur;
    // com nada tocando fica na última, para o botão retomar o que a pessoa pausou
    cur = l.Where(i => i.Playing).MinBy(i => i.Rank) ?? (was != null ? l.FirstOrDefault(i => i.S.SourceAppUserModelId == key && i.Own == was.Own) : null) ?? l.MinBy(i => i.Rank);
    if (cur == null) { cover = back = null; coverOf = ""; coverHash = 0; }
    else { var of = cur.App + "\n" + cur.Title + "\n" + cur.Artist; if (of != coverOf || newCover) { newCover = false; await LoadCover(cur.Thumb, of != coverOf); coverOf = of; } }
    var n = cur == null ? null : new NowPlaying(cur.App, cur.Title, cur.Artist, cur.Playing, cover); if (!Equals(n, Now)) { Now = n; Changed?.Invoke(); } Paint();
  }
  async Task LoadCover(IRandomAccessStreamReference? r, bool other) {
    byte[]? b = null; try { if (r != null) { using var s = await r.OpenReadAsync(); if (s.Size is > 0 and < 20_000_000) { b = new byte[s.Size]; await s.ReadAsync(b.AsBuffer(), (uint)s.Size, InputStreamOptions.None); } } } catch (Exception e) { Log.Info("Capa ilegível: " + e.Message); }
    if (b == null) { if (other) { cover = back = null; coverHash = 0; } return; } var h = new HashCode(); h.AddBytes(b); var k = h.ToHashCode(); if (k == coverHash && cover != null) return;
    try { var c = new BitmapImage { DecodePixelWidth = 320 }; await Fill(c, b); var s = new BitmapImage { DecodePixelWidth = 32 }; await Fill(s, b); (cover, back, coverHash) = (c, s, k); } catch (Exception e) { cover = back = null; coverHash = 0; Log.Info("Capa ilegível: " + e.Message); }
  }
  internal static async Task Fill(BitmapImage img, byte[] b) { using var s = new InMemoryRandomAccessStream(); await s.WriteAsync(b.AsBuffer()); s.Seek(0); await img.SetSourceAsync(s); }
  static string Pretty(string id) { var k = id.ToLowerInvariant(); if (k.Contains("chrome")) return "Chrome"; if (k.Contains("edge")) return "Edge"; if (k.Contains("firefox") || k.StartsWith("308046b0")) return "Firefox"; if (k.Contains("zune")) return "Reprodutor de mídia"; var n = id.Split('!')[0].Split('_')[0].Split('\\', '/')[^1]; if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n[..^4]; n = n.Split('.')[^1]; return n == "" ? "Computador" : char.ToUpper(n[0]) + n[1..]; }

  /// <summary>Fundo do Ambiente com as cores da capa. Some 1,5 s depois de parar, para não piscar entre faixas.</summary>
  void Paint() {
    if (App.Main == null) return; var want = Playing && MediaPrefs.Now.Backdrop ? back : null; fade ??= Slow(); if (ReferenceEquals(want, shown)) { fade.Stop(); return; }
    if (want != null || !MediaPrefs.Now.Backdrop) { fade.Stop(); App.Main.Backdrop(shown = want); } else if (!fade.IsEnabled) fade.Start();
  }
  DispatcherTimer Slow() { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; t.Tick += (_, _) => { t.Stop(); shown = null; App.Main.Backdrop(null); }; return t; }

  // ── comandos. Em teste, só a sessão do próprio processo
  void Do(string what, Func<Session, Windows.Foundation.IAsyncOperation<bool>> act) { var c = cur; if (c == null) { if (what == "tocar") MediaModule.Tv.PlayActive(); return; } if (!c.Own && Hub.Simulated($"{what} em {c.App}")) return; Hub.Run("Vídeo e música", async () => { if (!await act(c.S)) Log.Info($"{c.App} não aceitou {what}"); Kick(); }); }
  public void PlayPause() { if (Playing) Do("pausar", s => s.TryPauseAsync()); else Do("tocar", s => s.TryPlayAsync()); }
  public void Next() => Do("avançar", s => s.TrySkipNextAsync()); public void Previous() => Do("voltar", s => s.TrySkipPreviousAsync());
  string spedOf = ""; double speed = 1; string Track => cur == null ? "" : cur.App + "\n" + cur.Title;
  /// <summary>Vale para o que toca agora; na próxima faixa volta a 1.</summary>
  public double Speed => spedOf == Track ? speed : 1;
  public void Skip(int s) { if (cur is not { } c) return; if (!c.Own && Hub.Simulated($"pular {s} s em {c.App}")) return; Hub.Run("Vídeo e música", async () => {
    bool ok; if (c.Own) ok = await MediaModule.Tv.Ask(c.App, $"window.__desk?.skip({s})??false"); else { var t = c.S.GetTimelineProperties(); var at = t.Position + (c.Playing ? DateTimeOffset.Now - t.LastUpdatedTime : TimeSpan.Zero) + TimeSpan.FromSeconds(s); if (t.EndTime > TimeSpan.Zero && at > t.EndTime) at = t.EndTime; ok = await c.S.TryChangePlaybackPositionAsync(Math.Max(0, at.Ticks)); }
    if (!ok) Toast.Show($"O {c.App} não deixa pular"); }); }
  public void SetSpeed(double x) { if (cur is not { } c) return; if (!c.Own && Hub.Simulated($"velocidade {x} em {c.App}")) return; Hub.Run("Vídeo e música", async () => {
    var ok = c.Own ? await MediaModule.Tv.Ask(c.App, $"window.__desk?.speed({x.ToString(System.Globalization.CultureInfo.InvariantCulture)})??false") : await c.S.TryChangePlaybackRateAsync(x); if (ok) { speed = x; spedOf = Track; Changed?.Invoke(); } else Toast.Show($"O {c.App} não deixa mudar a velocidade"); }); }
  /// <summary>Pausa tudo o que toca dentro do Desk e no Spotify, e também a sessão mostrada.</summary>
  public void Pause() => Hub.Run("Vídeo e música", PauseAll);
  async Task PauseAll() {
    var hit = false; await MediaModule.Tv.PausePages();
    for (var turn = 0; turn < 3; turn++) { var l = (await Look()).Where(i => i.Playing && (i.Rank < 2 || i.S.SourceAppUserModelId == cur?.S.SourceAppUserModelId)).ToList(); if (l.Count == 0) break; foreach (var i in l) { if (!i.Own && Hub.Simulated("pausar " + i.App)) continue; if (await i.S.TryPauseAsync()) hit = true; } if (!hit) break; await Task.Delay(350); }
    Kick();
  }
  /// <summary>Entrando numa cena que pausa: guarda o que tocava.</summary>
  internal void Remember() { resume.Clear(); if (cur is { Playing: true }) resume.Add(cur.S); }
  internal void Forget() => resume.Clear();
  internal void ResumeAfterScene() { var l = resume.ToArray(); resume.Clear(); if (l.Length == 0 || cur == null || cur.Playing || !l.Any(s => s.SourceAppUserModelId == cur.S.SourceAppUserModelId)) return; Do("tocar", s => s.TryPlayAsync()); }
}
