# Ooui

This package is part of a fork of [Ooui](https://github.com/praeclarum/Ooui), the small cross-platform UI library for .NET by **Frank A. Krueger ([praeclarum](https://github.com/praeclarum))**. The original idea, the core library and the ASP.NET Core and Xamarin.Forms packages are his work. The [fork](https://github.com/Agredo/Ooui) moves them to .NET 11 and adds a backend for .NET MAUI.

| Package | What it is for |
| ------- | -------------- |
| `AgredoApplication.Ooui` | Core library with HTML elements and a server |
| `AgredoApplication.Ooui.AspNetCore` | Integration with ASP.NET Core |
| `AgredoApplication.Ooui.Forms` | Xamarin.Forms backend |
| `AgredoApplication.Ooui.Maui` | .NET MAUI backend that renders into the DOM (alpha) |
| `AgredoApplication.Ooui.Maui.Essentials` | MAUI Essentials with browser APIs (alpha) |
| `AgredoApplication.Ooui.Maui.SkiaSharp` | SkiaSharp views for the MAUI backend (alpha) |

## Coming from the original packages

Only the package ids are different. Namespaces (`using Ooui;`) and assembly names are the same, so existing code compiles unchanged: replace the reference to `Ooui` with `AgredoApplication.Ooui`, and the others in the same way. Do not reference the original and the fork in one app, because their assemblies have the same names.

## Example

```csharp
using Ooui;

var count = 0;
var button = new Button ("Click me!");
button.Click += (s, e) => button.Text = $"Clicked {++count} times";

UI.Publish ("/shared-button", button); // http://localhost:8080/shared-button
Console.ReadLine ();
```

[Documentation](https://github.com/Agredo/Ooui#readme)

## License

MIT, Copyright (c) Krueger Systems, Inc. The license text is in the package.
