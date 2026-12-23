# Compila e instala o Desk 2.0 ao lado do 0.1 (pasta, dados e atalho próprios). Não abre com o Windows sozinho.
param([switch]$SemCompilar)
$ErrorActionPreference = 'Stop'
$alvo = Join-Path $env:LOCALAPPDATA 'Programs\Millennium Desk 2'
$saida = Join-Path $PSScriptRoot 'bin\x64\Release\net8.0-windows10.0.22621.0\win-x64'
if (-not $SemCompilar) { dotnet build (Join-Path $PSScriptRoot 'Desk.csproj') -c Release -v q --nologo; if ($LASTEXITCODE) { throw 'A compilação falhou' } }
$abertos = @(Get-Process MillenniumDesk -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$alvo*" }) # o app e o vigia, que sai junto com ele
$abertos | ForEach-Object { $null = $_.CloseMainWindow() }
$abertos | ForEach-Object { if (-not $_.WaitForExit(8000)) { throw 'Feche o Desk 2.0 e rode de novo' } }
New-Item -ItemType Directory -Force $alvo | Out-Null
robocopy $saida $alvo /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "A cópia falhou ($LASTEXITCODE)" }
$l = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Millennium Desk 2.lnk'))
$l.TargetPath = Join-Path $alvo 'MillenniumDesk.exe'; $l.WorkingDirectory = $alvo; $l.Description = 'Millennium Desk 2.0'; $l.Save()
"Instalado em $alvo"
exit 0
