namespace Desk;
/// <summary>Tarefas, Agora (trabaia e foco), Claude (Shello) e Atalhos.</summary>
public class WorkModule : DeskModule {
  readonly Block[] blocks = [new ShelloBlock(), new FocusBlock(), new TasksBlock(), new ShortcutsBlock()];
  public override IEnumerable<Block> Blocks => blocks;
  public override IEnumerable<BarItem> BarItems => [new("focus", "Tarefa de agora", "focus", FocusBar.Build)];
  public override IEnumerable<SettingsPage> Pages => [new ShortcutsPage(), new WorkPage()];
  public override void Start() { Todos.RegisterTrash(); Shortcuts.RegisterTrash(); FocusTimer.Load(); Trabaia.Start(); Shello.Start(); Agenda.Start(); }
  public override void Stop() => Trabaia.Stop();
}
