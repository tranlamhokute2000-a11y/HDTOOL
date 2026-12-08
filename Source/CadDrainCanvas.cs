using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace HDTool
{
    /// <summary>
    /// Mặt bằng ống thoát nước: màu theo hệ (SP / WP / RWP / VP), mũi tên hướng chảy, ▲ điểm cao nhất, ▼ điểm cuối, ký hiệu loại đầu thoát.
    /// Chế độ: 0 Xem · 1 Điểm cao nhất · 2 Điểm cuối · 3 Đảo hướng · 4 Gán đầu thoát. Kéo = pan, lăn = zoom, 3D: Shift + kéo xoay.
    /// </summary>
    public class CadDrainCanvas : Control
    {
        public DrainModel Model;
        public bool Is3D;
        public int Mode;                 // 0..6
        public int FixBrush = CadDrainService.FIX_SAN;
        public int SelectedPiece = -1;
        public event Action<int> PieceClicked;                       // id đoạn (chế độ Xem / Đảo hướng)
        public event Action<WNode, Point, MouseButtons> NodeClicked; // nút đầu ống / nút bất kỳ (theo chế độ)
        public event Action<DrainJoinAsk, Point> JoinClicked;        // bấm điểm giao (? / = / ≠): chọn cùng tuyến hay tách rời
        private GasP? _focusPt;
        public event Action<GasP, Point> PointClicked;               // chế độ Trục đứng: bấm chỗ trống (toạ độ mm, mặt bằng 2D)

        private double _sc = 1, _ox, _oy, _yaw = -0.6, _pitch = 0.75;
        private Point _last, _down; private bool _drag, _moved;
        private readonly ToolTip _tip = new ToolTip();
        private int _hover = -1; private WNode _hoverNode;
        private readonly Timer _flashT = new Timer { Interval = 60 };
        private int _flashTick;

        public static readonly Color[] SysCol = { Color.FromArgb(146, 64, 14), Color.FromArgb(22, 163, 74), Color.FromArgb(37, 99, 235), Color.FromArgb(147, 51, 234) };

        public CadDrainCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(250, 250, 252);
            _flashT.Tick += (s, e) => { if (++_flashTick >= 45) _flashT.Stop(); Invalidate(); };
            Cursor = Cursors.Hand;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _flashT.Stop(); _flashT.Dispose(); _tip.Dispose(); }
            base.Dispose(disposing);
        }

        private WaterNetwork Net { get { return Model != null ? Model.Net : null; } }

        private double Z(WNode n)
        {
            double z;
            return Model != null && Model.Zc.TryGetValue(n, out z) ? z : 0;
        }

        private PointF Proj(double x, double y, double z)
        {
            double X = x, Y = y;
            if (Is3D)
            {
                double c = Math.Cos(_yaw), s = Math.Sin(_yaw);
                X = x * c - y * s;
                double yy = x * s + y * c;
                Y = yy * Math.Cos(_pitch) + z * 4 * Math.Sin(_pitch);   // phóng đại cao độ x4 để thấy độ dốc
            }
            return new PointF((float)(X * _sc + _ox), (float)(-Y * _sc + _oy));
        }

        private PointF S(WNode n) { return Proj(n.P.X, n.P.Y, Is3D ? Z(n) : 0); }

        public void Fit()
        {
            if (Net == null || Net.Pieces.Count == 0 || Width < 80 || Height < 100) { Invalidate(); return; }
            List<WNode> l = Net.Live.SelectMany(p => new[] { p.N1, p.N2 }).ToList();
            if (l.Count == 0) l = Net.Pieces.SelectMany(p => new[] { p.N1, p.N2 }).ToList();
            FitNodes(l, 1);
        }

        public void FocusPiece(int id)
        {
            _focusPt = null;
            if (Net == null || id < 0 || id >= Net.Pieces.Count) return;
            WPiece p = Net.Pieces[id];
            _sc = 1; _ox = 0; _oy = 0;
            PointF a = S(p.N1), b = S(p.N2);
            float cx = (a.X + b.X) / 2, cy = (a.Y + b.Y) / 2;
            double span = Math.Max(2400, p.Len * 1.4);
            _sc = Math.Min(0.5, Math.Min(Width, Height) / span);
            a = S(p.N1); b = S(p.N2);
            _ox = Width / 2.0 - (a.X + b.X) / 2; _oy = Height / 2.0 - (a.Y + b.Y) / 2;
            Invalidate();
        }

        private void FitNodes(List<WNode> l, double maxSc)
        {
            _sc = 1; _ox = 0; _oy = 0;
            List<PointF> q = l.Select(S).ToList();
            float x0 = q.Min(p => p.X), x1 = q.Max(p => p.X), y0 = q.Min(p => p.Y), y1 = q.Max(p => p.Y);
            _sc = Math.Min((Width - 48) / Math.Max(1f, x1 - x0), (Height - 90) / Math.Max(1f, y1 - y0));
            if (_sc > maxSc) _sc = maxSc;
            q = l.Select(S).ToList();
            x0 = q.Min(p => p.X); x1 = q.Max(p => p.X); y0 = q.Min(p => p.Y); y1 = q.Max(p => p.Y);
            _ox = Width / 2.0 - (x0 + x1) / 2.0; _oy = Height / 2.0 - (y0 + y1) / 2.0;
            Invalidate();
        }

        /// <summary>Phóng tới 1 điểm (mm) và nháy vòng tròn tại đó (bấm dòng cảnh báo).</summary>
        public void FocusPoint(GasP p)
        {
            _sc = 1; _ox = 0; _oy = 0;
            _sc = Math.Min(0.5, Math.Min(Width, Height) / 3000.0);
            PointF a = Proj(p.X, p.Y, 0);
            _ox = Width / 2.0 - a.X; _oy = Height / 2.0 - a.Y;
            _focusPt = p; SelectedPiece = -1; Flash();
        }

        public Point ScreenOf(GasP p) { PointF a = Proj(p.X, p.Y, 0); return new Point((int)a.X, (int)a.Y); }

        public void Flash() { _flashTick = 0; _flashT.Stop(); _flashT.Start(); Invalidate(); }

        private Color PieceColor(WPiece p)
        {
            if (p.Gray) return HDToolTheme.IsDark ? Color.FromArgb(84, 90, 104) : Color.FromArgb(190, 192, 198);
            if (string.IsNullOrEmpty(p.Eff)) return Color.FromArgb(230, 50, 40);
            return SysCol[Math.Max(0, Math.Min(3, p.Sys))];
        }

        private static readonly string[] ModeHints = {
            "Lăn: zoom · Kéo: pan · Bấm đúp: vừa khung · Bấm ống: xem dòng · Bấm ? điểm giao: cùng tuyến / tách rời · Chuột phải đầu ống: điểm cao nhất / điểm cuối / loại đầu thoát",
            "ĐIỂM CAO NHẤT · Bấm đầu ống (hoặc nút) cao nhất của cụm rồi nhập cao độ ĐÁY ống so với tầng",
            "ĐIỂM CUỐI · Bấm đầu xả của cụm: ống ngang dừng tại đây, các đoạn khác tự suy hướng chảy về điểm này",
            "ĐẢO HƯỚNG · Bấm vào đoạn ống có mũi tên sai để đảo hướng chảy cục bộ (bấm lại để trả về)",
            "GÁN ĐẦU THOÁT · Chọn loại ở thanh dưới rồi bấm đầu ống: gán loại đó (bấm lại = bỏ). Kéo khung không áp dụng",
            "ĐIỂM THÔNG TẮC · Bấm đầu ống để bật / tắt thông tắc (kéo dài 200mm + chếch 45° + ống 50mm + nắp). Tool tự đặt ở đầu tuyến chính thoát xí / thoát sàn",
            "TRỤC ĐỨNG · Bấm ▼ điểm cuối để bật / tắt trục; bấm vào vòng tròn ký hiệu trục (hoặc chỗ bất kỳ) để đặt trục cho điểm cuối gần nhất. Ống ngang vào Y 45° + 1 chếch 45°" };

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            bool dk = HDToolTheme.IsDark;
            g.Clear(dk ? Color.FromArgb(17, 20, 28) : Color.FromArgb(250, 250, 252));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = DeviceDpi / 96f;
            using (Font f = new Font("Segoe UI", 8.5f))
            using (Font fs = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            using (Brush hint = new SolidBrush(dk ? Color.FromArgb(150, 158, 178) : Color.FromArgb(120, 120, 128)))
            {
                string hs = ModeHints[Math.Max(0, Math.Min(6, Mode))] + (Is3D ? " · 3D: Shift + kéo xoay (cao độ phóng x4)" : "");
                float hw = Math.Max(60, Width - 16 * k);
                SizeF hsz = g.MeasureString(hs, f, (int)hw);
                if (Mode > 0)
                    using (Brush hb = new SolidBrush(Color.FromArgb(235, 79, 70, 229))) g.FillRectangle(hb, 4 * k, 3 * k, hsz.Width + 8 * k, hsz.Height + 4 * k);
                g.DrawString(hs, f, Mode > 0 ? Brushes.White : hint, new RectangleF(8 * k, 5 * k, hw, hsz.Height + 2));
                if (Net == null || Net.Pieces.Count == 0)
                {
                    g.DrawString("Chưa có tuyến ống. Chọn CAD Link rồi bấm [Quét Toàn Bộ CAD].", f, hint, 8 * k, 30 * k);
                    return;
                }
                // Ống
                foreach (WPiece p in Net.Pieces)
                {
                    PointF a = S(p.N1), b = S(p.N2);
                    if (p.Id == SelectedPiece || p.Id == _hover)
                        using (Pen hp = new Pen(Color.FromArgb(p.Id == SelectedPiece ? 120 : 60, 0, 122, 255), 10 * k)) { hp.StartCap = hp.EndCap = LineCap.Round; g.DrawLine(hp, a, b); }
                    if (Model.Flip.Contains(p))
                        using (Pen fp = new Pen(Color.FromArgb(110, 255, 140, 0), 8 * k)) { fp.StartCap = fp.EndCap = LineCap.Round; g.DrawLine(fp, a, b); }
                    using (Pen pp = new Pen(PieceColor(p), (p.Gray ? 1.5f : 3f) * k))
                    {
                        pp.StartCap = pp.EndCap = LineCap.Round;
                        if (p.Gray || string.IsNullOrEmpty(p.Eff)) pp.DashPattern = new float[] { 3, 2 };
                        else if (p.Sys == CadDrainService.VP) pp.DashPattern = new float[] { 6, 2 };
                        g.DrawLine(pp, a, b);
                    }
                    // mũi tên hướng chảy
                    int d; Model.Dir.TryGetValue(p, out d);
                    if (d != 0 && !p.Gray)
                    {
                        float L = (float)Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                        if (L > 22 * k)
                        {
                            PointF from = d > 0 ? a : b, to = d > 0 ? b : a;
                            float ux = (to.X - from.X) / L, uy = (to.Y - from.Y) / L;
                            PointF m = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                            float s = 6 * k;
                            PointF[] tri = { new PointF(m.X + ux * s, m.Y + uy * s), new PointF(m.X - ux * s - uy * s * 0.7f, m.Y - uy * s + ux * s * 0.7f), new PointF(m.X - ux * s + uy * s * 0.7f, m.Y - uy * s - ux * s * 0.7f) };
                            using (Brush ab = new SolidBrush(Model.Flip.Contains(p) ? Color.FromArgb(234, 88, 12) : PieceColor(p))) g.FillPolygon(ab, tri);
                        }
                    }
                }
                // Ống đứng (3D)
                if (Is3D)
                    foreach (WEnd en in Net.Ends)
                        if (Model.HasRiser(en))
                        {
                            PointF a = S(en.N), b = Proj(en.N.P.X, en.N.P.Y, Model.TopOf(en.N));
                            using (Pen pp = new Pen(PieceColor(en.P), 3f * k)) g.DrawLine(pp, a, b);
                        }
                // Nhãn size (2D)
                if (!Is3D && _sc > 0.035)
                    using (Brush tb = new SolidBrush(dk ? Color.FromArgb(222, 226, 236) : Color.FromArgb(60, 60, 67)))
                        foreach (WPiece p in Net.Live)
                        {
                            if (string.IsNullOrEmpty(p.Eff) || p.Len * _sc < 40 * k) continue;
                            PointF m = S(p.N1); PointF m2 = S(p.N2);
                            g.DrawString(p.Eff, fs, tb, (m.X + m2.X) / 2 + 4 * k, (m.Y + m2.Y) / 2 - 14 * k);
                        }
                // Đầu ống: loại đầu thoát
                foreach (WEnd en in Net.Ends)
                {
                    PointF p = S(en.N);
                    DrainEndCfg c; Model.Ends.TryGetValue(en.N, out c);
                    bool riser = Model.HasRiser(en);
                    Color ec = riser ? Color.FromArgb(13, 148, 136) : Color.FromArgb(150, 150, 158);
                    if (en.N == _hoverNode)
                        using (Brush hb = new SolidBrush(Color.FromArgb(70, 99, 102, 241))) g.FillEllipse(hb, p.X - 13 * k, p.Y - 13 * k, 26 * k, 26 * k);
                    using (Pen ep = new Pen(ec, (riser ? 2f : 1.4f) * k)) g.DrawEllipse(ep, p.X - 6 * k, p.Y - 6 * k, 12 * k, 12 * k);
                    if (c != null && !string.IsNullOrEmpty(c.Block))
                        using (Pen bp = new Pen(Color.FromArgb(140, 100, 116, 139), 1f * k) { DashPattern = new float[] { 2, 2 } }) g.DrawRectangle(bp, p.X - 9 * k, p.Y - 9 * k, 18 * k, 18 * k);
                    if (riser && c != null)
                    {
                        string t = CadDrainService.FixShort[c.Fix];
                        SizeF ts = g.MeasureString(t, fs);
                        using (Brush b = new SolidBrush(ec)) g.FillRectangle(b, p.X + 7 * k, p.Y - 16 * k, ts.Width + 4 * k, ts.Height);
                        g.DrawString(t, fs, Brushes.White, p.X + 9 * k, p.Y - 16 * k);
                    }
                }
                // VP nối T vào ống thoát
                using (Font ft3 = new Font("Segoe UI", 7f, FontStyle.Bold))
                    foreach (DrainVpJoin j in Model.VpJoins)
                    {
                        Color vc = SysCol[CadDrainService.VP];
                        double zd = Model.DrainZAt(j), zv; Model.Zc.TryGetValue(j.End.N, out zv);
                        PointF b0 = Proj(j.P.X, j.P.Y, Is3D && !double.IsNaN(zd) ? zd : 0);
                        if (Is3D) using (Pen vp2 = new Pen(vc, 2.5f * k)) g.DrawLine(vp2, b0, Proj(j.P.X, j.P.Y, zv));
                        using (Brush vb = new SolidBrush(vc)) g.FillRectangle(vb, b0.X - 6 * k, b0.Y - 6 * k, 12 * k, 12 * k);
                        SizeF ts3 = g.MeasureString("T", ft3);
                        g.DrawString("T", ft3, Brushes.White, b0.X - ts3.Width / 2, b0.Y - ts3.Height / 2);
                    }
                // Điểm giao cần hỏi: ? chưa trả lời · = cùng 1 tuyến · ≠ tách rời
                if (!Is3D)
                    using (Font fq = new Font("Segoe UI", 8f, FontStyle.Bold))
                        foreach (DrainJoinAsk a in Model.Asks)
                        {
                            PointF q = Proj(a.P.X, a.P.Y, 0);
                            Color qc = a.Ans == 0 ? Color.FromArgb(220, 38, 38) : a.Ans == 1 ? Color.FromArgb(22, 163, 74) : Color.FromArgb(100, 116, 139);
                            string qs = a.Ans == 0 ? "?" : a.Ans == 1 ? "=" : "≠";
                            float rq = (a.Ans == 0 ? 10 : 8) * k;
                            using (Brush qb = new SolidBrush(qc)) g.FillEllipse(qb, q.X - rq, q.Y - rq, 2 * rq, 2 * rq);
                            g.DrawEllipse(Pens.White, q.X - rq, q.Y - rq, 2 * rq, 2 * rq);
                            SizeF qz = g.MeasureString(qs, fq);
                            g.DrawString(qs, fq, Brushes.White, q.X - qz.Width / 2, q.Y - qz.Height / 2);
                        }
                // Ký hiệu trục CAD (chế độ Trục đứng) + trục đứng đã gán
                if (Mode == 6 && !Is3D)
                    using (Pen mp = new Pen(Color.FromArgb(150, 100, 116, 139), 1f * k) { DashPattern = new float[] { 3, 2 } })
                        foreach (KeyValuePair<GasP, double> mk in Model.StackMarks)
                        {
                            PointF c = Proj(mk.Key.X, mk.Key.Y, 0); float rr = Math.Max(4 * k, (float)(mk.Value * _sc));
                            g.DrawEllipse(mp, c.X - rr, c.Y - rr, 2 * rr, 2 * rr);
                        }
                Color stc = Color.FromArgb(190, 24, 93);
                using (Font ft2 = new Font("Segoe UI", 7f, FontStyle.Bold))
                    foreach (DrainCluster cl in Model.Clusters)
                    {
                        if (cl.Stack == null || cl.Out == null) continue;
                        double zo = Is3D ? Z(cl.Out) : 0; GasP stk = cl.Stack.Value;
                        PointF o = S(cl.Out), sp = Proj(stk.X, stk.Y, zo);
                        using (Pen lp = new Pen(stc, 2f * k) { DashPattern = new float[] { 2, 1.5f } }) g.DrawLine(lp, o, sp);
                        if (Is3D)
                            using (Pen vp = new Pen(stc, 3f * k)) g.DrawLine(vp, Proj(stk.X, stk.Y, Model.StackBotMm), Proj(stk.X, stk.Y, Model.StackTopMm));
                        float rr = 8 * k;
                        using (Brush sb = new SolidBrush(stc)) g.FillEllipse(sb, sp.X - rr, sp.Y - rr, 2 * rr, 2 * rr);
                        g.DrawEllipse(Pens.White, sp.X - rr + 2 * k, sp.Y - rr + 2 * k, 2 * rr - 4 * k, 2 * rr - 4 * k);
                        SizeF ts = g.MeasureString("TĐ", ft2);
                        g.DrawString("TĐ", ft2, Brushes.White, sp.X - ts.Width / 2, sp.Y - ts.Height / 2);
                    }
                // Trục đứng thông hơi: chấm xanh lá "TH" tại đầu ống VP
                Color vsc = Color.FromArgb(22, 128, 61);
                using (Font ft3 = new Font("Segoe UI", 7f, FontStyle.Bold))
                    foreach (WEnd ve in Model.VpStacks)
                    {
                        double zv = Is3D && Model.Zc.ContainsKey(ve.N) ? Z(ve.N) : 0;
                        GasP ax = Model.VpStackAxis(ve);
                        PointF sp = Proj(ax.X, ax.Y, zv);
                        using (Pen lp = new Pen(vsc, 2f * k) { DashPattern = new float[] { 2, 1.5f } }) g.DrawLine(lp, Proj(ve.N.P.X, ve.N.P.Y, zv), sp);
                        if (Is3D)
                            using (Pen vp = new Pen(vsc, 3f * k)) g.DrawLine(vp, Proj(ax.X, ax.Y, Model.StackBotMm), Proj(ax.X, ax.Y, Model.StackTopMm));
                        float rr = 8 * k;
                        using (Brush sb = new SolidBrush(vsc)) g.FillEllipse(sb, sp.X - rr, sp.Y - rr, 2 * rr, 2 * rr);
                        g.DrawEllipse(Pens.White, sp.X - rr + 2 * k, sp.Y - rr + 2 * k, 2 * rr - 4 * k, 2 * rr - 4 * k);
                        SizeF ts = g.MeasureString("TH", ft3);
                        g.DrawString("TH", ft3, Brushes.White, sp.X - ts.Width / 2, sp.Y - ts.Height / 2);
                    }
                // Thông tắc: đoạn kéo dài 200mm phía sau + ô nắp cam
                using (Font ft = new Font("Segoe UI", 7f, FontStyle.Bold))
                    foreach (WEnd en in Net.Ends)
                    {
                        if (!Model.HasClean(en)) continue;
                        WNode o = en.P.OtherNode(en.N);
                        GasP d = (en.N.P - o.P).Unit;
                        PointF a = S(en.N), b = Proj(en.N.P.X + d.X * 200, en.N.P.Y + d.Y * 200, Is3D ? Z(en.N) : 0);
                        float L = (float)Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                        if (L < 14 * k) { float s2 = 14 * k / Math.Max(0.1f, L); b = new PointF(a.X + (b.X - a.X) * s2, a.Y + (b.Y - a.Y) * s2); }
                        Color tc = Color.FromArgb(234, 88, 12);
                        using (Pen tp = new Pen(tc, 2.2f * k) { DashPattern = new float[] { 2, 1.5f } }) g.DrawLine(tp, a, b);
                        using (Brush tb2 = new SolidBrush(tc)) g.FillRectangle(tb2, b.X - 5 * k, b.Y - 5 * k, 10 * k, 10 * k);
                        g.DrawString("TT", ft, Brushes.White, b.X - 5 * k, b.Y - 6 * k);
                    }
                // Điểm cao nhất / điểm cuối
                for (int i = 0; i < Model.Clusters.Count; i++)
                {
                    DrainCluster cl = Model.Clusters[i];
                    if (cl.High != null) Marker(g, S(cl.High), true, "▲ Cụm " + (i + 1) + (double.IsNaN(cl.HighMm) ? "" : " đáy " + cl.HighMm.ToString("0")), fs, k);
                    if (cl.Out != null) Marker(g, S(cl.Out), false, "▼ Cụm " + (i + 1) + " cuối" + (Model.Zc.ContainsKey(cl.Out) ? " đáy " + Model.Bottom(cl.Out.Pcs[0], cl.Out).ToString("0") : ""), fs, k);
                }
                // Giao vượt
                using (Pen gp = new Pen(Color.FromArgb(120, 120, 128), 1.2f * k))
                    foreach (WCross c in Net.Crosses) { PointF p = Proj(c.P.X, c.P.Y, 0); if (!Is3D) g.DrawEllipse(gp, p.X - 4 * k, p.Y - 4 * k, 8 * k, 8 * k); }

                DrawFocus(g, k);
                if (_focusPt.HasValue)
                {
                    PointF fp = Proj(_focusPt.Value.X, _focusPt.Value.Y, 0);
                    double ph = _flashT.Enabled ? (Math.Sin(_flashTick * 0.55) + 1) / 2 : 0.55;
                    float rr = (float)(18 + 8 * ph) * k;
                    using (Pen ring = new Pen(Color.FromArgb((int)(120 + 120 * ph), 255, 140, 0), 3f * k)) g.DrawEllipse(ring, fp.X - rr, fp.Y - rr, 2 * rr, 2 * rr);
                }

                // Chú thích
                List<KeyValuePair<string, Color>> lg = new List<KeyValuePair<string, Color>>();
                foreach (int s in Net.Live.Select(p => p.Sys).Distinct().OrderBy(q => q)) lg.Add(new KeyValuePair<string, Color>(CadDrainService.SysVi[Math.Max(0, Math.Min(3, s))], SysCol[Math.Max(0, Math.Min(3, s))]));
                lg.Add(new KeyValuePair<string, Color>("Chưa có size", Color.FromArgb(230, 50, 40)));
                lg.Add(new KeyValuePair<string, Color>("▲ Điểm cao nhất", Color.FromArgb(220, 38, 38)));
                lg.Add(new KeyValuePair<string, Color>("▼ Điểm cuối", Color.FromArgb(79, 70, 229)));
                lg.Add(new KeyValuePair<string, Color>("● Ống đứng (đầu thoát)", Color.FromArgb(13, 148, 136)));
                lg.Add(new KeyValuePair<string, Color>("■ Đoạn đã đảo hướng", Color.FromArgb(234, 88, 12)));
                lg.Add(new KeyValuePair<string, Color>("■ Thông tắc (TT)", Color.FromArgb(234, 88, 12)));
                lg.Add(new KeyValuePair<string, Color>("● Trục đứng (TĐ)", Color.FromArgb(190, 24, 93)));
                if (Model.Asks.Count > 0) lg.Add(new KeyValuePair<string, Color>("● Điểm giao: ? hỏi · = cùng tuyến · ≠ tách", Color.FromArgb(220, 38, 38)));
                if (Model.VpJoins.Count > 0) lg.Add(new KeyValuePair<string, Color>("■ VP nối T", SysCol[CadDrainService.VP]));
                float lh = 20 * k, x0 = 10 * k, xmax = Width - 8 * k;
                Func<string, bool> sym = t => t.Length > 2 && (t[0] == '■' || t[0] == '●' || t[0] == '▲' || t[0] == '▼');
                List<float> ws = lg.Select(it => 18 * k + g.MeasureString(sym(it.Key) ? it.Key.Substring(2) : it.Key, f).Width + 12 * k).ToList();
                int lines = 1; float xx = x0;
                foreach (float w in ws) { if (xx > x0 && xx + w > xmax) { lines++; xx = x0; } xx += w; }
                float x = x0, y = Height - (lines * lh) - 2 * k;
                using (Brush bgb = new SolidBrush(dk ? Color.FromArgb(235, 22, 26, 35) : Color.FromArgb(235, 255, 255, 255)))
                    g.FillRectangle(bgb, 0, y - 4 * k, Width, lines * lh + 8 * k);
                for (int li = 0; li < lg.Count; li++)
                {
                    KeyValuePair<string, Color> it = lg[li];
                    if (x > x0 && x + ws[li] > xmax) { x = x0; y += lh; }
                    bool sy = sym(it.Key);
                    using (Brush b = new SolidBrush(it.Value))
                    {
                        if (sy) g.DrawString(it.Key.Substring(0, 1), f, b, x, y);
                        else g.FillRectangle(b, x, y + 6 * k, 14 * k, 4 * k);
                    }
                    g.DrawString(sy ? it.Key.Substring(2) : it.Key, f, hint, x + 18 * k, y);
                    x += ws[li];
                }
            }
        }

        private void Marker(Graphics g, PointF p, bool high, string text, Font fs, float k)
        {
            Color c = high ? Color.FromArgb(220, 38, 38) : Color.FromArgb(79, 70, 229);
            float s = 9 * k;
            PointF[] tri = high
                ? new[] { new PointF(p.X, p.Y - s), new PointF(p.X - s, p.Y + s * 0.7f), new PointF(p.X + s, p.Y + s * 0.7f) }
                : new[] { new PointF(p.X, p.Y + s), new PointF(p.X - s, p.Y - s * 0.7f), new PointF(p.X + s, p.Y - s * 0.7f) };
            using (Brush b = new SolidBrush(c)) g.FillPolygon(b, tri);
            g.DrawPolygon(Pens.White, tri);
            SizeF ts = g.MeasureString(text, fs);
            RectangleF rc = new RectangleF(p.X + 11 * k, p.Y + (high ? -22 : 6) * k, ts.Width + 8 * k, ts.Height + 2 * k);
            if (rc.Right > Width - 4) rc.X = p.X - 11 * k - rc.Width;
            using (Brush b = new SolidBrush(c)) g.FillRectangle(b, rc);
            g.DrawString(text, fs, Brushes.White, rc.X + 4 * k, rc.Y + 1 * k);
        }

        private void DrawFocus(Graphics g, float k)
        {
            if (Net == null || SelectedPiece < 0 || SelectedPiece >= Net.Pieces.Count) return;
            WPiece p = Net.Pieces[SelectedPiece];
            PointF a = S(p.N1), b = S(p.N2), m = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            bool on = _flashT.Enabled;
            double ph = on ? (Math.Sin(_flashTick * 0.55) + 1) / 2 : 0.55;
            using (Pen glow = new Pen(Color.FromArgb((int)(80 + 130 * ph), 255, 184, 0), (float)(14 + 10 * ph) * k))
            { glow.StartCap = glow.EndCap = LineCap.Round; g.DrawLine(glow, a, b); }
            using (Pen core = new Pen(PieceColor(p), 5 * k)) { core.StartCap = core.EndCap = LineCap.Round; g.DrawLine(core, a, b); }
            float r0 = 16 * k;
            using (Pen ring = new Pen(Color.FromArgb(240, 255, 140, 0), 2.5f * k)) g.DrawEllipse(ring, m.X - r0, m.Y - r0, 2 * r0, 2 * r0);
            double b1 = Model.Bottom(p, p.N1), b2 = Model.Bottom(p, p.N2);
            string lb = "Đoạn #" + (p.Id + 1) + " · " + (string.IsNullOrEmpty(p.Eff) ? "CHƯA CÓ SIZE" : p.Eff) + " · dốc " + Model.SlopeOf(p).ToString("0.##") + "%"
                + (double.IsNaN(b1) ? "" : " · đáy " + b1.ToString("0") + " → " + b2.ToString("0"));
            using (Font fb = new Font("Segoe UI", 9f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(lb, fb);
                RectangleF rc = new RectangleF(m.X + r0 + 6 * k, m.Y - r0 - sz.Height - 2 * k, sz.Width + 12 * k, sz.Height + 4 * k);
                if (rc.Right > Width - 4) rc.X = Math.Max(4, m.X - r0 - 6 * k - rc.Width);
                if (rc.Y < 30 * k) rc.Y = m.Y + r0 + 4 * k;
                using (Brush bb = new SolidBrush(Color.FromArgb(255, 140, 0))) g.FillRectangle(bb, rc);
                g.DrawString(lb, fb, Brushes.White, rc.X + 6 * k, rc.Y + 2 * k);
            }
        }

        // ================= Bấm chọn =================
        private WNode HitNode(Point m, bool endsOnly)
        {
            if (Net == null) return null;
            WNode best = null; double bd = 12 * DeviceDpi / 96.0;
            IEnumerable<WNode> l = endsOnly ? Net.Ends.Select(e => e.N) : Net.Live.SelectMany(p => new[] { p.N1, p.N2 }).Distinct();
            foreach (WNode n in l)
            {
                PointF p = S(n);
                double d = Math.Sqrt((p.X - m.X) * (p.X - m.X) + (p.Y - m.Y) * (p.Y - m.Y));
                if (d < bd) { bd = d; best = n; }
            }
            return best;
        }

        private int HitPiece(Point m)
        {
            if (Net == null) return -1;
            int best = -1; double bd = 7 * DeviceDpi / 96.0;
            foreach (WPiece p in Net.Pieces)
            {
                PointF a = S(p.N1), b = S(p.N2);
                double d = CadWaterService.DistSeg(new GasP(m.X, m.Y), new GasP(a.X, a.Y), new GasP(b.X, b.Y));
                if (d < bd) { bd = d; best = p.Id; }
            }
            return best;
        }

        private DrainJoinAsk HitJoin(Point m)
        {
            if (Model == null || Is3D) return null;
            DrainJoinAsk best = null; double bd = 12 * DeviceDpi / 96.0;
            foreach (DrainJoinAsk a in Model.Asks)
            {
                PointF p = Proj(a.P.X, a.P.Y, 0);
                double d = Math.Sqrt((p.X - m.X) * (p.X - m.X) + (p.Y - m.Y) * (p.Y - m.Y));
                if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        /// <summary>Nút bấm được trong chế độ hiện tại: điểm cao nhất = mọi nút, còn lại = đầu ống.</summary>
        private WNode HitForMode(Point m)
        {
            if (Mode == 1) return HitNode(m, false);
            if (Mode == 3) return null;
            return HitNode(m, true);
        }

        public void ShowTip(string s, Point at) { _tip.Show(s, this, at.X + 14, at.Y + 12, 2600); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus(); _drag = true; _moved = false; _last = _down = e.Location;
            Cursor = Cursors.SizeAll;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); _drag = false; Cursor = Mode > 0 ? Cursors.Cross : Cursors.Hand;
            if (_moved) return;
            DrainJoinAsk ja = HitJoin(e.Location);
            if (ja != null && JoinClicked != null && (e.Button == MouseButtons.Right || Mode == 0)) { _tip.Hide(this); JoinClicked(ja, e.Location); return; }
            if (e.Button == MouseButtons.Right)
            {
                WNode rn = HitNode(e.Location, false);
                if (rn != null && NodeClicked != null) { _tip.Hide(this); NodeClicked(rn, e.Location, MouseButtons.Right); }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            WNode n = HitForMode(e.Location);
            if (n != null && Mode != 0 && NodeClicked != null) { NodeClicked(n, e.Location, MouseButtons.Left); return; }
            if (Mode == 6 && !Is3D && PointClicked != null && _sc > 0) { PointClicked(new GasP((e.X - _ox) / _sc, -(e.Y - _oy) / _sc), e.Location); return; }
            int h = HitPiece(e.Location);
            if (h >= 0) { SelectedPiece = h; Flash(); if (PieceClicked != null) PieceClicked(h); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag)
            {
                int dx = e.X - _last.X, dy = e.Y - _last.Y;
                if (Math.Abs(e.X - _down.X) + Math.Abs(e.Y - _down.Y) > 3) _moved = true;
                if (Is3D && (ModifierKeys & Keys.Shift) != 0) { _yaw += dx * 0.01; _pitch = Math.Max(0.15, Math.Min(1.45, _pitch + dy * 0.01)); }
                else { _ox += dx; _oy += dy; }
                _last = e.Location; Invalidate(); return;
            }
            WNode hn = Mode == 3 ? null : HitNode(e.Location, Mode != 1);
            if (hn != _hoverNode)
            {
                _hoverNode = hn; Invalidate();
                if (hn != null) { _hover = -1; _tip.Show(NodeInfo(hn), this, e.X + 14, e.Y + 12, 4000); return; }
                _tip.Hide(this); _hover = -2;
            }
            if (hn != null) return;
            int hv = HitPiece(e.Location);
            if (hv != _hover)
            {
                _hover = hv; Invalidate();
                if (hv >= 0 && Net != null)
                {
                    WPiece p = Net.Pieces[hv];
                    double b1 = Model.Bottom(p, p.N1), b2 = Model.Bottom(p, p.N2);
                    _tip.Show(string.Format("Đoạn {0} · {1} · {2} · {3:0.00} m · dốc {4:0.##}%{5}{6}", hv + 1, CadDrainService.SysCode[Math.Max(0, Math.Min(3, p.Sys))],
                        string.IsNullOrEmpty(p.Eff) ? "CHƯA CÓ SIZE" : p.Eff, p.Len / 1000.0, Model.SlopeOf(p),
                        double.IsNaN(b1) ? "" : " · đáy " + b1.ToString("0") + " / " + b2.ToString("0"), Model.Flip.Contains(p) ? " · ĐÃ ĐẢO HƯỚNG" : ""), this, e.X + 14, e.Y + 12, 3500);
                }
                else _tip.Hide(this);
            }
        }

        private string NodeInfo(WNode n)
        {
            DrainCluster c = Model.ClusterOf(n);
            string s = (c != null ? "Cụm " + (Model.Clusters.IndexOf(c) + 1) + " · " : "") + (n.Pcs.Count > 0 ? n.Pcs[0].Eff : "");
            double z; if (Model.Zc.TryGetValue(n, out z) && n.Pcs.Count > 0) s += " · đáy " + (z - Model.OdOf(n.Pcs[0]) / 2).ToString("0");
            DrainEndCfg cfg; if (Model.Ends.TryGetValue(n, out cfg))
            {
                if (cfg.Fix > 0) s += " · " + CadDrainService.FixNames[cfg.Fix];
                if (!string.IsNullOrEmpty(cfg.Block)) s += " · block " + cfg.Block;
            }
            if (c != null && c.High == n) s += " · ĐIỂM CAO NHẤT";
            if (c != null && c.Out == n) s += " · ĐIỂM CUỐI" + (c.Stack != null ? " → TRỤC ĐỨNG" : "");
            WEnd we = Net.Ends.FirstOrDefault(x => x.N == n);
            if (we != null && Model.HasClean(we)) s += " · THÔNG TẮC";
            if (we != null && Model.VpStacks.Contains(we)) s += " · TRỤC THÔNG HƠI";
            return s + (Mode == 0 ? " · chuột phải: tùy chọn" : " · bấm để áp");
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            double f = e.Delta > 0 ? 1.2 : 1 / 1.2;
            _ox = e.X - (e.X - _ox) * f; _oy = e.Y - (e.Y - _oy) * f; _sc *= f;
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (Mode != 0 || HitNode(e.Location, true) != null) return;
            Fit();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverNode != null || _hover >= 0) { _hoverNode = null; _hover = -1; _tip.Hide(this); Invalidate(); }
        }
    }
}
