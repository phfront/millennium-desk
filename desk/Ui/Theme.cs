using Microsoft.UI; using Microsoft.UI.Xaml; using Microsoft.UI.Xaml.Media; using Color = Windows.UI.Color;
namespace Desk;

/// <summary>Cores vivas: os pincéis são sempre os mesmos objetos e mudam de cor com o visual e a cena. Não crie cópias.</summary>
public static class Theme {
  public static readonly SolidColorBrush Ink = new(), Mut = new(), Panel = new(), Edge = new(), Fill = new(), Hi = new(), Sel = new(), SelInk = new(), Bad = new(), Ok = new(), Warn = new(), Accent = new(), Back = new(), Solid = new();
  /// <summary>"ambiente" | "grafite" | "claro"</summary>
  public static string Skin { get; private set; } = "ambiente";
  public static bool Light => Skin == "claro";
  public static event Action? Changed;
  public static Color Hex(string s, double a = 1) { s = s.TrimStart('#'); byte B(int i) => Convert.ToByte(s.Substring(i, 2), 16); return Color.FromArgb((byte)(a * 255), B(0), B(2), B(4)); }
  public static SolidColorBrush Brush(string hex, double a = 1) => new(Hex(hex, a));
  public static Color Mix(Color a, Color b, double t) { byte M(byte x, byte y) => (byte)(x + (y - x) * t); return Color.FromArgb(255, M(a.R, b.R), M(a.G, b.G), M(a.B, b.B)); }
  public static LinearGradientBrush Gradient(string c1, string c2) => new() { StartPoint = new(0, 0), EndPoint = new(1, .35), GradientStops = { new() { Color = Hex(c1) }, new() { Color = Hex(c2), Offset = 1 } } };
  public static void Apply(string skin, string scene) {
    Skin = skin is "grafite" or "claro" ? skin : "ambiente";
    void S(SolidColorBrush b, string h, double a = 1) => b.Color = Hex(h, a);
    if (Skin == "claro") { S(Ink, "15181d"); S(Mut, "59616c"); S(Panel, "fbfcfd"); S(Edge, "e6eaee"); S(Fill, "edf0f3"); S(Hi, "d9dee4"); S(Sel, "15181d"); S(SelInk, "ffffff"); S(Bad, "b3261e"); S(Ok, "0f7a56"); S(Warn, "a85f00"); S(Back, "dfe3e8"); S(Solid, "fbfcfd"); }
    else {
      S(Ink, "ffffff"); S(Sel, "f2f2f2"); S(SelInk, "14161f"); S(Bad, "ff8b80"); S(Ok, "7fd6b2"); S(Warn, "ffb648");
      if (Skin == "grafite") { S(Mut, "a4a6a4"); S(Panel, "161718"); S(Edge, "26282a"); S(Fill, "212325"); S(Hi, "34373a"); S(Back, "0b0b0c"); S(Solid, "161718"); }
      else { S(Mut, "ffffff", .66); S(Panel, "0e101c", .56); S(Edge, "ffffff", .09); S(Fill, "ffffff", .075); S(Hi, "ffffff", .17); S(Back, "11131c"); S(Solid, "1d1f2d"); }
    }
    S(Accent, (scene, Light) switch { ("reuniao", false) => "ff9dbb", ("reuniao", true) => "c22c63", ("foco", false) => "9dbdff", ("foco", true) => "2b5fd0", (_, true) => "12805c", _ => "7fd6b2" });
    Changed?.Invoke();
  }
}
