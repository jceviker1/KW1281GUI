<#
  Build, package and publish the Windows build to GitHub with Velopack.
  Run on Windows from the repo root.

  One-time setup:
    dotnet tool install -g vpk
    setx GH_TOKEN "ghp_your_token_here"   # token with 'repo' scope; reopen terminal

  Each release:
    .\release-windows.ps1 -Version 1.0.1
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$RepoUrl = "https://github.com/jceviker1/KW1281GUI",
    [string]$Token   = $env:GH_TOKEN
)
$ErrorActionPreference = "Stop"
$pkgId = "KW1281Gui"
if (-not $Token) { throw "No GitHub token. Set `$env:GH_TOKEN or pass -Token." }

Write-Host "1/3  Publishing win-x64 self-contained build..." -ForegroundColor Cyan
dotnet publish src/KW1281Gui.csproj -c Release -r win-x64 --self-contained true -p:Version=$Version -o publish-win

Write-Host "2/3  Packing Velopack release $Version..." -ForegroundColor Cyan
vpk pack --packId $pkgId --packVersion $Version --packDir publish-win --mainExe "$pkgId.exe"

Write-Host "3/3  Uploading to GitHub Releases..." -ForegroundColor Cyan
vpk upload github --repoUrl $RepoUrl --publish --merge --releaseName "$pkgId $Version" --tag "v$Version" --token $Token

Write-Host "Done. Windows installs update to $Version on next launch." -ForegroundColor Green
