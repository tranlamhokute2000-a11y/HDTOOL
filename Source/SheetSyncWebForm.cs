using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Cập Nhật Danh Mục Từ Excel, giao diện WebView2 (V190, công cụ thí điểm). Phần ghi Revit vẫn là UpdateSheetListService.</summary>
    public class SheetSyncWebForm : HDToolWebForm
    {
        private readonly Document _doc;
        private readonly List<SheetUpdateItem> _items;
        private readonly HashSet<SheetUpdateItem> _done = new HashSet<SheetUpdateItem>();
        private readonly Action<int> _applied;

        /// <summary>Mở bản WebView2; máy không chạy được thì mở UpdateSheetListPreviewForm cũ.</summary>
        public static Form Create(Document doc, List<SheetUpdateItem> items, Action<int> applied)
        {
            Func<Form> old = delegate
            {
                UpdateSheetListPreviewForm f = new UpdateSheetListPreviewForm(doc, items);
                if (applied != null) f.UpdatesApplied += applied;
                return f;
            };
            return HDToolWeb.CreateForm(delegate { return new SheetSyncWebForm(doc, items, applied, old); }, old);
        }

        private SheetSyncWebForm(Document doc, List<SheetUpdateItem> items, Action<int> applied, Func<Form> old)
            : base("sheetsync", "HDTOOL - Cập Nhật Danh Mục Từ Excel", new Size(1180, 720), old)
        {
            _doc = doc; _items = items ?? new List<SheetUpdateItem>(); _applied = applied;
        }

        protected override void OnPageReady() { SendRows("rows", null); }

        private void SendRows(string type, string message)
        {
            List<object> rows = new List<object>();
            foreach (SheetUpdateItem it in _items)
            {
                Dictionary<string, object> r = new Dictionary<string, object>();
                r["n"] = it.SheetNumber; r["o"] = it.CurrentSheetName; r["w"] = it.NewSheetName;
                r["r"] = !string.IsNullOrEmpty(it.NewRevision) && it.NewRevision != it.CurrentRevision ? it.CurrentRevision + " → " + it.NewRevision : it.CurrentRevision;
                r["s"] = _done.Contains(it) ? 3 : it.Status == SheetUpdateStatus.Changed ? 0 : it.Status == SheetUpdateStatus.Unchanged ? 1 : 2;
                r["c"] = it.IsSelected && it.Status == SheetUpdateStatus.Changed;
                r["note"] = it.Note;
                rows.Add(r);
            }
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["t"] = type; d["rows"] = rows; d["msg"] = message;
            Post(d);
        }

        protected override void OnPageMessage(string type, Dictionary<string, object> msg)
        {
            if (type != "apply") return;
            foreach (SheetUpdateItem it in _items) it.IsSelected = false;
            foreach (object o in (List<object>)msg["ids"])
            {
                int i = (int)(double)o;
                if (i >= 0 && i < _items.Count && _items[i].Status == SheetUpdateStatus.Changed) _items[i].IsSelected = true;
            }
            bool sent = false;
            try { sent = SendToRevit(); } catch (Exception ex) { HDToolWeb.Log("Gọi Revit lỗi: " + ex.Message); }
            if (!sent) SendRows("done", "Chưa ghi được vào Revit. Hãy đóng cửa sổ này và mở lại từ Ribbon HDTOOL."); // không để trang kẹt ở "Đang ghi"
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private bool SendToRevit()
        {
            if (HDToolModelessHost.ExEvent == null) return false;
            HDToolModelessHost.Run(delegate { Apply(); });
            return true;
        }

        /// <summary>Chạy trong API context: ghi, đọc lại từng Sheet để báo đúng cái nào đổi được, cái nào chưa.</summary>
        private void Apply()
        {
            string text;
            int count = 0;
            try
            {
                Document doc = HDToolModelessHost.ResolveOwnerDocument(_doc);
                if (doc == null) text = "Dự án của danh mục này đã đóng nên chưa ghi gì. Hãy mở lại dự án rồi mở lại công cụ.";
                else
                {
                    string report;
                    count = UpdateSheetListService.ApplyUpdatesToDocument(doc, _items, out report);
                    int ok = 0, bad = 0;
                    foreach (SheetUpdateItem it in _items)
                    {
                        if (!it.IsSelected || it.Status != SheetUpdateStatus.Changed) continue;
                        if (Verify(doc, it)) { MarkDone(it); ok++; } else bad++;
                    }
                    text = Summary(ok, bad);
                }
            }
            catch (Exception ex)
            {
                HDToolWeb.Log("Cập nhật danh mục lỗi: " + ex);
                text = "Chưa cập nhật được: " + ex.Message;
            }
            Ui(delegate { SendRows("done", text); });
            if (count > 0 && _applied != null) try { _applied(count); } catch (Exception ex) { HDToolWeb.Log("Làm mới danh mục lỗi: " + ex.Message); }
        }

        public static string Summary(int ok, int bad)
        {
            if (bad == 0) return "Đã cập nhật " + ok + " bản vẽ vào Revit.";
            return (ok > 0 ? "Đã cập nhật " + ok + " bản vẽ. " : "") + bad + " bản vẽ chưa đổi được hết, xem cột Trạng thái.";
        }

        private void MarkDone(SheetUpdateItem it)
        {
            it.Status = SheetUpdateStatus.Unchanged; it.IsSelected = false; it.Note = "Đã cập nhật";
            _done.Add(it);
        }

        private static bool Verify(Document doc, SheetUpdateItem it)
        {
            ViewSheet vs = doc.GetElement(it.SheetId) as ViewSheet;
            if (vs == null) { it.Note = "Bản vẽ không còn trong dự án"; return false; }
            List<string> left = new List<string>();
            it.CurrentSheetName = vs.Name ?? "";
            if (!string.IsNullOrEmpty(it.NewSheetName) && it.CurrentSheetName.Trim() != UpdateSheetListService.SanitizeSheetName(it.NewSheetName)) left.Add("tên");
            it.CurrentRevision = Val(vs, BuiltInParameter.SHEET_CURRENT_REVISION);
            if (!string.IsNullOrEmpty(it.NewRevision) && it.CurrentRevision != it.NewRevision) left.Add("Rev");
            it.CurrentIssueDate = Val(vs, BuiltInParameter.SHEET_ISSUE_DATE);
            if (!string.IsNullOrEmpty(it.NewIssueDate) && it.CurrentIssueDate != it.NewIssueDate) left.Add("ngày");
            it.CurrentDrawnBy = Val(vs, BuiltInParameter.SHEET_DRAWN_BY);
            if (!string.IsNullOrEmpty(it.NewDrawnBy) && it.CurrentDrawnBy != it.NewDrawnBy) left.Add("người vẽ");
            if (left.Count == 0) return true;
            it.Note = "Revit không cho đổi " + string.Join(", ", left.ToArray());
            return false;
        }

        private static string Val(ViewSheet vs, BuiltInParameter id)
        {
            Parameter p = vs.get_Parameter(id);
            return p != null && p.HasValue ? p.AsString() ?? "" : "";
        }
    }
}
