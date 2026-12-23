# Demeo Mods Workshop, source

- `Program.cs`: the window (WebView2). `Bridge.cs`: reads and writes the modes (`.json`) and reads the logs (`.log`).
- `www/`: the workshop page and its data; everything is embedded in the exe. `host.js` links the page to Windows, `theme.css` sets the colours.
- `lib/`: Microsoft's WebView2 libraries.

Build with the .NET 8 SDK: `dotnet build -c Release`. The result is a single file, `DemeoModsWorkshop.exe`.
