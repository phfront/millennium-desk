using NAudio.CoreAudioApi; using NAudio.Wave;
namespace Desk;

/// <summary>Nível ao vivo do microfone e do que a reunião ouve. Só abre os aparelhos enquanto alguém está olhando; nada é guardado.</summary>
public static class Levels {
  static int users; static Tap? mic, meeting; static string want = ""; static readonly object gate = new(); static readonly Random rnd = new();
  public static string Error { get; private set; } = "";
  /// <summary>Na thread da tela; cada Watch pede um Leave.</summary>
  public static void Watch() { if (users++ == 0) AudioEngine.I.Changed += Sync; Sync(); }
  public static void Leave() { if (users == 0 || --users > 0) return; AudioEngine.I.Changed -= Sync; Sync(); }
  static void Sync() {
    var d = AudioEngine.I.Set; var a = users > 0 ? d.Mic?.Id ?? "" : ""; var b = users > 0 && d.Route == "cable" ? d.CableIn?.Id ?? "" : ""; var w = a + "|" + b; if (w == want) return; want = w; if (Hub.Testing) { if (a != "") Hub.Simulated("abrir o medidor do microfone"); return; }
    Task.Run(() => { lock (gate) { if (w != want) return; mic?.Dispose(); meeting?.Dispose(); mic = meeting = null; Error = ""; mic = Open(a); meeting = Open(b); if (a != "" && mic == null || b != "" && meeting == null) Retry(10); } });
  }
  /// <summary>A captura caiu ou não abriu: tenta de novo enquanto alguém olha.</summary>
  static void Retry(double seconds) => Task.Delay(TimeSpan.FromSeconds(seconds)).ContinueWith(_ => Hub.OnUi(() => { if (users == 0) return; want = ""; Sync(); }));
  static Tap? Open(string id) { if (id == "") return null; try { return new Tap(id); } catch (Exception e) { Error = "O Windows não deixou ouvir o microfone"; Log.Error("Áudio", Error, e); return null; } }
  /// <summary>0 a 1 (de -60 dB a 0).</summary>
  public static double Mic => Hub.Testing ? Fake(AudioEngine.I.Set.Mic is { Muted: false }) : Read(mic);
  public static double Meeting => AudioEngine.I.Leak ? Mic : Hub.Testing ? Fake(!AudioEngine.I.Set.Muted) : AudioEngine.I.Set.Route == "cable" ? Read(meeting) : Read(mic);
  static double Fake(bool on) => on ? .3 + rnd.NextDouble() * .4 : 0;
  static double Read(Tap? t) { var p = t?.Peak ?? 0; return p <= .001 ? 0 : Math.Clamp(1 + 20 * Math.Log10(p) / 60, 0, 1); }
  sealed class Tap : IDisposable {
    readonly WasapiCapture cap; public volatile float Peak; volatile bool gone;
    public Tap(string id) { using var en = SoundDevices.Open(); cap = new WasapiCapture(en.GetDevice(id), true, 40); cap.DataAvailable += (_, e) => Peak = Max(e.Buffer, e.BytesRecorded, cap.WaveFormat); cap.RecordingStopped += (_, _) => { Peak = 0; if (!gone) { gone = true; Retry(2); } }; cap.StartRecording(); }
    public void Dispose() { gone = true; try { cap.StopRecording(); cap.Dispose(); } catch { } }
  }
  internal static float Max(byte[] b, int n, WaveFormat f) { float m = 0; if (f.BitsPerSample == 32) for (int i = 0; i + 3 < n; i += 4) m = Math.Max(m, Math.Abs(BitConverter.ToSingle(b, i))); else if (f.BitsPerSample == 16) for (int i = 0; i + 1 < n; i += 2) m = Math.Max(m, Math.Abs(BitConverter.ToInt16(b, i) / 32768f)); return m; }
}

/// <summary>Grava 5 s do que a reunião ouve e toca só na saída do Pedro. Fica na memória e some ao fechar a página.</summary>
public sealed class VoiceTest {
  public const double Seconds = 5; public string Phase { get; private set; } = "idle"; public string Note { get; private set; } = ""; public DateTime At { get; private set; } public event Action? Changed;
  byte[]? data; WaveFormat? format; int turn;
  void Set(string p, string note = "") => Hub.OnUi(() => { Phase = p; Note = note; At = DateTime.Now; Changed?.Invoke(); });
  public void Record() { if (Phase is "rec" or "play") return; var d = AudioEngine.I.Set; var from = d.Route == "cable" ? d.CableIn : d.Mic; if (from == null) { Note = "Nenhum microfone encontrado"; Changed?.Invoke(); return; } var t = ++turn; Set("rec");
    Hub.Run("Áudio", async () => {
      try {
        if (Hub.Simulated("gravar 5 s de " + from.Short)) { await Task.Delay(TimeSpan.FromSeconds(Seconds)); if (t != turn) return; data = [1]; Set("ready"); return; }
        var ms = new MemoryStream(); float peak = 0; WaveFormat f = null!; await Task.Run(async () => { using var en = SoundDevices.Open(); using var cap = new WasapiCapture(en.GetDevice(from.Id), true, 50); f = cap.WaveFormat; cap.DataAvailable += (_, e) => { lock (ms) ms.Write(e.Buffer, 0, e.BytesRecorded); peak = Math.Max(peak, Levels.Max(e.Buffer, e.BytesRecorded, f)); }; cap.StartRecording(); for (int i = 0; i < Seconds * 20 && t == turn; i++) await Task.Delay(50); cap.StopRecording(); await Task.Delay(100); });
        if (t != turn) return; lock (ms) data = ms.ToArray(); format = f; Set("ready", peak < .003 ? "Não chegou som nenhum. Veja se a voz está aberta" : "");
      } catch (Exception e) { Log.Error("Áudio", "A gravação de teste falhou", e); if (t == turn) Set("idle", "O Windows não deixou gravar"); }
    });
  }
  public void Play() { if (data == null || Phase != "ready") return; var o = AudioEngine.I.Set.Out; if (o is null or { Cable: true }) { Note = "A saída está no cabo: a reunião ouviria o teste"; Changed?.Invoke(); return; } var t = ++turn; Set("play");
    Hub.Run("Áudio", async () => {
      if (Hub.Simulated("tocar o teste em " + o.Short)) { await Task.Delay(1500); if (t == turn) Set("ready"); return; }
      try { await Task.Run(async () => { using var en = SoundDevices.Open(); using var p = new WasapiOut(en.GetDevice(o.Id), AudioClientShareMode.Shared, true, 100); p.Init(new RawSourceWaveStream(new MemoryStream(data), format)); p.Play(); while (t == turn && p.PlaybackState == PlaybackState.Playing) await Task.Delay(50); p.Stop(); }); if (t == turn) Set("ready"); }
      catch (Exception e) { Log.Error("Áudio", "O teste não tocou", e); if (t == turn) Set("ready", "Não deu para tocar em " + o.Short); }
    });
  }
  /// <summary>Para e esquece a gravação.</summary>
  public void Clear() { turn++; data = null; Phase = "idle"; Note = ""; }
}
