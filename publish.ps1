param(
    [switch]$SingleFile,
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"

Write-Host "Building Runnel (Release)..." -ForegroundColor Cyan

if ($SingleFile) {
    $sc = if ($SelfContained) { "true" } else { "false" }
    dotnet publish ".\Runnel\Runnel.csproj" `
        -c Release `
        -r win-x64 `
        --self-contained $sc `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o ".\dist"
} else {
    dotnet build ".\Runnel\Runnel.csproj" -c Release -o ".\dist"
}

Write-Host "Ready: .\dist\Runnel.exe" -ForegroundColor Green
