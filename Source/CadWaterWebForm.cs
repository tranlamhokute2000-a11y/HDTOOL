using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Dựng Ống Cấp Nước Từ CAD, giao diện WebView2 (V197). Nhận diện: CadWaterService, dựng: CadWaterBuilder.</summary>
    public class CadWaterWebForm : CadWebForm
    {
        private static readonly string[] Std = { "d20", "d25", "d32", "d40", "d50", "d63", "d75", "d90", "DN15", "DN20", "DN25", "DN32", "DN40", "DN50", "DN65", "DN80", "DN100" };
        private readonly CadMemFile _mem = new CadMemFile("cadwater_systems.txt", '\t', true);
        protected List<CadChoice> Types = new List<CadChoice>(), Systems = new List<CadChoice>(), Levels = new List<CadChoice>(), Valves = new List<CadChoice>();
        /// <summary>Khóa loại ống -> các size {danh định, đường kính ngoài}.</summary>
        protected readonly Dictionary<string, List<double[]>> Sizes = new Dictionary<string, List<double[]>>();
        protected WaterRawData Raw;
        private string _rawCad;
        private readonly List<CadLayerRow> _layers = new List<CadLayerRow>();
        private List<WaterLayerInfo> _others = new List<WaterLayerInfo>();
        private WaterNetwork _net;
        private List<string> _sys = new List<string>();     // chỉ số hệ trong mạng ống -> khóa hệ Revit lúc nhận diện
        private double[] _box; private GasP? _pick;
        private bool _back;
        private readonly List<WPiece> _lostP = new List<WPiece>(); private readonly List<WEnd> _lostE = new List<WEnd>(); // size chọn tay, trục đứng nằm trên layer đang tắt: bật lại thì trả về

        public CadWaterWebForm(Func<Form> old) : base("water", "Dựng Ống Cấp Nước Từ CAD", old) { }

        protected override void Forget() { _net = null; _box = null; _pick = null; _lostP.Clear(); _lostE.Clear(); }
        protected override string PickPrompt { get { return "Bấm vào một nét ống cấp nước trên CAD Link"; } }

        // ---------- Danh sách, nhớ lựa chọn ----------

        protected override void LoadLists(Document doc, ElementId level)
        {
            List<PipeType> pt = new FilteredElementCollector(doc).OfClass(typeof(PipeType)).Cast<PipeType>().OrderBy(p => p.Name).ToList();
            Types = pt.Select(t => new CadChoice(t, t.Name)).ToList();
            Sizes.Clear(); foreach (PipeType t in pt) Sizes[t.Id.ToString()] = SizesOf(doc, t);
            Systems = new FilteredElementCollector(doc).OfClass(typeof(PipingSystemType)).Cast<PipingSystemType>().OrderBy(x => x.Name).Select(t => new CadChoice(t, t.Name)).ToList();
            Levels = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).Select(t => new CadChoice(t, t.Name)).ToList();
            LoadValves(doc);
            Defaults(Levels.Find(l => l.Id == level));
        }
        private void LoadValves(Document doc)
        {
            Valves = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_PipeAccessory).Cast<FamilySymbol>()
                .Select(f => new CadChoice(f, f.FamilyName + " : " + f.Name)).OrderBy(f => f.Name).ToList();
        }
        protected void Defaults(CadChoice level)
        {
            if (Types.Count == 0 || Types[0].Key != "") Types.Insert(0, new CadChoice("", "Chưa chọn"));
            if (Valves.Count == 0 || Valves[0].Key != "") Valves.Insert(0, new CadChoice("", "Không đặt van"));
            foreach (string k in new[] { "ppr", "th", "vn" }) if (!V.ContainsKey(k)) V[k] = "\0";
            CadChoice first = Types.Count > 1 ? Types[1] : Types[0];
            Keep("ppr", Types, Memory.Get("v_ppr", null), Types.Find(p => Has(p.Name, "ppr") || Has(p.Name, "pp-r") || Has(p.Name, "nhựa") || Has(p.Name, "plastic")) ?? first);
            Keep("th", Types, Memory.Get("v_th", null), Types.Find(p => Has(p.Name, "thép") || Has(p.Name, "steel") || Has(p.Name, "galv") || Has(p.Name, "mạ kẽm")) ?? first);
            Keep("vn", Valves, Memory.Get("v_vn", null), Valves.Find(f => f.Key != "" && (Has(f.Name, "van") || Has(f.Name, "valve"))));
            Keep("lv", Levels, null, level);
            if (!V.ContainsKey("dv")) V["dv"] = Memory.Get("v_dv", "1");
            if (!V.ContainsKey("ngan")) V["ngan"] = Memory.Get("v_ngan", "1");
            foreach (CadLayerRow r in _layers) if (Find(Systems, r.Sys) == null) r.Sys = SystemFor(r.Info);
        }
        protected override void FamilyLoaded(Document doc, string name)
        {
            LoadValves(doc); Defaults(null);
            CadChoice c = Valves.Find(f => f.Name.StartsWith(name + " : ", StringComparison.OrdinalIgnoreCase));
            if (c != null) { V["vn"] = c.Key; Memory.Set("v_vn", c.Name); }
        }

        /// <summary>Hệ đã chọn lần trước cho layer này, rồi cho loại nóng / lạnh, không có thì đoán theo tên hệ.</summary>
        private string SystemFor(WaterLayerInfo l)
        {
            CadChoice c = Named(Systems, _mem.Get("L\t" + l.Name, null)) ?? Named(Systems, _mem.Get("G\t" + l.SysGuess, null));
            if (c == null) c = l.SysGuess == 1 ? Systems.Find(s => Has(s.Name, "hot") || Has(s.Name, "nóng")) : Systems.Find(s => Has(s.Name, "cold") || Has(s.Name, "lạnh"));
            if (c == null) c = Systems.Find(s => Has(s.Name, "domestic") || Has(s.Name, "cấp nước") || Has(s.Name, "water"));
            if (c == null && Systems.Count > 0) c = Systems[0];
            return c == null ? "" : c.Key;
        }

        // ---------- Bản vẽ và layer ----------

        /// <summary>Đọc CAD, công cụ thử thay được. cached: chỉ lấy bản đã đọc trước đó.</summary>
        protected virtual WaterRawData LoadRaw(Document doc, ImportInstance cad, bool cached) { return CadWaterService.LoadFromCadLink(doc, cad, false, cached); }

        protected override void CadChanged(Document doc)
        {
            if (Raw != null && _rawCad == Cad) return;
            Raw = null; _layers.Clear(); _others.Clear();
            CadChoice c = Find(Cads, Cad); if (c == null) return;
            try { WaterRawData r = LoadRaw(doc, doc == null ? null : doc.GetElement(c.Id) as ImportInstance, true); if (r != null && r.Lines.Count + r.Polys.Count > 0) SetRaw(r); }
            catch (Exception ex) { HDToolWeb.Log("Cấp nước, đọc sẵn layer: " + ex.Message); }
        }
        private void SetRaw(WaterRawData r)
        {
            Raw = r; _rawCad = Cad; _layers.Clear();
            List<WaterLayerInfo> l = CadWaterService.AnalyzeLayers(r);
            foreach (WaterLayerInfo i in l.Where(x => x.Suggested)) _layers.Add(new CadLayerRow { Info = i, On = true, Sys = SystemFor(i) });
            _others = l.Where(x => !x.Suggested).ToList();
        }
        protected override string Read(Document doc, ImportInstance cad, bool reread)
        {
            if (Raw != null && _rawCad == Cad) return null;
            WaterRawData r = LoadRaw(doc, cad, false);
            if (r.Lines.Count + r.Polys.Count == 0) return r.Status;
            SetRaw(r);
            return null;
        }
        protected override string Layer(int i, bool? on, string s)
        {
            if (i < 0 || i >= _layers.Count) return "";
            CadLayerRow r = _layers[i];
            if (on.HasValue) r.On = on.Value;
            else { r.Sys = s; CadChoice c = Find(Systems, s); if (c != null) { _mem.Set("L\t" + r.Info.Name, c.Name); _mem.Set("G\t" + r.Info.SysGuess, c.Name); } }
            Redo();
            return "";
        }
        protected override string AddLayer(string n)
        {
            WaterLayerInfo l = _others.Find(x => x.Name == n); if (l == null) return "";
            _others.Remove(l); _layers.Add(new CadLayerRow { Info = l, On = true, Sys = SystemFor(l) });
            Redo();
            return "";
        }

        // ---------- Nhận diện ----------

        protected override string Recognize(double[] box, double[] pick)
        {
            _box = box; _pick = pick == null ? (GasP?)null : new GasP(pick[0], pick[1]);
            Scanned = true; Redo();
            ScanLog("CadWater_scan.log", "HDTOOL - Quét ống cấp nước " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + Raw.Status + "\r\n" + CadWaterService.Describe(_net));
            int n = _net.Live.Count();
            if (n == 0) return Bad(_layers.Count == 0 ? "Không có layer nào ghi chú size ống. Thêm layer ở ô bên trái." : "Không có nét ống nào để dựng trên layer đang bật.");
            return "Nhận " + n + " đoạn, " + _net.SizeTexts.Count + " ghi chú size, " + _net.Valves.Count + " van.";
        }

        /// <summary>Nhận diện lại theo layer đang bật, giữ size chọn tay và trục đứng đã đặt nếu trùng vị trí.</summary>
        private void Redo()
        {
            if (!Scanned || Raw == null) return;
            _sys = Systems.Select(s => s.Key).ToList();
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (CadLayerRow r in _layers) if (r.On) map[r.Info.Name] = Math.Max(0, _sys.IndexOf(r.Sys));
            WaterNetwork old = _net, net = CadWaterService.Recognize(Raw, map, _box, _pick);
            if (old != null)
            {
                bool changed = false;
                List<WPiece> ps = old.Pieces.Where(x => !string.IsNullOrEmpty(x.Manual)).Concat(_lostP).ToList(); _lostP.Clear();
                List<WEnd> es = old.Ends.Where(x => x.UserSet).Concat(_lostE).ToList(); _lostE.Clear();
                foreach (WPiece p in ps)
                {
                    WPiece q = net.Pieces.FirstOrDefault(x => GasP.Dist(x.A, p.A) < 1 && GasP.Dist(x.B, p.B) < 1);
                    if (q != null) { q.Manual = p.Manual; changed = true; } else _lostP.Add(p);
                }
                foreach (WEnd e in es)
                {
                    WEnd f = net.Ends.FirstOrDefault(x => GasP.Dist(x.N.P, e.N.P) < 1);
                    if (f != null) { f.Tick = e.Tick; f.ElevMm = e.ElevMm; f.Elbow = e.Elbow; f.ElbowDir = e.ElbowDir; f.UserSet = true; } else _lostE.Add(e);
                }
                if (changed) CadWaterService.Finish(net);
            }
            _net = net; _back = true;
        }

        // ---------- Ô thiết lập ----------

        protected override void Cfg(Dictionary<string, object> d)
        {
            d["ben"] = 1; d["menu"] = 1;
            d["colors"] = L(L("size", "Theo size"), L("sys", "Theo hệ"));
            d["none"] = "Chưa quét. Lần đầu đọc bản vẽ mất vài chục giây.";
            d["build"] = "Dựng ống nước vào Revit";
            d["modes"] = L(O("k", "see", "t", "Xem", "h", "Lăn chuột để phóng, kéo để dời. Bấm vào ống để chọn dòng, bấm chuột phải vào đầu ống để đặt trục đứng."),
                O("k", "tr", "t", "Chọn trục đứng", "on", "p", "box", 1, "tab", "e", "h", "Bấm đầu ống để bật hoặc tắt trục đứng. Kéo khung để chọn nhiều đầu một lúc.", "sub", O("n", "Cao độ đầu trục so với tầng", "v", TopText(), "u", "mm")));
            d["secs"] = L(
                Sec("Layer và hệ thống", O("t", "layers", "k", "ly", "v", _layers.Select(r => (object)O("n", r.Info.Name, "i", r.Info.Lines + " nét, " + r.Info.SizeHits + " ghi chú size", "on", r.On, "s", r.Sys)).ToList(), "o", Opts(Systems), "add", _others.Select(x => x.Name).ToList())),
                Sec("Cao độ", NumBox("el", "Tim ống ngang so với tầng", "mm", "req", 1, "p", "Ví dụ 2850"), Sel("lv", "Tầng", Levels), Chk("ngan", "Kéo dài đoạn cụt ngắn cho đủ chỗ đặt cút")),
                Sec("Loại ống và van", Sel("ppr", "Ghi chú D (ghép theo đường kính ngoài)", Types), Sel("th", "Ghi chú DN (ghép theo size danh định)", Types), Chk("dv", "Đặt van tại block van trong CAD"),
                    Sel("vn", "Family van", Valves, "b", L("load", "Nạp")), Note("Cút, tê, côn theo Routing Preferences của loại ống.")));
        }
        private string TopText() { return Memory.Get("v_trz", "600"); }
        private double Top() { double v; return Num(TopText(), out v) ? v : 600; }

        protected override string Set(string k, string v)
        {
            if (k == "ppr" || k == "th" || k == "vn") { CadChoice c = Find(k == "vn" ? Valves : Types, v); if (c != null) Memory.Set("v_" + k, c.Name); }
            else if (k == "dv" || k == "ngan") Memory.Set("v_" + k, v);
            return "";
        }

        // ---------- Bảng ----------

        private static bool Red(string n) { return Has(n, "hot") || Has(n, "nóng"); }
        private string SysName(int i) { CadChoice c = i >= 0 && i < _sys.Count ? Find(Systems, _sys[i]) : null; return c == null ? "Chưa có hệ" : c.Name; }
        private string SysColor(int i)
        {
            string n = SysName(i);
            return Red(n) ? "#E11D48" : Has(n, "cold") || Has(n, "lạnh") ? "#2563EB" : new[] { "#0D9488", "#7C3AED", "#EA580C" }[Math.Max(0, i) % 3];
        }
        private CadChoice TypeFor(string size) { CadChoice c = Find(Types, Val(CadWaterService.IsDn(size) ? "th" : "ppr")); return c == null || c.Key == "" ? null : c; }
        private string Fit(string size, out bool ok)
        {
            ok = false; CadChoice t = TypeFor(size);
            if (t == null) return "Chưa chọn loại ống " + (CadWaterService.IsDn(size) ? "cho ghi chú DN" : "cho ghi chú D");
            int n = CadWaterService.SizeNum(size); bool dn = CadWaterService.IsDn(size);
            List<double[]> l; if (!Sizes.TryGetValue(t.Key, out l)) l = new List<double[]>();
            double[] m = l.FirstOrDefault(s => Math.Abs(s[dn ? 0 : 1] - n) < 0.6);
            if (m != null) { ok = true; return t.Name + ", DN" + S0(m[0]) + " (Ø" + S0(m[1]) + ")"; }
            if (l.Any(s => Math.Abs(s[0] - n) < 0.6)) { ok = true; return t.Name + ", DN" + n + " (không có Ø" + n + ")"; }
            return t.Name + " không có size " + size;
        }
        private static bool NoSize(WPiece p) { return string.IsNullOrEmpty(p.Eff); }
        private static bool FromMain(WPiece p) { return p.Lvl == 6 && string.IsNullOrEmpty(p.Manual) && string.IsNullOrEmpty(p.Size); }
        private static readonly object[] Dirs = { L("E", "Đông"), L("W", "Tây"), L("N", "Bắc"), L("S", "Nam") };

        protected override void Data(Dictionary<string, object> d)
        {
            double z; bool hasZ = Num(Val("el"), out z);
            List<WPiece> live = _net.Live.ToList(), bad = live.Where(NoSize).ToList();
            List<string> ks = live.Where(p => !NoSize(p)).Select(p => p.Eff).Distinct().OrderBy(k => CadWaterService.IsDn(k)).ThenBy(k => CadWaterService.SizeNum(k)).ToList();
            Func<string, string> color = k => ks.IndexOf(k ?? "") < 0 ? "#DC2626" : Pal[ks.IndexOf(k) % Pal.Length];
            HashSet<WNode> conf = new HashSet<WNode>(_net.Conflicts);
            List<object> l = new List<object>(), p2 = new List<object>(), map = new List<object>(), rows = new List<object>(), ends = new List<object>(), see = new List<object>();
            foreach (WPiece p in _net.Pieces.OrderBy(x => x.Gray).ThenBy(x => x.Id))
            {
                string id = "r" + (p.Id + 1); bool cf = !p.Gray && (conf.Contains(p.N1) || conf.Contains(p.N2)), er = !p.Gray && NoSize(p);
                l.Add(O("i", id, "p", L(P3(p.A, z), P3(p.B, z)), "c", O("size", color(p.Eff), "sys", SysColor(p.Sys)), "t", NoSize(p) ? p.Gray ? "" : "?" : p.Eff, "off", p.Gray, "st", er ? "er" : "",
                    "h", "Đoạn " + (p.Id + 1) + ": " + (NoSize(p) ? "chưa có size" : p.Eff) + (p.Gray ? ", không dựng" : ", " + p.SrcText.ToLowerInvariant())));
                rows.Add(O("i", id, "st", p.Gray ? "off" : er || cf ? "er" : FromMain(p) ? "wa" : "", "c", O("on", !p.Gray, "n", p.Id + 1, "s", SysName(p.Sys), "z", p.Eff ?? "", "l", Vn(p.Len / 1000, 2),
                    "src", p.Gray ? "Không có ghi chú, coi là nét kiến trúc" : cf ? "Đổi size mà không có côn" : p.SrcText)));
            }
            int miss = 0;
            foreach (string k in ks)
            {
                List<WPiece> of = live.Where(p => p.Eff == k).ToList(); bool ok; string t = Fit(k, out ok); if (!ok) miss++;
                string note = string.Join(", ", of.Where(p => !string.IsNullOrEmpty(p.Note)).Select(p => p.Note).Distinct().Take(3).ToArray());
                map.Add(O("i", "m" + k, "st", ok ? "" : "er", "c", O("t", k + (note == "" || note == k ? "" : " (" + note + ")"), "n", of.Count, "l", Vn(of.Sum(p => p.Len) / 1000, 1), "ty", t)));
            }
            if (bad.Count > 0) map.Add(O("i", "m", "st", "er", "c", O("t", "Chưa có size", "n", bad.Count, "l", Vn(bad.Sum(p => p.Len) / 1000, 1), "ty", "Chọn size ở tab Đoạn ống")));
            foreach (WValve v in _net.Valves) if (!v.Piece.Gray) p2.Add(O("p", P3(v.P, z), "k", "van", "c", "#7C3AED", "h", "Van theo block CAD" + (string.IsNullOrEmpty(v.Name) ? "" : ": " + v.Name)));
            for (int i = 0; i < _net.Ends.Count; i++)
            {
                WEnd e = _net.Ends[i]; string id = "e" + (i + 1); bool up = e.ElevMm > z; string c = up ? "#2563EB" : "#EA580C";
                p2.Add(O("i", id, "pk", 1, "p", P3(e.N.P, z), "k", e.Tick ? up ? "up" : "down" : "end", "c", e.Tick ? c : "", "t", e.Tick ? Vn(e.ElevMm) : "",
                    "h", e.Tick ? "Trục đứng " + (up ? "lên" : "xuống") + " cao độ " + Vn(e.ElevMm) + (e.Elbow ? ", có cút chân hướng " + WEnd.DirName(e.ElbowDir) : "") : "Đầu ống" + (e.Short ? ", đoạn cụt ngắn" : "")));
                if (e.Tick)
                {
                    l.Add(O("p", L(P3(e.N.P, z), P3(e.N.P, e.ElevMm)), "c", c));
                    if (e.Elbow) l.Add(O("p", L(P3(e.N.P, e.ElevMm), P3(e.N.P + WEnd.DirVec(e.ElbowDir) * 260, e.ElevMm)), "c", c));
                }
                ends.Add(O("i", id, "st", e.Short ? "wa" : "", "ro", e.Tick ? e.Elbow ? "" : "d" : "el cut d", "c", O("on", e.Tick, "n", i + 1, "s", SysName(e.P.Sys), "z", (e.P.Eff ?? "?") + (e.Short ? " ngắn" : ""),
                    "el", e.Tick ? S0(e.ElevMm) : "", "di", e.Tick ? up ? "Lên" : "Xuống" : "", "cut", e.Tick && e.Elbow, "d", e.Tick && e.Elbow ? e.ElbowDir.ToString() : "")));
            }

            foreach (WPiece p in bad) see.Add(O("lv", "er", "lt", "Phải sửa", "t", "Đoạn " + (p.Id + 1) + " dài " + Vn(p.Len) + " mm chưa có size.", "go", GoRow("r", "r" + (p.Id + 1))));
            foreach (WNode n in _net.Conflicts) see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", "Đoạn " + (n.Pcs[0].Id + 1) + " đổi size " + n.Pcs[0].Eff + " sang " + n.Pcs[1].Eff + " mà CAD không có côn. Tool đặt côn tại đó khi dựng.", "go", GoRow("r", "r" + (n.Pcs[0].Id + 1))));
            if (miss > 0) see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", miss + " size không có trong loại ống đã chọn, dòng đỏ ở tab Ghi chú.", "go", O("tab", "m")));
            foreach (WPiece p in live.Where(FromMain)) see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", "Đoạn " + (p.Id + 1) + ": size " + p.Eff + " lấy từ ống chính sang nhánh tê, không có ghi chú riêng.", "go", GoRow("r", "r" + (p.Id + 1))));
            foreach (WEnd e in _net.Ends.Where(x => x.Short)) see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", "Đoạn " + (e.P.Id + 1) + " cụt, chỉ dài " + Vn(e.P.Len) + " mm. " + (On("ngan") ? "Tool tự kéo dài cho đủ chỗ đặt cút." : "Bật Kéo dài đoạn cụt ngắn nếu thiếu chỗ đặt cút."), "go", GoRow("r", "r" + (e.P.Id + 1))));
            int vans = _net.Valves.Count(v => !v.Piece.Gray), gray = _net.Pieces.Count(p => p.Gray);
            if (On("dv") && vans > 0 && Val("vn") == "") see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", "Có " + vans + " van trong CAD nhưng chưa chọn family van.", "go", GoF("vn")));
            if (_net.Crosses.Count > 0) see.Add(O("lt", "Lưu ý", "t", _net.Crosses.Count + " chỗ ống giao nhau không có điểm nối: dựng vượt nhau cùng cao độ, không đặt tê."));
            if (gray > 0) see.Add(O("lt", "Lưu ý", "t", gray + " đoạn không có ghi chú, côn hay van: coi là nét kiến trúc, không dựng. Tích cột Dựng để lấy lại."));
            if (_net.UnusedTexts > 0) see.Add(O("lt", "Lưu ý", "t", _net.UnusedTexts + " ghi chú size không nằm gần ống nào."));

            d["l"] = l; d["p"] = p2;
            if (_back) { _back = false; d["bg"] = Back(Raw, new HashSet<string>(_layers.Where(r => r.On).Select(r => r.Info.Name), StringComparer.OrdinalIgnoreCase), _net.Pieces.SelectMany(p => new[] { p.A, p.B })); }
            d["lg"] = O("size", ks.Select(k => (object)L(color(k), k)).ToList(), "sys", live.Select(p => p.Sys).Distinct().OrderBy(s => s).Select(s => (object)L(SysColor(s), SysName(s))).ToList());
            d["sz"] = Std.Concat(ks.Where(k => !Std.Contains(k))).ToList(); d["dir"] = Dirs;
            d["tabs"] = L(
                O("k", "m", "t", "Ghi chú", "rows", map, "none", "Không đọc được ghi chú size nào.", "cols", L(Col("t", "Ghi chú trong CAD", 180), Col("n", "Số đoạn", 80, "r", 1), Col("l", "Tổng dài (m)", 104, "r", 1), Col("ty", "Ghép với size trong Revit", 220, "g", 1))),
                O("k", "r", "t", "Đoạn ống", "rows", rows, "cols", L(Col("on", "Dựng", 64, "t", "ck", "tip", "Bật hoặc tắt cả nhóm nét liền nhau"), Col("n", "STT", 50, "r", 1), Col("s", "Hệ thống", 160), Col("z", "Size", 100, "e", 1, "o", "sz", "need", "Chọn size"),
                    Col("l", "Dài (m)", 72, "r", 1), Col("src", "Size lấy từ", 150, "g", 1))),
                O("k", "e", "t", "Đầu ống", "rows", ends, "none", "Không có đầu ống nào.", "acts", L(L("cut", "Thêm cút chân", "Đặt cút ở đầu xa của trục đứng"), L("bo", "Bỏ trục đứng")), "cols", L(Col("on", "Trục", 52, "t", "ck", "tip", "Tích để dựng trục đứng tại đầu ống này"), Col("n", "STT", 44, "r", 1),
                    Col("s", "Hệ thống", 160, "g", 1), Col("z", "Size", 76), Col("el", "Cao độ (mm)", 102, "e", 1, "t", "num", "r", 1, "tip", "Cao độ đầu trục đứng so với tầng"), Col("di", "Đi", 62), Col("cut", "Cút", 46, "t", "ck", "tip", "Cút ở chân trục đứng"),
                    Col("d", "Hướng", 78, "e", 1, "o", "dir", "tip", "Hướng cút chân"))),
                O("k", "w", "t", "Cần xem", "list", 1, "w", bad.Count, "rows", see, "none", "Không có gì cần xem."));
            d["sum"] = L(L(live.Count, "đoạn"), L(Vn(live.Sum(p => p.Len) / 1000, 1), "m"), L(CadWaterService.CountElbows(_net), "cút"), L(CadWaterService.CountTees(_net), "tê"), L(CadWaterService.CountReducers(_net), "côn"),
                L(On("dv") && Val("vn") != "" ? vans : 0, "van"), L(_net.Ends.Count(e => e.Tick), "trục đứng"));

            List<object> need = new List<object>();
            if (live.Count == 0) need.Add(O("t", "Chưa có đoạn ống nào để dựng", "go", GoF("ly")));
            if (!hasZ) need.Add(O("t", "Nhập cao độ tim ống ngang", "go", GoF("el")));
            if (bad.Count > 0) need.Add(O("t", "Chọn size cho " + bad.Count + " đoạn", "go", GoRow("r", "r" + (bad[0].Id + 1))));
            foreach (bool dn in new[] { false, true })
                if (Val(dn ? "th" : "ppr") == "" && ks.Any(k => CadWaterService.IsDn(k) == dn)) need.Add(O("t", "Chọn loại ống cho ghi chú " + (dn ? "DN" : "D"), "go", GoF(dn ? "th" : "ppr")));
            if (Systems.Count == 0) need.Add(O("t", "Dự án chưa có hệ thống ống nước", "go", GoF("ly")));
            if (Find(Levels, Val("lv")) == null) need.Add(O("t", "Chọn tầng", "go", GoF("lv")));
            d["need"] = need;
        }

        // ---------- Sửa bảng, bấm trên hình ----------

        private static int No(string id) { int n; return !string.IsNullOrEmpty(id) && int.TryParse(id.Substring(1), out n) ? n - 1 : -1; }
        private WPiece PieceOf(string id) { int n = No(id); return id.StartsWith("r") && n >= 0 && n < _net.Pieces.Count ? _net.Pieces[n] : null; }
        private WEnd EndOf(string id) { int n = No(id); return id.StartsWith("e") && n >= 0 && n < _net.Ends.Count ? _net.Ends[n] : null; }
        private List<WEnd> EndsOf(IEnumerable<string> ids) { return ids.Select(EndOf).Where(e => e != null).ToList(); }
        private static void Off(WEnd e) { e.Tick = e.Elbow = false; }

        protected override string Cell(string tab, List<string> ids, string k, object v)
        {
            if (tab == "e")
            {
                double z = 0; if (k == "el" && !Num(Txt(v), out z)) return Bad("Cao độ phải là số.");
                foreach (WEnd e in EndsOf(ids))
                {
                    e.UserSet = true;
                    if (k == "on") { if (!Yes(v)) Off(e); else if (!e.Tick) { e.Tick = true; e.ElevMm = Top(); } }
                    else if (!e.Tick) continue;
                    else if (k == "el") e.ElevMm = z;
                    else if (k == "cut") e.Elbow = Yes(v);
                    else if (k == "d" && Txt(v).Length == 1) e.ElbowDir = Txt(v)[0];
                }
                return "";
            }
            List<WPiece> l = ids.Select(PieceOf).Where(p => p != null).ToList();
            if (k == "on") foreach (int g in l.Select(p => p.Group).Distinct().ToList()) CadWaterService.SetGroupGray(_net, g, !Yes(v));
            else if (k == "z") { foreach (WPiece p in l) p.Manual = Txt(v) == p.Size ? "" : Txt(v); CadWaterService.Finish(_net); }
            return "";
        }

        protected override string Act(string a, List<string> ids)
        {
            foreach (WEnd e in EndsOf(ids))
            {
                e.UserSet = true;
                if (a == "bo") Off(e); else { if (!e.Tick) { e.Tick = true; e.ElevMm = Top(); } e.Elbow = true; }
            }
            return "";
        }

        protected override string Click(string mode, List<string> ids, bool box, string v)
        {
            double z; if (!Num(v, out z)) return Bad("Nhập cao độ đầu trục đứng trước.");
            Memory.Set("v_trz", S0(z));
            List<WEnd> l = EndsOf(ids);
            foreach (WEnd e in l) { e.UserSet = true; if (box || !e.Tick) { e.Tick = true; e.ElevMm = z; } else Off(e); }
            return l.Count > 1 ? "Đã chọn " + l.Count + " đầu ống làm trục đứng." : "";
        }

        protected override Dictionary<string, object> Ctx(string i)
        {
            WEnd e = EndOf(i); if (e == null) return null;
            List<object> m = new List<object> { L("on", e.Tick ? "Bỏ trục đứng" : "Đặt trục đứng"), L("el", "Đặt cao độ đầu trục"), L("cut", "Cút chân", e.Tick && e.Elbow), "-" };
            foreach (char c in "EWNS") m.Add(L("d" + c, "Cút hướng " + WEnd.DirName(c), e.Tick && e.Elbow && e.ElbowDir == c));
            return O("h", e.Tick ? "Trục đứng tới cao độ " + Vn(e.ElevMm) : "Đầu ống", "m", m);
        }

        protected override string Menu(string i, string a, List<string> ids)
        {
            WEnd first = EndOf(i); if (first == null) return "";
            List<string> all = ids.Contains(i) ? ids : new List<string> { i };
            if (a == "el") return Ask("Cao độ đầu trục so với tầng", S0(first.Tick ? first.ElevMm : Top()), "mm", O("ids", all));
            bool on = !first.Tick, cut = !(first.Tick && first.Elbow);
            foreach (WEnd e in EndsOf(all))
            {
                e.UserSet = true;
                if (a == "on" && !on) { Off(e); continue; }
                if (!e.Tick) { e.Tick = true; e.ElevMm = Top(); }
                if (a == "cut") e.Elbow = cut;
                else if (a.Length == 2 && a[0] == 'd') { e.Elbow = true; e.ElbowDir = a[1]; }
            }
            return "";
        }
        protected override string Answer(Dictionary<string, object> a, double v)
        {
            System.Collections.IEnumerable ids = a["ids"] as System.Collections.IEnumerable; if (ids == null) return "";
            foreach (WEnd e in EndsOf(ids.Cast<object>().Select(Txt))) { e.UserSet = true; e.Tick = true; e.ElevMm = v; }
            Memory.Set("v_trz", S0(v));
            return "";
        }

        protected override void Extent(string id, List<double[]> pts, List<ElementId> built)
        {
            WEnd e = EndOf(id); if (e != null) { pts.Add(new double[] { e.N.P.X, e.N.P.Y }); return; }
            foreach (WPiece p in id.StartsWith("m") ? _net.Live.Where(x => (x.Eff ?? "") == id.Substring(1)).ToList() : new List<WPiece> { PieceOf(id) })
                if (p != null) { pts.Add(new double[] { p.A.X, p.A.Y }); pts.Add(new double[] { p.B.X, p.B.Y }); }
        }
        protected override string RowOf(int number, double[] at)
        {
            if (at == null) return number > 0 && number <= _net.Pieces.Count ? "r" + number : null;
            return Near(_net, new GasP(at[0], at[1]));
        }
        /// <summary>Đầu ống trong 20 mm, không có thì đoạn ống gần nhất trong 500 mm.</summary>
        internal static string Near(WaterNetwork net, GasP q)
        {
            int e = net.Ends.FindIndex(x => GasP.Dist(x.N.P, q) < 20); if (e >= 0) return "e" + (e + 1);
            WPiece p = net.Live.OrderBy(x => CadWaterService.DistSeg(q, x.A, x.B)).FirstOrDefault();
            return p != null && CadWaterService.DistSeg(q, p.A, p.B) < 500 ? "r" + (p.Id + 1) : null;
        }

        // ---------- Dựng ----------

        protected override List<object> Place(Document doc, RView active)
        {
            WaterBuildOptions o = new WaterBuildOptions(); List<string> sys = _sys;
            Num(Val("el"), out o.ElevMm);
            o.LevelId = Find(Levels, Val("lv")).Id;
            CadChoice a = Find(Types, Val("ppr")), b = Find(Types, Val("th")), vn = Find(Valves, Val("vn"));
            if (a != null) o.PprTypeId = a.Id;
            if (b != null) o.SteelTypeId = b.Id;
            o.SystemOf = i => { CadChoice s = i >= 0 && i < sys.Count ? Find(Systems, sys[i]) : null; return s == null ? ElementId.InvalidElementId : s.Id; };
            o.Valve = vn == null ? null : vn.Tag as FamilySymbol; o.PlaceValves = On("dv"); o.ExtendShort = On("ngan");
            WaterBuildResult r;
            try { r = CadWaterBuilder.Build(doc, _net, o); }
            catch (Exception ex) { HDToolWeb.Log("Dựng ống cấp nước lỗi: " + ex); r = new WaterBuildResult(); r.Failures.Add(ex.Message); }
            Created.AddRange(r.Created);
            return Results(r.Pipes == 0 ? "Chưa dựng được ống nào." : string.Format("{0} ống, {1} cút, {2} tê, {3} côn, {4} chữ thập, {5} van, {6} trục đứng, {7} cút chân, {8} đoạn cụt được kéo dài.",
                r.Pipes, r.Elbows, r.Tees, r.Transitions, r.Crosses, r.Valves, r.Drops, r.FootElbows, r.Extended), r.Pipes > 0, r.Failures);
        }
    }
}
