using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Dựng Ống Gas Từ CAD, giao diện WebView2 (V197). Nhận diện: CadGasService, dựng: CadGasBuilder.</summary>
    public class CadGasWebForm : CadWebForm
    {
        protected List<CadChoice> Types = new List<CadChoice>(), Systems = new List<CadChoice>(), Levels = new List<CadChoice>(), Refnets = new List<CadChoice>(), Layers = new List<CadChoice>();
        protected GasRawData Raw;
        private string _rawCad;
        private GasNetwork _net;
        private readonly Dictionary<string, string> _keyType = new Dictionary<string, string>(), _keyText = new Dictionary<string, string>();

        public CadGasWebForm(Func<Form> old) : base("gas", "Dựng Ống Gas Từ CAD", old) { }

        protected override void Forget() { _net = null; }
        protected override string PickPrompt { get { return "Bấm vào một nét ống gas trên CAD Link"; } }

        protected override void LoadLists(Document doc, ElementId level)
        {
            Types = new FilteredElementCollector(doc).OfClass(typeof(PipeType)).Cast<PipeType>().Select(t => new CadChoice(t, t.Name)).ToList();
            Systems = new FilteredElementCollector(doc).OfClass(typeof(PipingSystemType)).Cast<PipingSystemType>().OrderBy(x => x.Name).Select(t => new CadChoice(t, t.Name)).ToList();
            Levels = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).Select(t => new CadChoice(t, t.Name)).ToList();
            LoadRefnets(doc);
            Defaults(Levels.Find(l => l.Id == level));
        }
        private void LoadRefnets(Document doc)
        {
            Refnets = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_PipeAccessory).Cast<FamilySymbol>()
                .Select(f => new CadChoice(f, f.FamilyName + " : " + f.Name)).OrderBy(f => f.Name).ToList();
        }
        /// <summary>Sắp loại ống theo cỡ gas, chọn sẵn hệ, tầng, Refnet.</summary>
        protected void Defaults(CadChoice level)
        {
            Types.Sort((a, b) =>
            {
                double a1, a2, b1, b2;
                bool pa = CadGasService.TryParseTypeName(a.Name, out a1, out a2), pb = CadGasService.TryParseTypeName(b.Name, out b1, out b2);
                if (pa != pb) return pa ? -1 : 1;
                if (pa) { int c = a1.CompareTo(b1); return c != 0 ? c : a2.CompareTo(b2); }
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            if (Refnets.Count == 0 || Refnets[0].Key != "") Refnets.Insert(0, new CadChoice("", "Không đặt Refnet"));
            Keep("sys", Systems, Memory.Get("v_sys", null), Systems.Find(x => Has(x.Name, "refriger") || Has(x.Name, "gas") || Has(x.Name, "lạnh")));
            Keep("lv", Levels, null, level);
            if (!V.ContainsKey("rf")) V["rf"] = "\0";
            Keep("rf", Refnets, Memory.Get("v_rf", null), Refnets.Find(f => f.Key != "" && Has(f.Name, "refnet") && Has(f.Name, "thangtam")) ?? Refnets.Find(f => f.Key != "" && Has(f.Name, "refnet")));
            if (!V.ContainsKey("bk")) V["bk"] = Memory.Get("v_bk", "1");
            if (!V.ContainsKey("nn")) V["nn"] = Memory.Get("v_nn", "1");
        }
        protected override void FamilyLoaded(Document doc, string name)
        {
            LoadRefnets(doc); Defaults(null);
            CadChoice c = Refnets.Find(f => f.Name.StartsWith(name + " : ", StringComparison.OrdinalIgnoreCase));
            if (c != null) { V["rf"] = c.Key; Memory.Set("v_rf", c.Name); }
        }

        protected override void CadChanged(Document doc)
        {
            CadChoice c = Find(Cads, Cad);
            SetLayers(c == null ? new List<string>() : CadToDuctService.GetLayersFromCadLink(doc.GetElement(c.Id) as ImportInstance, doc));
        }
        protected void SetLayers(List<string> l)
        {
            Layers = l.Select(x => new CadChoice(x, x)).ToList();
            V.Remove("ly");
            Keep("ly", Layers, Memory.Get("v_ly", null), Layers.Find(x => Has(x.Name, "GAS")) ?? Layers.Find(x => Has(x.Name, "REF")));
        }

        protected override void Cfg(Dictionary<string, object> d)
        {
            d["modes"] = L(O("k", "see", "t", "Xem", "h", "Lăn chuột để phóng, kéo để dời, bấm vào ống để chọn dòng."));
            d["none"] = "Chưa quét. Chọn đúng layer ống gas rồi quét.";
            d["build"] = "Dựng ống gas vào Revit";
            d["secs"] = L(
                Sec("Bản vẽ", Sel("ly", "Layer ống gas", Layers)),
                Sec("Cao độ và hệ thống", NumBox("el", "Tim ống so với tầng", "mm", "req", 1, "p", "Ví dụ 2850"), Sel("lv", "Tầng", Levels), Sel("sys", "Hệ thống ống", Systems),
                    Note("Ống vẽ đường kính 41,3 mm, Type ghi đúng cỡ. Cút theo Routing Preferences của Type.")),
                Sec("Bộ chia Refnet", Sel("rf", "Family", Refnets, "b", L("load", "Nạp")), Chk("bk", "Chỗ chia không có block trong CAD vẫn đặt Refnet"), Chk("nn", "Nắn đầu nhánh thẳng vào Refnet")));
        }

        protected override string Set(string k, string v)
        {
            if (k == "sys" || k == "rf" || k == "ly") { CadChoice c = Find(k == "sys" ? Systems : k == "rf" ? Refnets : Layers, v); if (c != null) Memory.Set("v_" + k, c.Name); }
            else if (k == "bk" || k == "nn") Memory.Set("v_" + k, v);
            return k == "ly" && Scanned ? "Đổi layer thì quét lại mới có tác dụng." : "";
        }

        protected override string CheckScan() { return Val("ly") == "" ? "Chưa chọn layer ống gas." : null; }

        protected override string Read(Document doc, ImportInstance cad, bool reread)
        {
            if (Raw == null || _rawCad != Cad) { Raw = CadGasService.LoadFromCadLink(doc, cad, false); _rawCad = Cad; }
            if (Raw.Polys.Count == 0) { string s = Raw.Status; Raw = null; return s; }
            return null;
        }

        protected override string Recognize(double[] box, double[] pick)
        {
            GasP? a = null, b = null;
            if (box != null) { a = new GasP(box[0], box[1]); b = new GasP(box[2], box[3]); }
            GasNetwork net = CadGasService.Recognize(Raw, Val("ly"), a, b);
            if (pick != null && net.Runs.Count > 0) net = CadGasService.KeepConnected(net, new GasP(pick[0], pick[1]));
            net.Diag = Raw.Status;
            ScanLog("CadGas_scan.log", "HDTOOL - Quét ống gas " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + Raw.Status + "\r\n" + CadGasService.Describe(net));
            _net = net;
            List<string> names = Types.Select(t => t.Name).ToList();
            _keyText.Clear();
            foreach (GasRun r in net.Runs)
            {
                if (!r.HasLabel) continue;
                string t;
                if (!_keyText.TryGetValue(r.Key, out t)) _keyText[r.Key] = r.LabelRaw;
                else if (!t.Split(new[] { " ; " }, StringSplitOptions.None).Contains(r.LabelRaw)) _keyText[r.Key] = t + " ; " + r.LabelRaw;
                if (!_keyType.TryGetValue(r.Key, out t) || t != "" && !names.Contains(t)) _keyType[r.Key] = CadGasService.MatchTypeName(r.A, r.B, names) ?? "";
            }
            if (net.Runs.Count == 0) return Bad("Không tìm thấy nét ống nào trên layer đã chọn.");
            return "Nhận " + net.Runs.Count + " đoạn, " + _keyText.Count + " cỡ ống, " + net.ArrowTextCount + " ghi chú có mũi tên, " + net.PlainTextCount + " ghi chú không mũi tên.";
        }

        // ---------- Bảng ----------

        private string TypeOf(GasRun r)
        {
            if (!string.IsNullOrEmpty(r.ManualType)) return r.ManualType;
            string t;
            return r.HasLabel && _keyType.TryGetValue(r.Key, out t) ? t ?? "" : "";
        }
        private static string Source(GasRun r)
        {
            if (!string.IsNullOrEmpty(r.ManualType)) return "Chọn tay";
            switch (r.Source)
            {
                case GasSizeSource.Arrow: return r.SourcePolys.Count > 1 ? "Mũi tên, lấy sang đoạn nối" : "Mũi tên ghi chú";
                case GasSizeSource.Text: return "Chữ gần ống";
                case GasSizeSource.Propagated: return "Lấy theo đoạn nối";
                default: return "Chưa có";
            }
        }
        private static double Second(string k) { double v; string[] p = k.Split('/'); return p.Length == 2 && Num(p[1], out v) ? v : 0; }
        private List<string> Keys() { return _keyText.Keys.OrderBy(Second).ThenBy(x => x, StringComparer.Ordinal).ToList(); }

        protected override void Data(Dictionary<string, object> d)
        {
            List<string> ks = Keys();
            double z; bool hasZ = Num(Val("el"), out z);
            List<GasRun> bad = _net.Runs.Where(r => TypeOf(r) == "").ToList();
            Func<string, string> color = k => ks.IndexOf(k) < 0 ? "#DC2626" : Pal[ks.IndexOf(k) % Pal.Length];
            List<object> l = new List<object>(), rows = new List<object>(), map = new List<object>(), p = new List<object>();
            foreach (GasRun r in _net.Runs)
            {
                string id = "r" + (r.Id + 1), ty = TypeOf(r); List<double> el = r.ElbowAngles;
                l.Add(O("i", id, "p", r.Pts.Select(q => (object)L(R(q.X), R(q.Y), R(z))).ToList(), "c", color(r.Key), "t", r.HasLabel ? r.Key : "?", "st", ty == "" ? "er" : "",
                    "h", "Đoạn " + (r.Id + 1) + ": " + (r.HasLabel ? r.LabelRaw : "chưa có ghi chú") + "\n" + (ty == "" ? "Chưa có Type" : ty)));
                rows.Add(O("i", id, "st", ty == "" ? "er" : "", "c", O("n", r.Id + 1, "t", r.HasLabel ? r.LabelRaw : "", "ty", ty, "l", Vn(r.LengthMm / 1000, 2),
                    "e", el.Count == 0 ? "" : el.Count + " cái, " + string.Join("°, ", el.Distinct().Select(a => a.ToString("0")).ToArray()) + "°", "s", Source(r))));
            }
            for (int i = 0; i < ks.Count; i++)
            {
                string t; _keyType.TryGetValue(ks[i], out t);
                List<GasRun> of = _net.Runs.Where(r => r.HasLabel && r.Key == ks[i]).ToList();
                map.Add(O("i", "m" + i, "st", string.IsNullOrEmpty(t) ? "er" : "", "c", O("t", _keyText[ks[i]], "n", of.Count, "ty", t ?? "", "l", Vn(of.Sum(r => r.LengthMm) / 1000, 1))));
            }
            bool rf = Val("rf") != "";
            List<GasJunction> js = rf ? _net.Junctions.Where(j => j.FromBlock || On("bk")).ToList() : new List<GasJunction>();
            foreach (GasJunction j in js) p.Add(O("p", L(R(j.Center.X), R(j.Center.Y), R(z)), "k", "ref", "c", "#EA580C", "h", j.FromBlock ? "Refnet theo block CAD" : "Refnet tool tự đặt"));
            d["l"] = l; d["p"] = p;
            d["ty"] = Types.Select(t => t.Name).Distinct().ToList();
            List<object> lg = ks.Select(k => (object)L(color(k), k)).ToList();
            if (js.Count > 0) lg.Add(L("#EA580C", "Refnet"));
            d["lg"] = lg;
            d["tabs"] = L(
                O("k", "m", "t", "Ghi chú và Type", "rows", map, "none", "Không đọc được ghi chú cỡ ống nào. Chọn Type ở tab Đoạn ống.", "cols", L(Col("t", "Ghi chú trong CAD", 200), Col("n", "Số đoạn", 90, "r", 1),
                    Col("ty", "Type trong Revit", 260, "e", 1, "o", "ty", "g", 1, "need", "Chọn Type"), Col("l", "Tổng dài (m)", 120, "r", 1))),
                O("k", "r", "t", "Đoạn ống", "rows", rows, "cols", L(Col("n", "STT", 50, "r", 1), Col("t", "Ghi chú", 160, "p", "Không có"), Col("ty", "Type trong Revit", 220, "e", 1, "o", "ty", "g", 1, "need", "Chọn Type"),
                    Col("l", "Dài (m)", 90, "r", 1), Col("e", "Cút", 150, "p", "Không"), Col("s", "Cỡ lấy từ", 180))));
            d["sum"] = L(L(_net.Runs.Count, "đoạn"), L(Vn(_net.Runs.Sum(r => r.LengthMm) / 1000, 1), "m"), L(_net.Runs.Sum(r => r.ElbowAngles.Count), "cút"), L(js.Count, "Refnet"));
            List<object> need = new List<object>();
            if (_net.Runs.Count == 0) need.Add(O("t", "Chưa có đoạn ống nào để dựng", "go", GoF("ly")));
            if (!hasZ) need.Add(O("t", "Nhập cao độ tim ống", "go", GoF("el")));
            if (bad.Count > 0) need.Add(O("t", "Chọn Type cho " + bad.Count + " đoạn", "go", GoRow("r", "r" + (bad[0].Id + 1))));
            if (Find(Systems, Val("sys")) == null) need.Add(O("t", "Chọn hệ thống ống", "go", GoF("sys")));
            if (Find(Levels, Val("lv")) == null) need.Add(O("t", "Chọn tầng", "go", GoF("lv")));
            d["need"] = need;
        }

        private GasRun By(string id) { return _net == null ? null : _net.Runs.Find(r => "r" + (r.Id + 1) == id); }

        protected override string Cell(string tab, List<string> ids, string k, object v)
        {
            string t = Txt(v);
            if (tab == "m") { List<string> ks = Keys(); foreach (string i in ids) { int n; if (int.TryParse(i.Substring(1), out n) && n < ks.Count) _keyType[ks[n]] = t; } return ""; }
            foreach (string i in ids)
            {
                GasRun r = By(i); if (r == null) continue;
                string map; _keyType.TryGetValue(r.Key ?? "", out map);
                r.ManualType = r.HasLabel && t == map ? "" : t;
            }
            return "";
        }

        protected override void Extent(string id, List<double[]> pts, List<ElementId> built)
        {
            if (id.StartsWith("m")) { int n; List<string> ks = Keys(); if (int.TryParse(id.Substring(1), out n) && n < ks.Count) foreach (GasRun q in _net.Runs) if (q.Key == ks[n]) foreach (GasP a in q.Pts) pts.Add(new double[] { a.X, a.Y }); return; }
            GasRun r = By(id); if (r == null) return;
            foreach (GasP q in r.Pts) pts.Add(new double[] { q.X, q.Y });
        }
        protected override string RowOf(int number, double[] at) { return number > 0 && number <= _net.Runs.Count ? "r" + number : null; }

        protected override List<object> Place(Document doc, RView active)
        {
            GasBuildOptions o = new GasBuildOptions();
            Num(Val("el"), out o.OffsetMm);
            o.SystemTypeId = Find(Systems, Val("sys")).Id; o.LevelId = Find(Levels, Val("lv")).Id;
            CadChoice rf = Find(Refnets, Val("rf")); o.Refnet = rf == null ? null : rf.Tag as FamilySymbol;
            o.AutoRefnet = On("bk"); o.Straighten = On("nn");
            o.TypeOf = r => { CadChoice t = Named(Types, TypeOf(r)); return t == null ? ElementId.InvalidElementId : t.Id; };
            GasBuildResult res;
            try { res = CadGasBuilder.Build(doc, _net, o); }
            catch (Exception ex) { HDToolWeb.Log("Dựng ống gas lỗi: " + ex); res = new GasBuildResult(); res.Failures.Add(ex.Message); }
            Created.AddRange(res.Created);
            return Results(res.Pipes == 0 ? "Chưa dựng được ống nào." : string.Format("{0} đoạn ({1} ống), {2} cút, {3} Refnet, trong đó {4} chỗ không có block CAD.", res.RunsBuilt, res.Pipes, res.Elbows, res.Refnets, res.RefnetAuto), res.Pipes > 0, res.Failures);
        }
    }
}
