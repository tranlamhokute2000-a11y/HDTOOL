using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Xuất Danh Mục Bản Vẽ, giao diện WebView2 (V192, mẫu PreviewStudio/HDTool_XuatDanhMuc.html). Trang giữ trạng thái đang sửa và gửi "state" về;
    /// C# giữ bản nháp (SheetListDraft), ghi Revit, xuất file. Xuất PDF / CAD là ngăn bên phải của trang (V194).</summary>
    public class SheetListWebForm : HDToolWebForm
    {
        private readonly Document _doc;
        private readonly SheetListDraft _draft;
        private List<SheetListRow> _rows = new List<SheetListRow>(); // theo thứ tự đang hiện
        private readonly List<string> _groups = new List<string>();
        private bool _custom;

        /// <summary>Mở bản WebView2; máy không chạy được thì mở ExportSheetListForm cũ.</summary>
        public static Form Create(Document doc)
        {
            Func<Form> old = delegate { return new ExportSheetListForm(doc); };
            return HDToolWeb.CreateForm(delegate { return new SheetListWebForm(doc, NewDraft(doc), old); }, old);
        }

        private static SheetListDraft NewDraft(Document doc) { return new SheetListDraft(doc.PathName, doc.Title + "|" + doc.GetHashCode()); }

        protected SheetListWebForm(Document doc, SheetListDraft draft, Func<Form> old) : base("sheetlist", "HDTOOL - Xuất Danh Mục Bản Vẽ", new Size(1240, 760), old)
        {
            _doc = doc; _draft = draft;
        }

        // Ba chỗ đụng Revit, tách riêng để công cụ thử thay được
        protected virtual List<SheetItem> ReadSheets() { return ExportSheetListService.GetSheetsFromDocument(_doc); }
        protected virtual string KeyOf(SheetItem it) { return it.SheetId.ToString(); }
        protected virtual bool RunSave() { return SendToRevit(); }

        protected override void OnPageReady() { Reload(null, true); }

        /// <summary>Đọc lại từ Revit rồi đưa phần sửa chưa lưu vào.</summary>
        private void Reload(string message, bool first)
        {
            Dictionary<string, string> err = new Dictionary<string, string>();
            foreach (SheetListRow r in _rows) if (r.Error != null) err[r.Key] = r.Error;
            List<SheetListRow> rows = new List<SheetListRow>();
            foreach (SheetItem it in ReadSheets())
            {
                SheetListRow r = new SheetListRow();
                r.It = it; r.Key = KeyOf(it); r.BaseRev = it.Revision ?? ""; r.BaseDate = it.IssueDate ?? ""; r.BaseBy = it.DrawnBy ?? "";
                err.TryGetValue(r.Key, out r.Error);
                rows.Add(r);
            }
            int back, lost;
            _rows = _draft.Apply(rows, _groups, out _custom, out back, out lost);
            foreach (SheetListRow r in _rows) if (!r.Changed) r.Error = null;
            if (first && back > 0) message = "Đã lấy lại " + back + " bản vẽ sửa chưa lưu từ lần trước.";
            if (lost > 0) message = (message == null ? "" : message + " ") + lost + " bản vẽ có phần sửa cũ bị bỏ vì đã đổi khác trong Revit.";
            Dictionary<string, object> d = Msg("rows", message, false);
            List<object> l = new List<object>();
            foreach (SheetListRow r in _rows)
            {
                Dictionary<string, object> o = new Dictionary<string, object>();
                SheetItem i = r.It;
                o["k"] = r.Key; o["c"] = i.IsSelected; o["g"] = i.GroupTitle ?? ""; o["num"] = i.SheetNumber; o["on"] = i.OriginalSheetNumber; o["name"] = i.SheetName; o["oo"] = i.OriginalSheetName;
                o["rev"] = i.Revision; o["date"] = i.IssueDate; o["od"] = r.BaseDate; o["by"] = i.DrawnBy; o["ob"] = r.BaseBy; o["err"] = r.Error;
                l.Add(o);
            }
            d["rows"] = l; d["groups"] = _groups; d["custom"] = _custom;
            d["xdir"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HDTOOL_Exports"); d["proj"] = ProjectName();
            Post(d);
        }

        private static Dictionary<string, object> Msg(string type, string text, bool bad)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["t"] = type; d["m"] = text; d["bad"] = bad;
            return d;
        }
        /// <summary>Báo kết quả và mở khóa trang.</summary>
        private void Say(string text, bool bad) { Post(Msg("say", text, bad)); }

        protected override void OnPageMessage(string type, Dictionary<string, object> msg)
        {
            if (type == "state") { State(msg); return; }
            try
            {
                switch (type)
                {
                    case "save": Save(); break;
                    case "auto": AutoGroup(); break;
                    case "copy": Copy(); break;
                    case "xls": ExportTable(); break;
                    case "xport": ExportFiles(msg); break;
                    case "xdir": PickFolder(msg); break;
                    case "file": ImportFile(); break;
                    case "clip": ImportClipboard(); break;
                }
            }
            catch (Exception ex)
            {
                HDToolWeb.Log("Xuất danh mục, " + type + " lỗi: " + ex);
                Say("Chưa làm được: " + ex.Message, true);
            }
        }

        private void State(Dictionary<string, object> m)
        {
            Dictionary<string, SheetListRow> by = new Dictionary<string, SheetListRow>();
            foreach (SheetListRow r in _rows) by[r.Key] = r;
            List<SheetListRow> l = new List<SheetListRow>();
            foreach (object o in (List<object>)m["rows"])
            {
                List<object> v = (List<object>)o;
                SheetListRow r;
                if (!by.TryGetValue((string)v[0], out r)) continue;
                by.Remove(r.Key);
                SheetItem i = r.It;
                i.IsSelected = (bool)v[1]; i.GroupTitle = (string)v[2]; i.SheetNumber = (string)v[3]; i.SheetName = (string)v[4]; i.Revision = (string)v[5]; i.IssueDate = (string)v[6]; i.DrawnBy = (string)v[7];
                l.Add(r);
            }
            foreach (SheetListRow r in _rows) if (by.ContainsKey(r.Key)) l.Add(r);
            _rows = l;
            _custom = (bool)m["custom"];
            _groups.Clear();
            foreach (object g in (List<object>)m["groups"]) _groups.Add((string)g);
            _draft.Save(_rows, _groups, _custom);
        }

        private List<SheetItem> Ticked()
        {
            List<SheetItem> l = new List<SheetItem>();
            foreach (SheetListRow r in _rows) if (r.It.IsSelected) l.Add(r.It);
            return l;
        }

        private void AutoGroup()
        {
            Dictionary<string, object> map = new Dictionary<string, object>();
            foreach (SheetListRow r in _rows)
            {
                if (!string.IsNullOrEmpty(r.It.GroupTitle)) continue;
                string g = ExportSheetListService.DetectDisciplineGroupTitle(r.It);
                if (!string.IsNullOrEmpty(g)) map[r.Key] = g;
            }
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["t"] = "auto"; d["map"] = map;
            Post(d);
        }

        // ---------- Lưu vào Revit ----------
        private void Save()
        {
            foreach (SheetListRow r in _rows)
            {
                r.Error = null;
                if (r.It.IsNameModified) r.It.SheetName = UpdateSheetListService.SanitizeSheetName(r.It.SheetName); // ký tự Revit cấm
            }
            _draft.Save(_rows, _groups, _custom);
            bool sent = false;
            try { sent = RunSave(); } catch (Exception ex) { HDToolWeb.Log("Gọi Revit lỗi: " + ex.Message); }
            if (!sent) Say("Chưa ghi được vào Revit. Phần sửa vẫn được giữ, hãy đóng cửa sổ này và mở lại từ Ribbon HDTOOL.", true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool SendToRevit()
        {
            if (HDToolModelessHost.ExEvent == null) return false;
            List<SheetListRow> l = _rows.FindAll(r => r.Changed);
            HDToolModelessHost.Run(delegate
            {
                string text;
                bool bad = true;
                try
                {
                    Document doc = HDToolModelessHost.ResolveOwnerDocument(_doc);
                    if (doc == null) { Ui(delegate { Say("Dự án của danh mục này đã đóng nên chưa ghi gì.", true); }); return; }
                    text = Write(doc, l, out bad);
                }
                catch (Exception ex) { HDToolWeb.Log("Lưu danh mục lỗi: " + ex); text = "Chưa lưu được: " + ex.Message; }
                string t = text; bool b = bad;
                Ui(delegate { Finish(t, b); });
            });
            return true;
        }

        /// <summary>Ghi xong: đọc lại từ Revit. Ô nào Revit chưa nhận thì vẫn còn là "chưa lưu".</summary>
        protected void Finish(string text, bool bad) { Reload(null, false); Say(text, bad); }

        /// <summary>Chạy trong API context. Một bản vẽ lỗi thì hoàn tác tất cả (không để sót số hiệu tạm).</summary>
        private static string Write(Document doc, List<SheetListRow> l, out bool bad)
        {
            int errors = 0;
            using (Transaction t = new Transaction(doc, "HDTOOL - Sửa Danh Mục Bản Vẽ"))
            {
                t.Start();
                // Đổi sang số tạm trước để đổi chéo số hiệu (A sang B, B sang A) không bị báo trùng
                foreach (SheetListRow r in l)
                {
                    if (!r.It.IsNumberModified) continue;
                    try
                    {
                        ViewSheet s = doc.GetElement(r.It.SheetId) as ViewSheet;
                        if (s != null) s.SheetNumber = "HD_TMP_" + Guid.NewGuid().ToString("N").Substring(0, 12);
                    }
                    catch (Exception ex) { r.Error = ex.Message; }
                }
                foreach (SheetListRow r in l)
                {
                    if (r.Error == null)
                    {
                        try
                        {
                            ViewSheet s = doc.GetElement(r.It.SheetId) as ViewSheet;
                            if (s == null) r.Error = "Bản vẽ không còn trong dự án";
                            else
                            {
                                if (r.It.IsNumberModified) s.SheetNumber = r.It.SheetNumber;
                                if (r.It.IsNameModified) s.Name = r.It.SheetName;
                                if (r.DateChanged) Set(s, BuiltInParameter.SHEET_ISSUE_DATE, r.It.IssueDate);
                                if (r.ByChanged) Set(s, BuiltInParameter.SHEET_DRAWN_BY, r.It.DrawnBy);
                            }
                        }
                        catch (Exception ex) { r.Error = ex.Message; }
                    }
                    if (r.Error != null) errors++;
                }
                bad = true;
                if (errors > 0) { t.RollBack(); return "Chưa lưu bản vẽ nào vì có " + errors + " bản vẽ bị lỗi (chữ đỏ trong bảng). Sửa xong bấm Lưu lại."; }
                if (t.Commit() != TransactionStatus.Committed) return "Revit không nhận thay đổi nên chưa lưu bản vẽ nào.";
            }
            int left = 0;
            foreach (SheetListRow r in l)
            {
                ViewSheet s = doc.GetElement(r.It.SheetId) as ViewSheet;
                if (s == null) continue;
                List<string> no = new List<string>();
                if (r.DateChanged && Val(s, BuiltInParameter.SHEET_ISSUE_DATE) != r.It.IssueDate) no.Add("ngày");
                if (r.ByChanged && Val(s, BuiltInParameter.SHEET_DRAWN_BY) != r.It.DrawnBy) no.Add("người vẽ");
                if (no.Count == 0) continue;
                left++; r.Error = "Revit không cho đổi " + string.Join(", ", no.ToArray());
            }
            bad = left > 0;
            return "Đã lưu " + (l.Count - left) + " bản vẽ vào Revit." + (left > 0 ? " " + left + " bản vẽ chưa đổi được hết, xem chữ đỏ trong bảng." : "");
        }

        private static void Set(ViewSheet s, BuiltInParameter id, string v)
        {
            Parameter p = s.get_Parameter(id);
            if (p != null && !p.IsReadOnly) p.Set(v ?? "");
        }
        private static string Val(ViewSheet s, BuiltInParameter id)
        {
            Parameter p = s.get_Parameter(id);
            return p != null && p.HasValue ? p.AsString() ?? "" : "";
        }

        // ---------- Xuất ----------
        private void Copy()
        {
            List<SheetItem> l = Ticked();
            ExportSheetListService.ExportToClipboard(l);
            Say("Đã chép " + l.Count + " dòng. Sang Excel hoặc Word ấn Ctrl + V.", false);
        }

        private string ProjectName()
        {
            string s = "";
            try { s = _doc.Title ?? ""; } catch { }
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Length == 0 ? "RevitProject" : s;
        }

        private bool OpenAfter { get { return Memory.Get("mo", "1") == "1"; } }

        private void ExportTable()
        {
            List<SheetItem> l = Ticked();
            using (SaveFileDialog f = new SaveFileDialog())
            {
                f.Title = "Lưu Danh Mục Bản Vẽ";
                f.FileName = "Danh_Muc_Ban_Ve_" + ProjectName().Replace(" ", "_") + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm");
                f.Filter = "File Excel (*.xls)|*.xls|File CSV UTF-8 (*.csv)|*.csv";
                f.DefaultExt = "xls";
                if (f.ShowDialog(this) != DialogResult.OK) { Say(null, false); return; }
                if (Path.GetExtension(f.FileName).ToLowerInvariant() == ".csv") ExportSheetListService.ExportToCsv(f.FileName, l);
                else ExportSheetListService.ExportToExcelXml(f.FileName, l, ProjectName());
                Say("Đã xuất " + l.Count + " bản vẽ ra " + f.FileName, false);
                if (OpenAfter) try { Process.Start(new ProcessStartInfo(f.FileName) { UseShellExecute = true }); } catch (Exception ex) { HDToolWeb.Log("Mở file vừa xuất lỗi: " + ex.Message); }
            }
        }

        // ---------- Xuất PDF / CAD ----------

        private static string Str(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) ? v as string ?? "" : ""; }
        private static bool Yes(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && true.Equals(v); }

        private void PickFolder(Dictionary<string, object> m)
        {
            using (FolderBrowserDialog f = new FolderBrowserDialog())
            {
                f.Description = "Chọn thư mục lưu file xuất";
                if (Directory.Exists(Str(m, "v"))) f.SelectedPath = Str(m, "v");
                if (f.ShowDialog(this) != DialogResult.OK) return;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["t"] = "xdir"; d["v"] = f.SelectedPath;
                Post(d);
            }
        }

        private void ExportFiles(Dictionary<string, object> m)
        {
            List<SheetItem> l = Ticked();
            bool pdf = Str(m, "k") == "pdf", one = Yes(m, "one");
            string dir = Str(m, "dir"), name = Str(m, "name").Trim(), ext = pdf ? ".pdf" : ".dwg";
            if (l.Count == 0) { Say("Tích bản vẽ cần xuất trước.", true); return; }
            if (!Path.IsPathRooted(dir)) { Say("Thư mục lưu phải có đủ ổ đĩa, ví dụ D:\\Ho so", true); return; }
            try { Directory.CreateDirectory(dir); } catch (Exception ex) { Say("Không tạo được thư mục lưu: " + ex.Message, true); return; }
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            string path = one ? Path.Combine(dir, name + ext) : null;
            if (one && !Yes(m, "over") && File.Exists(path))
            {
                Dictionary<string, object> d = Msg("xask", path + " đã có sẵn. Bấm Ghi đè thì file cũ bị thay.", false);
                d["job"] = m;
                Post(d);
                return;
            }
            try { if (!RunExport(l, pdf, one, dir, name + ext, Yes(m, "xref"))) Say("Revit chưa sẵn sàng. Đóng cửa sổ này và mở lại từ Ribbon HDTOOL.", true); }
            catch (Exception ex) { HDToolWeb.Log("Xuất PDF / CAD lỗi: " + ex); Say("Chưa xuất được: " + ex.Message, true); }
        }

        /// <summary>Đụng Revit, công cụ thử thay được. Trả false khi chưa nối được với Revit.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual bool RunExport(List<SheetItem> l, bool pdf, bool one, string dir, string file, bool xref)
        {
            if (HDToolModelessHost.ExEvent == null) return false;
            bool open = OpenAfter;
            string path = Path.Combine(dir, file);
            HDToolModelessHost.Run(delegate
            {
                string text = "";
                bool ok = false;
                try
                {
                    Document doc = HDToolModelessHost.ResolveOwnerDocument(_doc);
                    if (doc == null) text = "Dự án của danh mục này đã đóng nên chưa xuất gì.";
                    else if (pdf) ok = SheetExportCadPdfService.ExportToPdf(doc, l, dir, file, one, out text);
                    else if (one) ok = SheetExportCadPdfService.ExportToSingleCombinedCad(doc, l, path, open, out text);
                    else ok = SheetExportCadPdfService.ExportToCad(doc, l, dir, xref, out text);
                }
                catch (Exception ex) { HDToolWeb.Log("Xuất PDF / CAD lỗi: " + ex); text = "Chưa xuất được: " + ex.Message; }
                ExportDone(ok, text, !open || !pdf && one ? null : one ? path : dir);
            });
            return true;
        }

        /// <summary>Báo kết quả; open: file hoặc thư mục cần mở (null = không mở).</summary>
        protected void ExportDone(bool ok, string text, string open)
        {
            text = System.Text.RegularExpressions.Regex.Replace((text ?? "").Trim(), @"\s*[\r\n]+\s*", " ");
            Ui(delegate { Say(text, !ok); });
            if (ok && open != null) try { Process.Start(new ProcessStartInfo(open) { UseShellExecute = true }); } catch (Exception ex) { HDToolWeb.Log("Mở file vừa xuất lỗi: " + ex.Message); }
        }

        // ---------- Nhập tên từ Excel ----------
        private void ImportFile()
        {
            HDToolWeb.Prewarm();
            using (OpenFileDialog f = new OpenFileDialog())
            {
                f.Title = "Chọn File Excel Hoặc CSV Đã Đổi Tên Bản Vẽ";
                f.Filter = "File bảng tính (*.xls;*.xlsx;*.csv)|*.xls;*.xlsx;*.csv|Tất cả các file (*.*)|*.*";
                f.RestoreDirectory = true;
                if (f.ShowDialog(this) != DialogResult.OK) { Say(null, false); return; }
                Compare(UpdateSheetListService.ReadRowsFromFile(f.FileName), "File đã chọn");
            }
        }

        private void ImportClipboard()
        {
            if (!Clipboard.ContainsText()) { Say("Chưa có bảng nào được chép. Sang Excel chọn bảng có cột số hiệu và tên, ấn Ctrl + C rồi bấm lại.", true); return; }
            Compare(UpdateSheetListService.ReadRowsFromClipboard(Clipboard.GetText()), "Bảng vừa chép");
        }

        private void Compare(List<List<string>> raw, string what)
        {
            if (raw == null || raw.Count == 0) { Say(what + " không có dữ liệu dạng bảng.", true); return; }
            List<SheetUpdateItem> items = UpdateSheetListService.MatchAndCompare(_doc, raw);
            if (items.Count == 0) { Say(what + " không có số hiệu nào khớp với dự án.", true); return; }
            Form w = SheetSyncWebForm.Create(_doc, items, delegate(int n) { if (n > 0) Ui(delegate { Reload("Đã cập nhật tên từ Excel.", false); }); });
            w.Show(this);
            Say(null, false);
        }
    }
}
