using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace HDTool
{
    /// <summary>
    /// Icon 3D kiểu Revit (Web Portal, Version 144): khối isometric 3 mặt sáng / vừa / tối, ống tròn đổ bóng,
    /// viền mảnh xám đậm. Vẽ trên lưới 32x32 (giống PreviewStudio/HDTool_WebPortal.html). Không phụ thuộc Sáng/Tối.
    /// </summary>
    public static class HDToolIcons3D
    {
        private static readonly Color O = C(51, 65, 85);
        private static readonly Color[] WAT = { C(28, 93, 147), C(61, 151, 214), C(212, 238, 253) };
        private static readonly Color[] DRN = { C(63, 98, 18), C(132, 177, 52), C(229, 245, 205) };
        private static readonly Color[] GAS = { C(124, 45, 18), C(217, 115, 58), C(253, 220, 194) };
        private static readonly Color[] BLU = { C(30, 64, 175), C(59, 130, 246), C(219, 234, 254) };
        private static readonly Color[] DUCT = { C(238, 245, 248), C(191, 213, 222), C(134, 167, 181) };
        private static readonly Color[] ORG = { C(253, 231, 199), C(244, 184, 96), C(201, 130, 42) };
        private static readonly Color[] PUR = { C(237, 228, 255), C(167, 139, 250), C(109, 40, 217) };
        private static readonly Color[] SKY = { C(224, 242, 254), C(147, 197, 253), C(59, 130, 246) };
        private static readonly Color BlueLine = C(37, 99, 235);

        private static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        private static readonly HashSet<string> Keys = new HashSet<string>(new[] {
            "align", "grid", "level", "crop", "pipe", "duct", "cad2duct", "cad2gas", "cad2water", "cad2drain", "cad2grid", "glasswall", "stair", "mepopening", "gridhead", "section", "viewshot", "sheetlist", "sheetsync",
            "layers", "family", "update", "menu", "hash", "ruler", "valve", "warn" });

        public static bool Has(string key) { return key != null && Keys.Contains(key.ToLowerInvariant()); }

        private class K
        {
            public Graphics G; public float S, X, Y, Px;
            public PointF P(float x, float y) { return new PointF(X + x * S, Y + y * S); }
            public float W(float w) { return Math.Max(0.7f, w * S); }
            public bool Small { get { return Px < 20; } }
        }

        /// <summary>Vẽ icon 3D vào vùng r. Trả về false nếu khoá chưa có bản 3D (người gọi tự vẽ icon nét).</summary>
        public static bool Draw(Graphics g, string key, RectangleF r)
        {
            string k0 = (key ?? "").ToLowerInvariant();
            if (!Keys.Contains(k0)) return false;
            float side = Math.Min(r.Width, r.Height);
            K k = new K { G = g, S = side / 32f, X = r.X + (r.Width - side) / 2f, Y = r.Y + (r.Height - side) / 2f, Px = side };
            SmoothingMode sm = g.SmoothingMode; PixelOffsetMode pm = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            try
            {
                switch (k0)
                {
                    case "align": Grid(k, true); break;
                    case "grid": Grid(k, false); break;
                    case "level": Level(k); break;
                    case "crop":
                        Box(k, 16, 25.5f, 7.5f, 7.5f, 10, SKY);
                        using (Pen p = Pn(k, BlueLine, 1.3f)) { p.DashPattern = new float[] { 4f / 1.3f, 2f / 1.3f }; RectF(k, p, 3, 3, 26, 26); }
                        foreach (float[] c in new[] { new float[] { 2, 2, 1, 1 }, new float[] { 30, 2, -1, 1 }, new float[] { 2, 30, 1, -1 }, new float[] { 30, 30, -1, -1 } })
                            FillPoly(k, BlueLine, null, c[0], c[1], c[0] + 4 * c[2], c[1], c[0] + 4 * c[2], c[1] + 1.6f * c[3], c[0] + 1.6f * c[2], c[1] + 1.6f * c[3], c[0] + 1.6f * c[2], c[1] + 4 * c[3], c[0], c[1] + 4 * c[3]);
                        break;
                    case "pipe":
                        Tube(k, "M2 9 H11 Q18 9 18 16 V31", WAT, 6);
                        FillRect(k, WAT[0], 9.5f, 5, 2.6f, 8, true);
                        Badge(k, 20, 1, 11, C(37, 99, 235), "Σ", 8);
                        break;
                    case "duct":
                        Box(k, 13, 30, 14, 6, 8, DUCT);
                        Badge(k, 20, 1, 11, C(37, 99, 235), "Σ", 8);
                        break;
                    case "cad2duct":
                        Paper(k, 2, 2, 13, 15); CadLines(k, 2, 2);
                        Box(k, 23, 31, 10, 6, 7, DUCT);
                        Arrow(k, "M9 19 Q9 25 13.5 25", 15, 25, 0);
                        break;
                    case "cad2gas":
                        Paper(k, 2, 2, 13, 15); CadLines(k, 2, 2);
                        Tube(k, "M9 26 H17", GAS, 3.6f);
                        Tube(k, "M17 26 L22 21 H31", GAS, 3);
                        Tube(k, "M17 26 L22 31 H31", GAS, 3);
                        FillRect(k, C(154, 52, 18), 15.5f, 23.5f, 4, 5, true);
                        Arrow(k, "M5 18.5 Q5 23 8 24.5", 8.5f, 24.8f, 25);
                        break;
                    case "cad2water":
                        Paper(k, 2, 2, 11, 13); CadLines(k, 1, 1);
                        Tube(k, "M10 19 H20 Q24 19 24 23 V25 Q24 29 28 29 H31", WAT, 4.6f);
                        FillRect(k, C(71, 85, 105), 13.4f, 16, 5, 6, true);
                        Wheel(k, 15.9f, 11.5f);
                        Arrow(k, "M4 16.5 Q4 19 6.5 19.5", 7.5f, 19.6f, 8);
                        break;
                    case "cad2grid":
                        Paper(k, 2, 2, 11, 13); CadLines(k, 1, 1);
                        using (Pen p = Pn(k, C(29, 78, 216), 1.2f)) { p.DashPattern = new float[] { 2.5f, 1.3f }; Ln(k, p, 17, 21, 31, 21); Ln(k, p, 24, 14, 24, 31); }
                        Bubble(k, 24, 9, "1"); Bubble(k, 11.5f, 21, "A");
                        Arrow(k, "M4 16.5 Q4 19 6.5 20", 6.3f, 20.2f, 8);
                        break;
                    case "gridhead":
                        // Cùng 1 lưới trục, vòng to và vòng nhỏ
                        using (Pen p = Pn(k, C(29, 78, 216), 1.2f)) { p.DashPattern = new float[] { 2.5f, 1.3f }; Ln(k, p, 10, 17, 10, 31); Ln(k, p, 25, 12, 25, 31); Ln(k, p, 3, 25, 31, 25); }
                        using (Brush b = new SolidBrush(C(238, 242, 255))) using (Pen p = Pn(k, C(67, 56, 202), 1.7f)) { PointF a = k.P(2.5f, 2.5f); k.G.FillEllipse(b, a.X, a.Y, 15 * k.S, 15 * k.S); k.G.DrawEllipse(p, a.X, a.Y, 15 * k.S, 15 * k.S); }
                        using (Pen p = Pn(k, C(49, 46, 129), 1.9f)) { Ln(k, p, 10, 6.5f, 10, 13.5f); Ln(k, p, 7.9f, 8.4f, 10, 6.5f); }
                        using (Brush b = new SolidBrush(C(226, 232, 240))) using (Pen p = Pn(k, C(71, 85, 105), 1.3f)) { PointF a = k.P(21.2f, 4.4f); k.G.FillEllipse(b, a.X, a.Y, 7.6f * k.S, 7.6f * k.S); k.G.DrawEllipse(p, a.X, a.Y, 7.6f * k.S, 7.6f * k.S); }
                        break;
                    case "section":
                        // Khối nhà 3D bị mặt phẳng cắt xuyên qua, ký hiệu tròn + tam giác đen chỉ hướng nhìn
                        Box(k, 20, 30, 11, 11, 11, SKY);
                        FillPoly(k, C(165, 180, 252), C(67, 56, 202), 13, 11.5f, 27, 19.5f, 27, 31, 13, 23);
                        FillPoly(k, C(15, 23, 42), null, 8.5f, 0.8f, 16.6f, 8.8f, 0.4f, 8.8f);
                        using (Brush b = new SolidBrush(Color.White)) using (Pen p = Pn(k, C(15, 23, 42), 1.5f)) { PointF a = k.P(3, 3.8f); k.G.FillEllipse(b, a.X, a.Y, 11 * k.S, 11 * k.S); k.G.DrawEllipse(p, a.X, a.Y, 11 * k.S, 11 * k.S); Ln(k, p, 3.4f, 9.3f, 13.6f, 9.3f); }
                        break;
                    case "viewshot":
                        // Máy ảnh 3D: thân hộp, ống kính, đèn chớp
                        FillPoly(k, C(203, 213, 225), O, 2, 11, 16, 5, 30, 11, 16, 17);
                        FillPoly(k, C(100, 116, 139), O, 2, 11, 16, 17, 16, 29, 2, 22);
                        FillPoly(k, C(71, 85, 105), O, 30, 11, 16, 17, 16, 29, 30, 22);
                        FillPoly(k, C(251, 191, 36), O, 10.5f, 6.5f, 16, 4, 21.5f, 6.5f, 16, 9);
                        using (Brush b = new SolidBrush(C(30, 41, 59))) using (Brush b2 = new SolidBrush(C(129, 140, 248))) using (Brush b3 = new SolidBrush(Color.White)) using (Pen p = Pn(k, C(226, 232, 240), 1.2f))
                        { PointF a = k.P(18.4f, 13.6f), c = k.P(20.4f, 16), d = k.P(21.4f, 17); k.G.FillEllipse(b, a.X, a.Y, 9.6f * k.S, 11.6f * k.S); k.G.DrawEllipse(p, a.X, a.Y, 9.6f * k.S, 11.6f * k.S); k.G.FillEllipse(b2, c.X, c.Y, 5.8f * k.S, 7f * k.S); k.G.FillEllipse(b3, d.X, d.Y, 1.8f * k.S, 2.2f * k.S); }
                        break;
                    case "mepopening":
                        // Khối tường 3D có lỗ, ống xuyên qua
                        FillPoly(k, C(203, 213, 225), O, 5, 9, 15, 3, 21, 6, 11, 12);
                        FillPoly(k, C(148, 163, 184), O, 5, 9, 11, 12, 11, 31, 5, 28);
                        FillPoly(k, C(226, 232, 240), O, 11, 12, 21, 6, 21, 25, 11, 31);
                        FillPoly(k, C(30, 41, 59), O, 13, 16.5f, 19, 13, 19, 21, 13, 24.5f);
                        Tube(k, "M16 18.8 L29 26", WAT, 5);
                        break;
                    case "glasswall":
                        // Vách kính 3D: mặt kính + cạnh dày + đáy, đố xám đậm, 1 ô cửa tam giác nét đứt
                        FillPoly(k, C(191, 227, 245), O, 4, 27, 4, 8, 20, 3, 20, 22);
                        FillPoly(k, C(127, 182, 211), O, 20, 3, 27, 7, 27, 26, 20, 22);
                        FillPoly(k, C(100, 116, 139), O, 4, 27, 20, 22, 27, 26, 11, 31);
                        using (Pen p = Pn(k, C(71, 85, 105), 1.5f)) { Ln(k, p, 9.3f, 25.4f, 9.3f, 6.4f); Ln(k, p, 14.6f, 23.7f, 14.6f, 4.7f); Ln(k, p, 4, 17.5f, 20, 12.5f); }
                        using (Pen p = Pn(k, C(217, 119, 6), 1f)) { p.DashPattern = new float[] { 2f, 1.4f }; k.G.DrawLines(p, new PointF[] { k.P(14.6f, 13.5f), k.P(9.8f, 19), k.P(14.6f, 23.2f) }); }
                        using (Pen p = Pn(k, Color.White, .9f)) { Ln(k, p, 5.5f, 12.5f, 8, 9.5f); Ln(k, p, 10.8f, 10.8f, 13.2f, 8); }
                        break;
                    case "stair":
                        // Bậc thang 3D: 4 khối cao dần về phía sau, mặt bậc vàng nhạt
                        FillPoly(k, C(148, 163, 184), O, 8.1f, 24.8f, 4.8f, 22.9f, 4.8f, 8.1f, 8.1f, 10);
                        FillPoly(k, C(203, 213, 225), O, 8.1f, 24.8f, 17.7f, 19.3f, 17.7f, 4.5f, 8.1f, 10);
                        FillPoly(k, C(253, 230, 138), O, 8.1f, 10, 4.8f, 8.1f, 14.4f, 2.6f, 17.7f, 4.5f);
                        FillPoly(k, C(148, 163, 184), O, 11.4f, 26.7f, 8.1f, 24.8f, 8.1f, 13.7f, 11.4f, 15.6f);
                        FillPoly(k, C(203, 213, 225), O, 11.4f, 26.7f, 20.9f, 21.2f, 20.9f, 10.1f, 11.4f, 15.6f);
                        FillPoly(k, C(253, 230, 138), O, 11.4f, 15.6f, 8.1f, 13.7f, 17.7f, 8.2f, 20.9f, 10.1f);
                        FillPoly(k, C(148, 163, 184), O, 14.7f, 28.6f, 11.4f, 26.7f, 11.4f, 19.3f, 14.7f, 21.2f);
                        FillPoly(k, C(203, 213, 225), O, 14.7f, 28.6f, 24.2f, 23.1f, 24.2f, 15.7f, 14.7f, 21.2f);
                        FillPoly(k, C(253, 230, 138), O, 14.7f, 21.2f, 11.4f, 19.3f, 20.9f, 13.8f, 24.2f, 15.7f);
                        FillPoly(k, C(148, 163, 184), O, 18, 30.5f, 14.7f, 28.6f, 14.7f, 24.9f, 18, 26.8f);
                        FillPoly(k, C(203, 213, 225), O, 18, 30.5f, 27.5f, 25, 27.5f, 21.3f, 18, 26.8f);
                        FillPoly(k, C(253, 230, 138), O, 18, 26.8f, 14.7f, 24.9f, 24.2f, 19.4f, 27.5f, 21.3f);
                        break;
                    case "cad2drain":
                        Paper(k, 2, 2, 11, 13); CadLines(k, 1, 1);
                        Tube(k, "M9 18 L23 23.5 Q27 25 27 29 V31", DRN, 4.6f);
                        FillRect(k, C(71, 85, 105), 5.5f, 15.6f, 7, 2.6f, true);
                        Arrow(k, "M14 13 L20 15.3", 21f, 15.7f, 21);
                        break;
                    case "sheetlist":
                        FillRect(k, C(226, 232, 240), 9, 1.5f, 18, 23, true);
                        Paper(k, 4, 4, 18, 25);
                        using (Pen p = Pn(k, C(148, 163, 184), 1f)) { Ln(k, p, 7, 9, 17, 9); Ln(k, p, 7, 12, 17, 12); Ln(k, p, 7, 15, 14, 15); }
                        FillRect(k, C(219, 234, 254), 4, 22.5f, 18, 6.5f, true);
                        using (Pen p = Pn(k, C(100, 116, 139), .6f)) Ln(k, p, 15, 22.5f, 15, 29);
                        Badge(k, 20, 19, 11, C(22, 163, 74), "X", 8);
                        break;
                    case "sheetsync":
                        Badge(k, 2, 4, 14, C(22, 163, 74), "X", 10);
                        Paper(k, 15, 9, 14, 19);
                        using (Pen p = Pn(k, C(148, 163, 184), 1f)) { Ln(k, p, 18, 14, 26, 14); Ln(k, p, 18, 17, 26, 17); Ln(k, p, 18, 20, 23, 20); }
                        FillRect(k, C(219, 234, 254), 15, 23, 14, 5, true);
                        Arrow(k, "M7 20 Q7 28 13 28", 14.5f, 28, 0);
                        Arrow(k, "M22 6.5 Q22 2.5 17.5 2.5", 16.2f, 2.5f, 180);
                        break;
                    case "layers":
                        Box(k, 16, 31, 12, 12, 2.6f, new[] { C(252, 165, 165), C(239, 68, 68), C(185, 28, 28) });
                        Box(k, 16, 25, 12, 12, 2.6f, new[] { C(253, 230, 138), C(245, 158, 11), C(180, 83, 9) });
                        Box(k, 16, 19, 12, 12, 2.6f, new[] { C(165, 243, 252), C(6, 182, 212), C(14, 116, 144) });
                        break;
                    case "family":
                        Box(k, 13, 30.5f, 8.5f, 8.5f, 9, ORG);
                        Box(k, 25, 24, 4.5f, 4.5f, 10, PUR);
                        break;
                    case "update":
                        TubeArc(k, 16, 16, 10, -60, -290, BLU, 3.4f);
                        FillPoly(k, C(29, 78, 216), O, 22.3f, 17.4f, 29.6f, 17.4f, 25.9f, 11.8f);
                        FillPoly(k, C(22, 163, 74), C(20, 83, 45), 14, 10, 18, 10, 18, 15, 21, 15, 16, 21, 11, 15, 14, 15);
                        break;
                    case "menu":
                        MenuTile(k, 3, 3, C(59, 130, 246), C(29, 78, 216));
                        MenuTile(k, 17, 3, C(6, 182, 212), C(14, 116, 144));
                        MenuTile(k, 3, 17, C(245, 158, 11), C(180, 83, 9));
                        MenuTile(k, 17, 17, C(167, 139, 250), C(109, 40, 217));
                        break;
                    case "hash":
                        Tube(k, "M2 17 H30", WAT, 6);
                        FillRect(k, WAT[0], 9, 12.5f, 3, 9, true);
                        FillRect(k, WAT[0], 20, 12.5f, 3, 9, true);
                        break;
                    case "ruler":
                        Box(k, 19, 27, 21, 5, 4, new[] { C(254, 243, 199), C(251, 191, 36), C(180, 83, 9) });
                        using (Pen p = Pn(k, C(120, 53, 15), .8f)) { Ln(k, p, 4, 18.5f, 5.6f, 19.4f); Ln(k, p, 7.5f, 16.5f, 9.1f, 17.4f); Ln(k, p, 11, 14.5f, 12.6f, 15.4f); Ln(k, p, 14.5f, 12.5f, 16.1f, 13.4f); }
                        break;
                    case "valve":
                        Tube(k, "M2 22 H30", WAT, 5.5f);
                        FillRect(k, C(71, 85, 105), 12.5f, 18, 7, 8, true);
                        Wheel(k, 16, 12);
                        break;
                    case "warn":
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            gp.AddPolygon(new[] { k.P(16, 3), k.P(30, 28), k.P(2, 28) });
                            using (LinearGradientBrush b = new LinearGradientBrush(k.P(0, 3), k.P(0, 28), C(248, 113, 113), C(185, 28, 28))) g.FillPath(b, gp);
                            using (Pen p = Pn(k, C(127, 29, 29), .8f)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, gp); }
                        }
                        using (Pen p = Pn(k, Color.White, 2.6f)) { p.StartCap = p.EndCap = LineCap.Round; Ln(k, p, 16, 11, 16, 19); }
                        FillEllipse(k, Color.White, 16, 23.5f, 1.6f, 1.6f);
                        break;
                }
            }
            finally { g.SmoothingMode = sm; g.PixelOffsetMode = pm; }
            return true;
        }

        // ---------------- Hình cơ bản ----------------
        private static Pen Pn(K k, Color c, float w) { Pen p = new Pen(c, k.W(w)); p.LineJoin = LineJoin.Round; return p; }
        private static void Ln(K k, Pen p, float x1, float y1, float x2, float y2) { k.G.DrawLine(p, k.P(x1, y1), k.P(x2, y2)); }
        private static void RectF(K k, Pen p, float x, float y, float w, float h) { PointF a = k.P(x, y); k.G.DrawRectangle(p, a.X, a.Y, w * k.S, h * k.S); }

        private static void FillRect(K k, Color c, float x, float y, float w, float h, bool outline)
        {
            PointF a = k.P(x, y);
            using (SolidBrush b = new SolidBrush(c)) k.G.FillRectangle(b, a.X, a.Y, w * k.S, h * k.S);
            if (outline) using (Pen p = Pn(k, k.Small ? O : C(100, 116, 139), .6f)) k.G.DrawRectangle(p, a.X, a.Y, w * k.S, h * k.S);
        }

        private static void FillEllipse(K k, Color c, float cx, float cy, float rx, float ry)
        {
            PointF a = k.P(cx - rx, cy - ry);
            using (SolidBrush b = new SolidBrush(c)) k.G.FillEllipse(b, a.X, a.Y, 2 * rx * k.S, 2 * ry * k.S);
        }

        private static void FillPoly(K k, Color fill, Color? line, params float[] xy)
        {
            PointF[] pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = k.P(xy[i * 2], xy[i * 2 + 1]);
            using (SolidBrush b = new SolidBrush(fill)) k.G.FillPolygon(b, pts);
            if (line.HasValue) using (Pen p = Pn(k, line.Value, .6f)) k.G.DrawPolygon(p, pts);
        }

        /// <summary>Khối hộp isometric: đỉnh đáy trước (cx,cy), a sang trái-sau, b sang phải-sau, h cao, màu [nóc, trái, phải].</summary>
        private static void Box(K k, float cx, float cy, float a, float b, float h, Color[] c)
        {
            float lx = -.866f * a, ly = -.5f * a, rx = .866f * b, ry = -.5f * b;
            FillPoly(k, c[1], O, cx, cy, cx + lx, cy + ly, cx + lx, cy + ly - h, cx, cy - h);
            FillPoly(k, c[2], O, cx, cy, cx + rx, cy + ry, cx + rx, cy + ry - h, cx, cy - h);
            FillPoly(k, c[0], O, cx, cy - h, cx + lx, cy + ly - h, cx + lx + rx, cy + ly + ry - h, cx + rx, cy + ry - h);
        }

        /// <summary>Đường dạng SVG rút gọn (chỉ M, L, H, V, Q tuyệt đối) -> GraphicsPath theo lưới 32.</summary>
        private static GraphicsPath PathOf(K k, string d)
        {
            GraphicsPath gp = new GraphicsPath();
            string[] t = d.Replace(",", " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> tok = new List<string>();
            foreach (string s in t)
            {
                if (s.Length > 1 && char.IsLetter(s[0])) { tok.Add(s.Substring(0, 1)); tok.Add(s.Substring(1)); }
                else tok.Add(s);
            }
            float cx = 0, cy = 0; int i = 0; char cmd = 'M';
            Func<float> num = () => float.Parse(tok[i++], CultureInfo.InvariantCulture);
            while (i < tok.Count)
            {
                if (char.IsLetter(tok[i][0])) cmd = tok[i++][0];
                switch (cmd)
                {
                    case 'M': cx = num(); cy = num(); gp.StartFigure(); break;
                    case 'L': { float x = num(), y = num(); gp.AddLine(k.P(cx, cy), k.P(x, y)); cx = x; cy = y; break; }
                    case 'H': { float x = num(); gp.AddLine(k.P(cx, cy), k.P(x, cy)); cx = x; break; }
                    case 'V': { float y = num(); gp.AddLine(k.P(cx, cy), k.P(cx, y)); cy = y; break; }
                    case 'Q':
                        {
                            float qx = num(), qy = num(), x = num(), y = num();
                            PointF p0 = k.P(cx, cy), q = k.P(qx, qy), p3 = k.P(x, y);
                            PointF c1 = new PointF(p0.X + 2f / 3f * (q.X - p0.X), p0.Y + 2f / 3f * (q.Y - p0.Y));
                            PointF c2 = new PointF(p3.X + 2f / 3f * (q.X - p3.X), p3.Y + 2f / 3f * (q.Y - p3.Y));
                            gp.AddBezier(p0, c1, c2, p3); cx = x; cy = y; break;
                        }
                    default: i++; break;
                }
            }
            return gp;
        }

        /// <summary>Ống tròn: viền + lớp tối / vừa / sáng (vệt sáng lệch lên trên-trái).</summary>
        private static void Tube(K k, string d, Color[] c, float w)
        {
            using (GraphicsPath gp = PathOf(k, d)) TubePath(k, gp, c, w);
        }

        private static void TubeArc(K k, float cx, float cy, float r, float start, float sweep, Color[] c, float w)
        {
            using (GraphicsPath gp = new GraphicsPath())
            {
                PointF a = k.P(cx - r, cy - r);
                gp.AddArc(a.X, a.Y, 2 * r * k.S, 2 * r * k.S, start, sweep);
                TubePath(k, gp, c, w);
            }
        }

        private static void TubePath(K k, GraphicsPath gp, Color[] c, float w)
        {
            Action<Color, float> sw = (col, ww) => { using (Pen p = new Pen(col, Math.Max(0.6f, ww * k.S))) { p.LineJoin = LineJoin.Round; k.G.DrawPath(p, gp); } };
            sw(O, w + 1.1f); sw(c[0], w); sw(c[1], w * .62f);
            using (GraphicsPath hl = (GraphicsPath)gp.Clone())
            using (Matrix m = new Matrix())
            {
                m.Translate(-w * .1f * k.S, -w * .14f * k.S);
                hl.Transform(m);
                using (Pen p = new Pen(c[2], Math.Max(0.5f, w * .22f * k.S))) { p.LineJoin = LineJoin.Round; k.G.DrawPath(p, hl); }
            }
        }

        private static void Paper(K k, float x, float y, float w, float h)
        {
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(90, 148, 163, 184))) { PointF a = k.P(x + 1.2f, y + 1.2f); k.G.FillRectangle(sh, a.X, a.Y, w * k.S, h * k.S); }
            FillPoly(k, Color.White, C(100, 116, 139), x, y, x + w - 3, y, x + w, y + 3, x + w, y + h, x, y + h);
            FillPoly(k, C(226, 232, 240), C(100, 116, 139), x + w - 3, y, x + w - 3, y + 3, x + w, y + 3);
        }

        private static void CadLines(K k, float x, float y)
        {
            using (Pen p = Pn(k, C(239, 68, 68), .9f)) { Ln(k, p, x + 2, y + 4, x + 9, y + 4); Ln(k, p, x + 2, y + 7, x + 9, y + 7); Ln(k, p, x + 2, y + 10, x + 6, y + 10); }
        }

        private static void Badge(K k, float x, float y, float s, Color col, string t, float fs)
        {
            PointF a = k.P(x, y);
            RectangleF r = new RectangleF(a.X, a.Y, s * k.S, s * k.S);
            using (GraphicsPath gp = HDToolTheme.RoundRect(r, Math.Max(1f, 2 * k.S)))
            {
                using (SolidBrush b = new SolidBrush(col)) k.G.FillPath(b, gp);
                using (Pen p = Pn(k, O, .5f)) k.G.DrawPath(p, gp);
            }
            using (SolidBrush hl = new SolidBrush(Color.FromArgb(46, 255, 255, 255))) k.G.FillRectangle(hl, r.X + .8f * k.S, r.Y + .8f * k.S, r.Width - 1.6f * k.S, r.Height / 2 - .8f * k.S);
            if (k.Px < 14) return;
            using (Font f = new Font("Segoe UI", Math.Max(5f, fs * k.S), FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Color.White))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                k.G.DrawString(t, f, b, new RectangleF(r.X, r.Y + .3f * k.S, r.Width, r.Height), sf);
        }

        private static void Arrow(K k, string d, float hx, float hy, float ang)
        {
            using (GraphicsPath gp = PathOf(k, d))
            using (Pen p = Pn(k, BlueLine, 1.6f)) { p.StartCap = p.EndCap = LineCap.Round; k.G.DrawPath(p, gp); }
            double a = ang * Math.PI / 180;
            Func<float, float, PointF> rot = (x, y) => k.P(hx + (float)(x * Math.Cos(a) - y * Math.Sin(a)), hy + (float)(x * Math.Sin(a) + y * Math.Cos(a)));
            using (SolidBrush b = new SolidBrush(BlueLine)) k.G.FillPolygon(b, new[] { rot(0, -2.6f), rot(4.2f, 0), rot(0, 2.6f) });
        }

        private static void Wheel(K k, float x, float y)
        {
            using (Pen p = Pn(k, C(71, 85, 105), 1.2f)) Ln(k, p, x, y + 5, x, y);
            PointF a = k.P(x - 3.6f, y - 1.5f);
            using (SolidBrush b = new SolidBrush(C(220, 38, 38))) k.G.FillEllipse(b, a.X, a.Y, 7.2f * k.S, 3f * k.S);
            using (Pen p = Pn(k, C(127, 29, 29), .6f)) k.G.DrawEllipse(p, a.X, a.Y, 7.2f * k.S, 3f * k.S);
            FillEllipse(k, C(252, 165, 165), x, y - .4f, 2f, .6f);
        }

        private static void MenuTile(K k, float x, float y, Color top, Color bot)
        {
            PointF a = k.P(x, y);
            RectangleF r = new RectangleF(a.X, a.Y, 12 * k.S, 12 * k.S);
            float rad = Math.Max(1f, 2.5f * k.S);
            using (GraphicsPath gp = HDToolTheme.RoundRect(r, rad))
            {
                using (SolidBrush b = new SolidBrush(bot)) k.G.FillPath(b, gp);
                using (Pen p = Pn(k, O, .6f)) k.G.DrawPath(p, gp);
            }
            using (GraphicsPath gp = HDToolTheme.RoundRect(new RectangleF(r.X, r.Y, r.Width, 10 * k.S), rad))
            using (SolidBrush b = new SolidBrush(top)) k.G.FillPath(b, gp);
            using (GraphicsPath gp = HDToolTheme.RoundRect(new RectangleF(r.X + 1.5f * k.S, r.Y + 1.2f * k.S, 9 * k.S, 3.2f * k.S), Math.Max(.5f, 1.5f * k.S)))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(90, 255, 255, 255))) k.G.FillPath(b, gp);
        }

        // Trục lưới A / 1 (+ đường cao độ có cờ cam khi là nút Căn Chỉnh)
        private static void Grid(K k, bool withLevel)
        {
            using (Pen p = Pn(k, C(29, 78, 216), 1.2f)) { p.DashPattern = new float[] { 2.5f, 1.3f }; Ln(k, p, 9, 12.5f, 9, 30); Ln(k, p, 21, 12.5f, 21, 30); }
            Bubble(k, 9, 7, "A"); Bubble(k, 21, 7, "1");
            if (withLevel)
            {
                using (Pen p = Pn(k, C(71, 85, 105), 1.4f)) Ln(k, p, 2, 23, 24, 23);
                FillPoly(k, C(245, 158, 11), O, 24, 23, 30, 19.5f, 30, 26.5f);
            }
        }

        private static void Level(K k)
        {
            using (Pen p = Pn(k, C(71, 85, 105), 1.4f)) { Ln(k, p, 2, 9, 23, 9); Ln(k, p, 2, 22, 23, 22); }
            FillPoly(k, C(245, 158, 11), O, 23, 9, 30, 5, 30, 13);
            FillPoly(k, C(245, 158, 11), O, 23, 22, 30, 18, 30, 26);
            using (Pen p = Pn(k, C(37, 99, 235), 1.2f)) { p.EndCap = LineCap.ArrowAnchor; Ln(k, p, 12, 20, 12, 11.5f); }
        }

        private static void Bubble(K k, float cx, float cy, string t)
        {
            float r = 5.3f;
            PointF a = k.P(cx - r, cy - r);
            RectangleF rc = new RectangleF(a.X, a.Y, 2 * r * k.S, 2 * r * k.S);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(rc);
                using (PathGradientBrush b = new PathGradientBrush(gp))
                {
                    b.CenterColor = Color.White; b.SurroundColors = new[] { C(191, 219, 254) };
                    b.CenterPoint = k.P(cx - 1.6f, cy - 2f);
                    k.G.FillPath(b, gp);
                }
                using (Pen p = Pn(k, C(29, 78, 216), 1f)) k.G.DrawPath(p, gp);
            }
            if (k.Px < 20) return;
            using (Font f = new Font("Segoe UI", 7.5f * k.S, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(C(30, 58, 138)))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                k.G.DrawString(t, f, b, new RectangleF(rc.X, rc.Y + .4f * k.S, rc.Width, rc.Height), sf);
        }
    }
}
