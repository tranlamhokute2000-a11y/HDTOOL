param([string]$Chi = "") # -Chi up: chi chay cac luot co ten khop (luc sua loi); bo trong = chay du
# ChayLaiWeb.ps1 - Bien dich HDTOOL (khong tang Version) va kiem tra giao dien WebView2 ngoai Revit, 42 luot, moi dot 8 luot cung luc:
#   net48 + DLL Revit 2024, net10 + DLL Revit 2025, thieu Runtime, thieu DLL.
# Chay: powershell -ExecutionPolicy Bypass -File .\.agents\tools\webview-replay\ChayLaiWeb.ps1    Ket qua: %TEMP%\HDTOOL_Replay\web\
$r4 = "C:\Program Files\Autodesk\Revit 2024"; $r5 = "C:\Program Files\Autodesk\Revit 2025"; $fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\.."); $work = Join-Path $env:TEMP "HDTOOL_Replay\web"
New-Item -ItemType Directory -Force $work | Out-Null
$dll = Join-Path $work "HDTOOL.dll"; $exe = Join-Path $work "KiemTraWeb.exe"
$src = @(Get-ChildItem "$root\Source\*.cs", "$root\SourceArt\*.cs" | ForEach-Object { $_.FullName })
$res = @(Get-ChildItem "$root\Source\Web" -File | ForEach-Object { "/resource:$($_.FullName),web.$($_.Name)" })
$info = Join-Path $work "PhienBan.cs"; '[assembly: System.Reflection.AssemblyInformationalVersion("900 2026-12-24T10:00:00")]' | Out-File $info -Encoding ascii # nhu Build.ps1
$ref = @("/r:$r4\RevitAPI.dll", "/r:$r4\RevitAPIUI.dll", "/r:$r4\Microsoft.Web.WebView2.Core.dll", "/r:$r4\Microsoft.Web.WebView2.WinForms.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll", "/r:System.Core.dll")
$e = & "$fw\csc.exe" /nologo /utf8output /optimize+ /target:library "/out:$dll" $ref $res /r:System.Xaml.dll /r:System.Xml.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/r:$fw\WPF\PresentationCore.dll" "/r:$fw\WPF\WindowsBase.dll" $src $info | Select-String ": (error|warning) "
if ($e) { $e | Select-Object -First 25 | ForEach-Object { $_.Line }; if ($e -match ": error ") { exit 1 } }
$e = & "$fw\csc.exe" /nologo /utf8output /target:winexe /platform:x64 /r:System.Xml.dll "/out:$exe" "/r:$dll" $ref "$PSScriptRoot\..\viewshot-replay\CanhMau.cs" @(Get-ChildItem "$PSScriptRoot\KiemTra*.cs" | ForEach-Object { $_.FullName }) | Select-String ": error "
if ($e) { $e | Select-Object -First 25 | ForEach-Object { $_.Line }; exit 1 }
$gia = Join-Path $work "gia\RevitAPIUI.dll"; New-Item -ItemType Directory -Force (Split-Path $gia) | Out-Null
$e = & "$fw\csc.exe" /nologo /utf8output /target:library "/out:$gia" "/r:$r4\RevitAPI.dll" "/r:$fw\WPF\PresentationCore.dll" "/r:$fw\WPF\WindowsBase.dll" /r:System.Xaml.dll (Join-Path $PSScriptRoot "RevitAPIUIGia.cs") | Select-String ": error "; if ($e) { $e | ForEach-Object { $_.Line }; exit 1 }
# Moi cong cu trong Menu phai co lenh mo va icon
$lm = Get-Content "$root\Source\HDToolMenuLauncher.cs" -Raw -Encoding UTF8
$khoa = [regex]::Matches($lm, 'new string\[\] \{ "(\w+)"') | ForEach-Object { $_.Groups[1].Value }; $lenh = [regex]::Matches($lm, '_actions\["(\w+)"\] =') | ForEach-Object { $_.Groups[1].Value }
$lech = Compare-Object $khoa $lenh; if ($lech) { "SAI   cong cu va lenh mo lech nhau: $($lech.InputObject -join ', ')" } else { "dung  $($khoa.Count) cong cu trong Menu deu co lenh mo" }
. (Join-Path $PSScriptRoot "..\ChayAn.ps1")
$path0 = $env:PATH; $procs = @()
foreach ($t in @(@("net48", $r4, "day"), @("net10", $r5, "day"), @("menu48", $r4, "menu"), @("menu10", $r5, "menu"), @("ds48", $r4, "ds"), @("ds10", $r5, "ds"), @("can48", $r4, "can"), @("can10", $r5, "can"), @("layer48", $r4, "layer"), @("layer10", $r5, "layer"), @("up48", $r4, "up"), @("up10", $r5, "up"), @("kl48", $r4, "kl"), @("kl10", $r5, "kl"), @("water48", $r4, "cadwater"), @("water10", $r5, "cadwater"), @("drain48", $r4, "caddrain"), @("drain10", $r5, "caddrain"), @("gas48", $r4, "cadgas"), @("gas10", $r5, "cadgas"), @("duct48", $r4, "cadduct"), @("duct10", $r5, "cadduct"), @("grid48", $r4, "cadgrid"), @("grid10", $r5, "cadgrid"), @("fam48", $r4, "fam"), @("fam10", $r5, "fam"), @("head48", $r4, "head"), @("head10", $r5, "head"), @("lo48", $r4, "lo"), @("lo10", $r5, "lo"), @("anh48", $r4, "anh"), @("anh10", $r5, "anh"), @("kho48", $r4, "kho"), @("kho10", $r5, "kho"), @("kinh48", $r4, "kinh"), @("kinh10", $r5, "kinh"), @("thang48", $r4, "thang"), @("thang10", $r5, "thang"), @("thanghinh48", $r4, "thanghinh"), @("thanghinh10", $r5, "thanghinh"), @("thieuRuntime", $r4, "thieu"), @("thieuDll", $r4, "thieu"))) {
    if ($t[0] -notmatch $Chi) { continue }
    $d = Join-Path $work $t[0]; if (Test-Path $d) { Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue }
    New-Item -ItemType Directory -Force $d | Out-Null
    Copy-Item $dll, $exe $d; if ($t[2] -eq "up") { Copy-Item $gia $d }
    if ($t[0] -ne "thieuDll") { Copy-Item "$($t[1])\Microsoft.Web.WebView2.Core.dll", "$($t[1])\Microsoft.Web.WebView2.WinForms.dll", "$($t[1])\runtimes\win-x64\native\WebView2Loader.dll" $d }
    $env:HDTOOL_MEM_DIR = Join-Path $d "mem"; $env:HDTOOL_THU_DATA = Join-Path $PSScriptRoot "data"; $env:PATH = "$($t[1]);$path0"
    if ($t[0] -eq "thieuRuntime") { $env:WEBVIEW2_BROWSER_EXECUTABLE_FOLDER = "C:\khong_co_runtime" } else { Remove-Item Env:WEBVIEW2_BROWSER_EXECUTABLE_FOLDER -ErrorAction SilentlyContinue }
    $a = '{0} "{1}" "{2}"' -f $t[2], $d, $t[1]
    if ($t[1] -eq $r5) {
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"10.0.0"}}}' | Out-File "$d\KiemTraWeb.runtimeconfig.json" -Encoding ascii
        $procs += Start-An (Get-Command dotnet).Source ('exec "{0}\KiemTraWeb.exe" {1}' -f $d, $a)
    } else { $procs += Start-An "$d\KiemTraWeb.exe" $a }
    if ($procs.Count % 8 -eq 0) { $procs | Wait-Process -Timeout 75 -ErrorAction SilentlyContinue } # 16 luot mot luc thi trinh duyet khoi dong khong noi
}
$procs | Wait-Process -Timeout 75 -ErrorAction SilentlyContinue
foreach ($n in "net48", "net10", "menu48", "menu10", "ds48", "ds10", "can48", "can10", "layer48", "layer10", "up48", "up10", "kl48", "kl10", "water48", "water10", "drain48", "drain10", "gas48", "gas10", "duct48", "duct10", "grid48", "grid10", "fam48", "fam10", "head48", "head10", "lo48", "lo10", "anh48", "anh10", "kho48", "kho10", "kinh48", "kinh10", "thang48", "thang10", "thanghinh48", "thanghinh10", "thieuRuntime", "thieuDll") { if ($n -notmatch $Chi) { continue }; "== $n"; if (Test-Path "$work\$n\kq.txt") { Get-Content "$work\$n\kq.txt" -Encoding UTF8 } else { "SAI   khong co ket qua"; Get-Content "$work\$n\err.txt" -ErrorAction SilentlyContinue | Select-Object -First 8 } }
