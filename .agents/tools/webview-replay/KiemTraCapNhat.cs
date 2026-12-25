// Kiểm tra Cập Nhật Tool (WebView2) ngoài Revit: nạp nóng thật bản DLL "901" vào tiến trình đang chạy bản "900", thư mục Addins giả trong HDTOOL_MEM_DIR.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Reflection; using System.Text; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool;
class UpThu : UpdateToolWebForm
{
    public string File; public int LanMo;
    public UpThu() : base(null) { }
    protected override string AskFile(string cur) { return File; }
    protected override void AfterLoad(string note) { LanMo++; Reopen(null, IntPtr.Zero, note); }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        /// Đổi số Version + giờ build ngay trong DLL đã biên dịch (cùng độ dài), khỏi biên dịch thêm lần nữa.
        static string BanSao(string thuMuc, string moi)
        {
            byte[] b = File.ReadAllBytes(typeof(HDToolWeb).Assembly.Location); const string cu = "900 2026-12-24T10:00:00"; int n = 0;
            foreach (Encoding e in new Encoding[] { Encoding.ASCII, Encoding.Unicode }) { byte[] x = e.GetBytes(cu), y = e.GetBytes(moi); for (int i = 0; i + x.Length <= b.Length; i++) { if (b[i] != x[0] || b[i + 1] != x[1]) continue; int k = 0; while (k < x.Length && b[i + k] == x[k]) k++; if (k == x.Length) { Array.Copy(y, 0, b, i, y.Length); n++; } } }
            if (n < 2) throw new Exception("khong thay dau Version trong DLL: " + n);
            string p = Path.Combine(outDir, thuMuc, "HDTOOL.dll"); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, b); return p;
        }
        const string U0 = "const GO=v=>{$('p').value=v;$('p').dispatchEvent(new Event('input'))},T=()=>[$('v').textContent,$('vp').textContent,$('go').textContent,$('go').disabled,$('fi').className].join('|');";
        static async Task Ut(Form w, string ten, string js, string can) { string r = (await JS(w, U0 + js)).Replace("\\u003C", "<"); Ok(ten, r == can, r == can ? null : r + " (can " + can + ")"); }
        static async Task Go(Form w, string p) { await JS(w, U0 + "GO('" + p.Replace("\\", "\\\\") + "')"); await Task.Delay(600); }
        static Form Mo(Assembly a) { Form f = (Form)Activator.CreateInstance(a.GetType("HDTool.CadColorPickerDialog"), BindingFlags.CreateInstance | BindingFlags.OptionalParamBinding | BindingFlags.Public | BindingFlags.Instance, null, new object[] { 4 }, null); f.Text = "HDTOOL - Cửa sổ <b>thử</b>"; f.StartPosition = FormStartPosition.Manual; f.Left = -3000; f.Show(); return f; }
        /// Ribbon giả (RevitAPIUIGia.cs): Cập Nhật Tool thêm nút còn thiếu ở tab HTOOL ART, chạy lại không thêm trùng.
        static string Art(object app)
        {
            List<string> r = new List<string>();
            foreach (dynamic p in ((dynamic)app).GetRibbonPanels("HTOOL ART")) { List<string> s = new List<string>(); foreach (dynamic b in p.GetItems()) s.Add(b.Name.Replace("cmdHDTool", "") + ">" + b.ClassName.Replace("HDTool.", "") + (b.LargeImage != null && b.Image != null && File.Exists(b.AssemblyName) ? "" : " THIEU ICON/DLL")); r.Add(p.Name + ":" + string.Join(",", s)); }
            return string.Join("|", r);
        }
        static void ThuRibbon()
        {
            const string du = "Cửa & Vách Kính:GlassWall>GlassWallCommand|Cầu Thang:Stair>StairCommand";
            Assembly tool = typeof(HDToolWeb).Assembly; Assembly ui = typeof(Autodesk.Revit.UI.UIApplication).Assembly; string dll = tool.Location;
            MethodInfo them = tool.GetType("HDTool.App").GetMethod("EnsureAutoCropButtonDynamic");
            foreach (int ca in new int[] { 0, 1, 2 }) // 0: Revit mở từ trước khi có tab ART; 1: có tab, thiếu nút cầu thang; 2: đủ
            {
                dynamic app = Activator.CreateInstance(ui.GetType("Autodesk.Revit.UI.UIApplication")); Type bd = ui.GetType("Autodesk.Revit.UI.PushButtonData");
                Action<string, string, string, string> nut = (t, p, n, c) => { dynamic pn = app.CreateRibbonPanel(t, p); pn.AddItem((dynamic)Activator.CreateInstance(bd, n, n, dll, c)); };
                app.CreateRibbonTab("HDTOOL"); nut("HDTOOL", "Cơ Điện", "cmdHDToolCadToDuct", "HDTool.CadToDuctCommand");
                if (ca > 0) { app.CreateRibbonTab("HTOOL ART"); nut("HTOOL ART", "Cửa & Vách Kính", "cmdHDToolGlassWall", "HDTool.GlassWallCommand"); }
                if (ca > 1) nut("HTOOL ART", "Cầu Thang", "cmdHDToolStair", "HDTool.StairCommand");
                them.Invoke(null, new object[] { app }); string a = Art(app).Replace(ca > 0 ? " THIEU ICON/DLL" : "~", ""); them.Invoke(null, new object[] { app }); string b = Art(app).Replace(ca > 0 ? " THIEU ICON/DLL" : "~", "");
                Ok("Ribbon HTOOL ART, ca " + ca, a == du && b == du, a + " / lan 2: " + b);
            }
            MethodInfo o = tool.GetType("HDTool.HDToolHotSlots").GetMethod("ResolveClass"); HashSet<string> cap = new HashSet<string>(); int rong = 0;
            for (int i = 0; i < 13; i++) { string c = (string)o.Invoke(null, new object[] { "HDTool.KhongCo" + i }); if (c == null) rong++; else cap.Add(c); }
            Ok("12 o nut trong", cap.Count == 12 && rong == 1, cap.Count + "/" + rong); for (int i = 1; i <= 12; i++) AppDomain.CurrentDomain.SetData("HDTOOL_SLOT_" + i, null);
        }
        public static async void ChayCapNhat(Form run)
        {
            try
            {
                string moi = BanSao("b901", "901 2026-12-24T11:00:00"), cu = BanSao("b899", "899 2026-12-24T09:00:00"), xua = BanSao("bxua", "xxx xxxx-xx-xxTxx:xx:xx"), addins = Path.Combine(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR"), "Addins");
                foreach (string y in new string[] { "2024", "2025" }) { Directory.CreateDirectory(Path.Combine(addins, y, "HDTOOL")); File.Copy(cu, Path.Combine(addins, y, "HDTOOL", "HDTOOL.dll")); }
                string a25 = Path.Combine(addins, "2025", "HDTOOL", "HDTOOL.dll"), a24 = a25.Replace("2025", "2024");
                ThuRibbon();
                Form cuaSo = Mo(typeof(HDToolWeb).Assembly); Stopwatch k = Stopwatch.StartNew(); UpThu w = new UpThu(); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Show(run); while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10); await Task.Delay(400);
                Ok("Cap Nhat Tool len", w.PageReady, null); await Ut(w, "Ban dang chay", "return $('v').textContent+$('vi').textContent", "\"Version 900Bản đang chạy, build 10:00 24/12/2026, nạp khi mở Revit\"");
                await Ut(w, "Cua so cung ban: khong bao cu, chu khong chay HTML", "return [N('#ws li'),N('#ws [data-id]'),N('#ws b'),$('ws').textContent].join('|')", "\"1|0|0|Cửa sổ <b>thử</b>Version 900\"");
                await Go(w, moi); await Ut(w, "File moi hon", "return T()", "\"Version 900|Có bản mới hơn|Cập nhật lên Version 901|false|\""); await Ut(w, "Khong cat chu", CAT.Replace(",.draw p", ",p"), "\"\""); await Anh(w, "sang.png");
                await Go(w, "\"" + cu + "\""); await Ut(w, "File cu hon (dan co ngoac kep): hoi truoc", "const a=T();$('go').click();const b=N('.ask.on');document.querySelector('.ask .btn').click();return a+b", "\"Version 900||Quay về Version 899|false|1\"");
                await Go(w, xua); await Ut(w, "File khong co so Version", "return $('go').textContent+$('fi').textContent.slice(0,22)", "\"Cập nhật lên bản chưa rõ sốbản chưa rõ số, build \"");
                await Go(w, Path.Combine(rv, "RevitAPI.dll")); await Ut(w, "DLL khac", "return $('fi').textContent+$('go').disabled", "\"File này không phải HDTOOL.true\""); string rac = Path.Combine(outDir, "rac.dll"); File.WriteAllText(rac, "x"); await Go(w, rac); await Ut(w, "File rac", "return $('fi').textContent", "\"File này không phải HDTOOL.\""); await Go(w, "D:\\khong co\\x.dll"); await Ut(w, "Khong thay file", "return $('fi').textContent", "\"Không thấy file ở đường dẫn này.\"");
                w.File = moi; await JS(w, "$('p').blur();$('pick').click()"); await Task.Delay(400); await Ut(w, "Chon file", "return $('p').value.endsWith('HDTOOL.dll')+$('go').textContent", "\"trueCập nhật lên Version 901\"");
                await JS(w, "$('go').click()"); Form n = null; k.Restart(); while (n == null && k.ElapsedMilliseconds < 9000) { await Task.Delay(50); foreach (Form f in Application.OpenForms) if (f.GetType().FullName == "HDTool.UpdateToolWebForm") n = f; } await Task.Delay(2200);
                Ok("Nap xong mo lai bang ma moi, dong cua so cu", n != null && n.GetType().Assembly != typeof(HDToolWeb).Assembly && w.IsDisposed && w.LanMo == 1, w.IsDisposed ? w.LanMo + "" : await JS(w, "return $('st').textContent")); if (n == null) { run.Close(); return; }
                await Ut(n, "Cua so moi bao da nap", "return [$('v').textContent,$('vi').textContent.includes('nạp vào Revit lúc'),$('st').textContent].join('|')", "\"Version 901|true|Đã nạp Version 901 cho cả tab HDTOOL và HTOOL ART. Không cần tắt Revit.\""); Ok("Addins 2024, 2025 nhan ban moi", ToolBuild.OfFile(a24).Version == "901" && ToolBuild.OfFile(a25).Version == "901", null);
                Form moiSo = Mo(n.GetType().Assembly); Form cu2 = Mo(typeof(HDToolWeb).Assembly); typeof(Form).GetMethod("OnActivated", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(n, new object[] { EventArgs.Empty }); await Task.Delay(400);
                await Ut(n, "Danh dau cua so chay ban cu", "return [N('#ws li'),N('#ws [data-id]'),$('all').textContent,$('all').hidden].join()", "\"3,2,Đóng 2 cửa sổ bản cũ,false\""); await JS(n, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(200); await Anh(n, "toi.png");
                n.ClientSize = new System.Drawing.Size(760, 480); await Task.Delay(300); await Ut(n, "Khong cat chu 760 x 480", CAT.Replace(",.draw p", ",p"), "\"\""); await JS(n, "document.querySelector('[data-d=\"0\"]').click();$('ws').querySelector('[data-id]').click()"); await Task.Delay(300); Ok("Dong 1 cua so cu", cuaSo.IsDisposed && !cu2.IsDisposed && !moiSo.IsDisposed, null);
                Form ngang = Mo(typeof(HDToolWeb).Assembly); ngang.FormClosing += (s, e) => { e.Cancel = !run.IsDisposed && ngang.Tag == null; }; typeof(Form).GetMethod("OnActivated", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(n, new object[] { EventArgs.Empty }); await Task.Delay(300);
                await JS(n, "$('all').click()"); await Task.Delay(300); Ok("Dong het cua so cu, giu cua so moi", cu2.IsDisposed && !moiSo.IsDisposed, null); await Ut(n, "Cua so khong chiu dong thi bao", "return $('st').textContent", "\"Có lỗi Chưa đóng được: Cửa sổ <b>thử</b>.\""); ngang.Tag = 1; ngang.Close(); moiSo.Close();
                await Go(n, a25); await Ut(n, "File trung ban dang chay", "return T()", "\"Version 901|Mới nhất|Nạp lại|false|\""); await JS(n, "$('go').click()"); await Task.Delay(1500); Ok("Nap tu chinh thu muc Addins khong lam mat DLL", File.Exists(a25) && File.Exists(a24) && Directory.GetFiles(Path.GetDirectoryName(a25)).Length == 1, string.Join(";", Directory.GetFiles(Path.GetDirectoryName(a25))));
                await Ut(n, "Khong ket trang", "return T()+$('st').textContent", "\"Version 901|Mới nhất|Nạp lại|false|Đã nạp Version 901 cho cả tab HDTOOL và HTOOL ART. Không cần tắt Revit.\"");
                using (FileStream giu = new FileStream(a24, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) typeof(ToolHotReloadManager).GetMethod("CopyDll", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { cu, a24 }); Ok("Revit dang giu DLL: doi ten ban cu roi chep", ToolBuild.OfFile(a24).Version == "899" && Directory.GetFiles(Path.GetDirectoryName(a24), "HDTOOL_old_*").Length == 1, null);
                await JS(n, "$('p').focus()"); await Esc(n); Ok("ESC dong ngay khi dang o o nhap", n.IsDisposed, null);
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
