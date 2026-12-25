// Kiểm tra khung WebView2 + Cập Nhật Danh Mục ngoài Revit. Tham số: <chế độ: day|thieu> <thư mục kết quả> <thư mục Revit>
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Reflection; using System.Text; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool;
partial class KiemTraWeb
{
    static StringBuilder log = new StringBuilder(); static int sai; static string outDir, rv;
    static void Ok(string n, bool v, string extra) { if (!v) sai++; log.AppendLine((v ? "dung  " : "SAI   ") + n + (extra == null ? "" : "  [" + extra + "]")); }
    [STAThread] static int Main(string[] a)
    {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
        outDir = a[1]; rv = a[2];
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e) { string n = e.Name.Split(',')[0]; if (n.StartsWith("Microsoft.Web")) return null; string p = Path.Combine(rv, n + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Application.EnableVisualStyles();
        Form run = new Form(); run.ShowInTaskbar = false; run.StartPosition = FormStartPosition.Manual; run.Left = -4000;
        run.Shown += delegate { Chay(a[0], run); };
        Timer t = new Timer(); t.Interval = 50000; t.Tick += delegate { t.Stop(); Ok("het gio", false, null); run.Close(); }; t.Start();
        Application.Run(run);
        File.WriteAllText(Path.Combine(outDir, "kq.txt"), log.ToString(), Encoding.UTF8);
        return sai;
    }
    static void Chay(string mode, Form run) { try { if (mode.StartsWith("cad")) Web.ChayTuCad(run, mode); else if (mode == "day") Web.Chay(run); else if (mode == "menu") Web.ChayMenu(run); else if (mode == "ds") Web.ChayDanhMuc(run); else if (mode == "kl") Web.ChayKhoiLuong(run); else if (mode == "can") Web.ChayCanChinh(run); else if (mode == "layer") Web.ChayLayer(run); else if (mode == "fam") Web.ChayFamily(run); else if (mode == "head") Web.ChayDauTruc(run); else if (mode == "lo") Web.ChayLo(run); else if (mode == "anh") Web.ChayAnh(run); else if (mode == "kho") Web.ChayKhoAnh(run); else if (mode == "kinh") Web.ChayKinh(run); else if (mode == "thang") Web.ChayThang(run); else if (mode == "thanghinh") Web.ChayThangHinh(run); else if (mode == "up") Web.ChayCapNhat(run); else if (mode == "len" || mode == "dong") Web.ChayLen(run, mode == "dong"); else Thieu(run); } catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); run.Close(); } }

    static List<SheetUpdateItem> Items(int n)
    {
        List<SheetUpdateItem> l = new List<SheetUpdateItem>();
        for (int i = 0; i < n; i++)
        {
            SheetUpdateItem it = new SheetUpdateItem(); it.SheetNumber = "M-" + (101 + i); it.CurrentSheetName = "MẶT BẰNG ỐNG GIÓ TẦNG " + (i + 1);
            int k = i % 3;
            it.NewSheetName = k == 0 ? "MẶT BẰNG CẤP GIÓ TƯƠI TẦNG " + (i + 1) : it.CurrentSheetName; it.CurrentRevision = "A"; it.NewRevision = k == 0 ? "B" : "A";
            it.Status = k == 0 ? SheetUpdateStatus.Changed : k == 1 ? SheetUpdateStatus.Unchanged : SheetUpdateStatus.NotFound; it.IsSelected = k == 0; it.Note = k == 0 ? "Đổi tên bản vẽ, Đổi Rev" : "";
            l.Add(it);
        }
        l[0].NewSheetName = "<img src=x onerror=\"document.title='HONG'\"> \"A & B\"";
        return l;
    }

    static void Thieu(Form run)
    {
        int loi = 0; try { typeof(HDToolWeb).Assembly.GetTypes(); } catch (ReflectionTypeLoadException ex) { foreach (Exception x in ex.LoaderExceptions) if (x.Message.Contains("WebView2")) { loi++; log.AppendLine("      GetTypes: " + x.Message.Substring(0, Math.Min(90, x.Message.Length))); } }
        log.AppendLine("      so kieu khong nap duoc vi thieu WebView2: " + loi);
        HDToolWeb.Prewarm(); Ok("Khoi dong ngam khong vang", true, null); Ok("Thieu DLL khong lam hong quet kieu", loi == 0, null);
        Form f = SheetSyncWebForm.Create(null, Items(6), null);
        Ok("Lan dau hien hop bao", f is HDToolWebMissingForm, f.GetType().Name + ", thieu Runtime = " + HDToolWeb.MissingRuntime);
        f.StartPosition = FormStartPosition.Manual; f.Left = -3000; f.Show(run); Application.DoEvents();
        using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(outDir, "hopbao.png")); }
        List<Button> bs = new List<Button>(); Quet(f, bs); foreach (Button b in bs) if (b.Text.StartsWith("Mở giao diện")) { b.PerformClick(); break; }
        Application.DoEvents();
        Form cu = null; foreach (Form x in Application.OpenForms) if (x is UpdateSheetListPreviewForm) cu = x;
        Ok("Nut mo giao dien cu", cu != null && f.IsDisposed, null); if (cu != null) cu.Close();
        Form g = SheetSyncWebForm.Create(null, Items(6), null); Ok("Lan sau mo thang form cu", g is UpdateSheetListPreviewForm, g.GetType().Name); g.Dispose();
        run.Close();
    }
    static void Quet(Control c, List<Button> l) { foreach (Control x in c.Controls) { if (x is Button) l.Add((Button)x); Quet(x, l); } }

    static partial class Web
    {
        static Microsoft.Web.WebView2.WinForms.WebView2 V(Form f) { foreach (Control c in f.Controls) if (c is Microsoft.Web.WebView2.WinForms.WebView2) return (Microsoft.Web.WebView2.WinForms.WebView2)c; return null; }
        static async Task<string> JS(Form f, string s) { return await V(f).CoreWebView2.ExecuteScriptAsync("(()=>{const D=(e,t,o)=>e.dispatchEvent(new MouseEvent(t,Object.assign({bubbles:true,cancelable:true,button:0,buttons:1},o))),TR=i=>$('tb').children[i],N=s=>document.querySelectorAll(s).length;" + s + "})()"); }
        static async Task Esc(Form f) { try { Task cho = V(f).CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent", "{\"type\":\"rawKeyDown\",\"key\":\"Escape\",\"code\":\"Escape\",\"windowsVirtualKeyCode\":27}"); } catch { } /* khong doi: cua so dong giua chung thi loi goi khong tra ve */ await Task.Delay(400); }
        static async Task<HDToolWebForm> Mo(Form run, List<SheetUpdateItem> l, string ten, int max)
        {
            Stopwatch k = Stopwatch.StartNew(); Form f = SheetSyncWebForm.Create(null, l, null);
            Ok(ten + ": dung ban WebView2", f is HDToolWebForm, f.GetType().Name); HDToolWebForm w = (HDToolWebForm)f;
            w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Show(run);
            while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10);
            Ok(ten + ": trang len", w.PageReady && k.ElapsedMilliseconds < max, k.ElapsedMilliseconds + " ms"); await Task.Delay(500); return w;
        }
        static async Task Anh(Form f, string n) { using (FileStream s = File.Create(Path.Combine(outDir, n))) await V(f).CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, s); }
        public static async void Chay(Form run)
        {
            try
            {
                string j = "{\"t\":\"a\\u0110\\n\\\"b\",\"l\":[1,-2.5,true,null,[],{}]}"; Dictionary<string, object> d = (Dictionary<string, object>)HDToolJson.Read(j);
                Ok("JSON hai chieu", (string)d["t"] == "aĐ\n\"b" && HDToolJson.Write(HDToolJson.Read(HDToolJson.Write(d))) == HDToolJson.Write(d), null);
                int hong = 0; foreach (string s in new string[] { "{", "[1,", "\"a", "{\"a\"1}", "", "1 2", "\"\\u12" }) try { HDToolJson.Read(s); } catch (FormatException) { hong++; } catch (Exception) { }
                Ok("JSON hong bi tu choi", hong == 7, hong.ToString());
                Stopwatch k = Stopwatch.StartNew(); Form nong = new Form(); nong.Controls.Add(new Panel()); log.AppendLine("      WinForms cua tien trinh thu nap lan dau (Revit da nap san): " + k.ElapsedMilliseconds + " ms"); k.Restart(); HDToolWeb.Available(); long co = k.ElapsedMilliseconds; HDToolWeb.Prewarm(); long nen = k.ElapsedMilliseconds; Ok("Khoi dong ngam it giu luong giao dien", nen < 500, nen + " ms, rieng buoc do Runtime " + co + " ms"); await Task.Delay(int.Parse(Environment.GetEnvironmentVariable("CHO_NGAM") ?? "4000"));
                List<SheetUpdateItem> l = Items(60); HDToolWebForm w = await Mo(run, l, "Lan 1 (sau khoi dong ngam)", 2000);
                Ok("20 dong co thay doi, tich san", await JS(w, "return N('#tb tr')+','+N('#tb input:checked')") == "\"20,20\"", null);
                Ok("Ten co the HTML khong chay", await JS(w, "return N('#tb img')+document.title") == "\"0\"", null);
                await Anh(w, "sang.png");
                Ok("Shift chon dai, tich ca vung", await JS(w, "$('none').click();D(TR(1).children[2],'mousedown');D(TR(5).children[2],'mousedown',{shiftKey:true});D(TR(3).children[0],'mousedown');return N('#tb tr.sel')+','+N('#tb input:checked')") == "\"5,5\"", null);
                Ok("Ctrl+A, phim cach", await JS(w, "const K=(k,o)=>$('sc').dispatchEvent(new KeyboardEvent('keydown',Object.assign({key:k,bubbles:true,cancelable:true},o)));K('a',{ctrlKey:true});K(' ');return N('#tb tr.sel')+','+N('#tb input:checked')") == "\"20,20\"", null);
                Ok("Khong cat chu", await JS(w, "return [...document.querySelectorAll('button,th,.pill,.crumb')].filter(x=>x.offsetParent&&x.scrollWidth>x.clientWidth+1).length") == "0", null);
                await JS(w, "$('go').click()"); await Esc(w); Ok("ESC trong hop hoi chi dong hop hoi", !w.IsDisposed && await JS(w, "return N('.ask.on')") == "0", null);
                await JS(w, "$('go').click();document.querySelector('.ask .pri').click()"); await Task.Delay(600);
                string st = await JS(w, "return $('st').textContent+(document.body.classList.contains('busy')?' BAN':'')"); Ok("Ngoai Revit: bao chua ghi duoc, het ban", st.Contains("Chưa ghi được") && !st.Contains("BAN"), st);
                BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Instance; Type ty = typeof(SheetSyncWebForm);
                foreach (SheetUpdateItem it in l) if (it.Status == SheetUpdateStatus.Changed && it.SheetNumber != "M-104") ty.GetMethod("MarkDone", bf).Invoke(w, new object[] { it }); else if (it.SheetNumber == "M-104") it.Note = "Revit không cho đổi Rev";
                ty.GetMethod("SendRows", bf).Invoke(w, new object[] { "done", SheetSyncWebForm.Summary(19, 1) }); await Task.Delay(400);
                st = await JS(w, "return N('.pill.ok')+'|'+$('st').textContent+'|'+$('go').textContent+'|'+TR(1).innerText"); Ok("Ghi xong: 19 dong xong, 1 dong bao ly do", st.StartsWith("\"19|Đã cập nhật 19 bản vẽ. 1 bản vẽ chưa đổi được hết") && st.Contains("|Cập nhật 1 bản vẽ vào Revit|") && st.Contains("Revit không cho đổi Rev"), null);
                await JS(w, "document.querySelector('[data-d=\"1\"]').click();document.querySelector('[data-f=all]').click()"); await Task.Delay(500);
                Ok("Doi nen Toi, dong bo C#", HDToolTheme.MacDark && File.ReadAllText(Path.Combine(HDToolWeb.MemDir, "theme.txt")) == "dark", null); await Anh(w, "toi.png");
                Stopwatch q = Stopwatch.StartNew(); await Esc(w); Ok("ESC dong cua so", w.IsDisposed, null);
                HDToolWebMemory m = new HDToolWebMemory("sheetsync"); Ok("Nho the loc va co cua so", m.Get("loc", "") == "all" && m.Get("w", "") == "1180" && m.Get("h", "") == "720", m.Get("loc", "") + " " + m.Get("w", "") + "x" + m.Get("h", ""));
                HDToolTheme.SetDark(false);
                w = await Mo(run, Items(900), "Lan 2, 900 ban ve", 2500); Ok("Mo lai dung the loc da nho", await JS(w, "return N('#tb tr')") == "900", null); w.Close();
                int n = 0; foreach (Process p in Process.GetProcessesByName("msedgewebview2")) n++; log.AppendLine("      tien trinh msedgewebview2 tren may: " + n);
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
