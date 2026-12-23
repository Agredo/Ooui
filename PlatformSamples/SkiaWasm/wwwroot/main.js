import { dotnet } from './_framework/dotnet.js';

const runtime = await dotnet.create ();
// Main() only builds the app and publishes the page; the runtime stays alive afterwards.
await runtime.runMain ();
const exports = await runtime.getAssemblyExports ('SkiaWasm');
globalThis.oouiWasm.start (exports.SkiaWasm.Program, 'main');
