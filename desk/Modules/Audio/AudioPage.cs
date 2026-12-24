using Microsoft.UI.Input; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Windows.System; using Windows.UI.Core;
namespace Desk;

class AudioPage : SettingsPage {
  public override string Area => "audio"; static AudioEngine A => AudioEngine.I; static AudioPrefs P => Prefs.Get<AudioPrefs>("audio"); string tab = "Volumes", listening = ""; readonly VoiceTest test = new(); DispatcherTimer? timer; readonly List<Action> ticks = new(); bool open;
  static void Edit(string msg, Action<AudioPrefs> f) => Prefs.Edit("audio", msg, f);
  public AudioPage() { Prefs.Changed += k => { if (k == "audio" && open) Hub.OnUi(Redraw); }; Hotkeys.Changed += () => { if (open && listening == "") Redraw(); }; test.Changed += () => { if (open) Redraw(); }; }
  public override void Opened() { if (open) return; open = true; Levels.Watch(); timer = Hub.Every(.08, () => { foreach (var t in ticks) t(); }); }
  public override void Closed() { if (!open) return; open = false; Levels.Leave(); timer?.Stop(); test.Clear(); Listen(""); }
  void Listen(string id) { if (listening == id) return; listening = id; Hotkeys.Pause(id != ""); }

  public override UIElement Main() {
    ticks.Clear(); var seg = Kit.Seg(new[] { "Volumes", "Aparelhos", "Programas", "Proteções" }.Select(t => (t, t)), tab, t => { tab = t; Listen(""); Redraw(); }, true); seg.Margin = new(0, 0, 0, 18);
    return Kit.Stack(Kit.H1("Áudio e voz"), Alerts(), seg, tab switch { "Aparelhos" => Devices(), "Programas" => Pieces.Programs(190, true), "Proteções" => Guards(), _ => Volumes() });
  }
  static Border Alerts() => Pieces.Live(() => string.Join("|", A.Alerts.Select(a => a.Id + a.Text + a.Button)) + A.Suggesting + A.CallApp + A.State.Available + A.State.Error, () => {
    var l = new List<UIElement>(); if (!A.State.Available) l.Add(Card("O som do Windows não respondeu", A.State.Error + ". Tento de novo a cada 4 s")); if (A.Suggesting) l.Add(Card("Reunião começou", $"O {A.CallApp} abriu o microfone", Kit.Button("Dispensar", A.Dismiss), Kit.Button("Entrar", () => Scenes.Go("reuniao"), "main")));
    foreach (var a in A.Alerts) l.Add(a.Fix != null ? Card(a.Title, a.Text, Kit.Button(a.Button, a.Fix, "main")) : Card(a.Title, a.Text)); if (l.Count == 0) return null; var p = Kit.Pile(10, l.ToArray()); p.Margin = new(0, 0, 0, 18); return p; });
  static Border Card(string title, string text, params UIElement[] buttons) { var r = Kit.Row(title, text, true, buttons); r.Padding = new(20, 10, 14, 10); r.CornerRadius = new(18); r.BorderThickness = new(2); r.BorderBrush = Theme.Warn; r.Background = Theme.Fill; return r; }

  UIElement Volumes() {
    var s = Kit.Stack(Pieces.OutVolume(190, "O que você ouve"), Pieces.MicVolume(190, "Sua voz")); s.Children.Add(Pieces.Live(() => $"{A.Set.CableIn?.Id}", () => A.Set.CableIn == null ? null : Pieces.Volume("Cabo virtual", "Voz e Sons juntos", 190, () => A.Set.CableIn?.Volume, v => { if (A.Set.CableIn is { } c) A.SetVolume(c.Id, v); }))); s.Children.Add(Pieces.SoundsVolume(190, "Sons na reunião", "O que os outros ouvem")); s.Children.Add(Pieces.MonitorVolume(190, "Sons no meu fone", "Só para você"));
    s.Children.Add(Kit.H2("Medidores")); s.Children.Add(Meter("Seu microfone", () => Levels.Mic)); s.Children.Add(Meter("O que a reunião ouve", () => Levels.Meeting)); s.Children.Add(Kit.H2("Teste"));
    var bar = new ProgressBar { Maximum = 1, Width = 120, Foreground = Theme.Accent, Background = Theme.Hi }; if (test.Phase == "rec") ticks.Add(() => bar.Value = Math.Min(1, (DateTime.Now - test.At).TotalSeconds / VoiceTest.Seconds)); var note = test.Note != "" ? test.Note : test.Phase switch { "rec" => "Gravando. Fale normalmente", "ready" => "Pronto para ouvir. Só você escuta", "play" => "Tocando só para você", _ => "Grava 5 segundos e toca só para você" }; if (test.Phase == "idle" && test.Note == "" && A.Set.Muted) note = "Você está mudo: a gravação só pega os Sons";
    s.Children.Add(Kit.Row("Como a reunião me ouve", note, true, test.Phase switch { "rec" => [bar], "play" => [Kit.Text("Tocando", 17, Theme.Mut)], "ready" => [Kit.Button("De novo", test.Record), Kit.Button("Ouvir", test.Play, "main", "play")], _ => [Kit.Button("Gravar 5 s", test.Record, "", "mic")] })); return s;
  }
  Grid Meter(string label, Func<double> level) { var v = new Vu(label, 36, 24); ticks.Add(() => v.Tick(level())); var g = Kit.Cols("190,*", 18, Kit.Text(label, 17, null, 500), v); g.MinHeight = 56; return g; }

  static UIElement Devices() {
    var s = Kit.Stack(Kit.H2("Ouvir em", true), Pieces.OutputList(2), Kit.H2("Meu microfone"));
    s.Children.Add(Pieces.Live(() => string.Join("|", A.State.Inputs.Select(d => d.Id + d.Short)) + A.Set.Mic?.Id + P.Mic?.Id, () => { var pick = P.Mic; var l = A.State.Inputs.Where(d => !d.Cable).ToList(); var hit = Sonic.Find(l, pick); var chips = new List<UIElement> { Kit.Chip("Automático", pick == null, () => { if (P.Mic != null) A.UseMic(null); }, pick == null ? "check" : "mic") }; chips.AddRange(l.Select(d => Kit.Chip(d.Short, d == hit, () => { if (Sonic.Find([d], P.Mic) == null) A.UseMic(new() { Id = d.Id, Name = d.Name }); }, d == hit ? "check" : "mic")));
      var p = Kit.Pile(10, Kit.Tiles(2, 10, chips.ToArray())); if (pick != null && hit == null) p.Children.Add(Kit.Text($"{pick.Name} não está conectado. Usando {A.Set.Mic?.Short ?? "nenhum"}.", 16, Theme.Warn, 400, true)); else p.Children.Add(Kit.Text(A.Set.Mic == null ? "Nenhum microfone conectado." : "Em uso: " + A.Set.Mic.Short, 16, Theme.Mut, 400, true)); return p; }));
    s.Children.Add(Kit.H2("O que a reunião ouve")); s.Children.Add(Pieces.RouteSeg()); s.Children.Add(Pieces.Live(() => A.Set.Route + A.Set.Feeding + A.Set.Mic?.Id, () => { var t = Kit.Text(A.Set.Route == "cable" ? "Sua voz e os Sons vão juntos pelo cabo. Mutar corta só a voz." : A.Set.CableIn is { } c && A.Set.Feeding ? $"Programa no {A.Set.Mic!.Short} ouve só a voz. Programa no {c.Short} ouve a voz e os Sons." : "A reunião ouve o microfone direto. Os Sons não chegam lá.", 16, Theme.Mut, 400, true); t.Margin = new(0, 12, 0, 0); return t; }));
    s.Children.Add(Kit.H2("Cabos virtuais")); s.Children.Add(Pieces.Live(() => string.Join("|", A.State.Inputs.Where(d => d.Cable).Select(d => d.Id + d.Short)), () => {
      Border R(string t, string sub, bool ok, bool first) { var i = Kit.Icon(ok ? "check" : "x", 26, ok ? Theme.Ok : Theme.Bad); return Kit.Row(t, sub, first, i); } var c = A.Set.CableIn; var second = A.State.Inputs.FirstOrDefault(d => d.Cable && d.Driver != c?.Driver);
      return Kit.Stack(R("Reunião", c != null ? $"{c.Short}: encontrado e funcionando" : "Não encontrado. Instale o VB-Cable para mandar os Sons", c != null, true), R("Ditado do Shello", second != null ? $"{second.Short}: separado da reunião" : "Sem um segundo cabo, um ditado durante a reunião cai nela", second != null, false)); })); return s;
  }

  UIElement Guards() {
    var p = P; var s = Kit.Stack(
      Kit.Row("Avisar se a saída virar o cabo", "Você ficaria sem ouvir nada", true, Kit.Toggle("Avisar se a saída virar o cabo", p.Warnings.CableOutput, v => Edit(v ? "Aviso da saída ligado" : "Aviso da saída desligado", x => x.Warnings.CableOutput = v))),
      Kit.Row("Avisar se o microfone ficar preso", "Quando ele fica no cabo e a cena usa o direto", Kit.Toggle("Avisar se o microfone ficar preso", p.Warnings.MicStuck, v => Edit(v ? "Aviso do microfone ligado" : "Aviso do microfone desligado", x => x.Warnings.MicStuck = v))),
      Pieces.Live(() => $"{A.State.Ducking}{A.State.Available}", () => { var t = Kit.Toggle("Não abaixar os sons em chamadas", !A.State.Ducking, v => A.SetDucking(!v)); t.IsEnabled = A.State.Available; return Kit.Row("Não abaixar os sons em chamadas", "O Windows abaixa os outros programas sozinho", t); }),
      Pieces.Live(() => $"{A.State.Dnd}{A.State.DndAvailable}", () => { var t = Kit.Toggle("Não perturbe", A.State.Dnd, A.SetDnd); t.IsEnabled = A.State.DndAvailable; return Kit.Row("Não perturbe", A.State.DndAvailable ? "Guarda os avisos do Windows para depois" : "Este Windows não deixa o Desk mudar isso", t); }),
      Kit.H2("Quando uma reunião começar"), Kit.Seg([("nothing", "Não fazer nada"), ("suggest", "Sugerir a cena"), ("enter", "Entrar sozinho")], p.Meeting, v => Edit(v switch { "nothing" => "Reuniões não mudam nada", "enter" => "Entro na cena Reunião sozinho", _ => "Vou sugerir a cena Reunião" }, x => x.Meeting = v), true));
    var n = Kit.Note("Vale quando Teams, Discord, Slack, Zoom, WhatsApp ou um navegador abre o microfone. Se você estiver mudo, continua mudo."); n.Margin = new(0, 12, 0, 0); s.Children.Add(n); s.Children.Add(Kit.H2("Teclas")); s.Children.Add(Key("mute", "Mutar a voz", p.Hotkeys.Mute, true, (x, v) => x.Hotkeys.Mute = v)); s.Children.Add(Key("open", "Abrir Áudio e voz", p.Hotkeys.Open, false, (x, v) => x.Hotkeys.Open = v)); return s;
  }
  Border Key(string id, string title, string value, bool first, Action<AudioPrefs, string> set) {
    void Save(string v) { Listen(""); if (v == value) Redraw(); else Edit(v == "" ? title + ": sem teclas" : $"{title}: {Keys.Show(v)}", x => set(x, v)); }
    if (listening != id) { var bad = Hotkeys.Problem(id); var b = Kit.Button(Keys.Show(value), () => { Listen(id); Redraw(); }); AutomationProperties.SetName(b, $"{title}: {Keys.Show(value)}"); return Kit.Row(title, value == "" ? "Toque para escolher as teclas" : bad != "" ? bad : "Vale em qualquer programa", first, b); }
    var wait = Kit.Button("Aperte as teclas", () => { }, "main"); wait.Loaded += (_, _) => wait.Focus(FocusState.Programmatic);
    wait.PreviewKeyDown += (_, e) => { e.Handled = true; if (e.Key == VirtualKey.Escape) { Listen(""); Redraw(); return; } static bool Down(VirtualKey k) => InputKeyboardSource.GetKeyStateForCurrentThread(k).HasFlag(CoreVirtualKeyStates.Down); if (Keys.Build(Down(VirtualKey.Control), Down(VirtualKey.Menu), Down(VirtualKey.Shift), Down(VirtualKey.LeftWindows) || Down(VirtualKey.RightWindows), (int)e.Key) is { } k) Save(k); };
    return Kit.Row(title, "Com Ctrl, Alt ou uma tecla F", first, wait, Kit.Button("Sem teclas", () => Save("")), Kit.Button("Cancelar", () => { Listen(""); Redraw(); }));
  }

  // ── ao lado: o caminho do som
  public override UIElement Side() => Kit.Stack(Kit.H2("Caminho do som agora", true), Pieces.Live(() => $"{Joined}{A.Set.Muted}{A.Set.CableIn?.Id}{A.Set.Out?.Short}{A.Leak}{A.CallApp}{A.InCall}{Hub.Sounds.Volume:0.00}{Hub.Sounds.MonitorVolume > 0}{Theme.Skin}", Way), Pieces.Live(() => $"{A.Silent}{A.Set.Mic?.Id}{Theme.Skin}", () => { var m = A.Silent; var b = Kit.Button(m ? "Abrir minha voz" : "Mutar minha voz", A.Toggle, m ? "main" : "", m ? "mic" : "micoff"); b.IsEnabled = A.Set.Mic != null; b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new(0, 24, 0, 0); return b; }));
  /// <summary>Quem está na chamada ouve pelo cabo, e com ele os Sons.</summary>
  static bool Joined => A.Set.Route == "cable" || A.Set.Feeding && Sonic.Calls(A.State, A.Set).Any(u => u.Device == A.Set.CableIn?.Id);
  static UIElement Way() {
    var d = A.Set; var cable = Joined; var g = new Grid { ColumnSpacing = 10, RowSpacing = 12 }; foreach (var c in new[] { 1d, .28, 1, .28, 1 }) g.ColumnDefinitions.Add(new() { Width = new(c, GridUnitType.Star) }); for (int i = 0; i < 3; i++) g.RowDefinitions.Add(new() { Height = new(76) });
    void At(FrameworkElement e, int r, int c, int rs = 1, int cs = 1) { Grid.SetRow(e, r); Grid.SetColumn(e, c); Grid.SetRowSpan(e, rs); Grid.SetColumnSpan(e, cs); g.Children.Add(e); }
    Border Box(string t, string s, bool on = true) { var a = Kit.Text(t, 17, null, 600); var b = Kit.Text(s, 15, Theme.Mut, 400, true); b.MaxLines = 2; a.HorizontalAlignment = b.HorizontalAlignment = HorizontalAlignment.Center; b.TextAlignment = TextAlignment.Center; var p = Kit.Stack(a, b); p.VerticalAlignment = VerticalAlignment.Center; return new Border { CornerRadius = new(16), Background = Theme.Fill, Padding = new(10, 4, 10, 4), Child = p, Opacity = on ? 1 : .5 }; }
    Border Wire(bool on) => new() { Height = 4, CornerRadius = new(2), Background = on ? Theme.Accent : Theme.Hi, VerticalAlignment = VerticalAlignment.Center }; var open = !A.Silent; var who = A.InCall ? A.CallApp : "Reunião";
    At(Box("Sua voz", d.Mic == null ? "sem microfone" : open ? "aberta" : "muda", d.Mic != null), 0, 0); At(Box("Sons", $"volume {Hub.Sounds.Volume * 100:0}"), 1, 0, 2);
    if (cable) { At(Wire(!d.Muted), 0, 1); At(Wire(true), 1, 1); At(Box("Cabo virtual", "junta voz e Sons"), 0, 2, 2); At(Wire(true), 0, 3, 2); At(Box(who, open ? "ouve você e os Sons" : "ouve só os Sons"), 0, 4, 2); } else { At(Wire(!d.Muted), 0, 1, 1, 3); At(Box(who, open ? "ouve só a sua voz" : "não ouve nada"), 0, 4); }
    var mon = Hub.Sounds.MonitorVolume > 0; At(Wire(mon), 2, 1, 1, 3); At(Box("Seu fone", mon ? d.Out?.Short ?? "sem saída" : "Sons desligados aqui", mon), 2, 4); return g;
  }
}
