using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace HDTool
{
    /// <summary>
    /// Phần đụng trực tiếp WebView2. KHÔNG dùng async/await ở đây: máy trạng thái (struct) giữ kiểu WebView2
    /// làm việc quét kiểu trong DLL lỗi trên Revit không kèm thư viện này.
    /// </summary>
    internal static class HDToolWebRuntime
    {
        private static Task<CoreWebView2Environment> _env;
        private static Form _keepForm;

        public static bool HasRuntime()
        {
            try { return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()); }
            catch (WebView2RuntimeNotFoundException) { return false; }
        }

        public static Task<CoreWebView2Environment> Env()
        {
            if (_env == null || _env.IsFaulted || _env.IsCanceled)
            {
                Directory.CreateDirectory(HDToolWeb.UserDataDir);
                _env = CoreWebView2Environment.CreateAsync(null, HDToolWeb.UserDataDir, null);
            }
            return _env;
        }

        /// <summary>Giữ 1 WebView2 ẩn để tiến trình trình duyệt không tắt: cửa sổ sau mở trong 0,1-0,2 giây.</summary>
        public static void KeepAlive()
        {
            if (_keepForm != null && !_keepForm.IsDisposed) return;
            Form f = new Form();
            f.ShowInTaskbar = false; f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.Manual;
            f.Bounds = new Rectangle(-32000, -32000, 20, 20);
            WebView2 w = new WebView2();
            w.Dock = DockStyle.Fill;
            f.Controls.Add(w);
            IntPtr h = f.Handle; h = w.Handle;
            _keepForm = f;
            Env().ContinueWith(delegate(Task<CoreWebView2Environment> t)
            {
                if (t.IsFaulted) { HDToolWeb.Log("Khởi động ngầm lỗi: " + t.Exception.GetBaseException().Message); return; }
                CoreWebView2Environment env = t.Result;
                try { f.BeginInvoke((MethodInvoker)delegate { try { if (!w.IsDisposed) w.EnsureCoreWebView2Async(env); } catch (Exception ex) { HDToolWeb.Log("Khởi động ngầm lỗi: " + ex.Message); } }); }
                catch { }
            });
        }

        public static void Stop()
        {
            Form f = _keepForm;
            _keepForm = null;
            if (f != null && !f.IsDisposed) f.Dispose();
        }
    }

    /// <summary>
    /// Khung cửa sổ WebView2 dùng chung (V190, kiểu B "Liền khối"): không viền, thanh tiêu đề do trang vẽ,
    /// trao đổi JSON { "t": "tên", ... } hai chiều. Lớp con: trả tên trang, gửi dữ liệu ở OnPageReady, xử lý OnPageMessage.
    /// ESC: trang bắt phím rồi gửi "close" (phím trong WebView2 không qua Message Filter); tiêu điểm ngoài trang thì HDToolBaseForm lo.
    /// </summary>
    public class HDToolWebForm : HDToolBaseForm
    {
        private readonly string _page;
        private readonly Func<Form> _old;
        private readonly Label _wait;
        private readonly Timer _slow;
        private WebView2 _web;
        private bool _ready, _closed;
        private DateTime _lastDrag = DateTime.MinValue;
        private Point _lastDragAt;
        private bool _noDwmBorder;
        protected readonly HDToolWebMemory Memory;

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <param name="page">Tên trang nhúng (web.page.html + web.page.js), cũng là tên file nhớ.</param>
        /// <param name="old">Mở form WinForms cũ khi trang không lên được.</param>
        /// <param name="memory">Tên file nhớ riêng khi hai cửa sổ dùng chung một trang.</param>
        protected HDToolWebForm(string page, string title, Size size, Func<Form> old, string memory = null)
        {
            _page = page; _old = old;
            Memory = new HDToolWebMemory(memory ?? page);
            Text = title;
            FormBorderStyle = FormBorderStyle.None; // khung cũ (HDToolBaseForm) tự bỏ qua khi form đã không viền
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(760, 480);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            float s = Dpi();
            int w = Num(Memory.Get("w", ""), size.Width), h = Num(Memory.Get("h", ""), size.Height);
            ClientSize = new Size(Math.Max(760, Math.Min(w, (int)(wa.Width / s) - 20)), Math.Max(480, Math.Min(h, (int)(wa.Height / s) - 20)));
            BackColor = PageColor();
            _wait = new Label();
            _wait.Text = "Đang mở giao diện, vui lòng chờ vài giây";
            _wait.Dock = DockStyle.Fill; _wait.TextAlign = ContentAlignment.MiddleCenter; _wait.Font = new Font("Segoe UI", 10.5f);
            _wait.ForeColor = HDToolTheme.Text2; _wait.BackColor = PageColor();
            Controls.Add(_wait);
            _slow = new Timer();
            _slow.Interval = 30000;
            _slow.Tick += delegate { _slow.Stop(); if (!_ready) Fail("Quá 30 giây trang chưa lên"); };
        }

        private static int Num(string s, int def) { int v; return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def; }
        private static Color PageColor() { return HDToolTheme.MacDark ? Color.FromArgb(17, 24, 39) : Color.White; }
        private static float Dpi() { try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; } catch { return 1f; } }

        /// <summary>Trang đã sẵn sàng: gửi dữ liệu bằng Post.</summary>
        protected virtual void OnPageReady() { }
        /// <summary>Nhận thông điệp riêng của trang.</summary>
        protected virtual void OnPageMessage(string type, Dictionary<string, object> msg) { }

        public bool PageReady { get { return _ready; } }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            FrameLook();
            HDToolTheme.ThemeChanged += ThemeChanged;
            _slow.Start();
            try
            {
                HDToolWebRuntime.Env().ContinueWith(delegate(Task<CoreWebView2Environment> t)
                {
                    string err = t.IsFaulted ? t.Exception.GetBaseException().Message : null;
                    CoreWebView2Environment env = err == null ? t.Result : null;
                    Ui(delegate { if (err != null) Fail(err); else StartWeb(env); });
                });
            }
            catch (Exception ex) { Fail(ex.Message); }
        }

        /// <summary>Chạy trên luồng giao diện, bỏ qua nếu cửa sổ đã đóng.</summary>
        protected void Ui(MethodInvoker a)
        {
            try { if (!_closed && !IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate { if (!_closed && !IsDisposed) a(); }); }
            catch { }
        }

        /// <summary>Các bước đã qua khi mở trang (kèm mili giây), ghi vào nhật ký nếu trang không lên.</summary>
        private string _steps = "";
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private void Step(string s) { if (!_ready && _steps.Length < 900) _steps += s + " " + _clock.ElapsedMilliseconds + "; "; }

        private void StartWeb(CoreWebView2Environment env)
        {
            Step("moi truong");
            try
            {
                _web = new WebView2();
                _web.DefaultBackgroundColor = PageColor();
                _web.Dock = DockStyle.Fill;
                _web.CoreWebView2InitializationCompleted += delegate(object s, CoreWebView2InitializationCompletedEventArgs a)
                {
                    if (!a.IsSuccess) { string m = a.InitializationException == null ? "không rõ" : a.InitializationException.Message; Step("khoi tao hong (" + m.Trim() + ")"); Ui(delegate { Fail(m); }); return; }
                    Step("khoi tao");
                    try { Configure(_web.CoreWebView2); } catch (Exception ex) { string m = ex.Message; Ui(delegate { Fail(m); }); }
                };
                Controls.Add(_web);
                _wait.BringToFront();
                _web.EnsureCoreWebView2Async(env);
            }
            catch (Exception ex) { Fail(ex.Message); }
        }

        private void Configure(CoreWebView2 core)
        {
            CoreWebView2Settings st = core.Settings;
            st.AreDefaultContextMenusEnabled = false;
            st.AreDevToolsEnabled = false;
            st.IsStatusBarEnabled = false;
            st.IsZoomControlEnabled = false;
            st.AreBrowserAcceleratorKeysEnabled = false; // không cho F5 / Ctrl+P / Ctrl+F của trình duyệt
            core.WebMessageReceived += delegate(object s, CoreWebView2WebMessageReceivedEventArgs a) { string j = a.WebMessageAsJson; Ui(delegate { Receive(j); }); };
            core.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs a) { a.Handled = true; };
            bool first = true; // chỉ nạp đúng trang nhúng; thả file vào cửa sổ không làm trang chuyển đi
            core.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs a) { if (!first) a.Cancel = true; Step((first ? "di " : "chan ") + (a.Uri.Length > 40 ? a.Uri.Substring(0, 40) : a.Uri)); first = false; };
            core.NavigationCompleted += delegate(object s, CoreWebView2NavigationCompletedEventArgs a) { Step(a.IsSuccess ? "nap xong" : "nap hong"); };
            core.ProcessFailed += delegate(object s, CoreWebView2ProcessFailedEventArgs a)
            {
                CoreWebView2ProcessFailedKind k = a.ProcessFailedKind;
                if (k == CoreWebView2ProcessFailedKind.BrowserProcessExited || k == CoreWebView2ProcessFailedKind.RenderProcessExited)
                {
                    string why = "Trình duyệt dừng: " + k; // lambda chỉ giữ chuỗi: giữ enum WebView2 làm quét kiểu lỗi khi thiếu DLL
                    Ui(delegate { Fail(why); });
                }
            };
            core.NavigateToString(HDToolWeb.Page(_page, HDToolTheme.MacDark));
        }

        private void Receive(string json)
        {
            Dictionary<string, object> m;
            try { m = HDToolJson.Read(json) as Dictionary<string, object>; } catch (Exception ex) { HDToolWeb.Log("JSON từ trang sai: " + ex.Message); return; }
            object t;
            if (m == null || !m.TryGetValue("t", out t)) return;
            switch (t as string)
            {
                case "ready":
                    _ready = true; _slow.Stop();
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["t"] = "frame"; d["dark"] = HDToolTheme.MacDark; d["border"] = _noDwmBorder; d["mem"] = Memory.Values;
                    Post(d);
                    try { OnPageReady(); } catch (Exception ex) { HDToolWeb.Log("Gửi dữ liệu lỗi: " + ex); Fail(ex.Message); return; }
                    _wait.Visible = false;
                    _web.Focus();
                    break;
                case "close": Close(); break;
                case "min": WindowState = FormWindowState.Minimized; break;
                case "max": ToggleMax(); break;
                case "drag": Drag(); break;
                case "size": if (WindowState == FormWindowState.Normal) Grab(Int(m, "h")); break;
                case "dark": HDToolTheme.SetDark(Int(m, "v") == 1); break;
                case "mem": Memory.Set(m["k"] as string, Convert.ToString(m["v"], CultureInfo.InvariantCulture)); break;
                case "error": HDToolWeb.Log("Lỗi trang " + _page + ": " + (m.ContainsKey("m") ? m["m"] : "")); break;
                default:
                    try { OnPageMessage(t as string, m); } catch (Exception ex) { HDToolWeb.Log("Xử lý " + t + " lỗi: " + ex); }
                    break;
            }
        }

        protected static int Int(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v is double ? (int)(double)v : 0; }

        /// <summary>Gửi JSON xuống trang (gọi được từ mọi chỗ trên luồng giao diện).</summary>
        protected void Post(object o)
        {
            try { if (_web != null && !_web.IsDisposed && _web.CoreWebView2 != null) _web.CoreWebView2.PostWebMessageAsJson(HDToolJson.Write(o)); }
            catch (Exception ex) { HDToolWeb.Log("Gửi xuống trang lỗi: " + ex.Message); }
        }

        private void Fail(string why)
        {
            if (_closed) return;
            HDToolWeb.Log("Trang " + _page + " không lên được, mở giao diện cũ: " + why + " | " + _steps);
            Form owner = Owner;
            try
            {
                if (_old != null)
                {
                    Form f = _old();
                    if (owner != null) f.Show(owner); else HDToolModelessHost.ShowModeless(f, Process.GetCurrentProcess().MainWindowHandle);
                }
            }
            catch (Exception ex) { HDToolWeb.Log("Mở giao diện cũ lỗi: " + ex); }
            Close();
        }

        private void ThemeChanged()
        {
            Ui(delegate
            {
                FrameLook();
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["t"] = "theme"; d["dark"] = HDToolTheme.MacDark;
                Post(d);
            });
        }

        private void FrameLook()
        {
            try
            {
                int round = 2; // góc bo Windows 11
                DwmSetWindowAttribute(Handle, 33, ref round, 4);
                Color c = HDToolTheme.LineStrong;
                int bc = c.R | (c.G << 8) | (c.B << 16);
                _noDwmBorder = DwmSetWindowAttribute(Handle, 34, ref bc, 4) != 0; // Windows 10: trang tự vẽ viền
            }
            catch { _noDwmBorder = true; }
        }

        private void Drag()
        {
            Point p = Cursor.Position;
            bool dbl = (DateTime.Now - _lastDrag).TotalMilliseconds <= SystemInformation.DoubleClickTime
                && Math.Abs(p.X - _lastDragAt.X) <= 4 && Math.Abs(p.Y - _lastDragAt.Y) <= 4;
            _lastDrag = dbl ? DateTime.MinValue : DateTime.Now; _lastDragAt = p;
            if (dbl) ToggleMax(); else Grab(2);
        }

        /// <summary>Giao việc kéo / đổi cỡ cho Windows. Thông điệp tới trễ khi chuột đã nhả thì bỏ qua, không để cửa sổ dính chuột.</summary>
        private void Grab(int hit)
        {
            if (hit < 2 || hit > 17 || (GetAsyncKeyState(SystemInformation.MouseButtonsSwapped ? 2 : 1) & 0x8000) == 0) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)hit, IntPtr.Zero);
        }

        private void ToggleMax()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else { MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; WindowState = FormWindowState.Maximized; }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _closed = true;
            _slow.Stop(); _slow.Dispose();
            HDToolTheme.ThemeChanged -= ThemeChanged;
            if (_ready)
            {
                Size s = WindowState == FormWindowState.Normal ? ClientSize : RestoreBounds.Size;
                float k = Dpi();
                Memory.Set("w", ((int)Math.Round(s.Width / k)).ToString(CultureInfo.InvariantCulture));
                Memory.Set("h", ((int)Math.Round(s.Height / k)).ToString(CultureInfo.InvariantCulture));
            }
            base.OnFormClosed(e);
        }
    }
}
