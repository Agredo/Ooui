using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using SkiaSharp;

namespace Ooui.Maui.Skia;

/// <summary>A canvas's WebGL context and the Skia objects that draw into it.</summary>
/// <remarks>
/// Skia calls OpenGL ES, which Emscripten turns into WebGL on whichever context is current. Emscripten's table of
/// contexts is private to the runtime, so a function linked into it (OouiSkiaInterop.js) hands it to the page.
/// </remarks>
[SupportedOSPlatform("browser")]
sealed partial class BrowserGLContext : IDisposable
{
    const int ResourceCacheBytes = 256 * 1024 * 1024;
    const uint Rgba8 = 0x8058;

    static bool shared;

    readonly string id;
    readonly int framebuffer, stencilBits;
    GRGlInterface? glInterface;
    SKSurface? surface;
    SKSizeI size;

    BrowserGLContext(string id, int framebuffer, int stencilBits) =>
        (this.id, this.framebuffer, this.stencilBits) = (id, framebuffer, stencilBits);

    public GRContext? Context { get; private set; }
    public GRBackendRenderTarget? RenderTarget { get; private set; }

    /// <summary>Returns null when the browser offers no WebGL.</summary>
    public static BrowserGLContext? TryCreate(Canvas canvas)
    {
        if (!shared)
        {
            ShareGL();
            shared = true;
        }
        var created = CreateContext(canvas.Id);
        if (created.Length < 2)
            return null;
        var gl = new BrowserGLContext(canvas.Id, created[0], created[1]);
        if (gl.CreateSkia())
            return gl;
        gl.Dispose();
        return null;
    }

    bool CreateSkia()
    {
        glInterface = GRGlInterface.Create();
        if (glInterface is null)
            return false;
        Context = GRContext.CreateGl(glInterface);
        Context?.SetResourceCacheLimit(ResourceCacheBytes);
        return Context is not null;
    }

    /// <summary>Makes the context current and returns the surface at this size; null while the GPU is lost.</summary>
    public SKSurface? Begin(SKImageInfo info)
    {
        if (Context is null || !MakeCurrent(id, info.Width, info.Height))
            return null;
        if (surface is null || size.Width != info.Width || size.Height != info.Height)
        {
            surface?.Dispose();
            RenderTarget?.Dispose();
            size = new SKSizeI(info.Width, info.Height);
            RenderTarget = new GRBackendRenderTarget(info.Width, info.Height, 0, stencilBits, new GRGlFramebufferInfo((uint)framebuffer, Rgba8));
            surface = SKSurface.Create(Context, RenderTarget, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
        }
        return surface;
    }

    public void End()
    {
        surface?.Canvas.Flush();
        Context?.Flush();
    }

    public void Abandon()
    {
        Context?.AbandonContext(false);
        ReleaseSkia();
    }

    public bool Restore() => Context is null && MakeCurrent(id, Math.Max(1, size.Width), Math.Max(1, size.Height)) && CreateSkia();

    void ReleaseSkia()
    {
        surface?.Dispose();
        surface = null;
        RenderTarget?.Dispose();
        RenderTarget = null;
        Context?.Dispose();
        Context = null;
        glInterface?.Dispose();
        glInterface = null;
    }

    public void Dispose()
    {
        // Skia deletes its textures on the current context, so that has to be this one.
        if (Context is not null && !MakeCurrent(id, Math.Max(1, size.Width), Math.Max(1, size.Height)))
            Context.AbandonContext(false);
        ReleaseSkia();
        DeleteContext(id);
    }

    // Linked in by buildTransitive/Ooui.Maui.SkiaSharp.props. "libSkiaSharp" is the library the linker resolves it with.
    [DllImport("libSkiaSharp", EntryPoint = "oouiShareGL")]
    static extern void ShareGL();

    [JSImport("globalThis.oouiWasm.createGL")]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    private static partial int[] CreateContext(string id);

    [JSImport("globalThis.oouiWasm.makeGLCurrent")]
    private static partial bool MakeCurrent(string id, int width, int height);

    [JSImport("globalThis.oouiWasm.deleteGL")]
    private static partial void DeleteContext(string id);
}
