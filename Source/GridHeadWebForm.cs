using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Cửa sổ Cỡ Đầu Trục Theo View kiểu WebView2 (V198). Đọc view và vẽ đầu trục vẫn dùng GridHeadService.</summary>
    public class GridHeadWebForm : HDToolRevitWebForm
    {
        protected List<GridHeadView> Views = new List<GridHeadView>();
        private GridHeadNative _native = new GridHeadNative();

        public static void Open(UIDocument uidoc, IntPtr hwnd)
        {
            Func<Form> old = delegate { return new GridHeadForm(uidoc); };
            OpenOne("gridhead", hwnd, delegate { return new GridHeadWebForm(old); }, old);
        }

        protected GridHeadWebForm(Func<Form> old) : base("gridhead", "HDTOOL - Cỡ Đầu Trục", new Size(1200, 780), old) { MinimumSize = new Size(900, 600); }

        protected override void Begin() { Load(true); }

        protected override void Command(string type, Dictionary<string, object> m)
        {
            if (Busy) return;
            Busy = true;
            switch (type)
            {
                case "load": Load(false); break;
                case "act": Pick(false); break;
                case "pick": Pick(true); break;
                case "apply":
                    double d, h; Num(Str(m, "d"), out d); Num(Str(m, "h"), out h);
                    HashSet<string> ids = new HashSet<string>(Texts(m, "ids")); string mode = Str(m, "mode");
                    List<GridHeadView> l = Views.Where(v => ids.Contains(v.Uid) && (mode == "new" || v.Custom)).ToList();
                    if (l.Count == 0) { Say("Không còn view nào để làm.", true); break; }
                    if (mode == "new" && (d < GridHeadCalc.MinDia || d > GridHeadCalc.MaxDia || h < 1 || h >= d)) { Say("Cỡ vòng hoặc cỡ chữ chưa đúng.", true); break; }
                    Apply(l, d, h, mode);
                    break;
                default: Busy = false; break;
            }
        }

        // ---------- Gửi xuống trang ----------

        /// <summary>Lựa chọn ở cửa sổ cũ, mang sang lần đầu.</summary>
        private static object[] OldChoices()
        {
            string dia = "7", th = "3,1", auto = "1";
            try
            {
                string f = Path.Combine(HDToolWeb.MemDir, "GridHead.txt");
                if (File.Exists(f)) foreach (string s in File.ReadAllLines(f))
                {
                    if (s.StartsWith("DIA=")) dia = s.Substring(4); else if (s.StartsWith("TH=")) th = s.Substring(3); else if (s.StartsWith("AUTO=")) auto = s.Substring(5);
                }
            }
            catch { }
            return L(dia, th, auto);
        }

        protected void SendViews(List<GridHeadView> views, GridHeadNative native, List<string> grids, List<string> tick, bool results, string msg, bool error)
        {
            Views = views; Busy = false;
            if (native != null) _native = native;
            Dictionary<string, object> names = null;
            if (grids != null)
            {
                Comparison<string> c = (a, b) => a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
                List<string> x = grids.Where(s => s.Length > 0 && (char.IsDigit(s[0]) || s[0] == 'X' || s[0] == 'x')).ToList(), y = grids.Except(x).ToList();
                x.Sort(c); y.Sort(c); names = O("x", x.Take(4).ToList(), "y", y.Take(3).ToList());
            }
            Post(O("t", "views", "rows", views.Select(v => (object)O("i", v.Uid, "s", v.Sheet, "n", v.Name, "k", v.Scale, "d", v.Dia, "h", v.Text, "res", v.Result, "ok", v.ResultOk)).ToList(),
                "nat", native == null ? null : O("d", native.Dia, "t", native.Text, "f", native.Font), "names", names, "tick", tick, "res", results, "old", OldChoices(), "msg", Clean(msg), "er", error));
        }

        // ---------- Phần chạy trong Revit ----------

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Load(bool first)
        {
            Do(first, delegate(UIApplication app, UIDocument u)
            {
                bool fresh = first && (Doc == null || !Doc.IsValidObject || !Doc.Equals(u.Document));
                Doc = u.Document;
                List<GridHeadView> v = GridHeadService.Views(Doc);
                SendViews(v, fresh ? GridHeadService.ReadNative(Doc) : null, GridHeadService.GridNames(Doc), first ? Active(u) : null, fresh,
                    v.Count == 0 ? "Dự án không có mặt bằng, mặt cắt nào." : "Tích view, chỉnh cỡ rồi bấm Áp dụng.", v.Count == 0);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private List<string> Active(UIDocument u)
        {
            List<string> r = new List<string>();
            ViewSheet s = u.ActiveView as ViewSheet;
            if (s != null) { foreach (ElementId i in s.GetAllPlacedViews()) { Element e = Doc.GetElement(i); if (GridHeadService.IsGridView(e as Autodesk.Revit.DB.View)) r.Add(e.UniqueId); } }
            else if (GridHeadService.IsGridView(u.ActiveView)) r.Add(u.ActiveView.UniqueId);
            return r;
        }

        private class PortFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) { return e is Viewport; }
            public bool AllowReference(Reference r, XYZ p) { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Pick(bool onSheet)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                List<string> ids = null;
                if (!onSheet)
                {
                    ids = Active(u);
                    if (ids.Count == 0) { Say("View đang mở không phải mặt bằng, mặt cắt, mặt đứng hoặc sheet có các view đó.", true); return; }
                }
                else
                {
                    if (!(u.ActiveView is ViewSheet)) { Say("Mở một sheet trong Revit rồi bấm lại.", true); return; }
                    Element v = null;
                    Aside(delegate
                    {
                        Viewport p = Doc.GetElement(u.Selection.PickObject(ObjectType.Element, new PortFilter(), "HDTOOL: bấm vào khung view cần chỉnh cỡ đầu trục")) as Viewport;
                        if (p != null) v = Doc.GetElement(p.ViewId);
                    });
                    if (!GridHeadService.IsGridView(v as Autodesk.Revit.DB.View)) { Say("Khung này không phải mặt bằng, mặt cắt hay mặt đứng.", true); return; }
                    ids = new List<string> { v.UniqueId };
                }
                SendViews(GridHeadService.Views(Doc), null, null, ids, false, "Đã tích " + ids.Count + " view.", false);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Apply(List<GridHeadView> list, double dia, double text, string mode)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                string err = null;
                foreach (GridHeadView v in list) v.Result = "";
                try { GridHeadService.Run(Doc, list, dia, text, _native.Font, mode == "upd", mode == "org"); u.RefreshActiveView(); }
                catch (Exception ex) { err = ex.Message; foreach (GridHeadView v in list) v.Result = ""; }
                List<GridHeadView> now = GridHeadService.Views(Doc);
                Finish(now, list, mode, err);
            });
        }

        /// <summary>Ghép kết quả từng view vào danh sách vừa đọc lại rồi báo.</summary>
        protected void Finish(List<GridHeadView> now, List<GridHeadView> list, string mode, string err)
        {
            Dictionary<string, GridHeadView> done = list.ToDictionary(v => v.Uid);
            foreach (GridHeadView v in now) { GridHeadView o; if (done.TryGetValue(v.Uid, out o)) { v.Result = o.Result; v.ResultOk = o.ResultOk; } }
            int bad = list.Count(v => v.Result.Length > 0 && !v.ResultOk), good = list.Count - bad;
            string msg = err != null ? "Chưa làm được: " + err : bad > 0 ? "Xong " + good + " view, " + bad + " view chưa được. Xem cột Tình trạng."
                : (mode == "org" ? "Đã trả đầu trục gốc cho " : mode == "upd" ? "Đã cập nhật " : "Đã đổi cỡ đầu trục ") + good + " view. Undo một lần là quay lại.";
            SendViews(now, null, null, null, true, msg, err != null || bad > 0);
        }
    }
}
