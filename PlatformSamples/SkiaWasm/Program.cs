using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Ooui;
using Ooui.Maui;
using Ooui.Maui.Skia;

namespace SkiaWasm;

[SupportedOSPlatform("browser")]
public static partial class Program
{
    public static void Main()
    {
        UI.ServerEnabled = false;
        WebAssemblyRuntime.SendMessages = SendMessages;
        MauiApp.CreateBuilder()
            .UseMauiApp<App>()
            .UseOoui()
            .UseOouiSkiaSharp()
            .Build()
            .Publish("/");
    }

    [JSImport("globalThis.oouiWasm.receiveMessages")]
    private static partial void SendMessages(string sessionId, string json);

    [JSExport]
    public static void StartSession(string sessionId, string path, string initialSize) =>
        UI.StartWebAssemblySession(sessionId, path, initialSize);

    [JSExport]
    public static void ReceiveMessageJson(string sessionId, string json) =>
        UI.ReceiveWebAssemblySessionMessageJson(sessionId, json);
}
