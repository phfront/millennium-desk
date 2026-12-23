using System.Runtime.InteropServices; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Automation; using Microsoft.UI.Xaml.Automation.Peers; using Microsoft.UI.Xaml.Controls; using Microsoft.UI.Xaml.Media; using Windows.Graphics.Capture; using Windows.Graphics.DirectX; using Windows.Graphics.DirectX.Direct3D11; using Windows.Graphics.Imaging;
namespace Desk;

/// <summary>
/// Roteiro de teste: MillenniumDesk.exe --roteiro "cena:reuniao;foto:reuniao;ajustes:sounds;clicar:Adicionar sons;foto:sons".
/// A janela abre atrás das outras, sem foco, e sai no fim. Passos: cena, ajustes, painel, clicar, segurar (id do bloco), escrever (Campo=texto),
/// arrumar, soltar (bloco,alvo,zona), puxar (divisa,fração), descanso, tema, barra, espera (ms), rolar (px, nos Ajustes), inicio (primeira abertura), travar (ms com a tela parada, para o vigia), cheia (tela cheia real, atrás das outras), foto (nome), checar, ler (texto que tem de estar na tela), prefs (chave).
/// Saída em DESK_DATA\teste.log e DESK_DATA\nome.png.
/// </summary>
public static class TestDriver {
  static readonly string LogFile = Path.Combine(Paths.Data, "teste.log"); static void Say(string s) => File.AppendAllText(LogFile, s + "\n");
  public static async void Run(MainWindow w, string script) {
    try { File.Delete(LogFile); await Task.Delay(1200);
      foreach (var step in script.Split(';', StringSplitOptions.RemoveEmptyEntries)) { var i = step.IndexOf(':'); var op = (i < 0 ? step : step[..i]).Trim(); var x = i < 0 ? "" : step[(i + 1)..]; try { await Step(w, op, x); } catch (Exception e) { Say($"FALHA {step}: {e}"); } }
    } catch (Exception e) { Say("FALHA " + e); } foreach (var l in Log.Recent.Reverse()) Say($"LOG [{l.Area}] {l.Message} {l.Detail}"); Say("FIM"); App.Quit();
  }
  static async Task Step(MainWindow w, string op, string x) {
    switch (op) {
      case "cena": Scenes.Go(x); await Task.Delay(800); break; case "ajustes": w.OpenSettings(x); await Task.Delay(800); break; case "painel": w.CloseSettings(); await Task.Delay(800); break; case "arrumar": w.OpenArrange(); await Task.Delay(400); break; case "descanso": w.Rest(); await Task.Delay(500); break;
      case "soltar": { var p = x.Split(','); Find<ArrangeView>(w.Root).First().Drop(p[0], p[1], p[2]); await Task.Delay(200); break; }
      case "tema": Prefs.Edit<LookPrefs>("look", "", l => l.Skin = x); await Task.Delay(500); break; case "barra": Prefs.Edit<LookPrefs>("look", "", l => l.Bar = x); await Task.Delay(800); break; case "espera": await Task.Delay(int.Parse(x)); break;
      case "puxar": { var p = x.Split(','); Find<ArrangeView>(w.Root).First().TestPull(int.Parse(p[0]), double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)); await Task.Delay(200); break; }
      case "mouse": ShelloBlock.Page.TestHover(); await Task.Delay(600); break;
      case "volume": { var p = x.Split(','); var f = Find<Fader>(w.Root).First(f => Seen(f) && AutomationProperties.GetName(f) == "Volume da saída"); var a = f.Value; f.Test(double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)); Say($"volume {a:0.00} -> {f.Value:0.00}"); await Task.Delay(300); break; }
      case "cair": Environment.FailFast("teste de queda"); break;
      case "esperar": await Task.Delay(int.Parse(x)); break;
      case "travar": Thread.Sleep(int.Parse(x)); break; case "inicio": new FirstRun(w).Open(); await Task.Delay(500); break; case "cheia": w.TestFullscreen(); await Task.Delay(700); break;
      case "rolar": foreach (var v in Find<ScrollViewer>(w.Settings).Where(Seen)) v.ChangeView(null, double.Parse(x), null, true); await Task.Delay(300); break;
      case "segurar": w.BlockMenu(Modules.Block(x)!); await Task.Delay(400); break; case "prefs": Say($"prefs {x} = " + Db.Scalar<string>("SELECT json FROM prefs WHERE key=$1", x)); break; case "foto": await Shot(w, x); break; case "checar": Check(w, x); break;
      case "clicar": { DependencyObject where = w.InSettings && !Find<ArrangeView>(w.Root).Any() && x != "Desfazer" ? w.Settings : w.Root; var b = Find<Btn>(where).Where(Seen).Reverse().FirstOrDefault(b => string.Equals(Name(b), x, StringComparison.OrdinalIgnoreCase)) ?? Find<Btn>(where).Where(Seen).Reverse().FirstOrDefault(b => Name(b).Contains(x, StringComparison.OrdinalIgnoreCase)); if (b == null) { Say("NAO ACHEI " + x); break; } if (!b.IsEnabled) { Say("DESLIGADO " + x); break; } Say("cliquei " + Name(b)); new ButtonAutomationPeer(b).Invoke(); await Task.Delay(350); break; }
      case "escrever": { var p = x.Split('=', 2); var t = Find<TextBox>(w.Root).Where(Seen).FirstOrDefault(t => AutomationProperties.GetName(t).Contains(p[0], StringComparison.OrdinalIgnoreCase)); if (t == null) { Say("NAO ACHEI CAMPO " + p[0]); break; } t.Focus(FocusState.Programmatic); t.Text = p[1]; await Task.Delay(150); Find<Btn>(w.Root).First(Seen).Focus(FocusState.Programmatic); await Task.Delay(400); break; }
      case "ler": Say((Find<TextBlock>(w.Root).Where(Seen).Any(t => t.Text.Contains(x, StringComparison.OrdinalIgnoreCase)) ? "LI " : "NAO LI ") + x); break; default: Say("PASSO DESCONHECIDO " + op); break;
    }
  }
  static string Name(FrameworkElement b) { var n = AutomationProperties.GetName(b); return n != "" ? n : string.Join(" ", Find<TextBlock>(b).Select(t => t.Text)); }
  static bool Seen(FrameworkElement e) { for (DependencyObject? d = e; d != null; d = VisualTreeHelper.GetParent(d)) if (d is UIElement { Visibility: Visibility.Collapsed }) return false; return e.ActualWidth > 0; }
  public static IEnumerable<T> Find<T>(DependencyObject r) where T : DependencyObject { for (int i = 0, n = VisualTreeHelper.GetChildrenCount(r); i < n; i++) { var c = VisualTreeHelper.GetChild(r, i); if (c is T t) yield return t; foreach (var s in Find<T>(c)) yield return s; } }
  /// <summary>Alvos menores que 56 px, letra menor que 15 px e texto cortado.</summary>
  static void Check(MainWindow w, string label) {
    var o = new SortedSet<string>(); DependencyObject root = w.InSettings ? w.Settings : w.Root;
    foreach (var b in Find<Btn>(root).Where(Seen)) if (b.ActualWidth < 55.5 || b.ActualHeight < 55.5) o.Add($"alvo {b.ActualWidth:0}x{b.ActualHeight:0} {Name(b)}");
    foreach (var b in Find<Btn>(root).Cast<UIElement>().Concat(Find<Fader>(root))) if (!Kit.HasCursor(b)) o.Add("sem cursor " + Name((FrameworkElement)b));
    foreach (var t in Find<TextBlock>(root).Where(Seen)) { if (t.Text == "") continue; if (t.FontSize < 15) o.Add($"letra {t.FontSize} {t.Text}"); if (t.IsTextTrimmed) o.Add("cortado: " + t.Text); }
    Say($"checar {label}: " + (o.Count == 0 ? "ok" : string.Join(" | ", o)));
  }
  static async Task Shot(MainWindow w, string name) {
    using var dev = Device(); var it = GraphicsCaptureItem.TryCreateFromWindowId(new((ulong)w.Handle)); using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(dev, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, it.Size); using var ses = pool.CreateCaptureSession(it); var got = new TaskCompletionSource<Direct3D11CaptureFrame>(); int n = 0;
    pool.FrameArrived += (s, _) => { var f = s.TryGetNextFrame(); if (f != null && (++n >= 1) && !got.TrySetResult(f)) f.Dispose(); }; ses.StartCapture(); if (await Task.WhenAny(got.Task, Task.Delay(3000)) != got.Task) { Say("FOTO SEM QUADRO " + name); return; } using var fr = got.Task.Result; using var bmp = await SoftwareBitmap.CreateCopyFromSurfaceAsync(fr.Surface, BitmapAlphaMode.Ignore);
    using var file = File.Create(Path.Combine(Paths.Data, name + ".png")); var enc = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, file.AsRandomAccessStream()); enc.SetSoftwareBitmap(bmp); await enc.FlushAsync(); Say("foto " + name);
  }
  [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(nint a, int t, nint s, uint f, nint l, uint n, uint v, out nint d, nint fl, nint c); [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(nint d, out nint g);
  static IDirect3DDevice Device() { Marshal.ThrowExceptionForHR(D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out var d, 0, 0)); var id = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"); Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d, in id, out var x)); Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(x, out var i)); return WinRT.MarshalInterface<IDirect3DDevice>.FromAbi(i); }
}
