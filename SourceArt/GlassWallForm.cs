using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using WinForms = System.Windows.Forms;
using ComboBox = System.Windows.Forms.ComboBox;
using TextBox = System.Windows.Forms.TextBox;
using Panel = System.Windows.Forms.Panel;
using Form = System.Windows.Forms.Form;
using Control = System.Windows.Forms.Control;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using DColor = System.Drawing.Color;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>
    /// Chia đố theo 3 kiểu: 0 = khoảng cách cố định (phần lẻ dồn ô cuối), 1 = số ô chia đều, 2 = danh sách vị trí.
    /// Trả về danh sách vị trí (mm) gồm cả 0 và total.
    /// </summary>
    public static class GlassWallLayout
    {
        public static List<double> Lines(int mode, string txt, double total)
        {
            List<double> v = new List<double>();
            txt = (txt ?? "").Trim();
            if (mode == 0)
            {
                double s;
                if (TryNum(txt, out s) && s >= 50)
                    for (double x = s; x < total - 1 && v.Count < 500; x += s) v.Add(x);
            }
            else if (mode == 1)
            {
                double n;
                if (TryNum(txt, out n))
                {
                    int k = (int)Math.Round(n);
                    if (k > 1 && k <= 500) for (int i = 1; i < k; i++) v.Add(total * i / k);
                }
            }
            else
            {
                foreach (string t in txt.Split(new char[] { ';', ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    double x;
                    if (TryNum(t, out x) && x > 1 && x < total - 1) v.Add(x);
                }
                v.Sort();
            }
            List<double> r = new List<double>(); r.Add(0);
            foreach (double x in v) if (x - r[r.Count - 1] > 1) r.Add(x);
            if (total - r[r.Count - 1] <= 1 && r.Count > 1) r.RemoveAt(r.Count - 1);
            r.Add(total);
            return r;
        }

        public static bool TryNum(string s, out double v)
        {
            return double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
    }

    /// <summary>
    /// Dựng Vách Kính &amp; Cửa Đi: Curtain Wall + Curtain Grid theo khoảng chia + Mullion, thay Panel ô đã chọn bằng cửa đi kính
    /// (Curtain Wall Door). Đặt bằng Pick 2 điểm hoặc chọn tường có sẵn (khoét vào tường). Modeless, ESC để đóng.
    /// </summary>
    public class GlassWallForm : HDToolBaseForm
    {
        private const double MM = 304.8;
        private UIDocument _uidoc;
        private Document _doc;
        private List<WallType> _cwTypes = new List<WallType>();
        private List<MullionType> _mulTypes = new List<MullionType>();
        private List<FamilySymbol> _doorSyms = new List<FamilySymbol>();
        // Cửa: key "i,j" = ô đầu (bên trái); _span[key] = 2 khi cửa 2 cánh gộp 2 ô (bỏ đố đứng giữa)
        private readonly Dictionary<string, string> _doors = new Dictionary<string, string>();
        private readonly Dictionary<string, int> _span = new Dictionary<string, int>();
        private List<double> _xs = new List<double>(), _zs = new List<double>();
        private bool _filling, _busy, _built;

        // Vị trí đặt: 0 = chưa có, 1 = Pick 2 điểm, 2 = tường có sẵn
        private int _place;
        private XYZ _p1, _dir;
        private double _pickDist;
        private ElementId _levelId = ElementId.InvalidElementId, _hostId = ElementId.InvalidElementId, _lastWall = ElementId.InvalidElementId;
        private double _hostLen;
        private string _levelName = "";

        private TextBox txtL, txtH, txtB, txtU, txtV;
        private ComboBox cmbUMode, cmbVMode, cmbCwt, cmbMul, cmbPlace, cmbDoor, cmbDoor2;
        private HDToolSwitch swLen2;
        private WinForms.Label lblUHint, lblVHint, lblPos, lblStatus, lblCount;
        private GlassWallCanvas canvas;
        private DataGridView grid;
        private DataGridViewComboBoxColumn colDoor;
        private HDToolButton btnBuild, btnSelect;
        private HDToolStepBar steps;

        private static readonly string MemPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL", "GlassWall.txt");
        private static readonly string[] Modes = new string[] { "Khoảng cách cố định (mm)", "Số ô chia đều", "Danh sách vị trí (mm)" };

        public GlassWallForm(UIDocument uidoc)
        {
            _uidoc = uidoc; _doc = uidoc.Document;
            BuildUi();
            LoadRevitData();
            LoadInputs();
            Recalc();
        }

        public void UpdateContext(UIDocument uidoc)
        {
            if (uidoc == null || uidoc.Document.Equals(_doc)) return;
            _uidoc = uidoc; _doc = uidoc.Document;
            _place = 0; _hostId = ElementId.InvalidElementId; _lastWall = ElementId.InvalidElementId; _built = false;
            LoadRevitData(); UpdatePos(); Recalc();
        }

        // =============================== GIAO DIỆN ===============================
        private readonly List<WinForms.Label> _wrapLabels = new List<WinForms.Label>();
        private Panel _side;
        private HDToolCardPanel[] _sideCards;

        private WinForms.Label Cap(string t)
        {
            WinForms.Label l = new WinForms.Label();
            l.Text = t; l.AutoSize = true; l.Font = HDToolTheme.BodyBold; l.ForeColor = HDToolTheme.Text2;
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 6, 0, 3);
            return l;
        }

        private WinForms.Label Hint(string t)
        {
            WinForms.Label l = new WinForms.Label();
            l.Text = t; l.AutoSize = true; l.Font = HDToolTheme.Caption; l.ForeColor = HDToolTheme.Text3;
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 2, 0, 4);
            _wrapLabels.Add(l);
            return l;
        }

        private static HDToolButton B(string t, bool primary)
        {
            HDToolButton b = new HDToolButton();
            b.Text = t; b.Kind = primary ? HDToolButtonKind.Primary : HDToolButtonKind.Secondary;
            b.AutoSize = true; b.Height = 32; b.Margin = new Padding(0, 2, 0, 2);
            return b;
        }

        private static ComboBox Combo()
        {
            ComboBox c = new ComboBox(); c.DropDownStyle = ComboBoxStyle.DropDownList; c.Anchor = AnchorStyles.Left | AnchorStyles.Right; c.Margin = new Padding(0, 2, 0, 2);
            return c;
        }

        private static TextBox Box(string def)
        {
            TextBox t = new TextBox(); t.Text = def; t.Anchor = AnchorStyles.Left | AnchorStyles.Right; t.Margin = new Padding(0, 2, 0, 2);
            return t;
        }

        private static TableLayoutPanel Stack()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 1; t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.Dock = DockStyle.Fill; t.Margin = new Padding(0); t.Padding = new Padding(0);
            return t;
        }

        private static void Put(TableLayoutPanel t, Control c)
        {
            t.RowCount++; t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(c, 0, t.RowCount - 1);
        }

        private static TableLayoutPanel Field(WinForms.Label cap, Control input)
        {
            TableLayoutPanel t = Stack(); t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.Dock = DockStyle.None; t.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Put(t, cap); Put(t, input);
            return t;
        }

        private static TableLayoutPanel Half(Control a, Control b)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 2; t.RowCount = 1; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.Anchor = AnchorStyles.Left | AnchorStyles.Right; t.Margin = new Padding(0); t.Padding = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            a.Margin = new Padding(0, 0, 4, 0); b.Margin = new Padding(4, 0, 0, 0);
            a.Anchor = AnchorStyles.Left | AnchorStyles.Right; b.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            t.Controls.Add(a, 0, 0); t.Controls.Add(b, 1, 0);
            return t;
        }

        private static HDToolCardPanel Card(string title, DColor dot, out TableLayoutPanel body)
        {
            HDToolCardPanel c = new HDToolCardPanel(); c.Padding = new Padding(14, 8, 14, 12);
            body = Stack();
            HDToolSectionLabel sec = new HDToolSectionLabel(); sec.Text = title; sec.DotColor = dot; sec.Height = 26; sec.Dock = DockStyle.Fill; sec.Margin = new Padding(0);
            Put(body, sec);
            c.Controls.Add(body);
            return c;
        }

        private void LayoutSide()
        {
            if (_side == null || _sideCards == null) return;
            int w = _side.ClientSize.Width - _side.Padding.Horizontal;
            if (w < 50) return;
            foreach (WinForms.Label l in _wrapLabels) l.MaximumSize = new Size(Math.Max(40, w - 30 - l.Margin.Left), 0);
            int y = _side.Padding.Top + _side.AutoScrollPosition.Y;
            foreach (HDToolCardPanel c in _sideCards)
            {
                Control inner = c.Controls[0];
                int ih = inner.GetPreferredSize(new Size(w - c.Padding.Horizontal, 0)).Height;
                c.SetBounds(_side.Padding.Left, y, w, ih + c.Padding.Vertical);
                y += c.Height + 10;
            }
        }

        private void BuildUi()
        {
            Text = "HDTOOL - Dựng Cửa Kính Mullion";
            ClientSize = new Size(1320, 880);
            MinimumSize = new Size(1100, 720);
            StartPosition = FormStartPosition.CenterScreen;
            Font = HDToolTheme.Body;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 4; root.Margin = new Padding(0); root.Padding = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            Controls.Add(root);

            HDToolHeader head = new HDToolHeader();
            head.IconKey = "glasswall"; head.Title = "Dựng Cửa Kính Mullion";
            head.Subtitle = "Curtain Wall + đố đứng / đố ngang theo khoảng chia · bấm ô trên mặt đứng để đặt cửa đi kính";
            head.Chips = new string[] { "Không khoá Revit", "ESC đóng" };
            head.Dock = DockStyle.Fill; head.Margin = new Padding(0);
            root.Controls.Add(head, 0, 0);
            steps = new HDToolStepBar();
            steps.Steps = new string[] { "Kích thước & chia đố", "Chọn ô cửa", "Vị trí", "Dựng" };
            steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0);
            root.Controls.Add(steps, 0, 1);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0); body.Padding = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 370)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 2);

            // --- Cột trái ---
            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0);
            body.Controls.Add(_side, 0, 0);

            TableLayoutPanel s1, s2, s3, s4, s5;
            HDToolCardPanel c1 = Card("1 · Kích thước vách (mm)", DColor.FromArgb(79, 70, 229), out s1);
            txtL = Box("7200"); txtH = Box("3300"); txtB = Box("0");
            Put(s1, Half(Field(Cap("Chiều dài"), txtL), Field(Cap("Chiều cao"), txtH)));
            Put(s1, Field(Cap("Cao độ chân so với Level"), txtB));

            HDToolCardPanel c2 = Card("2 · Đố đứng (chia theo chiều dài)", DColor.FromArgb(14, 165, 233), out s2);
            cmbUMode = Combo(); cmbUMode.Items.AddRange(Modes);
            txtU = Box("1200");
            Put(s2, Field(Cap("Kiểu chia"), cmbUMode));
            Put(s2, Field(Cap("Giá trị"), txtU));
            lblUHint = Hint(""); Put(s2, lblUHint);

            HDToolCardPanel c3 = Card("3 · Đố ngang (chia theo chiều cao)", DColor.FromArgb(20, 184, 166), out s3);
            cmbVMode = Combo(); cmbVMode.Items.AddRange(Modes);
            txtV = Box("2400");
            Put(s3, Field(Cap("Kiểu chia"), cmbVMode));
            Put(s3, Field(Cap("Giá trị"), txtV));
            lblVHint = Hint(""); Put(s3, lblVHint);

            HDToolCardPanel c4 = Card("4 · Loại vách / đố / cửa", DColor.FromArgb(245, 158, 11), out s4);
            cmbCwt = Combo(); cmbMul = Combo(); cmbDoor = Combo(); cmbDoor2 = Combo(); cmbPlace = Combo();
            cmbPlace.Items.AddRange(new object[] { "Cửa 1 cánh", "Cửa 2 cánh trong 1 ô", "Cửa 2 cánh gộp 2 ô (bỏ đố giữa)" });
            Put(s4, Field(Cap("Curtain Wall Type (gốc để nhân bản)"), cmbCwt));
            Put(s4, Field(Cap("Mullion Type (đố)"), cmbMul));
            Put(s4, Field(Cap("Bấm trái vào ô để đặt"), cmbPlace));
            Put(s4, Field(Cap("Cửa 1 cánh mặc định"), cmbDoor));
            Put(s4, Field(Cap("Cửa 2 cánh mặc định"), cmbDoor2));
            HDToolButton bLoad = B("Nạp Cửa Kính Từ Thư Viện / File .rfa", false); bLoad.Anchor = AnchorStyles.Left | AnchorStyles.Right; bLoad.Margin = new Padding(0, 6, 0, 2);
            Put(s4, bLoad);
            Put(s4, Hint("Dự án thiếu cửa Curtain Wall: tool tự tìm trong thư viện Revit, không thấy thì cho chọn file .rfa. Bấm phải vào ô để đổi loại / gộp / tách."));

            HDToolCardPanel c5 = Card("5 · Vị trí đặt", DColor.FromArgb(22, 163, 74), out s5);
            HDToolButton bPick2 = B("Pick 2 Điểm Trên Mặt Bằng", false); bPick2.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            HDToolButton bPickW = B("Chọn Tường Có Sẵn (Khoét Vào Tường)", false); bPickW.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Put(s5, bPick2); Put(s5, bPickW);
            swLen2 = new HDToolSwitch(); swLen2.Text = "Chiều dài = khoảng cách 2 điểm pick"; swLen2.Anchor = AnchorStyles.Left | AnchorStyles.Right; swLen2.Margin = new Padding(0, 6, 0, 0);
            Put(s5, swLen2);
            lblPos = Hint(""); lblPos.ForeColor = HDToolTheme.Text2; lblPos.Margin = new Padding(0, 6, 0, 0);
            Put(s5, lblPos);

            _sideCards = new HDToolCardPanel[] { c1, c2, c3, c4, c5 };
            foreach (HDToolCardPanel c in _sideCards) _side.Controls.Add(c);
            _side.Resize += (s_, e_) => LayoutSide();
            lblPos.TextChanged += (s_, e_) => LayoutSide();
            lblUHint.TextChanged += (s_, e_) => LayoutSide();
            lblVHint.TextChanged += (s_, e_) => LayoutSide();

            // --- Vùng chính: mặt đứng + bảng ô cửa ---
            TableLayoutPanel work = new TableLayoutPanel();
            work.Dock = DockStyle.Fill; work.ColumnCount = 1; work.RowCount = 2; work.Margin = new Padding(0); work.Padding = new Padding(2, 12, 12, 12);
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            work.RowStyles.Add(new RowStyle(SizeType.Percent, 68)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
            body.Controls.Add(work, 1, 0);

            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0, 0, 0, 12); cv.Padding = new Padding(1);
            TableLayoutPanel cvl = new TableLayoutPanel(); cvl.Dock = DockStyle.Fill; cvl.ColumnCount = 1; cvl.RowCount = 2; cvl.Margin = new Padding(0);
            cvl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); cvl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            WinForms.Label cvt = new WinForms.Label(); cvt.Text = "Mặt đứng xem trước  ·  bấm trái: đặt / bỏ cửa  ·  bấm phải: chọn loại cửa cho ô";
            cvt.Font = HDToolTheme.CardTitle; cvt.AutoSize = true; cvt.Anchor = AnchorStyles.Left; cvt.Margin = new Padding(13, 0, 0, 0);
            canvas = new GlassWallCanvas(); canvas.Dock = DockStyle.Fill; canvas.Margin = new Padding(0);
            canvas.Doors = _doors; canvas.Span = _span; canvas.IsDouble = IsDoubleDoor; canvas.TargetOf = TargetOf;
            cvl.Controls.Add(cvt, 0, 0); cvl.Controls.Add(canvas, 0, 1);
            cv.Controls.Add(cvl);
            work.Controls.Add(cv, 0, 0);

            HDToolCardPanel tb = new HDToolCardPanel(); tb.Dock = DockStyle.Fill; tb.Margin = new Padding(0); tb.Padding = new Padding(1);
            TableLayoutPanel tbl = new TableLayoutPanel(); tbl.Dock = DockStyle.Fill; tbl.ColumnCount = 2; tbl.RowCount = 2; tbl.Margin = new Padding(0);
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            WinForms.Label tbt = new WinForms.Label(); tbt.Text = "Ô cửa đã chọn (chọn nhiều dòng rồi bấm phải để đổi loại cửa cả vùng)"; tbt.Font = HDToolTheme.CardTitle; tbt.AutoSize = true; tbt.Anchor = AnchorStyles.Left; tbt.Margin = new Padding(13, 0, 0, 0);
            lblCount = new WinForms.Label(); lblCount.AutoSize = true; lblCount.Anchor = AnchorStyles.Right; lblCount.Font = HDToolTheme.BodyBold; lblCount.ForeColor = HDToolTheme.Accent; lblCount.Margin = new Padding(0, 0, 12, 0);
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill; grid.BorderStyle = BorderStyle.None; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.RowTemplate.Height = 26; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.DataError += (s_, e_) => { e_.ThrowException = false; };
            grid.Columns.Add(Col("Cột", 30));
            grid.Columns.Add(Col("Hàng", 30));
            grid.Columns.Add(Col("Rộng x Cao (mm)", 70));
            grid.Columns.Add(Col("Kiểu", 70));
            colDoor = new DataGridViewComboBoxColumn(); colDoor.HeaderText = "Loại cửa"; colDoor.FillWeight = 170; colDoor.FlatStyle = FlatStyle.Flat;
            colDoor.MinimumWidth = 120; colDoor.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(colDoor);
            grid.Columns.Add(Col("Ghi chú", 90));
            tbl.Controls.Add(tbt, 0, 0); tbl.Controls.Add(lblCount, 1, 0);
            tbl.Controls.Add(grid, 0, 1); tbl.SetColumnSpan(grid, 2);
            tb.Controls.Add(tbl);
            work.Controls.Add(tb, 0, 1);

            // --- Chân ---
            TableLayoutPanel foot = new TableLayoutPanel(); foot.Dock = DockStyle.Fill; foot.ColumnCount = 4; foot.RowCount = 1; foot.Margin = new Padding(0); foot.Padding = new Padding(16, 0, 16, 0);
            foot.BackColor = HDToolTheme.Surface;
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foot.Paint += (s_, e_) => { using (Pen p = new Pen(HDToolTheme.Line)) e_.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold;
            lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            foot.Resize += (s_, e_) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - 700), 0); };
            btnSelect = B("Chọn Vách Vừa Dựng", false); btnSelect.Height = 40; btnSelect.Anchor = AnchorStyles.Right; btnSelect.Margin = new Padding(0, 0, 10, 0); btnSelect.Enabled = false;
            HDToolButton bClose = B("Đóng (ESC)", false); bClose.Height = 40; bClose.Anchor = AnchorStyles.Right; bClose.Margin = new Padding(0, 0, 10, 0);
            btnBuild = B("DỰNG VÁCH KÍNH VÀO REVIT", true); btnBuild.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnBuild.AutoSize = false; btnBuild.Size = new Size(Math.Max(270, TextRenderer.MeasureText(btnBuild.Text, btnBuild.Font).Width + 40), 40); btnBuild.Anchor = AnchorStyles.Right; btnBuild.Margin = new Padding(0);
            foot.Controls.Add(lblStatus, 0, 0); foot.Controls.Add(btnSelect, 1, 0); foot.Controls.Add(bClose, 2, 0); foot.Controls.Add(btnBuild, 3, 0);
            root.Controls.Add(foot, 0, 3);

            // --- Sự kiện ---
            foreach (TextBox t in new TextBox[] { txtL, txtH, txtB, txtU, txtV })
                t.TextChanged += (s_, e_) => { if (!_filling) { SaveInputs(); Recalc(); } };
            cmbUMode.SelectedIndexChanged += (s_, e_) => ModeChanged(true);
            cmbVMode.SelectedIndexChanged += (s_, e_) => ModeChanged(false);
            cmbCwt.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbCwt.SelectedItem != null) Remember("CWT", cmbCwt.SelectedItem.ToString()); };
            cmbMul.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbMul.SelectedItem != null) Remember("MUL", cmbMul.SelectedItem.ToString()); };
            cmbDoor.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbDoor.SelectedItem != null) Remember("DOOR", cmbDoor.SelectedItem.ToString()); };
            cmbDoor2.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbDoor2.SelectedItem != null) Remember("DOOR2", cmbDoor2.SelectedItem.ToString()); };
            cmbPlace.SelectedIndexChanged += (s_, e_) =>
            {
                if (_filling) return;
                Remember("PLACE", cmbPlace.SelectedIndex.ToString(CultureInfo.InvariantCulture));
                if (cmbPlace.SelectedIndex > 0 && !_doorSyms.Any(s => IsDoubleDoor(SymName(s)))) LoadDoorFamilies(true);
            };
            bLoad.Click += (s_, e_) => LoadDoorFamilies(null);
            swLen2.CheckedChanged += (s_, e_) => { if (!_filling) Remember("LEN2", swLen2.Checked ? "1" : "0"); };
            canvas.CellClicked += CellClicked;
            canvas.CellRightClicked += CellRightClicked;
            canvas.DimClicked += DimClicked;
            canvas.MullionMoved += MoveMullion;
            canvas.MullionRightClicked += MullionRightClicked;
            grid.CurrentCellDirtyStateChanged += (s_, e_) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += Grid_CellValueChanged;
            grid.SelectionChanged += (s_, e_) => { if (_filling) return; string k = grid.CurrentRow != null ? grid.CurrentRow.Tag as string : null; canvas.Marked = k; canvas.Invalidate(); };
            bPick2.Click += (s_, e_) => PickTwoPoints();
            bPickW.Click += (s_, e_) => PickWall();
            btnSelect.Click += (s_, e_) => SelectBuilt();
            btnBuild.Click += (s_, e_) => Build();
            bClose.Click += (s_, e_) => Close();
            Shown += (s_, e_) => LayoutSide();
            UpdatePos();
        }

        private static DataGridViewTextBoxColumn Col(string h, int w)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = h; c.ReadOnly = true; c.FillWeight = w; c.MinimumWidth = Math.Max(40, TextRenderer.MeasureText(h, HDToolTheme.BodyBold).Width + 24);
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                if (Width > wa.Width || Height > wa.Height) { Width = Math.Min(Width, wa.Width); Height = Math.Min(Height, wa.Height); }
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            }
            catch { }
        }

        // =============================== NHỚ LỰA CHỌN ===============================
        private static Dictionary<string, string> LoadMem()
        {
            Dictionary<string, string> m = new Dictionary<string, string>();
            try
            {
                if (File.Exists(MemPath))
                    foreach (string l in File.ReadAllLines(MemPath, System.Text.Encoding.UTF8))
                    {
                        int i = l.IndexOf('='); if (i > 0) m[l.Substring(0, i)] = l.Substring(i + 1);
                    }
            }
            catch { }
            return m;
        }

        private static string Mem(string key, string def) { string v; return LoadMem().TryGetValue(key, out v) ? v : def; }

        private static void Remember(string key, string val)
        {
            try
            {
                Dictionary<string, string> m = LoadMem(); m[key] = val ?? "";
                Directory.CreateDirectory(Path.GetDirectoryName(MemPath));
                File.WriteAllLines(MemPath, m.Select(kv => kv.Key + "=" + kv.Value).ToArray(), System.Text.Encoding.UTF8);
            }
            catch { }
        }

        private static bool PickMem(ComboBox c, string key)
        {
            string v = Mem(key, null);
            if (string.IsNullOrEmpty(v)) return false;
            int i = c.Items.IndexOf(v); if (i < 0) return false;
            c.SelectedIndex = i; return true;
        }

        private void LoadInputs()
        {
            _filling = true;
            try
            {
                txtL.Text = Mem("L", "7200"); txtH.Text = Mem("H", "3300"); txtB.Text = Mem("B", "0");
                int um, vm;
                if (!int.TryParse(Mem("UM", "0"), out um) || um < 0 || um > 2) um = 0;
                if (!int.TryParse(Mem("VM", "2"), out vm) || vm < 0 || vm > 2) vm = 2;
                cmbUMode.SelectedIndex = um; cmbVMode.SelectedIndex = vm;
                txtU.Text = Mem("UV", "1200"); txtV.Text = Mem("VV", "2400");
                swLen2.Checked = Mem("LEN2", "0") == "1";
                int pl; if (!int.TryParse(Mem("PLACE", "0"), out pl) || pl < 0 || pl > 2) pl = 0;
                cmbPlace.SelectedIndex = pl;
                _doors.Clear(); _span.Clear();
                foreach (string part in Mem("DOORS", "").Split(new string[] { ";;" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int i = part.IndexOf('>'); if (i > 0) _doors[part.Substring(0, i)] = part.Substring(i + 1);
                }
                foreach (string k in Mem("SPANS", "").Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                    if (_doors.ContainsKey(k)) _span[k] = 2;
                // Loại cửa nhớ từ lần trước không còn trong dự án -> đổi sang loại mặc định tương ứng (hoặc bỏ)
                foreach (string k in _doors.Keys.ToList())
                {
                    if (cmbDoor.Items.Contains(_doors[k])) continue;
                    ComboBox src = (_span.ContainsKey(k) || IsDoubleDoor(_doors[k])) ? cmbDoor2 : cmbDoor;
                    if (src.SelectedItem != null) _doors[k] = src.SelectedItem.ToString(); else { _doors.Remove(k); _span.Remove(k); }
                }
                SetHints();
            }
            finally { _filling = false; }
        }

        private void SaveInputs()
        {
            Remember("L", txtL.Text.Trim()); Remember("H", txtH.Text.Trim()); Remember("B", txtB.Text.Trim());
            Remember("UV", txtU.Text.Trim()); Remember("VV", txtV.Text.Trim());
        }

        private void SaveDoors()
        {
            foreach (string k in _span.Keys.ToList()) if (!_doors.ContainsKey(k) || _span[k] < 2) _span.Remove(k);
            Remember("DOORS", string.Join(";;", _doors.Select(kv => kv.Key + ">" + kv.Value).ToArray()));
            Remember("SPANS", string.Join(";", _span.Keys.ToArray()));
        }

        private int SpanOf(string k) { int s; return k != null && _span.TryGetValue(k, out s) ? s : 1; }

        /// <summary>Cửa đang phủ ô (i,j): chính ô đó, hoặc cửa gộp 2 ô bắt đầu từ ô bên trái.</summary>
        private string OwnerOf(int i, int j)
        {
            string a = i + "," + j; if (_doors.ContainsKey(a)) return a;
            string b = (i - 1) + "," + j; if (i > 0 && _doors.ContainsKey(b) && SpanOf(b) == 2) return b;
            return null;
        }

        /// <summary>Vùng sẽ đặt / bỏ khi bấm trái vào ô (i,j) theo kiểu đặt đang chọn.</summary>
        private GlassWallTarget TargetOf(int i, int j)
        {
            GlassWallTarget t = new GlassWallTarget(); t.J = j; t.I = i; t.Span = 1;
            string o = OwnerOf(i, j);
            if (o != null) { int oi, oj; ParseKey(o, out oi, out oj); t.I = oi; t.Span = SpanOf(o); t.Exist = true; return t; }
            if (cmbPlace.SelectedIndex == 2)
            {
                int nc = Math.Max(0, _xs.Count - 1);
                int a = i + 1 >= nc ? i - 1 : i;
                if (a < 0) return t;
                if (OwnerOf(a, j) != null || OwnerOf(a + 1, j) != null) { t.Blocked = true; return t; }
                t.I = a; t.Span = 2;
            }
            return t;
        }

        private void ModeChanged(bool u)
        {
            if (_filling) return;
            ComboBox c = u ? cmbUMode : cmbVMode; TextBox t = u ? txtU : txtV;
            int m = Math.Max(0, c.SelectedIndex);
            _filling = true;
            t.Text = m == 0 ? (u ? "1200" : "1100") : m == 1 ? (u ? "6" : "3") : (u ? "1200; 2400; 3600" : "2400");
            _filling = false;
            Remember(u ? "UM" : "VM", m.ToString(CultureInfo.InvariantCulture));
            SaveInputs(); SetHints(); Recalc();
        }

        // =============================== NHẬP SỐ TRÊN DIM ===============================
        private TextBox _dimEdit;
        private int _dimKind, _dimIdx;
        private bool _dimBusy;

        private static string Mm(double v) { return Math.Round(v).ToString(CultureInfo.InvariantCulture); }

        /// <summary>Bấm vào dim trên mặt đứng: hiện ô nhập ngay tại chỗ, Enter / bấm ra ngoài để áp dụng.</summary>
        private void DimClicked(int kind, int idx, Rectangle r, double val)
        {
            if (_dimEdit == null)
            {
                _dimEdit = new TextBox();
                _dimEdit.Font = HDToolTheme.BodyBold;
                _dimEdit.TextAlign = HorizontalAlignment.Center;
                _dimEdit.BorderStyle = BorderStyle.FixedSingle;
                _dimEdit.KeyDown += (s_, e_) => { if (e_.KeyCode == Keys.Enter) { e_.SuppressKeyPress = true; CommitDim(); } };
                _dimEdit.Leave += (s_, e_) => CommitDim();
                canvas.Controls.Add(_dimEdit);
            }
            _dimKind = kind; _dimIdx = idx;
            int w = Math.Max(84, TextRenderer.MeasureText("000000", HDToolTheme.BodyBold).Width + 20);
            int h = _dimEdit.PreferredHeight;
            int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            _dimEdit.Bounds = new Rectangle(Math.Max(2, Math.Min(canvas.Width - w - 2, cx - w / 2)), Math.Max(2, Math.Min(canvas.Height - h - 2, cy - h / 2)), w, h);
            _dimEdit.Text = Mm(val);
            _dimEdit.Visible = true;
            _dimEdit.BringToFront();
            _dimEdit.Focus();
            _dimEdit.SelectAll();
            SetStatus((kind == 0 ? "Rộng ô " + (idx + 1) : kind == 1 ? "Chiều dài vách" : kind == 2 ? "Cao hàng " + (idx + 1) : "Chiều cao vách")
                + ": nhập số mm rồi Enter.", false);
        }

        private void CommitDim()
        {
            if (_dimEdit == null || !_dimEdit.Visible || _dimBusy) return;
            _dimBusy = true;
            try
            {
                string s = _dimEdit.Text;
                _dimEdit.Visible = false;
                canvas.Focus();
                double v;
                if (!GlassWallLayout.TryNum(s, out v) || v < 50) { SetStatus("Kích thước không hợp lệ (tối thiểu 50 mm).", true); return; }
                ApplyDim(_dimKind, _dimIdx, v);
            }
            finally { _dimBusy = false; }
        }

        /// <summary>
        /// Tổng dài / cao: đổi ô Chiều dài / Chiều cao, giữ kiểu chia.
        /// Một ô / một hàng: dời đố bên phải (bên trên) của ô đó, ô kế tiếp bù phần chênh để giữ tổng
        /// (ô cuối thì ô trước bù); kiểu chia chuyển sang "Danh sách vị trí".
        /// </summary>
        private void ApplyDim(int kind, int idx, double v)
        {
            bool u = kind <= 1;
            if (kind == 1 || kind == 3)
            {
                if (v < 300) { SetStatus("Chiều dài / chiều cao tối thiểu 300 mm.", true); return; }
                (u ? txtL : txtH).Text = Mm(v);
                SetStatus((u ? "Đã đổi chiều dài vách: " : "Đã đổi chiều cao vách: ") + Mm(v) + " mm.", false);
                return;
            }
            List<double> p = new List<double>(u ? _xs : _zs);
            int n = p.Count - 1;
            if (n < 1 || idx < 0 || idx >= n) return;
            if (n == 1) { ApplyDim(u ? 1 : 3, 0, v); return; }
            double d = v - (p[idx + 1] - p[idx]);
            if (idx < n - 1)
            {
                if (p[idx + 2] - (p[idx + 1] + d) < 50) { SetStatus("Ô kế bên còn dưới 50 mm, không đổi được. Sửa tổng chiều dài / cao trước.", true); return; }
                p[idx + 1] += d;
            }
            else
            {
                if ((p[idx] - d) - p[idx - 1] < 50) { SetStatus("Ô kế bên còn dưới 50 mm, không đổi được. Sửa tổng chiều dài / cao trước.", true); return; }
                p[idx] -= d;
            }
            string list = string.Join("; ", p.Skip(1).Take(n - 1).Select(Mm).ToArray());
            _filling = true;
            (u ? cmbUMode : cmbVMode).SelectedIndex = 2;
            (u ? txtU : txtV).Text = list;
            _filling = false;
            Remember(u ? "UM" : "VM", "2");
            SaveInputs(); SetHints(); Recalc();
            SetStatus((u ? "Rộng ô " : "Cao hàng ") + (idx + 1) + " = " + Mm(v) + " mm (" + (idx < n - 1 ? "ô kế tiếp" : "ô trước") + " tự bù, giữ tổng). Kiểu chia chuyển sang danh sách vị trí.", false);
        }

        private void SetHints()
        {
            lblUHint.Text = HintText(cmbUMode.SelectedIndex, true);
            lblVHint.Text = HintText(cmbVMode.SelectedIndex, false);
        }

        private static string HintText(int m, bool u)
        {
            if (m == 0) return "Nhập khoảng cách đố (mm). Phần lẻ dồn vào ô cuối.";
            if (m == 1) return "Nhập số ô, tự chia đều.";
            return u ? "Vị trí đố tính từ đầu vách, cách nhau dấu ; (vd 1200; 2400)." : "Cao độ đố tính từ chân vách, cách nhau dấu ; (vd 2400 = đỉnh cửa).";
        }

        // =============================== DỮ LIỆU REVIT ===============================
        private static string SymName(FamilySymbol s) { return s.FamilyName + " : " + s.Name; }
        private static string MulName(MullionType m) { return m.FamilyName + " : " + m.Name; }

        private static bool CatIs(FamilySymbol s, BuiltInCategory c)
        {
            return s.Category != null && s.Category.Id.Equals(new ElementId(c));
        }

        /// <summary>Loại đặt được vào ô Curtain Wall: cửa / cửa sổ / panel family có sẵn trong dự án (Door-Curtain-Wall, Dbl Glass, Spider Panel...).</summary>
        private static bool IsCurtainDoor(FamilySymbol s)
        {
            bool door = CatIs(s, BuiltInCategory.OST_Doors), panel = CatIs(s, BuiltInCategory.OST_CurtainWallPanels), win = CatIs(s, BuiltInCategory.OST_Windows);
            if (!door && !panel && !win) return false;
            try { if (s.Family != null && s.Family.IsCurtainPanelFamily) return true; } catch { }
            if (panel) return true;
            string n = (s.FamilyName ?? "").ToUpperInvariant();
            return n.Contains("CURTAIN") || n.Contains("STOREFRONT");
        }

        private bool IsDoubleDoor(string name)
        {
            string n = (name ?? "").ToUpperInvariant();
            return n.Contains("DOUBLE") || n.Contains("2 CÁNH") || n.Contains("HAI CÁNH") || n.Contains("DBL");
        }

        private void LoadRevitData()
        {
            _filling = true;
            try
            {
                _cwTypes = new FilteredElementCollector(_doc).OfClass(typeof(WallType)).Cast<WallType>()
                    .Where(t => t.Kind == WallKind.Curtain && !t.Name.StartsWith("HDTOOL", StringComparison.OrdinalIgnoreCase)).OrderBy(t => t.Name).ToList();
                if (_cwTypes.Count == 0)
                    _cwTypes = new FilteredElementCollector(_doc).OfClass(typeof(WallType)).Cast<WallType>().Where(t => t.Kind == WallKind.Curtain).OrderBy(t => t.Name).ToList();
                _mulTypes = new FilteredElementCollector(_doc).OfClass(typeof(MullionType)).Cast<MullionType>().OrderBy(m => MulName(m)).ToList();
                _doorSyms = new FilteredElementCollector(_doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                    .Where(IsCurtainDoor).OrderBy(s => SymName(s)).ToList();

                cmbCwt.Items.Clear(); foreach (WallType t in _cwTypes) cmbCwt.Items.Add(t.Name);
                if (!PickMem(cmbCwt, "CWT") && cmbCwt.Items.Count > 0) cmbCwt.SelectedIndex = 0;
                cmbMul.Items.Clear(); foreach (MullionType m in _mulTypes) cmbMul.Items.Add(MulName(m));
                if (!PickMem(cmbMul, "MUL") && cmbMul.Items.Count > 0)
                {
                    int i = _mulTypes.FindIndex(m => MulName(m).ToUpperInvariant().Contains("RECTANGULAR"));
                    cmbMul.SelectedIndex = Math.Max(0, i);
                }
                cmbDoor.Items.Clear(); cmbDoor2.Items.Clear(); colDoor.Items.Clear();
                foreach (FamilySymbol s in _doorSyms) { cmbDoor.Items.Add(SymName(s)); cmbDoor2.Items.Add(SymName(s)); colDoor.Items.Add(SymName(s)); }
                if (!PickMem(cmbDoor, "DOOR") && cmbDoor.Items.Count > 0)
                {
                    int i = _doorSyms.FindIndex(s => !IsDoubleDoor(SymName(s)));
                    cmbDoor.SelectedIndex = Math.Max(0, i);
                }
                if (!PickMem(cmbDoor2, "DOOR2") && cmbDoor2.Items.Count > 0)
                {
                    int i = _doorSyms.FindIndex(s => IsDoubleDoor(SymName(s)));
                    cmbDoor2.SelectedIndex = Math.Max(0, i);
                }
                // Ô cửa nhớ từ lần trước mà loại cửa không còn trong dự án -> đổi sang loại mặc định
                foreach (string k in _doors.Keys.ToList())
                    if (!cmbDoor.Items.Contains(_doors[k])) { if (cmbDoor.SelectedItem != null) _doors[k] = cmbDoor.SelectedItem.ToString(); else _doors.Remove(k); }

                RView v = _uidoc.ActiveView;
                Level lv = v != null ? v.GenLevel : null;
                if (_place == 0) { _levelId = lv != null ? lv.Id : ElementId.InvalidElementId; _levelName = lv != null ? lv.Name : ""; }
            }
            catch (Exception ex) { SetStatus("Lỗi đọc dữ liệu Revit: " + ex.Message, true); }
            finally { _filling = false; }
        }

        // =============================== TÍNH LƯỚI + BẢNG ===============================
        private bool ReadSize(out double L, out double H, out double B)
        {
            L = H = B = 0;
            return GlassWallLayout.TryNum(txtL.Text, out L) && GlassWallLayout.TryNum(txtH.Text, out H) && GlassWallLayout.TryNum(txtB.Text, out B)
                && L >= 300 && H >= 300 && L <= 300000 && H <= 100000;
        }

        private void Recalc()
        {
            double L, H, B;
            if (!ReadSize(out L, out H, out B)) { _xs = new List<double>(); _zs = new List<double>(); }
            else
            {
                _xs = GlassWallLayout.Lines(Math.Max(0, cmbUMode.SelectedIndex), txtU.Text, L);
                _zs = GlassWallLayout.Lines(Math.Max(0, cmbVMode.SelectedIndex), txtV.Text, H);
            }
            int nc = Math.Max(0, _xs.Count - 1), nr = Math.Max(0, _zs.Count - 1);
            bool changed = false;
            foreach (string k in _doors.Keys.ToList())
            {
                int i, j;
                if (!ParseKey(k, out i, out j) || i + SpanOf(k) > nc || j >= nr) { _doors.Remove(k); _span.Remove(k); changed = true; }
            }
            if (changed) SaveDoors();
            canvas.Xs = _xs; canvas.Zs = _zs; canvas.Invalidate();
            FillGrid();
            UpdateStatus();
        }

        private static bool ParseKey(string k, out int i, out int j)
        {
            i = j = -1;
            string[] p = (k ?? "").Split(',');
            return p.Length == 2 && int.TryParse(p[0], out i) && int.TryParse(p[1], out j) && i >= 0 && j >= 0;
        }

        private void FillGrid()
        {
            _filling = true;
            try
            {
                HashSet<string> sel = new HashSet<string>();
                foreach (DataGridViewRow r in grid.SelectedRows) if (r.Tag is string) sel.Add((string)r.Tag);
                grid.Rows.Clear();
                foreach (string k in _doors.Keys.OrderBy(k => { int i, j; ParseKey(k, out i, out j); return j * 10000 + i; }))
                {
                    int i, j; ParseKey(k, out i, out j);
                    int sp = SpanOf(k);
                    bool dbl = IsDoubleDoor(_doors[k]);
                    double w = _xs[i + sp] - _xs[i], h = _zs[j + 1] - _zs[j];
                    string note = j > 0 ? "Ô không sát sàn"
                        : sp == 2 && !dbl ? "Gộp 2 ô nhưng chọn cửa 1 cánh"
                        : dbl && w < 1200 ? "Cửa 2 cánh hẹp hơn 1200 mm"
                        : !dbl && w < 700 ? "Ô hẹp hơn 700 mm" : "OK";
                    string col = sp == 2 ? (i + 1) + "–" + (i + 2) : (i + 1).ToString(CultureInfo.InvariantCulture);
                    string kind = (dbl ? "2 cánh" : "1 cánh") + (sp == 2 ? " · gộp 2 ô" : "");
                    int n = grid.Rows.Add(col, (j + 1).ToString(CultureInfo.InvariantCulture),
                        Math.Round(w).ToString(CultureInfo.InvariantCulture) + " x " + Math.Round(h).ToString(CultureInfo.InvariantCulture),
                        kind, colDoor.Items.Contains(_doors[k]) ? _doors[k] : null, note);
                    DataGridViewRow row = grid.Rows[n]; row.Tag = k;
                    if (note != "OK") row.Cells[5].Style.ForeColor = HDToolTheme.Warn;
                    row.Selected = sel.Contains(k);
                }
                lblCount.Text = _doors.Count + " cửa";
            }
            finally { _filling = false; }
        }

        private void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0 || e.ColumnIndex != 4) return;
            DataGridViewRow r = grid.Rows[e.RowIndex];
            string k = r.Tag as string; object v = r.Cells[4].Value;
            if (k == null || v == null) return;
            _doors[k] = v.ToString();
            SaveDoors();
            HDToolGridMulti.Defer(this, () => { canvas.Invalidate(); FillGrid(); UpdateStatus(); });
        }

        private void Changed() { SaveDoors(); canvas.Invalidate(); FillGrid(); UpdateStatus(); }

        private void CellClicked(int i, int j)
        {
            GlassWallTarget t = TargetOf(i, j);
            string k = t.I + "," + t.J;
            if (t.Exist) { _doors.Remove(k); _span.Remove(k); Changed(); return; }
            if (t.Blocked) { SetStatus("Ô bên cạnh đã có cửa, không gộp 2 ô được. Bỏ cửa bên cạnh hoặc đổi kiểu đặt.", true); return; }
            ComboBox src = cmbPlace.SelectedIndex > 0 ? cmbDoor2 : cmbDoor;
            if (src.SelectedItem == null)
            {
                SetStatus("Dự án chưa có cửa Curtain Wall " + (cmbPlace.SelectedIndex > 0 ? "2 cánh" : "") + ". Bấm [Nạp Cửa Kính Từ Thư Viện / File .rfa] ở thẻ 4.", true);
                return;
            }
            _doors[k] = src.SelectedItem.ToString();
            if (t.Span == 2) _span[k] = 2; else _span.Remove(k);
            Changed();
        }

        private void CellRightClicked(int i, int j, Point screen)
        {
            int nc = Math.Max(0, _xs.Count - 1);
            string o = OwnerOf(i, j);
            string cur = null; if (o != null) _doors.TryGetValue(o, out cur);
            string k0 = i + "," + j;
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripLabel head = new ToolStripLabel("Ô cột " + (i + 1) + " · hàng " + (j + 1)); head.Font = HDToolTheme.BodyBold; head.ForeColor = HDToolTheme.Text3;
            m.Items.Add(head);
            if (cmbDoor.Items.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem("Dự án chưa có cửa Curtain Wall (bấm Nạp Cửa Kính ở thẻ 4)"); none.Enabled = false; m.Items.Add(none);
            }
            foreach (object ob in cmbDoor.Items)
            {
                string name = ob.ToString();
                ToolStripMenuItem it = new ToolStripMenuItem((name == cur ? "● " : "○ ") + name);
                if (name == cur) it.Font = HDToolTheme.BodyBold;
                it.Click += (s_, e_) => { _doors[o ?? k0] = name; Changed(); };
                m.Items.Add(it);
            }
            m.Items.Add(new ToolStripSeparator());
            if (o != null && SpanOf(o) == 2)
            {
                ToolStripMenuItem split = new ToolStripMenuItem("Tách cửa gộp về 1 ô");
                split.Click += (s_, e_) => { _span.Remove(o); Changed(); };
                m.Items.Add(split);
            }
            else
            {
                Action<int> merge = a =>
                {
                    string door = cur != null && IsDoubleDoor(cur) ? cur : cmbDoor2.SelectedItem != null ? cmbDoor2.SelectedItem.ToString() : cur;
                    if (door == null) { SetStatus("Dự án chưa có cửa Curtain Wall 2 cánh. Bấm [Nạp Cửa Kính Từ Thư Viện / File .rfa] ở thẻ 4.", true); return; }
                    if (o != null) { _doors.Remove(o); _span.Remove(o); }
                    string k = a + "," + j; _doors[k] = door; _span[k] = 2; Changed();
                };
                if (i > 0 && OwnerOf(i - 1, j) == null)
                {
                    ToolStripMenuItem ml = new ToolStripMenuItem("Cửa 2 cánh gộp với ô bên trái"); ml.Click += (s_, e_) => merge(i - 1); m.Items.Add(ml);
                }
                if (i + 1 < nc && OwnerOf(i + 1, j) == null)
                {
                    ToolStripMenuItem mr = new ToolStripMenuItem("Cửa 2 cánh gộp với ô bên phải"); mr.Click += (s_, e_) => merge(i); m.Items.Add(mr);
                }
            }
            ToolStripMenuItem glass = new ToolStripMenuItem((cur == null ? "● " : "○ ") + "Kính (bỏ cửa)");
            glass.Click += (s_, e_) => { if (o != null) { _doors.Remove(o); _span.Remove(o); } Changed(); };
            m.Items.Add(glass);

            // Thêm / bớt đố bằng chuột
            m.Items.Add(new ToolStripSeparator());
            double mx = Math.Round(canvas.MouseXmm / 10.0) * 10.0, mz = Math.Round(canvas.MouseZmm / 10.0) * 10.0;
            ToolStripMenuItem addV = new ToolStripMenuItem("Thêm đố đứng tại đây (cách đầu vách " + Mm(mx) + " mm)");
            addV.Click += (s_, e_) => AddMullion(true, mx); m.Items.Add(addV);
            ToolStripMenuItem addH = new ToolStripMenuItem("Thêm đố ngang tại đây (cao " + Mm(mz) + " mm)");
            addH.Click += (s_, e_) => AddMullion(false, mz); m.Items.Add(addH);
            ToolStripMenuItem halfV = new ToolStripMenuItem("Chia đôi ô theo chiều đứng");
            halfV.Click += (s_, e_) => AddMullion(true, Math.Round((_xs[i] + _xs[i + 1]) / 20.0) * 10.0); m.Items.Add(halfV);
            ToolStripMenuItem halfH = new ToolStripMenuItem("Chia đôi ô theo chiều ngang");
            halfH.Click += (s_, e_) => AddMullion(false, Math.Round((_zs[j] + _zs[j + 1]) / 20.0) * 10.0); m.Items.Add(halfH);
            if (i > 0) { ToolStripMenuItem r1 = new ToolStripMenuItem("Xóa đố đứng bên trái"); r1.Click += (s_, e_) => RemoveMullion(true, i); m.Items.Add(r1); }
            if (i + 1 < nc) { ToolStripMenuItem r2 = new ToolStripMenuItem("Xóa đố đứng bên phải"); r2.Click += (s_, e_) => RemoveMullion(true, i + 1); m.Items.Add(r2); }
            if (j + 2 < _zs.Count) { ToolStripMenuItem r3 = new ToolStripMenuItem("Xóa đố ngang bên trên"); r3.Click += (s_, e_) => RemoveMullion(false, j + 1); m.Items.Add(r3); }
            if (j > 0) { ToolStripMenuItem r4 = new ToolStripMenuItem("Xóa đố ngang bên dưới"); r4.Click += (s_, e_) => RemoveMullion(false, j); m.Items.Add(r4); }
            try { HDToolTheme.StyleToolStrip(m); } catch { }
            m.Closed += (s_, e_) => BeginInvoke((MethodInvoker)(() => m.Dispose()));
            m.Show(screen);
        }

        // =============================== THÊM / BỚT / DỜI ĐỐ BẰNG CHUỘT ===============================
        /// <summary>Ghi lại vị trí đố (gồm 0 và tổng) vào ô nhập, kiểu chia chuyển sang Danh sách vị trí.</summary>
        private void SetLines(bool u, List<double> p)
        {
            string list = string.Join("; ", p.Skip(1).Take(Math.Max(0, p.Count - 2)).Select(Mm).ToArray());
            _filling = true;
            (u ? cmbUMode : cmbVMode).SelectedIndex = 2;
            (u ? txtU : txtV).Text = list;
            _filling = false;
            Remember(u ? "UM" : "VM", "2");
            SaveInputs(); SetHints(); Recalc();
        }

        /// <summary>Đổi chỉ số cửa sau khi thêm / bớt đố. map(ô đầu, số ô gộp) trả {ô đầu mới, số ô gộp mới} hoặc null = bỏ cửa.</summary>
        private void RemapDoors(bool u, Func<int, int, int[]> map)
        {
            Dictionary<string, string> nd = new Dictionary<string, string>();
            Dictionary<string, int> ns = new Dictionary<string, int>();
            foreach (KeyValuePair<string, string> kv in _doors)
            {
                int i, j;
                if (!ParseKey(kv.Key, out i, out j)) continue;
                int s = SpanOf(kv.Key);
                int[] r = map(u ? i : j, u ? s : 1);
                if (r == null) continue;
                string nk = u ? r[0] + "," + j : i + "," + r[0];
                nd[nk] = kv.Value;
                int sp = u ? r[1] : s;
                if (sp > 1) ns[nk] = sp;
            }
            _doors.Clear(); foreach (KeyValuePair<string, string> kv in nd) _doors[kv.Key] = kv.Value;
            _span.Clear(); foreach (KeyValuePair<string, int> kv in ns) _span[kv.Key] = kv.Value;
            SaveDoors();
        }

        private void AddMullion(bool u, double pos)
        {
            List<double> p = new List<double>(u ? _xs : _zs);
            int c = -1;
            for (int k = 0; k < p.Count - 1; k++) if (pos > p[k] && pos < p[k + 1]) { c = k; break; }
            if (c < 0) { SetStatus("Vị trí đố nằm ngoài vách.", true); return; }
            if (pos - p[c] < 50 || p[c + 1] - pos < 50) { SetStatus("Đố mới quá sát đố cũ (cần cách tối thiểu 50 mm).", true); return; }
            p.Insert(c + 1, pos);
            // Ô c bị chia: cửa nằm trên ô đó bỏ đi; ô phía sau dời chỉ số +1
            RemapDoors(u, (a, s) => c >= a && c <= a + s - 1 ? null : new int[] { a > c ? a + 1 : a, s });
            SetLines(u, p);
            SetStatus("Đã thêm " + (u ? "đố đứng cách đầu vách " : "đố ngang cao ") + Mm(pos) + " mm.", false);
        }

        private void RemoveMullion(bool u, int k)
        {
            List<double> p = new List<double>(u ? _xs : _zs);
            if (k <= 0 || k >= p.Count - 1) return;
            double pos = p[k];
            p.RemoveAt(k);
            // Ô k-1 và k nhập làm 1: cửa gộp đúng 2 ô đó -> cửa 1 ô; cửa khác nằm trên 2 ô đó bỏ đi; ô phía sau -1
            RemapDoors(u, (a, s) =>
            {
                if (s == 2 && a == k - 1) return new int[] { k - 1, 1 };
                if (a <= k && a + s - 1 >= k - 1) return null;
                return new int[] { a > k ? a - 1 : a, s };
            });
            SetLines(u, p);
            SetStatus("Đã xóa " + (u ? "đố đứng tại " : "đố ngang cao ") + Mm(pos) + " mm.", false);
        }

        private void MoveMullion(bool u, int k, double pos)
        {
            List<double> p = new List<double>(u ? _xs : _zs);
            if (k <= 0 || k >= p.Count - 1) return;
            p[k] = pos;
            SetLines(u, p);
            SetStatus("Đã dời " + (u ? "đố đứng " : "đố ngang ") + k + " tới " + Mm(pos) + " mm.", false);
        }

        private void MullionRightClicked(bool u, int k, Point screen)
        {
            List<double> p = u ? _xs : _zs;
            if (k <= 0 || k >= p.Count - 1) return;
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripLabel head = new ToolStripLabel((u ? "Đố đứng " + k + " · cách đầu vách " : "Đố ngang " + k + " · cao ") + Mm(p[k]) + " mm");
            head.Font = HDToolTheme.BodyBold; head.ForeColor = HDToolTheme.Text3;
            m.Items.Add(head);
            ToolStripMenuItem del = new ToolStripMenuItem("Xóa đố này (2 ô hai bên nhập làm 1)");
            del.Click += (s_, e_) => RemoveMullion(u, k); m.Items.Add(del);
            ToolStripMenuItem h1 = new ToolStripMenuItem(u ? "Thêm đố đứng giữa ô bên trái" : "Thêm đố ngang giữa ô bên dưới");
            h1.Click += (s_, e_) => AddMullion(u, Math.Round((p[k - 1] + p[k]) / 20.0) * 10.0); m.Items.Add(h1);
            ToolStripMenuItem h2 = new ToolStripMenuItem(u ? "Thêm đố đứng giữa ô bên phải" : "Thêm đố ngang giữa ô bên trên");
            h2.Click += (s_, e_) => AddMullion(u, Math.Round((p[k] + p[k + 1]) / 20.0) * 10.0); m.Items.Add(h2);
            try { HDToolTheme.StyleToolStrip(m); } catch { }
            m.Closed += (s_, e_) => BeginInvoke((MethodInvoker)(() => m.Dispose()));
            m.Show(screen);
        }

        // =============================== NẠP FAMILY CỬA ===============================
        private class LoadOpts : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues) { overwriteParameterValues = false; return true; }
            public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
            { source = FamilySource.Family; overwriteParameterValues = false; return true; }
        }

        private static void FindRfa(string dir, List<string> found, int depth)
        {
            if (depth > 8 || found.Count > 40) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.rfa"))
                {
                    string n = Path.GetFileNameWithoutExtension(f).ToUpperInvariant().Replace('_', '-').Replace(' ', '-');
                    if (n.Contains("CURTAIN-WALL") && n.Contains("DOOR")) found.Add(f);
                }
                foreach (string d in Directory.GetDirectories(dir)) FindRfa(d, found, depth + 1);
            }
            catch { }
        }

        /// <summary>
        /// Nạp cửa Curtain Wall: tìm Door-Curtain-Wall-*.rfa trong thư viện Revit (ProgramData\Autodesk\RVT *\Libraries),
        /// %APPDATA%\HDTOOL\Families và thư mục .rfa đã chọn lần trước; không thấy thì cho chọn file .rfa.
        /// wantDouble: true = cần cửa 2 cánh, false = 1 cánh, null = nạp mọi cửa tìm được.
        /// </summary>
        private void LoadDoorFamilies(bool? wantDouble)
        {
            if (_busy) return;
            List<string> roots = new List<string>();
            try { foreach (string d in Directory.GetDirectories(@"C:\ProgramData\Autodesk", "RVT *")) roots.Add(Path.Combine(d, "Libraries")); } catch { }
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL", "Families"));
            string last = Mem("RFA_DIR", null); if (!string.IsNullOrEmpty(last)) roots.Add(last);
            List<string> found = new List<string>();
            foreach (string r in roots) if (Directory.Exists(r)) FindRfa(r, found, 0);
            bool metric = true;
            try { metric = _doc.DisplayUnitSystem == DisplayUnit.METRIC; } catch { }
            HashSet<string> have = new HashSet<string>(_doorSyms.Select(s => s.FamilyName.ToUpperInvariant()));
            List<string> pick = found
                .Where(f => !have.Contains(Path.GetFileNameWithoutExtension(f).ToUpperInvariant()))
                .Where(f => wantDouble == null || IsDoubleDoor(Path.GetFileName(f)) == wantDouble.Value)
                .GroupBy(f => Path.GetFileNameWithoutExtension(f).ToUpperInvariant().TrimStart('M', '_'))
                .Select(g => g.OrderBy(f => (Path.GetFileName(f).StartsWith("M_", StringComparison.OrdinalIgnoreCase) == metric) ? 0 : 1).First())
                .ToList();
            if (pick.Count == 0)
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = wantDouble == true ? "Chọn family cửa Curtain Wall 2 cánh (.rfa)" : "Chọn family cửa Curtain Wall (.rfa)";
                    dlg.Filter = "Revit Family (*.rfa)|*.rfa"; dlg.Multiselect = true;
                    if (!string.IsNullOrEmpty(last) && Directory.Exists(last)) dlg.InitialDirectory = last;
                    SetStatus("Thư viện Revit trên máy không có cửa Curtain Wall" + (wantDouble == true ? " 2 cánh" : "") + ". Chọn file .rfa.", true);
                    if (dlg.ShowDialog(this) != DialogResult.OK || dlg.FileNames.Length == 0) { UpdateStatus(); return; }
                    pick = dlg.FileNames.ToList();
                    Remember("RFA_DIR", Path.GetDirectoryName(pick[0]));
                }
            }
            List<string> files = pick;
            _busy = true; SetStatus("Đang nạp family cửa kính...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                List<string> ok = new List<string>(), bad = new List<string>();
                try
                {
                    using (Transaction t = new Transaction(_doc, "HDTOOL - Nạp cửa kính"))
                    {
                        t.Start();
                        foreach (string f in files)
                        {
                            Family fam = null;
                            try { _doc.LoadFamily(f, new LoadOpts(), out fam); } catch { }
                            if (fam == null)
                            {
                                string n = Path.GetFileNameWithoutExtension(f);
                                fam = new FilteredElementCollector(_doc).OfClass(typeof(Family)).Cast<Family>().FirstOrDefault(x => x.Name == n);
                            }
                            bool cw = false;
                            if (fam != null)
                                foreach (ElementId sid in fam.GetFamilySymbolIds())
                                {
                                    FamilySymbol s = _doc.GetElement(sid) as FamilySymbol;
                                    if (s != null && IsCurtainDoor(s)) cw = true;
                                }
                            (cw ? ok : bad).Add(Path.GetFileName(f));
                        }
                        t.Commit();
                    }
                }
                catch (Exception ex) { bad.Add(ex.Message); }
                Ui(() =>
                {
                    _busy = false;
                    LoadRevitData();
                    if (wantDouble == true && cmbDoor2.Items.Count > 0)
                    {
                        int i = _doorSyms.FindIndex(s => IsDoubleDoor(SymName(s)));
                        if (i >= 0) cmbDoor2.SelectedIndex = i;
                    }
                    FillGrid(); UpdateStatus();
                    if (ok.Count > 0 && bad.Count == 0) SetStatus("Đã nạp cửa kính: " + string.Join(", ", ok.ToArray()), false);
                    else if (ok.Count > 0) SetStatus("Đã nạp: " + string.Join(", ", ok.ToArray()) + " · Không phải cửa Curtain Wall / lỗi: " + string.Join(", ", bad.ToArray()), true);
                    else SetStatus("Chưa nạp được cửa Curtain Wall: " + string.Join(", ", bad.ToArray()) + ". File phải là cửa làm từ mẫu Door - Curtain Wall.", true);
                });
            });
        }

        private void UpdatePos()
        {
            string lv = string.IsNullOrEmpty(_levelName) ? "(view không có Level — mở view mặt bằng)" : _levelName;
            if (_place == 1)
                lblPos.Text = string.Format(CultureInfo.InvariantCulture, "Level: {0}\nĐiểm đầu ({1:0}, {2:0}) · hướng {3:0.#}° · khoảng cách 2 điểm {4:0} mm",
                    lv, _p1.X * MM, _p1.Y * MM, Math.Atan2(_dir.Y, _dir.X) * 180 / Math.PI, _pickDist);
            else if (_place == 2)
            {
                Element w = _doc.GetElement(_hostId);
                lblPos.Text = string.Format(CultureInfo.InvariantCulture, "Level: {0}\nTường: {1} · dài {2:0} mm\nVách kính khoét vào tường này (ngắn hơn tường thì đặt giữa tường).",
                    lv, w != null ? w.Name : "?", _hostLen);
            }
            else lblPos.Text = "Level: " + lv + " (theo view đang mở)\nChưa chọn vị trí. Pick 2 điểm hoặc chọn tường có sẵn.";
        }

        private void UpdateStatus()
        {
            int nc = Math.Max(0, _xs.Count - 1), nr = Math.Max(0, _zs.Count - 1);
            steps.Current = _built ? 4 : _place > 0 ? 3 : _doors.Count > 0 ? 2 : 1;
            canvas.PlaceText = cmbPlace.SelectedIndex == 2 ? "cửa 2 cánh gộp 2 ô" : cmbPlace.SelectedIndex == 1 ? "cửa 2 cánh trong 1 ô" : "cửa 1 cánh";
            btnBuild.Enabled = !_busy;
            if (_busy) return;
            if (nc == 0) { SetStatus("Chiều dài / chiều cao chưa hợp lệ (tối thiểu 300 mm).", true); return; }
            List<string> narrow = new List<string>();
            for (int i = 0; i < nc; i++) if (_xs[i + 1] - _xs[i] < 300) narrow.Add("cột " + (i + 1));
            for (int j = 0; j < nr; j++) if (_zs[j + 1] - _zs[j] < 300) narrow.Add("hàng " + (j + 1));
            string s = string.Format("{0} cột x {1} hàng = {2} ô · {3} cửa đi", nc, nr, nc * nr, _doors.Count);
            if (narrow.Count > 0) { SetStatus(s + " · Ô hẹp hơn 300 mm: " + string.Join(", ", narrow.ToArray()), true); return; }
            if (cmbUMode.SelectedIndex == 0 && nc > 1 && Math.Abs((_xs[nc] - _xs[nc - 1]) - (_xs[1] - _xs[0])) > 1)
                s += " · Ô lẻ cuối " + Math.Round(_xs[nc] - _xs[nc - 1]).ToString(CultureInfo.InvariantCulture) + " mm";
            if (_place == 0) s += " · Chọn vị trí ở thẻ 5";
            SetStatus(s, false);
        }

        private void SetStatus(string s, bool warn)
        {
            lblStatus.Text = "● " + s;
            lblStatus.ForeColor = warn ? HDToolTheme.Err : HDToolTheme.Ok;
            lblStatus.BackColor = warn ? HDToolTheme.ErrSoft : HDToolTheme.OkSoft;
        }

        private void Ui(Action a) { try { if (!IsDisposed) BeginInvoke((MethodInvoker)(() => a())); } catch { } }

        // =============================== VỊ TRÍ ĐẶT ===============================
        private void PickTwoPoints()
        {
            if (_busy) return;
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    Ui(() => Hide());
                    RView v = _uidoc.ActiveView;
                    Level lv = v != null ? v.GenLevel : null;
                    if (lv == null) { Ui(() => SetStatus("View đang mở không có Level. Mở view mặt bằng rồi Pick lại.", true)); return; }
                    if (v.SketchPlane == null)
                        using (Transaction t = new Transaction(_doc, "HDTOOL - Mặt phẳng pick"))
                        {
                            t.Start();
                            v.SketchPlane = SketchPlane.Create(_doc, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, lv.ProjectElevation)));
                            t.Commit();
                        }
                    ObjectSnapTypes snap = ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections | ObjectSnapTypes.Midpoints | ObjectSnapTypes.Nearest | ObjectSnapTypes.Perpendicular;
                    XYZ a = _uidoc.Selection.PickPoint(snap, "Click điểm đầu vách kính:");
                    XYZ b = _uidoc.Selection.PickPoint(snap, "Click điểm thứ 2 để lấy hướng vách kính:");
                    XYZ d = new XYZ(b.X - a.X, b.Y - a.Y, 0);
                    if (d.GetLength() < 10 / MM) { Ui(() => SetStatus("Hai điểm quá gần nhau. Pick lại.", true)); return; }
                    ElementId lid = lv.Id; string lname = lv.Name;
                    Ui(() =>
                    {
                        _p1 = new XYZ(a.X, a.Y, 0); _dir = d.Normalize(); _pickDist = d.GetLength() * MM;
                        _place = 1; _hostId = ElementId.InvalidElementId; _levelId = lid; _levelName = lname; _built = false;
                        if (swLen2.Checked) txtL.Text = Math.Round(_pickDist).ToString(CultureInfo.InvariantCulture);
                        UpdatePos(); Recalc();
                    });
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { }
                catch (Exception ex) { Ui(() => SetStatus("Lỗi pick điểm: " + ex.Message, true)); }
                finally { Ui(() => { Show(); Activate(); }); }
            });
        }

        private class WallFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) { Wall w = e as Wall; return w != null && w.WallType != null && w.WallType.Kind != WallKind.Curtain; }
            public bool AllowReference(Reference r, XYZ p) { return false; }
        }

        private void PickWall()
        {
            if (_busy) return;
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    Ui(() => Hide());
                    Reference r = _uidoc.Selection.PickObject(ObjectType.Element, new WallFilter(), "Click chọn tường để đặt vách kính (khoét vào tường):");
                    Wall w = r != null ? _doc.GetElement(r) as Wall : null;
                    if (w == null) return;
                    LocationCurve lc = w.Location as LocationCurve;
                    Line ln = lc != null ? lc.Curve as Line : null;
                    if (ln == null) { Ui(() => SetStatus("Chỉ hỗ trợ tường thẳng.", true)); return; }
                    double len = ln.Length * MM;
                    double h = 0;
                    Parameter ph = w.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                    if (ph != null) h = ph.AsDouble() * MM;
                    if (h <= 1) { BoundingBoxXYZ bb = w.get_BoundingBox(null); if (bb != null) h = (bb.Max.Z - bb.Min.Z) * MM; }
                    double bo = 0;
                    Parameter pb = w.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET);
                    if (pb != null) bo = pb.AsDouble() * MM;
                    Level lv = _doc.GetElement(w.LevelId) as Level;
                    XYZ s0 = ln.GetEndPoint(0), s1 = ln.GetEndPoint(1);
                    ElementId wid = w.Id; ElementId lid = w.LevelId; string lname = lv != null ? lv.Name : "";
                    Ui(() =>
                    {
                        _p1 = new XYZ(s0.X, s0.Y, 0); _dir = new XYZ(s1.X - s0.X, s1.Y - s0.Y, 0).Normalize();
                        _place = 2; _hostId = wid; _hostLen = len; _levelId = lid; _levelName = lname; _built = false;
                        _filling = true;
                        txtL.Text = Math.Round(len).ToString(CultureInfo.InvariantCulture);
                        txtH.Text = Math.Round(h).ToString(CultureInfo.InvariantCulture);
                        txtB.Text = Math.Round(bo).ToString(CultureInfo.InvariantCulture);
                        _filling = false;
                        SaveInputs(); UpdatePos(); Recalc();
                    });
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { }
                catch (Exception ex) { Ui(() => SetStatus("Lỗi chọn tường: " + ex.Message, true)); }
                finally { Ui(() => { Show(); Activate(); }); }
            });
        }

        private void SelectBuilt()
        {
            if (_lastWall == ElementId.InvalidElementId) return;
            ElementId id = _lastWall;
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    if (_doc.GetElement(id) == null) { Ui(() => SetStatus("Vách vừa dựng đã bị xóa.", true)); return; }
                    _uidoc.Selection.SetElementIds(new List<ElementId> { id });
                    _uidoc.ShowElements(id);
                }
                catch (Exception ex) { Ui(() => SetStatus("Lỗi chọn vách: " + ex.Message, true)); }
            });
        }

        // =============================== DỰNG ===============================
        private class WarnSwallower : IFailuresPreprocessor
        {
            public FailureProcessingResult PreprocessFailures(FailuresAccessor a)
            {
                foreach (FailureMessageAccessor f in a.GetFailureMessages())
                    if (f.GetSeverity() == FailureSeverity.Warning) a.DeleteWarning(f);
                return FailureProcessingResult.Continue;
            }
        }

        private static Parameter Bip(Element e, string name)
        {
            BuiltInParameter b;
            if (Enum.TryParse(name, out b)) { try { return e.get_Parameter(b); } catch { } }
            return null;
        }

        private static void SetInt(Element e, string bip, string uiName, int v)
        {
            Parameter p = Bip(e, bip);
            if (p == null && uiName != null) p = e.LookupParameter(uiName);
            if (p != null && !p.IsReadOnly) { try { p.Set(v); } catch { } }
        }

        private static void SetId(Element e, string bip, ElementId id)
        {
            Parameter p = Bip(e, bip);
            if (p != null && !p.IsReadOnly) { try { p.Set(id); } catch { } }
        }

        private WallType EnsureType(WallType baseType, MullionType mul)
        {
            string name = "HDTOOL Vách Kính - " + baseType.Name + " - " + (mul != null ? mul.Name : "Không đố");
            WallType wt = new FilteredElementCollector(_doc).OfClass(typeof(WallType)).Cast<WallType>().FirstOrDefault(t => t.Name == name);
            if (wt == null) wt = baseType.Duplicate(name) as WallType;
            SetInt(wt, "SPACING_LAYOUT_VERT", null, 0);
            SetInt(wt, "SPACING_LAYOUT_HORIZ", null, 0);
            SetInt(wt, "ALLOW_AUTO_EMBED", "Automatically Embed", 1);
            ElementId mid = mul != null ? mul.Id : ElementId.InvalidElementId;
            foreach (string b in new string[] { "AUTO_MULLION_INTERIOR_GRID1", "AUTO_MULLION_INTERIOR_GRID2", "AUTO_MULLION_BORDER1_GRID1",
                "AUTO_MULLION_BORDER2_GRID1", "AUTO_MULLION_BORDER1_GRID2", "AUTO_MULLION_BORDER2_GRID2" })
                SetId(wt, b, mid);
            return wt;
        }

        private static bool IsVertical(CurtainGridLine gl)
        {
            Curve c = gl.FullCurve;
            XYZ d = (c.GetEndPoint(1) - c.GetEndPoint(0)).Normalize();
            return Math.Abs(d.Z) > 0.9;
        }

        /// <summary>Thêm đường lưới đứng / ngang; tự dò cờ U/V của Revit (kiểm tra phương đường vừa tạo).</summary>
        private CurtainGridLine AddLine(CurtainGrid cg, XYZ pt, bool wantVertical, ref int vertFlag)
        {
            bool flag = vertFlag < 0 ? !wantVertical : (vertFlag == 1) == wantVertical;
            CurtainGridLine gl = cg.AddGridLine(flag, pt, false);
            if (gl != null && vertFlag < 0)
            {
                bool v = IsVertical(gl);
                if (v == wantVertical) vertFlag = (flag == wantVertical) ? 1 : 0;
                else
                {
                    _doc.Delete(gl.Id);
                    gl = cg.AddGridLine(!flag, pt, false);
                    vertFlag = (!flag == wantVertical) ? 1 : 0;
                }
            }
            return gl;
        }

        private void EnsureMullions(CurtainGrid cg, MullionType mul)
        {
            if (mul == null) return;
            List<XYZ> mids = new List<XYZ>();
            foreach (ElementId id in cg.GetMullionIds())
            {
                Mullion m = _doc.GetElement(id) as Mullion;
                Curve c = m != null ? m.LocationCurve : null;
                if (c != null) mids.Add(c.Evaluate(0.5, true));
            }
            List<ElementId> lines = new List<ElementId>(cg.GetUGridLineIds()); lines.AddRange(cg.GetVGridLineIds());
            foreach (ElementId id in lines)
            {
                CurtainGridLine gl = _doc.GetElement(id) as CurtainGridLine;
                if (gl == null) continue;
                Curve full = gl.FullCurve;
                if (mids.Any(p => full.Distance(p) < 0.01)) continue;
                try
                {
                    CurveArray segs = gl.AllSegmentCurves;
                    if (segs != null && segs.Size > 0) gl.AddMullions(segs.get_Item(0), mul, false);
                }
                catch { }
            }
        }

        private void Build()
        {
            if (_busy) return;
            double L, H, B;
            if (!ReadSize(out L, out H, out B)) { SetStatus("Chiều dài / chiều cao chưa hợp lệ.", true); return; }
            if (_place == 0) { SetStatus("Chưa chọn vị trí. Bấm [Pick 2 Điểm] hoặc [Chọn Tường Có Sẵn] ở thẻ 5.", true); return; }
            if (_levelId == ElementId.InvalidElementId) { SetStatus("Không xác định được Level. Mở view mặt bằng rồi chọn lại vị trí.", true); return; }
            if (cmbCwt.SelectedIndex < 0) { SetStatus("Dự án chưa có Curtain Wall Type.", true); return; }
            if (_doors.Count > 0 && _doorSyms.Count == 0) { SetStatus("Dự án chưa có cửa Curtain Wall. Nạp family Door-Curtain-Wall rồi mở lại công cụ.", true); return; }
            if (_place == 2 && L > _hostLen + 1) { SetStatus("Chiều dài vách kính lớn hơn tường đã chọn (" + Math.Round(_hostLen) + " mm).", true); return; }

            WallType baseType = _cwTypes[cmbCwt.SelectedIndex];
            MullionType mul = cmbMul.SelectedIndex >= 0 ? _mulTypes[cmbMul.SelectedIndex] : null;
            List<double> xs = new List<double>(_xs), zs = new List<double>(_zs);
            Dictionary<string, FamilySymbol> doors = new Dictionary<string, FamilySymbol>();
            foreach (KeyValuePair<string, string> kv in _doors)
            {
                FamilySymbol s = _doorSyms.FirstOrDefault(x => SymName(x) == kv.Value);
                if (s != null) doors[kv.Key] = s;
            }
            Dictionary<string, int> spans = new Dictionary<string, int>(_span);
            XYZ start = _place == 2 ? _p1 + _dir * ((_hostLen - L) / 2 / MM) : _p1;
            XYZ dir = _dir; ElementId levelId = _levelId, hostId = _place == 2 ? _hostId : ElementId.InvalidElementId;
            double Lf = L / MM, Hf = H / MM, Bf = B / MM;

            _busy = true; btnBuild.Enabled = false; SetStatus("Đang dựng vách kính trong Revit...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                string msg = null; bool warn = false; ElementId built = ElementId.InvalidElementId;
                try
                {
                    using (Transaction t = new Transaction(_doc, "HDTOOL - Dựng vách kính"))
                    {
                        t.Start();
                        FailureHandlingOptions fo = t.GetFailureHandlingOptions(); fo.SetFailuresPreprocessor(new WarnSwallower()); t.SetFailureHandlingOptions(fo);

                        WallType wt = EnsureType(baseType, mul);
                        Level lv = _doc.GetElement(levelId) as Level;
                        double z0 = lv != null ? lv.ProjectElevation : 0;
                        XYZ a = new XYZ(start.X, start.Y, z0);
                        Line line = Line.CreateBound(a, a + dir * Lf);
                        Wall w = Wall.Create(_doc, line, wt.Id, levelId, Hf, Bf, false, false);
                        _doc.Regenerate();
                        CurtainGrid cg = w.CurtainGrid;
                        if (cg == null) throw new Exception("Loại tường đã chọn không phải Curtain Wall.");
                        BoundingBoxXYZ bb = w.get_BoundingBox(null);
                        double zb = bb != null ? bb.Min.Z : z0 + Bf;

                        int vertFlag = -1, nU = 0, nV = 0, fail = 0;
                        for (int i = 1; i < xs.Count - 1; i++)
                        {
                            try { if (AddLine(cg, a + dir * (xs[i] / MM) + XYZ.BasisZ * (zb - a.Z + Hf / 2), true, ref vertFlag) != null) nU++; else fail++; }
                            catch { fail++; }
                        }
                        for (int j = 1; j < zs.Count - 1; j++)
                        {
                            try { if (AddLine(cg, a + dir * (Lf / 2) + XYZ.BasisZ * (zb - a.Z + zs[j] / MM), false, ref vertFlag) != null) nV++; else fail++; }
                            catch { fail++; }
                        }
                        _doc.Regenerate();
                        EnsureMullions(cg, mul);
                        _doc.Regenerate();

                        // Cửa 2 cánh gộp 2 ô: bỏ đoạn lưới đứng (và đố) giữa 2 ô ở hàng đó -> 2 Panel nhập làm 1
                        int mergeFail = 0;
                        foreach (KeyValuePair<string, int> sp in spans)
                        {
                            int i, j;
                            if (sp.Value != 2 || !doors.ContainsKey(sp.Key) || !ParseKey(sp.Key, out i, out j) || i + 2 >= xs.Count) continue;
                            if (!RemoveSegment(cg, a, dir, zb, xs[i + 1], (zs[j] + zs[j + 1]) / 2)) mergeFail++;
                        }
                        if (spans.Count > 0) _doc.Regenerate();

                        // Ánh xạ Panel -> cửa: tâm Panel trùng tâm vùng cửa (dọc vách + cao độ) thì thay bằng cửa đi
                        int nd = 0, ndFail = 0;
                        List<KeyValuePair<ElementId, FamilySymbol>> todo = new List<KeyValuePair<ElementId, FamilySymbol>>();
                        List<KeyValuePair<ElementId, double[]>> pcs = new List<KeyValuePair<ElementId, double[]>>();
                        foreach (ElementId pid in cg.GetPanelIds())
                        {
                            Element pe = _doc.GetElement(pid);
                            BoundingBoxXYZ pb = pe != null ? pe.get_BoundingBox(null) : null;
                            if (pb == null) continue;
                            XYZ c = (pb.Min + pb.Max) / 2;
                            pcs.Add(new KeyValuePair<ElementId, double[]>(pid, new double[] { new XYZ(c.X - a.X, c.Y - a.Y, 0).DotProduct(dir) * MM, (c.Z - zb) * MM }));
                        }
                        foreach (KeyValuePair<string, FamilySymbol> d in doors)
                        {
                            int i, j; if (!ParseKey(d.Key, out i, out j)) continue;
                            int sn; if (!spans.TryGetValue(d.Key, out sn)) sn = 1;
                            if (i + sn >= xs.Count || j + 1 >= zs.Count) continue;
                            double cx = (xs[i] + xs[i + sn]) / 2, cz = (zs[j] + zs[j + 1]) / 2;
                            double tol = Math.Min(xs[i + 1] - xs[i], zs[j + 1] - zs[j]) / 3;
                            ElementId best = null; double bd = double.MaxValue;
                            foreach (KeyValuePair<ElementId, double[]> p in pcs)
                            {
                                double dd = Math.Max(Math.Abs(p.Value[0] - cx), Math.Abs(p.Value[1] - cz));
                                if (dd < tol && dd < bd) { bd = dd; best = p.Key; }
                            }
                            if (best != null) todo.Add(new KeyValuePair<ElementId, FamilySymbol>(best, d.Value));
                        }
                        foreach (KeyValuePair<ElementId, FamilySymbol> kv in todo)
                        {
                            try
                            {
                                if (!kv.Value.IsActive) { kv.Value.Activate(); _doc.Regenerate(); }
                                Element pe = _doc.GetElement(kv.Key);
                                try { pe.Pinned = false; } catch { }
                                pe.ChangeTypeId(kv.Value.Id);
                                nd++;
                            }
                            catch { ndFail++; }
                        }
                        _doc.Regenerate();

                        string embed = "";
                        if (hostId != ElementId.InvalidElementId)
                        {
                            Wall host = _doc.GetElement(hostId) as Wall;
                            bool ok = false;
                            try { ok = host != null && host.FindInserts(true, false, true, true).Contains(w.Id); } catch { }
                            embed = ok ? " · đã khoét vào tường" : " · Revit chưa tự khoét tường (kiểm tra lại tường chủ)";
                            if (!ok) warn = true;
                        }
                        t.Commit();
                        built = w.Id;
                        int nMerge = spans.Count(x => x.Value == 2 && doors.ContainsKey(x.Key)) - mergeFail;
                        int bad = fail + ndFail + (doors.Count - todo.Count);
                        msg = string.Format("Đã dựng vách kính Id {0}: {1} đố đứng, {2} đố ngang, {3} cửa đi{4}{5}{6}", w.Id, nU, nV, nd,
                            nMerge > 0 ? " (" + nMerge + " cửa gộp 2 ô)" : "", embed,
                            (bad > 0 ? " · " + bad + " mục không dựng được" : "") + (mergeFail > 0 ? " · " + mergeFail + " chỗ không bỏ được đố giữa" : ""));
                        if (bad + mergeFail > 0) warn = true;
                    }
                }
                catch (Exception ex) { msg = "Lỗi dựng vách kính: " + ex.Message; warn = true; }
                ElementId bid = built;
                Ui(() =>
                {
                    _busy = false;
                    if (bid != ElementId.InvalidElementId) { _lastWall = bid; _built = true; btnSelect.Enabled = true; }
                    UpdateStatus(); SetStatus(msg, warn);
                });
            });
        }

        /// <summary>
        /// Bỏ đoạn lưới đứng tại vị trí xMm (dọc vách) ở hàng có cao độ giữa zMidMm: xóa đố trên đoạn đó rồi RemoveSegment,
        /// để 2 ô 2 bên nhập thành 1 Panel (cho cửa 2 cánh gộp 2 ô).
        /// </summary>
        private bool RemoveSegment(CurtainGrid cg, XYZ a, XYZ dir, double zb, double xMm, double zMidMm)
        {
            List<ElementId> ids = new List<ElementId>(cg.GetUGridLineIds()); ids.AddRange(cg.GetVGridLineIds());
            foreach (ElementId id in ids)
            {
                CurtainGridLine gl = _doc.GetElement(id) as CurtainGridLine;
                if (gl == null || !IsVertical(gl)) continue;
                XYZ p0 = gl.FullCurve.GetEndPoint(0);
                if (Math.Abs(new XYZ(p0.X - a.X, p0.Y - a.Y, 0).DotProduct(dir) * MM - xMm) > 5) continue;
                CurveArray segs = gl.ExistingSegmentCurves;
                if (segs == null) return false;
                foreach (Curve seg in segs)
                {
                    double z0 = (Math.Min(seg.GetEndPoint(0).Z, seg.GetEndPoint(1).Z) - zb) * MM, z1 = (Math.Max(seg.GetEndPoint(0).Z, seg.GetEndPoint(1).Z) - zb) * MM;
                    if (zMidMm < z0 || zMidMm > z1) continue;
                    // Xóa đố nằm trên đoạn này trước
                    foreach (ElementId mid in cg.GetMullionIds())
                    {
                        Mullion mu = _doc.GetElement(mid) as Mullion;
                        Curve mc = mu != null ? mu.LocationCurve : null;
                        if (mc == null || seg.Distance(mc.Evaluate(0.5, true)) > 0.01) continue;
                        try { mu.Pinned = false; _doc.Delete(mid); } catch { }
                    }
                    try { gl.RemoveSegment(seg); return true; } catch { return false; }
                }
                return false;
            }
            return false;
        }
    }

    /// <summary>Vùng sẽ đặt / bỏ khi bấm trái: ô đầu (I, J), số ô gộp, đã có cửa, bị chặn (ô bên cạnh đã có cửa).</summary>
    public class GlassWallTarget
    {
        public int I, J, Span = 1;
        public bool Exist, Blocked;
    }

    /// <summary>Mặt đứng vách kính: đố, kính tô nét chéo, cửa đi tam giác nét đứt, kích thước; rê chuột sáng ô, bấm trái / phải.</summary>
    public class GlassWallCanvas : Control
    {
        public List<double> Xs = new List<double>(), Zs = new List<double>();
        public Dictionary<string, string> Doors = new Dictionary<string, string>();
        public Dictionary<string, int> Span = new Dictionary<string, int>();
        public Func<string, bool> IsDouble;
        public Func<int, int, GlassWallTarget> TargetOf;
        public string PlaceText;
        public string Marked;

        private int SpanAt(string k) { int s; return Span != null && Span.TryGetValue(k, out s) ? s : 1; }
        public event Action<int, int> CellClicked;
        public event Action<int, int, Point> CellRightClicked;
        /// <summary>Bấm vào dim: kind 0 = ô ngang, 1 = tổng dài, 2 = hàng, 3 = tổng cao; idx; vùng chữ; giá trị mm.</summary>
        public event Action<int, int, Rectangle, double> DimClicked;

        private class DimHit { public int Kind, Idx; public RectangleF R; public double V; }
        private List<DimHit> _dims = new List<DimHit>();
        private DimHit _dh;

        /// <summary>Đố đứng (V = true, chỉ số trong Xs) hoặc đố ngang (chỉ số trong Zs) — chỉ đố giữa, không tính khung bao.</summary>
        private class MulHit { public bool V; public int Idx; }
        private MulHit _mh, _drag;
        private double _dragPos;
        private Point _downAt;
        /// <summary>Kéo đố: (đứng?, chỉ số, vị trí mới mm).</summary>
        public event Action<bool, int, double> MullionMoved;
        /// <summary>Bấm phải vào đố: (đứng?, chỉ số, điểm màn hình).</summary>
        public event Action<bool, int, Point> MullionRightClicked;
        /// <summary>Vị trí chuột lần cuối theo mm (x từ đầu vách, z từ chân vách).</summary>
        public double MouseXmm, MouseZmm;

        private MulHit HitMullion(Point p)
        {
            if (Xs.Count < 2 || Zs.Count < 2 || _sc <= 0) return null;
            float tol = Math.Max(5f, 25f * _sc + 3f);
            double L = Xs[Xs.Count - 1], H = Zs[Zs.Count - 1];
            if (p.X < X(0) - tol || p.X > X(L) + tol || p.Y < Z(H) - tol || p.Y > Z(0) + tol) return null;
            MulHit best = null; float bd = tol;
            for (int k = 1; k < Xs.Count - 1; k++) { float d = Math.Abs(p.X - X(Xs[k])); if (d <= bd) { bd = d; best = new MulHit { V = true, Idx = k }; } }
            for (int k = 1; k < Zs.Count - 1; k++) { float d = Math.Abs(p.Y - Z(Zs[k])); if (d < bd) { bd = d; best = new MulHit { V = false, Idx = k }; } }
            return best;
        }

        private static bool SameMul(MulHit a, MulHit b) { return a == null ? b == null : b != null && a.V == b.V && a.Idx == b.Idx; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _downAt = e.Location;
            if (e.Button == MouseButtons.Left && _dh == null)
            {
                MulHit h = HitMullion(e.Location);
                if (h != null) { _drag = h; _dragPos = h.V ? Xs[h.Idx] : Zs[h.Idx]; Capture = true; Invalidate(); }
            }
        }

        private int _hi = -1, _hj = -1;
        private Point _mouse;
        private float _sc, _ox, _oy;

        public GlassWallCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Cursor = Cursors.Hand;
        }

        private float X(double x) { return _ox + (float)(x * _sc); }
        private float Z(double z) { return _oy - (float)(z * _sc); }

        private bool Hit(Point p, out int ci, out int rj)
        {
            ci = rj = -1;
            if (Xs.Count < 2 || Zs.Count < 2 || _sc <= 0) return false;
            double x = (p.X - _ox) / _sc, z = (_oy - p.Y) / _sc;
            for (int i = 0; i < Xs.Count - 1; i++) if (x >= Xs[i] && x <= Xs[i + 1]) { ci = i; break; }
            for (int j = 0; j < Zs.Count - 1; j++) if (z >= Zs[j] && z <= Zs[j + 1]) { rj = j; break; }
            return ci >= 0 && rj >= 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mouse = e.Location;
            if (_sc > 0) { MouseXmm = (e.X - _ox) / _sc; MouseZmm = (_oy - e.Y) / _sc; }
            if (_drag != null)
            {
                List<double> p = _drag.V ? Xs : Zs;
                double v = _drag.V ? MouseXmm : MouseZmm;
                v = Math.Round(v / 10.0) * 10.0;
                _dragPos = Math.Max(p[_drag.Idx - 1] + 50, Math.Min(p[_drag.Idx + 1] - 50, v));
                Invalidate();
                return;
            }
            DimHit d = null;
            foreach (DimHit x in _dims) if (x.R.Contains(e.Location)) { d = x; break; }
            if (d != null || _dh != null)
            {
                bool ch = d != _dh; _dh = d;
                Cursor = d != null ? Cursors.IBeam : Cursors.Hand;
                if (d != null) { _hi = _hj = -1; Invalidate(); return; }
                if (ch) Invalidate();
            }
            MulHit mh = HitMullion(e.Location);
            if (mh != null || _mh != null)
            {
                bool ch = !SameMul(mh, _mh); _mh = mh;
                Cursor = mh != null ? (mh.V ? Cursors.SizeWE : Cursors.SizeNS) : Cursors.Hand;
                if (mh != null) { _hi = _hj = -1; Invalidate(); return; }
                if (ch) Invalidate();
            }
            int i, j; Hit(e.Location, out i, out j);
            if (i != _hi || j != _hj || i >= 0) { _hi = i; _hj = j; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hi = _hj = -1; _dh = null; if (_drag == null) _mh = null; Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_drag != null)
            {
                MulHit dg = _drag; _drag = null; Capture = false;
                double old = dg.V ? Xs[dg.Idx] : Zs[dg.Idx];
                Invalidate();
                if (Math.Abs(_dragPos - old) >= 1 && MullionMoved != null) MullionMoved(dg.V, dg.Idx, _dragPos);
                return;
            }
            if (e.Button == MouseButtons.Right && _mh != null && _dh == null)
            {
                if (MullionRightClicked != null) MullionRightClicked(_mh.V, _mh.Idx, PointToScreen(e.Location));
                return;
            }
            if (_dh != null && _dh.R.Contains(e.Location))
            {
                if (e.Button == MouseButtons.Left && DimClicked != null) DimClicked(_dh.Kind, _dh.Idx, Rectangle.Round(_dh.R), _dh.V);
                return;
            }
            int i, j;
            if (!Hit(e.Location, out i, out j)) return;
            if (e.Button == MouseButtons.Left && CellClicked != null) CellClicked(i, j);
            else if (e.Button == MouseButtons.Right && CellRightClicked != null) CellRightClicked(i, j, PointToScreen(e.Location));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(DColor.FromArgb(31, 36, 48));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Xs.Count < 2 || Zs.Count < 2)
            {
                TextRenderer.DrawText(g, "Nhập chiều dài, chiều cao hợp lệ (tối thiểu 300 mm).", HDToolTheme.Body, ClientRectangle, DColor.FromArgb(203, 213, 225),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            double L = Xs[Xs.Count - 1], H = Zs[Zs.Count - 1];
            int padL = 116, padR = 40, padT = 30, padB = 92;
            float aw = Math.Max(50, Width - padL - padR), ah = Math.Max(50, Height - padT - padB);
            _sc = (float)Math.Min(aw / L, ah / H);
            _ox = padL + (aw - (float)L * _sc) / 2;
            _oy = padT + (ah - (float)H * _sc) / 2 + (float)H * _sc;
            float m = Math.Max(3f, 50f * _sc);
            DColor dimC = DColor.FromArgb(148, 163, 184), txtC = DColor.FromArgb(226, 232, 240);

            using (Pen lp = new Pen(dimC, 1.5f))
            {
                g.DrawLine(lp, X(0) - 30, Z(0), X(L) + 30, Z(0));
                TextRenderer.DrawText(g, "Level", HDToolTheme.Caption, new Point((int)X(L) + 6, (int)Z(0) - 20), dimC);
            }

            // Vùng sẽ đặt / bỏ khi bấm trái (1 ô hoặc 2 ô khi gộp)
            GlassWallTarget hv = (_hi >= 0 && _hj >= 0 && TargetOf != null) ? TargetOf(_hi, _hj) : null;

            // Ô kính / cửa (cửa gộp 2 ô vẽ chung 1 khung)
            for (int i = 0; i < Xs.Count - 1; i++)
                for (int j = 0; j < Zs.Count - 1; j++)
                {
                    string k = i + "," + j, door;
                    if (i > 0 && SpanAt((i - 1) + "," + j) == 2 && Doors.ContainsKey((i - 1) + "," + j)) continue;
                    Doors.TryGetValue(k, out door);
                    int sp = door != null ? SpanAt(k) : 1;
                    if (i + sp > Xs.Count - 1) sp = 1;
                    bool h = hv != null && hv.J == j && i >= hv.I && i < hv.I + hv.Span, mk = k == Marked;
                    RectangleF r = RectangleF.FromLTRB(X(Xs[i]), Z(Zs[j + 1]), X(Xs[i + sp]), Z(Zs[j]));
                    DColor bg = h ? (hv.Blocked ? DColor.FromArgb(91, 35, 48) : DColor.FromArgb(59, 63, 143)) : door != null ? DColor.FromArgb(59, 47, 18) : DColor.FromArgb(34, 50, 74);
                    DColor hc = door != null ? DColor.FromArgb(124, 90, 20) : DColor.FromArgb(47, 93, 116);
                    using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, r);
                    if (!h)
                    {
                        GraphicsState st = g.Save();
                        g.SetClip(r);
                        using (Pen hp = new Pen(hc, 1.2f))
                            for (float t = -r.Height; t < r.Width; t += 14) g.DrawLine(hp, r.Left + t, r.Bottom, r.Left + t + r.Height * 0.7f, r.Top);
                        g.Restore(st);
                    }
                    if (door != null)
                    {
                        bool dbl = IsDouble != null && IsDouble(door);
                        float ym = (r.Top + r.Bottom) / 2;
                        using (Pen dp = new Pen(DColor.FromArgb(251, 191, 36), 1.4f))
                        {
                            dp.DashPattern = new float[] { 5f, 3f };
                            if (dbl)
                            {
                                float xm = (r.Left + r.Right) / 2;
                                g.DrawLines(dp, new PointF[] { new PointF(xm, r.Top), new PointF(r.Left, ym), new PointF(xm, r.Bottom) });
                                g.DrawLines(dp, new PointF[] { new PointF(xm, r.Top), new PointF(r.Right, ym), new PointF(xm, r.Bottom) });
                            }
                            else g.DrawLines(dp, new PointF[] { new PointF(r.Right, r.Top), new PointF(r.Left, ym), new PointF(r.Right, r.Bottom) });
                        }
                        string lab = dbl ? (sp == 2 ? "CỬA 2 CÁNH (GỘP 2 Ô)" : "CỬA 2 CÁNH") : "CỬA 1 CÁNH";
                        Size ts = TextRenderer.MeasureText(lab, HDToolTheme.Caption);
                        if (ts.Width + 6 > r.Width && dbl) { lab = "2 CÁNH"; ts = TextRenderer.MeasureText(lab, HDToolTheme.Caption); }
                        if (ts.Width + 6 < r.Width)
                            TextRenderer.DrawText(g, lab, HDToolTheme.Caption, new Point((int)((r.Left + r.Right - ts.Width) / 2), (int)r.Top + 6), DColor.FromArgb(253, 230, 138));
                    }
                    if (mk && !h)
                        using (Pen sp2 = new Pen(DColor.FromArgb(52, 211, 153), 2f)) g.DrawRectangle(sp2, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                }
            if (hv != null && hv.I >= 0 && hv.I + hv.Span <= Xs.Count - 1 && hv.J + 1 < Zs.Count)
            {
                RectangleF r = RectangleF.FromLTRB(X(Xs[hv.I]), Z(Zs[hv.J + 1]), X(Xs[hv.I + hv.Span]), Z(Zs[hv.J]));
                using (Pen sp = new Pen(hv.Blocked ? DColor.FromArgb(248, 113, 113) : DColor.FromArgb(165, 180, 252), 2f)) g.DrawRectangle(sp, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            }

            // Đố: đố đứng vẽ từng đoạn theo hàng, bỏ đoạn giữa cửa gộp 2 ô
            using (SolidBrush mb = new SolidBrush(DColor.FromArgb(203, 213, 225)))
            {
                for (int c = 0; c < Xs.Count; c++)
                    for (int j = 0; j < Zs.Count - 1; j++)
                    {
                        string left = (c - 1) + "," + j;
                        if (c > 0 && Doors.ContainsKey(left) && SpanAt(left) == 2) continue;
                        g.FillRectangle(mb, X(Xs[c]) - m / 2, Z(Zs[j + 1]) - m / 2, m, (float)(Zs[j + 1] - Zs[j]) * _sc + m);
                    }
                foreach (double z in Zs) g.FillRectangle(mb, X(0) - m / 2, Z(z) - m / 2, (float)L * _sc + m, m);
            }

            // Đố đang trỏ / đang kéo: tô cam, kéo thì hiện vị trí mới nét đứt
            MulHit mh = _drag ?? _mh;
            if (mh != null)
            {
                double pos = _drag != null ? _dragPos : (mh.V ? Xs[mh.Idx] : Zs[mh.Idx]);
                DColor oc = DColor.FromArgb(251, 146, 60);
                using (SolidBrush ob = new SolidBrush(_drag != null ? DColor.FromArgb(120, oc) : oc))
                {
                    if (mh.V) g.FillRectangle(ob, X(Xs[mh.Idx]) - m / 2 - 1, Z(H) - m / 2, m + 2, (float)H * _sc + m);
                    else g.FillRectangle(ob, X(0) - m / 2, Z(Zs[mh.Idx]) - m / 2 - 1, (float)L * _sc + m, m + 2);
                }
                if (_drag != null)
                    using (Pen dp2 = new Pen(oc, 2f) { DashStyle = DashStyle.Dash })
                    {
                        if (mh.V) g.DrawLine(dp2, X(pos), Z(H) - 6, X(pos), Z(0) + 6);
                        else g.DrawLine(dp2, X(0) - 6, Z(pos), X(L) + 6, Z(pos));
                    }
                double a = (mh.V ? Xs : Zs)[mh.Idx - 1], b = (mh.V ? Xs : Zs)[mh.Idx + 1];
                string tip = (mh.V ? "Đố đứng " + mh.Idx + " · cách đầu vách " : "Đố ngang " + mh.Idx + " · cao ") + Math.Round(pos).ToString(CultureInfo.InvariantCulture) + " mm"
                    + "  (" + Math.Round(pos - a).ToString(CultureInfo.InvariantCulture) + " | " + Math.Round(b - pos).ToString(CultureInfo.InvariantCulture) + ")";
                string tip2 = _drag != null ? "Thả chuột để dời đố (làm tròn 10 mm)" : "Kéo để dời · bấm phải: xóa đố / thêm đố";
                Size z1 = TextRenderer.MeasureText(tip, HDToolTheme.BodyBold), z2 = TextRenderer.MeasureText(tip2, HDToolTheme.Body);
                Rectangle box = new Rectangle(_mouse.X + 16, _mouse.Y + 16, Math.Max(z1.Width, z2.Width) + 20, z1.Height + z2.Height + 14);
                if (box.Right > Width - 4) box.X = Math.Max(4, _mouse.X - box.Width - 10);
                if (box.Bottom > Height - 4) box.Y = Math.Max(4, _mouse.Y - box.Height - 10);
                using (SolidBrush bb = new SolidBrush(DColor.FromArgb(240, 15, 23, 42))) g.FillRectangle(bb, box);
                using (Pen bp = new Pen(DColor.FromArgb(71, 85, 105))) g.DrawRectangle(bp, box);
                TextRenderer.DrawText(g, tip, HDToolTheme.BodyBold, new Point(box.X + 10, box.Y + 6), DColor.White);
                TextRenderer.DrawText(g, tip2, HDToolTheme.Body, new Point(box.X + 10, box.Y + 8 + z1.Height), dimC);
            }

            // Kích thước ngang: từng ô + tổng (bấm vào số để nhập)
            float dy1 = Z(0) + 30, dy2 = Z(0) + 62;
            _dims.Clear();
            for (int i = 0; i < Xs.Count - 1; i++)
                _dims.Add(new DimHit { Kind = 0, Idx = i, V = Xs[i + 1] - Xs[i], R = new RectangleF(X(Xs[i]) + 2, dy1 - 20, Math.Max(6, X(Xs[i + 1]) - X(Xs[i]) - 4), 26) });
            _dims.Add(new DimHit { Kind = 1, Idx = 0, V = L, R = new RectangleF(X(0) + 2, dy2 - 22, Math.Max(6, X(L) - X(0) - 4), 28) });
            for (int j = 0; j < Zs.Count - 1; j++)
                _dims.Add(new DimHit { Kind = 2, Idx = j, V = Zs[j + 1] - Zs[j], R = new RectangleF(X(0) - 36 - 20, Z(Zs[j + 1]) + 2, 26, Math.Max(6, Z(Zs[j]) - Z(Zs[j + 1]) - 4)) });
            _dims.Add(new DimHit { Kind = 3, Idx = 0, V = H, R = new RectangleF(X(0) - 72 - 22, Z(H) + 2, 28, Math.Max(6, Z(0) - Z(H) - 4)) });
            using (Pen dp = new Pen(dimC, 1f))
            using (Pen tk = new Pen(dimC, 1.4f))
            {
                g.DrawLine(dp, X(0), dy1, X(L), dy1);
                foreach (double x in Xs) g.DrawLine(tk, X(x) - 4, dy1 + 4, X(x) + 4, dy1 - 4);
                for (int i = 0; i < Xs.Count - 1; i++)
                {
                    string s = Math.Round(Xs[i + 1] - Xs[i]).ToString(CultureInfo.InvariantCulture);
                    Size ts = TextRenderer.MeasureText(s, HDToolTheme.Caption);
                    float w = X(Xs[i + 1]) - X(Xs[i]);
                    if (ts.Width + 4 < w) TextRenderer.DrawText(g, s, HDToolTheme.Caption, new Point((int)((X(Xs[i]) + X(Xs[i + 1]) - ts.Width) / 2), (int)dy1 - ts.Height - 1), txtC);
                }
                g.DrawLine(dp, X(0), dy2, X(L), dy2);
                g.DrawLine(tk, X(0) - 4, dy2 + 4, X(0) + 4, dy2 - 4); g.DrawLine(tk, X(L) - 4, dy2 + 4, X(L) + 4, dy2 - 4);
                string tot = Math.Round(L).ToString(CultureInfo.InvariantCulture);
                Size tts = TextRenderer.MeasureText(tot, HDToolTheme.BodyBold);
                TextRenderer.DrawText(g, tot, HDToolTheme.BodyBold, new Point((int)((X(0) + X(L) - tts.Width) / 2), (int)dy2 - tts.Height - 1), DColor.White);

                // Kích thước đứng: từng hàng
                float dx = X(0) - 36;
                g.DrawLine(dp, dx, Z(0), dx, Z(H));
                foreach (double z in Zs) g.DrawLine(tk, dx - 4, Z(z) + 4, dx + 4, Z(z) - 4);
                for (int j = 0; j < Zs.Count - 1; j++)
                {
                    string s = Math.Round(Zs[j + 1] - Zs[j]).ToString(CultureInfo.InvariantCulture);
                    Size ts = TextRenderer.MeasureText(s, HDToolTheme.Caption);
                    float h = Z(Zs[j]) - Z(Zs[j + 1]);
                    if (ts.Width + 4 > h) continue;
                    GraphicsState st = g.Save();
                    g.TranslateTransform(dx - 4, (Z(Zs[j]) + Z(Zs[j + 1])) / 2);
                    g.RotateTransform(-90);
                    using (SolidBrush tb = new SolidBrush(txtC)) g.DrawString(s, HDToolTheme.Caption, tb, -ts.Width / 2f + 3, -ts.Height);
                    g.Restore(st);
                }

                // Kích thước đứng: tổng chiều cao
                float dx2 = X(0) - 72;
                g.DrawLine(dp, dx2, Z(0), dx2, Z(H));
                g.DrawLine(tk, dx2 - 4, Z(0) + 4, dx2 + 4, Z(0) - 4); g.DrawLine(tk, dx2 - 4, Z(H) + 4, dx2 + 4, Z(H) - 4);
                string toth = Math.Round(H).ToString(CultureInfo.InvariantCulture);
                Size ths = TextRenderer.MeasureText(toth, HDToolTheme.BodyBold);
                GraphicsState st2 = g.Save();
                g.TranslateTransform(dx2 - 4, (Z(0) + Z(H)) / 2);
                g.RotateTransform(-90);
                g.DrawString(toth, HDToolTheme.BodyBold, Brushes.White, -ths.Width / 2f + 3, -ths.Height);
                g.Restore(st2);
            }

            // Dim đang trỏ: tô sáng + gợi ý
            if (_dh != null)
            {
                using (SolidBrush hb = new SolidBrush(DColor.FromArgb(60, 99, 102, 241))) g.FillRectangle(hb, _dh.R);
                using (Pen hp = new Pen(DColor.FromArgb(129, 140, 248), 1.5f)) g.DrawRectangle(hp, _dh.R.X, _dh.R.Y, _dh.R.Width, _dh.R.Height);
                string tip = (_dh.Kind == 0 ? "Rộng ô " + (_dh.Idx + 1) : _dh.Kind == 1 ? "Chiều dài vách" : _dh.Kind == 2 ? "Cao hàng " + (_dh.Idx + 1) : "Chiều cao vách")
                    + ": " + Math.Round(_dh.V).ToString(CultureInfo.InvariantCulture) + " mm · bấm để nhập";
                Size z = TextRenderer.MeasureText(tip, HDToolTheme.Body);
                Rectangle box = new Rectangle(_mouse.X + 14, _mouse.Y - z.Height - 18, z.Width + 16, z.Height + 8);
                if (box.Right > Width - 4) box.X = Math.Max(4, Width - 4 - box.Width);
                if (box.Y < 4) box.Y = _mouse.Y + 18;
                using (SolidBrush bb = new SolidBrush(DColor.FromArgb(240, 15, 23, 42))) g.FillRectangle(bb, box);
                using (Pen bp = new Pen(DColor.FromArgb(71, 85, 105))) g.DrawRectangle(bp, box);
                TextRenderer.DrawText(g, tip, HDToolTheme.Body, new Point(box.X + 8, box.Y + 4), DColor.White);
            }

            // Tooltip ô đang trỏ
            if (_hi >= 0 && _hj >= 0)
            {
                GlassWallTarget t = hv ?? new GlassWallTarget { I = _hi, J = _hj, Span = 1 };
                int ti = Math.Max(0, Math.Min(t.I, Xs.Count - 2)), tsn = Math.Min(t.Span, Xs.Count - 1 - ti);
                string door = null;
                if (t.Exist) Doors.TryGetValue(ti + "," + t.J, out door);
                string what = door != null ? "Cửa " + (IsDouble != null && IsDouble(door) ? "2 cánh" : "1 cánh") + (tsn == 2 ? " (gộp 2 ô)" : "") + ": " + door
                    : t.Blocked ? "Không gộp được: ô bên cạnh đã có cửa"
                    : "Kính · bấm trái để đặt " + (PlaceText ?? "cửa đi");
                string[] lines = new string[] {
                    (tsn == 2 ? "Cột " + (ti + 1) + "–" + (ti + 2) : "Cột " + (ti + 1)) + " · Hàng " + (_hj + 1),
                    Math.Round(Xs[ti + tsn] - Xs[ti]).ToString(CultureInfo.InvariantCulture) + " x " + Math.Round(Zs[_hj + 1] - Zs[_hj]).ToString(CultureInfo.InvariantCulture) + " mm",
                    what,
                    door != null ? "Bấm trái: bỏ cửa · bấm phải: đổi loại / gộp / tách / thêm đố" : "Bấm phải: chọn loại cửa / gộp 2 ô / thêm, xóa đố" };
                int tw = 0, th = 0;
                foreach (string s in lines) { Size z = TextRenderer.MeasureText(s, HDToolTheme.Body); tw = Math.Max(tw, z.Width); th += z.Height + 2; }
                Rectangle box = new Rectangle(_mouse.X + 16, _mouse.Y + 16, tw + 20, th + 12);
                if (box.Right > Width - 4) box.X = Math.Max(4, _mouse.X - box.Width - 10);
                if (box.Bottom > Height - 4) box.Y = Math.Max(4, _mouse.Y - box.Height - 10);
                using (SolidBrush bb = new SolidBrush(DColor.FromArgb(240, 15, 23, 42))) g.FillRectangle(bb, box);
                using (Pen bp = new Pen(DColor.FromArgb(71, 85, 105))) g.DrawRectangle(bp, box);
                int y = box.Y + 6;
                for (int n = 0; n < lines.Length; n++)
                {
                    Font f = n == 0 ? HDToolTheme.BodyBold : HDToolTheme.Body;
                    TextRenderer.DrawText(g, lines[n], f, new Point(box.X + 10, y), n == 3 ? dimC : DColor.White);
                    y += TextRenderer.MeasureText(lines[n], f).Height + 2;
                }
            }
        }
    }
}
