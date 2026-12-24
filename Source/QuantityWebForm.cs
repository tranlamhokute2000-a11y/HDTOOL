using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Autodesk.Revit.UI.Selection;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;
using RColor = Autodesk.Revit.DB.Color;
using Group = Autodesk.Revit.DB.Group;

namespace HDTool
{
    /// <summary>Lệnh "Đặt vào Sheet" trang gửi về.</summary>
    public class QuantityPlace
    {
        public string Name = "", Where = "corner", Format = "grid", Sheet = "";
        public QuantityTable Table;
    }

    /// <summary>Thống Kê Ống Nước và Khối Lượng Ống Gió (V196, mẫu PreviewStudio/HDTool_KhoiLuong.html): một cửa sổ dùng chung, khác nhau ở loại đối tượng và cột.
    /// Bóc khối lượng, gộp tên, vẽ bảng lên Sheet vẫn là MepQuantityService và DuctQuantityService. Máy không chạy được WebView2 thì mở form cũ.</summary>
    public class QuantityWebForm : HDToolWebForm
    {
        private static readonly Form[] _open = new Form[2];
        private static MepInspectorExternalEventHandler _oldHandler;
        private static ExternalEvent _oldEvent;

        protected readonly bool Duct;
        private readonly string _tag;
        private Document _doc;
        private readonly HashSet<ElementId> _area = new HashSet<ElementId>(); // vùng đã quét
        private readonly Dictionary<string, List<ElementId>> _ids = new Dictionary<string, List<ElementId>>();
        private readonly HashSet<ElementId> _known = new HashSet<ElementId>();
        private readonly List<QuantityRow> _rows = new List<QuantityRow>();
        private readonly Dictionary<string, QuantityRow> _by = new Dictionary<string, QuantityRow>();
        private readonly List<QuantityCol> _cols = new List<QuantityCol>();
        private int _scope, _sum = 1;
        private bool _busy, _first = true, _hooked, _lit, _done;
        private long _lastMs;
        private HashSet<ElementId> _mine = new HashSet<ElementId>(); // vùng chọn do chính cửa sổ này đặt
        private readonly Timer _again = new Timer();

        public static void Open(UIDocument uidoc, IntPtr hwnd, bool duct)
        {
            HDToolModelessHost.EnsureInitialized();
            int i = duct ? 1 : 0;
            QuantityWebForm w = _open[i] as QuantityWebForm;
            if (w != null && !w.IsDisposed)
            {
                HDToolModelessHost.ShowModeless(w, hwnd);
                w.Reopen();
                return;
            }
            if (_open[i] != null && !_open[i].IsDisposed) { HDToolModelessHost.ShowModeless(_open[i], hwnd); return; }
            if (!duct && _oldEvent == null) try { _oldHandler = new MepInspectorExternalEventHandler(); _oldEvent = ExternalEvent.Create(_oldHandler); } catch { }
            Func<Form> old = delegate
            {
                if (duct) return new DuctQuantityForm(uidoc.Document, uidoc, HDToolModelessHost.ExEvent, HDToolModelessHost.Handler, new List<ElementId>(), false);
                return new MepQuantityInspectorForm(uidoc, _oldEvent, _oldHandler);
            };
            Form f = HDToolWeb.CreateForm(delegate { return new QuantityWebForm(duct, old); }, old);
            _open[i] = f;
            f.FormClosed += delegate { if (_open[i] == f) _open[i] = null; };
            HDToolModelessHost.ShowModeless(f, hwnd);
        }

        protected QuantityWebForm(bool duct, Func<Form> old)
            : base("quantity", duct ? "HDTOOL - Khối Lượng Ống Gió" : "HDTOOL - Thống Kê Ống Nước", new Size(1240, 800), old, duct ? "quantity_gio" : "quantity_nuoc")
        {
            Duct = duct;
            _tag = duct ? "gio" : "nuoc";
            MinimumSize = new Size(900, 600);
            _again.Interval = 1200;
            _again.Tick += delegate { _again.Stop(); if (!_busy) Read(_scope, _sum, true); };
        }

        // ---------- Cột, nhóm, dòng tổng ----------

        private static QuantityCol C(string k, string h, double mm, int dec, bool edit, bool on)
        {
            QuantityCol c = new QuantityCol(k, h, mm);
            c.Dec = dec; c.Edit = edit; c.On = on;
            return c;
        }

        private void MakeCols(List<string> custom)
        {
            _cols.Clear();
            if (Duct)
            {
                _cols.Add(C("n", "Tên cấu kiện", 65, -1, false, true)); _cols.Add(C("s", "Quy cách", 35, -1, false, true));
                _cols.Add(C("l", "Chiều dài (m)", 26, 2, false, true)); _cols.Add(C("q", "Số lượng", 22, 0, false, true));
                _cols.Add(C("a", "Diện tích (m²)", 26, 2, false, true)); _cols.Add(C("sy", "Hệ thống", 40, -1, false, true));
                _cols.Add(C("th", "Độ dày tôn", 24, -1, false, true)); _cols.Add(C("lv", "Tầng", 26, -1, false, true)); _cols.Add(C("k", "Chủng loại", 34, -1, false, true));
            }
            else
            {
                _cols.Add(C("n", "Tên phụ kiện / đường ống", 65, -1, false, true)); _cols.Add(C("k", "Phân loại", 28, -1, false, true));
                _cols.Add(C("s", "Size", 35, -1, false, true)); _cols.Add(C("q", "Số lượng", 22, 0, false, true)); _cols.Add(C("l", "Chiều dài (m)", 26, 2, false, true));
                _cols.Add(C("t", "Type", 38, -1, false, true)); _cols.Add(C("ar", "Location by Area", 40, -1, true, true)); _cols.Add(C("pn", "PN", 18, -1, true, true));
                _cols.Add(C("lv", "Location by Level", 40, -1, true, true)); _cols.Add(C("sy", "Hệ thống", 45, -1, false, false)); _cols.Add(C("src", "Tham số nguồn", 38, -1, false, false));
            }
            foreach (string k in custom) AddCustom(k);
        }

        private bool AddCustom(string k)
        {
            if (string.IsNullOrEmpty(k) || _cols.Exists(x => x.Key == k)) return false;
            QuantityCol c = new QuantityCol(k, k, 32);
            c.Edit = c.Custom = true;
            _cols.Add(c);
            return true;
        }

        private List<string> Customs() { return _cols.Where(c => c.Custom).Select(c => c.Key).ToList(); }

        private static object[] L(params object[] a) { return a; }
        private static Dictionary<string, object> O(params object[] a)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < a.Length; i += 2) d[(string)a[i]] = a[i + 1];
            return d;
        }

        private static readonly string[] WaterKinds = { "Đường Ống", "Phụ Kiện Ống", "Phụ Kiện Van" };
        private static readonly string[] DuctKinds = { "Ống Gió Thẳng", "Phụ Kiện Ống Gió", "Van Gió", "Miệng Gió", "Ống Gió Mềm" };

        private object[] Sums()
        {
            if (Duct) return L(O("k", "a", "d", 2, "u", "m² tôn"), O("k", "lt", "d", 2, "u", "m ống", "of", L(DuctKinds[0], DuctKinds[4])), O("k", "q", "d", 0, "u", "đoạn", "of", L(DuctKinds[0], DuctKinds[4])),
                O("k", "q", "d", 0, "u", "phụ kiện, van, miệng", "of", L(DuctKinds[1], DuctKinds[2], DuctKinds[3])));
            return L(O("k", "lt", "d", 2, "u", "m ống", "of", L(WaterKinds[0])), O("k", "q", "d", 0, "u", "đoạn", "of", L(WaterKinds[0])), O("k", "q", "d", 0, "u", "phụ kiện, van", "of", L(WaterKinds[1], WaterKinds[2])));
        }

        /// <summary>Dòng tổng của đúng các dòng đang xem, cùng cách tính với chân trang.</summary>
        private string Total(List<QuantityRow> rows)
        {
            List<string> l = new List<string>();
            foreach (Dictionary<string, object> s in Sums())
            {
                object of; double v = 0;
                object[] kinds = s.TryGetValue("of", out of) ? (object[])of : null;
                string k = (string)s["k"];
                foreach (QuantityRow r in rows) if (kinds == null || Array.IndexOf(kinds, r.Kind) >= 0) v += k == "a" ? r.M2 : k == "lt" ? r.Total : r.Count;
                if (v > 0) l.Add(v.ToString("F" + s["d"]) + " " + s["u"]);
            }
            l.Add(rows.Count + " dòng");
            return string.Join("  |  ", l.ToArray());
        }

        /// <summary>Tên bảng gợi ý theo hệ thống, khu vực, tầng chiếm nhiều dòng nhất.</summary>
        protected string SuggestName()
        {
            if (Duct) return "BẢNG THỐNG KÊ KHỐI LƯỢNG ỐNG GIÓ & PHỤ KIỆN HVAC";
            bool pipe = _rows.Exists(r => r.Kind == WaterKinds[0]), fit = _rows.Exists(r => r.Kind != WaterKinds[0]);
            string s = pipe && fit ? "KL ONG & PK" : pipe ? "KL ONG" : "KLPK";
            foreach (string k in new string[] { "sy", "ar", "lv" })
            {
                string top = _rows.Select(r => r.Get(k) as string).Where(x => !string.IsNullOrEmpty(x) && x != "-").GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
                if (top != null) s += " " + top.ToUpper();
            }
            return s;
        }

        // ---------- Gửi xuống trang ----------

        protected void SendConfig(List<object> sheets, string activeSheet)
        {
            // Cột tham số đã thêm: trang nhớ ở kl_cot_; chưa có thì lấy từ cửa sổ cũ
            List<string> custom = new List<string>();
            string mem = Memory.Get("kl_cot_" + _tag, "");
            if (mem.Length > 0)
            {
                try { foreach (object o in (List<object>)HDToolJson.Read(mem)) { List<object> c = (List<object>)o; if (c.Count > 3 && 1.0.Equals(c[3])) custom.Add((string)c[0]); } }
                catch (Exception ex) { HDToolWeb.Log("Đọc cột đã nhớ lỗi: " + ex.Message); }
            }
            else custom = OldColumns();
            MakeCols(custom);
            Dictionary<string, object> d = O("t", "cfg", "id", _tag, "ten", Duct ? "Khối Lượng Ống Gió" : "Thống Kê Ống Nước", "what", Duct ? "ống gió" : "ống nước", "name", SuggestName(), "sch", !Duct, "sum", !Duct,
                "pipe", WaterKinds[0], "sheets", sheets, "sheet", activeSheet, "sums", Sums());
            if (Duct)
            {
                d["tot"] = O("k", "a", "u", "m²"); d["dims"] = L(O("k", "lv", "h", "Tầng"), O("k", "sy", "h", "Hệ thống"));
                d["kinds"] = L(O("k", DuctKinds[0], "h", "Ống thẳng"), O("k", DuctKinds[1], "h", "Cút, côn, tê, lượn"), O("k", DuctKinds[2], "h", "Van gió"), O("k", DuctKinds[3], "h", "Miệng gió"), O("k", DuctKinds[4], "h", "Ống mềm"));
            }
            else
            {
                d["tot"] = O("k", "lt", "u", "m"); d["dims"] = L(O("k", "lv", "h", "Tầng"), O("k", "sy", "h", "Hệ thống"), O("k", "ar", "h", "Khu vực"));
                d["kinds"] = L(O("k", WaterKinds[0], "h", "Ống"), O("k", WaterKinds[1], "h", "Phụ kiện"), O("k", WaterKinds[2], "h", "Van"));
            }
            List<object> cols = new List<object>();
            foreach (QuantityCol c in _cols)
            {
                Dictionary<string, object> o = O("k", c.Key, "h", c.Head, "on", c.On);
                if (c.Number && c.Key != "q") o["d"] = c.Dec;
                if (c.Edit) o["ed"] = 1;
                if (c.Custom) o["cust"] = 1;
                cols.Add(o);
            }
            d["cols"] = cols;
            Post(d);
        }

        protected void SendRows(List<QuantityRow> rows, int scope, int sum, int area, List<object> sheets, string activeSheet, string msg)
        {
            if (!ReferenceEquals(rows, _rows)) { _rows.Clear(); _rows.AddRange(rows); }
            _by.Clear();
            foreach (QuantityRow r in _rows) _by[r.Id] = r;
            _scope = scope; _sum = sum; _busy = false;
            Dictionary<string, object> d = O("t", "data", "rows", _rows.Select(r => (object)r.Json()).ToList(), "scope", scope, "sum", sum, "n1", area, "m", msg, "name", SuggestName(), "sheet", activeSheet);
            if (sheets != null) d["sheets"] = sheets;
            Post(d);
        }

        /// <summary>Khóa trang trong lúc chờ Revit.</summary>
        private void Wait(string m) { _busy = true; Post(O("t", "busy", "v", 1, "m", m)); }

        /// <summary>Báo một câu và mở khóa trang nếu đang khóa.</summary>
        protected void Say(string m, bool error)
        {
            m = Regex.Replace((m ?? "").Replace("✔", "").Trim(), @"\s*[\r\n]+\s*", " ");
            if (m.Length > 260) m = m.Substring(0, 257) + "...";
            Ui(delegate
            {
                if (_busy) { _busy = false; Post(O("t", "busy", "v", 0, "m", m)); }
                Post(O("t", "say", "m", m, "er", error));
            });
        }

        protected override void OnPageReady() { Begin(); }

        // ---------- Lệnh từ trang ----------

        private static List<string> Texts(Dictionary<string, object> m, string k)
        {
            List<string> l = new List<string>(); object v;
            IEnumerable e = m.TryGetValue(k, out v) && !(v is string) ? v as IEnumerable : null;
            if (e != null) foreach (object x in e) if (x is string) l.Add((string)x);
            return l;
        }
        private static string Str(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) ? v as string ?? "" : ""; }

        protected override void OnPageMessage(string type, Dictionary<string, object> m)
        {
            if (type == "auto") { if (Int(m, "v") == 0) Light("unlit", null); return; }
            if (type == "live") { Live(Int(m, "v") == 1); return; }
            if (_busy && type != "edit" && type != "delcol") return; // sửa hai ô liền nhau: ô sau xếp hàng, không bỏ
            try { Command(type, m); }
            catch (Exception ex) { HDToolWeb.Log("Khối lượng, lệnh " + type + " lỗi: " + ex); Say("Chưa làm được: " + ex.Message, true); }
        }

        private void Command(string type, Dictionary<string, object> m)
        {
            List<string> ids = Texts(m, "ids");
            switch (type)
            {
                case "scan": Wait("Đang đọc dữ liệu từ Revit"); Read(m.ContainsKey("scope") ? Int(m, "scope") : _scope, m.ContainsKey("sum") ? Int(m, "sum") : _sum, false); break;
                case "pick": Wait("Kéo khung trên bản vẽ, ESC để thôi"); Pick(Int(m, "add") == 1); break;
                case "sel":
                case "zoom":
                case "iso":
                case "lit":
                case "uniso":
                case "unlit": Light(type, ids); break;
                case "soi": Inspect(); break;
                case "edit": Wait("Đang ghi vào Revit"); Edit(ids, Str(m, "k"), Str(m, "v")); break;
                case "params": Params(); break;
                case "addcol": AddColumns(new List<string> { Str(m, "k") }, null, "Đã thêm cột " + Str(m, "k") + "."); break;
                case "delcol": _cols.RemoveAll(c => c.Custom && c.Key == Str(m, "k")); break;
                case "msch": MatchSchedule(); break;
                case "uni": Wait("Đang ghi tên gộp vào Revit"); WriteNames(); break;
                case "copy":
                    QuantityTable t = Table(ids, Texts(m, "cols"), "");
                    ToClipboard(t.Tabbed());
                    Say("Đã chép " + t.Rows.Count + " dòng, dán vào Excel bằng Ctrl + V.", false);
                    break;
                case "xls": Export(Table(ids, Texts(m, "cols"), SuggestName())); break;
                case "place":
                    QuantityPlace p = new QuantityPlace();
                    p.Name = Clean(Str(m, "n")); p.Where = Str(m, "w"); p.Format = Str(m, "f"); p.Sheet = Str(m, "sh"); p.Table = Table(ids, Texts(m, "cols"), p.Name);
                    if (p.Name.Length == 0 || p.Table.Rows.Count == 0) { Say("Bảng chưa có tên hoặc chưa có dòng nào.", true); return; }
                    Wait(p.Where == "point" ? "Bấm điểm đặt bảng trên Sheet, ESC để thôi" : "Đang tạo bảng trong Revit");
                    Place(p);
                    break;
            }
        }

        /// <summary>Tên View, Schedule của Revit không nhận các ký tự này.</summary>
        private static string Clean(string s) { return Regex.Replace(Regex.Replace(s ?? "", @"[\\:{}\[\]|;<>?*`~]", " "), @"\s+", " ").Trim(); }

        protected QuantityTable Table(List<string> ids, List<string> cols, string title)
        {
            QuantityTable t = new QuantityTable();
            t.Title = title;
            foreach (string k in cols) { QuantityCol c = _cols.Find(x => x.Key == k); if (c != null) t.Cols.Add(c); }
            QuantityRow r;
            foreach (string i in ids) if (_by.TryGetValue(i, out r)) t.Rows.Add(r);
            t.Total = Total(t.Rows);
            return t;
        }

        private void Export(QuantityTable t)
        {
            if (t.Rows.Count == 0) { Say("Bảng chưa có dòng nào.", true); return; }
            string path = AskPath((Duct ? "Khoi_Luong_Ong_Gio_" : "Khoi_Luong_Ong_Nuoc_") + DateTime.Now.ToString("yyyyMMdd_HHmm"));
            if (path == null) { Say("", false); return; }
            if (Path.GetExtension(path).ToLowerInvariant() == ".csv") t.WriteCsv(path); else t.WriteXls(path);
            Say("Đã xuất " + t.Rows.Count + " dòng ra " + path, false);
            OpenFile(path);
        }

        // ---------- Các chỗ đụng Windows và Revit, công cụ thử thay được ----------

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual string AskPath(string name)
        {
            using (SaveFileDialog f = new SaveFileDialog())
            {
                f.Title = "Lưu bảng khối lượng"; f.FileName = name; f.DefaultExt = "xls";
                f.Filter = "File Excel (*.xls)|*.xls|File CSV UTF-8 (*.csv)|*.csv";
                return f.ShowDialog(this) == DialogResult.OK ? f.FileName : null;
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void OpenFile(string path) { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { HDToolWeb.Log("Mở file vừa xuất lỗi: " + ex.Message); } }
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void ToClipboard(string s) { Clipboard.SetDataObject(s, true, 5, 100); }

        /// <summary>Cột tham số Sếp đã thêm ở cửa sổ cũ, mang sang lần đầu.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual List<string> OldColumns()
        {
            try { return new List<string>((Duct ? MepUserSettings.Instance.DuctCustomParamColumns : MepUserSettings.Instance.CustomParamColumns) ?? new List<string>()); }
            catch { return new List<string>(); }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual bool OldDiscrete() { try { return MepUserSettings.Instance.DiscretePipes; } catch { return true; } }

        /// <summary>Chạy trong Revit, đúng dự án của cửa sổ. any: nhận cả khi đã chuyển sang dự án khác.</summary>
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
                    if (!any && (_doc == null || !_doc.IsValidObject || !u.Document.Equals(_doc))) { Say("Revit đang mở dự án khác. Bấm Đọc lại rồi thử lại.", true); return; }
                    a(app, u);
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { Say("Đã thôi.", false); }
                catch (Exception ex) { HDToolWeb.Log("Khối lượng lỗi: " + ex); Say("Chưa làm được: " + ex.Message, true); }
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Begin()
        {
            _sum = Duct || Memory.Get("kl_gop_" + _tag, OldDiscrete() ? "0" : "1") == "1" ? 1 : 0;
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                if (Duct) App.EnsureAutoCropButtonDynamic(app);
                Hook(app);
                SetDocument(u.Document);
                SendConfig(Sheets(), ActiveSheet(u));
                TakeSelection(u);
                Scan(u, _scope, _sum, false);
            });
        }

        /// <summary>Bấm lại nút trên Ribbon khi cửa sổ đang mở: đang chọn đối tượng thì bóc phần đó, đổi dự án thì đọc lại.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Reopen()
        {
            if (!PageReady || _busy || _first) return;
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                bool other = _doc == null || !_doc.IsValidObject || !_doc.Equals(u.Document);
                if (other) { SetDocument(u.Document); SendConfig(Sheets(), ActiveSheet(u)); }
                if (TakeSelection(u) || other) Scan(u, _scope, _sum, false);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Read(int scope, int sum, bool quiet)
        {
            if (sum != _sum) Memory.Set("kl_gop_" + _tag, sum.ToString());
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                if (_doc == null || !_doc.IsValidObject || !_doc.Equals(u.Document))
                {
                    if (quiet) return;
                    SetDocument(u.Document); SendConfig(Sheets(), ActiveSheet(u));
                }
                Scan(u, scope, sum, quiet);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Pick(bool add)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                HashSet<ElementId> got = new HashSet<ElementId>();
                QuantityFilter filter = new QuantityFilter(Cats());
                RView v = u.ActiveView;
                Hide();
                try
                {
                    if (v is ViewSheet) Expand(_doc.GetElement(u.Selection.PickObject(ObjectType.Element, filter, "HDTOOL: bấm vào khung nhìn cần bóc khối lượng, ESC để thôi")), got);
                    else if (v is View3D) foreach (Reference r in u.Selection.PickObjects(ObjectType.Element, filter, "HDTOOL: chọn các đối tượng cần bóc rồi bấm Finish trên thanh Options Bar, ESC để thôi")) Expand(_doc.GetElement(r), got);
                    else foreach (Element el in u.Selection.PickElementsByRectangle(filter, "HDTOOL: kéo khung chữ nhật qua vùng cần bóc khối lượng, ESC để thôi")) Expand(el, got);
                }
                finally { if (!IsDisposed) { Show(); BringToFront(); Activate(); } }
                if (got.Count == 0) { Say("Vùng vừa chọn không có " + (Duct ? "ống gió" : "ống nước") + ".", true); return; }
                if (!add) _area.Clear();
                _area.UnionWith(got);
                if (AutoLight) Glow(u, _area, new RColor(255, 69, 0), 5);
                Scan(u, 1, _sum, false);
            });
        }

        private bool AutoLight { get { return Memory.Get("kl_auto_" + _tag, "1") == "1"; } }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Light(string act, List<string> rows)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                if (act == "unlit" || (act == "sel" && rows.Count == 0))
                {
                    MepHighlightManager.ClearHighlights(_doc); _lit = false;
                    if (act == "unlit") { Select(u, new List<ElementId>()); u.RefreshActiveView(); Say("Đã tắt sáng.", false); }
                    return;
                }
                if (act == "uniso")
                {
                    if (!u.ActiveView.IsInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate)) { Say("View đang mở không cách ly.", false); return; }
                    using (Transaction t = new Transaction(_doc, "HDTOOL - Bỏ cách ly")) { t.Start(); u.ActiveView.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate); t.Commit(); }
                    Say("Đã bỏ cách ly.", false);
                    return;
                }
                List<ElementId> ids = ElementsOf(rows);
                if (ids.Count == 0) { Say("Các đối tượng này không còn trong dự án. Bấm Đọc lại.", true); return; }
                bool model = IsModel(u.ActiveView);
                if (act == "iso")
                {
                    if (!model) { Say("Mở mặt bằng, mặt cắt hoặc View 3D rồi bấm Cách ly.", true); return; }
                    using (Transaction t = new Transaction(_doc, "HDTOOL - Cách ly")) { t.Start(); u.ActiveView.IsolateElementsTemporary(ids); t.Commit(); }
                    Say("Đang cách ly " + ids.Count + " đối tượng.", false);
                    return;
                }
                Glow(u, ids, new RColor(255, 0, 0), 7);
                if (act != "zoom") { Say("Đang sáng " + (act == "lit" ? "cả " : "") + ids.Count + " đối tượng trên bản vẽ.", false); return; }
                if (!model) { MepHighlightManager.HighlightElements(u, ids, new RColor(255, 0, 0), 7, true); Say("Đã phóng tới " + ids.Count + " đối tượng trong các View mô hình đang mở.", false); return; }
                HashSet<ElementId> see = new HashSet<ElementId>(new FilteredElementCollector(_doc, u.ActiveView.Id).WherePasses(new ElementMulticategoryFilter(Cats())).ToElementIds());
                see.IntersectWith(ids);
                if (see.Count == 0) { Say("View đang mở không thấy đối tượng này. Mở View khác rồi phóng tới.", true); return; }
                u.ShowElements(see.ToList());
                Say("Đã phóng tới " + see.Count + " đối tượng.", false);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Inspect()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                if (!(u.ActiveView is ViewSheet)) { Say("Mở Sheet có bảng khối lượng rồi bấm Soi từ Sheet.", true); return; }
                string msg; bool ok;
                Hide();
                try { ok = MepQuantityService.PickAndHighlightFromSheetTable(u, out msg); }
                finally { if (!IsDisposed) { Show(); BringToFront(); Activate(); } }
                _lit = true; _mine = new HashSet<ElementId>(u.Selection.GetElementIds());
                Say(msg, !ok);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Edit(List<string> rows, string key, string value)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                string[] names = key == "ar" ? new string[] { "Location by Area", "Location By Area", "Khu Vực", "Khu vuc", "Vị Trí Khu Vực", "Vi tri khu vuc" }
                    : key == "lv" ? new string[] { "Location by Level", "Location By Level", "Level_Location", "Tầng", "Tang", "Cao Độ", "Cao do" }
                    : key == "pn" ? new string[] { "PN", "Áp Lực", "Ap Luc", "Pressure", "Pressure Rating" } : new string[] { key };
                int ok = 0, none = 0, type = 0, fail = 0;
                List<ElementId> ids = ElementsOf(rows);
                if (ids.Count == 0) { Say("Các đối tượng này không còn trong dự án. Bấm Đọc lại.", true); return; }
                using (Transaction t = new Transaction(_doc, "HDTOOL - Ghi " + names[0]))
                {
                    t.Start();
                    foreach (ElementId id in ids)
                    {
                        Element el = _doc.GetElement(id);
                        Parameter p = null;
                        foreach (string n in names) { p = el.LookupParameter(n); if (p != null && !(key == "ar" && p.StorageType == StorageType.Double)) break; p = null; }
                        if (p == null)
                        {
                            Element ty = _doc.GetElement(el.GetTypeId());
                            if (ty != null && names.Any(n => ty.LookupParameter(n) != null)) type++; else none++;
                        }
                        else if (Write(p, value)) ok++; else fail++;
                    }
                    if (ok == 0) t.RollBack();
                    else if (t.Commit() != TransactionStatus.Committed) { fail += ok; ok = 0; }
                }
                string what = value.Length > 0 ? "\"" + value + "\"" : "giá trị trống";
                if (ok == ids.Count)
                {
                    foreach (string r in rows) { QuantityRow q; if (_by.TryGetValue(r, out q)) q.Set(key, value); }
                    Say("Đã ghi " + what + " vào " + ok + " đối tượng.", false);
                    return;
                }
                string why = none > 0 ? none + " đối tượng không có tham số " + names[0] : type > 0 ? names[0] + " là tham số của Type, sửa trong Edit Type của Revit" : fail + " đối tượng không nhận giá trị này hoặc tham số bị khóa";
                Scan(u, _scope, _sum, true); // bảng trở lại đúng giá trị đang có trong Revit
                Say((ok > 0 ? "Đã ghi " + what + " vào " + ok + " / " + ids.Count + " đối tượng. " : "Chưa ghi được. ") + why + ".", true);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Params()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                SortedSet<string> names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
                HashSet<ElementId> types = new HashSet<ElementId>();
                foreach (List<ElementId> l in _ids.Values)
                {
                    Element el = l.Count > 0 ? _doc.GetElement(l[0]) : null;
                    if (el == null || !types.Add(el.GetTypeId())) continue;
                    foreach (Element x in new Element[] { el, _doc.GetElement(el.GetTypeId()) })
                        if (x != null) foreach (Parameter p in x.Parameters) if (p.Definition != null && !string.IsNullOrEmpty(p.Definition.Name)) names.Add(p.Definition.Name.Trim());
                    if (types.Count >= 60) break;
                }
                Dictionary<string, object> d = O("t", "params", "all", names.ToList(), "sch", null);
                if (!Duct)
                {
                    List<string> all; string sch;
                    List<string> f = MepQuantityService.GetRevitScheduleFields(_doc, out all, out sch);
                    if (!string.IsNullOrEmpty(sch)) d["sch"] = O("n", sch, "f", f);
                }
                Post(d);
            });
        }

        /// <summary>Thêm cột tham số và gửi giá trị từng dòng. off: khóa cột cần ẩn.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void AddColumns(List<string> keys, List<string> off, string msg)
        {
            Do(false, delegate(UIApplication app, UIDocument u) { SendColumns(keys, off, msg, delegate(string k) { foreach (QuantityRow r in _rows) Fill(r, k); }); });
        }
        protected void SendColumns(List<string> keys, List<string> off, string msg, Action<string> fill)
        {
            List<object> add = new List<object>();
            foreach (string k in keys)
            {
                AddCustom(k);
                Dictionary<string, object> v = new Dictionary<string, object>();
                QuantityCol c = _cols.Find(x => x.Key == k);
                if (c == null) continue;
                List<string> mx = new List<string>();
                if (c.Custom) { fill(k); foreach (QuantityRow r in _rows) { v[r.Id] = r.Get(k); if (r.Mixed.Contains(k)) mx.Add(r.Id); } }
                add.Add(O("k", k, "v", v, "mx", mx));
            }
            Post(O("t", "col", "add", add, "off", off ?? new List<string>(), "m", msg));
        }

        private static readonly string[][] Alias = {
            new string[] { "n", "Tên Phụ Kiện", "Tên Đường Ống", MepQuantityService.DefaultUnifiedParamName, "Family", "Family and Type" }, new string[] { "s", "Size", "Diameter", "Kích Thước" }, new string[] { "q", "Count", "Số Lượng" },
            new string[] { "l", "Length", "Chiều Dài" }, new string[] { "t", "Type" }, new string[] { "ar", "Location by Area" }, new string[] { "pn", "PN" }, new string[] { "lv", "Location by Level" }, new string[] { "sy", "System Type", "Hệ Thống" } };

        /// <summary>Đổi tên trường của Schedule sang khóa cột: trường có sẵn trong bảng dùng cột sẵn, còn lại là cột tham số.</summary>
        protected static List<string> KeysOf(List<string> fields)
        {
            List<string> l = new List<string>();
            foreach (string f in fields)
            {
                string k = f;
                foreach (string[] a in Alias) for (int i = 1; i < a.Length; i++) if (string.Equals(a[i], f, StringComparison.OrdinalIgnoreCase)) k = a[0];
                if (k != MepQuantityService.DefaultScopeParamName && !l.Contains(k)) l.Add(k);
            }
            return l;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void MatchSchedule()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                List<string> all; string sch;
                List<string> keys = KeysOf(MepQuantityService.GetRevitScheduleFields(_doc, out all, out sch));
                if (keys.Count == 0) { Say("Dự án chưa có Schedule ống nước.", true); return; }
                List<string> off = _cols.Where(c => !c.Custom && c.Key != "n" && !keys.Contains(c.Key)).Select(c => c.Key).ToList();
                SendColumns(keys, off, "Đã lấy cột theo Schedule " + sch + ".", delegate(string k) { foreach (QuantityRow r in _rows) Fill(r, k); });
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void WriteNames()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                List<ElementId> ids = ElementsOf(_rows.Select(r => r.Id).ToList());
                if (ids.Count == 0) { Say("Bảng chưa có đối tượng nào.", true); return; }
                int n;
                MepQuantityService.SyncUnifiedParameterValues(app.Application, _doc, false, null, out n, MepQuantityService.DefaultUnifiedParamName, ids);
                Say("Đã ghi tên gộp vào " + n + " / " + ids.Count + " đối tượng.", n < ids.Count);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Place(QuantityPlace p)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                ViewSheet sheet = null;
                XYZ at = null;
                if (p.Where != "none")
                {
                    sheet = new FilteredElementCollector(_doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().FirstOrDefault(s => s.Id.ToString() == p.Sheet);
                    if (sheet == null) { Say("Sheet đã chọn không còn trong dự án. Bấm Đọc lại rồi chọn Sheet khác.", true); return; }
                }
                if (p.Where == "point")
                {
                    if (u.ActiveView.Id != sheet.Id) u.ActiveView = sheet;
                    Hide();
                    try { at = u.Selection.PickPoint("HDTOOL: bấm điểm đặt góc trên bên trái của bảng, ESC để thôi"); }
                    finally { if (!IsDisposed) { Show(); BringToFront(); Activate(); } }
                }
                string msg, done = p.Where == "none" ? "Đã tạo bảng " + p.Name + "." : "Đã đặt bảng " + p.Table.Rows.Count + " dòng vào Sheet " + sheet.SheetNumber + ".";
                List<string> rows = p.Table.Rows.Select(r => r.Id).ToList();
                if (p.Format == "sch")
                {
                    string kind = p.Table.Rows[0].Kind;
                    if (p.Table.Rows.Exists(r => r.Kind != kind)) { Say("Schedule của Revit chỉ chứa được một loại. Chỉ để hiện một loại rồi đặt.", true); return; }
                    ScheduleColumnVisibilityOptions o = new ScheduleColumnVisibilityOptions();
                    Predicate<string> has = delegate(string k) { return p.Table.Cols.Exists(c => c.Key == k); };
                    o.ShowName = has("n"); o.ShowSize = has("s"); o.ShowCount = has("q"); o.ShowType = has("t"); o.ShowArea = has("ar"); o.ShowPN = has("pn"); o.ShowLevel = has("lv");
                    // Cả dự án và không lọc gì: Schedule thường, tự thêm đối tượng vẽ sau
                    bool whole = _scope == 2 && p.Table.Rows.Count == _rows.Count(r => r.Kind == kind);
                    BuiltInCategory cat = kind == WaterKinds[0] ? BuiltInCategory.OST_PipeCurves : kind == WaterKinds[2] ? BuiltInCategory.OST_PipeAccessory : BuiltInCategory.OST_PipeFitting;
                    bool had = sheet != null && new FilteredElementCollector(_doc, sheet.Id).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>().Any(s => s.Name == p.Name);
                    ViewSchedule made;
                    bool ok = MepQuantityService.CreateScheduleAndPlaceOnSheet(app.Application, _doc, p.Name, sheet, null, out made, out msg, MepQuantityService.DefaultUnifiedParamName, whole ? null : ElementsOf(rows), o, cat);
                    if (ok && sheet != null && !had) ToCorner(sheet, made);
                    Say(ok ? done : msg, !ok);
                    return;
                }
                List<MepFittingItem> items = new List<MepFittingItem>();
                foreach (QuantityRow r in p.Table.Rows)
                {
                    MepFittingItem i = new MepFittingItem();
                    i.STT = items.Count + 1; i.MergedName = r.Name; i.Size = r.Size; i.Count = r.Count; i.LengthM = r.Length; i.TotalLengthM = r.Total; i.TypeName = r.Type; i.LocationByArea = r.Area; i.PN = r.Pn;
                    i.LocationByLevel = r.Level; i.SystemType = r.System; i.CategoryKind = r.Kind; i.ElementIds = new List<ElementId>(_ids[r.Id]);
                    items.Add(i);
                }
                List<ExcelTableColumn> cols = new List<ExcelTableColumn> { new ExcelTableColumn("STT", 14, HorizontalTextAlignment.Center, (it, n) => n.ToString()) };
                foreach (QuantityCol col in p.Table.Cols)
                {
                    QuantityCol c = col;
                    bool left = c.Custom || c.Key == "n" || c.Key == "t" || c.Key == "sy" || c.Key == "src";
                    cols.Add(new ExcelTableColumn(c.Head, c.Mm, c.Number ? HorizontalTextAlignment.Right : left ? HorizontalTextAlignment.Left : HorizontalTextAlignment.Center, (it, n) => c.Text(p.Table.Rows[n - 1])));
                }
                RView view; Viewport vp;
                bool good = MepQuantityService.CreateOrUpdateExcelTableOnSheet(app.Application, _doc, p.Name, sheet, at, items, null, out view, out vp, out msg, cols, true,
                    "TỔNG CỘNG: " + p.Table.Total, Duct ? "HD_BẢNG KHỐI LƯỢNG ỐNG GIÓ - " : null);
                if (good && sheet != null && vp == null) Say("Đã tạo bảng " + p.Name + " nhưng Revit không cho đặt vào Sheet này. Mở Project Browser rồi kéo bảng vào Sheet.", true);
                else Say(good ? done : msg, !good);
            });
        }

        /// <summary>Đưa Schedule vừa đặt về góc trên bên phải khung tên, cách mép 20 mm như bảng kẻ khung.</summary>
        private void ToCorner(ViewSheet sheet, ViewSchedule made)
        {
            try
            {
                FamilyInstance tb = new FilteredElementCollector(_doc, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsNotElementType().OfType<FamilyInstance>().FirstOrDefault();
                ScheduleSheetInstance s = new FilteredElementCollector(_doc, sheet.Id).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>().FirstOrDefault(x => x.ScheduleId == made.Id);
                BoundingBoxXYZ b = tb == null ? null : tb.get_BoundingBox(sheet), a = s == null ? null : s.get_BoundingBox(sheet);
                if (b == null || a == null) return;
                using (Transaction t = new Transaction(_doc, "HDTOOL - Đặt Schedule vào góc Sheet"))
                {
                    t.Start();
                    s.Point = new XYZ(s.Point.X + b.Max.X - 20 / 304.8 - a.Max.X, s.Point.Y + b.Max.Y - 20 / 304.8 - a.Max.Y, 0);
                    t.Commit();
                }
            }
            catch (Exception ex) { HDToolWeb.Log("Căn Schedule vào góc lỗi: " + ex.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Live(bool on) { } // chỉ cần Memory: sự kiện chọn trong Revit tự đọc

        /// <summary>Đóng cửa sổ: trả nét vẽ cũ, gỡ sự kiện Revit.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Finish()
        {
            if (!_hooked && !_lit) return;
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                try { if (_hooked) { app.SelectionChanged -= OnSelection; app.Application.DocumentChanged -= OnChanged; _hooked = false; } } catch (Exception ex) { HDToolWeb.Log("Gỡ sự kiện lỗi: " + ex.Message); }
                try { if (_lit && _doc != null && _doc.IsValidObject) MepHighlightManager.ClearHighlights(_doc); } catch { }
            });
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _done = true;
            _again.Stop(); _again.Dispose();
            try { Finish(); } catch (Exception ex) { HDToolWeb.Log("Đóng khối lượng lỗi: " + ex.Message); }
            base.OnFormClosed(e);
        }

        // ---------- Đọc Revit ----------

        private void SetDocument(Document d)
        {
            _doc = d;
            _area.Clear(); _ids.Clear(); _rows.Clear(); _by.Clear(); _known.Clear(); _mine.Clear();
            _scope = 0;
        }

        private List<BuiltInCategory> Cats()
        {
            return Duct ? new List<BuiltInCategory> { BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_FlexDuctCurves, BuiltInCategory.OST_DuctFitting, BuiltInCategory.OST_DuctAccessory, BuiltInCategory.OST_DuctTerminal }
                : new List<BuiltInCategory> { BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_PipeFitting, BuiltInCategory.OST_PipeAccessory };
        }

        private static bool IsModel(RView v) { return v != null && !(v is ViewSheet) && !(v is ViewSchedule) && !(v is ViewDrafting) && v.ViewType != ViewType.Legend && v.ViewType != ViewType.ProjectBrowser && v.ViewType != ViewType.SystemBrowser; }

        private void AddView(RView v, HashSet<ElementId> into)
        {
            if (!IsModel(v)) return;
            ElementMulticategoryFilter f = new ElementMulticategoryFilter(Cats());
            ICollection<ElementId> l = new FilteredElementCollector(_doc, v.Id).WherePasses(f).WhereElementIsNotElementType().ToElementIds();
            into.UnionWith(l);
            if (l.Count > 0 || !(v is View3D)) return;
            // Có View 3D bộ lọc theo View trả về rỗng: lấy các đối tượng không bị ẩn trong View đó
            foreach (Element el in new FilteredElementCollector(_doc).WherePasses(f).WhereElementIsNotElementType()) try { if (!el.IsHidden(v)) into.Add(el.Id); } catch { }
        }

        /// <summary>Khung nhìn, nhóm, lớp bảo ôn -> các ống và phụ kiện bên trong.</summary>
        private void Expand(Element el, HashSet<ElementId> into)
        {
            if (el == null) return;
            Viewport vp = el as Viewport;
            if (vp != null) { AddView(_doc.GetElement(vp.ViewId) as RView, into); return; }
            Group g = el as Group;
            if (g != null) { foreach (ElementId id in g.GetMemberIds()) Expand(_doc.GetElement(id), into); return; }
            InsulationLiningBase ins = el as InsulationLiningBase;
            if (ins != null) { Expand(_doc.GetElement(ins.HostElementId), into); return; }
            if (el.Category != null && Cats().Exists(c => el.Category.Id == new ElementId(c))) into.Add(el.Id);
        }

        /// <summary>Đang chọn sẵn đối tượng hoặc khung nhìn trong Revit thì bóc phần đó.</summary>
        private bool TakeSelection(UIDocument u)
        {
            HashSet<ElementId> got = new HashSet<ElementId>();
            ICollection<ElementId> sel = u.Selection.GetElementIds();
            if (sel.Count == 0 || _mine.SetEquals(sel)) return false;
            foreach (ElementId id in sel) Expand(_doc.GetElement(id), got);
            if (got.Count == 0) return false;
            _area.Clear(); _area.UnionWith(got); _scope = 1;
            return true;
        }

        private void Scan(UIDocument u, int scope, int sum, bool quiet)
        {
            Stopwatch k = Stopwatch.StartNew();
            HashSet<ElementId> set = new HashSet<ElementId>();
            string where;
            if (scope == 1) { _area.RemoveWhere(id => _doc.GetElement(id) == null); set.UnionWith(_area); where = "Vùng đã quét"; }
            else if (scope == 2) { set.UnionWith(new FilteredElementCollector(_doc).WherePasses(new ElementMulticategoryFilter(Cats())).WhereElementIsNotElementType().ToElementIds()); where = "Toàn dự án"; }
            else
            {
                ViewSheet s = u.ActiveView as ViewSheet;
                if (s != null) foreach (ElementId id in s.GetAllPlacedViews()) AddView(_doc.GetElement(id) as RView, set); // đối tượng hiện ở hai khung nhìn chỉ tính một lần
                else AddView(u.ActiveView, set);
                where = s != null ? "Sheet " + s.SheetNumber : u.ActiveView.Name;
            }
            _known.Clear(); _known.UnionWith(set);
            List<QuantityRow> rows = new List<QuantityRow>();
            _ids.Clear();
            if (set.Count > 0)
            {
                if (Duct) foreach (DuctQuantityItem i in DuctQuantityService.CollectDuctItems(_doc, null, 1, true, true, true, true, true, set.ToList(), null, null, null, null, false)) rows.Add(Row(i));
                else foreach (MepFittingItem i in MepQuantityService.ScanAndGroupElements(_doc, null, false, true, true, null, null, null, null, set.ToList(), sum == 0)) rows.Add(Row(i));
            }
            foreach (string c in Customs()) foreach (QuantityRow r in rows) Fill(r, c);
            _first = false;
            _lastMs = k.ElapsedMilliseconds;
            string msg = where + ": " + rows.Count + " dòng, " + rows.Sum(r => r.Elems) + " đối tượng" + (quiet ? ", vừa cập nhật theo bản vẽ." : ".");
            SendRows(rows, scope, sum, _area.Count, Sheets(), ActiveSheet(u), msg);
        }

        private QuantityRow Row(MepFittingItem i)
        {
            QuantityRow r = new QuantityRow();
            r.Name = i.MergedName; r.Kind = i.CategoryKind; r.Size = i.Size; r.Count = i.Count; r.Length = i.LengthM; r.Total = i.TotalLengthM; r.Type = i.TypeName; r.Area = i.LocationByArea; r.Pn = i.PN; r.Level = i.LocationByLevel;
            r.System = i.SystemType; r.Source = i.SourceParamName;
            return Keep(r, i.ElementIds);
        }
        private QuantityRow Row(DuctQuantityItem i)
        {
            QuantityRow r = new QuantityRow();
            r.Name = i.MergedName ?? ""; r.Kind = i.CategoryKind ?? ""; r.Size = i.Size ?? ""; r.Count = (int)i.Count; r.Unit = i.Unit ?? ""; r.Length = r.Total = i.TotalLengthM; r.M2 = i.TotalAreaM2; r.System = i.SystemType ?? "";
            r.Thick = i.Thickness ?? ""; r.Level = i.LocationByLevel ?? "";
            return Keep(r, i.ElementIds);
        }
        /// <summary>Id dòng theo đối tượng đầu tiên để đọc lại vẫn giữ được dòng đang chọn.</summary>
        private QuantityRow Keep(QuantityRow r, List<ElementId> ids)
        {
            r.Elems = ids.Count;
            r.Id = "e" + (ids.Count > 0 ? ids.Min(x => x.Value).ToString(CultureInfo.InvariantCulture) : Guid.NewGuid().ToString("N"));
            _ids[r.Id] = ids;
            return r;
        }

        private List<ElementId> ElementsOf(List<string> rows)
        {
            HashSet<ElementId> s = new HashSet<ElementId>();
            List<ElementId> l;
            foreach (string r in rows) if (_ids.TryGetValue(r, out l)) foreach (ElementId id in l) if (_doc.GetElement(id) != null) s.Add(id);
            return s.ToList();
        }

        /// <summary>Giá trị tham số của cả dòng; đối tượng khác nhau thì đánh dấu Nhiều giá trị, không lấy đại giá trị đầu.</summary>
        private void Fill(QuantityRow r, string name)
        {
            r.Mixed.Remove(name);
            string first = null;
            foreach (ElementId id in _ids[r.Id])
            {
                Element el = _doc.GetElement(id);
                if (el == null) continue;
                Parameter p = el.LookupParameter(name);
                if (p == null) { Element ty = _doc.GetElement(el.GetTypeId()); if (ty != null) p = ty.LookupParameter(name); }
                string v = ValueOf(p);
                if (first == null) first = v;
                else if (first != v) { r.Mixed.Add(name); break; }
            }
            r.P[name] = first ?? "";
        }

        private string ValueOf(Parameter p)
        {
            if (p == null || !p.HasValue) return "";
            string s = p.StorageType == StorageType.String ? p.AsString() : p.AsValueString();
            if (string.IsNullOrEmpty(s) && p.StorageType == StorageType.Integer) s = p.AsInteger().ToString();
            if (string.IsNullOrEmpty(s) && p.StorageType == StorageType.ElementId) { Element e = _doc.GetElement(p.AsElementId()); s = e == null ? "" : e.Name; }
            return (s ?? "").Trim();
        }

        /// <summary>Ghi chữ người dùng gõ. Số có đơn vị ghi bằng SetValueString để Revit tự đổi đơn vị.</summary>
        private bool Write(Parameter p, string v)
        {
            if (p.IsReadOnly) return false;
            try
            {
                if (p.StorageType == StorageType.String) return p.Set(v);
                if (p.StorageType == StorageType.ElementId)
                {
                    if (v == ValueOf(p)) return true;
                    Element old = _doc.GetElement(p.AsElementId());
                    Element to = old is Level || p.Definition.Name.IndexOf("Level", StringComparison.OrdinalIgnoreCase) >= 0
                        ? new FilteredElementCollector(_doc).OfClass(typeof(Level)).FirstOrDefault(l => string.Equals(l.Name, v, StringComparison.OrdinalIgnoreCase)) : null;
                    return to != null && p.Set(to.Id);
                }
                if (v.Length == 0) return !p.HasValue || p.ClearValue();
                if (p.StorageType == StorageType.Integer)
                {
                    string w = v.ToLowerInvariant(); int n;
                    if (w == "có" || w == "yes") return p.Set(1);
                    if (w == "không" || w == "no") return p.Set(0);
                    if (int.TryParse(v, out n)) return p.Set(n);
                }
                return p.SetValueString(v);
            }
            catch { return false; }
        }

        private List<object> Sheets()
        {
            List<ViewSheet> l = new FilteredElementCollector(_doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Where(s => !s.IsTemplate && !s.IsPlaceholder).ToList();
            l.Sort(delegate(ViewSheet a, ViewSheet b) { return ExportSheetListService.NativeCompare(a.SheetNumber, b.SheetNumber); });
            return l.Select(s => (object)O("id", s.Id.ToString(), "no", s.SheetNumber, "n", s.Name)).ToList();
        }
        private static string ActiveSheet(UIDocument u) { return u.ActiveView is ViewSheet ? u.ActiveView.Id.ToString() : null; }

        private void Glow(UIDocument u, ICollection<ElementId> ids, RColor c, int w)
        {
            _mine = new HashSet<ElementId>(ids); // đặt trước: Revit báo đổi vùng chọn ngay khi gán
            MepHighlightManager.HighlightElements(u, ids, c, w, false);
            _lit = true;
        }
        private void Select(UIDocument u, List<ElementId> ids) { _mine = new HashSet<ElementId>(ids); u.Selection.SetElementIds(ids); }

        // ---------- Theo dõi bản vẽ ----------

        private void Hook(UIApplication app)
        {
            if (_hooked) return;
            try { app.SelectionChanged += OnSelection; app.Application.DocumentChanged += OnChanged; _hooked = true; }
            catch (Exception ex) { HDToolWeb.Log("Theo dõi bản vẽ lỗi: " + ex.Message); }
        }

        /// <summary>Bật "Chọn trên Revit thì bóc": người dùng chọn đối tượng nào, bảng tính theo đối tượng đó.</summary>
        private void OnSelection(object s, SelectionChangedEventArgs e)
        {
            try
            {
                if (_done || _busy || _first || Memory.Get("kl_live_" + _tag, "0") != "1") return;
                ICollection<ElementId> now = e.GetSelectedElements();
                if (now.Count == 0 || _mine.SetEquals(now)) return;
                Do(false, delegate(UIApplication app, UIDocument u) { if (!_busy && TakeSelection(u)) Scan(u, 1, _sum, false); });
            }
            catch (Exception ex) { HDToolWeb.Log("Theo vùng chọn lỗi: " + ex.Message); }
        }

        /// <summary>Bản vẽ vừa thêm, xóa, sửa ống: đọc lại sau 1,2 giây yên. Bảng lớn đọc lâu thì chỉ nhắc, không tự đọc.</summary>
        private void OnChanged(object s, DocumentChangedEventArgs e)
        {
            try
            {
                if (_done || _first || _doc == null || !_doc.Equals(e.GetDocument())) return;
                foreach (string n in e.GetTransactionNames()) if (n.StartsWith("HDTOOL")) return;
                bool hit = e.GetDeletedElementIds().Any(id => _known.Contains(id)) || e.GetModifiedElementIds().Any(id => _known.Contains(id));
                if (!hit && _scope != 1)
                {
                    List<BuiltInCategory> cats = Cats();
                    hit = e.GetAddedElementIds().Any(id => { Element el = _doc.GetElement(id); return el != null && el.Category != null && cats.Exists(c => el.Category.Id == new ElementId(c)); });
                }
                if (!hit) return;
                Ui(delegate
                {
                    if (_busy) return;
                    if (_lastMs > 1500) { Post(O("t", "say", "m", "Bản vẽ vừa thay đổi, bấm Đọc lại (F5) để cập nhật bảng.", "er", false)); return; }
                    _again.Stop(); _again.Start();
                });
            }
            catch (Exception ex) { HDToolWeb.Log("Theo dõi bản vẽ lỗi: " + ex.Message); }
        }

        private class QuantityFilter : ISelectionFilter
        {
            private readonly List<ElementId> _cats = new List<ElementId>();
            public QuantityFilter(List<BuiltInCategory> cats) { foreach (BuiltInCategory c in cats) _cats.Add(new ElementId(c)); }
            public bool AllowElement(Element el) { return el is Viewport || el is Group || el is InsulationLiningBase || (el != null && el.Category != null && _cats.Contains(el.Category.Id)); }
            public bool AllowReference(Reference r, XYZ p) { return false; }
        }
    }
}
