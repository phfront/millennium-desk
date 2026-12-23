using Microsoft.UI.Dispatching; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Media.Imaging;
namespace Desk;

/// <summary>Pontos de encontro entre módulos. Cada serviço é trocado pelo módulo dono em Start().</summary>
public static class Hub {
  public static DispatcherQueue Ui = null!;
  public static IVoice Voice = new NoVoice();
  public static IMedia Media = new NoMedia();
  public static ISounds Sounds = new NoSounds();
  public static IAudio Audio = new NoAudio();
  /// <summary>Rodando com DESK_DATA (teste): nada pode mudar o computador de verdade. Use Simulated antes de cada efeito externo.</summary>
  public static readonly bool Testing = Environment.GetEnvironmentVariable("DESK_DATA") != null;
  /// <summary>Em teste, registra o que faria e devolve true: if (Hub.Simulated("volume do Chrome = 40%")) return;</summary>
  public static bool Simulated(string what) { if (Testing) Log.Info("SIMULADO " + what); return Testing; }
  /// <summary>Roda na thread da tela (na hora, se já estiver nela). Exceção vai para o Log.</summary>
  public static void OnUi(Action a) { void Run() { try { a(); } catch (Exception e) { Log.Error("Tela", "Falha ao atualizar a tela", e); } } if (Ui.HasThreadAccess) Run(); else Ui.TryEnqueue(Run); }
  /// <summary>Tarefa solta com erro registrado.</summary>
  public static async void Run(string area, Func<Task> f) { try { await f(); } catch (Exception e) { Log.Error(area, e.Message, e); } }
  public static DispatcherTimer Every(double seconds, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) }; t.Tick += (_, _) => { try { a(); } catch (Exception e) { Log.Error("Relógio", e.Message, e); } }; t.Start(); return t; }
}

/// <summary>A voz do Pedro na reunião. Dono: módulo Audio. Changed sempre na thread da tela.</summary>
public interface IVoice { bool Available { get; } bool Muted { get; } event Action? Changed; void Toggle(); void SetMuted(bool muted); }
public record NowPlaying(string App, string Title, string Artist, bool Playing, BitmapImage? Cover);
/// <summary>Vídeo e música. Dono: módulo Media. Changed sempre na thread da tela.</summary>
public interface IMedia { NowPlaying? Now { get; } bool Playing { get; } event Action? Changed; void PlayPause(); void Next(); void Previous(); void Pause(); /// <summary>Pula segundos (negativo volta).</summary>
  void Skip(int seconds); double Speed { get; } void SetSpeed(double x); }
/// <summary>Sons (efeitos). Dono: módulo Sounds.</summary>
public interface ISounds { bool AnyPlaying { get; } event Action? Changed; void StopAll(); double Volume { get; } double MonitorVolume { get; } void SetVolumes(double sounds, double monitor); }
/// <summary>O que a página Cenas precisa saber do som do computador. Dono: módulo Audio.</summary>
public interface IAudio { IReadOnlyList<DeviceRef> Outputs { get; } IReadOnlyList<SceneApp> Apps { get; } /// <summary>Retrato do som de agora, para "copiar do momento".</summary>
  SceneSound Snapshot(); event Action? Changed; /// <summary>Aplica o som de uma cena já.</summary>
  void Apply(Scene scene); }
class NoAudio : IAudio { public IReadOnlyList<DeviceRef> Outputs => []; public IReadOnlyList<SceneApp> Apps => []; public SceneSound Snapshot() => new(); public event Action? Changed { add { } remove { } } public void Apply(Scene s) { } }
class NoVoice : IVoice { public bool Available => false; public bool Muted => false; public event Action? Changed { add { } remove { } } public void Toggle() { } public void SetMuted(bool m) { } }
class NoMedia : IMedia { public NowPlaying? Now => null; public bool Playing => false; public event Action? Changed { add { } remove { } } public void PlayPause() { } public void Next() { } public void Previous() { } public void Pause() { } public void Skip(int s) { } public double Speed => 1; public void SetSpeed(double x) { } }
class NoSounds : ISounds { public bool AnyPlaying => false; public event Action? Changed { add { } remove { } } public void StopAll() { } public double Volume => 1; public double MonitorVolume => .6; public void SetVolumes(double a, double b) { } }

/// <summary>Aviso da barra: aparece um por vez, o de maior prioridade. Reunião 100, máquina 60, Claude 40, tarefa 20.</summary>
public static class Pulse {
  public record Message(int Priority, string Title, string Sub = "", string? Button = null, Action? Act = null, Action? Dismiss = null);
  static readonly Dictionary<string, Message> all = new();
  public static event Action? Changed;
  /// <summary>Um aviso por origem; null limpa. Pode chamar de qualquer thread.</summary>
  public static void Set(string source, Message? m) => Hub.OnUi(() => { if (m == null ? !all.Remove(source) : all.TryGetValue(source, out var o) && o.Title == m.Title && o.Sub == m.Sub && o.Button == m.Button) return; if (m != null) all[source] = m; Changed?.Invoke(); });
  public static Message? Top => all.Values.MaxBy(m => m.Priority);
  public static int Count => all.Count;
}

/// <summary>Um bloco do painel. View é criada uma vez e vive o tempo todo; o casco só muda lugar e tamanho.</summary>
public abstract class Block {
  public abstract string Id { get; }
  public abstract string Name { get; }
  public abstract string Icon { get; }
  /// <summary>Área dos Ajustes aberta ao segurar o bloco.</summary>
  public abstract string SettingsArea { get; }
  /// <summary>true: o bloco desenha o próprio fundo (vídeo, grade de sons, clima).</summary>
  public virtual bool Bare => false;
  /// <summary>true: escondido continua carregado e tocando (vídeo).</summary>
  public virtual bool KeepAlive => false;
  /// <summary>Itens próprios do bloco no menu dele, antes de "Ajustar".</summary>
  public virtual IEnumerable<UIElement> MenuItems() => [];
  FrameworkElement? view;
  public FrameworkElement View => view ??= Create();
  protected abstract FrameworkElement Create();
  /// <summary>Tamanho novo em pixels lógicos; adapte densidade e colunas aqui. Chamado antes da animação.</summary>
  public virtual void Resize(double width, double height) { }
  /// <summary>Entrou ou saiu da cena; pare timers e medições quando escondido.</summary>
  public virtual void Shown(bool visible) { }
}
/// <summary>Item da barra. Some sozinho quando a cena já mostra o bloco CoveredBy.</summary>
public record BarItem(string Id, string Name, string? CoveredBy, Func<bool, FrameworkElement> Build);
/// <summary>Página dos Ajustes: coluna do meio (736 px úteis, sem os respiros) e detalhe ao lado (772 px úteis).</summary>
public abstract class SettingsPage {
  public abstract string Area { get; }
  public abstract UIElement Main();
  public virtual UIElement? Side() => null;
  /// <summary>Esconde o seletor de cenas sob a miniatura e dá mais altura ao detalhe.</summary>
  public virtual bool HideScenePicker => false;
  internal Action? RedrawRequested;
  /// <summary>Redesenha as duas colunas mantendo a rolagem.</summary>
  protected void Redraw() => RedrawRequested?.Invoke();
  public virtual void Opened() { }
  public virtual void Closed() { }
}
public abstract class DeskModule {
  public virtual IEnumerable<Block> Blocks => [];
  public virtual IEnumerable<BarItem> BarItems => [];
  public virtual IEnumerable<SettingsPage> Pages => [];
  /// <summary>Chamado uma vez, na thread da tela, com banco e ajustes prontos e antes da janela aparecer. Não bloqueie.</summary>
  public virtual void Start() { }
  public virtual void Stop() { }
}
