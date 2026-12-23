using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation;
namespace Desk;

/// <summary>Som do computador e a voz do Pedro: bloco, item da barra, página, cenas, atalhos e detecção de reunião.</summary>
public class AudioModule : DeskModule {
  public override IEnumerable<Block> Blocks => [new VoiceBlock()]; public override IEnumerable<SettingsPage> Pages => [new AudioPage()];
  public override IEnumerable<BarItem> BarItems => [new("volume", "Volume", "voice", Item)];
  public override void Start() { Hub.Voice = AudioEngine.I; Hub.Audio = AudioEngine.I; AudioEngine.I.Start(); Hotkeys.Start(); }
  public override void Stop() { Hotkeys.Stop(); AudioEngine.I.Stop(); }
  static FrameworkElement Item(bool vertical) {
    var a = AudioEngine.I; void Open() => App.Main.OpenMenu("volume", "Volumes", Pieces.Drawer); var f = new Fader("Volume da saída", a.Set.Out?.Volume ?? 0) { Width = vertical ? 132 : 150 }; var hold = DateTime.MinValue; f.Committed += _ => hold = DateTime.Now.AddMilliseconds(600);
    var n = Kit.Text("", 20, null, 500); var b = vertical ? new Btn { Height = 56, HorizontalAlignment = HorizontalAlignment.Stretch, Content = Kit.Line(10, Kit.Icon("speaker"), n) } : Kit.IconButton("speaker", "Volumes", () => { }, 60, false); AutomationProperties.SetName(b, "Todos os volumes"); b.On(Open);
    var icon = b.Content; void Rest() { if (!vertical) b.Content = icon; } f.Committed += _ => Rest(); f.Changed += v => { n.Text = $"{v * 100:0}"; if (!vertical) b.Content = Kit.Text(n.Text, 22, null, 600); if (a.Set.Out is { } o) a.SetVolume(o.Id, v); };
    var box = vertical ? Kit.Stack(b, f) : Kit.Line(4, b, f); return Pieces.Bind(box, () => { var o = a.Set.Out; f.Opacity = o == null || o.Muted ? .45 : 1; if (f.Dragging || DateTime.Now < hold) return; f.Value = o?.Volume ?? 0; n.Text = o == null ? "" : o.Muted ? "mudo" : $"{o.Volume * 100:0}"; });
  }
}
