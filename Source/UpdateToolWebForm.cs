using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.UI;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Số Version và giờ build của một HDTOOL.dll (đang chạy hoặc trên ổ đĩa). Build.ps1 ghi "195 2026-12-24T11:33:05" vào AssemblyInformationalVersion.</summary>
    public class ToolBuild
    {
        public string Stamp = "", Version = "", Error;
        public DateTime? Built;

        private void Parse(string s)
        {
            string[] p = (s ?? "").Trim().Split(' ');
            DateTime d;
            if (p.Length != 2 || !DateTime.TryParseExact(p[1], "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return;
            Stamp = s.Trim(); Version = p[0]; Built = d;
        }

        public static ToolBuild Of(Assembly a)
        {
            ToolBuild b = new ToolBuild();
            object[] at = a.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
            if (at.Length > 0) b.Parse(((AssemblyInformationalVersionAttribute)at[0]).InformationalVersion);
            if (b.Version == "") // bản trước V195 chỉ có số Version trong tài nguyên
                using (Stream s = a.GetManifestResourceStream("version.txt")) if (s != null) using (StreamReader r = new StreamReader(s)) b.Version = r.ReadToEnd().Trim();
            return b;
        }

        /// <summary>Đọc thông tin file, không nạp DLL vào Revit.</summary>
        public static ToolBuild OfFile(string path)
        {
            ToolBuild b = new ToolBuild();
            try
            {
                if (string.IsNullOrEmpty(path)) b.Error = "Chưa có file HDTOOL.dll. Bấm Chọn file.";
                else if (!File.Exists(path)) b.Error = "Không thấy file ở đường dẫn này.";
                else if (!AssemblyName.GetAssemblyName(path).Name.Equals("HDTOOL", StringComparison.OrdinalIgnoreCase)) b.Error = "File này không phải HDTOOL.";
                else
                {
                    b.Parse(FileVersionInfo.GetVersionInfo(path).ProductVersion);
                    if (b.Built == null) b.Built = File.GetLastWriteTime(path);
                }
            }
            catch (BadImageFormatException) { b.Error = "File này không phải HDTOOL."; }
            catch (Exception ex) { b.Error = "Không đọc được file: " + ex.Message; }
            return b;
        }
    }

    /// <summary>Cập Nhật Tool (V195, mẫu PreviewStudio/HDTool_CapNhatTool.html): bản đang chạy, file cập nhật, các cửa sổ còn chạy bản cũ.
    /// Nạp xong thì mở lại chính cửa sổ này bằng mã mới.</summary>
    public class UpdateToolWebForm : HDToolWebForm
    {
        private static Form _instance;
        private readonly Dictionary<string, Form> _wins = new Dictionary<string, Form>();
        private string _path, _note;
        private int _next;

        /// <summary>Tên và tham số giữ nguyên: bản cũ gọi sang bản mới qua Reflection (Reopen).</summary>
        public static void Open(UIApplication app, IntPtr hwnd, string note)
        {
            HDToolModelessHost.EnsureInitialized();
            if (note != null) AddNewButtons(app); // vừa nạp bản mới: chạy bằng mã mới nên biết hết nút mới
            if (_instance != null && !_instance.IsDisposed)
            {
                UpdateToolWebForm w = _instance as UpdateToolWebForm;
                if (w != null) w.Send();
                HDToolModelessHost.ShowModeless(_instance, hwnd);
                return;
            }
            Func<Form> old = delegate { return new UpdateToolForm(app); };
            Form f = HDToolWeb.CreateForm(delegate { UpdateToolWebForm n = new UpdateToolWebForm(old); n._note = note; return n; }, old);
            _instance = f;
            f.FormClosed += delegate { if (_instance == f) _instance = null; };
            HDToolModelessHost.ShowModeless(f, hwnd);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddNewButtons(UIApplication app)
        {
            try { App.EnsureAutoCropButtonDynamic(app); } catch (Exception ex) { HDToolWeb.Log("Thêm nút mới lỗi: " + ex); }
        }

        protected UpdateToolWebForm(Func<Form> old) : base("updatetool", "HDTOOL - Cập Nhật Tool", new Size(760, 560), old) { }

        protected override void OnPageReady()
        {
            if (_path == null) { FileInfo f = ToolHotReloadManager.FindLatestBuildDll(); _path = f == null ? "" : f.FullName; }
            Send();
            if (_note != null) Say(_note, false);
        }

        /// <summary>Quay lại cửa sổ: có thể vừa build bản mới hoặc vừa đóng / mở cửa sổ khác.</summary>
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (PageReady) Send(); }

        private static Assembly Running { get { return ToolHotReloadManager.ActiveAssembly ?? Assembly.GetExecutingAssembly(); } }

        private void Send()
        {
            if (!PageReady) return;
            Assembly run = Running;
            ToolBuild r = ToolBuild.Of(run), f = ToolBuild.OfFile(_path);
            Dictionary<string, object> d = New("st"), o = New(null);
            o["v"] = r.Version; o["b"] = Time(r.Built); o["at"] = ToolHotReloadManager.ActiveAssembly != null && ToolHotReloadManager.ActiveTime != null ? ToolHotReloadManager.ActiveTime.Value.ToString("HH:mm") : "";
            d["run"] = o;
            o = New(null); o["p"] = _path; o["ok"] = f.Error == null; o["m"] = f.Error;
            if (f.Error == null)
            {
                bool same = f.Stamp != "" && f.Stamp == r.Stamp;
                o["v"] = f.Version; o["b"] = Time(f.Built); o["kb"] = (new FileInfo(_path).Length / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " MB";
                o["same"] = same; o["older"] = !same && r.Built != null && f.Built < r.Built;
            }
            d["file"] = o;
            List<object> l = new List<object>();
            Dictionary<string, Form> now = new Dictionary<string, Form>();
            foreach (Form w in Windows())
            {
                string id = null;
                foreach (KeyValuePair<string, Form> p in _wins) if (p.Value == w) id = p.Key;
                if (id == null) id = "w" + ++_next;
                now[id] = w;
                ToolBuild b = ToolBuild.Of(w.GetType().Assembly);
                o = New(null); o["id"] = id; o["n"] = Title(w.Text); o["v"] = b.Version; o["old"] = IsOld(w, run, r);
                l.Add(o);
            }
            _wins.Clear(); foreach (KeyValuePair<string, Form> p in now) _wins[p.Key] = p.Value;
            d["wins"] = l;
            Post(d);
        }

        private static bool IsOld(Form w, Assembly run, ToolBuild r) { Assembly a = w.GetType().Assembly; return a != run && (r.Stamp == "" || ToolBuild.Of(a).Stamp != r.Stamp); }
        private static string Title(string s) { s = (s ?? "").Trim(); return s.StartsWith("HDTOOL - ", StringComparison.OrdinalIgnoreCase) ? s.Substring(9) : s; }
        private static string Time(DateTime? d) { return d == null ? "chưa rõ" : d.Value.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture); }
        private static Dictionary<string, object> New(string t) { Dictionary<string, object> d = new Dictionary<string, object>(); if (t != null) d["t"] = t; return d; }

        /// <summary>Cửa sổ HDTOOL đang hiện, của mọi bản đã nạp trong phiên Revit này.</summary>
        private List<Form> Windows()
        {
            List<Form> l = new List<Form>();
            foreach (Form f in Application.OpenForms)
                if (f != this && !f.IsDisposed && f.Visible && Title(f.Text) != "" && (f.GetType().Namespace ?? "").StartsWith("HDTool", StringComparison.Ordinal)) l.Add(f);
            return l;
        }

        private void Say(string text, bool bad) { Dictionary<string, object> d = New("say"); d["m"] = text; d["bad"] = bad; Post(d); }

        protected override void OnPageMessage(string type, Dictionary<string, object> m)
        {
            try
            {
                switch (type)
                {
                    case "path": _path = ((m["v"] as string) ?? "").Trim().Trim('"'); Send(); break;
                    case "pick": string p = AskFile(_path); if (p != null) { _path = p; Send(); } break;
                    case "shut": Shut((List<object>)m["ids"]); break;
                    case "load": LoadNew(); break;
                }
            }
            catch (Exception ex) { HDToolWeb.Log("Cập nhật tool, " + type + " lỗi: " + ex); Say("Chưa làm được: " + ex.Message, true); }
        }

        private void Shut(List<object> ids)
        {
            int n = 0;
            List<string> left = new List<string>();
            foreach (object i in ids)
            {
                Form f;
                if (!_wins.TryGetValue((string)i, out f)) continue;
                string t = Title(f.Text);
                try { f.Close(); } catch (Exception ex) { HDToolWeb.Log("Đóng cửa sổ cũ lỗi: " + ex); }
                if (f.IsDisposed || !f.Visible) n++; else left.Add(t);
            }
            Send();
            Say(left.Count == 0 ? "Đã đóng " + n + " cửa sổ bản cũ." : "Chưa đóng được: " + string.Join(", ", left.ToArray()) + ".", left.Count > 0);
            Activate();
        }

        private void LoadNew()
        {
            ToolBuild b = ToolBuild.OfFile(_path);
            string msg = b.Error;
            if (msg != null || !ToolHotReloadManager.ReloadAssembly(_path, out msg)) { Send(); Say(System.Text.RegularExpressions.Regex.Replace(msg, @"\s*[\r\n]+\s*", " "), true); return; }
            msg = "Đã nạp " + (b.Version == "" ? "bản build " + Time(b.Built) : "Version " + b.Version) + " cho cả tab HDTOOL và HTOOL ART. Không cần tắt Revit.";
            Send(); Say(msg, false);
            AfterLoad(msg);
        }

        /// <summary>Mở lại cửa sổ này bằng mã vừa nạp. Bản cũ hơn V195 không có lớp này thì cửa sổ hiện tại ở lại.</summary>
        protected void Reopen(UIApplication app, IntPtr hwnd, string note)
        {
            Type t = ToolHotReloadManager.ActiveAssembly.GetType("HDTool.UpdateToolWebForm");
            MethodInfo open = t == null ? null : t.GetMethod("Open", new Type[] { typeof(UIApplication), typeof(IntPtr), typeof(string) });
            if (open == null) return;
            open.Invoke(null, new object[] { app, hwnd, note });
            if (t != typeof(UpdateToolWebForm)) Close();
        }

        // ---- Chỗ đụng Revit và Windows: công cụ thử thay được ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void AfterLoad(string note)
        {
            if (HDToolModelessHost.ExEvent == null) return; // đã nạp xong, chỉ không mở lại được cửa sổ
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                try
                {
                    App.EnsureAutoCropButtonDynamic(app);
                    App.EnsureFamilyPaletteButtonDynamic(app);
                    if (!IsDisposed) Reopen(app, app.MainWindowHandle, note);
                }
                catch (Exception ex) { HDToolWeb.Log("Mở lại sau cập nhật lỗi: " + ex); }
            });
        }

        protected virtual string AskFile(string cur)
        {
            using (OpenFileDialog f = new OpenFileDialog())
            {
                f.Title = "Chọn File HDTOOL.dll"; f.Filter = "HDTOOL (*.dll)|*.dll"; f.RestoreDirectory = true;
                try { string d = Path.GetDirectoryName(cur); if (Directory.Exists(d)) f.InitialDirectory = d; } catch { }
                return f.ShowDialog(this) == DialogResult.OK ? f.FileName : null;
            }
        }
    }
}
