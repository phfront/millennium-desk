using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls;
namespace Desk;

/// <summary>Agora: o card em andamento no trabaia, o cronômetro e a fila. Sem o trabaia, a próxima tarefa do dia.</summary>
public sealed class FocusBlock : Block {
  public override string Id => "focus"; public override string Name => "Agora"; public override string Icon => "target"; public override string SettingsArea => "claude";
  readonly Grid root = new(); readonly ScrollViewer scroll; TextBlock? time; bool shown, dirty = true, running, active, over; double w = 716, h = 872; string open = ""; TrabaiaDetail? detail; string detailOf = ""; readonly DispatcherTimer minute;
  bool Big => w >= 480 && h >= 420; double Inner => w - (Big ? 56 : 32);
  public FocusBlock() { scroll = Kit.Scroll(new Grid()); minute = new() { Interval = TimeSpan.FromSeconds(60) }; minute.Tick += (_, _) => { if (Now == null) Draw(); }; Trabaia.Changed += Draw; Todos.Changed += () => Hub.OnUi(Draw); FocusTimer.Changed += Tick; Prefs.Changed += k => { if (k == "focus") Hub.OnUi(Draw); }; Theme.Changed += Draw; }
  protected override FrameworkElement Create() { root.Children.Add(scroll); return root; }
  public override void Resize(double width, double height) { w = width; h = height; Draw(); }
  public override void Shown(bool v) { shown = v; if (v) { minute.Start(); if (dirty) Draw(); else Tick(); } else minute.Stop(); }
  public static TrabaiaCard? Now => Trabaia.Online == true ? Trabaia.Doing.FirstOrDefault() : null;
  /// <summary>O que o cronômetro e a barra chamam de "agora".</summary>
  public static string Label => Now is { } c ? c.Code : Todos.Next() is { } t ? Todos.Short(t.Text, 28) : "Foco";
  void Tick() { if (!shown) { dirty = true; return; } if (running != FocusTimer.Running || active != FocusTimer.Active || over != FocusTimer.Over) { Draw(); return; } if (time != null) time.Text = FocusTimer.Text; }

  void Draw() {
    if (!shown) { dirty = true; return; } dirty = false; running = FocusTimer.Running; active = FocusTimer.Active; over = FocusTimer.Over; var card = Now; var todo = card == null ? Todos.Next() : null; var tiny = h < 170;
    if (card != null && detailOf != card.Ref) { detailOf = card.Ref; detail = null; } if (card != null && h >= 220) Hub.Run("trabaia", async () => { var d = await Trabaia.Detail(card); if (d != null && !ReferenceEquals(d, detail) && detailOf == card.Ref) { detail = d; Draw(); } });
    root.Padding = Big ? new(28, 24, 28, 20) : new(16, tiny ? 8 : 12, 16, tiny ? 8 : 12); var size = !Big ? tiny ? 17 : 21 : w >= 640 ? 38 : 28; var s = new StackPanel { Spacing = Big ? 14 : 8 };
    var off = Trabaia.Online == false; var head = card != null ? card.Code : todo != null ? "Próxima tarefa do dia" : "Agora"; var name = card?.Title ?? todo?.Text ?? (Trabaia.Online == null ? "Lendo o trabaia" : off ? "Nada pendente hoje" : Trabaia.Ready.Count > 0 ? "Nada em andamento" : "Fila vazia. Nada autorizado no trabaia.");
    var title = Kit.Text(name, size, null, 600, true); title.MaxLines = Big ? 4 : tiny ? 1 : 2; if (Big) title.LineHeight = size * 1.15; var id = Kit.Text(head, Big ? 19 : 15, Theme.Accent, 600);
    time = Kit.Text(FocusTimer.Text, Big ? 76 : tiny ? 32 : 40, over ? Theme.Accent : null, 250); time.FontFamily = Kit.Disp; time.TextTrimming = TextTrimming.None;
    var label = Label; var play = running ? "Pausar" : active ? "Continuar" : "Começar"; void Play() => FocusTimer.Toggle(label);
    if (!Big) {
      var text = new Btn { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, MinHeight = 56, Content = Kit.Stack(id, title) }; AutomationProperties.SetName(text, "Opções de agora"); text.On(() => Menu(card, todo)); var b = Kit.IconButton(running ? "pause" : "play", play + " o foco", Play, 56);
      if (tiny) { var row = Kit.Cols("*,auto,auto", 10, text, time, b); row.MinHeight = h - 18; scroll.Content = row; return; }
      var end = Kit.IconButton("stop", "Terminar o foco", FocusTimer.Finish, 56); end.Visibility = active ? Visibility.Visible : Visibility.Collapsed; s.Children.Add(text); s.Children.Add(Kit.Cols("*,auto,auto", 8, time, b, end)); if (off) s.Children.Add(Kit.Text("O trabaia não respondeu.", 15, Theme.Mut));
      if (h >= (off ? 250 : 224)) { if (!active) s.Children.Add(Kit.Seg([(25, "25 min"), (50, "50 min"), (0, "Livre")], FocusTimer.Minutes, FocusTimer.SetMinutes, true)); else if (card != null && Next(card, detail) is { } go) { var c = Kit.Button("Concluir", () => Trabaia.Move(card, go.Id, go.Label), "", "check"); c.Height = 56; s.Children.Add(c); } else if (todo != null) { var c = Kit.Button("Concluir a tarefa", () => TodoSheet.Toggle(todo), "", "check"); c.Height = 56; s.Children.Add(c); } } scroll.Content = s; return;
    }
    s.Children.Add(Kit.Stack(id, title)); if (card?.Blocked is { } bl) s.Children.Add(Kit.Text("Bloqueado: " + bl, 16, Theme.Bad, 500, true)); if (card?.Waiting is { } wt) s.Children.Add(Kit.Text("Esperando " + wt, 16, Theme.Warn, 500, true));
    if (off) s.Children.Add(Kit.Cols("*,auto", 12, Kit.Text("O trabaia não respondeu. Mostro a próxima tarefa do dia e tento de novo a cada 10 s.", 16, Theme.Mut, 400, true), Kit.Button("Tentar agora", Trabaia.Retry)));

    var btns = new List<UIElement> { Kit.Button(play, Play, active || card == null && todo == null ? "" : "main", running ? "pause" : "play") }; if (active) btns.Add(Kit.Button("Terminar", FocusTimer.Finish, over ? "main" : "", "stop"));
    var clock = Inner >= 520 ? Kit.Cols("*,auto", 12, time, Kit.Line(10, btns.ToArray())) : (FrameworkElement)Kit.Pile(10, time, new Wrap(btns.ToArray())); clock.Margin = new(0, 6, 0, 0); s.Children.Add(clock);
    if (!active) { var seg = Kit.Seg([(25, "25 min"), (50, "50 min"), (0, "Livre")], FocusTimer.Minutes, FocusTimer.SetMinutes); seg.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(seg); }
    if (card != null) {
      var next = Next(card, detail); var acts = new Wrap { Gap = 10 }; if (next is { } n) acts.Children.Add(Kit.Button("Concluir", () => { Trabaia.Move(card, n.Id, n.Label); }, active ? "main" : "", "check")); acts.Children.Add(Kit.Button("Mudar de coluna", () => { open = open == "cols" ? "" : "cols"; Draw(); }, "", "blocks")); acts.Children.Add(Kit.Button("Abrir no trabaia", () => WorkUi.Browse(Trabaia.Link(card)), "", "globe")); s.Children.Add(acts);
      if (next is { } m) s.Children.Add(Kit.Text($"Concluir leva o card para {m.Label}.", 15, Theme.Mut, 400, true)); if (open == "cols" && detail != null) s.Children.Add(Columns(card, detail, () => open = ""));
      if (detail is { Items.Count: > 0 } d) { s.Children.Add(Head($"Itens, {d.Items.Count(i => i.Done)} de {d.Items.Count}")); foreach (var i in d.Items.OrderBy(i => i.Done).Take(12)) { var t = Kit.Text(i.Text, 17, i.Done ? Theme.Mut : Theme.Ink, 400, true); s.Children.Add(Kit.Cols("22,*", 12, i.Done ? Kit.Icon("check", 20, Theme.Accent, 2.4) : WorkUi.Dot("8a93a3", 8), t)); } }
    } else if (todo != null) s.Children.Add(new Wrap(Kit.Button("Concluir a tarefa", () => TodoSheet.Toggle(todo), "", "check")));
    if (!off) { Cards(s, "Também em andamento", Trabaia.Doing.Skip(1).ToList()); var ready = Trabaia.Ready; Cards(s, "Pronto para fazer, na ordem do trabaia", ready); if (ready.Count == 0 && Trabaia.Online == true && card != null) s.Children.Add(Kit.Text("Nada na fila de prontos.", 16, Theme.Mut)); }
    var y = scroll.VerticalOffset; scroll.Content = s; scroll.UpdateLayout(); scroll.ChangeView(null, y, null, true);
  }
  static TextBlock Head(string t) { var x = Kit.Text(t, 17, Theme.Mut, 600); x.Margin = new(0, 14, 0, 0); return x; }
  void Cards(StackPanel s, string head, List<TrabaiaCard> l) {
    if (l.Count == 0) return; s.Children.Add(Head(head)); var p = new StackPanel(); foreach (var c in l.Take(8)) { var t = Kit.Text(c.Title, 18, null, 450, true); t.MaxLines = 2; var code = Kit.Text(c.Code, 16, Theme.Accent, 600); var b = new Btn { MinHeight = 68, CornerRadius = new(0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new(0, 8, 0, 8), Content = Kit.Cols("96,*", 8, code, t) }; AutomationProperties.SetName(b, c.Code + " " + c.Title); b.On(() => { if (open == c.Ref) open = ""; else open = c.Ref; Draw(); }); p.Children.Add(new Border { BorderBrush = Theme.Edge, BorderThickness = new(0, 1, 0, 0), Child = b });
      if (open == c.Ref) { var a = new Wrap(Kit.Button(c.Status == "doing" ? "Pôr como atual" : "Começar este", () => Take(c), "main", "play"), Kit.Button("Abrir no trabaia", () => WorkUi.Browse(Trabaia.Link(c)), "", "globe")) { Gap = 10, Margin = new(0, 4, 0, 14) }; p.Children.Add(a); } } s.Children.Add(p); if (l.Count > 8) s.Children.Add(Kit.Text($"E mais {l.Count - 8} no trabaia.", 15, Theme.Mut));
  }
  void Take(TrabaiaCard c) { open = ""; var p = Trabaia.P; p.Current = c.Ref; Prefs.Set("focus", p); if (c.Status != "doing") Trabaia.Move(c, "doing", "Fazendo"); else Draw(); }
  static (string Id, string Label)? Next(TrabaiaCard c, TrabaiaDetail? d) { if (d == null) return null; var i = d.Flow.FindIndex(x => x.Id == c.Status); return i >= 0 && i + 1 < d.Flow.Count ? d.Flow[i + 1] : null; }
  static Wrap Columns(TrabaiaCard c, TrabaiaDetail d, Action done) => new(d.Flow.Concat(d.Parked).Where(x => x.Id != c.Status).Select(x => (UIElement)WorkUi.Small(x.Label, false, () => { done(); Trabaia.Move(c, x.Id, x.Label); })).ToArray());
  /// <summary>Bloco pequeno: as ações ficam na gaveta ao lado da barra.</summary>
  static void Menu(TrabaiaCard? card, Todo? todo) { App.Main.CloseMenu(); Hub.Run("trabaia", async () => {
    var d = card == null ? null : await Trabaia.Detail(card); void Close() => App.Main.CloseMenu(); App.Main.OpenMenu("focus", card?.Code ?? "Agora", () => { var s = Kit.Pile(10, Kit.Text(card?.Title ?? todo?.Text ?? "Nada em andamento", 19, null, 600, true));
      if (card != null) { var open = Kit.Item("Abrir no trabaia", "globe", () => { Close(); WorkUi.Browse(Trabaia.Link(card)); }); if (Next(card, d) is { } n) { s.Children.Add(Kit.Group(Kit.Item("Concluir", "check", () => { Close(); Trabaia.Move(card, n.Id, n.Label); }), open)); s.Children.Add(Kit.Text($"Concluir leva o card para {n.Label}.", 15, Theme.Mut, 400, true)); } else s.Children.Add(Kit.Group(open)); } else if (todo != null) s.Children.Add(Kit.Group(Kit.Item("Concluir a tarefa", "check", () => { Close(); TodoSheet.Toggle(todo); })));
      if (!FocusTimer.Active) { s.Children.Add(Kit.Label("Tempo de foco")); s.Children.Add(Kit.Seg([(25, "25 min"), (50, "50 min"), (0, "Livre")], FocusTimer.Minutes, m => { FocusTimer.SetMinutes(m); Close(); }, true)); }
      var next = Trabaia.Online == true ? Trabaia.Ready.FirstOrDefault() : null; if (next != null) { s.Children.Add(Kit.Label("Próximo da fila")); s.Children.Add(Kit.Text(next.Code + " " + next.Title, 17, null, 400, true)); } if (Trabaia.Online == false) s.Children.Add(Kit.Note("O trabaia não respondeu.")); return s; }); }); }
}

/// <summary>Item da barra: o que está em andamento, o tempo e pausar.</summary>
static class FocusBar {
  static TextBlock? code, time; static Btn? play; static bool hooked, wasOn;
  public static FrameworkElement Build(bool vertical) {
    if (!hooked) { hooked = true; FocusTimer.Changed += Paint; Trabaia.Changed += Paint; Todos.Changed += () => Hub.OnUi(Paint); } code = Kit.Text("", 15, Theme.Mut); code.MaxWidth = vertical ? 74 : 150; time = Kit.Text("", 22, null, 600);
    var name = new Btn { Height = 64, Padding = new(4, 0, 4, 0), CornerRadius = new(14), Content = Kit.Stack(code, time) }; ((StackPanel)name.Content).VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(name, "Tarefa de agora"); name.On(Go); play = Kit.IconButton("play", "Começar o foco", () => FocusTimer.Toggle(FocusBlock.Label), 56, false); wasOn = !FocusTimer.Running; Paint(); var l = Kit.Line(2, name, play); l.HorizontalAlignment = HorizontalAlignment.Center; return l;
  }
  /// <summary>Vai para a cena que tem o bloco Agora; sem nenhuma, abre os Ajustes.</summary>
  static void Go() { var s = Scenes.All.FirstOrDefault(x => x.Id == "foco" && x.Layout.Ids().Contains("focus")) ?? Scenes.All.FirstOrDefault(x => x.Layout.Ids().Contains("focus")); if (s != null) Scenes.Go(s.Id); else App.Main.OpenSettings("claude"); }
  static void Paint() { if (code == null || time == null || play == null) return; code.Text = FocusTimer.Active && FocusTimer.Label != "" ? FocusTimer.Label : FocusBlock.Label; time.Text = FocusTimer.Text; var on = FocusTimer.Running; if (on == wasOn) return; wasOn = on; play.Content = Kit.Icon(on ? "pause" : "play"); AutomationProperties.SetName(play, on ? "Pausar o foco" : "Começar o foco"); }
}
