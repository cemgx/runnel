<p align="left">
  <img src="docs/icon.png" alt="Runnel icon" width="44" height="44" align="absmiddle" />
  &nbsp;
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/wordmark-dark.svg" />
    <source media="(prefers-color-scheme: light)" srcset="docs/wordmark-light.svg" />
    <img src="docs/wordmark-light.svg" alt="Runnel" height="28" align="absmiddle" />
  </picture>
</p>

Runnel is a fast, minimal Windows desktop application for previewing and downloading video and audio from YouTube, Instagram, TikTok, X, Reddit, and over 1,800 other websites. Everything runs locally on your machine with no ads, accounts, or browser extensions.

**[Download for Windows (x64, .exe)](https://github.com/cemgx/runnel/releases/download/v1.0.0/Runnel-v1.0.0-win-x64.exe)** · **[All Releases](https://github.com/cemgx/runnel/releases/latest)**

![Runnel Video Preview (Dark Mode)](docs/screenshots/preview-dark.png)

| Audio Extraction (Light Mode) | Settings & Browser Cookies |
| :---: | :---: |
| ![Runnel Audio Extraction (Light Mode)](docs/screenshots/audio-light.png) | ![Runnel Settings (Dark Mode)](docs/screenshots/settings-dark.png) |

---

## Installation and Running

### Option 1: Download the Ready-to-Use App (Recommended)

You do not need to clone the repository or install the .NET SDK to use Runnel.

1. Download **[Runnel-v1.0.0-win-x64.exe](https://github.com/cemgx/runnel/releases/download/v1.0.0/Runnel-v1.0.0-win-x64.exe)** from the [Releases page](https://github.com/cemgx/runnel/releases/latest).
2. Install **yt-dlp** and **FFmpeg** (one-time setup) in PowerShell so Runnel can extract streams, merge high-resolution video, and convert audio:

```powershell
winget install yt-dlp.yt-dlp
winget install Gyan.FFmpeg
```

3. Double-click **Runnel-v1.0.0-win-x64.exe** to launch.
   - Because this is an unsigned open-source build, Windows SmartScreen may show a warning on first launch. Click **More info**, then **Run anyway**.
4. Copy any supported link and press **Ctrl + V** anywhere in the window (or click **Paste**). Runnel fetches the preview and every available quality automatically.

> If a site such as Instagram asks for sign-in or age verification, open **Settings** in the top-right corner and select your browser under **Browser Cookies**.

### Option 2: Build and Run from Source

#### Prerequisites

- Windows 10 or Windows 11 (x64)
- [.NET 10 SDK (LTS)](https://dotnet.microsoft.com/download/dotnet/10.0)
- [yt-dlp](https://github.com/yt-dlp/yt-dlp) and [FFmpeg](https://ffmpeg.org/) installed and available on `PATH` (or placed next to the executable)

#### Steps

1. Clone the repository:

```powershell
git clone https://github.com/cemgx/runnel.git
cd runnel
```

2. Run in development mode:

```powershell
dotnet run --project .\Runnel\Runnel.csproj
```

3. Build a Release binary (or a standalone single-file `.exe`):

```powershell
# Lightweight build (~250 KB, uses installed .NET 10 Desktop Runtime)
.\publish.ps1

# Standalone single-file executable (includes .NET runtime)
.\publish.ps1 -SingleFile -SelfContained
```

---

## Features and How It Works

Runnel is built with **C# (.NET 10 LTS)** and native hardware-accelerated **WPF**, with zero third-party NuGet dependencies.

- **Broad Site Support:** Accepts links from YouTube (standard videos, Shorts, YouTube Music), Instagram (Reels, posts, carousels), TikTok, X, Reddit, Vimeo, Twitch, Facebook, SoundCloud, and 1,800+ other sites supported by `yt-dlp`.
- **Exact Quality and Multi-Format Output:**
  - **Video:** Lists every resolution the source actually provides (from 144p up to 4K/8K, with accurate handling for vertical Reels/Shorts and 60fps streams) and saves as **MP4** (default), **MKV**, **WEBM**, or **MOV**.
  - **Audio:** Extracts audio-only streams directly without downloading video when separated streams exist, supporting **MP3** (default, 64–320 kbps), **M4A**, **WAV** (lossless PCM), **FLAC** (lossless), and **OPUS**. For M4A and OPUS, an **Original** option skips re-encoding altogether.
- **Collision-Safe Filenames:** Downloads with identical titles (common across Instagram Reels from the same account) are automatically numbered (`Title (2).mp4`, `Title (3).mp4`) instead of overwriting existing files.
- **Persistent Download History:** Keeps your recent downloads locally with one-click **Show in Folder** and **Open** actions. Removing an item from history clears it from the list only and never deletes files from your computer.
- **Themes and Instant Localization:** Includes Light and Dark modes with native Windows 11 rounded corners, automatic OS language detection on first launch, and a one-click **EN / TR** switcher in the title bar.

## License and Contributing

Runnel is open-source software licensed under the [MIT License](LICENSE). The embedded **Montserrat** typeface is licensed under the SIL Open Font License 1.1. See [CONTRIBUTING.md](CONTRIBUTING.md) for development notes and [SECURITY.md](SECURITY.md) for reporting vulnerabilities.
