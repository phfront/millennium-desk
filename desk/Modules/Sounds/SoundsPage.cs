using System.Globalization; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Input; using Microsoft.UI.Xaml.Media; using Microsoft.UI.Xaml.Shapes; using Windows.ApplicationModel.DataTransfer; using Windows.Storage; using Windows.Storage.Pickers; using Path = System.IO.Path;
namespace Desk;

/// <summary>Escolher arquivos no Windows e soltar arquivos em cima.</summary>
static class SoundFiles {
  static FileOpenPicker Picker() { var p = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Downloads }; foreach (var t in SoundImport.Types) p.FileTypeFilter.Add(t); WinRT.Interop.InitializeWithWindow.Initialize(p, App.Main.Handle); return p; }
  public static void Pick(int slot = -1) { if (Hub.Simulated("abrir a escolha de arquivos")) return; Hub.Run("Sons", async () => { var l = await Picker().PickMultipleFilesAsync(); if (l.Count > 0) await Add(l.Select(f => f.Path), slot); }); }
  public static async Task Add(IEnumerable<string> paths, int slot = -1) { var l = await SoundImport.Add(paths, slot); if (l.Count > 0) SoundsPage.Edit(l[0].Id); }
  public static void Replace(SoundItem s) { if (Hub.Simulated("abrir a escolha de um arquivo")) return; Hub.Run("Sons", async () => { var f = await Picker().PickSingleFileAsync(); if (f != null) await Replace(s, f.Path); }); }
  public static async Task Replace(SoundItem s, string path) { var (why, file) = await Task.Run(() => SoundImport.Problem(path) is { } w ? (w, "") : (null, SoundImport.Copy(path))); if (why != null) { Toast.Show($"{Path.GetFileName(path)}: {why}"); return; } if (SoundStore.Find(s.Id) is { } now) SoundStore.Replace(now, file); }
  public static void AcceptDrop(FrameworkElement e) {
    e.AllowDrop = true; e.DragOver += (_, x) => { if (!x.DataView.Contains(StandardDataFormats.StorageItems)) return; x.AcceptedOperation = DataPackageOperation.Copy; x.DragUIOverride.Caption = "Adicionar aos Sons"; x.Handled = true; };
    e.Drop += (_, x) => { if (!x.DataView.Contains(StandardDataFormats.StorageItems)) return; x.Handled = true; var d = x.GetDeferral(); Hub.Run("Sons", async () => { try { var l = await x.DataView.GetStorageItemsAsync(); await Add(l.OfType<StorageFile>().Select(f => f.Path)); } finally { d.Complete(); } }); };
  }
}

/// <summary>Ajustes → Sons. Atualiza só o que mudou (nunca a página toda) para não tirar o foco nem engolir o toque seguinte.</summary>
public sealed class SoundsPage : SettingsPage {
  public override string Area => "sounds";
  /// <summary>"grid" | "all" | "devices"</summary>
  public static string Tab = "grid"; static long selected; static event Action? Picked; string query = "", filter = "all"; bool choosingCable, choosingPhone, moving, hue;
  readonly List<Action> main = new(), side = new(); Border? mainHost, sideHost; SoundItem? shown; bool open;
  /// <summary>Escolhe o som aberto no detalhe.</summary>
  public static void Edit(long id) { selected = id; Picked?.Invoke(); }
  static SoundItem? Current { get { var s = SoundStore.Find(selected); if (s == null) { s = SoundGrid.Cells(SoundStore.All, SoundPrefs.Now.Count).FirstOrDefault(x => x != null) ?? SoundStore.All.FirstOrDefault(); selected = s?.Id ?? 0; } return s; } }
  static string Sec(double s) => s.ToString("0.00", CultureInfo.GetCultureInfo("pt-BR")) + " s";
  static void Set(string message, Action<SoundPrefs> f) => Prefs.Edit<SoundPrefs>("sounds", message, p => { p.Grid ??= new(); f(p); });

  public override void Opened() { if (open) return; open = true; moving = false; SoundStore.Changed += Refresh; SoundPlayer.Now.Changed += Refresh; SoundPlayer.Now.DevicesChanged += Refresh; SoundWaves.Ready += Wave; Picked += Refresh; }
  public override void Closed() { if (!open) return; open = false; SoundStore.Changed -= Refresh; SoundPlayer.Now.Changed -= Refresh; SoundPlayer.Now.DevicesChanged -= Refresh; SoundWaves.Ready -= Wave; Picked -= Refresh; SoundPlayer.Now.StopPreview(); needle?.Stop(); needle = null; }
  void Wave(string f) { if (f == shown?.File) Refresh(); }
  void Refresh() { if (!open) return; foreach (var a in main.ToArray()) a(); if (Current?.Id != shown?.Id) DrawSide(); else foreach (var a in side.ToArray()) a(); }
  /// <summary>Pedaço que se refaz sozinho quando algo muda.</summary>
  static Border Live(List<Action> l, Func<UIElement?> f, Func<object?>? key = null) { var b = new Border(); object? last = null; void Do() { var k = key?.Invoke(); if (key != null && b.Child != null && Equals(k, last)) return; last = k; b.Child = f(); } Do(); l.Add(Do); return b; }

  // ── coluna do meio
  public override UIElement Main() { mainHost = new Border { Background = Kit.Clear }; SoundFiles.AcceptDrop(mainHost); DrawMain(); return mainHost; }
  void DrawMain() {
    main.Clear(); var seg = Kit.Seg([("grid", "Grade"), ("all", "Todos os sons"), ("devices", "Aparelhos e volumes")], Tab, t => { Tab = t; moving = false; DrawMain(); }, true); seg.Margin = new(0, 0, 0, 20); var s = Kit.Stack(Kit.H1("Sons"), seg); s.Children.Add(Tab switch { "all" => All(), "devices" => Devices(), _ => Grade() }); mainHost!.Child = s;
  }
  static Border Stepper(string name, int value, int min, int max, Action<int> set) {
    Btn B(string icon, string n, int v) { var b = Kit.IconButton(icon, n, () => set(v), 56, false); b.CornerRadius = new(14); b.IsEnabled = v >= min && v <= max; return b; } var t = Kit.Text(value.ToString(), 17, null, 600); t.HorizontalAlignment = HorizontalAlignment.Center;
    return new Border { CornerRadius = new(18), Background = Theme.Fill, Padding = new(4), Child = Kit.Line(16, B("minus", "Menos " + name, value - 1), new Border { Width = 56, Height = 56, CornerRadius = new(14), Background = Theme.Hi, Child = t }, B("plus", "Mais " + name, value + 1)) };
  }
  StackPanel Grade() {
    var pad = new SoundPad { MouseDrags = true, HoldMs = () => 300 }; pad.Drop = SoundStore.Place; pad.Hold = s => Edit(s.Id); pad.Empty = i => { if (moving && Current is { } m) { moving = false; SoundStore.Place(m.Id, i); Refresh(); } else SoundFiles.Pick(i); };
    pad.Tap = s => { if (moving && Current is { } m) { moving = false; if (s.Id != m.Id) { var at = Array.FindIndex(SoundGrid.Cells(SoundStore.All, SoundPrefs.Now.Count), x => x?.Id == s.Id); SoundStore.Place(m.Id, at); } Refresh(); } else Edit(s.Id); };
    pad.HorizontalAlignment = HorizontalAlignment.Left; var wide = 704.0; void Show() { var p = SoundPrefs.Now; pad.Show(SoundGrid.Cells(SoundStore.All, p.Count), p.Grid.Columns, wide, 0, PadStyle.Mini, Current?.Id ?? 0); } main.Add(Show); var room = new Grid { Children = { pad } }; room.SizeChanged += (_, e) => { if (Math.Abs(e.NewSize.Width - wide) < 1 || e.NewSize.Width < 60) return; wide = e.NewSize.Width; Show(); }; Show();
    var outside = Live(main, () => { var n = SoundGrid.Outside(SoundStore.All, SoundPrefs.Now.Count).Count; return moving ? Kit.Text($"Toque no lugar novo de {Current?.Name}", 17, Theme.Warn, 600) : n == 0 ? Kit.Text("Arraste para trocar de lugar", 17, Theme.Mut) : Link($"{n} fora da grade", () => { filter = "out"; Tab = "all"; DrawMain(); }); });
    var acts = Kit.Line(18, Kit.Button("Adicionar sons", () => SoundFiles.Pick(), "main", "plus"), outside); acts.Margin = new(0, 18, 0, 0);
    Border Size(string name, Func<SoundPrefs, int> get, int max, Action<SoundPrefs, int> set) => Live(main, () => Stepper(name, get(SoundPrefs.Now), 1, max, v => Set($"Grade com {v} {name}", p => set(p, v))), () => get(SoundPrefs.Now));
    return Kit.Stack(room, acts, Kit.H2("Grade"), Kit.Row("Colunas", null, true, Size("colunas", p => p.Grid.Columns, 16, (p, v) => p.Grid.Columns = v)), Kit.Row("Linhas", "Diminuir não apaga: quem sobra fica guardado", Size("linhas", p => p.Grid.Rows, 6, (p, v) => p.Grid.Rows = v)),
      Kit.Row("Travar sozinho", "Sem usar por um tempo"), Live(main, () => Kit.Seg([(0, "Nunca"), (30, "30 s"), (60, "1 min"), (120, "2 min"), (300, "5 min"), (600, "10 min")], SoundPrefs.Now.AutoLockSeconds, v => Set(v == 0 ? "Trava automática desligada" : "Trava automática ligada", p => p.AutoLockSeconds = v), true), () => SoundPrefs.Now.AutoLockSeconds), Phone());
  }
  static Btn Link(string text, Action a) { var b = new Btn { Height = 64, Padding = new(12, 0, 12, 0), Content = Kit.Text(text, 17, Theme.Mut, 500) }; AutomationProperties.SetName(b, text); return b.On(a); }
  Border Phone() => Kit.Row("Ouvir os sons no meu fone", "Além da reunião", Live(main, () => Kit.Toggle("Ouvir os sons no meu fone", SoundPrefs.Now.MonitorEnabled, v => Set(v ? "Você também ouve os sons" : "Só a reunião ouve os sons", p => p.MonitorEnabled = v)), () => SoundPrefs.Now.MonitorEnabled));

  StackPanel All() {
    var find = Kit.Input("Procurar som", query, null, "Procurar som", 60, true); find.TextChanged += (_, _) => { query = find.Text; Refresh(); };
    var kinds = Live(main, () => Kit.Seg([("all", "Todos"), ("in", "Na grade"), ("out", "Fora"), ("fav", "Favoritos")], filter, f => { filter = f; Refresh(); }, true), () => filter); kinds.Margin = new(0, 12, 0, 16);
    static string Plain(string s) => string.Concat(s.Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();
    var list = Live(main, () => {
      var on = SoundGrid.Cells(SoundStore.All, SoundPrefs.Now.Count).OfType<SoundItem>().ToDictionary(s => s.Id, s => s.Slot); var q = Plain(query.Trim()); var l = SoundStore.All.Where(s => (q == "" || Plain(s.Name).Contains(q)) && filter switch { "in" => on.ContainsKey(s.Id), "out" => !on.ContainsKey(s.Id), "fav" => s.Favorite, _ => true }).OrderBy(s => s.Name, StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), true)).ToList();
      if (l.Count == 0) return Kit.Text(SoundStore.All.Count == 0 ? "Nenhum som ainda." : "Nenhum som com esse filtro.", 17, Theme.Mut); return Kit.Tiles(2, 8, l.Select(s => (UIElement)Item(s, on.TryGetValue(s.Id, out var slot) ? $"Lugar {slot + 1}" : "Fora da grade")).ToArray());
    }, () => (query, filter, string.Join("|", SoundStore.All), SoundPrefs.Now.Count, Current?.Id));
    var add = Kit.Button("Adicionar sons", () => SoundFiles.Pick(), "main", "plus"); return Kit.Stack(Kit.Cols("*,auto", 10, find, add), kinds, list);
  }
  static Btn Item(SoundItem s, string where) {
    var on = s.Id == Current?.Id; Brush ink = on ? Theme.SelInk : Theme.Ink, mut = on ? Theme.SelInk : Theme.Mut; var t = Kit.Stack(Kit.Text(s.Name, 17, ink, on ? 600 : 500), Kit.Text(where, 15, mut)); t.VerticalAlignment = VerticalAlignment.Center;
    var b = new Btn { Height = 72, Padding = new(12, 0, 14, 0), Background = on ? Theme.Sel : Theme.Fill, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = Kit.Cols("10,*,auto", 12, new Border { Height = 44, CornerRadius = new(5), Background = Theme.Gradient(s.Color, s.Color2) }, t, s.Favorite ? Kit.Icon("star", 20, mut) : new Border()) }; AutomationProperties.SetName(b, s.Name); return b.On(() => Edit(s.Id));
  }

  StackPanel Devices() {
    var pl = SoundPlayer.Now; object Key() => (string.Join("|", pl.Outputs.Select(o => o.Id + o.Name)), pl.Cable, pl.Monitor, SoundPrefs.Now.OutputDeviceLabel, SoundPrefs.Now.MonitorDeviceLabel, choosingCable, choosingPhone, pl.Looked);
    UIElement Choices(string auto, string label, IEnumerable<SoundOutput> l, Action<string, string> pick) { var p = Kit.Pile(8, Kit.Chip(auto, label == "", () => pick("", ""), label == "" ? "check" : null)); foreach (var d in l) { var on = label != "" && SoundRouting.Clean(d.Name) == SoundRouting.Clean(label); p.Children.Add(Kit.Chip(d.Name, on, () => pick(d.Id, d.Name), on ? "check" : null)); } p.Margin = new(0, 4, 0, 14); return p; }
    var cable = Live(main, () => {
      var p = SoundPrefs.Now; var c = pl.Cable; var s = Kit.Stack(Kit.Row(!pl.Looked ? "Procurando…" : c?.Name ?? (p.OutputDeviceLabel != "" ? p.OutputDeviceLabel : "Nenhum cabo virtual"), c != null ? p.OutputDeviceLabel == "" ? "Achado sozinho" : "Escolhido por você" : p.OutputDeviceLabel != "" ? "Não está conectado. A reunião não ouve os sons." : "Instale o VB-Cable para a reunião ouvir os sons.", true, Kit.Button(choosingCable ? "Fechar" : "Trocar cabo", () => { choosingCable = !choosingCable; Refresh(); })));
      if (choosingCable) s.Children.Add(Choices("Achar sozinho", p.OutputDeviceLabel, pl.Outputs, (id, n) => { choosingCable = false; Set(n == "" ? "O Desk acha o cabo sozinho" : "Cabo: " + n, x => { x.OutputDeviceId = id; x.OutputDeviceLabel = n; }); Refresh(); })); return s;
    }, Key);
    var phone = Live(main, () => {
      var p = SoundPrefs.Now; var m = pl.Monitor; var gone = p.MonitorDeviceLabel != "" && m != null && SoundRouting.Clean(m.Name) != SoundRouting.Clean(p.MonitorDeviceLabel); var s = Kit.Stack(Kit.Row(m?.Name ?? "Nenhum aparelho", m == null ? "O padrão do Windows é o cabo. Escolha seu fone." : m.Id == pl.Cable?.Id ? "É o próprio cabo: escolha outro para ouvir" : gone ? $"{p.MonitorDeviceLabel} sumiu. Usando o padrão do Windows." : p.MonitorDeviceLabel == "" ? "O padrão do Windows" : "Escolhido por você", Kit.Button(choosingPhone ? "Fechar" : "Trocar fone", () => { choosingPhone = !choosingPhone; Refresh(); })));
      if (choosingPhone) s.Children.Add(Choices("Padrão do Windows", p.MonitorDeviceLabel, pl.Outputs.Where(o => o.Id != pl.Cable?.Id), (id, n) => { choosingPhone = false; Set(n == "" ? "Fone: padrão do Windows" : "Fone: " + n, x => { x.MonitorDeviceId = id; x.MonitorDeviceLabel = n; }); Refresh(); })); return s;
    }, Key);
    Border Vol(string name, string sub, Func<SoundPrefs, double> get, Action<double> live, Action<SoundPrefs, double> set) => Live(main, () => Kit.Volume(name, sub, get(SoundPrefs.Now), live, v => Set($"{name}: {v * 100:0}", p => set(p, v))), () => get(SoundPrefs.Now));
    return Kit.Stack(Kit.H2("Cabo da reunião", true), cable, Vol("Sons na reunião", "O que os outros ouvem", p => p.Volume, v => pl.LiveVolumes(v, pl.MonitorVolume), (p, v) => p.Volume = v), Kit.H2("Meu fone"), Phone(), phone, Vol("Sons no meu fone", "Só para você", p => p.MonitorVolume, v => pl.LiveVolumes(pl.Volume, v), (p, v) => p.MonitorVolume = v),
      Kit.H2("Na reunião"), Tip("No Teams ou no Meet, escolha o outro lado do cabo como microfone."), Tip("Desligue lá o cancelamento de ruído. Ele trata os sons como barulho e corta."));
  }
  static TextBlock Tip(string s) { var t = Kit.Text(s, 17, Theme.Mut, 400, true); t.Margin = new(0, 0, 0, 10); return t; }

  // ── detalhe do som
  public override UIElement Side() { sideHost = new Border(); DrawSide(); return sideHost; }
  static void Change(string message, Func<SoundItem, SoundItem> f) { if (Current is { } s) SoundStore.Save(message, f(s)); }
  void DrawSide() {
    side.Clear(); needle?.Stop(); needle = null; shown = Current; if (sideHost == null) return; if (shown is not { } s) { sideHost.Child = Kit.Text("Toque num som para editar.", 17, Theme.Mut); return; } var pl = SoundPlayer.Now;
    var name = Kit.Input("Nome do som", s.Name, v => Change("Nome salvo", x => x with { Name = v }), "Nome", 60); side.Add(() => { if (name.FocusState == FocusState.Unfocused && Current is { } c && name.Text != c.Name) name.Text = c.Name; });
    var trim = new TrimView(); void Trim() { var c = Current!; trim.Show(SoundWaves.Get(c.File), SoundWaves.Failed(c.File), c); } trim.Committed += (a, b) => Change("Recorte salvo", x => x with { TrimStart = a, TrimEnd = b }); Trim(); side.Add(Trim);
    var listen = Live(side, () => { var on = pl.PreviewId == Current!.Id; return Kit.Button(on ? "Parar" : "Ouvir no fone", () => pl.Listen(Current!, trim.From, trim.To), "main", on ? "stop" : "play"); }, () => pl.PreviewId == Current!.Id);
    needle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; needle.Tick += (_, _) => { if (pl.PreviewId != Current?.Id) { trim.Needle(-1); needle.Stop(); } else trim.Needle(playFrom + pl.PreviewProgress.At); }; side.Add(() => { if (pl.PreviewId == Current?.Id && needle is { IsEnabled: false }) { playFrom = trim.From; needle.Start(); } });
    var volume = Live(side, () => Kit.Volume("Volume deste som", null, Current!.Volume, v => pl.LiveVolume(Current!.Id, v), v => Change($"Volume em {v * 100:0}", x => x with { Volume = v })), () => Current!.Volume);
    var bad = Kit.Button("Excluir", () => SoundStore.Delete(Current!), "bad"); bad.VerticalAlignment = VerticalAlignment.Top; var colors = Live(side, Colors, () => (Current!.Color, Current.Color2, hue));
    var fav = Kit.Row("Favorito", "Aparece na cena Dia a dia", Live(side, () => Kit.Toggle("Favorito", Current!.Favorite, v => Change(v ? $"{Current!.Name} é favorito" : $"{Current!.Name} saiu dos favoritos", x => x with { Favorite = v })), () => Current!.Favorite));
    var place = Live(side, () => { var c = Current!; var on = SoundStore.OnGrid(c); return Kit.Row("Na grade", on ? $"Lugar {c.Slot + 1}" : "Guardado fora da grade", Kit.Button("Mudar lugar", () => { Tab = "grid"; moving = true; DrawMain(); }), Kit.Toggle("Na grade", on, v => SoundStore.SetOnGrid(Current!, v))); }, () => (Current!.Slot, SoundStore.OnGrid(Current)));
    var audio = Live(side, () => { var c = Current!; var w = SoundWaves.Get(c.File); return Kit.Row("Áudio", (w != null ? Sec(w.Duration) + ", " : "") + Path.GetExtension(c.File).TrimStart('.'), Kit.Button("Trocar arquivo", () => SoundFiles.Replace(Current!))); }, () => (Current!.File, SoundWaves.Get(Current.File) != null));
    sideHost.Child = Kit.Stack(Kit.Cols("*,auto", 10, name, listen), trim, volume, Kit.Cols("*,auto", 10, colors, bad), fav, place, audio); if (pl.PreviewId == s.Id) needle.Start();
  }
  DispatcherTimer? needle; double playFrom;
  UIElement Colors() {
    var s = Current!; Btn Dot(Brush b, string n, bool on, Action a) { var d = new Btn { Width = 64, Height = 64, Background = b, Content = on ? new Border { Width = 56, Height = 56, CornerRadius = new(12), BorderThickness = new(3), BorderBrush = Theme.Brush("14161f") } : null, BorderThickness = new(on ? 4 : 0), BorderBrush = Theme.Ink }; AutomationProperties.SetName(d, n); return d.On(a); }
    var i = 0; var own = SoundColors.Palette.All(p => p.A != s.Color.ToLowerInvariant()); var l = SoundColors.Palette.Select(p => (UIElement)Dot(Theme.Gradient(p.A, p.B), $"Cor {++i}", !own && p.A == s.Color.ToLowerInvariant(), () => { hue = false; Change("Cor salva", x => x with { Color = p.A, Color2 = p.B }); Refresh(); })).ToList();
    var any = Dot(own ? Theme.Gradient(s.Color, s.Color2) : Theme.Fill, "Outra cor", own, () => { hue = !hue; Refresh(); }); if (!own) any.Content = Kit.Icon("plus"); l.Add(any); var g = Kit.Tiles(8, 8, l.ToArray()); g.HorizontalAlignment = HorizontalAlignment.Left; foreach (var c in g.ColumnDefinitions) c.Width = new(64); if (!hue) return g;
    var rainbow = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0) }; for (int k = 0; k <= 6; k++) rainbow.GradientStops.Add(new() { Color = Theme.Hex(SoundColors.FromHue(k * 60 % 360)), Offset = k / 6.0 }); var f = new Fader("Outra cor", SoundColors.Hue(s.Color) / 360); f.Committed += v => { var a = SoundColors.FromHue(Math.Min(359, v * 360)); Change("Cor salva", x => x with { Color = a, Color2 = SoundColors.Second(a) }); };
    return Kit.Stack(new Border { Height = 14, CornerRadius = new(7), Background = rainbow, Margin = new(16, 6, 16, 0) }, f, g);
  }

  /// <summary>Onda do arquivo inteiro com duas alças. Tocar em qualquer ponto puxa a alça mais perto. Nunca mexe no arquivo.</summary>
  sealed class TrimView : StackPanel {
    readonly Canvas box = new() { Height = 112, Background = Kit.Clear, ManipulationMode = ManipulationModes.None }; readonly Border frame = new() { Height = 112, CornerRadius = new(16), Background = Theme.Fill, Margin = new(0, 14, 0, 12) }; readonly Border cutA = Cut(), cutB = Cut(), hA = Handle(), hB = Handle(), needle = new() { Width = 3, Height = 112, Background = Theme.Ink, Visibility = Visibility.Collapsed }; readonly TextBlock state = Kit.Text("Lendo o áudio…", 17, Theme.Mut), tA = Kit.Text(""), tB = Kit.Text(""), all = Kit.Text("", 15, Theme.Mut); readonly Btn reset;
    SoundWaves.Wave? wave; SoundItem? sound; string drawn = ""; double a, b; int drag; public event Action<double, double?>? Committed; public double From => a; public double? To => wave == null || b >= wave.Duration - .005 ? sound?.TrimEnd is { } e && wave == null ? e : null : b;
    static Border Cut() => new() { Height = 112, Background = Theme.Back, Opacity = .72, IsHitTestVisible = false }; static Border Handle() => new() { Width = 20, Height = 112, CornerRadius = new(8), Background = Theme.Sel, IsHitTestVisible = false, Child = new Border { Width = 2, Height = 28, Background = Theme.SelInk, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
    public TrimView() {
      AutomationProperties.SetName(box, "Recorte do som"); frame.Child = box; Children.Add(frame); Btn N(string icon, string n, int which, double d) => Kit.IconButton(icon, n, () => { if (wave == null) return; Move(which, (which == 1 ? a : b) + d); Commit(); }, 56); foreach (var t in new[] { tA, tB }) { t.Width = 104; t.TextAlignment = TextAlignment.Center; }
      reset = Kit.Button("Inteiro", () => { a = 0; b = wave?.Duration ?? 0; Commit(); }); reset.Height = 56; reset.HorizontalAlignment = HorizontalAlignment.Center; reset.VerticalAlignment = VerticalAlignment.Center; all.HorizontalAlignment = HorizontalAlignment.Center; var mid = new Grid { Children = { all, reset } };
      Children.Add(Kit.Cols("auto,*,auto", 6, Kit.Line(2, N("minus", "Início mais cedo", 1, -.05), tA, N("plus", "Início mais tarde", 1, .05)), mid, Kit.Line(2, N("minus", "Fim mais cedo", 2, -.05), tB, N("plus", "Fim mais tarde", 2, .05))));
      box.SizeChanged += (_, _) => { drawn = ""; Draw(); }; Kit.Cursor(box, Microsoft.UI.Input.InputSystemCursorShape.SizeWestEast); box.PointerPressed += (_, e) => { if (wave == null) return; var t = At(e); drag = Math.Abs(t - a) <= Math.Abs(t - b) && !(t > b) ? 1 : 2; box.CapturePointer(e.Pointer); Move(drag, t); e.Handled = true; }; box.PointerMoved += (_, e) => { if (drag > 0) { Move(drag, At(e)); e.Handled = true; } };
      void End() { if (drag == 0) return; drag = 0; Commit(); } box.PointerReleased += (_, e) => { End(); e.Handled = true; }; box.PointerCanceled += (_, _) => End(); box.PointerCaptureLost += (_, _) => End();
    }
    double At(PointerRoutedEventArgs e) => e.GetCurrentPoint(box).Position.X / Math.Max(1, box.ActualWidth) * wave!.Duration;
    void Move(int which, double t) { var d = wave!.Duration; if (which == 1) a = Math.Clamp(t, 0, Math.Max(0, b - .1)); else b = Math.Clamp(t, Math.Min(d, a + .1), d); Draw(); }
    void Commit() { if (wave == null) return; var (x, y) = SoundGrid.Trim(a, b, wave.Duration); Committed?.Invoke(x, y); }
    public void Show(SoundWaves.Wave? w, bool failed, SoundItem s) { if (drag > 0) return; wave = w; sound = s; a = w == null ? s.TrimStart : Math.Min(s.TrimStart, w.Duration); b = w == null ? 0 : Math.Min(s.TrimEnd ?? w.Duration, w.Duration); state.Text = failed ? "Não consegui ler este áudio" : "Lendo o áudio…"; Draw(); }
    public void Needle(double t) { var on = t >= 0 && wave != null; needle.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (on) Canvas.SetLeft(needle, t / wave!.Duration * box.ActualWidth); }
    void Draw() {
      var w = box.ActualWidth; if (w < 10 || sound == null) return; var key = $"{sound.File}{sound.Color}{w}{Theme.Skin}{wave != null}{state.Text}"; if (key != drawn) { drawn = key; box.Children.Clear(); if (wave == null) { Canvas.SetLeft(state, 20); Canvas.SetTop(state, 44); box.Children.Add(state); } else { var p = SoundTile.Draw(SoundWaves.Bars(wave, (int)(w / 7)), w, 84, Theme.Brush(SoundColors.Readable(sound.Color, Theme.Light))); Canvas.SetTop(p, 14); foreach (var e in new UIElement[] { p, cutA, cutB, needle, hA, hB }) box.Children.Add(e); } }
      var ok = wave != null; tA.Text = "Início " + (ok ? Sec(a) : ""); tB.Text = "Fim " + (ok ? Sec(b) : ""); if (!ok) { all.Text = ""; reset.Visibility = Visibility.Collapsed; return; } double x = a / wave!.Duration * w, y = b / wave.Duration * w; cutA.Width = x; Canvas.SetLeft(cutB, y); cutB.Width = Math.Max(0, w - y); Canvas.SetLeft(hA, Math.Clamp(x - 10, 0, w - 20)); Canvas.SetLeft(hB, Math.Clamp(y - 10, 0, w - 20)); cutA.CornerRadius = new(16, 0, 0, 16); cutB.CornerRadius = new(0, 16, 16, 0);
      var cut = a > 0 || b < wave.Duration - .005; reset.Visibility = cut ? Visibility.Visible : Visibility.Collapsed; all.Visibility = cut ? Visibility.Collapsed : Visibility.Visible; all.Text = "Som inteiro";
    }
  }
}
