using System;
using System.Collections.Generic;

namespace HDTool
{
    /// <summary>Vị trí mọi nét của một mặt cắt trên mặt bằng. Đơn vị mm thật, gốc ở góc dưới trái khung Crop.</summary>
    public class SectionMarkLayout
    {
        public double[] A, B, CA, CB;   // hai đầu nét cắt, hai tâm vòng tròn
        public double[] Inner;          // phần nét nằm trong khung Crop: x0, y0, x1, y1 (null: không có)
        public double StubA, StubB;     // phần nét nhô khỏi khung Crop ở hai đầu
        public double[] Far, Side0, Side1; // nét xa và hai cạnh vùng nhìn, đã cắt theo khung Crop
        public List<double[]> Zone;     // vùng nhìn, đã cắt theo khung Crop
        public double Z0, Z1;           // bề rộng vùng nhìn dọc theo nét cắt, tính từ điểm gốc mặt cắt
        public string Error;
    }

    /// <summary>1 dòng chữ trong vòng tròn. Cap: chữ hoa cao mấy mm; Y: tâm chữ so với tâm vòng, phần của đường kính; K: ép ngang.</summary>
    public class SectionMarkText { public string Text; public double Cap, Y, K; }

    /// <summary>Phép tính thuần của thẻ Mặt cắt, chạy được ngoài Revit. Trang cropsection.js có bản JS giống hệt (bộ kiểm tra so hai bản).</summary>
    public static class SectionMarkCalc
    {
        public const double MinDia = 6, MaxDia = 18;

        /// <summary>Đoạn t thuộc [t0, t1] của đường p + t*u nằm trong khung 0..w x 0..h. side: cạnh khung ở mỗi đầu (l r b t).</summary>
        public static double[] Cross(double w, double h, double px, double py, double ux, double uy, double t0, double t1, out char s0, out char s1)
        {
            s0 = s1 = ' ';
            double[] p = { -ux, ux, -uy, uy }, q = { px, w - px, py, h - py };
            const string n = "lrbt";
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-9) { if (q[i] < 0) return null; continue; }
                double r = q[i] / p[i];
                if (p[i] < 0) { if (r > t0) { t0 = r; s0 = n[i]; } }
                else if (r < t1) { t1 = r; s1 = n[i]; }
            }
            return t1 - t0 < 1e-6 ? null : new double[] { t0, t1 };
        }

        private static double[] Seg(double w, double h, double px, double py, double ux, double uy, double t0, double t1)
        {
            char a, b; double[] t = Cross(w, h, px, py, ux, uy, t0, t1, out a, out b);
            return t == null ? null : new double[] { px + ux * t[0], py + uy * t[0], px + ux * t[1], py + uy * t[1] };
        }

        /// <param name="e">Đầu cắt nhô khỏi khung Crop: trái, phải, trên, dưới. Số âm = lùi vào trong.</param>
        /// <param name="r">Bán kính vòng tròn theo mm thật (đường kính giấy / 2 x tỷ lệ).</param>
        /// <param name="far">Độ nhìn sâu, nhỏ hơn hoặc bằng 0 = không vẽ vùng nhìn.</param>
        /// <param name="x">Khác null: đường cắt dài bằng vùng nhìn thật của mặt cắt, cộng thêm x[0] ở đầu A, x[1] ở đầu B. null: chạy hết khung Crop theo e.</param>
        public static SectionMarkLayout Make(double w, double h, double px, double py, double ux, double uy, double vx, double vy, double a0, double a1, double far, double[] e, double r, bool wide, double[] x)
        {
            SectionMarkLayout o = new SectionMarkLayout();
            char s0, s1; double[] c = Cross(w, h, px, py, ux, uy, -1e9, 1e9, out s0, out s1);
            if (c == null) { o.Error = "Nằm ngoài khung Crop"; return o; }
            double ta = c[0] - Out(e, s0, ux, uy), tb = c[1] + Out(e, s1, ux, uy);
            if (x != null)
            {
                double b0 = Math.Max(c[0], Math.Min(a0, a1)), b1 = Math.Min(c[1], Math.Max(a0, a1));
                if (b1 - b0 < 1e-6) { o.Error = "Vùng nhìn nằm ngoài khung Crop"; return o; }
                ta = b0 - x[0]; tb = b1 + x[1];
            }
            if (tb - ta < (x != null ? r : 2 * r)) { o.Error = "Đầu cắt lùi quá sâu, hai ký hiệu chạm nhau"; return o; }
            Func<double, double[]> P = delegate(double t) { return new double[] { px + ux * t, py + uy * t }; };
            o.A = P(ta); o.B = P(tb); o.CA = P(ta - r); o.CB = P(tb + r);
            o.StubA = Math.Max(0, c[0] - ta); o.StubB = Math.Max(0, tb - c[1]);
            double i0 = Math.Max(ta, c[0]), i1 = Math.Min(tb, c[1]);
            if (i1 - i0 > 1e-6) o.Inner = new double[] { px + ux * i0, py + uy * i0, px + ux * i1, py + uy * i1 };
            o.Z0 = wide ? ta : Math.Min(a0, a1); o.Z1 = wide ? tb : Math.Max(a0, a1);
            if (far <= 0) return o;
            double fx = px + vx * far, fy = py + vy * far;
            o.Far = Seg(w, h, fx, fy, ux, uy, o.Z0, o.Z1);
            o.Side0 = Seg(w, h, px + ux * o.Z0, py + uy * o.Z0, vx, vy, 0, far);
            o.Side1 = Seg(w, h, px + ux * o.Z1, py + uy * o.Z1, vx, vy, 0, far);
            List<double[]> z = new List<double[]>();
            z.Add(P(o.Z0)); z.Add(P(o.Z1)); z.Add(new double[] { fx + ux * o.Z1, fy + uy * o.Z1 }); z.Add(new double[] { fx + ux * o.Z0, fy + uy * o.Z0 });
            z = Half(Half(Half(Half(z, 0, 0, 1), 0, w, -1), 1, 0, 1), 1, h, -1);
            if (z.Count > 2) o.Zone = z;
            return o;
        }

        private static double Out(double[] e, char s, double ux, double uy)
        {
            double k = s == 'l' ? e[0] : s == 'r' ? e[1] : s == 't' ? e[2] : e[3], c = Math.Abs(s == 'l' || s == 'r' ? ux : uy);
            return k / Math.Max(c, 1.0 / 3); // nét xiên: đầu cắt vẫn cách mép khung đúng số nhập
        }

        /// <summary>Cắt đa giác theo nửa mặt phẳng d * (tọa độ thứ k - m) >= 0.</summary>
        private static List<double[]> Half(List<double[]> z, int k, double m, int d)
        {
            List<double[]> o = new List<double[]>();
            for (int i = 0; i < z.Count; i++)
            {
                double[] a = z[i], b = z[(i + 1) % z.Count]; double x = d * (a[k] - m), y = d * (b[k] - m);
                if (x >= 0) Add(o, a);
                if ((x > 0 && y < 0) || (x < 0 && y > 0)) { double t = x / (x - y); Add(o, new double[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t }); }
            }
            if (o.Count > 1 && Same(o[0], o[o.Count - 1])) o.RemoveAt(o.Count - 1);
            return o;
        }
        private static bool Same(double[] a, double[] b) { return Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1]) < 1; }
        private static void Add(List<double[]> o, double[] p) { if (o.Count == 0 || !Same(o[o.Count - 1], p)) o.Add(p); }

        /// <summary>Tâm nhãn "Nhìn sâu": gần cuối vùng nhìn, sát nét xa, không ra ngoài khung Crop. tw, th: bề rộng, cao nhãn theo mm thật; g: khe hở.</summary>
        public static double[] Label(double w, double h, double px, double py, double ux, double uy, double vx, double vy, SectionMarkLayout o, double far, double tw, double th, double g)
        {
            bool ngang = Math.Abs(ux) >= Math.Abs(uy);
            char a, b; double[] c = Cross(w, h, px, py, ux, uy, o.Z0, o.Z1, out a, out b); if (c == null) c = new double[] { o.Z0, o.Z1 };
            bool last = ngang ? ux > 0 : uy < 0; // đầu bên phải, hoặc đầu dưới
            double t = last ? c[1] : c[0], i = last ? -1 : 1, d;
            if (ngang) { t += i * (tw / 2 + g); d = far > th + 2 * g ? far - th / 2 - g : far + th / 2 + g; }
            else { t += i * (th / 2 + g); d = far > tw + 2 * g ? far / 2 : far + tw / 2 + g; }
            double x = px + ux * t + vx * d, y = py + uy * t + vy * d;
            return new double[] { Math.Max(tw / 2 + g, Math.Min(w - tw / 2 - g, x)), Math.Max(th / 2 + g, Math.Min(h - th / 2 - g, y)) };
        }

        /// <summary>Chữ trong vòng tròn. ten: tên view ở nửa dưới, nửa trên trống (Sếp chốt V210); mot: tên view ở giữa, không vạch ngang; so: số chi tiết / số trang in như Revit.</summary>
        public static List<SectionMarkText> Lines(string kind, string name, string detail, string sheet, double dia, string font, bool bold)
        {
            List<SectionMarkText> l = new List<SectionMarkText>(); name = (name ?? "").Trim();
            if (kind == "so") { l.Add(Fit(string.IsNullOrEmpty(detail) ? "-" : detail, dia, 0.275, 0.235, font, bold)); l.Add(Fit(string.IsNullOrEmpty(sheet) ? "-" : sheet, dia, 0.2, -0.215, font, bold)); }
            else if (kind == "mot") l.Add(Fit(name, dia, 0.32, 0, font, bold));
            else l.Add(Fit(name, dia, 0.275, -0.235, font, bold));
            return l;
        }

        /// <summary>Cho chữ nằm gọn trong vòng tròn: ép ngang tới 60%, rồi thu nhỏ, rồi ép tới 40%, vẫn dài thì cắt bớt đuôi. cap, y: phần của đường kính.</summary>
        public static SectionMarkText Fit(string s, double dia, double cap, double y, string font, bool bold)
        {
            SectionMarkText t = new SectionMarkText { Text = s, Y = y }; double k = Ratio(s, cap, y, font, bold);
            while (k < 0.6 && cap > 0.13) { cap = Math.Max(0.13, cap * 0.92); k = Ratio(s, cap, y, font, bold); }
            for (int n = s.Length - 1; k < 0.4 && n > 0; n--) { t.Text = s.Substring(0, n).TrimEnd() + "…"; k = Ratio(t.Text, cap, y, font, bold); }
            t.Cap = Math.Round(cap * dia, 2); t.K = Math.Round(Math.Max(0.4, Math.Min(1, Math.Floor(k / 0.05 + 1e-6) * 0.05)), 2);
            return t;
        }

        /// <summary>Bề ngang dây cung chỗ mép chữ chia cho bề ngang chữ, vòng tròn đường kính 1.</summary>
        private static double Ratio(string s, double cap, double y, string font, bool bold)
        {
            double w = GridHeadCalc.TextWidth(s, cap, font) * (bold ? 1.1 : 1), e = Math.Min(0.475, Math.Abs(y) + cap / 2);
            return w <= 0 ? 1 : 2 * Math.Sqrt(0.25 - e * e) * 0.92 / w;
        }
    }
}
