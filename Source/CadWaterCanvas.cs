using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace HDTool
{
    /// <summary>Mặt bằng nhận diện ống cấp nước: 2D (kéo = di chuyển, lăn = phóng to) và 3D (Shift + kéo = xoay). Màu theo size hoặc theo hệ.</summary>
    public class CadWaterCanvas : Control
    {
        public WaterNetwork Network;
        public Func<int, Color> SysColor;
        public bool BySystem;
        public double ElevationMm = 2800;
        public int SelectedPiece = -1;
        public bool Is3D;
        public event Action<int> PieceClicked;

        // ===== V142: chế độ chọn trục đứng (bấm / quét khung các đầu ống cụt) =====
        public bool PickMode;
        public double PickElevMm = 600;                       // cao độ gán khi quét chọn điểm chưa là trục đứng
        public readonly HashSet<WEnd> Picked = new HashSet<WEnd>();
        public event Action PickChanged;                     // đổi tập chọn / tick trục đứng
        private Rectangle _box; private bool _boxOn, _pan;
        private const double StubMm = 260;                    // chiều dài vẽ tượng trưng cút chân

        private double _sc = 1, _ox, _oy, _yaw = -0.6, _pitch = 0.75;
        private Point _last; private bool _drag, _moved;
        private readonly ToolTip _tip = new ToolTip();
        private int _hover = -1;

        private static readonly Color[] SizePal = {
            Color.FromArgb(22,163,74), Color.FromArgb(14,165,233), Color.FromArgb(124,58,237), Color.FromArgb(161,98,7),
            Color.FromArgb(219,39,119), Color.FromArgb(13,148,136), Color.FromArgb(234,88,12), Color.FromArgb(79,70,229) };

        public CadWaterCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(250, 250, 252);
            _flashT.Tick += (s, e) => { if (++_flashTick >= FlashTicks) _flashT.Stop(); Invalidate(); };
            Cursor = Cursors.Hand;
        }

        /// <summary>Màu cố định cho từng size (d20 xanh lá, d25 xanh dương, d32 tím...).</summary>
        public static Color SizeColor(string key)
        {
            if (string.IsNullOrEmpty(key)) return Color.FromArgb(230, 50, 40);
            int[] std = { 20, 25, 32, 40, 50, 63, 75, 90 };
            int n = CadWaterService.SizeNum(key), i = Array.IndexOf(std, n);
            if (CadWaterService.IsDn(key)) i = 3 + Math.Max(0, Array.IndexOf(new[] { 15, 20, 25, 32, 40, 50 }, n));
            if (i < 0) i = n % SizePal.Length;
            return SizePal[i % SizePal.Length];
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
            if (Network == null || Network.Pieces.Count == 0 || Width < 80 || Height < 100) { Invalidate(); return; }
            List<GasP> l = Network.Live.SelectMany(p => new[] { p.A, p.B }).ToList();
            if (l.Count == 0) l = Network.Pieces.SelectMany(p => new[] { p.A, p.B }).ToList();
            FitPts(l, 1);
        }

        public void FocusPiece(int id)
        {
            if (Network == null || id < 0 || id >= Network.Pieces.Count) return;
            WPiece p = Network.Pieces[id];
            GasP m = p.A + (p.B - p.A) * 0.5, d = new GasP(1200, 1200);
            FitPts(new List<GasP> { m - d, m + d, p.A, p.B }, 0.5);
        }

        private void FitPts(List<GasP> l, double maxSc)
        {
            _sc = 1; _ox = 0; _oy = 0;
            List<PointF> q = l.Select(S).ToList();
            float x0 = q.Min(p => p.X), x1 = q.Max(p => p.X), y0 = q.Min(p => p.Y), y1 = q.Max(p => p.Y);
            _sc = Math.Min((Width - 48) / Math.Max(1f, x1 - x0), (Height - 70) / Math.Max(1f, y1 - y0));
            if (_sc > maxSc) _sc = maxSc;
            q = l.Select(S).ToList();
            x0 = q.Min(p => p.X); x1 = q.Max(p => p.X); y0 = q.Min(p => p.Y); y1 = q.Max(p => p.Y);
            _ox = Width / 2.0 - (x0 + x1) / 2.0; _oy = Height / 2.0 - (y0 + y1) / 2.0 - 10;
            Invalidate();
        }

        public Color PieceColor(WPiece p)
        {
            if (p.Gray) return HDToolTheme.IsDark ? Color.FromArgb(84, 90, 104) : Color.FromArgb(190, 192, 198);
            if (BySystem && SysColor != null) return SysColor(p.Sys);
            return SizeColor(p.Eff);
        }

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
                string hs = PickMode ? "CHỌN TRỤC ĐỨNG · Bấm đầu ống: tích / bỏ · Kéo khung: quét chọn (Shift: thêm) · Chuột phải đầu ống: cút chân / hướng cút · Chuột phải kéo: pan · Lăn: zoom"
                    : Is3D ? "3D · Shift + kéo: xoay · Lăn: zoom · Kéo: pan · Bấm đúp: vừa khung" : "Lăn: zoom · Kéo: pan · Bấm đúp: vừa khung · Bấm vào ống để xem dòng · Bấm đầu trục đứng: sinh / bỏ cút chân · Chuột phải đầu ống: hướng cút, thêm / bỏ trục đứng";
                float hw = Math.Max(60, Width - 16 * k);
                SizeF hsz = g.MeasureString(hs, f, (int)hw);   // tự xuống dòng khi khung hẹp, không cắt chữ
                if (PickMode)
                    using (Brush hb = new SolidBrush(Color.FromArgb(235, 255, 140, 0))) g.FillRectangle(hb, 4 * k, 3 * k, hsz.Width + 8 * k, hsz.Height + 4 * k);
                g.DrawString(hs, f, PickMode ? Brushes.White : hint, new RectangleF(8 * k, 5 * k, hw, hsz.Height + 2));
                if (Network == null || Network.Pieces.Count == 0)
                {
                    g.DrawString("Chưa có tuyến ống. Chọn CAD Link rồi bấm [Quét Toàn Bộ CAD].", f, hint, 8 * k, 26 * k);
                    return;
                }
                // Khung thiết bị
                if (!Is3D)
                    using (Pen bp = new Pen(dk ? Color.FromArgb(90, 100, 120) : Color.FromArgb(150, 160, 170), 1) { DashPattern = new float[] { 4, 3 } })
                        foreach (double[] b in Network.Boxes)
                        {
                            PointF a = S(new GasP(b[0], b[3])), c = S(new GasP(b[2], b[1]));
                            g.DrawRectangle(bp, Math.Min(a.X, c.X), Math.Min(a.Y, c.Y), Math.Abs(c.X - a.X), Math.Abs(c.Y - a.Y));
                        }
                // Ống
                foreach (WPiece p in Network.Pieces)
                {
                    PointF a = S(p.A), b = S(p.B);
                    if (p.Id == SelectedPiece || p.Id == _hover)
                        using (Pen hp = new Pen(Color.FromArgb(p.Id == SelectedPiece ? 120 : 60, 0, 122, 255), 10 * k)) { hp.StartCap = hp.EndCap = LineCap.Round; g.DrawLine(hp, a, b); }
                    using (Pen pp = new Pen(PieceColor(p), (p.Gray ? 1.5f : 3f) * k))
                    {
                        pp.StartCap = pp.EndCap = LineCap.Round;
                        if (p.Gray || string.IsNullOrEmpty(p.Eff)) pp.DashPattern = new float[] { 3, 2 };
                        else if (p.Lvl == 6 && string.IsNullOrEmpty(p.Manual) && string.IsNullOrEmpty(p.Size)) pp.DashPattern = new float[] { 6, 2 };
                        g.DrawLine(pp, a, b);
                    }
                }
                // Ống đứng (3D)
                if (Is3D)
                    foreach (WEnd en in Network.Ends)
                    {
                        if (!en.Tick) continue;
                        PointF a = S(en.N.P), b = Proj(en.N.P.X, en.N.P.Y, en.ElevMm);
                        using (Pen pp = new Pen(PieceColor(en.P), 3f * k)) g.DrawLine(pp, a, b);
                        if (en.Elbow)
                        {
                            GasP dv = WEnd.DirVec(en.ElbowDir);
                            PointF c = Proj(en.N.P.X + dv.X * StubMm, en.N.P.Y + dv.Y * StubMm, en.ElevMm);
                            using (Pen pp = new Pen(PieceColor(en.P), 3f * k)) g.DrawLine(pp, b, c);
                            using (Brush cb = new SolidBrush(Color.FromArgb(255, 140, 0))) g.FillRectangle(cb, b.X - 3.5f * k, b.Y - 3.5f * k, 7 * k, 7 * k);
                        }
                    }
                // Nhãn size (2D, chỉ đoạn có ghi chú)
                if (!Is3D && _sc > 0.035)
                    using (Brush tb = new SolidBrush(dk ? Color.FromArgb(222, 226, 236) : Color.FromArgb(60, 60, 67)))
                        foreach (WPiece p in Network.Live)
                        {
                            if (string.IsNullOrEmpty(p.Size) && string.IsNullOrEmpty(p.Manual)) continue;
                            if (p.Len * _sc < 28 * k) continue;
                            PointF m = S(p.A + (p.B - p.A) * 0.5);
                            g.DrawString(p.Eff, fs, tb, m.X + 3 * k, m.Y - 13 * k);
                        }
                float r = 4.5f * k;
                // Côn
                using (Brush cb = new SolidBrush(Color.FromArgb(245, 158, 11)))
                    foreach (WNode n in Network.Nodes) if (n.Con && n.Pcs.Count > 0) { PointF p = S(n.P); g.FillRectangle(cb, p.X - r, p.Y - r, 2 * r, 2 * r); }
                // Van
                using (Brush vb = new SolidBrush(Color.FromArgb(217, 70, 239)))
                    foreach (WValve v in Network.Valves) { PointF p = S(v.P); g.FillEllipse(vb, p.X - r, p.Y - r, 2 * r, 2 * r); }
                // Đầu ống
                Color cUp = Color.FromArgb(0, 122, 255), cDn = Color.FromArgb(234, 88, 12);
                foreach (WEnd en in Network.Ends)
                {
                    PointF p = S(en.N.P);
                    bool up = en.ElevMm > ElevationMm;
                    Color ec = en.Tick ? (up ? cUp : cDn) : PickMode ? Color.FromArgb(255, 140, 0) : Color.FromArgb(150, 150, 158);
                    // Cút chân: đoạn ngắn theo hướng cút, đầu vuông (2D)
                    if (en == _hoverEnd)
                        using (Brush hb = new SolidBrush(Color.FromArgb(70, 99, 102, 241))) g.FillEllipse(hb, p.X - 13 * k, p.Y - 13 * k, 26 * k, 26 * k);
                    if (en.Tick && en.Elbow && !Is3D)
                    {
                        PointF c = StubEnd(en, k);
                        using (Pen sp = new Pen(ec, 2.4f * k)) g.DrawLine(sp, p, c);
                        using (Brush sb = new SolidBrush(ec)) g.FillRectangle(sb, c.X - 3.5f * k, c.Y - 3.5f * k, 7 * k, 7 * k);
                    }
                    using (Pen ep = new Pen(ec, (en.Tick ? 2f : 1.6f) * k))
                        g.DrawEllipse(ep, p.X - 6 * k, p.Y - 6 * k, 12 * k, 12 * k);
                    if (en.Tick) using (Brush eb = new SolidBrush(ec)) g.FillEllipse(eb, p.X - 3f * k, p.Y - 3f * k, 6 * k, 6 * k);
                    if (Picked.Contains(en))
                        using (Pen pk = new Pen(Color.FromArgb(255, 140, 0), 2f * k) { DashPattern = new float[] { 2.5f, 1.5f } })
                            g.DrawEllipse(pk, p.X - 10 * k, p.Y - 10 * k, 20 * k, 20 * k);
                    if (en.Tick && !Is3D)
                    {
                        string lb = (up ? "▲" : "▼") + en.ElevMm.ToString("0");
                        using (Brush lbb = new SolidBrush(ec)) g.DrawString(lb, fs, lbb, p.X + 8 * k, p.Y + 4 * k);
                    }
                }
                // Đổi size không côn
                using (Pen xp = new Pen(Color.FromArgb(230, 50, 40), 2.2f * k))
                    foreach (WNode n in Network.Conflicts) { PointF p = S(n.P); g.DrawRectangle(xp, p.X - 8 * k, p.Y - 8 * k, 16 * k, 16 * k); }
                // Giao vượt
                using (Pen gp = new Pen(Color.FromArgb(120, 120, 128), 1.2f * k))
                    foreach (WCross c in Network.Crosses) { PointF p = S(c.P); g.DrawEllipse(gp, p.X - 4 * k, p.Y - 4 * k, 8 * k, 8 * k); }

                DrawFocus(g, k);

                // Chú thích
                List<KeyValuePair<string, Color>> lg = new List<KeyValuePair<string, Color>>();
                if (BySystem && SysColor != null) foreach (int s in Network.Live.Select(p => p.Sys).Distinct().OrderBy(q => q)) lg.Add(new KeyValuePair<string, Color>(SysName != null ? SysName(s) : ("Hệ " + s), SysColor(s)));
                else foreach (string s in Network.Live.Select(p => p.Eff).Where(q => !string.IsNullOrEmpty(q)).Distinct().OrderBy(q => CadWaterService.IsDn(q)).ThenBy(CadWaterService.SizeNum)) lg.Add(new KeyValuePair<string, Color>(s, SizeColor(s)));
                lg.Add(new KeyValuePair<string, Color>("Chưa có size", Color.FromArgb(230, 50, 40)));
                lg.Add(new KeyValuePair<string, Color>("■ Côn", Color.FromArgb(245, 158, 11)));
                lg.Add(new KeyValuePair<string, Color>("● Van", Color.FromArgb(217, 70, 239)));
                lg.Add(new KeyValuePair<string, Color>("● Trục đứng lên", cUp));
                lg.Add(new KeyValuePair<string, Color>("● Trục đứng xuống", cDn));
                lg.Add(new KeyValuePair<string, Color>("○ Đầu ống cụt", Color.FromArgb(150, 150, 158)));
                // Chú thích tự xuống dòng khi khung hẹp (không bị cắt chữ)
                float lh = 20 * k, x0 = 10 * k, xmax = Width - 8 * k;
                List<float> ws = lg.Select(it => 18 * k + g.MeasureString(it.Key.Length > 2 && (it.Key[0] == '■' || it.Key[0] == '●' || it.Key[0] == '○') ? it.Key.Substring(2) : it.Key, f).Width + 12 * k).ToList();
                int lines = 1; float xx = x0;
                foreach (float w in ws) { if (xx > x0 && xx + w > xmax) { lines++; xx = x0; } xx += w; }
                float x = x0, y = Height - (lines * lh) - 2 * k;
                using (Brush bgb = new SolidBrush(dk ? Color.FromArgb(235, 22, 26, 35) : Color.FromArgb(235, 255, 255, 255)))
                    g.FillRectangle(bgb, 0, y - 4 * k, Width, lines * lh + 8 * k);
                for (int li = 0; li < lg.Count; li++)
                {
                    KeyValuePair<string, Color> it = lg[li];
                    if (x > x0 && x + ws[li] > xmax) { x = x0; y += lh; }
                    bool sym = it.Key.StartsWith("■") || it.Key.StartsWith("●") || it.Key.StartsWith("○");
                    string t = sym ? it.Key.Substring(2) : it.Key;
                    using (Brush b = new SolidBrush(it.Value))
                    {
                        if (sym) g.DrawString(it.Key.Substring(0, 1), f, b, x, y);
                        else g.FillRectangle(b, x, y + 6 * k, 14 * k, 4 * k);
                    }
                    g.DrawString(t, f, hint, x + 18 * k, y);
                    x += ws[li];
                }
                // Khung quét chọn
                if (_boxOn)
                    using (Brush bb = new SolidBrush(Color.FromArgb(40, 255, 140, 0)))
                    using (Pen bp = new Pen(Color.FromArgb(255, 140, 0), 1.4f * k) { DashPattern = new float[] { 4, 2 } })
                    { g.FillRectangle(bb, _box); g.DrawRectangle(bp, _box); }
            }
        }

        // ===== V142: bấm / quét chọn đầu ống làm trục đứng =====
        private WEnd HitEnd(Point m) { return HitEnd(m, 14); }

        /// <summary>Đầu ống gần chuột nhất trong bán kính px (96 DPI); tính cả ô vuông cuối cút chân (2D).</summary>
        private WEnd HitEnd(Point m, double px)
        {
            if (Network == null) return null;
            WEnd best = null; double bd = px * DeviceDpi / 96.0;
            float k = DeviceDpi / 96f;
            if (!Is3D)
                foreach (WEnd en in Network.Ends)
                {
                    if (!en.Tick || !en.Elbow) continue;
                    PointF c = StubEnd(en, k);
                    double d = Math.Sqrt((c.X - m.X) * (c.X - m.X) + (c.Y - m.Y) * (c.Y - m.Y));
                    if (d < bd) { bd = d; best = en; }
                }
            foreach (WEnd en in Network.Ends)
            {
                PointF p = S(en.N.P);
                double d = Math.Sqrt((p.X - m.X) * (p.X - m.X) + (p.Y - m.Y) * (p.Y - m.Y));
                if (d < bd) { bd = d; best = en; }
            }
            return best;
        }

        /// <summary>Điểm cuối ô vuông cút chân (2D): dài StubMm theo hướng cút, tối thiểu 16px để luôn bấm được.</summary>
        private PointF StubEnd(WEnd en, float k)
        {
            PointF p = S(en.N.P);
            PointF c = S(en.N.P + WEnd.DirVec(en.ElbowDir) * StubMm);
            float L = (float)Math.Sqrt((c.X - p.X) * (c.X - p.X) + (c.Y - p.Y) * (c.Y - p.Y));
            if (L < 16 * k) { float t = 16 * k / Math.Max(0.1f, L); c = new PointF(p.X + (c.X - p.X) * t, p.Y + (c.Y - p.Y) * t); }
            return c;
        }

        // ===== V147: bấm điểm sinh cút trên mặt bằng — bật / tắt cút chân, chuột phải: hướng cút / thêm / bỏ trục đứng =====
        private WEnd _hoverEnd;
        /// <summary>Đầu ống vừa đổi trên mặt bằng (form chọn dòng tương ứng ở bảng Đầu ống), đọc xong tự xoá.</summary>
        public WEnd TakeLastEnd() { WEnd e = _lastEnd; _lastEnd = null; return e; }
        private WEnd _lastEnd;

        private static string DirLabel(char c) { return c == 'W' ? "← Tây" : c == 'N' ? "↑ Bắc" : c == 'S' ? "↓ Nam" : "→ Đông"; }

        private string EndInfo(WEnd en)
        {
            string sz = string.IsNullOrEmpty(en.P.Eff) ? "?" : en.P.Eff;
            if (!en.Tick) return "Đầu ống cụt " + sz + " · chuột phải: thêm trục đứng / cút chân";
            string riser = "Trục đứng " + sz + " " + (en.ElevMm > ElevationMm ? "▲" : "▼") + en.ElevMm.ToString("0");
            return en.Elbow ? riser + " · cút chân " + DirLabel(en.ElbowDir) + " · bấm: BỎ cút · chuột phải: đổi hướng"
                            : riser + " · không cút · bấm: SINH cút chân · chuột phải: tùy chọn";
        }

        private void ToggleElbow(WEnd en, Point at)
        {
            en.Elbow = !en.Elbow; en.UserSet = true; _lastEnd = en;
            RaisePick();
            _tip.Show((en.Elbow ? "Đã SINH cút chân (" + DirLabel(en.ElbowDir) + ")" : "Đã BỎ cút chân") + " tại điểm này · bấm lần nữa để " + (en.Elbow ? "bỏ" : "sinh lại"), this, at.X + 14, at.Y + 12, 2500);
        }

        private void ShowEndMenu(WEnd en, Point at)
        {
            ContextMenuStrip cm = new ContextMenuStrip();
            ToolStripMenuItem head = new ToolStripMenuItem((en.Tick ? "Trục đứng " : "Đầu ống ") + (string.IsNullOrEmpty(en.P.Eff) ? "?" : en.P.Eff)
                + (en.Tick ? " · cao độ " + en.ElevMm.ToString("0") + " mm" : " · chưa là trục đứng"));
            head.Enabled = false;
            cm.Items.Add(head); cm.Items.Add(new ToolStripSeparator());
            Action<Action> act = a => { a(); en.UserSet = true; _lastEnd = en; RaisePick(); };
            if (en.Tick)
            {
                ToolStripMenuItem el = new ToolStripMenuItem("Sinh cút chân tại điểm này");
                el.Checked = en.Elbow;
                el.Click += delegate { act(() => en.Elbow = !en.Elbow); };
                cm.Items.Add(el);
                ToolStripMenuItem dir = new ToolStripMenuItem("Hướng cút");
                foreach (char c in new[] { 'E', 'W', 'N', 'S' })
                {
                    char cc = c;
                    ToolStripMenuItem d = new ToolStripMenuItem(DirLabel(c));
                    d.Checked = en.Elbow && en.ElbowDir == c;
                    d.Click += delegate { act(() => { en.ElbowDir = cc; en.Elbow = true; }); };
                    dir.DropDownItems.Add(d);
                }
                cm.Items.Add(dir);
                cm.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem un = new ToolStripMenuItem("Bỏ trục đứng tại điểm này");
                un.Click += delegate { act(() => { en.Tick = false; en.Elbow = false; Picked.Remove(en); }); };
                cm.Items.Add(un);
            }
            else
            {
                string el = PickElevMm.ToString("0");
                ToolStripMenuItem a1 = new ToolStripMenuItem("Thành trục đứng + sinh cút chân (cao độ " + el + " mm)");
                a1.Click += delegate { act(() => { en.Tick = true; en.ElevMm = PickElevMm; en.Elbow = true; }); };
                ToolStripMenuItem a2 = new ToolStripMenuItem("Thành trục đứng, không cút (cao độ " + el + " mm)");
                a2.Click += delegate { act(() => { en.Tick = true; en.ElevMm = PickElevMm; en.Elbow = false; }); };
                cm.Items.Add(a1); cm.Items.Add(a2);
            }
            try { HDToolTheme.StyleToolStrip(cm); } catch { }
            cm.Closed += delegate { BeginInvoke((MethodInvoker)cm.Dispose); };
            _tip.Hide(this);
            cm.Show(this, at);
        }

        public void SetPickMode(bool on)
        {
            PickMode = on; _boxOn = false;
            if (on && Is3D) { Is3D = false; Fit(); }
            if (!on) Picked.Clear();
            Cursor = on ? Cursors.Cross : Cursors.Hand;
            Invalidate();
        }

        private void RaisePick() { Invalidate(); if (PickChanged != null) PickChanged(); }

        private void ClickPick(Point m)
        {
            WEnd en = HitEnd(m);
            if (en == null) { if (Picked.Count > 0 && (ModifierKeys & Keys.Shift) == 0) { Picked.Clear(); RaisePick(); } return; }
            en.Tick = !en.Tick; en.UserSet = true;
            if (en.Tick) { en.ElevMm = PickElevMm; Picked.Add(en); }
            else Picked.Remove(en);
            RaisePick();
        }

        private void BoxPick(Rectangle r, bool add)
        {
            if (Network == null) return;
            if (!add) Picked.Clear();
            foreach (WEnd en in Network.Ends)
            {
                PointF p = S(en.N.P);
                if (!r.Contains((int)p.X, (int)p.Y)) continue;
                if (!en.Tick) { en.Tick = true; en.ElevMm = PickElevMm; }
                en.UserSet = true; Picked.Add(en);
            }
            RaisePick();
        }

        // ===== Làm nổi bật ống đang chọn: viền vàng nhấp nháy + vòng định vị (V140) =====
        private readonly Timer _flashT = new Timer { Interval = 60 };
        private int _flashTick;
        private const int FlashTicks = 45;

        /// <summary>Cho ống đang chọn nhấp nháy ~2,7 giây rồi giữ viền sáng cố định.</summary>
        public void Flash()
        {
            _flashTick = 0; _flashT.Stop(); _flashT.Start(); Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _flashT.Stop(); _flashT.Dispose(); _tip.Dispose(); }
            base.Dispose(disposing);
        }

        private void DrawFocus(Graphics g, float k)
        {
            if (Network == null || SelectedPiece < 0 || SelectedPiece >= Network.Pieces.Count) return;
            WPiece p = Network.Pieces[SelectedPiece];
            PointF a = S(p.A), b = S(p.B), m = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            bool on = _flashT.Enabled;
            double ph = on ? (Math.Sin(_flashTick * 0.55) + 1) / 2 : 0.55;
            using (Pen glow = new Pen(Color.FromArgb((int)(80 + 130 * ph), 255, 184, 0), (float)(14 + 10 * ph) * k))
            { glow.StartCap = glow.EndCap = LineCap.Round; g.DrawLine(glow, a, b); }
            using (Pen core = new Pen(PieceColor(p), 5 * k))
            {
                core.StartCap = core.EndCap = LineCap.Round;
                if (string.IsNullOrEmpty(p.Eff)) core.DashPattern = new float[] { 2, 1.2f };
                g.DrawLine(core, a, b);
            }
            // Vòng định vị: lan tỏa khi nhấp nháy, sau đó giữ vòng cố định
            float r0 = 16 * k;
            if (on)
            {
                double t = (_flashTick % 15) / 15.0;
                float rr = r0 + (float)(t * 34) * k;
                using (Pen wave = new Pen(Color.FromArgb((int)(220 * (1 - t)), 255, 140, 0), 3 * k)) g.DrawEllipse(wave, m.X - rr, m.Y - rr, 2 * rr, 2 * rr);
            }
            using (Pen ring = new Pen(Color.FromArgb(240, 255, 140, 0), 2.5f * k)) g.DrawEllipse(ring, m.X - r0, m.Y - r0, 2 * r0, 2 * r0);
            // Nhãn đoạn đang chọn
            string lb = "Đoạn #" + (p.Id + 1) + " · " + (string.IsNullOrEmpty(p.Eff) ? "CHƯA CÓ SIZE" : p.Eff);
            using (Font fb = new Font("Segoe UI", 9f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(lb, fb);
                RectangleF rc = new RectangleF(m.X + r0 + 6 * k, m.Y - r0 - sz.Height - 2 * k, sz.Width + 12 * k, sz.Height + 4 * k);
                if (rc.Right > Width - 4) rc.X = m.X - r0 - 6 * k - rc.Width;
                if (rc.Y < 24 * k) rc.Y = m.Y + r0 + 4 * k;
                using (Brush bb = new SolidBrush(string.IsNullOrEmpty(p.Eff) ? Color.FromArgb(230, 50, 40) : Color.FromArgb(255, 140, 0))) g.FillRectangle(bb, rc);
                g.DrawString(lb, fb, Brushes.White, rc.X + 6 * k, rc.Y + 2 * k);
            }
        }

        public Func<int, string> SysName;

        private int HitPiece(Point m)
        {
            if (Network == null) return -1;
            int best = -1; double bd = 7 * DeviceDpi / 96.0;
            foreach (WPiece p in Network.Pieces)
            {
                PointF a = S(p.A), b = S(p.B);
                double d = CadWaterService.DistSeg(new GasP(m.X, m.Y), new GasP(a.X, a.Y), new GasP(b.X, b.Y));
                if (d < bd) { bd = d; best = p.Id; }
            }
            return best;
        }

        private Point _down;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus(); _drag = true; _moved = false; _last = _down = e.Location;
            _pan = !PickMode || e.Button != MouseButtons.Left;
            Cursor = _pan ? Cursors.SizeAll : Cursors.Cross;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); _drag = false; Cursor = PickMode ? Cursors.Cross : Cursors.Hand;
            // V147: chuột phải (không kéo) vào đầu ống -> menu cút chân / trục đứng (cả 2 chế độ)
            if (!_moved && e.Button == MouseButtons.Right)
            {
                WEnd re = HitEnd(e.Location, PickMode ? 14 : 11);
                if (re != null) { ShowEndMenu(re, e.Location); return; }
            }
            if (PickMode && e.Button == MouseButtons.Left)
            {
                bool wasBox = _boxOn; _boxOn = false;
                if (wasBox && _moved) BoxPick(_box, (ModifierKeys & Keys.Shift) != 0);
                else if (!_moved) ClickPick(e.Location);
                Invalidate(); return;
            }
            if (PickMode) return;
            if (!_moved && e.Button == MouseButtons.Left)
            {
                // V147: bấm điểm sinh cút: trục đứng -> bật / tắt cút chân; đầu ống cụt -> menu thêm trục đứng
                WEnd en = HitEnd(e.Location, 11);
                if (en != null) { if (en.Tick) ToggleElbow(en, e.Location); else ShowEndMenu(en, e.Location); return; }
                int h = HitPiece(e.Location);
                if (h >= 0) { SelectedPiece = h; Flash(); if (PieceClicked != null) PieceClicked(h); }
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag)
            {
                int dx = e.X - _last.X, dy = e.Y - _last.Y;
                if (Math.Abs(dx) + Math.Abs(dy) > 2 || Math.Abs(e.X - _down.X) + Math.Abs(e.Y - _down.Y) > 3) _moved = true;
                if (!_pan)
                {
                    if (_moved) { _boxOn = true; _box = Rectangle.FromLTRB(Math.Min(_down.X, e.X), Math.Min(_down.Y, e.Y), Math.Max(_down.X, e.X), Math.Max(_down.Y, e.Y)); Invalidate(); }
                    return;
                }
                if (Is3D && !PickMode && (ModifierKeys & Keys.Shift) != 0) { _yaw += dx * 0.01; _pitch = Math.Max(0.15, Math.Min(1.45, _pitch + dy * 0.01)); }
                else { _ox += dx; _oy += dy; }
                _last = e.Location; Invalidate(); return;
            }
            WEnd he = HitEnd(e.Location, PickMode ? 14 : 11);
            if (he != _hoverEnd)
            {
                _hoverEnd = he; Invalidate();
                if (he != null) { _hover = -1; _tip.Show(EndInfo(he), this, e.X + 14, e.Y + 12, 4000); return; }
                _tip.Hide(this); _hover = -2;   // buộc tính lại ống đang rê
            }
            if (he != null) return;
            int hv = HitPiece(e.Location);
            if (hv != _hover)
            {
                _hover = hv; Invalidate();
                if (hv >= 0 && Network != null)
                {
                    WPiece p = Network.Pieces[hv];
                    _tip.Show(string.Format("Đoạn {0} · {1} · {2:0.00} m · {3}", hv + 1, string.IsNullOrEmpty(p.Eff) ? "CHƯA CÓ SIZE" : p.Eff, p.Len / 1000.0, p.Gray ? "không dựng (nét kiến trúc?)" : p.SrcText), this, e.X + 14, e.Y + 12, 3000);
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
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (HitEnd(e.Location, PickMode ? 14 : 11) != null) return;   // bấm nhanh 2 lần vào đầu ống: không vừa khung
            Fit();
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverEnd != null || _hover >= 0) { _hoverEnd = null; _hover = -1; _tip.Hide(this); Invalidate(); }
        }
    }
}
