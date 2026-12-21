# Tao xref_luoi.dwg + mau_luoi_2.dwg trong %TEMP%\HDTOOL_Replay\grid\mau2\ bang accoreconsole
$ErrorActionPreference = 'Stop'
$acc = "C:\Program Files\Autodesk\AutoCAD 2021\accoreconsole.exe"
$dir = Join-Path $env:TEMP "HDTOOL_Replay\grid\mau2"
New-Item -ItemType Directory -Force $dir | Out-Null
$seed = Join-Path $dir "seed.dwg"
Copy-Item (Join-Path $PSScriptRoot "..\..\..\layer_gas.dwg") $seed -Force
function Run-Lsp($lsp, $out, $xref) {
  $t = Get-Content (Join-Path $PSScriptRoot $lsp) -Raw
  $t = $t.Replace("__OUT__", $out.Replace('\','/')).Replace("__XREF__", $xref)
  $scr = Join-Path $dir "tao.scr"
  Set-Content $scr ($t + "`r`n_.QUIT`r`n_Y`r`n") -Encoding ASCII
  Remove-Item $out -ErrorAction SilentlyContinue
  & $acc /i $seed /s $scr /l en-US | Out-Null
  if (Test-Path $out) { Write-Host "OK $out" } else { Write-Host "LOI $out" -ForegroundColor Red }
}
$x = Join-Path $dir "xref_luoi.dwg"
Run-Lsp "TaoXrefLuoi.lsp" $x ""
Run-Lsp "TaoMauLuoi2.lsp" (Join-Path $dir "mau_luoi_2.dwg") $x.Replace('\','/')
Remove-Item $seed, (Join-Path $dir "tao.scr") -ErrorAction SilentlyContinue
