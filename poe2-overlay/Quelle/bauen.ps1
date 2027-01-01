# Path of Exile 2 Streaming Overlay - (c) 2026 PaViKu. Alle Rechte vorbehalten. Verändern nur mit Erlaubnis. twitch.tv/paviku019
# Baut aus den Dateien in diesem Ordner die "Path of Exile 2 Streaming Overlay.exe" im Ordner darueber.
$ErrorActionPreference = 'Stop'
$ziel = Join-Path (Split-Path $PSScriptRoot) 'Path of Exile 2 Streaming Overlay.exe'
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Push-Location $PSScriptRoot
try {
  & $csc /nologo /target:winexe /optimize+ /codepage:65001 "/out:$ziel" /win32icon:app.ico /win32manifest:app.manifest `
    /resource:overlay.html,overlay.html /resource:app.ico,app.ico `
    /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Kern.cs Fenster.cs Texte.cs
  if ($LASTEXITCODE) { throw 'Bauen fehlgeschlagen' }
  "Fertig: $ziel"
} finally { Pop-Location }
