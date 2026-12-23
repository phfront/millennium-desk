using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Input; using Microsoft.UI.Xaml.Media;
namespace Desk;

/// <summary>Tarefas do dia: navegar, concluir, criar, ordenar e tudo de cada tarefa ao segurar.</summary>
public sealed class TasksBlock : Block {
  public override string Id => "tasks"; public override string Name => "Tarefas"; public override string Icon => "check"; public override string SettingsArea => "claude";
  readonly Grid root = new(); readonly Border head = new(), bar = new(), foot = new(); readonly StackPanel rows = new(); readonly ScrollViewer list, sheetHost; readonly TodoComposer composer; readonly DispatcherTimer minute, later;
  string date = Todos.Today, today = Todos.Today, sheet = ""; long sheetId; bool edit, shown, dirty = true; double w = 716, h = 872; List<Todo> all = new();
  static TodoPrefs P => Prefs.Get<TodoPrefs>("tasks"); bool Past => string.CompareOrdinal(date, today) < 0; bool Big => w >= 480 && h >= 420; double Inner => w - (Big ? 48 : 32);
  public TasksBlock() {
    list = Kit.Scroll(rows); sheetHost = Kit.Scroll(new Grid()); composer = new(() => date); minute = new() { Interval = TimeSpan.FromSeconds(60) }; minute.Tick += (_, _) => Clock(); later = new() { Interval = TimeSpan.FromMilliseconds(400) }; later.Tick += (_, _) => { later.Stop(); Draw(); };
    Todos.Changed += () => Hub.OnUi(() => { if (TodoSheet.Slow) { TodoSheet.Slow = false; later.Start(); } else Draw(); }); Prefs.Changed += k => { if (k == "tasks") Hub.OnUi(Draw); }; Theme.Changed += Draw;
  }
  protected override FrameworkElement Create() { root.RowDefinitions.Add(new() { Height = GridLength.Auto }); root.RowDefinitions.Add(new() { Height = GridLength.Auto }); root.RowDefinitions.Add(new()); root.RowDefinitions.Add(new() { Height = GridLength.Auto }); Grid.SetRow(bar, 1); Grid.SetRow(list, 2); Grid.SetRow(sheetHost, 2); Grid.SetRow(foot, 3); foot.Child = composer; foreach (var e in new UIElement[] { head, bar, list, sheetHost, foot }) root.Children.Add(e); return root; }
  public override void Resize(double width, double height) { w = width; h = height; if (!Big) { sheet = ""; edit = false; } Draw(); }
  public override void Shown(bool v) { shown = v; if (v) { Clock(); minute.Start(); if (dirty) Draw(); } else { minute.Stop(); later.Stop(); } }
  /// <summary>Quem estava em "hoje" acompanha a virada; data escolhida à mão fica.</summary>
  void Clock() { var n = Todos.Today; if (n == today) return; if (date == today) date = n; today = n; Draw(); }
  void Go(string d) { date = d; sheet = ""; edit = false; composer.Clear(); Draw(); }
  void Open(string kind, long id = 0) {
    if (Big) { sheet = sheet == kind && sheetId == id ? "" : kind; sheetId = id; sheetHost.ChangeView(null, 0, null, true); Draw(); return; }
    App.Main.CloseMenu(); sheetId = id; App.Main.OpenMenu("todo:" + kind, kind switch { "day" => "Escolher o dia", "filter" => "Filtrar", "new" => "Nova tarefa, " + WorkUi.DayName(date).ToLower(), _ => "Tarefa" }, () => Sheet(kind, 342, App.Main.CloseMenu));
  }
  UIElement Sheet(string kind, double width, Action close) => kind switch {
    "day" => Kit.Pile(18, new DayPicker(date, width, d => { close(); Go(d); }), Big ? Kit.Button("Fechar", close) : Filter()),
    "filter" => Big ? Kit.Pile(18, Filter(), Kit.Button("Fechar", close)) : Filter(),
    "new" => Big ? Kit.Pile(18, Kit.H2("Nova tarefa, " + WorkUi.DayName(date).ToLower(), true), new TodoComposer(() => date) { Open = true }, Kit.Button("Fechar", close)) : new TodoComposer(() => date) { Open = true },
    _ => Todos.Find(sheetId) is { } t ? TodoSheet.Build(t, date, width, close, Big) : Kit.Note("Esta tarefa não existe mais.") };
  static StackPanel Filter() { var p = P; var tags = Todos.Tags(); void Set(Action<TodoPrefs> a) { var n = P; a(n); Prefs.Set("tasks", n); } return Kit.Pile(10, Kit.Text("Mostrar tarefas com", 19, null, 600), tags.Count == 0 ? Kit.Note("Crie tags nos Ajustes para filtrar.") : new Wrap(tags.Select(g => (UIElement)WorkUi.TagChip(g, !p.HiddenTags.Contains(g.Id), () => Set(n => { if (!n.HiddenTags.Remove(g.Id)) n.HiddenTags.Add(g.Id); }))).ToArray()), Kit.Text("Sem tag aparece sempre.", 15, Theme.Mut), p.HiddenTags.Count > 0 ? Kit.Button("Mostrar todas", () => Set(n => n.HiddenTags.Clear())) : new Grid()); }

  void Draw() {
    if (!shown) { dirty = true; return; } dirty = false; var p = P; var tags = Todos.Tags().ToDictionary(g => g.Id); string? error = null; try { all = Todos.List(date); } catch (Exception e) { Log.Error("Tarefas", "Não deu para ler as tarefas", e); all = new(); error = "Não deu para ler as tarefas. O detalhe está em Ajustes, Sistema."; }
    var see = all.Where(t => t.Tags.Count == 0 || t.Tags.Any(g => !p.HiddenTags.Contains(g))).ToList(); IEnumerable<Todo> Sort(IEnumerable<Todo> g) => p.PendingFirst ? g.OrderBy(t => t.Done).ThenBy(t => t.Order).ThenBy(t => t.Id) : g.OrderBy(t => t.Order).ThenBy(t => t.Id); var dated = Sort(see.Where(t => !t.Persistent)).ToList(); var per = Sort(see.Where(t => t.Persistent)).ToList(); int done = all.Count(t => t.Done);
    var tiny = h < 170; root.Padding = Big ? new(24, 20, 24, 20) : new(16, tiny ? 4 : 10, 16, tiny ? 4 : 10); Head(done, p);
    bar.Child = null; if (p.ShowProgress && Big && all.Count > 0) { var g = new Grid { Height = 6, Margin = new(0, 4, 0, 14) }; g.ColumnDefinitions.Add(new() { Width = new(done, GridUnitType.Star) }); g.ColumnDefinitions.Add(new() { Width = new(all.Count - done, GridUnitType.Star) }); var bg = new Border { CornerRadius = new(3), Background = Theme.Hi }; Grid.SetColumnSpan(bg, 2); g.Children.Add(bg); g.Children.Add(new Border { CornerRadius = new(3), Background = Theme.Accent }); bar.Child = g; }
    rows.Children.Clear(); rows.Spacing = p.FlatList ? 0 : 8; if (error != null) rows.Children.Add(Kit.Note(error));
    void Group(List<Todo> g) { bool first = true; foreach (var t in g) { rows.Children.Add(Row(t, g, p, tags, first)); first = false; } } Group(dated);
    if (per.Count > 0) { if (dated.Count > 0) rows.Children.Add(p.CompactHeaders ? new Border { Child = Kit.Text("Recorrentes", 15, Theme.Mut, 500), Padding = new(2, 12, 0, 4) } : new Border { Child = Kit.Text("Recorrentes", 19, null, 600), Padding = new(2, 20, 0, 10), Margin = new(0, 14, 0, 0), BorderBrush = Theme.Hi, BorderThickness = new(0, 1, 0, 0) }); Group(per); }
    if (error == null && see.Count == 0) { var e = Kit.Text(all.Count > 0 ? "O filtro escondeu as tarefas deste dia." : Past ? "Nada registrado neste dia." : date == today ? "Nada para hoje." : "Nada planejado.", 17, Theme.Mut, 400, true); e.Margin = new(2, 14, 0, 0); rows.Children.Add(e); }
    var over = Big && sheet != ""; if (over && sheet == "task" && Todos.Find(sheetId) == null) { sheet = ""; over = false; } list.Visibility = over ? Visibility.Collapsed : Visibility.Visible; sheetHost.Visibility = over ? Visibility.Visible : Visibility.Collapsed; if (over) { var y = sheetHost.VerticalOffset; sheetHost.Content = Sheet(sheet, Inner, () => { sheet = ""; Draw(); }); sheetHost.UpdateLayout(); sheetHost.ChangeView(null, y, null, true); } else sheetHost.Content = null;
    foot.Visibility = Big && !Past && !over ? Visibility.Visible : Visibility.Collapsed; foot.Margin = new(0, 12, 0, 0); if (!Big && App.Main?.MenuId is { } m && m.StartsWith("todo:")) App.Main.RefreshMenu(() => Sheet(m[5..], 342, App.Main.CloseMenu));
  }
  void Head(int done, TodoPrefs p) {
    var sub = Past ? WorkUi.LongDate(date) + ", só leitura" : Big ? WorkUi.LongDate(date) : WorkUi.ShortDate(date); if (p.ShowProgress && all.Count > 0) sub = Big ? $"{sub}, {done} de {all.Count}" : $"{done} de {all.Count}";
    var title = new Btn { Height = Big ? 68 : 56, CornerRadius = new(14), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new(2, 0, 8, 0), Content = Kit.Stack(Kit.Text(Big || date == today ? WorkUi.DayName(date) : WorkUi.ShortDate(date), Big ? 30 : 20, null, 600), Kit.Text(sub, 15, p.HiddenTags.Count > 0 ? Theme.Accent : Theme.Mut)) }; AutomationProperties.SetName(title, "Escolher o dia"); title.On(() => Open("day"));
    Btn B(string icon, string name, Action a, bool on = false) => Kit.IconButton(icon, name, a, 56, on); var c = new List<UIElement> { title };
    if (Big && date != today) { var b = Kit.Button("Hoje", () => Go(Todos.Today)); b.Height = 56; c.Add(b); }
    c.Add(B("left", "Dia anterior", () => Go(Todos.Shift(date, -1)))); c.Add(B("right", "Próximo dia", () => Go(Todos.Shift(date, 1))));
    if (Big) { c.Add(B("filter", "Filtrar por tag", () => Open("filter"), sheet == "filter" || p.HiddenTags.Count > 0)); if (!Past) c.Add(B(edit ? "check" : "edit", edit ? "Terminar de editar" : "Editar a lista", () => { edit = !edit; sheet = ""; Draw(); }, edit)); } else if (!Past) c.Add(B("plus", "Nova tarefa", () => Open("new"), true)); else c.Add(B("reload", "Voltar para hoje", () => Go(Todos.Today)));
    head.Child = Kit.Cols("*" + string.Concat(Enumerable.Repeat(",auto", c.Count - 1)), 4, c.ToArray()); head.Margin = new(0, 0, 0, h < 170 ? 0 : 6);
  }

  Border Row(Todo t, List<Todo> group, TodoPrefs p, Dictionary<long, TodoTag> tags, bool first) {
    var ink = t.Done ? Theme.Mut : Theme.Ink; var size = p.DenseRows ? 24.0 : 30; var check = new Border { Width = size, Height = size, CornerRadius = new(size / 2), BorderThickness = new(2), BorderBrush = t.Done ? Theme.Accent : Theme.Mut, Background = t.Done ? Theme.Accent : Kit.Clear, VerticalAlignment = VerticalAlignment.Center, Child = t.Done ? Kit.Icon("check", size - 10, Theme.Light ? Theme.SelInk : Theme.Brush("0d131f"), 3) : null };
    var text = Kit.Text(t.Text, 17, ink, 450, !p.TruncateText); if (t.Done) text.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
    var marks = new List<UIElement>(); if (t.Persistent) marks.Add(Kit.Icon("repeat", 18, Theme.Mut)); if (t.Rollover) marks.Add(Kit.Icon("next", 16, Theme.Mut)); marks.AddRange(t.Tags.Where(tags.ContainsKey).Select(g => WorkUi.Pill(tags[g]))); UIElement? line = marks.Count == 0 ? null : p.TextBelow || p.InlineTags ? Kit.Line(10, marks.ToArray()) : new Wrap(marks.ToArray()) { Gap = 6, Width = 128, VerticalAlignment = VerticalAlignment.Center };
    FrameworkElement body = text; if (line is FrameworkElement l) { if (!t.Tags.Any(tags.ContainsKey)) body = Kit.Cols("*,auto", 12, text, l); else if (p.TextBelow) { l.HorizontalAlignment = p.TagsRight ? HorizontalAlignment.Right : HorizontalAlignment.Left; body = Kit.Stack(l, text); } else body = p.InlineTags && !p.TagsRight ? Kit.Cols("auto,*", 12, l, text) : Kit.Cols("*,auto", 12, text, l); }
    body.VerticalAlignment = VerticalAlignment.Center; var pad = p.DenseRows ? 6 : 12; var b = new Btn { MinHeight = p.DenseRows ? 56 : 72, CornerRadius = new(p.FlatList ? 0 : 16), Padding = new(p.FlatList ? 2 : 14, pad, p.FlatList ? 2 : 14, pad), Background = p.FlatList ? Kit.Clear : Theme.Fill, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = Kit.Cols("auto,*", 14, check, body) };
    AutomationProperties.SetName(b, t.Text); b.On(() => { if (Past) Toast.Show("Dias passados são só leitura"); else if (edit) Open("task", t.Id); else TodoSheet.Toggle(t); }); if (!Past) WorkUi.Hold(b, () => Open("task", t.Id));
    var box = new Border { BorderBrush = Theme.Edge, BorderThickness = new(0, p.FlatList && !first ? 1 : 0, 0, 0), Child = b, Tag = t.Id }; if (edit && !Past) { var grip = new Border { Width = 56, MinHeight = 56, Background = Kit.Clear, ManipulationMode = ManipulationModes.None, Child = Kit.Icon("menu", 24, Theme.Mut) }; box.Child = null; Kit.Cursor(grip, Microsoft.UI.Input.InputSystemCursorShape.SizeNorthSouth); box.Child = Kit.Cols("*,auto", 4, b, grip); Drag(grip, box, t, group); } return box;
  }
  /// <summary>Arrastar pela alça: a linha segue o dedo e as outras abrem espaço.</summary>
  void Drag(Border grip, Border box, Todo t, List<Todo> group) {
    double y0 = 0; int to = -1; bool on = false, skip = false; var mates = new List<Border>(); int from = 0;
    grip.PointerPressed += (_, e) => { mates = rows.Children.OfType<Border>().Where(b => b.Tag is long i && group.Any(g => g.Id == i)).ToList(); from = to = mates.IndexOf(box); y0 = e.GetCurrentPoint(rows).Position.Y; on = grip.CapturePointer(e.Pointer); foreach (var m in mates) m.TranslationTransition = m == box ? null : new() { Duration = TimeSpan.FromMilliseconds(150) }; Canvas.SetZIndex(box, 1); box.Opacity = .85; e.Handled = true;
      // solta e recaptura: o casco vê a perda da captura e desiste de abrir as opções do bloco
      var t0 = Hub.Every(.15, () => { if (!on) return; skip = true; grip.ReleasePointerCapture(e.Pointer); on = grip.CapturePointer(e.Pointer); }); t0.Tick += (_, _) => t0.Stop(); };
    grip.PointerMoved += (_, e) => { if (!on) return; e.Handled = true; var dy = e.GetCurrentPoint(rows).Position.Y - y0; box.Translation = new(0, (float)dy, 0); var mid = mates[from].ActualOffset.Y + box.ActualHeight / 2 + dy; to = 0; for (int i = 0; i < mates.Count; i++) if (i != from && mid > mates[i].ActualOffset.Y + mates[i].ActualHeight / 2) to++; for (int i = 0; i < mates.Count; i++) if (i != from) mates[i].Translation = new(0, (float)(i > from && i <= to ? -box.ActualHeight : i < from && i >= to ? box.ActualHeight : 0), 0); };
    void End() { if (!on) return; on = false; if (to == from) { box.Translation = default; box.Opacity = 1; Canvas.SetZIndex(box, 0); return; } Move(t, group, to); }
    grip.PointerReleased += (_, e) => { e.Handled = true; End(); }; grip.PointerCaptureLost += (_, _) => { if (skip) skip = false; else End(); };
  }
  void Move(Todo t, List<Todo> group, int to) { var rest = group.Where(g => g.Id != t.Id).ToList(); Todos.Reorder(all.Where(x => x.Persistent == t.Persistent).ToList(), t.Id, to < rest.Count ? rest[to].Id : null); }
}

/// <summary>Campo de criar: texto, tags sugeridas e repetição.</summary>
sealed class TodoComposer : StackPanel {
  readonly TextBox box; readonly Border options = new(); readonly Func<string> date; bool per, roll, open; readonly List<long> tags = new(); (TodoTag Tag, string Text)? hint;
  public bool Open { get => open; set { open = value; Options(); } }
  public TodoComposer(Func<string> date) {
    this.date = date; Spacing = 10; box = Kit.Input("Nova tarefa", "", null, "Nova tarefa", 400); box.TextChanged += (_, _) => { if (box.Text != "") open = true; Look(); }; box.SelectionChanged += (_, _) => Look(); box.GotFocus += (_, _) => { open = true; Options(); };
    box.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Escape) { Clear(); e.Handled = true; } if (e.Key != Windows.System.VirtualKey.Enter) return; e.Handled = true; if (hint is { } h && box.Text.Contains('#')) Take(h); else Add(); };
    var plus = Kit.IconButton("plus", "Adicionar tarefa", Add); plus.Background = Theme.Sel; plus.Content = Kit.Icon("plus", 26, Theme.SelInk); Children.Add(options); Children.Add(Kit.Cols("*,64", 8, box, plus)); Options();
  }
  public event Action<string>? Added; public void Type() => box.Focus(FocusState.Programmatic);
  public void Clear() { box.Text = ""; per = roll = open = false; tags.Clear(); hint = null; Options(); }
  void Look() { var n = open ? Todos.Suggest(box.Text, box.SelectionStart > 0 ? box.SelectionStart : box.Text.Length, Todos.Tags(), tags) : null; if (n?.Tag.Id == hint?.Tag.Id && n?.Text == hint?.Text && options.Child != null) return; hint = n; Options(); }
  void Take((TodoTag Tag, string Text) h) { tags.Add(h.Tag.Id); hint = null; box.Text = h.Text; box.SelectionStart = h.Text.Length; Options(); }
  void Add() { if (box.Text.Trim() == "") { box.Focus(FocusState.Programmatic); return; } WorkUi.Try(() => { Todos.Create(date(), box.Text, per, roll, tags); Added?.Invoke(box.Text.Trim()); var keep = open; Clear(); open = keep; Options(); box.Focus(FocusState.Programmatic); }); }
  void Options() {
    if (!open) { options.Child = null; options.Visibility = Visibility.Collapsed; return; } options.Visibility = Visibility.Visible; var w = new Wrap(); if (hint is { } h) { var b = Kit.Button("Usar a tag " + h.Tag.Name, () => Take(h), "main", "tag"); b.Height = 56; w.Children.Add(b); }
    w.Children.Add(WorkUi.Small("Todo dia até concluir", per, () => { per = !per; if (per) roll = false; Options(); }, "repeat")); if (!per) w.Children.Add(WorkUi.Small("Migra sozinha", roll, () => { roll = !roll; Options(); }, "next")); foreach (var g in Todos.Tags()) w.Children.Add(WorkUi.TagChip(g, tags.Contains(g.Id), () => { if (!tags.Remove(g.Id)) tags.Add(g.Id); Options(); })); options.Child = w;
  }
}

/// <summary>Anotar uma tarefa para hoje, de qualquer cena.</summary>
static class QuickTask {
  public static void Open() { App.Main.OpenMenu("todo:quick", "Tarefa para hoje", () => { var c = new TodoComposer(() => Todos.Today) { Open = true }; c.Loaded += (_, _) => { c.Type(); if (App.Main.Finger) TouchKeyboard.Show(); }; c.Added += t => Toast.Show("Anotado: " + t); return c; }, true); }
}

/// <summary>Tudo o que dá para fazer com uma tarefa.</summary>
static class TodoSheet {
  /// <summary>A mudança veio de um campo de texto: quem redesenha espera, para não engolir o toque seguinte.</summary>
  public static bool Slow; static long moving;
  public static void Change(Todo t, string message, Action a) => WorkUi.Try(() => { a(); Toast.Show(message, () => Todos.Put(t)); });
  public static void Toggle(Todo t) => Change(t, t.Done ? "Tarefa reaberta" : "Tarefa concluída", () => Todos.Update(t.Id, done: !t.Done));
  public static UIElement Build(Todo t, string date, double width, Action close, bool inside) {
    var name = Kit.Input("Texto da tarefa", t.Text, v => { Slow = true; Change(t, "Texto salvo", () => Todos.Update(t.Id, text: v)); Slow = false; }, "", 400); name.TextWrapping = TextWrapping.Wrap; name.Height = double.NaN; name.MinHeight = 64; name.Padding = new(18, 20, 18, 16);
    var next = Todos.Shift(date, 1); void To(string d) { moving = 0; close(); Change(t, "Foi para " + WorkUi.DayName(d).ToLower(), () => Todos.Update(t.Id, date: d)); }
    var s = Kit.Pile(10, name); if (inside) s.Children.Insert(0, Kit.H2(t.Persistent ? "Tarefa de todo dia" : "Tarefa", true)); var acts = new Wrap(Kit.Button(t.Done ? "Reabrir" : "Concluir", () => { close(); Toggle(t); }, "main", "check")) { Gap = 10 }; s.Children.Add(acts);
    if (!t.Persistent) {
      acts.Children.Add(Kit.Button("Passar para o dia seguinte", () => To(next), "", "next")); var m = Kit.Button("Mover para outra data", () => { }, "", "calendar"); var pick = new Border { Visibility = moving == t.Id ? Visibility.Visible : Visibility.Collapsed, Child = new DayPicker(t.Date, width, To, false) }; m.On(() => { moving = moving == t.Id ? 0 : t.Id; pick.Visibility = moving == t.Id ? Visibility.Visible : Visibility.Collapsed; }); acts.Children.Add(m); s.Children.Add(pick);
      s.Children.Add(Kit.Row("Migrar sozinha", "Vai para o dia seguinte enquanto não for concluída", true, Kit.Toggle("Migrar sozinha", t.Rollover, v => Change(t, v ? "Vai migrar sozinha" : "Não migra mais", () => Todos.Update(t.Id, rollover: v)))));
    }
    s.Children.Add(Kit.Row("Todo dia até concluir", t.Persistent ? "Desligar deixa a tarefa no dia que você está vendo" : "Aparece em todos os dias, sem data", Kit.Toggle("Todo dia até concluir", t.Persistent, v => Change(t, v ? "Aparece todo dia até concluir" : "Voltou a ter data", () => Todos.Update(t.Id, persistent: v, date: v ? null : date)))));
    var tags = Todos.Tags(); if (tags.Count > 0) { s.Children.Add(Kit.H2("Tags")); s.Children.Add(new Wrap(tags.Select(g => (UIElement)WorkUi.TagChip(g, t.Tags.Contains(g.Id), () => WorkUi.Try(() => Todos.Update(t.Id, tags: t.Tags.Contains(g.Id) ? t.Tags.Where(x => x != g.Id) : t.Tags.Append(g.Id))))).ToArray())); }
    var del = Kit.Button("Excluir", () => { close(); WorkUi.Try(() => Todos.Delete(t.Id)); }, "bad", "trash"); var end = inside ? Kit.Cols("*,*", 10, Kit.Button("Fechar", close), del) : Kit.Cols("*", 0, del); foreach (Btn b in end.Children) b.HorizontalAlignment = HorizontalAlignment.Stretch; end.Margin = new(0, 16, 0, 0); s.Children.Add(end); return s;
  }
}
