// Kiểm tra Cỡ Đầu Trục, Mở Lỗ, Ảnh Đã Chụp ngoài Revit: trang thật + cửa sổ thật, phần đụng Revit thay bằng dữ liệu giả.
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool; using Form = System.Windows.Forms.Form;

class HeadThu : GridHeadWebForm
{
    public List<string> Viec = new List<string>(); public int So = 40; public bool Hong, Im; Dictionary<string, double> _d = new Dictionary<string, double>();
    public HeadThu() : base(null) { }
    List<GridHeadView> Ds() { List<GridHeadView> l = new List<GridHeadView>(); for (int i = 0; i < So; i++) { double d; _d.TryGetValue("v" + i, out d); l.Add(new GridHeadView { Uid = "v" + i, Sheet = i % 3 == 0 ? "M-" + (100 + i) : "", Name = i == 0 ? "<b>Mặt bằng</b> \"tầng\" 1" : "Mặt bằng cấp gió tầng " + i, Scale = i % 2 == 0 ? 100 : 50, Dia = d, Text = d * .45 }); } return l; }
    static List<string> Truc { get { return new List<string> { "B", "A", "C", "10", "1", "2", "X1-1" }; } }
    protected override void Load(bool first) { Viec.Add("load " + first); if (first) { _d["v2"] = 6; } SendViews(Ds(), first ? new GridHeadNative { Dia = 10, Text = 4.5 } : null, Truc, first ? new List<string> { "v1" } : null, first, "Tích view, chỉnh cỡ rồi bấm Áp dụng.", false); }
    protected override void Pick(bool onSheet) { Viec.Add("pick " + onSheet); if (onSheet) Say("Mở một sheet trong Revit rồi bấm lại.", true); else SendViews(Ds(), null, null, new List<string> { "v4", "v5" }, false, "Đã tích 2 view.", false); }
    protected override void Apply(List<GridHeadView> list, double dia, double text, string mode)
    {
        Viec.Add(mode + " " + string.Join(",", list.Select(v => v.Uid).ToArray()) + " " + dia + " " + text); if (Im) return;
        foreach (GridHeadView v in list) { bool bad = Hong && v.Uid == "v5"; v.ResultOk = !bad; v.Result = bad ? "View bị khóa <b>" : "Đã đổi"; if (!bad) { if (mode == "org") _d.Remove(v.Uid); else if (mode == "new") _d[v.Uid] = dia; } }
        Finish(Ds(), list, mode, null);
    }
}

class LoThu : OpeningWebForm
{
    public List<string> Viec = new List<string>(); public bool Im, HoiLink; public int Nhieu;
    public LoThu() : base(null) { }
    static OpeningHit Hit(string kind, string sz, bool round, double w, double h, double ins, bool beam, string host, double t, OpeningSource src, double z)
    {
        OpeningHit x = new OpeningHit(); x.Run = new OpeningRun { Uid = kind + sz + z, Kind = kind, SizeText = sz, Round = round, W = w, H = h, Ins = ins };
        x.Src = src; x.Beam = beam; x.HostName = host; x.HostType = "Kiểu"; x.HostUid = host + src.Name; x.T = t; x.HostIdText = "1234"; x.C = x.Cs = new double[] { 0, z * 10, z }; x.N = x.Ns = new double[] { 1, 0, 0 }; if (beam) x.BeamH = 600; return x;
    }
    void Dung()
    {
        OpeningSource a = new OpeningSource { Name = "File đang mở" }, b = new OpeningSource { Name = "KIEN TRUC <b>.rvt", LinkInstUid = "a", LinkInstId = new Autodesk.Revit.DB.ElementId(1L) }, c = new OpeningSource { Name = "KET CAU.rvt", LinkInstUid = "b", LinkInstId = new Autodesk.Revit.DB.ElementId(1L) };
        Sources = new List<OpeningSource> { a, b, c }; List<OpeningHit> l = new List<OpeningHit>();
        l.Add(Hit("Ống gió", "500x300", false, 500, 300, 25, false, "Tường 200", 200, a, 2950));
        OpeningHit q = Hit("Ống gió", "800x400", false, 800, 400, 25, false, "Tường 200", 200, b, 2900); q.AngDeg = 30; l.Add(q);
        q = Hit("Ống nước", "DN100 (D114)", true, 114, 114, 0, false, "Vách 250", 250, c, 2600); q.Slope = .02; l.Add(q);
        l.Add(Hit("Ống nước", "DN50 (D60)", true, 60, 60, 19, true, "Dầm 300x600", 300, c, 3150));
        q = Hit("Ống gió", "400x250", false, 400, 250, 25, true, "Dầm 300x600", 300, c, 3300); q.BeamDz = 40; l.Add(q);
        q = Hit("Ống nước", "DN80 (D90)", true, 90, 90, 0, false, "Tường 200", 200, a, 2700); q.Block = "Ống chạy dọc trong tường"; l.Add(q);
        q = Hit("Máng cáp", "300x100", false, 300, 100, 0, false, "Tường 100", 100, a, 3000); q.HasOld = true; q.OldW = 400; q.OldH = 200; q.OldC = new double[] { 0, 30000, 3000 }; l.Add(q);
        for (int i = 0; i < Nhieu; i++) l.Add(Hit("Ống gió", "300x200", false, 300, 200, 0, false, "Tường 200", 200, a, 10000 + i * 900));
        Hits = l; Runs = l.Select(h => h.Run).ToList();
    }
    protected override void Load() { Viec.Add("load"); SendData("Bấm Quét chọn ống.", false, true); }
    protected override void Scan(bool pick) { Viec.Add("quet " + pick); if (Im) return; if (pick && Viec.Contains("esc")) { Say("", false); return; } Dung(); SendData("Tìm thấy " + Hits.Count + " chỗ xuyên.", false, true); }
    protected override void Zoom(OpeningHit h) { Viec.Add("zoom " + h.Run.SizeText); }
    protected override void Make(List<OpeningHit> list, OpeningConfig cfg, bool agreed)
    {
        Viec.Add("tao " + list.Count + " " + cfg.Ox + "/" + cfg.Oy + "/" + cfg.Or + " " + cfg.Insulation + " " + cfg.CutLink + " " + agreed);
        if (cfg.CutLink && !agreed && HoiLink) { Ask(new List<string> { @"D:\Du an\KET CAU.rvt: 2 lỗ" }, new List<string> { "KIEN TRUC <b>.rvt: file workshared" }); return; }
        foreach (OpeningHit h in list) { OpeningSize s = OpeningCalc.Size(h, cfg); h.Check = null; h.HasOld = h != list[0]; h.OldW = s.W; h.OldH = s.H; h.OldC = h.C; h.Result = h == list[0] ? "Tường đang bị khóa" : "Đã cắt lỗ"; h.ResultOk = h != list[0]; }
        SendData("Đã cắt " + (list.Count - 1) + " lỗ. 1 chỗ lỗi, xem cột Tình trạng.", true, true);
    }
}

class KinhThu : GlassWallWebForm
{
    public List<string> Viec = new List<string>(); public bool Rong, Im; public string Dung = "";
    static readonly List<string> Cua = new List<string> { "M_Door-Curtain-Wall-Single-Glass : 900", "Spider <b> : Kính" };
    public KinhThu() : base(null) { }
    protected override void Load(bool first) { Viec.Add("load " + first); SendData(Rong ? new List<string>() : new List<string> { "Curtain Wall", "Storefront" }, new List<string> { "L Corner : 5", "Rectangular Mullion : 50x150" }, Rong ? new List<string>() : Cua, first, false, null, false); SendPos(0, true, "Đang mở Tầng 1. Chưa chọn vị trí.", 0, 0, 0, null); }
    protected override void Family(bool two) { Viec.Add("nap " + two); if (Im) return; List<string> l = new List<string>(Cua); l.Add("M_Door-Curtain-Wall-Double-Glass : 1800"); SendData(new List<string> { "Curtain Wall", "Storefront" }, new List<string> { "Rectangular Mullion : 50x150" }, l, false, two, "Đã nạp Double.rfa.", false); }
    protected override void PickTwo() { Viec.Add("2diem"); SendPos(1, true, "Tầng 1. Điểm đầu 0, 0", 6543.2, 0, 0, "Đã lấy vị trí."); }
    protected override void PickWall() { Viec.Add("tuong"); SendPos(2, true, "Tầng 1. Tường 200", 6000, 3000, 100, "Đã lấy kích thước theo tường."); }
    protected override void SelectBuilt() { Viec.Add("chon"); Say("Đã chọn vách trên Revit.", false); }
    protected override void Make(string wall, string mullion, List<double> xs, List<double> zs, Dictionary<string, string> doors, Dictionary<string, int> spans, double len, double high, double bottom)
    { Dung = wall + "|" + mullion + "|" + string.Join(",", xs) + "|" + string.Join(",", zs) + "|" + string.Join(";", doors.Select(k => k.Key + ">" + k.Value)) + "|" + string.Join(";", spans.Select(k => k.Key + "=" + k.Value)) + "|" + len + "/" + high + "/" + bottom; Viec.Add("dung"); if (!Im) Done("Đã dựng vách kính Id 99, 4 đố đứng.", true, false); }
}

class AnhThu : ViewShotWebForm
{
    public List<string> Viec = new List<string>(); public string Dir, LoiCanh; public RtScene Canh;
    public AnhThu(string dir) : base(null) { Dir = dir; }
    protected override string AskFolder(string now) { Viec.Add("dir"); return Dir; }
    protected override void OpenFolder(string d) { Viec.Add("mo " + d); }
    protected override void CopyImage(Bitmap b) { Viec.Add("chep " + b.Width); }
    protected override void ShootMore() { Viec.Add("chup"); }
    protected override void RevitRender(ViewShot s) { Viec.Add("revit " + s.Name); }
    protected override void GetScene(ViewShot s) { Viec.Add("canh"); GotScene(s, LoiCanh == null ? Canh : null, LoiCanh); }
}

partial class KiemTraWeb
{
    static partial class Web
    {
        const string G0 = "const go=(i,k,o)=>$('tb').children[i].children[k==null?2:k].dispatchEvent(new MouseEvent('mousedown',Object.assign({bubbles:true,cancelable:true},o)));const dat=(id,v)=>{$(id).value=v;$(id).dispatchEvent(new Event('input'))};const pri=()=>document.querySelector('.ask .btn.pri').click();";
        static Task Gk(Form w, string ten, string js, string can) { return Fk(w, ten, G0 + js, can); }
        static Task Gl(Form w, string js) { return Fl(w, G0 + js); }
        static string Vc(List<string> v) { return string.Join("; ", v.ToArray()); }

        public static async void ChayDauTruc(Form run)
        {
            try
            {
                Directory.CreateDirectory(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR")); File.WriteAllLines(Path.Combine(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR"), "GridHead.txt"), new string[] { "DIA=8", "TH=3,6", "AUTO=1" });
                HeadThu w = await Len(run, new HeadThu());
                await Gk(w, "40 view, tich san view dang mo, lay co cu", "return [A.length,A.filter(r=>r.c).length,$('dia').value,$('th').value,$('go').textContent,busy,N('#tb b')].join()", "\"40,1,8,3,6,Áp dụng cho 1 view,false,0\"");
                await Gk(w, "Hinh ve co dau truc that", "return [N('#pv circle')>=4,$('pv').textContent.includes('A')].join()", "\"true,true\"");
                await Anh(w, "dautruc.png");
                await Gl(w, "dat('dia','2')"); await Gk(w, "Co sai: bao do, khoa nut", "return [$('dia').classList.contains('er'),$('go').disabled].join()", "\"true,true\"");
                await Gl(w, "dat('dia','6,5')"); await Gl(w, "$('go').click()"); Ok("Ap dung dung co 6,5 va chu tu tinh", w.Viec.Contains("new v1 6.5 2.9") || w.Viec.Contains("new v1 6,5 2,9"), Vc(w.Viec));
                await Gk(w, "Xong: cot co hien tai doi, mo khoa", "return [A[1].d,A[1].res,busy].join()", "\"6.5,Đã đổi,false\"");
                await Gl(w, "$('act').click()"); await Gk(w, "Tich view dang mo", "return A.filter(r=>r.c).map(r=>r.i).join()", "\"v4,v5\"");
                w.Hong = true; await Gl(w, "$('go').click()"); await Gk(w, "1 view hong: bao do, chu HTML khong chay", "return [$('st').className,A[5].ok,N('#tb td b')].join()", "\"er,false,0\"");
                await Gl(w, "$('pick').click()"); await Gk(w, "Loi chon tren sheet: mo khoa", "return [busy,$('st').className].join()", "\"false,er\"");
                w.Viec.Clear(); await Gl(w, "$('upd').click()"); Ok("Cap nhat view co co rieng", w.Viec.Count == 1 && w.Viec[0].StartsWith("upd v1,v2,v4 "), Vc(w.Viec));
                await Gl(w, "g.tick&&0;A.forEach(r=>r.c=r.i=='v2');show(true)"); w.Viec.Clear(); await Gl(w, "$('org').click()"); Ok("Tra dau truc goc", w.Viec.Count == 1 && w.Viec[0].StartsWith("org v2 "), Vc(w.Viec)); await Gk(w, "Da ve goc", "return A[2].d", "0");
                await Gl(w, "go(3);go(8,2,{shiftKey:true});go(5,0)"); await Gk(w, "Tich ca vung chon", "return A.filter(r=>r.c).length>=6", "true");
                w.Im = true; w.Viec.Clear(); await Gl(w, "$('go').click();$('go').click();$('load').click()"); Ok("Dang chay thi khong nhan lenh chong", w.Viec.Count == 1, Vc(w.Viec)); w.Close(); await Task.Delay(200);
                w = await Len(run, new HeadThu { So = 1500 }); await Gk(w, "1.500 view, nho co 6,5", "return [A.length,$('dia').value].join()", "\"1500,6,5\"");
                await CatChu(w, new Size(1200, 780), new Size(900, 600)); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(250); await Anh(w, "dautruc_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()");
                await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }

        public static async void ChayLo(Form run)
        {
            try
            {
                string mem = Path.Combine(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR"), "MepOpening.txt"); Directory.CreateDirectory(Path.GetDirectoryName(mem)); File.WriteAllLines(mem, new string[] { "OX=60", "OY=40", "OR=30", "INS=1", "WALL=1", "BEAM=1", "LINK=0" });
                LoThu w = await Len(run, new LoThu());
                await Gk(w, "Lay do ho cu, chua co bang", "return [$('ox').value,$('oy').value,$('or').value,A.length,$('go').disabled,$('ex').textContent.includes('620x380')&&$('ex').textContent.includes('D174')].join()", "\"60,40,30,0,true,true\"");
                await Gl(w, "$('pick').click()"); await Gk(w, "7 cho xuyen, chan 1, chu HTML khong chay", "return [A.length,A.filter(r=>r.blk).length,N('#tb td b')-N('#tb td.r b'),N('#src input'),busy].join()", "\"7,1,0,3,false\"");
                await Gk(w, "Size lo: 500x300 bao on 25, ho 60/40", "return A[0].w+' '+A[0].bot", "\"670x430 +2735\"");
                await Task.Delay(300); await Gk(w, "Co hinh xem truoc", "return [$('im').hidden,$('im').naturalWidth>400].join()", "\"false,true\""); await Anh(w, "molo.png");
                await Gl(w, "go(2)"); await Gk(w, "Bam dong: hinh doi theo", "return [cur==A[2].i,$('im').src.length>5000].join()", "\"true,true\""); Ok("Bam dong: Revit nhay toi", w.Viec.Contains("zoom DN100 (D114)"), Vc(w.Viec));
                string tick = await JS(w, "return A.map(r=>r.c?1:0).join('')"); Ok("Tich san: bo dong co canh bao, dong bi chan, dong da dung", tick.Trim('"')[5] == '0' && tick.Trim('"')[0] == '1', tick);
                await Gl(w, "const td=$('tb').children[0].querySelector('[data-k=ox]');edit(td);ed.value='100';ed.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}))"); await Gk(w, "Sua ho rieng 1 dong", "return [A[0].ox,A[0].w,A[1].ox].join()", "\"100,750x430,60\"");
                await Gl(w, "go(0);go(1,2,{shiftKey:true});const td=$('tb').children[1].querySelector('[data-k=oy]');edit(td);ed.value='20';ed.blur()"); await Gk(w, "Sua ca vung chon", "return [A[0].oy,A[1].oy,A[4].oy].join()", "\"20,20,40\"");
                await Gl(w, "edit($('tb').children[0].querySelector('[data-k=ox]'));ed.value='abc';ed.blur()"); await Gk(w, "Nhap sai: giu so cu, bao do", "return [A[0].ox,$('tb').children[0].querySelector('[data-k=ox]').textContent,$('st').className].join()", "\"100,100,er\"");
                await Gl(w, "dat('ox','70')"); await Task.Delay(300); await Gk(w, "Doi so chung: bo so sua rieng cung loai, giu loai kia", "return [A[0].ox,A[0].oy,A[1].ox].join()", "\"70,20,70\"");
                await Gl(w, "dat('or','-5')"); await Task.Delay(250); await Gk(w, "So chung sai: bao do, khoa Tao lo", "return [$('ex').className,$('go').disabled].join()", "\"er,true\""); await Gl(w, "dat('or','25')"); await Task.Delay(300);
                await Gl(w, "$('beam').click()"); await Gk(w, "Bo dam", "return A.length", "5"); await Gl(w, "$('beam').click();$('src').querySelectorAll('input')[1].click()"); await Gk(w, "Bo file link kien truc", "return A.length", "6"); await Gl(w, "$('src').querySelectorAll('input')[1].click()");
                await Gl(w, "A.forEach(r=>r.c=!r.blk);show(true);g.changed&&g.changed()"); await Gl(w, "$('ha').click()"); await Gl(w, "if(!$('ha').checked)$('ha').click()"); await Gk(w, "Tich het tru dong bi chan", "return A.filter(r=>r.c).length", "6");
                await Gl(w, "document.querySelector('[name=lk][value=\"1\"]').click()"); w.HoiLink = true; await Gl(w, "$('go').click()"); await Gk(w, "Cat file link: hoi truoc, neu ro file", "const t=document.querySelector('.ask').innerText;return [t.includes('KET CAU.rvt: 2 lỗ'),t.includes('Undo'),t.includes('<b>'),busy].join()", "\"true,true,true,false\""); await Anh(w, "molo_hoi.png");
                await Gl(w, "[...document.querySelectorAll('.ask .btn')].find(b=>!b.classList.contains('pri')).click()"); Ok("Thoi thi khong tao", !w.Viec.Exists(x => x.EndsWith("True True")), null); await Gl(w, "$('go').click()"); await Gl(w, "pri()"); Ok("Dong y moi tao 6 lo", w.Viec.Contains("tao 6 70/40/25 True True True"), Vc(w.Viec));
                await Gk(w, "Ket qua tung dong", "return [A[0].k,A[0].st,A[1].k,A[1].st,A.filter(r=>r.c).length,$('st').className,busy].join()", "\"bad,Tường đang bị khóa,ok,Đã cắt lỗ,1,er,false\"");
                w.Im = true; w.Viec.Clear(); await Gl(w, "$('view').click();$('view').click();$('go').click()"); Ok("Dang chay thi khong nhan lenh chong", w.Viec.Count == 1, Vc(w.Viec)); w.Close(); await Task.Delay(200);
                w = await Len(run, new LoThu { Nhieu = 1500 }); System.Diagnostics.Stopwatch s = System.Diagnostics.Stopwatch.StartNew(); await JS(w, "$('view').click()"); while (await JS(w, "return A.length") != "1507" && s.ElapsedMilliseconds < 9000) await Task.Delay(20); Ok("1.500 cho xuyen", s.ElapsedMilliseconds < 3000, s.ElapsedMilliseconds + " ms");
                await Gk(w, "Nho lua chon", "return [$('ox').value,$('or').value,document.querySelector('[name=lk]:checked').value].join()", "\"70,25,1\""); await JS(w, "document.querySelector('[name=lk][value=\"0\"]').click()");
                await CatChu(w, new Size(1280, 820), new Size(960, 620)); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(250); await Anh(w, "molo_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()");
                await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }

        const string N0 = "const pt=(i,j,dx)=>{const b=$('pic').getBoundingClientRect();return{clientX:b.left+px((X[i]+X[i+1])/2+(dx||0)),clientY:b.top+pz((Z[j]+Z[j+1])/2),bubbles:true,cancelable:true}};const bam=(i,j)=>{$('pic').dispatchEvent(new MouseEvent('mousedown',pt(i,j)));dispatchEvent(new MouseEvent('mouseup'))};const phai=(i,j,t)=>{$('pic').dispatchEvent(new MouseEvent('contextmenu',pt(i,j)));const b=[...$('mn').querySelectorAll('button')].find(x=>x.textContent.includes(t));if(b)b.click();else document.title='thieu '+t};const so=(k,i,v)=>{$('sv').querySelector('.dm[data-k=\"'+k+'\"][data-i=\"'+i+'\"]').dispatchEvent(new MouseEvent('mousedown',{bubbles:true,cancelable:true}));$('ed').value=v;commit(true)};const dv=()=>Object.keys(doors).sort().map(k=>k+(sp(k)==2?'+':'')).join(' ');const xs=()=>X.map(Math.round).join(' ');";
        static Task Nk(Form w, string ten, string js, string can) { return Gk(w, ten, N0 + js, "\"" + can + "\""); }
        static Task Nl(Form w, string js) { return Gl(w, N0 + js); }
        public static async void ChayKinh(Form run)
        {
            try
            {
                string mem = Path.Combine(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR"), "GlassWall.txt"); Directory.CreateDirectory(Path.GetDirectoryName(mem)); File.WriteAllLines(mem, new string[] { "L=6000", "DOORS=1,0>Loai Da Mat;;9,9>X", "UV=1200" });
                KinhThu w = await Len(run, new KinhThu());
                await Nk(w, "Lay lua chon cu, cua mat loai doi sang loai co san, o ngoai vach bo di", "return [$('L').value,xs(),dv(),doors['1,0'].slice(0,6),$('mul').value.slice(0,11),$('go').disabled].join('|')", "6000|0 1200 2400 3600 4800 6000|1,0|M_Door|Rectangular|true");
                foreach (string[] t in new string[][] { new string[] { "0", "1100", "7200" }, new string[] { "1", "7", "7200" }, new string[] { "2", "2400; 1200, 1200 9000;x", "7200" }, new string[] { "0", "3600", "7200" }, new string[] { "1", "abc", "3000" } }) { string cs = string.Join(" ", GlassWallLayout.Lines(int.Parse(t[0]), t[1], double.Parse(t[2])).Select(x => Math.Round(x, MidpointRounding.AwayFromZero))); await Nk(w, "Chia do giong ban cu: kieu " + t[0] + ", " + t[1], "return lines(" + t[0] + ",'" + t[1] + "'," + t[2] + ").map(Math.round).join(' ')", cs); }
                await Nl(w, "bam(0,0);bam(3,1)"); await Nk(w, "Bam o dat cua, bang va ghi chu theo", "return [dv(),N('#tb tr'),$('tb').innerText.includes('Ô không sát sàn'),N('#tb b')].join('|')", "0,0 1,0 3,1|3|true|0"); await Nl(w, "bam(3,1)"); await Nk(w, "Bam lai bo cua", "return dv()", "0,0 1,0");
                w.Im = true; await Nl(w, "$('pl').children[2].click();$('pl').children[2].click()"); Ok("Chua co cua 2 canh thi tu tim, 1 lenh", w.Viec.Count(x => x == "nap True") == 1, Vc(w.Viec)); w.Im = false; await JS(w, "lock(false);HD.send('luu',{k:'X',v:'1'})"); w.GetType().GetField("Busy", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.FlattenHierarchy).SetValue(w, false);
                await Nl(w, "$('pl').children[2].click()"); await Nk(w, "Nap xong chon san cua 2 canh", "return String($('door').value.includes('Double'))", "true"); await Anh(w, "cuakinh.png");
                await Nl(w, "bam(2,0)"); await Nk(w, "Dat cua gop 2 o", "return dv()", "0,0 1,0 2,0+"); await Nl(w, "bam(4,0)"); await Nk(w, "O canh da co cua: khong gop, bao do", "return [dv(),$('st').className].join('|')", "0,0 1,0 2,0+|er");
                await Nl(w, "phai(2,0,'Tách')"); await Nk(w, "Bam phai: tach ve 1 o", "return dv()", "0,0 1,0 2,0"); await Nl(w, "phai(2,0,'bên phải')"); await Nk(w, "Bam phai: gop ben phai", "return dv()", "0,0 1,0 2,0+"); await Nl(w, "phai(0,0,'Spider')"); await Nk(w, "Bam phai: doi loai", "return doors['0,0']+N('#mn b')", "Spider \\u003Cb> : Kính0".Replace("\\u003C", "<"));
                await Nl(w, "phai(4,0,'Chia đôi ô theo chiều rộng')"); await Nk(w, "Them do: cua phia truoc giu nguyen", "return [xs(),dv(),$('UM').value].join('|')", "0 1200 2400 3600 4800 5400 6000|0,0 1,0 2,0+|2"); await Nl(w, "delM(true,1)"); await Nk(w, "Xoa do giua 2 cua: bo 2 cua, cua sau doi cho", "return [xs(),dv()].join('|')", "0 2400 3600 4800 5400 6000|1,0+"); await Nl(w, "undo()"); await Nk(w, "Hoan tac", "return [xs(),dv()].join('|')", "0 1200 2400 3600 4800 5400 6000|0,0 1,0 2,0+");
                await Nl(w, "so(0,0,'1000')"); await Nk(w, "Bam kich thuoc o 1: o ke tiep bu", "return xs()", "0 1000 2400 3600 4800 5400 6000"); await Nl(w, "so(0,5,'5000')"); await Nk(w, "So qua lon: khong doi, bao do", "return [xs(),$('st').className].join('|')", "0 1000 2400 3600 4800 5400 6000|er"); await Nl(w, "so(3,0,'3000')"); await Nk(w, "Doi tong cao", "return [$('H').value,Z.map(Math.round).join(' ')].join('|')", "3000|0 2400 3000");
                await Nl(w, "const b=$('pic').getBoundingClientRect(),e=(x)=>({clientX:b.left+px(x),clientY:b.top+pz(1200),bubbles:true,cancelable:true});$('pic').dispatchEvent(new MouseEvent('mousedown',e(1000)));dispatchEvent(new MouseEvent('mousemove',e(1303)));dispatchEvent(new MouseEvent('mouseup',e(1303)))"); await Nk(w, "Keo do dung, lam tron 10", "return String(X[1]>1250&&X[1]<1350&&X[1]%10==0)", "true");
                await Nl(w, "go(0);go(1,2,{shiftKey:true});$('chg').value=types[2];$('chg').onchange()"); await Nk(w, "Doi loai ca vung chon, giu vung chon", "return [Object.values(doors).filter(x=>x.includes('Double')).length,marks.size,N('#sv .mk')].join('|')", "3|2|2"); await Nl(w, "$('del').click()"); await Nk(w, "Bo cua dang chon", "return dv()", "2,0+");
                await Nl(w, "$('L').focus();$('L').value='abc';$('L').oninput()"); await Nk(w, "Chieu dai sai: bao do, khoa Dung, khong mat cua", "return [$('L').className,$('go').disabled,dv(),document.activeElement.id].join('|')", "in er|true|2,0+|L"); await Nl(w, "$('L').value='6000';$('L').oninput()");
                await Nl(w, "$('p2').click()"); await Nk(w, "2 diem: khong tich thi giu chieu dai, mo nut Dung", "return [$('L').value,$('go').disabled].join('|')", "6000|false"); await Nl(w, "$('len2').click();$('p2').click()"); await Nk(w, "Tich thi lay khoang cach 2 diem", "return $('L').value", "6543");
                await Nl(w, "$('pw').click()"); await Nk(w, "Chon tuong: lay dai, cao, chan", "return [$('L').value,$('H').value,$('B').value].join('|')", "6000|3000|100"); await Nl(w, "$('L').value='7000';$('L').oninput()"); await Nk(w, "Dai hon tuong: khoa Dung", "return [$('go').disabled,$('tot').className].join('|')", "true|wn"); await Nl(w, "$('L').value='6000';$('L').oninput()");
                await Nl(w, "$('UM').value='1';$('UM').onchange();$('UV').value='5';$('UV').oninput()"); await Nl(w, "$('go').click()"); Ok("Dung: gui dung du lieu", w.Dung == "Curtain Wall|Rectangular Mullion : 50x150|0,1200,2400,3600,4800,6000|0,2400,3000|2,0>M_Door-Curtain-Wall-Double-Glass : 1800|2,0=2|6000/3000/100", w.Dung); await Nl(w, "$('sel').click()"); Ok("Chon vach vua dung", w.Viec.Contains("chon"), null);
                w.Im = true; w.Viec.Clear(); await Nl(w, "$('go').click();$('go').click();$('p2').click();bam(0,0)"); Ok("Dang dung thi khong nhan lenh chong", w.Viec.Count == 1, Vc(w.Viec)); w.Close(); await Task.Delay(200);
                w = await Len(run, new KinhThu()); await Nk(w, "Nho kich thuoc, kieu chia, cua gop", "return [$('L').value,$('UM').value,$('UV').value,dv(),$('len2').checked,pm()].join('|')", "6000|1|5|2,0+|true|2");
                await CatChu(w, new Size(1320, 860), new Size(1000, 660)); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(250); await Anh(w, "cuakinh_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()");
                await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null); w = await Len(run, new KinhThu { Rong = true }); await Nk(w, "Du an thieu loai: bao ro, khong ket", "return [$('st').textContent,$('go').disabled,busy].join('|')", "Dự án chưa có loại Curtain Wall.|true|false"); await Esc(w); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }

        static ViewShot Chup(int w, bool d3, RtCamera cam, string dir)
        {
            Bitmap b = new Bitmap(w, w * 9 / 16, System.Drawing.Imaging.PixelFormat.Format24bppRgb); using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.FillRectangle(Brushes.SteelBlue, w / 4, w / 8, w / 2, w / 4); }
            ViewShot s = new ViewShot { Shot = b, Thumb = ViewShotThumb.Make(b), Is3D = d3, Cam = cam, Why = d3 ? "" : "Mặt bằng, mặt cắt chỉ chụp được. Muốn render hãy chụp ở view 3D.", ViewName = "{3D}", DocPath = Path.Combine(dir, "x.rvt") }; s.Name = ViewShotStore.NextName(); ViewShotStore.Shots.Add(s); return s;
        }
        static async Task Doi(Form w, string js, int ms) { System.Diagnostics.Stopwatch k = System.Diagnostics.Stopwatch.StartNew(); while (await JS(w, "return !!(" + js + ")") != "true" && k.ElapsedMilliseconds < ms) await Task.Delay(50); }
        public static async void ChayAnh(Form run)
        {
            try
            {
                string dir = Path.Combine(outDir, "luu"); Directory.CreateDirectory(dir); RtScene canh = CanhMau.Tao(1200, -800); RtCamera cam = CanhMau.May(1200, -800, false, 960, 540);
                Chup(960, true, cam, dir); Chup(1920, false, null, dir); ViewShotStore.Shots[0].Name = "<b>A</b>/ong"; AnhThu w = await Len(run, new AnhThu(dir) { Canh = canh });
                await Gk(w, "2 anh, dang xem anh moi nhat, mat bang khong render", "return [S.length,$('ti').textContent,$('sz').textContent,$('go').disabled,N('#strip b'),$('im').naturalWidth].join()", "\"2,Vị trí cần chú ý 02,1920 x 1080,true,0,1920\"");
                await Gl(w, "$('strip').children[0].click()"); await Gk(w, "Chon anh 3D", "return [$('sz').textContent,$('go').disabled,$('go').textContent].join()", "\"960 x 540,false,Render ảnh\"");
                await Gl(w, "document.querySelector('[data-k=QUALITY] [data-v=\"0\"]').click();$('go').click()"); await Doi(w, "!$('pg').hidden||S[0].r", 3000); await Doi(w, "S[0].r&&run==null", 30000); await Task.Delay(300); await Gk(w, "Render xong ngay trong cua so", "return [ren,S[0].r,$('pg').hidden,$('go').textContent,$('sz').textContent].join()", "\"true,true,true,Render lại,960 x 540\""); await Anh(w, "anhchup.png");
                await Gl(w, "$('bdir').click()"); await Gk(w, "Chon thu muc", "return $('dir').value.endsWith('luu')", "true"); await Gl(w, "$('save').click()"); await Gl(w, "$('save').click()"); Ok("Luu khong ghi de, bo ky tu cam", Directory.GetFiles(dir, "*render*.png").Length == 2, Vc(new List<string>(Directory.GetFiles(dir).Select(Path.GetFileName))));
                await Gl(w, "$('tab').children[0].click()"); await Gl(w, "document.querySelector('[data-k=FORMAT] [data-v=\"1\"]').click();$('save').click()"); Ok("Luu JPG anh chup", Directory.GetFiles(dir, "*.jpg").Length == 1, null);
                await Gl(w, "$('copy').click();$('odir').click()"); Ok("Chep anh, mo thu muc", w.Viec.Contains("chep 960") && w.Viec.Exists(x => x.StartsWith("mo ")), Vc(w.Viec));
                await Gl(w, "dat('name','Trục kỹ thuật')"); Ok("Doi ten anh", ViewShotStore.Shots[0].Name == "Trục kỹ thuật", ViewShotStore.Shots[0].Name);
                await Gl(w, "document.querySelector('[data-k=QUALITY] [data-v=\"2\"]').click();$('go').click();$('go').click()"); await Task.Delay(500); await Gl(w, "$('stop').click()"); await Doi(w, "run==null", 15000); await Gk(w, "Bam Dung: khong ket", "return [run,$('pg').hidden,$('go').disabled].join()", "\",true,false\"");
                w.LoiCanh = "View 3D không còn <b>."; Chup(960, true, cam, dir); w.GetType().BaseType.GetMethod("Show", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new Type[] { typeof(ViewShot) }, null).Invoke(w, new object[] { ViewShotStore.Shots[2] }); await Task.Delay(200); await Gk(w, "Chup them: tu hien anh moi", "return [S.length,$('ti').textContent].join()", "\"3,Vị trí cần chú ý 03\"");
                await Gl(w, "$('go').click()"); await Gk(w, "Khong lay duoc mo hinh: bao do, khong ket", "return [run,$('st').className,$('im').hidden,$('go').disabled].join()", "\",er,false,false\""); w.LoiCanh = null;
                await Gl(w, "document.querySelector('[name=eng][value=\"1\"]').click()"); await Gl(w, "$('go').click()"); Ok("Mo hop Render cua Revit", w.Viec.Contains("revit Vị trí cần chú ý 03"), Vc(w.Viec)); await Gl(w, "document.querySelector('[name=eng][value=\"0\"]').click()");
                await Gl(w, "$('pic').dispatchEvent(new WheelEvent('wheel',{deltaY:-600,clientX:300,clientY:300,bubbles:true,cancelable:true}))"); await Gk(w, "Lan chuot phong anh", "return Z>2&&$('im').style.transform.includes('scale')", "true"); await Gl(w, "$('pic').ondblclick()");
                await Gl(w, "$('strip').children[2].querySelector('.x').click()"); await Gk(w, "Bo anh, chuyen sang anh ben canh", "return [S.length,$('ti').textContent].join()", "\"2,Vị trí cần chú ý 02\""); Ok("Bo that", ViewShotStore.Shots.Count == 2, null);
                await CatChu(w, new Size(1240, 800), new Size(960, 620)); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(250); await Anh(w, "anhchup_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()");
                await Gl(w, "$('strip').querySelector('.x').click();$('strip').querySelector('.x').click()"); await Gk(w, "Het anh: bao ro", "return [S.length,$('ti').textContent,$('go').disabled,$('im').hidden].join()", "\"0,Chưa có ảnh,true,true\"");
                await Gl(w, "document.querySelector('[data-k=RES] [data-v=\"2\"]').click();$('hide').click()"); Ok("Lua chon ap cho lan chup sau", ViewShotStore.Options().W == 3840 && !ViewShotStore.Options().Hide, null);
                await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null); w = await Len(run, new AnhThu(dir)); await Gk(w, "Nho lua chon", "return [C.RES,C.HIDE,C.FORMAT,C.QUALITY].join()", "\"2,0,1,2\""); await Gl(w, "$('next').click()"); Ok("Chup tiep: dong cua so, mo thanh chup", w.IsDisposed && w.Viec.Contains("chup"), Vc(w.Viec)); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
