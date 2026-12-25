using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using WinForms = System.Windows.Forms;
using Form = System.Windows.Forms.Form;
using Control = System.Windows.Forms.Control;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using DColor = System.Drawing.Color;

namespace HDTool
{
    /// <summary>Ảnh đã chụp trong phiên Revit này + lựa chọn được nhớ lại.</summary>
    public static class ViewShotStore
    {
        public static readonly List<ViewShot> Shots = new List<ViewShot>();
        public static IntPtr Main = IntPtr.Zero;
        private static readonly string MemPath = Path.Combine(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL"), "ViewShot.txt");
        private static Dictionary<string, string> Load()
        {
            Dictionary<string, string> m = new Dictionary<string, string>();
            try { if (File.Exists(MemPath)) foreach (string l in File.ReadAllLines(MemPath, Encoding.UTF8)) { int i = l.IndexOf('='); if (i > 0) m[l.Substring(0, i)] = l.Substring(i + 1); } } catch { }
            return m;
        }
        public static string Mem(string k, string def) { string v; return Load().TryGetValue(k, out v) ? v : def; }
        public static int MemInt(string k, int def, int max) { int v; return int.TryParse(Mem(k, ""), out v) && v >= 0 && v <= max ? v : def; }
        public static void Remember(string k, string v)
        {
            try { Dictionary<string, string> m = Load(); m[k] = v ?? ""; Directory.CreateDirectory(Path.GetDirectoryName(MemPath)); File.WriteAllLines(MemPath, m.Select(x => x.Key + "=" + x.Value).ToArray(), Encoding.UTF8); } catch { }
        }
        public static readonly int[] Widths = { 1920, 2560, 3840 };
        public static ViewShotOptions Options() { return new ViewShotOptions { W = Widths[MemInt("RES", 0, 2)], Hide = Mem("HIDE", "1") != "0", Shaded = MemInt("STYLE", 0, 1) == 1 }; }
        /// <summary>Đặt tên ảnh vừa chụp, làm ảnh nhỏ, cất vào kho của dự án.</summary>
        public static void Add(ViewShot s)
        {
            ViewShotProject p = ViewShotLib.Find(s.Prj.Length > 0 ? s.Prj : ViewShotLib.Unsaved, s.Guid, false); s.Name = NextName(p == null ? new List<ViewShot>() : p.L);
            s.Thumb = ViewShotThumb.Make(s.Shot); Shots.Add(s); ViewShotLib.Add(s);
        }
        /// <summary>Tên ảnh kế tiếp: giữ phần chữ của ảnh mới nhất (đứng đầu), số tăng dần.</summary>
        public static string NextName(List<ViewShot> l)
        {
            string b = l.Count > 0 ? l[0].Name : "Vị trí cần chú ý"; b = b.TrimEnd().TrimEnd("0123456789".ToCharArray()).TrimEnd(); if (b.Length == 0) b = "Ảnh";
            int n = 0, k; foreach (ViewShot x in l) if (x.Name.StartsWith(b + " ") && int.TryParse(x.Name.Substring(b.Length + 1), out k) && k > n && k < 100000) n = k;
            return b + " " + (n + 1).ToString("00");
        }
        /// <summary>Thư mục lưu: cạnh file Revit, chưa lưu file hoặc file trên mây thì vào Documents.</summary>
        public static string Folder(ViewShot s)
        {
            string d = Mem("DIR", ""); if (d.Length > 0) return d;
            try { if (s != null && s.DocPath.Length > 3 && s.DocPath[1] == ':' || s != null && s.DocPath.StartsWith("\\\\")) { d = Path.GetDirectoryName(s.DocPath); if (Directory.Exists(d)) return Path.Combine(d, "Ảnh HDTOOL"); } } catch { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Ảnh HDTOOL");
        }
    }

    internal static class ViewShotNative
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        public static Rectangle Rect(IntPtr h) { RECT r; return GetWindowRect(h, out r) ? Rectangle.FromLTRB(r.L, r.T, r.R, r.B) : Rectangle.Empty; }
        /// <summary>Cửa sổ Windows của view: cửa sổ con của Revit trùng vị trí nhất.</summary>
        public static IntPtr Find(IntPtr main, Rectangle w)
        {
            IntPtr best = IntPtr.Zero; int bd = 60;
            if (main != IntPtr.Zero) EnumChildWindows(main, (h, l) =>
            {
                if (IsWindowVisible(h)) { Rectangle r = Rect(h); int d = Math.Abs(r.Left - w.Left) + Math.Abs(r.Top - w.Top) + Math.Abs(r.Right - w.Right) + Math.Abs(r.Bottom - w.Bottom); if (d < bd) { bd = d; best = h; } }
                return true;
            }, IntPtr.Zero);
            return best;
        }
    }

    /// <summary>Khung cam báo vùng sẽ chụp. Chuột bấm xuyên qua, không chặn thao tác trên bản vẽ.</summary>
    public class ViewShotFrame : Form
    {
        private static readonly DColor Key = DColor.FromArgb(1, 2, 3); private string _t = "";
        public ViewShotFrame()
        {
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Key; TransparencyKey = Key;
            Font = new Font("Segoe UI", 9f, FontStyle.Bold); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x20 | 0x80000 | 0x80 | 0x08000000; return p; } }   // bấm xuyên, không giành focus
        public void Put(Rectangle r, string text) { if (_t != text) { _t = text; Invalidate(); } if (Bounds != r) Bounds = r; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Key); DColor c = DColor.FromArgb(245, 158, 11);
            using (Pen p = new Pen(c, 3)) g.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
            Size s = TextRenderer.MeasureText(g, _t, Font); Rectangle r = new Rectangle(0, 0, s.Width + 14, s.Height + 8);
            using (Brush b = new SolidBrush(c)) g.FillRectangle(b, r);
            TextRenderer.DrawText(g, _t, Font, r, DColor.FromArgb(31, 41, 55), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Lớp phủ để quét vùng cần chụp. ESC hoặc chuột phải để hủy.</summary>
    public class ViewShotSweep : HDToolBaseForm
    {
        private readonly Rectangle _win; private Point _a, _b; private bool _drag; public Action<RectangleF> Picked;
        public ViewShotSweep(Rectangle win) { _win = win; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = DColor.FromArgb(15, 23, 42); Opacity = .45; Cursor = Cursors.Cross; Bounds = win; Text = "HDTOOL - Quét vùng cần chụp"; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Bounds = _win; Activate(); }
        private Rectangle Box { get { return Rectangle.FromLTRB(Math.Min(_a.X, _b.X), Math.Min(_a.Y, _b.Y), Math.Max(_a.X, _b.X), Math.Max(_a.Y, _b.Y)); } }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button != MouseButtons.Left) { Close(); return; } _a = _b = e.Location; _drag = true; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_drag) { _b = e.Location; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (!_drag) return; _drag = false; _b = e.Location; Rectangle r = Box; if (r.Width < 12 || r.Height < 12) { Invalidate(); return; }
            RectangleF f = new RectangleF((float)r.X / Width, (float)r.Y / Height, (float)r.Width / Width, (float)r.Height / Height); Close(); if (Picked != null) Picked(f);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor); if (_drag) { Rectangle r = Box; using (Brush b = new SolidBrush(DColor.FromArgb(203, 213, 225))) e.Graphics.FillRectangle(b, r); using (Pen p = new Pen(DColor.FromArgb(245, 158, 11), 3)) e.Graphics.DrawRectangle(p, r); }
            else TextRenderer.DrawText(e.Graphics, "Kéo chuột quanh chỗ cần chụp · ESC để hủy", new Font("Segoe UI", 15f, FontStyle.Bold), ClientRectangle, DColor.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Hộp nhỏ nổi trên bản vẽ: Chụp Ảnh / Quét Vùng / Xem Ảnh Đã Chụp. Modeless, ESC để đóng.</summary>
    public class ViewShotBar : HDToolBaseForm
    {
        private static ViewShotBar _one;
        private HDToolButton bShot, bArea, bOpen; private WinForms.Label lbl; private TableLayoutPanel t; private Timer tick = new Timer { Interval = 300 };
        private ViewShotFrame _frame; private ViewShotTarget _tg; private IntPtr _hwnd; private Rectangle _hr; private bool _busy, _asking, _placed; private int _wait;
        private const int Margin_ = 14;

        /// <summary>Mở hộp chụp (hoặc đưa lên trước nếu đang mở).</summary>
        public static void Open(IntPtr main)
        {
            if (main != IntPtr.Zero) ViewShotStore.Main = main;
            if (_one == null || _one.IsDisposed) { _one = new ViewShotBar(); _one.FormClosed += (s, e) => { _one = null; }; }
            HDToolModelessHost.ShowModeless(_one, ViewShotStore.Main);
        }

        public ViewShotBar()
        {
            Text = "HDTOOL - Chụp Ảnh"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Font = HDToolTheme.Body; ClientSize = new Size(330, 218);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea; Location = new Point(wa.Right - 380, wa.Top + 200);
            t = new TableLayoutPanel(); t.Dock = DockStyle.Fill; t.ColumnCount = 1; t.RowCount = 4; t.Padding = new Padding(14, 12, 14, 10); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); t.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); t.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            bShot = B("Chụp ảnh", true); bShot.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold); bArea = B("Quét vùng cần chụp", false); bOpen = B("Xem ảnh đã chụp", false);
            lbl = new WinForms.Label(); lbl.Dock = DockStyle.Fill; lbl.Font = HDToolTheme.Caption; lbl.ForeColor = HDToolTheme.Text2; lbl.Margin = new Padding(0, 6, 0, 0);
            t.Controls.Add(bShot, 0, 0); t.Controls.Add(bArea, 0, 1); t.Controls.Add(bOpen, 0, 2); t.Controls.Add(lbl, 0, 3); Controls.Add(t);
            bShot.Click += (s, e) => Shoot(null); bArea.Click += (s, e) => Sweep(); bOpen.Click += (s, e) => ViewShotWebForm.Open(null);
            tick.Tick += (s, e) => Follow(); Shown += (s, e) => { tick.Start(); Ask(); }; FormClosed += (s, e) => { tick.Dispose(); if (_frame != null) { _frame.Close(); _frame = null; } };
            Say(null, false);
        }
        private static HDToolButton B(string s, bool pri) { HDToolButton b = new HDToolButton(); b.Text = s; b.Kind = pri ? HDToolButtonKind.Primary : HDToolButtonKind.Secondary; b.Dock = DockStyle.Fill; b.Margin = new Padding(0, 2, 0, 6); return b; }
        private void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)(() => a())); } catch { } }
        private void Say(string s, bool err)
        {
            lbl.ForeColor = err ? HDToolTheme.Err : HDToolTheme.Text2;
            lbl.Text = s ?? (_tg != null && _tg.Persp ? "View phối cảnh: chụp trọn khung camera." : "Khung cam là phần sẽ có trong ảnh. Vẫn xoay, phóng to bản vẽ bình thường.");
        }
        private void Lock(bool b) { _busy = b; bShot.Enabled = !b; bArea.Enabled = !b && !(_tg != null && _tg.Persp); }

        // =============================== KHUNG CHỤP ĐI THEO CỬA SỔ VIEW ===============================
        private void Ask()
        {
            if (_asking) return; _asking = true; _wait = 0;
            HDToolModelessHost.Run(app => { ViewShotTarget x; try { x = ViewShotService.Target(app.ActiveUIDocument); } catch (Exception ex) { x = new ViewShotTarget { Error = ex.Message }; } Ui(() => { _asking = false; SetTarget(x); }); });
        }
        private void SetTarget(ViewShotTarget x)
        {
            _tg = x; _hwnd = x.Error.Length > 0 ? IntPtr.Zero : ViewShotNative.Find(ViewShotStore.Main, x.Win); _hr = _hwnd != IntPtr.Zero ? ViewShotNative.Rect(_hwnd) : Rectangle.Empty;
            if (!_placed && x.Error.Length == 0) { _placed = true; Location = new Point(Math.Max(x.Win.Left, x.Win.Right - Width - 24), x.Win.Top + 24); }
            if (!_busy) { Say(x.Error.Length > 0 ? x.Error : null, x.Error.Length > 0); Lock(false); }
            Draw();
        }
        private void Follow()
        {
            if (_busy) return; _wait++;
            bool alive = _hwnd != IntPtr.Zero && ViewShotNative.IsWindow(_hwnd) && ViewShotNative.IsWindowVisible(_hwnd);
            if (alive) { Rectangle r = ViewShotNative.Rect(_hwnd); if (r != _hr && _tg != null) { _tg.Win = new Rectangle(_tg.Win.X + r.X - _hr.X, _tg.Win.Y + r.Y - _hr.Y, _tg.Win.Width + r.Width - _hr.Width, _tg.Win.Height + r.Height - _hr.Height); _hr = r; } }
            else { if (_frame != null && _frame.Visible && _hwnd != IntPtr.Zero) _frame.Hide(); if (_wait >= 5) Ask(); if (_hwnd != IntPtr.Zero) return; }
            Draw();
        }
        private void Draw()
        {
            bool show = _tg != null && _tg.Error.Length == 0 && !_tg.Persp && !(ViewShotStore.Main != IntPtr.Zero && ViewShotNative.IsIconic(ViewShotStore.Main));
            if (!show) { if (_frame != null && _frame.Visible) _frame.Hide(); return; }
            if (_frame == null) _frame = new ViewShotFrame(); ViewShotOptions o = ViewShotStore.Options();
            _frame.Put(ViewShotCalc.Frame(_tg.Win, Margin_), "Vùng chụp 16:9 · " + o.W + " x " + o.H);
            if (!_frame.Visible) { if (ViewShotStore.Main != IntPtr.Zero) _frame.Show(new RevitWindowWrapper(ViewShotStore.Main)); else _frame.Show(); }
        }
        private static RectangleF Part(Rectangle win) { Rectangle f = ViewShotCalc.Frame(win, Margin_); return new RectangleF((float)(f.X - win.X) / win.Width, (float)(f.Y - win.Y) / win.Height, (float)f.Width / win.Width, (float)f.Height / win.Height); }

        // =============================== CHỤP ===============================
        private void Sweep()
        {
            if (_busy || _tg == null || _tg.Error.Length > 0) { Ask(); return; }
            ViewShotSweep w = new ViewShotSweep(_tg.Win); w.Picked = r => Shoot(r); w.Show(this);
        }
        private void Shoot(RectangleF? area)
        {
            if (_busy) return; Lock(true); Say("Đang chụp...", false); ViewShotOptions o = ViewShotStore.Options();
            if (area == null) { Take(o, null); return; }
            HDToolModelessHost.Run(app =>
            {
                XYZ[] back = null; string err = null;
                try { UIDocument u = app.ActiveUIDocument; ViewShotTarget x = ViewShotService.Target(u); if (x.Error.Length > 0) err = x.Error; else back = ViewShotService.ZoomTo(u, Px(area.Value, x.Win), Part(x.Win)); } catch (Exception ex) { err = ex.Message; }
                Ui(() =>
                {
                    if (err != null) { Lock(false); Say("Không quét được: " + err, true); return; }
                    Timer z = new Timer { Interval = 350 }; z.Tick += (s, e) => { z.Dispose(); Take(o, back); }; z.Start();   // chờ Revit vẽ lại sau khi phóng to
                });
            });
        }
        /// <summary>Nới vùng quét cho đúng 16:9 theo điểm ảnh màn hình.</summary>
        private static RectangleF Px(RectangleF a, Rectangle w)
        {
            RectangleF r = ViewShotCalc.Widen(new RectangleF(a.X * w.Width, a.Y * w.Height, a.Width * w.Width, a.Height * w.Height)); return new RectangleF(r.X / w.Width, r.Y / w.Height, r.Width / w.Width, r.Height / w.Height);
        }
        private void Take(ViewShotOptions o, XYZ[] back)
        {
            HDToolModelessHost.Run(app =>
            {
                ViewShot s = null; string err = null; UIDocument u = app.ActiveUIDocument;
                try
                {
                    ViewShotTarget x = ViewShotService.Target(u); if (x.Error.Length > 0) err = x.Error; else s = ViewShotService.Capture(u, Part(x.Win), o);
                }
                catch (Exception ex) { err = ex.Message; CadGasBuilder.WriteLog("ViewShot.log", DateTime.Now + "\r\nLỗi chụp: " + ex); }
                finally { if (back != null) try { ViewShotService.ZoomBack(u, back); } catch { } }
                Ui(() =>
                {
                    Lock(false); if (err != null) { Say("Chưa chụp được: " + err, true); return; }
                    Say("Đã chụp xong.", false); ViewShotWebForm.Open(s);
                });
            });
        }
    }
}
