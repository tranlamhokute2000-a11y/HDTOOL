using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Cửa sổ Dựng Cầu Thang Bộ (WebView2, V199). Chia bậc, vế, chiếu nghỉ tính trên trang; StairPlan kiểm lại, StairBuilder dựng.</summary>
    public class StairWebForm : HDToolRevitWebForm
    {
        private const double MM = 304.8;
        protected StairSpot Spot;
        private List<ElementId> _built = new List<ElementId>();

        public static void Open(UIDocument uidoc, IntPtr hwnd)
        {
            Func<Form> old = delegate { return new StairNoWebForm(); };
            OpenOne("stair", hwnd, delegate { return new StairWebForm(old); }, old);
        }

        protected StairWebForm(Func<Form> old) : base("stair", "HDTOOL - Dựng Cầu Thang Bộ", new Size(1400, 900), old) { MinimumSize = new Size(1000, 700); }

        protected override void Begin() { Busy = true; Load(); }

        protected override void Command(string type, Dictionary<string, object> m)
        {
            if (Busy) return;
            Busy = true;
            switch (type)
            {
                case "pick": Pick(); break;
                case "sel": SelectBuilt(); break;
                case "build": ReadBuild(m); break;
                default: Busy = false; break;
            }
        }

        // ---------- Đọc dữ liệu trang gửi ----------

        private static double Need(Dictionary<string, object> m, string k)
        {
            double v; if (!Num(Str(m, k), out v)) throw new InvalidOperationException("thiếu số " + k); return v;
        }
        private static List<Dictionary<string, object>> Maps(Dictionary<string, object> m, string k)
        {
            object v; IEnumerable e = m.TryGetValue(k, out v) && !(v is string) ? v as IEnumerable : null;
            return e == null ? new List<Dictionary<string, object>>() : e.OfType<Dictionary<string, object>>().ToList();
        }

        private void ReadBuild(Dictionary<string, object> m)
        {
            object v; Dictionary<string, object> d = m.TryGetValue("o", out v) ? v as Dictionary<string, object> : null;
            if (Spot == null) { Say("Chưa bấm vị trí đặt thang.", true); return; }
            if (d == null) { Say("Trang chưa gửi đủ dữ liệu.", true); return; }
            StairOpt o = new StairOpt
            {
                Kind = Yes(d, "kind") ? 1 : 0, Fx = Yes(d, "fx"), Fy = Yes(d, "fy"), Hole = Yes(d, "hole"), Arrow = Yes(d, "arrow"), Own = Yes(d, "own"), Side = (int)Need(d, "rs"),
                B = Need(d, "b"), W = Need(d, "w"), Gap = Need(d, "gap"), T = Need(d, "t"), Tl = Need(d, "tl"), Off = Need(d, "off"), Mh = Need(d, "mh"), Mb = Need(d, "mb"), Type = Str(d, "type"), Rail = Str(d, "rail")
            };
            if (o.B < 100 || o.W < 300 || o.Gap < 0 || o.T < 50 || o.Tl < 50) { Say("Kích thước thang chưa đúng.", true); return; }
            List<StairFloor> fs = new List<StairFloor>();
            foreach (Dictionary<string, object> s in Maps(m, "s"))
            {
                StairFloor f = new StairFloor { A = Str(s, "a"), B = Str(s, "b"), Name = Str(s, "n") };
                foreach (Dictionary<string, object> r in Maps(s, "run")) f.Runs.Add(new StairRunData { X = Need(r, "x"), E = Need(r, "e"), Z = Need(r, "z"), Lane = (int)Need(r, "lane"), N = (int)Need(r, "n") });
                foreach (Dictionary<string, object> l in Maps(s, "land"))
                {
                    StairLandData a = new StairLandData { Z = Need(l, "z") }; object p; l.TryGetValue("p", out p);
                    foreach (object q in (IEnumerable)p) { double[] c = ((IEnumerable)q).Cast<object>().Select(x => Convert.ToDouble(x, Inv)).ToArray(); if (c.Length > 1) a.P.Add(c); }
                    f.Lands.Add(a);
                }
                fs.Add(f);
            }
            if (fs.Count == 0) { Say("Chưa tích đủ 2 Level.", true); return; }
            Make(o, fs, Yes(d, "redo"));
        }

        /// <summary>Kiểm lại từng tầng theo cao độ Level thật. Trả về câu báo lỗi, null nếu đúng.</summary>
        protected string CheckAll(StairOpt o, List<StairFloor> fs, Func<StairFloor, double> height)
        {
            for (int i = 0; i < fs.Count; i++) { string e = StairPlan.Check(fs[i], o, Spot, height(fs[i]), i == fs.Count - 1); if (e != null) return fs[i].Name + ": " + e + "."; }
            return null;
        }

        // ---------- Gửi xuống trang ----------

        /// <summary>levels: id, n, z, c. types: n, own, t, tl.</summary>
        protected void SendData(string doc, object[] levels, object[] types, List<string> rails, string msg, bool error)
        {
            Busy = false; Post(O("t", "data", "doc", doc, "levels", levels, "types", types, "rails", rails, "m", msg == null ? null : Clean(msg), "er", error));
        }
        protected void SendPos(StairSpot s, string msg) { Busy = false; Spot = s; Post(O("t", "pos", "L", Math.Round(s.L, 1), "W", Math.Round(s.W, 1), "a", Math.Round(StairPlan.Skew(s), 2), "m", msg)); }
        protected void Done(string msg, bool ok, bool error) { Busy = false; Post(O("t", "built", "m", Clean(msg), "ok", ok, "er", error)); }

        // ---------- Phần chạy trong Revit ----------

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Load()
        {
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                if (Doc == null || !Doc.IsValidObject || !Doc.Equals(u.Document)) { Doc = u.Document; Spot = null; _built.Clear(); }
                List<Level> ls = new FilteredElementCollector(Doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation).ToList();
                Level now = u.ActiveView != null ? u.ActiveView.GenLevel : null;
                bool[] c = StairPlan.Ticks(ls.Select(l => l.ProjectElevation * MM).ToList(), ls.Select(Story).ToList(), now != null ? now.ProjectElevation * MM : double.MinValue);
                List<object> lv = new List<object>(), ty = new List<object> { O("n", StairBuilder.OwnName, "own", true, "t", 0, "tl", 0) };
                for (int i = 0; i < ls.Count; i++) lv.Add(O("id", ls[i].Id.ToString(), "n", ls[i].Name, "z", Math.Round(ls[i].Elevation * MM, 3), "c", c[i]));
                foreach (StairsType t in StairBuilder.Types(Doc)) if (!t.Name.StartsWith("HDTOOL", StringComparison.OrdinalIgnoreCase)) { double[] k = StairBuilder.Thick(Doc, t); ty.Add(O("n", StairBuilder.TypeName(t), "own", false, "t", Math.Round(k[0], 1), "tl", Math.Round(k[1], 1))); }
                List<string> rl = new FilteredElementCollector(Doc).OfClass(typeof(RailingType)).Cast<RailingType>().Select(r => r.Name).Distinct().OrderBy(n => n).ToList();
                string key = (string.IsNullOrEmpty(Doc.PathName) ? Doc.Title : Doc.PathName).Replace('|', ' ');
                SendData(key, lv.ToArray(), ty.ToArray(), rl, ls.Count < 2 ? "Dự án cần ít nhất 2 Level." : null, ls.Count < 2);
            });
        }
        private static bool Story(Level l) { Parameter p = l.get_Parameter(BuiltInParameter.LEVEL_IS_BUILDING_STORY); return p == null || p.AsInteger() == 1; }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Pick()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                ViewPlan v = u.ActiveView as ViewPlan; Level lv = v != null ? v.GenLevel : null;
                if (lv == null) { Say("Mở một mặt bằng trong Revit rồi bấm lại.", true); return; }
                if (v.SketchPlane == null) using (Transaction t = new Transaction(Doc, "HDTOOL - Mặt phẳng pick"))
                {
                    t.Start(); v.SketchPlane = SketchPlane.Create(Doc, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, lv.ProjectElevation))); t.Commit();
                }
                XYZ a = null, b = null, c = null;
                Aside(delegate
                {
                    ObjectSnapTypes s = ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections | ObjectSnapTypes.Midpoints | ObjectSnapTypes.Nearest | ObjectSnapTypes.Perpendicular;
                    a = u.Selection.PickPoint(s, "HDTOOL 1/3: bấm góc mép sàn, chỗ bậc đầu tiên");
                    b = u.Selection.PickPoint(s, "HDTOOL 2/3: bấm cuối lồng thang, theo hướng đi lên");
                    c = u.Selection.PickPoint(s, "HDTOOL 3/3: bấm cạnh bên kia lồng thang");
                });
                string err; StairSpot sp = StairPlan.Spot(new double[] { a.X * MM, a.Y * MM }, new double[] { b.X * MM, b.Y * MM }, new double[] { c.X * MM, c.Y * MM }, out err);
                if (sp == null) { Say(err, true); return; }
                SendPos(sp, "Đã lấy vị trí đặt trên " + lv.Name + ".");
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void SelectBuilt()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                List<ElementId> l = _built.Where(x => Doc.GetElement(x) is Stairs).ToList();
                if (l.Count == 0) { Say("Thang vừa dựng không còn trong dự án.", true); return; }
                u.Selection.SetElementIds(l); u.ShowElements(l); Say("Đã chọn " + l.Count + " thang trên Revit.", false);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Make(StairOpt o, List<StairFloor> fs, bool redo)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                if (Doc.IsReadOnly) { Say("File đang chỉ đọc.", true); return; }
                Dictionary<string, Level> all = new FilteredElementCollector(Doc).OfClass(typeof(Level)).Cast<Level>().ToDictionary(l => l.Id.ToString());
                if (fs.Any(f => !all.ContainsKey(f.A) || !all.ContainsKey(f.B))) { Say("Có Level không còn trong dự án. Bấm lại nút của công cụ trên Ribbon.", true); return; }
                string err = CheckAll(o, fs, delegate(StairFloor f) { return (all[f.B].ProjectElevation - all[f.A].ProjectElevation) * MM; });
                if (err != null) { Say(err, true); return; }
                StairBuilder b = new StairBuilder(Doc, o, Spot);
                b.Create(fs, fs.Select(f => all[f.A]).ToList(), fs.Select(f => all[f.B]).ToList(), redo ? _built : new List<ElementId>(), u.ActiveView);
                _built = b.Built;
                string msg = "Đã dựng " + fs.Count + " thang, " + fs.Sum(f => f.N) + " bậc, từ " + all[fs[0].A].Name + " lên " + all[fs[fs.Count - 1].B].Name + ".";
                if (b.Notes.Count > 0) msg += " Còn " + string.Join("; ", b.Notes.ToArray()) + ".";
                Done(msg, true, b.Notes.Count > 0);
            });
        }
    }

    /// <summary>Công cụ này chỉ có giao diện WebView2: máy thiếu WebView2 thì báo rõ thay vì mở form cũ.</summary>
    public class StairNoWebForm : HDToolBaseForm
    {
        public StairNoWebForm()
        {
            Text = "HDTOOL - Dựng Cầu Thang Bộ"; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(460, 170); Font = new Font("Segoe UI", 10f);
            TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 2 };
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Dựng Cầu Thang Bộ cần WebView2 Runtime của Microsoft và Revit 2024 trở lên. Cài WebView2 rồi bấm lại nút trên Ribbon." }, 0, 0);
            Button b = new Button { Text = "Đóng (ESC)", AutoSize = true, Padding = new Padding(14, 4, 14, 4), Anchor = AnchorStyles.Right }; b.Click += delegate { Close(); };
            t.Controls.Add(b, 0, 1); Controls.Add(t);
        }
    }
}
