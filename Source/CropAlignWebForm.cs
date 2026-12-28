using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
    /// <summary>Một khung nhìn trong danh sách bên trái. Grid / Level là số trục / level, null = khung nhìn không căn được loại đó.</summary>
    public class CropAlignView
    {
        public string Id, Name, Kind;
        public int Scale;
        public bool Crop, Plan, Checked = true; // Plan: mặt bằng, căn được mặt cắt
        public int? Grid, Level;
    }

    /// <summary>Những gì đang mở trong Revit lúc đọc.</summary>
    public class CropAlignContext
    {
        public string Name = "", Key = "", ViewKey = "";
        public bool Sheet, Keep;
        public int Pre; // số level đang chọn sẵn
        public readonly List<CropAlignView> Views = new List<CropAlignView>();
    }

    /// <summary>Lệnh trang gửi về.</summary>
    public class CropAlignJob
    {
        public string Panel;
        public bool Pick, Pre;
        public readonly List<string> Ids = new List<string>();
        public double Top, Bottom, Left, Right, Pad;
        public bool STop, SBottom, SLeft, SRight, TwoD, Inside, Link, Mep, Visible, Section;
    }

    /// <summary>Lệnh của thẻ Mặt cắt. Mode: go, upd, org.</summary>
    public class SectionMarkJob
    {
        public string Mode, View;
        public readonly List<string> Ids = new List<string>();
        public SectionMarkStyle Style = new SectionMarkStyle();
        public readonly Dictionary<string, double> Far = new Dictionary<string, double>();
        public readonly Dictionary<string, double[]> Ext = new Dictionary<string, double[]>(); // kéo dài thêm hai đầu theo từng mặt cắt
    }

    /// <summary>Căn Chỉnh Khung Nhìn (V193, mẫu PreviewStudio/HDTool_CanChinh.html): gộp Khung Crop, Lưới trục, Level, Mặt cắt.
    /// Phần tính và ghi Revit vẫn là AutoCropService, GridCropService, LevelCropService, SectionMarkService. Máy không chạy được WebView2 thì mở form cũ của đúng công cụ.</summary>
    public class CropAlignWebForm : HDToolWebForm
    {
        private static Form _instance;
        private Document _doc;
        private readonly Dictionary<string, ElementId> _ids = new Dictionary<string, ElementId>();
        private CropAlignContext _ctx;
        private string _tab;
        private bool _busy;

        /// <param name="tab">crop, grid, level; null = tự chọn theo khung nhìn đang mở.</param>
        public static void Open(UIDocument uidoc, IntPtr hwnd, string tab)
        {
            HDToolModelessHost.EnsureInitialized();
            bool auto = tab == null;
            if (auto) tab = LevelCropService.IsViewApplicable(uidoc.ActiveView) ? "level" : uidoc.ActiveView is ViewSheet || GridCropService.IsPlanView(uidoc.ActiveView) ? "grid" : "crop";
            CropAlignWebForm w = _instance as CropAlignWebForm;
            if (w != null && !w.IsDisposed)
            {
                w.ReadRevit(uidoc, tab);
                HDToolModelessHost.ShowModeless(w, hwnd);
                return;
            }
            if (_instance != null && !_instance.IsDisposed) _instance.Close();
            Func<Form> old = delegate
            {
                if (auto) return new CropAlignOptionForm(uidoc);
                if (tab == "crop") return new AutoCropForm(uidoc, HDToolModelessHost.ExEvent, HDToolModelessHost.Handler);
                if (tab == "level") return new LevelCropForm(uidoc, SelectedLevels(uidoc));
                return new GridCropForm(uidoc, HDToolModelessHost.ExEvent, HDToolModelessHost.Handler);
            };
            Form f = HDToolWeb.CreateForm(delegate { CropAlignWebForm n = new CropAlignWebForm(old); n.ReadRevit(uidoc, tab); return n; }, old);
            _instance = f;
            f.FormClosed += delegate { if (_instance == f) _instance = null; };
            HDToolModelessHost.ShowModeless(f, hwnd);
        }

        protected CropAlignWebForm(Func<Form> old) : base("cropalign", "HDTOOL - Căn Chỉnh Khung Nhìn", new Size(1120, 720), old) { }

        // ---- Trang <-> C# ----

        /// <summary>Đưa dữ liệu mới lên trang (trang chưa lên thì chờ OnPageReady).</summary>
        protected void Show(CropAlignContext c, string tab)
        {
            c.Keep = _ctx != null && _ctx.ViewKey == c.ViewKey && c.Keep;
            _ctx = c;
            if (tab != null) _tab = tab;
            if (PageReady) Send();
        }

        private void Send()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["t"] = "ctx"; d["name"] = _ctx.Name; d["sheet"] = _ctx.Sheet; d["pre"] = _ctx.Pre; d["p"] = _tab; d["keep"] = _ctx.Keep;
            List<object> l = new List<object>();
            foreach (CropAlignView v in _ctx.Views)
            {
                Dictionary<string, object> o = new Dictionary<string, object>();
                o["id"] = v.Id; o["n"] = v.Name; o["k"] = v.Kind; o["sc"] = v.Scale; o["c"] = v.Checked;
                o["crop"] = v.Crop ? (object)-1 : null; // -1: trang hỏi số đối tượng sau (đếm chậm)
                o["grid"] = v.Grid.HasValue ? (object)v.Grid.Value : null; o["level"] = v.Level.HasValue ? (object)v.Level.Value : null; o["section"] = v.Plan ? (object)-1 : null;
                l.Add(o);
            }
            d["views"] = l;
            _tab = null; // lần đọc lại sau giữ thẻ người dùng đang mở
            Post(d);
        }

        protected override void OnPageReady() { if (_ctx != null) Send(); }

        /// <summary>Báo kết quả và mở khóa trang. kind: "ok", "bad", "" (chỉ báo).</summary>
        protected void Say(string text, string kind)
        {
            text = Regex.Replace((text ?? "").Trim(), @"\s*[\r\n]+\s*", " ");
            if (text.Length > 260) text = text.Substring(0, 257) + "...";
            Ui(delegate
            {
                _busy = false;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["t"] = "say"; d["m"] = text; d["k"] = kind;
                Post(d);
            });
        }

        protected override void OnPageMessage(string type, Dictionary<string, object> m)
        {
            if (type == "ref") { Refresh(true); return; }
            if (type == "dem") { Count(Texts(m, "ids"), Int(m, "link") == 1, Int(m, "mep") == 1); return; }
            if (type == "mc") { Sections(m["id"] as string); return; }
            if ((type != "run" && type != "pick" && type != "sec") || _busy) return;
            _busy = true;
            try { if (type == "sec") ExecuteSection(SecJob(m)); else Execute(Job(m, type == "pick")); }
            catch (Exception ex) { HDToolWeb.Log("Căn chỉnh lỗi: " + ex); Say("Chưa làm được: " + ex.Message, "bad"); }
        }

        private static List<string> Texts(Dictionary<string, object> m, string k)
        {
            List<string> l = new List<string>(); object v;
            System.Collections.IEnumerable e = m.TryGetValue(k, out v) ? v as System.Collections.IEnumerable : null;
            if (e != null) foreach (object x in e) if (x is string) l.Add((string)x);
            return l;
        }

        private static CropAlignJob Job(Dictionary<string, object> m, bool pick)
        {
            CropAlignJob j = new CropAlignJob();
            j.Panel = m["p"] as string; j.Pick = pick; j.Pre = Int(m, "pre") == 1; j.Ids.AddRange(Texts(m, "ids"));
            Dictionary<string, object> o = (Dictionary<string, object>)m["o"];
            if (j.Panel == "crop")
            {
                j.Pad = Int(o, "pad"); j.Inside = Int(o, "inside") == 1; j.Link = Int(o, "link") == 1; j.Mep = Int(o, "mep") == 1; j.Visible = Int(o, "vis") == 1; j.Section = Int(o, "sec") == 1;
                return j;
            }
            Dictionary<string, object> v = (Dictionary<string, object>)o["v"], s = (Dictionary<string, object>)o["s"];
            j.Top = Int(v, "t"); j.Bottom = Int(v, "b"); j.Left = Int(v, "l"); j.Right = Int(v, "r");
            j.STop = Int(s, "t") == 1; j.SBottom = Int(s, "b") == 1; j.SLeft = Int(s, "l") == 1; j.SRight = Int(s, "r") == 1;
            j.TwoD = Int(o, "d2") == 1;
            return j;
        }

        private static double Num(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v is double ? (double)v : 0; }

        private static SectionMarkJob SecJob(Dictionary<string, object> m)
        {
            SectionMarkJob j = new SectionMarkJob(); j.Mode = m["m"] as string; j.View = m["v"] as string; j.Ids.AddRange(Texts(m, "ids"));
            Dictionary<string, object> o = (Dictionary<string, object>)m["o"], e = (Dictionary<string, object>)o["e"]; SectionMarkStyle s = j.Style;
            s.Dia = Math.Max(SectionMarkCalc.MinDia, Math.Min(SectionMarkCalc.MaxDia, Num(o, "D"))); s.E = new double[] { Num(e, "l"), Num(e, "r"), Num(e, "t"), Num(e, "b") };
            string z = o["z"] as string, c = (o["c"] as string ?? "").TrimStart('#'); int rgb;
            s.Zone = z == "gach" || z == "net" || z == "tat" ? z : "to"; if (c.Length == 6 && int.TryParse(c, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out rgb)) s.Color = rgb;
            s.Label = Int(o, "lab") == 1; string chu = o.ContainsKey("txt") ? o["txt"] as string : null; s.Text = chu == "mot" || chu == "so" ? chu : "ten"; s.Wide = Int(o, "wide") == 1;
            foreach (KeyValuePair<string, object> f in (Dictionary<string, object>)m["far"]) if (f.Value is double && (double)f.Value >= 10) j.Far[f.Key] = (double)f.Value;
            if (o.ContainsKey("len") && o["len"] as string == "sec")
            {
                s.X = new double[2];
                foreach (KeyValuePair<string, object> f in (Dictionary<string, object>)m["ext"]) { Dictionary<string, object> x = f.Value as Dictionary<string, object>; if (x != null) j.Ext[f.Key] = new double[] { Num(x, "a"), Num(x, "b") }; }
            }
            return j;
        }

        /// <summary>Đưa mặt cắt, lưới trục, vật nền của một mặt bằng lên trang.</summary>
        protected void ShowSections(SectionMarkPlan p)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["t"] = "mc"; d["id"] = p.ViewId; d["err"] = p.Error; d["w"] = Math.Round(p.W, 1); d["h"] = Math.Round(p.H, 1); d["scale"] = p.Scale; d["lv"] = Math.Round(p.Level);
            List<object> s = new List<object>(), g = new List<object>(), o = new List<object>();
            foreach (SectionMarkItem i in p.Items)
            {
                Dictionary<string, object> x = new Dictionary<string, object>();
                x["id"] = i.Id; x["n"] = i.Name; x["dn"] = i.Detail; x["fn"] = i.Font.Name; x["fb"] = i.Font.Bold; x["fi"] = i.Font.Italic; x["fc"] = i.Font.Color == 0 ? null : "#" + ((i.Font.Color & 255) << 16 | i.Font.Color & 0xFF00 | i.Font.Color >> 16 & 255).ToString("X6"); x["sh"] = i.Sheet; x["px"] = Math.Round(i.Px, 2); x["py"] = Math.Round(i.Py, 2);
                x["ux"] = Math.Round(i.Ux, 9); x["uy"] = Math.Round(i.Uy, 9); x["vx"] = Math.Round(i.Vx, 9); x["vy"] = Math.Round(i.Vy, 9); x["a0"] = Math.Round(i.A0, 1); x["a1"] = Math.Round(i.A1, 1); x["f"] = i.Far; x["lk"] = i.Lock; x["no"] = i.Note;
                if (i.Mine != null)
                {
                    Dictionary<string, object> y = new Dictionary<string, object>(), e = new Dictionary<string, object>(); SectionMarkStyle m = i.Mine;
                    e["l"] = m.E[0]; e["r"] = m.E[1]; e["t"] = m.E[2]; e["b"] = m.E[3]; y["D"] = m.Dia; y["e"] = e; y["z"] = m.Zone; y["c"] = "#" + m.Color.ToString("X6"); y["lab"] = m.Label; y["txt"] = m.Text; y["wide"] = m.Wide; if (m.X != null) y["x"] = new List<object> { m.X[0], m.X[1] }; x["my"] = y;
                }
                s.Add(x);
            }
            foreach (SectionMarkGrid i in p.Grids) { Dictionary<string, object> x = new Dictionary<string, object>(); x["n"] = i.Name; x["l"] = Tron(i.L); g.Add(x); }
            foreach (SectionMarkObj i in p.Objs) { Dictionary<string, object> x = new Dictionary<string, object>(); x["k"] = i.Kind; x["q"] = Tron(i.Q); x["z"] = Tron(new double[] { i.Z0, i.Z1 }); o.Add(x); }
            d["s"] = s; d["g"] = g; d["o"] = o;
            Ui(delegate { Post(d); });
        }
        private static double[] Tron(double[] a) { double[] r = new double[a.Length]; for (int i = 0; i < a.Length; i++) r[i] = Math.Round(a[i]); return r; }

        /// <summary>Quay lại cửa sổ sau khi đổi khung nhìn hoặc chọn đối tượng khác trong Revit: đọc lại, giữ dấu tích nếu vẫn khung nhìn đó.</summary>
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (PageReady && !_busy) Refresh(false);
        }

        // ---- Sáu chỗ đụng Revit, công cụ thử thay được ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Refresh(bool force)
        {
            if (HDToolModelessHost.ExEvent == null) { if (force) Say(NoApi, "bad"); return; }
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                try
                {
                    UIDocument u = app.ActiveUIDocument;
                    if (u == null || IsDisposed || _busy) return;
                    if (force || _ctx == null || KeyOf(u) != _ctx.Key) ReadRevit(u, null);
                }
                catch (Exception ex) { HDToolWeb.Log("Đọc khung nhìn lỗi: " + ex); if (force) Say("Chưa đọc được khung nhìn: " + ex.Message, "bad"); }
            });
        }

        /// <summary>Đếm đối tượng cho thẻ Khung Crop. Quá 1,5 giây thì để trống các khung nhìn còn lại, không bắt người dùng chờ.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Count(List<string> ids, bool link, bool mep)
        {
            if (HDToolModelessHost.ExEvent == null) return;
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                Dictionary<string, object> n = new Dictionary<string, object>();
                Stopwatch k = Stopwatch.StartNew();
                foreach (RView v in ViewsOf(ids))
                {
                    if (k.ElapsedMilliseconds > 1500) break;
                    try { n[v.Id.ToString()] = AutoCropService.GetModelElementsInView(_doc, v, null, link, mep).Count; } catch { }
                }
                Ui(delegate { PostCount(n); });
            });
        }
        protected void PostCount(Dictionary<string, object> n)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["t"] = "dem"; d["n"] = n; Post(d);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Sections(string id)
        {
            SectionMarkPlan none = new SectionMarkPlan(); none.ViewId = id;
            if (HDToolModelessHost.ExEvent == null) { none.Error = NoApi; ShowSections(none); return; }
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                try { ReadSections(id); }
                catch (Exception ex) { HDToolWeb.Log("Đọc mặt cắt lỗi: " + ex); none.Error = "Chưa đọc được mặt cắt: " + ex.Message; ShowSections(none); }
            });
        }
        private void ReadSections(string id)
        {
            List<string> one = new List<string>(); one.Add(id); List<RView> l = ViewsOf(one);
            if (l.Count > 0) { ShowSections(SectionMarkService.Read(_doc, l[0])); return; }
            SectionMarkPlan p = new SectionMarkPlan(); p.ViewId = id; p.Error = "Mặt bằng không còn trong dự án. Bấm Làm mới."; ShowSections(p);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void ExecuteSection(SectionMarkJob j)
        {
            if (HDToolModelessHost.ExEvent == null) { Say(NoApi, "bad"); return; }
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                try
                {
                    UIDocument u = app.ActiveUIDocument; List<string> one = new List<string>(); one.Add(j.View);
                    if (u == null || _doc == null || !_doc.IsValidObject || !u.Document.Equals(_doc)) { Say("Revit đang mở dự án khác. Bấm Làm mới rồi thử lại.", "bad"); return; }
                    List<RView> l = ViewsOf(one); if (l.Count == 0) { Say("Mặt bằng không còn trong dự án. Bấm Làm mới.", "bad"); return; }
                    bool ok; string t = SectionMarkService.Run(_doc, l[0], j.Mode, j.Ids, j.Style, j.Far, j.Ext, out ok);
                    try { u.RefreshActiveView(); } catch { }
                    try { ReadSections(j.View); } catch (Exception ex) { HDToolWeb.Log("Đọc lại mặt cắt lỗi: " + ex); }
                    Say(t, ok ? "ok" : "bad");
                }
                catch (Exception ex) { HDToolWeb.Log("Căn mặt cắt lỗi: " + ex); Say("Chưa làm được: " + ex.Message, "bad"); }
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Execute(CropAlignJob j)
        {
            if (HDToolModelessHost.ExEvent == null) { Say(NoApi, "bad"); return; }
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                try
                {
                    UIDocument u = app.ActiveUIDocument;
                    if (u == null || _doc == null || !_doc.IsValidObject || !u.Document.Equals(_doc)) { Say("Revit đang mở dự án khác. Bấm Làm mới rồi thử lại.", "bad"); return; }
                    if (j.Pick) PickRun(u, j);
                    else
                    {
                        List<RView> l = ViewsOf(j.Ids);
                        if (l.Count == 0) Say("Khung nhìn không còn trong dự án. Bấm Làm mới.", "bad"); else Apply(u, j, l);
                    }
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { Say("Đã hủy chọn", ""); }
                catch (Exception ex) { HDToolWeb.Log("Căn chỉnh lỗi: " + ex); Say("Chưa làm được: " + ex.Message, "bad"); }
            });
        }

        private const string NoApi = "Revit chưa sẵn sàng. Đóng cửa sổ rồi mở lại từ Ribbon.";

        // ---- Đọc Revit ----

        private void ReadRevit(UIDocument u, string tab)
        {
            Document doc = u.Document;
            if (_doc == null || !_doc.Equals(doc)) _ids.Clear();
            _doc = doc;
            RView act = u.ActiveView;
            ViewSheet sheet = act as ViewSheet;
            CropAlignContext c = new CropAlignContext();
            c.Key = KeyOf(u); c.ViewKey = ViewKeyOf(u); c.Sheet = sheet != null; c.Pre = SelectedLevels(u).Count;
            c.Name = sheet != null ? sheet.SheetNumber + " " + sheet.Name : act.Name;
            Dictionary<string, CropAlignView> by = new Dictionary<string, CropAlignView>();
            if (sheet != null) foreach (RView v in AutoCropService.GetCropableViewsOnSheet(doc, sheet)) Item(c, by, v).Crop = true;
            else if (CanCrop(act)) Item(c, by, act).Crop = true;
            foreach (RView v in GridCropService.GetApplicablePlanViews(u)) { CropAlignView i = Item(c, by, v); i.Grid = GridCropService.GetAllGridsInView(doc, v).Count; i.Plan = GridCropService.IsPlanView(v); }
            foreach (RView v in LevelCropService.GetApplicableViewsInContext(u)) Item(c, by, v).Level = LevelCropService.GetAllLevelsInView(doc, v).Count;
            string first = act.Id.ToString();
            c.Views.Sort(delegate(CropAlignView a, CropAlignView b)
            {
                if ((a.Id == first) != (b.Id == first)) return a.Id == first ? -1 : 1;
                return ExportSheetListService.NativeCompare(a.Name, b.Name);
            });
            // Đang chọn khung nhìn trên trang in thì chỉ tích các khung nhìn đó
            HashSet<string> sel = new HashSet<string>();
            if (sheet != null) foreach (ElementId id in u.Selection.GetElementIds()) { Viewport vp = doc.GetElement(id) as Viewport; if (vp != null) sel.Add(vp.ViewId.ToString()); }
            if (sel.Count > 0) foreach (CropAlignView v in c.Views) v.Checked = sel.Contains(v.Id);
            c.Keep = sel.Count == 0;
            if (InvokeRequired) Ui(delegate { Show(c, tab); }); else Show(c, tab);
        }

        private CropAlignView Item(CropAlignContext c, Dictionary<string, CropAlignView> by, RView v)
        {
            string k = v.Id.ToString();
            CropAlignView i;
            if (by.TryGetValue(k, out i)) return i;
            i = new CropAlignView();
            i.Id = k; i.Name = v.Name; i.Kind = KindOf(v);
            try { i.Scale = v.Scale; } catch { }
            by[k] = i; _ids[k] = v.Id; c.Views.Add(i);
            return i;
        }

        private static bool CanCrop(RView v) { return !v.IsTemplate && (v.ViewType == ViewType.ThreeD || GridCropService.IsViewApplicableForGrids(v)); }

        internal static string KindOf(RView v)
        {
            switch (v.ViewType)
            {
                case ViewType.FloorPlan: return "Mặt bằng";
                case ViewType.CeilingPlan: return "Mặt bằng trần";
                case ViewType.EngineeringPlan: return "Mặt bằng kết cấu";
                case ViewType.AreaPlan: return "Mặt bằng diện tích";
                case ViewType.Section: return "Mặt cắt";
                case ViewType.Elevation: return "Mặt đứng";
                case ViewType.Detail: return "Chi tiết";
                case ViewType.ThreeD: return "View 3D";
                case ViewType.DraftingView: return "Bản vẽ phác";
                case ViewType.Legend: return "Chú thích";
                default: return v.ViewType.ToString();
            }
        }

        private static string ViewKeyOf(UIDocument u) { return u.Document.GetHashCode() + "|" + u.ActiveView.Id; }

        /// <summary>Khung nhìn đang mở + khung nhìn / level đang chọn: khác đi thì danh sách phải đọc lại.</summary>
        private static string KeyOf(UIDocument u)
        {
            List<string> l = new List<string>();
            foreach (ElementId id in u.Selection.GetElementIds())
            {
                Element e = u.Document.GetElement(id);
                if (e is Viewport || e is Level) l.Add(id.ToString());
            }
            l.Sort(StringComparer.Ordinal);
            return ViewKeyOf(u) + "|" + string.Join(",", l.ToArray());
        }

        private static List<Level> SelectedLevels(UIDocument u)
        {
            List<Level> l = new List<Level>();
            foreach (ElementId id in u.Selection.GetElementIds()) { Level v = u.Document.GetElement(id) as Level; if (v != null) l.Add(v); }
            return l;
        }

        private List<RView> ViewsOf(List<string> ids)
        {
            List<RView> l = new List<RView>(); ElementId id;
            if (_doc == null || !_doc.IsValidObject) return l;
            foreach (string s in ids) { RView v = _ids.TryGetValue(s, out id) ? _doc.GetElement(id) as RView : null; if (v != null) l.Add(v); }
            return l;
        }

        // ---- Ghi Revit ----

        private void Apply(UIDocument u, CropAlignJob j, List<RView> views)
        {
            string msg; int n;
            if (j.Panel == "crop")
            {
                // Như bản cũ: ngoài trang in, đang chọn sẵn đối tượng thì ôm theo đối tượng đó
                ICollection<ElementId> sel = null;
                if (views.Count == 1 && views[0].Id == u.ActiveView.Id) { sel = u.Selection.GetElementIds(); if (sel.Count == 0) sel = null; }
                Crop(u, j, views, sel, sel == null ? "" : " theo " + sel.Count + " đối tượng đang chọn");
                return;
            }
            if (j.Panel == "grid") n = GridCropService.AdjustMultiplePlanViews(_doc, views, j.Top, j.Bottom, j.Left, j.Right, j.TwoD, j.STop, j.SBottom, j.SLeft, j.SRight, out msg);
            else n = LevelCropService.AdjustMultipleViews(_doc, views, j.Left, j.Right, j.TwoD, j.SLeft, j.SRight, out msg);
            try { u.RefreshActiveView(); } catch { }
            string text = Summary(j.Panel, n, views.Count, msg);
            Say(text, n > 0 ? "ok" : "bad");
        }

        /// <summary>Câu báo kết quả căn trục / level; lấy số khung nhìn thật sự đã đổi từ báo cáo của phần xử lý.</summary>
        public static string Summary(string panel, int n, int asked, string msg)
        {
            string unit = panel == "grid" ? "trục" : "level";
            if (n <= 0) return string.IsNullOrEmpty(msg) ? "Không có " + unit + " nào căn được" : msg;
            Match m = Regex.Match(msg ?? "", @"Trong (\d+) View");
            int done = m.Success ? int.Parse(m.Groups[1].Value) : asked;
            return "Đã căn " + n + " " + unit + " trong " + done + " khung nhìn" + (done < asked ? ", " + (asked - done) + " khung nhìn không có " + unit + " căn được" : "");
        }

        private void Crop(UIDocument u, CropAlignJob j, List<RView> views, ICollection<ElementId> sel, string note)
        {
            string msg;
            int n = AutoCropService.ApplyAutoCropToViews(u, views, out msg, j.Pad, j.Link, j.Mep, j.Inside, j.Section, j.Visible, sel);
            if (n <= 0) { Say(msg, "bad"); return; }
            int k = (msg ?? "").IndexOf("Lưu ý:", StringComparison.Ordinal);
            Say("Đã ôm khít " + n + " khung nhìn" + note + ", chừa " + j.Pad + " mm" + (n < views.Count ? ". Còn " + (views.Count - n) + " khung nhìn chưa được" + (k >= 0 ? ": " + msg.Substring(k + 6) : "") : ""), n < views.Count ? "bad" : "ok");
        }

        /// <summary>Chọn trên bản vẽ: cửa sổ ẩn trong lúc chọn, luôn hiện lại kể cả khi hủy hoặc lỗi.</summary>
        private void PickRun(UIDocument u, CropAlignJob j)
        {
            RView act = u.ActiveView;
            bool sheet = act is ViewSheet;
            if (!sheet && !(j.Panel == "crop" ? CanCrop(act) : j.Panel == "grid" ? GridCropService.IsViewApplicableForGrids(act) : LevelCropService.IsViewApplicable(act)))
            {
                Say("Khung nhìn đang mở không dùng được cho việc này. Mở đúng khung nhìn rồi thử lại.", "bad");
                return;
            }
            string msg; int n;
            if (j.Panel == "level" && !sheet && j.Pre)
            {
                List<Level> pre = SelectedLevels(u);
                if (pre.Count > 0) { n = LevelCropService.AdjustLevels(_doc, act, pre, j.Left, j.Right, j.TwoD, j.SLeft, j.SRight, out msg); PickDone(u, "level", n, msg); return; }
            }
            IList<Reference> refs;
            Hide();
            try
            {
                if (sheet) refs = u.Selection.PickObjects(ObjectType.Element, new GridSelectionFilter(true), "HDTOOL: chọn các khung nhìn trên trang in rồi bấm Finish");
                else if (j.Panel == "crop") refs = u.Selection.PickObjects(ObjectType.Element, "HDTOOL: chọn các đối tượng cần khung Crop ôm quanh rồi bấm Finish");
                else if (j.Panel == "grid") refs = u.Selection.PickObjects(ObjectType.Element, new GridSelectionFilter(false), "HDTOOL: chọn các trục, hoặc khung Crop để căn tất cả trục, rồi bấm Finish");
                else refs = u.Selection.PickObjects(ObjectType.Element, new LevelSelectionFilter(false), "HDTOOL: chọn các level cần căn rồi bấm Finish");
            }
            finally { if (!IsDisposed) { Show(); BringToFront(); Activate(); } }
            if (refs == null || refs.Count == 0) { Say("Chưa chọn gì", ""); return; }

            if (sheet)
            {
                HashSet<ElementId> can = new HashSet<ElementId>();
                foreach (RView v in AutoCropService.GetCropableViewsOnSheet(_doc, (ViewSheet)act)) if (j.Panel == "crop" || (j.Panel == "grid" ? GridCropService.IsViewApplicableForGrids(v) : LevelCropService.IsViewApplicable(v))) can.Add(v.Id);
                List<RView> l = new List<RView>();
                foreach (Reference r in refs) { Viewport vp = _doc.GetElement(r) as Viewport; if (vp != null && can.Remove(vp.ViewId)) l.Add((RView)_doc.GetElement(vp.ViewId)); }
                if (l.Count == 0) Say("Khung nhìn vừa chọn không căn được " + (j.Panel == "crop" ? "khung Crop" : j.Panel == "grid" ? "lưới trục" : "level"), "bad");
                else if (j.Panel == "crop") Crop(u, j, l, null, "");
                else Apply(u, j, l);
                return;
            }
            if (j.Panel == "crop")
            {
                List<ElementId> ids = new List<ElementId>();
                foreach (Reference r in refs) ids.Add(r.ElementId);
                List<RView> one = new List<RView>(); one.Add(act);
                Crop(u, j, one, ids, " theo " + ids.Count + " đối tượng vừa chọn");
            }
            else if (j.Panel == "grid")
            {
                List<Grid> gs = new List<Grid>(); bool all = false;
                foreach (Reference r in refs) { Grid g = _doc.GetElement(r) as Grid; if (g != null) gs.Add(g); else all = true; }
                if (all) foreach (Grid g in GridCropService.GetAllGridsInView(_doc, act)) { bool has = false; foreach (Grid x in gs) if (x.Id == g.Id) has = true; if (!has) gs.Add(g); }
                n = GridCropService.AdjustGrids(_doc, act, gs, j.Top, j.Bottom, j.Left, j.Right, j.TwoD, j.STop, j.SBottom, j.SLeft, j.SRight, out msg);
                PickDone(u, "grid", n, msg);
            }
            else
            {
                List<Level> ls = new List<Level>();
                foreach (Reference r in refs) { Level l = _doc.GetElement(r) as Level; if (l != null) ls.Add(l); }
                n = LevelCropService.AdjustLevels(_doc, act, ls, j.Left, j.Right, j.TwoD, j.SLeft, j.SRight, out msg);
                PickDone(u, "level", n, msg);
            }
        }

        private void PickDone(UIDocument u, string panel, int n, string msg)
        {
            try { u.RefreshActiveView(); } catch { }
            Say(Summary(panel, n, 1, n > 0 ? "" : msg), n > 0 ? "ok" : "bad");
        }
    }
}
