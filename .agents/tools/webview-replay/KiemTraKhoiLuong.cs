// Kiểm tra Khối Lượng (ống nước, ống gió) ngoài Revit: trang thật + QuantityWebForm thật; các chỗ đụng Revit, hộp Lưu, Clipboard thay bằng dữ liệu giả.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool;
class KlThu : QuantityWebForm
{
    public List<string> Viec = new List<string>(); public string Clip, File; public QuantityPlace Dat; public int So = 40, Rong; public bool Im, Nem; public List<string> CotCu = new List<string>(); public bool RoiRac = true, Xong; int sc, sm;
    public KlThu(bool duct) : base(duct, null) { }
    static List<object> Sh() { List<object> l = new List<object>(); foreach (string s in new string[] { "101", "102" }) { Dictionary<string, object> d = new Dictionary<string, object>(); d["id"] = s; d["no"] = "M-" + s; d["n"] = "MẶT BẰNG <i>" + s; l.Add(d); } return l; }
    public List<QuantityRow> Dong()
    {
        List<QuantityRow> l = new List<QuantityRow>();
        for (int i = 0; i < So; i++)
        {
            QuantityRow r = new QuantityRow(); r.Id = "e" + (1000 + i); bool p = i % 2 == 0; r.Count = r.Elems = 1 + i % 5; r.Level = "Tầng " + (5 + i % 2); r.System = i % 3 == 0 ? "Thoát Nước Mưa" : "Cấp Nước"; r.Size = "Ø" + (60 + i % 3 * 25);
            if (Duct) { r.Kind = p ? "Ống Gió Thẳng" : i % 4 == 1 ? "Phụ Kiện Ống Gió" : "Miệng Gió"; r.Name = p ? "Ống Gió Thẳng Chữ Nhật" : "Cút 90°"; r.Unit = p ? "đoạn" : "cái"; r.M2 = 1.255; r.Length = r.Total = p ? 2.5 * r.Count : 0; }
            else { r.Kind = p ? "Đường Ống" : i % 4 == 1 ? "Phụ Kiện Ống" : "Phụ Kiện Van"; r.Name = p ? "Ống uPVC D60" : "Co 90°"; r.Type = "Standard"; r.Area = i % 3 == 0 ? "TM-DL8" : "-"; r.Pn = "PN10"; r.Length = p ? 2.5 : 0; r.Total = r.Length * r.Count; }
            r.P["Zone"] = i % 4 == 0 ? "" : "Z" + i % 4; if (i == 1) r.Mixed.Add("Zone");
            l.Add(r);
        }
        if (So > 0) { l[0].Name = "<img src=x onerror=\"document.title='HONG'\"> \"A & B\""; l[0].Size = "a\tb\nc"; }
        return l;
    }
    protected override List<string> OldColumns() { return CotCu; }
    protected override bool OldDiscrete() { return RoiRac; }
    protected override void Begin() { SendConfig(Sh(), "102"); sm = 1; SendRows(Dong(), 0, 1, 0, Sh(), "102", "Tầng 5: đủ"); }
    protected override void Reopen() { }
    protected override void Read(int scope, int sum, bool quiet) { Viec.Add("doc " + scope + sum); if (Nem) { Nem = false; Say("Chưa làm được: hỏng", true); return; } if (Im) return; sc = scope; sm = sum; SendRows(scope == 1 ? new List<QuantityRow>() : Dong(), scope, sum, 0, Sh(), null, "đọc lại"); }
    protected override void Pick(bool add) { Viec.Add("quet " + add); SendRows(Dong(), 1, sm, 77, Sh(), null, "đã quét"); }
    protected override void Light(string act, List<string> rows) { Viec.Add(act + " " + (rows == null ? 0 : rows.Count)); Say("sáng", false); }
    protected override void Inspect() { Viec.Add("soi"); Say("✔ Đã soi\r\n3 đối tượng", false); }
    protected override void Edit(List<string> rows, string key, string value) { Viec.Add("ghi " + rows.Count + " " + key + "=" + value); if (value == "sai") { SendRows(Dong(), sc, sm, 0, null, null, ""); Say("Chưa ghi được.", true); } else Say("Đã ghi", false); }
    protected override void Params() { Viec.Add("params"); Post(new Dictionary<string, object> { { "t", "params" }, { "all", new string[] { "Comments", "Mark", "Zone" } }, { "sch", Duct ? null : new Dictionary<string, object> { { "n", "KL <b>" }, { "f", new string[] { "Mark" } } } } }); }
    protected override void AddColumns(List<string> keys, List<string> off, string msg) { Viec.Add("them " + string.Join(",", keys.ToArray())); SendColumns(keys, off, msg, delegate(string k) { foreach (QuantityRow r in Rows()) { r.P[k] = "v" + r.Id; if (r.Id == "e1002") r.Mixed.Add(k); } }); }
    List<QuantityRow> Rows() { List<QuantityRow> l = new List<QuantityRow>(); List<string> i = new List<string>(); for (int k = 0; k < So; k++) i.Add("e" + (1000 + k)); return Table(i, new List<string>(), "").Rows; }
    protected override void MatchSchedule() { List<string> k = KeysOf(new List<string> { "HD_Tên Phụ Kiện", "Size", "Count", "Mark" }); Viec.Add("sch " + string.Join(",", k.ToArray())); SendColumns(k, new List<string> { "k", "l", "t", "ar", "pn", "lv" }, "theo Schedule", delegate(string x) { }); }
    protected override void WriteNames() { Viec.Add("uni"); Say("ok", false); }
    protected override void Place(QuantityPlace p) { Dat = p; Say("Đã đặt", false); }
    protected override void Finish() { Xong = true; }
    protected override string AskPath(string name) { return File; }
    protected override void OpenFile(string path) { Viec.Add("mo"); }
    protected override void ToClipboard(string s) { Clip = s; }
    public bool Co(string s) { return Viec.Contains(s); }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        const string K0 = "const Q=s=>document.querySelector(s),R=i=>Q('#tb tr[data-i=\"'+i+'\"]'),KEY=(k,o)=>$('sc').dispatchEvent(new KeyboardEvent('keydown',Object.assign({key:k,bubbles:true,cancelable:true},o))),MD=(i,o)=>{R(i).children[1].dispatchEvent(new MouseEvent('mousedown',Object.assign({bubbles:true,cancelable:true},o)));dispatchEvent(new MouseEvent('mouseup'))};";
        const string KCAT = "const r=[];for(const x of document.querySelectorAll('button,label,.crumb,.mm,h3,h4,small,p,#tot span,#st'))if(x.offsetParent&&!x.closest('#tbl')&&x.scrollWidth>x.clientWidth+1&&getComputedStyle(x).display!='inline')r.push(x.innerText.slice(0,30));if(document.body.scrollWidth>innerWidth)r.push('ngang');return r.join('|')";
        static async Task Kk(Form w, string ten, string js, string can) { string r = (await JS(w, K0 + js)).Replace("\\u003C", "<"); Ok(ten, r == can, r == can ? null : r + " (can " + can + ")"); }
        static async Task<KlThu> MoKl(Form run, bool duct, Action<KlThu> f) { Stopwatch k = Stopwatch.StartNew(); KlThu w = new KlThu(duct); if (f != null) f(w); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Show(run); while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10); await Task.Delay(300); return w; }
        static async Task Lam(Form w, string js) { await JS(w, K0 + js); await Task.Delay(200); }
        public static async void ChayKhoiLuong(Form run)
        {
            try
            {
                KlThu w = await MoKl(run, false, delegate(KlThu x) { x.CotCu.Add("Zone"); }); Ok("Ong nuoc len", w.PageReady, null);
                await Kk(w, "40 dong, 10 cot va STT, mang cot cu Zone sang", "return [all.length,N('#hd th'),Q('.crumb').innerText.includes('Thống Kê Ống Nước'),cols.map(c=>c.k).join(' ')].join()", "\"40,11,true,n k s q l t ar pn lv sy src Zone\"");
                await Kk(w, "Ten co the HTML khong chay", "return N('#tb img')+N('#tree img')+document.title", "\"0Thống Kê Ống Nước\"");
                await Kk(w, "Tong met dung tong tung dong, khong lay dai mot doan", "return $('tot').textContent.trim()", "\"150,00 m ống 60 đoạn 60 phụ kiện, van 40 dòng\"");
                await Kk(w, "Gia tri khac nhau hien Nhieu gia tri", "return R(1).lastElementChild.textContent+R(1).lastElementChild.className", "\"Nhiều giá trị e mix\"");
                await Anh(w, "nuoc.png");
                await Lam(w, "MD(2);MD(5,{shiftKey:true})"); Ok("Shift chon dai 4 dong, sang tren ban ve", w.Co("sel 4"), string.Join(";", w.Viec.ToArray()));
                await Lam(w, "MD(9,{ctrlKey:true});KEY('c',{ctrlKey:true})"); string[] cl = (w.Clip ?? "").Split('\n');
                Ok("Ctrl + C chep 5 dong co tieu de", cl.Length == 7 && cl[0].StartsWith("STT\tTên phụ kiện / đường ống\tPhân loại\tSize\tSố lượng\tChiều dài (m)\tType") && cl[1].Split('\t').Length == 11, w.Clip == null ? "khong co" : cl[0] + "/" + cl[1]);
                await Lam(w, "KEY('a',{ctrlKey:true});$('copy').click()"); cl = w.Clip.Split('\n'); Ok("Chep ca bang: 40 dong, o co tab va xuong dong khong lam lech cot", cl.Length == 42 && cl[1].Split('\t').Length == 11 && !cl[1].Contains("a\tb"), cl.Length + " dong");
                await Lam(w, "const c=R(3).querySelector('td[data-k=ar]');c.dispatchEvent(new MouseEvent('dblclick',{bubbles:true}));const x=Q('.ed');x.value='KV <b>1';x.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}))");
                Ok("Sua o ghi dung dong, dung cot", w.Co("ghi 1 ar=KV <b>1"), string.Join(";", w.Viec.ToArray()));
                await Lam(w, "MD(1);MD(3,{shiftKey:true})"); await Lam(w, "draw('set');$('sk').value='Zone';$('sv').value='sai';$('sgo').click()"); Ok("Gan ca vung", w.Co("ghi 3 Zone=sai"), null);
                await Kk(w, "Ghi hong: bao do, bang ve dung gia tri Revit, trang khong ket", "return [$('st').className,all[2].p.Zone,busy,sel.size].join()", "\"er,Z2,false,3\"");
                await Lam(w, "$('dx').click();draw('col')"); await Kk(w, "Ngan Cot: tham so Schedule va tat ca", "src='all';parList();return $('schn').textContent+N('#schn b')+'|'+$('pl').innerText.trim().replace(/\\s+/g,' ')", "\"Đang có: KL <b>0|Comments Mark\"");
                await Lam(w, "Q('#pl button').click()"); await Kk(w, "Them cot Comments co gia tri, khac nhau thi danh dau", "return [val(all[5],cols[cols.length-1]),(all[2].mx||[]).includes('Comments'),cols.length].join()", "\"ve1005,true,13\"");
                await Lam(w, "$('msch').click()"); Ok("Cot theo Schedule doi dung khoa", w.Co("sch n,s,q,Mark"), string.Join(";", w.Viec.ToArray())); await Kk(w, "An cot khong co trong Schedule", "return vis().map(c=>c.k).join(' ')", "\"n s q Zone Comments Mark\"");
                await Lam(w, "Q('[data-k=\"Mark\"] .d').click();$('uni').click()"); await Kk(w, "Ghi ten gop co hoi truoc", "return !!document.querySelector('dialog[open],.ask,.dlg,.modal,[role=dialog],[role=alertdialog]')", "true"); Ok("Chua dong y thi chua ghi", !w.Co("uni"), null);
                await Lam(w, "[...document.querySelectorAll('button')].find(b=>b.textContent=='Ghi vào Revit').click()"); Ok("Dong y thi ghi", w.Co("uni"), null);
                await Lam(w, "draw('place')"); await Kk(w, "Dat vao Sheet: chon san Sheet dang mo, ten theo he thong va tang", "return [pl.sh,$('pn').value,$('pgo').disabled].join()", "\"102,KL ONG & PK CẤP NƯỚC TM-DL8 TẦNG 5,false\"");
                await Kk(w, "Schedule nhieu loai bi chan", "Q('[name=f][value=sch]').click();const a=[$('pgo').disabled,$('wp').hidden];off=new Set(['Đường Ống','Phụ Kiện Van']);kindDone();return a.concat($('pgo').disabled).join()", "\"true,true,false\"");
                await Lam(w, "off.clear();kindDone();Q('[name=f][value=grid]').click();$('pn').value='Bảng: <KL>\\nT5';$('pn').dispatchEvent(new Event('input'));$('q').value='ong upvc';filter();plNote();$('pgo').click()");
                Ok("Dat bang dung dong dang loc, ten sach", w.Dat != null && w.Dat.Name == "Bảng KL T5" && w.Dat.Where == "corner" && w.Dat.Sheet == "102" && w.Dat.Table.Rows.Count == 19 && w.Dat.Table.Cols.Count == 5 && w.Dat.Table.Total.Contains("59 đoạn") , w.Dat == null ? "khong" : w.Dat.Name + "," + w.Dat.Table.Rows.Count + "," + w.Dat.Table.Cols.Count + "," + w.Dat.Table.Total);
                w.File = Path.Combine(outDir, "kl.xls"); await Lam(w, "$('q').value='';filter();$('xls').click()"); System.Xml.XmlDocument xd = new System.Xml.XmlDocument(); xd.Load(w.File); System.Xml.XmlNamespaceManager ns = new System.Xml.XmlNamespaceManager(xd.NameTable); ns.AddNamespace("s", "urn:schemas-microsoft-com:office:spreadsheet");
                Ok("File Excel dung cau truc, 40 dong, so la so", xd.SelectNodes("//s:Row", ns).Count == 43 && xd.SelectNodes("//s:Row[3]/s:Cell[s:Data/@s:Type='Number']", ns).Count == 2 && w.Co("mo"), xd.SelectNodes("//s:Row", ns).Count.ToString());
                w.File = Path.Combine(outDir, "kl.csv"); await Lam(w, "$('xls').click()"); Ok("File CSV", File.ReadAllLines(w.File).Length == 41 && File.ReadAllText(w.File).Contains("\"<img src=x onerror=\"\"document"), null);
                w.File = null; w.Viec.Clear(); await Lam(w, "$('xls').click()"); await Kk(w, "Huy hop Luu: khong ket", "return busy", "false");
                await Lam(w, "$('dx').click();$('sum').children[1].click()"); Ok("Doi Tung doan", w.Co("doc 00"), null);
                await Lam(w, "$('scope').children[1].click()"); await Kk(w, "Vung da quet chua co gi: huong dan, khoa nut", "return [$('em').hidden,$('xls').disabled].join()", "\"false,true\""); await Lam(w, "Q('#em [data-x=pick]').click()"); await Kk(w, "Quet vung", "return $('scope').children[1].textContent", "\"Vùng đã quét (77)\"");
                await Lam(w, "$('pick2').click()"); await Lam(w, "MD(0);$('zoom').click()"); await Lam(w, "$('iso').click();$('uniso').click();$('lit').click();$('unlit').click();$('soi').click()"); Ok("Nut tren ban ve", w.Co("quet True") && w.Co("zoom 1") && w.Co("iso 1") && w.Co("uniso 0") && w.Co("lit 40") && w.Co("unlit 0") && w.Co("soi"), string.Join(";", w.Viec.ToArray()));
                await Kk(w, "Cau bao mot dong, bo dau tich", "return $('st').textContent", "\"Đã soi 3 đối tượng\"");
                w.Im = true; await Lam(w, "$('scan').click()"); int v0 = w.Viec.Count; await Lam(w, "$('scan').click();$('lit').click()"); Ok("Dang doc: khong nhan lenh chong", w.Viec.Count == v0, null); w.Im = false; await JS(w, "chrome.webview.postMessage({t:'edit',ids:['e1000'],k:'pn',v:'X'})"); await Task.Delay(150); Ok("Dang ban van khong bo mat o vua sua", w.Co("ghi 1 pn=X"), null);
                w.Nem = true; await Lam(w, "$('scan').click()"); await Kk(w, "Doc loi: bao do, mo khoa", "return [$('st').className,$('scan').disabled].join()", "\"er,false\"");
                w.So = 6000; Stopwatch s = Stopwatch.StartNew(); await JS(w, K0 + "$('scope').children[2].click()"); while (await JS(w, "return all.length") != "6000" && s.ElapsedMilliseconds < 9000) await Task.Delay(20); Ok("6.000 dong", s.ElapsedMilliseconds < 2500, s.ElapsedMilliseconds + " ms"); await Kk(w, "Chi ve dong dang thay", "return N('#tb tr')<80", "true"); w.So = 40; await Lam(w, "$('scan').click()");
                string cat = await JS(w, KCAT); w.ClientSize = new System.Drawing.Size(900, 600); await Task.Delay(300); cat += await JS(w, KCAT); foreach (string p in new string[] { "col", "place", "set" }) { await Lam(w, "draw('" + p + "')"); cat += await JS(w, KCAT); } Ok("Khong cat chu o 1240 va 900", cat.Replace("\"", "") == "", cat); await Anh(w, "nho.png");
                await Esc(w); Ok("ESC dong ngay, tra net ve cu", w.IsDisposed && w.Xong, null);
                w = await MoKl(run, false, null); await Kk(w, "Mo lai nho cot, cot tham so va gia tri", "return vis().map(c=>c.k).join(' ')+'|'+all[1].p.Zone", "\"n s q Zone Comments|Z1\""); await Esc(w);
                w = await MoKl(run, true, null); await Kk(w, "Ong gio: cot, loai, khong co Gop met", "return [cols.map(c=>c.k).join(' '),N('#kinds button'),$('sum').hidden,Q('.crumb').innerText.includes('Khối Lượng Ống Gió')].join()", "\"n s l q a sy th lv k,5,true,true\"");
                await Kk(w, "Ong gio: tong", "return $('tot').textContent.trim()", "\"50,20 m² tôn 150,00 m ống 60 đoạn 60 phụ kiện, van, miệng 40 dòng\"");
                await Lam(w, "draw('col')"); await Kk(w, "Ong gio khong co phan Schedule", "return !$('msch')&&!$('uni')&&N('#pl button')==3", "true"); await Lam(w, "draw('place');$('pgo').click()"); Ok("Ong gio dat bang ke khung", w.Dat != null && w.Dat.Format == "grid" && w.Dat.Table.Rows.Count == 40 && w.Dat.Table.Cols[3].Text(w.Dat.Table.Rows[1]) == "2 cái", w.Dat == null ? "khong" : w.Dat.Format + "," + w.Dat.Table.Rows.Count);
                await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(200); await Anh(w, "gio_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()"); await Esc(w); Ok("ESC", w.IsDisposed, null);
                Ok("Hai cua so nho rieng", File.Exists(Path.Combine(outDir, "mem", "Web_quantity_nuoc.txt")) && File.Exists(Path.Combine(outDir, "mem", "Web_quantity_gio.txt")), null);
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
