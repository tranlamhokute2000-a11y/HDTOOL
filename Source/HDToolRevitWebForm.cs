using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>
    /// Khung chung cho cửa sổ WebView2 làm việc với một dự án Revit (V198): mỗi công cụ một cửa sổ, mở lại thì làm mới,
    /// chạy lệnh trong ExternalEvent đúng dự án, mọi lệnh đều trả lời để trang không kẹt.
    /// Hàm virtual KHÔNG được có kiểu RevitAPIUI trong chữ ký (công cụ thử ngoài Revit không nạp được DLL đó).
    /// </summary>
    public abstract class HDToolRevitWebForm : HDToolWebForm
    {
        private static readonly Dictionary<string, Form> Opened = new Dictionary<string, Form>();
        protected static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        protected Document Doc;
        protected bool Busy;

        protected HDToolRevitWebForm(string page, string title, Size size, Func<Form> old) : base(page, title, size, old) { }

        /// <summary>Mở hoặc đưa cửa sổ đang mở lên trước. Gọi trong lệnh Ribbon hoặc ExternalEvent.</summary>
        protected static void OpenOne(string key, IntPtr hwnd, Func<Form> create, Func<Form> old)
        {
            HDToolModelessHost.EnsureInitialized();
            Form f;
            if (Opened.TryGetValue(key, out f) && f != null && !f.IsDisposed)
            {
                HDToolRevitWebForm w = f as HDToolRevitWebForm;
                if (w != null) { HDToolModelessHost.ShowModeless(f, hwnd); if (w.PageReady && !w.Busy) w.Reopen(); return; }
                f.Close(); // giao diện cũ gắn với dự án lúc mở
            }
            f = HDToolWeb.CreateForm(create, old);
            Opened[key] = f;
            Form g = f;
            f.FormClosed += delegate { Form x; if (Opened.TryGetValue(key, out x) && x == g) Opened.Remove(key); };
            HDToolModelessHost.ShowModeless(f, hwnd);
        }

        // ---------- Phần lớp con làm ----------

        /// <summary>Trang vừa lên: đọc Revit rồi gửi dữ liệu. Dùng Do(true, ...).</summary>
        protected abstract void Begin();
        /// <summary>Bấm lại nút Ribbon khi đang mở.</summary>
        protected virtual void Reopen() { Begin(); }
        protected abstract void Command(string type, Dictionary<string, object> m);

        protected override void OnPageReady() { Begin(); }
        protected override void OnPageMessage(string type, Dictionary<string, object> m)
        {
            try { Command(type, m); }
            catch (Exception ex) { HDToolWeb.Log(Text + ", lệnh " + type + " lỗi: " + ex); Say("Chưa làm được: " + ex.Message, true); }
        }

        // ---------- Trợ giúp ----------

        protected static object[] L(params object[] a) { return a; }
        protected static Dictionary<string, object> O(params object[] a)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < a.Length; i += 2) d[(string)a[i]] = a[i + 1];
            return d;
        }
        protected static string Txt(object v) { return v == null ? "" : v is double ? ((double)v).ToString("0.###", Inv) : v.ToString(); }
        protected static string Str(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) ? Txt(v) : ""; }
        protected static bool Yes(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && (v is bool ? (bool)v : Txt(v) == "1"); }
        protected static List<string> Texts(Dictionary<string, object> m, string k)
        {
            List<string> l = new List<string>(); object v;
            IEnumerable e = m.TryGetValue(k, out v) && !(v is string) ? v as IEnumerable : null;
            if (e != null) foreach (object x in e) l.Add(Txt(x));
            return l;
        }
        protected static bool Num(string s, out double v)
        {
            v = 0;
            return !string.IsNullOrEmpty(s) && double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }
        protected static string Clean(string m)
        {
            m = Regex.Replace((m ?? "").Trim(), @"\s*[\r\n]+\s*", " ");
            return m.Length > 300 ? m.Substring(0, 297) + "..." : m;
        }

        /// <summary>Báo một câu ở chân cửa sổ và mở khóa trang.</summary>
        protected void Say(string m, bool error) { Busy = false; Post(O("t", "msg", "m", Clean(m), "er", error)); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void ToClipboard(string s) { Clipboard.SetDataObject(s, true, 5, 100); }

        /// <summary>Ẩn cửa sổ để thao tác trên bản vẽ rồi hiện lại.</summary>
        protected void Aside(Action a) { Hide(); try { a(); } finally { if (!IsDisposed) { Show(); Activate(); } } }

        /// <summary>Chạy trong Revit, đúng dự án của cửa sổ. any: nhận cả dự án vừa chuyển sang.</summary>
        protected void Do(bool any, Action<UIApplication, UIDocument> a)
        {
            if (HDToolModelessHost.ExEvent == null) { Say("Revit chưa sẵn sàng. Đóng cửa sổ rồi mở lại từ Ribbon.", true); return; }
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                if (IsDisposed) return;
                try
                {
                    UIDocument u = app.ActiveUIDocument;
                    if (u == null) { Say("Chưa mở dự án nào trong Revit.", true); return; }
                    if (!any && (Doc == null || !Doc.IsValidObject || !u.Document.Equals(Doc))) { Say("Revit đang mở dự án khác. Bấm lại nút của công cụ trên Ribbon để chuyển sang dự án này.", true); return; }
                    a(app, u);
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { Say("Đã thôi.", false); }
                catch (Exception ex) { HDToolWeb.Log(Text + " lỗi: " + ex); Say("Chưa làm được: " + ex.Message, true); }
            });
        }
    }
}
