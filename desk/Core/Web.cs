using Microsoft.UI.Xaml.Controls; using Microsoft.Web.WebView2.Core;
namespace Desk;
/// <summary>Um navegador só para o app todo; cada app/serviço tem o próprio perfil (sessão isolada).</summary>
public static class Web {
  static Task<CoreWebView2Environment>? env;
  static Task<CoreWebView2Environment> Env() => env = env is { IsFaulted: false, IsCanceled: false } ? env : CoreWebView2Environment.CreateWithOptionsAsync(null, Paths.Browser, new CoreWebView2EnvironmentOptions { AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required", Language = "pt-BR" }).AsTask();
  /// <summary>Liga o controle ao perfil. O WebView2 precisa já estar na árvore visual. Em teste nasce mudo.</summary>
  public static async Task Start(WebView2 view, string profile) { var e = await Env(); var o = e.CreateCoreWebView2ControllerOptions(); o.ProfileName = profile; await view.EnsureCoreWebView2Async(e, o); view.CoreWebView2.IsMuted = Hub.Testing; }
}
