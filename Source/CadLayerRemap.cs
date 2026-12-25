using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HDTool
{
    /// <summary>Hệ thống chứa một đối tượng Revit: khóa dòng (CadExportMepService.KeyOf) và ID nhóm đối tượng (Category).</summary>
    public struct CadOwner { public string Key; public long Cat; }

    /// <summary>Kết quả đổi layer một file DWG.</summary>
    public class CadRemapResult
    {
        public bool Ok, NoAutoCad;
        public string Message = "", File = "";
        /// <summary>Số đối tượng đã về layer đích, theo thứ tự dòng của bảng quy đổi.</summary>
        public int[] Count = new int[0];
        /// <summary>Các layer còn lại trong file (ghi nhật ký để dò khi có hệ thống không nhận ra).</summary>
        public readonly List<string> Left = new List<string>();
    }

    /// <summary>Đổi layer của file DWG vừa xuất theo bảng quy đổi, chạy bằng accoreconsole của AutoCAD (V194, viết lại phần nhận hệ thống).
    /// Nhận theo ID đối tượng trước (Revit ghi ID vào XDATA "REVIT" của từng nét, ID nào thuộc hệ thống nào do Revit trả lời). Nét không có trong danh sách ID (file link) thì nhận theo tên layer.
    /// Nét nằm trong block của phụ kiện đưa về layer 0, ByLayer: màu ăn theo layer của phụ kiện, nên một block dùng chung nhiều hệ thống vẫn đúng màu.
    /// Luật theo tên layer: tên hệ thống đầy đủ trước, rồi loại hệ thống, rồi chữ chỉ riêng hệ thống đó mới có. Chữ dùng chung ("gió", "Air", "cấp") không được dùng để nhận,
    /// nếu không mọi hệ thống sẽ dồn về một layer. Dòng bỏ tích vẫn tham gia nhận (để không bị hệ thống khác lấy mất) nhưng giữ layer cũ.</summary>
    public static class CadLayerRemap
    {
        public static readonly string[] Linetypes = { "Continuous", "CENTER", "DASHED", "HIDDEN", "PHANTOM", "DOT" };
        private static readonly string[] Common = { "PIPE", "PIPES", "DUCT", "DUCTS", "ỐNG", "ONG", "HỆ", "HE", "THỐNG", "THONG", "LOẠI", "LOAI", "SYSTEM", "HVAC", "MECH", "PLUMB", "AND", "THE", "CHO" };

        private static readonly string[] Sep = { "`-", "_", " " };

        private static bool Valid(CadLayerMappingItem m) { return m != null && m.IsEnabled && !string.IsNullOrEmpty(m.TargetCadLayerName); }
        private static string Target(CadLayerMappingItem m) { return m.TargetCadLayerName.Trim().ToUpperInvariant(); }

        /// <summary>Luật nhận layer: { mẫu wcmatch, số dòng trong bảng }, xếp theo thứ tự ưu tiên.</summary>
        public static List<KeyValuePair<string, int>> Rules(IList<CadLayerMappingItem> maps)
        {
            List<KeyValuePair<string, int>> rules = new List<KeyValuePair<string, int>>();
            List<KeyValuePair<string, int>> names = new List<KeyValuePair<string, int>>(), cls = new List<KeyValuePair<string, int>>(), words = new List<KeyValuePair<string, int>>();
            Dictionary<string, int> classUse = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), wordUse = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i] == null) continue;
                string c = (maps[i].SystemClassification ?? "").Trim();
                if (c.Length > 2) { int n; classUse.TryGetValue(c, out n); classUse[c] = n + 1; }
                foreach (string w in Words(maps[i].RevitSystemName)) { int n; wordUse.TryGetValue(w, out n); wordUse[w] = n + 1; }
            }
            int ducts = 0, pipes = 0, oneDuct = -1, onePipe = -1;
            for (int i = 0; i < maps.Count; i++)
            {
                CadLayerMappingItem m = maps[i];
                if (m == null) continue;
                if (m.CategoryGroup == MepCategoryGroup.Ducts) { ducts++; oneDuct = i; }
                if (m.CategoryGroup == MepCategoryGroup.Pipes) { pipes++; onePipe = i; }
                string name = (m.RevitSystemName ?? "").Trim();
                if (name.Length < 2 || name == "*") continue;
                names.Add(new KeyValuePair<string, int>(name, i));
                string c = (m.SystemClassification ?? "").Trim();
                if (c.Length > 2 && classUse[c] == 1) cls.Add(new KeyValuePair<string, int>(c, i));
                foreach (string w in Words(name)) if (wordUse[w] == 1) words.Add(new KeyValuePair<string, int>(w, i));
            }
            Comparison<KeyValuePair<string, int>> longest = delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { int k = b.Key.Length.CompareTo(a.Key.Length); return k != 0 ? k : a.Value.CompareTo(b.Value); };
            foreach (List<KeyValuePair<string, int>> l in new List<KeyValuePair<string, int>>[] { names, cls, words })
            {
                l.Sort(longest);
                foreach (KeyValuePair<string, int> r in l) rules.Add(new KeyValuePair<string, int>(Pattern(r.Key), r.Value));
            }
            // Chỉ có đúng một hệ thống trong nhóm: mọi layer ống của nhóm là của nó
            if (pipes == 1) rules.Add(new KeyValuePair<string, int>("*PIPE*", onePipe));
            if (ducts == 1) rules.Add(new KeyValuePair<string, int>("*DUCT*,*HVAC*", oneDuct));
            return rules;
        }

        /// <summary>Các chữ trong tên hệ thống dùng được để nhận (từ 3 ký tự, bỏ chữ quá chung).</summary>
        private static List<string> Words(string name)
        {
            List<string> l = new List<string>();
            foreach (string p in (name ?? "").ToUpperInvariant().Split(new char[] { ' ', '_', '-', '(', ')', '[', ']', '.', ',', '/', '\\', ':', '&', '+' }, StringSplitOptions.RemoveEmptyEntries))
                if (p.Length > 2 && Array.IndexOf(Common, p) < 0 && !l.Contains(p)) l.Add(p);
            return l;
        }

        /// <summary>Mẫu wcmatch: có dấu và không dấu, hoa và nguyên bản; chữ ngắn phải đứng riêng.</summary>
        private static string Pattern(string text)
        {
            List<string> v = new List<string>();
            string plain = SheetExportCadPdfService.RemoveDiacritics(text);
            foreach (string s in new string[] { text.ToUpperInvariant(), text, plain.ToUpperInvariant(), Clean(text).ToUpperInvariant(), Clean(text) })
            {
                if (s.Length == 0) continue;
                string p = Esc(s);
                if (text.Length > 3) p = "*" + p + "*";
                else
                {
                    string q = p;
                    foreach (string a in Sep) { q += ",*" + a + p + "," + p + a + "*"; foreach (string b in Sep) q += ",*" + a + p + b + "*"; }
                    p = q;
                }
                if (!v.Contains(p)) v.Add(p);
            }
            return string.Join(",", v.ToArray());
        }

        private static string Esc(string s) { StringBuilder e = new StringBuilder(); foreach (char c in s) { if ("#@.*?~[]-,`".IndexOf(c) >= 0) e.Append('`'); e.Append(c); } return e.ToString(); }

        /// <summary>Tên layer không nhận các ký tự này, Revit đổi thành gạch dưới.</summary>
        private static string Clean(string s) { foreach (char c in "<>/\\\":;?*|=,`") s = s.Replace(c, '_'); return s; }

        /// <summary>Chuỗi AutoLISP, chữ ngoài ASCII ghi dạng \U+XXXX để không phụ thuộc bảng mã của file lệnh.</summary>
        private static string Lisp(string s)
        {
            StringBuilder b = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c > 126 || c < 32) b.Append("\\U+").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        /// <summary>File lệnh cho accoreconsole. Báo cáo ghi ra reportPath: "T|dòng|số đối tượng" và "L|số đối tượng|tên layer".</summary>
        /// <param name="version">Phiên bản DWG lưu ra (2010, 2013, 2018). Phải ghi rõ: QSAVE của AutoCAD đời mới tự nâng file lên 2018.</param>
        public static string Script(IList<CadLayerMappingItem> maps, string reportPath, string version, string savePath, string ownerPath)
        {
            StringBuilder s = new StringBuilder();
            s.AppendLine("FILEDIA 0");
            s.AppendLine("CMDECHO 0");
            // Kiểu nét chưa có trong file thì nạp trước, không thì layer vẫn là nét liền
            List<string> lts = new List<string>();
            foreach (CadLayerMappingItem m in maps)
                if (Valid(m) && !string.IsNullOrEmpty(m.Linetype) && !m.Linetype.Equals("Continuous", StringComparison.OrdinalIgnoreCase) && !lts.Contains(m.Linetype.ToUpperInvariant())) lts.Add(m.Linetype.ToUpperInvariant());
            foreach (string t in lts) s.AppendLine("(if (not (tblsearch \"LTYPE\" " + Lisp(t) + ")) (command \"_.-LINETYPE\" \"_Load\" " + Lisp(t) + " \"acadiso.lin\" \"\"))");
            s.AppendLine("(defun hd-layer (n c lt / d)");
            s.AppendLine("  (if (not (tblsearch \"LTYPE\" lt)) (setq lt \"Continuous\"))");
            s.AppendLine("  (if (tblsearch \"LAYER\" n)");
            s.AppendLine("    (progn (setq d (entget (tblobjname \"LAYER\" n)))");
            s.AppendLine("      (setq d (subst (cons 62 c) (assoc 62 d) d) d (subst (cons 6 lt) (assoc 6 d) d))");
            s.AppendLine("      (if (assoc 420 d) (setq d (vl-remove (assoc 420 d) d)))");
            s.AppendLine("      (entmod d))");
            s.AppendLine("    (entmake (list (cons 0 \"LAYER\") (cons 100 \"AcDbSymbolTableRecord\") (cons 100 \"AcDbLayerTableRecord\") (cons 2 n) (cons 70 0) (cons 62 c) (cons 6 lt)))))");
            // Một layer chỉ có một màu: dòng đầu tiên quyết định, như trong bảng
            List<string> targets = new List<string>();
            s.AppendLine("(setq hdtg nil hdrl nil)");
            for (int i = 0; i < maps.Count; i++)
            {
                if (!Valid(maps[i]) || targets.Contains(Target(maps[i]))) continue;
                targets.Add(Target(maps[i]));
                int c = maps[i].ColorNumber > 0 && maps[i].ColorNumber <= 255 ? maps[i].ColorNumber : 7;
                s.AppendLine("(hd-layer " + Lisp(Target(maps[i])) + " " + c + " " + Lisp(string.IsNullOrEmpty(maps[i].Linetype) ? "Continuous" : maps[i].Linetype) + ")");
                s.AppendLine("(setq hdtg (cons (list " + Lisp(Target(maps[i])) + " " + i + ") hdtg))");
            }
            // Khung nhìn có tô màu riêng (View Filter) thì Revit thêm đuôi -1, -2 vào tên layer
            foreach (string t in targets) s.AppendLine("(setq hdrl (cons (list " + Lisp(Esc(t) + "`-#," + Esc(t) + "`-##") + " " + Lisp(t) + " " + IndexOf(maps, t) + ") hdrl))");
            // Dòng i: HDTi = layer đích (nil nếu bỏ tích), HDRi = số nét nhận theo ID, HDLi = kiểu nét; hdcu = các dòng tự thêm
            s.AppendLine("(setq hdcu nil hdn " + maps.Count + ")");
            for (int i = 0; i < maps.Count; i++)
            {
                s.AppendLine("(setq HDR" + i + " 0 HDT" + i + " " + (Valid(maps[i]) ? Lisp(Target(maps[i])) : "nil") + " HDL" + i + " " + Lisp(maps[i] == null || string.IsNullOrEmpty(maps[i].Linetype) ? "Continuous" : maps[i].Linetype) + ")");
                if (maps[i] != null && CadExportMepService.IsCustom(maps[i])) s.AppendLine("(setq hdcu (cons " + i + " hdcu))");
            }
            if (ownerPath != null) s.AppendLine("(if (setq f (open " + Lisp(ownerPath.Replace('\\', '/')) + " \"r\")) (progn (while (setq l (read-line f)) (setq l (read (strcat \"(\" l \")\"))) (set (car l) (cdr l))) (close f)))");
            foreach (KeyValuePair<string, int> r in Rules(maps))
                s.AppendLine("(setq hdrl (cons (list " + Lisp(r.Key) + " " + (Valid(maps[r.Value]) ? Lisp(Target(maps[r.Value])) : "nil") + " " + r.Value + ") hdrl))");
            s.AppendLine("(setq hdrl (reverse hdrl) hdmap nil k 0 td (tblnext \"LAYER\" T))");
            // Mỗi layer trong file: (tên, layer đích hoặc nil, dòng trong bảng hoặc nil, biến đếm)
            s.AppendLine("(while td");
            s.AppendLine("  (setq n (cdr (assoc 2 td)) u (strcase n) hit nil sy (read (strcat \"HDC\" (itoa k))) k (1+ k))");
            s.AppendLine("  (set sy 0)");
            s.AppendLine("  (foreach x hdtg (if (= (strcase (car x)) u) (setq hit (list nil (car x) (cadr x)))))");
            s.AppendLine("  (if (not hit) (foreach x hdrl (if (and (not hit) (or (wcmatch n (car x)) (wcmatch u (car x)))) (setq hit x))))");
            s.AppendLine("  (setq hdmap (cons (list n (cadr hit) (caddr hit) sy (cdr (assoc 6 td))) hdmap))");
            s.AppendLine("  (setq td (tblnext \"LAYER\")))");
            // Dòng chứa đối tượng, theo ID ghi trong XDATA (1070 1 = ID, 1070 2 = nhóm đối tượng); không khớp nhóm thì coi như không biết
            s.AppendLine("(defun hd-own (d / x i c o)");
            s.AppendLine("  (setq x (cdadr (assoc -3 d)))");
            s.AppendLine("  (while x (cond ((equal (car x) '(1070 . 1)) (setq i (cdr (cadr x)))) ((equal (car x) '(1070 . 2)) (setq c (cdr (cadr x))))) (setq x (cdr x)))");
            s.AppendLine("  (if (and i c (< 0 (atoi i)) (setq o (eval (read (strcat \"HDI\" i)))) (= (cadr o) (atoi c))) (car o) (if (and c (< 0 (atoi c))) -1)))"); // -1 = bản CAD link: nhóm của nó là ID dương
            // Quyết định cho một nét: (layer đích, dòng, nhận theo ID, dòng trong hdmap). Dòng người dùng tự thêm thắng ID.
            s.AppendLine("(defun hd-dec (d / m o)");
            s.AppendLine("  (setq m (assoc (cdr (assoc 8 d)) hdmap) o (if (member (caddr m) hdcu) nil (hd-own d)))");
            s.AppendLine("  (cond ((= o -1) nil) (o (list (eval (read (strcat \"HDT\" (itoa o)))) o T m)) (T (list (cadr m) (caddr m) nil m))))");
            s.AppendLine("(defun hd-mod (d la lt / a)");
            s.AppendLine("  (setq a (assoc 8 d))");
            s.AppendLine("  (if (and lt (not (assoc 6 d)) (/= \"CONTINUOUS\" (strcase lt))) (setq d (append (reverse (cdr (member a (reverse d)))) (list (cons 8 la) (cons 6 lt)) (cdr (member a d)))) (setq d (subst (cons 8 la) a d)))");
            s.AppendLine("  (if (assoc 62 d) (setq d (subst (cons 62 256) (assoc 62 d) d)))");
            s.AppendLine("  (if (assoc 420 d) (setq d (vl-remove (assoc 420 d) d)))");
            s.AppendLine("  (entmod d))");
            s.AppendLine("(defun hd-one (e / d r m y)");
            s.AppendLine("  (setq d (entget e '(\"REVIT\")) r (hd-dec d) m (cadddr r))");
            s.AppendLine("  (if (setq y (if (caddr r) (read (strcat \"HDR\" (itoa (cadr r)))) (cadddr m))) (set y (1+ (eval y))))");
            // Nét mới nhận được nhờ ID mà layer cũ là nét đứt, nét tâm thì giữ kiểu nét đó
            s.AppendLine("  (if (car r) (hd-mod d (car r) (if (and (caddr r) (/= (cadr r) (caddr m)) (= \"CONTINUOUS\" (strcase (eval (read (strcat \"HDL\" (itoa (cadr r)))))))) (nth 4 m)))))");
            // Block của đối tượng đã đổi layer: nét bên trong (kể cả block lồng) ăn theo layer của block. Bản CAD link và Xref thì không đụng.
            s.AppendLine("(defun hd-mark (n / b e d)");
            s.AppendLine("  (if (and (not (member n hdfl)) (setq b (tblsearch \"BLOCK\" n)) (= 0 (logand 4 (cdr (assoc 70 b)))))");
            s.AppendLine("    (progn (setq hdfl (cons n hdfl) e (cdr (assoc -2 b)))");
            s.AppendLine("      (while e (setq d (entget e)) (if (= \"INSERT\" (cdr (assoc 0 d))) (hd-mark (cdr (assoc 2 d)))) (setq e (entnext e))))))");
            s.AppendLine("(defun hd-seed (e / d r)");
            s.AppendLine("  (if (= \"INSERT\" (cdr (assoc 0 (entget e)))) (progn");
            s.AppendLine("    (setq d (entget e '(\"REVIT\")) r (hd-dec d))");
            s.AppendLine("    (if (and (car r) (or (caddr r) (not (wcmatch (strcase (cdr (assoc 8 d))) \"*_DWG*,*`.DWG*,*_DXF*\")))) (hd-mark (cdr (assoc 2 d)))))))");
            s.AppendLine("(defun hd-in (e / d l)");
            s.AppendLine("  (setq d (entget e) l (cdr (assoc 8 d)))");
            s.AppendLine("  (if (not (wcmatch (strcase l) \"DEFPOINTS*\")) (hd-mod d \"0\" (nth 4 (assoc l hdmap)))))");
            s.AppendLine("(setq bl nil hdfl nil td (tblnext \"BLOCK\" T))");
            s.AppendLine("(while td (if (= 0 (logand 4 (cdr (assoc 70 td)))) (setq bl (cons (cons (cdr (assoc 2 td)) (cdr (assoc -2 td))) bl))) (setq td (tblnext \"BLOCK\")))");
            s.AppendLine("(setq e (entnext))");
            s.AppendLine("(while e (hd-seed e) (setq e (entnext e)))");
            s.AppendLine("(foreach b bl (setq e (cdr b)) (while e (hd-seed e) (setq e (entnext e))))");
            s.AppendLine("(setq e (entnext))");
            s.AppendLine("(while e (hd-one e) (setq e (entnext e)))");
            s.AppendLine("(foreach b bl (setq e (cdr b) k (member (car b) hdfl)) (while e (if k (hd-in e) (hd-one e)) (setq e (entnext e))))");
            s.AppendLine("(setq f (open " + Lisp(reportPath.Replace('\\', '/')) + " \"w\"))");
            s.AppendLine("(foreach m hdmap (if (caddr m) (write-line (strcat \"T|\" (itoa (caddr m)) \"|\" (itoa (eval (cadddr m)))) f)) (if (and (not (cadr m)) (< 0 (eval (cadddr m)))) (write-line (strcat \"L|\" (itoa (eval (cadddr m))) \"|\" (car m)) f)))");
            s.AppendLine("(setq k 0)(while (< k hdn) (write-line (strcat \"T|\" (itoa k) \"|\" (itoa (eval (read (strcat \"HDR\" (itoa k)))))) f) (setq k (1+ k)))");
            s.AppendLine("(write-line \"XONG\" f)");
            s.AppendLine("(close f)");
            s.AppendLine("_.SAVEAS " + version + " \"" + savePath.Replace('\\', '/') + "\"");
            s.AppendLine("_.QUIT");
            return s.ToString();
        }

        private static int IndexOf(IList<CadLayerMappingItem> maps, string target) { for (int i = 0; i < maps.Count; i++) if (Valid(maps[i]) && Target(maps[i]) == target) return i; return 0; }

        /// <summary>File dữ liệu cho AutoLISP, mỗi dòng "HDI(ID) dòng nhóm". Hệ thống không có trong bảng thì bỏ qua.</summary>
        public static string OwnerLines(IList<CadLayerMappingItem> maps, IDictionary<long, CadOwner> owners)
        {
            Dictionary<string, int> row = new Dictionary<string, int>();
            for (int i = 0; i < maps.Count; i++) if (maps[i] != null && !CadExportMepService.IsCustom(maps[i]) && !row.ContainsKey(CadExportMepService.KeyOf(maps[i]))) row[CadExportMepService.KeyOf(maps[i])] = i;
            StringBuilder b = new StringBuilder(); int n;
            if (owners != null) foreach (KeyValuePair<long, CadOwner> o in owners) if (o.Value.Key != null && row.TryGetValue(o.Value.Key, out n)) b.Append("HDI").Append(o.Key).Append(' ').Append(n).Append(' ').Append(o.Value.Cat).Append("\r\n");
            return b.ToString();
        }

        private static string VersionOf(string dwg)
        {
            byte[] b = new byte[6];
            using (FileStream f = File.OpenRead(dwg)) f.Read(b, 0, 6);
            string v = Encoding.ASCII.GetString(b);
            return v == "AC1024" ? "2010" : v == "AC1027" ? "2013" : v == "AC1021" ? "2007" : "2018";
        }

        /// <summary>Đổi layer nhiều file, 3 file một lúc (mỗi file AutoCAD chạy khoảng 5 đến 15 giây). Không đụng Revit nên chạy được ở luồng phụ.</summary>
        public static List<CadRemapResult> RunAll(IList<string> files, IList<CadLayerMappingItem> maps, IDictionary<long, CadOwner> owners, Action<int> done)
        {
            CadRemapResult[] r = new CadRemapResult[files.Count];
            int n = 0;
            ParallelOptions o = new ParallelOptions();
            o.MaxDegreeOfParallelism = 3;
            Parallel.For(0, files.Count, o, delegate(int i)
            {
                r[i] = Run(files[i], maps, owners);
                int k = Interlocked.Increment(ref n);
                if (done != null) done(k);
            });
            return new List<CadRemapResult>(r);
        }

        public static CadRemapResult Run(string dwg, IList<CadLayerMappingItem> maps, IDictionary<long, CadOwner> owners)
        {
            CadRemapResult r = new CadRemapResult();
            r.File = dwg;
            if (string.IsNullOrEmpty(dwg) || !File.Exists(dwg)) { r.Message = "File DWG không tồn tại: " + dwg; return r; }
            r.Count = new int[maps == null ? 0 : maps.Count];
            bool any = false;
            if (maps != null) foreach (CadLayerMappingItem m in maps) if (Valid(m)) any = true;
            if (!any) { r.Ok = true; return r; }
            string exe = SheetExportCadPdfService.FindAutoCadCoreConsole();
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) { r.NoAutoCad = true; r.Message = "Không tìm thấy AutoCAD (accoreconsole.exe), layer giữ như Revit."; return r; }

            string dir = Path.GetTempPath(), id = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tmp = Path.Combine(dir, "hd_export_" + id + ".dwg"), scr = Path.Combine(dir, "hd_remap_" + id + ".scr"), rep = Path.Combine(dir, "hd_remap_" + id + ".txt"), done = Path.Combine(dir, "hd_done_" + id + ".dwg"), own = Path.Combine(dir, "hd_owner_" + id + ".txt");
            try
            {
                File.Copy(dwg, tmp, true); // đường dẫn tạm: tránh tên tiếng Việt và file đang mở
                File.WriteAllText(own, OwnerLines(maps, owners), Encoding.ASCII);
                File.WriteAllText(scr, Script(maps, rep, VersionOf(tmp), done, own), Encoding.ASCII);
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = "/i \"" + tmp + "\" /s \"" + scr + "\" /l en-US";
                psi.WorkingDirectory = dir;
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardInput = psi.RedirectStandardOutput = psi.RedirectStandardError = true;
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate { }; p.ErrorDataReceived += delegate { };
                    p.Start();
                    p.StandardInput.Close();
                    p.BeginOutputReadLine(); p.BeginErrorReadLine(); // đọc ngầm: AutoCAD treo thì hết giờ vẫn thoát được
                    if (!p.WaitForExit(180000)) { try { p.Kill(); } catch { } r.Message = "AutoCAD xử lý quá 3 phút nên đã dừng."; return r; }
                }
                string[] lines = File.Exists(rep) ? File.ReadAllLines(rep, Encoding.GetEncoding(28591)) : new string[0];
                if (lines.Length == 0 || lines[lines.Length - 1] != "XONG" || !File.Exists(done)) { r.Message = "AutoCAD không chạy hết phần đổi layer."; return r; }
                foreach (string l in lines)
                {
                    string[] v = l.Split(new char[] { '|' }, 3);
                    int i, n;
                    if (v.Length < 3) continue;
                    if (v[0] == "T" && int.TryParse(v[1], out i) && int.TryParse(v[2], out n) && i >= 0 && i < r.Count.Length) r.Count[i] += n;
                    if (v[0] == "L") r.Left.Add(v[2] + " (" + v[1] + ")");
                }
                string err = null;
                for (int k = 0; k < 5; k++)
                {
                    try { File.Copy(done, dwg, true); err = null; break; }
                    catch (IOException ex) { err = ex.Message; Thread.Sleep(300); }
                }
                if (err != null)
                {
                    r.File = Path.Combine(Path.GetDirectoryName(dwg), Path.GetFileNameWithoutExtension(dwg) + "_REMAP.dwg");
                    File.Copy(done, r.File, true);
                    r.Message = "File gốc đang mở trong AutoCAD, bản đã đổi layer lưu ở " + Path.GetFileName(r.File);
                }
                r.Ok = true;
            }
            catch (Exception ex) { r.Message = "Lỗi đổi layer: " + ex.Message; }
            finally { foreach (string f in new string[] { tmp, scr, rep, done, own }) try { if (File.Exists(f)) File.Delete(f); } catch { } }
            return r;
        }
    }
}
