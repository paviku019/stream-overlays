# Hunt Showdown Streaming Overlay - (c) 2026 PaViKu. Alle Rechte vorbehalten. twitch.tv/paviku019
# Baut aus den Dateien in diesem Ordner die "Hunt Showdown Streaming Overlay.exe" im Ordner darueber.
$ErrorActionPreference = 'Stop'
$ziel = Join-Path (Split-Path $PSScriptRoot) 'Hunt Showdown Streaming Overlay.exe'
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Push-Location $PSScriptRoot
try {
  & $csc /nologo /target:winexe /optimize+ /codepage:65001 "/out:$ziel" /win32icon:app.ico /win32manifest:app.manifest `
    /resource:blatt.html,blatt.html /resource:zikade.png,zikade.png /resource:symbole.png,symbole.png `
    /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Overlay.cs Texte.cs
  if ($LASTEXITCODE) { throw 'Bauen fehlgeschlagen' }
  "Fertig: $ziel"
} finally { Pop-Location }
