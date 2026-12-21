using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    // DỰNG ỐNG GAS (VRV) TỪ CAD - PHẦN NHẬN DIỆN (không cần Revit để chạy thử)
    // 1 nét CAD = 1 ống. Đơn vị nội bộ: mm, toạ độ mô hình Revit (XY).
    // =====================================================================

    public struct GasP
    {
        public double X, Y;
        public GasP(double x, double y) { X = x; Y = y; }
        public static GasP operator +(GasP a, GasP b) { return new GasP(a.X + b.X, a.Y + b.Y); }
        public static GasP operator -(GasP a, GasP b) { return new GasP(a.X - b.X, a.Y - b.Y); }
        public static GasP operator *(GasP a, double k) { return new GasP(a.X * k, a.Y * k); }
        public double Len { get { return Math.Sqrt(X * X + Y * Y); } }
        public GasP Unit { get { double l = Len; return l < 1e-9 ? new GasP(0, 0) : new GasP(X / l, Y / l); } }
        public static double Dot(GasP a, GasP b) { return a.X * b.X + a.Y * b.Y; }
        public static double Cross(GasP a, GasP b) { return a.X * b.Y - a.Y * b.X; }
        public static double Dist(GasP a, GasP b) { return (a - b).Len; }
        public override string ToString() { return X.ToString("0.0", CultureInfo.InvariantCulture) + "," + Y.ToString("0.0", CultureInfo.InvariantCulture); }
    }

    public class GasRawPoly { public string Layer = ""; public List<GasP> Pts = new List<GasP>(); }
    public class GasRawText
    {
        public string Layer = ""; public string Content = ""; public GasP Pos; public double Height; public double Rot; public bool IsMLeader; public List<GasP> Arrows = new List<GasP>();
        /// <summary>Các dòng chữ (MTEXT tách theo \P). Dùng để ước đúng dòng chứa size.</summary>
        public List<string> Lines = new List<string>();
        /// <summary>Trục dòng chứa size (đầu - cuối, giữa chiều cao chữ) sau khi đổi toạ độ; HasAxis = false thì chỉ có Pos.</summary>
        public GasP AxisA, AxisB; public bool HasAxis;
    }
    public class GasRawInsert { public string Layer = ""; public string Name = ""; public GasP Pos; public double Rot; }

    public class GasRawData
    {
        public int InsUnits = 4;
        public bool HasExt;
        public double MinX, MinY, MaxX, MaxY;
        public List<string> Layers = new List<string>();
        public List<GasRawPoly> Polys = new List<GasRawPoly>();
        public List<GasRawText> Texts = new List<GasRawText>();
        public List<List<GasP>> Leaders = new List<List<GasP>>();
        public List<GasRawInsert> Inserts = new List<GasRawInsert>();
        public string Status = "";
    }

    public enum GasSizeSource { None, Arrow, Text, Propagated }
    public enum GasLegRole { Unknown, Inlet, Straight, Branch }

    public class GasRun
    {
        public int Id;
        public List<GasP> Pts = new List<GasP>();
        public List<int> SourcePolys = new List<int>();
        public string LabelRaw = "";
        public double A, B;               // A = ống lỏng, B = ống gas (mm)
        public GasSizeSource Source = GasSizeSource.None;
        public double LabelDist = double.MaxValue;
        public int LabelPoly = -1;
        public int StartJunction = -1, EndJunction = -1;
        public string ManualType = "";     // người dùng chọn tay (đoạn chưa có size hoặc sửa riêng)
        public bool HasLabel { get { return B > 0; } }
        public string Key { get { return HasLabel ? CadGasService.SizeKey(A, B) : ""; } }
        public double LengthMm
        {
            get { double s = 0; for (int i = 0; i + 1 < Pts.Count; i++) s += GasP.Dist(Pts[i], Pts[i + 1]); return s; }
        }
        public List<double> ElbowAngles
        {
            get
            {
                List<double> r = new List<double>();
                for (int i = 1; i + 1 < Pts.Count; i++)
                {
                    GasP a = (Pts[i] - Pts[i - 1]).Unit, b = (Pts[i + 1] - Pts[i]).Unit;
                    double c = Math.Max(-1, Math.Min(1, GasP.Dot(a, b)));
                    r.Add(Math.Round(Math.Acos(c) * 180.0 / Math.PI));
                }
                return r;
            }
        }
    }

    public class GasLeg
    {
        public int RunId;
        public bool AtStart;
        public GasP P;      // đầu ống tại chỗ chia
        public GasP Dir;    // hướng từ đầu ống đi vào thân ống
        public GasLegRole Role = GasLegRole.Unknown;
    }

    public class GasJunction
    {
        public int Id;
        public List<GasLeg> Legs = new List<GasLeg>();
        public GasP Center;
        public bool FromBlock;
        public string BlockName = "";
        public bool BranchParallel;
        public string Kind = "";   // "Khe" (refnet vẽ hở), "T" (chạm giữa ống), "Diem" (3 nét chung 1 điểm)
        public string Note = "";
        public GasLeg Get(GasLegRole r) { foreach (GasLeg l in Legs) if (l.Role == r) return l; return null; }
    }

    public class GasNetwork
    {
        public string Layer = "";
        public List<GasRun> Runs = new List<GasRun>();
        public List<GasJunction> Junctions = new List<GasJunction>();
        public List<GasRawText> SizeTexts = new List<GasRawText>();
        public List<GasRawInsert> Blocks = new List<GasRawInsert>();
        public List<string> Warnings = new List<string>();
        public int ArrowTextCount, PlainTextCount;
        public string Diag = "";
    }

    public static partial class CadGasService
    {
        public const double FT = 304.8;
        private const double TOL_NODE = 40.0;    // 2 đầu ống coi là chung điểm
        private const double TOL_T = 40.0;       // đầu ống chạm giữa ống khác -> chữ T
        private const double GAP_R = 800.0;      // bán kính cụm 3 đầu ống quanh refnet vẽ hở
        private const double GAP_JOIN = 300.0;   // 2 đầu ống thẳng hàng hở nhau -> nối liền
        private const double ARROW_TOL = 250.0;  // mũi tên ghi chú cách ống tối đa
        private const double TEXT_TOL = 1200.0;  // text không mũi tên cách ống tối đa

        // ============================ KÍCH THƯỚC ============================
        private static readonly Regex SizeRx = new Regex(@"(?<![\d.])(\d{1,3}(?:[.,]\d{1,2})?)\s*(?:x|X|×|\*|/)\s*(\d{1,3}(?:[.,]\d{1,2})?)(?![\d.])", RegexOptions.Compiled);

        public static string CleanText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = s.Replace("%%C", "Ø").Replace("%%c", "Ø").Replace("\\U+2205", "Ø").Replace("\\U+00D8", "Ø").Replace("\\U+00F8", "Ø").Replace("\\U+2300", "Ø");
            t = Regex.Replace(t, @"\\[AaCcFfHhQqTtWwp][^;]*;", "");
            t = t.Replace("\\P", " ").Replace("{", "").Replace("}", "");
            return t.Trim();
        }

        /// <summary>Đọc cặp size "Ø9.5x15.9", "D9.5/15.9", "Ø19.1/34.9" -> A (lỏng), B (gas). Sai -> false.</summary>
        public static bool TryParseSize(string text, out double a, out double b)
        {
            a = 0; b = 0;
            if (string.IsNullOrEmpty(text)) return false;
            Match m = SizeRx.Match(text);
            while (m.Success)
            {
                double x = ParseNum(m.Groups[1].Value), y = ParseNum(m.Groups[2].Value);
                if (x >= 3 && y >= 3 && x <= 130 && y <= 130 && x <= y) { a = x; b = y; return true; }
                m = m.NextMatch();
            }
            return false;
        }

        private static double ParseNum(string s)
        {
            double v;
            double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
            return v;
        }

        public static string SizeKey(double a, double b)
        {
            return a.ToString("0.##", CultureInfo.InvariantCulture) + " / " + b.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>Tìm Type gas khớp nhất theo 2 số trong tên (D9.52/15.9 ...). Lệch tổng &gt; 2.5mm -> "".</summary>
        public static string MatchTypeName(double a, double b, IEnumerable<string> typeNames)
        {
            string best = ""; double bestD = 2.5;
            foreach (string n in typeNames)
            {
                double ta, tb;
                if (!TryParseTypeName(n, out ta, out tb)) continue;
                double d = Math.Abs(ta - a) + Math.Abs(tb - b);
                if (d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        public static bool TryParseTypeName(string name, out double a, out double b)
        {
            a = 0; b = 0;
            if (string.IsNullOrEmpty(name)) return false;
            Match m = Regex.Match(name, @"(\d{1,3}(?:[.,]\d{1,2})?)\s*[/xX]\s*(\d{1,3}(?:[.,]\d{1,2})?)");
            if (!m.Success) return false;
            a = ParseNum(m.Groups[1].Value); b = ParseNum(m.Groups[2].Value);
            return a > 0 && b > 0;
        }

        // ============================ ĐỌC DWG ============================
        public static string GetGasCachePath(string dwgPath)
        {
            string folder = CadDwgExtractor.GetAsciiSafeWorkFolder();
            FileInfo fi = new FileInfo(dwgPath);
            string key = string.Format("{0}_{1}_{2}_gas1", fi.FullName.ToLowerInvariant(), fi.Length, fi.LastWriteTimeUtc.Ticks);
            using (MD5 md5 = MD5.Create())
            {
                byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return Path.Combine(folder, "gas_" + sb.ToString() + ".txt");
            }
        }

        private const string GasLisp =
@"(setvar ""FILEDIA"" 0)
(setvar ""CMDDIA"" 0)
(defun hg-f (v) (rtos (float v) 2 4))
(defun hg-s (s) (if s (vl-string-translate ""|"" ""!"" (vl-string-translate ""\r\n\t"" ""   "" s)) """"))
(defun hg-pt (p) (strcat (hg-f (car p)) "","" (hg-f (cadr p))))
(defun hg-o (p ed / n) (setq n (cdr (assoc 210 ed))) (if (and n (or (/= (car n) 0.0) (/= (cadr n) 0.0) (< (caddr n) 0.0))) (trans p n 0) p))
(defun c:HDGAS (/ f ss i e ed tp s a in lay r d c)
  (setq f (open ""__OUT__"" ""w""))
  (if f
    (progn
      (write-line (strcat ""VARS|INSUNITS|"" (itoa (cond ((getvar ""INSUNITS"")) (4)))) f)
      (if (and (getvar ""EXTMIN"") (getvar ""EXTMAX""))
        (write-line (strcat ""EXT|"" (hg-f (car (getvar ""EXTMIN""))) ""|"" (hg-f (cadr (getvar ""EXTMIN""))) ""|"" (hg-f (car (getvar ""EXTMAX""))) ""|"" (hg-f (cadr (getvar ""EXTMAX"")))) f))
      (setq r (tblnext ""LAYER"" T))
      (while r (write-line (strcat ""Y|"" (hg-s (cdr (assoc 2 r)))) f) (setq r (tblnext ""LAYER"")))
      (if (setq ss (ssget ""X"" '((0 . ""LINE,LWPOLYLINE,ARC,TEXT,MTEXT,MULTILEADER,LEADER,INSERT"") (410 . ""Model""))))
        (progn
          (setq i 0)
          (while (< i (sslength ss))
            (setq e (ssname ss i) ed (entget e) tp (cdr (assoc 0 ed)) lay (hg-s (cdr (assoc 8 ed))))
            (cond
              ((= tp ""LINE"")
                (write-line (strcat ""L|"" lay ""|"" (hg-pt (cdr (assoc 10 ed))) ""|"" (hg-pt (cdr (assoc 11 ed)))) f))
              ((= tp ""LWPOLYLINE"")
                (setq s """")
                (foreach d ed (if (= (car d) 10) (setq s (strcat s (hg-pt (hg-o (list (cadr d) (caddr d) 0.0) ed)) "";""))))
                (write-line (strcat ""P|"" lay ""|"" (itoa (logand (cdr (assoc 70 ed)) 1)) ""|"" s) f))
              ((= tp ""ARC"")
                (setq c (cdr (assoc 10 ed)) d (cdr (assoc 40 ed)))
                (write-line (strcat ""P|"" lay ""|0|""
                  (hg-pt (hg-o (polar c (cdr (assoc 50 ed)) d) ed)) "";""
                  (hg-pt (hg-o (polar c (cdr (assoc 51 ed)) d) ed)) "";"") f))
              ((= tp ""TEXT"")
                (write-line (strcat ""T|"" lay ""|"" (hg-pt (hg-o (cdr (assoc 10 ed)) ed)) ""|"" (hg-f (cdr (assoc 40 ed))) ""|"" (hg-f (cond ((cdr (assoc 50 ed))) (0.0))) ""|"" (hg-s (cdr (assoc 1 ed)))) f))
              ((= tp ""MTEXT"")
                (setq s """")
                (foreach d ed (if (= (car d) 3) (setq s (strcat s (cdr d)))))
                (setq s (strcat s (cond ((cdr (assoc 1 ed))) (""""))))
                (write-line (strcat ""T|"" lay ""|"" (hg-pt (cdr (assoc 10 ed))) ""|"" (hg-f (cdr (assoc 40 ed))) ""|""
                  (hg-f (if (assoc 11 ed) (angle '(0.0 0.0) (cdr (assoc 11 ed))) (cond ((cdr (assoc 50 ed))) (0.0)))) ""|"" (hg-s s)) f))
              ((= tp ""MULTILEADER"")
                (setq s """" a """" in nil)
                (foreach d ed
                  (cond
                    ((and (= (car d) 304) (= (cdr d) ""LEADER_LINE{"")) (setq in T))
                    ((and (= (car d) 304) (= s """")) (setq s (cdr d)))
                    ((and in (= (car d) 10)) (setq a (strcat a (hg-pt (cdr d)) "";"") in nil))))
                (if (/= s """") (write-line (strcat ""M|"" lay ""|"" (hg-s s) ""|"" a) f)))
              ((= tp ""LEADER"")
                (setq s """")
                (foreach d ed (if (= (car d) 10) (setq s (strcat s (hg-pt (cdr d)) "";""))))
                (write-line (strcat ""D|"" lay ""|"" s) f))
              ((= tp ""INSERT"")
                (write-line (strcat ""I|"" lay ""|"" (hg-s (cdr (assoc 2 ed))) ""|"" (hg-pt (hg-o (cdr (assoc 10 ed)) ed)) ""|"" (hg-f (cond ((cdr (assoc 50 ed))) (0.0)))) f))
            )
            (setq i (1+ i))
          )
        )
      )
      (close f)
    )
  )
  (princ)
)
(c:HDGAS)
_.QUIT
_Y
";

        /// <summary>Chạy accoreconsole đọc nét / chữ / block của DWG ra file cache (đơn vị bản vẽ).</summary>
        public static string RunGasExtraction(string accoreExe, string dwgPath, string cacheFile)
        {
            return RunLispExtraction(accoreExe, dwgPath, cacheFile, GasLisp, "hdgas");
        }

        /// <summary>Chạy 1 đoạn LISP (chỗ "__OUT__" = file kết quả) trên bản sao DWG bằng accoreconsole. Dùng chung: Gas, Lưới trục.</summary>
        public static string RunLispExtraction(string accoreExe, string dwgPath, string cacheFile, string lisp, string tag, IList<KeyValuePair<string, string>> extraFiles = null)
        {
            string work = CadDwgExtractor.GetAsciiSafeWorkFolder();
            string uid = Guid.NewGuid().ToString("N");
            bool withX = extraFiles != null && extraFiles.Count > 0;
            string xdir = withX ? Path.Combine(work, tag + "_x_" + uid) : null; // có xref: bản sao + file xref (giữ đường dẫn tương đối) trong 1 thư mục riêng
            string tempDwg = withX ? Path.Combine(xdir, "hdsrc_" + uid + ".dwg") : Path.Combine(work, tag + "_src_" + uid + ".dwg");
            string scr = Path.Combine(work, tag + "_" + uid + ".scr");
            string tmpOut = Path.Combine(work, tag + "_out_" + uid + ".tmp");
            try
            {
                if (withX)
                {
                    Directory.CreateDirectory(xdir);
                    foreach (KeyValuePair<string, string> x in extraFiles)
                    {
                        try { string to = Path.Combine(xdir, x.Value); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(x.Key, to, true); } catch { }
                    }
                }
                File.Copy(dwgPath, tempDwg, true);
                File.WriteAllText(scr, lisp.Replace("__OUT__", tmpOut.Replace('\\', '/')), Encoding.ASCII);
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = accoreExe;
                psi.Arguments = string.Format("/i \"{0}\" /s \"{1}\" /l en-US", tempDwg, scr);
                psi.WorkingDirectory = work;
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                Stopwatch sw = Stopwatch.StartNew();
                using (Process p = Process.Start(psi))
                {
                    p.StandardInput.Close();
                    p.OutputDataReceived += delegate { };
                    p.ErrorDataReceived += delegate { };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    bool exited = p.WaitForExit(180000);
                    if (!exited) { try { p.Kill(); } catch { } }
                }
                if (File.Exists(tmpOut) && new FileInfo(tmpOut).Length > 0)
                {
                    File.Copy(tmpOut, cacheFile, true);
                    return "Đọc DWG " + (sw.ElapsedMilliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "s";
                }
                return "accoreconsole không trả dữ liệu";
            }
            catch (Exception ex) { return "Lỗi đọc DWG: " + ex.Message; }
            finally
            {
                try { if (File.Exists(scr)) File.Delete(scr); } catch { }
                try { if (File.Exists(tempDwg)) File.Delete(tempDwg); } catch { }
                try { if (File.Exists(tmpOut)) File.Delete(tmpOut); } catch { }
                try { if (withX && Directory.Exists(xdir)) Directory.Delete(xdir, true); } catch { }
            }
        }

        private static GasP ParsePt(string s)
        {
            string[] a = s.Split(',');
            if (a.Length < 2) return new GasP(0, 0);
            return new GasP(ParseNum(a[0]), ParseNum(a[1]));
        }

        private static List<GasP> ParsePts(string s)
        {
            List<GasP> r = new List<GasP>();
            foreach (string t in s.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) r.Add(ParsePt(t));
            return r;
        }

        /// <summary>Đọc file cache (đơn vị bản vẽ, chưa đổi sang toạ độ Revit).</summary>
        public static GasRawData ParseGasCache(string file)
        {
            GasRawData d = new GasRawData();
            foreach (string line in File.ReadAllLines(file, Encoding.Default))
            {
                if (string.IsNullOrEmpty(line)) continue;
                string[] p = line.Split('|');
                try
                {
                    switch (p[0])
                    {
                        case "VARS": if (p.Length >= 3 && p[1] == "INSUNITS") int.TryParse(p[2], out d.InsUnits); break;
                        case "EXT":
                            if (p.Length >= 5) { d.MinX = ParseNum(p[1]); d.MinY = ParseNum(p[2]); d.MaxX = ParseNum(p[3]); d.MaxY = ParseNum(p[4]); d.HasExt = d.MaxX > d.MinX && d.MaxY > d.MinY; }
                            break;
                        case "Y": if (p.Length >= 2) d.Layers.Add(p[1]); break;
                        case "L":
                            if (p.Length >= 4) { GasRawPoly pl = new GasRawPoly(); pl.Layer = p[1]; pl.Pts.Add(ParsePt(p[2])); pl.Pts.Add(ParsePt(p[3])); d.Polys.Add(pl); }
                            break;
                        case "P":
                            if (p.Length >= 4)
                            {
                                GasRawPoly pl = new GasRawPoly(); pl.Layer = p[1]; pl.Pts = ParsePts(p[3]);
                                if (p[2] == "1" && pl.Pts.Count > 2) pl.Pts.Add(pl.Pts[0]);
                                if (pl.Pts.Count >= 2) d.Polys.Add(pl);
                            }
                            break;
                        case "T":
                            if (p.Length >= 6)
                            {
                                GasRawText t = new GasRawText(); t.Layer = p[1]; t.Pos = ParsePt(p[2]); t.Height = ParseNum(p[3]); t.Rot = ParseNum(p[4]);
                                string rawT = string.Join("|", p, 5, p.Length - 5);
                                t.Content = CleanText(rawT);
                                foreach (string ln in rawT.Split(new[] { "\\P" }, StringSplitOptions.None)) { string c = CleanText(ln); if (c.Length > 0) t.Lines.Add(c); }
                                d.Texts.Add(t);
                            }
                            break;
                        case "M":
                            if (p.Length >= 4)
                            {
                                GasRawText t = new GasRawText(); t.Layer = p[1]; t.Content = CleanText(p[2]); t.IsMLeader = true; t.Arrows = ParsePts(p[3]);
                                if (t.Arrows.Count > 0) t.Pos = t.Arrows[0];
                                d.Texts.Add(t);
                            }
                            break;
                        case "D": if (p.Length >= 3) { List<GasP> v = ParsePts(p[2]); if (v.Count >= 2) d.Leaders.Add(v); } break;
                        case "I":
                            if (p.Length >= 5) { GasRawInsert ins = new GasRawInsert(); ins.Layer = p[1]; ins.Name = p[2]; ins.Pos = ParsePt(p[3]); ins.Rot = ParseNum(p[4]); d.Inserts.Add(ins); }
                            break;
                    }
                }
                catch { }
            }
            return d;
        }

        /// <summary>Đổi toàn bộ dữ liệu sang mm theo một phép biến đổi (Revit hoặc chạy thử offline).</summary>
        public static GasRawData Transform(GasRawData s, Func<GasP, GasP> f, Func<double, double> rot, double scale)
        {
            GasRawData d = new GasRawData();
            d.InsUnits = s.InsUnits; d.Layers = s.Layers; d.Status = s.Status;
            foreach (GasRawPoly p in s.Polys) { GasRawPoly q = new GasRawPoly(); q.Layer = p.Layer; foreach (GasP v in p.Pts) q.Pts.Add(f(v)); d.Polys.Add(q); }
            foreach (GasRawText t in s.Texts)
            {
                GasRawText q = new GasRawText(); q.Layer = t.Layer; q.Content = t.Content; q.IsMLeader = t.IsMLeader; q.Height = t.Height * scale; q.Rot = rot(t.Rot);
                // Text thường: lấy tâm + trục DÒNG CHỨA SIZE trước khi đổi toạ độ.
                // TEXT 1 dòng: điểm chèn = góc trái chân chữ -> trục cao +0.5H. MTEXT nhiều dòng (\P): điểm chèn = góc trái trên,
                // dòng k nằm ở -(k+0.5) x 1.67H (khoảng cách dòng mặc định). Không gộp cả đoạn thành 1 dòng dài (đẩy tâm lệch vài mét).
                GasP pos = t.Pos;
                q.Lines = new List<string>(t.Lines);
                if (!t.IsMLeader && t.Height > 0)
                {
                    string line = t.Content; double dy = t.Height * 0.5;
                    if (t.Lines.Count > 1)
                    {
                        int k = 0; double a0, b0;
                        for (int i = 0; i < t.Lines.Count; i++) if (TryParseSize(t.Lines[i], out a0, out b0)) { k = i; break; }
                        line = t.Lines[k]; dy = -(k + 0.5) * t.Height * 1.67;
                    }
                    double w = line.Length * t.Height * 0.9; // bề rộng ước của dòng
                    double cx = Math.Cos(t.Rot), sx = Math.Sin(t.Rot);
                    GasP s0 = new GasP(t.Pos.X - sx * dy, t.Pos.Y + cx * dy);
                    GasP s1 = new GasP(s0.X + cx * w, s0.Y + sx * w);
                    pos = new GasP((s0.X + s1.X) / 2, (s0.Y + s1.Y) / 2);
                    q.AxisA = f(s0); q.AxisB = f(s1); q.HasAxis = true;
                }
                q.Pos = f(pos);
                foreach (GasP a in t.Arrows) q.Arrows.Add(f(a));
                d.Texts.Add(q);
            }
            foreach (List<GasP> l in s.Leaders) d.Leaders.Add(l.Select(f).ToList());
            foreach (GasRawInsert i in s.Inserts) { GasRawInsert q = new GasRawInsert(); q.Layer = i.Layer; q.Name = i.Name; q.Pos = f(i.Pos); q.Rot = rot(i.Rot); d.Inserts.Add(q); }
            return d;
        }

        public static double UnitToMm(int insUnits)
        {
            switch (insUnits) { case 5: return 10.0; case 6: return 1000.0; case 1: return 25.4; case 2: return 304.8; default: return 1.0; }
        }

        /// <summary>Đọc DWG của CAD Link (có cache) và đổi sang toạ độ mô hình Revit (mm).</summary>
        public static GasRawData LoadFromCadLink(Document doc, ImportInstance cadLink, bool forceRefresh)
        {
            GasRawData empty = new GasRawData();
            string dwg = CadDwgExtractor.GetDwgFilePath(doc, cadLink);
            if (string.IsNullOrEmpty(dwg) || !File.Exists(dwg)) { empty.Status = "Không tìm thấy file DWG gốc của CAD Link trên ổ đĩa."; return empty; }
            string cache = GetGasCachePath(dwg);
            string status = "Dùng dữ liệu đã đọc";
            if (forceRefresh || !File.Exists(cache) || new FileInfo(cache).Length == 0)
            {
                string acc = CadDwgExtractor.FindAcCoreConsolePath();
                if (string.IsNullOrEmpty(acc)) { empty.Status = "Không tìm thấy AutoCAD (accoreconsole.exe) để đọc DWG."; return empty; }
                status = RunGasExtraction(acc, dwg, cache);
            }
            if (!File.Exists(cache) || new FileInfo(cache).Length == 0) { empty.Status = status; return empty; }

            GasRawData raw = ParseGasCache(cache);
            Autodesk.Revit.DB.Transform xf = CadDwgExtractor.GetSymbolToRevitTransform(cadLink);
            double u = CadDwgExtractor.ResolveCadUnitToMmFactor(cadLink, raw.InsUnits, raw.HasExt, raw.MinX, raw.MinY, raw.MaxX, raw.MaxY);
            XYZ off = CadDwgExtractor.ComputeSymbolOffsetFeet(cadLink, raw.HasExt, raw.MinX * u, raw.MinY * u, raw.MaxX * u, raw.MaxY * u);
            GasRawData mm = Transform(raw,
                p => { XYZ w = xf.OfPoint(new XYZ(p.X * u / FT, p.Y * u / FT, 0) + off); return new GasP(w.X * FT, w.Y * FT); },
                r => { XYZ v = xf.OfVector(new XYZ(Math.Cos(r), Math.Sin(r), 0)); return Math.Atan2(v.Y, v.X); },
                u);
            mm.Status = status + " (" + Path.GetFileName(dwg) + ")";
            return mm;
        }
    }
}
