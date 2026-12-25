# ChayLaiChupAnh.ps1 - Bien dich HDTOOL (khong tang Version), kiem tra phep tinh khung chup, bo render va form Chup Anh Khung Nhin ngoai Revit.
# Chay: powershell -ExecutionPolicy Bypass -File .\.agents\tools\viewshot-replay\ChayLaiChupAnh.ps1    Ket qua: %TEMP%\HDTOOL_Replay\chupanh\
$rv = "C:\Program Files\Autodesk\Revit 2024"; $fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\.."); $work = Join-Path $env:TEMP "HDTOOL_Replay"; $out = Join-Path $work "chupanh"
New-Item -ItemType Directory -Force $out | Out-Null
$dll = Join-Path $work "HDTOOL_KiemTra.dll"; $exe = Join-Path $work "KiemTraChupAnh.exe"
$src = @(Get-ChildItem "$root\Source\*.cs", "$root\SourceArt\*.cs" | ForEach-Object { $_.FullName })
$ref = @("/r:$rv\RevitAPI.dll", "/r:$rv\RevitAPIUI.dll", "/r:$rv\Microsoft.Web.WebView2.Core.dll", "/r:$rv\Microsoft.Web.WebView2.WinForms.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll", "/r:System.Core.dll")
$e = & "$fw\csc.exe" /nologo /utf8output /optimize+ /target:library /platform:x64 "/out:$dll" $ref /r:System.Xaml.dll /r:System.Xml.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/r:$fw\WPF\PresentationCore.dll" "/r:$fw\WPF\WindowsBase.dll" "/r:$fw\WPF\PresentationFramework.dll" $src | Select-String ": error "
if ($e) { $e | Select-Object -First 25 | ForEach-Object { $_.Line }; exit 1 }
$e = & "$fw\csc.exe" /nologo /utf8output /optimize+ /target:winexe /platform:x64 "/out:$exe" "/r:$dll" $ref (Join-Path $PSScriptRoot "KiemTraChupAnh.cs") (Join-Path $PSScriptRoot "CanhMau.cs") | Select-String ": error "
if ($e) { $e | Select-Object -First 25 | ForEach-Object { $_.Line }; exit 1 }
$env:HDTOOL_MEM_DIR = Join-Path $work "mem_chupanh"; $env:PATH = "$rv;$env:PATH"
Remove-Item "$out\*.txt", "$out\*.png", "$env:HDTOOL_MEM_DIR\ViewShot.txt", "$env:HDTOOL_MEM_DIR\KhoAnh" -Recurse -ErrorAction SilentlyContinue
. (Join-Path $PSScriptRoot "..\ChayAn.ps1"); $p = Start-An $exe ('"' + $out + '"'); $p.WaitForExit()
Get-ChildItem $out\*.txt | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 }
Write-Host "Sai: $($p.ExitCode) - anh o $out"
