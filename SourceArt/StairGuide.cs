using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Color = System.Drawing.Color;
using Form = System.Windows.Forms.Form;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace HDTool
{
    /// <summary>Đổi tọa độ bản vẽ (mm) sang điểm ảnh trong cửa sổ view và ngược lại. R, U = hướng phải, hướng lên của view.</summary>
    public class StairGuideMap
    {
        public Rectangle Win; public double X0, Y0, X1, Y1, Rx = 1, Ry, Ux, Uy = 1;
        public PointF Px(double x, double y) { double a = x * Rx + y * Ry, b = x * Ux + y * Uy; return new PointF((float)((a - X0) / (X1 - X0) * Win.Width), (float)((Y1 - b) / (Y1 - Y0) * Win.Height)); }
        /// <summary>p = điểm trên màn hình.</summary>
        public double[] Mm(Point p) { double a = X0 + (double)(p.X - Win.X) / Win.Width * (X1 - X0), b = Y1 - (double)(p.Y - Win.Y) / Win.Height * (Y1 - Y0); return new double[] { a * Rx + b * Ux, a * Ry + b * Uy }; }
        public bool Same(StairGuideMap m) { return m != null && Win == m.Win && X0 == m.X0 && Y0 == m.Y0 && X1 == m.X1 && Y1 == m.Y1 && Rx == m.Rx && Ry == m.Ry; }
        public bool Good { get { return Win.Width > 0 && Win.Height > 0 && X1 > X0 && Y1 > Y0; } }
    }

    public class StairGuideLine { public double[] P; public Color C; public bool Arrow, Thin; public int Dot; public string Text; }

    /// <summary>Các nét đang cần nổi trên bản vẽ và cách vẽ chúng. Không đụng Revit.</summary>
    public class StairGuideModel
    {
        public static readonly Color Up = Color.FromArgb(255, 138, 0), Edge = Color.FromArgb(0, 213, 255), Frame = Color.FromArgb(99, 102, 241), Dark = Color.FromArgb(11, 18, 32), Key = Color.FromArgb(1, 2, 3);
        public StairSpot Spot; public double[] Land, First; public List<double[]> Ghost = new List<double[]>(); public double Len = 1500; public bool Shown;
        /// <summary>0 = không vẽ tay, 1 = đang vẽ hướng lên, 2 = đang vẽ line chiếu nghỉ.</summary>
        public int Mode; public IList<double> Refs = new double[0];
        public bool Any { get { return Mode > 0 || Shown && (Spot != null || Land != null); } }

        /// <summary>cur = vị trí chuột trên bản vẽ, null khi không biết.</summary>
        public List<StairGuideLine> Lines(double[] cur)
        {
            List<StairGuideLine> r = new List<StairGuideLine>(); string e;
            if (Shown && Mode != 1) foreach (double[] g in Ghost) r.Add(new StairGuideLine { P = g, C = Frame, Thin = true });
            if (Mode == 1)
            {
                if (First != null)
                {
                    StairSpot s = cur == null ? null : StairPlan.Foot(First, cur, Refs, out e); double l = cur == null ? 0 : Dist(First, cur);
                    double[] b = s != null ? new double[] { First[0] + s.Dx * l, First[1] + s.Dy * l } : cur ?? First;
                    r.Add(new StairGuideLine { P = new double[] { First[0], First[1], b[0], b[1] }, C = Up, Arrow = true, Dot = 1, Text = s == null ? null : "Hướng lên, " + Deg(s) + " độ" + (s.Straight ? ", đã nắn thẳng" : "") });
                }
            }
            else if (Shown && Spot != null) r.Add(new StairGuideLine { P = new double[] { Spot.X, Spot.Y, Spot.X + Spot.Dx * Len, Spot.Y + Spot.Dy * Len }, C = Up, Arrow = true, Dot = 1, Text = Mode == 0 ? "Hướng lên" : null });
            if (Mode == 2)
            {
                if (First != null && cur != null)
                {
                    double[] p = StairPlan.LandLine(First, cur, Refs, out e); bool st = p != null && Dist(new double[] { p[2], p[3] }, cur) > 1;
                    r.Add(new StairGuideLine { P = p ?? new double[] { First[0], First[1], cur[0], cur[1] }, C = Edge, Dot = 1, Text = p == null ? null : Math.Round(Dist(First, cur)) + " mm" + (st ? ", đã nắn thẳng" : "") });
                }
                else if (First != null) r.Add(new StairGuideLine { P = new double[] { First[0], First[1], First[0], First[1] }, C = Edge, Dot = 1 });
            }
            else if (Shown && Mode == 0 && Land != null) r.Add(new StairGuideLine { P = Land, C = Edge, Text = "Mép chiếu nghỉ" });
            return r;
        }
        private static double Dist(double[] a, double[] b) { return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1])); }
        private static string Deg(StairSpot s) { double d = Math.Atan2(s.Dy, s.Dx) * 180 / Math.PI; d = Math.Round(((d % 360) + 360) % 360, 1); return (d >= 360 ? 0 : d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','); }

        /// <summary>Cắt đoạn thẳng theo khung (phóng sát thì điểm nằm rất xa, GDI+ tràn số). False = nằm ngoài hẳn.</summary>
        public static bool Clip(ref PointF a, ref PointF b, RectangleF r)
        {
            double t0 = 0, t1 = 1, dx = (double)b.X - a.X, dy = (double)b.Y - a.Y;
            double[] p = { -dx, dx, -dy, dy }, q = { a.X - r.Left, r.Right - a.X, a.Y - r.Top, r.Bottom - a.Y };
            for (int i = 0; i < 4; i++) { if (Math.Abs(p[i]) < 1e-9) { if (q[i] < 0) return false; continue; } double t = q[i] / p[i]; if (p[i] < 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t); }
            if (t0 > t1) return false; PointF c = a; a = new PointF((float)(c.X + t0 * dx), (float)(c.Y + t0 * dy)); b = new PointF((float)(c.X + t1 * dx), (float)(c.Y + t1 * dy)); return true;
        }

        /// <summary>k = tỷ lệ màn hình (1 = 100%).</summary>
        public static void Draw(Graphics g, StairGuideMap m, List<StairGuideLine> ls, float k)
        {
            RectangleF far = new RectangleF(-400, -400, m.Win.Width + 800, m.Win.Height + 800);
            using (Font f = new Font("Segoe UI", 13f * k, FontStyle.Bold, GraphicsUnit.Pixel)) foreach (StairGuideLine l in ls.OrderBy(x => x.Thin ? 0 : 1))
            {
                PointF a = m.Px(l.P[0], l.P[1]), b = m.Px(l.P[2], l.P[3]), a0 = a, b0 = b; bool seen = Clip(ref a, ref b, far);
                if (l.Thin) { if (seen) { g.SmoothingMode = SmoothingMode.None; using (Pen p = new Pen(l.C, Math.Max(1f, 1.5f * k))) g.DrawLine(p, a, b); } continue; }
                g.SmoothingMode = SmoothingMode.AntiAlias; double dx = (double)b0.X - a0.X, dy = (double)b0.Y - a0.Y, n = Math.Sqrt(dx * dx + dy * dy);
                if (seen && n > 1)
                {
                    float ux = (float)(dx / n), uy = (float)(dy / n), h = 24 * k; bool tip = l.Arrow && b == b0 && n > h; PointF e = tip ? new PointF(b.X - ux * h * .7f, b.Y - uy * h * .7f) : b;
                    using (Pen p = new Pen(Dark, 9 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, a, e); }
                    using (Pen p = new Pen(l.C, 5 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, a, e); }
                    if (tip) { float w = 11 * k; Shape(g, l.C, k, new PointF[] { b, new PointF(b.X - ux * h - uy * w, b.Y - uy * h + ux * w), new PointF(b.X - ux * h + uy * w, b.Y - uy * h - ux * w) }); }
                }
                if (l.Dot > 0 && far.Contains(a0)) { float d = 10 * k; RectangleF c = new RectangleF(a0.X - d, a0.Y - d, 2 * d, 2 * d); using (Brush x = new SolidBrush(l.C)) g.FillEllipse(x, c); using (Pen p = new Pen(Dark, 2 * k)) g.DrawEllipse(p, c); Txt(g, l.Dot.ToString(), f, c); }
                if (!string.IsNullOrEmpty(l.Text) && new RectangleF(0, 0, m.Win.Width, m.Win.Height).Contains(b0))
                {
                    SizeF s = g.MeasureString(l.Text, f); float w = s.Width + 14 * k, t = 25 * k; float x = Math.Max(2, Math.Min(m.Win.Width - w - 3, b0.X + 16 * k)), y = Math.Max(2, Math.Min(m.Win.Height - t - 3, b0.Y - 32 * k));
                    RectangleF c = new RectangleF(x, y, w, t); using (Brush q = new SolidBrush(l.C)) g.FillRectangle(q, c); using (Pen p = new Pen(Dark, 2 * k)) g.DrawRectangle(p, c.X, c.Y, c.Width, c.Height); Txt(g, l.Text, f, c);
                }
            }
        }
        private static void Shape(Graphics g, Color c, float k, PointF[] p) { using (Brush b = new SolidBrush(c)) g.FillPolygon(b, p); using (Pen q = new Pen(Dark, 2 * k)) { q.LineJoin = LineJoin.Round; g.DrawPolygon(q, p); } }
        private static void Txt(Graphics g, string s, Font f, RectangleF r) { g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; using (StringFormat q = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) using (Brush b = new SolidBrush(Dark)) g.DrawString(s, f, b, r, q); }
    }

    /// <summary>Lớp phủ trong suốt nằm đúng trên cửa sổ view. Chuột bấm xuyên qua, không giành bàn phím, không ghi gì vào dự án.</summary>
    public class StairGuideForm : Form
    {
        private StairGuideMap _m; private List<StairGuideLine> _l = new List<StairGuideLine>(); private readonly float _k = 1;
        public StairGuideForm()
        {
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = StairGuideModel.Key; TransparencyKey = StairGuideModel.Key; Text = "HDTOOL - Nét định hướng";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) _k = Math.Max(1f, g.DpiX / 96f);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x20 | 0x80000 | 0x80 | 0x08000000; return p; } }
        public void Put(StairGuideMap m, List<StairGuideLine> l) { _m = m; _l = l; if (Bounds != m.Win) Bounds = m.Win; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(StairGuideModel.Key); if (_m != null) StairGuideModel.Draw(e.Graphics, _m, _l, _k); }
    }

    /// <summary>Giữ lớp phủ bám theo view: lúc đang bấm điểm thì chạy theo chuột, xong thì hỏi Revit vị trí view qua ExternalEvent. Không biết chắc view đang ở đâu thì ẩn, không để nét nằm sai chỗ.</summary>
    internal sealed class StairGuide : IExternalEventHandler, IDisposable
    {
        private const double MM = 304.8;
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int cy, uint f);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);

        private readonly Form _tool; private readonly IntPtr _main; private readonly Document _doc; private readonly StairGuideModel _g; private readonly Timer _t = new Timer { Interval = 250 }; private readonly ExternalEvent _ev;
        private StairGuideForm _f; private UIDocument _pick; private StairGuideMap _m; private bool _wait, _bad, _dead; private int _asked; private Point _mouse;

        /// <summary>Tạo trong lúc Revit cho phép gọi API.</summary>
        public StairGuide(Form tool, IntPtr main, Document doc, StairGuideModel g) { _tool = tool; _main = main; _doc = doc; _g = g; _ev = ExternalEvent.Create(this); _t.Tick += delegate { Tick(); }; _t.Start(); }
        public Document Doc { get { return _doc; } } public bool Dead { get { return _dead; } }
        public string GetName() { return "HDTOOL - Nét định hướng cầu thang"; }

        public void Start(UIDocument u, int mode) { _pick = u; _bad = false; _g.Mode = mode; _g.First = null; _t.Interval = 30; Tick(); }
        public void First(double[] a, IList<double> refs) { _g.First = a; _g.Refs = refs ?? new double[0]; Tick(); }
        public void Stop() { _pick = null; _g.Mode = 0; _g.First = null; _t.Interval = 250; Show(null); }

        private void Tick()
        {
            if (_dead) return;
            try
            {
                if (_pick != null) { if (!_bad) try { _m = Read(_pick); } catch (Exception ex) { _bad = true; _m = null; HDToolWeb.Log("Thang, đọc vị trí view lúc đang bấm lỗi: " + ex.Message); } Show(_m); return; }
                if (!_g.Any) { Show(null); return; }
                if (IsIconic(_main) || GetAsyncKeyState(4) < 0) { Show(null); _asked = 0; }     // thu nhỏ, hoặc đang giữ con lăn để dời bản vẽ
                int now = Environment.TickCount; if (_wait) { if (now - _asked > 900) Show(null); return; }
                Point p = Cursor.Position; if (p == _mouse && _f != null && _f.Visible && now - _asked < 1000) return;
                _mouse = p; _asked = now; ExternalEventRequest r = _ev.Raise(); _wait = r == ExternalEventRequest.Accepted || r == ExternalEventRequest.Pending;
            }
            catch (Exception ex) { HDToolWeb.Log("Thang, nét định hướng lỗi: " + ex); Dispose(); }
        }

        public void Execute(UIApplication app)
        {
            _wait = false; if (_dead || _pick != null) return;
            try { UIDocument u = app.ActiveUIDocument; _m = u != null && _doc.IsValidObject && u.Document.Equals(_doc) ? Read(u) : null; Show(_g.Any && GetAsyncKeyState(4) >= 0 ? _m : null); }
            catch (Exception ex) { HDToolWeb.Log("Thang, đọc vị trí view lỗi: " + ex.Message); Show(null); }
        }

        /// <summary>Vị trí view mặt bằng đang mở; null nếu view đang mở không phải mặt bằng.</summary>
        private static StairGuideMap Read(UIDocument u)
        {
            ViewPlan v = u.ActiveGraphicalView as ViewPlan; if (v == null) return null; UIView ui = u.GetOpenUIViews().FirstOrDefault(x => x.ViewId == v.Id); if (ui == null) return null;
            Autodesk.Revit.DB.Rectangle w = ui.GetWindowRectangle(); IList<XYZ> z = ui.GetZoomCorners(); XYZ r = v.RightDirection, up = v.UpDirection; double a = z[0].DotProduct(r) * MM, b = z[1].DotProduct(r) * MM, c = z[0].DotProduct(up) * MM, d = z[1].DotProduct(up) * MM;
            StairGuideMap m = new StairGuideMap { Win = Rectangle.FromLTRB(w.Left, w.Top, w.Right, w.Bottom), X0 = Math.Min(a, b), X1 = Math.Max(a, b), Y0 = Math.Min(c, d), Y1 = Math.Max(c, d), Rx = r.X, Ry = r.Y, Ux = up.X, Uy = up.Y }; return m.Good ? m : null;
        }

        private void Show(StairGuideMap m)
        {
            if (m == null || !_g.Any || IsIconic(_main)) { if (_f != null && _f.Visible) _f.Hide(); return; }
            Point p = Cursor.Position; List<StairGuideLine> l = _g.Lines(m.Win.Contains(p) ? m.Mm(p) : null); if (l.Count == 0) { if (_f != null && _f.Visible) _f.Hide(); return; }
            if (_f == null) _f = new StairGuideForm(); _f.Put(m, l); if (!_f.Visible) _f.Show(new RevitWindowWrapper(_main));
            if (_tool.IsHandleCreated && _tool.Visible) SetWindowPos(_f.Handle, _tool.Handle, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200);   // luôn nằm dưới cửa sổ công cụ
        }

        public void Dispose() { if (_dead) return; _dead = true; _t.Dispose(); if (_f != null) { _f.Close(); _f = null; } try { _ev.Dispose(); } catch { } }
    }
}
