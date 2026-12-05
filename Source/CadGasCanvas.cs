using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace HDTool
{
    /// <summary>Khung xem trước mạng ống gas: mặt bằng 2D (kéo = di chuyển, lăn = phóng to) và 3D (Shift + kéo = xoay).</summary>
    public class CadGasCanvas : Control
    {
        public GasNetwork Network;
        public Func<GasRun, string> TypeNameOf;
        public Func<string, Color> TypeColor;
        public double ElevationMm = 2800;
        public int SelectedRun = -1;
        public bool Is3D;
        public event Action<int> RunClicked;
        private static readonly Color Bg = Color.FromArgb(16, 21, 31);

        private double _sc = 1, _ox, _oy, _yaw = -0.6, _pitch = 0.75;
        private Point _last; private bool _drag, _moved;
        private readonly ToolTip _tip = new ToolTip();
        private int _hover = -1;

        public CadGasCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(16, 21, 31);
            Cursor = Cursors.Hand;
        }

        private PointF Proj(double x, double y, double z)
        {
            double X = x, Y = y;
            if (Is3D)
            {
                double c = Math.Cos(_yaw), s = Math.Sin(_yaw);
                X = x * c - y * s;
                double yy = x * s + y * c;
                Y = yy * Math.Cos(_pitch) + z * Math.Sin(_pitch);
            }
            return new PointF((float)(X * _sc + _ox), (float)(-Y * _sc + _oy));
        }

        private PointF S(GasP p) { return Proj(p.X, p.Y, Is3D ? ElevationMm : 0); }

        public void Fit()
        {
            if (Network == null || Network.Runs.Count == 0 || Width < 10 || Height < 10) { Invalidate(); return; }
            Fit(Network.Runs.SelectMany(r => r.Pts));
        }

        public void FitRun(int id)
        {
            if (Network == null || id < 0 || id >= Network.Runs.Count) return;
            Fit(Network.Runs[id].Pts);
            _sc = Math.Min(_sc, 0.12 * DeviceDpi / 96.0);
            Center(Network.Runs[id].Pts);
            Invalidate();
        }

        private void Fit(IEnumerable<GasP> pts)
        {
            List<GasP> l = pts.ToList(); if (l.Count == 0) return;
            _sc = 1; _ox = 0; _oy = 0;
            List<PointF> q = l.Select(S).ToList();
            float x0 = q.Min(p => p.X), x1 = q.Max(p => p.X), y0 = q.Min(p => p.Y), y1 = q.Max(p => p.Y);
            _sc = Math.Min((Width - 40) / Math.Max(1f, x1 - x0), (Height - 40) / Math.Max(1f, y1 - y0));
            if (_sc > 1) _sc = 1;
            Center(l);
            Invalidate();
        }

        private void Center(List<GasP> l)
        {
            _ox = 0; _oy = 0;
            List<PointF> q = l.Select(S).ToList();
            float x0 = q.Min(p => p.X), x1 = q.Max(p => p.X), y0 = q.Min(p => p.Y), y1 = q.Max(p => p.Y);
            _ox = Width / 2.0 - (x0 + x1) / 2.0; _oy = Height / 2.0 - (y0 + y1) / 2.0;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = DeviceDpi / 96f;
            using (Font f = new Font("Segoe UI", 8.5f))
            using (Brush hint = new SolidBrush(Color.FromArgb(138, 147, 168)))
            {
                g.DrawString(Is3D ? "3D · Shift + kéo chuột để xoay · lăn chuột phóng to" : "MẶT BẰNG 2D · kéo chuột di chuyển · lăn chuột phóng to · bấm đúp: vừa khung", f, hint, 8, 6);
                if (Network == null || Network.Runs.Count == 0)
                {
                    g.DrawString("Chưa có tuyến ống. Chọn CAD Link, layer rồi bấm [Quét Toàn Bộ CAD].", f, hint, 8, 26);
                    return;
                }
                // Ghi chú + mũi tên (chỉ 2D)
                if (!Is3D)
                {
                    using (Pen lp = new Pen(Color.FromArgb(90, 200, 210, 230), 1))
                    using (Brush tb = new SolidBrush(Color.FromArgb(253, 224, 71)))
                    using (Brush tp = new SolidBrush(Color.FromArgb(253, 186, 116)))
                        foreach (GasRawText t in Network.SizeTexts)
                        {
                            PointF p = S(t.Pos);
                            foreach (GasP a in t.Arrows) { PointF q = S(a); g.DrawLine(lp, p, q); g.FillEllipse(tb, q.X - 2.5f * k, q.Y - 2.5f * k, 5 * k, 5 * k); }
                            g.DrawString(t.Content, f, t.Arrows.Count > 0 ? tb : tp, p.X + 3, p.Y - 14 * k);
                        }
                }
                // Ống
                foreach (GasRun r in Network.Runs)
                {
                    string tn = TypeNameOf != null ? TypeNameOf(r) : "";
                    bool bad = string.IsNullOrEmpty(tn);
                    Color c = bad ? Color.FromArgb(255, 77, 77) : (TypeColor != null ? TypeColor(tn) : Color.FromArgb(96, 165, 250));
                    PointF[] pts = r.Pts.Select(S).ToArray();
                    if (pts.Length < 2) continue;
                    if (r.Id == SelectedRun || r.Id == _hover)
                        using (Pen hp = new Pen(Color.FromArgb(r.Id == SelectedRun ? 110 : 60, 255, 255, 255), 11 * k)) { hp.LineJoin = LineJoin.Round; g.DrawLines(hp, pts); }
                    using (Pen p = new Pen(c, (r.Id == SelectedRun ? 5 : 3) * k))
                    {
                        p.LineJoin = LineJoin.Round;
                        if (bad) p.DashPattern = new float[] { 3, 2 };
                        g.DrawLines(p, pts);
                    }
                    using (Brush eb = new SolidBrush(Color.FromArgb(229, 231, 235)))
                        for (int i = 1; i + 1 < pts.Length; i++) g.FillEllipse(eb, pts[i].X - 2.6f * k, pts[i].Y - 2.6f * k, 5.2f * k, 5.2f * k);
                }
                // Refnet
                foreach (GasJunction j in Network.Junctions)
                {
                    PointF p = S(j.Center);
                    Color c = j.Legs.Count != 3 ? Color.FromArgb(255, 77, 77) : (j.FromBlock ? Color.FromArgb(255, 176, 32) : Color.FromArgb(34, 211, 238));
                    using (Brush b = new SolidBrush(c)) g.FillEllipse(b, p.X - 5 * k, p.Y - 5 * k, 10 * k, 10 * k);
                    GasLeg inL = j.Get(GasLegRole.Inlet);
                    if (inL != null)
                        using (Pen ap = new Pen(c, 2 * k))
                        {
                            PointF a = S(inL.P), b2 = S(inL.P + inL.Dir * (18 / Math.Max(1e-6, _sc)));
                            ap.CustomStartCap = new AdjustableArrowCap(4, 4);
                            g.DrawLine(ap, a, b2);
                        }
                }
                // Chú thích
                string[] lg = { "Ống chưa có size (chọn tay)", "Refnet theo block CAD", "Refnet tool tự đặt", "Mũi tên: hướng vào từ dàn nóng" };
                Color[] lc = { Color.FromArgb(255, 77, 77), Color.FromArgb(255, 176, 32), Color.FromArgb(34, 211, 238), Color.FromArgb(200, 200, 200) };
                float y = Height - (lg.Length * 16 + 10) * k;
                using (Brush bg = new SolidBrush(Color.FromArgb(200, 16, 21, 31))) g.FillRectangle(bg, 6, y - 4, 230 * k, (lg.Length * 16 + 8) * k);
                for (int i = 0; i < lg.Length; i++)
                {
                    using (Brush b = new SolidBrush(lc[i])) g.FillRectangle(b, 12, y + i * 16 * k + 5 * k, 14 * k, 4 * k);
                    g.DrawString(lg[i], f, hint, 32 * k, y + i * 16 * k);
                }
            }
        }

        private int HitRun(Point m)
        {
            if (Network == null) return -1;
            int best = -1; double bd = 8 * DeviceDpi / 96.0;
            foreach (GasRun r in Network.Runs)
            {
                for (int i = 0; i + 1 < r.Pts.Count; i++)
                {
                    PointF a = S(r.Pts[i]), b = S(r.Pts[i + 1]);
                    double t, d = CadGasService.DistToRun(new GasP(m.X, m.Y), new List<GasP> { new GasP(a.X, a.Y), new GasP(b.X, b.Y) });
                    t = 0;
                    if (d < bd) { bd = d; best = r.Id; }
                }
            }
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); _drag = true; _moved = false; _last = e.Location; Cursor = Cursors.SizeAll; }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); _drag = false; Cursor = Cursors.Hand;
            if (!_moved && e.Button == MouseButtons.Left)
            {
                int h = HitRun(e.Location);
                if (h >= 0) { SelectedRun = h; Invalidate(); if (RunClicked != null) RunClicked(h); }
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag)
            {
                int dx = e.X - _last.X, dy = e.Y - _last.Y;
                if (Math.Abs(dx) + Math.Abs(dy) > 2) _moved = true;
                if (Is3D && (ModifierKeys & Keys.Shift) != 0) { _yaw += dx * 0.01; _pitch = Math.Max(0.15, Math.Min(1.45, _pitch + dy * 0.01)); }
                else { _ox += dx; _oy += dy; }
                _last = e.Location; Invalidate(); return;
            }
            int hv = HitRun(e.Location);
            if (hv != _hover)
            {
                _hover = hv; Invalidate();
                if (hv >= 0 && Network != null)
                {
                    GasRun r = Network.Runs[hv];
                    string tn = TypeNameOf != null ? TypeNameOf(r) : "";
                    _tip.Show(string.Format("Tuyến {0} · {1} · {2:0.00} m", hv + 1, string.IsNullOrEmpty(tn) ? "CHƯA CÓ SIZE" : tn, r.LengthMm / 1000.0), this, e.X + 14, e.Y + 12, 3000);
                }
                else _tip.Hide(this);
            }
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            double f = e.Delta > 0 ? 1.2 : 1 / 1.2;
            _ox = e.X - (e.X - _ox) * f; _oy = e.Y - (e.Y - _oy) * f; _sc *= f;
            Invalidate();
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); Fit(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
    }
}
