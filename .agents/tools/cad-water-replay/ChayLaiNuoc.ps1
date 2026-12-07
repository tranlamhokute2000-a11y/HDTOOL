# =====================================================================
# ChayLaiNuoc.ps1 - Chay lai nhan dien Dung Ong Cap Nuoc Tu CAD ngoai Revit
# - Bien dich HDTOOL tu Source (khong tang Version) qua ..\cad-duct-replay\ChayLai.ps1 -ChiBienDich
# - Trich DWG bang accoreconsole (cache.txt, lan sau dung lai), phan tich layer, nhan dien, ghi net.txt + net.png
# Cach chay:  powershell -ExecutionPolicy Bypass -File .\.agents\tools\cad-water-replay\ChayLaiNuoc.ps1 -Dwg "mau ban ve cap nuoc_01.dwg"
#             -LamMoi   xoa cache.txt, trich lai tu DWG
# Ket qua: %TEMP%\HDTOOL_Replay\water\<ten dwg>\ (cache.txt, net.txt, net.png)
# =====================================================================
param([Parameter(Mandatory=$true)][string]$Dwg, [switch]$LamMoi)

$ErrorActionPreference = 'Stop'
$tool = $PSScriptRoot
$rv = "C:\Program Files\Autodesk\Revit 2024"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$work = Join-Path $env:TEMP "HDTOOL_Replay"

& powershell -ExecutionPolicy Bypass -File (Join-Path $tool "..\cad-duct-replay\ChayLai.ps1") -ChiBienDich
if ($LASTEXITCODE -ne 0) { Write-Host "Bien dich HDTOOL loi" -ForegroundColor Red; exit 1 }

$exe = Join-Path $work "KiemTraNuoc.exe"
$res = & $csc /nologo /utf8output /target:exe /platform:x64 "/out:$exe" "/r:$(Join-Path $work 'HDTOOL_KiemTra.dll')" "/r:$rv\RevitAPI.dll" /r:System.Drawing.dll /r:System.Core.dll /r:System.dll (Join-Path $tool "KiemTraNuoc.cs")
$errs = @($res | Where-Object { $_ -match ': error ' })
if ($errs.Count -gt 0) { $errs | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }; exit 1 }

$dwgFull = (Resolve-Path $Dwg).Path
$out = Join-Path $work ("water\" + [IO.Path]::GetFileNameWithoutExtension($dwgFull))
New-Item -ItemType Directory -Force $out | Out-Null
if ($LamMoi) { Remove-Item (Join-Path $out "cache.txt") -ErrorAction SilentlyContinue }
$env:PATH = "$rv;$env:PATH"
& $exe $dwgFull $out
if ($LASTEXITCODE -ne 0) { exit 1 }
Write-Host "Ket qua: $out (net.txt, net.png)" -ForegroundColor Green
