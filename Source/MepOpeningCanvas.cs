using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace HDTool
{
    /// <summary>
    /// Khung xem trước công cụ Mở Lỗ, vẽ giống vật thật và đúng tỷ lệ theo size: tường gạch / vách, dầm bê tông, lỗ có chiều sâu,
    /// ống gió tôn mạ kẽm có mặt bích, ống nước tròn đổ bóng, máng cáp đục lỗ có dây, bông bảo ôn. Trái: mặt đứng; phải: nhìn từ trên.
    /// </summary>
    public class MepOpeningCanvas : Control
    {
        public OpeningHit Hit; public OpeningConfig Cfg = new OpeningConfig();
        private static readonly Color Bg = Color.FromArgb(31, 36, 48), Grey = Color.FromArgb(160, 174, 194), Red = Color.FromArgb(248, 113, 113);
        private static Bitmap _concrete, _wool;

        public MepOpeningCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Bg;
        }

        private static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        private static Color A(int a, Color c) { return Color.FromArgb(a, c); }

        // =============================== VẬT LIỆU ===============================
        private static Bitmap Noise(Color c, int amp, int spots, Color spot, int seed)
        {
            const int n = 128; Bitmap b = new Bitmap(n, n); Random r = new Random(seed);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int d = r.Next(-amp, amp + 1); b.SetPixel(x, y, C(Lim(c.R + d), Lim(c.G + d), Lim(c.B + d))); }
            using (Graphics g = Graphics.FromImage(b)) using (Brush s = new SolidBrush(spot))
                for (int i = 0; i < spots; i++) { float q = 1 + (float)r.NextDouble() * 2.2f; g.FillEllipse(s, r.Next(n - 4), r.Next(n - 4), q, q); }
            return b;
        }

        private static int Lim(int v) { return v < 0 ? 0 : v > 255 ? 255 : v; }

        private static void Concrete(Graphics g, RectangleF r)
        {
            if (r.Width < 1 || r.Height < 1) return;
            if (_concrete == null) _concrete = Noise(C(156, 160, 163), 7, 70, A(90, C(96, 100, 104)), 7);
            using (TextureBrush t = new TextureBrush(_concrete, WrapMode.TileFlipXY)) g.FillRectangle(t, r);
        }

        private static void Wool(Graphics g, GraphicsPath p)
        {
            if (_wool == null) _wool = Noise(C(236, 196, 88), 20, 60, A(120, C(255, 232, 160)), 3);
            using (TextureBrush t = new TextureBrush(_wool, WrapMode.TileFlipXY)) g.FillPath(t, p);
        }

        /// <summary>Tường gạch 220x60, mạch vữa 10mm, xây so le, đúng tỷ lệ k (px / mm).</summary>
        private static void Bricks(Graphics g, RectangleF r, float k)
        {
            using (Brush v = new SolidBrush(C(203, 196, 186))) g.FillRectangle(v, r);
            float bw = Math.Max(26, 220 * k), bh = Math.Max(9, 65 * k), m = Math.Max(1.2f, 10 * k);
            Region old = g.Clip; g.IntersectClip(r); Random rd = new Random(11); int row = 0;
            for (float y = r.Y; y < r.Bottom; y += bh + m, row++)
                for (float x = r.X - (row % 2) * (bw + m) / 2; x < r.Right; x += bw + m)
                {
                    int d = rd.Next(-13, 14); Color c = C(Lim(184 + d), Lim(98 + d), Lim(74 + d / 2));
                    using (Brush b = new SolidBrush(c)) g.FillRectangle(b, x, y, bw, bh);
                    using (Pen hi = new Pen(A(70, Color.White))) g.DrawLine(hi, x, y, x + bw - 1, y);
                    using (Pen lo = new Pen(A(70, Color.Black))) g.DrawLine(lo, x, y + bh - 1, x + bw - 1, y + bh - 1);
                }
            g.Clip = old;
        }

        private bool Brick { get { return !Hit.Beam && !Hit.HostName.StartsWith("Vách", StringComparison.Ordinal); } }

        private static LinearGradientBrush Lg(RectangleF r, float ang, params Color[] cs)
        {
            r.Inflate(1, 1); LinearGradientBrush b = new LinearGradientBrush(r, cs[0], cs[cs.Length - 1], ang);
            ColorBlend cb = new ColorBlend(cs.Length); cb.Colors = cs;
            float[] p = new float[cs.Length]; for (int i = 0; i < p.Length; i++) p[i] = (float)i / (p.Length - 1); cb.Positions = p;
            b.InterpolationColors = cb; return b;
        }

        private static RectangleF Rc(float cx, float cy, float w, float h) { return new RectangleF(cx - w / 2, cy - h / 2, w, h); }

        private static GraphicsPath Path1(bool round, RectangleF r) { GraphicsPath p = new GraphicsPath(); if (round) p.AddEllipse(r); else p.AddRectangle(r); return p; }

        private static void Poly(Graphics g, Color c, params PointF[] p) { using (Brush b = new SolidBrush(c)) g.FillPolygon(b, p); }

        private static void Txt(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (Brush b = new SolidBrush(c)) using (StringFormat sf = new StringFormat()) { sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center; g.DrawString(s, f, b, x, y, sf); }
        }

        /// <summary>Số kích thước trên nền tối để đọc rõ trên tường gạch.</summary>
        private static void Tag(Graphics g, string s, float x, float y)
        {
            SizeF z = g.MeasureString(s, HDToolTheme.BodyBold); RectangleF r = Rc(x, y, z.Width + 8, z.Height + 2);
            using (Brush b = new SolidBrush(A(225, Bg))) g.FillRectangle(b, r);
            Txt(g, s, HDToolTheme.BodyBold, Color.White, x, y);
        }

        // =============================== MẶT ĐỨNG ===============================
        /// <summary>4 mặt trong của hộp nhìn thẳng vào (lòng lỗ, lòng ống): từ khung ngoài o lùi về khung i.</summary>
        private static void Tunnel(Graphics g, RectangleF o, RectangleF i, Color top, Color side, Color bot, Color back)
        {
            using (Brush b = new SolidBrush(back)) g.FillRectangle(b, i);
            Poly(g, top, new PointF(o.Left, o.Top), new PointF(o.Right, o.Top), new PointF(i.Right, i.Top), new PointF(i.Left, i.Top));
            Poly(g, bot, new PointF(o.Left, o.Bottom), new PointF(o.Right, o.Bottom), new PointF(i.Right, i.Bottom), new PointF(i.Left, i.Bottom));
            Poly(g, side, new PointF(o.Left, o.Top), new PointF(i.Left, i.Top), new PointF(i.Left, i.Bottom), new PointF(o.Left, o.Bottom));
            Poly(g, ControlPaint.Light(side, 0.25f), new PointF(o.Right, o.Top), new PointF(i.Right, i.Top), new PointF(i.Right, i.Bottom), new PointF(o.Right, o.Bottom));
        }

        private static void Bolt(Graphics g, float x, float y, float d)
        {
            RectangleF r = Rc(x, y, d, d);
            using (Brush b = Lg(r, 45, C(245, 247, 250), C(110, 118, 128))) g.FillEllipse(b, r);
            using (Pen p = new Pen(C(70, 78, 88), .8f)) g.DrawEllipse(p, r);
        }

        /// <summary>Đầu ống gió vuông: mặt bích tôn mạ kẽm, ke góc, bu lông, nhìn sâu vào lòng ống.</summary>
        private static void DuctFront(Graphics g, RectangleF r)
        {
            float f = Math.Max(3, Math.Min(r.Width, r.Height) * .055f), cor = Math.Min(f * 3.2f, Math.Min(r.Width, r.Height) / 3);
            using (Brush b = Lg(r, 35, C(233, 238, 243), C(168, 178, 189), C(222, 228, 234), C(150, 160, 172))) g.FillRectangle(b, r);
            RectangleF inn = RectangleF.Inflate(r, -f, -f), back = Rc(r.X + r.Width / 2, r.Y + r.Height / 2, inn.Width * .56f, inn.Height * .56f);
            Tunnel(g, inn, back, C(120, 131, 144), C(146, 157, 169), C(184, 194, 204), C(38, 44, 54));
            using (Pen p = new Pen(A(120, C(80, 90, 102)), 1f))
                for (int i = 1; i <= 2; i++)      // nếp ghép các đoạn ống lùi dần vào trong
                {
                    float q = 1 - .44f * i / 3f; RectangleF m = Rc(r.X + r.Width / 2, r.Y + r.Height / 2, inn.Width * q, inn.Height * q);
                    g.DrawRectangle(p, m.X, m.Y, m.Width, m.Height);
                }
            using (Pen p = new Pen(C(92, 102, 114), 1f)) { g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); g.DrawRectangle(p, inn.X, inn.Y, inn.Width, inn.Height); }
            foreach (float sx in new float[] { 0, 1 }) foreach (float sy in new float[] { 0, 1 })
                {   // ke góc chữ L + bu lông
                    float x = sx == 0 ? r.Left : r.Right, y = sy == 0 ? r.Top : r.Bottom, dx = sx == 0 ? 1 : -1, dy = sy == 0 ? 1 : -1;
                    PointF[] l = { new PointF(x, y), new PointF(x + dx * cor, y), new PointF(x + dx * cor, y + dy * f), new PointF(x + dx * f, y + dy * f), new PointF(x + dx * f, y + dy * cor), new PointF(x, y + dy * cor) };
                    Poly(g, C(196, 205, 214), l); using (Pen p = new Pen(C(92, 102, 114), .8f)) g.DrawPolygon(p, l);
                    if (f >= 4) Bolt(g, x + dx * f / 2, y + dy * f / 2, f * .8f);
                }
        }

        /// <summary>Đầu ống tròn: thành ống dày, lòng ống tối dần, vệt sáng.</summary>
        private static void PipeFront(Graphics g, RectangleF r, bool duct)
        {
            float f = Math.Max(2, r.Width * (duct ? .035f : .075f)); RectangleF i = RectangleF.Inflate(r, -f, -f);
            using (Brush b = duct ? Lg(r, 45, C(240, 244, 248), C(150, 160, 172), C(214, 221, 228)) : Lg(r, 45, C(150, 205, 245), C(38, 118, 190), C(96, 170, 226))) g.FillEllipse(b, r);
            using (GraphicsPath p = Path1(true, i)) using (PathGradientBrush pb = new PathGradientBrush(p))
            {
                pb.CenterColor = C(16, 20, 28); pb.SurroundColors = new Color[] { duct ? C(150, 160, 172) : C(44, 92, 138) }; pb.CenterPoint = new PointF(i.X + i.Width * .46f, i.Y + i.Height * .42f); pb.FocusScales = new PointF(.45f, .45f);
                g.FillPath(pb, p);
            }
            using (Pen p = new Pen(A(150, Color.White), Math.Max(1, f * .35f))) g.DrawArc(p, r.X + f / 2, r.Y + f / 2, r.Width - f, r.Height - f, 195, 80);
            using (Pen p = new Pen(duct ? C(92, 102, 114) : C(22, 74, 124), 1f)) { g.DrawEllipse(p, r); g.DrawEllipse(p, i); }
        }

        private static readonly Color[] Wires = { C(30, 34, 42), C(200, 60, 50), C(36, 104, 190), C(226, 180, 40), C(46, 140, 84), C(236, 128, 40) };

        /// <summary>Máng cáp mặt cắt chữ U có dây bên trong.</summary>
        private static void TrayFront(Graphics g, RectangleF r)
        {
            float f = Math.Max(2.5f, r.Height * .07f), lip = Math.Min(r.Width * .1f, f * 3);
            using (Brush b = new SolidBrush(C(44, 50, 61))) g.FillRectangle(b, r);
            float d = Math.Max(5, Math.Min(r.Height * .36f, r.Width / 7)); int n = Math.Max(1, (int)((r.Width - 2 * f) / d)); int idx = 0;
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < n - row; i++)
                {
                    float x = r.X + f + (r.Width - 2 * f - n * d) / 2 + d * (i + .5f + row * .5f), y = r.Bottom - f - d * (.5f + row * .87f); if (y - d / 2 < r.Y + f) break;
                    RectangleF q = Rc(x, y, d * .96f, d * .96f); Color c = Wires[(idx++ * 5 + row) % Wires.Length];
                    using (Brush b = new SolidBrush(c)) g.FillEllipse(b, q);
                    using (Brush b = new SolidBrush(C(214, 140, 84))) g.FillEllipse(b, Rc(x, y, d * .45f, d * .45f));
                    using (Pen p = new Pen(A(110, Color.White), 1f)) g.DrawArc(p, q.X + 1, q.Y + 1, q.Width - 2, q.Height - 2, 190, 90);
                }
            RectangleF[] st = { new RectangleF(r.X, r.Y, f, r.Height), new RectangleF(r.Right - f, r.Y, f, r.Height), new RectangleF(r.X, r.Bottom - f, r.Width, f), new RectangleF(r.X, r.Y, lip, f), new RectangleF(r.Right - lip, r.Y, lip, f) };
            foreach (RectangleF s in st) using (Brush b = Lg(s, 90, C(238, 242, 246), C(160, 170, 182))) g.FillRectangle(b, s);
            using (Pen p = new Pen(C(92, 102, 114), 1f)) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
        }

        private void DrawFront(Graphics g, OpeningRun r, OpeningSize s, float ins, float lw)
        {
            float cx = lw / 2, cy = Height / 2f + 10; bool beam = Hit.Beam && Hit.BeamH > 0;
            float k = (float)Math.Min(lw * 0.6 / s.W, (Height - 92) / (beam ? Math.Max(Hit.BeamH, s.H) : s.H * 1.2)); if (k <= 0 || float.IsNaN(k)) return;
            RectangleF hr = beam ? new RectangleF(14, cy + (float)((Hit.BeamDz - Hit.BeamH / 2) * k), lw - 28, (float)(Hit.BeamH * k)) : new RectangleF(14, 12, lw - 28, Height - 24);
            if (Brick) Bricks(g, hr, k); else Concrete(g, hr);
            using (Brush b = Lg(hr, 90, A(40, Color.White), A(0, Color.White), A(60, Color.Black))) g.FillRectangle(b, hr);
            using (Pen p = new Pen(C(214, 220, 228))) g.DrawRectangle(p, hr.X, hr.Y, hr.Width, hr.Height);

            // Lỗ có chiều sâu: nhìn thấy mặt trong của tường, phía sau tối
            float W = (float)s.W * k, H = (float)s.H * k; RectangleF ho = Rc(cx, cy, W, H);
            float dep = Math.Max(3, Math.Min(Math.Min(W, H) * .1f, (float)Hit.T * k * .3f)); RectangleF hi = RectangleF.Inflate(ho, -dep, -dep);
            Color m = Brick ? C(150, 92, 74) : C(126, 131, 136);
            if (s.Round)
            {
                using (Brush b = Lg(ho, 90, ControlPaint.Dark(m, .1f), m, ControlPaint.Light(m, .5f))) g.FillEllipse(b, ho);
                using (Brush b = new SolidBrush(C(20, 24, 33))) g.FillEllipse(b, hi);
            }
            else Tunnel(g, ho, hi, ControlPaint.Dark(m, .15f), m, ControlPaint.Light(m, .45f), C(20, 24, 33));

            float ex = (float)(1 / Math.Cos(Hit.AngDeg * Math.PI / 180)), pw = (float)r.W * k * ex, ph = (float)r.H * k;
            RectangleF pr = Rc(cx, cy, Math.Max(4, pw), Math.Max(4, ph));
            if (ins > 0)
            {
                RectangleF ir = Rc(cx, cy, pw + 2 * ins * k * ex, ph + 2 * ins * k);
                using (GraphicsPath p = Path1(r.Round, ir))
                {
                    if (r.Kind == "Ống nước") using (Brush b = Lg(ir, 45, C(92, 98, 108), C(44, 48, 56), C(66, 71, 80))) g.FillPath(b, p);   // ống nước: cao su lưu hóa
                    else Wool(g, p);                                                                                                        // ống gió: bông + lớp giấy bạc
                    using (Pen pn = new Pen(C(226, 232, 238), 1.6f)) g.DrawPath(pn, p);
                }
            }
            if (r.Round) PipeFront(g, pr, r.Kind == "Ống gió"); else if (r.Kind == "Máng cáp") TrayFront(g, pr); else DuctFront(g, pr);

            using (Pen hp = new Pen(Red, 2f)) { hp.DashStyle = DashStyle.Dash; if (s.Round) g.DrawEllipse(hp, ho); else g.DrawRectangle(hp, ho.X, ho.Y, ho.Width, ho.Height); }
            using (Pen d = new Pen(Color.White, 1.4f))
            {
                float ty = ho.Top - 10; g.DrawLine(d, ho.Left, ty, ho.Right, ty); g.DrawLine(d, ho.Left, ty - 5, ho.Left, ty + 5); g.DrawLine(d, ho.Right, ty - 5, ho.Right, ty + 5);
                Tag(g, s.Round ? s.Text : OpeningSize.R(s.W), cx, ty - 12);
                if (!s.Round) { float tx = ho.Right + 12; g.DrawLine(d, tx, ho.Top, tx, ho.Bottom); g.DrawLine(d, tx - 5, ho.Top, tx + 5, ho.Top); g.DrawLine(d, tx - 5, ho.Bottom, tx + 5, ho.Bottom); Tag(g, OpeningSize.R(s.H), tx + 26, cy); }
            }
        }

        // =============================== NHÌN TỪ TRÊN ===============================
        /// <summary>Thân ống nằm ngang, tâm tại gốc, dài 2L, rộng w.</summary>
        private static void BodyTop(Graphics g, OpeningRun r, float L, float w, float ins)
        {
            RectangleF b = new RectangleF(-L, -w / 2, 2 * L, w);
            if (ins > 0)
            {
                RectangleF q = new RectangleF(-L * .86f, -w / 2 - ins, 1.72f * L, w + 2 * ins);    // bảo ôn bóc lộ 2 đầu cho thấy ống bên trong
                Skin(g, r, b, w);
                if (r.Kind == "Ống nước") using (Brush s = Lg(q, 90, C(42, 46, 54), C(112, 118, 130), C(58, 63, 72), C(30, 33, 40))) g.FillRectangle(s, q);
                else
                {
                    using (Brush s = Lg(q, 90, C(176, 186, 197), C(246, 249, 252), C(206, 214, 222), C(236, 240, 245), C(160, 170, 182))) g.FillRectangle(s, q);
                    using (Pen p = new Pen(A(90, C(120, 132, 146)), 1f)) for (float x = q.Left - q.Height; x < q.Right; x += 13) { Region o = g.Clip; g.IntersectClip(q); g.DrawLine(p, x, q.Bottom, x + q.Height, q.Top); g.DrawLine(p, x, q.Top, x + q.Height, q.Bottom); g.Clip = o; }
                    foreach (float x in new float[] { q.Left, q.Right - 4 }) using (GraphicsPath p = Path1(false, new RectangleF(x, q.Y, 4, q.Height))) Wool(g, p);
                }
                using (Pen p = new Pen(C(84, 94, 106), 1f)) g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height);
                return;
            }
            Skin(g, r, b, w);
        }

        private static void Skin(Graphics g, OpeningRun r, RectangleF b, float w)
        {
            float L = b.Width / 2;
            if (r.Kind == "Ống nước")
            {
                using (Brush s = Lg(b, 90, C(24, 84, 142), C(196, 228, 250), C(64, 146, 212), C(38, 112, 180), C(16, 62, 108))) g.FillRectangle(s, b);
                foreach (float x in new float[] { -L * .72f, L * .72f - 14 })
                {   // măng sông nối ống
                    RectangleF c = new RectangleF(x, b.Y - Math.Max(1.5f, w * .07f), 14, w + 2 * Math.Max(1.5f, w * .07f));
                    using (Brush s = Lg(c, 90, C(18, 70, 120), C(170, 214, 244), C(48, 126, 194), C(12, 52, 94))) g.FillRectangle(s, c);
                    using (Pen p = new Pen(C(14, 54, 94), 1f)) g.DrawRectangle(p, c.X, c.Y, c.Width, c.Height);
                }
                using (Pen p = new Pen(C(14, 54, 94), 1f)) g.DrawRectangle(p, b.X, b.Y, b.Width, b.Height);
                return;
            }
            if (r.Kind == "Máng cáp")
            {
                using (Brush s = new SolidBrush(C(188, 197, 207))) g.FillRectangle(s, b);
                using (Brush s = new SolidBrush(C(70, 78, 90))) for (float x = -L + 6; x < L - 12; x += 18) for (float y = b.Y + 5; y < b.Bottom - 6; y += 9) g.FillRectangle(s, x, y, 9, 3);
                int n = Math.Max(1, (int)(w * .5f / 5));
                for (int i = 0; i < n; i++)
                {
                    float y = -n * 2.5f + i * 5 + 2.5f;
                    using (Pen p = new Pen(Wires[i % Wires.Length], 4f)) g.DrawLine(p, -L, y, L, y);
                    using (Pen p = new Pen(A(100, Color.White), 1f)) g.DrawLine(p, -L, y - 1, L, y - 1);
                }
                foreach (float y in new float[] { b.Y, b.Bottom - 3 }) using (Brush s = Lg(new RectangleF(-L, y, 2 * L, 3), 90, C(244, 247, 250), C(140, 150, 162))) g.FillRectangle(s, -L, y, 2 * L, 3);
                using (Pen p = new Pen(C(84, 94, 106), 1f)) g.DrawRectangle(p, b.X, b.Y, b.Width, b.Height);
                return;
            }
            using (Brush s = r.Round ? Lg(b, 90, C(110, 120, 132), C(246, 249, 252), C(186, 196, 206), C(104, 114, 126)) : Lg(b, 12, C(206, 214, 222), C(234, 239, 244), C(178, 188, 199), C(222, 229, 235), C(186, 196, 206))) g.FillRectangle(s, b);
            using (Pen p = new Pen(A(130, C(110, 120, 132)), 1f))
            {
                if (r.Round) for (float x = -L; x < L; x += 11) g.DrawLine(p, x, b.Bottom, Math.Min(L, x + 5), b.Top);     // ống xoắn
                else { g.DrawLine(p, -L * .76f, b.Top, L * .76f, b.Bottom); g.DrawLine(p, -L * .76f, b.Bottom, L * .76f, b.Top); }   // gân tăng cứng chữ X
            }
            foreach (float x in new float[] { -L * .8f, L * .8f - 6 })
            {   // mặt bích nối ống
                RectangleF c = new RectangleF(x, b.Y - 3, 6, w + 6); using (Brush s = Lg(c, 0, C(244, 247, 250), C(142, 152, 164))) g.FillRectangle(s, c);
                using (Pen p = new Pen(C(84, 94, 106), 1f)) { g.DrawRectangle(p, c.X, c.Y, c.Width, c.Height); g.DrawLine(p, c.X + 3, c.Y, c.X + 3, c.Bottom); }
            }
            using (Pen p = new Pen(C(84, 94, 106), 1f)) g.DrawRectangle(p, b.X, b.Y, b.Width, b.Height);
        }

        private void DrawTop(Graphics g, OpeningRun r, OpeningSize s, float ins, float lw)
        {
            float px = lw + (Width - lw) / 2, my = Height / 2f + 2; Txt(g, "Nhìn từ trên", HDToolTheme.Caption, Grey, px, 18);
            float k = (float)Math.Min((Height - 90) / s.W * 0.75, 90 / Math.Max(60, Hit.T)), t = (float)Hit.T * k, hw = (float)s.W * k;
            RectangleF wr = new RectangleF(px - t / 2, 34, t, Height - 68), ho = new RectangleF(px - t / 2 - 5, my - hw / 2, t + 10, hw);
            Region clip = g.Clip; g.ExcludeClip(Rectangle.Round(ho));
            if (Brick) Bricks(g, wr, k); else Concrete(g, wr);
            using (Pen p = new Pen(C(214, 220, 228))) g.DrawRectangle(p, wr.X, wr.Y, wr.Width, wr.Height);
            g.Clip = clip;
            GraphicsState st = g.Save(); g.SetClip(new RectangleF(lw + 4, 30, Width - lw - 8, Height - 60)); g.TranslateTransform(px, my); g.RotateTransform(-(float)Hit.AngDeg);
            float L = Math.Min((Width - lw) * 0.42f, 135), pw = Math.Max(4, (float)r.W * k);
            using (Brush b = new SolidBrush(A(70, Color.Black))) g.FillRectangle(b, -L + 3, -pw / 2 - ins * k + 5, 2 * L, pw + 2 * ins * k);     // bóng đổ
            BodyTop(g, r, L, pw, ins * k); g.Restore(st);
            using (Pen p = new Pen(Red, 1.8f)) { p.DashStyle = DashStyle.Dash; g.DrawRectangle(p, ho.X, ho.Y, ho.Width, ho.Height); }
            string note = Hit.AngDeg > 1 ? "Ống xiên " + Math.Round(Hit.AngDeg) + "°, lỗ tự nới" : Hit.Slope > 0.002 ? "Ống dốc " + (Hit.Slope * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%, lỗ tự nới" : "Dày " + OpeningSize.R(Hit.T) + " mm";
            Txt(g, note, HDToolTheme.Caption, Grey, px, Height - 16);
        }

        /// <summary>Vẽ ra ảnh cho giao diện WebView2; k: tỷ lệ màn hình.</summary>
        public Bitmap Render(OpeningHit hit, OpeningConfig cfg, int w, int h, float k)
        {
            Hit = hit; Cfg = cfg; Size = new Size(w, h);
            Bitmap b = new Bitmap((int)Math.Round(w * k), (int)Math.Round(h * k)); b.SetResolution(96, 96); // chữ tính bằng point, tránh phóng 2 lần khi Windows để 125, 150%
            using (Graphics g = Graphics.FromImage(b)) { g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.ScaleTransform(k, k); OnPaint(new PaintEventArgs(g, new Rectangle(0, 0, w, h))); }
            return b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Bg);
            if (Width < 120 || Height < 110) return;
            if (Hit == null || Hit.Block.Length > 0)
            {
                Txt(g, Hit == null ? "Chưa có chỗ xuyên nào. Quét ống ở thẻ 1." : Hit.Block + " - không tạo lỗ.", HDToolTheme.Body, Grey, Width / 2f, Height / 2f); return;
            }
            OpeningSize s = OpeningCalc.Size(Hit, Cfg); float ins = (float)(Cfg.Insulation ? Hit.Run.Ins : 0), lw = Width * 0.6f;
            DrawFront(g, Hit.Run, s, ins, lw);
            using (Pen p = new Pen(C(71, 85, 105))) g.DrawLine(p, lw, 12, lw, Height - 12);
            DrawTop(g, Hit.Run, s, ins, lw);
        }
    }
}
