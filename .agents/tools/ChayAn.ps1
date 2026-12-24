# ChayAn.ps1 - Chay chuong trinh kiem tra tren man hinh (desktop) an rieng: khong hien cua so, khong gianh ban phim cua nguoi dang dung may.
# Dung: . "<duong dan>\ChayAn.ps1";  $p = Start-An "<exe>" '<tham so>';  $p | Wait-Process ...;  $p.ExitCode      Bien moi truong hien tai duoc truyen theo.
if (-not ("HDToolChayAn" -as [type])) {
Add-Type @'
using System; using System.Diagnostics; using System.Runtime.InteropServices; using System.Text;
public static class HDToolChayAn {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x, y, cx, cy, ccx, ccy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string n, IntPtr d, IntPtr m, int f, uint a, IntPtr s);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inh, int flags, IntPtr env, string dir, ref SI si, out PI pi);
  static IntPtr desk; const string Ten = "HDTOOL_KiemTra";
  public static Process Chay(string exe, string args) {
    if (desk == IntPtr.Zero) { desk = CreateDesktop(Ten, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (desk == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(); }
    SI si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desktop = Ten; PI pi;
    if (!CreateProcess(null, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, null, ref si, out pi)) throw new System.ComponentModel.Win32Exception();
    Process p = Process.GetProcessById(pi.pid); IntPtr h = p.Handle; // giu handle de doc duoc ExitCode
    return p;
  }
}
'@
}
function Start-An([string]$exe, [string]$thamSo) { [HDToolChayAn]::Chay($exe, $thamSo) }
