using System.Collections.Concurrent; using System.Diagnostics; using System.Reflection; using System.Runtime.CompilerServices; using System.Runtime.InteropServices; using NAudio.CoreAudioApi; using NAudio.CoreAudioApi.Interfaces; using NAudio.Wave;
namespace Desk;

/// <summary>
/// Lista de aparelhos da NAudio sem o construtor dela. O Windows entrega um objeto só por processo, e o .NET guarda o primeiro tipo que o embrulhou: como o módulo Áudio tem a classe dele para o mesmo objeto, quem chega depois quebra com InvalidCastException.
/// Um embrulho único, fora desse cache, convive com qualquer um.
/// </summary>
static class SoundDevices {
  static readonly Guid Class = new("BCDE0395-E52F-467C-8E3D-C4579291692E"), Unknown = new("00000000-0000-0000-C000-000000000046"); static readonly FieldInfo Real = typeof(MMDeviceEnumerator).GetField("realEnumerator", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException("NAudio mudou por dentro: realEnumerator");
  [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid c, nint outer, uint context, in Guid i, out nint p);
  public static MMDeviceEnumerator Open() { Marshal.ThrowExceptionForHR(CoCreateInstance(Class, 0, 23, Unknown, out var p)); try { var e = (MMDeviceEnumerator)RuntimeHelpers.GetUninitializedObject(typeof(MMDeviceEnumerator)); Real.SetValue(e, Marshal.GetUniqueObjectForIUnknown(p)); return e; } finally { Marshal.Release(p); } }
}

/// <summary>Uma saída aberta lendo a mistura. Nos testes, um relógio puxa os blocos sem encostar em aparelho nenhum.</summary>
sealed class SoundBus : ISampleProvider, IDisposable {
  readonly SoundMixer mixer; readonly int bus; WasapiOut? output; MMDevice? device; volatile bool closed; public string DeviceId { get; } public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SoundDecoder.Rate, 2);
  public SoundBus(SoundMixer m, int b, SoundOutput d, Action<SoundBus> lost) {
    mixer = m; bus = b; DeviceId = d.Id;
    if (Hub.Simulated($"abrir a saída de som {d.Name}")) { new Thread(() => { var buf = new float[960]; var w = Stopwatch.StartNew(); long n = 0; while (!closed) { while (n < w.ElapsedMilliseconds) { mixer.Fill(bus, buf, 0, 960); n += 10; } Thread.Sleep(5); } }) { IsBackground = true, Name = "Sons, saída de teste" }.Start(); return; }
    try {
      using var t = Watchdog.In("Sons, abrir " + d.Name, "achar o aparelho"); using var e = SoundDevices.Open(); device = e.GetDevice(d.Id); output = new WasapiOut(device, AudioClientShareMode.Shared, true, 40);
      using (Watchdog.In("Sons, iniciar " + d.Name, "Initialize")) output.Init(this); output.PlaybackStopped += (_, x) => { if (x.Exception != null) Log.Error("Sons", $"A saída {d.Name} caiu", x.Exception); if (!closed) lost(this); }; using (Watchdog.In("Sons, tocar " + d.Name, "Start")) output.Play(); } catch { Dispose(); throw; }
  }
  bool raised;
  public int Read(float[] b, int o, int n) { if (!raised) { raised = true; Thread.CurrentThread.Priority = ThreadPriority.Highest; } mixer.Fill(bus, b, o, n); return n; }
  public void Dispose() { closed = true; using var t = Watchdog.In("Sons, fechar saída", DeviceId); try { output?.Dispose(); } catch { } try { device?.Dispose(); } catch { } }
}

/// <summary>Toca, para e escolhe as saídas. Nada aqui depende da tela montada: trocar cena, tema ou arranjo não encosta no som.</summary>
public sealed class SoundPlayer : ISounds, IMMNotificationClient {
  public static readonly SoundPlayer Now = new();
  readonly BlockingCollection<Action> work = new(); readonly SoundMixer mixer = new(); readonly SoundBus?[] bus = new SoundBus?[2]; MMDeviceEnumerator? watcher; long lastUse, failAt; int fails; string failed = "";
  // na thread da tela
  readonly Dictionary<long, SoundVoice> playing = new(); SoundVoice? preview; volatile SoundPrefs prefs = new();
  // lido por todos
  public volatile IReadOnlyList<SoundOutput> Outputs = []; volatile string? defaultId;
  public SoundOutput? Cable => SoundRouting.Cable(Outputs, prefs); public SoundOutput? Monitor => SoundRouting.Monitor(Outputs, prefs, defaultId); public bool Looked { get; private set; }
  public event Action? Changed; /// <summary>Aparelhos ou escolha deles mudaram (thread da tela).</summary>
  public event Action? DevicesChanged;
  public bool AnyPlaying => playing.Count > 0 || preview != null; public bool IsPlaying(long id) => playing.ContainsKey(id); public long? PreviewId => preview?.SoundId;
  public double Volume => prefs.Volume; public double MonitorVolume => prefs.MonitorVolume;
  public void SetVolumes(double sounds, double monitor) { var p = SoundPrefs.Now; p.Volume = Math.Clamp(sounds, 0, 1); p.MonitorVolume = Math.Clamp(monitor, 0, 1); Prefs.Set("sounds", p); }
  /// <summary>Durante o arraste: vale no que está tocando, sem gravar.</summary>
  public void LiveVolumes(double sounds, double monitor) { mixer.CableVolume = (float)sounds; mixer.MonitorVolume = (float)monitor; }
  public void LiveVolume(long id, double v) { if (playing.TryGetValue(id, out var a)) a.Volume = (float)v; if (preview?.SoundId == id) preview.Volume = (float)v; }

  public void Start() {
    Apply(); mixer.Ended += v => Hub.OnUi(() => { if (preview == v) preview = null; else if (playing.TryGetValue(v.SoundId, out var x) && x == v) playing.Remove(v.SoundId); else return; Changed?.Invoke(); }); mixer.Started += _ => Hub.OnUi(() => Changed?.Invoke());
    Prefs.Changed += k => { if (k != "sounds") return; Apply(); Post(Route); Hub.OnUi(() => { Notice(); DevicesChanged?.Invoke(); }); };
    SoundStore.Changed += () => { foreach (var v in playing.Values.ToArray()) if (SoundStore.Find(v.SoundId) is { } s) v.Volume = (float)s.Volume; else Stop(v.SoundId); };
    new Thread(Loop) { IsBackground = true, Name = "Sons" }.Start(); Post(Look); Post(() => { watcher = SoundDevices.Open(); watcher.RegisterEndpointNotificationCallback(this); });
  }
  void Apply() { var p = SoundPrefs.Now; prefs = p; mixer.CableVolume = (float)p.Volume; mixer.MonitorVolume = (float)p.MonitorVolume; mixer.MonitorOn = p.MonitorEnabled; }

  // ── comandos (thread da tela)
  /// <summary>Começa a abrir o arquivo e a saída antes de o dedo sair da tela.</summary>
  public void Warm(SoundItem s) { if (IsPlaying(s.Id)) return; SoundClips.Get(s.FilePath); Post(() => { lastUse = Environment.TickCount64; Open(true, prefs.MonitorEnabled); }); }
  public void Toggle(SoundItem s) { if (IsPlaying(s.Id)) { Stop(s.Id); return; } var v = Voice(s, false, s.TrimStart, s.TrimEnd); playing[s.Id] = v; Changed?.Invoke(); Begin(v, s.Name); }
  /// <summary>Só no fone, nunca no cabo; o trecho pode ser um recorte ainda não salvo. Chamar de novo para.</summary>
  public void Listen(SoundItem s, double? start = null, double? end = null) { if (preview != null) { var same = preview.SoundId == s.Id; StopPreview(); if (same) return; } if (prefs.MonitorVolume == 0) Toast.Show("O volume do seu fone está em zero"); preview = Voice(s, true, start ?? s.TrimStart, start != null ? end : s.TrimEnd); Changed?.Invoke(); Begin(preview, s.Name); }
  static SoundVoice Voice(SoundItem s, bool only, double a, double? b) => new() { SoundId = s.Id, Clip = SoundClips.Get(s.FilePath), Preview = only, Volume = (float)s.Volume, StartSeconds = a, EndSeconds = b };
  void Begin(SoundVoice v, string name) => v.Clip.Ready.ContinueWith(_ => Post(() => {
    if (v.Stopping) return; if (v.Clip.Error is { } e) { Log.Error("Sons", $"Não deu para abrir {name}", e); Toast.Show(e is FileNotFoundException ? $"O arquivo de {name} sumiu" : $"Não consegui abrir {name}"); Forget(v); return; }
    lastUse = Environment.TickCount64; mixer.Add(v); Route();
  }), TaskScheduler.Default);
  void Forget(SoundVoice v) => Hub.OnUi(() => { if (preview == v) preview = null; else if (playing.TryGetValue(v.SoundId, out var x) && x == v) playing.Remove(v.SoundId); Changed?.Invoke(); });
  public void Stop(long id) { if (!playing.Remove(id, out var v)) return; v.Stopping = true; mixer.Stop(v); Changed?.Invoke(); }
  public void StopPreview() { if (preview is not { } v) return; preview = null; v.Stopping = true; mixer.Stop(v); Changed?.Invoke(); }
  public void StopAll() { foreach (var id in playing.Keys.ToArray()) Stop(id); StopPreview(); }
  /// <summary>Quanto do trecho já tocou e quanto ele dura, em segundos.</summary>
  public (double At, double Length) Progress(long id) => playing.TryGetValue(id, out var v) ? Of(v) : (0, 0); public (double At, double Length) PreviewProgress => preview != null ? Of(preview) : (0, 0);
  (double, double) Of(SoundVoice v) => v.Heard ? mixer.Progress(v) : (0, mixer.Progress(v).Length);

  // ── motor (thread própria; o que é de aparelho só acontece aqui)
  void Post(Action a) { try { work.Add(a); } catch (InvalidOperationException) { } }
  void Loop() { while (true) { try { if (work.TryTake(out var a, 5000)) { using (Watchdog.In("Sons", "motor")) a(); } else if (mixer.Count == 0 && Environment.TickCount64 - lastUse > 60_000) Close(); } catch (Exception e) { Log.Error("Sons", "O motor de sons tropeçou", e); } } }
  void Close() { for (int i = 0; i < 2; i++) Close(i); } void Close(int i) { if (bus[i] is not { } b) return; mixer.SetLive(i, false); bus[i] = null; b.Dispose(); }
  void Look() {
    var l = new List<SoundOutput>(); string? def = null; using (var e = SoundDevices.Open()) { foreach (var d in e.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) using (d) try { l.Add(new(d.ID, d.FriendlyName)); } catch { } try { if (e.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) using (var d = e.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) def = d.ID; } catch { } }
    if (!l.SequenceEqual(Outputs) || def != defaultId) fails = 0; Outputs = l; defaultId = def; Looked = true; Route(); Hub.OnUi(() => { Notice(); DevicesChanged?.Invoke(); });
  }
  /// <summary>Deixa abertas as saídas certas para o que está tocando agora.</summary>
  void Route() {
    if (mixer.Count == 0) { for (int i = 0; i < 2; i++) if (bus[i] is { } b && b.DeviceId != Want(i)?.Id) Close(i); return; }
    lastUse = Environment.TickCount64; Open(mixer.NeedsCable, mixer.NeedsMonitor); var lost = mixer.DropOrphans(); if (lost.Count == 0) return;
    Toast.Show(lost.Any(v => v.Preview) ? "Nenhum fone para ouvir. Escolha um em Ajustes, Sons." : prefs.MonitorEnabled ? "Nenhuma saída de som encontrada" : "Sem cabo virtual e com o fone desligado, ninguém ouve");
  }
  SoundOutput? Want(int i) { if (i == SoundMixer.Cable) return Cable; var m = mixer.HasPreview ? SoundRouting.Private(Outputs, prefs, defaultId) : Monitor; return m?.Id == Cable?.Id ? null : m; }
  void Open(bool cable, bool monitor) { if (!Looked) return; if (cable) Open(SoundMixer.Cable); if (monitor) Open(SoundMixer.Monitor); }
  void Open(int i) {
    var d = Want(i); if (bus[i]?.DeviceId == d?.Id && bus[i] != null) return; if (d == null) { Close(i); return; } if (failed == i + d.Id && fails >= 3) { if (Environment.TickCount64 - failAt < 8000) return; fails = 0; } // desiste por 8 s, não para sempre
    try { var old = bus[i]; if (old != null) { mixer.SetLive(i, false); bus[i] = null; } var w = Stopwatch.StartNew(); bus[i] = new SoundBus(mixer, i, d, b => Post(() => { if (bus[b == bus[0] ? 0 : 1] != b) return; Close(b == bus[0] ? 0 : 1); fails++; failAt = Environment.TickCount64; failed = i + d.Id; Thread.Sleep(150); Look(); })); mixer.SetLive(i, true); old?.Dispose(); Log.Info($"Sons: saída {d.Name} aberta em {w.ElapsedMilliseconds} ms"); }
    catch (Exception e) { fails++; failAt = Environment.TickCount64; failed = i + d.Id; Close(i); Log.Error("Sons", $"A saída {d.Name} não abriu", e); if (fails == 1) Toast.Show($"{d.Name} não abriu. Outro programa pode estar usando sozinho."); }
  }
  /// <summary>Sem cabo a reunião não ouve: fica na barra até resolver.</summary>
  void Notice() => Pulse.Set("sounds.cable", Looked && Cable == null ? new(60, "Sons sem cabo virtual", "A reunião não ouve os sons", "Ver", () => { SoundsPage.Tab = "devices"; App.Main.OpenSettings("sounds"); }) : null);

  // ── avisos do Windows (chegam em thread dele; junta tudo por 300 ms)
  int turn; void Later() { var t = Interlocked.Increment(ref turn); Task.Delay(300).ContinueWith(_ => { if (t == turn) Post(Look); }); }
  public void OnDeviceStateChanged(string id, DeviceState s) => Later(); public void OnDeviceAdded(string id) => Later(); public void OnDeviceRemoved(string id) => Later(); public void OnDefaultDeviceChanged(DataFlow f, Role r, string id) { if (f == DataFlow.Render && r == Role.Multimedia) Later(); } public void OnPropertyValueChanged(string id, PropertyKey k) { }
}
