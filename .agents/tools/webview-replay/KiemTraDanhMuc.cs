// Kiểm tra Xuất Danh Mục (WebView2) ngoài Revit: trang thật + SheetListWebForm thật, "Revit" giả là một danh sách trong bộ nhớ.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool;
class DsThu : SheetListWebForm
{
    public static List<string[]> Revit = new List<string[]>(); // khóa, số, tên, rev, ngày, người vẽ
    public static bool KhongDoiNgay, Loi; public static int Ghi;
    public static List<SheetListRow> Rows(DsThu f) { return (List<SheetListRow>)typeof(SheetListWebForm).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(f); }
    public DsThu(string duAn) : base(null, new SheetListDraft(duAn, "thu"), null) { }
    readonly Dictionary<SheetItem, string> _k = new Dictionary<SheetItem, string>();
    protected override List<SheetItem> ReadSheets()
    {
        List<SheetItem> l = new List<SheetItem>();
        foreach (string[] r in Revit) { SheetItem i = new SheetItem(); i.SheetNumber = i.OriginalSheetNumber = r[1]; i.SheetName = i.OriginalSheetName = r[2]; i.Revision = r[3]; i.IssueDate = r[4]; i.DrawnBy = r[5]; i.GroupTitle = ""; _k[i] = r[0]; l.Add(i); }
        l.Sort((a, b) => ExportSheetListService.NativeCompare(a.SheetNumber, b.SheetNumber)); return l;
    }
    protected override string KeyOf(SheetItem it) { return _k[it]; }
    public static string Xuat; public static bool Cham;
    protected override bool RunExport(List<SheetItem> l, bool pdf, bool one, string dir, string file, bool xref) { Xuat = l.Count + "|" + pdf + "|" + one + "|" + dir + "|" + file + "|" + xref; if (!Cham) ExportDone(true, "Đã xuất\r\n" + l.Count + " bản vẽ", null); return true; }
    public void Xong() { ExportDone(false, "Revit báo lỗi", null); }
    protected override bool RunSave()
    {
        List<SheetListRow> l = Rows(this).FindAll(r => r.Changed); Ghi = l.Count;
        if (Loi) { l[0].Error = "Số hiệu đang được người khác giữ"; Ui(delegate { Finish("Chưa lưu bản vẽ nào vì có 1 bản vẽ bị lỗi", true); }); return true; }
        foreach (SheetListRow r in l) { string[] x = Revit.Find(y => y[0] == r.Key); x[1] = r.It.SheetNumber; x[2] = r.It.SheetName; if (!KhongDoiNgay) x[4] = r.It.IssueDate; else r.Error = "Revit không cho đổi ngày"; x[5] = r.It.DrawnBy; }
        Ui(delegate { Finish("Đã lưu " + l.Count + " bản vẽ vào Revit.", false); }); return true;
    }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        static void Mau(int n) { DsThu.Revit.Clear(); for (int i = 1; i <= n; i++) DsThu.Revit.Add(new string[] { "id" + i, "DH-" + i.ToString("00"), i % 4 == 0 ? "MẶT BẰNG CHỮA CHÁY TẦNG " + i : "MẶT BẰNG ỐNG GIÓ TẦNG " + i, "A", "15/12/2026", "KS" }); DsThu.Revit[0][2] = "<img src=x onerror=\"document.title='HONG'\"> \"A & B\""; }
        static async Task<DsThu> MoDs(Form run, string duAn) { Stopwatch k = Stopwatch.StartNew(); DsThu w = new DsThu(duAn); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Show(run); while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10); await Task.Delay(400); return w; }
        const string S = "const SUA=(i,f,v)=>{D(TR(i).querySelector('[data-f='+f+']'),'dblclick');const x=document.querySelector('.ed');x.value=v;x.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}));const y=document.querySelector('.ed');if(y)y.onblur()};const O=(i,f)=>TR(i).querySelector('[data-f='+f+']').firstChild.textContent;";
        const string CAT = "const r=[];for(const x of document.querySelectorAll('button,label,.crumb,.draw p,.st'))if(x.offsetParent&&x.scrollWidth>x.clientWidth+1&&getComputedStyle(x).display!='inline'&&!x.closest('table'))r.push(x.innerText.slice(0,30));if(document.querySelector('.foot2').getBoundingClientRect().bottom>innerHeight+1)r.push('chan tran');return r.join('; ')";
        static async Task So(Form w, string ten, string js, string can) { string r = await JS(w, S + js); Ok(ten, r == can, r == can ? null : r + " (can " + can + ")"); }
        public static async void ChayDanhMuc(Form run)
        {
            try
            {
                string da = @"C:\du an\thu " + Guid.NewGuid().ToString("N") + ".rvt"; Mau(20);
                DsThu w = await MoDs(run, da); Ok("Danh muc len", w.PageReady, null);
                await So(w, "20 dong, tich san het", "return N('#tb tr')+','+N('#tb input:checked')", "\"20,20\"");
                await So(w, "Ten co the HTML khong chay", "return N('#tb img')+document.title", "\"0\"");
                Ok("Khong cat chu", await JS(w, CAT) == "\"\"", null);
                await So(w, "Go lai y cu khong tinh la sua", "SUA(3,'name',O(3,'name'));return $('save').disabled", "true");
                await So(w, "So trung thi khoa Luu", "SUA(1,'num','DH-01');return $('save').disabled+','+N('td.dup')", "\"true,2\"");
                await So(w, "Doi cheo so hieu duoc Luu", "SUA(1,'num','DH-03');SUA(2,'num','DH-02');return $('save').disabled+','+N('td.dup')+','+$('save').textContent", "\"false,0,Lưu 2 thay đổi vào Revit\"");
                await So(w, "Sua rieng nguoi ve cung tinh", "SUA(5,'by','LÂM');return $('save').textContent", "\"Lưu 3 thay đổi vào Revit\"");
                await JS(w, "$('gauto').click()"); await Task.Delay(300);
                await So(w, "Tu phan nhom (C#)", "return document.body.classList.contains('busy')+','+$('toast').textContent+','+N('#gl [data-g]')", "\"false,Đã phân nhóm 5 bản vẽ theo bộ môn,3\"");
                await JS(w, "D(TR(0).children[0],'mousedown')"); await JS(w, S + "SUA(0,'g','NHÓM RIÊNG');D(TR(9).children[2],'mousedown');dispatchEvent(new MouseEvent('mouseup'));$('up').click();D(TR(12).querySelector('[data-f=name]'),'dblclick');document.querySelector('.ed').value='DANG GO DO'");
                await Anh(w, "sang.png");
                await Esc(w); Ok("ESC dong ngay khi dang go", w.IsDisposed, null);
                DsThu.Revit.Find(x => x[0] == "id6")[5] = "NGƯỜI KHÁC"; DsThu.Revit.Add(new string[] { "id21", "DH-05B", "BẢN VẼ MỚI", "", "", "" });
                w = await MoDs(run, da);
                string st = await JS(w, "return $('toast').textContent"); Ok("Mo lai: lay lai 2 sua, bo 1 sua cu", st == "\"Đã lấy lại 2 bản vẽ sửa chưa lưu từ lần trước. 1 bản vẽ có phần sửa cũ bị bỏ vì đã đổi khác trong Revit.\"", st);
                await So(w, "Giu so hieu, nhom, dau tich", "return [O(1,'num'),O(2,'num'),O(0,'g'),N('#tb input:checked'),$('save').textContent].join()", "\"DH-03,DH-02,NHÓM RIÊNG,20,Lưu 2 thay đổi vào Revit\"");
                await So(w, "Giu thu tu, ban ve moi dung dung cho, bo chu dang go do", "return [O(5,'num'),O(9,'num'),O(10,'num'),document.body.innerText.includes('DANG GO DO')].join()", "\"DH-05B,DH-10,DH-09,false\"");
                DsThu.Loi = true; await JS(w, "$('save').click()"); await Task.Delay(500); DsThu.Loi = false;
                await So(w, "Loi: giu phan sua, bao do tai dong", "return [document.body.classList.contains('busy'),$('save').textContent,N('.er .x'),$('toast').className].join()", "\"false,Lưu 2 thay đổi vào Revit,1,toast bad\"");
                await JS(w, "$('save').click()"); await Task.Delay(500);
                await So(w, "Luu xong: het chua luu, het bao do", "return [$('save').disabled,$('undo').hidden,N('.er .x'),N('td.chg'),$('toast').textContent].join()", "\"true,true,0,0,Đã lưu 2 bản vẽ vào Revit.\"");
                Ok("Revit gia nhan doi cheo", DsThu.Revit.Find(x => x[0] == "id2")[1] == "DH-03" && DsThu.Revit.Find(x => x[0] == "id3")[1] == "DH-02" && DsThu.Ghi == 2, null);
                DsThu.KhongDoiNgay = true; await JS(w, S + "SUA(3,'date','01/01/2027');$('save').click()"); await Task.Delay(500); DsThu.KhongDoiNgay = false;
                await So(w, "Revit khong cho doi ngay: van la chua luu", "return [$('save').textContent,N('.er .x'),O(3,'date')].join()", "\"Lưu 1 thay đổi vào Revit,1,01/01/2027\"");
                await JS(w, "$('undo').click();document.querySelector('.ask .pri').click()"); await So(w, "Bo phan sua", "return [$('save').disabled,O(3,'date'),N('.er .x')].join()", "\"true,15/12/2026,0\"");
                await JS(w, S + "SUA(4,'name','CHI TIẾT A:B');$('save').click()"); await Task.Delay(500); await So(w, "Ky tu Revit cam duoc thay", "return O(4,'name')+$('save').disabled", "\"CHI TIẾT A-Btrue\"");
                await JS(w, S + "const m=(v,b)=>v.dispatchEvent(new MouseEvent('click',{bubbles:true}));m($('imp'));m(document.querySelector('#pop [data-i=\"1\"]'))"); await Task.Delay(400); // chi doc bo nho chep, khong ghi (khong pha du lieu nguoi dung dang chep)
                st = await JS(w, "return document.body.classList.contains('busy')+'|'+$('toast').className+'|'+$('toast').textContent"); Ok("Lenh loi thi bao ro, khong ket trang", st.StartsWith("\"false|toast bad|"), st);
                await JS(w, "$('batch').click();$('b1').value='DH-';$('b2').value='HVAC-';$('b2').oninput()"); Ok("Khong cat chu khi mo ngan", await JS(w, CAT) == "\"\"", null); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(300); await Anh(w, "toi.png");
                w.ClientSize = new System.Drawing.Size(900, 560); await Task.Delay(300); string c9 = await JS(w, CAT); w.ClientSize = new System.Drawing.Size(760, 480); await Task.Delay(300); string c7 = await JS(w, CAT); w.ClientSize = new System.Drawing.Size(1240, 760); await Task.Delay(200); Ok("Khong cat chu 900 va 760", c9 == "\"\"" && c7 == "\"\"", c9 + c7);
                await JS(w, "$('bo').click();$('srt').click()"); await So(w, "Doi hang loat chi doi dong da tich (DH-01 khong tich), xep lai theo so hieu", "return [O(0,'num'),O(1,'num'),$('save').textContent].join()", "\"DH-01,HVAC-02,Lưu 20 thay đổi vào Revit\"");
                await JS(w, "document.querySelector('[data-d=\"0\"]').click()"); w.Close(); await Task.Delay(200);
                string thuMuc = Path.Combine(HDToolWeb.MemDir, "SheetList"); string f = Directory.GetFiles(thuMuc, "*.json")[0]; File.WriteAllText(f, "{\"rows\":[[1,2"); w = await MoDs(run, da); await So(w, "File nhap hong van mo duoc", "return N('#tb tr')+','+$('save').disabled", "\"21,true\""); w.Close();
                // Ngăn Xuất PDF / CAD
                string xd = Path.Combine(HDToolWeb.MemDir, "Xuat"); Mau(20); w = await MoDs(run, "C:\\xuat " + Guid.NewGuid().ToString("N")); const string XD = "const X=(i,v)=>{$(i).value=v;$(i).dispatchEvent(new Event('change',{bubbles:true}))};";
                await So(w, "Ngan PDF: gop 1 file, ten goi y theo du an", "$('pdf').click();return [N('.draw.on'),$('xgo').textContent,$('xn').value,$('xd').value.endsWith('HDTOOL_Exports'),$('xd').value.includes('Desktop')].join()", "\"1,Xuất 1 file,RevitProject,true,false\"");
                await JS(w, XD + "X('xd','" + xd.Replace("\\", "\\\\") + "');$('xn').value='HỒ SƠ T1.2: A';$('xgo').click()"); await Task.Delay(400); Ok("Lenh PDF gop", DsThu.Xuat == "20|True|True|" + xd + "|HỒ SƠ T1.2_ A.pdf|True", DsThu.Xuat); await So(w, "Bao 1 dong, mo khoa", "return $('toast').textContent+$('xgo').disabled", "\"Đã xuất 20 bản vẽfalse\"");
                File.WriteAllText(Path.Combine(xd, "HỒ SƠ T1.2_ A.pdf"), "x"); DsThu.Xuat = null; await JS(w, "$('xgo').click()"); await Task.Delay(400); Ok("File da co: hoi truoc, chua xuat", DsThu.Xuat == null && await JS(w, "return N('.ask.on')+','+$('xgo').disabled") == "\"1,false\"", DsThu.Xuat);
                await JS(w, "document.querySelector('.ask .pri').click()"); await Task.Delay(400); Ok("Dong y thi ghi de", DsThu.Xuat != null, null);
                await JS(w, "$('cad').click();document.querySelector('[data-x=\"0\"]').click();$('xr').click();D(TR(0).querySelector('.ck'),'mousedown')"); DsThu.Cham = true; await JS(w, "$('xgo').click()"); await Task.Delay(300); Ok("Lenh CAD roi, bo Xref, 19 ban ve", DsThu.Xuat == "19|False|False|" + xd + "|.dwg|False", DsThu.Xuat);
                await So(w, "Dang xuat: khoa nut", "return $('xgo').textContent+$('xgo').disabled+$('pdf').disabled", "\"Đang xuất...truetrue\""); w.Xong(); await Task.Delay(300); DsThu.Cham = false; await So(w, "Loi: bao do, xuat lai duoc", "return $('toast').className+$('xgo').disabled+$('xgo').textContent", "\"toast badfalseXuất 19 file\"");
                await JS(w, XD + "X('xd','thu muc cut')"); DsThu.Xuat = null; await JS(w, "$('xgo').click()"); await Task.Delay(300); Ok("Thu muc khong du o dia bi chan", DsThu.Xuat == null && (await JS(w, "return $('toast').textContent")).Contains("đủ ổ đĩa"), null);
                await So(w, "Sua chua luu: nhac truoc khi xuat", "SUA(3,'name','TÊN KHÁC');return N('#xw b')", "1"); string cx = await JS(w, CAT); w.ClientSize = new System.Drawing.Size(900, 560); await Task.Delay(300); cx += await JS(w, CAT); Ok("Khong cat chu ngan xuat", cx == "\"\"\"\"", cx); await So(w, "Doi so hieu dong ngan xuat, Thoi dong ngan", "$('batch').click();const a=!$('xgo');$('bx').click();$('pdf').click();$('xx').click();return a+','+N('.draw.on')+','+N('.pvon')", "\"true,0,0\""); w.Close();
                w = await MoDs(run, null); await So(w, "Nho kieu xuat va thu muc", "$('cad').click();return [!$('xn'),$('xr').checked,$('xd').value].join()", "\"true,false,thu muc cut\""); w.Close();
                Mau(900); Stopwatch k = Stopwatch.StartNew(); w = await MoDs(run, null); long mo = k.ElapsedMilliseconds; string ms = await JS(w, S + "const t=performance.now();SUA(100,'by','X');D(TR(5).children[0],'mousedown');return Math.round(performance.now()-t)"); int v; Ok("900 ban ve: sua + tich 1 o", int.TryParse(ms, out v) && v < 900, "mo " + mo + " ms, sua va tich " + ms + " ms"); await Task.Delay(500); w.Close();
                w = await MoDs(run, null); await So(w, "Du an chua luu file: nho trong phien", "return $('save').textContent", "\"Lưu 1 thay đổi vào Revit\""); w.Close();
                Ok("Du an chua luu file khong ghi ra dia", Directory.GetFiles(thuMuc).Length == 2, null);
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
