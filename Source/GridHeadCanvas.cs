using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace HDTool
{
    /// <summary>Khung xem trước đầu trục trên nền giấy: hình lớn = view đang chọn với cỡ mới, 2 hình nhỏ = view khác.</summary>
    public class GridHeadCanvas : Control
    {
        public GridHeadView Cur; public List<GridHeadView> Others = new List<GridHeadView>(); public GridHeadNative Native = new GridHeadNative();
        public double Dia = 7, TextH = 3.1; public List<string> NamesX = new List<string>(), NamesY = new List<string>();
        private static readonly Color Ink = Color.FromArgb(15, 23, 42), Axis = Color.FromArgb(148, 163, 184);

        public GridHeadCanvas() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }

        /// <summary>Cỡ vòng / chữ sẽ có của 1 view (view được tích hoặc đang xem thì lấy cỡ mới).</summary>
        public void SizeOf(GridHeadView v, bool cur, out double d, out double h)
        {
            if (cur || (v != null && v.Check)) { d = Dia; h = TextH; }
            else if (v != null && v.Custom) { d = v.Dia; h = v.Text; }
            else { d = Native.Dia > 0 ? Native.Dia : 10; h = Native.Text > 0 ? Native.Text : d * 0.45; }
        }

        private void Plan(Graphics g, RectangleF r, float q, double dia, double text, bool big)
        {
            Region old = g.Clip; g.IntersectClip(r); using (Brush b = new SolidBrush(Color.White)) g.FillRectangle(b, r);
            float D = (float)dia * q, u = q / 3.2f, L = r.X + Math.Max(D + 8 * u, 46 * u) + 6 * u, T = r.Y + Math.Max(D + 8 * u, 46 * u) + 4 * u, x0 = L + 34 * u, y0 = T + 30 * u;
            int nx = Math.Max(2, Math.Min(6, (int)((r.Right - 24 * u - x0) / (92 * u)) + 1)), ny = Math.Max(2, Math.Min(4, (int)((r.Bottom - 20 * u - y0) / (74 * u)) + 1));
            if (NamesX.Count > 0) nx = Math.Max(2, Math.Min(nx, NamesX.Count)); if (NamesY.Count > 0) ny = Math.Max(2, Math.Min(ny, NamesY.Count));
            float sx = (r.Right - 34 * u - x0) / (nx - 1), sy = Math.Min(96 * u, (r.Bottom - 26 * u - y0) / (ny - 1));
            using (Pen p = new Pen(Axis, 1)) using (Pen ring = new Pen(Ink, big ? 1.4f : 1f)) using (Pen wall = new Pen(Color.FromArgb(71, 85, 105), 4 * u)) using (Brush col = new SolidBrush(Color.FromArgb(51, 65, 85)))
            using (Pen duct = new Pen(Color.FromArgb(96, 165, 250), 13 * u))
            {
                p.DashPattern = new float[] { 10, 3, 2, 3 };
                for (int i = 0; i < nx; i++) { float x = x0 + i * sx; g.DrawLine(p, x, T, x, r.Bottom - 8 * u); Head(g, ring, x, T - D / 2, D, Name(NamesX, i, "X."), dia, text, q); }
                for (int j = 0; j < ny; j++) { float y = y0 + j * sy; g.DrawLine(p, L, y, r.Right - 10 * u, y); Head(g, ring, L - D / 2, y, D, Name(NamesY, j, "Y."), dia, text, q); }
                g.DrawRectangle(wall, x0, y0, (nx - 1) * sx, (ny - 1) * sy); g.DrawLine(duct, x0 + 16 * u, y0 + sy * 0.45f, x0 + (nx - 1) * sx - 16 * u, y0 + sy * 0.45f);
                for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) g.FillRectangle(col, x0 + i * sx - 5 * u, y0 + j * sy - 5 * u, 10 * u, 10 * u);
            }
            g.Clip = old;
        }

        private static string Name(List<string> l, int i, string pre) { return i < l.Count ? l[i] : pre + (i + 1); }

        private void Head(Graphics g, Pen ring, float cx, float cy, float D, string s, double dia, double text, float q)
        {
            g.DrawEllipse(ring, cx - D / 2, cy - D / 2, D, D);
            float em = (float)(text / 0.716 * q); if (em < 2) return;
            string font = Native.Font; float k = (float)GridHeadCalc.WidthScale(s, dia, text, font);
            GraphicsState st = g.Save(); g.TranslateTransform(cx, cy); g.ScaleTransform(k, 1);
            using (Font f = new Font(font, em, GraphicsUnit.Pixel)) using (Brush b = new SolidBrush(Ink)) using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddString(s, f.FontFamily, 0, em, PointF.Empty, StringFormat.GenericTypographic); RectangleF bb = gp.GetBounds();
                g.TranslateTransform(-bb.X - bb.Width / 2, -bb.Y - bb.Height / 2); g.FillPath(b, gp);
            }
            g.Restore(st);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(HDToolTheme.Surface);
            if (Width < 200 || Height < 100) return;
            int sw = Others.Count > 0 ? Math.Min(300, Width / 3) : 0; double d, h;
            SizeOf(Cur, true, out d, out h); Plan(g, new RectangleF(8, 4, Width - sw - 16, Height - 12), 3.2f, d, h, true);
            int n = Math.Min(2, Others.Count); if (n == 0) return;
            using (Pen p = new Pen(HDToolTheme.Line)) g.DrawLine(p, Width - sw - 2, 0, Width - sw - 2, Height);
            int bh = Height / 2;
            for (int i = 0; i < n; i++)
            {
                GridHeadView v = Others[i]; SizeOf(v, false, out d, out h); int y = i * bh;
                string tail = v.Check ? "Cùng đổi" : "Giữ nguyên"; Color c = v.Check ? HDToolTheme.Accent : HDToolTheme.Ok;
                int tw = TextRenderer.MeasureText(tail, HDToolTheme.BodyBold).Width;
                TextRenderer.DrawText(g, tail, HDToolTheme.BodyBold, new Rectangle(Width - tw - 6, y + 2, tw + 2, 22), c, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, (v.Sheet.Length > 0 ? v.Sheet + " · " : "") + v.Name, HDToolTheme.Caption, new Rectangle(Width - sw + 6, y + 2, sw - tw - 16, 22), HDToolTheme.Text2, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                Plan(g, new RectangleF(Width - sw + 6, y + 26, sw - 12, bh - 32), 1.6f, d, h, false);
            }
        }
    }
}
