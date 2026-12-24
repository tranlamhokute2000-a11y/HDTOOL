// Kiểm tra nhóm Dựng Từ CAD (5 cửa sổ) ngoài Revit: trang thật + C# nhận diện thật trên bản vẽ mẫu (data\*.cache.txt); chỉ chỗ đụng Revit là giả. Bước bấm: thuCad.js.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Threading.Tasks; using System.Windows.Forms;
using Autodesk.Revit.DB; using HDTool; using Form = System.Windows.Forms.Form; using RView = Autodesk.Revit.DB.View;
class TuCad
{
    public List<string> Viec = new List<string>(); public double[] Hop, Diem; public bool Nem;
    public static string Data;
    public static List<CadChoice> C(params string[] a) { List<CadChoice> l = new List<CadChoice>(); for (int i = 0; i + 1 < a.Length; i += 2) l.Add(new CadChoice(a[i], a[i + 1])); return l; }
    public static void Moc(List<CadChoice> l, string tool) { l.Clear(); l.AddRange(C("c1", "<b>MB " + tool + "</b>.dwg", "c2", "Bản vẽ 2.dwg")); }
    static readonly Dictionary<string, WaterRawData> _nuoc = new Dictionary<string, WaterRawData>();
    public static WaterRawData Nuoc(string k) { WaterRawData r = CadWaterService.ParseWaterCache(Path.Combine(Data, k + ".cache.txt")); double u = CadWaterService.UnitToMm(r.InsUnits); return CadWaterService.Transform(r, delegate(GasP p) { return new GasP(p.X * u, p.Y * u); }); }
    public static List<double[]> Co(double a, double b) { List<double[]> l = new List<double[]>(); foreach (double d in new double[] { 15, 20, 25, 32, 40, 50, 63, 65, 75, 80, 90, 100, 110, 125, 150 }) l.Add(new double[] { d, d }); return l; }
}
class WThu : CadWaterWebForm
{
    public TuCad K = new TuCad(); public WThu() : base(null) { }
    protected override void Begin() { TuCad.Moc(Cads, Tool); Cad = FirstCad().Key; Start(null, null); }
    protected override void Reopen() { } protected override void PickCad() { Cad = "c2"; Switch(null, "Đã chọn."); } protected override void ChangeCad() { Switch(null, ""); }
    protected override void ScanIn(string how) { K.Viec.Add("quet " + how); if (K.Nem) { K.Nem = false; Say("Đã thôi.", false); return; } RunScan(null, null, how == "re", how == "box" ? K.Hop : null, how == "pick" ? K.Diem : null); }
    protected override void BuildIn(bool again) { RunBuild(null, null, again, delegate(ElementId id) { return true; }); }
    protected override void ZoomIn(List<double[]> pts, List<ElementId> built) { K.Viec.Add("nhay " + pts.Count + " " + built.Count); }
    protected override string AskFamily() { return @"C:\x\F.rfa"; } protected override void LoadFamily(string path) { K.Viec.Add("nap"); SendCfg(); Say("Đã nạp", false); }
    protected override WaterRawData LoadRaw(Document doc, ImportInstance cad, bool cached) { return TuCad.Nuoc("water"); }
    protected override void LoadLists(Document doc, ElementId level)
    {
        Types = TuCad.C("p1", "Ống nhựa PPR", "p2", "Ống thép mạ kẽm"); foreach (CadChoice t in Types) Sizes[t.Key] = TuCad.Co(0, 0); Systems = TuCad.C("s1", "Domestic Cold Water", "s2", "Domestic Hot Water"); Levels = TuCad.C("l1", "Tầng 1", "l2", "Tầng 2"); Valves = TuCad.C("v1", "Van cầu : DN20"); Defaults(Levels[0]);
    }
    protected override List<object> Place(Document doc, RView active) { Created.Add(new ElementId(5L)); return Results("Đã dựng 5 ống.", true, new string[] { "Đoạn 4 dài 20mm ngắn hơn cần 40mm", "Lỗi khác <b>x</b>" }); }
}
class TThu : CadDrainWebForm
{
    public TuCad K = new TuCad(); public TThu() : base(null) { }
    protected override void Begin() { TuCad.Moc(Cads, Tool); Cad = FirstCad().Key; Start(null, null); }
    protected override void Reopen() { } protected override void PickCad() { Cad = "c2"; Switch(null, "Đã chọn."); } protected override void ChangeCad() { Switch(null, ""); }
    protected override void ScanIn(string how) { K.Viec.Add("quet " + how); if (K.Nem) { K.Nem = false; Say("Đã thôi.", false); return; } RunScan(null, null, how == "re", how == "box" ? K.Hop : null, how == "pick" ? K.Diem : null); }
    protected override void BuildIn(bool again) { RunBuild(null, null, again, delegate(ElementId id) { return true; }); }
    protected override void ZoomIn(List<double[]> pts, List<ElementId> built) { K.Viec.Add("nhay " + pts.Count + " " + built.Count); }
    protected override string AskFamily() { return @"C:\x\F.rfa"; } protected override void LoadFamily(string path) { K.Viec.Add("nap"); SendCfg(); Say("Đã nạp", false); }
    protected override WaterRawData LoadRaw(Document doc, ImportInstance cad, bool cached) { return TuCad.Nuoc("drain"); }
    protected override void LoadLists(Document doc, ElementId level)
    {
        Project = "Dự án: thử"; Types = TuCad.C("p1", "Ống uPVC Tiền Phong"); Sizes["p1"] = TuCad.Co(0, 0); Systems = TuCad.C("s1", "Sanitary", "s2", "Nước thải", "s3", "Nước mưa", "s4", "Thông hơi");
        Levels = TuCad.C("l1", "Tầng 1", "l2", "Tầng 2"); Elev["l1"] = 0; Elev["l2"] = 3600; Parts = TuCad.C("x1", "Xi phông P : D110", "x2", "Nắp thông tắc : D110", "x3", "Nắp bịt uPVC : D110"); Tees = TuCad.C("t1", "Tê uPVC : D110"); Fittings = TuCad.C("y1", "Y uPVC : D110"); Defaults(Levels[1]);
    }
    protected override List<object> Place(Document doc, RView active) { Created.Add(new ElementId(5L)); return Results("Đã dựng 5 ống.", true, new string[] { "Đoạn 4 dài 20mm ngắn hơn cần 40mm", "Lỗi khác" }); }
}
class GThu : CadGasWebForm
{
    public TuCad K = new TuCad(); public GThu() : base(null) { }
    protected override void Begin() { TuCad.Moc(Cads, Tool); Cad = FirstCad().Key; Start(null, null); }
    protected override void Reopen() { } protected override void PickCad() { Cad = "c2"; Switch(null, "Đã chọn."); } protected override void ChangeCad() { Switch(null, ""); }
    protected override void ScanIn(string how) { K.Viec.Add("quet " + how); if (K.Nem) { K.Nem = false; Say("Đã thôi.", false); return; } RunScan(null, null, how == "re", how == "box" ? K.Hop : null, how == "pick" ? K.Diem : null); }
    protected override void BuildIn(bool again) { RunBuild(null, null, again, delegate(ElementId id) { return true; }); }
    protected override void ZoomIn(List<double[]> pts, List<ElementId> built) { K.Viec.Add("nhay " + pts.Count + " " + built.Count); }
    protected override string AskFamily() { return @"C:\x\F.rfa"; } protected override void LoadFamily(string path) { K.Viec.Add("nap"); SendCfg(); Say("Đã nạp", false); }
    protected override void LoadLists(Document doc, ElementId level) { Types = TuCad.C("a", "D22.2/41.28", "b", "D9.52/15.88", "c", "D19.05/34.92", "e", "Ống khác"); Systems = TuCad.C("s1", "Refrigerant Liquid"); Levels = TuCad.C("l1", "Tầng 1"); Refnets = TuCad.C("f1", "Refnet : DIS-180"); Defaults(null); }
    protected override void CadChanged(Document doc) { SetLayers(new List<string> { "0", "TUONG", "NDC_M_PIPE_GAS PIPE" }); }
    protected override string Read(Document doc, ImportInstance cad, bool reread) { GasRawData r = CadGasService.ParseGasCache(Path.Combine(TuCad.Data, "gas.cache.txt")); double u = CadGasService.UnitToMm(r.InsUnits); Raw = CadGasService.Transform(r, delegate(GasP p) { return new GasP(p.X * u, p.Y * u); }, delegate(double a) { return a; }, u); return null; }
    protected override List<object> Place(Document doc, RView active) { Created.Add(new ElementId(5L)); return Results("Đã dựng 5 ống.", true, new string[] { "Tuyến 4: cút 90° không tạo được", "Lỗi khác" }); }
}
class LThu : CadGridWebForm
{
    public TuCad K = new TuCad(); public LThu() : base(null) { }
    protected override void Begin() { TuCad.Moc(Cads, Tool); Cad = FirstCad().Key; Start(null, null); }
    protected override void Reopen() { } protected override void PickCad() { Cad = "c2"; Switch(null, "Đã chọn."); } protected override void ChangeCad() { Switch(null, ""); }
    protected override void ScanIn(string how) { K.Viec.Add("quet " + how); if (K.Nem) { K.Nem = false; Say("Đã thôi.", false); return; } RunScan(null, null, how == "re", how == "box" ? K.Hop : null, how == "pick" ? K.Diem : null); }
    protected override void BuildIn(bool again) { RunBuild(null, null, again, delegate(ElementId id) { return true; }); }
    protected override void ZoomIn(List<double[]> pts, List<ElementId> built) { K.Viec.Add("nhay " + pts.Count + " " + built.Count); }
    protected override string AskFamily() { return @"C:\x\F.rfa"; } protected override void LoadFamily(string path) { K.Viec.Add("nap"); SendCfg(); Say("Đã nạp", false); }
    protected override void LoadLists(Document doc, ElementId level) { Types = TuCad.C("g1", "6.5mm Bubble", "g2", "10mm Bubble"); Defaults(Types[1]); }
    protected override string Read(Document doc, ImportInstance cad, bool reread) { GridRawFile r = CadGridService.ParseGridCache(Path.Combine(TuCad.Data, "grid.cache.txt")); double u = CadGasService.UnitToMm(r.InsUnits); Flat = CadGridService.Flatten(r, delegate(GasP p) { return new GasP(p.X * u, p.Y * u); }, u); return null; }
    protected override List<object> Place(Document doc, RView active) { return Done(9, new Dictionary<int, ElementId> { { -1, new ElementId(5L) } }, new List<string>(), new List<string> { Ten4 + ": trùng tên", "Lỗi khác" }); }
    public string Ten4 = "";
    protected override string Set(string k, string v) { if (k == "_ten4") { Ten4 = v; return QUIET; } return base.Set(k, v); }
}
class DThu : CadDuctWebForm
{
    public TuCad K = new TuCad(); public DThu() : base(null) { }
    protected override void Begin() { TuCad.Moc(Cads, Tool); Cad = FirstCad().Key; Start(null, null); }
    protected override void Reopen() { } protected override void PickCad() { Cad = "c2"; Switch(null, "Đã chọn."); } protected override void ChangeCad() { Switch(null, ""); }
    protected override void ScanIn(string how) { K.Viec.Add("quet " + how); if (K.Nem) { K.Nem = false; Say("Đã thôi.", false); return; } RunScan(null, null, how == "re", how == "box" ? K.Hop : null, how == "pick" ? K.Diem : null); }
    protected override void BuildIn(bool again) { RunBuild(null, null, again, delegate(ElementId id) { return true; }); }
    protected override void ZoomIn(List<double[]> pts, List<ElementId> built) { K.Viec.Add("nhay " + pts.Count + " " + built.Count); }
    protected override string AskFamily() { return @"C:\x\F.rfa"; } protected override void LoadFamily(string path) { K.Viec.Add("nap"); SendCfg(); Say("Đã nạp", false); }
    protected override void LoadLists(Document doc, ElementId level) { Systems = TuCad.C("s1", "Supply Air", "s2", "Exhaust Air"); Types = TuCad.C("k1", "Ống tôn TDC"); Levels = TuCad.C("l1", "Tầng 1", "l2", "Tầng 2"); Storey["l1"] = 3500; Storey["l2"] = 4200; Dampers = TuCad.C("v1", "Van VCD : 300x200"); Defaults(null); }
    protected override void CadChanged(Document doc) { SetLayers(new List<string> { "0", "NDC_M_DUCT" }); }
    static XYZ X(double x, double y) { return new XYZ(x / 304.8, y / 304.8, 0); }
    static CadDuctSegment S(double x0, double y0, double x1, double y1, double w, double h, bool text) { CadDuctSegment s = new CadDuctSegment(); s.ShapeKind = CadShapeKind.StraightDuct; s.StartPoint = X(x0, y0); s.EndPoint = X(x1, y1); s.CenterPoint = X((x0 + x1) / 2, (y0 + y1) / 2); s.WidthMm = w; s.HeightMm = h; s.Length = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)); s.HasDirectText = text; s.SizeSource = text ? "Chữ cạnh ống" : ""; return s; }
    protected override void Analyze(double elev, double[] box, double[] pick)
    {
        CadDuctSegment a = S(0, 0, 6000, 0, 400, 200, true), b = S(6400, 0, 10000, 0, 300, 0, true), c = S(3000, 500, 3000, 3000, 250, 0, true), d = S(1000, 0, 1000, 0, 400, 200, true), e = S(0, 6000, 6000, 6000, 400, 200, true), f = S(9000, 6000, 9130, 6000, 110, 200, false); d.IsRiser = true; d.Length = 0;
        CadDuctSegment con = S(6000, 0, 6400, 0, 400, 200, false); con.ShapeKind = CadShapeKind.Transition;
        Ducts = new List<CadDuctSegment> { a, b, c, d, e, f }; Fittings = new List<CadDuctSegment> { con };
        Edges = new List<CadConnectionEdge> { new CadConnectionEdge(a, b, CadConnectionKind.Transition, con, null), new CadConnectionEdge(a, c, CadConnectionKind.TakeoffTap, null, null), new CadConnectionEdge(a, d, CadConnectionKind.RiserTap, null, null) };
        foreach (CadConnectionEdge g in Edges) { g.SegmentA.Connections.Add(g); g.SegmentB.Connections.Add(g); }
        CadDamperItem v = new CadDamperItem("VCD", X(2000, 0), 400, 200, new XYZ(1, 0, 0)); v.Host = a; Vans = new List<CadDamperItem> { v };
        Lines = new float[] { 0, 0, 30, 0, 0, 5, 30, 5, 0, 0, 0, 5 }; UsedLayers = "NDC_M_DUCT";
    }
    protected override List<object> Place(Document doc, RView active) { Created.Add(new ElementId(5L)); return Done(5, "✔ Đã dựng 5 ống!\nChi tiết: x", new List<string> { "ỐNG lỗi: " + "ống 300x200 dài 3600mm, tâm (8200; 0)" + " -> hỏng" }); }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        static async Task<string> Js(Form f, string s) { return await V(f).CoreWebView2.ExecuteScriptAsync(s); }
        static async Task<HDToolWebForm> MoCad(Form run, HDToolWebForm w, string ten) { Stopwatch k = Stopwatch.StartNew(); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Show(run); while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10); Ok(ten + ": len", w.PageReady, null); await Task.Delay(400); await Js(w, File.ReadAllText(Path.Combine(TuCad.Data, "..", "thuCad.js"))); return w; }
        static async Task Chay1(Form w, string ham)
        {
            await Js(w, "window.R=[];window.XONG=0;" + ham + "().catch(e=>R.push('SAI   dut giua chung: '+e.stack)).then(()=>{XONG=1});0");
            Stopwatch k = Stopwatch.StartNew(); while (await Js(w, "window.XONG") != "1" && k.ElapsedMilliseconds < 40000) await Task.Delay(60);
            string r = await Js(w, "encodeURIComponent(R.join('\\n')+(XONG?'':'\\nSAI   chua xong'))"); r = Uri.UnescapeDataString(r.Trim('"'));
            foreach (string x in r.Split('\n')) if (x.Length > 0) { if (x.StartsWith("SAI")) sai++; log.AppendLine(x.Substring(0, 6) + ham + ": " + x.Substring(6)); }
        }
        public static async void ChayTuCad(Form run, string mode)
        {
            try
            {
                TuCad.Data = Environment.GetEnvironmentVariable("HDTOOL_THU_DATA"); string t = mode.Substring(3); TuCad k; HDToolWebForm w = Moi(t, out k); await MoCad(run, w, t); await Chay1(w, t);
                await Anh(w, t + ".png");
                string p = (await Js(w, "(()=>{if(!D||C.tool=='duct'||C.tool=='grid')return'';const i=LONG(),l=D.l.find(x=>x.i==i).p;return((l[0][0]+l[1][0])/2)+' '+((l[0][1]+l[1][1])/2)+' '+N('r')})()")).Trim('"');
                if (p != "")
                {
                    string[] s = p.Split(' '); double x = double.Parse(s[0], System.Globalization.CultureInfo.InvariantCulture), y = double.Parse(s[1], System.Globalization.CultureInfo.InvariantCulture); k.Diem = new double[] { x, y }; k.Hop = new double[] { x - 700, y - 700, x + 700, y + 700 };
                    await Js(w, "window.TONG=" + s[2] + ";window.VUNGCAD=async()=>{await CLK('#scans [data-q=pick]');const a=N('r');ok('chon tuyen',a>0&&a<=TONG,true);await CLK('#scans [data-q=box]');const b=N('r');ok('quet vung it doan hon',b>0&&b<TONG,true)}"); await Chay1(w, "VUNGCAD");
                }
                k.Nem = true; await Js(w, "window.CHUNG=async()=>{const n=JSON.stringify(D.sum),q=C.scans[0][0];await CLK('#scans [data-q='+q+']');ok('ESC luc chon: giu ket qua cu',[JSON.stringify(D.sum)==n,busy],[true,false]);await CLK('#scans [data-q='+q+']');$('cad').value='c2';$('cad').dispatchEvent(new Event('change',{bubbles:true}));await W(200);ok('doi ban ve: bo ket qua cu',[D==null,C.cad],[true,'c2']);ok('ten CAD co the HTML khong chay',A('#cad b').length,0)}"); await Chay1(w, "CHUNG");
                Ok("nhay View Revit khi bam dong", k.Viec.Exists(delegate(string v) { return v.StartsWith("nhay"); }), null);
                w.ClientSize = new System.Drawing.Size(1000, 640); await Task.Delay(300); await Js(w, "window.NHO=async()=>{ok('1000x640 khong tran, '+A('body *').filter(x=>!x.closest('#tbl')&&x.getBoundingClientRect().right>innerWidth+1).slice(0,3).map(x=>x.id+'.'+x.className)+' '+document.body.scrollWidth+' '+innerWidth,[document.body.scrollWidth<=innerWidth+1,$('build').getBoundingClientRect().bottom<=innerHeight],[true,true])}"); await Chay1(w, "NHO");
                if (t == "drain")
                {
                    await Js(w, "window.VE=async()=>{$('cad').value='c1';$('cad').dispatchEvent(new Event('change',{bubbles:true}));await W(300);ok('ve ban ve cu: mo lai tuyen dang lam',D!=null,true)}"); await Chay1(w, "VE"); string sum = await Js(w, "JSON.stringify(D.sum)"); await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null);
                    w = Moi(t, out k); await MoCad(run, w, "mo lai"); await Js(w, "window.SUM=" + sum); await Chay1(w, "drain2"); await Anh(w, "drain2.png");
                }
                else if (t == "water") { await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null); w = Moi(t, out k); await MoCad(run, w, "mo lai"); await Js(w, "window.LAI=async()=>{ok('nho lua chon',[Q('[data-f=ppr]').value,Q('[data-f=vn]').value],['p1','v1']);await CLK('html');document.documentElement.classList.add('dark')}"); await Chay1(w, "LAI"); }
                await Esc(w); Ok("ESC", w.IsDisposed, null); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
        static HDToolWebForm Moi(string t, out TuCad k)
        {
            if (t == "water") { WThu w = new WThu(); k = w.K; return w; } if (t == "drain") { TThu w = new TThu(); k = w.K; return w; } if (t == "gas") { GThu w = new GThu(); k = w.K; return w; }
            if (t == "duct") { DThu w = new DThu(); k = w.K; return w; } LThu g = new LThu(); k = g.K; return g;
        }
    }
}
