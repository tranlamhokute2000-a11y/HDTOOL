using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HDTool
{
    /// <summary>Một dòng của Xuất Danh Mục: SheetItem + giá trị đang có trong Revit của các ô sửa được.</summary>
    public class SheetListRow
    {
        public SheetItem It;
        public string Key;
        public string BaseRev, BaseDate, BaseBy; // số hiệu và tên gốc nằm trong SheetItem.Original...
        public string Error;

        public bool DateChanged { get { return (It.IssueDate ?? "") != BaseDate; } }
        public bool ByChanged { get { return (It.DrawnBy ?? "") != BaseBy; } }
        public bool Changed { get { return It.IsModified || DateChanged || ByChanged; } }
    }

    /// <summary>Bản nháp của Xuất Danh Mục theo từng dự án: phần sửa chưa lưu, nhóm, thứ tự, dấu tích. Không đụng Revit nên thử được ngoài Revit.
    /// Mỗi ô sửa nhớ kèm giá trị gốc lúc sửa: mở lại mà Revit đã đổi khác đi thì bỏ phần sửa cũ, không đè lên thay đổi mới hơn.</summary>
    public class SheetListDraft
    {
        private static readonly Dictionary<string, string> InMemory = new Dictionary<string, string>(); // dự án chưa lưu file
        private readonly string _key;
        private readonly bool _onDisk;

        /// <param name="projectPath">Đường dẫn file dự án; rỗng = dự án chưa lưu, chỉ nhớ trong phiên Revit này theo sessionKey.</param>
        public SheetListDraft(string projectPath, string sessionKey)
        {
            _onDisk = !string.IsNullOrEmpty(projectPath);
            if (_onDisk)
            {
                ulong h = 14695981039346656037UL; // FNV-1a
                foreach (char c in projectPath.ToLowerInvariant()) { unchecked { h ^= c; h *= 1099511628211UL; } }
                _key = Path.Combine(HDToolWeb.MemDir, "SheetList", h.ToString("x16") + ".json");
            }
            else _key = "phien:" + sessionKey;
        }

        private string ReadText()
        {
            if (_onDisk) return File.Exists(_key) ? File.ReadAllText(_key, Encoding.UTF8) : null;
            string s;
            return InMemory.TryGetValue(_key, out s) ? s : null;
        }

        private string _last;
        public void Save(IList<SheetListRow> rows, IList<string> groups, bool customOrder)
        {
            List<object> l = new List<object>();
            foreach (SheetListRow r in rows)
            {
                SheetItem i = r.It;
                l.Add(new object[] { r.Key, i.IsSelected, i.GroupTitle ?? "", i.OriginalSheetNumber, i.SheetNumber, i.OriginalSheetName, i.SheetName,
                    r.BaseRev, i.Revision, r.BaseDate, i.IssueDate, r.BaseBy, i.DrawnBy });
            }
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["custom"] = customOrder; d["groups"] = groups; d["rows"] = l;
            string s = HDToolJson.Write(d);
            if (s == _last) return;
            try
            {
                if (_onDisk)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_key));
                    string tmp = _key + ".tmp";
                    File.WriteAllText(tmp, s, Encoding.UTF8);
                    if (File.Exists(_key)) File.Replace(tmp, _key, null); else File.Move(tmp, _key); // tắt máy giữa chừng không hỏng bản cũ
                }
                else InMemory[_key] = s;
                _last = s;
            }
            catch (Exception ex) { HDToolWeb.Log("Lưu nháp danh mục lỗi: " + ex.Message); }
        }

        /// <summary>Đưa bản nháp vào danh sách vừa đọc từ Revit (đang theo thứ tự số hiệu). Trả danh sách theo thứ tự đã nhớ.</summary>
        public List<SheetListRow> Apply(List<SheetListRow> rows, List<string> groups, out bool customOrder, out int restored, out int dropped)
        {
            customOrder = false; restored = 0; dropped = 0;
            groups.Clear();
            Dictionary<string, object> d = null;
            try { string s = ReadText(); if (s != null) d = HDToolJson.Read(s) as Dictionary<string, object>; }
            catch (Exception ex) { HDToolWeb.Log("Đọc nháp danh mục lỗi: " + ex.Message); }
            if (d == null || !d.ContainsKey("rows")) return rows;
            List<string> order = new List<string>();
            try
            {
                customOrder = d["custom"] is bool && (bool)d["custom"];
                foreach (object g in (List<object>)d["groups"]) if (g is string && !groups.Contains((string)g)) groups.Add((string)g);
                Dictionary<string, SheetListRow> by = new Dictionary<string, SheetListRow>();
                foreach (SheetListRow r in rows) by[r.Key] = r;
                foreach (object o in (List<object>)d["rows"])
                {
                    List<object> v = o as List<object>;
                    SheetListRow r;
                    if (v == null || v.Count < 13 || !by.TryGetValue(v[0] as string ?? "", out r)) continue;
                    order.Add(r.Key);
                    SheetItem i = r.It;
                    i.IsSelected = v[1] is bool && (bool)v[1];
                    i.GroupTitle = v[2] as string ?? "";
                    bool back = false, lost = false;
                    i.SheetNumber = Pick(i.SheetNumber, v[3], v[4], ref back, ref lost);
                    i.SheetName = Pick(i.SheetName, v[5], v[6], ref back, ref lost);
                    bool skip = false; // Rev chỉ dùng cho file xuất ra, không tính là chưa lưu
                    i.Revision = Pick(i.Revision, v[7], v[8], ref skip, ref skip);
                    i.IssueDate = Pick(i.IssueDate, v[9], v[10], ref back, ref lost);
                    i.DrawnBy = Pick(i.DrawnBy, v[11], v[12], ref back, ref lost);
                    if (back) restored++;
                    if (lost) dropped++;
                }
            }
            catch (Exception ex) { HDToolWeb.Log("Nháp danh mục sai dạng: " + ex.Message); }
            return customOrder ? Arrange(rows, order) : rows;
        }

        private static string Pick(string now, object was, object edited, ref bool back, ref bool lost)
        {
            now = now ?? "";
            string b = was as string ?? "", e = edited as string ?? "";
            if (e == b || e == now) return now;
            if (now == b) { back = true; return e; }
            lost = true;
            return now;
        }

        /// <summary>Theo thứ tự đã nhớ; bản vẽ mới đứng ngay sau bản vẽ liền trước nó theo số hiệu.</summary>
        private static List<SheetListRow> Arrange(List<SheetListRow> rows, List<string> order)
        {
            Dictionary<string, SheetListRow> by = new Dictionary<string, SheetListRow>();
            foreach (SheetListRow r in rows) by[r.Key] = r;
            List<SheetListRow> l = new List<SheetListRow>();
            HashSet<string> used = new HashSet<string>();
            foreach (string k in order) if (by.ContainsKey(k) && used.Add(k)) l.Add(by[k]);
            for (int i = 0; i < rows.Count; i++)
                if (used.Add(rows[i].Key)) l.Insert(i == 0 ? 0 : l.IndexOf(rows[i - 1]) + 1, rows[i]);
            return l;
        }
    }
}
