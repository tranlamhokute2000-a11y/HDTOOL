using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Form = System.Windows.Forms.Form;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Dựng Ống Thoát Nước Từ CAD, giao diện WebView2 (V197). Mô hình: DrainModel, dựng: CadDrainBuilder. Tuyến đang làm tự lưu, mở lại đúng như vậy.</summary>
    public class CadDrainWebForm : CadWebForm
    {
        private const int VP = CadDrainService.VP;
        private static readonly string[] Code = CadDrainService.SysCode, Vi = { "Nước phân", "Nước thải", "Nước mưa", "Thông hơi" }, SysCol = { "#A16207", "#16A34A", "#2563EB", "#9333EA" };
        private static readonly string[] Fix = { "Không có", "Thiết bị theo block", "Thoát sàn", "Thoát xí", "Thoát tiểu", "Lavabo, chậu", "Chậu bếp", "Máy giặt" };
        private static readonly string[] Std = { "DN32", "DN40", "DN50", "DN65", "DN80", "DN100", "DN125", "DN150", "DN200" };
        private static readonly string[][] Guess = { new[] { "phân", "soil", "sanitary", "sewage" }, new[] { "thải", "waste", "sanitary" }, new[] { "mưa", "storm", "rain" }, new[] { "thông hơi", "vent" } };
        /// <summary>Ô phụ kiện -> khóa trong file nhớ cũ.</summary>
        private static readonly Dictionary<string, string> FamKey = new Dictionary<string, string> { { "xi", "TRAP" }, { "tt", "CLEAN" }, { "cap", "CAP" }, { "vt", "VPTEE" }, { "y", "WYE" } };

        private readonly CadMemFile _mem = new CadMemFile("caddrain_systems.txt", '\t');
        protected List<CadChoice> Types = new List<CadChoice>(), Systems = new List<CadChoice>(), Levels = new List<CadChoice>();
        /// <summary>Mọi Pipe Fitting, Pipe Accessory; riêng tê 90°; riêng Pipe Fitting (chọn Y 45°).</summary>
        protected List<CadChoice> Parts = new List<CadChoice>(), Tees = new List<CadChoice>(), Fittings = new List<CadChoice>();
        protected readonly Dictionary<string, List<double[]>> Sizes = new Dictionary<string, List<double[]>>();
        /// <summary>Cao độ tầng (mm).</summary>
        protected readonly Dictionary<string, double> Elev = new Dictionary<string, double>();
        protected string Project = "";
        protected WaterRawData Raw;
        private string _rawCad;
        private readonly List<CadLayerRow> _layers = new List<CadLayerRow>();
        private List<WaterLayerInfo> _others = new List<WaterLayerInfo>();
        private Dictionary<string, int> _guess = new Dictionary<string, int>();
        private WaterNetwork _net; private DrainModel _model;
        private double[] _box; private GasP? _pick;
        private List<KeyValuePair<GasP, int>> _joins = new List<KeyValuePair<GasP, int>>();
        private CadDrainService.DrainRouteSave _restore;
        private DrainCluster _askC; private WNode _askN; private double _lastHigh = double.NaN;
        private bool _back;

        public CadDrainWebForm(Func<Form> old) : base("drain", "Dựng Ống Thoát Nước Từ CAD", old) { }

        protected override void Forget() { _net = null; _model = null; _box = null; _pick = null; _restore = null; _joins = new List<KeyValuePair<GasP, int>>(); }
        protected override string PickPrompt { get { return "Bấm vào một nét ống thoát nước trên CAD Link"; } }

        // ---------- Danh sách, nhớ lựa chọn ----------

        protected override void LoadLists(Document doc, ElementId level)
        {
            Project = doc.Title;
            List<PipeType> pt = new FilteredElementCollector(doc).OfClass(typeof(PipeType)).Cast<PipeType>().OrderBy(p => p.Name).ToList();
            Types = pt.Select(t => new CadChoice(t, t.Name)).ToList();
            Sizes.Clear(); foreach (PipeType t in pt) Sizes[t.Id.ToString()] = SizesOf(doc, t);
            Systems = new FilteredElementCollector(doc).OfClass(typeof(PipingSystemType)).Cast<PipingSystemType>().OrderBy(x => x.Name).Select(t => new CadChoice(t, t.Name)).ToList();
            List<Level> lv = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).ToList();
            Levels = lv.Select(t => new CadChoice(t, t.Name)).ToList();
            Elev.Clear(); foreach (Level l in lv) Elev[l.Id.ToString()] = l.Elevation * FT;
            LoadParts(doc);
            Defaults(Levels.Find(l => l.Id == level));
        }
        private void LoadParts(Document doc)
        {
            List<FamilySymbol> f = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).WherePasses(new LogicalOrFilter(new ElementCategoryFilter(BuiltInCategory.OST_PipeFitting), new ElementCategoryFilter(BuiltInCategory.OST_PipeAccessory)))
                .Cast<FamilySymbol>().OrderBy(x => x.FamilyName + " : " + x.Name).ToList();
            Func<FamilySymbol, CadChoice> c = x => new CadChoice(x, x.FamilyName + " : " + x.Name);
            Parts = f.Select(c).ToList();
            Tees = f.Where(IsTee).Select(c).ToList();
            Fittings = f.Where(x => x.Category != null && x.Category.Id.Value == (long)BuiltInCategory.OST_PipeFitting).Select(c).ToList();
        }
        private static bool IsTee(FamilySymbol f)
        {
            try { Parameter p = f.Family.get_Parameter(BuiltInParameter.FAMILY_CONTENT_PART_TYPE); return p != null && p.AsInteger() == (int)PartType.Tee; }
            catch { return false; }
        }
        private static string Fam(CadChoice c) { int i = c.Name.IndexOf(" : ", StringComparison.Ordinal); return i > 0 ? c.Name.Substring(0, i) : c.Name; }
        private static string Typ(CadChoice c) { int i = c.Name.IndexOf(" : ", StringComparison.Ordinal); return i > 0 ? c.Name.Substring(i + 3) : ""; }
        /// <summary>Tên có nghĩa Y 45°: chữ Y đứng riêng, wye, lateral, chếch nhánh.</summary>
        private static bool IsWye(string s) { return Regex.IsMatch(s, @"(^|[^A-Za-z])[Yy]([^A-Za-z]|$)") || Has(s, "wye") || Has(s, "lateral") || Has(s, "chếch nhánh") || Has(s, "y45"); }
        private static bool Any(string s, params string[] k) { return k.Any(x => Has(s, x)); }

        protected void Defaults(CadChoice level)
        {
            if (Types.Count == 0 || Types[0].Key != "") Types.Insert(0, new CadChoice("", "Chưa chọn"));
            if (!V.ContainsKey("ty")) V["ty"] = "\0";
            Keep("ty", Types, _mem.Get("TYPE", null), Types.Find(p => Any(p.Name, "upvc", "pvc", "thoát", "drain", "hdpe")) ?? (Types.Count > 1 ? Types[1] : Types[0]));
            for (int i = 0; i < 4; i++)
            {
                CadChoice g = null;
                foreach (string k in Guess[i]) if (g == null) g = Systems.Find(x => Has(x.Name, k));
                Keep(Code[i], Systems, _mem.Get(Code[i], null), g);
            }
            bool newLevel = Find(Levels, Val("lv")) == null;
            Keep("lv", Levels, null, level);
            if (newLevel || Find(Levels, Val("rf")) == null) RefFromLevel();
            if (!V.ContainsKey("sl")) V["sl"] = MemNum("SLOPE", "2");
            if (!V.ContainsKey("top")) V["top"] = MemNum("TOP", "500");
            if (!V.ContainsKey("vp")) V["vp"] = MemNum("VPZ", "");

            CadChoice ty = Find(Types, Val("ty"));
            string[] brand = (ty == null || ty.Key == "" ? "" : ty.Name).Split(new[] { '_', ' ', '-' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 4).ToArray();
            Func<CadChoice, bool> same = f => brand.Any(w => Has(Fam(f), w)), plastic = f => Any(Fam(f), "pvc", "hdpe", "nhựa"), wye = f => IsWye(Fam(f)) || IsWye(Typ(f));
            KeepFam("xi", Parts, Parts.Find(f => Any(Fam(f), "trap", "xi phông", "xiphong", "siphon")));
            KeepFam("tt", Parts, Parts.Find(f => Any(Fam(f), "thông tắc", "cleanout", "clean out")) ?? Parts.Find(f => Any(Fam(f), "nắp", "cap", "plug")));
            KeepFam("cap", Parts, Parts.Find(f => Any(Fam(f), "nắp bịt", "bịt", "end cap") && !Has(Fam(f), "thông tắc")) ?? Parts.Find(f => Any(Fam(f), "nắp", "cap") && !Any(Fam(f), "thông tắc", "clean")));
            KeepFam("vt", Tees, Tees.Find(f => same(f) && !Has(Fam(f), "y ")) ?? Tees.Find(f => plastic(f) && Any(Fam(f), "tê", "tee")) ?? Tees.Find(f => plastic(f)));
            KeepFam("y", Fittings, Fittings.Find(f => wye(f) && same(f) && IsWye(Typ(f))) ?? Fittings.Find(f => wye(f) && same(f)) ?? Fittings.Find(f => wye(f) && plastic(f)));
        }
        private string MemNum(string k, string def) { string s = _mem.Get(k, ""); double v; return Num(s, out v) ? s : def; }
        private void KeepFam(string k, List<CadChoice> l, CadChoice guess)
        {
            if (V.ContainsKey(k) && (Val(k) == "" || Find(l, Val(k)) != null)) return;
            string m = _mem.Get(FamKey[k], null);
            CadChoice c = m == "-" ? null : Named(l, m) ?? guess;
            V[k] = c == null ? "" : c.Key;
        }
        private int RefDown() { int n; return int.TryParse(_mem.Get("REFDOWN", "1"), out n) && n >= 0 && n < 10 ? n : 1; }
        private int LevelNo(string k) { return Levels.FindIndex(l => l.Key == Val(k)); }
        private void RefFromLevel() { int i = Math.Max(0, LevelNo("lv") - RefDown()); V["rf"] = i < Levels.Count ? Levels[i].Key : ""; }

        protected override void FamilyLoaded(Document doc, string name)
        {
            LoadParts(doc); Defaults(null);
            string k = Any(name, "thông tắc", "cleanout", "clean out", "nắp", "plug") ? "tt" : "xi";
            CadChoice c = Parts.Find(f => string.Equals(Fam(f), name, StringComparison.OrdinalIgnoreCase));
            if (c != null) { V[k] = c.Key; _mem.Set(FamKey[k], c.Name); }
        }

        // ---------- Bản vẽ, layer, tuyến đã lưu ----------

        protected virtual WaterRawData LoadRaw(Document doc, ImportInstance cad, bool cached) { return CadWaterService.LoadFromCadLink(doc, cad, false, cached); }

        private string RouteFile(string cad)
        {
            string k = (Doc != null ? Doc.Title : Project) + "__" + cad;
            foreach (char c in Path.GetInvalidFileNameChars()) k = k.Replace(c, '_');
            return Path.Combine(HDToolWeb.MemDir, "caddrain_routes", k + ".txt");
        }
        /// <summary>Mở tool: chọn sẵn bản vẽ có tuyến lưu gần nhất.</summary>
        protected override CadChoice FirstCad()
        {
            CadChoice best = Cads[0]; DateTime t = DateTime.MinValue;
            foreach (CadChoice c in Cads) try { string f = RouteFile(c.Name); if (File.Exists(f) && File.GetLastWriteTime(f) > t) { t = File.GetLastWriteTime(f); best = c; } } catch { }
            return best;
        }
        private void SaveRoute()
        {
            CadChoice c = Find(Cads, _rawCad); if (_model == null || c == null) return;
            try { string f = RouteFile(c.Name); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, CadDrainService.SaveRoute(_model, c.Name, _box, _pick, _joins), new System.Text.UTF8Encoding(false)); }
            catch (Exception ex) { HDToolWeb.Log("Thoát nước, không lưu được tuyến: " + ex.Message); }
        }
        protected override string Restore(Document doc)
        {
            try
            {
                CadChoice c = Find(Cads, Cad); string f = c == null ? "" : RouteFile(c.Name);
                if (!File.Exists(f)) return null;
                CadDrainService.DrainRouteSave rs = CadDrainService.LoadRoute(File.ReadAllText(f, System.Text.Encoding.UTF8));
                if (rs == null) return null;
                _restore = rs;
                if (Raw == null) return "Có tuyến ống làm dở lần trước (" + rs.Time + "). Bấm Quét toàn bộ để mở lại, hoặc Làm mới để bỏ.";
                Scanned = true; Redo();
                return "Đã mở lại tuyến ống làm lần trước (" + rs.Time + "), " + _model.Clusters.Count(x => x.Ready) + " cụm đủ điểm. Bấm Làm mới nếu muốn làm lại từ đầu.";
            }
            catch (Exception ex) { HDToolWeb.Log("Thoát nước, mở tuyến cũ lỗi: " + ex); Forget(); Scanned = false; return null; }
        }

        protected override void CadChanged(Document doc)
        {
            if (Raw != null && _rawCad == Cad) return;
            Raw = null; _layers.Clear(); _others.Clear();
            CadChoice c = Find(Cads, Cad); if (c == null) return;
            try { WaterRawData r = LoadRaw(doc, doc == null ? null : doc.GetElement(c.Id) as ImportInstance, true); if (r != null && r.Lines.Count + r.Polys.Count > 0) SetRaw(r); }
            catch (Exception ex) { HDToolWeb.Log("Thoát nước, đọc sẵn layer: " + ex.Message); }
        }
        private void SetRaw(WaterRawData r)
        {
            Raw = r; _rawCad = Cad; _layers.Clear(); _others.Clear();
            List<WaterLayerInfo> l = CadWaterService.AnalyzeLayers(r);
            _guess = CadDrainService.GuessLayers(r, l);
            foreach (WaterLayerInfo i in l) if (_guess.ContainsKey(i.Name) || _mem.Get("L:" + i.Name, null) != null) _layers.Add(Row(i)); else _others.Add(i);
        }
        /// <summary>Hệ và ô tích đã nhớ ("hệ|1") ưu tiên hơn đoán.</summary>
        private CadLayerRow Row(WaterLayerInfo i)
        {
            int g, s; CadLayerRow r = new CadLayerRow { Info = i, On = true, Sys = (_guess.TryGetValue(i.Name, out g) && g >= 0 ? g : CadDrainService.WP).ToString() };
            string[] m = _mem.Get("L:" + i.Name, "").Split('|');
            if (m.Length == 2 && int.TryParse(m[0], out s) && s >= 0 && s < 4) { r.Sys = s.ToString(); r.On = m[1] == "1"; }
            return r;
        }
        private void Keep(CadLayerRow r) { _mem.Set("L:" + r.Info.Name, r.Sys + "|" + (r.On ? "1" : "0")); }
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
            if (on.HasValue) _layers[i].On = on.Value; else _layers[i].Sys = s;
            Keep(_layers[i]); Redo();
            return "";
        }
        protected override string AddLayer(string n)
        {
            WaterLayerInfo l = _others.Find(x => x.Name == n); if (l == null) return "";
            CadLayerRow r = Row(l); r.On = true;
            _others.Remove(l); _layers.Add(r); Keep(r); Redo();
            return "";
        }

        // ---------- Nhận diện ----------

        protected override string Recognize(double[] box, double[] pick)
        {
            if (box != null || pick != null) _restore = null;
            _box = box; _pick = pick == null ? (GasP?)null : new GasP(pick[0], pick[1]);
            bool back = _restore != null;
            Scanned = true; Redo();
            ScanLog("CadDrain_scan.log", "HDTOOL - Quét ống thoát nước " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + Raw.Status + "\r\n" + CadDrainService.Describe(_model));
            int n = _net.Live.Count();
            if (n == 0) return Bad(_layers.Count == 0 ? "Không tìm thấy layer thoát nước. Thêm layer ở ô bên trái." : "Không có nét ống nào để dựng trên layer đang bật.");
            return back ? "Đã mở lại tuyến ống làm lần trước." : "Nhận " + n + " đoạn, " + _model.Clusters.Count + " cụm. Đặt điểm cao nhất và điểm cuối cho từng cụm.";
        }

        /// <summary>Nhận diện lại theo layer đang bật, giữ mọi thứ đã đặt tay nếu trùng vị trí.</summary>
        private void Redo()
        {
            if (!Scanned || Raw == null) return;
            WaterNetwork old = _net;
            CadDrainService.DrainRouteSave rs = old == null ? _restore : null; _restore = null;
            if (rs != null) { old = rs.Net; _box = rs.Box; _pick = rs.Pick; _joins = rs.Joins.ToList(); }
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (CadLayerRow r in _layers) if (r.On) map[r.Info.Name] = int.Parse(r.Sys);
            WaterNetwork net = CadWaterService.Recognize(Raw, map, _box, _pick);
            if (old != null)
            {
                bool changed = false;
                foreach (WPiece p in old.Pieces.Where(x => rs != null || !string.IsNullOrEmpty(x.Manual) || !x.Gray))
                {
                    WPiece q = net.Pieces.FirstOrDefault(x => (GasP.Dist(x.A, p.A) < 1 && GasP.Dist(x.B, p.B) < 1) || (rs != null && GasP.Dist(x.A, p.B) < 1 && GasP.Dist(x.B, p.A) < 1));
                    if (q == null) continue;
                    if (!string.IsNullOrEmpty(p.Manual)) { q.Manual = p.Manual; changed = true; }
                    if (q.Gray != p.Gray && (rs != null || !p.Gray)) { foreach (WPiece g in net.Pieces.Where(x => x.Group == q.Group)) g.Gray = p.Gray; changed = true; }
                }
                if (changed) CadWaterService.Finish(net);
            }
            List<DrainJoinAsk> asks = CadDrainService.FindJoins(net, Raw, _joins);
            if (CadDrainService.ApplyJoins(net, asks)) CadWaterService.Finish(net);
            _net = net;
            _model = CadDrainService.Create(net, Raw, rs != null ? rs.Model : _model);
            _model.Asks = asks;
            Params(); _back = true;
        }

        /// <summary>Đưa độ dốc, cao độ, tầng vào mô hình rồi tính lại. Cao độ ống tính theo tầng ống ngang, đầu chờ và ống VP nhập theo tầng thiết bị.</summary>
        private void Params()
        {
            if (_model == null) return;
            double v;
            if (Num(Val("sl"), out v) && v > 0 && v < 50) _model.Slope = v;
            if (Num(Val("top"), out v)) _model.TopMm = v;
            _model.VpMm = Num(Val("vp"), out v) ? v : double.NaN;
            int i = LevelNo("lv"), r = LevelNo("rf");
            if (i >= 0 && r >= 0)
            {
                double z0 = Elev[Levels[r].Key], zf = Elev[Levels[i].Key];
                _model.FixMm = zf - z0;
                _model.StackBotMm = i > 0 ? Elev[Levels[i - 1].Key] - z0 : zf - z0 - 1000;
                _model.StackTopMm = i < Levels.Count - 1 ? Elev[Levels[i + 1].Key] - z0 : zf - z0 + 3500;
            }
            _model.Od = Od;
            _model.Solve();
        }
        private double Od(string size)
        {
            List<double[]> l; if (string.IsNullOrEmpty(size) || !Sizes.TryGetValue(Val("ty"), out l)) return 0;
            int i = CadDrainService.MatchSize(size, l);
            return i >= 0 ? l[i][1] : 0;
        }
        /// <summary>Đầu ống mới hiện ra (bật lại nhóm nét): dò block thiết bị gần đó.</summary>
        private void SyncEnds()
        {
            foreach (WEnd e in _net.Ends)
                if (e.P.Sys != VP && !_model.Ends.ContainsKey(e.N))
                {
                    string b = CadDrainService.DeviceBlockNear(Raw, e.N.P, 120);
                    _model.Ends[e.N] = new DrainEndCfg { Block = b, Fix = b.Length > 0 ? CadDrainService.FIX_DEV : CadDrainService.FIX_NONE, CleanSet = CadDrainService.CleanBlockNear(Raw, e.N.P, 300) ? 1 : -1 };
                }
            _model.Refresh();
        }

        // ---------- Ô thiết lập ----------

        private static List<CadChoice> With(string none, List<CadChoice> l) { List<CadChoice> r = new List<CadChoice> { new CadChoice("", none) }; r.AddRange(l); return r; }

        protected override void Cfg(Dictionary<string, object> d)
        {
            d["menu"] = 1; d["none"] = "Chưa quét. Tool tự tìm layer thoát nước theo tên và ghi chú size."; d["build"] = "Dựng ống thoát vào Revit";
            d["extra"] = L(L("save", "Lưu cấu hình", "Lưu mọi lựa chọn và tuyến ống, lần sau mở lại đúng như vậy"), L("new", "Làm mới", "Bỏ điểm cao nhất, điểm cuối, chiều chảy đã đặt và nhận diện lại từ đầu"));
            d["modes"] = L(O("k", "see", "t", "Xem", "h", "Mũi tên là chiều nước chảy. Bấm chuột phải vào điểm trên ống để đặt nhanh."),
                O("k", "hi", "t", "Cao nhất", "on", "p", "h", "Bấm điểm cao nhất của mỗi cụm rồi nhập cao độ đáy ống."),
                O("k", "out", "t", "Điểm cuối", "on", "p", "h", "Bấm đầu ống xả của mỗi cụm. Bấm lại để bỏ."),
                O("k", "fl", "t", "Đảo chiều", "tab", "r", "h", "Bấm vào đoạn ống chảy sai chiều."),
                O("k", "fx", "t", "Loại đầu thoát", "on", "p", "box", 1, "tab", "e", "h", "Chọn loại rồi bấm từng đầu ống, hoặc kéo khung nhiều đầu.", "sub", O("n", "Loại", "v", "3", "o", FixOpts())),
                O("k", "tt", "t", "Thông tắc", "on", "p", "box", 1, "tab", "e", "h", "Bấm đầu ống để bật hoặc tắt thông tắc."),
                O("k", "tr", "t", "Trục đứng", "on", "p", "h", "Bấm điểm cuối của cụm để bật hoặc tắt trục đứng. Bấm chấm ở ký hiệu trục trong CAD để đặt trục vào đúng tâm ký hiệu."));
            List<object> sys = new List<object>(), o = new List<object>();
            for (int i = 0; i < 4; i++) { o.Add(L(i.ToString(), Code[i] + ", " + Vi[i].ToLower())); sys.Add(Sel(Code[i], Code[i] + ", " + Vi[i].ToLower(), Systems)); }
            d["secs"] = L(
                Sec("Layer và hệ thoát", O("t", "layers", "k", "ly", "v", _layers.Select(r => (object)O("n", r.Info.Name, "i", r.Info.Lines + " nét, " + r.Info.SizeHits + " ghi chú size", "on", r.On, "s", r.Sys)).ToList(), "o", o, "add", _others.Select(x => x.Name).ToList())),
                Sec("Cao độ và độ dốc", Sel("lv", "Tầng đặt thiết bị", Levels), Sel("rf", "Cao độ ống ngang tính theo", Levels), NumBox("sl", "Độ dốc chung", "%"), NumBox("top", "Đầu chờ thiết bị so với tầng", "mm"),
                    NumBox("vp", "Đáy ống thông hơi", "mm", "req", _net != null && _net.Live.Any(p => p.Sys == VP) ? 1 : 0, "p", "Ví dụ 2900"), Note("Cao độ điểm cao nhất nhập khi bấm điểm đó trên mặt bằng.")),
                ShutSec("Hệ thống trong Revit", sys.ToArray()),
                ShutSec("Loại ống và phụ kiện", Sel("ty", "Loại ống", Types), Sel("y", "Y 45° nối nhánh", With("Theo Routing Preferences", Fittings)), Sel("xi", "Xi phông thoát sàn", With("Không, nối 2 chếch 45°", Parts), "b", L("load", "Nạp")),
                    Sel("tt", "Nắp thông tắc", With("Không đặt", Parts)), Sel("cap", "Nắp bịt đầu chờ", With("Theo Routing Preferences", Parts)), Sel("vt", "Tê nối ống thông hơi", With("Không, nối Y 45°", Tees))));
        }
        private static object[] FixOpts() { return Fix.Select((t, i) => (object)L(i.ToString(), t)).ToArray(); }

        protected override string Set(string k, string v)
        {
            double n; string key;
            if (FamKey.TryGetValue(k, out key)) { CadChoice c = Find(k == "vt" ? Tees : k == "y" ? Fittings : Parts, v); _mem.Set(key, c == null ? "-" : c.Name); }
            else if (k == "ty") { CadChoice c = Find(Types, v); if (c != null && c.Key != "") _mem.Set("TYPE", c.Name); }
            else if (Array.IndexOf(Code, k) >= 0) { CadChoice c = Find(Systems, v); if (c != null) _mem.Set(k, c.Name); }
            else if (k == "sl" || k == "top" || k == "vp") { if (Num(v, out n)) _mem.Set(k == "sl" ? "SLOPE" : k == "top" ? "TOP" : "VPZ", S0(n)); }
            else if (k == "rf") _mem.Set("REFDOWN", (LevelNo("lv") - LevelNo("rf")).ToString());
            else if (k == "lv") { RefFromLevel(); Params(); SendCfg(); return ""; }
            Params();
            return "";
        }

        protected override string Extra(string a)
        {
            if (a == "new")
            {
                try { CadChoice c = Find(Cads, _rawCad ?? Cad); if (c != null && File.Exists(RouteFile(c.Name))) File.Delete(RouteFile(c.Name)); } catch { }
                Forget();
                if (Raw == null) return "Đã bỏ tuyến ống lần trước. Bấm Quét toàn bộ để bắt đầu.";
                Scanned = true; Redo();
                return "Đã bỏ các điểm đã đặt, nhận diện lại từ đầu.";
            }
            foreach (KeyValuePair<string, string> f in FamKey) Set(f.Key, Val(f.Key));
            foreach (string k in new[] { "ty", "SP", "WP", "RWP", "VP", "sl", "top", "vp", "rf" }) Set(k, Val(k));
            foreach (CadLayerRow r in _layers) Keep(r);
            SaveRoute();
            return "Đã lưu cấu hình" + (_model != null ? " và tuyến ống" : "") + ". Lần sau mở lại đúng như vậy.";
        }

        // ---------- Bảng ----------

        private static bool NoSize(WPiece p) { return string.IsNullOrEmpty(p.Eff); }
        private int No(DrainCluster c) { return _model.Clusters.IndexOf(c) + 1; }
        private double Z(WNode n) { double z; return _model.Zc.TryGetValue(n, out z) ? z : double.NaN; }
        private static string Mm(double v) { return double.IsNaN(v) ? "Chưa tính" : Vn(v); }

        protected override void Data(Dictionary<string, object> d)
        {
            List<WPiece> live = _net.Live.ToList(), bad = live.Where(NoSize).ToList();
            List<object> l = new List<object>(), p2 = new List<object>(), rows = new List<object>(), ends = new List<object>();
            foreach (WPiece p in _net.Pieces.OrderBy(x => x.Gray).ThenBy(x => x.Id))
            {
                string id = "r" + (p.Id + 1); bool vp = p.Sys == VP, fl = _model.Flip.Contains(p), er = !p.Gray && NoSize(p); int dir; _model.Dir.TryGetValue(p, out dir);
                DrainCluster c = vp ? null : _model.ClusterOf(p); WNode a = _model.Upstream(p) ?? p.N1, b = p.OtherNode(a); double own;
                l.Add(O("i", id, "p", L(P3(p.A, Z(p.N1)), P3(p.B, Z(p.N2))), "c", SysCol[p.Sys], "d", vp, "a", vp || p.Gray ? 0 : Math.Sign(dir), "fl", fl, "t", NoSize(p) ? p.Gray ? "" : "?" : p.Eff, "st", er ? "er" : "", "off", p.Gray,
                    "h", "Đoạn " + (p.Id + 1) + ": " + Code[p.Sys] + " " + (NoSize(p) ? "chưa có size" : p.Eff) + (p.Gray ? ", không dựng" : "")));
                rows.Add(O("i", id, "st", p.Gray ? "off" : er ? "er" : fl ? "wa" : "", "ro", vp || p.Gray ? "sl fl" : "", "c", O("on", !p.Gray, "n", p.Id + 1, "s", Code[p.Sys] + ", " + Vi[p.Sys].ToLower(), "cm", c == null ? "" : No(c).ToString(), "z", p.Eff ?? "", "l", Vn(p.Len / 1000, 2),
                    "sl", vp ? "0" : _model.SlopePct.TryGetValue(p, out own) ? S0(own) : "", "dy", p.Gray ? "" : double.IsNaN(_model.Bottom(p, a)) ? "Chưa tính" : Mm(_model.Bottom(p, a)) + " đến " + Mm(_model.Bottom(p, b)), "fl", fl)));
            }
            HashSet<WNode> isEnd = new HashSet<WNode>(_net.Ends.Select(e => e.N));
            int risers = 0;
            for (int i = 0; i < _net.Ends.Count; i++)
            {
                WEnd e = _net.Ends[i]; string id = "e" + (i + 1); bool vp = e.P.Sys == VP, riser = _model.HasRiser(e), tt = _model.HasClean(e), stack = vp && _model.VpStacks.Contains(e);
                DrainCluster c = vp ? null : _model.ClusterOf(e.P); DrainEndCfg g; _model.Ends.TryGetValue(e.N, out g); int fx = g == null ? 0 : g.Fix; string bl = g == null ? "" : g.Block; bool last = c != null && c.Out == e.N;
                if (riser) risers++;
                p2.Add(O("i", id, "pk", 1, "p", P3(e.N.P, Z(e.N)), "k", "end", "c", tt ? "#DB2777" : riser ? "#0D9488" : stack ? SysCol[VP] : "", "t", riser ? fx == 1 ? "TB" : Fix[fx] : stack ? "Trục thông hơi" : "",
                    "h", (riser ? Fix[fx] : vp ? "Đầu ống thông hơi" : "Đầu ống") + (string.IsNullOrEmpty(bl) ? "" : ", block " + bl) + (tt ? ", có thông tắc" : "") + (stack ? ", vào trục đứng" : "")));
                ends.Add(O("i", id, "ro", vp || last ? "fx top tt" : riser ? "" : "top", "c", O("n", i + 1, "cm", c == null ? "" : No(c).ToString(), "z", e.P.Eff ?? "?",
                    "vt", vp ? stack ? "Vào trục thông hơi" : "Thông hơi" : c == null ? "" : c.High == e.N ? "Cao nhất" : last ? c.Stack != null ? "Vào trục đứng" : "Điểm cuối" : riser ? "Ống đứng" : "Đầu cụt",
                    "fx", fx.ToString(), "top", riser && !double.IsNaN(g.TopMm) ? S0(g.TopMm) : "", "dy", Mm(_model.Bottom(e.P, e.N)), "tt", tt, "bl", bl)));
            }
            for (int i = 0; i < _net.Nodes.Count; i++)
            {
                WNode n = _net.Nodes[i];
                if (!isEnd.Contains(n) && n.Pcs.Any(p => !p.Gray && p.Sys != VP)) p2.Add(O("i", "n" + i, "p", P3(n.P, Z(n)), "k", "dot", "h", "Điểm nối"));
            }
            foreach (DrainCluster c in _model.Clusters)
            {
                if (c.High != null) p2.Add(O("p", P3(c.High.P, Z(c.High)), "k", "up", "c", "#DC2626", "t", "Cụm " + No(c) + " đáy " + Mm(c.HighMm), "f", 1));
                if (c.Out == null) continue;
                double z = Z(c.Out);
                p2.Add(O("p", P3(c.Out.P, z), "k", "down", "c", "#15803D", "t", "Cụm " + No(c) + (c.Stack != null ? " vào trục đứng" : " điểm cuối"), "f", 1));
                if (c.Stack != null && GasP.Dist(c.Stack.Value, c.Out.P) > 1) { l.Add(O("p", L(P3(c.Out.P, z), P3(c.Stack.Value, z)), "c", SysCol[c.Sys], "d", 1)); p2.Add(O("p", P3(c.Stack.Value, z), "k", "dot", "c", "#15803D", "h", "Trục đứng cụm " + No(c))); }
                for (int i = 0; i < _model.StackMarks.Count; i++)
                    if (GasP.Dist(_model.StackMarks[i].Key, c.Out.P) < 3000 && !(c.Stack != null && GasP.Dist(c.Stack.Value, _model.StackMarks[i].Key) < 1))
                        p2.Add(O("i", "m" + i, "p", P3(_model.StackMarks[i].Key, z), "k", "dot", "c", "#64748B", "h", "Ký hiệu trục trong CAD. Bấm ở chế độ Trục đứng để đặt trục vào đây"));
            }
            for (int i = 0; i < _model.Asks.Count; i++)
            {
                DrainJoinAsk q = _model.Asks[i];
                p2.Add(O("i", "q" + i, "p", P3(q.P, 0), "k", "q", "c", q.Ans == 0 ? "#DC2626" : q.Ans == 1 ? "#15803D" : "#64748B", "q", q.Ans == 0 ? "?" : q.Ans == 1 ? "=" : "≠",
                    "h", q.Ans == 0 ? "Hai ống này có nối nhau không? Bấm để trả lời" : (q.Ans == 1 ? "Cùng một tuyến" : "Tách rời") + (q.Auto ? ", tool tự nhận: " + q.Why : "")));
            }

            // Cần xem: câu cảnh báo của mô hình, đổi sang tên gọi trên cửa sổ này
            List<object> see = new List<object>(); int errs = 0, known = 0;
            List<string> miss = live.Where(p => !NoSize(p)).Select(p => p.Eff).Distinct().Where(k => Val("ty") != "" && Od(k) <= 0).OrderBy(k => CadWaterService.SizeNum(k)).ToList();
            if (miss.Count > 0) see.Add(O("lv", "er", "lt", "Phải sửa", "t", "Loại ống đã chọn không có size " + string.Join(", ", miss.ToArray()) + ".", "go", GoF("ty")));
            foreach (KeyValuePair<int, string> w in _model.Warnings().OrderBy(x => x.Key))
            {
                if (w.Key == 0) { errs++; if (Regex.IsMatch(w.Value, "^Điểm giao|chưa chỉ điểm|chưa có size|^Chưa nhập cao độ đáy")) known++; }
                Dictionary<string, object> o = O("lt", w.Key == 0 ? "Phải sửa" : w.Key == 1 ? "Kiểm tra" : "Lưu ý", "t", Words(w.Value)); if (w.Key < 2) o["lv"] = w.Key == 0 ? "er" : "wa";
                int pc; GasP at;
                if (w.Value.StartsWith("Chưa nhập cao độ đáy")) o["go"] = GoF("vp");
                else if (_model.WarnPiece.TryGetValue(w.Value, out pc)) o["go"] = GoRow("r", "r" + (pc + 1));
                else if (_model.WarnAt.TryGetValue(w.Value, out at))
                {
                    int q = _model.Asks.FindIndex(x => x.Ans == 0 && GasP.Dist(x.P, at) < 1);
                    string row = q >= 0 ? "q" + q : CadWaterWebForm.Near(_net, at);
                    if (row != null) o["go"] = O("i", row);
                }
                see.Add(o);
            }
            if (Val("xi") == "" && _model.Ends.Values.Any(c => c.Fix == CadDrainService.FIX_SAN)) see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", "Chưa chọn xi phông: các đầu Thoát sàn nối bằng 2 chếch 45°.", "go", GoF("xi")));
            if (Val("tt") == "" && _net.Ends.Any(_model.HasClean)) see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", "Chưa chọn nắp thông tắc: dựng chếch 45° và ống 50 mm, không có nắp.", "go", GoF("tt")));
            if (Val("vt") == "" && _model.VpJoins.Count > 0) see.Add(O("lv", "wa", "lt", "Kiểm tra", "t", "Chưa chọn tê nối ống thông hơi: tool nối bằng Y 45° và chếch 45°.", "go", GoF("vt")));

            int ready = _model.Clusters.Count(c => c.Ready), asks = _model.Asks.Count(x => x.Ans == 0); double v;
            d["zx"] = 3; d["l"] = l; d["p"] = p2;
            if (_back) { _back = false; d["bg"] = Back(Raw, new HashSet<string>(_layers.Where(r => r.On).Select(r => r.Info.Name), StringComparer.OrdinalIgnoreCase), _net.Pieces.SelectMany(p => new[] { p.A, p.B })); }
            d["lg"] = live.Select(p => p.Sys).Distinct().OrderBy(s => s).Select(s => (object)L(SysCol[s], Code[s] + ", " + Vi[s].ToLower())).ToList();
            d["fx"] = FixOpts(); d["sz"] = Std.Concat(live.Select(p => p.Eff).Where(k => !string.IsNullOrEmpty(k) && !Std.Contains(k)).Distinct()).ToList();
            d["tabs"] = L(
                O("k", "r", "t", "Đoạn ống", "rows", rows, "cols", L(Col("on", "Dựng", 64, "t", "ck", "tip", "Bật hoặc tắt cả nhóm nét liền nhau"), Col("n", "STT", 50, "r", 1), Col("s", "Hệ", 130), Col("cm", "Cụm", 60, "r", 1), Col("z", "Size", 100, "e", 1, "o", "sz", "need", "Chọn size"),
                    Col("l", "Dài (m)", 80, "r", 1), Col("sl", "Độ dốc (%)", 120, "e", 1, "t", "num", "r", 1, "p", "Chung " + S0(_model.Slope)), Col("dy", "Đáy đầu và cuối (mm)", 180, "g", 1, "r", 1), Col("fl", "Đảo chiều", 100, "t", "ck"))),
                O("k", "e", "t", "Đầu ống", "rows", ends, "none", "Không có đầu ống nào.", "cols", L(Col("n", "STT", 50, "r", 1), Col("cm", "Cụm", 60, "r", 1), Col("z", "Size", 80), Col("vt", "Vai trò", 140), Col("fx", "Loại đầu thoát", 180, "e", 1, "o", "fx"),
                    Col("top", "Đầu chờ (mm)", 130, "e", 1, "t", "num", "r", 1, "p", "Chung " + S0(_model.TopMm)), Col("dy", "Đáy ống (mm)", 120, "r", 1), Col("tt", "Thông tắc", 100, "t", "ck"), Col("bl", "Block trong CAD", 180, "g", 1))),
                O("k", "w", "t", "Cần xem", "list", 1, "w", errs + (miss.Count > 0 ? 1 : 0), "rows", see, "none", "Không có gì cần xem."));
            d["sum"] = L(L(live.Count, "đoạn"), L(Vn(live.Sum(p => p.Len) / 1000, 1), "m"), L(ready + "/" + _model.Clusters.Count, "cụm đủ điểm"), L(risers, "ống đứng"));

            List<object> need = new List<object>();
            if (live.Count == 0) need.Add(O("t", "Chưa có đoạn ống nào để dựng", "go", GoF("ly")));
            if (asks > 0) need.Add(O("t", "Trả lời " + asks + " chỗ ống giao nhau", "go", O("i", "q" + _model.Asks.FindIndex(x => x.Ans == 0))));
            if (ready < _model.Clusters.Count) need.Add(O("t", "Đặt điểm cao nhất, điểm cuối cho " + (_model.Clusters.Count - ready) + " cụm", "go", O("tab", "w")));
            if (double.IsNaN(_model.VpMm) && live.Any(p => p.Sys == VP)) need.Add(O("t", "Nhập cao độ đáy ống thông hơi", "go", GoF("vp")));
            if (bad.Count > 0) need.Add(O("t", "Chọn size cho " + bad.Count + " đoạn", "go", GoRow("r", "r" + (bad[0].Id + 1))));
            if (!Num(Val("sl"), out v) || v <= 0 || v >= 50) need.Add(O("t", "Độ dốc chung phải lớn hơn 0 và nhỏ hơn 50", "go", GoF("sl")));
            if (!Num(Val("top"), out v)) need.Add(O("t", "Nhập cao độ đầu chờ thiết bị", "go", GoF("top")));
            if (Val("ty") == "") need.Add(O("t", "Chọn loại ống", "go", GoF("ty")));
            else if (miss.Count > 0) need.Add(O("t", "Chọn loại ống có size " + string.Join(", ", miss.Take(3).ToArray()), "go", GoF("ty")));
            foreach (int s in live.Select(p => p.Sys).Distinct()) if (Find(Systems, Val(Code[s])) == null) need.Add(O("t", "Chọn hệ thống cho " + Vi[s].ToLower(), "go", GoF(Code[s])));
            if (LevelNo("lv") < 0 || LevelNo("rf") < 0) need.Add(O("t", "Chọn tầng", "go", GoF("lv")));
            if (errs > known) need.Add(O("t", "Sửa " + (errs - known) + " lỗi trong tab Cần xem", "go", O("tab", "w")));
            d["need"] = need;
            SaveRoute();
        }

        /// <summary>Đổi câu cảnh báo viết cho cửa sổ cũ sang tên nút, tên cột của cửa sổ này.</summary>
        private static string Words(string s)
        {
            s = s.Replace("Bấm dòng này để xem và chọn.", "Bấm dòng này để tới chỗ đó rồi trả lời.").Replace(" (thẻ Cao độ & độ dốc, ô Đáy ống thông hơi VP, mm so với Level ống ngang)", "")
                .Replace("[Điểm cao nhất]", "Cao nhất").Replace("[Điểm thông tắc]", "Thông tắc").Replace("Gán đầu thoát", "Loại đầu thoát").Replace("Đỉnh ống đứng.", "Đầu chờ.").Replace("ở bảng ", "ở tab ").Replace("bảng Đầu ống", "tab Đầu ống")
                .Replace("\"Thiết bị (block)\"", "Thiết bị theo block").Replace(" size → không", " size, không").Replace(" → ", " đến ").Replace(" - ", ", ");
            return s.Replace("[", "").Replace("]", "");
        }

        // ---------- Sửa bảng ----------

        private static int Idx(string id) { int n; return id != null && id.Length > 1 && int.TryParse(id.Substring(1), out n) ? n : -1; }
        private WPiece PieceOf(string id) { int n = Idx(id) - 1; return id.StartsWith("r") && n >= 0 && n < _net.Pieces.Count ? _net.Pieces[n] : null; }
        private WEnd EndOf(string id) { int n = Idx(id) - 1; return id != null && id.StartsWith("e") && n >= 0 && n < _net.Ends.Count ? _net.Ends[n] : null; }
        private WNode NodeOf(string id) { WEnd e = EndOf(id); if (e != null) return e.N; int n = Idx(id); return id != null && id.StartsWith("n") && n >= 0 && n < _net.Nodes.Count ? _net.Nodes[n] : null; }
        /// <summary>Đầu ống được đặt loại đầu thoát, thông tắc: không phải ống thông hơi, không phải điểm cuối của cụm.</summary>
        private List<WEnd> Free(IEnumerable<string> ids) { return ids.Select(EndOf).Where(e => e != null && e.P.Sys != VP && !(_model.ClusterOf(e.P) != null && _model.ClusterOf(e.P).Out == e.N)).ToList(); }

        protected override string Cell(string tab, List<string> ids, string k, object v)
        {
            double n = 0; string t = Txt(v); bool num = Num(t, out n);
            if (tab == "e")
            {
                if (k == "top" && t != "" && !num) return Bad("Cao độ phải là số.");
                foreach (WEnd e in Free(ids))
                {
                    DrainEndCfg c = _model.Cfg(e.N);
                    if (k == "fx") c.Fix = Math.Max(0, Array.IndexOf(new[] { "0", "1", "2", "3", "4", "5", "6", "7" }, t));
                    else if (k == "top") c.TopMm = num ? n : double.NaN;
                    else if (k == "tt") c.CleanSet = Yes(v) ? 1 : 0;
                }
                _model.Solve();
                return "";
            }
            List<WPiece> l = ids.Select(PieceOf).Where(p => p != null).ToList();
            if (k == "sl" && t != "" && (!num || n < 0 || n >= 50)) return Bad("Độ dốc phải từ 0 đến dưới 50.");
            if (k == "on") { foreach (int g in l.Select(p => p.Group).Distinct().ToList()) CadWaterService.SetGroupGray(_net, g, !Yes(v)); SyncEnds(); }
            else if (k == "z") { foreach (WPiece p in l) p.Manual = t == p.Size ? "" : t; CadWaterService.Finish(_net); }
            else foreach (WPiece p in l)
                {
                    if (p.Sys == VP) continue;
                    if (k == "sl") { if (t == "") _model.SlopePct.Remove(p); else _model.SlopePct[p] = n; }
                    else if (k == "fl") { if (Yes(v)) _model.Flip.Add(p); else _model.Flip.Remove(p); }
                }
            _model.Solve();
            return "";
        }

        // ---------- Bấm trên hình ----------

        protected override string Click(string mode, List<string> ids, bool box, string v)
        {
            if (ids.Count == 0) return "";
            string i = ids[0];
            if (mode == "fl") { WPiece p = PieceOf(i); if (p == null || p.Sys == VP || p.Gray) return ""; if (!_model.Flip.Remove(p)) _model.Flip.Add(p); _model.Solve(); return ""; }
            if (mode == "fx" || mode == "tt")
            {
                List<WEnd> l = Free(ids);
                if (l.Count == 0) return "Điểm cuối của cụm và ống thông hơi không có mục này.";
                if (mode == "tt") { bool on = !l.All(_model.HasClean); foreach (WEnd e in l) _model.Cfg(e.N).CleanSet = on ? 1 : 0; }
                else { int f = Idx("x" + v); if (f < 0 || f > 7) return ""; foreach (WEnd e in l) { DrainEndCfg c = _model.Cfg(e.N); c.Fix = !box && c.Fix == f ? 0 : f; } }
                _model.Solve();
                return l.Count > 1 ? "Đã đặt cho " + l.Count + " đầu ống." : "";
            }
            if (mode == "tr" && i.StartsWith("m")) return StackAt(Idx(i));
            WNode n = NodeOf(i); if (n == null) return "";
            WEnd end = EndOf(i);
            if (mode == "tr" && end != null && end.P.Sys == VP) return VpStack(end);
            DrainCluster c0 = n.Pcs.Count > 0 && n.Pcs[0].Sys == VP ? null : _model.ClusterOf(n);
            if (c0 == null) return mode == "hi" ? "Ống thông hơi đi phẳng, không cần điểm cao nhất." : "";
            if (mode == "hi") return AskHigh(c0, n);
            if (mode == "out") return end == null ? Bad("Điểm cuối phải là một đầu ống.") : SetOut(c0, n);
            return c0.Out == n ? Stack(c0) : Bad("Trục đứng chỉ đặt ở điểm cuối của cụm.");
        }
        private string SetOut(DrainCluster c, WNode n) { c.Out = c.Out == n ? null : n; c.StackSet = -1; c.StackP = null; _model.Solve(); return ""; }
        private string Stack(DrainCluster c) { c.StackSet = c.Stack != null ? 0 : 1; c.StackP = null; _model.Solve(); return ""; }
        /// <summary>Đặt trục đứng của cụm có điểm cuối gần nhất vào tâm ký hiệu trục trong CAD.</summary>
        private string StackAt(int i)
        {
            if (i < 0 || i >= _model.StackMarks.Count) return "";
            GasP p = _model.StackMarks[i].Key;
            DrainCluster c = _model.Clusters.Where(x => x.Out != null).OrderBy(x => GasP.Dist(x.Out.P, p)).FirstOrDefault();
            if (c == null) return "";
            c.StackSet = 1; c.StackP = p; _model.Solve();
            return "Cụm " + No(c) + ": trục đứng đặt vào tâm ký hiệu CAD.";
        }
        private string VpStack(WEnd e)
        {
            bool on = _model.VpStacks.Contains(e);
            if (!on && _model.VpJoins.Any(j => j.End.N == e.N)) return Bad("Đầu ống thông hơi này đã nối vào ống thoát, không đặt trục.");
            _model.VpStackSet[e.N] = on ? 0 : 1; _model.Solve();
            return "";
        }
        private string AskHigh(DrainCluster c, WNode n)
        {
            _askC = c; _askN = n; double v, def = Num(_mem.Get("HIGH", ""), out v) ? v : -300;
            CadChoice rf = Find(Levels, Val("rf"));
            return Ask("Cao độ đáy ống tại điểm cao nhất, cụm " + No(c) + (rf == null ? "" : ", so với " + rf.Name), S0(c.High == n && !double.IsNaN(c.HighMm) ? c.HighMm : !double.IsNaN(_lastHigh) ? _lastHigh : _model.FixMm + def), "mm", O("g", No(c)));
        }
        protected override string Answer(Dictionary<string, object> a, double v)
        {
            DrainCluster c = _askC; if (c == null || !_model.Clusters.Contains(c)) return "";
            c.High = _askN; c.HighMm = v; _lastHigh = v;
            _mem.Set("HIGH", S0(v - _model.FixMm)); // nhớ theo độ sâu dưới tầng thiết bị
            _model.Solve();
            return c.Out == null ? "Đã đặt điểm cao nhất cụm " + No(c) + ". Tiếp theo đặt điểm cuối của cụm." : "";
        }

        protected override Dictionary<string, object> Ctx(string i)
        {
            if (i.StartsWith("q"))
            {
                int k = Idx(i); if (k < 0 || k >= _model.Asks.Count) return null;
                DrainJoinAsk q = _model.Asks[k];
                List<object> o = new List<object> { L("a1", "Cùng một tuyến, nối Y 45°", q.Ans == 1), L("a2", "Tách rời, đi vượt nhau", q.Ans == 2) };
                if (_model.Asks.Any(x => x.Ans == 0 && x != q)) { o.Add("-"); o.Add(L("b1", "Mọi chỗ còn lại: cùng tuyến")); o.Add(L("b2", "Mọi chỗ còn lại: tách rời")); }
                if (q.Ans != 0 && !q.Auto) { o.Add("-"); o.Add(L("a0", "Bỏ lựa chọn, hỏi lại")); }
                return O("h", "Hai ống giao nhau tại đây", "m", o);
            }
            WNode n = NodeOf(i); if (n == null || n.Pcs.Count == 0) return null;
            WEnd e = EndOf(i);
            if (n.Pcs[0].Sys == VP) return e == null ? null : O("h", "Đầu ống thông hơi", "m", L(L("vs", "Vào trục đứng thông hơi", _model.VpStacks.Contains(e))));
            DrainCluster c = _model.ClusterOf(n); if (c == null) return null;
            List<object> m = new List<object> { L("hi", "Điểm cao nhất của cụm", c.High == n) };
            if (e != null)
            {
                m.Add(L("out", "Điểm cuối của cụm", c.Out == n));
                if (c.Out == n) m.Add(L("st", "Vào trục đứng", c.Stack != null));
                else { int f = _model.Cfg(n).Fix; m.Add(L("tt", "Thông tắc", _model.HasClean(e))); m.Add("-"); for (int k = 0; k < Fix.Length; k++) m.Add(L("f" + k, Fix[k], f == k)); }
            }
            return O("h", "Cụm " + No(c), "m", m);
        }

        protected override string Menu(string i, string a, List<string> ids)
        {
            if (i.StartsWith("q"))
            {
                int k = Idx(i), ans = a[1] - '0'; if (k < 0 || k >= _model.Asks.Count) return "";
                foreach (DrainJoinAsk q in a[0] == 'a' ? new List<DrainJoinAsk> { _model.Asks[k] } : _model.Asks.Where(x => x.Ans == 0).ToList())
                {
                    GasP p = q.P;
                    _joins.RemoveAll(x => GasP.Dist(x.Key, p) < 20);
                    if (ans > 0) _joins.Add(new KeyValuePair<GasP, int>(p, ans));
                }
                Redo();
                return "";
            }
            WNode n = NodeOf(i); WEnd e = EndOf(i); if (n == null) return "";
            if (a == "vs") return e == null ? "" : VpStack(e);
            DrainCluster c = _model.ClusterOf(n); if (c == null) return "";
            if (a == "hi") return AskHigh(c, n);
            if (a == "out") return SetOut(c, n);
            if (a == "st") return Stack(c);
            bool on = e != null && !_model.HasClean(e);
            foreach (WEnd x in Free(ids.Contains(i) ? ids : new List<string> { i }))
                if (a == "tt") _model.Cfg(x.N).CleanSet = on ? 1 : 0; else _model.Cfg(x.N).Fix = a[1] - '0';
            _model.Solve();
            return "";
        }

        protected override void Extent(string id, List<double[]> pts, List<ElementId> built)
        {
            WPiece p = PieceOf(id);
            if (p != null) { pts.Add(new double[] { p.A.X, p.A.Y }); pts.Add(new double[] { p.B.X, p.B.Y }); return; }
            WNode n = NodeOf(id); int q = Idx(id);
            if (n != null) pts.Add(new double[] { n.P.X, n.P.Y });
            else if (id.StartsWith("q") && q >= 0 && q < _model.Asks.Count) pts.Add(new double[] { _model.Asks[q].P.X, _model.Asks[q].P.Y });
        }
        protected override string RowOf(int number, double[] at)
        {
            if (at == null) return number > 0 && number <= _net.Pieces.Count ? "r" + number : null;
            return CadWaterWebForm.Near(_net, new GasP(at[0], at[1]));
        }

        // ---------- Dựng ----------

        private FamilySymbol Sym(List<CadChoice> l, string k) { CadChoice c = Find(l, Val(k)); return c == null ? null : c.Tag as FamilySymbol; }

        protected override List<object> Place(Document doc, RView active)
        {
            Params();
            DrainBuildOptions o = new DrainBuildOptions();
            o.LevelId = Find(Levels, Val("rf")).Id; // ống dựng theo tầng ống ngang, đầu chờ đã cộng FixMm
            o.PipeTypeId = Find(Types, Val("ty")).Id;
            for (int i = 0; i < 4; i++) { CadChoice s = Find(Systems, Val(Code[i])); o.SystemIds[i] = s == null ? ElementId.InvalidElementId : s.Id; }
            o.Trap = Sym(Parts, "xi"); o.Clean = Sym(Parts, "tt"); o.EndCap = Sym(Parts, "cap"); o.VpTee = Sym(Tees, "vt"); o.Wye = Sym(Fittings, "y");
            DrainBuildResult r;
            try { r = CadDrainBuilder.Build(doc, _model, o); }
            catch (Exception ex) { HDToolWeb.Log("Dựng ống thoát nước lỗi: " + ex); r = new DrainBuildResult(); r.Failures.Add(ex.Message); }
            Created.AddRange(r.Created);
            return Results(r.Pipes == 0 ? "Chưa dựng được ống nào." : string.Format("{0} ống, {1} cút và chếch, {2} Y và tê, {3} côn, {4} chữ thập, {5} ống đứng, {6} xi phông, {7} thông tắc ({8} nắp), {9} trục đứng, {10} nắp bịt đầu chờ, {11} chỗ nối thông hơi, {12} trục thông hơi.",
                r.Pipes, r.Elbows, r.Tees, r.Transitions, r.Crosses, r.Risers, r.Traps, r.Cleanouts, r.Caps, r.Stacks, r.EndCaps, r.VpTees, r.VpStacks), r.Pipes > 0, r.Failures);
        }
    }
}
