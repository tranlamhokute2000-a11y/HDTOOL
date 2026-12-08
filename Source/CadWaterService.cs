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
    // DỰNG ỐNG CẤP NƯỚC TỪ CAD - ĐỌC DWG (không cần Revit để chạy thử)
    // Đơn vị nội bộ: mm, toạ độ mô hình Revit (XY). Nét đơn = tim ống.
    // =====================================================================

    public class WaterRawLine { public string Layer = ""; public GasP A, B; }
    public class WaterRawPoly { public string Layer = ""; public List<GasP> Pts = new List<GasP>(); public bool Closed; }

    /// <summary>Chữ: khung dòng chứa size. Ins = góc trái chân chữ, V = hướng chữ, U = hướng lên, H = cao, W = dài ước.</summary>
    public class WaterRawText
    {
        public string Layer = ""; public string Content = ""; public string Line = "";
        public GasP Ins, V = new GasP(1, 0), U = new GasP(0, 1);
        public double H, W;
        public bool FromMLeader;
        public List<GasP> Arrows = new List<GasP>();
        public GasP Center { get { return Ins + V * (W / 2) + U * (H / 2); } }
    }

    public class WaterRawLeader { public string Layer = ""; public List<GasP> Pts = new List<GasP>(); }

    public class WaterRawCircle { public string Layer = ""; public GasP C; public double R; }

    public class WaterRawBlock
    {
        public string Layer = ""; public string Name = "";
        public GasP Center, Min, Max;
    }

    public class WaterRawData
    {
        public int InsUnits = 4;
        public bool HasExt;
        public double MinX, MinY, MaxX, MaxY;
        public List<string> Layers = new List<string>();
        public List<WaterRawLine> Lines = new List<WaterRawLine>();
        public List<WaterRawPoly> Polys = new List<WaterRawPoly>();
        public List<WaterRawText> Texts = new List<WaterRawText>();
        public List<WaterRawLeader> Leaders = new List<WaterRawLeader>();
        public List<WaterRawBlock> Blocks = new List<WaterRawBlock>();
        public List<WaterRawCircle> Circles = new List<WaterRawCircle>();
        public string Status = "";
    }

    public static partial class CadWaterService
    {
        public const double FT = 304.8;

        // ============================ SIZE ============================
        private static readonly Regex SizeRx = new Regex(@"(?:^|[\s;:,(\[=\-_])(DN|D|Ø|Φ|ø|∅|⌀)\s*(\d{2,3})(?!\d)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>"d20-1.2m" -> d20 (PPR, đường kính ngoài); "DN25" -> DN25 (thép, size danh định). Không có -> null.</summary>
        public static string ParseSize(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Match m = SizeRx.Match(text);
            if (!m.Success) return null;
            int n = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (n < 10 || n > 400) return null;
            bool dn = m.Groups[1].Value.ToUpperInvariant() == "DN";
            return (dn ? "DN" : "d") + n;
        }

        public static bool IsDn(string key) { return !string.IsNullOrEmpty(key) && key.StartsWith("DN"); }

        public static int SizeNum(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            int n; int.TryParse(Regex.Replace(key, @"\D", ""), out n); return n;
        }

        /// <summary>Bỏ dấu tiếng Việt, chữ thường: "Vòi máy giặt" -> "voi may giat".</summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string n = s.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder();
            foreach (char c in n)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c == 'đ' || c == 'Đ' ? 'd' : c);
            }
            return sb.ToString().ToLowerInvariant();
        }

        public static bool IsReducerBlock(string name)
        {
            string f = Fold(name);
            return Regex.IsMatch(f, @"con[\s_\-]*(thu|giam)|reduc|^con$|[\s_\-]con[\s_\-]");
        }

        public static bool IsValveBlock(string name)
        {
            if (IsReducerBlock(name)) return false;
            string f = Fold(name);
            return Regex.IsMatch(f, @"(^|[^a-z])van([^a-z]|$)|valve|^van");
        }

        // ============================ ĐỌC DWG ============================
        public static string GetWaterCachePath(string dwgPath)
        {
            string folder = CadDwgExtractor.GetAsciiSafeWorkFolder();
            FileInfo fi = new FileInfo(dwgPath);
            string key = string.Format("{0}_{1}_{2}_water1", fi.FullName.ToLowerInvariant(), fi.Length, fi.LastWriteTimeUtc.Ticks);
            using (MD5 md5 = MD5.Create())
            {
                byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return Path.Combine(folder, "water_" + sb.ToString() + ".txt");
            }
        }

        // Block: vị trí thật lấy theo hình học trong block (điểm chèn block CAD hay đặt rất xa hình).
        private const string WaterLisp =
@"(setvar ""FILEDIA"" 0)
(setvar ""CMDDIA"" 0)
(setq hw-cache nil)
(defun hw-f (v) (rtos (float v) 2 4))
(defun hw-s (s) (if s (vl-string-translate ""|"" ""!"" (vl-string-translate ""\r\n\t"" ""   "" s)) """"))
(defun hw-pt (p) (strcat (hw-f (car p)) "","" (hw-f (cadr p))))
(defun hw-o (p ed / n) (setq n (cdr (assoc 210 ed))) (if (and n (or (/= (car n) 0.0) (/= (cadr n) 0.0) (< (caddr n) 0.0))) (trans p n 0) p))
(defun hw-geo (bn / be bp e c tp q r pts)
  (if (assoc bn hw-cache) (cdr (assoc bn hw-cache))
    (progn
      (setq be (tblobjname ""BLOCK"" bn))
      (if be
        (progn
          (setq bp (cdr (assoc 10 (entget be))) e (entnext be))
          (while (and e (/= (cdr (assoc 0 (setq c (entget e)))) ""ENDBLK""))
            (setq tp (cdr (assoc 0 c)))
            (cond
              ((= tp ""LINE"") (setq pts (cons (cdr (assoc 10 c)) (cons (cdr (assoc 11 c)) pts))))
              ((= tp ""LWPOLYLINE"") (foreach d c (if (= (car d) 10) (setq pts (cons (cdr d) pts)))))
              ((or (= tp ""CIRCLE"") (= tp ""ARC""))
                (setq q (cdr (assoc 10 c)) r (cdr (assoc 40 c)))
                (setq pts (cons (list (- (car q) r) (- (cadr q) r)) (cons (list (+ (car q) r) (+ (cadr q) r)) pts)))))
            (setq e (entnext e)))
          (setq pts (mapcar '(lambda (q) (list (- (car q) (car bp)) (- (cadr q) (cadr bp)))) pts))))
      (setq hw-cache (cons (cons bn pts) hw-cache))
      pts)))
(defun hw-eff (bn / br x h)
  (setq br (cdr (assoc 330 (entget (tblobjname ""BLOCK"" bn)))))
  (setq x (cdr (assoc -3 (entget br '(""AcDbBlockRepBTag"")))))
  (if (and x (setq h (cdr (assoc 1005 (cdr (car x))))) (setq h (handent h)))
    (cdr (assoc 2 (entget h)))
    bn))
(defun c:HDWATER (/ f ss i e ed tp s a in lay r d c bn en ip sx sy pts x y gx gy x0 y0 x1 y1 w)
  (setq f (open ""__OUT__"" ""w""))
  (if f
    (progn
      (write-line (strcat ""VARS|INSUNITS|"" (itoa (cond ((getvar ""INSUNITS"")) (4)))) f)
      (write-line ""VARS|CIRC|1"" f)
      (if (and (getvar ""EXTMIN"") (getvar ""EXTMAX""))
        (write-line (strcat ""EXT|"" (hw-f (car (getvar ""EXTMIN""))) ""|"" (hw-f (cadr (getvar ""EXTMIN""))) ""|"" (hw-f (car (getvar ""EXTMAX""))) ""|"" (hw-f (cadr (getvar ""EXTMAX"")))) f))
      (setq r (tblnext ""LAYER"" T))
      (while r (write-line (strcat ""Y|"" (hw-s (cdr (assoc 2 r)))) f) (setq r (tblnext ""LAYER"")))
      (if (setq ss (ssget ""X"" '((0 . ""LINE,LWPOLYLINE,ARC,CIRCLE,TEXT,MTEXT,MULTILEADER,LEADER,INSERT"") (410 . ""Model""))))
        (progn
          (setq i 0)
          (while (< i (sslength ss))
            (setq e (ssname ss i) ed (entget e) tp (cdr (assoc 0 ed)) lay (hw-s (cdr (assoc 8 ed))))
            (cond
              ((= tp ""LINE"")
                (write-line (strcat ""L|"" lay ""|"" (hw-pt (cdr (assoc 10 ed))) ""|"" (hw-pt (cdr (assoc 11 ed)))) f))
              ((= tp ""LWPOLYLINE"")
                (setq s """")
                (foreach d ed (if (= (car d) 10) (setq s (strcat s (hw-pt (hw-o (list (cadr d) (caddr d) 0.0) ed)) "";""))))
                (write-line (strcat ""P|"" lay ""|"" (itoa (logand (cdr (assoc 70 ed)) 1)) ""|"" s) f))
              ((= tp ""ARC"")
                (setq c (cdr (assoc 10 ed)) d (cdr (assoc 40 ed)))
                (write-line (strcat ""P|"" lay ""|0|""
                  (hw-pt (hw-o (polar c (cdr (assoc 50 ed)) d) ed)) "";""
                  (hw-pt (hw-o (polar c (cdr (assoc 51 ed)) d) ed)) "";"") f))
              ((= tp ""CIRCLE"")
                (write-line (strcat ""C|"" lay ""|"" (hw-pt (hw-o (cdr (assoc 10 ed)) ed)) ""|"" (hw-f (cdr (assoc 40 ed)))) f))
              ((= tp ""TEXT"")
                (write-line (strcat ""T|"" lay ""|"" (hw-pt (hw-o (cdr (assoc 10 ed)) ed)) ""|"" (hw-f (cdr (assoc 40 ed))) ""|"" (hw-f (cond ((cdr (assoc 50 ed))) (0.0))) ""|0|"" (hw-s (cdr (assoc 1 ed)))) f))
              ((= tp ""MTEXT"")
                (setq s """")
                (foreach d ed (if (= (car d) 3) (setq s (strcat s (cdr d)))))
                (setq s (strcat s (cond ((cdr (assoc 1 ed))) (""""))))
                (write-line (strcat ""T|"" lay ""|"" (hw-pt (cdr (assoc 10 ed))) ""|"" (hw-f (cdr (assoc 40 ed))) ""|""
                  (hw-f (if (assoc 11 ed) (angle '(0.0 0.0) (cdr (assoc 11 ed))) (cond ((cdr (assoc 50 ed))) (0.0)))) ""|""
                  (itoa (cond ((cdr (assoc 71 ed))) (1))) ""|"" (hw-s s)) f))
              ((= tp ""MULTILEADER"")
                (setq s """" a """" in nil)
                (foreach d ed
                  (cond
                    ((and (= (car d) 304) (= (cdr d) ""LEADER_LINE{"")) (setq in T))
                    ((and (= (car d) 304) (= s """")) (setq s (cdr d)))
                    ((and in (= (car d) 10)) (setq a (strcat a (hw-pt (cdr d)) "";"") in nil))))
                (if (/= s """") (write-line (strcat ""M|"" lay ""|"" (hw-s s) ""|"" a) f)))
              ((= tp ""LEADER"")
                (setq s """")
                (foreach d ed (if (= (car d) 10) (setq s (strcat s (hw-pt (cdr d)) "";""))))
                (write-line (strcat ""D|"" lay ""|"" s) f))
              ((= tp ""INSERT"")
                (setq bn (cdr (assoc 2 ed)) en bn)
                (if (= (substr bn 1 1) ""*"") (progn (setq w (vl-catch-all-apply 'hw-eff (list bn))) (if (not (vl-catch-all-error-p w)) (setq en w))))
                (setq ip (cdr (assoc 10 ed)) sx (cond ((cdr (assoc 41 ed))) (1.0)) sy (cond ((cdr (assoc 42 ed))) (1.0)) r (cond ((cdr (assoc 50 ed))) (0.0)))
                (setq pts (hw-geo bn) x0 nil)
                (foreach q pts
                  (setq gx (* (car q) sx) gy (* (cadr q) sy))
                  (setq q (hw-o (list (+ (car ip) (- (* gx (cos r)) (* gy (sin r)))) (+ (cadr ip) (+ (* gx (sin r)) (* gy (cos r)))) 0.0) ed))
                  (setq x (car q) y (cadr q))
                  (if x0 (setq x0 (min x0 x) y0 (min y0 y) x1 (max x1 x) y1 (max y1 y)) (setq x0 x y0 y x1 x y1 y)))
                (if (not x0) (progn (setq q (hw-o ip ed)) (setq x0 (car q) y0 (cadr q) x1 (car q) y1 (cadr q))))
                (write-line (strcat ""B|"" lay ""|"" (hw-s en) ""|"" (hw-f x0) "","" (hw-f y0) ""|"" (hw-f x1) "","" (hw-f y1)) f))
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
(c:HDWATER)
_.QUIT
_Y
";

        /// <summary>Chạy accoreconsole đọc nét / chữ / leader / block của DWG ra file cache (đơn vị bản vẽ).</summary>
        public static string RunWaterExtraction(string accoreExe, string dwgPath, string cacheFile)
        {
            string work = CadDwgExtractor.GetAsciiSafeWorkFolder();
            string uid = Guid.NewGuid().ToString("N");
            string tempDwg = Path.Combine(work, "hdwater_src_" + uid + ".dwg");
            string scr = Path.Combine(work, "hdwater_" + uid + ".scr");
            string tmpOut = Path.Combine(work, "hdwater_out_" + uid + ".tmp");
            try
            {
                File.Copy(dwgPath, tempDwg, true);
                File.WriteAllText(scr, WaterLisp.Replace("__OUT__", tmpOut.Replace('\\', '/')), Encoding.ASCII);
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
            }
        }

        private static double Num(string s)
        {
            double v;
            double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
            return v;
        }

        private static GasP Pt(string s)
        {
            string[] a = s.Split(',');
            if (a.Length < 2) return new GasP(0, 0);
            return new GasP(Num(a[0]), Num(a[1]));
        }

        private static List<GasP> Pts(string s)
        {
            List<GasP> r = new List<GasP>();
            foreach (string t in s.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) r.Add(Pt(t));
            return r;
        }

        /// <summary>Đọc file cache (đơn vị bản vẽ). Chữ được quy về khung dòng chứa size / tên thiết bị.</summary>
        public static WaterRawData ParseWaterCache(string file)
        {
            WaterRawData d = new WaterRawData();
            foreach (string line0 in File.ReadAllLines(file, Latin1))
            {
                if (string.IsNullOrEmpty(line0)) continue;
                string line = DecodeCad(line0);
                string[] p = line.Split('|');
                try
                {
                    switch (p[0])
                    {
                        case "VARS": if (p.Length >= 3 && p[1] == "INSUNITS") int.TryParse(p[2], out d.InsUnits); break;
                        case "EXT":
                            if (p.Length >= 5) { d.MinX = Num(p[1]); d.MinY = Num(p[2]); d.MaxX = Num(p[3]); d.MaxY = Num(p[4]); d.HasExt = d.MaxX > d.MinX && d.MaxY > d.MinY; }
                            break;
                        case "Y": if (p.Length >= 2) d.Layers.Add(p[1]); break;
                        case "L":
                            if (p.Length >= 4) { WaterRawLine l = new WaterRawLine(); l.Layer = p[1]; l.A = Pt(p[2]); l.B = Pt(p[3]); d.Lines.Add(l); }
                            break;
                        case "P":
                            if (p.Length >= 4)
                            {
                                WaterRawPoly pl = new WaterRawPoly(); pl.Layer = p[1]; pl.Pts = Pts(p[3]); pl.Closed = p[2] == "1";
                                if (pl.Closed && pl.Pts.Count > 2 && GasP.Dist(pl.Pts[0], pl.Pts[pl.Pts.Count - 1]) < 1e-6) pl.Pts.RemoveAt(pl.Pts.Count - 1);
                                // Polyline hở 2 đỉnh trùng đầu-cuối coi như kín
                                if (!pl.Closed && pl.Pts.Count > 3 && GasP.Dist(pl.Pts[0], pl.Pts[pl.Pts.Count - 1]) < 1) { pl.Closed = true; pl.Pts.RemoveAt(pl.Pts.Count - 1); }
                                if (pl.Pts.Count >= 2) d.Polys.Add(pl);
                            }
                            break;
                        case "T":
                            if (p.Length >= 7) d.Texts.Add(MakeText(p[1], Pt(p[2]), Num(p[3]), Num(p[4]), (int)Num(p[5]), string.Join("|", p, 6, p.Length - 6)));
                            break;
                        case "M":
                            if (p.Length >= 4)
                            {
                                WaterRawText t = new WaterRawText(); t.Layer = p[1]; t.Content = CadGasService.CleanText(p[2]); t.Line = t.Content; t.FromMLeader = true; t.Arrows = Pts(p[3]);
                                if (t.Arrows.Count > 0) t.Ins = t.Arrows[0];
                                d.Texts.Add(t);
                            }
                            break;
                        case "C":
                            if (p.Length >= 4) d.Circles.Add(new WaterRawCircle { Layer = p[1], C = Pt(p[2]), R = Num(p[3]) });
                            break;
                        case "D":
                            if (p.Length >= 3) { WaterRawLeader l = new WaterRawLeader(); l.Layer = p[1]; l.Pts = Pts(p[2]); if (l.Pts.Count >= 2) d.Leaders.Add(l); }
                            break;
                        case "B":
                            if (p.Length >= 5)
                            {
                                WaterRawBlock b = new WaterRawBlock(); b.Layer = p[1]; b.Name = p[2]; b.Min = Pt(p[3]); b.Max = Pt(p[4]);
                                b.Center = new GasP((b.Min.X + b.Max.X) / 2, (b.Min.Y + b.Max.Y) / 2);
                                d.Blocks.Add(b);
                            }
                            break;
                    }
                }
                catch { }
            }
            return d;
        }

        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        // TCVN3 (ABC, font .VnTime) 0xA1..0xFE -> Unicode; '\0' = giữ nguyên
        private const string Tcvn3Map =
            "ĂÂÊÔƠƯĐăâêôơưđ\0" +                 // A1..AF
            "\0\0\0\0\0àảãáạ\0ằẳẵắ\0" +          // B0..BF
            "\0\0\0\0\0\0ặầẩẫấậè\0ẻẽ" +          // C0..CF
            "éẹềểễếệìỉ\0\0\0ĩíịò" +              // D0..DF
            "\0ỏõóọồổỗốộờởỡớợù" +                // E0..EF
            "\0ủũúụừửữứựỳỷỹýỵ";                  // F0..FE

        /// <summary>Chuỗi accoreconsole ghi ra (byte ANSI + \U+XXXX): chữ TCVN3 -> Unicode, còn lại giải theo bảng mã máy.</summary>
        public static string DecodeCad(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            bool high = false, a1bf = false;
            foreach (char c in s) { if (c >= 0x80) { high = true; if (c >= 0xA1 && c <= 0xBF) a1bf = true; } }
            bool esc = s.IndexOf("\\U+", StringComparison.OrdinalIgnoreCase) >= 0;
            string r = s;
            if (high)
            {
                if (!esc && (a1bf || Encoding.Default.CodePage != 1258))
                {
                    StringBuilder sb = new StringBuilder(s.Length);
                    foreach (char c in s)
                    {
                        char m = c >= 0xA1 && c <= 0xFE ? Tcvn3Map[c - 0xA1] : '\0';
                        sb.Append(m != '\0' ? m : c);
                    }
                    r = sb.ToString();
                }
                else r = Encoding.Default.GetString(Latin1.GetBytes(s));
            }
            return Regex.Replace(r, @"\\U\+([0-9A-Fa-f]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        }

        /// <summary>TEXT (attach 0): điểm chèn = góc trái chân chữ. MTEXT (attach 1..9): quy về góc trái chân DÒNG chứa size.</summary>
        private static WaterRawText MakeText(string layer, GasP pos, double h, double rot, int attach, string raw)
        {
            WaterRawText t = new WaterRawText();
            t.Layer = layer; t.H = h > 0 ? h : 100;
            t.Content = CadGasService.CleanText(raw);
            List<string> lines = new List<string>();
            foreach (string ln in raw.Split(new[] { "\\P" }, StringSplitOptions.None)) { string c = CadGasService.CleanText(ln); if (c.Length > 0) lines.Add(c); }
            if (lines.Count == 0) lines.Add(t.Content);
            int k = 0;
            for (int i = 0; i < lines.Count; i++) if (ParseSize(lines[i]) != null) { k = i; break; }
            t.Line = lines[k];
            if (lines.Exists(x => x.Contains(";"))) t.Line = t.Content; // "vòi rửa; d20" có thể xuống dòng
            t.V = new GasP(Math.Cos(rot), Math.Sin(rot));
            t.U = new GasP(-Math.Sin(rot), Math.Cos(rot));
            t.W = Math.Max(1, t.Line.Length) * 0.6 * t.H;
            if (attach <= 0) { t.Ins = pos; return t; }
            double lh = 1.67 * t.H, boxW = lines.Max(x => x.Length) * 0.6 * t.H, totalH = t.H + (lines.Count - 1) * lh;
            int col = (attach - 1) % 3, row = (attach - 1) / 3;
            double left = col == 0 ? 0 : col == 1 ? -boxW / 2 : -boxW;
            double top = row == 0 ? 0 : row == 1 ? totalH / 2 : totalH;
            double lineLeft = left + (boxW - lines[k].Length * 0.6 * t.H) * col / 2.0;
            double baseY = top - t.H - k * lh;
            t.Ins = pos + t.V * lineLeft + t.U * baseY;
            return t;
        }

        /// <summary>Đổi toàn bộ dữ liệu sang mm toạ độ Revit theo phép biến đổi affine f (gồm cả hệ số đơn vị).</summary>
        public static WaterRawData Transform(WaterRawData s, Func<GasP, GasP> f)
        {
            WaterRawData d = new WaterRawData();
            d.InsUnits = s.InsUnits; d.Layers = s.Layers; d.Status = s.Status;
            foreach (WaterRawLine l in s.Lines) d.Lines.Add(new WaterRawLine { Layer = l.Layer, A = f(l.A), B = f(l.B) });
            foreach (WaterRawPoly p in s.Polys) d.Polys.Add(new WaterRawPoly { Layer = p.Layer, Closed = p.Closed, Pts = p.Pts.Select(f).ToList() });
            foreach (WaterRawText t in s.Texts)
            {
                WaterRawText q = new WaterRawText();
                q.Layer = t.Layer; q.Content = t.Content; q.Line = t.Line; q.FromMLeader = t.FromMLeader;
                q.Ins = f(t.Ins);
                GasP v = f(t.Ins + t.V * Math.Max(1, t.W)) - q.Ins, u = f(t.Ins + t.U * Math.Max(1, t.H)) - q.Ins;
                q.W = t.W > 0 ? v.Len : 0; q.H = t.H > 0 ? u.Len : 0;
                q.V = v.Unit; q.U = u.Unit;
                q.Arrows = t.Arrows.Select(f).ToList();
                d.Texts.Add(q);
            }
            foreach (WaterRawCircle c in s.Circles) { GasP q = f(c.C); d.Circles.Add(new WaterRawCircle { Layer = c.Layer, C = q, R = (f(c.C + new GasP(c.R, 0)) - q).Len }); }
            foreach (WaterRawLeader l in s.Leaders) d.Leaders.Add(new WaterRawLeader { Layer = l.Layer, Pts = l.Pts.Select(f).ToList() });
            foreach (WaterRawBlock b in s.Blocks)
            {
                GasP a = f(b.Min), c = f(b.Max), e = f(new GasP(b.Min.X, b.Max.Y)), g = f(new GasP(b.Max.X, b.Min.Y));
                WaterRawBlock q = new WaterRawBlock { Layer = b.Layer, Name = b.Name, Center = f(b.Center) };
                q.Min = new GasP(Math.Min(Math.Min(a.X, c.X), Math.Min(e.X, g.X)), Math.Min(Math.Min(a.Y, c.Y), Math.Min(e.Y, g.Y)));
                q.Max = new GasP(Math.Max(Math.Max(a.X, c.X), Math.Max(e.X, g.X)), Math.Max(Math.Max(a.Y, c.Y), Math.Max(e.Y, g.Y)));
                d.Blocks.Add(q);
            }
            return d;
        }

        /// <summary>Đọc DWG của CAD Link (có cache) và đổi sang toạ độ mô hình Revit (mm).</summary>
        public static WaterRawData LoadFromCadLink(Document doc, ImportInstance cadLink, bool forceRefresh, bool cacheOnly = false)
        {
            WaterRawData empty = new WaterRawData();
            string dwg = CadDwgExtractor.GetDwgFilePath(doc, cadLink);
            if (string.IsNullOrEmpty(dwg) || !File.Exists(dwg)) { empty.Status = "Không tìm thấy file DWG gốc của CAD Link trên ổ đĩa."; return empty; }
            string cache = GetWaterCachePath(dwg);
            string status = "Dùng dữ liệu đã đọc";
            if (cacheOnly && (!File.Exists(cache) || new FileInfo(cache).Length == 0)) { empty.Status = "Chưa đọc DWG"; return empty; }
            bool old = !cacheOnly && File.Exists(cache) && !File.ReadLines(cache).Take(4).Any(l => l.StartsWith("VARS|CIRC"));   // cache cũ chưa có vòng tròn
            if (forceRefresh || old || !File.Exists(cache) || new FileInfo(cache).Length == 0)
            {
                string acc = CadDwgExtractor.FindAcCoreConsolePath();
                if (string.IsNullOrEmpty(acc)) { empty.Status = "Không tìm thấy AutoCAD (accoreconsole.exe) để đọc DWG."; return empty; }
                status = RunWaterExtraction(acc, dwg, cache);
            }
            if (!File.Exists(cache) || new FileInfo(cache).Length == 0) { empty.Status = status; return empty; }

            WaterRawData raw = ParseWaterCache(cache);
            Autodesk.Revit.DB.Transform xf = CadDwgExtractor.GetSymbolToRevitTransform(cadLink);
            double u = CadDwgExtractor.ResolveCadUnitToMmFactor(cadLink, raw.InsUnits, raw.HasExt, raw.MinX, raw.MinY, raw.MaxX, raw.MaxY);
            XYZ off = CadDwgExtractor.ComputeSymbolOffsetFeet(cadLink, raw.HasExt, raw.MinX * u, raw.MinY * u, raw.MaxX * u, raw.MaxY * u);
            WaterRawData mm = Transform(raw, p => { XYZ w = xf.OfPoint(new XYZ(p.X * u / FT, p.Y * u / FT, 0) + off); return new GasP(w.X * FT, w.Y * FT); });
            mm.Status = status + " (" + Path.GetFileName(dwg) + ")";
            return mm;
        }

        public static double UnitToMm(int insUnits) { return CadGasService.UnitToMm(insUnits); }
    }
}
