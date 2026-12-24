using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Một mục trong ô chọn (loại ống, hệ thống, tầng, family, CAD Link...).</summary>
    public class CadChoice
    {
        public string Key, Name;
        public ElementId Id = ElementId.InvalidElementId;
        public object Tag;
        public CadChoice(string key, string name) { Key = key; Name = name; }
        public CadChoice(Element e, string name) { Id = e.Id; Key = e.Id.ToString(); Name = name; Tag = e; }
        public object[] Json() { return new object[] { Key, Name }; }
    }

    /// <summary>Một layer trong ô "Layer và hệ thống" (cấp nước, thoát nước). Sys = khóa mục đang chọn.</summary>
    public class CadLayerRow { public WaterLayerInfo Info; public bool On; public string Sys = ""; }

    /// <summary>File nhớ dạng "khóa + dấu tách + giá trị" của các cửa sổ cũ: dùng tiếp để không phải cài lại.</summary>
    public class CadMemFile
    {
        private readonly string _path; private readonly char _sep; private readonly bool _last;
        /// <param name="last">Tách ở dấu cuối cùng (khóa có thể chứa chính dấu tách).</param>
        public CadMemFile(string file, char sep, bool last = false) { _path = Path.Combine(HDToolWeb.MemDir, file); _sep = sep; _last = last; }

        private Dictionary<string, string> Load()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(_path))
                    foreach (string l in File.ReadAllLines(_path, System.Text.Encoding.UTF8)) { int i = _last ? l.LastIndexOf(_sep) : l.IndexOf(_sep); if (i > 0) m[l.Substring(0, i)] = l.Substring(i + 1); }
            }
            catch { }
            return m;
        }
        public string Get(string key, string def) { string v; return Load().TryGetValue(key, out v) ? v : def; }
        public void Set(string key, string value)
        {
            try
            {
                Dictionary<string, string> m = Load();
                m[key] = (value ?? "").Replace("\r", " ").Replace("\n", " ");
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                File.WriteAllLines(_path, m.Select(kv => kv.Key + _sep + kv.Value).ToArray(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }
    }

    /// <summary>
    /// Khung chung của nhóm Dựng Từ CAD (V197, mẫu PreviewStudio/HDTool_TuCAD.html): một trang cad.html cho 5 công cụ.
    /// Lớp này lo danh sách CAD Link, quét / khoanh vùng / chọn tuyến, báo lỗi, hỏi dựng chồng, nhảy View Revit, tab kết quả.
    /// Lớp con chỉ đổi model sang JSON và gọi service, builder sẵn có. Máy không chạy được WebView2 thì mở form cũ.
    /// </summary>
    public abstract class CadWebForm : HDToolWebForm
    {
        private static readonly Dictionary<string, Form> Opened = new Dictionary<string, Form>();
        private static readonly CultureInfo Vi = new CultureInfo("vi-VN");
        protected static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        protected const double FT = 304.8;
        /// <summary>Lệnh đã tự trả lời trang, không gửi lại dữ liệu.</summary>
        protected const string QUIET = "\0";
        protected static readonly string[] Pal = { "#2563EB", "#0891B2", "#16A34A", "#CA8A04", "#DB2777", "#7C3AED", "#EA580C", "#64748B", "#0D9488", "#9333EA", "#B45309", "#4F46E5" };

        protected readonly string Tool, Ten;
        protected string Nhom = "Cơ Điện";
        protected Document Doc;
        protected readonly List<CadChoice> Cads = new List<CadChoice>();
        protected string Cad = "";
        protected readonly Dictionary<string, string> V = new Dictionary<string, string>();
        protected bool Scanned;
        protected readonly List<ElementId> Created = new List<ElementId>();
        private List<object> _kq;
        private bool _busy, _bad;
        private int _marker = -1;

        // ---------- Mở cửa sổ ----------

        public static void Open(UIDocument uidoc, IntPtr hwnd, string tool)
        {
            HDToolModelessHost.EnsureInitialized();
            Form f;
            if (Opened.TryGetValue(tool, out f) && f != null && !f.IsDisposed)
            {
                CadWebForm w = f as CadWebForm;
                if (w != null) { HDToolModelessHost.ShowModeless(f, hwnd); w.Reopen(); return; }
                f.Close(); // giao diện cũ gắn với dự án lúc mở: đóng rồi mở lại
            }
            Func<Form> old = delegate
            {
                switch (tool)
                {
                    case "duct": return new CadToDuctForm(uidoc);
                    case "gas": return new CadToGasForm(uidoc);
                    case "water": return new CadToWaterForm(uidoc);
                    case "drain": return new CadToDrainForm(uidoc);
                    default: return new CadToGridForm(uidoc);
                }
            };
            f = HDToolWeb.CreateForm(delegate
            {
                switch (tool)
                {
                    case "duct": return new CadDuctWebForm(old);
                    case "gas": return new CadGasWebForm(old);
                    case "water": return new CadWaterWebForm(old);
                    case "drain": return new CadDrainWebForm(old);
                    default: return new CadGridWebForm(old);
                }
            }, old);
            Opened[tool] = f;
            Form g = f;
            f.FormClosed += delegate { Form x; if (Opened.TryGetValue(tool, out x) && x == g) Opened.Remove(tool); };
            HDToolModelessHost.ShowModeless(f, hwnd);
        }

        protected CadWebForm(string tool, string ten, Func<Form> old)
            : base("cad", "HDTOOL - " + ten, new Size(1400, 860), old, "cad_" + tool)
        {
            Tool = tool; Ten = ten;
            MinimumSize = new Size(1000, 640);
        }

        // ---------- Phần lớp con phải làm ----------

        /// <summary>Đọc danh sách loại ống, hệ, tầng... từ Revit, giữ lựa chọn đang có. level = tầng của View đang mở.</summary>
        protected abstract void LoadLists(Document doc, ElementId level);
        /// <summary>Ô thiết lập, chế độ bấm, câu hướng dẫn.</summary>
        protected abstract void Cfg(Dictionary<string, object> d);
        /// <summary>Hình, bảng, dòng tổng, việc còn thiếu.</summary>
        protected abstract void Data(Dictionary<string, object> d);
        /// <summary>Đọc bản vẽ. Trả về câu lỗi, null là đọc được.</summary>
        protected abstract string Read(Document doc, ImportInstance cad, bool reread);
        /// <summary>Nhận diện trong khung (mm: x0, y0, x1, y1) hoặc từ một điểm (mm).</summary>
        protected abstract string Recognize(double[] box, double[] pick);
        /// <summary>Dựng trong Revit, trả về các dòng kết quả.</summary>
        protected abstract List<object> Place(Document doc, RView active);
        /// <summary>Các điểm (mm) bao quanh một dòng, thêm đối tượng đã dựng nếu có.</summary>
        protected abstract void Extent(string id, List<double[]> pts, List<ElementId> built);

        protected virtual string CheckScan() { return null; }
        protected virtual void CadChanged(Document doc) { }
        protected virtual string Set(string k, string v) { return ""; }
        protected virtual string Cell(string tab, List<string> ids, string k, object v) { return ""; }
        protected virtual string Act(string a, List<string> ids) { return ""; }
        protected virtual string Click(string mode, List<string> ids, bool box, string v) { return ""; }
        protected virtual Dictionary<string, object> Ctx(string i) { return null; }
        protected virtual string Menu(string i, string a, List<string> ids) { return ""; }
        protected virtual string Answer(Dictionary<string, object> a, double v) { return ""; }
        protected virtual string Layer(int i, bool? on, string s) { return ""; }
        protected virtual string AddLayer(string n) { return ""; }
        protected virtual string Extra(string a) { return ""; }
        protected virtual void FamilyLoaded(Document doc, string name) { }
        protected virtual string PickPrompt { get { return "Bấm vào một nét ống trên CAD Link"; } }
        /// <summary>Dòng ứng với "đoạn N" hoặc điểm (mm) trong câu lỗi lúc dựng.</summary>
        protected virtual string RowOf(int number, double[] at) { return null; }

        // ---------- Trợ giúp ----------

        protected static object[] L(params object[] a) { return a; }
        protected static Dictionary<string, object> O(params object[] a)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < a.Length; i += 2) d[(string)a[i]] = a[i + 1];
            return d;
        }
        protected static double R(double v) { return Math.Round(v, 1); }
        protected static string Vn(double v, int n) { return v.ToString("N" + n, Vi); }
        protected static string Vn(double v) { return v.ToString("N0", Vi); }
        protected static string S0(double v) { return v.ToString("0.##", Inv); }
        protected static string Txt(object v) { return v == null ? "" : v is double ? ((double)v).ToString("0.###", Inv) : v.ToString(); }
        protected static bool Yes(object v) { return v is bool ? (bool)v : Txt(v) == "1" || Txt(v) == "True"; }
        protected static bool Has(string s, string k) { return CadWaterService.Fold(s ?? "").Contains(CadWaterService.Fold(k)); }
        protected static bool Num(string s, out double v)
        {
            v = 0;
            return !string.IsNullOrEmpty(s) && double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }
        protected string Val(string k) { string v; return V.TryGetValue(k, out v) ? v : ""; }
        protected bool On(string k) { return Val(k) == "1"; }
        /// <summary>Câu báo lỗi (chữ đỏ) thay cho câu thường.</summary>
        protected string Bad(string m) { _bad = true; return m; }
        protected static CadChoice Find(List<CadChoice> l, string key) { return l.Find(x => x.Key == key); }
        protected static CadChoice Named(List<CadChoice> l, string name) { return string.IsNullOrEmpty(name) ? null : l.Find(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)); }
        /// <summary>Giữ lựa chọn đang có, không thì theo tên đã nhớ, không nữa thì lấy mục đoán được.</summary>
        protected void Keep(string k, List<CadChoice> l, string remembered, CadChoice guess)
        {
            if (Find(l, Val(k)) != null) return;
            CadChoice c = Named(l, remembered) ?? guess ?? (l.Count > 0 ? l[0] : null);
            V[k] = c == null ? "" : c.Key;
        }
        protected static List<object> Opts(List<CadChoice> l) { return l.Select(x => (object)x.Json()).ToList(); }

        protected Dictionary<string, object> Sel(string k, string n, List<CadChoice> l, params object[] more)
        {
            Dictionary<string, object> d = O("t", "sel", "k", k, "n", n, "v", Val(k), "o", Opts(l));
            for (int i = 0; i + 1 < more.Length; i += 2) d[(string)more[i]] = more[i + 1];
            return d;
        }
        protected Dictionary<string, object> NumBox(string k, string n, string u, params object[] more)
        {
            Dictionary<string, object> d = O("t", "num", "k", k, "n", n, "v", Val(k), "u", u);
            for (int i = 0; i + 1 < more.Length; i += 2) d[(string)more[i]] = more[i + 1];
            return d;
        }
        protected Dictionary<string, object> Chk(string k, string n) { return O("t", "chk", "k", k, "n", n, "v", On(k)); }
        protected static Dictionary<string, object> Note(string n) { return O("t", "note", "n", n); }
        protected static Dictionary<string, object> Sec(string h, params object[] f) { return O("h", h, "f", f); }
        protected static Dictionary<string, object> ShutSec(string h, params object[] f) { return O("h", h, "shut", 1, "f", f); }
        protected static Dictionary<string, object> Col(string k, string h, int w, params object[] more)
        {
            Dictionary<string, object> d = O("k", k, "h", h, "w", w);
            for (int i = 0; i + 1 < more.Length; i += 2) d[(string)more[i]] = more[i + 1];
            return d;
        }
        protected static Dictionary<string, object> GoF(string f) { return O("f", f); }
        protected static Dictionary<string, object> GoRow(string tab, string i) { return O("tab", tab, "i", i); }
        protected static readonly object[] Scans =
        {
            L("all", "Quét toàn bộ", "Đọc mọi tuyến trên bản vẽ"), L("box", "Quét vùng", "Kéo khung trên View Revit, chỉ lấy phần trong khung"),
            L("pick", "Chọn tuyến", "Bấm một nét ống, tool lấy cả tuyến nối với nó")
        };

        /// <summary>Các size của loại ống trong Routing Preferences: {danh định, đường kính ngoài} mm.</summary>
        protected static List<double[]> SizesOf(Document doc, Autodesk.Revit.DB.Plumbing.PipeType pt)
        {
            List<double[]> l = new List<double[]>();
            try
            {
                RoutingPreferenceManager rpm = pt.RoutingPreferenceManager;
                int n = rpm.GetNumberOfRules(RoutingPreferenceRuleGroupType.Segments);
                for (int i = 0; i < n; i++)
                {
                    Autodesk.Revit.DB.Plumbing.PipeSegment seg = doc.GetElement(rpm.GetRule(RoutingPreferenceRuleGroupType.Segments, i).MEPPartId) as Autodesk.Revit.DB.Plumbing.PipeSegment;
                    if (seg != null) foreach (MEPSize s in seg.GetSizes()) l.Add(new double[] { s.NominalDiameter * FT, s.OuterDiameter * FT });
                }
            }
            catch { }
            return l;
        }

        /// <summary>Nét CAD không phải ống làm nền: bỏ nét của các layer đang dùng, chỉ lấy quanh mạng ống, nét dài trước, tối đa 6000.</summary>
        protected static List<object> Back(WaterRawData raw, ICollection<string> used, IEnumerable<GasP> net)
        {
            List<GasP> q = net.ToList(); List<double[]> l = new List<double[]>();
            if (raw == null || q.Count == 0) return new List<object>();
            double m = 4000, x0 = q.Min(p => p.X) - m, x1 = q.Max(p => p.X) + m, y0 = q.Min(p => p.Y) - m, y1 = q.Max(p => p.Y) + m;
            Action<GasP, GasP> add = delegate(GasP a, GasP b)
            {
                if (Math.Max(a.X, b.X) < x0 || Math.Min(a.X, b.X) > x1 || Math.Max(a.Y, b.Y) < y0 || Math.Min(a.Y, b.Y) > y1 || GasP.Dist(a, b) < 100) return;
                l.Add(new double[] { a.X, a.Y, b.X, b.Y });
            };
            foreach (WaterRawLine n in raw.Lines) if (!used.Contains(n.Layer)) add(n.A, n.B);
            foreach (WaterRawPoly n in raw.Polys) if (!used.Contains(n.Layer)) { for (int i = 1; i < n.Pts.Count; i++) add(n.Pts[i - 1], n.Pts[i]); if (n.Closed && n.Pts.Count > 2) add(n.Pts[n.Pts.Count - 1], n.Pts[0]); }
            return l.OrderByDescending(a => Math.Abs(a[0] - a[2]) + Math.Abs(a[1] - a[3])).Take(6000).Select(a => (object)L(Math.Round(a[0]), Math.Round(a[1]), Math.Round(a[2]), Math.Round(a[3]))).ToList();
        }

        protected static object[] P3(GasP p, double z) { return L(R(p.X), R(p.Y), double.IsNaN(z) ? 0 : R(z)); }

        /// <summary>Nhật ký quét ở %LOCALAPPDATA%\HDTOOL\Logs; công cụ thử không ghi.</summary>
        protected static void ScanLog(string file, string text) { if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR"))) CadGasBuilder.WriteLog(file, text); }

        private static List<string> Texts(Dictionary<string, object> m, string k)
        {
            List<string> l = new List<string>(); object v;
            IEnumerable e = m.TryGetValue(k, out v) && !(v is string) ? v as IEnumerable : null;
            if (e != null) foreach (object x in e) if (x is string) l.Add((string)x);
            return l;
        }
        private static string Str(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) ? Txt(v) : ""; }

        // ---------- Gửi xuống trang ----------

        protected void SendCfg()
        {
            Dictionary<string, object> d = O("t", "cfg", "tool", Tool, "nhom", Nhom, "ten", Ten, "cads", Opts(Cads), "cad", Cad, "scans", Scans, "d3", 1, "colors", L());
            Cfg(d);
            if (Cads.Count == 0) d["none"] = "Dự án chưa có CAD Link. Chèn bản vẽ vào Revit rồi mở lại công cụ, hoặc bấm Chọn trên bản vẽ.";
            Post(d);
        }

        /// <summary>Gửi hình và bảng. fit = phóng vừa khung (vừa quét xong).</summary>
        protected void SendData(string msg, bool fit, string tab)
        {
            bool er = _bad; _bad = false; _busy = false;
            Dictionary<string, object> d = O("t", "data", "msg", Clean(msg), "er", er);
            if (!Scanned) d["none"] = 1;
            else
            {
                Data(d);
                if (_kq != null) { List<object> tabs = new List<object>((IEnumerable<object>)d["tabs"]); tabs.Add(O("k", "kq", "t", "Kết quả dựng", "list", 1, "rows", _kq)); d["tabs"] = tabs; }
                if (fit) d["fit"] = 1;
                if (tab != null) d["tab"] = tab;
            }
            Post(d);
        }
        private static string Clean(string m)
        {
            m = Regex.Replace((m ?? "").Trim(), @"\s*[\r\n]+\s*", " ");
            return m.Length > 260 ? m.Substring(0, 257) + "..." : m;
        }

        /// <summary>Báo một câu và mở khóa trang.</summary>
        protected void Say(string m, bool error) { _busy = false; Post(O("t", "msg", "m", Clean(m), "er", error)); }

        /// <summary>Ô nhập nhanh cạnh con trỏ; trang trả về Answer(a, số).</summary>
        protected string Ask(string h, string v, string u, Dictionary<string, object> a) { Post(O("t", "input", "h", h, "v", v, "u", u, "a", a)); return QUIET; }

        private void Reply(string m) { if (m == QUIET) return; SendData(m, false, null); }

        // ---------- Lệnh từ trang ----------

        protected override void OnPageMessage(string type, Dictionary<string, object> m)
        {
            if (_busy && type != "cell" && type != "set") return;
            try { Command(type, m); }
            catch (Exception ex) { HDToolWeb.Log("Dựng từ CAD (" + Tool + "), lệnh " + type + " lỗi: " + ex); Say("Chưa làm được: " + ex.Message, true); }
        }

        private void Command(string type, Dictionary<string, object> m)
        {
            _bad = false;
            switch (type)
            {
                case "set":
                    {
                        string k = Str(m, "k"); object o; m.TryGetValue("v", out o);
                        string v = o is bool ? ((bool)o ? "1" : "0") : Txt(o);
                        V[k] = v;
                        string r = Set(k, v);
                        if (r != QUIET && Scanned) SendData(r, false, null);
                        break;
                    }
                case "layer": Reply2(Layer(Int(m, "i"), m.ContainsKey("on") ? (bool?)Yes(m["on"]) : null, Str(m, "s"))); break;
                case "layeradd": Reply2(AddLayer(Str(m, "n"))); break;
                case "cad": Cad = Str(m, "v"); ChangeCad(); break;
                case "pickcad": _busy = true; PickCad(); break;
                case "scan": Scan(Str(m, "how")); break;
                case "cell": if (Scanned) Reply(Cell(Str(m, "tab"), Texts(m, "ids"), Str(m, "k"), m.ContainsKey("v") ? m["v"] : null)); break;
                case "act": if (Scanned) Reply(Act(Str(m, "a"), Texts(m, "ids"))); break;
                case "pt": if (Scanned) Reply(Click(Str(m, "m"), Texts(m, "ids"), m.ContainsKey("box") && Yes(m["box"]), Str(m, "v"))); break;
                case "ctx":
                    {
                        Dictionary<string, object> c = Scanned ? Ctx(Str(m, "i")) : null;
                        if (c != null) { c["t"] = "menu"; c["i"] = Str(m, "i"); Post(c); }
                        break;
                    }
                case "menu": if (Scanned) Reply(Menu(Str(m, "i"), Str(m, "a"), Texts(m, "ids"))); break;
                case "ans":
                    {
                        double v; object a; m.TryGetValue("a", out a);
                        if (Scanned && Num(Str(m, "v"), out v) && a is Dictionary<string, object>) Reply(Answer((Dictionary<string, object>)a, v));
                        break;
                    }
                case "do":
                    if (Str(m, "a").StartsWith("load")) { string f = AskFamily(); if (f != null) LoadFamily(f); }
                    else Reply2(Extra(Str(m, "a")));
                    break;
                case "zoom": Zoom(Texts(m, "ids")); break;
                case "build": Build(Int(m, "again") == 1); break;
            }
        }

        /// <summary>Ô thiết lập có đổi: gửi lại cả hai.</summary>
        private void Reply2(string m) { if (m == QUIET) return; SendCfg(); if (Scanned) SendData(m, false, null); else Say(m, _bad); }

        /// <summary>Chạy trong Revit, đúng dự án của cửa sổ. any: nhận cả dự án vừa chuyển sang.</summary>
        private void Do(bool any, Action<UIApplication, UIDocument> a)
        {
            if (HDToolModelessHost.ExEvent == null) { Say("Revit chưa sẵn sàng. Đóng cửa sổ rồi mở lại từ Ribbon.", true); return; }
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                if (IsDisposed) return;
                try
                {
                    UIDocument u = app.ActiveUIDocument;
                    if (u == null) { Say("Chưa mở dự án nào trong Revit.", true); return; }
                    if (!any && (Doc == null || !Doc.IsValidObject || !u.Document.Equals(Doc))) { Say("Revit đang mở dự án khác. Bấm lại nút của công cụ trên Ribbon để chuyển sang dự án này.", true); return; }
                    a(app, u);
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { Say("Đã thôi.", false); }
                catch (Exception ex) { HDToolWeb.Log("Dựng từ CAD (" + Tool + ") lỗi: " + ex); Say("Chưa làm được: " + ex.Message, true); }
            });
        }

        // ---------- Các chỗ đụng Revit, công cụ thử thay được ----------

        protected override void OnPageReady() { Begin(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Begin()
        {
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                App.EnsureAutoCropButtonDynamic(app);
                Bind(u);
            });
        }

        /// <summary>Bấm lại nút trên Ribbon khi đang mở: đổi dự án thì nạp lại từ đầu, cùng dự án thì chỉ làm mới các danh sách.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Reopen()
        {
            if (!PageReady || _busy) return;
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                if (Doc != null && Doc.IsValidObject && u.Document.Equals(Doc)) { ListCads(u.Document); LoadLists(u.Document, LevelOf(u.ActiveView)); SendCfg(); if (Scanned) SendData("", false, null); return; }
                Bind(u);
            });
        }

        private static ElementId LevelOf(RView v) { try { if (v != null && v.GenLevel != null) return v.GenLevel.Id; } catch { } return ElementId.InvalidElementId; }

        private void Bind(UIDocument u)
        {
            Doc = u.Document; Cad = ""; _marker = -1;
            ListCads(Doc);
            Start(Doc, LevelOf(u.ActiveView));
        }

        private void ListCads(Document doc)
        {
            string old = Cad;
            Cads.Clear();
            foreach (ImportInstance c in new FilteredElementCollector(doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>()) Cads.Add(new CadChoice(c, CadName(doc, c)));
            Cad = Find(Cads, old) != null ? old : Cads.Count > 0 ? FirstCad().Key : "";
        }
        protected virtual CadChoice FirstCad() { return Cads[0]; }

        /// <summary>Nạp danh sách, đọc sẵn layer của bản vẽ đầu, gửi trang.</summary>
        protected void Start(Document doc, ElementId level)
        {
            Reset(); V.Clear();
            LoadLists(doc, level);
            string m = null;
            if (Cad != "") { CadChanged(doc); m = Restore(doc); }
            SendCfg();
            SendData(m, m != null, null);
        }
        /// <summary>Mở lại việc đang làm lần trước (thoát nước). null = không có.</summary>
        protected virtual string Restore(Document doc) { return null; }

        private void Reset() { Scanned = false; _kq = null; Created.Clear(); Forget(); }
        /// <summary>Bỏ kết quả nhận diện đang giữ.</summary>
        protected abstract void Forget();

        protected static string CadName(Document doc, ImportInstance c)
        {
            try
            {
                Element t = doc.GetElement(c.GetTypeId());
                return (t != null ? t.Name : c.Name) + (c.IsLinked ? "" : " (Import)");
            }
            catch { return "CAD #" + c.Id; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void ChangeCad()
        {
            Do(false, delegate(UIApplication app, UIDocument u) { Switch(Doc, ""); });
        }
        /// <summary>Chuyển sang bản vẽ đang chọn: bỏ kết quả cũ, mở lại việc lần trước nếu có.</summary>
        protected void Switch(Document doc, string msg)
        {
            Reset(); CadChanged(doc);
            string m = Restore(doc);
            SendCfg(); SendData(m ?? msg, m != null, null);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void PickCad()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                ImportInstance imp;
                Hide();
                try { imp = Doc.GetElement(u.Selection.PickObject(ObjectType.Element, "Bấm vào bản vẽ CAD Link, ESC để thôi")) as ImportInstance; }
                finally { Back(); }
                if (imp == null) { Say("Đối tượng vừa bấm không phải bản vẽ CAD Link.", true); return; }
                string key = imp.Id.ToString();
                if (Find(Cads, key) == null) Cads.Add(new CadChoice(imp, CadName(Doc, imp)));
                if (Cad != key || !Scanned) { Cad = key; Switch(Doc, "Đã chọn " + Find(Cads, key).Name + "."); }
                else Say("Đã chọn " + Find(Cads, key).Name + ".", false);
            });
        }
        private void Back() { if (IsDisposed) return; Show(); Activate(); }

        private void Scan(string how)
        {
            if (Cad == "") { Say("Chưa có CAD Link. Bấm Chọn trên bản vẽ để chỉ ra.", true); return; }
            string bad = CheckScan();
            if (bad != null) { Say(bad, true); return; }
            _busy = true;
            ScanIn(how);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void ScanIn(string how)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                ImportInstance cad = Doc.GetElement(Find(Cads, Cad).Id) as ImportInstance;
                if (cad == null) { Say("CAD Link này không còn trong dự án. Chọn bản vẽ khác.", true); return; }
                double[] box = null, pick = null;
                if (how == "box" || how == "pick")
                {
                    Hide();
                    try
                    {
                        if (how == "box")
                        {
                            PickedBox b = u.Selection.PickBox(PickBoxStyle.Crossing, "Kéo khung bao vùng cần dựng, ESC để thôi");
                            box = new double[] { Math.Min(b.Min.X, b.Max.X) * FT, Math.Min(b.Min.Y, b.Max.Y) * FT, Math.Max(b.Min.X, b.Max.X) * FT, Math.Max(b.Min.Y, b.Max.Y) * FT };
                        }
                        else
                        {
                            XYZ p = null;
                            try { Reference r = u.Selection.PickObject(ObjectType.PointOnElement, PickPrompt + ", ESC để thôi"); if (r != null) p = r.GlobalPoint; }
                            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { throw; }
                            catch { }
                            if (p == null) p = u.Selection.PickPoint(PickPrompt + ", ESC để thôi");
                            pick = new double[] { p.X * FT, p.Y * FT };
                        }
                    }
                    finally { Back(); }
                }
                RunScan(Doc, cad, how == "re", box, pick);
            });
        }

        /// <summary>Đọc rồi nhận diện, gửi kết quả. Công cụ thử gọi thẳng hàm này.</summary>
        protected void RunScan(Document doc, ImportInstance cad, bool reread, double[] box, double[] pick)
        {
            string e = Read(doc, cad, reread);
            if (e != null) { Say("Không đọc được bản vẽ CAD: " + e, true); return; }
            _kq = null; Created.Clear(); _bad = false;
            string m = Recognize(box, pick);
            Scanned = true;
            SendCfg();
            SendData(m, true, null);
        }

        private void Build(bool again) { _busy = true; BuildIn(again); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void BuildIn(bool again)
        {
            Do(false, delegate(UIApplication app, UIDocument u) { RunBuild(Doc, u.ActiveView, again, delegate(ElementId id) { Element e = Doc.GetElement(id); return e != null && e.IsValidObject; }); });
        }

        /// <summary>Hỏi khi phần này đã dựng và còn trong mô hình, rồi dựng.</summary>
        protected void RunBuild(Document doc, RView active, bool again, Func<ElementId, bool> alive)
        {
            int n = again ? 0 : Created.Count(alive);
            if (n > 0 && Tool != "grid")
            {
                _busy = false;
                Post(O("t", "confirm", "h", "Phần này đã dựng rồi", "p", "Còn " + n + " đối tượng của lần dựng trước trong mô hình. Dựng tiếp sẽ tạo thêm một lớp chồng lên. Muốn làm lại cho sạch thì xóa lớp cũ trước.", "y", "Vẫn dựng thêm"));
                return;
            }
            _bad = false;
            _kq = Place(doc, active);
            SendData(_bad ? "Chưa dựng được. Xem tab Kết quả dựng." : "Dựng xong. Xem tab Kết quả dựng.", false, "kq");
        }

        /// <summary>Dòng kết quả: một dòng đã dựng, mỗi lỗi một dòng, bấm được nếu câu lỗi có "đoạn N" hoặc tọa độ.</summary>
        protected List<object> Results(string done, bool ok, IEnumerable<string> failures)
        {
            List<object> l = new List<object>();
            l.Add(O("lv", ok ? "ok" : "er", "lt", ok ? "Đã dựng" : "Chưa dựng", "t", done));
            if (!ok) _bad = true;
            int n = 0, total = failures.Count();
            foreach (string f in failures)
            {
                if (++n > 200) { l.Add(O("lt", "Còn nữa", "t", (total - 200) + " dòng nữa, xem nhật ký ở %LOCALAPPDATA%\\HDTOOL\\Logs.")); break; }
                Dictionary<string, object> d = O("lv", "er", "lt", "Cần xem", "t", Regex.Replace(f, @"\s+", " ").Trim());
                string row = null;
                Match m = Regex.Match(f, @"(?:[Đđ]oạn|[Tt]uyến)(?: ống)? #?(\d+)(?![\d;,.]*\s*m)"), at = Regex.Match(f, @"(-?\d+\.\d+); (-?\d+\.\d+) m");
                if (at.Success) row = RowOf(0, new double[] { double.Parse(at.Groups[1].Value, Inv) * 1000, double.Parse(at.Groups[2].Value, Inv) * 1000 });
                else if (m.Success) row = RowOf(int.Parse(m.Groups[1].Value), null);
                if (row != null) d["go"] = O("i", row);
                l.Add(d);
            }
            return l;
        }

        /// <summary>Nhảy View Revit đang mở tới các dòng đang chọn, đặt dấu tạm, chọn luôn đối tượng đã dựng.</summary>
        private void Zoom(List<string> ids)
        {
            List<double[]> pts = new List<double[]>(); List<ElementId> built = new List<ElementId>();
            if (Scanned) foreach (string i in ids) Extent(i, pts, built);
            if (pts.Count > 0) ZoomIn(pts, built);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void ZoomIn(List<double[]> pts, List<ElementId> built)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                if (_busy) return;
                RView av = u.ActiveView;
                if (av == null || av is ViewSheet || av is ViewSchedule || av.ViewType == ViewType.Legend) { Say("Mở mặt bằng có CAD Link thì Revit mới nhảy tới chỗ đang chọn được.", true); return; }
                double z = 0; try { if (av.GenLevel != null) z = av.GenLevel.Elevation; } catch { }
                double x0 = pts.Min(p => p[0]), x1 = pts.Max(p => p[0]), y0 = pts.Min(p => p[1]), y1 = pts.Max(p => p[1]);
                double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, hx = Math.Max((x1 - x0) / 2 + 1500, 2000), hy = Math.Max((y1 - y0) / 2 + 1500, 2000);
                foreach (UIView v in u.GetOpenUIViews())
                    if (v.ViewId == av.Id) { v.ZoomAndCenterRectangle(new XYZ((cx - hx) / FT, (cy - hy) / FT, z), new XYZ((cx + hx) / FT, (cy + hy) / FT, z)); break; }
                try
                {
                    TemporaryGraphicsManager t = TemporaryGraphicsManager.GetTemporaryGraphicsManager(Doc);
                    if (_marker >= 0) { try { t.RemoveControl(_marker); } catch { } _marker = -1; }
                    string bmp = CadToDuctForm.EnsureZoomMarkerBitmap();
                    if (bmp != null) _marker = t.AddControl(new InCanvasControlData(bmp, new XYZ(cx / FT, cy / FT, z)), av.Id);
                }
                catch { _marker = -1; }
                List<ElementId> alive = built.FindAll(delegate(ElementId id) { Element e = id == null ? null : Doc.GetElement(id); return e != null && e.IsValidObject; });
                if (alive.Count > 0) u.Selection.SetElementIds(alive);
            });
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_marker >= 0) try { DropMarker(); } catch { }
            base.OnFormClosed(e);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DropMarker()
        {
            Document doc = Doc; int i = _marker; _marker = -1;
            HDToolModelessHost.Run(delegate(UIApplication app) { try { if (doc.IsValidObject) TemporaryGraphicsManager.GetTemporaryGraphicsManager(doc).RemoveControl(i); } catch { } });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual string AskFamily()
        {
            using (OpenFileDialog f = new OpenFileDialog())
            {
                f.Filter = "Revit Family (*.rfa)|*.rfa"; f.Title = "Chọn file family";
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "ADDIN REVIT", "FAMILY");
                if (Directory.Exists(dir)) f.InitialDirectory = dir;
                return f.ShowDialog(this) == DialogResult.OK ? f.FileName : null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void LoadFamily(string path)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                Family fam = null;
                using (Transaction t = new Transaction(Doc, "HDTOOL - Nạp family"))
                {
                    t.Start();
                    if (!Doc.LoadFamily(path, out fam)) fam = null; // đã có sẵn trong dự án: vẫn chọn đúng family đó
                    t.Commit();
                }
                string name = fam != null ? fam.Name : Path.GetFileNameWithoutExtension(path);
                FamilyLoaded(Doc, name);
                SendCfg();
                if (Scanned) SendData("Đã nạp family " + name + ".", false, null); else Say("Đã nạp family " + name + ".", false);
            });
        }
    }
}
