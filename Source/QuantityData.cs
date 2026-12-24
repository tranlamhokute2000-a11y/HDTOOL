using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HDTool
{
    /// <summary>Một dòng của bảng khối lượng (ống nước hoặc ống gió). Không chứa kiểu Revit để thử được ngoài Revit.</summary>
    public class QuantityRow
    {
        public string Id, Name = "", Kind = "", Size = "", Unit = "", Type = "", Area = "", Pn = "", Level = "", System = "", Thick = "", Source = "";
        public int Elems, Count;
        /// <summary>Length: chiều dài hiện trong bảng (chế độ Từng đoạn là dài của một đoạn). Total: tổng mét của cả dòng.</summary>
        public double Length, Total, M2;
        public readonly Dictionary<string, string> P = new Dictionary<string, string>();
        /// <summary>Khóa các cột mà đối tượng trong dòng đang mang giá trị khác nhau.</summary>
        public readonly List<string> Mixed = new List<string>();

        /// <summary>Số (double) hoặc chữ của một cột.</summary>
        public object Get(string k)
        {
            switch (k)
            {
                case "n": return Name;
                case "k": return Kind;
                case "s": return Size;
                case "q": return (double)Count;
                case "l": return Length;
                case "a": return M2;
                case "t": return Type;
                case "ar": return Area;
                case "pn": return Pn;
                case "lv": return Level;
                case "sy": return System;
                case "th": return Thick;
                case "src": return Source;
            }
            string v;
            return P.TryGetValue(k, out v) ? v : "";
        }

        public void Set(string k, string v)
        {
            if (k == "ar") Area = v; else if (k == "pn") Pn = v; else if (k == "lv") Level = v; else P[k] = v;
            Mixed.Remove(k);
        }

        public Dictionary<string, object> Json()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = Id; d["e"] = Elems; d["n"] = Name; d["k"] = Kind; d["s"] = Size; d["q"] = Count; d["u"] = Unit; d["l"] = R(Length); d["lt"] = R(Total); d["a"] = R(M2);
            d["t"] = Type; d["ar"] = Area; d["pn"] = Pn; d["lv"] = Level; d["sy"] = System; d["th"] = Thick; d["src"] = Source; d["p"] = P; d["mx"] = Mixed;
            return d;
        }
        private static double R(double v) { return Math.Round(v, 4); }
    }

    /// <summary>Một cột. Dec &gt;= 0: cột số, in từng ấy số lẻ.</summary>
    public class QuantityCol
    {
        public string Key, Head;
        public int Dec = -1;
        public bool Edit, On = true, Custom;
        /// <summary>Độ rộng (mm) trên Sheet, tự nới khi chữ dài hơn.</summary>
        public double Mm = 30;
        public bool Number { get { return Dec >= 0; } }

        public QuantityCol(string key, string head, double mm) { Key = key; Head = head; Mm = mm; }

        public string Text(QuantityRow r)
        {
            if (r.Mixed.Contains(Key)) return "Nhiều giá trị";
            object v = r.Get(Key);
            if (v is double)
            {
                double d = (double)v;
                if (Key == "q") return d.ToString("0") + (r.Unit.Length > 0 ? " " + r.Unit : "");
                return d > 0 ? d.ToString("F" + Dec) : "";
            }
            string s = (v as string ?? "").Trim();
            return s == "-" ? "" : s;
        }
    }

    /// <summary>Đúng các dòng và cột đang xem trên trang, dùng cho Chép bảng, Xuất Excel và Đặt vào Sheet.</summary>
    public class QuantityTable
    {
        public string Title = "";
        public readonly List<QuantityCol> Cols = new List<QuantityCol>();
        public readonly List<QuantityRow> Rows = new List<QuantityRow>();
        /// <summary>Dòng tổng, ví dụ "120,50 m ống, 35 đoạn".</summary>
        public string Total = "";

        private static string Line(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        /// <summary>Dán vào Excel bằng Ctrl + V. Số theo dấu thập phân của máy để Excel hiểu là số.</summary>
        public string Tabbed()
        {
            StringBuilder b = new StringBuilder("STT");
            foreach (QuantityCol c in Cols) b.Append('\t').Append(Line(c.Head));
            b.Append("\r\n");
            for (int i = 0; i < Rows.Count; i++)
            {
                b.Append(i + 1);
                foreach (QuantityCol c in Cols)
                {
                    object v = Rows[i].Get(c.Key);
                    b.Append('\t').Append(v is double ? ((double)v == 0 ? "" : ((double)v).ToString(c.Key == "q" ? "0" : "F" + c.Dec)) : Line(c.Text(Rows[i])));
                }
                b.Append("\r\n");
            }
            return b.ToString();
        }

        private static string Csv(string s) { s = Line(s); return s.IndexOfAny(new char[] { ',', '"' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\""; }

        public void WriteCsv(string path)
        {
            StringBuilder b = new StringBuilder("STT");
            foreach (QuantityCol c in Cols) b.Append(',').Append(Csv(c.Head));
            b.Append("\r\n");
            for (int i = 0; i < Rows.Count; i++)
            {
                b.Append(i + 1);
                foreach (QuantityCol c in Cols) { object v = Rows[i].Get(c.Key); b.Append(',').Append(v is double ? Num((double)v, c) : Csv(c.Text(Rows[i]))); }
                b.Append("\r\n");
            }
            File.WriteAllText(path, b.ToString(), new UTF8Encoding(true));
        }

        private static string Num(double v, QuantityCol c) { return Math.Round(v, c.Key == "q" ? 0 : 3).ToString("0.###", CultureInfo.InvariantCulture); }

        private static string Xml(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char ch in Line(s))
            {
                if (ch == '&') b.Append("&amp;"); else if (ch == '<') b.Append("&lt;"); else if (ch == '>') b.Append("&gt;"); else if (ch == '"') b.Append("&quot;");
                else if (ch >= ' ' && ch != '\uFFFE' && ch != '\uFFFF') b.Append(ch);
            }
            return b.ToString();
        }

        /// <summary>File .xls dạng SpreadsheetML, mở thẳng bằng Excel; cột số là số thật, cộng và lọc được.</summary>
        public void WriteXls(string path)
        {
            const string B = "<Borders><Border ss:Position=\"Bottom\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\" ss:Color=\"#C8CDD6\"/><Border ss:Position=\"Left\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\" ss:Color=\"#C8CDD6\"/><Border ss:Position=\"Right\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\" ss:Color=\"#C8CDD6\"/><Border ss:Position=\"Top\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\" ss:Color=\"#C8CDD6\"/></Borders>";
            StringBuilder b = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<?mso-application progid=\"Excel.Sheet\"?>\r\n<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\" xmlns:x=\"urn:schemas-microsoft-com:office:excel\">\r\n<Styles>");
            b.Append("<Style ss:ID=\"Default\"><Alignment ss:Vertical=\"Center\"/><Font ss:FontName=\"Segoe UI\" ss:Size=\"10\"/></Style>");
            b.Append("<Style ss:ID=\"ti\"><Font ss:FontName=\"Segoe UI\" ss:Size=\"14\" ss:Bold=\"1\"/></Style>");
            b.Append("<Style ss:ID=\"hd\"><Alignment ss:Horizontal=\"Center\" ss:Vertical=\"Center\" ss:WrapText=\"1\"/>" + B + "<Font ss:FontName=\"Segoe UI\" ss:Size=\"10\" ss:Bold=\"1\"/><Interior ss:Color=\"#E8ECF3\" ss:Pattern=\"Solid\"/></Style>");
            b.Append("<Style ss:ID=\"tx\">" + B + "</Style><Style ss:ID=\"n0\">" + B + "<NumberFormat ss:Format=\"0\"/></Style><Style ss:ID=\"n2\">" + B + "<NumberFormat ss:Format=\"0.00\"/></Style>");
            b.Append("<Style ss:ID=\"to\"><Font ss:FontName=\"Segoe UI\" ss:Size=\"10\" ss:Bold=\"1\"/></Style></Styles>\r\n<Worksheet ss:Name=\"Khoi Luong\"><Table>\r\n<Column ss:Width=\"36\"/>");
            foreach (QuantityCol c in Cols)
            {
                int max = c.Head.Length;
                foreach (QuantityRow r in Rows) max = Math.Max(max, c.Text(r).Length);
                b.Append("<Column ss:Width=\"" + Math.Min(320, Math.Max(52, max * 6 + 14)) + "\"/>");
            }
            b.Append("\r\n<Row ss:Height=\"26\"><Cell ss:StyleID=\"ti\"><Data ss:Type=\"String\">" + Xml(Title) + "</Data></Cell></Row>\r\n<Row ss:Height=\"22\"><Cell ss:StyleID=\"hd\"><Data ss:Type=\"String\">STT</Data></Cell>");
            foreach (QuantityCol c in Cols) b.Append("<Cell ss:StyleID=\"hd\"><Data ss:Type=\"String\">" + Xml(c.Head) + "</Data></Cell>");
            b.Append("</Row>\r\n");
            for (int i = 0; i < Rows.Count; i++)
            {
                b.Append("<Row><Cell ss:StyleID=\"n0\"><Data ss:Type=\"Number\">" + (i + 1) + "</Data></Cell>");
                foreach (QuantityCol c in Cols)
                {
                    object v = Rows[i].Get(c.Key);
                    if (v is double && ((double)v != 0 || c.Key == "q")) b.Append("<Cell ss:StyleID=\"" + (c.Key == "q" ? "n0" : "n2") + "\"><Data ss:Type=\"Number\">" + Num((double)v, c) + "</Data></Cell>");
                    else b.Append("<Cell ss:StyleID=\"tx\"><Data ss:Type=\"String\">" + Xml(c.Text(Rows[i])) + "</Data></Cell>");
                }
                b.Append("</Row>\r\n");
            }
            b.Append("<Row ss:Height=\"22\"><Cell ss:StyleID=\"to\"><Data ss:Type=\"String\">Tổng cộng: " + Xml(Total) + "</Data></Cell></Row>\r\n</Table>");
            b.Append("<WorksheetOptions xmlns=\"urn:schemas-microsoft-com:office:excel\"><FreezePanes/><FrozenNoSplit/><SplitHorizontal>2</SplitHorizontal><TopRowBottomPane>2</TopRowBottomPane><ActivePane>2</ActivePane></WorksheetOptions></Worksheet></Workbook>");
            File.WriteAllText(path, b.ToString(), new UTF8Encoding(true));
        }
    }
}
