using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media;
namespace Desk;

/// <summary>A voz do Pedro: mudo gigante, medidor, rota, saída, volumes e programas. Mostra o que couber, nessa ordem.</summary>
public class VoiceBlock : Block {
  public override string Id => "voice"; public override string Name => "Voz"; public override string Icon => "mic"; public override string SettingsArea => "audio";
  static AudioEngine A => AudioEngine.I; static readonly SolidColorBrush red = Theme.Brush("d93a35"), white = Theme.Brush("ffffff"), amber = Theme.Brush("ffb648"), dark = Theme.Brush("2a1a00");
  readonly Grid root = new(); readonly Btn big = new() { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, CornerRadius = new(20) }; readonly Vu vu = new("Nível do microfone"); readonly TextBlock head = Kit.Text("", 17, Theme.Mut, 600), clock = Kit.Text("00:00", 92, null, 250), heard = Kit.Text("", 16, Theme.Mut, 600);
  Border? route, output, dnd; Grid? panel; Border content = new(); string tab = "volumes", shape = ""; double w, h; DispatcherTimer? timer; bool visible; DateTime entered = DateTime.Now;
  protected override FrameworkElement Create() {
    clock.CharacterSpacing = -40; clock.LineHeight = 92; clock.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; big.On(() => { if (A.Set.Mic == null) App.Main.OpenSettings("audio"); else A.Toggle(); }); Kit.NoHold(big);
    A.Changed += Paint; Theme.Changed += Paint; Scenes.Entered += (s, _) => { if (s.Id == "reuniao") entered = DateTime.Now; Paint(); }; Paint(); return root;
  }
  public override void Resize(double width, double height) { w = width; h = height; _ = View; Arrange(); }
  public override void Shown(bool on) { if (on == visible) return; visible = on; if (on) { Levels.Watch(); timer = Hub.Every(.08, Tick); Paint(); } else { Levels.Leave(); timer?.Stop(); timer = null; } }

  static Grid Col(double gap, params (FrameworkElement E, string Size)[] p) => Kit.Rows(string.Join(",", p.Select(x => x.Size)), gap, p.Select(x => (UIElement)x.E).ToArray());
  static void Free(FrameworkElement e) { if (VisualTreeHelper.GetParent(e) is Panel p) p.Children.Remove(e); else if (e.Parent is Panel q) q.Children.Remove(e); }
  /// <summary>Ordem do que entra: botão, medidor, rota, saída, tempo, volumes.</summary>
  void Arrange() {
    if (w < 10) return; var pad = h < 200 || w < 300 ? 14 : 28; double iw = w - 2 * pad, ih = h - 2 * pad; var live = A.InCall || Scenes.Current.Id == "reuniao"; var wide = w >= 760 && h >= 200; var room = ih - 150; bool Take(double n) { if (room < n) return false; room -= n; return true; }
    bool meter, rt, op, pn, tm; if (h < 200) meter = rt = op = pn = tm = false; else if (wide) { meter = ih >= 220; tm = live && ih >= 420; rt = true; op = ih >= 142; pn = ih >= 142 + 90 + 192; } else { meter = Take(76); rt = iw >= 280 && Take(78); op = iw >= 280 && Take(78); pn = iw >= 400 && Take(282); tm = live && Take(130); }
    var tall = !(h < 200) && (wide ? ih : room + 150) >= 200; var s = $"{wide}{meter}{rt}{op}{pn}{tm}{pad}"; big.Tag = (tall, iw); PaintBig(); if (s == shape) return; shape = s;
    foreach (var e in new FrameworkElement?[] { big, vu, heard, head, clock, route, output, dnd, panel }) if (e != null) Free(e); root.Children.Clear(); root.Padding = new(pad);
    var left = new List<(FrameworkElement, string)>(); if (tm) left.Add((Kit.Stack(head, clock), "auto")); left.Add((big, "*")); if (meter) left.Add((Kit.Pile(8, heard, vu), "auto"));
    var right = new List<(FrameworkElement, string)>(); if (rt) right.Add((route ??= Pieces.RouteSeg(), "auto")); if (op) right.Add((Kit.Cols("*,64", 10, output ??= Output(), dnd ??= Pieces.Dnd(false)), "auto")); if (pn) right.Add((panel ??= Panel(), wide ? "*" : "268"));
    if (wide) root.Children.Add(Kit.Cols("1*,1*", 28, Col(14, left.ToArray()), Col(14, right.ToArray()))); else root.Children.Add(Col(14, left.Concat(right).ToArray()));
  }
  static Border Output() => Pieces.Live(() => A.Set.Out?.Id + A.Set.Out?.Short, () => {
    var o = A.Set.Out; var t = Kit.Stack(Kit.Text("Ouvir em", 15, Theme.Mut), Kit.Text(o?.Short ?? "Nenhuma saída", 17, null, 600)); t.VerticalAlignment = VerticalAlignment.Center; var b = new Btn { Height = 64, Padding = new(18, 0, 18, 0), Background = Theme.Fill, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = Kit.Cols("*,auto", 12, t, Kit.Icon("right", 22, Theme.Mut)) }; AutomationProperties.SetName(b, "Ouvir em");
    return b.On(() => App.Main.OpenMenu("outputs", "Ouvir em", () => Pieces.OutputList(1, App.Main.CloseMenu))); });
  Grid Panel() { var seg = new Border(); void Draw() { seg.Child = Kit.Seg([("volumes", "Volumes"), ("apps", "Programas")], tab, v => { tab = v; Draw(); }, true); content.Child = Kit.Scroll(tab == "apps" ? Pieces.Programs(136, false) : Kit.Stack(Pieces.OutVolume(136), Pieces.SoundsVolume(136, "Sons"), Pieces.MonitorVolume(136, "Sons no fone"), Pieces.MicVolume(136))); } Draw(); return Kit.Rows("auto,*", 12, seg, content); }

  void Paint() {
    var inScene = Scenes.Current.Id == "reuniao"; head.Text = A.InCall ? "Em reunião no " + A.CallApp : inScene ? A.CallEnded > entered ? "Reunião encerrada" : "Reunião aberta à mão" : "Sem reunião agora";
    heard.Text = Levels.Error != "" ? Levels.Error : A.Set.Mic == null ? "Nenhum microfone" : A.Silent ? "Seu microfone, só você vê" : A.Set.Route == "cable" ? "O que a reunião ouve" : "Sua voz"; PaintBig(); Clock(); Arrange();
  }
  string face = "";
  void PaintBig() {
    var (tall, iw) = big.Tag is (bool t, double x) ? (t, x) : (true, 400d); var d = A.Set; var live = A.InCall || Scenes.Current.Id == "reuniao";
    var (kind, title, sub) = !A.State.Available ? ("off", "Som sem resposta", "Tento de novo em instantes") : d.Mic == null ? ("off", "Sem microfone", "Ligue um e ele aparece aqui") : d.Muted && A.Leak ? ("warn", "Ainda te ouvem", "Toque para mutar de verdade") : d.Muted ? ("mute", "Ninguém te ouve", "Toque para abrir a voz") : ("open", live ? "Estão te ouvindo" : "Voz aberta", "Toque para mutar");
    var f = $"{kind}{title}{sub}{tall}{iw < 330}{Theme.Skin}"; if (f == face) return; face = f; Brush ink = kind switch { "open" => Theme.SelInk, "mute" => white, "warn" => dark, _ => Theme.Mut }; big.Background = kind switch { "open" => Theme.Sel, "mute" => red, "warn" => amber, _ => Theme.Fill };
    var a = Kit.Text(title, !tall || iw < 330 ? 24 : 34, ink, 600); var b = Kit.Text(sub, tall ? 18 : 16, ink); b.Opacity = .78; var ic = Kit.Icon(kind is "open" or "warn" ? "mic" : "micoff", tall ? iw < 330 ? 64 : 92 : 44, ink, 1.4); if (tall) { a.HorizontalAlignment = b.HorizontalAlignment = HorizontalAlignment.Center; big.Content = Kit.Pile(12, ic, a, b); } else big.Content = Kit.Line(18, ic, Kit.Stack(a, b)); AutomationProperties.SetName(big, title + ". " + sub);
  }
  void Clock() { var inScene = Scenes.Current.Id == "reuniao"; clock.Text = AudioEngine.Span(A.InCall ? DateTime.Now - A.CallSince : !inScene ? TimeSpan.Zero : A.CallEnded > entered ? A.CallEnded - A.CallSince : DateTime.Now - entered); }
  int n; void Tick() { var m = A.Silent; vu.Tick(m ? Levels.Mic : Levels.Meeting, m ? Theme.Mut : Theme.Accent); if (++n % 6 == 0) Clock(); }
}
