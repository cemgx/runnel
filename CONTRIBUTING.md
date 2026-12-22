# Contributing to Runnel

Contributions, bug reports, and feature suggestions are welcome.

## Development Setup

1. Install the [.NET 10 SDK (LTS)](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows 10 or Windows 11.
2. Install [yt-dlp](https://github.com/yt-dlp/yt-dlp) and [FFmpeg](https://ffmpeg.org/) and ensure both are available on your `PATH`.
3. Clone the repository and run the app:

```powershell
git clone https://github.com/cemgx/runnel.git
cd runnel
dotnet run --project .\Runnel\Runnel.csproj
```

## Pull Request Guidelines

- Keep changes focused and small.
- Make sure `dotnet build .\Runnel\Runnel.csproj -c Release` completes with zero warnings and zero errors.
- If you add or change user-facing text, update both English and Turkish strings in `Runnel/Services/Strings.cs`.
- Do not commit build outputs (`bin/`, `obj/`, `dist/`) or third-party binaries.
