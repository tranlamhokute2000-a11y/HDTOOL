# =====================================================================
# ChayLaiGas.ps1 - Chay lai nhan dien Dung Ong Gas Tu CAD ngoai Revit
# - Bien dich HDTOOL tu Source (khong tang Version, khong deploy) qua ..\cad-duct-replay\ChayLai.ps1 -ChiBienDich
# - Trich DWG bang accoreconsole (cache.txt, lan sau dung lai), nhan dien, ghi net.txt + ve net.png
# Cach chay:  powershell -ExecutionPolicy Bypass -File .\.agents\tools\cad-gas-replay\ChayLaiGas.ps1 -Dwg "mau ban ve gas.dwg"
#             -Layer "<ten layer>"   (mac dinh NDC_M_PIPE_GAS PIPE)
#             -LamMoi                xoa cache.txt, trich lai tu DWG
# Ket qua: %TEMP%\HDTOOL_Replay\gas\<ten dwg>\ (cache.txt, net.txt, net.png)
#   net.txt: RUN| tung tuyen, CHIA| tung diem chia (vai tro vao/thang/nhanh), CANH-BAO| loi
#   net.png: xanh = co size, do = chua co size; cham xanh la = ong vao, vang = thang, tim = nhanh
# =====================================================================
param([Parameter(Mandatory=$true)][string]$Dwg, [string]$Layer = "NDC_M_PIPE_GAS PIPE", [switch]$LamMoi)

$ErrorActionPreference = 'Stop'
$tool = $PSScriptRoot
$rv = "C:\Program Files\Autodesk\Revit 2024"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$work = Join-Path $env:TEMP "HDTOOL_Replay"

& powershell -ExecutionPolicy Bypass -File (Join-Path $tool "..\cad-duct-replay\ChayLai.ps1") -ChiBienDich
if ($LASTEXITCODE -ne 0) { Write-Host "Bien dich HDTOOL loi" -ForegroundColor Red; exit 1 }

$exe = Join-Path $work "KiemTraGas.exe"
$res = & $csc /nologo /utf8output /target:exe /platform:x64 "/out:$exe" "/r:$(Join-Path $work 'HDTOOL_KiemTra.dll')" "/r:$rv\RevitAPI.dll" /r:System.Drawing.dll /r:System.Core.dll /r:System.dll (Join-Path $tool "KiemTraGas.cs")
$errs = @($res | Where-Object { $_ -match ': error ' })
if ($errs.Count -gt 0) { $errs | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }; exit 1 }

$dwgFull = (Resolve-Path $Dwg).Path
$out = Join-Path $work ("gas\" + [IO.Path]::GetFileNameWithoutExtension($dwgFull))
New-Item -ItemType Directory -Force $out | Out-Null
if ($LamMoi) { Remove-Item (Join-Path $out "cache.txt") -ErrorAction SilentlyContinue }
$env:PATH = "$rv;$env:PATH"
& $exe $dwgFull $out $Layer
if ($LASTEXITCODE -ne 0) { exit 1 }
Write-Host "Ket qua: $out (net.txt, net.png)" -ForegroundColor Green
