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
    /// <summary>Cửa sổ Dựng Cửa Kính Mullion kiểu WebView2 (V198). Chia đố, đặt cửa tính trên trang; dựng bằng GlassWallBuilder.</summary>
    public class GlassWallWebForm : HDToolRevitWebForm
    {
        private const double MM = 304.8;
        private static readonly string[] Keys = new string[] { "L", "H", "B", "UM", "UV", "VM", "VV", "CWT", "MUL", "DOOR", "DOOR2", "PLACE", "LEN2", "DOORS", "SPANS" };
        private static readonly string[] Defs = new string[] { "7200", "3300", "0", "0", "1200", "2", "2400", "", "", "", "", "0", "0", "", "" };

        // Vị trí đặt: 0 = chưa có, 1 = bấm 2 điểm, 2 = tường có sẵn. Tọa độ theo feet.
        private int _place;
        private double _x, _y, _dx, _dy, _host;
        private ElementId _level = ElementId.InvalidElementId, _hostId = ElementId.InvalidElementId, _built = ElementId.InvalidElementId;

        public static void Open(UIDocument uidoc, IntPtr hwnd)
        {
            Func<Form> old = delegate { return new GlassWallForm(uidoc); };
            OpenOne("glasswall", hwnd, delegate { return new GlassWallWebForm(old); }, old);
        }

        protected GlassWallWebForm(Func<Form> old) : base("glasswall", "HDTOOL - Dựng Cửa Kính Mullion", new Size(1320, 860), old) { MinimumSize = new Size(1000, 660); }

        protected override void Begin() { Busy = true; Load(true); }
        protected override void Reopen() { Busy = true; Load(false); }

        protected override void Command(string type, Dictionary<string, object> m)
        {
            if (type == "luu") { string k = Str(m, "k"); if (Array.IndexOf(Keys, k) >= 0) GlassWallBuilder.Remember(k, Str(m, "v").Replace("\r", "").Replace("\n", "")); return; }
            if (Busy) return;
            Busy = true;
            switch (type)
            {
                case "rfa": Family(Str(m, "d") == "1"); break;
                case "pick2": PickTwo(); break;
                case "wall": PickWall(); break;
                case "sel": SelectBuilt(); break;
                case "build": ReadBuild(m); break;
                default: Busy = false; break;
            }
        }

        /// <summary>Kiểm tra lại dữ liệu trang gửi rồi mới dựng.</summary>
        private void ReadBuild(Dictionary<string, object> m)
        {
            double len, high, bottom; List<double> xs = new List<double>(), zs = new List<double>();
            bool ok = Num(Str(m, "L"), out len) & Num(Str(m, "H"), out high) & Num(Str(m, "B"), out bottom);
            foreach (string s in Texts(m, "xs")) { double v; ok &= Num(s, out v); xs.Add(v); }
            foreach (string s in Texts(m, "zs")) { double v; ok &= Num(s, out v); zs.Add(v); }
            for (int i = 1; i < xs.Count; i++) ok &= xs[i] > xs[i - 1];
            for (int i = 1; i < zs.Count; i++) ok &= zs[i] > zs[i - 1];
            if (!ok || len < 300 || high < 300 || xs.Count < 2 || zs.Count < 2) { Say("Kích thước vách chưa đúng.", true); return; }
            if (_place == 0) { Say("Chưa chọn vị trí đặt.", true); return; }
            if (_place == 2 && len > _host + 1) { Say("Vách dài hơn tường đã chọn (" + Math.Round(_host).ToString(Inv) + " mm).", true); return; }
            Dictionary<string, string> doors = new Dictionary<string, string>(); Dictionary<string, int> spans = new Dictionary<string, int>();
            object o; System.Collections.IEnumerable e = m.TryGetValue("doors", out o) ? o as System.Collections.IEnumerable : null;
            if (e != null) foreach (object x in e)
            {
                Dictionary<string, object> d = x as Dictionary<string, object>; int i, j;
                if (d == null || !GlassWallBuilder.ParseKey(Str(d, "k"), out i, out j)) continue;
                doors[Str(d, "k")] = Str(d, "n"); if (Str(d, "s") == "2") spans[Str(d, "k")] = 2;
            }
            Make(Str(m, "cwt"), Str(m, "mul"), xs, zs, doors, spans, len, high, bottom);
        }

        // ---------- Gửi xuống trang ----------

        /// <summary>first: gửi cả lựa chọn đã nhớ. two: vừa nạp cửa 2 cánh, chọn luôn loại đó.</summary>
        protected void SendData(List<string> walls, List<string> mullions, List<string> doors, bool first, bool two, string msg, bool error)
        {
            Dictionary<string, object> cfg = null;
            if (first) { cfg = O(); for (int i = 0; i < Keys.Length; i++) cfg[Keys[i]] = GlassWallBuilder.Mem(Keys[i], Defs[i]); foreach (string k in new string[] { "UM", "VM", "PLACE" }) if (cfg[k] as string != "1" && cfg[k] as string != "2") cfg[k] = "0"; }
            Busy = false;
            Post(O("t", "data", "cwt", walls, "mul", mullions, "door", doors, "cfg", cfg, "two", two, "msg", msg == null ? null : Clean(msg), "er", error));
        }
        /// <summary>place: 0 chưa chọn, 1 bấm 2 điểm, 2 tường có sẵn. len, high, bottom &lt; 0 thì giữ số trên trang.</summary>
        protected void SendPos(int place, bool level, string text, double len, double high, double bottom, string msg)
        {
            Busy = false; _place = place; if (place == 2) _host = len;
            Post(O("t", "pos", "place", place, "ok", level, "txt", text, "host", place == 2 ? len : 0, "L", place > 0 ? (object)Math.Round(len) : null, "H", place == 2 ? (object)Math.Round(high) : null, "B", place == 2 ? (object)Math.Round(bottom) : null, "msg", msg));
        }
        protected void Done(string msg, bool ok, bool error) { Busy = false; Post(O("t", "built", "m", Clean(msg), "ok", ok, "er", error)); }

        // ---------- Phần chạy trong Revit ----------

        [MethodImpl(MethodImplOptions.NoInlining)]
        private List<FamilySymbol> Doors() { return new FilteredElementCollector(Doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>().Where(GlassWallBuilder.IsCurtainDoor).OrderBy(s => GlassWallBuilder.SymName(s)).ToList(); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private List<WallType> Walls()
        {
            List<WallType> l = new FilteredElementCollector(Doc).OfClass(typeof(WallType)).Cast<WallType>().Where(t => t.Kind == WallKind.Curtain).OrderBy(t => t.Name).ToList();
            List<WallType> own = l.Where(t => !t.Name.StartsWith("HDTOOL", StringComparison.OrdinalIgnoreCase)).ToList();
            return own.Count > 0 ? own : l;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private List<MullionType> Mullions() { return new FilteredElementCollector(Doc).OfClass(typeof(MullionType)).Cast<MullionType>().OrderBy(t => GlassWallBuilder.MulName(t)).ToList(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ReadTypes(bool first, bool two, string msg, bool error)
        {
            SendData(Walls().Select(t => t.Name).Distinct().ToList(), Mullions().Select(t => GlassWallBuilder.MulName(t)).Distinct().ToList(), Doors().Select(s => GlassWallBuilder.SymName(s)).Distinct().ToList(), first, two, msg, error);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Load(bool first)
        {
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                bool other = Doc == null || !Doc.IsValidObject || !Doc.Equals(u.Document);
                if (other) { Doc = u.Document; _place = 0; _hostId = _built = ElementId.InvalidElementId; }
                ReadTypes(first, false, null, false);
                if (_place != 0) return;
                Level lv = u.ActiveView != null ? u.ActiveView.GenLevel : null;
                SendPos(0, true, lv != null ? "Đang mở " + lv.Name + ". Chưa chọn vị trí." : "Chưa chọn vị trí. Mở mặt bằng để bấm 2 điểm.", 0, 0, 0, null);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Family(bool two)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                bool? want = two ? (bool?)true : null;
                GlassWallBuilder b = new GlassWallBuilder(Doc);
                List<string> files = b.Library(want, Doors());
                if (files.Count == 0)
                {
                    string last = GlassWallBuilder.Mem("RFA_DIR", null);
                    using (OpenFileDialog d = new OpenFileDialog())
                    {
                        d.Title = two ? "Chọn family cửa Curtain Wall 2 cánh (.rfa)" : "Chọn family cửa Curtain Wall (.rfa)"; d.Filter = "Revit Family (*.rfa)|*.rfa"; d.Multiselect = true;
                        if (!string.IsNullOrEmpty(last) && Directory.Exists(last)) d.InitialDirectory = last;
                        if (d.ShowDialog(this) != DialogResult.OK || d.FileNames.Length == 0) { Say("Thư viện Revit trên máy không có cửa Curtain Wall" + (two ? " 2 cánh" : "") + " nào chưa nạp.", false); return; }
                        files = d.FileNames.ToList(); GlassWallBuilder.Remember("RFA_DIR", Path.GetDirectoryName(files[0]));
                    }
                }
                List<string> ok = new List<string>(), bad = new List<string>();
                b.Load(files, ok, bad);
                string msg = ok.Count > 0 ? "Đã nạp " + string.Join(", ", ok.ToArray()) + "." : "Chưa nạp được cửa nào.";
                if (bad.Count > 0) msg += " Không phải cửa Curtain Wall hoặc bị lỗi: " + string.Join(", ", bad.ToArray()) + ".";
                ReadTypes(false, two, msg, bad.Count > 0);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void PickTwo()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                Autodesk.Revit.DB.View v = u.ActiveView; Level lv = v != null ? v.GenLevel : null;
                if (lv == null) { Say("View đang mở không có Level. Mở mặt bằng rồi bấm lại.", true); return; }
                if (v.SketchPlane == null) using (Transaction t = new Transaction(Doc, "HDTOOL - Mặt phẳng pick"))
                {
                    t.Start(); v.SketchPlane = SketchPlane.Create(Doc, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, lv.ProjectElevation))); t.Commit();
                }
                XYZ a = null, b = null;
                Aside(delegate
                {
                    ObjectSnapTypes s = ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections | ObjectSnapTypes.Midpoints | ObjectSnapTypes.Nearest | ObjectSnapTypes.Perpendicular;
                    a = u.Selection.PickPoint(s, "HDTOOL: bấm điểm đầu vách kính"); b = u.Selection.PickPoint(s, "HDTOOL: bấm điểm thứ 2 để lấy hướng vách kính");
                });
                XYZ d = new XYZ(b.X - a.X, b.Y - a.Y, 0); double len = d.GetLength() * MM;
                if (len < 10) { Say("Hai điểm quá gần nhau. Bấm lại.", true); return; }
                d = d.Normalize(); _x = a.X; _y = a.Y; _dx = d.X; _dy = d.Y; _hostId = ElementId.InvalidElementId; _level = lv.Id;
                SendPos(1, true, string.Format(Inv, "{0}. Điểm đầu {1:0}, {2:0}, hướng {3:0.#}°, hai điểm cách nhau {4:0} mm.", lv.Name, _x * MM, _y * MM, Math.Atan2(_dy, _dx) * 180 / Math.PI, len), len, 0, 0, "Đã lấy vị trí.");
            });
        }

        private class WallFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) { Wall w = e as Wall; return w != null && w.WallType != null && w.WallType.Kind != WallKind.Curtain; }
            public bool AllowReference(Reference r, XYZ p) { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void PickWall()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                Wall w = null;
                Aside(delegate { w = Doc.GetElement(u.Selection.PickObject(ObjectType.Element, new WallFilter(), "HDTOOL: bấm vào tường để đặt vách kính, khoét vào tường")) as Wall; });
                LocationCurve lc = w == null ? null : w.Location as LocationCurve; Line ln = lc == null ? null : lc.Curve as Line;
                if (ln == null) { Say("Chỉ làm được với tường thẳng.", true); return; }
                Parameter ph = w.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM), pb = w.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET);
                double high = ph != null ? ph.AsDouble() * MM : 0, bottom = pb != null ? pb.AsDouble() * MM : 0;
                if (high <= 1) { BoundingBoxXYZ bb = w.get_BoundingBox(null); if (bb != null) high = (bb.Max.Z - bb.Min.Z) * MM; }
                XYZ a = ln.GetEndPoint(0), b = ln.GetEndPoint(1), d = new XYZ(b.X - a.X, b.Y - a.Y, 0).Normalize(); Level lv = Doc.GetElement(w.LevelId) as Level;
                _x = a.X; _y = a.Y; _dx = d.X; _dy = d.Y; _hostId = w.Id; _level = w.LevelId; double len = ln.Length * MM;
                SendPos(2, lv != null, string.Format(Inv, "{0}. Tường {1}, dài {2:0} mm. Vách ngắn hơn tường thì đặt giữa tường.", lv != null ? lv.Name : "Tường không có Level", w.Name, len), len, high, bottom, "Đã lấy kích thước theo tường.");
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void SelectBuilt()
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                if (_built == ElementId.InvalidElementId || Doc.GetElement(_built) == null) { Say("Vách vừa dựng không còn trong dự án.", true); return; }
                u.Selection.SetElementIds(new List<ElementId> { _built }); u.ShowElements(_built);
                Say("Đã chọn vách trên Revit.", false);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Make(string wall, string mullion, List<double> xs, List<double> zs, Dictionary<string, string> doors, Dictionary<string, int> spans, double len, double high, double bottom)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                WallType w = Walls().FirstOrDefault(t => t.Name == wall);
                if (w == null) { Say("Không còn loại vách \"" + wall + "\" trong dự án.", true); return; }
                if (_level == ElementId.InvalidElementId) { Say("Không xác định được Level. Chọn lại vị trí.", true); return; }
                if (_place == 2 && Doc.GetElement(_hostId) == null) { Say("Tường đã chọn không còn trong dự án. Chọn lại vị trí.", true); return; }
                List<FamilySymbol> all = Doors(); Dictionary<string, FamilySymbol> d = new Dictionary<string, FamilySymbol>();
                foreach (KeyValuePair<string, string> kv in doors) { FamilySymbol s = all.FirstOrDefault(x => GlassWallBuilder.SymName(x) == kv.Value); if (s != null) d[kv.Key] = s; }
                XYZ dir = new XYZ(_dx, _dy, 0), start = new XYZ(_x, _y, 0); if (_place == 2) start += dir * ((_host - len) / 2 / MM);
                bool warn; ElementId built;
                string msg = new GlassWallBuilder(Doc).Create(w, Mullions().FirstOrDefault(t => GlassWallBuilder.MulName(t) == mullion), xs, zs, d, spans, start, dir, _level, _place == 2 ? _hostId : ElementId.InvalidElementId, len, high, bottom, out warn, out built);
                if (built != ElementId.InvalidElementId) _built = built;
                if (d.Count < doors.Count) { msg += " " + (doors.Count - d.Count) + " cửa bỏ qua vì loại cửa không còn trong dự án."; warn = true; }
                Done(msg, built != ElementId.InvalidElementId, warn);
            });
        }
    }
}
