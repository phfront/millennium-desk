using System.Text.Json; using System.Text.Json.Nodes; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Controls;
namespace Desk;

/// <summary>Cenas: o que cada uma mostra e o que faz com o som ao entrar. Olhar uma cena aqui não mexe no som.</summary>
class ScenesPage : SettingsPage {
  static readonly string[] Icons = ["sun", "headset", "target", "film", "speaker", "music", "moon", "home", "chat", "bolt", "star", "spark"];
  public override string Area => "scenes"; public override bool HideScenePicker => true;
  static Scene C => Scenes.Current;
  internal static void Register() => Trash.Register("scene", p => { var s = JsonSerializer.Deserialize<Scene>(p, Prefs.Json)!; var l = Scenes.All.ToList(); if (l.All(x => x.Id != s.Id)) l.Add(s); Prefs.Set("scenes", l); });
  public override void Opened() => Hub.Audio.Changed += OnAudio;
  public override void Closed() => Hub.Audio.Changed -= OnAudio;
  string seen = "";
  // Só redesenha quando a lista de aparelhos ou apps muda; mudança de volume não interessa aqui.
  void OnAudio() => Hub.OnUi(() => { var k = string.Join("|", Hub.Audio.Outputs.Select(o => o.Id).Concat(Hub.Audio.Apps.Select(a => a.Key))); if (k == seen) return; seen = k; Redraw(); });
  static void Edit(string msg, Action<Scene> f) => Scenes.Edit(C.Id, msg, f);
  static void Sound(string msg, Action<SceneSound> f) => Edit(msg, s => f(s.Sound));

  public override UIElement Main() {
    var c = C; var s = c.Sound; var tabs = Scenes.All.Select(x => (UIElement)Kit.Chip(x.Name, x.Id == c.Id, () => Scenes.Preview(x.Id), x.Icon)).ToArray();
    var outs = new List<UIElement> { Device("Não mexer", null, s.Output == null, () => Sound("A saída não muda mais", x => x.Output = null)) };
    foreach (var o in Hub.Audio.Outputs) outs.Add(Device(o.Name, null, s.Output != null && Same(s.Output, o), () => Sound($"{c.Name} usa {o.Name}", x => x.Output = new() { Id = o.Id, Name = o.Name })));
    if (s.Output != null && !Hub.Audio.Outputs.Any(o => Same(s.Output, o))) outs.Add(Device(s.Output.Name, "desligado", true, () => { }));
    return Kit.Stack(Kit.H1("Cenas"), Kit.Tiles(3, 12, tabs),
      Kit.H2("Quando eu entrar em " + c.Name), Kit.Text("Ouvir em", 17, null, 500), Gap(10), Kit.Tiles(2, 12, outs.ToArray()), Gap(14),
      Kit.Row("Minha voz", "Se você estiver mudo, continua mudo", Kit.Seg([("", "Não mexer"), ("cable", "Pelo cabo"), ("direct", "Direto")], s.Voice, v => Sound("Voz da cena mudou", x => x.Voice = v))),
      Kit.Row("Não perturbe", null, Kit.Seg([("", "Não mexer"), ("on", "Liga"), ("off", "Desliga")], s.Dnd, v => Sound("Não perturbe da cena mudou", x => x.Dnd = v))),
      Kit.Row("Vídeo e música", null, Kit.Seg([(false, "Segue tocando"), (true, "Pausa")], s.PauseMedia, v => Sound(v ? "A cena pausa a mídia" : "A mídia segue tocando", x => x.PauseMedia = v))),
      Kit.H2("Reunião automática"), Kit.Row("Quando um app de chamada abrir o microfone", null, true, Kit.Seg([("nothing", "Nada"), ("suggest", "Sugerir"), ("enter", "Entrar")], Meeting, v => { var old = Prefs.Get("audio", new JsonObject()); var now = Prefs.Get("audio", new JsonObject()); now["meeting"] = v; Prefs.Set("audio", now); Redraw(); Toast.Show("Reunião automática mudou", () => { Prefs.Set("audio", old); Redraw(); }); })),
      Gap(24), Kit.Line(12, Kit.Button("Arrumar os blocos", () => App.Main.OpenArrange(), "main", "blocks"), New()));
  }
  static Btn New() { var b = Kit.Button("Nova cena", () => { var n = "Cena nova"; for (int i = 2; Scenes.All.Any(x => x.Name == n); i++) n = "Cena nova " + i; var s = Scenes.Add(n); Scenes.Preview(s.Id); Toast.Show(n + " criada", () => { Scenes.Remove(s.Id); }); }, "", "plus"); b.IsEnabled = Scenes.All.Count < 8; return b; }
  static string Meeting => (string?)Prefs.Get("audio", new JsonObject())["meeting"] ?? "suggest";
  static bool Same(DeviceRef a, DeviceRef b) => a.Id != "" ? a.Id == b.Id : a.Name == b.Name;
  /// <summary>"Headset (INZONE Buds - Chat)" vira nome forte e aparelho embaixo.</summary>
  static Btn Device(string name, string? state, bool on, Action a) { var i = name.IndexOf('('); var top = i > 0 && name.EndsWith(')') ? name[(i + 1)..^1] : name; var sub = i > 0 ? name[..i].Trim() : ""; if (state != null) sub = sub == "" ? state : sub + ", " + state; var b = Kit.Chip(name, on, a); b.Height = 72; var k = on ? Theme.SelInk : Theme.Mut; var t = Kit.Stack(Kit.Text(top, 17, k, on ? 600 : 500)); if (sub != "") t.Children.Add(Kit.Text(sub, 15, k)); b.Content = t; return b; }
  static Border Gap(double h) => new() { Height = h };

  public override UIElement Side() {
    var c = C; var s = c.Sound; var i = Scenes.All.ToList().FindIndex(x => x.Id == c.Id);
    var left = Kit.IconButton("left", "Mover para antes", () => Move(-1)); left.IsEnabled = i > 0; var right = Kit.IconButton("right", "Mover para depois", () => Move(1)); right.IsEnabled = i < Scenes.All.Count - 1;
    var p = Kit.Stack(Kit.H2(c.Name, true), Kit.Cols("*,auto,auto", 12, Kit.Input("Nome da cena", c.Name, v => Edit("Nome da cena mudou", x => x.Name = v), "", 40), left, right), Gap(12),
      Kit.Tiles(6, 8, Icons.Select(n => { var b = Kit.IconButton(n, "Ícone " + n, () => Edit("Ícone da cena mudou", x => x.Icon = n)); b.Width = double.NaN; b.HorizontalAlignment = HorizontalAlignment.Stretch; if (n == c.Icon) { b.Background = Theme.Sel; b.Content = Kit.Icon(n, 26, Theme.SelInk); } return (UIElement)b; }).ToArray()), Gap(8),
      Kit.Row("Ajustar os volumes ao entrar", null, true, Kit.Toggle("Ajustar os volumes ao entrar", s.SetVolumes, v => Sound(v ? "A cena ajusta os volumes" : "A cena não mexe nos volumes", x => x.SetVolumes = v))));
    void Vol(string n, double v, Action<SceneSound, double> f) => p.Children.Add(Kit.Volume(n, null, v, _ => { }, x => Sound($"{n} em {x * 100:0}", q => f(q, x))));
    if (s.SetVolumes) { Vol("Saída", s.OutputVolume, (q, v) => q.OutputVolume = v); Vol("Microfone", s.MicVolume, (q, v) => q.MicVolume = v); Vol("Sons na reunião", s.SoundsVolume, (q, v) => q.SoundsVolume = v); Vol("Sons no fone", s.MonitorVolume, (q, v) => q.MonitorVolume = v); }
    var apps = Hub.Audio.Apps.Concat(s.Apps).GroupBy(a => a.Key).Select(g => g.First()).ToList(); if (apps.Count > 0) p.Children.Add(Kit.H2("Volume de cada app"));
    foreach (var a in apps) { var on = s.Apps.FirstOrDefault(x => x.Key == a.Key); p.Children.Add(Kit.Row(a.Name, on == null ? "Não mexer" : null, Kit.Toggle("Ajustar " + a.Name, on != null, v => Sound($"{a.Name} mudou na cena", x => { x.Apps.RemoveAll(q => q.Key == a.Key); if (v) x.Apps.Add(new() { Key = a.Key, Name = a.Name, Volume = a.Volume }); })))); if (on != null) p.Children.Add(Kit.Volume(a.Name, null, on.Volume, _ => { }, v => Sound($"{a.Name} em {v * 100:0}", x => x.Apps.First(q => q.Key == a.Key).Volume = v))); }
    p.Children.Add(Gap(18)); var end = Kit.Line(12, Kit.Button("Entrar agora", () => { var id = c.Id; App.Main.CloseSettings(); Scenes.Go(id); }, "main"), Kit.Button("Copiar o som de agora", () => { var now = Hub.Audio.Snapshot(); Sound("Som de agora copiado para a cena", x => { x.Output = now.Output; x.Voice = now.Voice; x.Dnd = now.Dnd; x.SetVolumes = true; x.OutputVolume = now.OutputVolume; x.MicVolume = now.MicVolume; x.SoundsVolume = now.SoundsVolume; x.MonitorVolume = now.MonitorVolume; x.Apps = now.Apps; }); }));
    if (c.Id is not ("reuniao" or "cinema") && Scenes.All.Count > 1) end.Children.Add(Kit.Button("Excluir", () => Trash.Delete("scene", c.Name, JsonSerializer.Serialize(c, Prefs.Json), () => Scenes.Remove(c.Id)), "bad")); p.Children.Add(end); return p;
  }
  static void Move(int d) { var id = C.Id; Prefs.Edit<List<Scene>>("scenes", "Ordem das cenas mudou", l => { var i = l.FindIndex(x => x.Id == id); if (i < 0 || i + d < 0 || i + d >= l.Count) return; (l[i], l[i + d]) = (l[i + d], l[i]); }); }
}
