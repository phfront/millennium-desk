using System.Text.Json; using Desk.CoreAudio;
namespace Desk;

public record AudioAlert(string Id, string Title, string Text, string Button, Action? Fix);

/// <summary>O som do computador. Uma thread própria lê e escreve; State, Set e os eventos chegam prontos na thread da tela.</summary>
public sealed class AudioEngine : IVoice, IAudio {
  public static readonly AudioEngine I = new();
  class Last { public string Mic { get; set; } = ""; public string Out { get; set; } = ""; /* o som de antes da Reunião */ public SceneSound? Before { get; set; } }
  static AudioPrefs P => Prefs.Get<AudioPrefs>("audio");

  // ── o que a tela vê (só a thread da tela lê)
  public Sound State { get; private set; } = new() { Error = "Lendo o som do Windows" }; public Sonic.Set Set { get; private set; } = new(null, null, null, null, null);
  public IReadOnlyList<AudioAlert> Alerts { get; private set; } = []; public bool InCall { get; private set; } public string CallApp { get; private set; } = ""; public DateTime CallSince { get; private set; } public DateTime CallEnded { get; private set; }
  /// <summary>Na rota do cabo, a chamada ouve o microfone físico: desligar só o Escutar não a cala.</summary>
  public bool Leak { get; private set; }
  /// <summary>Ninguém ouve o Pedro, de verdade.</summary>
  public bool Silent => Set.Muted && !Leak;
  public event Action? Changed; event Action? voiceChanged; event Action? IVoice.Changed { add => voiceChanged += value; remove => voiceChanged -= value; }

  // ── thread do áudio
  readonly Queue<Action> jobs = new(); readonly AutoResetEvent wake = new(false); readonly Dictionary<string, Cmd> volumes = new(); readonly MeetingWatch meeting = new(); Thread? thread; volatile bool stop; long dirty, next; Sound cur = new(); string shown = ""; Last last = new(); DateTime stuck; bool loaded; string error = "";
  public void Start() {
    last = Prefs.Get<Last>("audio.last"); thread = new Thread(Loop) { IsBackground = true, Name = "Áudio" }; thread.SetApartmentState(ApartmentState.MTA); thread.Start();
    Prefs.Changed += k => { if (k == "audio") Soon(0); }; Scenes.Entered += (s, old) => { Pulse.Set("audio.meeting", null); Enter(s, old); };
  }
  public void Stop() { stop = true; wake.Set(); thread?.Join(1500); }
  void Soon(int ms) { Interlocked.Exchange(ref dirty, Environment.TickCount64 + ms); wake.Set(); }
  void Post(Action a) { lock (jobs) jobs.Enqueue(a); wake.Set(); }
  void Loop() {
    try { using (Watchdog.In("Áudio", "pedir os avisos do Windows")) Win.Watch(() => Soon(150)); } catch (Exception e) { Log.Error("Áudio", "O Windows não avisa das mudanças; releio a cada 4 s", e); }
    while (!stop) {
      Action? job = null; lock (jobs) if (jobs.Count > 0) job = jobs.Dequeue(); if (job != null) { try { job(); } catch (Exception e) { Log.Error("Áudio", e.Message, e); } continue; }
      var now = Environment.TickCount64; var d = Interlocked.Read(ref dirty); var due = d > 0 ? Math.Min(d, next) : next; if (now < due) { wake.WaitOne((int)(due - now)); continue; }
      if (d > 0 && now >= d) Interlocked.CompareExchange(ref dirty, 0, d); next = now + (meeting.On ? 1500 : 4000); try { Fresh(); Publish(); } catch (Exception e) { Log.Error("Áudio", "A leitura do som falhou", e); }
    }
    try { Win.Unwatch(); } catch { }
  }
  DateTime simAt;
  /// <summary>Lê o Windows. Em teste lê uma vez e segue com o estado simulado; DESK_DATA\audio-sim.json troca esse estado.</summary>
  void Fresh() {
    if (Hub.Testing) {
      var f = Path.Combine(Paths.Data, "audio-sim.json"); var at = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : default; if (at != default && at != simAt) { simAt = at; cur = JsonSerializer.Deserialize<Sound>(File.ReadAllText(f), Prefs.Json)!; loaded = true; Log.Info("SIMULADO áudio: estado novo"); } if (loaded) return;
    }
    try { using (Watchdog.In("Áudio", "ler o som do Windows")) cur = Win.Read(); error = ""; if (!loaded) Log.Info($"Áudio lido: {cur.Outputs.Count} saídas, {cur.Inputs.Count} microfones, {cur.Apps.Count} programas, {cur.MicUsers.Count} usando microfone"); loaded = true; }
    catch (Exception e) { if (error != e.Message) Log.Error("Áudio", "Não consegui ler o som do Windows", e); error = e.Message; cur = cur with { Available = false, Error = e.Message }; }
  }
  Sonic.Set Now() => Sonic.Resolve(cur, P.Mic, last.Mic);
  void Exec(Cmd c) { using (Watchdog.In("Áudio", "mudar o som: " + c.Op)) Win.Write(c); cur = Sonic.Apply(cur, c); }
  void Exec(IEnumerable<Cmd> l) { foreach (var c in l) Exec(c); }

  readonly MuteKeeper keeper = new(); string fed = "";
  void Publish() {
    var set = Now(); if (cur.Available && keeper.See(set.Mic?.Id ?? "", set.Muted && Leaks(set).Count == 0)) {
      var to = set.Mic!.Short; try { Mute(true); Log.Info($"O microfone mudou para {to}; mantive a voz muda"); Toast.Show($"O microfone mudou para {to}. A voz continua muda."); } catch (Exception e) { Log.Error("Áudio", $"O microfone mudou para {to} e não consegui mutar", e); Toast.Show($"O microfone mudou para {to} e está aberto"); } set = Now(); }
    // Uma vez por microfone: se alguém desligar o Escutar no Windows depois, o Desk respeita
    if (cur.Available && set is { Route: "direct", Mic: { } mic, CableIn: not null } && fed != mic.Id) { fed = mic.Id; try { var l = Sonic.Feed(set, mic).ToList(); Exec(l); if (l.Count > 0) Log.Info($"{mic.Short} agora entra também em {set.CableIn!.Short}"); } catch (Exception e) { Log.Error("Áudio", "Não consegui mandar a voz para o cabo", e); } set = Now(); }
    var p = P; var scene = Scenes.Current; var now = DateTime.Now;
    if (cur.Available && (p.Mic == null && set.Mic is { } m && (m.IsDefault || m.IsComm || m.Listen) && m.Id != last.Mic || set.Out is { Cable: false } o && o.Id != last.Out)) { last = new() { Mic = p.Mic == null && set.Mic != null ? set.Mic.Id : last.Mic, Out = set.Out is { Cable: false } x ? x.Id : last.Out, Before = last.Before }; Prefs.Set("audio.last", last); }
    var user = Sonic.Call(cur, set); var ev = cur.Available ? meeting.See(user, now) : ""; var alerts = Look(set, p, scene, user, now, out var leak);
    var state = cur; bool on = meeting.On; var (app, since, ended, early) = (meeting.App, meeting.Since, meeting.Ended, meeting.Early); var sig = JsonSerializer.Serialize(new { state, set.Mic, alerts = alerts.Select(a => a.Id + a.Text + a.Button), on, app, leak }); if (sig == shown && ev == "") return; shown = sig;
    Hub.OnUi(() => {
      var v = (((IVoice)this).Available, Silent); State = state; Set = set; Alerts = alerts; Leak = leak; (InCall, CallApp, CallSince, CallEnded) = (on, app, since, ended); foreach (var id in new[] { "cable-output", "mic-stuck", "other-mic" }) Pulse.Set("audio." + id, alerts.FirstOrDefault(a => a.Id == id) is { } a ? new(a.Button == "Mutar de verdade" ? 110 : 80, a.Title, a.Text, a.Fix != null ? a.Button : null, a.Fix) : null);
      Pulse.Set("audio.dnd", state.Dnd && Scenes.ActiveId == "reuniao" ? new(1, "Não perturbe ligado") : null); if (ev != "") Meeting(ev, early);
      Changed?.Invoke(); if (v != (((IVoice)this).Available, Silent)) voiceChanged?.Invoke();
    });
  }
  List<AudioAlert> Look(Sonic.Set d, AudioPrefs p, Scene scene, MicUser? user, DateTime now, out bool leak) {
    var l = new List<AudioAlert>(); leak = false; if (!cur.Available) return l; var phys = cur.Outputs.Where(o => !o.Cable).ToList();
    if (p.Warnings.CableOutput && d.Out is { Cable: true } && (Sonic.Find(phys, scene.Sound.Output) ?? phys.FirstOrDefault(o => o.Id == last.Out) ?? phys.FirstOrDefault()) is { } back) l.Add(new("cable-output", "O som está indo para o cabo", "Você não ouve nada e a reunião ouve tudo", "Voltar para " + back.Short, () => SetOutput(back)));
    // Um ditado troca o microfone por alguns segundos; só avisa se ficou
    var other = d.In is { Cable: true } && d.In.Id != d.CableIn?.Id; var isStuck = p.Warnings.MicStuck && d.Mic != null && (other || d.Route == "cable" && scene.Sound.Voice == "direct"); if (!isStuck) stuck = default; else if (stuck == default) stuck = now;
    if (isStuck && now - stuck >= TimeSpan.FromSeconds(10)) { var to = scene.Sound.Voice == "cable" ? "cable" : "direct"; l.Add(new("mic-stuck", "O microfone ficou no cabo", other ? "O padrão do Windows é " + d.In!.Short : $"A cena {scene.Name} usa o microfone direto", to == "cable" ? "Voltar para a reunião" : "Voltar para " + d.Mic!.Short, () => SetRoute(to))); }
    var open = Leaks(d); leak = open.Count > 0; var who = Sonic.Calls(cur, d).FirstOrDefault(u => open.Any(i => i.Id == u.Device))?.Name; var tip = d.CableIn != null ? $"Escolha o microfone {d.CableIn.Short} nas opções dele" : "O mudo só vale no outro microfone";
    if (leak && d.Muted) l.Add(new("other-mic", who != null ? $"O {who} ainda te ouve" : $"{open[0].Short} continua aberto", who != null ? tip : "Você mutou outro microfone", "Mutar de verdade", () => SetMuted(true)));
    else if (who != null && d.Route == "cable") l.Add(new("other-mic", $"O {who} não ouve os Sons", tip, "", null));
    else if (user is { Device: not "" } && d.Route == "direct" && user.Device == d.CableIn?.Id && !d.Feeding) l.Add(new("other-mic", $"O {user.Name} não ouve a sua voz", "Ele ouve o cabo e a voz está direta", "Mandar pelo cabo", () => SetRoute("cable")));
    return l;
  }

  // ── reunião
  Microsoft.UI.Xaml.DispatcherTimer? expire;
  void Say(Pulse.Message m, double minutes) { Pulse.Set("audio.meeting", m with { Dismiss = Dismiss }); expire?.Stop(); expire = Hub.Every(minutes * 60, () => { expire!.Stop(); Pulse.Set("audio.meeting", null); }); }
  /// <summary>Some com a sugestão; não volta para a mesma reunião.</summary>
  public void Dismiss() { expire?.Stop(); suggesting = false; Pulse.Set("audio.meeting", null); Changed?.Invoke(); }
  bool suggesting; public bool Suggesting => suggesting && InCall && Scenes.Current.Id != "reuniao";
  void Meeting(string ev, bool early) {
    var how = P.Meeting; suggesting = false; if (ev == "ended") { if (how != "nothing" && Scenes.ActiveId == "reuniao") Say(new(100, "A reunião acabou", "Durou " + Span(CallEnded - CallSince), "Voltar", Scenes.Back), 10); else Pulse.Set("audio.meeting", null); return; }
    if (how == "nothing" || Scenes.ActiveId == "reuniao" || Scenes.Find("reuniao") == null) return;
    // Reunião que já corria quando o Desk abriu só é sugerida: nada muda na abertura
    if (how == "enter" && !early) { Scenes.Go("reuniao"); Toast.Show($"Reunião no {CallApp}", Scenes.Back); return; }
    suggesting = true; Say(new(100, "Reunião começou", $"O {CallApp} abriu o microfone", "Entrar em Reunião", () => Scenes.Go("reuniao")), 3);
  }
  public static string Span(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{Math.Max(0, t.Minutes):00}:{Math.Max(0, t.Seconds):00}";

  // ── comandos (qualquer thread)
  /// <summary>Lê, faz, relê e publica. Falha vira aviso.</summary>
  void Do(string what, Action a) => Post(() => { try { Fresh(); if (!cur.Available) throw new Refused("o som do Windows não respondeu"); a(); } catch (Exception e) { Log.Error("Áudio", $"{what}: {e.Message}", e is Refused ? null : e); Toast.Show($"{what}: {e.Message}"); } finally { Fresh(); Publish(); } });
  bool IVoice.Available => State.Available && Set.Mic != null; bool IVoice.Muted => Silent;
  public void Toggle() => SetMuted(!Silent);
  /// <summary>Pelo teclado: vale o que o Windows diz agora, não o que está na tela.</summary>
  public void ToggleNow() => Do("Voz", () => { var d = Now(); Mute(!d.Muted || Leaks(d).Count > 0); });
  public void SetMuted(bool muted) => Do(muted ? "Não consegui mutar" : "Não consegui abrir a voz", () => Mute(muted));
  /// <summary>Microfones físicos por onde ainda dá para ouvir o Pedro, fora do que o botão controla: chamada direta no físico, outro microfone virou o padrão, ou outro ficou com o Escutar no cabo.</summary>
  List<Dev> Leaks(Sonic.Set d) {
    if (d.Mic == null) return []; var used = Sonic.Calls(cur, d).Select(u => u.Device).ToHashSet();
    return cur.Inputs.Where(i => !i.Cable && !i.Muted && i.Volume >= .005 && (i.Id == d.Mic.Id ? d.Route == "cable" && used.Contains(i.Id) : used.Contains(i.Id) || d.Route == "direct" && i.IsDefault || i.Listen && d.CableOut != null && i.ListenTarget == d.CableOut.Id)).ToList();
  }
  void Mute(bool muted) { keeper.Say(muted); if (muted) foreach (var i in Leaks(Now())) Exec(new Cmd("setMute", i.Id, On: true));
    else if (Now() is { Route: "direct", Mic: { } m } n && n.In?.Id != m.Id) Exec(new Cmd("setDefault", m.Id)); // o Windows trocou o padrão: abrir a voz é abrir o microfone escolhido
    Exec(Sonic.Mute(Now(), muted)); Fresh(); bool Done() => Now().Muted == muted && !(muted && Leaks(Now()).Count > 0); if (Done()) return; Thread.Sleep(200); Fresh(); if (!Done()) throw new Refused(muted ? "a voz continua aberta. Mute no programa da reunião" : "a voz continua muda"); }
  public void SetRoute(string route) => Do("Voz", () => Exec(Sonic.Route(Now(), route)));
  public void SetOutput(Dev d) { var old = Set.Out; Do("Saída", () => { Exec(new Cmd("setDefault", d.Id)); Toast.Show("Ouvindo em " + d.Short, old == null || old.Id == d.Id ? null : () => SetOutput(old)); }); }
  public void UseMic(DeviceRef? r) => Do("Microfone", () => { var p = P; var old = p.Mic; var to = Sonic.Resolve(cur, r, last.Mic).Mic ?? throw new Refused("nenhum microfone encontrado"); Exec(Sonic.Swap(Now(), to)); p.Mic = r; Prefs.Set("audio", p); Toast.Show(r == null ? "Microfone automático" : "Microfone: " + to.Short, () => UseMic(old)); });
  public void SetVolume(string id, double v) => Later(new("setVolume", id, v)); public void SetAppVolume(string key, double v) => Later(new("setAppVolume", key, v));
  /// <summary>Arrastando, só o último valor de cada controle interessa.</summary>
  void Later(Cmd c) { bool first; lock (volumes) { first = volumes.Count == 0; volumes[c.Op + c.Id] = c; } if (first) Post(() => { Cmd[] l; lock (volumes) { l = volumes.Values.ToArray(); volumes.Clear(); } foreach (var x in l) try { Exec(x); } catch (Exception e) { Log.Error("Áudio", "Volume: " + e.Message, e is Refused ? null : e); Toast.Show("Volume: " + e.Message); } Publish(); }); }
  public void SetMute(string id, bool on) => Do("Mudo", () => Exec(new Cmd("setMute", id, On: on))); public void SetAppMute(string key, bool on) => Do("Mudo", () => Exec(new Cmd("setAppMute", key, On: on)));
  public void SetDnd(bool on) => Do("Não perturbe", () => Exec(new Cmd("setDnd", On: on))); public void SetDucking(bool on) => Do("Chamadas", () => Exec(new Cmd("setDucking", On: on)));

  // ── cenas
  public void Apply(Scene s) => Enter(s, Scenes.LeftInMeeting && s.Id != "reuniao" ? Scenes.Find("reuniao") : null);
  static SceneSound Copy(SceneSound s) => JsonSerializer.Deserialize<SceneSound>(JsonSerializer.Serialize(s, Prefs.Json), Prefs.Json)!;
  /// <summary>Aplica o som da cena. Entrando na Reunião guarda como estava; saindo dela, devolve o que ela mexeu.</summary>
  void Enter(Scene s, Scene? old) {
    var c = Copy(s.Sound); var name = s.Name; var going = s.Id == "reuniao" && old?.Id != "reuniao"; var left = old?.Id == "reuniao" && s.Id != "reuniao" ? Copy(old.Sound) : null; var (sounds, monitor) = (Hub.Sounds.Volume, Hub.Sounds.MonitorVolume);
    if (left == null && c.Output == null && c.Voice == "" && c.Dnd == "" && !c.PauseMedia && !c.SetVolumes && c.Apps.Count == 0) { Soon(0); return; }
    Post(() => {
      Fresh(); if (!cur.Available) { if (c.PauseMedia) Hub.OnUi(Hub.Media.Pause); Toast.Show($"{name}: o som do Windows não respondeu"); return; }
      if (going) { last.Before = Sonic.Photo(cur, Now(), sounds, monitor); Prefs.Set("audio.last", last); } else if (left != null && last.Before is { } b4) { c = Sonic.Return(left, b4, c, Sonic.Photo(cur, Now(), sounds, monitor)); last.Before = null; Prefs.Set("audio.last", last); }
      var bad = Sonic.Scene(c, () => cur, Now, Exec, (a, b) => Hub.OnUi(() => Hub.Sounds.SetVolumes(a, b)), () => Hub.OnUi(Hub.Media.Pause));
      Fresh(); Publish(); if (bad.Count == 0) return; foreach (var b in bad) Log.Error("Cena " + name, b); Toast.Show($"{name}: {bad[0]}{(bad.Count > 1 ? $" (e mais {bad.Count - 1} em Ajustes, Sistema)" : "")}");
    });
  }
  /// <summary>Só saídas físicas: mandar o som dos programas para o cabo é justamente o defeito que o Desk avisa.</summary>
  public IReadOnlyList<DeviceRef> Outputs => State.Outputs.Where(d => !d.Cable).Select(d => new DeviceRef { Id = d.Id, Name = d.Short }).ToList();
  public IReadOnlyList<SceneApp> Apps => Sonic.Visible(State).Select(a => new SceneApp { Key = a.Key, Name = a.Name, Volume = a.Volume }).ToList();
  public SceneSound Snapshot() => Sonic.Photo(State, Set, Hub.Sounds.Volume, Hub.Sounds.MonitorVolume);
}
