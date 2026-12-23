using System.Numerics; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Hosting; using Microsoft.UI.Xaml.Media;
namespace Desk;

/// <summary>Bloco Sons: fileira de favoritos quando baixo, grade completa quando alto. "Todos" abre a grade por cima do vizinho, sem mudar o arranjo.</summary>
public sealed class SoundsBlock : Block {
  public override string Id => "sounds"; public override string Name => "Sons"; public override string Icon => "sounds"; public override string SettingsArea => "sounds"; public override bool Bare => true;
  SoundBoard board = null!; SoundBoard? all; Border? sheet; double w, h;
  protected override FrameworkElement Create() { board = new(false) { Expand = Open }; SoundFiles.AcceptDrop(board); return board; }
  public override void Resize(double width, double height) { Close(); w = width; h = height; _ = View; board.Fit(width, height); }
  public override void Shown(bool visible) { if (!visible) Close(); board.Live(visible); }
  void Open() {
    if (sheet != null || board.Parent is not Border box) return; var host = App.Main.Host; var g = SoundPrefs.Now.Grid; double left = Canvas.GetLeft(box), top = Canvas.GetTop(box), ih = Math.Clamp(g.Rows * 118 + 32, 250, Math.Max(250, App.Main.Area.Height - 24)), y = Math.Max(App.Main.Area.Y, top + h - ih);
    all ??= new(true) { Expand = Close }; sheet = new Border { Width = w, Height = ih, Padding = new(12), CornerRadius = new(22), Background = Theme.Light ? Theme.Back : Theme.Solid, BorderBrush = Theme.Edge, BorderThickness = new(1), Child = all, Opacity = 0, Translation = new(0, 60, 0), OpacityTransition = new(), TranslationTransition = new() { Duration = TimeSpan.FromMilliseconds(260) } };
    Canvas.SetLeft(sheet, left); Canvas.SetTop(sheet, y); Canvas.SetZIndex(sheet, 10); host.Children.Add(sheet); all.Fit(w - 26, ih - 26); all.Live(true); board.Opacity = 0; sheet.DispatcherQueue.TryEnqueue(() => { if (sheet == null) return; sheet.Opacity = 1; sheet.Translation = Vector3.Zero; });
  }
  void Close() { if (sheet == null) return; all!.Live(false); sheet.Child = null; App.Main.Host.Children.Remove(sheet); sheet = null; board.Opacity = 1; }
}

/// <summary>Botões dos sons com Parar e cadeado ao lado. Usado no bloco e na folha "Todos".</summary>
sealed class SoundBoard : Grid {
  readonly bool sheet; readonly SoundPad pad = new(); readonly StackPanel side = new() { Spacing = 8 }; readonly Btn more, stop; readonly LockButton padlock = new(); readonly Btn warn; readonly StackPanel none; double w, h; bool live, dirty;
  /// <summary>Abre a folha "Todos" (ou fecha, dentro dela).</summary>
  public Action? Expand;
  bool Strip => !sheet && h < 200;
  public SoundBoard(bool sheet) {
    this.sheet = sheet; Background = Kit.Clear; more = Side(sheet ? "down" : "up", sheet ? "Fechar" : "Todos"); more.On(() => { SoundLock.Touch(); Expand?.Invoke(); }); stop = Side("stop", "Parar"); AutomationProperties.SetName(stop, "Parar tudo"); stop.On(SoundPlayer.Now.StopAll);
    warn = new Btn { Height = 56, Padding = new(16, 0, 16, 0), CornerRadius = new(14), Background = Theme.Panel, BorderBrush = Theme.Edge, BorderThickness = new(1), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Content = Kit.Text("Sem cabo virtual: a reunião não ouve os sons", 17, Theme.Warn, 600), Visibility = Visibility.Collapsed }; AutomationProperties.SetName(warn, "Sem cabo virtual"); warn.On(() => { SoundsPage.Tab = "devices"; App.Main.OpenSettings("sounds"); });
    none = Kit.Pile(14, Kit.Text("Nenhum som ainda", 20, null, 600), Kit.Button("Adicionar sons", () => App.Main.OpenSettings("sounds"), "main", "plus")); none.HorizontalAlignment = HorizontalAlignment.Center; none.VerticalAlignment = VerticalAlignment.Center; none.Visibility = Visibility.Collapsed;
    pad.HorizontalAlignment = HorizontalAlignment.Left; pad.VerticalAlignment = VerticalAlignment.Top; foreach (var e in new UIElement[] { pad, side, warn, none }) Children.Add(e);
    pad.HoldMs = () => SoundLock.Locked ? LockButton.HoldMs : 450; pad.Down = s => { SoundLock.Touch(); if (!SoundLock.Locked) SoundPlayer.Now.Warm(s); };
    pad.Tap = s => { SoundLock.Touch(); if (SoundLock.Locked && !SoundPlayer.Now.IsPlaying(s.Id)) { padlock.Nudge(); return; } SoundPlayer.Now.Toggle(s); }; pad.Holding = on => { if (SoundLock.Locked) padlock.Progress(on); };
    pad.Hold = s => { if (SoundLock.Locked) { padlock.Open(); return; } SoundLock.Touch(); SoundMenu.Open(s); }; pad.Empty = i => { SoundLock.Touch(); if (SoundLock.Locked) padlock.Nudge(); else SoundMenu.Fill(i); };
    pad.DragBegan = () => { if (App.Main.MenuId?.StartsWith("sound:") == true) App.Main.CloseMenu(); }; pad.Drop = (id, to) => { if (!Strip && !SoundLock.Locked) SoundStore.Place(id, to); };
    SoundStore.Changed += Draw; Theme.Changed += () => { if (live) pad.Repaint(); else dirty = true; }; SoundLock.Changed += Draw; SoundPlayer.Now.Changed += Sync; SoundPlayer.Now.DevicesChanged += Draw; SoundWaves.Ready += f => pad.Repaint(f);
  }
  static Btn Side(string icon, string text) { var t = Kit.Text(text, 15, null, 500); t.HorizontalAlignment = HorizontalAlignment.Center; var p = Kit.Pile(6, Kit.Icon(icon, 24), t); var b = new Btn { CornerRadius = new(14), Background = Theme.Panel, BorderBrush = Theme.Edge, BorderThickness = new(1), Content = p }; AutomationProperties.SetName(b, text); return b; }
  public void Fit(double width, double height) { w = width; h = height; Draw(); }
  public void Live(bool on) { live = on; if (!on) return; if (dirty) { pad.Repaint(); } Draw(); SoundLock.Touch(); }
  void Sync() { var on = SoundPlayer.Now.AnyPlaying; stop.Background = on ? Theme.Brush("d93a35") : Theme.Panel; var ink = on ? Theme.Brush("ffffff") : (Brush)Theme.Mut; var p = (StackPanel)stop.Content; p.Children[0] = Kit.Icon("stop", 24, ink); ((TextBlock)p.Children[1]).Foreground = ink; if (live) pad.Sync(); }
  void Draw() {
    if (w < 10) return; var p = SoundPrefs.Now; var row = Strip || w < 420; Btn[] bs = Strip ? [more, padlock, stop] : sheet ? [more, padlock, stop] : [padlock, stop]; side.Orientation = row ? Orientation.Horizontal : Orientation.Vertical; side.HorizontalAlignment = HorizontalAlignment.Right; side.VerticalAlignment = Strip || !row ? VerticalAlignment.Top : VerticalAlignment.Bottom;
    if (!side.Children.SequenceEqual(bs)) { side.Children.Clear(); foreach (var b in bs) side.Children.Add(b); }
    double sw, top = !Strip && SoundPlayer.Now.Looked && SoundPlayer.Now.Cable == null ? 64 : 0, ph = h - top, pw; warn.Visibility = top > 0 ? Visibility.Visible : Visibility.Collapsed; side.Margin = new(0, row ? 0 : top, 0, 0);
    if (Strip) { var bw = w < 700 ? 64 : 72; sw = bw * 3 + 16; pw = w - sw - 8; foreach (var b in bs) { b.Width = bw; b.Height = h; } } else if (row) { pw = w; ph -= 80; foreach (var b in bs) { b.Width = (w - 8 * (bs.Length - 1)) / bs.Length; b.Height = 72; } }
    else { pw = w - 100; var small = Math.Min(92, (ph - 8 * (bs.Length - 1)) / bs.Length); foreach (var b in bs) { b.Width = 92; b.Height = b == stop ? ph - (small + 8) * (bs.Length - 1) : small; } }
    padlock.Draw(); var empty = SoundStore.All.Count == 0; none.Visibility = empty && !Strip ? Visibility.Visible : Visibility.Collapsed; pad.Margin = new(0, top, 0, 0); pad.Visibility = empty && !Strip ? Visibility.Collapsed : Visibility.Visible;
    if (Strip) { var l = SoundStore.All.Where(s => s.Favorite).OrderBy(s => s.Active ? 0 : 1).ThenBy(s => s.Slot).ThenBy(s => s.Id).ToList(); if (l.Count == 0) l = SoundGrid.Cells(SoundStore.All, p.Count).OfType<SoundItem>().Take(10).ToList(); SoundItem?[] c = l.Count > 0 ? l.ToArray() : [null]; pad.Show(c, c.Length, Math.Max(56, pw), h, PadStyle.Strip, 0, SoundLock.Locked); }
    else pad.Show(SoundGrid.Cells(SoundStore.All, p.Count), p.Grid.Columns, Math.Max(56, pw), Math.Max(56, ph), PadStyle.Tall, 0, SoundLock.Locked);
    dirty = !live; Sync();
  }
}

/// <summary>Cadeado: um toque trava; segurar 800 ms (aqui ou em qualquer som) destrava, com o enchimento mostrando quanto falta.</summary>
sealed class LockButton : Btn {
  public const int HoldMs = 800; readonly Border fill = new() { Background = Theme.Accent, Opacity = .45 }, line = new() { Height = 3, CornerRadius = new(2), Background = Theme.Mut, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(12, 0, 12, 6) }; readonly TextBlock text = Kit.Text("", 15, null, 500); readonly StackPanel body; bool? drawn;
  public LockButton() {
    CornerRadius = new(14); BorderBrush = Theme.Edge; BorderThickness = new(1); HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch; text.HorizontalAlignment = HorizontalAlignment.Center; body = Kit.Pile(6, Kit.Icon("lock", 24), text); body.VerticalAlignment = VerticalAlignment.Center; fill.CornerRadius = new(13); fill.Visibility = Visibility.Collapsed; var g = new Grid(); g.Children.Add(fill); g.Children.Add(line); g.Children.Add(body); Content = g;
    var p = new SoundPress(this) { HoldMs = () => HoldMs }; p.Holding = on => { if (SoundLock.Locked) Progress(on); }; p.Hold = () => { if (SoundLock.Locked) Open(); }; var finger = false; p.Down = () => finger = true;
    p.Tap = () => { if (!SoundLock.Locked) SoundLock.Set(true); else if (finger) Nudge(); else Open(); finger = false; }; SoundLock.Counting += Count; Loaded += (_, _) => Count(SoundLock.Seconds);
  }
  public void Draw() { var l = SoundLock.Locked; if (drawn == l) return; drawn = l; text.Text = l ? "Travado" : "Travar"; Brush k = l ? Theme.SelInk : Theme.Mut; text.Foreground = k; body.Children[0] = Kit.Icon("lock", 24, k); Background = l ? Theme.Sel : Theme.Panel; line.Visibility = l ? Visibility.Collapsed : Visibility.Visible; AutomationProperties.SetName(this, l ? "Destravar sons" : "Travar sons"); }
  public void Open() { Progress(false); SoundLock.Set(false); }
  public void Nudge() { Progress(false); Toast.Show("Sons travados. Segure o cadeado para abrir."); Scale = new(1.08f, 1.08f, 1); var t = Hub.Every(.14, () => Scale = Vector3.One); t.Tick += (_, _) => t.Stop(); }
  public void Progress(bool on) { fill.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) return; var v = ElementCompositionPreview.GetElementVisual(fill); var c = v.Compositor; var clip = c.CreateInsetClip(); v.Clip = clip; var k = c.CreateScalarKeyFrameAnimation(); k.InsertKeyFrame(0, (float)ActualHeight); k.InsertKeyFrame(1, 0, c.CreateLinearEasingFunction()); k.Duration = TimeSpan.FromMilliseconds(HoldMs); clip.StartAnimation("TopInset", k); }
  /// <summary>O risco embaixo encolhe até a trava automática.</summary>
  void Count(int seconds) { var v = ElementCompositionPreview.GetElementVisual(line); v.StopAnimation("Scale.X"); line.Opacity = seconds > 0 ? .8 : 0; if (seconds <= 0) return; var k = v.Compositor.CreateScalarKeyFrameAnimation(); k.InsertKeyFrame(0, 1); k.InsertKeyFrame(1, 0, v.Compositor.CreateLinearEasingFunction()); k.Duration = TimeSpan.FromSeconds(seconds); v.StartAnimation("Scale.X", k); }
}

/// <summary>Gavetas dos Sons, ao lado da barra: opções de um som e escolha para um lugar vazio.</summary>
static class SoundMenu {
  static void Show(string id, string title, Func<UIElement> f) { if (App.Main.MenuId != id) App.Main.OpenMenu(id, title, f); }
  static Btn Item(string text, string icon, Action a, string kind = "") => Kit.Item(text, icon, () => { App.Main.CloseMenu(); a(); }, kind);
  public static void Open(SoundItem s) => Show("sound:" + s.Id, s.Name, () => {
    var on = SoundStore.OnGrid(s); return Kit.Pile(10, Kit.Group(Item("Editar", "edit", () => { SoundsPage.Edit(s.Id); App.Main.OpenSettings("sounds"); }), Item("Ouvir no fone", "headset", () => SoundPlayer.Now.Listen(s)), Item(s.Favorite ? "Tirar dos favoritos" : "Favorito", "star", () => SoundStore.Save(s.Favorite ? $"{s.Name} saiu dos favoritos" : $"{s.Name} é favorito", s with { Favorite = !s.Favorite })),
      Item(on ? "Tirar da grade" : "Pôr na grade", on ? "minus" : "plus", () => SoundStore.SetOnGrid(s, !on)), Item("Opções do bloco", "blocks", () => App.Main.BlockMenu(Modules.Block("sounds")!))), Kit.Group(Item("Excluir", "trash", () => SoundStore.Delete(s), "bad")));
  });
  public static void Fill(int slot) => Show("sounds.fill", $"Lugar {slot + 1}", () => {
    var p = Kit.Pile(10, Kit.Group(Item("Adicionar do computador", "plus", () => SoundFiles.Pick(slot)))); var l = SoundGrid.Outside(SoundStore.All, SoundPrefs.Now.Count); if (l.Count > 0) { p.Children.Add(Kit.Label("Fora da grade")); p.Children.Add(Kit.Group(l.Select(s => (UIElement)Item(s.Name, "sounds", () => SoundStore.Place(s.Id, slot))).ToArray())); } return p;
  });
}
