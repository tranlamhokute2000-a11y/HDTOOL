using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Một bản vẽ / khung nhìn chọn được để xuất.</summary>
    public class CadLayerTarget { public string Id, Number = "", Name, Kind = ""; }

    /// <summary>Danh sách nguồn xuất của dự án đang mở.</summary>
    public class CadLayerContext
    {
        public string Doc = "", Key = "";
        public CadLayerTarget Active; // null = khung nhìn đang mở không xuất được
        public readonly List<CadLayerTarget> Sheets = new List<CadLayerTarget>(), Views = new List<CadLayerTarget>();
    }

    /// <summary>Xuất CAD Quy Đổi Layer (V194, mẫu PreviewStudio/HDTool_XuatFile.html). Trang giữ bảng đang sửa và gửi "rows" về; C# dò hệ thống, nhớ bộ quy đổi, xuất.
    /// Xuất DWG chạy trong Revit, đổi layer chạy ở luồng phụ (CadLayerRemap) nên Revit không phải chờ AutoCAD.</summary>
    public class CadLayerWebForm : HDToolWebForm
    {
        private static Form _instance;
        private Document _doc;
        private readonly Dictionary<string, ElementId> _ids = new Dictionary<string, ElementId>();
        private CadLayerContext _ctx;
        private List<CadLayerMappingItem> _saved;
        private bool _busy;

        public static void Open(UIDocument uidoc, IntPtr hwnd)
        {
            HDToolModelessHost.EnsureInitialized();
            if (_instance != null && !_instance.IsDisposed)
            {
                CadLayerWebForm w = _instance as CadLayerWebForm;
                if (w != null && !w._busy) w.ReadRevit(uidoc);
                HDToolModelessHost.ShowModeless(_instance, hwnd);
                return;
            }
            Func<Form> old = delegate { return new ExportCadOptionsForm(uidoc); };
            Form f = HDToolWeb.CreateForm(delegate { CadLayerWebForm n = new CadLayerWebForm(old); n.ReadRevit(uidoc); return n; }, old);
            _instance = f;
            f.FormClosed += delegate { if (_instance == f) _instance = null; };
            HDToolModelessHost.ShowModeless(f, hwnd);
        }

        protected CadLayerWebForm(Func<Form> old) : base("layers", "HDTOOL - Xuất CAD Quy Đổi Layer", new Size(1180, 760), old) { MinimumSize = new Size(900, 600); }

        // ---- Trang <-> C# ----

        protected void Show(CadLayerContext c) { _ctx = c; if (PageReady) Send(); }

        protected override void OnPageReady() { if (_ctx != null) Send(); }

        private void Send()
        {
            Dictionary<string, object> d = Msg("ctx", null, false);
            d["doc"] = _ctx.Doc; d["act"] = _ctx.Active == null ? null : One(_ctx.Active); d["sheets"] = _ctx.Sheets.ConvertAll<object>(One); d["views"] = _ctx.Views.ConvertAll<object>(One);
            d["dir"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HDTOOL_MEP_CAD_EXPORTS");
            d["acad"] = HasAutoCad();
            Post(d);
        }

        private static object One(CadLayerTarget t)
        {
            Dictionary<string, object> o = new Dictionary<string, object>();
            o["id"] = t.Id; o["num"] = t.Number; o["n"] = t.Name; o["k"] = t.Kind;
            return o;
        }

        private static Dictionary<string, object> Msg(string type, string text, bool bad)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["t"] = type; d["m"] = text; d["bad"] = bad;
            return d;
        }

        /// <summary>Báo ngắn, mở khóa trang. done: kết quả xuất, nằm lại ở chân cửa sổ.</summary>
        protected void Say(string text, bool bad, bool done)
        {
            Ui(delegate
            {
                _busy = false;
                Dictionary<string, object> d = Msg("say", OneLine(text), bad);
                d["done"] = done;
                Post(d);
            });
        }

        private static string OneLine(string s)
        {
            s = System.Text.RegularExpressions.Regex.Replace((s ?? "").Trim(), @"\s*[\r\n]+\s*", " ");
            return s.Length > 420 ? s.Substring(0, 417) + "..." : s;
        }

        private static object Row(CadLayerMappingItem m)
        {
            Dictionary<string, object> o = new Dictionary<string, object>();
            o["g"] = (int)m.CategoryGroup; o["s"] = m.RevitSystemName; o["l"] = m.TargetCadLayerName; o["col"] = m.ColorNumber; o["t"] = Linetype(m.Linetype); o["c"] = m.IsEnabled;
            o["x"] = CadExportMepService.IsCustom(m); o["cl"] = m.SystemClassification; o["cat"] = m.CategoryName; o["b"] = (int)m.BuiltInCat; o["w"] = m.Lineweight;
            return o;
        }

        private static string Linetype(string t)
        {
            foreach (string s in CadLayerRemap.Linetypes) if (s.Equals(t, StringComparison.OrdinalIgnoreCase)) return s;
            return string.IsNullOrEmpty(t) ? "Continuous" : t;
        }

        private static List<CadLayerMappingItem> Rows(Dictionary<string, object> m)
        {
            List<CadLayerMappingItem> l = new List<CadLayerMappingItem>();
            foreach (object x in (List<object>)m["rows"])
            {
                Dictionary<string, object> o = (Dictionary<string, object>)x;
                bool custom = o.ContainsKey("x") && true.Equals(o["x"]);
                CadLayerMappingItem i = new CadLayerMappingItem((MepCategoryGroup)Int(o, "g"), custom ? CadExportMepService.CustomCategory : Str(o, "cat"),
                    o.ContainsKey("b") ? (BuiltInCategory)Int(o, "b") : BuiltInCategory.INVALID, Str(o, "s"), Str(o, "l"), Int(o, "col"), Str(o, "t"), o.ContainsKey("w") ? Int(o, "w") : 35, Str(o, "cl"));
                i.IsEnabled = true.Equals(o["c"]);
                l.Add(i);
            }
            return l;
        }

        private static string Str(Dictionary<string, object> o, string k) { object v; return o.TryGetValue(k, out v) ? v as string ?? "" : ""; }

        protected override void OnPageMessage(string type, Dictionary<string, object> m)
        {
            try
            {
                switch (type)
                {
                    case "scan": Scan(Ids(m)); break;
                    case "rows": Keep(Rows(m)); break;
                    case "set": Preset(Rows(m), Str(m, "k") == "AIA"); break;
                    case "load": LoadSet(Rows(m)); break;
                    case "store": StoreSet(Rows(m)); break;
                    case "dir": string d = AskFolder(Str(m, "v")); if (d != null) { Dictionary<string, object> o = Msg("dir", null, false); o["v"] = d; Post(o); } break;
                    case "open": OpenFolder(Str(m, "v")); break;
                    case "export": Export(m); break;
                }
            }
            catch (Exception ex)
            {
                HDToolWeb.Log("Xuất CAD, " + type + " lỗi: " + ex);
                if (type == "scan") Found(null, ex.Message); else Say("Chưa làm được: " + ex.Message, true, false);
            }
        }

        private static List<string> Ids(Dictionary<string, object> m) { List<string> l = new List<string>(); foreach (object x in (List<object>)m["ids"]) l.Add((string)x); return l; }

        // ---- Bộ quy đổi ----

        private List<CadLayerMappingItem> Saved { get { if (_saved == null) _saved = LoadSaved(); return _saved; } }

        private void Keep(List<CadLayerMappingItem> rows)
        {
            _saved = CadExportMepService.MergeSaved(Saved, rows);
            StoreSaved(_saved);
        }

        /// <summary>Đưa kết quả dò lên bảng, kèm các dòng tự thêm. error khác null: báo lỗi, bảng chỉ còn dòng tự thêm.</summary>
        protected void Found(List<CadLayerMappingItem> rows, string error)
        {
            List<object> l = new List<object>();
            if (rows != null) foreach (CadLayerMappingItem m in rows) l.Add(Row(m));
            foreach (CadLayerMappingItem m in Saved) if (CadExportMepService.IsCustom(m)) l.Add(Row(m));
            Ui(delegate
            {
                Dictionary<string, object> d = Msg("map", error == null ? null : OneLine("Chưa dò được hệ thống: " + error), error != null);
                d["rows"] = l;
                Post(d);
            });
        }

        private void PostSet(List<CadLayerMappingItem> rows, string text)
        {
            Dictionary<string, object> d = Msg("set", text, false);
            d["rows"] = rows.ConvertAll<object>(Row);
            Post(d);
        }

        private void Preset(List<CadLayerMappingItem> rows, bool aia)
        {
            CadExportMepService.ApplyPreset(rows, aia);
            PostSet(rows, "Đã áp mẫu " + (aia ? "AIA NCS" : "TCVN MEP"));
        }

        private void LoadSet(List<CadLayerMappingItem> rows)
        {
            string path = AskOpen();
            if (path == null) return;
            string error;
            CadExportMepSettings s = CadExportMepSettings.LoadFromFile(path, out error);
            if (s == null || s.LayerMappings == null || s.LayerMappings.Count == 0) { Say("File này không phải bộ quy đổi layer của HDTOOL. " + error, true, false); return; }
            Dictionary<string, CadLayerMappingItem> by = new Dictionary<string, CadLayerMappingItem>();
            foreach (CadLayerMappingItem m in s.LayerMappings) by[CadExportMepService.KeyOf(m)] = m;
            int n = 0;
            HashSet<string> have = new HashSet<string>();
            foreach (CadLayerMappingItem r in rows)
            {
                CadLayerMappingItem m;
                have.Add(CadExportMepService.KeyOf(r));
                if (!by.TryGetValue(CadExportMepService.KeyOf(r), out m)) continue;
                r.TargetCadLayerName = m.TargetCadLayerName; r.ColorNumber = m.ColorNumber; r.Linetype = m.Linetype; r.Lineweight = m.Lineweight; r.IsEnabled = m.IsEnabled; n++;
            }
            foreach (CadLayerMappingItem m in s.LayerMappings) if (CadExportMepService.IsCustom(m) && have.Add(CadExportMepService.KeyOf(m))) rows.Add(m);
            Keep(CadExportMepService.MergeSaved(s.LayerMappings, rows)); // hệ thống chưa có trên bản vẽ này vẫn nhớ cho lần sau
            PostSet(rows, "Đã mở bộ quy đổi " + s.LayerMappings.Count + " hệ thống, " + n + " hệ thống có trên bản vẽ đang chọn");
        }

        private void StoreSet(List<CadLayerMappingItem> rows)
        {
            Keep(rows);
            string path = AskSave();
            if (path == null) return;
            CadExportMepSettings s = new CadExportMepSettings();
            s.PresetName = "HDTOOL"; s.LayerMappings = new List<CadLayerMappingItem>(Saved);
            string error;
            if (s.SaveToFile(path, out error)) Say("Đã lưu bộ quy đổi " + Saved.Count + " hệ thống ra " + path, false, false); else Say("Chưa lưu được: " + error, true, false);
        }

        // ---- Xuất ----

        private void Export(Dictionary<string, object> m)
        {
            if (_busy) return;
            List<CadLayerMappingItem> rows = Rows(m);
            CadExportMepSettings s = new CadExportMepSettings();
            s.TargetFolder = Str(m, "dir"); s.NamingRule = Int(m, "nm"); s.MergedViews = true.Equals(m["xref"]); s.OpenFolderAfter = true.Equals(m["open"]);
            string v = Str(m, "ver");
            s.CadVersion = v == "2010" ? ACADVersion.R2010 : v == "2013" ? ACADVersion.R2013 : ACADVersion.R2018;
            s.LayerMappings = rows;
            if (!Path.IsPathRooted(s.TargetFolder)) { Say("Thư mục lưu phải có đủ ổ đĩa, ví dụ D:\\Xuat CAD", true, false); return; }
            try { Directory.CreateDirectory(s.TargetFolder); }
            catch (Exception ex) { Say("Không tạo được thư mục lưu: " + ex.Message, true, false); return; }
            _busy = true;
            try { Execute(Ids(m), s); }
            catch (Exception ex) { HDToolWeb.Log("Xuất CAD lỗi: " + ex); Say("Chưa xuất được: " + ex.Message, true, true); }
        }

        /// <summary>Sau khi Revit xuất xong: đổi layer ở luồng phụ rồi báo. Đóng cửa sổ giữa chừng thì vẫn đổi hết file.</summary>
        protected void AfterExport(CadExportMepService.ExportReport r, CadExportMepSettings s)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int all = r.Files.Count;
                    if (r.Ok > 0 && all > 0) Step("Revit xuất xong, dùng được rồi. Đang đổi layer " + all + " file.");
                    CadExportMepService.RemapFiles(r, s.LayerMappings, delegate(int k) { Step("Revit xuất xong, dùng được rồi. Đang đổi layer, xong " + k + " / " + all + " file."); });
                }
                catch (Exception ex) { HDToolWeb.Log("Đổi layer lỗi: " + ex); r.Notes.Add("Đổi layer lỗi: " + ex.Message); }
                Say(CadExportMepService.Summary(r, s.TargetFolder), r.Ok == 0 || r.Failed.Count > 0 || r.Notes.Count > 0, true);
                if (r.Ok > 0 && s.OpenFolderAfter) Ui(delegate { OpenFolder(s.TargetFolder); });
            });
        }

        private void Step(string text) { Ui(delegate { Post(Msg("step", text, false)); }); }

        // ---- Chỗ đụng Revit, Windows và file nhớ: công cụ thử thay được ----

        protected virtual List<CadLayerMappingItem> LoadSaved()
        {
            string p = CadExportMepService.GetDefaultConfigFilePath();
            CadExportMepSettings s = File.Exists(p) ? CadExportMepSettings.LoadFromFile(p) : null;
            return s == null || s.LayerMappings == null ? new List<CadLayerMappingItem>() : s.LayerMappings;
        }
        protected virtual void StoreSaved(List<CadLayerMappingItem> l) { if (!CadExportMepService.AutoSaveDefaultConfig(l)) HDToolWeb.Log("Không ghi được bộ quy đổi layer"); }
        protected virtual bool HasAutoCad() { return !string.IsNullOrEmpty(SheetExportCadPdfService.FindAutoCadCoreConsole()); }
        protected virtual string AskFolder(string cur)
        {
            using (FolderBrowserDialog f = new FolderBrowserDialog())
            {
                f.Description = "Chọn thư mục lưu file CAD";
                if (Directory.Exists(cur)) f.SelectedPath = cur;
                return f.ShowDialog(this) == DialogResult.OK ? f.SelectedPath : null;
            }
        }
        protected virtual string AskOpen()
        {
            using (OpenFileDialog f = new OpenFileDialog()) { f.Title = "Mở Bộ Quy Đổi Layer"; f.Filter = "Bộ quy đổi layer (*.json)|*.json"; return f.ShowDialog(this) == DialogResult.OK ? f.FileName : null; }
        }
        protected virtual string AskSave()
        {
            using (SaveFileDialog f = new SaveFileDialog()) { f.Title = "Lưu Bộ Quy Đổi Layer"; f.Filter = "Bộ quy đổi layer (*.json)|*.json"; f.FileName = "HDTOOL_Bo_Quy_Doi_Layer.json"; return f.ShowDialog(this) == DialogResult.OK ? f.FileName : null; }
        }
        protected virtual void OpenFolder(string dir)
        {
            if (!Directory.Exists(dir)) { Say("Thư mục này chưa có: " + dir, true, false); return; }
            try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch (Exception ex) { HDToolWeb.Log("Mở thư mục lỗi: " + ex.Message); }
        }

        /// <summary>Quay lại cửa sổ sau khi đổi khung nhìn trong Revit: đọc lại mục Đang mở.</summary>
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (PageReady && !_busy) Refresh(false); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Refresh(bool force)
        {
            if (HDToolModelessHost.ExEvent == null) return;
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                try
                {
                    UIDocument u = app.ActiveUIDocument;
                    if (u != null && !IsDisposed && !_busy && (force || _ctx == null || KeyOf(u) != _ctx.Key)) ReadRevit(u);
                }
                catch (Exception ex) { HDToolWeb.Log("Đọc khung nhìn lỗi: " + ex); }
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Scan(List<string> ids)
        {
            if (ids.Count == 0) { Found(null, null); return; }
            if (HDToolModelessHost.ExEvent == null) { Found(null, NoApi); return; }
            HDToolModelessHost.Run(delegate
            {
                try
                {
                    if (_doc == null || !_doc.IsValidObject) { Found(null, "dự án này đã đóng"); return; }
                    Found(CadExportMepService.ScanVisibleMepSystemsInViews(_doc, Elements(ids), Saved), null);
                }
                catch (Exception ex) { HDToolWeb.Log("Dò hệ thống lỗi: " + ex); Found(null, ex.Message); }
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Execute(List<string> ids, CadExportMepSettings s)
        {
            if (HDToolModelessHost.ExEvent == null) { Say(NoApi, true, true); return; }
            HDToolModelessHost.Run(delegate
            {
                try
                {
                    if (_doc == null || !_doc.IsValidObject) { Say("Dự án này đã đóng nên chưa xuất gì.", true, true); return; }
                    AfterExport(CadExportMepService.ExportFiles(_doc, Elements(ids), s), s);
                }
                catch (Exception ex) { HDToolWeb.Log("Xuất CAD lỗi: " + ex); Say("Chưa xuất được: " + ex.Message, true, true); }
            });
        }

        private const string NoApi = "Revit chưa sẵn sàng. Đóng cửa sổ rồi mở lại từ Ribbon.";

        private List<ElementId> Elements(List<string> ids) { List<ElementId> l = new List<ElementId>(); foreach (string i in ids) { ElementId e; if (_ids.TryGetValue(i, out e)) l.Add(e); } return l; }

        private static string KeyOf(UIDocument u) { return u.Document.GetHashCode() + "|" + u.ActiveView.Id + "|" + u.ActiveView.Name; }

        private void ReadRevit(UIDocument u)
        {
            Document doc = u.Document;
            _doc = doc;
            Dictionary<string, ElementId> map = new Dictionary<string, ElementId>();
            CadLayerContext c = new CadLayerContext();
            c.Doc = doc.GetHashCode().ToString(); c.Key = KeyOf(u);
            foreach (CadExportTargetItem t in CadExportMepService.GetProjectSheetTargets(doc)) c.Sheets.Add(Target(map, t));
            foreach (CadExportTargetItem t in CadExportMepService.GetProjectViewTargets(doc))
            {
                RView v = doc.GetElement(t.Id) as RView;
                if (v == null || !CanExport(v)) continue;
                CadLayerTarget x = Target(map, t); x.Kind = CropAlignWebForm.KindOf(v); c.Views.Add(x);
            }
            c.Views.Sort(delegate(CadLayerTarget a, CadLayerTarget b) { int k = string.Compare(a.Kind, b.Kind, StringComparison.CurrentCultureIgnoreCase); return k != 0 ? k : ExportSheetListService.NativeCompare(a.Name, b.Name); });
            string act = u.ActiveView.Id.ToString();
            c.Active = c.Sheets.Find(t => t.Id == act) ?? c.Views.Find(t => t.Id == act);
            _ids.Clear(); foreach (KeyValuePair<string, ElementId> p in map) _ids[p.Key] = p.Value;
            if (InvokeRequired) Ui(delegate { Show(c); }); else Show(c);
        }

        private static CadLayerTarget Target(Dictionary<string, ElementId> map, CadExportTargetItem t)
        {
            CadLayerTarget x = new CadLayerTarget();
            x.Id = t.Id.ToString(); x.Number = t.ItemNumber; x.Name = t.ItemName;
            map[x.Id] = t.Id;
            return x;
        }

        /// <summary>Bảng thống kê, báo cáo, ảnh dựng không xuất ra DWG được.</summary>
        private static bool CanExport(RView v)
        {
            switch (v.ViewType)
            {
                case ViewType.FloorPlan: case ViewType.CeilingPlan: case ViewType.EngineeringPlan: case ViewType.AreaPlan: case ViewType.Section: case ViewType.Elevation:
                case ViewType.Detail: case ViewType.ThreeD: case ViewType.DraftingView: case ViewType.Legend: return true;
                default: return false;
            }
        }
    }
}
