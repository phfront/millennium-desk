using System.Runtime.InteropServices; using Concentus; using Concentus.Oggfile; using NAudio.CoreAudioApi; using NAudio.CoreAudioApi.Interfaces; using NAudio.Wave; using NAudio.Wave.SampleProviders;
namespace Desk;

/// <summary>Qualquer formato aceito vira 48 kHz estéreo. O Windows abre mp3, wav, m4a, aac, flac e webm; Ogg (Vorbis e Opus) ele não abre, então vai por NVorbis e Concentus.</summary>
public sealed class SoundDecoder : IDisposable {
  public const int Rate = 48000; readonly ISampleProvider source; readonly IDisposable owner;
  SoundDecoder(ISampleProvider s, IDisposable o) { owner = o; if (s.WaveFormat.Channels != 2) s = new Stereo(s); source = s.WaveFormat.SampleRate == Rate ? s : new WdlResamplingSampleProvider(s, Rate); }
  public int Read(float[] b, int o, int n) => source.Read(b, o, n);
  public void Dispose() => owner.Dispose();
  public static SoundDecoder Open(string path) {
    var head = new byte[64]; using (var f = File.OpenRead(path)) f.ReadAtLeast(head, head.Length, false); bool Has(string s) => head.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(s)) >= 0;
    if (Has("OggS")) { if (Has("OpusHead")) { var o = new Opus(path); return new(o, o); } var v = new Vorbis(path); return new(v, v); }
    try { var r = new MediaFoundationReader(path, new() { RequestFloatOutput = true }); return new(r.ToSampleProvider(), r); }
    catch (COMException) { // extensão errada: o Windows tenta de novo só pelo conteúdo
      var r = new StreamMediaFoundationReader(new MemoryStream(File.ReadAllBytes(path)), new() { RequestFloatOutput = true }); return new(r.ToSampleProvider(), r); }
  }
  sealed class Vorbis(string path) : ISampleProvider, IDisposable { readonly NVorbis.VorbisReader r = new(path); WaveFormat? f; public WaveFormat WaveFormat => f ??= WaveFormat.CreateIeeeFloatWaveFormat(r.SampleRate, r.Channels); public int Read(float[] b, int o, int n) => r.ReadSamples(b, o, n - n % r.Channels); public void Dispose() => r.Dispose(); }
  sealed class Opus : ISampleProvider, IDisposable {
    readonly FileStream f; readonly OpusOggReadStream r; short[] have = []; int at, skip; public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 2);
    public Opus(string path) { f = File.OpenRead(path); var h = new byte[512]; var n = f.ReadAtLeast(h, h.Length, false); var i = h.AsSpan(0, n).IndexOf("OpusHead"u8); if (i >= 0 && i + 12 <= n) skip = BitConverter.ToUInt16(h, i + 10) * 2; f.Position = 0; r = new(OpusCodecFactory.CreateDecoder(Rate, 2), f); }
    public int Read(float[] b, int o, int n) { var k = 0; while (k < n) { if (at >= have.Length) { if (!r.HasNextPacket) break; have = r.DecodeNextPacket() ?? []; at = 0; var s = Math.Min(skip, have.Length); skip -= s; at = s; continue; } b[o + k++] = have[at++] / 32768f; } return k; }
    public void Dispose() => f.Dispose();
  }
  /// <summary>Mono vira os dois lados; acima de dois canais, o centro entra nos dois.</summary>
  sealed class Stereo(ISampleProvider s) : ISampleProvider {
    float[] t = []; public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(s.WaveFormat.SampleRate, 2);
    public int Read(float[] b, int o, int n) { var c = s.WaveFormat.Channels; var want = n / 2 * c; if (t.Length < want) t = new float[want]; var f = s.Read(t, 0, want) / c; for (int i = 0; i < f; i++) { float l = t[i * c], r = c > 1 ? t[i * c + 1] : l; if (c > 2) { l += .7f * t[i * c + 2]; r += .7f * t[i * c + 2]; } b[o + i * 2] = l; b[o + i * 2 + 1] = r; } return f * 2; }
  }
}

/// <summary>Um som aberto na memória (16 bits). Dá para tocar enquanto o resto ainda abre.</summary>
public sealed class SoundClip {
  const int Chunk = SoundDecoder.Rate; readonly List<short[]> chunks = new(1300); volatile int frames; volatile bool done; volatile Exception? error; readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
  public int Frames => frames; public bool Done => done; public Exception? Error => error; public Task Ready => ready.Task; public long Bytes => frames * 4L; public long LastUse;
  public SoundClip(string path) => Task.Run(() => {
    try { using var d = SoundDecoder.Open(path); var b = new float[Chunk * 2];
      while (true) { var n = 0; int k; while (n < b.Length && (k = d.Read(b, n, Math.Min(b.Length - n, 19200))) > 0) n += k; if (n < 2) break; var c = new short[Chunk * 2]; for (int i = 0; i < n; i++) c[i] = (short)Math.Round(Math.Clamp(b[i], -1, 1) * 32767); lock (chunks) chunks.Add(c); frames += n / 2; ready.TrySetResult(); if (n < b.Length) break; }
      if (frames == 0) throw new InvalidDataException("O arquivo não tem áudio");
    } catch (Exception e) { error = e; } finally { done = true; ready.TrySetResult(); }
  });
  /// <summary>Soma n quadros a partir de pos com o ganho andando de g para alvo. Devolve o ganho final.</summary>
  public float Mix(int pos, float[] b, int o, int n, float g, float target, float step) {
    while (n > 0) { short[] c; lock (chunks) c = chunks[pos / Chunk]; var i = pos % Chunk; var k = Math.Min(n, Chunk - i); for (int j = 0; j < k; j++) { if (g != target) g = g < target ? Math.Min(target, g + step) : Math.Max(target, g - step); b[o++] += c[(i + j) * 2] * g / 32767f; b[o++] += c[(i + j) * 2 + 1] * g / 32767f; } n -= k; pos += k; } return g;
  }
}
/// <summary>Os sons abertos há pouco, até 64 MB. O dedo encostou: já começa a abrir.</summary>
public static class SoundClips {
  static readonly Dictionary<string, SoundClip> all = new(); const long Budget = 64 << 20;
  public static SoundClip Get(string path) { lock (all) { if (!all.TryGetValue(path, out var c) || c.Error != null) all[path] = c = new(path); c.LastUse = Environment.TickCount64; var total = all.Values.Sum(x => x.Bytes); foreach (var (k, x) in all.OrderBy(x => x.Value.LastUse).ToArray()) { if (total <= Budget || x == c) break; total -= x.Bytes; all.Remove(k); } return c; } }
}

/// <summary>Um toque de um som. Cada saída lê no seu passo; Pos é a posição de cada uma.</summary>
public sealed class SoundVoice {
  public required long SoundId; public required SoundClip Clip; public bool Preview; public volatile float Volume = 1; public int Start; public int End = int.MaxValue;
  internal readonly int[] Pos = new int[2]; internal readonly float[] Gain = new float[2]; internal bool Stopping; internal long EndedAt; public volatile bool Heard;
  public double StartSeconds { init => Start = (int)(value * SoundDecoder.Rate); } public double? EndSeconds { init => End = value is { } v ? Math.Max(Start + 1, (int)(v * SoundDecoder.Rate)) : int.MaxValue; }
}

/// <summary>Mistura sem aparelho nenhum: 0 é o cabo (a reunião ouve), 1 é o fone (só o Pedro).</summary>
public sealed class SoundMixer {
  public const int Cable = 0, Monitor = 1; const float Step = 1f / 240; // 5 ms de rampa: volume muda e som para sem estalo
  readonly object gate = new(); readonly List<SoundVoice> voices = new(); readonly bool[] live = new bool[2];
  public volatile float CableVolume = 1, MonitorVolume = .6f; public volatile bool MonitorOn = true;
  public event Action<SoundVoice>? Ended; public event Action<SoundVoice>? Started;
  public int Count { get { lock (gate) return voices.Count; } }
  public bool NeedsCable { get { lock (gate) return voices.Any(v => !v.Preview); } } public bool NeedsMonitor { get { lock (gate) return voices.Any(v => v.Preview || MonitorOn); } }
  public bool HasPreview { get { lock (gate) return voices.Any(v => v.Preview); } }
  public bool Live(int bus) { lock (gate) return live[bus]; }
  static bool Goes(SoundVoice v, int bus) => bus == Monitor || !v.Preview;
  float Target(SoundVoice v, int bus) => v.Stopping ? 0 : v.Volume * (bus == Cable ? CableVolume : v.Preview || MonitorOn ? MonitorVolume : 0);
  /// <summary>Uma saída abriu ou caiu. A que abre no meio entra no ponto em que a outra está.</summary>
  public void SetLive(int bus, bool on) { lock (gate) { if (on && !live[bus]) foreach (var v in voices) { v.Pos[bus] = Math.Max(v.Pos[0], v.Pos[1]); v.Gain[bus] = 0; } live[bus] = on; } }
  public void Add(SoundVoice v) { lock (gate) { v.Pos[0] = v.Pos[1] = v.Start; for (int b = 0; b < 2; b++) v.Gain[b] = v.Start > 0 ? 0 : Target(v, b); voices.Add(v); } }
  public void Stop(SoundVoice v) { var gone = false; lock (gate) { v.Stopping = true; if (!live.Where((l, b) => l && Goes(v, b)).Any()) gone = voices.Remove(v); } if (gone) Ended?.Invoke(v); }
  /// <summary>Tira sem rampa o que não tem mais por onde sair.</summary>
  public List<SoundVoice> DropOrphans() { List<SoundVoice> l; lock (gate) { l = voices.Where(v => !live.Where((on, b) => on && Goes(v, b) && (b == Cable || v.Preview || MonitorOn)).Any()).ToList(); foreach (var v in l) voices.Remove(v); } foreach (var v in l) Ended?.Invoke(v); return l; }
  /// <summary>Segundos já tocados do trecho e a duração dele (0 se ainda não se sabe).</summary>
  public (double At, double Length) Progress(SoundVoice v) { lock (gate) { var b = Goes(v, Cable) && live[Cable] ? Cable : Monitor; var end = v.Clip.Done ? Math.Min(v.End, v.Clip.Frames) : v.End == int.MaxValue ? 0 : v.End; return (Math.Max(0, v.Pos[b] - v.Start) / (double)SoundDecoder.Rate, Math.Max(0, end - v.Start) / (double)SoundDecoder.Rate); } }
  /// <summary>Enche um bloco estéreo. Sempre completo: sem som, é silêncio e a saída segue aquecida.</summary>
  public void Fill(int bus, float[] b, int offset, int count) {
    for (int i = offset; i < offset + count; i++) b[i] = 0; // Array.Clear não serve: a NAudio entrega bytes disfarçados de float[] e ele zeraria só 1/4 do bloco
    var frames = count / 2; List<SoundVoice>? ended = null, started = null; var now = Environment.TickCount64; var mixed = 0;
    lock (gate) {
      for (int i = voices.Count - 1; i >= 0; i--) {
        var v = voices[i]; if (Goes(v, bus)) {
          var end = v.Clip.Done ? Math.Min(v.End, v.Clip.Frames) : v.End; var n = Math.Min(frames, Math.Min(end, v.Clip.Frames) - v.Pos[bus]);
          if (n > 0 && !(v.Stopping && v.Gain[bus] == 0)) { var body = v.End != int.MaxValue ? Math.Clamp(end - 240 - v.Pos[bus], 0, n) : n; // som recortado: os últimos 5 ms descem, sem estalo
            if (body > 0) v.Gain[bus] = v.Clip.Mix(v.Pos[bus], b, offset, body, v.Gain[bus], Target(v, bus), Step); if (body < n) v.Gain[bus] = v.Clip.Mix(v.Pos[bus] + body, b, offset + body * 2, n - body, v.Gain[bus], 0, Step);
             v.Pos[bus] += n; mixed++; if (!v.Heard) { v.Heard = true; (started ??= new()).Add(v); } }
        }
        bool Over(int x) => !live[x] || !Goes(v, x) || v.Stopping && v.Gain[x] == 0 || v.Pos[x] >= (v.Clip.Done ? Math.Min(v.End, v.Clip.Frames) : v.End);
        if (v.EndedAt == 0 && live.Where((l, x) => l && Goes(v, x) && Over(x)).Any()) v.EndedAt = now;
        if (v.EndedAt != 0 && (Over(0) && Over(1) || now - v.EndedAt > 300)) { voices.RemoveAt(i); (ended ??= new()).Add(v); }
      }
    }
    if (mixed > 0) for (int i = offset; i < offset + count; i++) { var a = Math.Abs(b[i]); if (!float.IsFinite(a)) b[i] = 0; else if (a > (mixed > 1 ? .9f : 1f)) b[i] = Math.Sign(b[i]) * (.9f + .1f * MathF.Tanh((a - .9f) / .1f)); }
    if (started != null) foreach (var v in started) Started?.Invoke(v); if (ended != null) foreach (var v in ended) Ended?.Invoke(v);
  }
}

public record SoundOutput(string Id, string Name);
/// <summary>Escolha dos aparelhos, só com nomes: dá para testar sem placa de som.</summary>
public static class SoundRouting {
  /// <summary>O Chromium enfeita os nomes: "Padrão - X", "X (046d:0a44)", "X (Bluetooth)".</summary>
  public static string Clean(string s) => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(s.Trim(), @"^(Padrão|Comunicações|Default|Communications) - ", ""), @"\s*\(([0-9a-fA-F]{4}:[0-9a-fA-F]{4}|Bluetooth)\)$", "");
  public static bool IsCable(string name) => name.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase) || name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase);
  static SoundOutput? Find(IReadOnlyList<SoundOutput> l, string id, string label) => l.FirstOrDefault(d => id != "" && d.Id == id) ?? (label == "" ? null : l.FirstOrDefault(d => d.Name == label) ?? l.FirstOrDefault(d => string.Equals(Clean(d.Name), Clean(label), StringComparison.OrdinalIgnoreCase)));
  /// <summary>Escolhido: só ele. Automático: CABLE Input; depois o Virtual Cable mesmo renomeado; depois outro VB-Audio. Nunca o de 16 canais nem o cabo do ditado do Shello.</summary>
  public static SoundOutput? Cable(IReadOnlyList<SoundOutput> l, SoundPrefs p) {
    if (p.OutputDeviceLabel != "" || p.OutputDeviceId != "" && l.Any(d => d.Id == p.OutputDeviceId)) return Find(l, p.OutputDeviceId, p.OutputDeviceLabel);
    var ok = l.Where(d => !d.Name.Contains("16ch", StringComparison.OrdinalIgnoreCase) && !d.Name.Contains("Ditado", StringComparison.OrdinalIgnoreCase)).ToList(); return ok.FirstOrDefault(d => d.Name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase)) ?? ok.FirstOrDefault(d => d.Name.Contains("VB-Audio Virtual Cable", StringComparison.OrdinalIgnoreCase)) ?? ok.FirstOrDefault(d => IsCable(d.Name));
  }
  /// <summary>O fone escolhido; se sumiu, o padrão do Windows, a não ser que o padrão seja um cabo.</summary>
  public static SoundOutput? Monitor(IReadOnlyList<SoundOutput> l, SoundPrefs p, string? defaultId) { var d = l.FirstOrDefault(x => x.Id == defaultId); return Find(l, p.MonitorDeviceId, p.MonitorDeviceLabel) ?? (d == null || IsCable(d.Name) || d.Id == Cable(l, p)?.Id ? null : d); }
  /// <summary>Para "Ouvir no fone": como Monitor, mas jamais o próprio cabo.</summary>
  public static SoundOutput? Private(IReadOnlyList<SoundOutput> l, SoundPrefs p, string? defaultId) { var cable = Cable(l, p)?.Id; var m = Monitor(l, p, defaultId); if (m != null && m.Id != cable && !IsCable(m.Name)) return m; var d = l.FirstOrDefault(x => x.Id == defaultId); return d != null && d.Id != cable && !IsCable(d.Name) ? d : null; }
}
