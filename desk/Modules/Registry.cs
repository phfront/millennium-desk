using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Controls;
namespace Desk;
/// <summary>Lista única dos módulos. A ordem é a de início.</summary>
public static class Modules {
  public static readonly DeskModule[] All = [new AudioModule(), new SoundsModule(), new MediaModule(), new InfoModule(), new WorkModule(), new ShellModule()];
  static List<Block>? blocks; public static IReadOnlyList<Block> Blocks => blocks ??= All.SelectMany(m => m.Blocks).ToList();
  static List<BarItem>? items; public static IReadOnlyList<BarItem> BarItems => items ??= All.SelectMany(m => m.BarItems).ToList();
  static List<SettingsPage>? pages; public static SettingsPage Page(string area) => (pages ??= All.SelectMany(m => m.Pages).ToList()).FirstOrDefault(p => p.Area == area) ?? new Soon(area);
  public static Block? Block(string id) => Blocks.FirstOrDefault(b => b.Id == id); public static BarItem? BarItem(string id) => BarItems.FirstOrDefault(b => b.Id == id);
  class Soon(string a) : SettingsPage { public override string Area => a; public override UIElement Main() => Kit.Note("Esta área ainda não foi construída."); }
}
