# =====================================================================
# ChayLaiGrid.ps1 - Chay lai nhan dien Dung Luoi Truc Tu CAD ngoai Revit
# - Bien dich HDTOOL tu Source (khong tang Version) qua ..\cad-duct-replay\ChayLai.ps1 -ChiBienDich
# - Trich DWG bang accoreconsole (cache.txt, lan sau dung lai), nhan dien, ghi luoi.txt + ve luoi.png
# Cach chay:  powershell -ExecutionPolicy Bypass -File .\.agents\tools\cad-grid-replay\ChayLaiGrid.ps1 -Dwg "mau.dwg" [-LamMoi] [-ChupForm]  (-ChupForm: chup form_full.png / form_small.png)
# Ket qua: %TEMP%\HDTOOL_Replay\grid\<ten dwg>\ (cache.txt, luoi.txt, luoi.png)
# =====================================================================
param([Parameter(Mandatory=$true)][string]$Dwg, [switch]$LamMoi, [switch]$ChupForm, [switch]$KhongChu)
$ErrorActionPreference = 'Stop'
$tool = $PSScriptRoot
$rv = "C:\Program Files\Autodesk\Revit 2024"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$work = Join-Path $env:TEMP "HDTOOL_Replay"
& powershell -ExecutionPolicy Bypass -File (Join-Path $tool "..\cad-duct-replay\ChayLai.ps1") -ChiBienDich
if ($LASTEXITCODE -ne 0) { Write-Host "Bien dich HDTOOL loi" -ForegroundColor Red; exit 1 }
$exe = Join-Path $work "KiemTraGrid.exe"
$res = & $csc /nologo /utf8output /target:exe /platform:x64 "/out:$exe" "/r:$(Join-Path $work 'HDTOOL_KiemTra.dll')" "/r:$rv\RevitAPI.dll" /r:System.Drawing.dll /r:System.Core.dll /r:System.dll (Join-Path $tool "KiemTraGrid.cs")
$errs = @($res | Where-Object { $_ -match ': error ' })
if ($errs.Count -gt 0) { $errs | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }; exit 1 }
$dwgFull = (Resolve-Path $Dwg).Path
$out = Join-Path $work ("grid\" + [IO.Path]::GetFileNameWithoutExtension($dwgFull))
New-Item -ItemType Directory -Force $out | Out-Null
if ($LamMoi) { Remove-Item (Join-Path $out "cache.txt") -ErrorAction SilentlyContinue }
$env:PATH = "$rv;$env:PATH"
& $exe $dwgFull $out $(if ($KhongChu) { "khongchu" } else { "" })
if ($LASTEXITCODE -ne 0) { exit 1 }
Write-Host "Ket qua: $out (luoi.txt, luoi.png)" -ForegroundColor Green
if ($ChupForm) {
  $snap = Join-Path $work "ChupFormLuoi.exe"
  $res = & $csc /nologo /utf8output /target:winexe /platform:x64 "/out:$snap" "/r:$(Join-Path $work 'HDTOOL_KiemTra.dll')" "/r:$rv\RevitAPI.dll" "/r:$rv\RevitAPIUI.dll" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Core.dll (Join-Path $tool "ChupForm.cs")
  $errs = @($res | Where-Object { $_ -match ': error ' })
  if ($errs.Count -gt 0) { $errs | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }; exit 1 }
  . (Join-Path $PSScriptRoot "..\ChayAn.ps1"); $p = Start-An $snap ('"' + (Join-Path $out "cache.txt") + '" "' + $out + '"'); $p.WaitForExit()
  Write-Host "Chup form: $out (form_full.png, form_small.png) exit $($p.ExitCode)" -ForegroundColor Green
}
