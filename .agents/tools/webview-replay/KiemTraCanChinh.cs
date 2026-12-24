// Kiểm tra Căn Chỉnh Khung Nhìn (WebView2) ngoài Revit: trang thật + CropAlignWebForm thật, bốn chỗ đụng Revit thay bằng dữ liệu giả.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool;
class CanThu : CropAlignWebForm
{
    public CropAlignJob Viec; public int DocLai, Dem; public string TraLoi = "ok"; public bool Im; public List<string> DemId; public bool DemLink;
    public CanThu() : base(null) { }
    public static CropAlignContext Ctx(string loai)
    {
        CropAlignContext c = new CropAlignContext(); c.Keep = true; c.ViewKey = c.Key = loai; c.Sheet = loai.StartsWith("sheet"); c.Name = loai == "3d" ? "3D ỐNG GIÓ" : "M-201 <b>TẦNG 2</b> & \"MẶT CẮT\"";
        if (loai == "3d") { c.Views.Add(V("9", "3D ỐNG GIÓ", "View 3D", null, null)); return c; }
        if (loai == "cat") { c.Pre = 2; c.Views.Add(V("3", "MẶT CẮT 1-1", "Mặt cắt", 7, 5)); return c; }
        c.Views.Add(V("1", "MẶT BẰNG <img src=x onerror=\"document.title='HONG'\">", "Mặt bằng", 14, null)); c.Views.Add(V("2", "MẶT BẰNG CHI TIẾT PHÒNG MÁY AHU TẦNG KỸ THUẬT", "Mặt bằng", 6, null)); c.Views.Add(V("3", "MẶT CẮT 1-1", "Mặt cắt", 7, 5)); c.Views.Add(V("4", "MẶT CẮT 2-2", "Mặt cắt", 4, 5));
        return c;
    }
    static CropAlignView V(string id, string n, string k, int? g, int? l) { CropAlignView v = new CropAlignView(); v.Id = id; v.Name = n; v.Kind = k; v.Scale = 50; v.Crop = true; v.Grid = g; v.Level = l; return v; }
    public void Nap(CropAlignContext c, string tab) { Show(c, tab); }
    protected override void Refresh(bool force) { DocLai++; if (force) { CropAlignContext c = Ctx("sheet"); Show(c, null); } }
    protected override void Count(List<string> ids, bool link, bool mep) { Dem++; DemId = ids; DemLink = link; Dictionary<string, object> n = new Dictionary<string, object>(); foreach (string i in ids) if (i != "4") n[i] = 41; PostCount(n); }
    protected override void Execute(CropAlignJob j) { Viec = j; if (Im) return; if (TraLoi == "nem") throw new Exception("hỏng <b>giữa chừng</b>"); Say("Đã căn 3 trục\r\n- trong <i>2</i> khung nhìn", TraLoi); }
    public void Xong(string t, string k) { Say(t, k); }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        const string C0 = "const O=(i,v)=>{$(i).value=v;$(i).dispatchEvent(new Event('input',{bubbles:true}))},TAB=p=>document.querySelector('[data-p='+p+']').click(),K=s=>document.querySelector(s).click();";
        const string CAT2 = "const r=[];for(const x of document.querySelectorAll('button,label,.crumb,.mm,.st,b,small'))if(x.offsetParent&&x.scrollWidth>x.clientWidth+1&&getComputedStyle(x).display!='inline')r.push(x.innerText.slice(0,30));if($('pane').scrollWidth>$('pane').clientWidth+1)r.push('pane ngang');if(document.querySelector('.foot2').getBoundingClientRect().bottom>innerHeight+1)r.push('chan tran');return r.join('; ')";
        static async Task Kt(Form w, string ten, string js, string can) { string r = (await JS(w, C0 + js)).Replace("\\u003C", "<"); Ok(ten, r == can, r == can ? null : r + " (can " + can + ")"); }
        static async Task<CanThu> MoCan(Form run, string loai, string tab) { Stopwatch k = Stopwatch.StartNew(); CanThu w = new CanThu(); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Nap(CanThu.Ctx(loai), tab); w.Show(run); while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10); await Task.Delay(300); return w; }
        public static async void ChayCanChinh(Form run)
        {
            try
            {
                CanThu w = await MoCan(run, "sheet", "grid"); Ok("Can chinh len", w.PageReady, null);
                await Kt(w, "Mo dung the, 4 khung nhin", "return [P,N('#tb tr'),$('go').textContent,$('pick').textContent].join()", "\"grid,4,Căn trục 4 khung nhìn,Chọn khung nhìn trên bản vẽ\"");
                await Kt(w, "Ten co the HTML khong chay", "return N('#tb img')+N('#where b')+document.title", "\"0\"");
                Ok("The luoi truc khong dem doi tuong", w.Dem == 0, null);
                await Anh(w, "sang.png");
                await Kt(w, "Khoa 4 phia; go so le bi chan", "O('vt','800');const a=[$('vb').value,$('vr').value];O('vl','1.5');a.push($('go').disabled);O('vl','900');return a.concat($('go').disabled,$('vt').value).join()", "\"800,800,true,false,900\"");
                await JS(w, C0 + "K('[data-o=eq]');O('vl','-200');K('[data-y=b]');document.querySelector('[data-b=r]').dispatchEvent(new MouseEvent('click',{bubbles:true}));D(TR(1),'click')"); await Task.Delay(80);
                w.Im = true; await JS(w, "$('go').click()"); await Task.Delay(200); CropAlignJob j = w.Viec;
                Ok("Lenh ve C# dung tung so", j != null && !j.Pick && j.Panel == "grid" && string.Join(",", j.Ids.ToArray()) == "1,3,4" && j.Top == 900 && j.Bottom == 900 && j.Left == -200 && j.Right == 900 && j.STop && !j.SBottom && j.SLeft && !j.SRight && j.TwoD, j == null ? "khong co lenh" : string.Join(",", j.Ids.ToArray()) + " " + j.Left);
                w.Viec = null; int d0 = w.DocLai; await Kt(w, "Dang chay: khoa het nut", "$('go').click();$('pick').click();return [$('go').disabled,$('pick').disabled,$('ref').disabled,document.querySelector('[data-p=crop]').disabled].join()", "\"true,true,true,true\""); Ok("Khong gui lenh hai lan", w.Viec == null, null);
                w.Xong("Đã căn 3 trục\r\n- trong <i>2</i> khung nhìn", "ok"); await Task.Delay(200); await Kt(w, "Xong: mo khoa, chu 1 dong, khong chay HTML", "return [$('go').disabled,document.body.classList.contains('busy'),N('#st i'),$('st').textContent].join('|')", "\"false|false|0|Đã căn 3 trục - trong <i>2</i> khung nhìn\"");
                w.Im = false; w.TraLoi = "nem"; await JS(w, "$('pick').click()"); await Task.Delay(200); Ok("Nut chon gui Pick", w.Viec != null && w.Viec.Pick, null); await Kt(w, "Loi nem ra: bao do, khong ket", "return [$('go').disabled,N('#st .er'),$('st').textContent].join('|')", "\"false|1|Chưa làm được: hỏng <b>giữa chừng</b>\""); w.TraLoi = "ok";
                await JS(w, C0 + "TAB('crop')"); await Task.Delay(200); Ok("Mo the Crop moi dem, 1 lan, du 4", w.Dem == 1 && w.DemId.Count == 4 && w.DemLink, null);
                await Kt(w, "Dem duoc thi ghi so, khong dem duoc thi bo trong", "return TR(0).querySelector('small').textContent+'|'+TR(3).querySelector('small').textContent", "\"Mặt bằng, 1:50, 41 đối tượng|Mặt cắt, 1:50\"");
                await JS(w, C0 + "K('[data-o=link]');K('[data-o=sec]');K('[data-q=\"300\"]')"); await Task.Delay(200); Ok("Doi loc link thi dem lai", w.Dem == 2 && !w.DemLink, null);
                await JS(w, "$('go').click()"); await Task.Delay(200); j = w.Viec; Ok("Lenh Crop dung", j.Panel == "crop" && j.Pad == 300 && !j.Link && j.Mep && j.Inside && j.Visible && j.Section && j.Ids.Count == 3, null);
                Ok("Khong cat chu (Crop)", await JS(w, CAT2) == "\"\"", null);
                await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await JS(w, C0 + "TAB('level')"); await Task.Delay(300); await Anh(w, "toi.png");
                await Kt(w, "Level chi co mat cat", "return [N('#tb tr'),$('vl').value,$('vr').value,S().s.l,S().s.r].join()", "\"2,500,1500,0,1\"");
                CropAlignContext c = CanThu.Ctx("sheet"); w.Nap(c, null); await Task.Delay(200); await Kt(w, "Doc lai cung khung nhin: giu the va dau tich", "return P+','+ctx.views.map(v=>+v.c).join('')", "\"level,1011\"");
                c = CanThu.Ctx("sheet"); c.Keep = false; c.Views[3].Checked = c.Views[0].Checked = false; w.Nap(c, null); await Task.Delay(200); await Kt(w, "Chon khung nhin trong Revit: tich theo", "return ctx.views.map(v=>+v.c).join('')", "\"0110\"");
                w.Nap(CanThu.Ctx("cat"), null); await Task.Delay(200); await Kt(w, "Mat cat, dang chon 2 level", "return $('pick').textContent", "\"Căn 2 level đang chọn\""); await JS(w, "$('pick').click()"); await Task.Delay(200); Ok("Gui kem co level dang chon", w.Viec.Pick && w.Viec.Pre && w.Viec.Panel == "level", null);
                w.Nap(CanThu.Ctx("3d"), null); await Task.Delay(200); await Kt(w, "View 3D: Level va truc bao ro, khoa nut", "const a=[$('go').disabled,$('pick').disabled,N('.nil')];TAB('grid');return a.concat(N('.nil')).join()", "\"true,true,1,1\"");
                d0 = w.DocLai; await JS(w, "$('ref').click()"); await Task.Delay(200); Ok("Lam moi", w.DocLai > d0, null); await Kt(w, "Lam moi ra 4 khung nhin", "return N('#tb tr')", "4");
                await JS(w, C0 + "TAB('grid');D(TR(0),'click')"); await Task.Delay(60); await JS(w, "D(TR(2),'click',{shiftKey:true})"); await Task.Delay(60); await Kt(w, "Shift bo tich ca dai", "return ctx.views.map(v=>+v.c).join('')", "\"0001\"");
                await Kt(w, "Ctrl+A tich het", "$('sc').focus();$('sc').dispatchEvent(new KeyboardEvent('keydown',{key:'a',ctrlKey:true,bubbles:true}));return $('cnt').textContent", "\"4 / 4\"");
                string ct = await JS(w, CAT2); w.ClientSize = new System.Drawing.Size(760, 480); await Task.Delay(300); foreach (string p in new string[] { "crop", "grid", "level" }) { await JS(w, C0 + "TAB('" + p + "')"); ct += await JS(w, CAT2); } Ok("Khong cat chu 940 va 760", ct.Replace("\"", "") == "", ct);
                w.ClientSize = new System.Drawing.Size(940, 660); await JS(w, "document.querySelector('[data-d=\"0\"]').click()"); await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null);
                w = await MoCan(run, "sheet", "grid"); await Kt(w, "Mo lai nho so va ky hieu, tru Section Box", "return [$('vt').value,$('vl').value,G.s.b,G.s.r,G.eq,C.pad,C.link,C.sec].join()", "\"900,-200,0,0,0,300,0,0\"");
                w.Im = true; await JS(w, "$('go').click()"); await Task.Delay(100); await Esc(w); Ok("ESC khi dang chay van dong", w.IsDisposed, null); w.Xong("muon", "ok");
                Ok("Cau bao", CropAlignWebForm.Summary("grid", 17, 4, "x\n- Trong 3 View: A") == "Đã căn 17 trục trong 3 khung nhìn, 1 khung nhìn không có trục căn được" && CropAlignWebForm.Summary("level", 5, 1, "") == "Đã căn 5 level trong 1 khung nhìn" && CropAlignWebForm.Summary("level", 0, 1, "") == "Không có level nào căn được", null);
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
