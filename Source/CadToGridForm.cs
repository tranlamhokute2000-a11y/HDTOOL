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
using RGrid = Autodesk.Revit.DB.Grid;

namespace HDTool
{
    /// <summary>
    /// Dựng Lưới Trục Từ CAD: quét CAD Link, nhận bubble + nét trục (hình trước, layer sau), gom hệ lưới / phương,
    /// đối chiếu DIM, dựng Grid Revit cùng tên, vị trí, chiều dài, đầu bubble. Modeless, ESC để đóng.
    /// </summary>
    public class CadToGridForm : HDToolBaseForm
    {
        private UIDocument _uidoc;
        private Document _doc;
        private List<ImportInstance> _cads = new List<ImportInstance>();
        private List<GridType> _gridTypes = new List<GridType>();
        private GridFlat _flat; private ElementId _flatCad = ElementId.InvalidElementId;
        private CadGridResult _res;
        private CadGridSystem _sys;
        private readonly Dictionary<int, bool> _check = new Dictionary<int, bool>();
        private readonly Dictionary<int, ElementId> _built = new Dictionary<int, ElementId>();
        private Dictionary<string, GasP[]> _revitGrids = new Dictionary<string, GasP[]>(StringComparer.OrdinalIgnoreCase);
        private bool _busy, _filling, _builtOnce;

        private ComboBox cmbCad, cmbSystem, cmbType, cmbDup;
        private TextBox txtExt;
        private HDToolSwitch swBubbleAll;
        private WinForms.Label lblDiag, lblSum, lblStatus, lblSys;
        private DataGridView grid;
        private CadGridCanvas canvas;
        private HDToolButton btnBuild;
        private HDToolStepBar steps;
        private HDToolKpiCard kGrid, kFam, kDim, kAsk;

        private static readonly string MemPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL", "CadToGrid.txt");

        public CadToGridForm(UIDocument uidoc)
        {
            _uidoc = uidoc; _doc = uidoc.Document;
            BuildUi();
            LoadRevitData();
        }

        public void UpdateContext(UIDocument uidoc)
        {
            if (uidoc == null || uidoc.Document.Equals(_doc)) return;
            _uidoc = uidoc; _doc = uidoc.Document; _flat = null; _res = null; _sys = null; _built.Clear();
            LoadRevitData(); FillSystems();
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
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 0, 0, 4);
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

        private static TableLayoutPanel Row(Control a, Control b, bool half)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 2; t.RowCount = 1; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.Anchor = AnchorStyles.Left | AnchorStyles.Right; t.Margin = new Padding(0); t.Padding = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, half ? 50 : 100));
            t.ColumnStyles.Add(half ? new ColumnStyle(SizeType.Percent, 50) : new ColumnStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            a.Margin = new Padding(0, a.Margin.Top, half ? 4 : 6, a.Margin.Bottom);
            b.Margin = new Padding(half ? 4 : 0, b.Margin.Top, 0, b.Margin.Bottom);
            if (half) { a.Anchor = AnchorStyles.Left | AnchorStyles.Right; b.Anchor = AnchorStyles.Left | AnchorStyles.Right; }
            t.Controls.Add(a, 0, 0); t.Controls.Add(b, 1, 0);
            return t;
        }

        private static TableLayoutPanel Field(WinForms.Label cap, Control input)
        {
            TableLayoutPanel t = Stack(); t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.Dock = DockStyle.None; t.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Put(t, cap); Put(t, input);
            return t;
        }

        private static HDToolKpiCard Kpi(string icon, DColor c, string label, string unit)
        {
            HDToolKpiCard k = new HDToolKpiCard(); k.IconKey = icon; k.KpiColor = c; k.Label = label; k.Unit = unit; k.Value = "—";
            k.Dock = DockStyle.Fill; k.Margin = new Padding(0, 0, 10, 0);
            return k;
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
            Text = "HDTOOL - Dựng Lưới Trục Từ CAD Link";
            ClientSize = new Size(1280, 860);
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
            head.IconKey = "cad2grid"; head.Title = "Dựng Lưới Trục Từ CAD Link";
            head.Subtitle = "Nhận bubble + nét trục trên bản vẽ · cùng tên, vị trí, chiều dài, đầu bubble · 1 lần bấm";
            head.Chips = new string[] { "Không khoá Revit", "ESC đóng" };
            head.Dock = DockStyle.Fill; head.Margin = new Padding(0);
            root.Controls.Add(head, 0, 0);
            steps = new HDToolStepBar();
            steps.Steps = new string[] { "Chọn CAD & quét", "Chọn hệ lưới", "Xác nhận trục", "Dựng lưới trục" };
            steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0);
            root.Controls.Add(steps, 0, 1);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0); body.Padding = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 2);

            // --- Cột trái ---
            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0);
            body.Controls.Add(_side, 0, 0);

            TableLayoutPanel s1, s2, s3;
            HDToolCardPanel c1 = Card("1 · Nguồn CAD & nhận diện", DColor.FromArgb(37, 99, 235), out s1);
            cmbCad = Combo();
            HDToolButton bPickCad = B("Pick CAD", false);
            Put(s1, Field(Cap("File CAD Link"), Row(cmbCad, bPickCad, false)));
            HDToolButton bScan = B("Quét Lưới Trục", true); bScan.Height = 36; bScan.Anchor = AnchorStyles.Left | AnchorStyles.Right; bScan.Margin = new Padding(0, 8, 0, 4);
            Put(s1, bScan);
            HDToolButton bReload = B("Đọc lại DWG (khi file CAD vừa sửa)", false); bReload.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Put(s1, bReload);
            lblDiag = Hint("Chưa quét. Bấm [Quét Lưới Trục] (lần đầu đọc DWG mất vài giây)."); lblDiag.ForeColor = HDToolTheme.Text2; lblDiag.Margin = new Padding(0, 8, 0, 0);
            Put(s1, lblDiag);

            HDToolCardPanel c2 = Card("2 · Hệ lưới trong bản vẽ", DColor.FromArgb(124, 58, 237), out s2);
            cmbSystem = Combo();
            Put(s2, Field(Cap("Hệ lưới cần dựng (các trục cắt nhau)"), cmbSystem));
            lblSys = Hint("—"); lblSys.ForeColor = HDToolTheme.Text2; lblSys.Margin = new Padding(0, 2, 0, 4);
            Put(s2, lblSys);
            Put(s2, Hint("Bản vẽ có nhiều mặt bằng thì mỗi mặt bằng là 1 hệ; chọn đúng hệ đặt trùng CAD Link đang dùng."));

            HDToolCardPanel c3 = Card("3 · Thiết lập Revit", DColor.FromArgb(234, 88, 12), out s3);
            cmbType = Combo(); cmbDup = Combo();
            cmbDup.Items.AddRange(new object[] { "Bỏ qua trục trùng tên", "Đổi tên thêm hậu tố -CAD" });
            Put(s3, Field(Cap("Loại lưới trục (Grid Type)"), cmbType));
            Put(s3, Field(Cap("Tên trục đã có trong Revit"), cmbDup));
            txtExt = new TextBox(); txtExt.Width = 110; txtExt.Anchor = AnchorStyles.Left; txtExt.Margin = new Padding(0, 2, 8, 2); txtExt.Text = "0";
            WinForms.Label extU = new WinForms.Label(); extU.AutoSize = true; extU.Anchor = AnchorStyles.Left; extU.Margin = new Padding(0, 5, 0, 2); extU.Text = "mm mỗi đầu (0 = đúng như CAD)"; extU.ForeColor = HDToolTheme.Text3;
            FlowLayoutPanel extP = new FlowLayoutPanel(); extP.AutoSize = true; extP.AutoSizeMode = AutoSizeMode.GrowAndShrink; extP.WrapContents = false; extP.Margin = new Padding(0); extP.Anchor = AnchorStyles.Left;
            extP.Controls.Add(txtExt); extP.Controls.Add(extU);
            Put(s3, Field(Cap("Kéo dài thêm trục"), extP));
            swBubbleAll = new HDToolSwitch(); swBubbleAll.Text = "Bubble đúng đầu như CAD ở mọi mặt bằng"; swBubbleAll.Checked = true; swBubbleAll.Anchor = AnchorStyles.Left | AnchorStyles.Right; swBubbleAll.Margin = new Padding(0, 10, 0, 0);
            Put(s3, swBubbleAll);
            Put(s3, Hint("Tắt: chỉ chỉnh bubble ở khung nhìn đang mở."));

            _sideCards = new HDToolCardPanel[] { c1, c2, c3 };
            _side.Controls.Add(c1); _side.Controls.Add(c2); _side.Controls.Add(c3);
            _side.Resize += (s_, e_) => LayoutSide();
            lblDiag.TextChanged += (s_, e_) => LayoutSide();

            // --- Vùng chính ---
            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill; main.ColumnCount = 1; main.RowCount = 2; main.Margin = new Padding(0); main.Padding = new Padding(2, 12, 12, 12);
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 88)); main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(main, 1, 0);

            TableLayoutPanel kp = new TableLayoutPanel();
            kp.Dock = DockStyle.Fill; kp.ColumnCount = 4; kp.RowCount = 1; kp.Margin = new Padding(0, 0, 0, 12); kp.Padding = new Padding(0);
            for (int i = 0; i < 4; i++) kp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            kp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            kGrid = Kpi("hash", DColor.FromArgb(37, 99, 235), "Trục sẽ dựng", "trục");
            kFam = Kpi("ruler", DColor.FromArgb(124, 58, 237), "Phương trục", "phương");
            kDim = Kpi("ruler", DColor.FromArgb(22, 163, 74), "Khớp DIM", "khoảng");
            kAsk = Kpi("warn", HDToolTheme.Ok, "Cần xác nhận", "trục"); kAsk.Margin = new Padding(0);
            kp.Controls.Add(kGrid, 0, 0); kp.Controls.Add(kFam, 1, 0); kp.Controls.Add(kDim, 2, 0); kp.Controls.Add(kAsk, 3, 0);
            main.Controls.Add(kp, 0, 0);

            TableLayoutPanel work = new TableLayoutPanel();
            work.Dock = DockStyle.Fill; work.ColumnCount = 1; work.RowCount = 2; work.Margin = new Padding(0); work.Padding = new Padding(0);
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            work.RowStyles.Add(new RowStyle(SizeType.Percent, 42)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            main.Controls.Add(work, 0, 1);

            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0, 0, 0, 12); cv.Padding = new Padding(1);
            TableLayoutPanel cvl = new TableLayoutPanel(); cvl.Dock = DockStyle.Fill; cvl.ColumnCount = 1; cvl.RowCount = 2; cvl.Margin = new Padding(0);
            cvl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); cvl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            TableLayoutPanel cvh = new TableLayoutPanel(); cvh.Dock = DockStyle.Fill; cvh.ColumnCount = 2; cvh.RowCount = 1; cvh.Margin = new Padding(0); cvh.Padding = new Padding(13, 0, 8, 0);
            cvh.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); cvh.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            cvh.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            WinForms.Label cvt = new WinForms.Label(); cvt.Text = "Xem trước lưới trục"; cvt.Font = HDToolTheme.CardTitle; cvt.AutoSize = true; cvt.Anchor = AnchorStyles.Left;
            HDToolButton bFit = B("Vừa khung", false); bFit.Anchor = AnchorStyles.Left;
            cvh.Controls.Add(cvt, 0, 0); cvh.Controls.Add(bFit, 1, 0);
            canvas = new CadGridCanvas(); canvas.Dock = DockStyle.Fill; canvas.Margin = new Padding(0);
            canvas.IsChecked = g => IsChecked(g);
            cvl.Controls.Add(cvh, 0, 0); cvl.Controls.Add(canvas, 0, 1);
            cv.Controls.Add(cvl);
            work.Controls.Add(cv, 0, 0);

            HDToolCardPanel tb = new HDToolCardPanel(); tb.Dock = DockStyle.Fill; tb.Margin = new Padding(0); tb.Padding = new Padding(1);
            TableLayoutPanel tbl = new TableLayoutPanel(); tbl.Dock = DockStyle.Fill; tbl.ColumnCount = 1; tbl.RowCount = 3; tbl.Margin = new Padding(0);
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            WinForms.Label tbt = new WinForms.Label(); tbt.Text = "Danh sách trục (tích = dựng; bấm dòng: zoom Revit)"; tbt.Font = HDToolTheme.CardTitle; tbt.AutoSize = true; tbt.Anchor = AnchorStyles.Left; tbt.Margin = new Padding(13, 0, 0, 0);
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill; grid.BorderStyle = BorderStyle.None; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.RowTemplate.Height = 26; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.DataError += (s_, e_) => { e_.ThrowException = false; };
            DataGridViewCheckBoxColumn chk = new DataGridViewCheckBoxColumn(); chk.HeaderText = "Dựng"; chk.FillWeight = 38; chk.MinimumWidth = TextRenderer.MeasureText("Dựng", HDToolTheme.BodyBold).Width + 22;
            grid.Columns.Add(chk);
            grid.Columns.Add(Col("Tên trục", 52, false));
            grid.Columns.Add(Col("Phương", 70, true));
            grid.Columns.Add(Col("Cách trục trước (mm / độ)", 96, true));
            grid.Columns.Add(Col("Bubble", 58, true));
            grid.Columns.Add(Col("Dài (m)", 52, true));
            grid.Columns.Add(Col("Trạng thái", 210, true));
            grid.Columns[6].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[6].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            lblSum = new WinForms.Label(); lblSum.Dock = DockStyle.Fill; lblSum.AutoSize = true; lblSum.Font = HDToolTheme.Caption; lblSum.ForeColor = HDToolTheme.Text2;
            lblSum.Padding = new Padding(10, 6, 8, 6); lblSum.Margin = new Padding(0); lblSum.Text = "Chưa có dữ liệu. Quét CAD ở thẻ 1 bên trái.";
            tb.Resize += (s_, e_) => { lblSum.MaximumSize = new Size(Math.Max(100, tb.ClientSize.Width - 4), 0); };
            tbl.Controls.Add(tbt, 0, 0); tbl.Controls.Add(grid, 0, 1); tbl.Controls.Add(lblSum, 0, 2);
            tb.Controls.Add(tbl);
            work.Controls.Add(tb, 0, 1);

            // --- Chân ---
            TableLayoutPanel foot = new TableLayoutPanel(); foot.Dock = DockStyle.Fill; foot.ColumnCount = 3; foot.RowCount = 1; foot.Margin = new Padding(0); foot.Padding = new Padding(16, 0, 16, 0);
            foot.BackColor = HDToolTheme.Surface;
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foot.Paint += (s_, e_) => { using (Pen p = new Pen(HDToolTheme.Line)) e_.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold;
            lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            foot.Resize += (s_, e_) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - 520), 0); };
            HDToolButton bClose = B("Đóng (ESC)", false); bClose.Height = 40; bClose.Anchor = AnchorStyles.Right; bClose.Margin = new Padding(0, 0, 10, 0);
            btnBuild = B("DỰNG LƯỚI TRỤC REVIT", true); btnBuild.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnBuild.AutoSize = false; btnBuild.Size = new Size(260, 40); btnBuild.Anchor = AnchorStyles.Right; btnBuild.Margin = new Padding(0);
            foot.Controls.Add(lblStatus, 0, 0); foot.Controls.Add(bClose, 1, 0); foot.Controls.Add(btnBuild, 2, 0);
            root.Controls.Add(foot, 0, 3);

            // --- Sự kiện ---
            bPickCad.Click += (s_, e_) => PickCad();
            bScan.Click += (s_, e_) => Scan(false);
            bReload.Click += (s_, e_) => Scan(true);
            bFit.Click += (s_, e_) => canvas.Fit();
            cmbCad.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbCad.SelectedItem != null) Remember("CAD", cmbCad.SelectedItem.ToString()); };
            cmbSystem.SelectedIndexChanged += (s_, e_) => { if (!_filling) SelectSystem(); };
            cmbType.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbType.SelectedItem != null) Remember("TYPE", cmbType.SelectedItem.ToString()); };
            cmbDup.SelectedIndexChanged += (s_, e_) => { if (!_filling) { Remember("DUP", cmbDup.SelectedIndex.ToString(CultureInfo.InvariantCulture)); FillRows(); } };
            txtExt.TextChanged += (s_, e_) => { double v; if (!_filling && TryExt(out v)) Remember("EXT", txtExt.Text.Trim()); UpdateStatus(); };
            swBubbleAll.CheckedChanged += (s_, e_) => { if (!_filling) Remember("BUBBLEALL", swBubbleAll.Checked ? "1" : "0"); };
            grid.CurrentCellDirtyStateChanged += (s_, e_) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += Grid_CellValueChanged;
            grid.CellMouseDown += (s_, e_) => { if (e_.RowIndex >= 0 && e_.ColumnIndex != 0) FocusRow(e_.RowIndex, true); };
            grid.SelectionChanged += (s_, e_) => { if (!_filling && grid.ContainsFocus && grid.CurrentRow != null) FocusRow(grid.CurrentRow.Index, false); };
            HDToolTheme.StrongRowSelect(grid);
            canvas.GridClicked += g =>
            {
                foreach (DataGridViewRow r in grid.Rows)
                    if (r.Tag == g) { grid.ClearSelection(); r.Selected = true; grid.CurrentCell = r.Cells[1]; FocusRow(r.Index, true); break; }
            };
            btnBuild.Click += (s_, e_) => Build();
            bClose.Click += (s_, e_) => Close();
            Shown += (s_, e_) => LayoutSide();
            UpdateStatus();
        }

        private DataGridViewTextBoxColumn Col(string h, int w, bool ro)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = h; c.ReadOnly = ro; c.FillWeight = w; c.MinimumWidth = Math.Max(40, TextRenderer.MeasureText(h, HDToolTheme.BodyBold).Width + 24);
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

        // =============================== DỮ LIỆU REVIT ===============================
        private void LoadRevitData()
        {
            _filling = true;
            try
            {
                _cads = new FilteredElementCollector(_doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().ToList();
                cmbCad.Items.Clear();
                foreach (ImportInstance c in _cads) cmbCad.Items.Add(CadName(c));
                if (_cads.Count > 0 && !PickMem(cmbCad, "CAD")) cmbCad.SelectedIndex = 0;

                _gridTypes = new FilteredElementCollector(_doc).OfClass(typeof(GridType)).Cast<GridType>().OrderBy(t => t.Name).ToList();
                cmbType.Items.Clear(); foreach (GridType t in _gridTypes) cmbType.Items.Add(t.Name);
                if (cmbType.Items.Count > 0 && !PickMem(cmbType, "TYPE"))
                {
                    int di = -1;
                    try { ElementId did = _doc.GetDefaultElementTypeId(ElementTypeGroup.GridType); di = _gridTypes.FindIndex(t => t.Id == did); } catch { }
                    cmbType.SelectedIndex = di >= 0 ? di : 0;
                }
                int dup; cmbDup.SelectedIndex = int.TryParse(Mem("DUP", "0"), out dup) && dup >= 0 && dup < 2 ? dup : 0;
                txtExt.Text = Mem("EXT", "0");
                swBubbleAll.Checked = Mem("BUBBLEALL", "1") != "0";
                LoadRevitGrids();
            }
            finally { _filling = false; }
        }

        private void LoadRevitGrids()
        {
            _revitGrids = new Dictionary<string, GasP[]>(StringComparer.OrdinalIgnoreCase);
            foreach (RGrid g in new FilteredElementCollector(_doc).OfClass(typeof(RGrid)).Cast<RGrid>())
            {
                GasP[] seg = null;
                try
                {
                    const double F = CadGridService.FT;
                    Curve c = g.Curve;
                    XYZ e0 = c.GetEndPoint(0), e1 = c.GetEndPoint(1);
                    if (c is Line) seg = new GasP[] { new GasP(e0.X * F, e0.Y * F), new GasP(e1.X * F, e1.Y * F) };
                    else if (c is Arc) { XYZ m = c.Evaluate(0.5, true); seg = new GasP[] { new GasP(e0.X * F, e0.Y * F), new GasP(m.X * F, m.Y * F), new GasP(e1.X * F, e1.Y * F) }; }
                }
                catch { }
                _revitGrids[g.Name] = seg;
            }
        }

        private string CadName(ImportInstance c)
        {
            try
            {
                Element t = _doc.GetElement(c.GetTypeId());
                string n = t != null ? t.Name : c.Name;
                return n + (c.IsLinked ? "" : " (Import)");
            }
            catch { return "CAD #" + c.Id.ToString(); }
        }

        private bool TryExt(out double v)
        {
            return double.TryParse(txtExt.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0 && v <= 50000;
        }

        private void PickCad()
        {
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    BeginInvoke((MethodInvoker)(() => Hide()));
                    Reference r = _uidoc.Selection.PickObject(ObjectType.Element, "Click chọn bản vẽ CAD Link chứa lưới trục:");
                    ImportInstance imp = r != null ? _doc.GetElement(r) as ImportInstance : null;
                    if (imp != null)
                        BeginInvoke((MethodInvoker)(() =>
                        {
                            int i = _cads.FindIndex(c => c.Id == imp.Id);
                            if (i < 0) { _cads.Add(imp); cmbCad.Items.Add(CadName(imp)); i = _cads.Count - 1; }
                            cmbCad.SelectedIndex = i;
                            Scan(false);
                        }));
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { }
                catch (Exception ex) { BeginInvoke((MethodInvoker)(() => SetStatus("Lỗi chọn CAD: " + ex.Message, true))); }
                finally { BeginInvoke((MethodInvoker)(() => { Show(); Activate(); })); }
            });
        }

        // =============================== QUÉT ===============================
        private void Scan(bool reread)
        {
            if (_busy) return;
            if (cmbCad.SelectedIndex < 0) { SetStatus("Chưa có CAD Link. Bấm [Pick CAD] để chọn.", true); return; }
            ImportInstance cad = _cads[cmbCad.SelectedIndex];
            _busy = true; UpdateStatus();
            SetStatus("Đang đọc bản vẽ CAD và nhận diện lưới trục...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    if (reread || _flat == null || _flatCad != cad.Id) { _flat = CadGridService.LoadFromCadLink(_doc, cad, reread); _flatCad = cad.Id; }
                    GridFlat flat = _flat;
                    if (flat.Segs.Count == 0)
                    {
                        _flat = null;
                        BeginInvoke((MethodInvoker)(() => { _busy = false; SetStatus("Không đọc được nét CAD: " + flat.Status, true); UpdateStatus(); }));
                        return;
                    }
                    CadGridResult res = CadGridService.Recognize(flat);
                    LoadRevitGrids();
                    try { CadGasBuilder.WriteLog("CadGrid_scan.log", flat.Status + "\n" + CadGridService.Describe(res)); } catch { }
                    BeginInvoke((MethodInvoker)(() =>
                    {
                        _busy = false; _res = res; _built.Clear(); _check.Clear();
                        lblDiag.Text = string.Format("{0}\nĐọc {1} nét, {2} vòng tròn, {3} DIM · nhận {4} bubble -> {5} hệ lưới.{6}", flat.Status, res.Segs, res.Circles, res.Dims, res.Bubbles, res.Systems.Count,
                            res.Notes.Count > 0 ? "\n- " + string.Join("\n- ", res.Notes.ToArray()) : "");
                        FillSystems();
                        if (res.Systems.Count == 0) SetStatus("Không tìm thấy lưới trục: cần vòng tròn có tên trục ở giữa và nét dài chạy thẳng vào tâm vòng tròn.", true);
                        else SetStatus(string.Format("Đã nhận {0} trục ở hệ lưới chính. Kiểm tra dòng màu cam rồi bấm [DỰNG LƯỚI TRỤC REVIT].", res.Systems[0].Grids.Count), false);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke((MethodInvoker)(() => { _busy = false; SetStatus("Lỗi quét: " + ex.Message, true); UpdateStatus(); }));
                }
            });
        }

        private void FillSystems()
        {
            _filling = true;
            try
            {
                cmbSystem.Items.Clear();
                if (_res != null) foreach (CadGridSystem s in _res.Systems) cmbSystem.Items.Add(s.Title);
                if (cmbSystem.Items.Count > 0) cmbSystem.SelectedIndex = 0;
            }
            finally { _filling = false; }
            SelectSystem();
        }

        private void SelectSystem()
        {
            _sys = _res != null && cmbSystem.SelectedIndex >= 0 && cmbSystem.SelectedIndex < _res.Systems.Count ? _res.Systems[cmbSystem.SelectedIndex] : null;
            canvas.Grids = _sys != null ? _sys.Grids : new List<CadGridLine>();
            lblSys.Text = _sys == null ? "—" : "Phương trục: " + string.Join(", ", _sys.Families.ToArray());
            canvas.Selected = null;
            canvas.Fit();
            FillRows();
        }

        // =============================== BẢNG ===============================
        private enum RowState { Ready, Ask, Exists, SkipDup, Rename, Built }

        private RowState StateOf(CadGridLine g, out string text)
        {
            if (_built.ContainsKey(g.Id)) { text = "Đã dựng trong Revit"; return RowState.Built; }
            GasP[] ex;
            if (_revitGrids.TryGetValue(g.Name, out ex))
            {
                if (ex != null && SameLine(ex, g)) { text = "Đã có trong Revit (cùng tên, cùng vị trí) - bỏ qua"; return RowState.Exists; }
                if (cmbDup.SelectedIndex == 0) { text = "Tên " + g.Name + " đã có trong Revit - bỏ qua"; return RowState.SkipDup; }
                text = "Tên đã có trong Revit - dựng với tên " + UniqueName(g.Name, null);
                if (g.NeedsConfirm) text += "\nCần xác nhận: " + string.Join("; ", g.Issues.ToArray());
                return g.NeedsConfirm ? RowState.Ask : RowState.Rename;
            }
            if (g.NeedsConfirm) { text = "Cần xác nhận: " + string.Join("; ", g.Issues.ToArray()); return RowState.Ask; }
            text = "Sẵn sàng" + (g.DimOk ? " · " + g.DimNote : "") + (g.Notes.Count > 0 ? " · " + string.Join("; ", g.Notes.ToArray()) : "");
            return RowState.Ready;
        }

        private static bool SameLine(GasP[] ex, CadGridLine g)
        {
            if ((ex.Length == 3) != g.IsArc) return false;
            if (g.IsArc)
            {
                GasP c; double r;
                return CadGridService.Circle3(ex[0], ex[1], ex[2], out c, out r) && GasP.Dist(c, g.ArcC) < 20 && Math.Abs(r - g.ArcR) < 20;
            }
            GasP u = (ex[1] - ex[0]).Unit, v = (g.P1 - g.P0).Unit;
            if (Math.Abs(GasP.Cross(u, v)) > 0.002) return false;
            return Math.Abs(GasP.Cross(u, g.P0 - ex[0])) < 20;
        }

        // Bật sẵn ký hiệu bubble cho loại Grid: Symbol có family đầu trục, Plan View Symbols End 1 / End 2 = bật
        private static void EnableGridSymbols(Document doc, ElementId typeId)
        {
            try
            {
                ElementId tid = typeId;
                if (tid == ElementId.InvalidElementId) tid = doc.GetDefaultElementTypeId(ElementTypeGroup.GridType);
                Element gt = tid != ElementId.InvalidElementId ? doc.GetElement(tid) : null;
                if (gt == null) return;
                Parameter head = gt.get_Parameter(BuiltInParameter.GRID_HEAD_TAG);
                if (head != null && !head.IsReadOnly && head.AsElementId() == ElementId.InvalidElementId)
                {
                    Element fs = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_GridHeads).WhereElementIsElementType().FirstElement();
                    if (fs != null) head.Set(fs.Id);
                }
                foreach (BuiltInParameter bp in new[] { BuiltInParameter.GRID_BUBBLE_END_1, BuiltInParameter.GRID_BUBBLE_END_2 })
                {
                    Parameter p = gt.get_Parameter(bp);
                    if (p != null && !p.IsReadOnly && p.AsInteger() != 1) p.Set(1);
                }
            }
            catch (Exception ex) { try { CadGasBuilder.WriteLog("CadGrid_build.log", "Bật Symbols loại Grid lỗi: " + ex.Message); } catch { } }
        }

        private string UniqueName(string name, HashSet<string> taken)
        {
            if (!_revitGrids.ContainsKey(name) && (taken == null || !taken.Contains(name))) return name;
            for (int i = 1; i < 100; i++)
            {
                string n = name + "-CAD" + (i > 1 ? i.ToString(CultureInfo.InvariantCulture) : "");
                if (!_revitGrids.ContainsKey(n) && (taken == null || !taken.Contains(n))) return n;
            }
            return name + "-" + Guid.NewGuid().ToString("N").Substring(0, 4);
        }

        private bool IsChecked(CadGridLine g)
        {
            bool v; if (_check.TryGetValue(g.Id, out v)) return v;
            string t; RowState st = StateOf(g, out t);
            return st == RowState.Ready || st == RowState.Rename;
        }

        private void FillRows()
        {
            _filling = true;
            try
            {
                grid.Rows.Clear();
                if (_sys != null)
                    foreach (CadGridLine g in _sys.Grids)
                    {
                        string st; RowState s = StateOf(g, out st);
                        bool locked = s == RowState.Exists || s == RowState.SkipDup || s == RowState.Built;
                        int i = grid.Rows.Add(!locked && IsChecked(g), g.Name, g.FamilyName,
                            g.SpacingText,
                            g.Bubble0 && g.Bubble1 ? "2 đầu" : g.Bubble0 || g.Bubble1 ? "1 đầu" : "không",
                            (g.LengthMm / 1000).ToString("0.00", CultureInfo.InvariantCulture), st);
                        DataGridViewRow r = grid.Rows[i]; r.Tag = g;
                        r.Cells[0].ReadOnly = locked;
                        DColor fc = s == RowState.Ask ? HDToolTheme.Warn : locked ? HDToolTheme.Text3 : s == RowState.Rename ? HDToolTheme.Accent : HDToolTheme.Ok;
                        r.Cells[6].Style.ForeColor = fc;
                        if (s == RowState.Ask) r.Cells[6].Style.BackColor = HDToolTheme.WarnSoft;
                    }
            }
            finally { _filling = false; }
            canvas.Invalidate();
            UpdateStatus();
        }

        private void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0) return;
            DataGridViewRow r = grid.Rows[e.RowIndex];
            CadGridLine g = r.Tag as CadGridLine; if (g == null) return;
            if (e.ColumnIndex == 0) { _check[g.Id] = Convert.ToBoolean(r.Cells[0].Value); canvas.Invalidate(); UpdateStatus(); }
            else if (e.ColumnIndex == 1)
            {
                string n = Convert.ToString(r.Cells[1].Value ?? "").Trim();
                if (n.Length == 0 || n == g.Name) return;
                g.Name = n;
                g.Issues.RemoveAll(x => x.StartsWith("Trùng tên") || x.StartsWith("2 đầu ghi khác tên"));
                if (_sys.Grids.Count(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)) > 1) g.Issues.Add("Trùng tên " + n + " với trục khác trong bản vẽ");
                HDToolGridMulti.Defer(this, FillRows);
            }
        }

        /// <summary>Bấm dòng: tô trục trên khung xem trước + zoom Revit tới trục (chọn luôn Grid đã dựng).</summary>
        private void FocusRow(int row, bool zoomRevit)
        {
            if (row < 0 || row >= grid.Rows.Count) return;
            CadGridLine g = grid.Rows[row].Tag as CadGridLine; if (g == null) return;
            canvas.Selected = g; canvas.ZoomTo(g);
            if (!zoomRevit) return;
            Document ownerDoc = _doc;
            ElementId built; _built.TryGetValue(g.Id, out built);
            List<GasP> smp = g.Samples(); double pad = Math.Max(3000, g.BubbleR * 6);
            GasP a = new GasP(smp.Min(p => p.X), smp.Min(p => p.Y)), b = new GasP(smp.Max(p => p.X), smp.Max(p => p.Y));
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    UIDocument uidoc = uiapp.ActiveUIDocument;
                    if (uidoc == null || uidoc.Document.Title != ownerDoc.Title || uidoc.Document.PathName != ownerDoc.PathName) return;
                    Autodesk.Revit.DB.View av = uidoc.ActiveView;
                    if (av == null || av is ViewSheet || av is ViewSchedule || av.ViewType == ViewType.Legend)
                    {
                        BeginInvoke((MethodInvoker)(() => SetStatus("Hãy mở mặt bằng có CAD Link rồi bấm lại dòng để Revit nhảy tới trục.", true)));
                        return;
                    }
                    double z = 0; try { if (av.GenLevel != null) z = av.GenLevel.Elevation; } catch { }
                    const double F = CadGridService.FT;
                    XYZ p0 = new XYZ((Math.Min(a.X, b.X) - pad) / F, (Math.Min(a.Y, b.Y) - pad) / F, z), p1 = new XYZ((Math.Max(a.X, b.X) + pad) / F, (Math.Max(a.Y, b.Y) + pad) / F, z);
                    foreach (UIView v in uidoc.GetOpenUIViews()) if (v.ViewId == av.Id) { v.ZoomAndCenterRectangle(p0, p1); break; }
                    if (built != null && built != ElementId.InvalidElementId && ownerDoc.GetElement(built) != null) uidoc.Selection.SetElementIds(new List<ElementId> { built });
                    BeginInvoke((MethodInvoker)(() => SetStatus("Đã zoom Revit tới trục " + g.Name, false)));
                }
                catch { }
            });
        }

        // =============================== TRẠNG THÁI ===============================
        private void SetStatus(string s, bool warn)
        {
            lblStatus.Text = "● " + s;
            lblStatus.ForeColor = warn ? HDToolTheme.Err : HDToolTheme.Ok;
            lblStatus.BackColor = warn ? HDToolTheme.ErrSoft : HDToolTheme.OkSoft;
        }

        private List<CadGridLine> ToBuild()
        {
            List<CadGridLine> l = new List<CadGridLine>();
            if (_sys == null) return l;
            foreach (DataGridViewRow r in grid.Rows)
            {
                CadGridLine g = r.Tag as CadGridLine;
                if (g != null && !r.Cells[0].ReadOnly && Convert.ToBoolean(r.Cells[0].Value)) l.Add(g);
            }
            return l;
        }

        private void UpdateStatus()
        {
            double ext; bool extOk = TryExt(out ext);
            txtExt.BackColor = extOk ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            int n = ToBuild().Count;
            int ask = _sys == null ? 0 : grid.Rows.Cast<DataGridViewRow>().Count(r => { string t; CadGridLine g = r.Tag as CadGridLine; return g != null && StateOf(g, out t) == RowState.Ask && !Convert.ToBoolean(r.Cells[0].Value); });
            kGrid.Value = _sys == null ? "—" : n.ToString(CultureInfo.InvariantCulture);
            kFam.Value = _sys == null ? "—" : _sys.Families.Count.ToString(CultureInfo.InvariantCulture);
            kDim.Value = _sys == null ? "—" : _sys.Grids.Count(g => g.DimOk).ToString(CultureInfo.InvariantCulture);
            kAsk.Value = _sys == null ? "—" : ask.ToString(CultureInfo.InvariantCulture);
            kAsk.KpiColor = ask > 0 ? HDToolTheme.Warn : HDToolTheme.Ok;
            if (_sys == null) lblSum.Text = "Chưa có dữ liệu. Quét CAD ở thẻ 1 bên trái.";
            else lblSum.Text = string.Format("{0} · tích {1}/{2} trục · dòng cam = cần Sếp xác nhận (tích để vẫn dựng, sửa tên ở cột Tên trục) · Shift / Ctrl chọn nhiều, phím cách tích cả vùng",
                string.Join(", ", _sys.Families.ToArray()), n, _sys.Grids.Count);
            steps.Current = _sys == null ? 0 : ask > 0 ? 2 : _builtOnce ? 4 : 3;
            btnBuild.Enabled = !_busy && _sys != null && n > 0 && extOk;
        }

        // =============================== DỰNG ===============================
        private void Build()
        {
            List<CadGridLine> list = ToBuild();
            double ext; if (list.Count == 0 || !TryExt(out ext)) return;
            ElementId typeId = cmbType.SelectedIndex >= 0 && cmbType.SelectedIndex < _gridTypes.Count ? _gridTypes[cmbType.SelectedIndex].Id : ElementId.InvalidElementId;
            bool allViews = swBubbleAll.Checked;
            Document doc = _doc;
            _busy = true; UpdateStatus();
            SetStatus("Đang dựng " + list.Count + " trục...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                int ok = 0; List<string> errs = new List<string>(); Dictionary<int, ElementId> made = new Dictionary<int, ElementId>(); List<string> renamed = new List<string>();
                try
                {
                    Autodesk.Revit.DB.View av = uiapp.ActiveUIDocument != null ? uiapp.ActiveUIDocument.ActiveView : null;
                    double z = 0; try { if (av != null && av.GenLevel != null) z = av.GenLevel.Elevation; } catch { }
                    List<Autodesk.Revit.DB.View> views = new List<Autodesk.Revit.DB.View>();
                    if (allViews)
                        views.AddRange(new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>().Where(v => !v.IsTemplate).Cast<Autodesk.Revit.DB.View>());
                    if (av != null && !views.Any(v => v.Id == av.Id)) views.Add(av);
                    HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (Transaction t = new Transaction(doc, "HDTOOL - Dựng lưới trục từ CAD"))
                    {
                        t.Start();
                        EnableGridSymbols(doc, typeId);
                        List<KeyValuePair<RGrid, CadGridLine>> created = new List<KeyValuePair<RGrid, CadGridLine>>();
                        foreach (CadGridLine g in list)
                        {
                            try
                            {
                                const double F = CadGridService.FT;
                                RGrid gr;
                                if (g.IsArc)
                                {
                                    // trục cong: kéo dài theo góc, tối đa gần trọn vòng
                                    double da = ext / Math.Max(g.ArcR, 1), a0 = g.ArcA0 - da, a1 = g.ArcA1 + da;
                                    if (a1 - a0 > 2 * Math.PI - 0.02) { double mid = (g.ArcA0 + g.ArcA1) / 2; a0 = mid - Math.PI + 0.01; a1 = mid + Math.PI - 0.01; }
                                    gr = RGrid.Create(doc, Arc.Create(new XYZ(g.ArcC.X / F, g.ArcC.Y / F, z), g.ArcR / F, a0, a1, XYZ.BasisX, XYZ.BasisY));
                                }
                                else
                                {
                                    GasP u = (g.P1 - g.P0).Unit;
                                    GasP a = g.P0 - u * ext, b = g.P1 + u * ext;
                                    gr = RGrid.Create(doc, Line.CreateBound(new XYZ(a.X / F, a.Y / F, z), new XYZ(b.X / F, b.Y / F, z)));
                                }
                                if (typeId != ElementId.InvalidElementId && gr.GetTypeId() != typeId) gr.ChangeTypeId(typeId);
                                string nm = UniqueName(g.Name, taken);
                                gr.Name = nm; taken.Add(nm);
                                if (nm != g.Name) renamed.Add(g.Name + " -> " + nm);
                                created.Add(new KeyValuePair<RGrid, CadGridLine>(gr, g));
                                made[g.Id] = gr.Id; ok++;
                            }
                            catch (Exception ex) { errs.Add(g.Name + ": " + ex.Message); }
                        }
                        doc.Regenerate();
                        foreach (KeyValuePair<RGrid, CadGridLine> kv in created)
                            foreach (Autodesk.Revit.DB.View v in views)
                            {
                                try
                                {
                                    if (kv.Value.Bubble0) kv.Key.ShowBubbleInView(DatumEnds.End0, v); else kv.Key.HideBubbleInView(DatumEnds.End0, v);
                                    if (kv.Value.Bubble1) kv.Key.ShowBubbleInView(DatumEnds.End1, v); else kv.Key.HideBubbleInView(DatumEnds.End1, v);
                                }
                                catch { }
                            }
                        t.Commit();
                    }
                    try { CadGasBuilder.WriteLog("CadGrid_build.log", string.Format("Dựng {0}/{1} trục. Đổi tên: {2}. Lỗi: {3}", ok, list.Count, string.Join(", ", renamed.ToArray()), string.Join(" | ", errs.ToArray()))); } catch { }
                }
                catch (Exception ex) { errs.Add(ex.Message); }
                BeginInvoke((MethodInvoker)(() =>
                {
                    _busy = false;
                    foreach (KeyValuePair<int, ElementId> kv in made) _built[kv.Key] = kv.Value;
                    if (ok > 0) _builtOnce = true;
                    LoadRevitGridsSafe();
                    FillRows();
                    string msg = string.Format("Đã dựng {0}/{1} trục", ok, list.Count) + (renamed.Count > 0 ? " · đổi tên: " + string.Join(", ", renamed.ToArray()) : "") + (errs.Count > 0 ? " · lỗi: " + string.Join(" | ", errs.ToArray()) : "");
                    SetStatus(msg, errs.Count > 0);
                }));
            });
        }

        private void LoadRevitGridsSafe()
        {
            HDToolModelessHost.Run(uiapp =>
            {
                try { LoadRevitGrids(); BeginInvoke((MethodInvoker)(() => FillRows())); } catch { }
            });
        }
    }

    /// <summary>Khung xem trước lưới trục: lăn chuột zoom, kéo di chuyển, bấm trục để chọn.</summary>
    public class CadGridCanvas : Control
    {
        public List<CadGridLine> Grids = new List<CadGridLine>();
        public Func<CadGridLine, bool> IsChecked;
        public CadGridLine Selected;
        public event Action<CadGridLine> GridClicked;
        private double _scale = 1, _ox, _oy;
        private bool _down, _dragged; private Point _last, _start;

        private static readonly DColor[] Pal = { DColor.FromArgb(96, 165, 250), DColor.FromArgb(52, 211, 153), DColor.FromArgb(167, 139, 250), DColor.FromArgb(244, 114, 182), DColor.FromArgb(45, 212, 191) };

        public CadGridCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = DColor.FromArgb(16, 21, 31);
        }

        public void Fit()
        {
            if (Grids.Count == 0 || Width < 20 || Height < 20) { Invalidate(); return; }
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (CadGridLine g in Grids)
                foreach (GasP p in g.Samples())
                {
                    x0 = Math.Min(x0, p.X - g.BubbleR * 2); x1 = Math.Max(x1, p.X + g.BubbleR * 2);
                    y0 = Math.Min(y0, p.Y - g.BubbleR * 2); y1 = Math.Max(y1, p.Y + g.BubbleR * 2);
                }
            _ox = (x0 + x1) / 2; _oy = (y0 + y1) / 2;
            _scale = Math.Min((Width - 40) / Math.Max(x1 - x0, 1), (Height - 64) / Math.Max(y1 - y0, 1));
            _oy -= 12 / _scale; // chừa dòng hướng dẫn dưới đáy
            Invalidate();
        }

        public void ZoomTo(CadGridLine g)
        {
            if (g == null) { Invalidate(); return; }
            PointF a = S(g.P0), b = S(g.P1);
            Rectangle vis = ClientRectangle;
            if (!vis.Contains(Point.Round(a)) && !vis.Contains(Point.Round(b))) { GasP m = g.Mid; _ox = m.X; _oy = m.Y; }
            Invalidate();
        }

        private PointF S(GasP p) { return new PointF((float)((p.X - _ox) * _scale + Width / 2.0), (float)(Height / 2.0 - (p.Y - _oy) * _scale)); }
        private GasP Wd(Point p) { return new GasP((p.X - Width / 2.0) / _scale + _ox, (Height / 2.0 - p.Y) / _scale + _oy); }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Fit(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics gr = e.Graphics; gr.SmoothingMode = SmoothingMode.AntiAlias; gr.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush bg = new SolidBrush(DColor.FromArgb(16, 21, 31))) gr.FillRectangle(bg, ClientRectangle);
            using (Brush hb = new SolidBrush(DColor.FromArgb(148, 163, 184))) gr.DrawString("Lăn chuột: zoom · kéo: di chuyển · bấm trục: chọn dòng + zoom Revit", Font, hb, 10, Height - 22);
            if (Grids.Count == 0)
            {
                using (Brush b = new SolidBrush(DColor.FromArgb(148, 163, 184)))
                    gr.DrawString("Chưa có lưới trục. Chọn CAD Link rồi bấm [Quét Lưới Trục].", Font, b, 16, 16);
                return;
            }
            float rr0 = Grids.Count > 0 ? (float)Math.Max(6, Grids[0].BubbleR * _scale) : 9;
            using (Font f = new Font("Segoe UI", Math.Max(6f, Math.Min(9f, rr0 * 0.75f)), FontStyle.Bold))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                foreach (CadGridLine g in Grids)
                {
                    bool on = IsChecked == null || IsChecked(g), sel = g == Selected;
                    DColor c = sel ? DColor.FromArgb(250, 204, 21) : g.NeedsConfirm ? DColor.FromArgb(251, 146, 60) : on ? Pal[Math.Max(0, g.Family) % Pal.Length] : DColor.FromArgb(71, 85, 105);
                    using (Pen p = new Pen(c, sel ? 3f : 1.6f))
                    {
                        if (!on) p.DashPattern = new float[] { 6, 4 };
                        else if (!sel) p.DashPattern = new float[] { 12, 3, 2, 3 };
                        if (g.IsArc) gr.DrawLines(p, g.Samples().Select(S).ToArray()); else gr.DrawLine(p, S(g.P0), S(g.P1));
                    }
                    float r = (float)Math.Max(6, g.BubbleR * _scale);
                    // bubble đặt tiếp theo hướng ra ngoài ở đầu trục (cả trục cong)
                    for (int end = 0; end < 2; end++)
                    {
                        if (end == 0 ? !g.Bubble0 : !g.Bubble1) continue;
                        GasP cc = (end == 0 ? g.P0 : g.P1) + g.OutDir(end) * (r / _scale);
                        PointF pc = S(cc);
                        using (Brush bb = new SolidBrush(DColor.FromArgb(16, 21, 31))) gr.FillEllipse(bb, pc.X - r, pc.Y - r, 2 * r, 2 * r);
                        using (Pen p = new Pen(c, sel ? 2.4f : 1.4f)) gr.DrawEllipse(p, pc.X - r, pc.Y - r, 2 * r, 2 * r);
                        using (Brush tb = new SolidBrush(DColor.White)) gr.DrawString(g.Name, f, tb, new RectangleF(pc.X - r * 1.6f, pc.Y - r, r * 3.2f, 2 * r), sf);
                    }
                }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            GasP before = Wd(e.Location);
            _scale *= e.Delta > 0 ? 1.2 : 1 / 1.2;
            GasP after = Wd(e.Location);
            _ox += before.X - after.X; _oy += before.Y - after.Y;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (!Focused) Focus(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _down = true; _dragged = false; _last = e.Location; _start = e.Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_down) return;
            if (Math.Abs(e.X - _start.X) + Math.Abs(e.Y - _start.Y) > 4) _dragged = true;
            if (_dragged)
            {
                _ox -= (e.X - _last.X) / _scale; _oy += (e.Y - _last.Y) / _scale; _last = e.Location;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool click = _down && !_dragged; _down = false;
            if (!click || Grids.Count == 0) return;
            CadGridLine best = null; double bd = 10;
            foreach (CadGridLine g in Grids)
            {
                List<GasP> sp = g.Samples(); double d = double.MaxValue;
                for (int i = 0; i + 1 < sp.Count; i++) d = Math.Min(d, DistPtSeg(e.Location, S(sp[i]), S(sp[i + 1])));
                if (d < bd) { bd = d; best = g; }
            }
            if (best != null) { Selected = best; Invalidate(); if (GridClicked != null) GridClicked(best); }
        }

        private static double DistPtSeg(Point p, PointF a, PointF b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            double x = a.X + t * dx - p.X, y = a.Y + t * dy - p.Y;
            return Math.Sqrt(x * x + y * y);
        }
    }
}
