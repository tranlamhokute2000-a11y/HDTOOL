# ChayLaiLayer.ps1 - Bien dich HDTOOL (khong tang Version), tao 2 file DWG mau bang accoreconsole roi chay CadLayerRemap that (khong can Revit dang mo).
# Can AutoCAD + Revit 2024. Khoang 15 giay. Chay: powershell -ExecutionPolicy Bypass -File .\.agents\tools\cad-layer-replay\ChayLaiLayer.ps1   Tam: %TEMP%\HDTOOL_Replay\layer\
$r4 = "C:\Program Files\Autodesk\Revit 2024"; $fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\.."); $work = Join-Path $env:TEMP "HDTOOL_Replay\layer"; New-Item -ItemType Directory -Force $work | Out-Null
$ref = @("/r:$r4\RevitAPI.dll", "/r:$r4\RevitAPIUI.dll", "/r:$r4\Microsoft.Web.WebView2.Core.dll", "/r:$r4\Microsoft.Web.WebView2.WinForms.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll", "/r:System.Core.dll", "/r:System.Xaml.dll", "/r:System.Xml.dll", "/r:System.IO.Compression.dll", "/r:System.IO.Compression.FileSystem.dll", "/r:$fw\WPF\PresentationCore.dll", "/r:$fw\WPF\WindowsBase.dll")
$src = @(Get-ChildItem "$root\Source\*.cs", "$root\SourceArt\*.cs" | ForEach-Object { $_.FullName })
$e = & "$fw\csc.exe" /nologo /utf8output /target:library "/out:$work\HDTOOL.dll" $ref $src | Select-String ": error "; if ($e) { $e | Select-Object -First 15 | ForEach-Object { $_.Line }; exit 1 }
$e = & "$fw\csc.exe" /nologo /utf8output /platform:x64 "/out:$work\KiemTraLayer.exe" "/r:$work\HDTOOL.dll" $ref (Join-Path $PSScriptRoot "KiemTraLayer.cs") | Select-String ": error "; if ($e) { $e | ForEach-Object { $_.Line }; exit 1 }
$e = & "$fw\csc.exe" /nologo /utf8output /platform:x64 "/out:$work\KiemTraPhuKien.exe" "/r:$work\HDTOOL.dll" $ref (Join-Path $PSScriptRoot "KiemTraPhuKien.cs") | Select-String ": error "; if ($e) { $e | ForEach-Object { $_.Line }; exit 1 }
$dwt = Get-ChildItem "C:\Program Files\Autodesk\AutoCAD 20*\UserDataCache\*\Template\acadiso.dwt" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $dwt) { "Khong thay AutoCAD (acadiso.dwt)"; exit 1 }
Copy-Item $dwt.FullName "$work\goc.dwg" -Force
$ps = foreach ($v in "2018", "2010") { Start-Process "$work\KiemTraLayer.exe" -ArgumentList "`"$work`"", $v -NoNewWindow -PassThru -RedirectStandardOutput "$work\kq$v.txt" -RedirectStandardError "$work\err$v.txt" }
$ps = @($ps) + (Start-Process "$work\KiemTraPhuKien.exe" -ArgumentList "`"$work`"" -NoNewWindow -PassThru -RedirectStandardOutput "$work\kqpk.txt" -RedirectStandardError "$work\errpk.txt")
$ps | Wait-Process -Timeout 100 -ErrorAction SilentlyContinue
foreach ($v in "2018", "2010") { "== DWG $v"; Get-Content "$work\kq$v.txt", "$work\err$v.txt" -Encoding UTF8 }
"== Phu kien theo he thong"; Get-Content "$work\kqpk.txt", "$work\errpk.txt" -Encoding UTF8
