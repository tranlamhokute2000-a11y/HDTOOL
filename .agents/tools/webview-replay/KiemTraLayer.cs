// Kiểm tra Xuất CAD Quy Đổi Layer (WebView2) ngoài Revit: trang thật + CadLayerWebForm thật; dò hệ thống, xuất, hộp chọn file thay bằng dữ liệu giả.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Threading.Tasks; using System.Windows.Forms;
using Autodesk.Revit.DB; using HDTool; using Form = System.Windows.Forms.Form;
class LayerThu : CadLayerWebForm
{
    public List<string> Do; public int LanDo; public bool ImDo, LoiDo, CoAcad = true, ImXuat; public string File, Mo; public List<string> XuatId; public CadExportMepSettings Viec;
    public LayerThu() : base(null) { }
    static CadLayerTarget T(string id, string num, string n, string k) { CadLayerTarget t = new CadLayerTarget(); t.Id = id; t.Number = num; t.Name = n; t.Kind = k; return t; }
    public static CadLayerContext Ctx(string doc, string act)
    {
        CadLayerContext c = new CadLayerContext(); c.Doc = c.Key = doc;
        c.Active = act == null ? null : T(act, "", "MẶT BẰNG <img src=x onerror=\"document.title='HONG'\">", "Mặt bằng");
        for (int i = 1; i < 9; i++) c.Sheets.Add(T("s" + i, "M-10" + i, "MẶT BẰNG ỐNG GIÓ TẦNG " + i, "")); c.Sheets.Add(T("s9", "P-201", "THOÁT NƯỚC", ""));
        c.Views.Add(T("v1", "", "MẶT CẮT 1-1", "Mặt cắt")); c.Views.Add(T("v2", "", "3D ỐNG GIÓ", "View 3D")); return c;
    }
    public void Nap(CadLayerContext c) { Show(c); }
    static CadLayerMappingItem H(MepCategoryGroup g, string s, string l, int col) { return new CadLayerMappingItem(g, "ống", BuiltInCategory.OST_DuctCurves, s, l, col, "Continuous", 25, "Loại " + s); }
    protected override void Scan(List<string> ids)
    {
        Do = ids; LanDo++; if (ImDo) return; if (ids.Count == 0) { Found(null, null); return; } if (LoiDo) throw new Exception("khung nhìn <b>hỏng</b>");
        List<CadLayerMappingItem> l = new List<CadLayerMappingItem>();
        if (!ids.Contains("s9") || ids.Count > 1) { l.Add(H(MepCategoryGroup.Ducts, "Cấp gió lạnh", "M-DUCT-CAPGIO", 4)); l.Add(H(MepCategoryGroup.Ducts, "Hồi gió", "M-DUCT-HOIGIO", 6)); l.Add(H(MepCategoryGroup.Equipment, "Thiết bị <i>\"A\"</i>", "M-EQUIP", 2)); }
        if (ids.Contains("s9")) l.Add(H(MepCategoryGroup.Pipes, "Sanitary", "P-PIPE-THOATNUOC", 30));
        foreach (CadLayerMappingItem m in l) foreach (CadLayerMappingItem s in LoadSaved()) if (CadExportMepService.KeyOf(s) == CadExportMepService.KeyOf(m)) { m.TargetCadLayerName = s.TargetCadLayerName; m.ColorNumber = s.ColorNumber; m.Linetype = s.Linetype; m.IsEnabled = s.IsEnabled; } // như ScanVisibleMepSystemsInViews
        Found(l, null);
    }
    protected override void Execute(List<string> ids, CadExportMepSettings s) { XuatId = ids; Viec = s; if (!ImXuat) Xong(3); }
    public void Xong(int ok) { CadExportMepService.ExportReport r = new CadExportMepService.ExportReport(); r.Ok = ok; if (ok < 3) r.Failed.Add("M-101"); if (ok == 0) r.Error = "đĩa <b>đầy</b>"; AfterExport(r, Viec); }
    public void KetQuaTre() { Say("muon", false, true); }
    protected override bool HasAutoCad() { return CoAcad; }
    protected override void Refresh(bool force) { }
    protected override string AskFolder(string cur) { return cur + "\\con"; }
    protected override string AskOpen() { return File; } protected override string AskSave() { return File; }
    protected override void OpenFolder(string dir) { Mo = dir; }
    public static List<CadLayerMappingItem> Nho() { return CadExportMepSettings.LoadFromFile(CadExportMepService.GetDefaultConfigFilePath()).LayerMappings; }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        const string L0 = "const TAB=p=>document.querySelector('#tabs [data-p='+p+']').click(),UP=()=>dispatchEvent(new MouseEvent('mouseup')),CH=(i,o)=>{D(TR(i).children[1],'mousedown',o);UP()},LY=()=>[...document.querySelectorAll('#tb .ly')].map(x=>x.textContent).join(),MAU=()=>[...document.querySelectorAll('#tb .cl')].map(x=>x.textContent).join(),GO=v=>{const x=document.querySelector('.ed');x.value=v;x.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}));const y=document.querySelector('.ed');if(y)y.onblur()},F2=()=>$('sc').dispatchEvent(new KeyboardEvent('keydown',{key:'F2',bubbles:true,cancelable:true})),TO=()=>$('toast').style.display=='none'?'':$('toast').firstChild.textContent,PM=i=>$('pop').querySelectorAll('button')[i].click(),TT=i=>D($('ts').children[i].querySelector('.ck'),'mousedown');";
        const string CATL = "const r=[];for(const x of document.querySelectorAll('button,label,.crumb,.st,select,.o span,#one p,#one b'))if(x.offsetParent&&x.scrollWidth>x.clientWidth+1&&getComputedStyle(x).display!='inline')r.push((x.id||x.tagName)+':'+x.innerText.slice(0,30));if(document.querySelector('.foot2').getBoundingClientRect().bottom>innerHeight+1)r.push('chan tran');if(document.documentElement.scrollWidth>innerWidth)r.push('ngang');return r.join('; ')";
        static async Task Lt(Form w, string ten, string js, string can) { string r = (await JS(w, L0 + js)).Replace("\\u003C", "<").Replace("\\\"", "'"); Ok(ten, r == can, r == can ? null : r + " (can " + can + ")"); }
        static async Task<LayerThu> MoLayer(Form run, string act, bool acad) { Stopwatch k = Stopwatch.StartNew(); LayerThu w = new LayerThu(); w.CoAcad = acad; w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Nap(LayerThu.Ctx("A", act)); w.Show(run); while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10); await Task.Delay(800); return w; }
        public static async void ChayLayer(Form run)
        {
            try
            {
                string p = CadExportMepService.GetDefaultConfigFilePath(); Ok("File nho nam trong thu muc thu", p.StartsWith(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR")), p); Directory.CreateDirectory(Path.GetDirectoryName(p));
                List<CadLayerMappingItem> cu = new List<CadLayerMappingItem>(); cu.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "x", BuiltInCategory.OST_PipeCurves, "Hệ cũ nơi khác", "P-CU", 9, "DOT", 35)); cu.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, CadExportMepService.CustomCategory, BuiltInCategory.INVALID, "Khí nén", "P-KHINEN", 3, "Continuous", 35)); CadExportMepService.AutoSaveDefaultConfig(cu);
                LayerThu w = await MoLayer(run, "a1", true); Ok("Xuat CAD len", w.PageReady, null);
                await Lt(w, "Do khung nhin dang mo, kem dong tu them da nho", "return [N('#tb tr'),MAU(),$('n1').textContent,$('n2').textContent,$('go').textContent,$('del').hidden].join()", "\"4,4,6,2,3,9,2,Xuất CAD,false\""); Ok("Do dung 1 khung nhin, 1 lan", w.LanDo == 1 && w.Do.Count == 1 && w.Do[0] == "a1", null);
                await Lt(w, "Chu co the HTML khong chay", "return N('#tb i:not([style])')+N('#one img')+document.title", "\"0\"");
                await Lt(w, "Thu muc mac dinh o Documents", "return $('dir').value.endsWith('HDTOOL_MEP_CAD_EXPORTS')&&!$('dir').value.includes('Desktop')", "true"); Ok("Khong cat chu", await JS(w, CATL) == "\"\"", await JS(w, CATL)); await Anh(w, "sang.png");
                await Lt(w, "Doi mau ca vung chon", "CH(0);CH(1,{shiftKey:true});const b=TR(1).querySelector('.cl');D(b,'mousedown');UP();b.click();$('pop').querySelector('[data-a=\"51\"]').click();return MAU()", "\"51,51,2,3\"");
                await Lt(w, "So mau sai bi chan", "const b=TR(0).querySelector('.cl');D(b,'mousedown');UP();b.click();$('an').value='256';$('an').dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}));const t=TO();$('an').value='12';$('an').dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}));return t+'|'+MAU()", "\"Số màu AutoCAD từ 1 đến 255|12,12,2,3\"");
                await Lt(w, "Trung ten layer thi chung mau; mau doi theo ca nhom", "CH(2);F2();GO('m-duct-capgio');const a=LY()+MAU();const b=TR(0).querySelector('.cl');CH(3);CH(0);b.click&&TR(0).querySelector('.cl').click();$('pop').querySelector('[data-a=\"5\"]').click();return a+'|'+MAU()", "\"M-DUCT-CAPGIO,M-DUCT-HOIGIO,m-duct-capgio,P-KHINEN12,12,12,3|5,12,5,3\"");
                await Lt(w, "Ten layer co ky tu cam bi chan", "CH(1);F2();GO('A/B');return TO().slice(0,27)+'|'+LY().split(',')[1]", "\"Tên layer không được có các|M-DUCT-HOIGIO\"");
                await Lt(w, "Kieu net", "const b=TR(1).querySelector('.lt');CH(1);TR(1).querySelector('.lt').click();[...$('pop').children].find(x=>x.textContent=='HIDDEN').click();return TR(1).querySelector('.lt').textContent", "\"HIDDEN\"");
                await Lt(w, "Bo tich 1 he thong", "D(TR(2).querySelector('.ck'),'mousedown');return $('st').textContent", "\"3 / 4 hệ thống được quy đổi, còn lại giữ layer của Revit\""); await Task.Delay(700);
                List<CadLayerMappingItem> n = LayerThu.Nho(); CadLayerMappingItem h = n.Find(x => x.RevitSystemName == "Hồi gió"), e = n.Find(x => x.RevitSystemName.StartsWith("Thiết bị"));
                Ok("Tu nho: sua xong ghi ngay, giu he thong ban ve khac", n.Count == 5 && n.Exists(x => x.TargetCadLayerName == "P-CU" && x.Linetype == "DOT") && h.Linetype == "HIDDEN" && h.ColorNumber == 12 && !e.IsEnabled && h.BuiltInCat == BuiltInCategory.OST_DuctCurves && h.SystemClassification == "Loại Hồi gió" && h.Lineweight == 25 && e.RevitSystemName == "Thiết bị <i>\"A\"</i>", n.Count + "");
                await JS(w, L0 + "TAB('sheet')"); await Task.Delay(300); await Lt(w, "Chua tich ban ve: chi con dong tu them, khoa nut", "return [N('#ts tr'),N('#tb tr'),$('go').disabled,$('cnt').textContent].join()", "\"9,1,true,0 / 9\"");
                w.LanDo = 0; await JS(w, L0 + "TT(0);TT(1);TT(8)"); await Task.Delay(700); Ok("Tich lien 3 ban ve: chi do 1 lan", w.LanDo == 1 && string.Join(",", w.Do.ToArray()) == "s1,s2,s9", w.LanDo + "");
                await Lt(w, "Do lai van giu phan da sua", "return [N('#tb tr'),MAU(),$('go').textContent,N('#flt button')].join('|')", "\"5|5,12,5,30,3|Xuất 3 file CAD|4\"");
                await Lt(w, "Loc Ong nuoc; tim ban ve khong mat dau tich", "document.querySelector('#flt [data-g=\"2\"]').click();const a=N('#tb tr');document.querySelector('#flt [data-g=\"0\"]').click();$('q').value='thoat';$('q').oninput();const b=N('#ts tr');$('q').value='';$('q').oninput();return a+','+b+','+$('cnt').textContent", "\"2,1,3 / 9\"");
                await JS(w, L0 + "$('set').click();PM(1)"); await Task.Delay(300); await Lt(w, "Mau AIA (C#), khong dung dong tu them", "return LY()+'|'+TO()", "\"M-DUCT-SUPP,M-DUCT-RETN,M-EQPM,P-SANR-PIPE,P-KHINEN|Đã áp mẫu AIA NCS\""); await Lt(w, "Hoan tac mau", "$('und').click();return LY().split(',')[1]", "\"M-DUCT-HOIGIO\"");
                w.File = Path.Combine(Path.GetDirectoryName(p), "bo.json"); await JS(w, L0 + "$('set').click();PM(3)"); await Task.Delay(300); Ok("Luu bo quy doi ra file", File.Exists(w.File), null); await JS(w, L0 + "$('set').click();PM(0)"); await Task.Delay(300); await Lt(w, "Mau TCVN", "return LY().split(',').slice(0,2).join()+MAU()", "\"M-DUCT-CAPGIO,M-DUCT-HOIGIO4,6,2,30,3\"");
                await JS(w, L0 + "$('set').click();PM(2)"); await Task.Delay(300); await Lt(w, "Mo bo quy doi tu file", "return MAU()+'|'+TO()", "\"5,12,5,30,3|Đã mở bộ quy đổi 6 hệ thống, 5 hệ thống có trên bản vẽ đang chọn\"");
                File.WriteAllText(w.File, "khong phai json"); await JS(w, L0 + "$('set').click();PM(2)"); await Task.Delay(300); await Lt(w, "File sai: bao do, giu bang", "return $('toast').className+N('#tb tr')", "\"toast bad5\"");
                await JS(w, L0 + "$('add').click();GO('Hệ mới');$('br').click()"); await Task.Delay(700); await Lt(w, "Them dong, chon thu muc", "return N('#tb tr')+$('dir').value.slice(-4)", "\"6\\\\con\""); Ok("Dong them duoc nho", LayerThu.Nho().Exists(x => x.RevitSystemName == "Hệ mới" && CadExportMepService.IsCustom(x)), null);
                await JS(w, L0 + "CH(5);$('del').click()"); await Task.Delay(300); Ok("Xoa dong tu them thi quen luon", !LayerThu.Nho().Exists(x => x.RevitSystemName == "Hệ mới") && LayerThu.Nho().Exists(x => x.RevitSystemName == "Khí nén"), null);
                string xd = Path.Combine(Path.GetDirectoryName(p), "xuat dấu"); await JS(w, L0 + "const V=(i,v)=>{$(i).value=v;$(i).dispatchEvent(new Event('change',{bubbles:true}))};V('nm','1');V('ver','2010');$('xr').click();V('dir','" + xd.Replace("\\", "\\\\") + "')"); w.ImXuat = true; await JS(w, "$('go').click()"); await Task.Delay(300); CadExportMepSettings s = w.Viec;
                Ok("Lenh xuat ve C# dung", s != null && string.Join(",", w.XuatId.ToArray()) == "s1,s2,s9" && s.NamingRule == 1 && s.CadVersion == ACADVersion.R2010 && !s.MergedViews && s.OpenFolderAfter && s.TargetFolder == xd && Directory.Exists(xd) && s.LayerMappings.Count == 5 && !s.LayerMappings[2].IsEnabled && s.LayerMappings[1].ColorNumber == 12, null);
                await Lt(w, "Dang xuat: khoa nut", "return [$('go').disabled,$('set').disabled,$('add').disabled,$('st').textContent].join()", "\"true,true,true,Đang xuất 3 file. Revit bận trong lúc này.\""); w.Xong(3); await Task.Delay(400);
                await Lt(w, "Xong: bao ket qua, mo khoa", "return [$('go').disabled,$('od').hidden,$('st').textContent].join('|')", "\"false|false|Đã xuất Đã xuất 3 bản vẽ vào " + xd.Replace("\\", "\\\\") + ".\""); Ok("Mo thu muc sau khi xuat", w.Mo == xd, w.Mo);
                w.ImXuat = true; await JS(w, "$('op').click();$('go').click()"); await Task.Delay(300); w.Mo = null; w.Xong(0); await Task.Delay(400); await Lt(w, "Revit khong xuat duoc: bao do, khong mo thu muc, chu khong chay HTML", "return N('#st .er')+N('#st b')+$('st').textContent", "\"1Có lỗi Revit không xuất được bản vẽ nào. đĩa <b>đầy</b>\""); Ok("Khong mo thu muc", w.Mo == null, null);
                w.Viec = null; await JS(w, L0 + "$('dir').value='cut';$('go').click()"); await Task.Delay(300); Ok("Thu muc khong du o dia bi chan", w.Viec == null, null); await Lt(w, "Va khong ket trang", "return $('go').disabled+$('toast').className", "\"falsetoast bad\"");
                w.LoiDo = true; await JS(w, L0 + "TT(2)"); await Task.Delay(700); await Lt(w, "Do loi: bao do, khong ket", "return TO()+$('go').disabled+N('#tb tr')", "\"Chưa dò được hệ thống: khung nhìn <b>hỏng</b>false1\""); w.LoiDo = false; await JS(w, L0 + "TT(2)"); await Task.Delay(700);
                w.Nap(LayerThu.Ctx("A", "a2")); await Task.Delay(700); await Lt(w, "Doi khung nhin trong Revit: giu dau tich", "return $('cnt').textContent", "\"3 / 9\""); w.Nap(LayerThu.Ctx("B", null)); await Task.Delay(500); await Lt(w, "Du an khac: bo dau tich cu", "return $('cnt').textContent+$('go').disabled", "\"0 / 9true\""); await JS(w, L0 + "TAB('act')"); await Task.Delay(300); await Lt(w, "Khung nhin khong xuat duoc", "return $('go').disabled+$('one').textContent.slice(0,28)", "\"trueKhung nhìn đang mở không xuấ\"");
                await JS(w, L0 + "TAB('view');document.querySelector('[data-d=\"1\"]').click();TT(0)"); await Task.Delay(800); await Anh(w, "toi.png"); string ct = await JS(w, CATL); foreach (int r in new int[] { 980, 760 }) { w.ClientSize = new System.Drawing.Size(r, r == 980 ? 640 : 480); await Task.Delay(300); ct += await JS(w, CATL); } Ok("Khong cat chu 1180, 980, 760", ct.Replace("\"", "") == "", ct); await Anh(w, "nho.png");
                w.ClientSize = new System.Drawing.Size(1180, 760); await JS(w, L0 + "document.querySelector('[data-d=\"0\"]').click();CH(0);F2();document.querySelector('.ed').value='M-GO-DO'"); await Esc(w); Ok("ESC dong ngay khi dang go", w.IsDisposed, null);
                w = await MoLayer(run, "a1", false); await Lt(w, "Mo lai nho the, tuy chon; khong co AutoCAD bao ro", "return [document.querySelector('#tabs .on').dataset.p,$('nm').value,$('ver').value,$('xr').checked,$('op').checked,N('#st .er')].join()", "\"view,1,2010,false,false,1\""); w.ImDo = true; await JS(w, L0 + "TAB('act')"); await Task.Delay(500); await Esc(w); Ok("ESC khi dang do", w.IsDisposed, null); w.KetQuaTre(); Ok("Dong luc dang do khong mat dong tu them", LayerThu.Nho().Exists(x => x.RevitSystemName == "Khí nén") && LayerThu.Nho().Exists(x => x.TargetCadLayerName == "P-CU"), null);
                HashSet<string> u = new HashSet<string>(); string tn = string.Join("|", new string[] { CadExportMepService.MakeFileName("M-1", "Tầng 1/2", "S", "DA", 0, u), CadExportMepService.MakeFileName("M-1", "Tầng 1", "S", "DA", 1, u), CadExportMepService.MakeFileName("", "Tầng 1", "FloorPlan", "DA", 2, u), CadExportMepService.MakeFileName("", "tầng 1", "CeilingPlan", "DA", 0, u), CadExportMepService.MakeFileName("", "Tầng 1", "CeilingPlan", "DA", 0, u) }); Ok("Ten file, trung ten khong ghi de nhau", tn == "M-1 - Tầng 1_2|DA_M-1|Tầng 1|CeilingPlan - tầng 1|CeilingPlan - Tầng 1 (2)", tn);
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
