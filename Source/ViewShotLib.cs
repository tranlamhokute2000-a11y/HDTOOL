using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Autodesk.Revit.DB;

namespace HDTool
{
    /// <summary>1 dự án trong kho ảnh = 1 thư mục con. L: ảnh, mới nhất đứng đầu.</summary>
    public class ViewShotProject { public string Dir = "", Key = "", Name = "", Guid = ""; public List<ViewShot> L; }

    /// <summary>1 dự án đang mở trong Revit.</summary>
    public class ViewShotDoc { public string Name = "", Guid = ""; public Document Doc; public bool Unsaved, Active; }

    /// <summary>
    /// Kho ảnh theo dự án (V200): chụp / render xong là ghi ra đĩa, mở lại vẫn còn.
    /// Mỗi ảnh: "&lt;id&gt;.png", "&lt;id&gt; render.png" và trong ".du-lieu": "&lt;id&gt;.txt" (tên, view, máy ảnh), "&lt;id&gt;.jpg" (ảnh nhỏ).
    /// Danh sách chỉ dùng trên luồng giao diện; ghi file chạy lần lượt trên một luồng riêng.
    /// </summary>
    public static class ViewShotLib
    {
        public const string Unsaved = "Chưa lưu file";
        private const string Data = ".du-lieu";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Dictionary<string, ViewShotProject> All = new Dictionary<string, ViewShotProject>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Báo lỗi ghi / xóa (gọi từ luồng ghi). Saved: vừa ghi xong hết hàng đợi.</summary>
        public static Action<string> Failed; public static Action Saved;
        /// <summary>Đưa file vào Thùng rác. Bộ thử thay bằng hàm khác.</summary>
        public static Action<string[]> Trash = ToRecycleBin;

        public static string Root
        {
            get
            {
                string e = Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR"); if (!string.IsNullOrEmpty(e)) return Path.Combine(e, "KhoAnh");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HDTOOL", "Kho ảnh");
            }
        }

        // =============================== DỰ ÁN ===============================

        /// <summary>Tên + mã dự án. File Workshared lấy theo file Central để mọi bản Local chung một kho.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static ViewShotDoc Who(Document doc)
        {
            ViewShotDoc d = new ViewShotDoc { Doc = doc, Name = doc.Title ?? "" }; string central = "";
            try { if (doc.IsWorkshared) central = ModelPathUtils.ConvertModelPathToUserVisiblePath(doc.GetWorksharingCentralModelPath()) ?? ""; } catch { }
            if (central.Length > 0) d.Name = central.Substring(central.LastIndexOfAny(new char[] { '\\', '/' }) + 1);
            else if (string.IsNullOrEmpty(doc.PathName)) { d.Name = Unsaved; d.Unsaved = true; }
            if (d.Name.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase) || d.Name.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase)) d.Name = d.Name.Substring(0, d.Name.Length - 4);
            if (!d.Unsaved) try { d.Guid = Id(doc); } catch { }
            return d;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string Id(Document doc) { return doc.CreationGUID.ToString("N"); }

        /// <summary>Mọi dự án có trong kho, dự án có ảnh mới nhất đứng đầu.</summary>
        public static List<ViewShotProject> Projects()
        {
            try
            {
                if (Directory.Exists(Root)) foreach (string dir in Directory.GetDirectories(Root))
                {
                    string key = Path.GetFileName(dir); if (All.ContainsKey(key) || !Directory.Exists(Path.Combine(dir, Data))) continue;
                    Dictionary<string, string> m = ReadMap(Path.Combine(dir, Data, "duan.ini"));
                    All[key] = new ViewShotProject { Dir = dir, Key = key, Name = Get(m, "ten", key), Guid = Get(m, "ma", "") };
                }
            }
            catch (Exception ex) { HDToolWeb.Log("Kho ảnh: " + ex.Message); }
            foreach (ViewShotProject p in All.Values) Load(p);
            return All.Values.Where(p => p.L.Count > 0).OrderByDescending(p => p.L[0].Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>Dự án cùng tên và cùng mã. Trùng tên nhưng khác mã là file khác: dùng thư mục "(2)".</summary>
        public static ViewShotProject Find(string name, string guid, bool create)
        {
            Projects();
            ViewShotProject p = All.Values.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) && (x.Guid == guid || x.Guid.Length == 0 || guid.Length == 0));
            if (p != null || !create) return p;
            string b = name; foreach (char c in Path.GetInvalidFileNameChars()) b = b.Replace(c, '-');
            b = b.Trim().TrimEnd('.'); if (b.Length > 80) b = b.Substring(0, 80).Trim(); if (b.Length == 0) b = "Dự án";
            string k = b; for (int i = 2; All.ContainsKey(k) || Directory.Exists(Path.Combine(Root, k)); i++) k = b + " (" + i + ")";
            p = new ViewShotProject { Key = k, Dir = Path.Combine(Root, k), Name = name, Guid = guid, L = new List<ViewShot>() }; All[k] = p;
            return p;
        }

        /// <summary>Nạp danh sách ảnh; gọi lại thì thêm ảnh mới có trên đĩa, bỏ ảnh đã bị xóa bằng Explorer.</summary>
        private static void Load(ViewShotProject p)
        {
            if (p.L == null) p.L = new List<ViewShot>();
            p.L.RemoveAll(s => s.ShotOk && !File.Exists(Img(s, false)));
            string d = Path.Combine(p.Dir, Data); if (!Directory.Exists(d)) return;
            HashSet<string> have = new HashSet<string>(p.L.Select(s => s.Id)); bool add = false;
            foreach (string f in Directory.GetFiles(d, "*.txt"))
            {
                string id = Path.GetFileNameWithoutExtension(f); if (have.Contains(id) || !File.Exists(Path.Combine(p.Dir, id + ".png"))) continue;
                try { ViewShot s = Parse(ReadMap(f)); s.Id = id; s.P = p; if (s.HasRender && !File.Exists(Img(s, true))) s.HasRender = false; lock (Dead) if (Dead.Contains(Img(s, false))) continue; p.L.Add(s); add = true; } catch (Exception ex) { HDToolWeb.Log("Kho ảnh, " + f + ": " + ex.Message); }
            }
            if (add) p.L.Sort((a, b) => string.CompareOrdinal(b.Id, a.Id));
        }

        // =============================== ẢNH ===============================

        private static string Img(ViewShot s, bool render) { return Path.Combine(s.P.Dir, s.Id + (render ? " render" : "") + ".png"); }
        private static string Side(ViewShot s, string ext) { return Path.Combine(s.P.Dir, Data, s.Id + ext); }
        /// <summary>File ảnh gốc trong kho, chưa ghi xong hoặc không có thì null.</summary>
        public static string FileOf(ViewShot s, bool render) { if (s.P == null || !(render ? s.RenderOk : s.ShotOk)) return null; string p = Img(s, render); return File.Exists(p) ? p : null; }

        /// <summary>Cất ảnh vừa chụp vào kho của dự án.</summary>
        public static void Add(ViewShot s)
        {
            ViewShotProject p = Find(s.Prj.Length > 0 ? s.Prj : Unsaved, s.Guid, true); s.P = p; s.W = s.Shot.Width; s.H = s.Shot.Height;
            string b = s.Time.ToString("yyyy-MM-dd HH-mm-ss", Inv); s.Id = b; for (int i = 2; p.L.Any(x => x.Id == s.Id) || File.Exists(Img(s, false)); i++) s.Id = b + " (" + i + ")";
            p.L.Insert(0, s); Bitmap c = Copy(s.Shot); byte[] t = Small(s); string m = Text(s);
            Run(delegate
            {
                using (c) { Prepare(p); Png(c, Img(s, false)); }
                File.WriteAllBytes(Side(s, ".jpg"), t); Write(Side(s, ".txt"), m); s.ShotOk = true;
            });
        }
        /// <summary>Cất bản render, thay bản cũ của ảnh đó.</summary>
        public static void SaveRender(ViewShot s)
        {
            s.HasRender = true; if (s.P == null) return; s.RenderOk = false; Bitmap c = Copy(s.Render); byte[] t = Small(s); string m = Text(s);
            Run(delegate { using (c) { if (Gone(s)) return; Prepare(s.P); Png(c, Img(s, true)); } File.WriteAllBytes(Side(s, ".jpg"), t); Write(Side(s, ".txt"), m); s.RenderOk = true; });
        }
        /// <summary>Ghi lại tên ảnh.</summary>
        public static void SaveText(ViewShot s) { if (s.P == null) return; string m = Text(s); Run(delegate { if (!Gone(s)) { Prepare(s.P); Write(Side(s, ".txt"), m); } }); }

        /// <summary>Bỏ ảnh khỏi danh sách và chuyển file vào Thùng rác.</summary>
        public static void Delete(List<ViewShot> l)
        {
            foreach (ViewShot s in l) { s.Deleted = true; if (s.P != null) { s.P.L.Remove(s); lock (Dead) Dead.Add(Img(s, false)); } }
            Run(delegate
            {
                List<string> f = new List<string>(); foreach (ViewShot s in l) if (s.P != null) f.AddRange(new string[] { Img(s, false), Img(s, true), Side(s, ".txt"), Side(s, ".jpg") }.Where(File.Exists));
                if (f.Count == 0) return;
                try { Trash(f.ToArray()); }
                finally { foreach (ViewShot s in l) if (s.P != null) lock (Dead) Dead.Remove(Img(s, false)); }   // chưa xóa được, hoặc lấy lại từ Thùng rác, thì lần sau vẫn hiện
            });
        }
        /// <summary>Ảnh đang chờ vào Thùng rác: không nạp lại.</summary>
        private static readonly HashSet<string> Dead = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool Gone(ViewShot s) { return s.Deleted; }

        /// <summary>Đọc ảnh gốc từ kho, không khóa file. Không có thì null.</summary>
        public static Bitmap Read(ViewShot s, bool render)
        {
            string p = FileOf(s, render); if (p == null) return null;
            using (MemoryStream m = new MemoryStream(File.ReadAllBytes(p))) using (Bitmap b = new Bitmap(m)) return Copy(b);
        }
        /// <summary>Ảnh nhỏ dạng JPG, chưa có thì null.</summary>
        public static byte[] Thumb(ViewShot s)
        {
            if (s.Thumb != null) return Small(s);
            try { string p = s.P == null ? null : Side(s, ".jpg"); return p != null && File.Exists(p) ? File.ReadAllBytes(p) : null; } catch { return null; }
        }
        private static byte[] Small(ViewShot s)
        {
            if (s.Thumb == null) return new byte[0];
            using (MemoryStream m = new MemoryStream()) { s.Thumb.Save(m, ImageFormat.Jpeg); return m.ToArray(); }
        }
        private static Bitmap Copy(Bitmap b)
        {
            Bitmap o = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(o)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half; g.DrawImage(b, new System.Drawing.Rectangle(0, 0, o.Width, o.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
            return o;
        }
        /// <summary>Dung lượng cả kho, byte.</summary>
        public static long Size() { try { return Directory.Exists(Root) ? new DirectoryInfo(Root).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; } catch { return 0; } }

        // =============================== GHI FILE ===============================

        private static readonly Queue<Action> Jobs = new Queue<Action>(); private static bool _on;
        private static void Run(Action a)
        {
            lock (Jobs)
            {
                Jobs.Enqueue(a); if (_on) return; _on = true;
                Thread t = new Thread(Work); t.SetApartmentState(ApartmentState.STA); t.IsBackground = false; t.Name = "HDTOOL kho anh"; t.Start();   // luồng chính: tắt Revit vẫn ghi xong ảnh
            }
        }
        private static void Work()
        {
            while (true)
            {
                Action a; lock (Jobs) { if (Jobs.Count == 0) { _on = false; Monitor.PulseAll(Jobs); break; } a = Jobs.Peek(); }
                try { a(); } catch (Exception ex) { HDToolWeb.Log("Kho ảnh: " + ex); Action<string> f = Failed; if (f != null) f(ex.Message); }
                lock (Jobs) Jobs.Dequeue();
            }
            Action s = Saved; if (s != null) try { s(); } catch { }
        }
        /// <summary>Chờ ghi xong mọi ảnh.</summary>
        public static bool Flush(int ms) { lock (Jobs) { DateTime end = DateTime.Now.AddMilliseconds(ms); while (_on) { int left = (int)(end - DateTime.Now).TotalMilliseconds; if (left <= 0 || !Monitor.Wait(Jobs, left)) return !_on; } return true; } }

        private static void Prepare(ViewShotProject p)
        {
            string d = Path.Combine(p.Dir, Data), f = Path.Combine(d, "duan.ini"); if (File.Exists(f)) return;
            DirectoryInfo i = Directory.CreateDirectory(d); try { i.Attributes |= FileAttributes.Hidden; } catch { }
            Write(f, "ten=" + One(p.Name) + "\r\nma=" + p.Guid);
        }
        /// <summary>Ghi ra file tạm rồi mới đổi tên: mất điện giữa chừng không làm hỏng ảnh cũ.</summary>
        private static void Png(Bitmap b, string path) { string t = path + ".tmp"; b.Save(t, ImageFormat.Png); Swap(t, path); }
        private static void Write(string path, string s) { string t = path + ".tmp"; File.WriteAllText(t, s, Encoding.UTF8); Swap(t, path); }
        private static void Swap(string t, string path) { if (File.Exists(path)) { try { File.Replace(t, path, null); } catch (IOException) { File.Delete(path); File.Move(t, path); } } else File.Move(t, path); }

        private static string One(string s) { return (s ?? "").Replace("\r", " ").Replace("\n", " "); }
        private static string Nums(params double[] a) { return string.Join(" ", a.Select(x => x.ToString("R", Inv)).ToArray()); }
        private static string Text(ViewShot s)
        {
            StringBuilder b = new StringBuilder(); Action<string, string> A = (k, v) => b.Append(k).Append('=').Append(One(v)).Append("\r\n");
            A("ten", s.Name); A("view", s.ViewName); A("viewid", s.ViewUid); A("gio", s.Time.ToString("s", Inv)); A("file", s.DocPath); A("rong", s.W.ToString(Inv)); A("cao", s.H.ToString(Inv)); A("3d", s.Is3D ? "1" : "0"); A("render", s.HasRender ? "1" : "0"); A("vi", s.Why);
            RtCamera c = s.Cam; if (c != null) A("may", Nums(new double[] { c.Persp ? 1 : 0, c.HalfW, c.HalfH, c.Dist, c.OffX, c.OffY }.Concat(c.Eye).Concat(c.R).Concat(c.U).Concat(c.F).ToArray()));
            for (int i = 0; i < s.Clips.Count; i++) { RtClip q = s.Clips[i]; A("cat" + i, Nums(q.O.Concat(q.X).Concat(q.Y).Concat(q.Z).Concat(q.Min).Concat(q.Max).ToArray())); }
            return b.ToString();
        }
        private static ViewShot Parse(Dictionary<string, string> m)
        {
            ViewShot s = new ViewShot { Name = Get(m, "ten", "Ảnh"), ViewName = Get(m, "view", ""), ViewUid = Get(m, "viewid", ""), DocPath = Get(m, "file", ""), Is3D = Get(m, "3d", "0") == "1", HasRender = Get(m, "render", "0") == "1", Why = Get(m, "vi", ""), ShotOk = true, RenderOk = true };
            int n; if (int.TryParse(Get(m, "rong", ""), out n)) s.W = n; if (int.TryParse(Get(m, "cao", ""), out n)) s.H = n; DateTime t; if (DateTime.TryParse(Get(m, "gio", ""), Inv, DateTimeStyles.None, out t)) s.Time = t;
            double[] a = Floats(Get(m, "may", ""), 18); if (a != null) s.Cam = new RtCamera { Persp = a[0] == 1, HalfW = a[1], HalfH = a[2], Dist = a[3], OffX = a[4], OffY = a[5], Eye = Three(a, 6), R = Three(a, 9), U = Three(a, 12), F = Three(a, 15) };
            for (int i = 0; m.ContainsKey("cat" + i); i++) { a = Floats(m["cat" + i], 18); if (a != null) s.Clips.Add(new RtClip { O = Three(a, 0), X = Three(a, 3), Y = Three(a, 6), Z = Three(a, 9), Min = Three(a, 12), Max = Three(a, 15) }); }
            if (s.W < 16 || s.H < 16) s.Cam = null;
            return s;
        }
        private static double[] Three(double[] a, int i) { return new double[] { a[i], a[i + 1], a[i + 2] }; }
        private static double[] Floats(string s, int n)
        {
            string[] p = s.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (p.Length != n) return null; double[] a = new double[n];
            for (int i = 0; i < n; i++) if (!double.TryParse(p[i], NumberStyles.Float, Inv, out a[i])) return null;
            return a;
        }
        private static string Get(Dictionary<string, string> m, string k, string def) { string v; return m.TryGetValue(k, out v) ? v : def; }
        private static Dictionary<string, string> ReadMap(string f)
        {
            Dictionary<string, string> m = new Dictionary<string, string>(); if (!File.Exists(f)) return m;
            foreach (string l in File.ReadAllLines(f, Encoding.UTF8)) { int i = l.IndexOf('='); if (i > 0) m[l.Substring(0, i)] = l.Substring(i + 1); }
            return m;
        }

        // =============================== THÙNG RÁC ===============================

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT { public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags; [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] private static extern int SHFileOperation(ref SHFILEOPSTRUCT o);
        private static void ToRecycleBin(string[] files)
        {
            // Xóa + cho hoàn tác + không hỏi lại (trang đã hỏi); ổ không có Thùng rác thì Windows vẫn cảnh báo.
            SHFILEOPSTRUCT o = new SHFILEOPSTRUCT { wFunc = 3, pFrom = string.Join("\0", files) + "\0\0", fFlags = 0x0040 | 0x0010 | 0x0004 | 0x0400 | 0x4000 };
            int r = SHFileOperation(ref o); if (r != 0 || o.fAnyOperationsAborted) throw new IOException("chưa chuyển được vào Thùng rác (mã " + r + ").");
        }
    }
}
