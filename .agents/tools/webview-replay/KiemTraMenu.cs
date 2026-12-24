// Kiểm tra trang Menu WebView2 ngoài Revit: dùng đúng trang và dữ liệu thật (HDToolMenuWebForm.Data), chỉ thay phần mở công cụ (cần Revit).
using System; using System.Collections.Generic; using System.Diagnostics; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool;
class MenuThu : HDToolWebForm
{
    public readonly List<string> Mo = new List<string>();
    public MenuThu() : base("menu", "HDTOOL - Menu", new System.Drawing.Size(1180, 760), null) { }
    protected override void OnPageReady() { Post(HDToolMenuWebForm.Data("MẶT BẰNG <b>TẦNG 3</b>, tỷ lệ 1:100")); HDToolWeb.Prewarm(); }
    protected override void OnPageMessage(string t, Dictionary<string, object> m) { if (t == "open") Mo.Add(m["k"] as string); }
}
partial class KiemTraWeb
{
    static partial class Web
    {
        static async Task Phim(Form f, string key, int vk, int mod)
        {
            string ch = key.Length == 1 && mod == 0 ? ",\"text\":\"" + key + "\"" : "";
            Task cho = V(f).CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent", "{\"type\":\"" + (ch == "" ? "rawKeyDown" : "keyDown") + "\",\"key\":\"" + key + "\",\"windowsVirtualKeyCode\":" + vk + ",\"modifiers\":" + mod + ch + "}");
            await Task.Delay(150);
        }
        /// <summary>Chỉ mở Menu trên hồ sơ trình duyệt mới tinh, để chạy lặp nhiều lần (LapMo.ps1).</summary>
        public static async void ChayLen(Form run, bool dong)
        {
            Stopwatch k = Stopwatch.StartNew(); MenuThu w = new MenuThu(); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; string ai = ""; w.FormClosing += (s, e) => { if (ai == "") ai = " | dong boi " + e.CloseReason + " " + new StackTrace().ToString().Replace("\r\n", " ").Substring(0, 400); };
            w.Show(run);
            if (dong) { while (!((string)typeof(HDToolWebForm).GetField("_steps", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(w)).Contains("moi truong")) await Task.Delay(1); w.Close(); } // gia lap nguoi dung an ESC luc dang khoi tao
            while (!w.PageReady && k.ElapsedMilliseconds < 9000) await Task.Delay(10);
            Ok("len", w.PageReady, (w.IsDisposed ? "da dong; " : "") + k.ElapsedMilliseconds + " ms; " + typeof(HDToolWebForm).GetField("_steps", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(w) + (w.PageReady ? "" : ai));
            HDToolWeb.Shutdown(); run.Close();
        }
        public static async void ChayMenu(Form run)
        {
            try
            {
                HDToolRecent.Touch("duct"); HDToolRecent.Touch("viewshot");
                Stopwatch k = Stopwatch.StartNew(); MenuThu w = new MenuThu(); w.StartPosition = FormStartPosition.Manual; w.Left = -3000; w.Show(run);
                while (!w.PageReady && k.ElapsedMilliseconds < 20000) await Task.Delay(10);
                Ok("Menu len (nguoi)", w.PageReady, k.ElapsedMilliseconds + " ms, gom ca lan dau nap WinForms"); await Task.Delay(500);
                int n = 0; foreach (HDToolMenuGroup g in HDToolMenuCatalog.Groups) n += g.Tools.Length;
                Ok("Du cong cu va nhom", await JS(w, "return N('.tool')+','+N('#nav [data-g]')+','+N('#nav [data-k]')") == "\"" + n + "," + (HDToolMenuCatalog.Groups.Length + 1) + ",2\"", n + " cong cu, 2 gan day");
                Ok("Moi cong cu co icon rieng", await JS(w, "const m=document.querySelector('#nav [data-g=\"-1\"] svg').innerHTML;return [...document.querySelectorAll('.tool')].filter(x=>x.querySelector('svg').innerHTML==m||!x.querySelector('svg').innerHTML).map(x=>x.dataset.k).join()") == "\"\"", null);
                Ok("Ten view co ky tu HTML khong chay", await JS(w, "return N('.sub b')==0&&$('pm').querySelector('.sub').textContent=='Mở từ view: MẶT BẰNG <b>TẦNG 3</b>, tỷ lệ 1:100'") == "true", await JS(w, "return $('pm').querySelector('.sub').textContent"));
                Ok("Ten cong cu cung hang thi thang nhau", await JS(w, "const r={};for(const x of document.querySelectorAll('.tool')){const y=x.getBoundingClientRect().top;(r[y]=r[y]||new Set).add(Math.round(x.querySelector('b').getBoundingClientRect().top))}return Object.values(r).every(v=>v.size==1)") == "true", null);
                await Anh(w, "sang.png");
                string cat = "const r=[];for(const x of document.querySelectorAll('button,.tool b,.tool small,h2,h3,.crumb,.nav span'))if(x.offsetParent&&x.scrollWidth>x.clientWidth+1&&getComputedStyle(x).display!='inline')r.push(x.innerText);const p=$('pm');return r.concat(p.scrollWidth>p.clientWidth?['cuon ngang']:[]).join('; ')";
                string c1 = await JS(w, cat); w.ClientSize = new System.Drawing.Size(760, 480); await Task.Delay(300); string c2 = await JS(w, cat); w.ClientSize = new System.Drawing.Size(1180, 760); await Task.Delay(300);
                Ok("Khong cat chu o 1180 va 760", c1 == "\"\"" && c2 == "\"\"", c1 + c2);
                await JS(w, "document.querySelector('.tool[data-k=\"sheetsync\"]').click();document.querySelector('.tool[data-k=\"sheetsync\"]').click()"); await Task.Delay(200);
                Ok("Bam dup chi mo 1 lan", string.Join(",", w.Mo.ToArray()) == "sheetsync", string.Join(",", w.Mo.ToArray())); await Task.Delay(1500);
                await JS(w, "document.querySelector('#nav [data-g=\"2\"]').click()"); Ok("Chon nhom Co Dien", await JS(w, "return N('.tool')+$('pm').querySelector('h2').textContent") == "\"" + HDToolMenuCatalog.Groups[2].Tools.Length + "Cơ Điện\"", null);
                await JS(w, "document.querySelector('#nav [data-g=\"-1\"]').click()"); w.Mo.Clear(); await Phim(w, "2", 50, 0);
                Ok("Phim 2 mo cong cu thu 2", w.Mo.Count == 1 && w.Mo[0] == HDToolMenuCatalog.Groups[0].Tools[1][0], null); await Task.Delay(1500);
                await Phim(w, "g", 71, 0); await JS(w, "$('q').value='ong gio';$('q').dispatchEvent(new Event('input'))");
                Ok("Go chu nhay vao o tim, tim khong dau", await JS(w, "return document.activeElement.id+' '+[...document.querySelectorAll('.tool')].map(x=>x.dataset.k).join()") == "\"q cad2duct,mepopening,duct\"", await JS(w, "return document.activeElement.id+' '+[...document.querySelectorAll('.tool')].map(x=>x.dataset.k).join()"));
                w.Mo.Clear(); await Phim(w, "Enter", 13, 0); Ok("Enter mo cong cu dau tien", w.Mo.Count == 1 && w.Mo[0] == "cad2duct", null);
                await JS(w, "$('q').value='xyz';$('q').dispatchEvent(new Event('input'));$('pm').focus()"); Ok("Khong thay thi bao ro", await JS(w, "return N('.empty')") == "1", null);
                await Phim(w, "f", 70, 2); Ok("Ctrl+F vao o tim", await JS(w, "return document.activeElement.id") == "\"q\"", null);
                await JS(w, "$('q').value='';$('q').dispatchEvent(new Event('input'));document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(400); await Anh(w, "toi.png");
                await Esc(w); Ok("ESC dong Menu", w.IsDisposed, null);
                HDToolWebForm s = await Mo(run, Items(60), "Mo cong cu sau Menu", 900); s.Close();
                HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
