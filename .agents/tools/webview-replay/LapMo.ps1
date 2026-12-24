# LapMo.ps1 - Mo Menu lap lai nhieu lan tren ho so trinh duyet moi de bat loi "trang khong len" hiem gap. Chay ChayLaiWeb.ps1 truoc (dung lai ban bien dich do).
# LapMo.ps1 [-Lan 10] [-CungLuc 4]
param([int]$Lan = 10, [int]$CungLuc = 4, [string]$CheDo = "len")
$work = Join-Path $env:TEMP "HDTOOL_Replay\web"; $src = Join-Path $work "menu48"; $goc = Join-Path $work "lap"
if (Test-Path $goc) { Remove-Item $goc -Recurse -Force -ErrorAction SilentlyContinue }
. (Join-Path $PSScriptRoot "..\ChayAn.ps1")
$env:PATH = "C:\Program Files\Autodesk\Revit 2024;$env:PATH"; $kq = @()
for ($i = 0; $i -lt $Lan; $i++) {
    $ps = @()
    for ($j = 0; $j -lt $CungLuc; $j++) {
        $d = Join-Path $goc "$i-$j"; New-Item -ItemType Directory -Force $d | Out-Null
        $env:HDTOOL_MEM_DIR = Join-Path $d "mem"
        $ps += Start-An "$src\KiemTraWeb.exe" ('{0} "{1}" "C:\Program Files\Autodesk\Revit 2024"' -f $CheDo, $d)
    }
    $ps | Wait-Process -Timeout 25 -ErrorAction SilentlyContinue
    for ($j = 0; $j -lt $CungLuc; $j++) { $f = "$goc\$i-$j\kq.txt"; $kq += $(if (Test-Path $f) { Get-Content $f -Encoding UTF8 } else { "SAI   khong co ket qua $i-$j" }) }
}
$kq | Where-Object { $_ -match "^SAI" }
"Mo $($kq.Count) lan, hong $(@($kq | Where-Object { $_ -match '^SAI' }).Count)"; $kq | Select-Object -Last 2
