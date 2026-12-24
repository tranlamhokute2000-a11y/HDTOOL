using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Dựng Lưới Trục Từ CAD, giao diện WebView2 (V197). Nhận diện: CadGridService, dựng: CadGridBuilder.</summary>
    public class CadGridWebForm : CadWebForm
    {
        private enum St { Ready, Ask, Exists, SkipDup, Rename, Built }

        private readonly CadMemFile _mem = new CadMemFile("CadToGrid.txt", '=');
        protected List<CadChoice> Types = new List<CadChoice>();
        protected Dictionary<string, GasP[]> Have = new Dictionary<string, GasP[]>(StringComparer.OrdinalIgnoreCase);
        protected GridFlat Flat;
        private string _flatCad;
        private CadGridResult _res;
        private CadGridSystem _sys;
        private readonly Dictionary<int, bool> _check = new Dictionary<int, bool>();
        private readonly Dictionary<int, ElementId> _built = new Dictionary<int, ElementId>();

        public CadGridWebForm(Func<Form> old) : base("grid", "Dựng Lưới Trục Từ CAD", old) { Nhom = "Xây Dựng"; }

        protected override void Forget() { _res = null; _sys = null; _check.Clear(); _built.Clear(); }
        protected override CadChoice FirstCad() { return Named(Cads, _mem.Get("CAD", null)) ?? Cads[0]; }
        protected override void CadChanged(Document doc) { CadChoice c = Find(Cads, Cad); if (c != null) _mem.Set("CAD", c.Name); }

        protected override void LoadLists(Document doc, ElementId level)
        {
            Types = new FilteredElementCollector(doc).OfClass(typeof(GridType)).Cast<GridType>().OrderBy(t => t.Name).Select(t => new CadChoice(t, t.Name)).ToList();
            CadChoice def = null;
            try { ElementId id = doc.GetDefaultElementTypeId(ElementTypeGroup.GridType); def = Types.Find(t => t.Id == id); } catch { }
            Have = CadGridBuilder.RevitGrids(doc);
            Defaults(def);
        }
        protected void Defaults(CadChoice def)
        {
            Keep("ty", Types, _mem.Get("TYPE", null), def);
            if (!V.ContainsKey("dup")) V["dup"] = _mem.Get("DUP", "0") == "1" ? "1" : "0";
            double x; if (!V.ContainsKey("ex")) V["ex"] = Num(_mem.Get("EXT", "0"), out x) && x >= 0 ? _mem.Get("EXT", "0") : "0";
            if (!V.ContainsKey("all")) V["all"] = _mem.Get("BUBBLEALL", "1") != "0" ? "1" : "0";
        }

        protected override void Cfg(Dictionary<string, object> d)
        {
            d["scans"] = L(L("all", "Quét lưới trục", "Tìm vòng tròn có tên trục và nét trục chạy vào"), L("re", "Đọc lại DWG", "Dùng khi file CAD vừa sửa"));
            d["d3"] = 0;
            d["modes"] = L(O("k", "see", "t", "Xem", "h", "Lăn chuột để phóng, kéo để dời, bấm vào trục để chọn dòng."));
            d["none"] = "Chưa quét. Tool nhận trục có tên nằm trong vòng tròn.";
            d["build"] = "Dựng lưới trục vào Revit";
            List<object> he = new List<object>();
            if (_res != null) for (int i = 0; i < _res.Systems.Count; i++) he.Add(L(i.ToString(), _res.Systems[i].Title.Replace(" · ", ", ")));
            if (he.Count == 0) he.Add(L("", "Quét xong mới có"));
            d["secs"] = L(
                Sec("Hệ lưới", O("t", "sel", "k", "he", "n", "Hệ lưới cần dựng", "v", Val("he"), "o", he), Note("Bản vẽ có nhiều mặt bằng thì mỗi mặt bằng là một hệ. Chọn hệ trùng với CAD Link đang dùng.")),
                Sec("Thiết lập Revit", Sel("ty", "Loại lưới trục", Types),
                    O("t", "sel", "k", "dup", "n", "Tên trục đã có trong Revit", "v", Val("dup"), "o", L(L("0", "Bỏ qua trục trùng tên"), L("1", "Thêm đuôi -CAD"))),
                    NumBox("ex", "Kéo dài thêm mỗi đầu", "mm"), Chk("all", "Bật tắt vòng tròn đúng đầu như CAD ở mọi mặt bằng")));
        }

        protected override string Set(string k, string v)
        {
            if (k == "he") { int i; if (_res != null && int.TryParse(v, out i) && i >= 0 && i < _res.Systems.Count) { _sys = _res.Systems[i]; SendData("", true, null); } return QUIET; }
            if (k == "ty") { CadChoice c = Find(Types, v); if (c != null) _mem.Set("TYPE", c.Name); }
            else if (k == "dup") _mem.Set("DUP", v);
            else if (k == "all") _mem.Set("BUBBLEALL", v);
            else if (k == "ex")
            {
                double x;
                if (!Num(v, out x) || x < 0 || x > 50000) return Bad("Kéo dài từ 0 đến 50000 mm.");
                _mem.Set("EXT", v);
            }
            return "";
        }

        protected override string Read(Document doc, ImportInstance cad, bool reread)
        {
            if (reread || Flat == null || _flatCad != Cad) { Flat = CadGridService.LoadFromCadLink(doc, cad, reread); _flatCad = Cad; }
            if (Flat.Segs.Count == 0) { string s = Flat.Status; Flat = null; return s; }
            Have = CadGridBuilder.RevitGrids(doc);
            return null;
        }

        protected override string Recognize(double[] box, double[] pick)
        {
            Forget();
            _res = CadGridService.Recognize(Flat);
            ScanLog("CadGrid_scan.log", Flat.Status + "\n" + CadGridService.Describe(_res));
            V["he"] = _res.Systems.Count > 0 ? "0" : "";
            _sys = _res.Systems.Count > 0 ? _res.Systems[0] : null;
            if (_sys == null) return Bad("Không tìm thấy lưới trục: cần vòng tròn có tên trục ở giữa và nét dài chạy vào tâm vòng tròn.");
            return "Đã nhận " + _sys.Grids.Count + " trục" + (_res.Systems.Count > 1 ? " ở hệ lưới chính, bản vẽ có " + _res.Systems.Count + " hệ." : ".");
        }

        // ---------- Trạng thái từng trục ----------

        private St StateOf(CadGridLine g, out string text)
        {
            string ask = string.Join(", ", g.Issues.ToArray());
            if (_built.ContainsKey(g.Id)) { text = "Đã dựng trong Revit"; return St.Built; }
            GasP[] ex;
            if (Have.TryGetValue(g.Name, out ex))
            {
                if (ex != null && CadGridBuilder.SameLine(ex, g)) { text = "Đã có trong Revit, cùng tên cùng vị trí"; return St.Exists; }
                if (Val("dup") != "1") { text = "Tên đã có trong Revit, bỏ qua"; return St.SkipDup; }
                text = "Tên đã có trong Revit, dựng với tên " + CadGridBuilder.UniqueName(g.Name, Have, null) + (g.NeedsConfirm ? ". " + ask : "");
                return g.NeedsConfirm ? St.Ask : St.Rename;
            }
            if (g.NeedsConfirm) { text = ask; return St.Ask; }
            text = string.Join(", ", new[] { g.DimOk ? g.DimNote : "" }.Concat(g.Notes).Where(x => !string.IsNullOrEmpty(x)).ToArray());
            return St.Ready;
        }
        private static bool Locked(St s) { return s == St.Exists || s == St.SkipDup || s == St.Built; }
        private bool Checked(CadGridLine g)
        {
            string t; St s = StateOf(g, out t); bool v;
            if (Locked(s)) return false;
            return _check.TryGetValue(g.Id, out v) ? v : s != St.Ask;
        }

        private static readonly string[] FamPal = { "#2563EB", "#16A34A", "#7C3AED", "#EA580C" };

        protected override void Data(Dictionary<string, object> d)
        {
            List<CadGridLine> all = _sys == null ? new List<CadGridLine>() : _sys.Grids, on = all.Where(Checked).ToList();
            HashSet<string> twice = new HashSet<string>(on.GroupBy(g => g.Name, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1).Select(x => x.Key), StringComparer.OrdinalIgnoreCase);
            List<string> fam = all.Select(g => g.FamilyName).Distinct().ToList();
            List<object> l = new List<object>(), p = new List<object>(), rows = new List<object>();
            foreach (CadGridLine g in all)
            {
                string id = "g" + g.Id, note; St s = StateOf(g, out note);
                bool ck = Checked(g), dup = ck && twice.Contains(g.Name);
                string c = ck ? FamPal[fam.IndexOf(g.FamilyName) % 4] : "#94A3B8";
                l.Add(O("i", id, "p", g.Samples().Select(q => (object)L(R(q.X), R(q.Y))).ToList(), "c", c, "d", 1, "w", 1.8, "off", !ck));
                double r = g.BubbleR > 1 ? g.BubbleR : 400;
                for (int e = 0; e < 2; e++)
                {
                    if (!(e == 0 ? g.Bubble0 : g.Bubble1)) continue;
                    GasP a = e == 0 ? g.P0 : g.P1, o = g.OutDir(e);
                    p.Add(O("i", id, "k", "bub", "r", R(r), "t", g.Name, "c", c, "p", L(R(a.X + o.X * r), R(a.Y + o.Y * r))));
                }
                double sp;
                rows.Add(O("i", id, "f", s == St.Ask ? "cf" : "", "st", s == St.Ask ? "wa" : ck ? "" : "off", "ro", Locked(s) ? "on" : "", "bad", dup ? "n" : "",
                    "c", O("on", ck, "n", g.Name, "f", g.FamilyName, "sp", Num(g.SpacingText, out sp) ? Vn(sp) + " mm" : g.SpacingText.Replace("—", "Trục đầu"),
                        "b", g.Bubble0 && g.Bubble1 ? "2 đầu" : g.Bubble0 || g.Bubble1 ? "1 đầu" : "Không", "l", Vn(g.LengthMm / 1000, 1), "st", dup ? "Trùng tên với trục khác" : note)));
            }
            d["l"] = l; d["p"] = p;
            d["lg"] = fam.Select((f, i) => (object)L(FamPal[i % 4], f)).ToList();
            d["tabs"] = L(
                O("k", "g", "t", "Trục", "rows", rows, "cols", L(Col("on", "Dựng", 76, "t", "ck", "all", 1), Col("n", "Tên trục", 120, "e", 1, "t", "txt"), Col("f", "Phương", 130), Col("sp", "Cách trục trước", 150, "r", 1),
                    Col("b", "Vòng tròn", 110), Col("l", "Dài (m)", 90, "r", 1), Col("st", "Ghi chú", 260, "g", 1))),
                O("k", "cf", "t", "Cần xác nhận", "of", "g", "f", "cf", "w", 1, "none", "Không có trục nào cần xác nhận."),
                O("k", "w", "t", "Bỏ qua khi quét", "list", 1, "none", "Không bỏ qua phần nào.", "rows",
                    (_res == null ? new List<string>() : _res.Notes).Select(x => (object)O("lt", "Lưu ý", "t", x.Replace(" - ", ", ").Replace("bubble", "vòng tròn"))).ToList()));
            d["sum"] = L(L(on.Count, "trục sẽ dựng"), L(fam.Count, "phương"), L(all.Count(g => g.DimOk), "trục khớp DIM"));
            List<object> need = new List<object>();
            if (all.Count == 0) need.Add(O("t", "Chưa có trục nào để dựng", "go", O()));
            else if (on.Count == 0) need.Add(O("t", "Tích trục cần dựng", "go", O("tab", "g")));
            else if (twice.Count > 0) need.Add(O("t", "Sửa tên " + on.Count(g => twice.Contains(g.Name)) + " trục bị trùng", "go", GoRow("g", "g" + on.First(g => twice.Contains(g.Name)).Id)));
            double ext; if (!Num(Val("ex"), out ext) || ext < 0 || ext > 50000) need.Add(O("t", "Nhập số mm kéo dài từ 0 đến 50000", "go", GoF("ex")));
            d["need"] = need;
        }

        private CadGridLine By(string id) { return _sys == null ? null : _sys.Grids.Find(g => "g" + g.Id == id); }

        protected override string Cell(string tab, List<string> ids, string k, object v)
        {
            if (k == "n")
            {
                if (ids.Count > 1) return Bad("Mỗi trục một tên, sửa từng dòng.");
                CadGridLine g = By(ids[0]); string n = Txt(v).Trim(), t0;
                if (g == null || n.Length == 0 || n == g.Name) return "";
                if (n.IndexOfAny(@"\:{}[]|;<>?`~".ToCharArray()) >= 0) return Bad("Tên trục không dùng được các ký tự \\ : { } [ ] | ; < > ? ` ~");
                if (!Locked(StateOf(g, out t0))) _check[g.Id] = Checked(g); // trùng tên thì báo để sửa, không lặng lẽ bỏ tích
                g.Name = n;
                g.Issues.RemoveAll(x => x.StartsWith("Trùng tên") || x.StartsWith("2 đầu ghi khác tên"));
                if (_sys.Grids.Count(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)) > 1) g.Issues.Add("Trùng tên " + n + " với trục khác trong bản vẽ");
            }
            else if (k == "on") foreach (string i in ids) { CadGridLine g = By(i); if (g != null) _check[g.Id] = Yes(v); }
            return "";
        }

        protected override void Extent(string id, List<double[]> pts, List<ElementId> built)
        {
            CadGridLine g = By(id); if (g == null) return;
            foreach (GasP q in g.Samples()) pts.Add(new double[] { q.X, q.Y });
            ElementId e; if (_built.TryGetValue(g.Id, out e)) built.Add(e);
        }

        protected override List<object> Place(Document doc, RView active)
        {
            List<CadGridLine> list = _sys.Grids.Where(Checked).ToList();
            double ext; Num(Val("ex"), out ext);
            CadChoice ty = Find(Types, Val("ty"));
            Dictionary<int, ElementId> made = new Dictionary<int, ElementId>(); List<string> renamed = new List<string>(), errs = new List<string>();
            Have = CadGridBuilder.RevitGrids(doc);
            CadGridBuilder.Build(doc, active, list, ty == null ? ElementId.InvalidElementId : ty.Id, ext, On("all"), Have, made, renamed, errs);
            Have = CadGridBuilder.RevitGrids(doc);
            return Done(list.Count, made, renamed, errs);
        }

        protected List<object> Done(int total, Dictionary<int, ElementId> made, List<string> renamed, List<string> errs)
        {
            foreach (KeyValuePair<int, ElementId> kv in made) { _built[kv.Key] = kv.Value; Created.Add(kv.Value); }
            List<object> l = Results("Đã dựng " + made.Count + "/" + total + " trục." + (renamed.Count > 0 ? " Đổi tên: " + string.Join(", ", renamed.Select(x => x.Replace("->", "thành")).ToArray()) + "." : ""), made.Count > 0, errs);
            foreach (object x in l) // lỗi ghi "tên trục: lý do": bấm vào nhảy tới đúng trục
            {
                Dictionary<string, object> o = (Dictionary<string, object>)x; string t = Txt(o["t"]);
                CadGridLine g = (string)o["lt"] == "Cần xem" && _sys != null ? _sys.Grids.Find(y => t.StartsWith(y.Name + ": ", StringComparison.Ordinal)) : null;
                if (g != null) o["go"] = GoRow("g", "g" + g.Id);
            }
            return l;
        }
    }
}
