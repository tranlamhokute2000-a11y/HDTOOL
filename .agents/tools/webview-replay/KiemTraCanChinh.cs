// Kiểm tra Căn Chỉnh Khung Nhìn (WebView2) ngoài Revit: trang thật + CropAlignWebForm thật, bốn chỗ đụng Revit thay bằng dữ liệu giả.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool;
class CanThu : CropAlignWebForm
{
    public CropAlignJob Viec; public int DocLai, Dem; public string TraLoi = "ok"; public bool Im; public List<string> DemId; public bool DemLink; public SectionMarkJob Cat; public int DocCat; public string KieuCat = "";
    public CanThu() : base(null) { }
    public static CropAlignContext Ctx(string loai)
    {
        CropAlignContext c = new CropAlignContext(); c.Keep = true; c.ViewKey = c.Key = loai; c.Sheet = loai.StartsWith("sheet"); c.Name = loai == "3d" ? "3D ỐNG GIÓ" : "M-201 <b>TẦNG 2</b> & \"MẶT CẮT\"";
        if (loai == "3d") { c.Views.Add(V("9", "3D ỐNG GIÓ", "View 3D", null, null)); return c; }
        if (loai == "cat") { c.Pre = 2; c.Views.Add(V("3", "MẶT CẮT 1-1", "Mặt cắt", 7, 5)); return c; }
        c.Views.Add(V("1", "MẶT BẰNG <img src=x onerror=\"document.title='HONG'\">", "Mặt bằng", 14, null)); c.Views.Add(V("2", "MẶT BẰNG CHI TIẾT PHÒNG MÁY AHU TẦNG KỸ THUẬT", "Mặt bằng", 6, null)); c.Views.Add(V("3", "MẶT CẮT 1-1", "Mặt cắt", 7, 5)); c.Views.Add(V("4", "MẶT CẮT 2-2", "Mặt cắt", 4, 5));
        return c;
    }
    static CropAlignView V(string id, string n, string k, int? g, int? l) { CropAlignView v = new CropAlignView(); v.Plan = k == "Mặt bằng"; v.Id = id; v.Name = n; v.Kind = k; v.Scale = 50; v.Crop = true; v.Grid = g; v.Level = l; return v; }
    public void Nap(CropAlignContext c, string tab) { Show(c, tab); }
    protected override void Refresh(bool force) { DocLai++; if (force) { CropAlignContext c = Ctx("sheet"); Show(c, null); } }
    protected override void Count(List<string> ids, bool link, bool mep) { Dem++; DemId = ids; DemLink = link; Dictionary<string, object> n = new Dictionary<string, object>(); foreach (string i in ids) if (i != "4") n[i] = 41; PostCount(n); }
    protected override void Execute(CropAlignJob j) { Viec = j; if (Im) return; if (TraLoi == "nem") throw new Exception("hỏng <b>giữa chừng</b>"); Say("Đã căn 3 trục\r\n- trong <i>2</i> khung nhìn", TraLoi); }
    /// <summary>Mặt bằng mẫu 18 x 10,8 m, 5 mặt cắt: ngang, dọc, xiên (không giới hạn), gãy khúc, ngoài khung.</summary>
    public static SectionMarkPlan MatBang(string id)
    {
        SectionMarkPlan p = new SectionMarkPlan(); p.ViewId = id; p.W = 19800; p.H = 12600; p.Scale = 100; p.Level = 3600; double k = Math.Sqrt(0.5);
        p.Items.Add(new SectionMarkItem { Id = "11", Name = "MẶT CẮT A-A", Sheet = "KT-05", Detail = "1", Px = 9000, Py = 3400, Ux = 1, Vy = 1, A0 = -7000, A1 = 6000, Far = 3200 });
        p.Items.Add(new SectionMarkItem { Id = "12", Name = "Section <b>2</b>", Sheet = "KT-06", Detail = "3", Px = 9500, Py = 6000, Uy = -1, Vx = 1, A0 = -5000, A1 = 5200, Far = 4600 });
        p.Items.Add(new SectionMarkItem { Id = "13", Name = "MẶT CẮT PHÒNG MÁY AHU TẦNG KỸ THUẬT", Px = 5000, Py = 5000, Ux = k, Uy = k, Vx = -k, Vy = k, A0 = -3000, A1 = 4000, Far = -1, Lock = true });
        p.Items.Add(new SectionMarkItem { Id = "14", Name = "D-D", Px = 3000, Py = 3000, Ux = 1, Vy = -1, A0 = 0, A1 = 5000, Far = 3000, Split = true, Note = "Đường cắt gãy khúc, giữ nguyên" });
        p.Items.Add(new SectionMarkItem { Id = "15", Name = "E-E", Px = 3000, Py = 30000, Ux = 1, Vy = -1, A0 = 0, A1 = 5000, Far = 3000 });
        for (int i = 0; i < 4; i++) p.Grids.Add(new SectionMarkGrid { Name = "" + (i + 1), L = new double[] { 900 + i * 6000, -3000, 900 + i * 6000, 15000 } });
        for (int i = 0; i < 3; i++) p.Grids.Add(new SectionMarkGrid { Name = "Y." + (i + 1), L = new double[] { -2000, 900 + i * 5400, 22000, 900 + i * 5400 } });
        string[] o = { "wa 900 900 18900 1120 0 3900", "wa 900 11480 18900 11700 0 3900", "wa 900 900 1120 11700 0 3900", "wa 18680 900 18900 11700 0 3900", "wa 12800 1120 13000 6200 0 3900", "du 1800 7800 17700 8600 2900 3300", "du 5900 4200 6400 7800 2950 3250", "du 14700 4200 15200 7800 2950 3250", "du 10500 8600 11000 10800 2950 3250", "pi 1800 5200 12800 5350 2600 2750", "eq 15300 9400 17900 11000 0 1900" };
        foreach (string s in o) { string[] t = s.Split(' '); double[] n = new double[6]; for (int i = 0; i < 6; i++) n[i] = double.Parse(t[i + 1]); p.Objs.Add(new SectionMarkObj { Kind = t[0], Q = new double[] { n[0], n[1], n[2], n[1], n[2], n[3], n[0], n[3] }, Z0 = n[4] + 3600, Z1 = n[5] + 3600 }); }
        for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) { double x = 900 + i * 6000, y = 900 + j * 5400; p.Objs.Add(new SectionMarkObj { Kind = "cl", Q = new double[] { x - 250, y - 250, x + 250, y - 250, x + 250, y + 250, x - 250, y + 250 }, Z0 = 3600, Z1 = 7500 }); }
        return p;
    }
    protected override void Sections(string id)
    {
        DocCat++; SectionMarkPlan p = MatBang(id); if (KieuCat == "loi") { p = new SectionMarkPlan(); p.ViewId = id; p.Error = "Mặt bằng chưa bật khung Crop."; } else if (KieuCat == "trong") p.Items.Clear(); else if (KieuCat == "daVe") p.Items[0].Mine = new SectionMarkStyle { Dia = 12 };
        if (KieuCat != "treo") ShowSections(p);
    }
    protected override void ExecuteSection(SectionMarkJob j) { Cat = j; if (Im) return; if (j.Mode == "go") KieuCat = "daVe"; Sections(j.View); Say("Đã căn " + j.Ids.Count + " mặt cắt", "ok"); }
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
        const string CATM = "const r=[];for(const x of document.querySelectorAll('button,label,h4,.mm,.st,b,small,.tt,.mz'))if(x.offsetParent&&x.scrollWidth>x.clientWidth+1&&getComputedStyle(x).display!='inline')r.push((x.id||'')+x.innerText.slice(0,30));for(const x of[$('pane'),document.querySelector('aside')])if(x.scrollWidth>x.clientWidth+1)r.push(x.tagName+' ngang');if(document.querySelector('.foot2').getBoundingClientRect().bottom>innerHeight+1)r.push('chan tran');const v=$('mcv');if(v&&v.clientHeight){const b=v.viewBox.baseVal;if(v.clientHeight<120)r.push('hinh lun '+v.clientHeight);v.querySelectorAll('.pap,.nh rect').forEach(x=>{const c=x.getBBox();if(c.x<b.x||c.y<b.y||c.x+c.width>b.x+b.width||c.y+c.height>b.y+b.height)r.push('ra ngoai hinh')});if(/NaN|undefined/.test(v.innerHTML+$('mcs').innerHTML))r.push('NaN')}return[...new Set(r)].join('; ')";
        const string GO = "const G=(i,v)=>{const x=$(i);x.value=v;x.dispatchEvent(new Event('input',{bubbles:true}))};";
        static string So(double[] a) { if (a == null) return "null"; string[] s = new string[a.Length]; for (int i = 0; i < a.Length; i++) s[i] = (Math.Round(a[i], 1) + 0.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); return string.Join(",", s); }
        static async Task MatCat(Form run)
        {
            List<SectionMarkText> c9 = SectionMarkCalc.Lines("ten", "SS-9", "4", "HĐ/INX/CB-01", 8, "Arial", false), cs = SectionMarkCalc.Lines("so", "SS-9", "4", "HĐ/INX/CB-01", 8, "Arial", false), cl = SectionMarkCalc.Lines("ten", "MẶT CẮT PHÒNG MÁY AHU TẦNG KỸ THUẬT", "", "", 8, "Arial", false);
            Ok("MC: chu trong vong dung ten view, khong co so", c9.Count == 1 && c9[0].Text == "SS-9" && c9[0].Y < 0 && c9[0].Cap >= 1.5 && cs.Count == 2 && cs[0].Text == "4" && cs[1].Text == "HĐ/INX/CB-01" && cl[0].Text.StartsWith("MẶT CẮT") && cl[0].Text.EndsWith("…"), c9[0].Cap + " " + c9[0].K + " " + cl[0].Text);
            SectionMarkStyle s0 = new SectionMarkStyle { Dia = 7.5, Zone = "gach", Color = 0xC2410C, Text = "mot", Wide = true }; s0.E[2] = -200; SectionMarkStyle s1 = SectionMarkStyle.Unpack(s0.Pack()); Ok("MC: ghi / doc lai cach ve", s1.Pack() == s0.Pack() && s1.E[2] == -200 && s1.Color == 0xC2410C && SectionMarkStyle.Unpack("hỏng") == null, null);
            Ok("MC: net nho khong ngan duoi 0,8 mm", SectionMarkService.StubLen(1500, 100) == 15 && SectionMarkService.StubLen(30, 100) == 0.8 && SectionMarkService.StubLen(0, 100) == 0, null);
            CanThu w = await MoCan(run, "sheet", "section"); await Task.Delay(250); await Anh(w, "matcat.png"); await JS(w, "const l=MC.state().d.s;window.cu=l.map(s=>s.n);l.forEach((s,i)=>s.n='SS-'+(i+9));document.querySelector('[data-k=txt][data-v=ten]').click()"); await Task.Delay(150); await Anh(w, "matcat-ten.png"); await JS(w, "MC.state().d.s.forEach((s,i)=>s.n=cu[i]);document.querySelector('[data-k=txt][data-v=ten]').click()"); await Task.Delay(120);
            await Kt(w, "MC: 5 mat cat, 2 cai khong lam duoc", "return [P,N('#tb tr'),$('cnt').textContent,$('go').textContent,$('pick').textContent,$('pick').disabled,$('org').disabled,N('#tb img')+N('#tb b')].join()", "\"section,5,3 / 5,Căn 3 mặt cắt,Cập nhật lại,true,true,0\"");
            await Kt(w, "MC: chi mat bang vao danh sach", "return N('#mcw option')", "2");
            await Kt(w, "MC: tron, tam giac, chu trong vong", "return [N('#mcv .pap'),N('#mcv .fil'),N('#mcv .nh'),[...document.querySelectorAll('#mcv [data-s=\"0\"] text')].map(t=>t.textContent).join('/')].join()", "\"6,6,2,MẶT CẮT A-A/MẶT CẮT A-A/Nhìn sâu 3200\"");
            string lc = ""; foreach (string t in new string[] { "SS-9", "MẶT CẮT A-A", "MẶT CẮT PHÒNG MÁY AHU TẦNG KỸ THUẬT" }) foreach (string k in new string[] { "ten", "mot", "so" })
            {
                string c = "", j = await JS(w, "return MC.chu({n:'" + t + "',dn:'4',sh:'HĐ/INX/CB-01'},'" + k + "').map(l=>[l.t,(l.cap*8).toFixed(1),l.y,l.k.toFixed(1)].join(':')).join('|')");
                foreach (SectionMarkText l in SectionMarkCalc.Lines(k, t, "4", "HĐ/INX/CB-01", 8, "Arial", false)) c += (c == "" ? "" : "|") + l.Text + ":" + l.Cap.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ":" + l.Y.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + l.K.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                if (j.Trim('"') != c) lc += "JS " + j + " C# " + c + "; ";
            }
            Ok("MC: chu tren hinh = chu trong Revit", lc == "", lc);
            await JS(w, "document.querySelector('[data-k=txt][data-v=so]').click()"); await Task.Delay(120); await Kt(w, "MC: doi sang so / trang in", "return [...document.querySelectorAll('#mck .ch')].map(t=>t.textContent).join('/')", "\"1/KT-05\""); await JS(w, "document.querySelector('[data-k=txt][data-v=ten]').click()"); await Task.Delay(120);
            // Hai bản phép tính phải ra cùng số
            string lech = ""; SectionMarkPlan p = CanThu.MatBang("1"); double[][] es = { new double[] { 1500, 1500, 1500, 1500 }, new double[] { -800, 2200, 0, 300 } };
            foreach (SectionMarkItem i in p.Items) foreach (double[] e in es) foreach (double far in new double[] { 0, 300, 3200, 40000 }) foreach (bool wide in new bool[] { false, true }) foreach (double[] x in new double[][] { null, new double[] { 0, 0 }, new double[] { 700, -900 } })
            {
                SectionMarkLayout o = SectionMarkCalc.Make(p.W, p.H, i.Px, i.Py, i.Ux, i.Uy, i.Vx, i.Vy, i.A0, i.A1, far, e, 500, wide, x); string c = o.Error;
                if (c == null) { c = So(o.A) + "|" + So(o.B) + "|" + So(o.CA) + "|" + So(new double[] { o.StubA, o.StubB, o.Z0, o.Z1 }) + "|" + So(o.Far) + "|" + So(o.Side0) + "|" + So(o.Side1) + "|"; if (o.Zone != null) { foreach (double[] q in o.Zone) c += So(q) + " "; c += So(SectionMarkCalc.Label(p.W, p.H, i.Px, i.Py, i.Ux, i.Uy, i.Vx, i.Vy, o, far, 1800, 300, 150)); } }
                string j = await JS(w, string.Format(System.Globalization.CultureInfo.InvariantCulture, "const s={{px:{0},py:{1},ux:{2:R},uy:{3:R},vx:{4:R},vy:{5:R},a0:{6},a1:{7}}},f={8},o=MC.make(19800,12600,s,f,{{l:{9},r:{10},t:{11},b:{12}}},500,{13},{14}),S=a=>a?a.map(x=>{{const y=Math.round(x*10)/10;return y==0?0:y}}).join():'null';if(o.err)return o.err;return S(o.A)+'|'+S(o.B)+'|'+S(o.CA)+'|'+S([o.sa,o.sb,o.z0,o.z1])+'|'+S(o.far)+'|'+S(o.s0)+'|'+S(o.s1)+'|'+(o.zone?o.zone.map(q=>S(q)+' ').join('')+S(MC.label(19800,12600,s,o,f,1800,300,150)):'')", i.Px, i.Py, i.Ux, i.Uy, i.Vx, i.Vy, i.A0, i.A1, far, e[0], e[1], e[2], e[3], wide ? "true" : "false", x == null ? "null" : "[" + x[0] + "," + x[1] + "]"));
                if (!Gan(j.Trim('"'), c) && lech == "") lech = i.Name + " far " + far + ": JS " + j + " C# " + c;
            }
            Ok("MC: phep tinh JS = C# (240 truong hop)", lech == "", lech);
            SectionMarkItem a0 = p.Items[0]; SectionMarkLayout l0 = SectionMarkCalc.Make(p.W, p.H, a0.Px, a0.Py, a0.Ux, a0.Uy, a0.Vx, a0.Vy, a0.A0, a0.A1, 3200, es[1], 500, false, null);
            Ok("MC: dau cat dung so nhap", l0.A[0] == 800 && l0.B[0] == 22000 && l0.CB[0] == 22500 && l0.StubA == 0 && l0.StubB == 2200 && l0.Inner[0] == 800 && l0.Inner[2] == 19800 && l0.Far[1] == 6600 && l0.Far[0] == 2000 && l0.Far[2] == 15000, So(l0.A));
            l0 = SectionMarkCalc.Make(p.W, p.H, a0.Px, a0.Py, a0.Ux, a0.Uy, a0.Vx, a0.Vy, a0.A0, a0.A1, 3200, es[0], 500, false, new double[2]);
            Ok("MC: mac dinh dai bang vung Far Clip", l0.A[0] == 2000 && l0.B[0] == 15000 && l0.Far[0] == 2000 && l0.Far[2] == 15000 && l0.StubA == 0 && l0.StubB == 0, So(l0.A) + " " + So(l0.B));
            await Kt(w, "MC: o keo dai theo mat cat dang chon", "return [MC.M.len,$('mcls').hidden,$('mclc').hidden,$('mcx0').value,$('mcx1').value,$('mcxa').textContent,$('mcxt').textContent].join()", "\"sec,false,true,0,0,Đầu trái,Kéo dài thêm của MẶT CẮT A-A\"");
            await Kt(w, "MC: keo dau cat chi doi mat cat do", "try{const g=document.querySelector('#mcv [data-g=\"1\"]'),b=g.getBoundingClientRect(),v=$('mcv');v.setPointerCapture=()=>{};const E=(e,t,x)=>t.dispatchEvent(new PointerEvent(e,{bubbles:true,pointerId:1,clientX:b.x+b.width/2+x,clientY:b.y+b.height/2})),X=()=>(MC.state().ext['11']||[0,0])[1];E('pointerdown',g,0);E('pointermove',v,0);const o=X();E('pointermove',v,20);const m=X();E('pointerup',v,20);return [Math.abs(o)<=50,m>200,Object.keys(MC.state().ext).join()].join('/')}catch(e){return ''+e.stack}", "\"true/true/11\"");
            await Task.Delay(100); await JS(w, GO + "document.querySelector('[data-m=all]').click();G('mcx0','700');G('mcx1','300')"); await Task.Delay(100);
            await Kt(w, "MC: ap cho moi mat cat dang tich, dung dau tren / duoi", "const e=MC.state().ext;return [e['11'],e['12'],e['13']].join('/')", "\"700,300/700,300/700,300\"");
            w.Im = true; await JS(w, "$('go').click()"); await Task.Delay(150); Ok("MC: lenh gui phan keo dai", w.Cat != null && w.Cat.Style.X != null && w.Cat.Ext.Count == 3 && w.Cat.Ext["12"][0] == 700 && w.Cat.Ext["12"][1] == 300 && w.Cat.Style.With(w.Cat.Ext["11"]).Pack().EndsWith(";700;300") && SectionMarkStyle.Unpack(w.Cat.Style.With(w.Cat.Ext["11"]).Pack()).X[0] == 700, null);
            w.Im = false; w.Cat = null; w.Xong("xong", "ok"); await Task.Delay(200); await JS(w, "document.querySelector('[data-m=all]').click();document.querySelector('[data-k=len][data-v=crop]').click()"); await Task.Delay(120);
            await Kt(w, "MC: chuyen toi khung Crop", "return [$('mcls').hidden,$('mclc').hidden].join()", "\"true,false\"");
            await JS(w, GO + "G('mcd','12');G('mcl','900');document.querySelector('[data-k=z][data-v=gach]').click();G('mcf','2500')"); await Task.Delay(120);
            await Kt(w, "MC: bon phia theo nhau, thanh keo theo", "return [$('mcr').value,$('mct').value,$('mcb').value,$('mcrg').value,$('tb').querySelector('.sf').textContent,$('mctt').textContent.includes('2500')].join()", "\"900,900,900,12,2500,true\"");
            await Kt(w, "MC: so sai khoa nut", GO + "G('mcd','30');const a=[$('go').disabled];G('mcd','12');G('mcl','1.5');a.push($('go').disabled);G('mcl','900');return a.concat($('go').disabled).join()", "\"true,true,false\"");
            await JS(w, "document.querySelector('#tb [data-i=\"2\"] input').click()"); await Task.Delay(120);
            w.Im = true; await JS(w, "$('go').click()"); await Task.Delay(150); SectionMarkJob q0 = w.Cat;
            Ok("MC: lenh ve C# dung", q0 != null && q0.Mode == "go" && q0.View == "1" && string.Join(",", q0.Ids.ToArray()) == "11,12" && q0.Style.Pack() == "12;900;900;900;900;gach;" + 0x4F46E5 + ";1;0;0" && q0.Far.Count == 1 && q0.Far["11"] == 2500, q0 == null ? "khong co lenh" : q0.Style.Pack());
            await Kt(w, "MC: dang chay khoa het", "return [$('go').disabled,$('pick').disabled,$('org').disabled,$('hck').disabled].join()", "\"true,true,true,true\""); w.Im = false; w.KieuCat = "daVe"; w.Xong("xong", "ok"); await Task.Delay(200);
            await JS(w, "$('go').click()"); await Task.Delay(300); await Kt(w, "MC: xong doc lai, giu dau tich, mo nut Cap nhat / Tra ve", "return [$('st').textContent,$('cnt').textContent,$('pick').disabled,$('org').disabled,TR(0).textContent.includes('đang vẽ 12 mm')].join()", "\"Đã căn 2 mặt cắt,2 / 5,false,false,true\"");
            await JS(w, "$('org').click()"); await Task.Delay(200); Ok("MC: tra ve goc chi gui cai dang co", w.Cat.Mode == "org" && w.Cat.Ids.Count == 1 && w.Cat.Ids[0] == "11", null); await JS(w, "$('pick').click()"); await Task.Delay(200); Ok("MC: cap nhat lai", w.Cat.Mode == "upd", null);
            await JS(w, "document.querySelector('#tb [data-i=\"0\"] td:nth-child(2)').click()"); await Task.Delay(120);
            await Kt(w, "MC: vat bi cat: dung cho giao", "return [N('#mcs .c-cut'),N('#mcs .c-see')>3,N('#mcs .c-out')>0].join()", "\"1,true,true\"");
            await Kt(w, "MC: keo dau cat ra ngoai thi so tang", "try{const g=document.querySelector('#mcv [data-g=\"1\"]'),b=g.getBoundingClientRect(),v=$('mcv');v.setPointerCapture=()=>{};const E=(e,t,x)=>t.dispatchEvent(new PointerEvent(e,{bubbles:true,pointerId:1,clientX:b.x+b.width/2+x,clientY:b.y+b.height/2})),n=MC.M.e.r;E('pointerdown',g,0);E('pointermove',v,0);const o=MC.M.e.r;E('pointermove',v,20);const m=MC.M.e.r;E('pointerup',v,20);return [Math.abs(o-n)<=50,m>n+200,MC.M.e.l==m].join()}catch(e){return ''+e.stack}", "\"true,true,true\"");
            await Task.Delay(100); await Kt(w, "MC: keo Far Clip", "try{const g=document.querySelector('#mcv [data-g=far]'),b=g.getBoundingClientRect(),v=$('mcv');v.setPointerCapture=()=>{};const E=(e,t,y)=>t.dispatchEvent(new PointerEvent(e,{bubbles:true,pointerId:1,clientX:b.x+b.width/2,clientY:b.y+b.height/2+y})),n=MC.state().d.s[0].f;E('pointerdown',g,0);E('pointermove',v,-20);E('pointerup',v,-20);return MC.state().far['11']>n+200}catch(e){return ''+e.stack}", "true");
            await JS(w, "document.querySelector('#tb [data-i=\"2\"] td:nth-child(2)').click()"); await Task.Delay(120); await Kt(w, "MC: mat cat khong gioi han, bi khoa", "return [$('mcf').disabled,$('mcf').placeholder,$('mcf1').textContent].join()", "\"true,không giới hạn,Đang bị View Template khóa\"");
            await JS(w, "$('sc').dispatchEvent(new KeyboardEvent('keydown',{key:'a',ctrlKey:true,bubbles:true}))"); await Task.Delay(120); await Kt(w, "MC: Ctrl+A tich het cai lam duoc", "return $('cnt').textContent", "\"3 / 5\"");
            string ct = ""; foreach (int[] sz in new int[][] { new int[] { 1400, 860 }, new int[] { 940, 660 }, new int[] { 760, 480 } }) { w.ClientSize = new System.Drawing.Size(sz[0], sz[1]); await Task.Delay(250); foreach (string d in new string[] { "6", "18" }) { await JS(w, GO + "G('mcd','" + d + "')"); await Task.Delay(100); string r = await JS(w, CATM); if (r != "\"\"") ct += sz[0] + "/" + d + ": " + r + " "; } } Ok("MC: khong cat chu, khong tran 1400 / 940 / 760", ct == "", ct);
            w.ClientSize = new System.Drawing.Size(1240, 760); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(300); await Anh(w, "matcat-toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()");
            w.KieuCat = "loi"; await JS(w, "$('ref').click()"); await Task.Delay(300); await Kt(w, "MC: chua bat Crop bao ro", "return [$('mcn').textContent.includes('chưa bật khung Crop'),$('go').disabled].join()", "\"true,true\"");
            w.KieuCat = "trong"; await JS(w, "$('ref').click()"); await Task.Delay(300); await Kt(w, "MC: khong co mat cat", "return [$('mcn').textContent.includes('không có mặt cắt'),$('go').disabled].join()", "\"true,true\"");
            w.KieuCat = "treo"; await JS(w, "$('ref').click()"); await Task.Delay(200); w.KieuCat = ""; await JS(w, "$('mcw').value='2';$('mcw').dispatchEvent(new Event('change',{bubbles:true}))"); await Task.Delay(300); await Kt(w, "MC: doi mat bang khi dang doc khong ket", "return [MC.state().vid,N('#tb tr')].join()", "\"2,5\"");
            await JS(w, C0 + "TAB('grid')"); await Task.Delay(150); await Kt(w, "MC: qua the khac tra lai cot trai, an nut", "return [$('mca').hidden,$('org').hidden,N('#tb tr'),$('hct').textContent,$('pick').textContent].join()", "\"true,true,4,Khung nhìn sẽ căn,Chọn khung nhìn trên bản vẽ\"");
            w.Nap(CanThu.Ctx("3d"), "section"); await Task.Delay(200); await Kt(w, "MC: view 3D bao ro", "return [N('.nil'),$('go').disabled].join()", "\"1,true\"");
            await Esc(w); w = await MoCan(run, "sheet", "section"); await Task.Delay(200); await Kt(w, "MC: mo lai nho co, kieu to", "return [MC.M.D,MC.M.z,MC.M.wide].join()", "\"18,gach,0\""); await Esc(w);
        }
        /// <summary>So hai chuỗi số, cho lệch 0,11 do làm tròn.</summary>
        static bool Gan(string a, string b)
        {
            string[] x = System.Text.RegularExpressions.Regex.Split(a, "[,| ]"), y = System.Text.RegularExpressions.Regex.Split(b, "[,| ]"); if (x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++) { double m, n; bool p = double.TryParse(x[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out m), q = double.TryParse(y[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n); if (p != q || (p ? Math.Abs(m - n) > 0.11 : x[i] != y[i])) return false; }
            return true;
        }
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
                await MatCat(run);
                Ok("Cau bao", CropAlignWebForm.Summary("grid", 17, 4, "x\n- Trong 3 View: A") == "Đã căn 17 trục trong 3 khung nhìn, 1 khung nhìn không có trục căn được" && CropAlignWebForm.Summary("level", 5, 1, "") == "Đã căn 5 level trong 1 khung nhìn" && CropAlignWebForm.Summary("level", 0, 1, "") == "Không có level nào căn được", null);
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
