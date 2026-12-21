using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;

namespace HDTool
{
    // =====================================================================
    // DỰNG LƯỚI TRỤC TỪ CAD - ĐỌC DWG + NHẬN DIỆN (chạy được ngoài Revit)
    // Áp cho MỌI bản vẽ: nhìn hình trước, layer sau, mọi ngưỡng tính theo bán kính bubble (không phụ thuộc đơn vị / tỷ lệ).
    // Bubble: vòng tròn / cung ghép / polyline bulge / đa giác đều (vuông, lục giác...) có 1 tên trục ở giữa.
    // Nét trục: LINE / LWPOLYLINE / POLYLINE / ARC chạy vào bubble (chạm, hở, xuyên qua tâm, hoặc gấp khúc qua nét dẫn).
    // Trục Revit chỉ vẽ 2 đầu (center segment none), nét trục cắt nhiều đoạn, trục xiên, trục cong đều nhận.
    // Không có chữ (file DWG gốc mất) -> nhận theo hình, tên tự đặt. Chỉ có chữ, không vòng tròn -> nhận, cần xác nhận.
    // =====================================================================

    public class GridRec
    {
        public char K;                      // L P C A T X I D
        public string Layer = "", Name = "", Text = "";
        public GasP A, B;
        public double R, H, Rot, Sx = 1, Sy = 1, Meas, A0, A1;
        public int J1, J2;
        public bool Mirror, Closed;
        public List<GasP> Pts;
        public List<double> Bulges;
    }

    public class GridRawFile
    {
        public int InsUnits = 4;
        public bool HasExt;
        public double MinX, MinY, MaxX, MaxY;
        public List<string> Layers = new List<string>();
        public Dictionary<string, List<GridRec>> Owners = new Dictionary<string, List<GridRec>>(StringComparer.Ordinal);
        public Dictionary<string, GasP> Bases = new Dictionary<string, GasP>(StringComparer.Ordinal);
    }

    public class GridSeg { public string Layer = ""; public GasP A, B; }
    public class GridCircle { public string Layer = ""; public GasP C; public double R; public bool Shape; }
    public class GridArc
    {
        public string Layer = ""; public GasP C; public double R, A0, Sw; // ngược chiều kim đồng hồ, Sw > 0
        public GasP At(double a) { return new GasP(C.X + R * Math.Cos(a), C.Y + R * Math.Sin(a)); }
        public GasP S { get { return At(A0); } }
        public GasP E { get { return At(A0 + Sw); } }
    }
    public class GridLabel { public string Layer = "", Text = ""; public GasP C; public double H; }
    public class GridDimRec { public GasP P1, P2; public double Meas; public string Override = ""; }

    public class GridFlat
    {
        public List<GridSeg> Segs = new List<GridSeg>();
        public List<GridCircle> Circles = new List<GridCircle>();
        public List<GridArc> Arcs = new List<GridArc>();
        public List<GridLabel> Labels = new List<GridLabel>();
        public List<GridDimRec> Dims = new List<GridDimRec>();
        public string Status = "";
        public bool Truncated;
        public bool NoText;           // đọc từ hình Revit (không có chữ) -> tên tự đặt
    }

    public class CadGridLine
    {
        public int Id;
        public string Name = "";
        public string Label0 = "", Label1 = "";
        public GasP P0, P1;
        public bool IsArc; public GasP ArcC; public double ArcR, ArcA0, ArcA1; // cung: A0 < A1 (ngược kim đồng hồ), P0 = đầu A0
        public bool Bubble0, Bubble1;
        public double BubbleR;
        public string Layer = "";
        public int System = -1, Family = -1, IndexInFamily;
        public double AngleDeg, Offset, SpacingPrev = -1;
        public string FamilyName = "", SpacingText = "—";
        public string DimNote = "";
        public bool DimOk, Bare, AutoName;
        public List<string> Issues = new List<string>();
        public List<string> Notes = new List<string>();
        public bool NeedsConfirm { get { return Issues.Count > 0; } }
        public double LengthMm { get { return IsArc ? ArcR * (ArcA1 - ArcA0) : GasP.Dist(P0, P1); } }
        public GasP PointAt(double a) { return new GasP(ArcC.X + ArcR * Math.Cos(a), ArcC.Y + ArcR * Math.Sin(a)); }
        public GasP Mid { get { return IsArc ? PointAt((ArcA0 + ArcA1) / 2) : new GasP((P0.X + P1.X) / 2, (P0.Y + P1.Y) / 2); } }
        /// <summary>Hướng đi ra ngoài tại đầu 0 / đầu 1 (để vẽ bubble).</summary>
        public GasP OutDir(int end)
        {
            if (!IsArc) { GasP u = (P1 - P0).Unit; return end == 0 ? u * -1 : u; }
            double a = end == 0 ? ArcA0 : ArcA1;
            GasP t = new GasP(-Math.Sin(a), Math.Cos(a));
            return end == 0 ? t * -1 : t;
        }
        public List<GasP> Samples()
        {
            List<GasP> l = new List<GasP>();
            if (!IsArc) { l.Add(P0); l.Add(P1); return l; }
            int n = Math.Max(4, (int)Math.Ceiling((ArcA1 - ArcA0) / (Math.PI / 36)));
            for (int i = 0; i <= n; i++) l.Add(PointAt(ArcA0 + (ArcA1 - ArcA0) * i / n));
            return l;
        }
    }

    public class CadGridSystem
    {
        public int Id;
        public List<CadGridLine> Grids = new List<CadGridLine>();
        public List<string> Families = new List<string>();
        public double MinX, MinY, MaxX, MaxY;
        public string Title
        {
            get { return string.Format(CultureInfo.InvariantCulture, "Hệ {0} · {1} trục · {2:0.0} x {3:0.0} m", Id + 1, Grids.Count, (MaxX - MinX) / 1000.0, (MaxY - MinY) / 1000.0); }
        }
    }

    public class CadGridResult
    {
        public List<CadGridSystem> Systems = new List<CadGridSystem>();
        public List<string> Notes = new List<string>();
        public int Bubbles, Circles, Labels, Segs, Arcs, Dims;
    }

    public static class CadGridService
    {
        public const double FT = 304.8;

        // Tên trục: 1, 12, A, AB, A1, 1A, A-1, 1/2, A.1, 1', A'' ... (không dấu cách, tối đa 8 ký tự)
        private static readonly Regex LabelRx = new Regex(@"^[A-Za-z0-9]{1,4}(?:[-./][A-Za-z0-9]{1,4})?'{0,2}$", RegexOptions.Compiled);
        private static readonly Regex GridLayerRx = new Regex(@"GRID|TRUC|TRỤC|AXIS|LUOI|LƯỚI|AXE|\bCL\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // ============================ ĐỌC DWG (accoreconsole) ============================
        private const string GridLisp =
@"(setvar ""FILEDIA"" 0)
(setvar ""CMDDIA"" 0)
(defun hg-f (v) (rtos (float v) 2 6))
(defun hg-s (s) (if s (vl-string-translate ""|"" ""!"" (vl-string-translate ""\r\n\t"" ""   "" s)) """"))
(defun hg-pt (p) (strcat (hg-f (car p)) "","" (hg-f (cadr p))))
(defun hg-o (p ed / n) (setq n (cdr (assoc 210 ed))) (if (and n (or (/= (car n) 0.0) (/= (cadr n) 0.0) (< (caddr n) 0.0))) (trans p n 0) p))
(defun hd-ent (own e / ed tp lay s d n fl a pv bg pf)
  (setq ed (entget e) tp (cdr (assoc 0 ed)) lay (hg-s (cdr (assoc 8 ed))))
  (setq n (cdr (assoc 210 ed)) fl (if (and n (< (caddr n) 0.0)) ""1"" ""0""))
  (cond
    ((= tp ""LINE"")
      (write-line (strcat ""L|"" own ""|"" lay ""|"" (hg-pt (cdr (assoc 10 ed))) ""|"" (hg-pt (cdr (assoc 11 ed)))) hf))
    ((= tp ""LWPOLYLINE"")
      (setq s """" pv nil bg 0.0)
      (foreach d ed
        (cond
          ((= (car d) 10) (if pv (setq s (strcat s pv "","" (hg-f bg) "";""))) (setq pv (hg-pt (hg-o (list (cadr d) (caddr d) 0.0) ed)) bg 0.0))
          ((= (car d) 42) (setq bg (cdr d)))))
      (if pv (setq s (strcat s pv "","" (hg-f bg) "";"")))
      (write-line (strcat ""P|"" own ""|"" lay ""|"" (itoa (logand (cdr (assoc 70 ed)) 1)) ""|"" fl ""|"" s) hf))
    ((= tp ""POLYLINE"")
      (setq pf (cdr (assoc 70 ed)))
      (if (= 0 (logand pf 80))
        (progn
          (setq s """" a (entnext e))
          (while (and a (= ""VERTEX"" (cdr (assoc 0 (setq d (entget a))))))
            (if (= 0 (logand (cond ((cdr (assoc 70 d))) (0)) 16))
              (setq s (strcat s (hg-pt (if (= 8 (logand pf 8)) (cdr (assoc 10 d)) (hg-o (cdr (assoc 10 d)) ed))) "","" (hg-f (cond ((cdr (assoc 42 d))) (0.0))) "";"")))
            (setq a (entnext a)))
          (write-line (strcat ""P|"" own ""|"" lay ""|"" (itoa (logand pf 1)) ""|"" fl ""|"" s) hf))))
    ((= tp ""CIRCLE"")
      (write-line (strcat ""C|"" own ""|"" lay ""|"" (hg-pt (hg-o (cdr (assoc 10 ed)) ed)) ""|"" (hg-f (cdr (assoc 40 ed)))) hf))
    ((= tp ""ARC"")
      (write-line (strcat ""A|"" own ""|"" lay ""|"" (hg-pt (hg-o (cdr (assoc 10 ed)) ed)) ""|"" (hg-f (cdr (assoc 40 ed))) ""|""
        (hg-f (cdr (assoc 50 ed))) ""|"" (hg-f (cdr (assoc 51 ed))) ""|"" fl) hf))
    ((or (= tp ""TEXT"") (= tp ""ATTRIB""))
      (if (or (= tp ""TEXT"") (= 0 (logand (cond ((cdr (assoc 70 ed))) (0)) 1)))
        (write-line (strcat ""T|"" own ""|"" lay ""|"" (hg-pt (hg-o (cdr (assoc 10 ed)) ed)) ""|""
          (hg-pt (hg-o (cond ((cdr (assoc 11 ed))) ((cdr (assoc 10 ed)))) ed)) ""|""
          (hg-f (cdr (assoc 40 ed))) ""|"" (hg-f (cond ((cdr (assoc 50 ed))) (0.0))) ""|"" fl ""|""
          (itoa (cond ((cdr (assoc 72 ed))) (0))) ""|""
          (itoa (if (= tp ""ATTRIB"") (cond ((cdr (assoc 74 ed))) (0)) (cond ((cdr (assoc 73 ed))) (0)))) ""|""
          (hg-s (cdr (assoc 1 ed)))) hf)))
    ((= tp ""MTEXT"")
      (setq s """")
      (foreach d ed (if (= (car d) 3) (setq s (strcat s (cdr d)))))
      (setq s (strcat s (cond ((cdr (assoc 1 ed))) (""""))))
      (write-line (strcat ""X|"" own ""|"" lay ""|"" (hg-pt (cdr (assoc 10 ed))) ""|"" (hg-f (cdr (assoc 40 ed))) ""|""
        (hg-f (if (assoc 11 ed) (angle '(0.0 0.0) (cdr (assoc 11 ed))) (cond ((cdr (assoc 50 ed))) (0.0)))) ""|""
        (itoa (cond ((cdr (assoc 71 ed))) (1))) ""|"" (hg-s s)) hf))
    ((= tp ""INSERT"")
      (setq s (cdr (assoc 2 ed)))
      (write-line (strcat ""I|"" own ""|"" lay ""|"" (hg-s s) ""|"" (hg-pt (cdr (assoc 10 ed))) ""|""
        (hg-f (cond ((cdr (assoc 41 ed))) (1.0))) ""|"" (hg-f (cond ((cdr (assoc 42 ed))) (1.0))) ""|""
        (hg-f (cond ((cdr (assoc 50 ed))) (0.0))) ""|"" fl) hf)
      (if (not (member s hq)) (setq hq (cons s hq)))
      (if (= 1 (cdr (assoc 66 ed)))
        (progn
          (setq a (entnext e))
          (while (and a (= ""ATTRIB"" (cdr (assoc 0 (entget a)))))
            (hd-ent own a)
            (setq a (entnext a))))))
    ((and (= tp ""DIMENSION"") (member (logand (cdr (assoc 70 ed)) 7) '(0 1)) (assoc 13 ed) (assoc 14 ed))
      (write-line (strcat ""D|"" own ""|"" lay ""|"" (hg-pt (cdr (assoc 13 ed))) ""|"" (hg-pt (cdr (assoc 14 ed))) ""|""
        (hg-f (cond ((cdr (assoc 42 ed))) (0.0))) ""|"" (hg-s (cdr (assoc 1 ed)))) hf))
  )
)
(defun c:HDGRID (/ ss i r b bn ent hq done hf)
  (setq hf (open ""__OUT__"" ""w""))
  (if hf
    (progn
      (write-line (strcat ""VARS|INSUNITS|"" (itoa (cond ((getvar ""INSUNITS"")) (4)))) hf)
      (if (and (getvar ""EXTMIN"") (getvar ""EXTMAX""))
        (write-line (strcat ""EXT|"" (hg-f (car (getvar ""EXTMIN""))) ""|"" (hg-f (cadr (getvar ""EXTMIN""))) ""|"" (hg-f (car (getvar ""EXTMAX""))) ""|"" (hg-f (cadr (getvar ""EXTMAX"")))) hf))
      (setq r (tblnext ""LAYER"" T))
      (while r (write-line (strcat ""Y|"" (hg-s (cdr (assoc 2 r)))) hf) (setq r (tblnext ""LAYER"")))
      (if (setq ss (ssget ""X"" '((410 . ""Model""))))
        (progn
          (setq i 0)
          (while (< i (sslength ss)) (hd-ent ""*"" (ssname ss i)) (setq i (1+ i)))))
      (while hq
        (setq bn (car hq) hq (cdr hq))
        (if (not (member bn done))
          (progn
            (setq done (cons bn done))
            (if (setq b (tblobjname ""BLOCK"" bn))
              (progn
                (write-line (strcat ""B|"" (hg-s bn) ""|"" (hg-pt (cdr (assoc 10 (entget b))))) hf)
                (setq ent (entnext b))
                (while (and ent (/= ""ENDBLK"" (cdr (assoc 0 (entget ent)))))
                  (hd-ent (hg-s bn) ent)
                  (setq ent (entnext ent))))))))
      (close hf)))
  (princ)
)
(c:HDGRID)
_.QUIT
_Y
";

        public static string GetGridCachePath(string dwgPath)
        {
            string folder = CadDwgExtractor.GetAsciiSafeWorkFolder();
            FileInfo fi = new FileInfo(dwgPath);
            string key = string.Format("{0}_{1}_{2}_grid2", fi.FullName.ToLowerInvariant(), fi.Length, fi.LastWriteTimeUtc.Ticks);
            using (MD5 md5 = MD5.Create())
            {
                byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return Path.Combine(folder, "grid_" + sb.ToString() + ".txt");
            }
        }

        /// <summary>File DWG cùng thư mục / thư mục con 1 cấp (xref đường dẫn tương đối), giới hạn 80 file, 400 MB.</summary>
        public static List<KeyValuePair<string, string>> XrefCandidates(string dwgPath)
        {
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>();
            try
            {
                string dir = Path.GetDirectoryName(dwgPath);
                long total = 0;
                List<string> files = Directory.GetFiles(dir, "*.dwg").ToList();
                foreach (string sd in Directory.GetDirectories(dir)) { try { files.AddRange(Directory.GetFiles(sd, "*.dwg")); } catch { } }
                foreach (string f in files)
                {
                    if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(dwgPath), StringComparison.OrdinalIgnoreCase)) continue;
                    long len = new FileInfo(f).Length;
                    if (l.Count >= 80 || total + len > 400L * 1024 * 1024) return new List<KeyValuePair<string, string>>();
                    total += len;
                    l.Add(new KeyValuePair<string, string>(f, f.Substring(dir.Length).TrimStart('\\', '/')));
                }
            }
            catch { }
            return l;
        }

        public static string RunGridExtraction(string accoreExe, string dwgPath, string cacheFile)
        {
            return CadGasService.RunLispExtraction(accoreExe, dwgPath, cacheFile, GridLisp, "hdgrid", XrefCandidates(dwgPath));
        }

        private static double N(string s)
        {
            double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        private static GasP Pt(string s)
        {
            string[] a = s.Split(',');
            return a.Length < 2 ? new GasP(0, 0) : new GasP(N(a[0]), N(a[1]));
        }

        public static GridRawFile ParseGridCache(string file)
        {
            GridRawFile d = new GridRawFile();
            foreach (string line in File.ReadAllLines(file, Encoding.Default))
            {
                if (string.IsNullOrEmpty(line)) continue;
                string[] p = line.Split('|');
                try
                {
                    GridRec r = null;
                    switch (p[0])
                    {
                        case "VARS": if (p.Length >= 3 && p[1] == "INSUNITS") int.TryParse(p[2], out d.InsUnits); break;
                        case "EXT":
                            if (p.Length >= 5) { d.MinX = N(p[1]); d.MinY = N(p[2]); d.MaxX = N(p[3]); d.MaxY = N(p[4]); d.HasExt = d.MaxX > d.MinX && d.MaxY > d.MinY; }
                            break;
                        case "Y": if (p.Length >= 2) d.Layers.Add(p[1]); break;
                        case "B": if (p.Length >= 3) d.Bases[p[1]] = Pt(p[2]); break;
                        case "L": if (p.Length >= 5) { r = new GridRec(); r.K = 'L'; r.A = Pt(p[3]); r.B = Pt(p[4]); } break;
                        case "P":
                            if (p.Length >= 6)
                            {
                                r = new GridRec(); r.K = 'P'; r.Closed = p[3] == "1"; r.Mirror = p[4] == "1"; r.Pts = new List<GasP>(); r.Bulges = new List<double>();
                                foreach (string t in p[5].Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                                {
                                    string[] q = t.Split(',');
                                    if (q.Length < 2) continue;
                                    r.Pts.Add(new GasP(N(q[0]), N(q[1]))); r.Bulges.Add(q.Length >= 3 ? N(q[2]) : 0);
                                }
                                if (r.Pts.Count < 2) r = null;
                            }
                            break;
                        case "C": if (p.Length >= 5) { r = new GridRec(); r.K = 'C'; r.A = Pt(p[3]); r.R = N(p[4]); } break;
                        case "A":
                            if (p.Length >= 8) { r = new GridRec(); r.K = 'A'; r.A = Pt(p[3]); r.R = N(p[4]); r.A0 = N(p[5]); r.A1 = N(p[6]); r.Mirror = p[7] == "1"; }
                            break;
                        case "T":
                            if (p.Length >= 11)
                            {
                                r = new GridRec(); r.K = 'T'; r.A = Pt(p[3]); r.B = Pt(p[4]); r.H = N(p[5]); r.Rot = N(p[6]); r.Mirror = p[7] == "1";
                                int.TryParse(p[8], out r.J1); int.TryParse(p[9], out r.J2); r.Text = string.Join("|", p, 10, p.Length - 10);
                            }
                            break;
                        case "X":
                            if (p.Length >= 8) { r = new GridRec(); r.K = 'X'; r.A = Pt(p[3]); r.H = N(p[4]); r.Rot = N(p[5]); int.TryParse(p[6], out r.J1); r.Text = string.Join("|", p, 7, p.Length - 7); }
                            break;
                        case "I":
                            if (p.Length >= 9) { r = new GridRec(); r.K = 'I'; r.Name = p[3]; r.A = Pt(p[4]); r.Sx = N(p[5]); r.Sy = N(p[6]); r.Rot = N(p[7]); r.Mirror = p[8] == "1"; }
                            break;
                        case "D":
                            if (p.Length >= 7) { r = new GridRec(); r.K = 'D'; r.A = Pt(p[3]); r.B = Pt(p[4]); r.Meas = N(p[5]); r.Text = string.Join("|", p, 6, p.Length - 6); }
                            break;
                    }
                    if (r != null)
                    {
                        r.Layer = p[2];
                        List<GridRec> l;
                        if (!d.Owners.TryGetValue(p[1], out l)) { l = new List<GridRec>(); d.Owners[p[1]] = l; }
                        l.Add(r);
                    }
                }
                catch { }
            }
            return d;
        }

        // ============================ TRẢI PHẲNG BLOCK ============================
        private struct Aff
        {
            public double A, B, C, D, Tx, Ty;
            public static Aff Id { get { Aff m = new Aff(); m.A = 1; m.D = 1; return m; } }
            public static Aff Make(double a, double b, double c, double d, double tx, double ty) { Aff m = new Aff(); m.A = a; m.B = b; m.C = c; m.D = d; m.Tx = tx; m.Ty = ty; return m; }
            public GasP Map(GasP p) { return new GasP(A * p.X + B * p.Y + Tx, C * p.X + D * p.Y + Ty); }
            public static Aff Mul(Aff m, Aff n)
            {
                return Make(m.A * n.A + m.B * n.C, m.A * n.B + m.B * n.D, m.C * n.A + m.D * n.C, m.C * n.B + m.D * n.D,
                    m.A * n.Tx + m.B * n.Ty + m.Tx, m.C * n.Tx + m.D * n.Ty + m.Ty);
            }
            public double Scale { get { return Math.Sqrt(Math.Abs(A * D - B * C)); } }
        }

        private const int MaxSegs = 3000000;

        /// <summary>Trải phẳng model space + block lồng nhau (layer "0" trong block lấy layer của block), đổi sang mm.</summary>
        public static GridFlat Flatten(GridRawFile raw, Func<GasP, GasP> f, double scale)
        {
            GridFlat flat = new GridFlat();
            Walk(raw, "*", Aff.Id, 0, null, f, scale, flat);
            ArcsToCircles(flat);
            return flat;
        }

        private static void Walk(GridRawFile raw, string owner, Aff m, int depth, string inhLayer, Func<GasP, GasP> f, double scale, GridFlat flat)
        {
            List<GridRec> recs;
            if (!raw.Owners.TryGetValue(owner, out recs)) return;
            double sc = m.Scale * scale;
            foreach (GridRec r in recs)
            {
                if (flat.Segs.Count > MaxSegs) { flat.Truncated = true; return; }
                string lay = (r.Layer == "0" || r.Layer.Length == 0) && inhLayer != null ? inhLayer : r.Layer;
                switch (r.K)
                {
                    case 'L': AddSeg(flat, lay, f(m.Map(r.A)), f(m.Map(r.B))); break;
                    case 'P': AddPoly(flat, lay, r, m, f); break;
                    case 'C': { GridCircle c = new GridCircle(); c.Layer = lay; c.C = f(m.Map(r.A)); c.R = r.R * sc; flat.Circles.Add(c); } break;
                    case 'A':
                        {
                            double sw = Norm2Pi(r.A1 - r.A0); if (sw < 1e-9) sw = 2 * Math.PI;
                            Func<double, GasP> on = a => { double dx = r.R * Math.Cos(a), dy = r.R * Math.Sin(a); if (r.Mirror) dx = -dx; return new GasP(r.A.X + dx, r.A.Y + dy); };
                            AddArc3(flat, lay, f(m.Map(on(r.A0))), f(m.Map(on(r.A0 + sw / 2))), f(m.Map(on(r.A0 + sw))));
                        }
                        break;
                    case 'T':
                    case 'X':
                        {
                            string t = CleanLabel(r.Text);
                            if (t.Length == 0 || t.Length > 10 || r.H <= 0) break;
                            GasP c = TextCenter(r, t);
                            GridLabel g = new GridLabel(); g.Layer = lay; g.Text = t; g.C = f(m.Map(c)); g.H = r.H * sc;
                            flat.Labels.Add(g);
                        }
                        break;
                    case 'D':
                        {
                            GridDimRec d = new GridDimRec(); d.P1 = f(m.Map(r.A)); d.P2 = f(m.Map(r.B)); d.Meas = r.Meas * sc;
                            string o = CadGasService.CleanText(r.Text);
                            if (o.Length > 0 && o != "<>") d.Override = o;
                            flat.Dims.Add(d);
                        }
                        break;
                    case 'I':
                        {
                            if (depth >= 8 || r.Name == owner) break;
                            GasP bp;
                            if (!raw.Bases.TryGetValue(r.Name, out bp)) bp = new GasP(0, 0);
                            double cs = Math.Cos(r.Rot), sn = Math.Sin(r.Rot);
                            double sx = Math.Abs(r.Sx) < 1e-12 ? 1 : r.Sx, sy = Math.Abs(r.Sy) < 1e-12 ? 1 : r.Sy;
                            Aff ins = Aff.Make(cs * sx, -sn * sy, sn * sx, cs * sy, r.A.X, r.A.Y);
                            ins = Aff.Mul(ins, Aff.Make(1, 0, 0, 1, -bp.X, -bp.Y));
                            if (r.Mirror) ins = Aff.Mul(Aff.Make(-1, 0, 0, 1, 0, 0), ins);
                            Walk(raw, r.Name, Aff.Mul(m, ins), depth + 1, lay, f, scale, flat);
                        }
                        break;
                }
            }
        }

        private static void AddPoly(GridFlat flat, string lay, GridRec r, Aff m, Func<GasP, GasP> f)
        {
            int n = r.Pts.Count;
            bool closed = r.Closed || GasP.Dist(r.Pts[0], r.Pts[n - 1]) < 1e-9;
            int segs = r.Closed ? n : n - 1;
            bool anyBulge = false;
            List<GasP> w = new List<GasP>();
            for (int i = 0; i < segs; i++)
            {
                GasP a = r.Pts[i], b = r.Pts[(i + 1) % n];
                double bu = r.Bulges[i] * (r.Mirror ? -1 : 1);
                if (Math.Abs(bu) < 1e-9) { AddSeg(flat, lay, f(m.Map(a)), f(m.Map(b))); continue; }
                anyBulge = true;
                double L = GasP.Dist(a, b); if (L < 1e-12) continue;
                GasP d = (b - a).Unit, rn = new GasP(d.Y, -d.X), mid = new GasP((a.X + b.X) / 2, (a.Y + b.Y) / 2) + rn * (bu * L / 2);
                AddArc3(flat, lay, f(m.Map(a)), f(m.Map(mid)), f(m.Map(b)));
            }
            // Bubble đa giác đều kín (vuông, lục giác, bát giác...): tâm + bán kính trung bình
            if (!anyBulge && closed)
            {
                foreach (GasP p in r.Pts) w.Add(f(m.Map(p)));
                int nv = w.Count - (GasP.Dist(w[0], w[w.Count - 1]) < 1e-6 ? 1 : 0);
                if (nv >= 8 && nv <= 64) // chỉ đa giác xấp xỉ vòng tròn; ô vuông / chữ nhật / lục giác (tag phòng, diện tích) không phải bubble
                {
                    double cx = 0, cy = 0; for (int i = 0; i < nv; i++) { cx += w[i].X; cy += w[i].Y; }
                    GasP c = new GasP(cx / nv, cy / nv);
                    double circ = 0, inr = double.MaxValue;
                    for (int i = 0; i < nv; i++)
                    {
                        circ = Math.Max(circ, GasP.Dist(c, w[i]));
                        GasP a = w[i], b = w[(i + 1) % nv];
                        inr = Math.Min(inr, Math.Abs(GasP.Cross((b - a).Unit, c - a)));
                    }
                    if (circ > 0 && inr / circ >= 0.9) { GridCircle gc = new GridCircle(); gc.Layer = lay; gc.C = c; gc.R = inr; gc.Shape = true; flat.Circles.Add(gc); }
                }
            }
        }

        private static void AddSeg(GridFlat flat, string layer, GasP a, GasP b)
        {
            if (GasP.Dist(a, b) < 1e-9) return;
            GridSeg s = new GridSeg(); s.Layer = layer; s.A = a; s.B = b; flat.Segs.Add(s);
        }

        private static double Norm2Pi(double a) { a %= 2 * Math.PI; if (a < 0) a += 2 * Math.PI; return a; }

        /// <summary>Cung qua 3 điểm (đầu, giữa, cuối), lưu ngược chiều kim đồng hồ.</summary>
        private static void AddArc3(GridFlat flat, string layer, GasP s, GasP mid, GasP e)
        {
            bool full = GasP.Dist(s, e) < 1e-9 * Math.Max(1, GasP.Dist(s, mid));
            GasP c; double r;
            if (full) { c = new GasP((s.X + mid.X) / 2, (s.Y + mid.Y) / 2); r = GasP.Dist(s, mid) / 2; }
            else if (!Circle3(s, mid, e, out c, out r)) { AddSeg(flat, layer, s, e); return; }
            if (r < 1e-9) return;
            GridArc a = new GridArc(); a.Layer = layer; a.C = c; a.R = r;
            if (full) { a.A0 = 0; a.Sw = 2 * Math.PI; flat.Arcs.Add(a); return; }
            double a0 = Math.Atan2(s.Y - c.Y, s.X - c.X), a1 = Math.Atan2(e.Y - c.Y, e.X - c.X);
            bool ccw = GasP.Cross(mid - s, e - mid) > 0;
            if (ccw) { a.A0 = Norm2Pi(a0); a.Sw = Norm2Pi(a1 - a0); }
            else { a.A0 = Norm2Pi(a1); a.Sw = Norm2Pi(a0 - a1); }
            if (a.Sw < 1e-9) return;
            flat.Arcs.Add(a);
        }

        public static bool Circle3(GasP a, GasP b, GasP c, out GasP o, out double r)
        {
            double d = 2 * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
            o = new GasP(0, 0); r = 0;
            double sz = Math.Max(GasP.Dist(a, b), GasP.Dist(b, c));
            if (Math.Abs(d) < 1e-12 * sz * sz) return false;
            double a2 = a.X * a.X + a.Y * a.Y, b2 = b.X * b.X + b.Y * b.Y, c2 = c.X * c.X + c.Y * c.Y;
            o = new GasP((a2 * (b.Y - c.Y) + b2 * (c.Y - a.Y) + c2 * (a.Y - b.Y)) / d, (a2 * (c.X - b.X) + b2 * (a.X - c.X) + c2 * (b.X - a.X)) / d);
            r = GasP.Dist(o, a);
            return r < 1e4 * sz; // gần thẳng -> coi là đoạn thẳng
        }

        /// <summary>Các cung cùng tâm cùng bán kính phủ >= 300 độ (vòng tròn vẽ bằng 2 cung / polyline bulge) -> vòng tròn.</summary>
        private static void ArcsToCircles(GridFlat flat)
        {
            List<GridArc> arcs = flat.Arcs.OrderBy(a => a.R).ToList();
            bool[] used = new bool[arcs.Count];
            for (int i = 0; i < arcs.Count; i++)
            {
                if (used[i]) continue;
                double sum = arcs[i].Sw; used[i] = true;
                for (int j = i + 1; j < arcs.Count && arcs[j].R <= arcs[i].R * 1.02; j++)
                    if (!used[j] && GasP.Dist(arcs[i].C, arcs[j].C) < 0.02 * arcs[i].R) { used[j] = true; sum += arcs[j].Sw; }
                if (sum >= 5.2) { GridCircle c = new GridCircle(); c.Layer = arcs[i].Layer; c.C = arcs[i].C; c.R = arcs[i].R; flat.Circles.Add(c); }
            }
        }

        public static string CleanLabel(string s)
        {
            string t = CadGasService.CleanText(s ?? "");
            t = t.Replace("%%U", "").Replace("%%u", "").Replace("%%O", "").Replace("%%o", "").Replace("\\L", "").Replace("\\l", "").Replace("\\O", "").Replace("\\o", "");
            t = t.Replace("’", "'").Replace("‘", "'").Replace("`", "'").Replace("´", "'");
            return t.Trim();
        }

        private static GasP TextCenter(GridRec r, string t)
        {
            double rot = r.Mirror && r.K == 'T' ? Math.PI - r.Rot : r.Rot;
            GasP u = new GasP(Math.Cos(rot), Math.Sin(rot)), v = new GasP(-Math.Sin(rot), Math.Cos(rot));
            double w = t.Length * r.H * 0.7, h = r.H;
            if (r.K == 'X')
            {
                int a = r.J1 < 1 || r.J1 > 9 ? 1 : r.J1, col = (a - 1) % 3, row = (a - 1) / 3;
                double dx = col == 0 ? w / 2 : col == 1 ? 0 : -w / 2, dy = row == 0 ? -h / 2 : row == 1 ? 0 : h / 2;
                return r.A + u * dx + v * dy;
            }
            if (r.J1 == 0 && r.J2 == 0) return r.A + u * (w / 2) + v * (h / 2);
            if (r.J1 == 3 || r.J1 == 5) return new GasP((r.A.X + r.B.X) / 2, (r.A.Y + r.B.Y) / 2) + v * (h / 2);
            if (r.J1 == 4) return r.B;
            double ddx = r.J1 == 0 ? w / 2 : r.J1 == 2 ? -w / 2 : 0;
            double ddy = r.J2 <= 1 ? h / 2 : r.J2 == 2 ? 0 : -h / 2;
            return r.B + u * ddx + v * ddy;
        }

        // ============================ ĐỌC TỪ CAD LINK ============================
        public static GridFlat LoadFromCadLink(Document doc, ImportInstance cadLink, bool forceRefresh)
        {
            string dwg = CadDwgExtractor.GetDwgFilePath(doc, cadLink);
            string why;
            if (string.IsNullOrEmpty(dwg) || !File.Exists(dwg)) why = "Không tìm thấy file DWG gốc";
            else
            {
                string cache = GetGridCachePath(dwg);
                string status = "Dùng dữ liệu đã đọc";
                string acc = null;
                if (forceRefresh || !File.Exists(cache) || new FileInfo(cache).Length == 0)
                {
                    acc = CadDwgExtractor.FindAcCoreConsolePath();
                    status = string.IsNullOrEmpty(acc) ? "Không tìm thấy AutoCAD (accoreconsole.exe)" : RunGridExtraction(acc, dwg, cache);
                }
                if (File.Exists(cache) && new FileInfo(cache).Length > 0)
                {
                    GridRawFile raw = ParseGridCache(cache);
                    Autodesk.Revit.DB.Transform xf = CadDwgExtractor.GetSymbolToRevitTransform(cadLink);
                    double u = CadDwgExtractor.ResolveCadUnitToMmFactor(cadLink, raw.InsUnits, raw.HasExt, raw.MinX, raw.MinY, raw.MaxX, raw.MaxY);
                    XYZ off = CadDwgExtractor.ComputeSymbolOffsetFeet(cadLink, raw.HasExt, raw.MinX * u, raw.MinY * u, raw.MaxX * u, raw.MaxY * u);
                    GridFlat flat = Flatten(raw, p => { XYZ w = xf.OfPoint(new XYZ(p.X * u / FT, p.Y * u / FT, 0) + off); return new GasP(w.X * FT, w.Y * FT); }, u);
                    flat.Status = status + " (" + Path.GetFileName(dwg) + ")";
                    if (flat.Segs.Count > 0 || flat.Arcs.Count > 0) return flat;
                }
                why = status;
            }
            // Dự phòng: đọc hình của CAD trong Revit (không có chữ -> tên trục tự đặt)
            GridFlat g = LoadFromRevitGeometry(cadLink);
            g.Status = why + " -> đọc hình CAD trong Revit (không có chữ, tên trục tự đặt)";
            return g;
        }

        public static GridFlat LoadFromRevitGeometry(ImportInstance cadLink)
        {
            GridFlat flat = new GridFlat(); flat.NoText = true;
            try
            {
                Options opt = new Options(); opt.ComputeReferences = false; opt.IncludeNonVisibleObjects = false;
                CollectGeom(cadLink.get_Geometry(opt), flat, 0);
            }
            catch { }
            ArcsToCircles(flat);
            return flat;
        }

        private static GasP Mm(XYZ p) { return new GasP(p.X * FT, p.Y * FT); }

        private static void CollectGeom(GeometryElement ge, GridFlat flat, int depth)
        {
            if (ge == null || depth > 10) return;
            foreach (GeometryObject o in ge)
            {
                GeometryInstance gi = o as GeometryInstance;
                if (gi != null) { CollectGeom(gi.GetInstanceGeometry(), flat, depth + 1); continue; }
                Line l = o as Line;
                if (l != null) { AddSeg(flat, "", Mm(l.GetEndPoint(0)), Mm(l.GetEndPoint(1))); continue; }
                Arc a = o as Arc;
                if (a != null)
                {
                    if (!a.IsBound) { GridCircle c = new GridCircle(); c.C = Mm(a.Center); c.R = a.Radius * FT; flat.Circles.Add(c); }
                    else AddArc3(flat, "", Mm(a.GetEndPoint(0)), Mm(a.Evaluate(0.5, true)), Mm(a.GetEndPoint(1)));
                    continue;
                }
                PolyLine pl = o as PolyLine;
                if (pl != null)
                {
                    IList<XYZ> pts = pl.GetCoordinates();
                    for (int i = 0; i + 1 < pts.Count; i++) AddSeg(flat, "", Mm(pts[i]), Mm(pts[i + 1]));
                }
            }
        }

        // ============================ NHẬN DIỆN ============================
        private class Bubble { public GasP C; public double R; public string Label = ""; public bool Bare, Elbow; }

        private class Span
        {
            public bool Arc;
            public string Layer = "";
            public GasP O, U;               // thẳng: gốc + hướng; tham số t = mm
            public GasP C; public double Rad; // cung: tâm + bán kính; tham số t = góc (rad, ngược kim đồng hồ)
            public double T0, T1;
            public List<Bubble> Bubbles = new List<Bubble>();
            public GasP At(double t) { return Arc ? new GasP(C.X + Rad * Math.Cos(t), C.Y + Rad * Math.Sin(t)) : O + U * t; }
            /// <summary>Tham số của điểm p, với cung đưa về gần ref (±π).</summary>
            public double Param(GasP p, double refT)
            {
                if (!Arc) return GasP.Dot(p - O, U);
                double a = Math.Atan2(p.Y - C.Y, p.X - C.X);
                while (a < refT - Math.PI) a += 2 * Math.PI;
                while (a > refT + Math.PI) a -= 2 * Math.PI;
                return a;
            }
            /// <summary>Đổi bán kính bubble ra độ dài tham số (cung: góc chắn).</summary>
            public double DT(double r) { return Arc ? Math.Atan2(r, Rad) : r; }
            public string Key { get { return Bubbles.Count > 0 ? Bubbles[0].Label : ""; } }
        }

        private class Bucket<T>
        {
            private readonly double _cell;
            private readonly Dictionary<long, List<T>> _map = new Dictionary<long, List<T>>();
            public Bucket(double cell) { _cell = Math.Max(cell, 1e-9); }
            private long Key(long ix, long iy) { return (ix << 32) ^ (iy & 0xffffffffL); }
            public void Add(GasP p, T v)
            {
                long k = Key((long)Math.Floor(p.X / _cell), (long)Math.Floor(p.Y / _cell));
                List<T> l; if (!_map.TryGetValue(k, out l)) { l = new List<T>(); _map[k] = l; }
                l.Add(v);
            }
            public IEnumerable<T> Near(GasP p, double r)
            {
                long x0 = (long)Math.Floor((p.X - r) / _cell), x1 = (long)Math.Floor((p.X + r) / _cell);
                long y0 = (long)Math.Floor((p.Y - r) / _cell), y1 = (long)Math.Floor((p.Y + r) / _cell);
                if ((x1 - x0 + 1) * (y1 - y0 + 1) > 2500) { long cx = (x0 + x1) / 2, cy = (y0 + y1) / 2; x0 = cx - 25; x1 = cx + 25; y0 = cy - 25; y1 = cy + 25; }
                for (long x = x0; x <= x1; x++)
                    for (long y = y0; y <= y1; y++)
                    {
                        List<T> l;
                        if (_map.TryGetValue(Key(x, y), out l)) foreach (T v in l) yield return v;
                    }
            }
        }

        public static bool IsGridLabel(string t)
        {
            if (string.IsNullOrEmpty(t) || t.Length > 8 || !LabelRx.IsMatch(t)) return false;
            if (Regex.IsMatch(t, @"\d{4,}") || Regex.IsMatch(t, @"[A-Za-z]{4,}")) return false; // 1200, PHONG...
            return true;
        }

        private static double Median(List<double> v) { if (v.Count == 0) return 0; v.Sort(); return v[v.Count / 2]; }

        public static CadGridResult Recognize(GridFlat flat)
        {
            CadGridResult res = new CadGridResult();
            res.Circles = flat.Circles.Count; res.Labels = flat.Labels.Count; res.Segs = flat.Segs.Count; res.Arcs = flat.Arcs.Count; res.Dims = flat.Dims.Count;
            if (flat.Truncated) res.Notes.Add("Bản vẽ quá nhiều nét: chỉ đọc " + MaxSegs + " nét đầu.");
            bool noText = flat.NoText || flat.Labels.Count == 0;

            // ---- 1. Bubble: hình tròn / đa giác đều có đúng 1 tên trục ở giữa ----
            List<GridLabel> labels = flat.Labels.Where(l => IsGridLabel(l.Text)).ToList();
            double cellL = Math.Max(1e-6, Median(flat.Circles.Select(c => c.R).ToList()));
            Bucket<GridLabel> lb = new Bucket<GridLabel>(cellL * 2);
            foreach (GridLabel l in labels) lb.Add(l.C, l);
            List<Bubble> bubbles = new List<Bubble>();
            HashSet<GridLabel> usedLabels = new HashSet<GridLabel>();
            int marks = 0;
            foreach (GridCircle c in flat.Circles.Where(x => x.R > 0).OrderByDescending(x => x.R))
            {
                if (noText)
                {
                    if (bubbles.Any(b => GasP.Dist(b.C, c.C) < 0.3 * b.R)) continue;
                    Bubble nb0 = new Bubble(); nb0.C = c.C; nb0.R = c.R; bubbles.Add(nb0); continue;
                }
                GridLabel best = null; double bd = double.MaxValue; int inside = 0; HashSet<string> texts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (GridLabel l in lb.Near(c.C, c.R))
                {
                    double d = GasP.Dist(l.C, c.C);
                    if (d > 0.85 * c.R) continue;
                    if (l.H < 0.15 * c.R || l.H > 1.6 * c.R) continue;
                    texts.Add(l.Text); inside++;
                    if (d <= 0.6 * c.R && d < bd) { bd = d; best = l; }
                }
                if (best == null) continue;
                if (texts.Count > 1) { marks++; continue; } // dấu mặt cắt / mặt đứng / chi tiết (số + số bản vẽ) -> không phải trục
                if (bubbles.Any(b => GasP.Dist(b.C, c.C) < 0.3 * b.R && b.Label == best.Text)) continue;
                Bubble nb = new Bubble(); nb.C = c.C; nb.R = c.R; nb.Label = best.Text;
                bubbles.Add(nb); usedLabels.Add(best);
            }
            if (marks > 0) res.Notes.Add(marks + " vòng tròn có 2 chữ trở lên (dấu mặt cắt / chi tiết) - bỏ qua.");

            // ---- 2. Chỉ mục nét ----
            double rMed = bubbles.Count > 0 ? Median(bubbles.Select(b => b.R).ToList()) : Median(labels.Select(l => l.H).ToList());
            if (rMed <= 0) rMed = 1;
            Bucket<int> eb = new Bucket<int>(rMed * 4);
            Dictionary<long, int> deg = new Dictionary<long, int>();
            Func<GasP, long> nodeKey = p => ((long)Math.Round(p.X / (rMed * 0.02)) << 32) ^ ((long)Math.Round(p.Y / (rMed * 0.02)) & 0xffffffffL);
            for (int i = 0; i < flat.Segs.Count; i++)
            {
                eb.Add(flat.Segs[i].A, i); eb.Add(flat.Segs[i].B, i);
                foreach (GasP p in new[] { flat.Segs[i].A, flat.Segs[i].B }) { long k = nodeKey(p); int v; deg.TryGetValue(k, out v); deg[k] = v + 1; }
            }
            Bucket<int> ab = new Bucket<int>(rMed * 4);
            for (int i = 0; i < flat.Arcs.Count; i++) { if (flat.Arcs[i].Sw < 2 * Math.PI - 1e-6) { ab.Add(flat.Arcs[i].S, i); ab.Add(flat.Arcs[i].E, i); } }
            Dictionary<string, List<int>> byLayer = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < flat.Segs.Count; i++)
            {
                List<int> l; if (!byLayer.TryGetValue(flat.Segs[i].Layer, out l)) { l = new List<int>(); byLayer[flat.Segs[i].Layer] = l; }
                l.Add(i);
            }

            // ---- 3. Nét trục chạy vào từng bubble ----
            List<Span> spans = new List<Span>();
            int noLine = 0, elbow = 0;
            foreach (Bubble b in bubbles)
            {
                Span sp = AttachLine(flat, eb, b, 6) ?? AttachArc(flat, ab, b);
                if (sp == null) { sp = AttachElbow(flat, eb, b, deg, nodeKey); if (sp != null) { b.Elbow = true; elbow++; } }
                if (sp == null) sp = AttachLine(flat, eb, b, 0.8); // trục Revit chỉ vẽ 2 đầu (đoạn đầu trục ngắn)
                if (sp == null) { noLine++; continue; }
                if (!sp.Arc) ChainLine(flat, byLayer[sp.Layer], sp, b); else ChainArc(flat, sp, b);
                sp.Bubbles.Add(b);
                spans.Add(sp);
            }
            if (noLine > 0 && !noText) res.Notes.Add(noLine + " vòng tròn có chữ (tag cửa / cột / thiết bị / phòng) không có nét trục chạy vào - bỏ qua.");
            if (elbow > 0) res.Notes.Add(elbow + " bubble nối bằng nét gấp khúc: dựng bubble thẳng ở đầu trục.");

            // ---- 4. Gộp span: cùng trục (bubble 2 đầu, trục Revit chỉ vẽ 2 đầu, nét đứt) ----
            // lượt 1: nét chồng nhau; lượt 2: 2 đoạn đầu trục cùng tên, bubble ở 2 đầu ngoài (trục Revit chỉ vẽ 2 đầu)
            List<Span> merged = MergeSpans(MergeSpans(spans, false), true);
            foreach (Span s in merged) if (!s.Arc && s.Bubbles.Count == 1 && s.T1 - s.T0 < 6 * s.Bubbles[0].R) ExtendStub(flat, byLayer[s.Layer], s, merged);

            // ---- 5. Dựng trục: đầu có bubble = điểm chạm bubble ----
            List<CadGridLine> grids = new List<CadGridLine>();
            foreach (Span s in merged)
            {
                double mid = (s.T0 + s.T1) / 2;
                Bubble b0 = null, b1 = null; double t0b = 0, t1b = 0;
                foreach (Bubble b in s.Bubbles)
                {
                    double tc = s.Param(b.C, mid);
                    if (tc >= mid) { if (b1 == null || tc > t1b) { b1 = b; t1b = tc; } }
                    else { if (b0 == null || tc < t0b) { b0 = b; t0b = tc; } }
                }
                double t0 = s.T0, t1 = s.T1;
                if (b0 != null && !b0.Bare) t0 = t0b + s.DT(b0.R);
                if (b1 != null && !b1.Bare) t1 = t1b - s.DT(b1.R);
                if (b0 != null && b0.Elbow) t0 = s.T0;
                if (b1 != null && b1.Elbow) t1 = s.T1;
                double minLen = 2 * Math.Max(b0 != null ? b0.R : 0, b1 != null ? b1.R : 0);
                double rawLen = s.Arc ? (s.T1 - s.T0) * s.Rad : s.T1 - s.T0; // đoạn đầu trục ngắn không ghép được -> tag có nét dẫn, bỏ
                if ((s.Arc ? (t1 - t0) * s.Rad : t1 - t0) < minLen || rawLen < 6 * minLen) continue; // trục = nét dài >= 12R
                CadGridLine g = new CadGridLine();
                g.Layer = s.Layer; g.IsArc = s.Arc;
                if (s.Arc) { g.ArcC = s.C; g.ArcR = s.Rad; g.ArcA0 = t0; g.ArcA1 = t1; }
                g.P0 = s.At(t0); g.P1 = s.At(t1);
                g.Bubble0 = b0 != null; g.Bubble1 = b1 != null;
                g.Label0 = b0 != null ? b0.Label : ""; g.Label1 = b1 != null ? b1.Label : "";
                g.BubbleR = Math.Max(b0 != null ? b0.R : 0, b1 != null ? b1.R : 0);
                g.Bare = (b0 == null || b0.Bare) && (b1 == null || b1.Bare);
                g.Name = g.Label1.Length > 0 ? g.Label1 : g.Label0;
                if (g.Label0.Length > 0 && g.Label1.Length > 0 && !string.Equals(g.Label0, g.Label1, StringComparison.OrdinalIgnoreCase))
                {
                    g.Name = g.Label0;
                    g.Issues.Add("2 đầu ghi khác tên: " + g.Label0 + " / " + g.Label1);
                }
                if (g.Bare) g.Issues.Add("Tên trục là chữ ở đầu nét, không có vòng tròn bubble");
                if ((b0 != null && b0.Elbow) || (b1 != null && b1.Elbow)) g.Notes.Add("bubble gấp khúc trong CAD");
                if (s.Arc) g.AngleDeg = -1;
                else
                {
                    double ang = Math.Atan2(s.U.Y, s.U.X) * 180 / Math.PI;
                    while (ang < 0) ang += 180; while (ang >= 180) ang -= 180;
                    if (ang > 179.5) ang -= 180;
                    g.AngleDeg = ang;
                }
                grids.Add(g);
            }

            // ---- 6. Hệ lưới: các trục cắt nhau ----
            int n = grids.Count;
            List<List<GasP>> smp = grids.Select(g => g.Samples()).ToList();
            int[] par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
            Func<int, int> find = null;
            find = x => { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; };
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    if (find(i) == find(j)) continue;
                    double tol = Math.Max(grids[i].BubbleR, grids[j].BubbleR) * 4;
                    if (PolyIntersect(smp[i], smp[j], tol)) par[find(i)] = find(j);
                }
            Dictionary<int, CadGridSystem> sys = new Dictionary<int, CadGridSystem>();
            for (int i = 0; i < n; i++)
            {
                int r = find(i);
                CadGridSystem s; if (!sys.TryGetValue(r, out s)) { s = new CadGridSystem(); sys[r] = s; }
                s.Grids.Add(grids[i]);
            }
            List<CadGridSystem> list = sys.Values.Where(s => !(s.Grids.All(g => g.Bare) && s.Grids.Count < 4))
                .OrderByDescending(s => s.Grids.Count(g => !g.Bare)).ThenByDescending(s => s.Grids.Count).ThenBy(s => s.Grids.Min(g => g.P0.X)).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                CadGridSystem s = list[i]; s.Id = i;
                List<GasP> all = s.Grids.SelectMany(g => g.Samples()).ToList();
                s.MinX = all.Min(p => p.X); s.MaxX = all.Max(p => p.X); s.MinY = all.Min(p => p.Y); s.MaxY = all.Max(p => p.Y);
                AnalyzeSystem(s, flat.Dims, noText);
            }
            // Hệ chỉ 1 trục, hoặc 1 phương dưới 3 trục: tag thiết bị / phòng có nét chạm, khung tên... -> bỏ, ghi chú
            List<CadGridSystem> lone = list.Where(s => s.Grids.Count < 2 || (s.Families.Count < 2 && s.Grids.Count < 3)).ToList();
            if (lone.Count > 0)
            {
                List<string> nm = lone.SelectMany(s => s.Grids).Select(g => g.Name).Distinct().Take(8).ToList();
                res.Notes.Add(lone.Sum(s => s.Grids.Count) + " nét có tên kiểu trục nhưng không cắt hệ lưới nào (" + string.Join(", ", nm.ToArray()) + (lone.Sum(s => s.Grids.Count) > nm.Count ? "..." : "") + ") - bỏ qua.");
                list = list.Except(lone).ToList();
                for (int i = 0; i < list.Count; i++) list[i].Id = i;
            }
            res.Systems = list;
            res.Bubbles = bubbles.Count;
            int id = 0; foreach (CadGridSystem s in list) foreach (CadGridLine g in s.Grids) g.Id = id++;

            // ---- 7. Nét dài trên layer lưới trục mà không có bubble ----
            double ext = flat.Segs.Count > 0 ? Math.Max(flat.Segs.Max(s => Math.Max(s.A.X, s.B.X)) - flat.Segs.Min(s => Math.Min(s.A.X, s.B.X)),
                flat.Segs.Max(s => Math.Max(s.A.Y, s.B.Y)) - flat.Segs.Min(s => Math.Min(s.A.Y, s.B.Y))) : 0;
            int orphan = 0;
            foreach (KeyValuePair<string, List<int>> kv in byLayer)
            {
                if (!GridLayerRx.IsMatch(kv.Key)) continue;
                foreach (int si in kv.Value)
                {
                    GridSeg s = flat.Segs[si];
                    if (GasP.Dist(s.A, s.B) < Math.Max(20 * rMed, 0.05 * ext)) continue;
                    GasP u = (s.B - s.A).Unit;
                    bool used = grids.Any(g => !g.IsArc && Math.Abs(GasP.Cross((g.P1 - g.P0).Unit, u)) < 0.005 && Math.Abs(GasP.Cross((g.P1 - g.P0).Unit, s.A - g.P0)) < 0.1 * Math.Max(g.BubbleR, 1e-6));
                    if (!used) orphan++;
                }
            }
            if (orphan > 0) res.Notes.Add(orphan + " nét dài trên layer lưới trục không có tên trục - không dựng.");
            if (noText) res.Notes.Add("Không có chữ trong dữ liệu: tên trục tự đặt (1, 2, 3... / A, B, C...), cần xác nhận.");
            return res;
        }

        // ---------- Gắn nét thẳng vào bubble (chạm, hở tới 5R, hoặc xuyên qua tâm tới 3R) ----------
        private static Span AttachLine(GridFlat flat, Bucket<int> eb, Bubble b, double minLenR)
        {
            int bestSeg = -1; double bestPerp = double.MaxValue, bestLen = 0;
            HashSet<int> seen = new HashSet<int>();
            foreach (int si in eb.Near(b.C, 5.2 * b.R))
            {
                if (!seen.Add(si)) continue;
                GridSeg s = flat.Segs[si];
                double L = GasP.Dist(s.A, s.B);
                if (L < minLenR * b.R) continue;
                GasP u = (s.B - s.A).Unit;
                double tc = GasP.Dot(b.C - s.A, u), perp = Math.Abs(GasP.Cross(u, b.C - s.A));
                if (perp > 0.25 * b.R) continue;
                bool ok = (tc >= L - 3 * b.R && tc <= L + 5 * b.R) || (tc <= 3 * b.R && tc >= -5 * b.R);
                if (!ok) continue;
                bool better = bestSeg < 0 || perp < bestPerp - 0.05 * b.R || (Math.Abs(perp - bestPerp) <= 0.05 * b.R && L > bestLen);
                if (better) { bestSeg = si; bestPerp = perp; bestLen = L; }
            }
            if (bestSeg < 0) return null;
            GridSeg sg = flat.Segs[bestSeg];
            Span sp = new Span(); sp.Layer = sg.Layer; sp.O = sg.A; sp.U = (sg.B - sg.A).Unit; sp.T0 = 0; sp.T1 = GasP.Dist(sg.A, sg.B);
            return sp;
        }

        // ---------- Gắn trục cong (cung) vào bubble: tiếp tuyến ở đầu cung đi qua tâm bubble ----------
        private static Span AttachArc(GridFlat flat, Bucket<int> ab, Bubble b)
        {
            int best = -1; bool bestAtEnd = false; double bestPerp = double.MaxValue;
            HashSet<int> seen = new HashSet<int>();
            foreach (int ai in ab.Near(b.C, 5.2 * b.R))
            {
                if (!seen.Add(ai)) continue;
                GridArc a = flat.Arcs[ai];
                if (a.R < 3 * b.R || a.R * a.Sw < 6 * b.R) continue;
                for (int end = 0; end < 2; end++)
                {
                    double ang = end == 0 ? a.A0 : a.A0 + a.Sw;
                    GasP e = a.At(ang), t = new GasP(-Math.Sin(ang), Math.Cos(ang));
                    if (end == 0) t = t * -1;
                    double along = GasP.Dot(b.C - e, t), perp = Math.Abs(GasP.Cross(t, b.C - e));
                    if (along < -1.5 * b.R || along > 5 * b.R || perp > 0.3 * b.R) continue;
                    if (perp < bestPerp) { bestPerp = perp; best = ai; bestAtEnd = end == 1; }
                }
            }
            if (best < 0) return null;
            GridArc g = flat.Arcs[best];
            Span sp = new Span(); sp.Arc = true; sp.Layer = g.Layer; sp.C = g.C; sp.Rad = g.R; sp.T0 = g.A0; sp.T1 = g.A0 + g.Sw;
            return sp;
        }

        // ---------- Bubble gấp khúc: nét dẫn ngắn (tối đa 3 đoạn) từ bubble tới đầu tự do của 1 nét dài ----------
        private static Span AttachElbow(GridFlat flat, Bucket<int> eb, Bubble b, Dictionary<long, int> deg, Func<GasP, long> nodeKey)
        {
            double tol = Math.Max(0.05 * b.R, 1e-9);
            HashSet<int> seen = new HashSet<int>();
            foreach (int si in eb.Near(b.C, 1.4 * b.R))
            {
                if (!seen.Add(si)) continue;
                GridSeg s = flat.Segs[si];
                double da = GasP.Dist(s.A, b.C), db = GasP.Dist(s.B, b.C);
                GasP from, to;
                if (da <= 1.3 * b.R && (da <= 0.2 * b.R || da >= 0.8 * b.R) && db > 1.3 * b.R) { from = s.A; to = s.B; }
                else if (db <= 1.3 * b.R && (db <= 0.2 * b.R || db >= 0.8 * b.R) && da > 1.3 * b.R) { from = s.B; to = s.A; }
                else continue;
                if (GasP.Dist(from, to) > 8 * b.R) continue;
                int prev = si; GasP cur = to;
                for (int hop = 0; hop < 3; hop++)
                {
                    int degCur; deg.TryGetValue(nodeKey(cur), out degCur);
                    int nextSeg = -1; GasP nextEnd = cur;
                    HashSet<int> hopSeen = new HashSet<int>();
                    foreach (int sj in eb.Near(cur, tol * 2))
                    {
                        if (sj == prev || !hopSeen.Add(sj)) continue;
                        GridSeg t = flat.Segs[sj];
                        bool ma = GasP.Dist(t.A, cur) <= tol, mb = GasP.Dist(t.B, cur) <= tol;
                        if (!ma && !mb) continue;
                        double L = GasP.Dist(t.A, t.B);
                        if (L >= 6 * b.R)
                        {
                            GasP far = ma ? t.B : t.A;
                            int degFar; deg.TryGetValue(nodeKey(far), out degFar);
                            if (degCur > 2 || degFar > 1) return null; // đầu bên kia nối nét khác: tường / khung, không phải trục
                            Span sp = new Span(); sp.Layer = t.Layer; sp.O = ma ? t.A : t.B; sp.U = (far - sp.O).Unit; sp.T0 = 0; sp.T1 = L;
                            // đổi hướng để đầu bubble nằm ở T0 (tham số nhỏ), bubble đặt ở đầu này
                            return sp;
                        }
                        if (nextSeg >= 0) return null; // rẽ nhánh
                        nextSeg = sj; nextEnd = ma ? t.B : t.A;
                    }
                    if (nextSeg < 0 || GasP.Dist(cur, nextEnd) > 8 * b.R) break;
                    prev = nextSeg; cur = nextEnd;
                }
            }
            return null;
        }

        /// <summary>Đoạn đầu trục ngắn 1 bubble (trục Revit chỉ vẽ 2 đầu, đầu kia không bubble): nối tới đoạn thẳng hàng gần nhất phía bên kia chưa thuộc trục nào.</summary>
        private static void ExtendStub(GridFlat flat, List<int> layerSegs, Span sp, List<Span> all)
        {
            Bubble b = sp.Bubbles[0];
            double tol = 0.1 * b.R, mid = (sp.T0 + sp.T1) / 2;
            bool up = sp.Param(b.C, mid) < mid; // bubble ở đầu nhỏ -> kéo về phía lớn
            double bestNear = double.MaxValue, bestFar = 0;
            foreach (int si in layerSegs)
            {
                GridSeg s = flat.Segs[si];
                if (Math.Abs(GasP.Cross(sp.U, s.A - sp.O)) > tol || Math.Abs(GasP.Cross(sp.U, s.B - sp.O)) > tol) continue;
                double a = GasP.Dot(s.A - sp.O, sp.U), c = GasP.Dot(s.B - sp.O, sp.U), lo = Math.Min(a, c), hi = Math.Max(a, c);
                if (up ? lo <= sp.T1 + tol : hi >= sp.T0 - tol) continue;
                GasP m = new GasP((s.A.X + s.B.X) / 2, (s.A.Y + s.B.Y) / 2);
                bool taken = false;
                foreach (Span o in all)
                {
                    if (o == sp || o.Arc || Math.Abs(GasP.Cross(o.U, sp.U)) > 0.005) continue;
                    double t = GasP.Dot(m - o.O, o.U);
                    if (Math.Abs(GasP.Cross(o.U, m - o.O)) <= tol && t >= o.T0 - tol && t <= o.T1 + tol) { taken = true; break; }
                }
                if (taken) continue;
                double near = up ? lo : -hi;
                if (near < bestNear) { bestNear = near; bestFar = up ? hi : lo; }
            }
            if (bestNear == double.MaxValue) return;
            if (up) sp.T1 = bestFar; else sp.T0 = bestFar;
        }

        private static List<Span> MergeSpans(List<Span> spans, bool stubs)
        {
            List<Span> merged = new List<Span>();
            foreach (Span s in spans)
            {
                Span host = merged.FirstOrDefault(m => SameAxis(m, s, stubs));
                if (host == null) { merged.Add(s); continue; }
                double ref0 = (host.T0 + host.T1) / 2;
                double a0 = host.Param(s.At(s.T0), ref0), a1 = host.Param(s.At(s.T1), ref0);
                host.T0 = Math.Min(host.T0, Math.Min(a0, a1)); host.T1 = Math.Max(host.T1, Math.Max(a0, a1));
                foreach (Bubble b in s.Bubbles) if (!host.Bubbles.Any(x => GasP.Dist(x.C, b.C) < 0.3 * x.R)) host.Bubbles.Add(b);
            }
            return merged;
        }

        /// <summary>
        /// Cùng 1 trục. stubs = false: thẳng hàng / cùng cung, cùng layer, chồng nhau.
        /// stubs = true: 2 đoạn mỗi đoạn 1 bubble, cùng tên, hở nhau, bubble đều ở đầu NGOÀI (không gộp nhầm 2 mặt bằng xếp chồng).
        /// </summary>
        private static bool SameAxis(Span m, Span s, bool stubs)
        {
            if (m.Arc != s.Arc) return false;
            double r = Math.Max(m.Bubbles.Count > 0 ? m.Bubbles[0].R : 0, s.Bubbles.Count > 0 ? s.Bubbles[0].R : 0);
            double gapTol = 0.05 * r;
            if (!m.Arc)
            {
                if (Math.Abs(GasP.Cross(m.U, s.U)) > 0.005) return false;
                if (Math.Abs(GasP.Cross(m.U, s.O - m.O)) > Math.Max(0.15 * r, 1e-9)) return false;
            }
            else
            {
                if (GasP.Dist(m.C, s.C) > 0.1 * r + 1e-3 * m.Rad || Math.Abs(m.Rad - s.Rad) > 0.15 * r) return false;
                gapTol = m.DT(0.05 * r);
            }
            double ref0 = (m.T0 + m.T1) / 2;
            double a0 = m.Param(s.At(s.T0), ref0), a1 = m.Param(s.At(s.T1), ref0);
            double s0 = Math.Min(a0, a1), s1 = Math.Max(a0, a1);
            bool overlap = !(s1 < m.T0 - gapTol || s0 > m.T1 + gapTol);
            if (!stubs) return overlap && string.Equals(m.Layer, s.Layer, StringComparison.OrdinalIgnoreCase);
            if (overlap || m.Bubbles.Count != 1 || s.Bubbles.Count != 1) return false;
            if (m.Key.Length == 0 || !string.Equals(m.Key, s.Key, StringComparison.OrdinalIgnoreCase)) return false;
            double mb = m.Param(m.Bubbles[0].C, ref0), sb = m.Param(s.Bubbles[0].C, ref0);
            bool sAbove = s0 > m.T1;
            return sAbove ? (mb < (m.T0 + m.T1) / 2 && sb > (s0 + s1) / 2) : (mb > (m.T0 + m.T1) / 2 && sb < (s0 + s1) / 2);
        }

        /// <summary>Kéo dài span thẳng theo các nét thẳng hàng cùng layer (nét trục cắt đoạn / nét đứt), không vượt bubble.</summary>
        private static void ChainLine(GridFlat flat, List<int> layerSegs, Span sp, Bubble b)
        {
            double tol = 0.05 * b.R, gap = 6 * b.R;
            List<double[]> iv = new List<double[]>();
            foreach (int si in layerSegs)
            {
                GridSeg s = flat.Segs[si];
                if (Math.Abs(GasP.Cross(sp.U, s.A - sp.O)) > tol || Math.Abs(GasP.Cross(sp.U, s.B - sp.O)) > tol) continue;
                double a = GasP.Dot(s.A - sp.O, sp.U), c = GasP.Dot(s.B - sp.O, sp.U);
                iv.Add(new double[] { Math.Min(a, c), Math.Max(a, c) });
            }
            GrowIntervals(sp, iv, gap, sp.Param(b.C, (sp.T0 + sp.T1) / 2));
        }

        private static void ChainArc(GridFlat flat, Span sp, Bubble b)
        {
            List<double[]> iv = new List<double[]>();
            double ref0 = (sp.T0 + sp.T1) / 2;
            foreach (GridArc a in flat.Arcs)
            {
                if (GasP.Dist(a.C, sp.C) > 0.05 * b.R + 1e-4 * sp.Rad || Math.Abs(a.R - sp.Rad) > 0.05 * b.R || a.Sw >= 2 * Math.PI - 1e-6) continue;
                double s0 = sp.Param(a.S, ref0);
                iv.Add(new double[] { s0, s0 + a.Sw });
            }
            GrowIntervals(sp, iv, sp.DT(6 * b.R), sp.Param(b.C, ref0));
        }

        private static void GrowIntervals(Span sp, List<double[]> iv, double gap, double tb)
        {
            bool bubbleAtHi = tb > (sp.T0 + sp.T1) / 2;
            iv.Sort((x, y) => x[0].CompareTo(y[0]));
            bool grow = true; int guard = 0;
            while (grow && guard++ < 1000)
            {
                grow = false;
                foreach (double[] v in iv)
                {
                    if (v[1] <= sp.T1 && v[0] >= sp.T0) continue;
                    if (v[0] > sp.T1 + gap || v[1] < sp.T0 - gap) continue;
                    double n0 = Math.Min(sp.T0, v[0]), n1 = Math.Max(sp.T1, v[1]);
                    if (bubbleAtHi) n1 = Math.Min(n1, Math.Max(sp.T1, tb)); else n0 = Math.Max(n0, Math.Min(sp.T0, tb));
                    if (n0 < sp.T0 - 1e-9 || n1 > sp.T1 + 1e-9) { sp.T0 = n0; sp.T1 = n1; grow = true; }
                }
            }
        }

        private static bool PolyIntersect(List<GasP> a, List<GasP> b, double extend)
        {
            for (int i = 0; i + 1 < a.Count; i++)
                for (int j = 0; j + 1 < b.Count; j++)
                {
                    double ea = (i == 0 || i + 2 == a.Count) ? extend : 0, ebx = (j == 0 || j + 2 == b.Count) ? extend : 0;
                    if (SegIntersect(a[i], a[i + 1], b[j], b[j + 1], ea, ebx, i == 0, i + 2 == a.Count, j == 0, j + 2 == b.Count)) return true;
                }
            return false;
        }

        private static bool SegIntersect(GasP a, GasP b, GasP c, GasP d, double extA, double extB, bool a0, bool a1, bool b0, bool b1)
        {
            GasP r = b - a, s = d - c;
            double den = GasP.Cross(r, s);
            if (Math.Abs(den) < 1e-9 * r.Len * s.Len) return false;
            double t = GasP.Cross(c - a, s) / den, u = GasP.Cross(c - a, r) / den;
            double et = extA / Math.Max(r.Len, 1e-9), eu = extB / Math.Max(s.Len, 1e-9);
            return t >= (a0 ? -et : 0) && t <= 1 + (a1 ? et : 0) && u >= (b0 ? -eu : 0) && u <= 1 + (b1 ? eu : 0);
        }

        /// <summary>Nhóm phương (thẳng theo góc, cung theo tâm, trục hướng tâm), thứ tự, khoảng cách, DIM, trùng tên, tên tự đặt.</summary>
        private static void AnalyzeSystem(CadGridSystem s, List<GridDimRec> dims, bool noText)
        {
            List<List<CadGridLine>> fams = new List<List<CadGridLine>>();
            foreach (CadGridLine g in s.Grids.Where(x => x.IsArc).OrderBy(x => x.ArcR))
            {
                List<CadGridLine> f = fams.FirstOrDefault(x => GasP.Dist(x[0].ArcC, g.ArcC) < 0.2 * Math.Max(x[0].BubbleR, g.BubbleR) + 1e-3 * g.ArcR);
                if (f == null) { f = new List<CadGridLine>(); fams.Add(f); }
                f.Add(g);
            }
            List<CadGridLine> radial = new List<CadGridLine>();
            foreach (CadGridLine g in s.Grids.Where(x => !x.IsArc).OrderBy(x => x.AngleDeg))
            {
                List<CadGridLine> f = fams.FirstOrDefault(x => !x[0].IsArc && AngDiff(x[0].AngleDeg, g.AngleDeg) < 0.5);
                if (f == null) { f = new List<CadGridLine>(); fams.Add(f); }
                f.Add(g);
            }
            // trục thẳng đơn lẻ đi qua tâm cung -> nhóm "Hướng tâm"
            foreach (List<CadGridLine> f in fams.Where(x => x.Count == 1 && !x[0].IsArc).ToList())
            {
                CadGridLine g = f[0];
                if (s.Grids.Any(a => a.IsArc && Math.Abs(GasP.Cross((g.P1 - g.P0).Unit, a.ArcC - g.P0)) < 0.2 * Math.Max(g.BubbleR, 1e-6) + 1e-3 * g.LengthMm))
                { radial.Add(g); fams.Remove(f); }
            }
            if (radial.Count > 0) fams.Add(radial);
            fams = fams.OrderByDescending(f => f.Count).ToList();
            for (int fi = 0; fi < fams.Count; fi++)
            {
                List<CadGridLine> f = fams[fi];
                string nm; Func<CadGridLine, double> off; bool deg = false;
                if (f[0].IsArc) { nm = "Cung tròn"; off = g => g.ArcR; }
                else if (f == radial) { GasP c = s.Grids.First(a => a.IsArc).ArcC; nm = "Hướng tâm"; off = g => { GasP m = g.Mid - c; return Norm2Pi(Math.Atan2(m.Y, m.X)) * 180 / Math.PI; }; deg = true; }
                else
                {
                    double a = f[0].AngleDeg;
                    nm = AngDiff(a, 0) < 0.5 ? "Ngang" : AngDiff(a, 90) < 0.5 ? "Đứng" : "Xiên " + a.ToString("0.#", CultureInfo.InvariantCulture) + "°";
                    double rad = a * Math.PI / 180;
                    GasP nrm = new GasP(-Math.Sin(rad), Math.Cos(rad));
                    if (nrm.X < -1e-6 || (Math.Abs(nrm.X) <= 1e-6 && nrm.Y < 0)) nrm = nrm * -1; // trái -> phải, dưới -> trên
                    off = g => GasP.Dot(nrm, g.Mid);
                }
                foreach (CadGridLine g in f) { g.Family = fi; g.FamilyName = nm; g.Offset = off(g); }
                f.Sort((x, y) => x.Offset.CompareTo(y.Offset));
                for (int i = 0; i < f.Count; i++)
                {
                    f[i].IndexInFamily = i; f[i].SpacingPrev = i > 0 ? f[i].Offset - f[i - 1].Offset : -1;
                    f[i].SpacingText = i == 0 ? "—" : deg ? f[i].SpacingPrev.ToString("0.##", CultureInfo.InvariantCulture) + "°" : f[i].SpacingPrev.ToString("0", CultureInfo.InvariantCulture);
                }
                s.Families.Add(nm + " " + f.Count);
            }
            s.Grids = fams.SelectMany(f => f).ToList();

            if (noText) AutoName(fams);
            if (s.Grids.Count < 3 || fams.Count < 2)
                foreach (CadGridLine g in s.Grids) g.Issues.Add("Trục đơn lẻ, không cắt đủ hệ lưới (có thể là khung tên / nét khác)");

            foreach (IGrouping<string, CadGridLine> grp in s.Grids.GroupBy(g => g.Name.ToUpperInvariant()))
                if (grp.Count() > 1) foreach (CadGridLine g in grp) g.Issues.Add("Trùng tên " + g.Name + " với trục khác trong bản vẽ");

            foreach (GridDimRec d in dims)
            {
                if (d.Meas <= 0) continue;
                CadGridLine g1 = OnGrid(s, d.P1), g2 = OnGrid(s, d.P2);
                if (g1 == null || g2 == null || g1 == g2 || g1.Family != g2.Family || g1.IsArc) continue;
                double sp = Math.Abs(g1.Offset - g2.Offset);
                if (sp < 1e-6) continue;
                double ov = 0; bool hasOv = d.Override.Length > 0 && double.TryParse(d.Override.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out ov);
                CadGridLine far = Math.Abs(g1.IndexInFamily - g2.IndexInFamily) == 1 ? (g1.IndexInFamily > g2.IndexInFamily ? g1 : g2) : null;
                // DIM ghi đè: so theo cùng tỷ lệ đo (DIMLFAC / đơn vị khác) -> lệch tương đối > 0.2%
                double meas = d.Meas, ratio = meas > 0 ? sp / meas : 1;
                if (hasOv && Math.Abs(ov - sp) > Math.Max(0.002 * sp, 1e-6) && Math.Abs(ov * ratio - sp) > 0.002 * sp && Math.Abs(ov / Math.Max(sp, 1e-9) - Math.Round(ov / Math.Max(sp, 1e-9))) > 0.002)
                {
                    string msg = string.Format(CultureInfo.InvariantCulture, "DIM ghi {0} nhưng 2 trục {1}-{2} cách {3:0} mm", d.Override, g1.Name, g2.Name, sp);
                    if (!g1.Issues.Contains(msg)) g1.Issues.Add(msg);
                    if (!g2.Issues.Contains(msg)) g2.Issues.Add(msg);
                }
                else if (far != null) { far.DimOk = true; far.DimNote = "Khớp DIM " + sp.ToString("0", CultureInfo.InvariantCulture); }
            }
        }

        /// <summary>Không đọc được chữ: phương nhiều trục nhất đánh số 1, 2, 3...; phương kia A, B, C... (bỏ I, O); thêm phương: A1, A2...</summary>
        private static void AutoName(List<List<CadGridLine>> fams)
        {
            string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            for (int fi = 0; fi < fams.Count; fi++)
                for (int i = 0; i < fams[fi].Count; i++)
                {
                    CadGridLine g = fams[fi][i];
                    g.Name = fi == 0 ? (i + 1).ToString(CultureInfo.InvariantCulture)
                        : fi == 1 ? (i < letters.Length ? letters[i].ToString() : "A" + (i + 1)) : letters[Math.Min(fi - 2, letters.Length - 1)] + "-" + (i + 1);
                    g.AutoName = true;
                    g.Issues.Add("Tên tự đặt (không đọc được chữ trong CAD)");
                }
        }

        private static CadGridLine OnGrid(CadGridSystem s, GasP p)
        {
            CadGridLine best = null; double bd = double.MaxValue;
            foreach (CadGridLine g in s.Grids)
            {
                if (g.IsArc) continue;
                GasP u = (g.P1 - g.P0).Unit;
                double L = g.LengthMm, t = GasP.Dot(p - g.P0, u), d = Math.Abs(GasP.Cross(u, p - g.P0));
                if (t < -0.3 * L || t > 1.3 * L) continue;
                if (d < Math.Max(0.1 * g.BubbleR, 1e-4 * L) && d < bd) { bd = d; best = g; }
            }
            return best;
        }

        private static double AngDiff(double a, double b)
        {
            double d = Math.Abs(a - b) % 180; return Math.Min(d, 180 - d);
        }

        public static string Describe(CadGridResult r)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(string.Format("NET {0} · CUNG {1} · TRON {2} · CHU {3} · DIM {4} · BUBBLE {5} · HE LUOI {6}", r.Segs, r.Arcs, r.Circles, r.Labels, r.Dims, r.Bubbles, r.Systems.Count));
            foreach (string s in r.Notes) sb.AppendLine("GHI-CHU| " + s);
            foreach (CadGridSystem s in r.Systems)
            {
                sb.AppendLine("HE| " + s.Title + " | " + string.Join(", ", s.Families.ToArray()));
                foreach (CadGridLine g in s.Grids)
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "TRUC| {0,-4} {1,-10} {2} dai {3,8:0} cach {4,7} bubble {5}{6} R{7:0} | {8} | {9} | {10}{11}",
                        g.Name, g.FamilyName, g.IsArc ? string.Format(CultureInfo.InvariantCulture, "cung R{0:0}", g.ArcR) : string.Format(CultureInfo.InvariantCulture, "goc {0,6:0.00}", g.AngleDeg),
                        g.LengthMm, g.SpacingText, g.Bubble0 ? "0" : "-", g.Bubble1 ? "1" : "-", g.BubbleR,
                        g.Layer, g.DimNote, string.Join("; ", g.Issues.ToArray()), g.Notes.Count > 0 ? " (" + string.Join("; ", g.Notes.ToArray()) + ")" : ""));
            }
            return sb.ToString();
        }
    }
}
