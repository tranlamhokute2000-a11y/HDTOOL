using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using WinForms = System.Windows.Forms;
using ComboBox = System.Windows.Forms.ComboBox;
using TextBox = System.Windows.Forms.TextBox;
using Panel = System.Windows.Forms.Panel;
using CheckBox = System.Windows.Forms.CheckBox;
using Button = System.Windows.Forms.Button;
using Form = System.Windows.Forms.Form;
using Control = System.Windows.Forms.Control;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using DColor = System.Drawing.Color;

namespace HDTool
{
    /// <summary>
    /// Dựng Ống Cấp Nước Từ CAD (Version 139): nét đơn CAD = tim ống, nhiều layer -> hệ Revit; size theo ghi chú (mũi tên > chữ trên thân > chữ cạnh đầu ống),
    /// lan truyền thẳng / qua cút / sang nhánh T, dừng ở côn; D·· = PPR (đường kính ngoài), DN·· = thép (danh định); cút/tê/côn theo Routing Preferences;
    /// van tại block van; trục đứng lên / xuống + cút chân ở các đầu ống người dùng tích / quét chọn. Modeless, ESC để đóng.
    /// </summary>
    public class CadToWaterForm : HDToolBaseForm
    {
        private UIDocument _uidoc;
        private Document _doc;
        private List<ImportInstance> _cads = new List<ImportInstance>();
        private List<PipeType> _pipeTypes = new List<PipeType>();
        private Dictionary<ElementId, List<double[]>> _typeSizes = new Dictionary<ElementId, List<double[]>>(); // {danh định, ngoài} mm
        private List<PipingSystemType> _systems = new List<PipingSystemType>();
        private List<Level> _levels = new List<Level>();
        private List<FamilySymbol> _accessories = new List<FamilySymbol>();
        private WaterRawData _raw; private ElementId _rawCad = ElementId.InvalidElementId;
        private List<WaterLayerInfo> _layers = new List<WaterLayerInfo>();
        private WaterNetwork _net;
        private double[] _lastBox; private GasP? _lastPick;
        private bool _builtOnce, _busy, _filling;
        private const string NONE = "-- chọn --";
        private static readonly string[] StdSizes = { "d20", "d25", "d32", "d40", "d50", "d63", "d75", "d90", "DN15", "DN20", "DN25", "DN32", "DN40", "DN50", "DN65", "DN80", "DN100" };

        private class LayerRow { public WaterLayerInfo Info; public CheckBox Chk; public ComboBox Sys; public WinForms.Label Cap; public TableLayoutPanel Box; }
        private readonly List<LayerRow> _rows = new List<LayerRow>();

        private ComboBox cmbCad, cmbAddLayer, cmbPpr, cmbSteel, cmbValve, cmbLevel;
        private TextBox txtElev, txtPickEl;
        private TableLayoutPanel pickBar; private WinForms.Label lblPick;
        private TableLayoutPanel _layerStack;
        private WinForms.Label lblDiag, lblSub, lblSum, lblStatus, lblElevReq, lblLayerHint;
        private DataGridView gridMap, gridRuns, gridEnds, gridWarn;
        private CadWaterCanvas canvas;
        private CheckBox swValve, swExtend;
        private Button btnBuild;
        private HDToolStepBar steps;
        private HDToolSegmented segView, segColor, segTab, segPick;
        private HDToolKpiCard kPieces, kLen, kFit, kDrop, kErr;

        public CadToWaterForm(UIDocument uidoc)
        {
            _uidoc = uidoc; _doc = uidoc.Document;
            BuildUi();
            LoadRevitData();
        }

        public void UpdateContext(UIDocument uidoc)
        {
            if (uidoc == null || uidoc.Document.Equals(_doc)) return;
            _uidoc = uidoc; _doc = uidoc.Document; _raw = null; _net = null; _layers.Clear();
            LoadRevitData(); FillTables();
        }

        // =============================== GIAO DIỆN (Mac Sáng) ===============================
        private readonly List<WinForms.Label> _wrapLabels = new List<WinForms.Label>();
        private Panel _side;
        private HDToolCardPanel[] _sideCards;

        private WinForms.Label Cap(string t)
        {
            WinForms.Label l = new WinForms.Label();
            l.Text = t; l.AutoSize = true; l.Font = HDToolTheme.BodyBold; l.ForeColor = HDToolTheme.Text2;
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 6, 0, 3);
            _wrapLabels.Add(l);
            return l;
        }

        private WinForms.Label Hint(string t, int left)
        {
            WinForms.Label l = new WinForms.Label();
            l.Text = t; l.AutoSize = true; l.Font = HDToolTheme.Caption; l.ForeColor = HDToolTheme.Text3;
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(left, 0, 0, 4);
            _wrapLabels.Add(l);
            return l;
        }

        private WinForms.Label Group(string t)
        {
            WinForms.Label l = new WinForms.Label();
            l.Text = t.ToUpperInvariant(); l.AutoSize = true; l.UseMnemonic = false; l.Font = HDToolTheme.LabelFont; l.ForeColor = HDToolTheme.Text3;
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 2, 0, 6);
            return l;
        }

        private HDToolButton B(string t, bool primary)
        {
            HDToolButton b = new HDToolButton();
            b.Text = t; b.Kind = primary ? HDToolButtonKind.Primary : HDToolButtonKind.Secondary;
            b.AutoSize = true; b.Height = 32; b.Margin = new Padding(0, 2, 0, 2);
            return b;
        }

        private static ComboBox Combo()
        {
            ComboBox c = new ComboBox(); c.DropDownStyle = ComboBoxStyle.DropDownList; c.Anchor = AnchorStyles.Left | AnchorStyles.Right; c.Margin = new Padding(0, 2, 0, 2);
            c.DropDownWidth = 360;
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

        private static HDToolSegmented Seg(params string[] items)
        {
            HDToolSegmented s = new HDToolSegmented(); s.Items = items; s.Height = 30; s.Anchor = AnchorStyles.Left; s.Margin = new Padding(0, 7, 8, 7);
            s.Width = s.PreferredWidth;
            return s;
        }

        private static void FitSeg(HDToolSegmented s) { s.Width = s.PreferredWidth; }

        private HDToolCardPanel Card(params Control[] items)
        {
            HDToolCardPanel c = new HDToolCardPanel(); c.Padding = new Padding(12, 10, 12, 12);
            TableLayoutPanel s = Stack();
            foreach (Control x in items) Put(s, x);
            c.Controls.Add(s);
            return c;
        }

        private void LayoutSide()
        {
            if (_side == null || _sideCards == null) return;
            int w = _side.ClientSize.Width - _side.Padding.Horizontal;
            if (w < 50) return;
            foreach (WinForms.Label l in _wrapLabels) l.MaximumSize = new Size(Math.Max(40, w - 30 - l.Margin.Left), 0);
            foreach (LayerRow r in _rows) { r.Chk.MaximumSize = new Size(Math.Max(60, w - 40), 0); r.Cap.MaximumSize = new Size(Math.Max(60, w - 50), 0); }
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
            Text = "HDTOOL - Dựng Ống Cấp Nước Từ CAD";
            ClientSize = new Size(1360, 880);
            MinimumSize = new Size(1180, 760);
            StartPosition = FormStartPosition.CenterScreen;
            Font = HDToolTheme.Body;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 3; root.Margin = new Padding(0); root.Padding = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            Controls.Add(root);

            // --- Thanh công cụ: tiêu đề + các bước ---
            TableLayoutPanel bar = new TableLayoutPanel(); bar.Dock = DockStyle.Fill; bar.ColumnCount = 2; bar.RowCount = 1; bar.Margin = new Padding(0); bar.Padding = new Padding(0);
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 600));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            HDToolHeader head = new HDToolHeader();
            head.IconKey = "cad2water"; head.Title = "Dựng Ống Cấp Nước Từ CAD";
            head.Subtitle = "Nét đơn CAD = tim ống · size theo ghi chú · ESC để đóng · không khoá Revit";
            head.Chips = new string[0];
            head.Dock = DockStyle.Fill; head.Margin = new Padding(0);
            steps = new HDToolStepBar();
            steps.Steps = new string[] { "Quét CAD", "Kiểm tra size", "Thiết lập Revit", "Dựng mô hình" };
            steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0);
            bar.Controls.Add(head, 0, 0); bar.Controls.Add(steps, 1, 0);
            root.Controls.Add(bar, 0, 0);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0); body.Padding = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 1);

            // ================= Cột trái (sidebar xám, thẻ trắng) =================
            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0);
            _side.BackColor = HDToolTheme.Surface2;
            body.Controls.Add(_side, 0, 0);

            cmbCad = Combo();
            HDToolButton bPickCad = B("Pick CAD", false);
            HDToolCardPanel c1 = Card(Group("Nguồn CAD"), Row(cmbCad, bPickCad, false));

            _layerStack = Stack(); _layerStack.AutoSize = true; _layerStack.AutoSizeMode = AutoSizeMode.GrowAndShrink; _layerStack.Dock = DockStyle.None; _layerStack.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblLayerHint = Hint("Bấm [Quét Toàn Bộ CAD]: tool tự tìm layer có ghi chú size ống (lần đầu đọc DWG mất vài chục giây).", 0);
            cmbAddLayer = Combo();
            HDToolButton bScan = B("Quét Toàn Bộ CAD", true); bScan.Height = 36; bScan.Anchor = AnchorStyles.Left | AnchorStyles.Right; bScan.Margin = new Padding(0, 10, 0, 4);
            HDToolButton bPick = B("Pick chọn tuyến", false), bBox = B("Quét vùng (Box)", false);
            lblDiag = Hint("Chưa quét.", 0); lblDiag.ForeColor = HDToolTheme.Text2; lblDiag.Margin = new Padding(0, 8, 0, 0);
            HDToolCardPanel c2 = Card(Group("Layer ống → Hệ thống Revit"), lblLayerHint, _layerStack, Field(Cap("Thêm layer khác"), cmbAddLayer), bScan, Row(bPick, bBox, true), lblDiag);

            cmbPpr = Combo(); cmbSteel = Combo(); cmbValve = Combo();
            HDToolButton bLoad = B("Load...", false);
            HDToolCardPanel c3 = Card(Group("Loại ống & van"),
                Field(Cap("Ghi chú D·· → ống PPR"), cmbPpr), Hint("Ghép theo đường kính ngoài (d20 = ống Ø20)", 0),
                Field(Cap("Ghi chú DN·· → ống thép"), cmbSteel), Hint("Ghép theo size danh định (DN25)", 0),
                Field(Cap("Van tại block van CAD"), Row(cmbValve, bLoad, false)));

            cmbLevel = Combo();
            txtElev = new TextBox(); txtElev.Width = 100; txtElev.Anchor = AnchorStyles.Left; txtElev.Margin = new Padding(0, 2, 8, 2);
            lblElevReq = new WinForms.Label(); lblElevReq.AutoSize = true; lblElevReq.Anchor = AnchorStyles.Left; lblElevReq.Margin = new Padding(0, 2, 0, 2); lblElevReq.Text = "mm";
            FlowLayoutPanel elevP = new FlowLayoutPanel(); elevP.AutoSize = true; elevP.AutoSizeMode = AutoSizeMode.GrowAndShrink; elevP.WrapContents = false; elevP.Margin = new Padding(0); elevP.Anchor = AnchorStyles.Left;
            elevP.Controls.Add(txtElev); elevP.Controls.Add(lblElevReq);
            HDToolSwitch sv = new HDToolSwitch(); sv.Text = "Đặt van tại block van"; sv.Checked = true; sv.Anchor = AnchorStyles.Left | AnchorStyles.Right; sv.Margin = new Padding(0, 10, 0, 0); swValve = sv;
            HDToolSwitch se = new HDToolSwitch(); se.Text = "Kéo dài đoạn cụt ngắn"; se.Checked = true; se.Anchor = AnchorStyles.Left | AnchorStyles.Right; se.Margin = new Padding(0, 4, 0, 0); swExtend = se;
            WinForms.Label fitInfo = Hint("Cút · Tê · Côn theo Routing Preferences của Pipe Type", 0); fitInfo.Margin = new Padding(0, 10, 0, 0);
            HDToolCardPanel c4 = Card(Group("Thiết lập Revit"), Field(Cap("Tầng"), cmbLevel), Field(Cap("Cao độ tim ống ngang so với tầng *"), elevP),
                sv, se, fitInfo);

            _sideCards = new HDToolCardPanel[] { c1, c2, c3, c4 };
            foreach (HDToolCardPanel c in _sideCards) _side.Controls.Add(c);
            _side.Resize += (s_, e_) => LayoutSide();
            lblDiag.TextChanged += (s_, e_) => LayoutSide();

            // ================= Cột giữa: tiêu đề + KPI + mặt bằng =================
            TableLayoutPanel mid = new TableLayoutPanel();
            mid.Dock = DockStyle.Fill; mid.ColumnCount = 1; mid.RowCount = 3; mid.Margin = new Padding(0); mid.Padding = new Padding(14, 10, 12, 12);
            mid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); mid.RowStyles.Add(new RowStyle(SizeType.Absolute, 86)); mid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(mid, 1, 0);
            TableLayoutPanel tt = Stack();
            WinForms.Label h2 = new WinForms.Label(); h2.Text = "Mặt bằng nhận diện"; h2.Font = HDToolTheme.Title; h2.AutoSize = true; h2.Margin = new Padding(0);
            lblSub = new WinForms.Label(); lblSub.AutoSize = true; lblSub.Font = HDToolTheme.Caption; lblSub.ForeColor = HDToolTheme.Text3; lblSub.Margin = new Padding(0, 2, 0, 0); lblSub.Text = "Chưa quét CAD";
            Put(tt, h2); Put(tt, lblSub);
            mid.Controls.Add(tt, 0, 0);

            TableLayoutPanel kp = new TableLayoutPanel();
            kp.Dock = DockStyle.Fill; kp.ColumnCount = 5; kp.RowCount = 1; kp.Margin = new Padding(0, 0, 0, 12); kp.Padding = new Padding(0);
            for (int i = 0; i < 5; i++) kp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            kp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            kPieces = Kpi("hash", DColor.FromArgb(37, 99, 235), "Đoạn ống", "đoạn");
            kLen = Kpi("ruler", DColor.FromArgb(124, 58, 237), "Tổng chiều dài", "m");
            kFit = Kpi("pipe", DColor.FromArgb(22, 163, 74), "Cút · Tê · Côn", "");
            kDrop = Kpi("valve", DColor.FromArgb(8, 145, 178), "Trục đứng", "điểm");
            kErr = Kpi("hash", HDToolTheme.Ok, "Cần xử lý", "đoạn"); kErr.Margin = new Padding(0);
            kp.Controls.Add(kPieces, 0, 0); kp.Controls.Add(kLen, 1, 0); kp.Controls.Add(kFit, 2, 0); kp.Controls.Add(kDrop, 3, 0); kp.Controls.Add(kErr, 4, 0);
            mid.Controls.Add(kp, 0, 1);

            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0); cv.Padding = new Padding(1);
            TableLayoutPanel cvl = new TableLayoutPanel(); cvl.Dock = DockStyle.Fill; cvl.ColumnCount = 1; cvl.RowCount = 2; cvl.Margin = new Padding(0);
            cvl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); cvl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            TableLayoutPanel cvh = new TableLayoutPanel(); cvh.Dock = DockStyle.Fill; cvh.ColumnCount = 4; cvh.RowCount = 1; cvh.Margin = new Padding(0); cvh.Padding = new Padding(10, 0, 8, 0);
            cvh.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); cvh.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); cvh.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); cvh.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            cvh.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            segView = Seg("2D", "3D"); segColor = Seg("Màu size", "Màu hệ"); segPick = Seg("Xem", "Chọn trục đứng");
            HDToolButton bFit = B("Vừa khung", false); bFit.Anchor = AnchorStyles.Right;
            cvh.Controls.Add(segView, 0, 0); cvh.Controls.Add(segColor, 1, 0); cvh.Controls.Add(segPick, 2, 0); cvh.Controls.Add(bFit, 3, 0);
            canvas = new CadWaterCanvas(); canvas.Dock = DockStyle.Fill; canvas.Margin = new Padding(0);
            canvas.SysColor = SysColor; canvas.SysName = SysName;
            cvl.Controls.Add(cvh, 0, 0); cvl.Controls.Add(canvas, 0, 1);
            cv.Controls.Add(cvl);
            TableLayoutPanel work = new TableLayoutPanel(); work.Dock = DockStyle.Fill; work.ColumnCount = 2; work.RowCount = 1; work.Margin = new Padding(0); work.Padding = new Padding(0);
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); work.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 470)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            work.Controls.Add(cv, 0, 0); mid.Controls.Add(work, 0, 2);

            // ================= Cột phải: 4 bảng =================
            HDToolCardPanel tb = new HDToolCardPanel(); tb.Dock = DockStyle.Fill; tb.Margin = new Padding(12, 0, 0, 0); tb.Padding = new Padding(1);
            TableLayoutPanel tbl = new TableLayoutPanel(); tbl.Dock = DockStyle.Fill; tbl.ColumnCount = 1; tbl.RowCount = 3; tbl.Margin = new Padding(0);
            tbl.RowCount = 4;
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize)); tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            FlowLayoutPanel tbh = new FlowLayoutPanel(); tbh.Dock = DockStyle.Fill; tbh.WrapContents = false; tbh.Margin = new Padding(0); tbh.Padding = new Padding(8, 0, 0, 0);
            segTab = Seg("Ghi chú (0)", "Đoạn ống (0)", "Đầu ống (0)", "Cảnh báo (0)");
            tbh.Controls.Add(segTab);
            Panel gh = new Panel(); gh.Dock = DockStyle.Fill; gh.Margin = new Padding(0);

            gridMap = MakeGrid();
            gridMap.Columns.Add(TextCol("Ghi chú CAD", 120));
            gridMap.Columns.Add(TextCol("Số đoạn", 55));
            gridMap.Columns.Add(TextCol("Pipe Type Revit · Size", 200));

            gridRuns = MakeGrid(); gridRuns.Visible = false;
            gridRuns.Columns.Add(CheckCol("Dựng", 40));
            gridRuns.Columns.Add(TextCol("#", 30));
            gridRuns.Columns.Add(TextCol("Hệ", 46));
            DataGridViewComboBoxColumn cs = ComboCol("Size", 80); cs.Items.Add(NONE); foreach (string s in StdSizes) cs.Items.Add(s);
            gridRuns.Columns.Add(cs);
            gridRuns.Columns.Add(TextCol("Dài (m)", 48));
            gridRuns.Columns.Add(TextCol("Nguồn size", 150));

            gridEnds = MakeGrid(); gridEnds.Visible = false;
            gridEnds.Columns.Add(CheckCol("Trục", 40));                          // 0
            gridEnds.Columns.Add(TextCol("Hệ", 46));                              // 1
            DataGridViewTextBoxColumn ezs = TextCol("Size", 70); ezs.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridEnds.Columns.Add(ezs);                                            // 2
            DataGridViewTextBoxColumn el = TextCol("Cao độ", 62); el.ReadOnly = false; el.ToolTipText = "Cao độ đầu trục đứng (mm, so với tầng)";
            gridEnds.Columns.Add(el);                                             // 3
            gridEnds.Columns.Add(TextCol("Đi", 58));                              // 4
            gridEnds.Columns.Add(CheckCol("Cút", 36));                            // 5
            DataGridViewComboBoxColumn ed = ComboCol("Hướng cút", 80);
            foreach (char c in DirKeys) ed.Items.Add(DirText(c));
            gridEnds.Columns.Add(ed);                                             // 6
            gridEnds.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            // Tiêu đề cột luôn đủ chữ (không "..."): bề rộng tối thiểu = chữ đậm + lề ô
            using (Font hf = new Font(HDToolTheme.GridHeader, FontStyle.Bold))
                foreach (DataGridViewColumn c in gridEnds.Columns)
                {
                    c.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
                    c.MinimumWidth = TextRenderer.MeasureText(c.HeaderText, hf).Width + 24;
                }

            // Thanh áp nhanh cho các điểm đã quét chọn (chỉ hiện ở tab Đầu ống)
            pickBar = new TableLayoutPanel(); pickBar.ColumnCount = 1; pickBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pickBar.AutoSize = true; pickBar.AutoSizeMode = AutoSizeMode.GrowAndShrink; pickBar.Dock = DockStyle.Fill; pickBar.Margin = new Padding(0); pickBar.Padding = new Padding(10, 6, 8, 4);
            pickBar.Paint += (s_, e_) => { using (Pen p = new Pen(HDToolTheme.Line)) e_.Graphics.DrawLine(p, 0, 0, pickBar.Width, 0); };
            lblPick = new WinForms.Label(); lblPick.AutoSize = true; lblPick.Font = HDToolTheme.BodyBold; lblPick.Margin = new Padding(0, 0, 0, 4);
            txtPickEl = new TextBox(); txtPickEl.Width = 70; txtPickEl.Text = "600"; txtPickEl.Margin = new Padding(6, 4, 4, 2);
            WinForms.Label lPe = new WinForms.Label(); lPe.AutoSize = true; lPe.Text = "Cao độ đầu"; lPe.Margin = new Padding(0, 7, 0, 0);
            WinForms.Label lPu = new WinForms.Label(); lPu.AutoSize = true; lPu.Text = "mm"; lPu.ForeColor = HDToolTheme.Text3; lPu.Margin = new Padding(0, 7, 10, 0);
            HDToolButton bApEl = B("Áp cao độ", true), bElb = B("Sinh cút chân", false), bNoElb = B("Bỏ cút", false), bUntick = B("Bỏ trục đứng", false);
            foreach (HDToolButton b in new[] { bElb, bNoElb }) b.Margin = new Padding(0, 2, 8, 2);
            FlowLayoutPanel pr1 = new FlowLayoutPanel(); pr1.AutoSize = true; pr1.AutoSizeMode = AutoSizeMode.GrowAndShrink; pr1.WrapContents = false; pr1.Margin = new Padding(0);
            pr1.Controls.Add(lPe); pr1.Controls.Add(txtPickEl); pr1.Controls.Add(lPu); pr1.Controls.Add(bApEl);
            FlowLayoutPanel pr2 = new FlowLayoutPanel(); pr2.AutoSize = true; pr2.AutoSizeMode = AutoSizeMode.GrowAndShrink; pr2.WrapContents = false; pr2.Margin = new Padding(0, 2, 0, 0);
            pr2.Controls.Add(bElb); pr2.Controls.Add(bNoElb); pr2.Controls.Add(bUntick);
            Put(pickBar, lblPick); Put(pickBar, pr1); Put(pickBar, pr2);
            pickBar.Visible = false;

            gridWarn = MakeGrid(); gridWarn.Visible = false;
            gridWarn.Columns.Add(TextCol("Mức", 60));
            DataGridViewTextBoxColumn wc = TextCol("Nội dung", 300); wc.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridWarn.Columns.Add(wc);
            gridWarn.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

            gh.Controls.Add(gridMap); gh.Controls.Add(gridRuns); gh.Controls.Add(gridEnds); gh.Controls.Add(gridWarn);
            lblSum = new WinForms.Label(); lblSum.Dock = DockStyle.Fill; lblSum.AutoSize = true; lblSum.Font = HDToolTheme.Caption; lblSum.ForeColor = HDToolTheme.Text2;
            lblSum.Padding = new Padding(10, 8, 8, 8); lblSum.Margin = new Padding(0); lblSum.Text = "Chưa có dữ liệu.";
            tb.Resize += (s_, e_) => { lblSum.MaximumSize = new Size(Math.Max(100, tb.ClientSize.Width - 4), 0); };
            tbl.Controls.Add(tbh, 0, 0); tbl.Controls.Add(gh, 0, 1); tbl.Controls.Add(pickBar, 0, 2); tbl.Controls.Add(lblSum, 0, 3);
            tb.Controls.Add(tbl);
            work.Controls.Add(tb, 1, 0);

            // ================= Chân: trạng thái + nút =================
            TableLayoutPanel foot = new TableLayoutPanel(); foot.Dock = DockStyle.Fill; foot.ColumnCount = 3; foot.RowCount = 1; foot.Margin = new Padding(0); foot.Padding = new Padding(16, 0, 16, 0);
            foot.BackColor = HDToolTheme.Surface;
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foot.Paint += (s_, e_) => { using (Pen p = new Pen(HDToolTheme.Line)) e_.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold;
            lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            foot.Resize += (s_, e_) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - 520), 0); };
            HDToolButton bClose = B("Đóng (ESC)", false); bClose.Height = 38; bClose.Anchor = AnchorStyles.Right; bClose.Margin = new Padding(0, 0, 10, 0);
            HDToolButton bBuild = B("Dựng Mô Hình Revit 3D", true); bBuild.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            bBuild.AutoSize = false; bBuild.Size = new Size(250, 38); bBuild.Anchor = AnchorStyles.Right; bBuild.Margin = new Padding(0);
            btnBuild = bBuild;
            foot.Controls.Add(lblStatus, 0, 0); foot.Controls.Add(bClose, 1, 0); foot.Controls.Add(bBuild, 2, 0);
            root.Controls.Add(foot, 0, 2);

            // ================= Sự kiện =================
            bPickCad.Click += (s_, e_) => PickCad();
            cmbCad.SelectedIndexChanged += (s_, e_) => OnCadChanged();
            bScan.Click += (s_, e_) => Scan(0);
            bBox.Click += (s_, e_) => Scan(1);
            bPick.Click += (s_, e_) => Scan(2);
            cmbAddLayer.SelectedIndexChanged += (s_, e_) => AddLayerFromCombo();
            bFit.Click += (s_, e_) => canvas.Fit();
            segView.SelectedIndexChanged += (s_, e_) =>
            {
                if (segView.SelectedIndex == 1 && segPick.SelectedIndex == 1) segPick.SelectedIndex = 0;   // 3D -> thoát chế độ chọn
                canvas.Is3D = segView.SelectedIndex == 1; canvas.Fit();
            };
            segPick.SelectedIndexChanged += (s_, e_) =>
            {
                bool on = segPick.SelectedIndex == 1;
                if (on && segView.SelectedIndex != 0) segView.SelectedIndex = 0;
                canvas.SetPickMode(on);
                if (on && segTab.SelectedIndex != 2) segTab.SelectedIndex = 2;
                if (!on && _net != null) FillTables();   // bỏ tô các dòng đã quét chọn
                UpdatePickBar();
            };
            canvas.PickChanged += () =>
            {
                if (segTab.SelectedIndex != 2) segTab.SelectedIndex = 2;
                FillTables();
                // V147: bấm điểm cút trên mặt bằng -> chọn dòng đầu ống tương ứng
                WEnd le = canvas.TakeLastEnd();
                int li = le == null || _net == null ? -1 : _net.Ends.IndexOf(le);
                if (li >= 0)
                    foreach (DataGridViewRow r in gridEnds.Rows)
                        if (r.Tag is int && (int)r.Tag == li) { _filling = true; try { gridEnds.CurrentCell = r.Cells[0]; } catch { } finally { _filling = false; } break; }
            };
            txtPickEl.TextChanged += (s_, e_) => { double v; if (TryNum(txtPickEl, out v)) canvas.PickElevMm = v; };
            bApEl.Click += (s_, e_) => ApplyPick(0);
            bElb.Click += (s_, e_) => ApplyPick(1);
            bNoElb.Click += (s_, e_) => ApplyPick(2);
            bUntick.Click += (s_, e_) => ApplyPick(3);
            segColor.SelectedIndexChanged += (s_, e_) => { canvas.BySystem = segColor.SelectedIndex == 1; canvas.Invalidate(); };
            segTab.SelectedIndexChanged += (s_, e_) => ShowTab();
            canvas.PieceClicked += SelectPieceRow;
            txtElev.TextChanged += (s_, e_) => { double v; if (TryNum(txtElev, out v)) { canvas.ElevationMm = v; canvas.Invalidate(); } UpdateStatus(); };
            cmbPpr.SelectedIndexChanged += (s_, e_) => { if (!_filling) FillTables(); };
            cmbSteel.SelectedIndexChanged += (s_, e_) => { if (!_filling) FillTables(); };
            foreach (DataGridView g in new[] { gridRuns, gridEnds })
            {
                DataGridView gg = g;
                gg.CurrentCellDirtyStateChanged += (s_, e_) => { if (gg.IsCurrentCellDirty && !(gg.CurrentCell is DataGridViewTextBoxCell)) gg.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            }
            gridRuns.CellValueChanged += GridRuns_CellValueChanged;
            gridEnds.CellValueChanged += GridEnds_CellValueChanged;
            // Bấm / gõ vào bất kỳ ô nào của dòng (kể cả ô chọn Size) -> canvas zoom tới ống + nhấp nháy (V140)
            gridRuns.CellMouseDown += (s_, e_) => { if (e_.RowIndex >= 0) FocusRunRow(e_.RowIndex, true); };
            gridEnds.CellMouseDown += (s_, e_) => { if (e_.RowIndex >= 0) FocusEndRow(e_.RowIndex, true); };
            gridRuns.SelectionChanged += (s_, e_) => { if (!_filling && gridRuns.ContainsFocus && gridRuns.CurrentRow != null) FocusRunRow(gridRuns.CurrentRow.Index, false); };
            gridEnds.SelectionChanged += (s_, e_) => { if (!_filling && gridEnds.ContainsFocus && gridEnds.CurrentRow != null) FocusEndRow(gridEnds.CurrentRow.Index, false); };
            HDToolTheme.StrongRowSelect(gridRuns);
            HDToolTheme.StrongRowSelect(gridEnds);
            bLoad.Click += (s_, e_) => LoadValveFamily();
            btnBuild.Click += (s_, e_) => Build();
            bClose.Click += (s_, e_) => Close();
            Shown += (s_, e_) => { LayoutSide(); canvas.Fit(); };
            UpdateStatus();
        }

        private void ShowTab()
        {
            int i = segTab.SelectedIndex;
            gridMap.Visible = i == 0; gridRuns.Visible = i == 1; gridEnds.Visible = i == 2; gridWarn.Visible = i == 3;
            pickBar.Visible = i == 2;
            UpdateSum(); UpdatePickBar();
        }

        private DataGridView MakeGrid()
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill; g.BorderStyle = BorderStyle.None; g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false;
            g.RowHeadersVisible = false; g.SelectionMode = DataGridViewSelectionMode.FullRowSelect; g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; g.EditMode = DataGridViewEditMode.EditOnEnter;
            g.RowTemplate.Height = 26; g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            g.DataError += (s, e) => { e.ThrowException = false; };
            return g;
        }

        private DataGridViewTextBoxColumn TextCol(string h, int w)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = h; c.ReadOnly = true; c.FillWeight = w; c.MinimumWidth = Math.Max(34, Math.Min(90, TextRenderer.MeasureText(h, HDToolTheme.GridHeader).Width + 14));
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }

        private DataGridViewCheckBoxColumn CheckCol(string h, int w)
        {
            DataGridViewCheckBoxColumn c = new DataGridViewCheckBoxColumn();
            c.HeaderText = h; c.FillWeight = w; c.MinimumWidth = Math.Max(40, TextRenderer.MeasureText(h, HDToolTheme.GridHeader).Width + 14);
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }

        private DataGridViewComboBoxColumn ComboCol(string h, int w)
        {
            DataGridViewComboBoxColumn c = new DataGridViewComboBoxColumn();
            c.HeaderText = h; c.FillWeight = w; c.MinimumWidth = 78; c.FlatStyle = FlatStyle.Flat;
            c.DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox;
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

        // =============================== DỮ LIỆU REVIT ===============================
        private static bool Has(string s, string k) { return CadWaterService.Fold(s).Contains(CadWaterService.Fold(k)); }

        private void LoadRevitData()
        {
            _filling = true;
            try
            {
                _cads = new FilteredElementCollector(_doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().ToList();
                cmbCad.Items.Clear();
                foreach (ImportInstance c in _cads) cmbCad.Items.Add(CadName(c));

                _pipeTypes = new FilteredElementCollector(_doc).OfClass(typeof(PipeType)).Cast<PipeType>().OrderBy(p => p.Name).ToList();
                _typeSizes.Clear();
                foreach (PipeType pt in _pipeTypes)
                {
                    List<double[]> l = new List<double[]>();
                    try
                    {
                        RoutingPreferenceManager rpm = pt.RoutingPreferenceManager;
                        int nr = rpm.GetNumberOfRules(RoutingPreferenceRuleGroupType.Segments);
                        for (int i = 0; i < nr; i++)
                        {
                            PipeSegment seg = _doc.GetElement(rpm.GetRule(RoutingPreferenceRuleGroupType.Segments, i).MEPPartId) as PipeSegment;
                            if (seg != null) foreach (MEPSize s in seg.GetSizes()) l.Add(new[] { s.NominalDiameter * 304.8, s.OuterDiameter * 304.8 });
                        }
                    }
                    catch { }
                    _typeSizes[pt.Id] = l;
                }
                foreach (ComboBox c in new[] { cmbPpr, cmbSteel })
                {
                    c.Items.Clear(); c.Items.Add(NONE);
                    foreach (PipeType p in _pipeTypes) c.Items.Add(p.Name);
                }
                int ip = _pipeTypes.FindIndex(p => Has(p.Name, "ppr") || Has(p.Name, "pp-r") || Has(p.Name, "nhựa") || Has(p.Name, "plastic"));
                int isl = _pipeTypes.FindIndex(p => Has(p.Name, "thép") || Has(p.Name, "steel") || Has(p.Name, "galv") || Has(p.Name, "mạ kẽm"));
                cmbPpr.SelectedIndex = ip >= 0 ? ip + 1 : (_pipeTypes.Count > 0 ? 1 : 0);
                cmbSteel.SelectedIndex = isl >= 0 ? isl + 1 : (_pipeTypes.Count > 0 ? 1 : 0);

                _systems = new FilteredElementCollector(_doc).OfClass(typeof(PipingSystemType)).Cast<PipingSystemType>().OrderBy(x => x.Name).ToList();

                _levels = new FilteredElementCollector(_doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).ToList();
                cmbLevel.Items.Clear(); foreach (Level l in _levels) cmbLevel.Items.Add(l.Name);
                int li = -1;
                try { if (_uidoc.ActiveView.GenLevel != null) li = _levels.FindIndex(l => l.Id == _uidoc.ActiveView.GenLevel.Id); } catch { }
                if (cmbLevel.Items.Count > 0) cmbLevel.SelectedIndex = li >= 0 ? li : 0;

                LoadValveList(null);

                // CAD đầu tiên: dùng dữ liệu DWG đã đọc lần trước (nếu có) để hiện ngay danh sách layer
                if (_cads.Count > 0)
                {
                    cmbCad.SelectedIndex = 0;
                    try
                    {
                        WaterRawData r = CadWaterService.LoadFromCadLink(_doc, _cads[0], false, true);
                        if (r.Lines.Count + r.Polys.Count > 0) { _raw = r; _rawCad = _cads[0].Id; _layers = CadWaterService.AnalyzeLayers(r); }
                    }
                    catch { }
                }
            }
            finally { _filling = false; }
            FillLayerRows();
        }

        // ===== Nhớ hệ Revit đã chọn cho từng layer (V141): %APPDATA%\HDTOOL\cadwater_systems.txt =====
        // Dòng "L<TAB>tên layer<TAB>tên hệ" = theo layer; "G<TAB>0|1<TAB>tên hệ" = theo đoán Lạnh/Nóng (dùng khi layer chưa từng chọn).
        private static string SysMemoryFile
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL", "cadwater_systems.txt"); }
        }

        private static Dictionary<string, string> LoadSysMemory()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(SysMemoryFile))
                    foreach (string ln in File.ReadAllLines(SysMemoryFile, System.Text.Encoding.UTF8))
                    {
                        string[] p = ln.Split('\t');
                        if (p.Length == 3 && p[2].Length > 0) m[p[0] + "\t" + p[1]] = p[2];
                    }
            }
            catch { }
            return m;
        }

        private static void RememberSys(WaterLayerInfo li, string sys)
        {
            try
            {
                Dictionary<string, string> m = LoadSysMemory();
                m["L\t" + li.Name] = sys;
                m["G\t" + li.SysGuess] = sys;
                Directory.CreateDirectory(Path.GetDirectoryName(SysMemoryFile));
                File.WriteAllLines(SysMemoryFile, m.Select(kv => kv.Key + "\t" + kv.Value).ToArray(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>Hệ chọn sẵn: lần trước chọn cho layer này -> lần trước chọn cho loại Lạnh/Nóng -> đoán theo tên hệ.</summary>
        private int RememberedSysIndex(WaterLayerInfo li)
        {
            Dictionary<string, string> m = LoadSysMemory();
            string s;
            foreach (string key in new[] { "L\t" + li.Name, "G\t" + li.SysGuess })
                if (m.TryGetValue(key, out s))
                {
                    int i = _systems.FindIndex(x => string.Equals(x.Name, s, StringComparison.OrdinalIgnoreCase));
                    if (i >= 0) return i;
                }
            return SysIndexFor(li.SysGuess);
        }

        /// <summary>Hệ mặc định theo đoán lạnh (0) / nóng (1): ưu tiên tên có "cold/lạnh" hoặc "hot/nóng".</summary>
        private int SysIndexFor(int guess)
        {
            int i = guess == 1
                ? _systems.FindIndex(s => Has(s.Name, "hot") || Has(s.Name, "nóng"))
                : _systems.FindIndex(s => Has(s.Name, "cold") || Has(s.Name, "lạnh"));
            if (i < 0) i = _systems.FindIndex(s => Has(s.Name, "domestic") || Has(s.Name, "cấp nước") || Has(s.Name, "water"));
            return i < 0 ? 0 : i;
        }

        private static readonly DColor[] SysPal = { DColor.FromArgb(37, 99, 235), DColor.FromArgb(225, 29, 72), DColor.FromArgb(13, 148, 136), DColor.FromArgb(124, 58, 237), DColor.FromArgb(234, 88, 12) };

        private DColor SysColor(int i)
        {
            if (i < 0 || i >= _systems.Count) return SysPal[0];
            string n = _systems[i].Name;
            if (Has(n, "hot") || Has(n, "nóng")) return DColor.FromArgb(225, 29, 72);
            if (Has(n, "cold") || Has(n, "lạnh")) return DColor.FromArgb(37, 99, 235);
            return SysPal[(i % (SysPal.Length - 2)) + 2];
        }

        private string SysName(int i) { return i >= 0 && i < _systems.Count ? _systems[i].Name : "?"; }

        private string SysShort(int i)
        {
            string n = SysName(i);
            if (Has(n, "hot") || Has(n, "nóng")) return "Nóng";
            if (Has(n, "cold") || Has(n, "lạnh")) return "Lạnh";
            return n.Length > 12 ? n.Substring(0, 12) : n;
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

        private void LoadValveList(string prefer)
        {
            _accessories = new FilteredElementCollector(_doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_PipeAccessory)
                .Cast<FamilySymbol>().OrderBy(f => f.FamilyName + " : " + f.Name).ToList();
            cmbValve.Items.Clear();
            cmbValve.Items.Add("(không đặt van)");
            foreach (FamilySymbol f in _accessories) cmbValve.Items.Add(f.FamilyName + " : " + f.Name);
            int i = prefer != null ? _accessories.FindIndex(f => f.FamilyName == prefer) : _accessories.FindIndex(f => Has(f.FamilyName, "van") || Has(f.FamilyName, "valve"));
            cmbValve.SelectedIndex = i >= 0 ? i + 1 : 0;
        }

        private FamilySymbol SelectedValve { get { int i = cmbValve.SelectedIndex - 1; return i >= 0 && i < _accessories.Count ? _accessories[i] : null; } }

        private PipeType TypeFor(string key)
        {
            ComboBox c = CadWaterService.IsDn(key) ? cmbSteel : cmbPpr;
            int i = c.SelectedIndex - 1;
            return i >= 0 && i < _pipeTypes.Count ? _pipeTypes[i] : null;
        }

        /// <summary>"PPR PN20 · DN15 (Ø20)"; không khớp size trong Routing Preferences -> ok = false.</summary>
        private string SizeInfo(string key, out bool ok)
        {
            ok = false;
            PipeType pt = TypeFor(key);
            if (pt == null) return "Chưa chọn Pipe Type " + (CadWaterService.IsDn(key) ? "thép" : "PPR");
            int num = CadWaterService.SizeNum(key); bool dn = CadWaterService.IsDn(key);
            List<double[]> l; _typeSizes.TryGetValue(pt.Id, out l); l = l ?? new List<double[]>();
            double[] m = l.FirstOrDefault(s => dn ? Math.Abs(s[0] - num) < 0.6 : Math.Abs(s[1] - num) < 0.6);
            if (m != null) { ok = true; return pt.Name + " · DN" + m[0].ToString("0.#", CultureInfo.InvariantCulture) + " (Ø" + m[1].ToString("0.#", CultureInfo.InvariantCulture) + ")"; }
            m = l.FirstOrDefault(s => Math.Abs(s[0] - num) < 0.6);
            if (m != null) { ok = true; return pt.Name + " · DN" + num + " (không có Ø" + num + ")"; }
            return pt.Name + " · không có size " + key;
        }

        private void LoadValveFamily()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Revit Family (*.rfa)|*.rfa"; dlg.Title = "Chọn family van (Pipe Accessory)";
            string def = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "ADDIN REVIT", "FAMILY");
            if (Directory.Exists(def)) dlg.InitialDirectory = def;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            string path = dlg.FileName;
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    Family fam = null;
                    using (Transaction t = new Transaction(_doc, "HDTOOL - Load Family Van"))
                    {
                        t.Start();
                        if (!_doc.LoadFamily(path, out fam)) fam = null;
                        t.Commit();
                    }
                    string name = fam != null ? fam.Name : Path.GetFileNameWithoutExtension(path);
                    BeginInvoke((MethodInvoker)(() => { LoadValveList(name); SetStatus("Đã load family " + name + ".", false); }));
                }
                catch (Exception ex) { BeginInvoke((MethodInvoker)(() => SetStatus("Không load được family: " + ex.Message, true))); }
            });
        }

        private void PickCad()
        {
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    BeginInvoke((MethodInvoker)(() => Hide()));
                    Reference r = _uidoc.Selection.PickObject(ObjectType.Element, "Click chọn bản vẽ CAD Link chứa hệ thống cấp nước:");
                    ImportInstance imp = r != null ? _doc.GetElement(r) as ImportInstance : null;
                    if (imp != null)
                        BeginInvoke((MethodInvoker)(() =>
                        {
                            int i = _cads.FindIndex(c => c.Id == imp.Id);
                            if (i < 0) { _cads.Add(imp); cmbCad.Items.Add(CadName(imp)); i = _cads.Count - 1; }
                            cmbCad.SelectedIndex = i;
                        }));
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { }
                catch (Exception ex) { BeginInvoke((MethodInvoker)(() => SetStatus("Lỗi chọn CAD: " + ex.Message, true))); }
                finally { BeginInvoke((MethodInvoker)(() => { Show(); Activate(); })); }
            });
        }

        private void OnCadChanged()
        {
            if (_filling || cmbCad.SelectedIndex < 0) return;
            ImportInstance cad = _cads[cmbCad.SelectedIndex];
            if (cad.Id == _rawCad) return;
            _raw = null; _rawCad = ElementId.InvalidElementId; _layers.Clear(); _net = null;
            FillLayerRows(); FillTables();
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    WaterRawData r = CadWaterService.LoadFromCadLink(_doc, cad, false, true);
                    if (r.Lines.Count + r.Polys.Count == 0) return;
                    List<WaterLayerInfo> ly = CadWaterService.AnalyzeLayers(r);
                    BeginInvoke((MethodInvoker)(() => { _raw = r; _rawCad = cad.Id; _layers = ly; FillLayerRows(); }));
                }
                catch { }
            });
        }

        // =============================== LAYER -> HỆ ===============================
        private void FillLayerRows()
        {
            _layerStack.SuspendLayout();
            try
            {
                foreach (LayerRow r in _rows) r.Box.Dispose();
                _rows.Clear();
                _layerStack.Controls.Clear(); _layerStack.RowStyles.Clear(); _layerStack.RowCount = 0;
                foreach (WaterLayerInfo li in _layers.Where(l => l.Suggested)) AddLayerRow(li, true);
                cmbAddLayer.Items.Clear();
                cmbAddLayer.Items.Add("+ Chọn thêm layer nét ống...");
                foreach (WaterLayerInfo li in _layers.Where(l => !l.Suggested)) cmbAddLayer.Items.Add(li.Name);
                _filling = true; cmbAddLayer.SelectedIndex = 0; _filling = false;
                lblLayerHint.Text = _layers.Count == 0
                    ? "Bấm [Quét Toàn Bộ CAD]: tool tự tìm layer có ghi chú size ống (lần đầu đọc DWG mất vài chục giây)."
                    : _rows.Count == 0 ? "Không tìm thấy layer nào có ghi chú size. Chọn tay ở ô \"Thêm layer khác\"."
                    : "Layer có ghi chú size được chọn sẵn. Bỏ tick layer không phải ống cấp nước.";
            }
            finally { _layerStack.ResumeLayout(); }
            LayoutSide();
        }

        private void AddLayerRow(WaterLayerInfo li, bool check)
        {
            LayerRow r = new LayerRow { Info = li };
            r.Box = Stack(); r.Box.AutoSize = true; r.Box.AutoSizeMode = AutoSizeMode.GrowAndShrink; r.Box.Dock = DockStyle.None; r.Box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            r.Box.Margin = new Padding(0, 4, 0, 6);
            r.Chk = new CheckBox(); r.Chk.Text = li.Name; r.Chk.Checked = check; r.Chk.AutoSize = true; r.Chk.Font = HDToolTheme.BodyBold; r.Chk.Margin = new Padding(0, 2, 0, 0);
            r.Chk.BackColor = HDToolTheme.Surface; r.Chk.ForeColor = HDToolTheme.Text;
            r.Cap = new WinForms.Label(); r.Cap.AutoSize = true; r.Cap.Font = HDToolTheme.Caption; r.Cap.ForeColor = HDToolTheme.Text3; r.Cap.Margin = new Padding(20, 0, 0, 2);
            r.Sys = Combo(); r.Sys.FlatStyle = FlatStyle.Flat; r.Sys.BackColor = HDToolTheme.Input; r.Sys.ForeColor = HDToolTheme.Text; r.Sys.Margin = new Padding(20, 2, 0, 2);
            foreach (PipingSystemType st in _systems) r.Sys.Items.Add(st.Name);
            if (r.Sys.Items.Count > 0) r.Sys.SelectedIndex = RememberedSysIndex(li);
            Put(r.Box, r.Chk); Put(r.Box, r.Cap); Put(r.Box, r.Sys);
            Put(_layerStack, r.Box);
            _rows.Add(r);
            UpdateLayerCap(r);
            r.Chk.CheckedChanged += (s_, e_) => { UpdateLayerCap(r); Recognize(); };
            r.Sys.SelectedIndexChanged += (s_, e_) => { if (!_filling && r.Sys.SelectedIndex >= 0) RememberSys(r.Info, r.Sys.SelectedItem.ToString()); UpdateLayerCap(r); Recognize(); };
        }

        private void UpdateLayerCap(LayerRow r)
        {
            int n = _net == null ? -1 : _net.Live.Count(p => p.Layer == r.Info.Name);
            r.Cap.Text = (r.Sys.SelectedIndex >= 0 ? SysShort(r.Sys.SelectedIndex) : "?") + " · " + r.Info.Lines + " nét · " + r.Info.SizeHits + " ghi chú size" + (n >= 0 && r.Chk.Checked ? " · " + n + " đoạn dựng" : "");
            r.Chk.ForeColor = r.Chk.Checked ? HDToolTheme.Text : HDToolTheme.Text3;
        }

        private void AddLayerFromCombo()
        {
            if (_filling || cmbAddLayer.SelectedIndex <= 0) return;
            string name = cmbAddLayer.SelectedItem.ToString();
            WaterLayerInfo li = _layers.FirstOrDefault(l => l.Name == name);
            if (li == null) return;
            _filling = true; cmbAddLayer.Items.RemoveAt(cmbAddLayer.SelectedIndex); cmbAddLayer.SelectedIndex = 0; _filling = false;
            AddLayerRow(li, true);
            LayoutSide();
            Recognize();
        }

        private Dictionary<string, int> LayerMap()
        {
            Dictionary<string, int> m = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (LayerRow r in _rows) if (r.Chk.Checked && r.Sys.SelectedIndex >= 0) m[r.Info.Name] = r.Sys.SelectedIndex;
            return m;
        }

        // =============================== QUÉT ===============================
        /// <param name="mode">0 = toàn bộ, 1 = khoanh vùng, 2 = pick 1 tuyến (cả nhóm nét liền)</param>
        private void Scan(int mode)
        {
            if (_busy) return;
            if (cmbCad.SelectedIndex < 0) { SetStatus("Chưa có CAD Link. Bấm [Pick CAD] để chọn.", true); return; }
            ImportInstance cad = _cads[cmbCad.SelectedIndex];
            bool needRead = _raw == null || _rawCad != cad.Id;
            _busy = true;
            SetStatus(needRead ? "Đang đọc bản vẽ CAD (lần đầu mất vài chục giây)..." : "Đang quét...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                bool hidden = false;
                try
                {
                    WaterRawData raw = _raw; List<WaterLayerInfo> ly = _layers;
                    if (needRead)
                    {
                        raw = CadWaterService.LoadFromCadLink(_doc, cad, false);
                        if (raw.Lines.Count + raw.Polys.Count == 0)
                        {
                            string st = raw.Status;
                            BeginInvoke((MethodInvoker)(() => SetStatus("Không đọc được nét CAD: " + st, true)));
                            return;
                        }
                        ly = CadWaterService.AnalyzeLayers(raw);
                    }
                    double[] box = null; GasP? pick = null;
                    if (mode == 1)
                    {
                        BeginInvoke((MethodInvoker)(() => Hide())); hidden = true;
                        PickedBox pb = _uidoc.Selection.PickBox(PickBoxStyle.Crossing, "Kéo khung bao vùng ống cấp nước cần dựng:");
                        box = new[] { Math.Min(pb.Min.X, pb.Max.X) * 304.8, Math.Min(pb.Min.Y, pb.Max.Y) * 304.8, Math.Max(pb.Min.X, pb.Max.X) * 304.8, Math.Max(pb.Min.Y, pb.Max.Y) * 304.8 };
                    }
                    else if (mode == 2)
                    {
                        BeginInvoke((MethodInvoker)(() => Hide())); hidden = true;
                        XYZ gp = null;
                        try { Reference r = _uidoc.Selection.PickObject(ObjectType.PointOnElement, "Click vào 1 nét ống cấp nước trên CAD Link:"); if (r != null) gp = r.GlobalPoint; }
                        catch (Autodesk.Revit.Exceptions.OperationCanceledException) { throw; }
                        catch { }
                        if (gp == null) gp = _uidoc.Selection.PickPoint("Click vào 1 nét ống cấp nước trên CAD Link:");
                        pick = new GasP(gp.X * 304.8, gp.Y * 304.8);
                    }
                    BeginInvoke((MethodInvoker)(() =>
                    {
                        if (needRead) { _raw = raw; _rawCad = cad.Id; _layers = ly; FillLayerRows(); }
                        _lastBox = box; _lastPick = pick;
                        Recognize();
                        if (_net != null) CadGasBuilder.WriteLog("CadWater_scan.log", "HDTOOL - Quét ống cấp nước " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + _raw.Status + "\r\n" + CadWaterService.Describe(_net));
                    }));
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { BeginInvoke((MethodInvoker)(() => SetStatus("Đã huỷ chọn.", false))); }
                catch (Exception ex) { BeginInvoke((MethodInvoker)(() => SetStatus("Lỗi quét: " + ex.Message, true))); }
                finally
                {
                    _busy = false;
                    BeginInvoke((MethodInvoker)(() => { if (hidden) { Show(); Activate(); } UpdateStatus(); }));
                }
            });
        }

        /// <summary>Nhận diện lại (không cần Revit API) theo layer đang tick, giữ size chọn tay / đầu ống đã tick nếu trùng vị trí.</summary>
        private void Recognize()
        {
            if (_filling || _raw == null) return;
            Dictionary<string, int> map = LayerMap();
            WaterNetwork old = _net;
            WaterNetwork net = CadWaterService.Recognize(_raw, map, _lastBox, _lastPick);
            if (old != null)
            {
                bool changed = false;
                foreach (WPiece p in old.Pieces.Where(x => !string.IsNullOrEmpty(x.Manual)))
                {
                    WPiece q = net.Pieces.FirstOrDefault(x => GasP.Dist(x.A, p.A) < 1 && GasP.Dist(x.B, p.B) < 1);
                    if (q != null) { q.Manual = p.Manual; changed = true; }
                }
                foreach (WEnd e in old.Ends)
                {
                    WEnd f = net.Ends.FirstOrDefault(x => GasP.Dist(x.N.P, e.N.P) < 1);
                    if (f != null && e.UserSet) { f.Tick = e.Tick; f.ElevMm = e.ElevMm; f.Elbow = e.Elbow; f.ElbowDir = e.ElbowDir; f.UserSet = true; }
                }
                if (changed) CadWaterService.Finish(net);
            }
            _net = net; _builtOnce = false;
            canvas.Network = net; canvas.SelectedPiece = -1; canvas.Picked.Clear();
            FillTables();
            canvas.Fit();
            foreach (LayerRow r in _rows) UpdateLayerCap(r);
            lblDiag.Text = string.Format("{0} · {1} ghi chú size · {2} mũi tên · {3} block côn · {4} block van{5}",
                _raw.Status, net.SizeTexts.Count, net.Leaders.Count, net.Reducers.Count, net.Valves.Count,
                _lastBox != null ? " · vùng chọn" : _lastPick.HasValue ? " · 1 tuyến pick" : "");
        }

        // =============================== BẢNG ===============================
        private List<WPiece> Missing() { return _net == null ? new List<WPiece>() : _net.Live.Where(p => string.IsNullOrEmpty(p.Eff)).ToList(); }

        private void FillTables()
        {
            _filling = true;
            try
            {
                gridMap.Rows.Clear(); gridRuns.Rows.Clear(); gridEnds.Rows.Clear(); gridWarn.Rows.Clear();
                if (_net == null)
                {
                    foreach (HDToolKpiCard k in new[] { kPieces, kLen, kFit, kDrop, kErr }) k.Value = "—";
                    segTab.SetItemText(0, "Ghi chú (0)"); segTab.SetItemText(1, "Đoạn ống (0)"); segTab.SetItemText(2, "Đầu ống (0)"); segTab.SetItemText(3, "Cảnh báo (0)"); FitSeg(segTab);
                    lblSub.Text = "Chưa quét CAD";
                    canvas.Network = null; canvas.Invalidate();
                    UpdateSum(); return;
                }
                List<WPiece> live = _net.Live.ToList();

                // Ghi chú -> ống
                int badMap = 0;
                foreach (IGrouping<string, WPiece> g in live.Where(p => !string.IsNullOrEmpty(p.Eff)).GroupBy(p => p.Eff).OrderBy(g => CadWaterService.IsDn(g.Key)).ThenBy(g => CadWaterService.SizeNum(g.Key)))
                {
                    bool ok; string info = SizeInfo(g.Key, out ok);
                    string notes = string.Join(", ", g.Where(p => !string.IsNullOrEmpty(p.Note)).Select(p => p.Note).Distinct().Take(3).ToArray());
                    int row = gridMap.Rows.Add(g.Key + (notes.Length > 0 ? "  (" + notes + ")" : ""), g.Count(), info);
                    if (!ok) { gridMap.Rows[row].DefaultCellStyle.BackColor = HDToolTheme.ErrSoft; badMap++; }
                }
                int miss = live.Count(p => string.IsNullOrEmpty(p.Eff));
                if (miss > 0) { int row = gridMap.Rows.Add("(chưa có size)", miss, "Chọn size ở bảng Đoạn ống"); gridMap.Rows[row].DefaultCellStyle.BackColor = HDToolTheme.ErrSoft; }

                // Đoạn ống (dựng trước, xám sau)
                HashSet<WNode> conf = new HashSet<WNode>(_net.Conflicts);
                foreach (WPiece p in _net.Pieces.OrderBy(x => x.Gray).ThenBy(x => x.Id))
                {
                    string sz = string.IsNullOrEmpty(p.Eff) ? NONE : p.Eff;
                    DataGridViewComboBoxColumn cc = (DataGridViewComboBoxColumn)gridRuns.Columns[3];
                    if (!cc.Items.Contains(sz)) cc.Items.Add(sz);
                    int row = gridRuns.Rows.Add(!p.Gray, (p.Id + 1).ToString(), SysShort(p.Sys), sz, (p.Len / 1000.0).ToString("0.00", CultureInfo.InvariantCulture), p.Gray ? "Không dựng" : ShortSrc(p));
                    DataGridViewRow gr = gridRuns.Rows[row]; gr.Tag = p.Id;
                    gr.Cells[2].Style.ForeColor = SysColor(p.Sys);
                    if (p.Gray) gr.DefaultCellStyle.ForeColor = HDToolTheme.Text3;
                    else if (string.IsNullOrEmpty(p.Eff)) { gr.DefaultCellStyle.BackColor = HDToolTheme.ErrSoft; gr.Cells[5].Style.ForeColor = HDToolTheme.Err; }
                    else if (conf.Contains(p.N1) || conf.Contains(p.N2)) { gr.DefaultCellStyle.BackColor = HDToolTheme.ErrSoft; gr.Cells[5].Value = "Đổi size không côn"; }
                    else if (p.Lvl == 6 && string.IsNullOrEmpty(p.Manual) && string.IsNullOrEmpty(p.Size)) gr.DefaultCellStyle.BackColor = HDToolTheme.WarnSoft;
                }

                // Đầu ống
                for (int i = 0; i < _net.Ends.Count; i++)
                {
                    WEnd e = _net.Ends[i];
                    bool up = e.ElevMm > canvas.ElevationMm;
                    int row = gridEnds.Rows.Add(e.Tick, SysShort(e.P.Sys),
                        (string.IsNullOrEmpty(e.P.Eff) ? "?" : e.P.Eff) + (e.Short ? " ngắn" : ""),
                        e.Tick ? e.ElevMm.ToString("0", CultureInfo.InvariantCulture) : "",
                        e.Tick ? (up ? "▲ Lên" : "▼ Xuống") : "",
                        e.Tick && e.Elbow, DirText(e.ElbowDir));
                    DataGridViewRow gr = gridEnds.Rows[row]; gr.Tag = i;
                    gr.Cells[1].Style.ForeColor = SysColor(e.P.Sys);
                    if (e.Tick)
                    {
                        gr.DefaultCellStyle.BackColor = HDToolTheme.AccentSoft;
                        gr.Cells[4].Style.ForeColor = up ? DColor.FromArgb(0, 122, 255) : DColor.FromArgb(234, 88, 12);
                        gr.Cells[4].Style.Font = HDToolTheme.BodyBold;
                    }
                    if (canvas.Picked.Contains(e)) gr.Cells[0].Style.BackColor = DColor.FromArgb(255, 214, 153);
                    gr.Cells[3].ReadOnly = !e.Tick;
                    gr.Cells[5].ReadOnly = !e.Tick;
                    gr.Cells[6].ReadOnly = !e.Tick || !e.Elbow;
                    if (!e.Tick || !e.Elbow) gr.Cells[6].Style.ForeColor = HDToolTheme.Text3;
                    if (e.Short) gr.Cells[2].Style.ForeColor = HDToolTheme.Warn;
                }
                UpdatePickBar();

                // Cảnh báo
                foreach (WPiece p in live.Where(x => string.IsNullOrEmpty(x.Eff)))
                    Warn("Lỗi", HDToolTheme.Err, string.Format(CultureInfo.InvariantCulture, "Đoạn {0} ({1:0}mm) chưa có size - chọn ở bảng Đoạn ống.", p.Id + 1, p.Len));
                foreach (WNode n in _net.Conflicts)
                    Warn("Lỗi", HDToolTheme.Err, string.Format("Đổi size {0} → {1} trên đoạn thẳng nhưng CAD không có block côn (gần đoạn {2}). Tool sẽ đặt côn khi dựng, nên kiểm tra lại.", n.Pcs[0].Eff, n.Pcs[1].Eff, n.Pcs[0].Id + 1));
                if (badMap > 0) Warn("Lỗi", HDToolTheme.Err, badMap + " size không có trong Routing Preferences của Pipe Type đã chọn (dòng đỏ ở bảng Ghi chú).");
                foreach (WPiece p in live.Where(x => x.Lvl == 6 && string.IsNullOrEmpty(x.Manual) && string.IsNullOrEmpty(x.Size)))
                    Warn("Kiểm tra", HDToolTheme.Warn, string.Format("Đoạn {0}: size {1} lấy từ ống chính sang nhánh tê (không có ghi chú riêng).", p.Id + 1, p.Eff));
                foreach (WEnd e in _net.Ends.Where(x => x.Short))
                    Warn("Kiểm tra", HDToolTheme.Warn, string.Format(CultureInfo.InvariantCulture, "Đoạn cụt ngắn {0:0}mm ở đầu ống (đoạn {1}) - {2}.", e.P.Len, e.P.Id + 1, swExtend.Checked ? "tự kéo dài đủ đặt cút khi dựng" : "bật \"Kéo dài đoạn cụt ngắn\" nếu thiếu chỗ đặt cút"));
                if (_net.Crosses.Count > 0) Warn("Thông tin", HDToolTheme.Text2, _net.Crosses.Count + " chỗ ống giao nhau không có điểm nối: dựng đi vượt cùng cao độ, không nối.");
                int ng = _net.Pieces.Where(p => p.Gray).Select(p => p.Group).Distinct().Count();
                if (ng > 0) Warn("Thông tin", HDToolTheme.Text2, ng + " nhóm nét không có ghi chú / côn / van → coi là nét kiến trúc, không dựng (tick cột Dựng ở bảng Đoạn ống để bật lại).");
                if (_net.UnusedTexts > 0) Warn("Thông tin", HDToolTheme.Text2, _net.UnusedTexts + " ghi chú size không nằm gần ống nào.");
                if (_net.Valves.Count > 0 && SelectedValve == null) Warn("Kiểm tra", HDToolTheme.Warn, _net.Valves.Count + " block van CAD nhưng chưa chọn family van.");

                // KPI
                int drops = _net.Ends.Count(e => e.Tick);
                int errs = miss + _net.Conflicts.Count;
                kPieces.Value = live.Count.ToString();
                kLen.Value = (live.Sum(p => p.Len) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);
                kFit.Value = CadWaterService.CountElbows(_net) + "·" + CadWaterService.CountTees(_net) + "·" + CadWaterService.CountReducers(_net);
                kDrop.Value = drops.ToString(); kDrop.Unit = "/ " + _net.Ends.Count + " đầu";
                kErr.KpiColor = errs > 0 ? HDToolTheme.Err : HDToolTheme.Ok; kErr.Value = errs.ToString();
                foreach (HDToolKpiCard k in new[] { kDrop, kErr }) k.Invalidate();
                segTab.SetItemText(0, "Ghi chú (" + gridMap.Rows.Count + ")"); segTab.SetItemText(1, "Đoạn ống (" + live.Count + ")");
                segTab.SetItemText(2, "Đầu ống (" + _net.Ends.Count + ")"); segTab.SetItemText(3, "Cảnh báo (" + gridWarn.Rows.Count + ")"); FitSeg(segTab);
                lblSub.Text = string.Format("{0} đoạn dựng · {1} layer · {2} van · {3} giao vượt · bấm vào ống để xem dòng tương ứng", live.Count, live.Select(p => p.Layer).Distinct().Count(), _net.Valves.Count(v => !v.Piece.Gray), _net.Crosses.Count);
                UpdateSum();
            }
            finally { _filling = false; }
            canvas.Invalidate();
            UpdateStatus();
        }

        private static string ShortSrc(WPiece p)
        {
            string s = p.SrcText;
            switch (s)
            {
                case "Mũi tên ghi chú": return "Mũi tên";
                case "Mũi tên ghi chú van": return "Mũi tên (van)";
                case "Chữ trên thân ống": return "Chữ trên thân";
                case "Chữ cạnh đầu ống": return "Chữ cạnh đầu";
                case "Lan truyền thẳng": return "Lan thẳng";
                case "Lan sang nhánh T": return "Lan sang nhánh T";
                default: return s;
            }
        }

        private void Warn(string level, DColor c, string text)
        {
            int row = gridWarn.Rows.Add(level, text);
            gridWarn.Rows[row].Cells[0].Style.ForeColor = c;
            gridWarn.Rows[row].Cells[0].Style.Font = HDToolTheme.BodyBold;
        }

        private void UpdateSum()
        {
            if (lblSum == null) return;
            lblSum.ForeColor = HDToolTheme.Text2;
            if (_net == null) { lblSum.Text = "Chưa có dữ liệu. Chọn CAD Link rồi bấm [Quét Toàn Bộ CAD]."; return; }
            switch (segTab.SelectedIndex)
            {
                case 0: lblSum.Text = "Ghi chú D·· ghép ống PPR theo đường kính ngoài, DN·· ghép ống thép theo size danh định. Đổi Pipe Type ở thẻ \"Loại ống & van\"."; break;
                case 1: lblSum.Text = "Đỏ = chưa có size (chọn ở cột Size) · vàng = size lấy từ ống chính sang nhánh tê · bỏ tick Dựng để bỏ cả nhóm nét. Shift / Ctrl + bấm: chọn nhiều dòng, bấm ô tích hoặc phím cách: tích / bỏ cả vùng, chuột phải: đặt Size hàng loạt."; break;
                case 2: lblSum.Text = "Bật [Chọn trục đứng] trên mặt bằng: bấm đầu ống để tích, kéo khung để quét chọn nhiều điểm. Cao độ đầu (so với tầng) lớn hơn ống ngang = trục đi lên, nhỏ hơn = đi xuống. Tích Cút để sinh cút ở chân trục theo Hướng cút, hoặc bấm thẳng đầu trục đứng trên mặt bằng để sinh / bỏ cút (chuột phải: hướng cút). Shift / Ctrl + bấm: chọn nhiều dòng rồi tích / bỏ cả vùng."; break;
                default: lblSum.Text = "Lỗi phải xử lý trước khi dựng; mục Kiểm tra và Thông tin không chặn nút Dựng."; break;
            }
        }

        private void GridRuns_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0 || _net == null) return;
            int id = (int)gridRuns.Rows[e.RowIndex].Tag;
            WPiece p = _net.Pieces[id];
            if (e.ColumnIndex == 0)
            {
                bool on = Convert.ToBoolean(gridRuns.Rows[e.RowIndex].Cells[0].Value);
                CadWaterService.SetGroupGray(_net, p.Group, !on);
            }
            else if (e.ColumnIndex == 3)
            {
                string v = Convert.ToString(gridRuns.Rows[e.RowIndex].Cells[3].Value);
                if (v == NONE) v = "";
                p.Manual = v == p.Size ? "" : v;
                CadWaterService.Finish(_net);
            }
            else return;
            HDToolGridMulti.Defer(this, () => { FillTables(); SelectPieceRow(id); });   // gộp khi tích / đặt size hàng loạt
        }

        private void GridEnds_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0 || _net == null) return;
            int i = (int)gridEnds.Rows[e.RowIndex].Tag;
            if (i < 0 || i >= _net.Ends.Count) return;
            WEnd en = _net.Ends[i]; en.UserSet = true;
            DataGridViewRow r = gridEnds.Rows[e.RowIndex];
            if (e.ColumnIndex == 0)
            {
                en.Tick = Convert.ToBoolean(r.Cells[0].Value);
                double d;
                if (en.Tick && TryNum(txtPickEl, out d)) en.ElevMm = d;
                if (!en.Tick) canvas.Picked.Remove(en);
            }
            else if (e.ColumnIndex == 3)
            {
                double v;
                if (double.TryParse(Convert.ToString(r.Cells[3].Value).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) en.ElevMm = v;
            }
            else if (e.ColumnIndex == 5) en.Elbow = en.Tick && Convert.ToBoolean(r.Cells[5].Value);
            else if (e.ColumnIndex == 6) en.ElbowDir = DirOf(Convert.ToString(r.Cells[6].Value));
            else return;
            int keep = e.RowIndex;
            HDToolGridMulti.Defer(this, () =>
            {
                FillTables();
                if (keep < gridEnds.Rows.Count) { _filling = true; try { gridEnds.CurrentCell = gridEnds.Rows[keep].Cells[0]; } catch { } finally { _filling = false; } }
            });
        }

        // ===== V142: trục đứng chọn tay + cút chân =====
        private static readonly char[] DirKeys = { 'E', 'W', 'N', 'S' };
        private static string DirText(char c) { return c == 'W' ? "← Tây" : c == 'N' ? "↑ Bắc" : c == 'S' ? "↓ Nam" : "→ Đông"; }
        private static char DirOf(string s) { foreach (char c in DirKeys) if (DirText(c) == s) return c; return 'E'; }

        /// <summary>Các điểm đang áp: điểm đã quét chọn, nếu chưa quét thì mọi trục đứng đã tích.</summary>
        private List<WEnd> PickTargets(bool includeUnticked)
        {
            if (_net == null) return new List<WEnd>();
            List<WEnd> l = _net.Ends.Where(e => canvas.Picked.Contains(e)).ToList();
            if (l.Count == 0) l = _net.Ends.Where(e => e.Tick).ToList();
            return includeUnticked ? l : l.Where(e => e.Tick).ToList();
        }

        /// <summary>0 = áp cao độ, 1 = sinh cút chân, 2 = bỏ cút, 3 = bỏ trục đứng.</summary>
        private void ApplyPick(int what)
        {
            if (_net == null) return;
            double el = 0;
            if (what == 0 && !TryNum(txtPickEl, out el)) { SetStatus("Nhập cao độ đầu trục đứng (mm, so với tầng).", true); return; }
            List<WEnd> l = PickTargets(what == 0);
            if (l.Count == 0) { SetStatus("Chưa có trục đứng nào: bật [Chọn trục đứng] rồi bấm / quét chọn đầu ống.", true); return; }
            foreach (WEnd e in l)
            {
                e.UserSet = true;
                if (what == 0) { e.Tick = true; e.ElevMm = el; }
                else if (what == 1) e.Elbow = true;
                else if (what == 2) e.Elbow = false;
                else { e.Tick = false; e.Elbow = false; canvas.Picked.Remove(e); }
            }
            FillTables();
        }

        private void UpdatePickBar()
        {
            if (lblPick == null) return;
            int n = canvas.Picked.Count;
            lblPick.Text = n > 0 ? "Đã quét chọn " + n + " điểm" : "Chưa quét chọn (áp cho mọi trục đứng đã tích)";
            lblPick.ForeColor = n > 0 ? DColor.FromArgb(234, 88, 12) : HDToolTheme.Text2;
        }

        /// <summary>Dòng bảng Đoạn ống -> zoom canvas tới ống đó và cho nhấp nháy. force = người dùng bấm chuột (luôn nhấp nháy lại).</summary>
        private void FocusRunRow(int row, bool force)
        {
            if (_net == null || row < 0 || row >= gridRuns.Rows.Count || !(gridRuns.Rows[row].Tag is int)) return;
            FocusPiece((int)gridRuns.Rows[row].Tag, force);
        }

        private void FocusEndRow(int row, bool force)
        {
            if (_net == null || row < 0 || row >= gridEnds.Rows.Count || !(gridEnds.Rows[row].Tag is int)) return;
            int i = (int)gridEnds.Rows[row].Tag;
            if (i >= 0 && i < _net.Ends.Count) FocusPiece(_net.Ends[i].P.Id, force);
        }

        private void FocusPiece(int id, bool force)
        {
            if (!force && id == canvas.SelectedPiece) return;
            canvas.SelectedPiece = id; canvas.FocusPiece(id); canvas.Flash();
        }

        private void SelectPieceRow(int id)
        {
            if (segTab.SelectedIndex != 1) segTab.SelectedIndex = 1;
            _filling = true;
            try
            {
                foreach (DataGridViewRow r in gridRuns.Rows)
                    if (r.Tag is int && (int)r.Tag == id)
                    {
                        gridRuns.ClearSelection(); r.Selected = true; gridRuns.FirstDisplayedScrollingRowIndex = Math.Max(0, r.Index - 2); gridRuns.CurrentCell = r.Cells[1];
                        break;
                    }
            }
            catch { }
            finally { _filling = false; }
            canvas.SelectedPiece = id; canvas.Invalidate();
        }

        // =============================== TRẠNG THÁI / DỰNG ===============================
        private static bool TryNum(TextBox t, out double v)
        {
            return double.TryParse(t.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        private void SetStatus(string s, bool warn)
        {
            lblStatus.Text = "● " + s;
            lblStatus.ForeColor = warn ? HDToolTheme.Err : HDToolTheme.Ok;
            lblStatus.BackColor = warn ? HDToolTheme.ErrSoft : HDToolTheme.OkSoft;
        }

        private void UpdateStatus()
        {
            double v; bool ok = TryNum(txtElev, out v);
            lblElevReq.Text = ok ? "mm" : "mm · chưa nhập (ví dụ 2900)";
            lblElevReq.ForeColor = ok ? HDToolTheme.Text3 : HDToolTheme.Err;
            txtElev.BackColor = ok ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            int live = _net == null ? 0 : _net.Live.Count();
            int miss = Missing().Count;
            bool needPpr = _net != null && _net.Live.Any(p => !string.IsNullOrEmpty(p.Eff) && !CadWaterService.IsDn(p.Eff));
            bool needSteel = _net != null && _net.Live.Any(p => CadWaterService.IsDn(p.Eff));
            bool typeOk = (!needPpr || cmbPpr.SelectedIndex > 0) && (!needSteel || cmbSteel.SelectedIndex > 0);
            steps.Current = live == 0 ? 0 : miss > 0 ? 1 : (!ok || !typeOk) ? 2 : _builtOnce ? 4 : 3;
            btnBuild.Enabled = live > 0 && miss == 0 && ok && typeOk && !_busy && cmbLevel.SelectedIndex >= 0;
            if (_busy) return;
            if (_net == null) SetStatus("Sẵn sàng. Chọn CAD Link, bấm [Quét Toàn Bộ CAD].", false);
            else if (live == 0) SetStatus("Không có nét ống nào để dựng trên layer đã tick.", true);
            else if (miss > 0) SetStatus("Còn " + miss + " đoạn ống chưa có size (dòng đỏ): chọn ở cột Size bảng Đoạn ống.", true);
            else if (!typeOk) SetStatus("Chọn Pipe Type cho ghi chú " + (needSteel && cmbSteel.SelectedIndex <= 0 ? "DN·· (ống thép)" : "D·· (ống PPR)") + ".", true);
            else if (!ok) SetStatus("Nhập cao độ tim ống ngang so với tầng (mm) để bật nút Dựng.", true);
            else SetStatus("Sẵn sàng dựng " + live + " đoạn ống, " + _net.Ends.Count(e => e.Tick) + " trục đứng (" + _net.Ends.Count(e => e.Tick && e.Elbow) + " cút chân).", false);
        }

        private void Build()
        {
            if (_net == null || _busy) return;
            double elev; if (!TryNum(txtElev, out elev)) { UpdateStatus(); return; }
            if (cmbLevel.SelectedIndex < 0) { SetStatus("Chưa chọn tầng.", true); return; }
            if (_builtOnce)
            {
                TaskDialog td = new TaskDialog("HDTOOL - Dựng ống cấp nước");
                td.MainInstruction = "Kết quả quét này đã được dựng 1 lần.";
                td.MainContent = "Dựng thêm sẽ tạo một lớp ống chồng lên ống cũ.";
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Huỷ, không dựng chồng");
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Vẫn dựng thêm một lớp");
                if (td.Show() != TaskDialogResult.CommandLink2) return;
            }
            WaterBuildOptions o = new WaterBuildOptions();
            o.LevelId = _levels[cmbLevel.SelectedIndex].Id;
            o.ElevMm = elev;
            o.PprTypeId = cmbPpr.SelectedIndex > 0 ? _pipeTypes[cmbPpr.SelectedIndex - 1].Id : ElementId.InvalidElementId;
            o.SteelTypeId = cmbSteel.SelectedIndex > 0 ? _pipeTypes[cmbSteel.SelectedIndex - 1].Id : ElementId.InvalidElementId;
            List<PipingSystemType> sys = _systems.ToList();
            o.SystemOf = i => i >= 0 && i < sys.Count ? sys[i].Id : ElementId.InvalidElementId;
            o.Valve = SelectedValve;
            o.PlaceValves = swValve.Checked;
            o.ExtendShort = swExtend.Checked;
            WaterNetwork net = _net;
            _busy = true; btnBuild.Enabled = false; btnBuild.Text = "Đang dựng...";
            SetStatus("Đang dựng mô hình...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                WaterBuildResult res = null;
                try { res = CadWaterBuilder.Build(_doc, net, o); }
                catch (Exception ex) { res = new WaterBuildResult(); res.Failures.Add("Lỗi: " + ex.Message); }
                finally
                {
                    _busy = false;
                    BeginInvoke((MethodInvoker)(() => { btnBuild.Text = "Dựng Mô Hình Revit 3D"; UpdateStatus(); }));
                }
                if (res.Pipes > 0) _builtOnce = true;
                string msg = string.Format("Ống: {0} · Cút: {1} · Tê: {2} · Côn: {3} · Chữ thập: {4}\nVan: {5} · Trục đứng: {6} · Cút chân trục: {10} · Đoạn cụt kéo dài: {7}\nCao độ ống ngang {8} mm so với tầng.\nChưa dựng được / cần kiểm tra: {9}.",
                    res.Pipes, res.Elbows, res.Tees, res.Transitions, res.Crosses, res.Valves, res.Drops, res.Extended, elev.ToString("0", CultureInfo.InvariantCulture), res.Failures.Count, res.FootElbows);
                TaskDialog d = new TaskDialog("HDTOOL - Dựng ống cấp nước xong");
                d.MainInstruction = res.Pipes > 0 ? "Đã dựng hệ thống ống cấp nước." : "Chưa dựng được ống nào.";
                d.MainContent = msg;
                if (res.Failures.Count > 0) d.ExpandedContent = string.Join("\n", res.Failures.Take(40).ToArray()) + (res.Failures.Count > 40 ? "\n..." : "") + "\n\nNhật ký: %LOCALAPPDATA%\\HDTOOL\\Logs\\CadWater_build.log";
                d.Show();
            });
        }
    }
}
