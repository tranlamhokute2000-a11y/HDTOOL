using System;
using System.Collections.Generic;
using System.Linq;

namespace HDTool
{
    public class StairOpt
    {
        public int Kind, Side;                 // Kind: 0 vế song song, 1 thang thẳng. Side: lan can 0 không, 1 cạnh trong, 2 hai cạnh
        public bool Fx, Fy, Hole, Arrow, Own;
        public double B, W, Gap, T, Tl, Off, Mh, Mb;
        public string Type = "", Rail = "";
        /// <summary>Bề rộng cả thang.</summary>
        public double Wide { get { return Kind == 1 ? W : 2 * W + Gap; } }
        public double Lane0(int lane) { return lane == 0 ? 0 : W + Gap; }
    }
    public class StairRunData { public double X, E, Z; public int Lane, N; }
    public class StairLandData { public double Z; public List<double[]> P = new List<double[]>(); }
    public class StairFloor
    {
        public string A, B, Name;              // Id Level dưới, trên
        public List<StairRunData> Runs = new List<StairRunData>();
        public List<StairLandData> Lands = new List<StairLandData>();
        public int N { get { return Runs.Sum(r => r.N); } }
    }
    /// <summary>Vị trí lồng thang: gốc = mép sàn chỗ bậc đầu, D = hướng đi lên, U = hướng ngang lồng. mm.</summary>
    public class StairSpot { public double X, Y, Dx, Dy, Ux, Uy, L, W; }

    /// <summary>Phần tính và kiểm lại của Dựng Cầu Thang Bộ, không đụng Revit. x dọc lồng thang, y ngang lồng, z từ chân thang, mm.</summary>
    public static class StairPlan
    {
        /// <summary>3 điểm bấm trên mặt bằng: mép sàn chỗ bậc đầu, cuối lồng theo hướng lên, cạnh bên kia.</summary>
        public static StairSpot Spot(double[] a, double[] b, double[] c, out string err)
        {
            err = null; double dx = b[0] - a[0], dy = b[1] - a[1], l = Math.Sqrt(dx * dx + dy * dy);
            if (l < 600) { err = "Điểm 1 và điểm 2 quá gần nhau. Bấm lại 3 điểm."; return null; }
            dx /= l; dy /= l; double w = -dy * (c[0] - a[0]) + dx * (c[1] - a[1]), s = w < 0 ? -1 : 1;
            if (Math.Abs(w) < 300) { err = "Điểm 3 phải nằm ở cạnh bên kia lồng thang. Bấm lại 3 điểm."; return null; }
            return new StairSpot { X = a[0], Y = a[1], Dx = dx, Dy = dy, Ux = -dy * s, Uy = dx * s, L = l, W = Math.Abs(w) };
        }

        /// <summary>Góc lệch so với trục ngang / dọc gần nhất, độ.</summary>
        public static double Skew(StairSpot s) { double a = Math.Atan2(s.Dy, s.Dx) * 180 / Math.PI; return a - 90 * Math.Round(a / 90); }

        /// <summary>Tọa độ riêng của thang sang tọa độ bản vẽ, tính cả nút đổi đầu và đổi bên.</summary>
        public static double[] Map(StairSpot s, StairOpt o, double x, double y)
        {
            if (o.Fx) x = s.L - x; if (o.Fy && o.Kind == 0) y = s.W - y;
            return new double[] { s.X + s.Dx * x + s.Ux * y, s.Y + s.Dy * x + s.Uy * y };
        }

        /// <summary>Tọa độ y riêng của một điểm trên bản vẽ (ngược với Map).</summary>
        public static double LocalY(StairSpot s, StairOpt o, double x, double y)
        {
            double v = (x - s.X) * s.Ux + (y - s.Y) * s.Uy; return o.Fy && o.Kind == 0 ? s.W - v : v;
        }

        private static bool Near(double a, double b) { return Math.Abs(a - b) <= 0.6; }

        /// <summary>Chiếu nghỉ có cạnh nằm đúng đầu vế và phủ hết bề rộng vế.</summary>
        private static bool Touch(StairLandData l, double x, double y0, double y1)
        {
            for (int i = 0; i < l.P.Count; i++)
            {
                double[] a = l.P[i], b = l.P[(i + 1) % l.P.Count];
                if (Near(a[0], x) && Near(b[0], x) && Math.Min(a[1], b[1]) <= y0 + 0.6 && Math.Max(a[1], b[1]) >= y1 - 0.6) return true;
            }
            return false;
        }

        private const string Moved = "cao độ Level đã đổi. Bấm lại nút của công cụ trên Ribbon để đọc lại";

        /// <summary>Kiểm lại một tầng trước khi dựng, h = cao tầng đọc từ Revit. Trả về null nếu đúng.</summary>
        public static string Check(StairFloor f, StairOpt o, StairSpot s, double h, bool top)
        {
            if (f.Runs.Count == 0 || f.Lands.Count != f.Runs.Count - 1 || f.Runs.Any(r => r.N < 2 || r.Lane < 0 || r.Lane > 1)) return "cách chia vế chưa đúng";
            if (h < 100) return "hai Level quá gần nhau";
            if (o.Wide > s.W + 1) return "các vế rộng hơn lồng thang";
            double one = h / f.N; int done = 0;
            for (int i = 0; i < f.Runs.Count; i++)
            {
                StairRunData r = f.Runs[i]; double y0 = o.Lane0(r.Lane);
                if (Math.Abs(r.Z - done * one) > 1) return Moved;
                if (!Near(Math.Abs(r.E - r.X), (r.N - 1) * o.B)) return "chiều dài vế không khớp số bậc";
                if (Math.Max(r.X, r.E) > s.L + 1) return "vế dài hơn lồng thang";
                done += r.N; if (i == f.Runs.Count - 1) break;
                StairLandData l = f.Lands[i]; StairRunData n = f.Runs[i + 1];
                if (Math.Abs(l.Z - done * one) > 1) return Moved;
                if (l.P.Count < 4) return "chiếu nghỉ không khớp đầu vế";
                if (l.P.Max(p => p[0]) > s.L + 1) return "chiếu nghỉ ra ngoài lồng thang";
                if (!Touch(l, r.E, y0, y0 + o.W) || !Touch(l, n.X, o.Lane0(n.Lane), o.Lane0(n.Lane) + o.W)) return "chiếu nghỉ không chạm đầu vế";
            }
            if (!Near(f.Runs[0].X, 0)) return "bậc đầu không nằm ở mép sàn";
            if (o.Kind == 0 && !top && !Near(f.Runs[f.Runs.Count - 1].E, 0)) return "vế cuối không về mép sàn tầng trên";
            return null;
        }

        /// <summary>Lan can nào ở cạnh trong. ys = khoảng cách ngang trung bình (y riêng) của từng lan can.</summary>
        public static int Inner(StairOpt o, IList<double> ys)
        {
            int k = -1; double best = double.MaxValue;
            for (int i = 0; i < ys.Count; i++) { double d = o.Kind == 1 ? o.W - ys[i] : Math.Abs(ys[i] - o.Wide / 2); if (d < best) { best = d; k = i; } }
            return k;
        }

        /// <summary>Phần sàn cần khoét ở mọi tầng: chữ nhật x0, y0, x1, y1.</summary>
        public static double[] Hole(StairSpot s) { return new double[] { 0, 0, s.L, s.W }; }

        /// <summary>Vế cuối đi thẳng chạy ra ngoài lồng: phần khoét thêm ở sàn trên cùng, null nếu không có.</summary>
        public static double[] HoleTop(StairFloor f, StairOpt o)
        {
            StairRunData r = f.Runs[f.Runs.Count - 1]; if (o.Kind == 1 || r.E > -1) return null;
            return new double[] { r.E, o.Lane0(r.Lane), 0, o.Lane0(r.Lane) + o.W };
        }

        /// <summary>Level tích sẵn lần đầu: tầng nhà (Building Story) từ tầng đang mở trở lên, bỏ Level sát nhau dưới 1500 mm. z đã xếp tăng dần.</summary>
        public static bool[] Ticks(IList<double> z, IList<bool> story, double from)
        {
            foreach (int step in new int[] { 0, 1, 2 }) // không đủ 2 tầng thì nới dần điều kiện
            {
                bool[] t = new bool[z.Count]; double last = double.MinValue; int n = 0;
                for (int i = 0; i < z.Count; i++)
                    if ((step == 2 || story[i]) && (step >= 1 || z[i] >= from - 1) && z[i] - last >= 1500) { t[i] = true; last = z[i]; n++; }
                if (n >= 2) return t;
            }
            return new bool[z.Count];
        }
    }
}
