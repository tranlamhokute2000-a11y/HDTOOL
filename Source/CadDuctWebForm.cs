using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Dựng Ống Gió Từ CAD, giao diện WebView2 (V197). Nhận diện và dựng: CadToDuctService. Hình 3D nằm ngay trong trang, không mở cửa sổ xem trước riêng.</summary>
    public class CadDuctWebForm : CadWebForm
    {
        private readonly CadMemFile _mem = new CadMemFile("cadduct_choices.txt", '=');
        protected List<CadChoice> Systems = new List<CadChoice>(), Types = new List<CadChoice>(), Levels = new List<CadChoice>(), Dampers = new List<CadChoice>(), Layers = new List<CadChoice>();
        /// <summary>Chiều cao một tầng (mm) của từng tầng, dùng cho ống trục đứng.</summary>
        protected readonly Dictionary<string, double> Storey = new Dictionary<string, double>();
        protected List<CadDuctSegment> Ducts = new List<CadDuctSegment>(), Fittings = new List<CadDuctSegment>();
        protected List<CadConnectionEdge> Edges = new List<CadConnectionEdge>();
        protected List<CadDamperItem> Vans = new List<CadDamperItem>();
        protected float[] Lines;
        protected string Diag = "", UsedLayers = "";
        private bool _sendLines;
        private ImportInstance _cad; private Document _doc;

        public CadDuctWebForm(Func<Form> old) : base("duct", "Dựng Ống Gió Từ CAD", old) { }

        protected override void Forget() { Ducts = new List<CadDuctSegment>(); Fittings = new List<CadDuctSegment>(); Edges = new List<CadConnectionEdge>(); Vans = new List<CadDamperItem>(); Lines = null; }
        protected override string PickPrompt { get { return "Bấm vào một ống gió trên CAD Link, tool lấy cả tuyến"; } }

        protected override void LoadLists(Document doc, ElementId level)
        {
            Systems = new FilteredElementCollector(doc).OfClass(typeof(MEPSystemType)).Cast<MEPSystemType>()
                .Where(s => s.SystemClassification == MEPSystemClassification.SupplyAir || s.SystemClassification == MEPSystemClassification.ReturnAir || s.SystemClassification == MEPSystemClassification.ExhaustAir || s.SystemClassification == MEPSystemClassification.OtherAir)
                .Select(s => new CadChoice(s, s.Name)).ToList();
            Types = new FilteredElementCollector(doc).OfClass(typeof(DuctType)).Cast<DuctType>().Where(t => t.Shape == ConnectorProfileType.Rectangular).Select(t => new CadChoice(t, t.Name)).ToList();
            Levels = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).Select(l => new CadChoice(l, l.Name)).ToList();
            Storey.Clear(); bool real;
            foreach (CadChoice l in Levels) Storey[l.Key] = CadToDuctService.GetStoreyHeightMm(doc, l.Id, out real);
            LoadDampers(doc);
            Defaults(Levels.Find(l => l.Id == level));
        }
        private void LoadDampers(Document doc)
        {
            Dampers = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_DuctAccessory).Cast<FamilySymbol>()
                .Select(f => new CadChoice(f, f.FamilyName + " : " + f.Name)).OrderBy(f => f.Name).ToList();
        }
        protected void Defaults(CadChoice level)
        {
            if (Dampers.Count == 0 || Dampers[0].Key != "") Dampers.Insert(0, new CadChoice("", Dampers.Count > 0 ? "Tự chọn theo ký hiệu" : "Dự án chưa có family van gió"));
            Keep("sys", Systems, _mem.Get("SystemType", null), Systems.Find(s => Has(s.Name, "hút khói") || Has(s.Name, "exhaust") || Has(s.Name, "thải")));
            Keep("type", Types, _mem.Get("DuctType", null), null);
            Keep("lv", Levels, null, level);
            if (!V.ContainsKey("vd")) V["vd"] = "\0";
            Keep("vd", Dampers, _mem.Get("Damper", null), Dampers[0]);
            if (!V.ContainsKey("con")) V["con"] = Memory.Get("v_con", "1");
            if (!V.ContainsKey("tap")) V["tap"] = Memory.Get("v_tap", "1");
        }
        protected override void FamilyLoaded(Document doc, string name)
        {
            LoadDampers(doc); Defaults(null);
            CadChoice c = Dampers.Find(f => f.Name.StartsWith(name + " : ", StringComparison.OrdinalIgnoreCase));
            if (c != null) { V["vd"] = c.Key; _mem.Set("Damper", c.Name); }
        }

        protected override void CadChanged(Document doc)
        {
            CadChoice c = Find(Cads, Cad);
            SetLayers(c == null ? new List<string>() : CadToDuctService.GetLayersFromCadLink(doc.GetElement(c.Id) as ImportInstance, doc));
        }
        protected void SetLayers(List<string> l)
        {
            Layers = new List<CadChoice> { new CadChoice(CadToDuctService.AutoDuctLayerOption, "Tự động, chỉ layer ống gió") };
            Layers.AddRange(l.Select(x => new CadChoice(x, x)));
            Layers.Add(new CadChoice(CadToDuctService.AllLayerOption, "Mọi layer, kể cả nét kiến trúc"));
            V["ly"] = Layers[0].Key;
        }

        protected override void Cfg(Dictionary<string, object> d)
        {
            d["menu"] = 1;
            d["modes"] = L(O("k", "see", "t", "Xem", "h", "Lăn chuột để phóng, kéo để dời, bấm vào ống để chọn dòng."));
            d["none"] = "Chưa quét. Lần đầu đọc bản vẽ mất vài giây.";
            d["build"] = "Dựng ống gió vào Revit";
            d["secs"] = L(
                Sec("Cao độ và hệ thống", NumBox("el", "Tim ống so với tầng", "mm", "req", 1, "p", "Ví dụ 2850"), Sel("lv", "Tầng", Levels), Sel("sys", "Hệ thống gió", Systems), Sel("type", "Loại ống gió", Types)),
                Sec("Nhận diện", Sel("ly", "Layer", Layers), Sel("vd", "Van gió", Dampers, "b", L("load", "Nạp"))),
                Sec("Cách nối ống", Chk("con", "Côn thu đồng tâm, ống chính chạy thẳng theo tim"), Chk("tap", "Ngã 3, ngã 4: ống chính liền, nhánh nối bằng chân rẽ")));
        }

        protected override string Set(string k, string v)
        {
            CadChoice c;
            if (k == "sys" && (c = Find(Systems, v)) != null) _mem.Set("SystemType", c.Name);
            else if (k == "type" && (c = Find(Types, v)) != null) _mem.Set("DuctType", c.Name);
            else if (k == "vd" && (c = Find(Dampers, v)) != null) _mem.Set("Damper", c.Name);
            else if (k == "con" || k == "tap") Memory.Set("v_" + k, v);
            else if (k == "lv") Risers();
            else if (k == "el") Elevation();
            else if (k == "ly" && Scanned) return "Đổi layer thì quét lại mới có tác dụng.";
            return "";
        }
        private void Risers() { double h; if (Storey.TryGetValue(Val("lv"), out h)) foreach (CadDuctSegment d in Ducts) if (d.IsRiser) d.Length = h; }
        private void Elevation() { double z; if (Num(Val("el"), out z)) foreach (CadDuctSegment d in Ducts) d.CenterElevationMm = z; }

        protected override string Read(Document doc, ImportInstance cad, bool reread) { _doc = doc; _cad = cad; return null; }

        /// <summary>Đọc và nhận diện, công cụ thử thay được.</summary>
        protected virtual void Analyze(double elev, double[] box, double[] pick)
        {
            Outline b = box == null ? null : new Outline(new XYZ(box[0] / FT, box[1] / FT, 0), new XYZ(box[2] / FT, box[3] / FT, 0));
            CadToDuctService.AnalyzeCadDuctNetwork(_doc, _cad, elev, Val("ly"), b, pick == null ? null : new XYZ(pick[0] / FT, pick[1] / FT, 0), 0, out Ducts, out Fittings, out Edges, out Vans);
            Lines = CadToDuctService.LastCadLinework; Diag = CadDwgExtractor.LastDiagnostic ?? ""; UsedLayers = CadToDuctService.LastLayersUsed ?? "";
        }

        protected override string Recognize(double[] box, double[] pick)
        {
            double z; if (!Num(Val("el"), out z)) z = 0;
            Forget();
            Analyze(z, box, pick);
            Risers(); Elevation();
            CadToDuctService.AssessDuctConfidence(Ducts);
            _sendLines = true;
            bool err = Diag.Contains("Không tìm thấy") || Diag.Contains("Lỗi") || Diag.Contains(": 0 text ");
            if (Ducts.Count == 0) return Bad(err ? Diag : "Không tìm thấy ống gió nào (đã tự bỏ miệng gió, van, thiết bị). Thử chọn layer khác hoặc bấm đúng tuyến ống.");
            int cf = Ducts.Count(d => d.NeedsReview), hh = Missing().Count;
            string m = "Nhận " + Ducts.Count + " đoạn. Layer đã đọc: " + UsedLayers + ".";
            if (err && hh > 0) return Bad(Diag + " (" + hh + " đoạn thiếu chiều cao).");
            return cf > 0 ? "Nhận " + Ducts.Count + " đoạn, " + cf + " đoạn nghi không phải ống gió, xem tab Cần xác nhận." : m;
        }

        // ---------- Bảng ----------

        private List<CadDuctSegment> Missing() { return Ducts.Where(d => !d.IsExcluded && (d.HeightMm <= 0 || d.WidthMm <= 0)).ToList(); }
        private static object[] Poly(List<XYZ> v) { return v.Select(p => (object)L(R(p.X * FT), R(p.Y * FT))).ToArray(); }
        /// <summary>Đường bao để vẽ: đa giác đọc từ CAD, không có thì dựng từ tim và bề rộng.</summary>
        private static object[] Shape(CadDuctSegment d)
        {
            if (d.PolygonVertices != null && d.PolygonVertices.Count >= 3) return Poly(d.PolygonVertices);
            XYZ a = d.StartPoint ?? d.CenterPoint, b = d.EndPoint ?? a; if (a == null) return new object[0];
            double ux = b.X - a.X, uy = b.Y - a.Y, n = Math.Sqrt(ux * ux + uy * uy), w = Math.Max(d.WidthMm, 50) / 2 / FT;
            if (n < 1e-6) { XYZ ax = d.RiserWidthAxis; double h = Math.Max(d.HeightMm, 50) / 2 / FT; ux = ax != null ? ax.X : 1; uy = ax != null ? ax.Y : 0; return Poly(new List<XYZ> { P(a, ux, uy, -w, -h), P(a, ux, uy, w, -h), P(a, ux, uy, w, h), P(a, ux, uy, -w, h) }); }
            ux /= n; uy /= n;
            return Poly(new List<XYZ> { P(a, ux, uy, 0, -w), P(b, ux, uy, 0, -w), P(b, ux, uy, 0, w), P(a, ux, uy, 0, w) });
        }
        private static XYZ P(XYZ o, double ux, double uy, double along, double side) { return new XYZ(o.X + ux * along - uy * side, o.Y + uy * along + ux * side, 0); }
        private static string Size(CadDuctSegment d) { return Math.Round(d.WidthMm) + "x" + (d.HeightMm > 0 ? Math.Round(d.HeightMm).ToString("0") : "?"); }
        private static string Kind(CadDuctSegment d) { return d.NeedsReview ? "Cần xác nhận" : d.IsRiser ? "Ống trục đứng" : d.IsEquipmentBridge ? "Thân thiết bị giữa 2 côn" : "Ống gió thẳng"; }

        private string Joined(CadDuctSegment d, Dictionary<CadDuctSegment, int> no)
        {
            List<string> l = Vans.Where(v => v.Host == d).Select(v => "Van " + v.TypeName).ToList();
            foreach (CadConnectionEdge c in d.Connections ?? new List<CadConnectionEdge>())
            {
                CadDuctSegment o = c.SegmentA == d ? c.SegmentB : c.SegmentA; int n;
                string name = o != null && no.TryGetValue(o, out n) ? " ống " + n : "";
                switch (c.Kind)
                {
                    case CadConnectionKind.RiserTap: l.Add((d.IsRiser ? "Đón" : "Đấu trục đứng") + name); break;
                    case CadConnectionKind.Transition: l.Add("Côn thu" + name + (o != null ? " (" + Size(o) + ")" : "")); break;
                    case CadConnectionKind.TakeoffTap: l.Add((c.SegmentA == d ? "Chân rẽ đón nhánh" : "Chân rẽ vào sườn") + name); break;
                    case CadConnectionKind.Elbow: l.Add("Cút" + name); break;
                    case CadConnectionKind.TeeBranch: l.Add("Chạc 3" + name); break;
                    default: l.Add("Nối thẳng" + name); break;
                }
            }
            return l.Count == 0 ? "Đứng riêng" : string.Join(", ", l.ToArray());
        }

        protected override void Data(Dictionary<string, object> d)
        {
            double z; bool hasZ = Num(Val("el"), out z);
            Dictionary<CadDuctSegment, int> no = new Dictionary<CadDuctSegment, int>();
            for (int i = 0; i < Ducts.Count; i++) no[Ducts[i]] = i + 1;
            HashSet<CadDuctSegment> linked = new HashSet<CadDuctSegment>();
            Dictionary<CadDuctSegment, double> high = new Dictionary<CadDuctSegment, double>();
            foreach (CadConnectionEdge e in Edges)
            {
                linked.Add(e.SegmentA); linked.Add(e.SegmentB);
                if (e.BridgePolygon != null) high[e.BridgePolygon] = Math.Max(e.SegmentA.HeightMm, e.SegmentB.HeightMm);
            }
            List<object> g = new List<object>(), rows = new List<object>(), p = new List<object>();
            int fit = 0;
            for (int i = 0; i < Fittings.Count; i++)
            {
                CadDuctSegment f = Fittings[i]; double h;
                if (!f.IsExcluded) fit++;
                g.Add(O("i", "f" + (i + 1), "p", Shape(f), "z", R(z), "h", high.TryGetValue(f, out h) && h > 0 ? h : 150, "c", f.IsExcluded ? "#94A3B8" : "#16A34A", "off", f.IsExcluded,
                    "tp", (f.ShapeKind == CadShapeKind.Transition ? "Côn thu" : f.ShapeKind == CadShapeKind.Elbow ? "Cút" : f.ShapeKind == CadShapeKind.TakeoffTap ? "Chân rẽ" : f.ShapeKind == CadShapeKind.TeeBranch ? "Chạc 3" : "Phụ kiện") + (f.IsExcluded ? ", không dựng" : "")));
            }
            for (int i = 0; i < Ducts.Count; i++)
            {
                CadDuctSegment s = Ducts[i]; string id = "d" + (i + 1); bool miss = !s.IsExcluded && s.HeightMm <= 0;
                g.Add(O("i", id, "p", Shape(s), "z", R(z), "h", s.IsRiser ? Math.Max(s.Length, 300) : s.HeightMm > 0 ? s.HeightMm : 150, "c", s.IsExcluded ? "#94A3B8" : linked.Contains(s) ? "#2563EB" : "#DC2626",
                    "t", Size(s), "st", miss ? "er" : s.NeedsReview ? "wa" : "", "off", s.IsExcluded,
                    "tp", "Ống " + (i + 1) + ": " + (s.HeightMm > 0 ? Size(s) : "rộng " + Math.Round(s.WidthMm) + ", chưa có chiều cao") + "\nĐiểm tin cậy " + s.Confidence + "/100" + (s.NeedsReview ? ", cần xác nhận" : "") + (string.IsNullOrEmpty(s.ConfidenceReason) ? "" : "\n" + s.ConfidenceReason.Replace("; ", "\n"))));
                rows.Add(O("i", id, "f", s.NeedsReview ? "cf" : miss ? "h" : "", "st", s.NeedsReview ? "wa" : s.IsExcluded ? "off" : miss ? "er" : "",
                    "c", O("on", !s.IsExcluded, "n", i + 1, "kd", Kind(s), "h", s.HeightMm > 0 ? Size(s) : "", "l", Vn(s.Length / 1000, 2), "to", Joined(s, no), "src", s.SizeSource ?? "", "cd", s.Confidence)));
            }
            foreach (CadDamperItem v in Vans) p.Add(O("p", L(R(v.Position.X * FT), R(v.Position.Y * FT), R(z)), "k", "van", "c", v.Host == null || v.Host.IsExcluded ? "#94A3B8" : "#7C3AED", "h", "Van " + v.TypeName + (v.Host == null ? ", không nằm trên ống nào nên không dựng" : ""), "t", v.TypeName));
            d["g"] = g; d["p"] = p;
            if (_sendLines) { _sendLines = false; d["bg"] = Back(Lines); }
            d["lg"] = L(L("#2563EB", "Ống"), L("#16A34A", "Côn, cút, chân rẽ"), L("#DC2626", "Chưa nối với ống nào"), L("#94A3B8", "Không dựng"));
            d["tabs"] = L(
                O("k", "d", "t", "Đoạn ống", "rows", rows, "cols", L(Col("on", "Dựng", 64, "t", "ck"), Col("n", "STT", 50, "r", 1), Col("kd", "Loại", 170), Col("h", "Rộng x cao (mm)", 140, "t", "txt", "e", 1, "need", "Nhập cao", "tip", "Gõ 400x250, hoặc chỉ gõ chiều cao"),
                    Col("l", "Dài (m)", 80, "r", 1), Col("to", "Nối với", 250), Col("src", "Kích thước lấy từ", 240, "g", 1), Col("cd", "Tin cậy", 72, "r", 1, "tip", "Điểm tin cậy đúng là ống gió, dưới " + CadToDuctService.ReviewThreshold + " là cần xác nhận"))),
                O("k", "cf", "t", "Cần xác nhận", "of", "d", "f", "cf", "w", 1, "none", "Không còn đoạn nào cần xác nhận.", "acts", L(L("skip", "Không phải ống, bỏ"), L("ok", "Đúng là ống, dựng"))),
                O("k", "hh", "t", "Thiếu chiều cao", "of", "d", "f", "h", "w", 1, "none", "Mọi đoạn đã có chiều cao."));
            List<CadDuctSegment> on = Ducts.Where(s => !s.IsExcluded).ToList(), bad = Missing();
            d["sum"] = L(L(on.Count, "đoạn"), L(Vn(on.Where(s => !s.IsRiser).Sum(s => s.Length) / 1000, 1), "m"), L(fit, "côn, cút, chân rẽ"), L(Vans.Count(v => v.Host != null && !v.Host.IsExcluded), "van"));
            List<object> need = new List<object>();
            if (Ducts.Count == 0) need.Add(O("t", "Chưa có đoạn ống nào để dựng", "go", GoF("ly")));
            else if (on.Count == 0) need.Add(O("t", "Tích đoạn ống cần dựng", "go", O("tab", "d")));
            if (!hasZ) need.Add(O("t", "Nhập cao độ tim ống", "go", GoF("el")));
            if (bad.Count > 0) need.Add(O("t", "Nhập chiều cao cho " + bad.Count + " đoạn", "go", GoRow("hh", "d" + no[bad[0]])));
            if (Find(Systems, Val("sys")) == null) need.Add(O("t", "Chọn hệ thống gió", "go", GoF("sys")));
            if (Find(Types, Val("type")) == null) need.Add(O("t", "Chọn loại ống gió", "go", GoF("type")));
            if (Find(Levels, Val("lv")) == null) need.Add(O("t", "Chọn tầng", "go", GoF("lv")));
            d["need"] = need;
        }

        /// <summary>Nét CAD làm nền: mảng x1, y1, x2, y2 (feet), lấy các nét dài trước, tối đa 6000 nét.</summary>
        private static List<object> Back(float[] f)
        {
            List<double[]> l = new List<double[]>();
            if (f != null) for (int i = 0; i + 3 < f.Length; i += 4) l.Add(new double[] { f[i] * FT, f[i + 1] * FT, f[i + 2] * FT, f[i + 3] * FT });
            return l.OrderByDescending(a => Math.Abs(a[0] - a[2]) + Math.Abs(a[1] - a[3])).Take(6000).Select(a => (object)L(Math.Round(a[0]), Math.Round(a[1]), Math.Round(a[2]), Math.Round(a[3]))).ToList();
        }

        private CadDuctSegment By(string id)
        {
            int n; if (string.IsNullOrEmpty(id) || !int.TryParse(id.Substring(1), out n) || n < 1) return null;
            List<CadDuctSegment> l = id[0] == 'f' ? Fittings : Ducts;
            return n <= l.Count ? l[n - 1] : null;
        }

        protected override string Cell(string tab, List<string> ids, string k, object v)
        {
            double w = 0, h = 0;
            if (k == "h")
            {
                Match m = Regex.Match(Txt(v), @"^\s*(\d+(?:[.,]\d+)?)(?:\s*[xX*×]\s*(\d+(?:[.,]\d+)?))?\s*$");
                if (!m.Success) return Bad("Gõ dạng 400x250, hoặc chỉ gõ chiều cao.");
                if (m.Groups[2].Success) { Num(m.Groups[1].Value, out w); Num(m.Groups[2].Value, out h); } else Num(m.Groups[1].Value, out h);
                if (h <= 0 || m.Groups[2].Success && w <= 0) return Bad("Kích thước phải lớn hơn 0.");
            }
            foreach (string i in ids)
            {
                CadDuctSegment d = By(i); if (d == null) continue;
                if (k == "on") Decide(d, Yes(v));
                else if (k == "h") { if (w > 0) d.WidthMm = w; d.HeightMm = h; d.SizeSource = "Nhập tay"; }
            }
            return "";
        }
        private static void Decide(CadDuctSegment d, bool build) { d.NeedsReview = false; d.IsExcluded = !build; }

        protected override string Act(string a, List<string> ids)
        {
            foreach (string i in ids) { CadDuctSegment d = By(i); if (d != null) Decide(d, a == "ok"); }
            int n = Ducts.Count(d => d.NeedsReview);
            return n > 0 ? "Còn " + n + " đoạn cần xác nhận." : "Đã xác nhận hết.";
        }

        protected override Dictionary<string, object> Ctx(string i)
        {
            CadDuctSegment d = By(i); if (d == null) return null;
            return O("h", i[0] == 'f' ? "Côn, cút, chân rẽ" : "Ống " + i.Substring(1), "m", L(L("on", "Dựng", !d.IsExcluded), L("off", "Không dựng", d.IsExcluded)));
        }
        protected override string Menu(string i, string a, List<string> ids)
        {
            List<string> l = new List<string>(ids); if (!l.Contains(i)) l = new List<string> { i };
            foreach (string x in l) { CadDuctSegment d = By(x); if (d != null) Decide(d, a == "on"); }
            return "";
        }

        protected override void Extent(string id, List<double[]> pts, List<ElementId> built)
        {
            CadDuctSegment d = By(id); if (d == null) return;
            foreach (object[] q in Shape(d)) pts.Add(new double[] { (double)q[0], (double)q[1] });
            if (d.CreatedDuctId != null && d.CreatedDuctId != ElementId.InvalidElementId) built.Add(d.CreatedDuctId);
        }

        protected override List<object> Place(Document doc, RView active)
        {
            Elevation();
            List<CadDuctSegment> ducts = Ducts.Where(d => !d.IsExcluded).ToList();
            List<CadConnectionEdge> edges = Edges.Where(e => !e.SegmentA.IsExcluded && !e.SegmentB.IsExcluded && (e.BridgePolygon == null || !e.BridgePolygon.IsExcluded)).ToList();
            CadChoice vd = Find(Dampers, Val("vd")); string report; int n;
            CadToDuctService.LastBuildProblems = new List<string>();
            try
            {
                n = CadToDuctService.BuildDuctsInRevit(doc, ducts, edges, Find(Systems, Val("sys")).Id, Find(Types, Val("type")).Id, Find(Levels, Val("lv")).Id, On("con"), On("tap"), out report,
                    Vans.Where(v => v.Host != null && !v.Host.IsExcluded).ToList(), vd == null || vd.Key == "" ? null : vd.Id);
            }
            catch (Exception ex) { HDToolWeb.Log("Dựng ống gió lỗi: " + ex); n = 0; report = "Lỗi dựng ống gió: " + ex.Message; }
            foreach (CadDuctSegment d in ducts) if (d.CreatedDuctId != null && d.CreatedDuctId != ElementId.InvalidElementId) Created.Add(d.CreatedDuctId);
            return Done(n, report, CadToDuctService.LastBuildProblems);
        }

        protected List<object> Done(int n, string report, List<string> problems)
        {
            string head = Regex.Replace(Regex.Replace(report ?? "", @"\nChi tiết: .*", "").Replace("✔ ", "").Replace("⚠ ", "").Replace(" | ", ", "), @"!?\s*\n", ". ");
            List<object> l = Results(head, n > 0, new List<string>());
            Dictionary<string, string> name = new Dictionary<string, string>();
            for (int i = 0; i < Ducts.Count; i++) name[CadToDuctService.DescribeSegment(Ducts[i])] = "d" + (i + 1);
            foreach (string p in problems.Take(200))
            {
                Dictionary<string, object> o = O("lv", "er", "lt", "Cần xem", "t", p);
                KeyValuePair<string, string> k = name.FirstOrDefault(x => p.Contains(x.Key));
                if (k.Value != null) o["go"] = GoRow("d", k.Value);
                l.Add(o);
            }
            int cf = Ducts.Count(d => d.NeedsReview);
            if (cf > 0) l.Add(O("lt", "Lưu ý", "t", "Không dựng " + cf + " đoạn cần xác nhận (nghi không phải ống gió).", "go", O("tab", "cf")));
            return l;
        }
    }
}
