using System.Runtime.InteropServices; using Microsoft.UI.Dispatching; using Microsoft.UI.Xaml;
namespace Desk;
public partial class App : Application {
  static Mutex? single; static readonly EventWaitHandle wake = new(false, EventResetMode.AutoReset, @"Local\MillenniumDesk2.Wake" + (Hub.Testing ? "." + Environment.ProcessId : ""));
  [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(nint h, string text, string title, uint type);
  public static MainWindow Main { get; private set; } = null!;
  public App() { InitializeComponent(); UnhandledException += (_, e) => { Log.Error("App", "Erro inesperado", e.Exception); e.Handled = true; }; AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Info("FATAL " + e.ExceptionObject); TaskScheduler.UnobservedTaskException += (_, e) => { Log.Error("App", "Tarefa solta falhou", e.Exception); e.SetObserved(); }; }
  protected override void OnLaunched(LaunchActivatedEventArgs a) {
    try { Launch(); } catch (Exception e) { Log.Error("Início", "O Desk não abriu", e); if (!Hub.Testing) MessageBoxW(0, "O Desk não abriu. Nada foi apagado; abra de novo para tentar.\n\n" + e.Message, "Millennium Desk", 0x10); Environment.Exit(1); }
  }
  static void Launch() {
    Hub.Ui = DispatcherQueue.GetForCurrentThread(); var args = Environment.GetCommandLineArgs();
    var test = args.SkipWhile(x => x != "--roteiro").Skip(1).FirstOrDefault(); if (test != null && !Hub.Testing) Environment.Exit(2); // roteiro só com pasta de teste
    if (!Hub.Testing) {
      var mine = false; for (int i = 0; i < (args.Contains("--reiniciar") || args.Contains("--voltou") ? 40 : 1) && !mine; i++) { if (i > 0) Thread.Sleep(250); single?.Dispose(); single = new Mutex(true, @"Local\MillenniumDesk2", out mine); }
      if (!mine) { AllowSetForegroundWindow(-1); wake.Set(); Environment.Exit(0); }
    }
    var fresh = Importer.CopyFiles(); Db.Open(); Importer.Convert(); Backup.Daily();
    Scenes.Load(); Theme.Apply(Prefs.Get<LookPrefs>("look").Skin, Scenes.Current.Id);
    foreach (var m in Modules.All) try { m.Start(); } catch (Exception e) { Log.Error("Início", $"{m.GetType().Name} não iniciou", e); }
    try { Trash.Purge(); } catch (Exception e) { Log.Error("Excluídos", "A limpeza falhou", e); }
    Main = new MainWindow(fresh, test); Watchdog.Start(); if (!Hub.Testing) Startup.Refresh(); if (!Hub.Testing || args.Contains("--vigiado")) Reopener.Start(); Hub.Every(3600, Backup.Daily);
    if (args.Contains("--voltou")) { Log.Error("App", "O Desk caiu e foi aberto de novo"); Pulse.Set("crash", new(70, "O Desk caiu e voltou", "O detalhe está em Ajustes, Sistema", "Ver", () => { Pulse.Set("crash", null); Main.OpenSettings("system"); }, () => Pulse.Set("crash", null))); }
    new Thread(() => { while (wake.WaitOne()) Hub.OnUi(Main.BringUp); }) { IsBackground = true }.Start();
  }
  /// <summary>Fecha e abre de novo (depois de restaurar uma cópia).</summary>
  public static void Restart() { if (Hub.Simulated("reiniciar o Desk")) return; System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--reiniciar") { UseShellExecute = false })?.Dispose(); Quit(); }
  public static void Quit() { foreach (var m in Modules.All) try { m.Stop(); } catch (Exception e) { Log.Error("Saída", m.GetType().Name, e); } Environment.Exit(0); }
}
/// <summary>Aparência e janela (chave "look").</summary>
public class LookPrefs {
  public string Skin { get; set; } = "ambiente";
  /// <summary>"bottom" | "left" | "right"</summary>
  public string Bar { get; set; } = "bottom";
  public List<string> Items { get; set; } = ["media", "focus", "volume"];
  /// <summary>Minutos sem toque até virar relógio; 0 desliga.</summary>
  public int RestMinutes { get; set; } = 15;
  /// <summary>Nome do monitor (\\.\DISPLAYn); vazio escolhe o que fica abaixo do principal.</summary>
  public string Monitor { get; set; } = "";
  public bool Fullscreen { get; set; } = true;
}
