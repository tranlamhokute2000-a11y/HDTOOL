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
    /// <summary>
    /// Mở Lỗ Tường / Dầm: quét ống gió / ống nước / máng cáp, tự tìm chỗ xuyên tường, dầm (file đang mở + file link),
    /// nhập độ hở mỗi bên rồi cắt lỗ hoặc đặt khối lỗ chờ. Modeless, ESC để đóng.
    /// </summary>
    public class MepOpeningForm : HDToolBaseForm
    {
        private UIDocument _uidoc;
        private Document _doc;
        private List<ElementId> _ids = new List<ElementId>();
        private List<OpeningRun> _runs = new List<OpeningRun>();
        private List<OpeningHit> _hits = new List<OpeningHit>();
        private List<OpeningSource> _srcs = new List<OpeningSource>();
        private readonly Dictionary<string, bool> _srcOn = new Dictionary<string, bool>();
        private bool _busy, _filling, _done;

        private TextBox txtOx, txtOy, txtOr;
        private HDToolSwitch swIns, swWall, swBeam;
        private ComboBox cmbLink;
        private TableLayoutPanel pnlSrc;
        private WinForms.Label lblScan, lblEx, lblLink, lblSum, lblStatus, lblPv;
        private DataGridView grid;
        private MepOpeningCanvas canvas;
        private HDToolButton btnBuild, bPick, bView, bAll, bNone;
        private HDToolStepBar steps;

        private static readonly string MemPath = Path.Combine(Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL"), "MepOpening.txt");

        public MepOpeningForm(UIDocument uidoc)
        {
            _uidoc = uidoc; _doc = uidoc.Document;
            BuildUi();
            LoadChoices();
            _srcs = MepOpeningService.Sources(_doc); FillSources();
            FillRows();
        }

        public void UpdateContext(UIDocument uidoc)
        {
            if (uidoc == null || uidoc.Document.Equals(_doc)) return;
            _uidoc = uidoc; _doc = uidoc.Document; _ids.Clear(); _runs.Clear(); _hits.Clear(); _done = false;
            _srcs = MepOpeningService.Sources(_doc); FillSources(); lblScan.Text = "Chưa quét ống."; FillRows();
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

        private void BuildUi()
        {
            Text = "HDTOOL - Mở Lỗ Tường / Dầm";
            ClientSize = new Size(1320, 880); MinimumSize = new Size(1120, 720);
            StartPosition = FormStartPosition.CenterScreen; Font = HDToolTheme.Body;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 4; root.Margin = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            Controls.Add(root);

            HDToolHeader head = new HDToolHeader();
            head.IconKey = "mepopening"; head.Title = "Mở Lỗ Tường / Dầm";
            head.Subtitle = "Quét ống, nhập độ hở · tự tìm chỗ xuyên tường / dầm, kể cả trong file link";
            head.Chips = new string[] { "Không khoá Revit", "ESC đóng" }; head.Dock = DockStyle.Fill; head.Margin = new Padding(0);
            root.Controls.Add(head, 0, 0);
            steps = new HDToolStepBar(); steps.Steps = new string[] { "Quét ống", "Kiểm tra lỗ", "Tạo lỗ" }; steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0);
            root.Controls.Add(steps, 0, 1);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 2);

            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0);
            body.Controls.Add(_side, 0, 0);

            TableLayoutPanel s1, s2, s3, s4;
            HDToolCardPanel c1 = Card("1 · Quét ống", DColor.FromArgb(79, 70, 229), out s1);
            bPick = B("Quét Chọn", true); bView = B("Lấy Cả View", false); bPick.Height = bView.Height = 34;
            Put(s1, Row(bPick, bView, true));
            lblScan = Hint("Chưa quét ống. Chọn sẵn ống rồi bấm Quét Chọn cũng được."); lblScan.ForeColor = HDToolTheme.Text2; lblScan.Margin = new Padding(0, 6, 0, 0);
            Put(s1, lblScan);

            HDToolCardPanel c2 = Card("2 · Độ hở mỗi bên (mm)", DColor.FromArgb(14, 165, 233), out s2);
            txtOx = Num(); txtOy = Num(); txtOr = Num();
            Put(s2, Row(Field(Cap("Chữ nhật: ngang"), txtOx), Field(Cap("Chữ nhật: cao"), txtOy), true));
            Put(s2, Field(Cap("Ống tròn: hở quanh ống"), txtOr));
            swIns = Sw("Cộng cả lớp bảo ôn"); Put(s2, swIns);
            lblEx = Hint("—"); Put(s2, lblEx);

            HDToolCardPanel c3 = Card("3 · Tìm cấu kiện", DColor.FromArgb(20, 184, 166), out s3);
            swWall = Sw("Tường"); swBeam = Sw("Dầm"); Put(s3, Row(swWall, swBeam, true));
            Put(s3, Cap("Nằm trong file"));
            pnlSrc = Stack(); pnlSrc.AutoSize = true; pnlSrc.AutoSizeMode = AutoSizeMode.GrowAndShrink; pnlSrc.Dock = DockStyle.None; pnlSrc.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Put(s3, pnlSrc);

            HDToolCardPanel c4 = Card("4 · Cấu kiện trong file link", DColor.FromArgb(245, 158, 11), out s4);
            cmbLink = Combo(); cmbLink.Items.AddRange(new object[] { "Đặt khối lỗ chờ (giữ nguyên link)", "Cắt lỗ vào file link" });
            Put(s4, cmbLink);
            lblLink = Hint("—"); lblLink.Margin = new Padding(0, 4, 0, 0); Put(s4, lblLink);

            _sideCards = new HDToolCardPanel[] { c1, c2, c3, c4 };
            foreach (HDToolCardPanel c in _sideCards) _side.Controls.Add(c);
            _side.Resize += (s_, e_) => LayoutSide();

            TableLayoutPanel work = new TableLayoutPanel();
            work.Dock = DockStyle.Fill; work.ColumnCount = 1; work.RowCount = 2; work.Margin = new Padding(0); work.Padding = new Padding(2, 12, 12, 12);
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 42)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            body.Controls.Add(work, 1, 0);

            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0, 0, 0, 12); cv.Padding = new Padding(1);
            TableLayoutPanel cvl = new TableLayoutPanel(); cvl.Dock = DockStyle.Fill; cvl.ColumnCount = 1; cvl.RowCount = 2; cvl.Margin = new Padding(0);
            cvl.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); cvl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            lblPv = new WinForms.Label(); lblPv.Text = "Xem trước lỗ"; lblPv.Font = HDToolTheme.CardTitle; lblPv.AutoSize = true; lblPv.Anchor = AnchorStyles.Left; lblPv.Margin = new Padding(13, 0, 0, 0);
            canvas = new MepOpeningCanvas(); canvas.Dock = DockStyle.Fill; canvas.Margin = new Padding(0);
            cvl.Controls.Add(lblPv, 0, 0); cvl.Controls.Add(canvas, 0, 1); cv.Controls.Add(cvl); work.Controls.Add(cv, 0, 0);

            HDToolCardPanel tb = new HDToolCardPanel(); tb.Dock = DockStyle.Fill; tb.Margin = new Padding(0); tb.Padding = new Padding(1);
            TableLayoutPanel tbl = new TableLayoutPanel(); tbl.Dock = DockStyle.Fill; tbl.ColumnCount = 1; tbl.RowCount = 3; tbl.Margin = new Padding(0);
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            TableLayoutPanel th = new TableLayoutPanel(); th.Dock = DockStyle.Fill; th.ColumnCount = 3; th.RowCount = 1; th.Margin = new Padding(0); th.Padding = new Padding(13, 0, 8, 0);
            th.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); th.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); th.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); th.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            WinForms.Label tbt = new WinForms.Label(); tbt.Text = "Chỗ xuyên tìm được (bấm dòng: zoom Revit)"; tbt.Font = HDToolTheme.CardTitle; tbt.AutoSize = true; tbt.Anchor = AnchorStyles.Left;
            bAll = B("Tích hết", false); bNone = B("Bỏ tích", false); bAll.Anchor = bNone.Anchor = AnchorStyles.Left; bAll.Margin = new Padding(0, 2, 6, 2);
            th.Controls.Add(tbt, 0, 0); th.Controls.Add(bAll, 1, 0); th.Controls.Add(bNone, 2, 0);
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill; grid.BorderStyle = BorderStyle.None; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.RowTemplate.Height = 26; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.DataError += (s_, e_) => { e_.ThrowException = false; };
            DataGridViewCheckBoxColumn chk = new DataGridViewCheckBoxColumn(); chk.HeaderText = "Tạo"; chk.FillWeight = 34; chk.MinimumWidth = TextRenderer.MeasureText("Tạo", HDToolTheme.BodyBold).Width + 22;
            grid.Columns.Add(chk);
            grid.Columns.Add(Col("Ống", 62, true)); grid.Columns.Add(Col("Size ống", 88, true)); grid.Columns.Add(Col("Cấu kiện", 92, true)); grid.Columns.Add(Col("Nằm ở", 104, true));
            grid.Columns.Add(Col("Hở ngang", 40, false)); grid.Columns.Add(Col("Hở cao", 40, false)); grid.Columns.Add(Col("Size lỗ", 66, true)); grid.Columns.Add(Col("Đáy lỗ", 48, true)); grid.Columns.Add(Col("Trạng thái", 170, true));
            grid.Columns[9].DefaultCellStyle.WrapMode = DataGridViewTriState.True; grid.Columns[4].DefaultCellStyle.WrapMode = DataGridViewTriState.True; grid.Columns[3].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            lblSum = new WinForms.Label(); lblSum.Dock = DockStyle.Fill; lblSum.AutoSize = true; lblSum.Font = HDToolTheme.Caption; lblSum.ForeColor = HDToolTheme.Text2; lblSum.Padding = new Padding(10, 6, 8, 6); lblSum.Margin = new Padding(0);
            tb.Resize += (s_, e_) => { lblSum.MaximumSize = new Size(Math.Max(100, tb.ClientSize.Width - 4), 0); };
            tbl.Controls.Add(th, 0, 0); tbl.Controls.Add(grid, 0, 1); tbl.Controls.Add(lblSum, 0, 2); tb.Controls.Add(tbl); work.Controls.Add(tb, 0, 1);

            TableLayoutPanel foot = new TableLayoutPanel(); foot.Dock = DockStyle.Fill; foot.ColumnCount = 3; foot.RowCount = 1; foot.Margin = new Padding(0); foot.Padding = new Padding(16, 0, 16, 0); foot.BackColor = HDToolTheme.Surface;
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foot.Paint += (s_, e_) => { using (Pen p = new Pen(HDToolTheme.Line)) e_.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold; lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            foot.Resize += (s_, e_) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - 440), 0); };
            HDToolButton bClose = B("Đóng (ESC)", false); bClose.Height = 40; bClose.Anchor = AnchorStyles.Right; bClose.Margin = new Padding(0, 0, 10, 0);
            btnBuild = B("TẠO LỖ", true); btnBuild.Font = new Font("Segoe UI", 10f, FontStyle.Bold); btnBuild.AutoSize = false; btnBuild.Size = new Size(200, 40); btnBuild.Anchor = AnchorStyles.Right; btnBuild.Margin = new Padding(0);
            foot.Controls.Add(lblStatus, 0, 0); foot.Controls.Add(bClose, 1, 0); foot.Controls.Add(btnBuild, 2, 0);
            root.Controls.Add(foot, 0, 3);

            bPick.Click += (s_, e_) => Scan(true); bView.Click += (s_, e_) => Scan(false);
            txtOx.TextChanged += (s_, e_) => OffsetChanged("OX", txtOx, false, false); txtOy.TextChanged += (s_, e_) => OffsetChanged("OY", txtOy, false, true); txtOr.TextChanged += (s_, e_) => OffsetChanged("OR", txtOr, true, false);
            swIns.CheckedChanged += (s_, e_) => Choice("INS", swIns); swWall.CheckedChanged += (s_, e_) => Choice("WALL", swWall); swBeam.CheckedChanged += (s_, e_) => Choice("BEAM", swBeam);
            cmbLink.SelectedIndexChanged += (s_, e_) => { if (!_filling) { Remember("LINK", cmbLink.SelectedIndex.ToString(CultureInfo.InvariantCulture)); FillRows(); } };
            bAll.Click += (s_, e_) => TickAll(true); bNone.Click += (s_, e_) => TickAll(false);
            grid.CurrentCellDirtyStateChanged += (s_, e_) => { if (grid.IsCurrentCellDirty && grid.CurrentCell.ColumnIndex == 0) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += Grid_CellValueChanged;
            grid.CellMouseDown += (s_, e_) => { if (e_.RowIndex >= 0 && e_.ColumnIndex != 0) FocusRow(e_.RowIndex, e_.ColumnIndex != 5 && e_.ColumnIndex != 6); };
            grid.SelectionChanged += (s_, e_) => { if (!_filling && grid.ContainsFocus && grid.CurrentRow != null) FocusRow(grid.CurrentRow.Index, false); };
            HDToolTheme.StrongRowSelect(grid);
            btnBuild.Click += (s_, e_) => Build(); bClose.Click += (s_, e_) => Close(); Shown += (s_, e_) => LayoutSide();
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
            try
            {
                txtOx.Text = Mem("OX", "50"); txtOy.Text = Mem("OY", "50"); txtOr.Text = Mem("OR", "25");
                swIns.Checked = Mem("INS", "1") != "0"; swWall.Checked = Mem("WALL", "1") != "0"; swBeam.Checked = Mem("BEAM", "1") != "0";
                cmbLink.SelectedIndex = Mem("LINK", "0") == "1" ? 1 : 0;
            }
            finally { _filling = false; }
        }

        private static bool Val(string s, out double v)
        {
            return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0 && v <= 2000;
        }

        private void OffsetChanged(string key, TextBox t, bool round, bool high)
        {
            double v; bool ok = Val(t.Text, out v);
            t.BackColor = ok ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            if (_filling) return;
            if (ok)
            {
                Remember(key, t.Text.Trim());
                foreach (OpeningHit h in _hits) if (h.Run.Round == round) { if (high) h.OyOv = null; else h.OxOv = null; }   // số chung đổi thì bỏ số sửa riêng
            }
            FillRows();
        }

        private void Choice(string key, HDToolSwitch s) { if (_filling) return; Remember(key, s.Checked ? "1" : "0"); FillRows(); }

        private bool Config(out OpeningConfig c)
        {
            c = new OpeningConfig(); c.Insulation = swIns.Checked; c.CutLink = cmbLink.SelectedIndex == 1;
            double a, b, d; bool ok = true;
            if (Val(txtOx.Text, out a)) c.Ox = a; else ok = false;
            if (Val(txtOy.Text, out b)) c.Oy = b; else ok = false;
            if (Val(txtOr.Text, out d)) c.Or = d; else ok = false;
            return ok;
        }

        private string _srcSig = null;

        private void FillSources()
        {
            string sig = string.Join("|", _srcs.Select(s => s.Name).ToArray());
            if (sig == _srcSig) return;
            _srcSig = sig;
            foreach (Control c in pnlSrc.Controls.Cast<Control>().ToList()) { pnlSrc.Controls.Remove(c); c.Dispose(); }
            pnlSrc.RowStyles.Clear(); pnlSrc.RowCount = 0; _srcOn.Clear();
            HashSet<string> off = new HashSet<string>(Mem("SRCOFF", "").Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
            foreach (OpeningSource s in _srcs)
            {
                string n = s.Name; _srcOn[n] = !off.Contains(n);
                HDToolSwitch w = Sw(s.IsLink ? "Link: " + n : n); w.Checked = _srcOn[n];
                w.CheckedChanged += (s_, e_) =>
                {
                    _srcOn[n] = w.Checked;
                    HashSet<string> o = new HashSet<string>(Mem("SRCOFF", "").Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
                    if (w.Checked) o.Remove(n); else o.Add(n);
                    Remember("SRCOFF", string.Join("|", o.ToArray())); FillRows();
                };
                Put(pnlSrc, w);
            }
            LayoutSide();
        }

        // =============================== QUÉT ===============================
        private class RunFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) { return MepOpeningService.IsRun(e); }
            public bool AllowReference(Reference r, XYZ p) { return false; }
        }

        private void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)(() => a())); } catch { } }

        private bool Own(UIApplication app, out UIDocument u)
        {
            u = app.ActiveUIDocument;
            return u != null && _doc != null && _doc.IsValidObject && u.Document.Equals(_doc);
        }

        private static double LevelZ(Autodesk.Revit.DB.View v, out string name)
        {
            name = "cao độ 0 của dự án"; Level l = null;
            try { l = v != null ? v.GenLevel : null; } catch { }
            if (l == null) return 0;
            name = l.Name; return l.ProjectElevation * MepOpeningService.F;
        }

        private string _lvName = "";

        private void Scan(bool pick)
        {
            if (_busy) return;
            _busy = true; UpdateState();
            SetStatus(pick ? "Quét khung hoặc bấm chọn ống trên Revit, xong bấm Finish ở góc trái phía trên..." : "Đang tìm ống trong view...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                string err = null; List<ElementId> ids = null;
                try
                {
                    UIDocument u;
                    if (!Own(uiapp, out u)) err = "Hãy chuyển về đúng dự án của cửa sổ này rồi bấm lại.";
                    else if (pick)
                    {
                        ids = u.Selection.GetElementIds().Where(i => MepOpeningService.IsRun(_doc.GetElement(i))).ToList();
                        if (ids.Count == 0 || _pickedOnce)   // lần sau luôn cho quét lại, không dùng ống tool đang tô sáng
                            ids = u.Selection.PickObjects(ObjectType.Element, new RunFilter(), "HDTOOL: quét chọn ống gió, ống nước, máng cáp rồi bấm Finish").Select(r => r.ElementId).ToList();
                    }
                    else
                        ids = new FilteredElementCollector(_doc, u.ActiveView.Id).WhereElementIsNotElementType().WherePasses(new ElementMulticategoryFilter(new List<BuiltInCategory> { BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_CableTray })).Where(MepOpeningService.IsRun).Select(e => e.Id).ToList();
                    if (err == null && ids.Count == 0) err = "Không có ống gió, ống nước, máng cáp nào được chọn.";
                    if (err == null) { _ids = ids; _done = false; _pickedOnce = true; FindNow(u, null); }
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { err = "Đã hủy quét."; }
                catch (Exception ex) { err = ex.Message; }
                Ui(() =>
                {
                    _busy = false; FillSources(); FillRows();
                    if (err != null) SetStatus(err, true);
                    else SetStatus(_hits.Count > 0 ? "Tìm thấy " + _hits.Count + " chỗ xuyên. Kiểm tra bảng rồi bấm Tạo Lỗ." : "Các ống đã quét không xuyên qua tường / dầm nào.", _hits.Count == 0);
                    Activate();
                });
            });
        }

        private bool _pickedOnce;

        /// <summary>Tìm lại giao cắt với các ống đang chọn (trong Revit API context). keep: giữ kết quả / số sửa riêng của lần trước.</summary>
        private void FindNow(UIDocument u, List<OpeningHit> keep)
        {
            List<string> log = new List<string>();
            _srcs = MepOpeningService.Sources(_doc);
            _runs = MepOpeningService.ReadRuns(_doc, _ids);
            double z = LevelZ(u.ActiveView, out _lvName);
            _hits = MepOpeningService.Find(_doc, _runs, _srcs, z, log);
            if (keep != null)
                foreach (OpeningHit h in _hits)
                {
                    OpeningHit o = keep.FirstOrDefault(x => x.BoxKey == h.BoxKey); if (o == null) continue;
                    h.OxOv = o.OxOv; h.OyOv = o.OyOv; h.Check = o.Check; h.Result = o.Result; h.ResultOk = o.ResultOk;
                }
            if (log.Count > 0) CadGasBuilder.WriteLog("MepOpening_scan.log", string.Join("\r\n", log.ToArray()));
        }

        // =============================== BẢNG ===============================
        private IEnumerable<OpeningHit> Visible_()
        {
            return _hits.Where(h => { bool on; return (h.Beam ? swBeam.Checked : swWall.Checked) && (!_srcOn.TryGetValue(h.Src.Name, out on) || on); });
        }

        private static bool Same(OpeningHit h, OpeningSize s) { return OpeningCalc.SameAsOld(h, s); }

        private bool IsChecked(OpeningHit h, OpeningSize s)
        {
            if (h.Block.Length > 0) return false;
            if (h.Check.HasValue) return h.Check.Value;
            return OpeningCalc.Warn(h, s).Length == 0 && !Same(h, s);
        }

        private void FillRows()
        {
            if (grid == null || cmbLink == null) return;
            OpeningConfig cfg; bool ok = Config(out cfg);
            List<OpeningHit> list = Visible_().ToList(); OpeningCalc.MarkOverlaps(list, cfg);
            OpeningHit cur = canvas.Hit;
            _filling = true;
            try
            {
                int top = grid.FirstDisplayedScrollingRowIndex;
                grid.Rows.Clear();
                foreach (OpeningHit h in list)
                {
                    OpeningSize s = OpeningCalc.Size(h, cfg); string w = OpeningCalc.Warn(h, s); bool blk = h.Block.Length > 0, same = Same(h, s);
                    bool bad = h.Result.Length > 0 && !h.ResultOk, good = !bad && same;
                    string st = bad ? h.Result : good ? (h.Result.Length > 0 ? h.Result : "Đã có lỗ đúng size") : w.Length > 0 ? w : h.HasOld ? "Cập nhật lỗ cũ" : !h.Src.IsLink ? "Cắt trực tiếp" : cfg.CutLink ? "Sẽ cắt vào file link" : "Đặt khối lỗ chờ";
                    int i = grid.Rows.Add(IsChecked(h, s), h.Run.Kind, h.Run.SizeText, h.HostName, h.Src.Name, blk ? "-" : OpeningSize.R(s.Ox), blk || s.Round ? "-" : OpeningSize.R(s.Oy),
                        blk ? "-" : s.Text, blk ? "-" : MepOpeningBuilder.Signed(h.C[2] - h.LevelZ - s.H / 2), st);
                    DataGridViewRow r = grid.Rows[i]; r.Tag = h;
                    r.Cells[0].ReadOnly = blk; r.Cells[5].ReadOnly = blk; r.Cells[6].ReadOnly = blk || s.Round;
                    r.Cells[3].ToolTipText = h.HostType + " · Id " + h.HostIdText;
                    r.Cells[9].Style.ForeColor = bad ? HDToolTheme.Err : good ? HDToolTheme.Ok : w.Length > 0 ? HDToolTheme.Warn : HDToolTheme.Accent;
                    if (w.Length > 0 && !good && !bad) r.Cells[9].Style.BackColor = HDToolTheme.WarnSoft;
                }
                if (top > 0 && top < grid.Rows.Count) grid.FirstDisplayedScrollingRowIndex = top;
                if (cur == null || !list.Contains(cur)) cur = list.FirstOrDefault(x => x.Block.Length == 0) ?? list.FirstOrDefault();
            }
            finally { _filling = false; }
            ShowHit(cur, cfg);
            lblEx.Text = ok ? string.Format("Ví dụ chưa tính bảo ôn: ống 500x300 ra lỗ {0}x{1}, ống D114 ra lỗ D{2}.", OpeningSize.R(500 + 2 * cfg.Ox), OpeningSize.R(300 + 2 * cfg.Oy), OpeningSize.R(114 + 2 * cfg.Or)) : "Độ hở phải là số từ 0 đến 2000 mm.";
            lblLink.Text = cfg.CutLink ? "File link sẽ bị sửa: tool sao lưu, mở file link, cắt lỗ, lưu rồi nạp lại. File workshared / cloud / khác đời Revit tự chuyển sang khối lỗ chờ."
                : "Khối lỗ nằm trong file đang vẽ, ghi size, cao độ đáy, tên file link ở Comments để gửi bên kiến trúc / kết cấu.";
            lblLink.ForeColor = cfg.CutLink ? HDToolTheme.Warn : HDToolTheme.Text3;
            if (_runs.Count > 0) lblScan.Text = string.Format("Đã lấy {0} ống: {1} ống gió, {2} ống nước, {3} máng cáp.", _runs.Count, _runs.Count(r => r.Kind == "Ống gió"), _runs.Count(r => r.Kind == "Ống nước"), _runs.Count(r => r.Kind == "Máng cáp"));
            LayoutSide(); UpdateState();
        }

        private void ShowHit(OpeningHit h, OpeningConfig cfg)
        {
            canvas.Hit = h; canvas.Cfg = cfg; canvas.Invalidate();
            lblPv.Text = h == null ? "Xem trước lỗ" : h.Run.Kind + " " + h.Run.SizeText + " xuyên " + h.HostName;
        }

        private void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0) return;
            DataGridViewRow r = grid.Rows[e.RowIndex]; OpeningHit h = r.Tag as OpeningHit; if (h == null) return;
            if (e.ColumnIndex == 0) { if (h.Block.Length == 0) h.Check = Convert.ToBoolean(r.Cells[0].Value); UpdateState(); }
            else if (e.ColumnIndex == 5 || e.ColumnIndex == 6)
            {
                double v;
                if (Val(Convert.ToString(r.Cells[e.ColumnIndex].Value), out v))
                {
                    List<OpeningHit> to = new List<OpeningHit>(); to.Add(h);     // đang chọn nhiều dòng: áp cho cả vùng
                    if (r.Selected) foreach (DataGridViewRow x in grid.SelectedRows) { OpeningHit o = x.Tag as OpeningHit; if (o != null && o != h && o.Block.Length == 0 && o.Run.Round == h.Run.Round) to.Add(o); }
                    foreach (OpeningHit o in to) if (e.ColumnIndex == 5) o.OxOv = v; else o.OyOv = v;
                }
                HDToolGridMulti.Defer(this, FillRows);
            }
        }

        private void TickAll(bool on) { foreach (OpeningHit h in Visible_()) if (h.Block.Length == 0) h.Check = on; FillRows(); }

        private void FocusRow(int row, bool zoom)
        {
            if (row < 0 || row >= grid.Rows.Count) return;
            OpeningHit h = grid.Rows[row].Tag as OpeningHit; if (h == null) return;
            OpeningConfig cfg; Config(out cfg); ShowHit(h, cfg);
            if (!zoom || _busy) return;
            double pad = Math.Max(1500, Math.Max(h.Run.W, h.Run.H) * 2.5) / MepOpeningService.F;
            XYZ c = new XYZ(h.C[0] / MepOpeningService.F, h.C[1] / MepOpeningService.F, h.C[2] / MepOpeningService.F);
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    UIDocument u; if (!Own(uiapp, out u)) return;
                    Autodesk.Revit.DB.View av = u.ActiveView;
                    if (av == null || av is ViewSheet || av is ViewSchedule || av.ViewType == ViewType.Legend) { Ui(() => SetStatus("Hãy mở mặt bằng, mặt cắt hoặc 3D rồi bấm lại dòng để Revit nhảy tới.", true)); return; }
                    XYZ d = (av.RightDirection + av.UpDirection) * pad;
                    foreach (UIView v in u.GetOpenUIViews()) if (v.ViewId == av.Id) { v.ZoomAndCenterRectangle(c - d, c + d); break; }
                    if (_doc.GetElement(h.Run.Id) != null) u.Selection.SetElementIds(new List<ElementId> { h.Run.Id });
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

        private List<OpeningHit> ToBuild()
        {
            List<OpeningHit> l = new List<OpeningHit>();
            foreach (DataGridViewRow r in grid.Rows) { OpeningHit h = r.Tag as OpeningHit; if (h != null && h.Block.Length == 0 && Convert.ToBoolean(r.Cells[0].Value)) l.Add(h); }
            return l;
        }

        private void UpdateState()
        {
            OpeningConfig cfg; bool ok = Config(out cfg);
            int n = ToBuild().Count, all = grid.Rows.Count;
            btnBuild.Text = n > 0 ? "TẠO " + n + " LỖ" : "TẠO LỖ"; btnBuild.Enabled = !_busy && ok && n > 0;
            bPick.Enabled = bView.Enabled = !_busy; bAll.Enabled = bNone.Enabled = !_busy && all > 0;
            steps.Current = _hits.Count == 0 ? 0 : _done ? 3 : 1;
            lblSum.Text = all == 0 ? "Chưa có dữ liệu. Quét ống ở thẻ 1 bên trái."
                : string.Format("{0} chỗ xuyên · tích {1} · đáy lỗ tính theo {2} (mm) · dòng cam cần Sếp xem lại, tích để vẫn tạo · Shift / Ctrl chọn nhiều dòng, sửa độ hở 1 dòng là áp cả vùng", all, n, _lvName);
        }

        // =============================== TẠO LỖ ===============================
        private void Build()
        {
            grid.EndEdit();
            List<OpeningHit> list = ToBuild(); OpeningConfig cfg; if (_busy || list.Count == 0 || !Config(out cfg)) return;
            _busy = true; UpdateState(); SetStatus("Đang tạo " + list.Count + " lỗ...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                string msg = null; bool warn = false;
                try
                {
                    UIDocument u;
                    if (!Own(uiapp, out u)) throw new InvalidOperationException("Hãy chuyển về đúng dự án của cửa sổ này rồi bấm lại.");
                    Autodesk.Revit.ApplicationServices.Application app = uiapp.Application;
                    string rft = MepOpeningBuilder.FindTemplate(app, Mem("RFT" + app.VersionNumber, null));
                    if (rft == null)
                        using (OpenFileDialog d = new OpenFileDialog())
                        {
                            d.Title = "Chọn mẫu family Metric Generic Model.rft của Revit " + app.VersionNumber; d.Filter = "Revit Family Template (*.rft)|*.rft";
                            if (d.ShowDialog() != DialogResult.OK) throw new InvalidOperationException("Cần mẫu Metric Generic Model.rft để tạo khối lỗ.");
                            rft = d.FileName;
                        }
                    Remember("RFT" + app.VersionNumber, rft);
                    if (cfg.CutLink && !AskLinks(app, list)) msg = "Đã dừng, chưa tạo lỗ nào.";
                    else
                    {
                        List<OpeningHit> keep = _hits;
                        OpeningBuildResult r = MepOpeningBuilder.Build(app, _doc, rft, list, cfg);
                        foreach (OpeningHit h in list) h.Check = null;
                        _done = r.Cut + r.LinkCut + r.Box > 0;
                        List<string> p = new List<string>();
                        if (r.Cut > 0) p.Add("cắt " + r.Cut + " lỗ");
                        if (r.LinkCut > 0) p.Add("cắt " + r.LinkCut + " lỗ vào file link");
                        if (r.Box > 0) p.Add("đặt " + r.Box + " khối lỗ chờ");
                        msg = (p.Count > 0 ? "Đã " + string.Join(", ", p.ToArray()) : "Chưa tạo được lỗ nào") + (r.Updated > 0 ? " (" + r.Updated + " lỗ cũ được cập nhật)" : "")
                            + (r.Failed > 0 ? " · " + r.Failed + " lỗi, xem cột Trạng thái" : "") + (r.LinkCut > 0 ? " · sao lưu: " + r.Backup : "") + (r.Note.Length > 0 ? " · " + r.Note : "");
                        warn = r.Failed > 0 || p.Count == 0 || r.Note.Length > 0;
                        FindNow(uiapp.ActiveUIDocument, keep);
                    }
                }
                catch (Exception ex) { msg = ex.Message; warn = true; }
                Ui(() => { _busy = false; FillSources(); FillRows(); SetStatus(msg, warn); Activate(); });
            });
        }

        /// <summary>Hỏi trước khi sửa file link; nói rõ file nào không cắt được và sẽ đặt khối lỗ chờ thay.</summary>
        private bool AskLinks(Autodesk.Revit.ApplicationServices.Application app, List<OpeningHit> list)
        {
            List<string> can = new List<string>(), not = new List<string>();
            foreach (IGrouping<string, OpeningHit> g in list.Where(h => h.Src.IsLink).GroupBy(h => h.Src.LinkTypeId.ToString()))
            {
                string path, why = MepOpeningBuilder.LinkBlock(app, _doc, g.First().Src.LinkTypeId, out path);
                if (why.Length == 0) can.Add(path + ": " + g.Count() + " lỗ"); else not.Add(g.First().Src.Name + ": " + why);
            }
            if (can.Count == 0 && not.Count == 0) return true;
            TaskDialog td = new TaskDialog("HDTOOL - Mở Lỗ Tường / Dầm");
            td.MainInstruction = can.Count > 0 ? "Cắt lỗ vào file link?" : "Không cắt được vào file link, đặt khối lỗ chờ thay?";
            td.MainContent = (can.Count > 0 ? "Các file sau sẽ bị sửa và lưu lại (có sao lưu trước):\n" + string.Join("\n", can.ToArray()) + "\n\nMọi chỗ đặt cùng file link này đều có lỗ. Các lệnh Undo trước đó trong Revit sẽ mất.\n" : "")
                + (not.Count > 0 ? "\nKhông cắt được, sẽ đặt khối lỗ chờ:\n" + string.Join("\n", not.ToArray()) : "");
            td.CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No; td.DefaultButton = TaskDialogResult.No;
            return td.Show() == TaskDialogResult.Yes;
        }
    }
}
