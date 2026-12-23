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

namespace HDTool
{
    /// <summary>Cỡ Đầu Trục Theo View: chỉnh to / nhỏ vòng tròn tên trục riêng cho từng view, view khác giữ nguyên. Modeless, ESC để đóng.</summary>
    public class GridHeadForm : HDToolBaseForm
    {
        private UIDocument _uidoc;
        private Document _doc;
        private List<GridHeadView> _views = new List<GridHeadView>();
        private GridHeadView _cur; private GridHeadNative _native = new GridHeadNative();
        private bool _busy, _filling, _done, _fix;
        private TextBox txtDia, txtH, txtFind; private TrackBar bar; private HDToolSwitch swAuto;
        private WinForms.Label lblNat, lblSum, lblStatus, lblPv;
        private DataGridView grid; private GridHeadCanvas canvas; private HDToolStepBar steps;
        private HDToolButton btnGo, bAct, bPick, bAll, bNone, bOrg, bUpd;
        private static readonly string MemPath = Path.Combine(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL"), "GridHead.txt");

        public GridHeadForm(UIDocument uidoc)
        {
            _uidoc = uidoc; _doc = uidoc.Document;
            BuildUi(); LoadChoices();
        }

        public void UpdateContext(UIDocument uidoc)
        {
            if (uidoc == null || _busy) return;
            bool other = !uidoc.Document.Equals(_doc); _uidoc = uidoc; _doc = uidoc.Document;
            if (other) { _views.Clear(); _cur = null; _done = false; }
            Reload(other);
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

        private static HDToolCardPanel Card(string title, DColor dot, out TableLayoutPanel body)
        {
            HDToolCardPanel c = new HDToolCardPanel(); c.Padding = new Padding(14, 8, 14, 12);
            body = Stack();
            HDToolSectionLabel sec = new HDToolSectionLabel(); sec.Text = title; sec.DotColor = dot; sec.Height = 26; sec.Dock = DockStyle.Fill; sec.Margin = new Padding(0);
            Put(body, sec);
            c.Controls.Add(body);
            return c;
        }

        /// <summary>Xếp thẻ cột trái. Thanh cuộn dọc hiện ra giữa chừng làm hẹp khung thì xếp lại theo bề rộng mới.</summary>
        private void LayoutSide()
        {
            if (_fix || _side == null) return;
            _fix = true;
            try { for (int i = 0; i < 3; i++) { int w = _side.ClientSize.Width; LayoutCards(); _side.PerformLayout(); if (_side.ClientSize.Width == w) break; } }
            finally { _fix = false; }
        }

        private void LayoutCards()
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

        private static TextBox Num()
        {
            TextBox t = new TextBox(); t.Anchor = AnchorStyles.Left | AnchorStyles.Right; t.Margin = new Padding(0, 2, 0, 2);
            return t;
        }

        private static HDToolSwitch Sw(string text)
        {
            HDToolSwitch s = new HDToolSwitch(); s.Text = text; s.Checked = true; s.Anchor = AnchorStyles.Left | AnchorStyles.Right; s.Margin = new Padding(0, 4, 0, 2);
            return s;
        }

        private HDToolButton[] _pre; private readonly double[] _preV = { 5, 6, 7, 8, 10, 12 };

        private void BuildUi()
        {
            Text = "HDTOOL - Cỡ Đầu Trục Theo View";
            ClientSize = new Size(1280, 840); MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen; Font = HDToolTheme.Body;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 4; root.Margin = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            Controls.Add(root);
            HDToolHeader head = new HDToolHeader();
            head.IconKey = "gridhead"; head.Title = "Cỡ Đầu Trục Theo View";
            head.Subtitle = "Chỉnh to / nhỏ vòng tròn tên trục riêng cho từng view · view và sheet khác giữ nguyên";
            head.Chips = new string[] { "Không khoá Revit", "ESC đóng" }; head.Dock = DockStyle.Fill; head.Margin = new Padding(0);
            root.Controls.Add(head, 0, 0);
            steps = new HDToolStepBar(); steps.Steps = new string[] { "Chọn view", "Chỉnh cỡ", "Áp dụng" }; steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0);
            root.Controls.Add(steps, 0, 1);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 2);
            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0);
            body.Controls.Add(_side, 0, 0);

            TableLayoutPanel s1, s2, s3;
            HDToolCardPanel c1 = Card("1 · Chọn view", DColor.FromArgb(79, 70, 229), out s1);
            bAct = B("Lấy View Đang Mở", true); bPick = B("Bấm Chọn Khung View Trên Sheet", false);
            foreach (HDToolButton b in new HDToolButton[] { bAct, bPick }) { b.Height = 34; b.Anchor = AnchorStyles.Left | AnchorStyles.Right; Put(s1, b); }
            WinForms.Label h1 = Hint("Đang mở sheet thì lấy hết view trên sheet đó. Hoặc tích thẳng trong bảng."); h1.Margin = new Padding(0, 4, 0, 0); Put(s1, h1);

            HDToolCardPanel c2 = Card("2 · Cỡ đầu trục (mm trên giấy in)", DColor.FromArgb(14, 165, 233), out s2);
            Put(s2, Cap("Đường kính vòng tròn"));
            bar = new TrackBar(); bar.AutoSize = false; bar.Height = 30; bar.Minimum = 8; bar.Maximum = 40; bar.TickStyle = TickStyle.None; bar.Anchor = AnchorStyles.Left | AnchorStyles.Right; bar.Margin = new Padding(0, 2, 0, 2);
            bar.MouseWheel += (s_, e_) => { HandledMouseEventArgs m = e_ as HandledMouseEventArgs; if (m != null) m.Handled = true; };
            txtDia = Num(); txtDia.MinimumSize = new Size(64, 0); txtDia.Width = 64;
            Put(s2, Row(bar, txtDia, false));
            TableLayoutPanel pr = new TableLayoutPanel(); pr.ColumnCount = 6; pr.RowCount = 1; pr.AutoSize = true; pr.AutoSizeMode = AutoSizeMode.GrowAndShrink; pr.Anchor = AnchorStyles.Left | AnchorStyles.Right; pr.Margin = new Padding(0); pr.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _pre = new HDToolButton[6];
            for (int i = 0; i < 6; i++)
            {
                double v = _preV[i]; pr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6)); HDToolButton b = B(GridHeadCalc.Mm(v), false); b.AutoSize = false; b.Padding = new Padding(0); b.Size = new Size(40, 30); b.Anchor = AnchorStyles.Left | AnchorStyles.Right; b.Margin = new Padding(i == 0 ? 0 : 2, 2, i == 5 ? 0 : 2, 2);
                b.Click += (s_, e_) => { txtDia.Text = GridHeadCalc.Mm(v); }; pr.Controls.Add(b, i, 0); _pre[i] = b;
            }
            Put(s2, pr);
            swAuto = Sw("Chữ tự to nhỏ theo vòng tròn"); Put(s2, swAuto);
            txtH = Num(); Put(s2, Field(Cap("Cao chữ (mm)"), txtH));
            Put(s2, Hint("Tên trục dài (ví dụ Y.10) thì tool tự thu hẹp chữ cho nằm gọn trong vòng."));
            lblNat = Hint("Đầu trục gốc: đang đo..."); lblNat.ForeColor = HDToolTheme.Text2; lblNat.Margin = new Padding(0); Put(s2, lblNat);

            HDToolCardPanel c3 = Card("Tool làm thế nào", DColor.FromArgb(245, 158, 11), out s3);
            Put(s3, Hint("Revit chỉ có 1 cỡ đầu trục chung cho mỗi loại trục. Ở view được chọn, tool ẩn đầu trục gốc rồi vẽ đầu trục thay thế đúng cỡ, chỉ nằm trong view đó."));
            Put(s3, Hint("Dời trục, đổi tên trục, đổi tỷ lệ hoặc căn chỉnh Grids thì bấm Cập Nhật Lại. Muốn đổi tên trục hãy bấm vào đường trục."));
            _sideCards = new HDToolCardPanel[] { c1, c2, c3 };
            foreach (HDToolCardPanel c in _sideCards) _side.Controls.Add(c);
            _side.ClientSizeChanged += (s_, e_) => LayoutSide();

            TableLayoutPanel work = new TableLayoutPanel();
            work.Dock = DockStyle.Fill; work.ColumnCount = 1; work.RowCount = 2; work.Margin = new Padding(0); work.Padding = new Padding(2, 12, 12, 12);
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 54)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
            body.Controls.Add(work, 1, 0);
            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0, 0, 0, 12); cv.Padding = new Padding(1);
            TableLayoutPanel cvl = new TableLayoutPanel(); cvl.Dock = DockStyle.Fill; cvl.ColumnCount = 1; cvl.RowCount = 2; cvl.Margin = new Padding(0); cvl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            cvl.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); cvl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            lblPv = new WinForms.Label(); lblPv.Text = "Xem trước"; lblPv.Font = HDToolTheme.CardTitle; lblPv.AutoSize = false; lblPv.AutoEllipsis = true; lblPv.Dock = DockStyle.Fill; lblPv.TextAlign = ContentAlignment.MiddleLeft; lblPv.Margin = new Padding(13, 0, 8, 0);
            canvas = new GridHeadCanvas(); canvas.Dock = DockStyle.Fill; canvas.Margin = new Padding(0, 0, 0, 4);
            cvl.Controls.Add(lblPv, 0, 0); cvl.Controls.Add(canvas, 0, 1); cv.Controls.Add(cvl); work.Controls.Add(cv, 0, 0);

            HDToolCardPanel tb = new HDToolCardPanel(); tb.Dock = DockStyle.Fill; tb.Margin = new Padding(0); tb.Padding = new Padding(1);
            TableLayoutPanel tbl = new TableLayoutPanel(); tbl.Dock = DockStyle.Fill; tbl.ColumnCount = 1; tbl.RowCount = 3; tbl.Margin = new Padding(0);
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            TableLayoutPanel th = new TableLayoutPanel(); th.Dock = DockStyle.Fill; th.ColumnCount = 5; th.RowCount = 1; th.Margin = new Padding(0); th.Padding = new Padding(13, 0, 8, 0);
            th.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); for (int i = 0; i < 4; i++) th.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); th.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            WinForms.Label tbt = new WinForms.Label(); tbt.Text = "View trong dự án"; tbt.Font = HDToolTheme.CardTitle; tbt.AutoSize = true; tbt.Anchor = AnchorStyles.Left;
            WinForms.Label tf = new WinForms.Label(); tf.Text = "Tìm:"; tf.AutoSize = true; tf.Anchor = AnchorStyles.Left; tf.ForeColor = HDToolTheme.Text2;
            txtFind = Num(); txtFind.Width = 190; txtFind.Anchor = AnchorStyles.Left; txtFind.Margin = new Padding(2, 2, 10, 2);
            bAll = B("Tích hết", false); bNone = B("Bỏ tích", false); bAll.Anchor = bNone.Anchor = AnchorStyles.Left; bAll.Margin = new Padding(0, 2, 6, 2);
            th.Controls.Add(tbt, 0, 0); th.Controls.Add(tf, 1, 0); th.Controls.Add(txtFind, 2, 0); th.Controls.Add(bAll, 3, 0); th.Controls.Add(bNone, 4, 0);
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill; grid.BorderStyle = BorderStyle.None; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.RowTemplate.Height = 26; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize; grid.DataError += (s_, e_) => { e_.ThrowException = false; };
            DataGridViewCheckBoxColumn chk = new DataGridViewCheckBoxColumn(); chk.HeaderText = "Chọn"; chk.FillWeight = 30; chk.MinimumWidth = TextRenderer.MeasureText("Chọn", HDToolTheme.BodyBold).Width + 22;
            grid.Columns.Add(chk);
            grid.Columns.Add(Col("Sheet", 56, true)); grid.Columns.Add(Col("Tên view", 190, true)); grid.Columns.Add(Col("Tỷ lệ", 36, true)); grid.Columns.Add(Col("Cỡ hiện tại", 70, true)); grid.Columns.Add(Col("Cỡ mới", 48, true)); grid.Columns.Add(Col("Trạng thái", 170, true));
            grid.Columns[2].DefaultCellStyle.WrapMode = grid.Columns[6].DefaultCellStyle.WrapMode = DataGridViewTriState.True; grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells;
            lblSum = new WinForms.Label(); lblSum.Dock = DockStyle.Fill; lblSum.AutoSize = true; lblSum.Font = HDToolTheme.Caption; lblSum.ForeColor = HDToolTheme.Text2; lblSum.Padding = new Padding(10, 6, 8, 6); lblSum.Margin = new Padding(0);
            tb.Resize += (s_, e_) => { lblSum.MaximumSize = new Size(Math.Max(100, tb.ClientSize.Width - 4), 0); };
            tbl.Controls.Add(th, 0, 0); tbl.Controls.Add(grid, 0, 1); tbl.Controls.Add(lblSum, 0, 2); tb.Controls.Add(tbl); work.Controls.Add(tb, 0, 1);

            TableLayoutPanel foot = new TableLayoutPanel(); foot.Dock = DockStyle.Fill; foot.ColumnCount = 5; foot.RowCount = 1; foot.Margin = new Padding(0); foot.Padding = new Padding(16, 0, 16, 0); foot.BackColor = HDToolTheme.Surface;
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); for (int i = 0; i < 4; i++) foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foot.Paint += (s_, e_) => { using (Pen p = new Pen(HDToolTheme.Line)) e_.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold; lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            foot.Resize += (s_, e_) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - 660), 0); };
            HDToolButton bClose = B("Đóng (ESC)", false); bOrg = B("Trả Về Gốc", false); bUpd = B("Cập Nhật Lại", false);
            foreach (HDToolButton b in new HDToolButton[] { bClose, bOrg, bUpd }) { b.Height = 40; b.Anchor = AnchorStyles.Right; b.Margin = new Padding(0, 0, 10, 0); }
            btnGo = B("ÁP DỤNG", true); btnGo.Font = new Font("Segoe UI", 10f, FontStyle.Bold); btnGo.AutoSize = false; btnGo.Size = new Size(240, 40); btnGo.Anchor = AnchorStyles.Right; btnGo.Margin = new Padding(0);
            foot.Controls.Add(lblStatus, 0, 0); foot.Controls.Add(bClose, 1, 0); foot.Controls.Add(bOrg, 2, 0); foot.Controls.Add(bUpd, 3, 0); foot.Controls.Add(btnGo, 4, 0);
            root.Controls.Add(foot, 0, 3);

            bAct.Click += (s_, e_) => PickView(false); bPick.Click += (s_, e_) => PickView(true);
            bar.ValueChanged += (s_, e_) => { if (!_filling) txtDia.Text = GridHeadCalc.Mm(bar.Value / 2.0); };
            txtDia.TextChanged += (s_, e_) => SizeChanged_(); txtH.TextChanged += (s_, e_) => { if (!_filling) SizeChanged_(); }; swAuto.CheckedChanged += (s_, e_) => SizeChanged_();
            txtFind.TextChanged += (s_, e_) => FillRows();
            bAll.Click += (s_, e_) => { foreach (GridHeadView v in Visible_()) v.Check = true; FillRows(); }; bNone.Click += (s_, e_) => { foreach (GridHeadView v in _views) v.Check = false; FillRows(); };
            grid.CurrentCellDirtyStateChanged += (s_, e_) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (s_, e_) =>
            {
                if (_filling || e_.RowIndex < 0 || e_.ColumnIndex != 0) return;
                GridHeadView v = grid.Rows[e_.RowIndex].Tag as GridHeadView; if (v == null) return;
                v.Check = Convert.ToBoolean(grid.Rows[e_.RowIndex].Cells[0].Value); HDToolGridMulti.Defer(this, Refresh_);
            };
            grid.SelectionChanged += (s_, e_) => { if (!_filling && grid.CurrentRow != null) { _cur = grid.CurrentRow.Tag as GridHeadView ?? _cur; ShowPreview(); } };
            HDToolTheme.StrongRowSelect(grid);
            btnGo.Click += (s_, e_) => Apply(_views.Where(v => v.Check).ToList(), false, false);
            bOrg.Click += (s_, e_) => Apply(_views.Where(v => v.Check && v.Custom).ToList(), false, true);
            bUpd.Click += (s_, e_) => Apply(_views.Where(v => v.Custom).ToList(), true, false);
            bClose.Click += (s_, e_) => Close(); Shown += (s_, e_) => { LayoutSide(); if (_doc != null) Reload(true); };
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

        // =============================== LỰA CHỌN ===============================
        private void LoadChoices()
        {
            _filling = true;
            try { txtDia.Text = Mem("DIA", "7"); txtH.Text = Mem("TH", "3,1"); swAuto.Checked = Mem("AUTO", "1") != "0"; }
            finally { _filling = false; }
            SizeChanged_();
        }

        private static bool Val(string s, double min, double max, out double v)
        {
            return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= min && v <= max;
        }

        private bool Sizes(out double dia, out double h)
        {
            bool a = Val(txtDia.Text, GridHeadCalc.MinDia, GridHeadCalc.MaxDia, out dia), b = Val(txtH.Text, 1, 20, out h);
            return a && b && h < dia;
        }

        private void SizeChanged_()
        {
            if (_filling) return;
            double d, h; bool okD = Val(txtDia.Text, GridHeadCalc.MinDia, GridHeadCalc.MaxDia, out d);
            _filling = true;
            try
            {
                txtH.Enabled = !swAuto.Checked; if (okD && swAuto.Checked) txtH.Text = GridHeadCalc.Mm(GridHeadCalc.AutoText(d, _native));
                if (okD) bar.Value = Math.Max(bar.Minimum, Math.Min(bar.Maximum, (int)Math.Round(d * 2)));
                for (int i = 0; i < 6; i++) { HDToolButtonKind k = okD && Math.Abs(_preV[i] - d) < 1e-6 ? HDToolButtonKind.Primary : HDToolButtonKind.Secondary; if (_pre[i].Kind != k) { _pre[i].Kind = k; _pre[i].Invalidate(); } }
            }
            finally { _filling = false; }
            bool ok = Sizes(out d, out h);
            txtDia.BackColor = okD ? HDToolTheme.Input : HDToolTheme.ErrSoft; txtH.BackColor = ok || !okD ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            if (ok) { Remember("DIA", txtDia.Text.Trim()); Remember("TH", txtH.Text.Trim()); Remember("AUTO", swAuto.Checked ? "1" : "0"); canvas.Dia = d; canvas.TextH = h; }
            Refresh_();
        }

        // =============================== ĐỌC DỰ ÁN / CHỌN VIEW ===============================
        private void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)(() => a())); } catch { } }

        private bool Own(UIApplication app, out UIDocument u)
        {
            u = app.ActiveUIDocument;
            return u != null && _doc != null && _doc.IsValidObject && u.Document.Equals(_doc);
        }

        /// <summary>Đọc lại danh sách view, giữ dấu tích. first: đo đầu trục gốc và tích sẵn view đang mở.</summary>
        private void Reload(bool first)
        {
            _busy = true; UpdateState(); SetStatus("Đang đọc danh sách view...", false);
            HDToolModelessHost.Run(app =>
            {
                string err = null; List<ElementId> act = null; List<GridHeadView> vs = null; GridHeadNative nat = null; List<string> names = null;
                try
                {
                    UIDocument u; if (!Own(app, out u)) err = "Hãy chuyển về đúng dự án của cửa sổ này rồi mở lại công cụ.";
                    else { vs = GridHeadService.Views(_doc); names = GridHeadService.GridNames(_doc); if (first) { nat = GridHeadService.ReadNative(_doc); act = ActiveIds(u); } }
                }
                catch (Exception ex) { err = ex.Message; }
                Ui(() =>
                {
                    _busy = false; if (nat != null) SetNative(nat);
                    if (names != null) SetNames(names);
                    if (vs != null) SetViews(vs);
                    if (act != null) TickOnly(act, false); else FillRows();
                    if (err != null) SetStatus(err, true); else SetStatus(_views.Count == 0 ? "Dự án không có mặt bằng, mặt cắt nào." : "Chọn view, chỉnh cỡ rồi bấm Áp Dụng.", _views.Count == 0);
                });
            });
        }

        private void SetNative(GridHeadNative n)
        {
            _native = n; canvas.Native = n;
            lblNat.Text = n.Dia > 0 ? "Đầu trục gốc: vòng D" + GridHeadCalc.Mm(n.Dia) + " mm" + (n.Text > 0 ? ", chữ " + GridHeadCalc.Mm(n.Text) + " mm" : "") + "." : "Đầu trục gốc không phải vòng tròn hoặc không đo được cỡ.";
            SizeChanged_(); LayoutSide();
        }

        private void SetNames(List<string> all)
        {
            List<string> num = all.Where(s => s.Length > 0 && (char.IsDigit(s[0]) || s[0] == 'X' || s[0] == 'x')).ToList();
            Comparison<string> c = (a, b) => a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
            List<string> oth = all.Except(num).ToList(); num.Sort(c); oth.Sort(c); canvas.NamesX = num; canvas.NamesY = oth;
        }

        private void SetViews(List<GridHeadView> vs)
        {
            Dictionary<string, GridHeadView> old = new Dictionary<string, GridHeadView>(); foreach (GridHeadView v in _views) old[v.Uid] = v;
            foreach (GridHeadView v in vs) { GridHeadView o; if (old.TryGetValue(v.Uid, out o)) { v.Check = o.Check; v.Result = o.Result; v.ResultOk = o.ResultOk; } }
            string cur = _cur != null ? _cur.Uid : null; _views = vs; _cur = vs.FirstOrDefault(v => v.Uid == cur);
        }

        private List<ElementId> ActiveIds(UIDocument u)
        {
            List<ElementId> r = new List<ElementId>(); ViewSheet s = u.ActiveView as ViewSheet;
            if (s != null) { foreach (ElementId i in s.GetAllPlacedViews()) if (GridHeadService.IsGridView(_doc.GetElement(i) as Autodesk.Revit.DB.View)) r.Add(i); }
            else if (GridHeadService.IsGridView(u.ActiveView)) r.Add(u.ActiveView.Id);
            return r;
        }

        private void TickOnly(List<ElementId> ids, bool say)
        {
            if (txtFind.Text.Length > 0) { _filling = true; txtFind.Text = ""; _filling = false; }
            foreach (GridHeadView v in _views) v.Check = ids.Contains(v.Id);
            _cur = _views.FirstOrDefault(v => v.Check) ?? _cur; FillRows();
            foreach (DataGridViewRow r in grid.Rows) if (r.Tag == _cur && _cur != null) { _filling = true; try { grid.CurrentCell = r.Cells[2]; } catch { } _filling = false; break; }
            if (say) SetStatus("Đã chọn " + _views.Count(v => v.Check) + " view.", false);
        }

        private class PortFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) { return e is Viewport; }
            public bool AllowReference(Reference r, XYZ p) { return false; }
        }

        private void PickView(bool pick)
        {
            if (_busy) return;
            _busy = true; UpdateState(); SetStatus(pick ? "Bấm vào 1 khung view trên sheet trong Revit (ESC để hủy)..." : "Đang lấy view...", false);
            HDToolModelessHost.Run(app =>
            {
                string err = null; List<ElementId> ids = new List<ElementId>(); List<GridHeadView> vs = null;
                try
                {
                    UIDocument u;
                    if (!Own(app, out u)) err = "Hãy chuyển về đúng dự án của cửa sổ này rồi bấm lại.";
                    else if (!pick) { ids = ActiveIds(u); if (ids.Count == 0) err = "View đang mở không phải mặt bằng, mặt cắt, mặt đứng hoặc sheet có các view đó."; }
                    else if (!(u.ActiveView is ViewSheet)) err = "Hãy mở 1 sheet trong Revit rồi bấm lại.";
                    else
                    {
                        Viewport p = _doc.GetElement(u.Selection.PickObject(ObjectType.Element, new PortFilter(), "HDTOOL: bấm vào khung view cần chỉnh cỡ đầu trục")) as Viewport;
                        if (p != null && GridHeadService.IsGridView(_doc.GetElement(p.ViewId) as Autodesk.Revit.DB.View)) ids.Add(p.ViewId); else err = "Khung này không phải mặt bằng, mặt cắt hay mặt đứng.";
                    }
                    if (err == null) vs = GridHeadService.Views(_doc);
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { err = "Đã hủy chọn."; }
                catch (Exception ex) { err = ex.Message; }
                Ui(() => { _busy = false; if (vs != null) SetViews(vs); if (err != null) { UpdateState(); SetStatus(err, true); } else TickOnly(ids, true); Activate(); });
            });
        }

        // =============================== BẢNG ===============================
        private IEnumerable<GridHeadView> Visible_()
        {
            string f = txtFind.Text.Trim(); if (f.Length == 0) return _views;
            return _views.Where(v => (v.Sheet + " " + v.Name).IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        private void FillRows()
        {
            if (grid == null || _filling) return;
            _filling = true;
            try
            {
                int top = grid.FirstDisplayedScrollingRowIndex; grid.Rows.Clear();
                foreach (GridHeadView v in Visible_())
                {
                    int i = grid.Rows.Add(v.Check, v.Sheet.Length > 0 ? v.Sheet : "Chưa lên", v.Name, "1:" + v.Scale, "", "", ""); grid.Rows[i].Tag = v;
                }
                if (top > 0 && top < grid.Rows.Count) grid.FirstDisplayedScrollingRowIndex = top;
                if (_cur == null) _cur = _views.FirstOrDefault();
            }
            finally { _filling = false; }
            Refresh_();
        }

        /// <summary>Cập nhật chữ trong bảng tại chỗ, không dựng lại dòng (giữ vùng chọn).</summary>
        private void Refresh_()
        {
            double d, h; bool ok = Sizes(out d, out h);
            _filling = true;
            try
            {
                foreach (DataGridViewRow r in grid.Rows)
                {
                    GridHeadView v = r.Tag as GridHeadView; if (v == null) continue;
                    if (Convert.ToBoolean(r.Cells[0].Value) != v.Check) r.Cells[0].Value = v.Check;
                    r.Cells[4].Value = v.Custom ? "D" + GridHeadCalc.Mm(v.Dia) + " mm" : _native.Dia > 0 ? "Gốc (D" + GridHeadCalc.Mm(_native.Dia) + ")" : "Gốc";
                    r.Cells[5].Value = v.Check && ok ? "D" + GridHeadCalc.Mm(d) + " mm" : "-";
                    r.Cells[6].Value = v.Result.Length > 0 ? v.Result : v.Custom ? "Cỡ riêng" : "Theo gốc";
                    r.Cells[6].Style.ForeColor = v.Result.Length > 0 && !v.ResultOk ? HDToolTheme.Err : v.Custom ? HDToolTheme.Accent : HDToolTheme.Ok;
                }
            }
            finally { _filling = false; }
            ShowPreview(); UpdateState();
        }

        private void ShowPreview()
        {
            canvas.Cur = _cur; canvas.Others = _views.Where(v => v != _cur && v.Sheet.Length > 0).Concat(_views.Where(v => v != _cur && v.Sheet.Length == 0)).Take(2).ToList(); canvas.Invalidate();
            lblPv.Text = _cur == null ? "Xem trước" : (_cur.Sheet.Length > 0 ? _cur.Sheet + " · " : "") + _cur.Name + "  (vòng D" + GridHeadCalc.Mm(canvas.Dia) + " mm, chữ " + GridHeadCalc.Mm(canvas.TextH) + " mm)";
        }

        // =============================== TRẠNG THÁI / ÁP DỤNG ===============================
        private void SetStatus(string s, bool warn)
        {
            lblStatus.Text = "● " + s; lblStatus.ForeColor = warn ? HDToolTheme.Err : HDToolTheme.Ok; lblStatus.BackColor = warn ? HDToolTheme.ErrSoft : HDToolTheme.OkSoft;
        }

        private void UpdateState()
        {
            double d, h; bool ok = Sizes(out d, out h); int n = _views.Count(v => v.Check), c = _views.Count(v => v.Custom);
            btnGo.Text = n > 0 ? "ÁP DỤNG CHO " + n + " VIEW" : "ÁP DỤNG"; btnGo.Enabled = !_busy && ok && n > 0;
            bOrg.Enabled = !_busy && _views.Any(v => v.Check && v.Custom); bUpd.Enabled = !_busy && c > 0; bAct.Enabled = bPick.Enabled = !_busy;
            steps.Current = n == 0 ? 0 : _done ? 3 : 1;
            lblSum.Text = !ok ? "Đường kính phải từ 3 đến 30 mm, chữ phải nhỏ hơn vòng tròn." : _views.Count + " view · tích " + n + " · " + c + " view đang có cỡ riêng · cỡ tính theo mm trên giấy in, view 1:50 hay 1:100 in ra đều bằng nhau";
        }

        private void Apply(List<GridHeadView> list, bool update, bool restore)
        {
            double d, h; if (_busy || list.Count == 0) return; if (!Sizes(out d, out h) && !update && !restore) return;
            _busy = true; UpdateState(); SetStatus("Đang vẽ đầu trục cho " + list.Count + " view...", false); string font = _native.Font;
            foreach (GridHeadView v in _views) v.Result = "";
            HDToolModelessHost.Run(app =>
            {
                string err = null; List<GridHeadView> vs = null;
                try
                {
                    UIDocument u; if (!Own(app, out u)) err = "Hãy chuyển về đúng dự án của cửa sổ này rồi bấm lại.";
                    else { GridHeadService.Run(_doc, list, d, h, font, update, restore); u.RefreshActiveView(); }
                }
                catch (Exception ex) { err = ex.Message; foreach (GridHeadView v in list) v.Result = ""; }
                try { if (_doc.IsValidObject) vs = GridHeadService.Views(_doc); } catch { }
                Ui(() =>
                {
                    _busy = false; int bad = list.Count(v => v.Result.Length > 0 && !v.ResultOk), good = list.Count - bad; _done = err == null && good > 0 && !restore;
                    if (vs != null) SetViews(vs); FillRows();
                    if (err != null) SetStatus(err, true);
                    else SetStatus((restore ? "Đã trả đầu trục gốc " : update ? "Đã cập nhật " : "Đã đổi cỡ ") + good + " view" + (bad > 0 ? ", " + bad + " view chưa làm được, xem cột Trạng thái." : "."), bad > 0);
                });
            });
        }
    }
}
