using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Controls;
namespace Desk;

/// <summary>Ajustes → Vídeo e música: apps à esquerda, o app escolhido ao lado.</summary>
sealed class MediaPage : SettingsPage {
  public override string Area => "media"; string picked = ""; bool asking, leaving; bool open;
  static MediaPrefs P => MediaPrefs.Now; static void Edit(string m, Action<MediaPrefs> c) => Prefs.Edit("media", m, c);
  public MediaPage() { Prefs.Changed += k => { if (k == "media") Hub.OnUi(() => { if (open) Redraw(); }); }; }
  public override void Opened() { open = true; asking = false; if (picked == "") picked = P.Current().Id; } public override void Closed() => open = false;

  public override UIElement Main() {
    var p = P; var apps = p.Apps(); var s = Kit.Stack(Kit.H1("Vídeo e música"), Kit.Note("Os ligados aparecem no menu de vídeo. Desligar um libera a memória e mantém a sua conta conectada.")); var first = true;
    foreach (var a in p.Sorted()) {
      var on = apps.Contains(a); var sel = a.Id == picked; var t = Kit.Stack(Kit.Text(a.Name, 17, null, sel ? 700 : 500), Kit.Text(!on ? "Desligado" : MediaModule.Tv.IsOpen(a.Id) ? "Ligado, aberto agora" : "Ligado", 15, Theme.Mut)); t.VerticalAlignment = VerticalAlignment.Center; void Pick() { picked = a.Id; asking = false; Redraw(); }
      var name = new Btn { Height = 76, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Content = Kit.Line(14, a.Logo(44), t) }; AutomationProperties.SetName(name, a.Name); name.On(Pick); var more = Kit.Button(sel ? "Aberto ao lado" : "Opções", Pick); more.Width = 168; more.Padding = new(8, 0, 8, 0); AutomationProperties.SetName(more, "Opções do " + a.Name);
      var flip = Kit.Toggle("Ligar " + a.Name, on, v => Edit(a.Name + (v ? " ligado" : " desligado"), x => { x.Hidden.Remove(a.Id); if (!v) x.Hidden.Add(a.Id); })); if (on && apps.Count == 1) { flip.IsEnabled = false; flip.Opacity = .4; }
      s.Children.Add(new Border { MinHeight = 80, BorderBrush = Theme.Edge, BorderThickness = new(0, first ? 0 : 1, 0, 0), Child = Kit.Cols("*,auto,auto", 12, name, more, flip) }); first = false;
    }
    if (apps.Count == 1) s.Children.Add(Gap(Kit.Text("Pelo menos um fica ligado.", 15, Theme.Mut)));
    s.Children.Add(Kit.H2("Ao abrir o Desk")); s.Children.Add(Kit.Tiles(3, 10, new[] { ("", "O último usado") }.Concat(apps.Select(a => (a.Id, a.Name))).Select(x => (UIElement)Kit.Chip(x.Item2, (apps.Any(a => a.Id == p.Start) ? p.Start : "") == x.Item1, () => { if (P.Start != x.Item1) Edit(x.Item1 == "" ? "Abre no último usado" : "Abre no " + x.Item2, y => y.Start = x.Item1); }, null, true)).ToArray()));
    s.Children.Add(Kit.H2("Na tela"));
    s.Children.Add(Kit.Row("O fundo acompanha a capa", "No visual Ambiente, enquanto algo toca", true, Kit.Toggle("O fundo acompanha a capa", p.Backdrop, v => Edit(v ? "O fundo acompanha a capa" : "Fundo fixo", x => x.Backdrop = v))));
    s.Children.Add(Kit.Row("Só o vídeo no Cinema e no bloco pequeno", "No YouTube, Twitch e Netflix", Kit.Toggle("Só o vídeo no Cinema e no bloco pequeno", p.Fill, v => Edit(v ? "Só o vídeo no Cinema" : "Página inteira no Cinema", x => x.Fill = v))));
    s.Children.Add(Kit.Row("Controles sempre à vista", "Numa faixa ao lado do vídeo. Desligado, ficam no botão do app, na barra", Kit.Toggle("Controles sempre à vista", p.Fixed, v => Edit(v ? "Controles sempre à vista" : "Controles ficam na barra", x => x.Fixed = v))));
    if (p.Fixed) { s.Children.Add(Gap(Kit.Text("Lugar dos controles", 17, null, 500), 14)); s.Children.Add(Gap(Kit.Seg([("left", "Esquerda"), ("right", "Direita"), ("top", "Em cima"), ("bottom", "Embaixo")], p.Side, v => Edit("Controles mudaram de lugar", x => x.Side = v), true))); }
    s.Children.Add(Gap(Kit.Text("App fora da tela e sem tocar fecha", 17, null, 500), 22)); s.Children.Add(Gap(Kit.Seg([(0, "Na hora"), (5, "Em 5 min"), (15, "Em 15 min"), (30, "Em 30 min")], p.ParkMinutes, v => Edit(v == 0 ? "Fecha ao trocar de app" : $"Fecha depois de {v} min", x => x.ParkMinutes = v), true))); s.Children.Add(Gap(Kit.Text("Ele reabre na mesma página. Até dois ficam guardados.", 15, Theme.Mut)));
    s.Children.Add(Kit.H2("Ao mudar de cena")); first = true;
    foreach (var c in Scenes.All) { s.Children.Add(Kit.Row(c.Name, null, first, Kit.Seg([(false, "Segue tocando"), (true, "Pausa")], c.Sound.PauseMedia, v => Scenes.Edit(c.Id, $"{c.Name}: {(v ? "pausa" : "segue tocando")}", x => x.Sound.PauseMedia = v)))); first = false; }
    s.Children.Add(Kit.Row("Voltar a tocar ao sair", "Se foi a cena que pausou", Kit.Toggle("Voltar a tocar ao sair", p.Resume, v => Edit(v ? "Volta a tocar ao sair da cena" : "Continua pausado ao sair", x => x.Resume = v))));
    s.Children.Add(Kit.Row("Cena sem o bloco de vídeo", null, Kit.Seg([("play", "Segue tocando"), ("pause", "Pausa")], p.WhenHidden, v => Edit("Cena sem vídeo: " + (v == "play" ? "segue tocando" : "pausa"), x => x.WhenHidden = v)))); return s;
  }
  static FrameworkElement Gap(FrameworkElement e, double top = 10) { e.Margin = new(0, top, 0, 0); return e; }

  public override UIElement Side() {
    var p = P; var a = MediaApp.Find(picked) ?? p.Current(); var tv = MediaModule.Tv; var on = p.Apps().Contains(a); var s = Kit.Stack(Kit.H2(a.Name, true));
    s.Children.Add(Kit.Volume("Volume", null, p.Volume(a.Id), v => tv.SetVolume(a.Id, v), v => MediaPrefs.Quiet(x => x.Volumes[a.Id] = v)));
    if (on && a.Id != p.Current().Id) s.Children.Add(Kit.Row("Na tela", "Outro app está aberto agora", Kit.Button("Abrir este", () => tv.Switch(a.Id))));
    if (tv.IsOpen(a.Id)) { s.Children.Add(Kit.Row("Página", "Se travar ou ficar em branco", Kit.Button("Recarregar", () => { tv.Reload(a.Id); Toast.Show(a.Name + " recarregado"); }), Kit.Button("Ir ao início", () => { tv.Home(a.Id); Toast.Show(a.Name + " no início"); }))); s.Children.Add(Kit.Row("Memória", "Para o som e fecha a página", Kit.Button("Fechar agora", () => { tv.PowerOff(a.Id); Toast.Show(a.Name + " fechado"); Redraw(); }))); }
    s.Children.Add(leaving ? Kit.Row("Saindo da conta", null) : asking ? Kit.Row($"Sair da conta de {a.Name}?", "Será preciso entrar de novo. Não dá para desfazer.", Kit.Button("Cancelar", () => { asking = false; Redraw(); }), Kit.Button("Sair", () => Hub.Run("Vídeo e música", async () => { asking = false; leaving = true; Redraw(); var ok = false; try { ok = await tv.SignOut(a.Id); } finally { leaving = false; if (open) Redraw(); } if (ok) Toast.Show($"Você saiu do {a.Name}"); }), "bad")) : Kit.Row("Conta", "Fica conectada neste computador", Kit.Button("Sair da conta", () => { asking = true; Redraw(); }, "bad")));
    var order = p.Sorted().Select(x => x.Id).ToList(); var i = order.IndexOf(a.Id); Btn Move(string icon, string name, int d) { var b = Kit.IconButton(icon, name, () => Edit("Ordem mudou", x => { var l = x.Sorted().Select(y => y.Id).ToList(); (l[i], l[i + d]) = (l[i + d], l[i]); x.Order = l; })); if (i + d < 0 || i + d >= order.Count) { b.IsEnabled = false; b.Opacity = .4; } return b; }
    s.Children.Add(Kit.Row("Ordem no menu", $"{i + 1}º de {order.Count}", Move("up", "Subir", -1), Move("down", "Descer", 1)));
    if (a.Id == "spotify") s.Children.Add(Kit.Row("Spotify do computador", "O programa instalado no Windows", Kit.Button("Abrir", MediaModule.OpenSpotify))); return s;
  }
}
