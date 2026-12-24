using System.Text.RegularExpressions;
namespace Desk;

/// <summary>Aparelho de áudio. Driver não muda quando o aparelho é renomeado; Listen é o "Escutar este dispositivo".</summary>
public record Dev(string Id, string Name, string Driver, bool IsDefault, bool IsComm, double Volume, bool Muted, bool Listen = false, string ListenTarget = "") {
  /// <summary>Cabo virtual da VB-Audio, achado pelo driver.</summary>
  public bool Cable => Driver.Contains("vb-audio", StringComparison.OrdinalIgnoreCase);
  /// <summary>Nome curto para a tela, sem o driver nem o número que o Windows põe na frente ("2- ME6S").</summary>
  public string Short => Regex.Replace(Inner, @"^\d+- |\(R\)", "");
  string Inner { get {
    var n = Name.Trim(); if (!n.EndsWith(')')) return n; int depth = 0, i = n.Length - 1; for (; i >= 0; i--) { if (n[i] == ')') depth++; else if (n[i] == '(') depth--; if (depth == 0) break; } if (i < 0) return n;
    var outside = n[..i].Trim(); var inside = n[(i + 1)..^1].Trim(); if (outside == "") return inside; return !Cable && Regex.IsMatch(outside, "^(speakers|alto-falantes|headphones|fones de ouvido|headset earphone|microphone|microfone)$", RegexOptions.IgnoreCase) ? inside : outside; } }
}
public record AppSound(string Key, string Name, double Volume, bool Muted, bool Active);
/// <summary>Quem está com o microfone aberto. Device vazio: só o registro do Windows sabe, sem dizer o aparelho.</summary>
public record MicUser(string Key, string Name, string Device, DateTime Since);
public record Sound {
  public bool Available { get; init; } public string Error { get; init; } = "";
  public List<Dev> Outputs { get; init; } = new(); public List<Dev> Inputs { get; init; } = new(); public List<AppSound> Apps { get; init; } = new(); public List<MicUser> MicUsers { get; init; } = new();
  public bool DndAvailable { get; init; } public bool Dnd { get; init; } public bool Ducking { get; init; } = true;
}
/// <summary>Uma escrita no Windows. Op: setDefault, setVolume, setMute, setListen, setAppVolume, setAppMute, setDnd, setDucking.</summary>
public record Cmd(string Op, string Id = "", double Volume = 0, bool On = false, string Target = "") {
  public override string ToString() => Op switch { "setDefault" => $"setDefault {Id}", "setVolume" or "setAppVolume" => FormattableString.Invariant($"{Op} {Id} {Volume:0.00}"), "setListen" => $"setListen {Id} {(On ? "ligado" : "desligado")}{(Target != "" ? " em " + Target : "")}", _ => $"{Op} {Id} {(On ? "ligado" : "desligado")}".Replace("  ", " ") };
}
public class Refused(string m) : Exception(m);

/// <summary>Decisões sem tocar no Windows: quem é o microfone, a rota, e quais comandos em que ordem.</summary>
public static class Sonic {
  public record Set(Dev? Mic, Dev? CableOut, Dev? CableIn, Dev? Out, Dev? In) {
    public string Route => CableIn != null && In?.Id == CableIn.Id ? "cable" : "direct";
    /// <summary>O Escutar do microfone chega mesmo no cabo da reunião.</summary>
    public bool Feeding => Mic is { Listen: true } && CableOut != null && (Mic.ListenTarget == CableOut.Id || Mic.ListenTarget == "" && Out?.Id == CableOut.Id);
    /// <summary>A reunião não ouve a voz. Microfone em volume zero conta como mudo.</summary>
    public bool Muted => Mic == null || Mic.Muted || Mic.Volume < .005 || Route == "cable" && !Feeding;
  }
  public static Dev? Find(IEnumerable<Dev> l, DeviceRef? r) => r == null ? null : l.FirstOrDefault(d => d.Id == r.Id) ?? l.FirstOrDefault(d => d.Name == r.Name) ?? l.FirstOrDefault(d => d.Short == r.Name);
  static bool Main(Dev d) => d.Driver.Equals("VB-Audio Virtual Cable", StringComparison.OrdinalIgnoreCase);
  /// <param name="last">Último microfone usado: na rota do cabo, com o Escutar desligado, nada no Windows diz qual é.</param>
  public static Set Resolve(Sound s, DeviceRef? pref, string last = "") {
    var phys = s.Inputs.Where(d => !d.Cable).ToList(); bool ToCable(Dev d) => d.Listen && s.Outputs.Any(o => o.Id == d.ListenTarget && o.Cable);
    var mic = Find(phys, pref) ?? phys.FirstOrDefault(d => d.IsDefault) ?? phys.FirstOrDefault(d => d.IsComm) ?? phys.FirstOrDefault(ToCable) ?? phys.FirstOrDefault(d => d.Id == last) ?? phys.FirstOrDefault();
    var cables = s.Outputs.Where(d => d.Cable && !d.Name.Contains("16ch", StringComparison.OrdinalIgnoreCase) && !d.Name.Contains("Ditado", StringComparison.OrdinalIgnoreCase)).ToList();
    var o = cables.FirstOrDefault(Main) ?? cables.FirstOrDefault(d => d.Id == mic?.ListenTarget) ?? cables.FirstOrDefault(); var i = s.Inputs.FirstOrDefault(d => d.Cable && d.Driver == o?.Driver);
    return new(mic, i != null ? o : null, i, s.Outputs.FirstOrDefault(d => d.IsDefault), s.Inputs.FirstOrDefault(d => d.IsDefault));
  }
  /// <summary>O mesmo efeito que o Windows teria, em memória.</summary>
  public static Sound Apply(Sound s, Cmd c) {
    List<Dev> Ds(List<Dev> l, Func<Dev, Dev> f) => l.Select(d => d.Id == c.Id ? f(d) : d).ToList(); List<AppSound> As(Func<AppSound, AppSound> f) => s.Apps.Select(a => a.Key == c.Id ? f(a) : a).ToList(); List<Dev> Def(List<Dev> l) => l.Any(d => d.Id == c.Id) ? l.Select(d => d with { IsDefault = d.Id == c.Id, IsComm = d.Id == c.Id }).ToList() : l;
    return c.Op switch {
      "setDefault" => s with { Outputs = Def(s.Outputs), Inputs = Def(s.Inputs) },
      "setVolume" => s with { Outputs = Ds(s.Outputs, d => d with { Volume = c.Volume }), Inputs = Ds(s.Inputs, d => d with { Volume = c.Volume }) },
      "setMute" => s with { Outputs = Ds(s.Outputs, d => d with { Muted = c.On }), Inputs = Ds(s.Inputs, d => d with { Muted = c.On }) },
      "setListen" => s with { Inputs = Ds(s.Inputs, d => d with { Listen = c.On, ListenTarget = c.Target != "" ? c.Target : d.ListenTarget }) },
      "setAppVolume" => s with { Apps = As(a => a with { Volume = c.Volume }) }, "setAppMute" => s with { Apps = As(a => a with { Muted = c.On }) },
      "setDnd" => s with { Dnd = c.On }, "setDucking" => s with { Ducking = c.On }, _ => throw new Refused("comando desconhecido: " + c.Op) };
  }
  static Dev Mic(Set d) => d.Mic ?? throw new Refused("nenhum microfone encontrado");
  /// <summary>O microfone também entra no cabo, em qualquer rota: quem escolheu "Reunião" no programa ouve a voz em toda cena. Na rota direta quem cala os dois caminhos é o mudo do microfone.</summary>
  public static IEnumerable<Cmd> Feed(Set d, Dev m) { if (d.CableIn != null && d.CableOut != null && !(m.Listen && m.ListenTarget == d.CableOut.Id)) yield return new("setListen", m.Id, On: true, Target: d.CableOut.Id); }
  /// <summary>Cabo: só o Escutar muda, os Sons continuam indo. Direto: o próprio microfone.</summary>
  public static IEnumerable<Cmd> Mute(Set d, bool muted) {
    var m = Mic(d); var cable = d.Route == "cable";
    if (muted) { if (cable) { if (m.Listen) yield return new("setListen", m.Id, On: false); } else if (!m.Muted) yield return new("setMute", m.Id, On: true); yield break; }
    if (m.Volume < .005) yield return new("setVolume", m.Id, .8); if (m.Muted) yield return new("setMute", m.Id, On: false); foreach (var c in Feed(d, m)) yield return c;
  }
  /// <summary>Troca a rota mantendo o mudo: a trava nova entra antes de a antiga sair.</summary>
  public static IEnumerable<Cmd> Route(Set d, string route) {
    var m = Mic(d); var muted = d.Muted;
    if (route == "cable") {
      if (d.CableIn == null || d.CableOut == null) throw new Refused("o cabo virtual (VB-Cable) não apareceu"); if (d.Route == "cable") yield break;
      if (muted && m.Listen) yield return new("setListen", m.Id, On: false); yield return new("setDefault", d.CableIn.Id); if (!muted && !d.Feeding) yield return new("setListen", m.Id, On: true, Target: d.CableOut.Id);
    } else {
      if (muted && !m.Muted) yield return new("setMute", m.Id, On: true); if (d.In?.Id != m.Id) yield return new("setDefault", m.Id); if (d.CableIn != null) { foreach (var c in Feed(d, m)) yield return c; } else if (m.Listen) yield return new("setListen", m.Id, On: false);
    }
  }
  /// <summary>Outro microfone físico no lugar do atual, com o mesmo mudo.</summary>
  public static IEnumerable<Cmd> Swap(Set d, Dev to) {
    var from = Mic(d); if (from.Id == to.Id) yield break; var muted = d.Muted;
    if (d.Route == "cable") { if (muted) { if (to.Listen) yield return new("setListen", to.Id, On: false); } else { if (to.Muted) yield return new("setMute", to.Id, On: false); yield return new("setListen", to.Id, On: true, Target: d.CableOut!.Id); } if (from.Listen) yield return new("setListen", from.Id, On: false); }
    else { if (muted != to.Muted) yield return new("setMute", to.Id, On: muted); yield return new("setDefault", to.Id); foreach (var c in Feed(d, to)) yield return c; if (from.Listen) yield return new("setListen", from.Id, On: false); }
  }
  static bool Near(double a, double b) => Math.Abs(a - b) < .005;
  /// <summary>O som de uma cena, passo a passo. run executa e atualiza o estado; cada passo que falha vira uma frase e os outros seguem.</summary>
  public static List<string> Scene(SceneSound c, Func<Sound> now, Func<Set> set, Action<Cmd> run, Action<double, double> sounds, Action pause) {
    var bad = new List<string>(); void Try(string what, Action a) { try { a(); } catch (Exception e) { bad.Add($"{what}: {e.Message}"); } } void All(IEnumerable<Cmd> l) { foreach (var x in l) run(x); }
    // Ordem contra susto: a mídia para e o aparelho de destino abaixa antes de receber o som
    if (c.PauseMedia) Try("Vídeo e música", pause); var target = c.Output == null ? set().Out : Find(now().Outputs, c.Output);
    if (c.SetVolumes && target != null && target.Volume > c.OutputVolume + .005) Try("Volume da saída", () => { run(new("setVolume", target.Id, c.OutputVolume)); target = target with { Volume = c.OutputVolume }; });
    if (c.Output != null) { if (target == null) bad.Add($"{c.Output.Name} não está conectado"); else if (!(target.IsDefault && target.IsComm)) Try("Saída", () => run(new("setDefault", target.Id))); }
    if (c.Voice is "cable" or "direct") Try("Voz", () => All(Route(set(), c.Voice)));
    if (c.SetVolumes) {
      if (target != null && !Near(target.Volume, c.OutputVolume)) Try("Volume da saída", () => run(new("setVolume", target.Id, c.OutputVolume)));
      if (set().Mic is { } m && !Near(m.Volume, c.MicVolume)) Try("Volume do microfone", () => { if (m.Volume < .005) { if (!m.Muted) run(new("setMute", m.Id, On: true)); } run(new("setVolume", m.Id, c.MicVolume)); });
      Try("Volume dos Sons", () => sounds(c.SoundsVolume, c.MonitorVolume));
    }
    // Programa fechado não é erro: a cena só ajusta quem está aberto
    foreach (var a in c.Apps) if (now().Apps.FirstOrDefault(x => x.Key == a.Key) is { } o && !Near(o.Volume, a.Volume)) Try(a.Name, () => run(new("setAppVolume", a.Key, a.Volume)));
    if (c.Dnd is "on" or "off") { if (!now().DndAvailable) bad.Add("Não perturbe: o Windows não deixou o Desk ler"); else if (now().Dnd != (c.Dnd == "on")) Try("Não perturbe", () => run(new("setDnd", On: c.Dnd == "on"))); }
    return bad;
  }

  /// <summary>Retrato do som, no formato de uma cena.</summary>
  public static SceneSound Photo(Sound s, Set d, double sounds, double monitor) => new() { Output = d.Out is { Cable: false } o ? new() { Id = o.Id, Name = o.Short } : null, Voice = d.Mic == null ? "" : d.Route, Dnd = s.DndAvailable ? s.Dnd ? "on" : "off" : "", SetVolumes = true, OutputVolume = d.Out?.Volume ?? .5, MicVolume = d.Mic?.Volume ?? .8, SoundsVolume = sounds, MonitorVolume = monitor, Apps = Visible(s).Select(a => new SceneApp { Key = a.Key, Name = a.Name, Volume = a.Volume }).ToList() };
  /// <summary>Saindo de uma cena: o som da próxima, mais a volta do que a anterior mexeu. O que alguém mudou no meio fica, e o que a próxima cena manda vale mais.</summary>
  /// <param name="now">Retrato de agora.</param>
  public static SceneSound Return(SceneSound left, SceneSound before, SceneSound next, SceneSound now) {
    var same = (DeviceRef? a, DeviceRef? b) => a != null && b != null && (a.Id == b.Id || a.Name == b.Name); var r = new SceneSound { Output = next.Output, Voice = next.Voice, Dnd = next.Dnd, PauseMedia = next.PauseMedia, SetVolumes = next.SetVolumes, OutputVolume = next.OutputVolume, MicVolume = next.MicVolume, SoundsVolume = next.SoundsVolume, MonitorVolume = next.MonitorVolume, Apps = next.Apps.ToList() };
    var outBack = next.Output == null && left.Output != null && same(now.Output, left.Output) && before.Output != null; if (outBack) r.Output = before.Output;
    if (next.Voice == "" && left.Voice != "" && now.Voice == left.Voice) r.Voice = before.Voice; if (next.Dnd == "" && left.Dnd != "" && now.Dnd == left.Dnd) r.Dnd = before.Dnd;
    if (left.SetVolumes && !next.SetVolumes && next.Output == null && (outBack || same(now.Output, before.Output))) { r.SetVolumes = true; double V(double n, double l, double b) => Near(n, l) ? b : n; r.OutputVolume = V(now.OutputVolume, left.OutputVolume, before.OutputVolume); r.MicVolume = V(now.MicVolume, left.MicVolume, before.MicVolume); r.SoundsVolume = V(now.SoundsVolume, left.SoundsVolume, before.SoundsVolume); r.MonitorVolume = V(now.MonitorVolume, left.MonitorVolume, before.MonitorVolume); }
    foreach (var a in left.Apps) if (!next.Apps.Any(x => x.Key == a.Key) && now.Apps.FirstOrDefault(x => x.Key == a.Key) is { } n && Near(n.Volume, a.Volume) && before.Apps.FirstOrDefault(x => x.Key == a.Key) is { } b) r.Apps.Add(b);
    return r;
  }

  static readonly HashSet<string> hidden = ["svchost", "audiodg", "explorer", "chrome-headless-shell", "millennium-desk", "millenniumdesk", "electron"];
  public static List<AppSound> Visible(Sound s) => s.Apps.Where(a => !hidden.Contains(a.Key)).OrderByDescending(a => a.Active).ThenBy(a => a.Name).Select(a => a with { Name = Regex.Replace(a.Name, "^(Google|Microsoft) ", "") }).ToList();
  static readonly Dictionary<string, string> calls = new() { ["ms-teams"] = "Teams", ["teams"] = "Teams", ["msteams"] = "Teams", ["discord"] = "Discord", ["discordptb"] = "Discord", ["discordcanary"] = "Discord", ["slack"] = "Slack", ["zoom"] = "Zoom", ["ciscocollabhost"] = "Webex", ["webex"] = "Webex", ["skype"] = "Skype", ["whatsapp"] = "WhatsApp", ["whatsapp.root"] = "WhatsApp", ["telegram"] = "Telegram", ["chrome"] = "Chrome", ["msedge"] = "Edge", ["firefox"] = "Firefox", ["opera"] = "Opera", ["brave"] = "Brave" };
  /// <summary>Nome do programa de chamada, ou null se não for um (ditado, jogo, gravador, o próprio Desk).</summary>
  public static string? CallApp(string key) => calls.GetValueOrDefault(key.ToLowerInvariant());
  /// <summary>Quem está em chamada. Uso no cabo do ditado não conta.</summary>
  public static MicUser? Call(Sound s, Set d) => Calls(s, d).FirstOrDefault();
  public static List<MicUser> Calls(Sound s, Set d) => s.MicUsers.Where(u => CallApp(u.Key) != null && (u.Device == "" || u.Device == d.CableIn?.Id || s.Inputs.FirstOrDefault(i => i.Id == u.Device) is not { Cable: true })).OrderByDescending(u => u.Device != "").ThenBy(u => u.Since).Select(u => u with { Name = CallApp(u.Key)! }).ToList();
}

/// <summary>Começo e fim de reunião a partir de leituras soltas: duas leituras seguidas com o microfone aberto para começar, 15 s sem para acabar (trocar de aparelho não conta).</summary>
public class MeetingWatch {
  public bool On { get; private set; } public string App { get; private set; } = ""; public DateTime Since { get; private set; } public DateTime Ended { get; private set; }
  /// <summary>Já estava em andamento na primeira leitura do Desk.</summary>
  public bool Early { get; private set; }
  DateTime first, lost; bool any, early;
  /// <returns>"began", "ended" ou "".</returns>
  public string See(MicUser? u, DateTime now) {
    var fresh = !any; any = true;
    if (u != null) { lost = default; if (On) { App = u.Name; return ""; } if (first == default) { first = now; early = fresh; } if (now - first < TimeSpan.FromSeconds(3.5)) return ""; On = true; Early = early; App = u.Name; Since = u.Since != default && u.Since < first ? u.Since : first; return "began"; }
    first = default; if (!On) return ""; if (lost == default) { lost = now; return ""; } if (now - lost < TimeSpan.FromSeconds(15)) return ""; On = false; Ended = lost; return "ended";
  }
}

/// <summary>Guarda se a voz devia estar muda. O Windows pode trocar de microfone sozinho, e o novo chega aberto.</summary>
public class MuteKeeper {
  string mic = ""; bool want, was;
  /// <summary>O botão ou o atalho decidiu.</summary>
  public void Say(bool muted) => want = muted;
  /// <returns>true: o microfone mudou e o novo precisa ser mutado.</returns>
  public bool See(string id, bool muted) {
    if (id == "") return false; var other = mic != "" && id != mic; if (mic == "" || !other && muted != was) want = muted; mic = id; was = muted; return other && want && !muted;
  }
}

/// <summary>Combinação global no formato antigo ("Control+Alt+M").</summary>
public static class Keys {
  static readonly Dictionary<string, int> named = new(StringComparer.OrdinalIgnoreCase) { ["Space"] = 0x20, ["Enter"] = 0x0D, ["Tab"] = 0x09, ["Insert"] = 0x2D, ["Delete"] = 0x2E, ["Home"] = 0x24, ["End"] = 0x23, ["PageUp"] = 0x21, ["PageDown"] = 0x22, ["Up"] = 0x26, ["Down"] = 0x28, ["Left"] = 0x25, ["Right"] = 0x27, ["Pause"] = 0x13, ["Scrolllock"] = 0x91 };
  public static string? Name(int vk) => vk is >= 'A' and <= 'Z' or >= '0' and <= '9' ? ((char)vk).ToString() : vk is >= 0x70 and <= 0x87 ? "F" + (vk - 0x6F) : vk is >= 0x60 and <= 0x69 ? "num" + (vk - 0x60) : named.FirstOrDefault(p => p.Value == vk).Key;
  /// <summary>null se ainda falta tecla ou se roubaria uma tecla comum de todo programa.</summary>
  public static string? Build(bool ctrl, bool alt, bool shift, bool win, int vk) { var k = Name(vk); if (k == null || !(ctrl || alt || win) && k[0] != 'F' | k.Length < 2) return null; return string.Join("+", new[] { ctrl ? "Control" : "", alt ? "Alt" : "", shift ? "Shift" : "", win ? "Super" : "", k }.Where(x => x != "")); }
  public static (uint Mods, uint Vk)? Parse(string s) {
    uint m = 0, k = 0; foreach (var p in s.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) switch (p.ToLowerInvariant()) { case "control" or "ctrl" or "commandorcontrol": m |= 2; break; case "alt": m |= 1; break; case "shift": m |= 4; break; case "super" or "meta": m |= 8; break; default: k = p.Length == 1 && char.IsAsciiLetterOrDigit(p[0]) ? char.ToUpperInvariant(p[0]) : p[0] is 'F' or 'f' && uint.TryParse(p[1..], out var f) && f is >= 1 and <= 24 ? 0x6F + f : p.StartsWith("num", StringComparison.OrdinalIgnoreCase) && uint.TryParse(p[3..], out var n) && n < 10 ? 0x60 + n : named.TryGetValue(p, out var v) ? (uint)v : 0; break; }
    return k == 0 ? null : (m, k);
  }
  public static string Show(string s) => s == "" ? "Desligado" : s.Replace("Control", "Ctrl").Replace("Super", "Win").Replace("+", " + ");
}

/// <summary>Chave "audio".</summary>
public class AudioPrefs {
  public DeviceRef? Mic { get; set; } public HotkeyPrefs Hotkeys { get; set; } = new(); public WarningPrefs Warnings { get; set; } = new();
  /// <summary>"nothing" | "suggest" | "enter"</summary>
  public string Meeting { get; set; } = "suggest";
}
public class HotkeyPrefs { public string Open { get; set; } = "Control+Alt+A"; public string Mute { get; set; } = "Control+Alt+M"; }
public class WarningPrefs { public bool CableOutput { get; set; } = true; public bool MicStuck { get; set; } = true; }
