using Microsoft.UI.Xaml;
namespace Desk;
/// <summary>Sons: motor (Mixer, Player), dados (Model), ondas (Waves), botões (Pad), bloco (SoundsBlock) e página (SoundsPage).</summary>
public class SoundsModule : DeskModule {
  public override IEnumerable<Block> Blocks => [new SoundsBlock()]; public override IEnumerable<SettingsPage> Pages => [new SoundsPage()];
  public override void Start() {
    Directory.CreateDirectory(Paths.Sounds); SoundStore.Load(); Trash.Register("sound", SoundStore.Restore, p => { if (System.Text.Json.JsonSerializer.Deserialize<SoundItem>(p) is { } s) Hub.OnUi(() => SoundStore.DropFile(s.File)); }); SoundStore.Sweep(DateTime.Now);
    // ajuste mudou ou uma cópia foi restaurada: relê a tabela uma vez só, mesmo com o volume sendo arrastado
    var again = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; again.Tick += (_, _) => { again.Stop(); SoundStore.Load(); }; Prefs.Changed += k => { if (k == "sounds") Hub.OnUi(() => { again.Stop(); again.Start(); SoundLock.Touch(); }); };
    Hub.Sounds = SoundPlayer.Now; SoundPlayer.Now.Start(); SoundLock.Init(); foreach (var s in SoundStore.All) SoundWaves.Get(s.File);
  }
}

/// <summary>Trava da grade. Travada, só dá para parar. Com a trava automática ligada, o Desk abre travado.</summary>
public static class SoundLock {
  static DispatcherTimer? timer; public static bool Locked { get; private set; } public static event Action? Changed; /// <summary>Recomeçou a contagem (segundos, 0 = sem trava automática).</summary>
  public static event Action<int>? Counting; public static int Seconds => Locked ? 0 : SoundPrefs.Now.AutoLockSeconds;
  public static void Init() { Locked = SoundPrefs.Now.AutoLockSeconds > 0; timer = new(); timer.Tick += (_, _) => { if (App.Main.MenuId?.StartsWith("sound") == true) { Touch(); return; } Set(true); }; }
  public static void Set(bool on) { if (Locked == on) return; Locked = on; Touch(); Changed?.Invoke(); }
  /// <summary>Alguém mexeu nos Sons: a contagem recomeça.</summary>
  public static void Touch() { if (timer == null) return; timer.Stop(); var s = Seconds; if (s > 0) { timer.Interval = TimeSpan.FromSeconds(s); timer.Start(); } Counting?.Invoke(s); }
}
