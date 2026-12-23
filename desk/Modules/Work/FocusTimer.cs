using Microsoft.UI.Xaml;
namespace Desk;

/// <summary>Cronômetro de foco. Guarda a hora de início (chave "focus.timer"), então reabrir o Desk não perde a conta.</summary>
public static class FocusTimer {
  public class State { public bool Active { get; set; } public int Minutes { get; set; } public string Label { get; set; } = ""; /// <summary>Segundos já contados antes da última pausa.</summary>
    public double Before { get; set; } public DateTime? Since { get; set; } public bool Rang { get; set; } }
  static State s = new(); static DispatcherTimer? tick;
  /// <summary>A cada segundo com o foco andando, e a cada mudança.</summary>
  public static event Action? Changed;
  public static bool Active => s.Active; public static bool Running => s.Active && s.Since != null; public static string Label => s.Label; public static int Minutes => s.Active ? s.Minutes : Trabaia.P.Minutes;
  static double Seconds(State x, DateTime now) => x.Before + (x.Since is { } t ? Math.Max(0, (now - t).TotalSeconds) : 0);
  public static double Elapsed => s.Active ? Seconds(s, DateTime.UtcNow) : 0; public static bool Over => s.Active && s.Minutes > 0 && Elapsed >= s.Minutes * 60;
  /// <summary>Falta (25 e 50 min) ou já passou (livre e depois do fim, com +).</summary>
  public static string Text { get { var m = Minutes; var e = Elapsed; return m == 0 ? Clock(e) : e < m * 60 ? Clock(Math.Ceiling(m * 60 - e)) : "+" + Clock(e - m * 60); } }
  static string Clock(double sec) { var t = TimeSpan.FromSeconds(Math.Floor(sec)); return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}"; }
  public static void Load() {
    s = Prefs.Get<State>("focus.timer"); if (s.Active && s.Since != null && s.Minutes > 0 && Elapsed > s.Minutes * 60 + 3600) s = new(); // acabou há mais de uma hora, com o Desk fechado
    if (s.Active && s.Since != null && s.Minutes == 0 && Elapsed > 12 * 3600) s = new(); Save();
  }
  static void Save() { Prefs.Set("focus.timer", s); tick ??= Hub.Every(1, Tick); if (Running) tick.Start(); else tick.Stop(); Ring(); Changed?.Invoke(); }
  static void Tick() { Ring(); Changed?.Invoke(); }
  static void Ring() {
    if (!Over) { Pulse.Set("focus", null); return; } if (!s.Rang) { s.Rang = true; Prefs.Set("focus.timer", s); }
    Pulse.Set("focus", new(20, $"{s.Minutes} min de foco completos", s.Label, "Terminar", Finish));
  }
  public static void Begin(string label) { s = new() { Active = true, Minutes = Trabaia.P.Minutes, Label = label, Since = DateTime.UtcNow }; Save(); }
  public static void Toggle(string label) { if (!s.Active) { Begin(label); return; } if (Running) { s.Before = Elapsed; s.Since = null; } else s.Since = DateTime.UtcNow; Save(); }
  /// <summary>Para e zera, com Desfazer.</summary>
  public static void Finish() { if (!s.Active) return; var old = s; var min = (int)Math.Round(Elapsed / 60); s = new(); Save(); Toast.Show(min < 1 ? "Foco encerrado" : $"Foco encerrado: {min} min", () => { s = old; Save(); }); }
  public static void SetMinutes(int m) { var p = Trabaia.P; p.Minutes = m; Prefs.Set("focus", p); Changed?.Invoke(); }
}
