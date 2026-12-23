using System.Diagnostics; using System.Runtime.InteropServices; using Microsoft.UI.Dispatching; using Microsoft.UI.Xaml;
namespace Desk;

/// <summary>Entrada do app. Com --vigia, o processo não abre janela: só espera o Desk e o reabre se ele cair.</summary>
public static class Program {
  [STAThread] static void Main(string[] args) {
    if (args.Length >= 2 && args[0] == "--vigia" && int.TryParse(args[1], out var pid)) { Reopener.Watch(pid, args.Skip(2)); return; }
    WinRT.ComWrappersSupport.InitializeComWrappers(); Application.Start(p => { SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread())); new App(); });
  }
}

/// <summary>Reabre o Desk depois de uma queda. O recurso do Windows para isso (RegisterApplicationRestart) não reabriu no teste.</summary>
static class Reopener {
  /// <summary>Cair antes disso é defeito que se repete: reabrir viraria laço.</summary>
  const int MinSeconds = 60;
  public static void Start() { try {
    var i = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true }; i.ArgumentList.Add("--vigia"); i.ArgumentList.Add(Environment.ProcessId.ToString()); if (Hub.Testing) { i.ArgumentList.Add("--roteiro"); i.ArgumentList.Add("esperar:3000;foto:voltou"); } Process.Start(i)?.Dispose();
  } catch (Exception e) { Log.Error("Início", "O vigia de queda não abriu", e); } }
  public static void Watch(int pid, IEnumerable<string> more) {
    var h = OpenProcess(0x00100000 | 0x1000, false, pid); if (h == 0) return; var since = Environment.TickCount64; SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1); WaitForSingleObject(h, uint.MaxValue);
    if (!GetExitCodeProcess(h, out var code) || !Crashed(code) || Environment.TickCount64 - since < MinSeconds * 1000) return;
    var i = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }; i.ArgumentList.Add("--voltou"); foreach (var x in more) i.ArgumentList.Add(x); Process.Start(i)?.Dispose();
  }
  /// <summary>Queda termina com código de erro do Windows ou do .NET (0x8…, 0xC…, 0xE…). Fechar dá 0, o Gerenciador de Tarefas dá 1, e 0xC000013A é logoff.</summary>
  public static bool Crashed(uint code) => code >= 0x80000000 && code is not (0xC000013A or 0xFFFFFFFF);
  [DllImport("kernel32.dll")] static extern nint OpenProcess(uint access, bool inherit, int pid);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint h, uint ms);
  [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(nint h, out uint code);
  [DllImport("kernel32.dll")] static extern nint GetCurrentProcess();
  [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(nint h, nint min, nint max);
}
