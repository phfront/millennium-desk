using System.Text.Json.Serialization;
namespace Desk;

/// <summary>Nó do arranjo: folha (Id), abas (Stack) ou divisão (Dir "v" lado a lado, "h" um sobre o outro).</summary>
public class Node {
  public string? Id { get; set; }
  public List<string>? Stack { get; set; } public string? Active { get; set; }
  public string? Dir { get; set; } public double Ratio { get; set; } = .5; public Node? A { get; set; } public Node? B { get; set; }
  public static Node Leaf(string id) => new() { Id = id };
  public static Node Tabs(params string[] ids) => new() { Stack = ids.ToList(), Active = ids[0] };
  public static Node Split(string dir, double r, Node a, Node b) => new() { Dir = dir, Ratio = r, A = a, B = b };
  [JsonIgnore] public bool IsSplit => Dir != null && A != null && B != null;
  public IEnumerable<string> Ids() => IsSplit ? A!.Ids().Concat(B!.Ids()) : Stack ?? (Id != null ? [Id] : []);
  public Node Clone() => new() { Id = Id, Stack = Stack?.ToList(), Active = Active, Dir = Dir, Ratio = Ratio, A = A?.Clone(), B = B?.Clone() };
}
public class DeviceRef { public string Id { get; set; } = ""; public string Name { get; set; } = ""; }
public class SceneApp { public string Key { get; set; } = ""; public string Name { get; set; } = ""; public double Volume { get; set; } = 1; }
/// <summary>O que a cena muda no som ao entrar. Vazio = não mexe.</summary>
public class SceneSound {
  public DeviceRef? Output { get; set; }
  /// <summary>"" | "cable" | "direct"</summary>
  public string Voice { get; set; } = "";
  /// <summary>"" | "on" | "off"</summary>
  public string Dnd { get; set; } = "";
  public bool PauseMedia { get; set; }
  public bool SetVolumes { get; set; }
  public double OutputVolume { get; set; } = .5; public double MicVolume { get; set; } = .8; public double SoundsVolume { get; set; } = 1; public double MonitorVolume { get; set; } = .6;
  public List<SceneApp> Apps { get; set; } = new();
}
public class Scene {
  public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Icon { get; set; } = "sun";
  public Node Layout { get; set; } = Node.Leaf("media"); public SceneSound Sound { get; set; } = new();
}

public static class Scenes {
  /// <summary>Entrou numa cena (nova, anterior). O módulo Audio aplica o som aqui.</summary>
  public static event Action<Scene, Scene?>? Entered;
  /// <summary>A lista ou o conteúdo de alguma cena mudou.</summary>
  public static event Action? Changed;
  static List<Scene> all = new();
  public static IReadOnlyList<Scene> All => all;
  public static Scene Current { get; private set; } = new();
  static string last = "dia";
  /// <summary>O Desk fechou na Reunião: o painel abre em outra cena, mas o som do Windows pode ter ficado como estava.</summary>
  public static bool LeftInMeeting { get; private set; }
  public static Scene? Find(string id) => all.FirstOrDefault(s => s.Id == id);
  public static void Load() {
    all = Prefs.Get("scenes", new List<Scene>()); if (all.Count == 0) { all = Defaults(); Save(); }
    Current = Find(Prefs.Get("scene.current", "dia")) ?? all[0]; LeftInMeeting = Current.Id == "reuniao"; if (Current.Id is "reuniao" or "cinema") Current = Find("dia") ?? all[0];
    Prefs.Changed += k => { if (k != "scenes") return; all = Prefs.Get("scenes", all); if (all.Count == 0) all = Defaults(); Current = Find(Current.Id) ?? all[0]; Hub.OnUi(() => Changed?.Invoke()); };
  }
  public static void Save() => Prefs.Set("scenes", all);
  /// <summary>Altera uma cena com aviso e Desfazer.</summary>
  public static void Edit(string id, string message, Action<Scene> change) => Prefs.Edit<List<Scene>>("scenes", message, l => { if (l.FirstOrDefault(s => s.Id == id) is { } s) change(s); });
  /// <summary>Altera sem aviso (arraste de volume, aba ativa).</summary>
  public static void Quiet(string id, Action<Scene> change) { var l = Prefs.Get("scenes", new List<Scene>()); if (l.FirstOrDefault(s => s.Id == id) is { } s) { change(s); Prefs.Set("scenes", l); } }
  public static Scene Add(string name) { var l = Prefs.Get("scenes", new List<Scene>()); var s = new Scene { Id = "c" + DateTime.Now.Ticks, Name = name, Icon = "spark", Layout = Defaults()[0].Layout }; l.Add(s); Prefs.Set("scenes", l); return s; }
  static string? real;
  /// <summary>A cena em que o Pedro está de fato, mesmo com outra sendo espiada nos Ajustes.</summary>
  public static string ActiveId => real ?? Current.Id;
  /// <summary>Trocou só o que se vê (espiar nos Ajustes): o som não muda.</summary>
  public static event Action? Previewed;
  public static void Preview(string id) { var s = Find(id); if (s == null || s.Id == Current.Id) return; real ??= Current.Id; Current = s; if (real == id) real = null; Previewed?.Invoke(); }
  public static void EndPreview() { if (real == null) return; Current = Find(real) ?? all[0]; real = null; Previewed?.Invoke(); }
  public static void Remove(string id) { var l = Prefs.Get("scenes", new List<Scene>()); if (l.Count > 1 && l.RemoveAll(s => s.Id == id) > 0) Prefs.Set("scenes", l); }
  public static void Go(string id) { var s = Find(id); if (s == null || s.Id == ActiveId) { if (real != null) EndPreview(); return; } var old = Find(ActiveId) ?? Current; real = null; if (old.Id is not ("reuniao" or "cinema")) last = old.Id; Current = s; Prefs.Set("scene.current", id); Entered?.Invoke(s, old); }
  /// <summary>Volta para a cena de antes da Reunião ou do Cinema.</summary>
  public static void Back() => Go(Find(last) != null ? last : all[0].Id);
  static Node L(string s) => Node.Leaf(s);
  public static List<Scene> Defaults() => [
    new() { Id = "dia", Name = "Dia a dia", Icon = "sun", Layout = Node.Split("v", .212, Node.Split("h", .235, L("weather"), Node.Split("h", .556, L("claude"), Node.Split("h", .59, L("system"), L("quotes")))), Node.Split("h", .89, L("media"), L("sounds"))), Sound = new() { Dnd = "off" } },
    new() { Id = "reuniao", Name = "Reunião", Icon = "headset", Layout = Node.Split("v", .282, L("voice"), Node.Split("h", .746, L("sounds"), Node.Split("v", .687, L("claude"), L("media")))), Sound = new() { Voice = "cable", Dnd = "on", PauseMedia = true } },
    new() { Id = "foco", Name = "Foco", Icon = "target", Layout = Node.Split("v", .386, Node.Tabs("focus", "tasks"), Node.Split("h", .524, L("claude"), Node.Split("v", .6, L("media"), Node.Split("h", .5, L("shortcuts"), L("weather"))))), Sound = new() { Dnd = "on" } },
    new() { Id = "cinema", Name = "Cinema", Icon = "film", Layout = L("media") } ];
}
