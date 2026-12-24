// Kiểm tra Tổng Hợp Family 3D ngoài Revit: trang thật + FamilyWebForm thật, phần đụng Revit thay bằng dữ liệu giả.
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Threading.Tasks; using System.Windows.Forms;
using Autodesk.Revit.DB; using HDTool; using Form = System.Windows.Forms.Form;
class FamThu : FamilyWebForm
{
    public List<string> Viec = new List<string>(); public string Clip; public int So = 60; public bool Im;
    public FamThu() : base(null) { }
    static float[] Hop(float w, float d, float h) { float[][] p = new float[8][]; for (int i = 0; i < 8; i++) p[i] = new float[] { (i & 1) * w, (i >> 1 & 1) * d, (i >> 2) * h }; int[] f = { 0,1,3, 0,3,2, 4,6,7, 4,7,5, 0,4,5, 0,5,1, 2,3,7, 2,7,6, 0,2,6, 0,6,4, 1,5,7, 1,7,3 }; float[] r = new float[f.Length * 3]; for (int i = 0; i < f.Length; i++) Array.Copy(p[f[i]], 0, r, i * 3, 3); return r; }
    public List<FamilyGroupItem> Ds(bool doi)
    {
        List<FamilyGroupItem> l = new List<FamilyGroupItem>(); string[] cat = { "", "Air Terminals", "Duct Fittings", "Pipe Accessories", "Pipe Fittings", "Mechanical Equipment", "Lighting Fixtures", "Plumbing Fixtures", "Doors", "Structural Columns", "Generic Models" };
        for (int i = 0; i < So; i++)
        {
            int g = 1 + i % 10; string n = i == 0 ? "<img src=x onerror=\"document.title='HONG'\"> \"A\"" : "HD_Family " + i, c = g == 10 && i % 20 == 9 ? "Specialty Equipment" : cat[g]; if (doi && i == 1) { g = 5; c = cat[5]; }
            FamilyGroupItem f = new FamilyGroupItem(n, c, BuiltInCategory.INVALID, (FamilyCategoryGroup)g, new ElementId((long)(5000 + i)));
            for (int k = 0; k <= i % 4; k++) f.Types.Add(new FamilyTypeItem(new ElementId((long)(9000 + i * 10 + k)), "Loại " + (k + 1) + " DN" + (50 + i), n, c, BuiltInCategory.INVALID, (FamilyCategoryGroup)g, true, 0, null));
            l.Add(f);
        }
        return l;
    }
    protected override void Load(string select, string msg, bool any) { Viec.Add("load"); if (!Im) SendFamilies(Ds(false), select, msg, false, true); }
    protected override void Shape(string fam, string id)
    {
        Viec.Add("type " + id); if (Im) return; long n = long.Parse(id); Bitmap b = null; if (n / 10 % 10 == 3) { b = new Bitmap(300, 120); using (Graphics g = Graphics.FromImage(b)) g.Clear(System.Drawing.Color.Teal); }
        SendShape(id, b == null ? Hop(2, 1, 1 + n % 10) : null, null, b, new List<object> { new object[] { "Chiều cao", (300 * (1 + n % 10)) + " mm" }, new object[] { "Hãng <b>", "A & B" } }, b != null ? "Tag / ký hiệu chú thích không đổi Category được." : null, null);
    }
    protected override void Cats() { Viec.Add("cats"); SendCats(new List<FamilyCategoryChoice> { new FamilyCategoryChoice(BuiltInCategory.OST_DuctFitting, "Duct Fittings"), new FamilyCategoryChoice(BuiltInCategory.OST_MechanicalEquipment, "Mechanical Equipment") }); }
    protected override void Place(string id, string name, bool hide) { Viec.Add("dat " + id + " " + hide); if (!Im) Say("Đã xong lần đặt " + name + ".", false); }
    protected override void Change(List<string> ids, int to) { Viec.Add("doi " + string.Join(",", ids.ToArray()) + " " + to); if (ids.Count > 1) Say("Chưa đổi được 2 family.", true); else SendFamilies(Ds(true), "HD_Family 1", "Đã đổi", false, true); }
    protected override void ToClipboard(string s) { Clip = s; }
    public bool Co(string s) { return Viec.Contains(s); }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        const string F0 = "const Q=s=>document.querySelector(s),R=i=>Q('#tb tr[data-i=\"'+i+'\"]'),KEY=(k,o)=>$('sc').dispatchEvent(new KeyboardEvent('keydown',Object.assign({key:k,bubbles:true,cancelable:true},o))),MD=(i,o)=>{R(i).children[0].dispatchEvent(new MouseEvent('mousedown',Object.assign({bubbles:true,cancelable:true},o)));dispatchEvent(new MouseEvent('mouseup'))},TIM=s=>{$('q').value=s;$('q').dispatchEvent(new Event('input'))};";
        public const string FCAT = "const r=[];for(const x of document.querySelectorAll('button,label,.crumb,h3,h4,small,p,.st div,th,summary,.cut'))if(x.offsetParent&&x.scrollWidth>x.clientWidth+1&&getComputedStyle(x).display!='inline')r.push(x.innerText.slice(0,30));if(document.body.scrollWidth>innerWidth)r.push('ngang');for(const x of document.querySelectorAll('.foot2 .btn,.bar .btn,.topbar .wc')){const b=x.getBoundingClientRect();if(b.right>innerWidth+1||b.bottom>innerHeight+1)r.push('lot '+x.innerText)}return r.join(';')";
        public static async Task<T> Len<T>(Form run, T w) where T : HDToolWebForm { System.Diagnostics.Stopwatch k = System.Diagnostics.Stopwatch.StartNew(); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Show(run); while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10); await Task.Delay(350); return w; }
        static async Task Fk(Form w, string ten, string js, string can) { string r = (await JS(w, F0 + js)).Replace("\\u003C", "<"); Ok(ten, r == can, r == can ? null : r + " (can " + can + ")"); }
        static async Task Fl(Form w, string js) { await JS(w, F0 + js); await Task.Delay(220); }
        public static async Task CatChu(Form w, params Size[] c) { string s = ""; foreach (Size z in c) { w.ClientSize = z; await Task.Delay(300); string r = (await JS(w, FCAT)).Trim('"'); if (r != "") s += z.Width + ": " + r + " "; } Ok("Khong cat chu", s == "", s); }
        public static async void ChayFamily(Form run)
        {
            try
            {
                FamThu w = await Len(run, new FamThu()); Ok("Trang len", w.PageReady, null);
                await Fk(w, "60 family, 10 chuyen nganh, dong dau duoc chon", "return [F.length,rows.length,N('#side button'),cur,$('cnt').textContent,document.title,N('#tb img')].join()", "\"60,60,11,0,60 family,,0\"");
                await Fk(w, "Hinh 3D ve that: 12 tam giac, 12 canh, co diem anh", "const s=V.stat();return [s.t,s.e,s.px>3000,$('vm').textContent].join()", "\"12,12,true,\"");
                await Fk(w, "Thong so type, chu HTML khong chay", "return $('pr').innerText.replace(/\\s+/g,' ').trim()+N('#pr b')", "\"Chiều cao 300 mm Hãng <b> A & B0\"");
                await Anh(w, "family.png");
                await Fl(w, "MD(3)"); await Fk(w, "Chon family 2D: hien anh, khoa doi Category", "return [V.empty,$('im').hidden,$('im').src.slice(0,14),$('chg').disabled,$('vs').hidden].join()", "\"true,false,data:image/png,true,true\"");
                await Fl(w, "TIM('hd_family dn57')"); await Fk(w, "Tim theo ten, bo dau", "return rows.map(r=>r.n).join()", "\"HD_Family 7\"");
                await Fl(w, "TIM('dn55')"); await Fk(w, "Tim DN55 ra dung 1 family, chon san type", "return [rows.length,rows[0].n,typ(rows[0])[1],N('#tb small'),$('tl').querySelector('.on').textContent].join()", "\"1,HD_Family 5,Loại 1 DN55,1,Loại 1 DN55\"");
                await Fl(w, "TIM('khong co gi')"); await Fk(w, "Khong co ket qua: bao ro, khoa Dat", "return [$('em').hidden,$('em').textContent,$('place').disabled].join()", "\"false,Không có family nào khớp phần đang tìm.,true\"");
                await Fl(w, "TIM('');MD(2);MD(5,{shiftKey:true});MD(8,{ctrlKey:true})"); await Fk(w, "Shift, Ctrl chon nhieu", "return sel.size+$('tot').textContent.slice(0,18)", "\"5Đang chọn 5 family\"");
                await Fl(w, "KEY('c',{ctrlKey:true})"); Ok("Ctrl + C chep 5 dong", w.Clip != null && w.Clip.Split('\n').Length == 5, w.Clip); await Fl(w, "KEY('a',{ctrlKey:true})"); await Fk(w, "Ctrl + A", "return sel.size", "60");
                await Fl(w, "KEY('Home');KEY('ArrowDown')"); await Fl(w, "$('tl').children[0].click();KEY('Enter')"); Ok("Enter dat dung Type", w.Viec.Exists(x => x.StartsWith("dat 9")), string.Join(";", w.Viec.ToArray())); await Fk(w, "Dat xong mo khoa, co loi bao", "return [placing,$('st').textContent.startsWith('Đã xong lần đặt')].join()", "\"false,true\"");
                await Fl(w, "MD(7)"); await Fl(w, "$('tl').children[2].click()"); await Fk(w, "Doi Type: hinh va thong so doi theo", "return [$('pr').innerText.includes('900 mm'),V.stat().t,typ(one())[1].startsWith('Loại 3')].join()", "\"true,12,true\"");
                w.Viec.Clear(); await Fl(w, "R(cur).children[0].dispatchEvent(new MouseEvent('dblclick',{bubbles:true}))"); Ok("Bam dup dat Type vua chon", w.Viec.Count == 1 && w.Viec[0].EndsWith("2 False"), string.Join(";", w.Viec.ToArray()));
                w.Im = true; w.Viec.Clear(); await Fl(w, "$('hid').click();place();place();$('load').click()"); Ok("Dang dat thi khong nhan lenh chong", w.Viec.Count == 1 && w.Viec[0].EndsWith("True"), string.Join(";", w.Viec.ToArray())); w.Im = false; await JS(w, "placing=false;info()");
                await Fl(w, "MD(rows.findIndex(r=>r.n=='HD_Family 1')<20?rows.findIndex(r=>r.n=='HD_Family 1'):0)"); await Fl(w, "$('sc').scrollTop=0;body(true);const i=rows.findIndex(r=>r.n=='HD_Family 1');go(i);seen(i);paint()"); await Fl(w, "$('chg').click()");
                await Fk(w, "Doi Category: dang o Category cu thi khoa nut Doi", "return [$('cb').hidden,$('nc').selectedOptions[0].text,$('go').disabled].join()", "\"false,Duct Fittings,true\"");
                await Fl(w, "$('nc').selectedIndex=1;cw();$('go').click()"); Ok("Hoi truoc khi doi", !w.Viec.Exists(x => x.StartsWith("doi")), null); await Fl(w, "Q('.ask .btn.pri').click()"); Ok("Doi dung family", w.Co("doi 5001 " + (int)BuiltInCategory.OST_MechanicalEquipment), string.Join(";", w.Viec.ToArray()));
                await Fk(w, "Doi xong: van dung o family do, Category moi", "return [one().n,$('fc').textContent,busy,$('st').textContent].join()", "\"HD_Family 1,Mechanical Equipment,false,Đã đổi\"");
                await Fl(w, "$('side').querySelector('[data-g=\"10\"]').click()"); await Fk(w, "Loc chuyen nganh, mo ra tung Category", "return [rows.length,N('#side .sub')].join()", "\"6,2\""); await Fl(w, "Q('#side .sub').click()"); await Fk(w, "Loc tung Category", "return rows.length", "3");
                await Fl(w, "KEY('a',{ctrlKey:true});Q('#menu [data-m=cat]').click()"); await Fl(w, "$('go').click()"); await Fl(w, "Q('.ask .btn.pri').click()"); await Fk(w, "Doi nhieu hong: bao do, khong ket", "return [$('st').className,busy].join()", "\"er,false\"");
                await Fl(w, "Q('#side button').click();V.look('top')"); await Fk(w, "Nhin tu tren van co hinh", "return V.stat().px>2000", "true");
                w.So = 5000; System.Diagnostics.Stopwatch s = System.Diagnostics.Stopwatch.StartNew(); await JS(w, "$('load').click()"); while (await JS(w, "return F.length") != "5000" && s.ElapsedMilliseconds < 9000) await Task.Delay(20); Ok("5.000 family", s.ElapsedMilliseconds < 2500, s.ElapsedMilliseconds + " ms"); await Fk(w, "Chi ve dong dang thay", "return N('#tb tr')<60", "true");
                await CatChu(w, new Size(1240, 800), new Size(900, 600)); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(250); await Anh(w, "family_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()");
                await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null);
                w = await Len(run, new FamThu()); await Fk(w, "Nho an cua so khi dat", "return $('hid').checked", "true"); await Esc(w); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
