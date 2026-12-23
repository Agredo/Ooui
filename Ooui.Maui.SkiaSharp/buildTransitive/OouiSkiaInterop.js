// An Emscripten library, linked into dotnet.native.wasm by Ooui.Maui.SkiaSharp.props.
// It hands Emscripten's table of WebGL contexts to the page, where Ooui's Client.js creates a context per canvas.
mergeInto (LibraryManager.library, {
    oouiShareGL__deps: ["$GL"],
    oouiShareGL: function () {
        globalThis.__oouiGL = GL;
    }
});
