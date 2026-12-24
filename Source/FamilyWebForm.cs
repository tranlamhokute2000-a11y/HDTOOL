using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Cửa sổ Tổng Hợp Family 3D kiểu WebView2 (V198). Quét, dựng hình, đặt và đổi Category vẫn dùng dịch vụ cũ.</summary>
    public class FamilyWebForm : HDToolRevitWebForm
    {
        private Dictionary<string, FamilyGroupItem> _fams = new Dictionary<string, FamilyGroupItem>();

        public static void Open(UIDocument uidoc, IntPtr hwnd)
        {
            Func<Form> old = delegate { return new FamilyPaletteForm(uidoc); };
            OpenOne("family", hwnd, delegate { return new FamilyWebForm(old); }, old);
        }

        protected FamilyWebForm(Func<Form> old) : base("family", "HDTOOL - Tổng Hợp Family 3D", new Size(1240, 800), old) { MinimumSize = new Size(900, 600); }

        protected static readonly string[] Groups = { "Tất cả", "Ống gió, miệng gió", "Phụ kiện ống gió", "Ống nước, van", "Phụ kiện ống nước", "Thiết bị cơ điện", "Điện, chiếu sáng", "Vệ sinh, PCCC", "Kiến trúc", "Kết cấu", "Khác" };

        protected override void Begin() { Load(null, "", true); }

        protected override void Command(string type, Dictionary<string, object> m)
        {
            switch (type)
            {
                case "load": Load(null, "Đã đọc lại.", true); break;
                case "type": Shape(Str(m, "fam"), Str(m, "id")); break;
                case "cats": Cats(); break;
                case "place": Place(Str(m, "id"), Str(m, "n"), Yes(m, "hide")); break;
                case "cat": Change(Texts(m, "ids"), Int(m, "to")); break;
                case "copy": try { ToClipboard(Str(m, "s")); } catch (Exception ex) { Say("Chưa chép được: " + ex.Message, true); } break;
            }
        }

        private static ElementId Id(string s) { long v; return long.TryParse(s, out v) ? new ElementId(v) : ElementId.InvalidElementId; }

        protected void SendFamilies(List<FamilyGroupItem> list, string select, string msg, bool error, bool fresh)
        {
            _fams = new Dictionary<string, FamilyGroupItem>();
            List<object> rows = new List<object>();
            foreach (FamilyGroupItem g in list)
            {
                if (g.Types == null || g.Types.Count == 0) continue;
                string id = g.FamilyId.Value.ToString(Inv);
                List<object> types = new List<object>();
                foreach (FamilyTypeItem t in g.Types) types.Add(L(t.Id.Value.ToString(Inv), t.TypeName));
                _fams[id] = g;
                rows.Add(O("i", id, "n", g.FamilyName, "c", g.CategoryName, "g", (int)g.CategoryGroup, "t", types));
            }
            Post(O("t", "fam", "groups", Groups, "rows", rows, "sel", select, "msg", msg, "er", error, "fresh", fresh));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Load(string select, string msg, bool any)
        {
            Do(any, delegate(UIApplication app, UIDocument u)
            {
                bool other = Doc == null || !Doc.IsValidObject || !Doc.Equals(u.Document);
                Doc = u.Document;
                SendFamilies(FamilyPaletteService.GetProjectFamilies(Doc, new FamilyPaletteFilter()), select, msg, false, other || select == null);
            });
        }

        private static string B64(float[] a)
        {
            if (a == null || a.Length == 0) return null;
            byte[] b = new byte[a.Length * 4];
            Buffer.BlockCopy(a, 0, b, 0, b.Length);
            return Convert.ToBase64String(b);
        }

        /// <summary>Hình, thông số và lý do không đổi được Category của Type đang xem.</summary>
        protected void SendShape(string id, float[] tri, float[] seg, Bitmap img, List<object> ps, string no, string err)
        {
            string png = null;
            if (img != null) using (MemoryStream s = new MemoryStream()) { img.Save(s, System.Drawing.Imaging.ImageFormat.Png); png = "data:image/png;base64," + Convert.ToBase64String(s.ToArray()); }
            Post(O("t", "shape", "id", id, "tri", B64(tri), "seg", B64(seg), "img", png, "ps", ps, "no", no, "er", err));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Shape(string fam, string id)
        {
            FamilyGroupItem g;
            if (!_fams.TryGetValue(fam, out g)) return;
            ElementId sid = Id(id);
            HDToolModelessHost.Run(delegate(UIApplication app)
            {
                if (IsDisposed) return;
                if (Doc == null || !Doc.IsValidObject) { SendShape(id, null, null, null, null, "Dự án đã đóng.", "Dự án đã đóng"); return; }
                float[] tri = null, seg = null; Bitmap bmp = null; string err = null, no = null;
                List<object> ps = new List<object>();
                try
                {
                    FamilyPaletteService.GetSymbolGeometry(Doc, sid, 30000, out tri, out seg);
                    if (tri == null && seg == null) bmp = FamilyPaletteService.GetSymbolPreviewImage(Doc, sid, new Size(380, 240), g.FamilyName, g.CategoryName);
                }
                catch (Exception ex) { HDToolWeb.Log("Dựng hình family lỗi: " + ex); err = "Không dựng được hình của type này"; }
                try
                {
                    Element e = Doc.GetElement(sid);
                    if (e != null) foreach (Parameter p in e.Parameters)
                    {
                        if (!p.HasValue || p.Definition == null || string.IsNullOrEmpty(p.Definition.Name)) continue;
                        string v = p.AsValueString();
                        if (string.IsNullOrEmpty(v)) v = p.AsString();
                        if (!string.IsNullOrEmpty(v)) ps.Add(L(p.Definition.Name, v));
                    }
                    ps.Sort(delegate(object a, object b) { return string.Compare((string)((object[])a)[0], (string)((object[])b)[0], StringComparison.CurrentCultureIgnoreCase); });
                    if (FamilyCategoryService.CanChange(Doc, g.FamilyId, out no)) no = null;
                }
                catch (Exception ex) { HDToolWeb.Log("Đọc thông số type lỗi: " + ex); }
                SendShape(id, tri, seg, bmp, ps, no, err);
                if (bmp != null) bmp.Dispose();
            });
        }

        protected void SendCats(List<FamilyCategoryChoice> l)
        {
            List<object> o = new List<object>();
            foreach (FamilyCategoryChoice c in l) o.Add(L((int)c.Bic, c.Name));
            Post(O("t", "cats", "l", o));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Cats() { Do(false, delegate { SendCats(FamilyCategoryService.GetChoices(Doc)); }); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Place(string id, string name, bool hide)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                string err = null; bool ok = false;
                Action a = delegate { ok = FamilyPaletteService.PlaceFamilySymbol(app, Id(id), out err); };
                if (hide) Aside(a); else a();
                Say(ok ? "Đã xong lần đặt " + name + "." : string.IsNullOrEmpty(err) ? "Chưa đặt được." : err, !ok);
            });
        }

        /// <summary>Đổi lần lượt từng family; family nào Revit không cho thì báo tên, các family khác vẫn đổi.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Change(List<string> ids, int to)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                int ok = 0; string last = "", bad = "", name = null; int fail = 0;
                foreach (string id in ids)
                {
                    FamilyGroupItem g; string msg;
                    if (!_fams.TryGetValue(id, out g)) continue;
                    if (FamilyCategoryService.Change(Doc, g.FamilyId, (BuiltInCategory)to, out msg)) { ok++; last = msg; name = name ?? g.FamilyName; }
                    else { fail++; if (bad == "") bad = g.FamilyName + ": " + msg; }
                }
                string say = ok == 1 && fail == 0 ? last : ok > 0 ? "Đã đổi " + ok + " family." : "";
                if (fail > 0) say += (say == "" ? "" : " ") + "Chưa đổi được " + fail + " family. " + bad;
                if (ok > 0) SendFamilies(FamilyPaletteService.GetProjectFamilies(Doc, new FamilyPaletteFilter()), name, say, fail > 0, true); else Say(say, true);
            });
        }
    }
}
