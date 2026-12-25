using System;
using System.Collections.Generic;
using System.Linq;

namespace HDTool
{
    public class StairOpt
    {
        public int Kind, Side;                 // Kind: 0 vế song song, 1 thang thẳng. Side: lan can 0 không, 1 cạnh trong, 2 hai cạnh
        public bool Right, Hole, Arrow, Own;    // Right: tới chiếu nghỉ thì rẽ phải (vế 2 nằm bên phải hướng lên)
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
    /// <summary>Vị trí thang, mm: D = hướng đi lên. Chân thang (Foot): X, Y = giữa bậc đầu tiên. Sau Place: X, Y = góc khung thang, U = hướng ngang sang vế 2.</summary>
    public class StairSpot { public double X, Y, Dx, Dy, Ux, Uy; public bool Straight; }

    /// <summary>Phần tính và kiểm lại của Dựng Cầu Thang Bộ, không đụng Revit. x dọc lồng thang, y ngang lồng, z từ chân thang, mm.</summary>
    public static class StairPlan
    {
        /// <summary>1 đường vẽ theo hướng lên: a = giữa bậc đầu tiên, b = điểm bất kỳ theo hướng lên (chỉ lấy hướng). refs = góc tường, lưới trục gần đó (radian).</summary>
        public static StairSpot Foot(double[] a, double[] b, IList<double> refs, out string err)
        {
            err = null; if (Dist(a, b) < 200) { err = "Hai điểm quá gần nhau. Vẽ lại đường hướng lên."; return null; }
            bool st; double t = Straighten(Math.Atan2(b[1] - a[1], b[0] - a[0]), refs, out st);
            return new StairSpot { X = a[0], Y = a[1], Dx = Math.Cos(t), Dy = Math.Sin(t), Straight = st };
        }
        private static double Dist(double[] a, double[] b) { return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1])); }

        /// <summary>Nắn góc theo tường / lưới trục gần nhất khi lệch dưới 3 độ (song song hoặc vuông góc); không có thì nắn theo trục ngang, dọc.</summary>
        public static double Straighten(double t, IList<double> refs, out bool moved)
        {
            moved = false;
            foreach (IList<double> set in new IList<double>[] { refs, new double[] { 0 } })
            {
                double best = 3 * Math.PI / 180;  double to = double.NaN;
                foreach (double r in set) { double d = t - r; d -= Math.PI / 2 * Math.Round(d / (Math.PI / 2)); if (Math.Abs(d) < best) { best = Math.Abs(d); to = t - d; } }
                if (!double.IsNaN(to)) { moved = best > 0.01 * Math.PI / 180; return to; }
            }
            return t;
        }

        /// <summary>Line vẽ 2 điểm làm mép chiếu nghỉ: giữ điểm đầu và chiều dài, nắn hướng như trên.</summary>
        public static double[] LandLine(double[] a, double[] b, IList<double> refs, out string err)
        {
            err = null; double l = Dist(a, b); if (l < 200) { err = "Hai điểm quá gần nhau. Vẽ lại line chiếu nghỉ."; return null; }
            bool st; double t = Straighten(Math.Atan2(b[1] - a[1], b[0] - a[0]), refs, out st);
            return new double[] { a[0], a[1], a[0] + l * Math.Cos(t), a[1] + l * Math.Sin(t) };
        }

        /// <summary>Đoạn nằm sát điểm bấm nhất, null nếu không đoạn nào trong khoảng tol. Đoạn đứng (dài dưới 100 trên mặt bằng) bị bỏ.</summary>
        public static double[] Nearest(IEnumerable<double[]> segs, double x, double y, double tol)
        {
            double[] r = null;
            foreach (double[] s in segs)
            {
                double dx = s[2] - s[0], dy = s[3] - s[1], q = dx * dx + dy * dy; if (q < 1e4) continue;
                double t = Math.Max(0, Math.Min(1, ((x - s[0]) * dx + (y - s[1]) * dy) / q)), d = Dist(new double[] { s[0] + t * dx, s[1] + t * dy }, new double[] { x, y });
                if (d <= tol) { tol = d; r = s; }
            }
            return r;
        }

        /// <summary>Từ chân thang ra khung thang theo bề rộng vế và bên rẽ.</summary>
        public static StairSpot Place(StairSpot f, StairOpt o)
        {
            double k = o.Right && o.Kind == 0 ? -1 : 1, ux = -f.Dy * k, uy = f.Dx * k;
            return new StairSpot { X = f.X - ux * o.W / 2, Y = f.Y - uy * o.W / 2, Dx = f.Dx, Dy = f.Dy, Ux = ux, Uy = uy, Straight = f.Straight };
        }

        /// <summary>Góc lệch so với trục ngang / dọc gần nhất, độ.</summary>
        public static double Skew(StairSpot s) { double a = Math.Atan2(s.Dy, s.Dx) * 180 / Math.PI; return a - 90 * Math.Round(a / 90); }

        /// <summary>Tọa độ riêng của thang sang tọa độ bản vẽ. s đã qua Place.</summary>
        public static double[] Map(StairSpot s, double x, double y) { return new double[] { s.X + s.Dx * x + s.Ux * y, s.Y + s.Dy * x + s.Uy * y }; }

        /// <summary>Tọa độ y riêng của một điểm trên bản vẽ (ngược với Map).</summary>
        public static double LocalY(StairSpot s, double x, double y) { return (x - s.X) * s.Ux + (y - s.Y) * s.Uy; }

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
        public static string Check(StairFloor f, StairOpt o, double h, bool top)
        {
            if (f.Runs.Count == 0 || f.Lands.Count != f.Runs.Count - 1 || f.Runs.Any(r => r.N < 2 || r.Lane < 0 || r.Lane > 1)) return "cách chia vế chưa đúng";
            if (h < 100) return "hai Level quá gần nhau";
            double one = h / f.N; int done = 0;
            for (int i = 0; i < f.Runs.Count; i++)
            {
                StairRunData r = f.Runs[i]; double y0 = o.Lane0(r.Lane);
                if (Math.Abs(r.Z - done * one) > 1) return Moved;
                if (!Near(Math.Abs(r.E - r.X), (r.N - 1) * o.B)) return "chiều dài vế không khớp số bậc";
                done += r.N; if (i == f.Runs.Count - 1) break;
                StairLandData l = f.Lands[i]; StairRunData n = f.Runs[i + 1];
                if (Math.Abs(l.Z - done * one) > 1) return Moved;
                if (l.P.Count < 4) return "chiếu nghỉ không khớp đầu vế";
                if (o.Kind == 0 && r.E > r.X && Math.Min(l.P[1][0] - r.E, l.P[2][0] - n.X) < 299) return "chiếu nghỉ quá hẹp";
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

        /// <summary>Phần sàn cần khoét ở mọi tầng: 4 góc, mép cuối theo chiếu nghỉ xa nhất (xiên theo line nếu line xiên).</summary>
        public static List<double[]> Hole(List<StairFloor> fs, StairOpt o)
        {
            double run = fs.SelectMany(f => f.Runs).Max(r => Math.Max(r.X, r.E)), w = o.Wide; List<double[]> p = fs.SelectMany(f => f.Lands).SelectMany(l => l.P).ToList();
            Func<double, double> far = y => p.Where(q => Near(q[1], y)).Select(q => q[0]).Concat(new double[] { run }).Max();
            return new List<double[]> { new double[] { 0, 0 }, new double[] { far(0), 0 }, new double[] { far(w), w }, new double[] { 0, w } };
        }

        /// <summary>Vế cuối đi thẳng chạy ra ngoài lồng: phần khoét thêm ở sàn trên cùng, null nếu không có.</summary>
        public static List<double[]> HoleTop(StairFloor f, StairOpt o)
        {
            StairRunData r = f.Runs[f.Runs.Count - 1]; if (o.Kind == 1 || r.E > -1) return null;
            double a = o.Lane0(r.Lane), b = a + o.W; return new List<double[]> { new double[] { r.E, a }, new double[] { 0, a }, new double[] { 0, b }, new double[] { r.E, b } };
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
