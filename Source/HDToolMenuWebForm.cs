using System;
using System.Collections.Generic;
using System.Drawing;
using Autodesk.Revit.UI;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Menu HDTOOL, giao diện WebView2 (V191). Danh sách và cách mở công cụ dùng chung với Menu cũ qua HDToolMenuCatalog / HDToolMenuLauncher.</summary>
    public class HDToolMenuWebForm : HDToolWebForm
    {
        private readonly HDToolMenuLauncher _launcher;
        private readonly string _view;

        /// <summary>Mở Menu WebView2; máy không chạy được thì mở HDToolMainForm cũ.</summary>
        public static Form Create(UIDocument uidoc)
        {
            Func<Form> old = delegate { return new HDToolMainForm(uidoc); };
            return HDToolWeb.CreateForm(delegate { return new HDToolMenuWebForm(uidoc, old); }, old);
        }

        private HDToolMenuWebForm(UIDocument uidoc, Func<Form> old) : base("menu", "HDTOOL - Menu", new Size(1180, 760), old)
        {
            _launcher = new HDToolMenuLauncher(uidoc, this);
            _view = uidoc != null ? ViewText(uidoc) : "";
        }

        private static string ViewText(UIDocument uidoc)
        {
            Autodesk.Revit.DB.View v = uidoc.ActiveView;
            return v == null ? "" : v.Name + (v.Scale > 0 ? ", tỷ lệ 1:" + v.Scale : "");
        }

        protected override void OnPageReady()
        {
            Post(Data(_view));
            HDToolWeb.Prewarm(); // giữ trình duyệt sống sau khi Menu đóng: công cụ WebView2 mở tiếp lên ngay
        }

        /// <summary>Dữ liệu gửi trang (tách riêng để kiểm tra được ngoài Revit).</summary>
        public static Dictionary<string, object> Data(string view)
        {
            List<object> groups = new List<object>();
            foreach (HDToolMenuGroup g in HDToolMenuCatalog.Groups)
            {
                List<object> tools = new List<object>();
                foreach (string[] t in g.Tools)
                {
                    Dictionary<string, object> o = new Dictionary<string, object>();
                    o["k"] = t[0]; o["n"] = t[1]; o["d"] = t[2]; o["w"] = t[3];
                    tools.Add(o);
                }
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["n"] = g.Title; d["i"] = g.Icon; d["tools"] = tools;
                groups.Add(d);
            }
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["t"] = "menu"; m["groups"] = groups; m["recent"] = HDToolRecent.Load(); m["ver"] = HDToolMainForm.ReadVersion(); m["view"] = view;
            return m;
        }

        protected override void OnPageMessage(string type, Dictionary<string, object> msg)
        {
            if (type == "open") _launcher.Open(msg["k"] as string);
        }
    }
}
