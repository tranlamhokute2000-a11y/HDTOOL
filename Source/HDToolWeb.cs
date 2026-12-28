using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace HDTool
{
    /// <summary>
    /// Cửa ngõ của giao diện WebView2 (V190). Lớp này KHÔNG được nhắc tới kiểu Microsoft.Web.WebView2 nào:
    /// Revit cũ có thể không kèm DLL đó, mọi chỗ đụng tới phải nằm trong HDToolWebRuntime / HDToolWebForm và gọi qua try/catch.
    /// Thiếu DLL hoặc thiếu Runtime -> báo rõ rồi mở form WinForms cũ, không làm văng Revit.
    /// </summary>
    public static class HDToolWeb
    {
        public const string DownloadPage = "https://developer.microsoft.com/microsoft-edge/webview2/";

        private static bool _noticeShown;

        /// <summary>true = lỗi do máy chưa cài Runtime (cài là dùng được); false = Revit này không kèm DLL WebView2.</summary>
        public static bool MissingRuntime { get; private set; }

        /// <summary>Thư mục nhớ lựa chọn (công cụ thử ngoài Revit đặt HDTOOL_MEM_DIR để không đè cấu hình thật).</summary>
        public static string MemDir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR");
                return string.IsNullOrEmpty(d) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL") : d;
            }
        }

        /// <summary>Hồ sơ trình duyệt, tách theo năm Revit (mỗi bản Revit có thể dùng Runtime khác nhau).</summary>
        public static string UserDataDir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR");
                string root = string.IsNullOrEmpty(d) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HDTOOL") : d;
                Match m = Regex.Match(AppDomain.CurrentDomain.BaseDirectory ?? "", @"20\d\d", RegexOptions.RightToLeft);
                return Path.Combine(root, "WebView2", m.Success ? m.Value : "chung");
            }
        }

        public static void Log(string s)
        {
            try
            {
                string test = Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR");
                string dir = !string.IsNullOrEmpty(test) ? test : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HDTOOL", "Logs");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "WebView2.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public static bool Available()
        {
            try { MissingRuntime = !Probe(); return !MissingRuntime; }
            catch (Exception ex) { MissingRuntime = false; Log("Không nạp được DLL WebView2: " + ex.Message); return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Probe() { return HDToolWebRuntime.HasRuntime(); }

        /// <summary>Khởi động ngầm trình duyệt để cửa sổ đầu tiên lên nhanh (nguội khoảng 0,9 giây, đã nạp ngầm 0,2-0,3 giây).
        /// Gọi khi mở Menu hoặc ngay trước hộp chọn file, KHÔNG gọi lúc Revit khởi động (tốn RAM cho người không dùng).</summary>
        public static void Prewarm()
        {
            try { if (Available()) StartKeepAlive(); } catch (Exception ex) { Log("Khởi động ngầm lỗi: " + ex.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartKeepAlive() { HDToolWebRuntime.KeepAlive(); }

        public static void Shutdown()
        {
            try { StopKeepAlive(); } catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StopKeepAlive() { HDToolWebRuntime.Stop(); }

        /// <summary>Tạo cửa sổ WebView2; không chạy được thì trả về hộp báo (lần đầu trong phiên) hoặc form cũ.</summary>
        public static Form CreateForm(Func<Form> web, Func<Form> old)
        {
            if (Available())
            {
                try { return web(); }
                catch (Exception ex) { Log("Tạo cửa sổ WebView2 lỗi: " + ex); return old(); }
            }
            if (_noticeShown) return old();
            _noticeShown = true;
            return new HDToolWebMissingForm(old, MissingRuntime);
        }

        /// <summary>Đọc file HTML / CSS / JS nhúng trong DLL (Build.ps1 nhúng Source\Web\* với tên web.TênFile).</summary>
        public static string Res(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("web." + name))
            {
                if (s == null) throw new FileNotFoundException("Thiếu tài nguyên web." + name);
                using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        /// <summary>Ghép trang hoàn chỉnh: khung chung + nội dung riêng (page.html) + mã riêng (page.js).</summary>
        public static string Page(string page, bool dark)
        {
            string body = Res(page + ".html");
            string icons = body.Contains("<!--icons-->") ? "<script>" + Res("icons.js") + "</script>" : "";
            if (body.Contains("<!--cropsection-->")) icons += "<script>" + Res("cropsection.js") + "</script>";
            if (body.Contains("<!--view3d-->")) icons += "<script>" + Res("view3d.js") + "</script>";
            return "<!DOCTYPE html><html lang=\"vi\"" + (dark ? " class=\"dark\"" : "") + "><head><meta charset=\"utf-8\"><style>" + Res("hdtool.css") + "</style></head><body>"
                + body + "<script>" + Res("hdtool.js") + "</script>" + icons + "<script>" + Res(page + ".js") + "</script></body></html>";
        }
    }

    /// <summary>JSON tối giản hai chiều (không dùng JavaScriptSerializer vì .NET của Revit 2025 không có).</summary>
    public static class HDToolJson
    {
        public static string Write(object o)
        {
            StringBuilder sb = new StringBuilder();
            W(sb, o);
            return sb.ToString();
        }

        private static void W(StringBuilder sb, object o)
        {
            if (o == null) { sb.Append("null"); return; }
            string s = o as string;
            if (s != null)
            {
                sb.Append('"');
                foreach (char c in s)
                {
                    if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                    else if (c < ' ' || c == '\u2028' || c == '\u2029') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                }
                sb.Append('"');
                return;
            }
            if (o is bool) { sb.Append((bool)o ? "true" : "false"); return; }
            System.Collections.IDictionary d = o as System.Collections.IDictionary;
            if (d != null)
            {
                sb.Append('{');
                bool first = true;
                foreach (System.Collections.DictionaryEntry e in d) { if (!first) sb.Append(','); first = false; W(sb, e.Key.ToString()); sb.Append(':'); W(sb, e.Value); }
                sb.Append('}');
                return;
            }
            System.Collections.IEnumerable l = o as System.Collections.IEnumerable;
            if (l != null)
            {
                sb.Append('[');
                bool first = true;
                foreach (object e in l) { if (!first) sb.Append(','); first = false; W(sb, e); }
                sb.Append(']');
                return;
            }
            sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture));
        }

        /// <summary>Object -> Dictionary, mảng -> List, số -> double. Sai cú pháp -> ném FormatException.</summary>
        public static object Read(string s)
        {
            int i = 0;
            object v = R(s, ref i);
            Ws(s, ref i);
            if (i != s.Length) throw new FormatException("JSON thừa ký tự");
            return v;
        }

        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static char At(string s, int i) { if (i >= s.Length) throw new FormatException("JSON bị cụt"); return s[i]; }

        private static object R(string s, ref int i)
        {
            Ws(s, ref i);
            char c = At(s, i);
            if (c == '{')
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                i++; Ws(s, ref i);
                if (At(s, i) == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = Str(s, ref i);
                    Ws(s, ref i);
                    if (At(s, i++) != ':') throw new FormatException("JSON thiếu dấu :");
                    d[k] = R(s, ref i);
                    Ws(s, ref i);
                    char e = At(s, i++);
                    if (e == '}') return d;
                    if (e != ',') throw new FormatException("JSON thiếu dấu ,");
                }
            }
            if (c == '[')
            {
                List<object> l = new List<object>();
                i++; Ws(s, ref i);
                if (At(s, i) == ']') { i++; return l; }
                while (true)
                {
                    l.Add(R(s, ref i));
                    Ws(s, ref i);
                    char e = At(s, i++);
                    if (e == ']') return l;
                    if (e != ',') throw new FormatException("JSON thiếu dấu ,");
                }
            }
            if (c == '"') return Str(s, ref i);
            int j = i;
            while (j < s.Length && ",]} \t\r\n".IndexOf(s[j]) < 0) j++;
            string w = s.Substring(i, j - i);
            i = j;
            if (w == "true") return true;
            if (w == "false") return false;
            if (w == "null") return null;
            return double.Parse(w, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string Str(string s, ref int i)
        {
            if (At(s, i++) != '"') throw new FormatException("JSON thiếu dấu nháy");
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                char c = At(s, i++);
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                c = At(s, i++);
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        At(s, i + 3);
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(c); break;
                }
            }
        }
    }

    /// <summary>Nhớ lựa chọn của từng cửa sổ web: %APPDATA%\HDTOOL\Web_Tên.txt, mỗi dòng khóa=giá trị.</summary>
    public class HDToolWebMemory
    {
        private readonly string _path;
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();

        public HDToolWebMemory(string page)
        {
            _path = Path.Combine(HDToolWeb.MemDir, "Web_" + page + ".txt");
            try
            {
                if (!File.Exists(_path)) return;
                foreach (string line in File.ReadAllLines(_path, Encoding.UTF8))
                {
                    int k = line.IndexOf('=');
                    if (k > 0) Values[line.Substring(0, k)] = line.Substring(k + 1);
                }
            }
            catch { }
        }

        public string Get(string key, string def) { string v; return Values.TryGetValue(key, out v) ? v : def; }

        public void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(key) || key.IndexOf('=') >= 0) return;
            value = (value ?? "").Replace("\r", " ").Replace("\n", " ");
            if (Get(key, null) == value) return;
            Values[key] = value;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                List<string> l = new List<string>();
                foreach (KeyValuePair<string, string> p in Values) l.Add(p.Key + "=" + p.Value);
                File.WriteAllLines(_path, l.ToArray(), Encoding.UTF8);
            }
            catch { }
        }
    }

    /// <summary>Hộp báo khi máy không chạy được WebView2 (WinForms thuần). Hiện 1 lần mỗi phiên Revit, sau đó mở thẳng form cũ.</summary>
    public class HDToolWebMissingForm : HDToolBaseForm
    {
        private readonly Func<Form> _old;

        public HDToolWebMissingForm(Func<Form> old, bool missingRuntime)
        {
            _old = old;
            Text = "HDTOOL - Giao Diện Mới Chưa Dùng Được";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(600, 250);
            Font = new Font("Segoe UI", 9.75f);

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill; t.Padding = new Padding(22, 18, 22, 14); t.ColumnCount = 1; t.RowCount = 3;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label h = new Label();
            h.AutoSize = true; h.Font = new Font("Segoe UI", 12f, FontStyle.Bold); h.Margin = new Padding(0, 0, 0, 8);
            h.Text = missingRuntime ? "Máy này chưa có WebView2 Runtime" : "Bản Revit này không kèm thư viện WebView2";
            Label b = new Label();
            b.Dock = DockStyle.Fill;
            b.Text = missingRuntime
                ? "Giao diện mới của HDTOOL cần thành phần này của Microsoft. Revit và dự án không bị ảnh hưởng.\n\nBấm \"Mở giao diện cũ\" để dùng công cụ ngay bây giờ, hoặc cài WebView2 rồi mở lại công cụ."
                : "Giao diện mới của HDTOOL chạy từ Revit 2024 trở lên. Revit và dự án không bị ảnh hưởng.\n\nBấm \"Mở giao diện cũ\" để dùng công cụ ngay bây giờ.";
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.AutoSize = true; f.Dock = DockStyle.Fill; f.FlowDirection = FlowDirection.RightToLeft; f.WrapContents = false;
            f.Controls.Add(Btn("Đóng", delegate { Close(); }));
            f.Controls.Add(Btn("Mở giao diện cũ", delegate { OpenOld(); }));
            if (missingRuntime) f.Controls.Add(Btn("Mở trang tải của Microsoft", delegate { OpenDownload(); }));
            t.Controls.Add(h, 0, 0); t.Controls.Add(b, 0, 1); t.Controls.Add(f, 0, 2);
            Controls.Add(t);
        }

        private static Button Btn(string text, EventHandler click)
        {
            Button b = new Button();
            b.Text = text; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.Padding = new Padding(12, 5, 12, 5); b.Margin = new Padding(8, 0, 0, 0);
            b.Click += click;
            return b;
        }

        private void OpenOld()
        {
            Form owner = Owner;
            Form f = _old();
            if (owner != null) f.Show(owner); else HDToolModelessHost.ShowModeless(f, Process.GetCurrentProcess().MainWindowHandle);
            Close();
        }

        private void OpenDownload()
        {
            try { ProcessStartInfo p = new ProcessStartInfo(HDToolWeb.DownloadPage); p.UseShellExecute = true; Process.Start(p); }
            catch (Exception ex) { HDToolWeb.Log("Không mở được trang tải: " + ex.Message); }
        }
    }
}
