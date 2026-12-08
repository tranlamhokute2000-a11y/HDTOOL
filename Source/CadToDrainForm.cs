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
using Form = System.Windows.Forms.Form;
using Control = System.Windows.Forms.Control;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using DColor = System.Drawing.Color;

namespace HDTool
{
    /// <summary>
    /// Dựng Ống Thoát Nước Từ CAD (Version 148): nét đơn CAD = tim ống, layer -> hệ SP / WP / RWP / VP; size theo ghi chú như cấp nước.
    /// Mỗi cụm: người dùng chỉ điểm cao nhất (nhập cao độ ĐÁY ống so với tầng) + điểm cuối; hướng chảy tự suy về điểm cuối, sai thì đảo cục bộ.
    /// Độ dốc chung, sửa từng đoạn. VP dựng phẳng. Đầu thoát: ống đứng tim đúng đầu ống CAD, 2 chếch 45° + bù 50mm; Thoát sàn nối xi phông.
    /// </summary>
    public class CadToDrainForm : HDToolBaseForm
    {
        private UIDocument _uidoc;
        private Document _doc;
        private List<ImportInstance> _cads = new List<ImportInstance>();
        private List<PipeType> _pipeTypes = new List<PipeType>();
        private Dictionary<ElementId, List<double[]>> _typeSizes = new Dictionary<ElementId, List<double[]>>();
        private List<PipingSystemType> _systems = new List<PipingSystemType>();
        private List<Level> _levels = new List<Level>();
        private List<FamilySymbol> _traps = new List<FamilySymbol>();
        private WaterRawData _raw; private ElementId _rawCad = ElementId.InvalidElementId;
        private List<WaterLayerInfo> _layers = new List<WaterLayerInfo>();
        private Dictionary<string, int> _guess = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private WaterNetwork _net;
        private DrainModel _model;
        private double[] _lastBox; private GasP? _lastPick;
        private bool _builtOnce, _busy, _filling;
        private double _lastHigh = -300;
        private const string NONE = "-- chọn --";
        private static readonly string[] StdSizes = { "DN32", "DN40", "DN50", "DN65", "DN80", "DN100", "DN125", "DN150", "DN200" };
        private static readonly int[] FixOrder = { CadDrainService.FIX_SAN, CadDrainService.FIX_XI, CadDrainService.FIX_TIEU, CadDrainService.FIX_LAVABO, CadDrainService.FIX_BEP, CadDrainService.FIX_GIAT, CadDrainService.FIX_DEV, CadDrainService.FIX_NONE };

        private class LayerRow { public WaterLayerInfo Info; public CheckBox Chk; public ComboBox Sys; public WinForms.Label Cap; public TableLayoutPanel Box; }
        private readonly List<LayerRow> _rows = new List<LayerRow>();

        private ComboBox cmbCad, cmbAddLayer, cmbType, cmbTrap, cmbClean, cmbLevel;
        private readonly ComboBox[] cmbSys = new ComboBox[4];
        private TextBox txtSlope, txtTop, txtVp;
        private TableLayoutPanel _layerStack;
        private WinForms.Label lblDiag, lblSub, lblSum, lblStatus, lblLayerHint;
        private DataGridView gridMap, gridRuns, gridEnds, gridWarn;
        private CadDrainCanvas canvas;
        private FlowLayoutPanel fixBar;
        private readonly List<HDToolButton> _fixBtns = new List<HDToolButton>();
        private HDToolButton btnBuild;
        private HDToolStepBar steps;
        private HDToolSegmented segView, segMode, segTab;
        private HDToolKpiCard kPieces, kLen, kClus, kRiser, kErr;

        public CadToDrainForm(UIDocument uidoc)
        {
            _uidoc = uidoc; _doc = uidoc.Document;
            BuildUi();
            LoadRevitData();
        }

        public void UpdateContext(UIDocument uidoc)
        {
            if (uidoc == null || uidoc.Document.Equals(_doc)) return;
            _uidoc = uidoc; _doc = uidoc.Document; _raw = null; _net = null; _model = null; _layers.Clear();
            LoadRevitData(); FillTables();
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
            _wrapLabels.Add(l);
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

        private static WinForms.Label Group(string t)
        {
            WinForms.Label l = new WinForms.Label();
            l.Text = t.ToUpperInvariant(); l.AutoSize = true; l.UseMnemonic = false; l.Font = HDToolTheme.LabelFont; l.ForeColor = HDToolTheme.Text3;
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 2, 0, 6);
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
            c.DropDownWidth = 360;
            return c;
        }

        private static TextBox Num(string v)
        {
            TextBox t = new TextBox(); t.Width = 90; t.Text = v; t.Anchor = AnchorStyles.Left; t.Margin = new Padding(0, 2, 8, 2);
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

        private static FlowLayoutPanel Unit(TextBox t, string unit)
        {
            WinForms.Label u = new WinForms.Label(); u.AutoSize = true; u.Text = unit; u.ForeColor = HDToolTheme.Text3; u.Margin = new Padding(0, 6, 0, 0);
            FlowLayoutPanel f = new FlowLayoutPanel(); f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink; f.WrapContents = false; f.Margin = new Padding(0); f.Anchor = AnchorStyles.Left;
            f.Controls.Add(t); f.Controls.Add(u);
            return f;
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
            Text = "HDTOOL - Dựng Ống Thoát Nước Từ CAD";
            ClientSize = new Size(1500, 900);
            MinimumSize = new Size(1220, 780);
            StartPosition = FormStartPosition.CenterScreen;
            Font = HDToolTheme.Body;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 3; root.Margin = new Padding(0); root.Padding = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            Controls.Add(root);

            TableLayoutPanel bar = new TableLayoutPanel(); bar.Dock = DockStyle.Fill; bar.ColumnCount = 2; bar.RowCount = 1; bar.Margin = new Padding(0); bar.Padding = new Padding(0);
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 640));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            HDToolHeader head = new HDToolHeader();
            head.IconKey = "cad2drain"; head.Title = "Dựng Ống Thoát Nước Từ CAD";
            head.Subtitle = "Nét đơn CAD = tim ống · cao độ đáy theo điểm cao nhất + độ dốc · ESC để đóng · không khoá Revit";
            head.Chips = new string[0];
            head.Dock = DockStyle.Fill; head.Margin = new Padding(0);
            steps = new HDToolStepBar();
            steps.Steps = new string[] { "Quét CAD", "Điểm cao / cuối", "Kiểm tra", "Dựng mô hình" };
            steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0);
            bar.Controls.Add(head, 0, 0); bar.Controls.Add(steps, 1, 0);
            root.Controls.Add(bar, 0, 0);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0); body.Padding = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 1);

            // ================= Cột trái =================
            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0);
            _side.BackColor = HDToolTheme.Surface2;
            body.Controls.Add(_side, 0, 0);

            cmbCad = Combo();
            HDToolButton bPickCad = B("Pick CAD", false);
            HDToolCardPanel c1 = Card(Group("Nguồn CAD"), Row(cmbCad, bPickCad, false));

            _layerStack = Stack(); _layerStack.AutoSize = true; _layerStack.AutoSizeMode = AutoSizeMode.GrowAndShrink; _layerStack.Dock = DockStyle.None; _layerStack.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblLayerHint = Hint("Bấm [Quét Toàn Bộ CAD]: tool tự tìm layer ống thoát nước (có ghi chú size hoặc tên NB / NS / NK / NM / NV).");
            cmbAddLayer = Combo();
            HDToolButton bScan = B("Quét Toàn Bộ CAD", true); bScan.Height = 36; bScan.Anchor = AnchorStyles.Left | AnchorStyles.Right; bScan.Margin = new Padding(0, 10, 0, 4);
            HDToolButton bPick = B("Pick chọn tuyến", false), bBox = B("Quét vùng (Box)", false);
            lblDiag = Hint("Chưa quét."); lblDiag.ForeColor = HDToolTheme.Text2; lblDiag.Margin = new Padding(0, 8, 0, 0);
            HDToolCardPanel c2 = Card(Group("Layer ống → Hệ thoát nước"), lblLayerHint, _layerStack, Field(Cap("Thêm layer khác"), cmbAddLayer), bScan, Row(bPick, bBox, true), lblDiag);

            List<Control> sysItems = new List<Control> { Group("Hệ thống Revit") };
            for (int i = 0; i < 4; i++) { cmbSys[i] = Combo(); sysItems.Add(Field(Cap(CadDrainService.SysVi[i]), cmbSys[i])); }
            HDToolCardPanel c3 = Card(sysItems.ToArray());

            cmbType = Combo(); cmbTrap = Combo(); cmbClean = Combo();
            HDToolButton bLoad = B("Load...", false);
            HDToolCardPanel c4 = Card(Group("Loại ống & phụ kiện"),
                Field(Cap("Pipe Type ống thoát"), cmbType), Hint("Cút · Tê / Y 45° · Côn theo Routing Preferences của Pipe Type"),
                Field(Cap("Xi phông cho Thoát sàn"), Row(cmbTrap, bLoad, false)), Hint("Không chọn = Thoát sàn cũng nối 2 chếch 45°"),
                Field(Cap("Nắp thông tắc"), cmbClean), Hint("Thông tắc: ống kéo dài 200mm + chếch 45° hướng lên + ống 50mm + nắp; ống đứng nối Y 45° + 1 chếch 45°"));

            cmbLevel = Combo();
            txtSlope = Num("2"); txtTop = Num("500"); txtVp = Num("2800");
            HDToolCardPanel c5 = Card(Group("Cao độ & độ dốc"), Field(Cap("Tầng"), cmbLevel),
                Field(Cap("Độ dốc chung"), Unit(txtSlope, "%  (sửa từng đoạn ở bảng)")),
                Field(Cap("Đỉnh ống đứng (Level +)"), Unit(txtTop, "mm  (sửa từng đầu ở bảng)")),
                Field(Cap("Đáy ống thông hơi VP (dựng phẳng)"), Unit(txtVp, "mm so với tầng")),
                Hint("Cao độ điểm cao nhất của mỗi cụm nhập khi bấm vào điểm đó trên mặt bằng (cao độ đáy ống)."));

            _sideCards = new HDToolCardPanel[] { c1, c2, c3, c4, c5 };
            foreach (HDToolCardPanel c in _sideCards) _side.Controls.Add(c);
            _side.Resize += (s_, e_) => LayoutSide();
            lblDiag.TextChanged += (s_, e_) => LayoutSide();

            // ================= Cột giữa =================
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
            kClus = Kpi("pipe", DColor.FromArgb(22, 163, 74), "Cụm đủ điểm", "");
            kRiser = Kpi("valve", DColor.FromArgb(13, 148, 136), "Ống đứng", "đầu");
            kErr = Kpi("hash", HDToolTheme.Ok, "Cần xử lý", "lỗi"); kErr.Margin = new Padding(0);
            kp.Controls.Add(kPieces, 0, 0); kp.Controls.Add(kLen, 1, 0); kp.Controls.Add(kClus, 2, 0); kp.Controls.Add(kRiser, 3, 0); kp.Controls.Add(kErr, 4, 0);
            mid.Controls.Add(kp, 0, 1);

            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0); cv.Padding = new Padding(1);
            TableLayoutPanel cvl = new TableLayoutPanel(); cvl.Dock = DockStyle.Fill; cvl.ColumnCount = 1; cvl.RowCount = 3; cvl.Margin = new Padding(0);
            cvl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            cvl.RowStyles.Add(new RowStyle(SizeType.AutoSize)); cvl.RowStyles.Add(new RowStyle(SizeType.AutoSize)); cvl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            FlowLayoutPanel cvh = new FlowLayoutPanel(); cvh.Dock = DockStyle.Fill; cvh.AutoSize = true; cvh.AutoSizeMode = AutoSizeMode.GrowAndShrink; cvh.WrapContents = true; cvh.Margin = new Padding(0); cvh.Padding = new Padding(10, 0, 8, 0);
            segView = Seg("2D", "3D"); segMode = Seg("Xem", "Điểm cao nhất", "Điểm cuối", "Đảo hướng", "Gán đầu thoát", "Điểm thông tắc");
            HDToolButton bFit = B("Vừa khung", false); bFit.Margin = new Padding(0, 7, 0, 7);
            cvh.Controls.Add(segView); cvh.Controls.Add(segMode); cvh.Controls.Add(bFit);
            fixBar = new FlowLayoutPanel(); fixBar.Dock = DockStyle.Fill; fixBar.AutoSize = true; fixBar.AutoSizeMode = AutoSizeMode.GrowAndShrink; fixBar.WrapContents = true; fixBar.Margin = new Padding(0); fixBar.Padding = new Padding(10, 0, 8, 6);
            WinForms.Label lf = new WinForms.Label(); lf.AutoSize = true; lf.Text = "Loại đầu thoát:"; lf.Font = HDToolTheme.BodyBold; lf.Margin = new Padding(0, 9, 8, 0);
            fixBar.Controls.Add(lf);
            foreach (int fx in FixOrder)
            {
                int code = fx;
                HDToolButton b = B(fx == CadDrainService.FIX_NONE ? "Bỏ loại (không ống đứng)" : CadDrainService.FixNames[fx], false); b.Margin = new Padding(0, 2, 6, 2); b.Tag = code;
                b.Click += (s_, e_) => SetFixBrush(code);
                _fixBtns.Add(b); fixBar.Controls.Add(b);
            }
            fixBar.Visible = false;
            canvas = new CadDrainCanvas(); canvas.Dock = DockStyle.Fill; canvas.Margin = new Padding(0);
            cvl.Controls.Add(cvh, 0, 0); cvl.Controls.Add(fixBar, 0, 1); cvl.Controls.Add(canvas, 0, 2);
            cv.Controls.Add(cvl);
            TableLayoutPanel work = new TableLayoutPanel(); work.Dock = DockStyle.Fill; work.ColumnCount = 2; work.RowCount = 1; work.Margin = new Padding(0); work.Padding = new Padding(0);
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); work.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 580)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            work.Controls.Add(cv, 0, 0); mid.Controls.Add(work, 0, 2);

            // ================= Cột phải: 4 bảng =================
            HDToolCardPanel tb = new HDToolCardPanel(); tb.Dock = DockStyle.Fill; tb.Margin = new Padding(12, 0, 0, 0); tb.Padding = new Padding(1);
            TableLayoutPanel tbl = new TableLayoutPanel(); tbl.Dock = DockStyle.Fill; tbl.ColumnCount = 1; tbl.RowCount = 3; tbl.Margin = new Padding(0);
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            FlowLayoutPanel tbh = new FlowLayoutPanel(); tbh.Dock = DockStyle.Fill; tbh.WrapContents = false; tbh.Margin = new Padding(0); tbh.Padding = new Padding(8, 0, 0, 0);
            segTab = Seg("Ghi chú (0)", "Đoạn ống (0)", "Đầu ống (0)", "Cảnh báo (0)");
            tbh.Controls.Add(segTab);
            Panel gh = new Panel(); gh.Dock = DockStyle.Fill; gh.Margin = new Padding(0);

            gridMap = MakeGrid();
            gridMap.Columns.Add(TextCol("Ghi chú CAD", 120));
            gridMap.Columns.Add(TextCol("Số đoạn", 55));
            gridMap.Columns.Add(TextCol("Pipe Type Revit · Size", 200));

            gridRuns = MakeGrid(); gridRuns.Visible = false;
            gridRuns.Columns.Add(CheckCol("Dựng", 40));          // 0
            gridRuns.Columns.Add(TextCol("#", 30));              // 1
            gridRuns.Columns.Add(TextCol("Hệ", 40));             // 2
            gridRuns.Columns.Add(TextCol("Cụm", 40));            // 3
            DataGridViewComboBoxColumn cs = ComboCol("Size", 78); cs.Items.Add(NONE); foreach (string s in StdSizes) cs.Items.Add(s);
            gridRuns.Columns.Add(cs);                            // 4
            gridRuns.Columns.Add(TextCol("Dài m", 46));        // 5
            DataGridViewTextBoxColumn cdoc = TextCol("Dốc %", 46); cdoc.ReadOnly = false; cdoc.ToolTipText = "Độ dốc riêng của đoạn (%), để trống = độ dốc chung";
            gridRuns.Columns.Add(cdoc);                          // 6
            DataGridViewTextBoxColumn cday = TextCol("Đáy đầu → cuối", 96); cday.ToolTipText = "Cao độ đáy ống đầu thượng lưu → hạ lưu (mm so với tầng)";
            gridRuns.Columns.Add(cday);                          // 7
            DataGridViewCheckBoxColumn cflip = CheckCol("Đảo", 36); cflip.ToolTipText = "Đảo hướng chảy của đoạn";
            gridRuns.Columns.Add(cflip);                         // 8

            gridEnds = MakeGrid(); gridEnds.Visible = false;
            gridEnds.Columns.Add(TextCol("#", 30));           // 0
            gridEnds.Columns.Add(TextCol("Cụm", 34));            // 1
            gridEnds.Columns.Add(TextCol("Size", 50));           // 2
            DataGridViewTextBoxColumn crole = TextCol("Vai trò", 70); crole.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridEnds.Columns.Add(crole);                         // 3
            DataGridViewComboBoxColumn cfix = ComboCol("Loại đầu thoát", 120); foreach (string f in CadDrainService.FixNames) cfix.Items.Add(f);
            gridEnds.Columns.Add(cfix);                          // 4
            DataGridViewTextBoxColumn ctop = TextCol("Đỉnh đứng", 56); ctop.ReadOnly = false; ctop.ToolTipText = "Cao độ đỉnh ống đứng (mm so với tầng), để trống = đỉnh chung";
            gridEnds.Columns.Add(ctop);                          // 5
            gridEnds.Columns.Add(TextCol("Đáy", 44));            // 6
            DataGridViewTextBoxColumn cblk = TextCol("Block", 70); cblk.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridEnds.Columns.Add(cblk);                          // 7
            DataGridViewCheckBoxColumn ctt = CheckCol("Thông tắc", 40); ctt.ToolTipText = "Thông tắc: kéo dài 200mm + chếch 45° + ống 50mm + nắp";
            gridEnds.Columns.Add(ctt);                           // 8
            gridEnds.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

            gridWarn = MakeGrid(); gridWarn.Visible = false;
            gridWarn.Columns.Add(TextCol("Mức", 60));
            DataGridViewTextBoxColumn wc = TextCol("Nội dung", 300); wc.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridWarn.Columns.Add(wc);
            gridWarn.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

            using (Font hf = new Font(HDToolTheme.GridHeader, FontStyle.Bold))
                foreach (DataGridView g in new[] { gridRuns, gridEnds })
                    foreach (DataGridViewColumn c in g.Columns)
                    {
                        c.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
                        c.MinimumWidth = TextRenderer.MeasureText(c.HeaderText, hf).Width + (c is DataGridViewComboBoxColumn ? 34 : 24);
                    }

            gh.Controls.Add(gridMap); gh.Controls.Add(gridRuns); gh.Controls.Add(gridEnds); gh.Controls.Add(gridWarn);
            lblSum = new WinForms.Label(); lblSum.Dock = DockStyle.Fill; lblSum.AutoSize = true; lblSum.Font = HDToolTheme.Caption; lblSum.ForeColor = HDToolTheme.Text2;
            lblSum.Padding = new Padding(10, 8, 8, 8); lblSum.Margin = new Padding(0); lblSum.Text = "Chưa có dữ liệu.";
            tb.Resize += (s_, e_) => { lblSum.MaximumSize = new Size(Math.Max(100, tb.ClientSize.Width - 4), 0); };
            tbl.Controls.Add(tbh, 0, 0); tbl.Controls.Add(gh, 0, 1); tbl.Controls.Add(lblSum, 0, 2);
            tb.Controls.Add(tbl);
            work.Controls.Add(tb, 1, 0);

            // ================= Chân =================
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
            segView.SelectedIndexChanged += (s_, e_) => { canvas.Is3D = segView.SelectedIndex == 1; canvas.Fit(); };
            segMode.SelectedIndexChanged += (s_, e_) =>
            {
                canvas.Mode = segMode.SelectedIndex;
                canvas.Cursor = canvas.Mode > 0 ? Cursors.Cross : Cursors.Hand;
                fixBar.Visible = canvas.Mode == 4;
                if (canvas.Mode == 4) SetFixBrush(canvas.FixBrush);
                if ((canvas.Mode == 1 || canvas.Mode == 2 || canvas.Mode >= 4) && segTab.SelectedIndex != 2) segTab.SelectedIndex = 2;
                if (canvas.Mode == 3 && segTab.SelectedIndex != 1) segTab.SelectedIndex = 1;
                canvas.Invalidate();
            };
            canvas.PieceClicked += OnPieceClicked;
            canvas.NodeClicked += OnNodeClicked;
            segTab.SelectedIndexChanged += (s_, e_) => ShowTab();
            foreach (TextBox t in new[] { txtSlope, txtTop, txtVp }) t.TextChanged += (s_, e_) => ApplyParams();
            cmbType.SelectedIndexChanged += (s_, e_) => { if (!_filling) ApplyParams(); };
            cmbLevel.SelectedIndexChanged += (s_, e_) => UpdateStatus();
            for (int i = 0; i < 4; i++)
            {
                int code = i;
                cmbSys[i].SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbSys[code].SelectedIndex >= 0) RememberSys(code, cmbSys[code].SelectedItem.ToString()); UpdateStatus(); };
            }
            foreach (DataGridView g in new[] { gridRuns, gridEnds })
            {
                DataGridView gg = g;
                gg.CurrentCellDirtyStateChanged += (s_, e_) => { if (gg.IsCurrentCellDirty && !(gg.CurrentCell is DataGridViewTextBoxCell)) gg.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            }
            gridRuns.CellValueChanged += GridRuns_CellValueChanged;
            gridEnds.CellValueChanged += GridEnds_CellValueChanged;
            gridRuns.CellMouseDown += (s_, e_) => { if (e_.RowIndex >= 0) FocusRunRow(e_.RowIndex, true); };
            gridEnds.CellMouseDown += (s_, e_) => { if (e_.RowIndex >= 0) FocusEndRow(e_.RowIndex, true); };
            gridRuns.SelectionChanged += (s_, e_) => { if (!_filling && gridRuns.ContainsFocus && gridRuns.CurrentRow != null) FocusRunRow(gridRuns.CurrentRow.Index, false); };
            gridEnds.SelectionChanged += (s_, e_) => { if (!_filling && gridEnds.ContainsFocus && gridEnds.CurrentRow != null) FocusEndRow(gridEnds.CurrentRow.Index, false); };
            HDToolTheme.StrongRowSelect(gridRuns);
            HDToolTheme.StrongRowSelect(gridEnds);
            bLoad.Click += (s_, e_) => LoadTrapFamily();
            btnBuild.Click += (s_, e_) => Build();
            bClose.Click += (s_, e_) => Close();
            Shown += (s_, e_) => { LayoutSide(); canvas.Fit(); };
            UpdateStatus();
        }

        private void SetFixBrush(int code)
        {
            canvas.FixBrush = code;
            foreach (HDToolButton b in _fixBtns) b.Kind = (int)b.Tag == code ? HDToolButtonKind.Primary : HDToolButtonKind.Secondary;
        }

        private void ShowTab()
        {
            int i = segTab.SelectedIndex;
            gridMap.Visible = i == 0; gridRuns.Visible = i == 1; gridEnds.Visible = i == 2; gridWarn.Visible = i == 3;
            UpdateSum();
        }

        private DataGridView MakeGrid()
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill; g.BorderStyle = BorderStyle.None; g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false;
            g.RowHeadersVisible = false; g.SelectionMode = DataGridViewSelectionMode.FullRowSelect; g.MultiSelect = true;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; g.EditMode = DataGridViewEditMode.EditOnEnter;
            g.RowTemplate.Height = 26; g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            g.DataError += (s, e) => { e.ThrowException = false; };
            return g;
        }

        private static DataGridViewTextBoxColumn TextCol(string h, int w)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = h; c.ReadOnly = true; c.FillWeight = w; c.MinimumWidth = Math.Max(34, Math.Min(90, TextRenderer.MeasureText(h, HDToolTheme.GridHeader).Width + 14));
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }

        private static DataGridViewCheckBoxColumn CheckCol(string h, int w)
        {
            DataGridViewCheckBoxColumn c = new DataGridViewCheckBoxColumn();
            c.HeaderText = h; c.FillWeight = w; c.MinimumWidth = Math.Max(40, TextRenderer.MeasureText(h, HDToolTheme.GridHeader).Width + 14);
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }

        private static DataGridViewComboBoxColumn ComboCol(string h, int w)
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
                cmbType.Items.Clear(); cmbType.Items.Add(NONE);
                foreach (PipeType p in _pipeTypes) cmbType.Items.Add(p.Name);
                int it = _pipeTypes.FindIndex(p => Has(p.Name, "upvc") || Has(p.Name, "pvc") || Has(p.Name, "thoát") || Has(p.Name, "drain") || Has(p.Name, "hdpe"));
                cmbType.SelectedIndex = it >= 0 ? it + 1 : (_pipeTypes.Count > 0 ? 1 : 0);

                _systems = new FilteredElementCollector(_doc).OfClass(typeof(PipingSystemType)).Cast<PipingSystemType>().OrderBy(x => x.Name).ToList();
                Dictionary<string, string> mem = LoadSysMemory();
                string[][] keys = {
                    new[] { "phân", "soil", "sanitary", "sewage" }, new[] { "thải", "waste", "sanitary" },
                    new[] { "mưa", "storm", "rain" }, new[] { "thông hơi", "vent" } };
                for (int i = 0; i < 4; i++)
                {
                    cmbSys[i].Items.Clear();
                    foreach (PipingSystemType st in _systems) cmbSys[i].Items.Add(st.Name);
                    int si = -1; string ms;
                    if (mem.TryGetValue(CadDrainService.SysCode[i], out ms)) si = _systems.FindIndex(x => string.Equals(x.Name, ms, StringComparison.OrdinalIgnoreCase));
                    foreach (string k in keys[i]) if (si < 0) si = _systems.FindIndex(x => Has(x.Name, k));
                    if (cmbSys[i].Items.Count > 0) cmbSys[i].SelectedIndex = si >= 0 ? si : 0;
                }

                _levels = new FilteredElementCollector(_doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).ToList();
                cmbLevel.Items.Clear(); foreach (Level l in _levels) cmbLevel.Items.Add(l.Name);
                int li = -1;
                try { if (_uidoc.ActiveView.GenLevel != null) li = _levels.FindIndex(l => l.Id == _uidoc.ActiveView.GenLevel.Id); } catch { }
                if (cmbLevel.Items.Count > 0) cmbLevel.SelectedIndex = li >= 0 ? li : 0;

                LoadTrapList(null);

                if (_cads.Count > 0)
                {
                    cmbCad.SelectedIndex = 0;
                    try
                    {
                        WaterRawData r = CadWaterService.LoadFromCadLink(_doc, _cads[0], false, true);
                        if (r.Lines.Count + r.Polys.Count > 0) SetRaw(r, _cads[0].Id);
                    }
                    catch { }
                }
            }
            finally { _filling = false; }
            FillLayerRows();
        }

        private void SetRaw(WaterRawData r, ElementId cad)
        {
            _raw = r; _rawCad = cad; _layers = CadWaterService.AnalyzeLayers(r);
            _guess = CadDrainService.GuessLayers(r, _layers);
        }

        // Nhớ hệ Revit đã chọn cho SP / WP / RWP / VP: %APPDATA%\HDTOOL\caddrain_systems.txt
        private static string SysMemoryFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL", "caddrain_systems.txt"); } }

        private static Dictionary<string, string> LoadSysMemory()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(SysMemoryFile))
                    foreach (string ln in File.ReadAllLines(SysMemoryFile, System.Text.Encoding.UTF8))
                    {
                        string[] p = ln.Split('\t');
                        if (p.Length == 2 && p[1].Length > 0) m[p[0]] = p[1];
                    }
            }
            catch { }
            return m;
        }

        private static void RememberSys(int code, string sys)
        {
            try
            {
                Dictionary<string, string> m = LoadSysMemory();
                m[CadDrainService.SysCode[code]] = sys;
                Directory.CreateDirectory(Path.GetDirectoryName(SysMemoryFile));
                File.WriteAllLines(SysMemoryFile, m.Select(kv => kv.Key + "\t" + kv.Value).ToArray(), new System.Text.UTF8Encoding(false));
            }
            catch { }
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

        private void LoadTrapList(string prefer)
        {
            _traps = new FilteredElementCollector(_doc).OfClass(typeof(FamilySymbol)).WherePasses(new LogicalOrFilter(
                    new ElementCategoryFilter(BuiltInCategory.OST_PipeFitting), new ElementCategoryFilter(BuiltInCategory.OST_PipeAccessory)))
                .Cast<FamilySymbol>().OrderBy(f => f.FamilyName + " : " + f.Name).ToList();
            cmbTrap.Items.Clear();
            cmbTrap.Items.Add("(không - nối 2 chếch 45°)");
            foreach (FamilySymbol f in _traps) cmbTrap.Items.Add(f.FamilyName + " : " + f.Name);
            int i = prefer != null ? _traps.FindIndex(f => f.FamilyName == prefer)
                : _traps.FindIndex(f => Has(f.FamilyName, "trap") || Has(f.FamilyName, "xi phông") || Has(f.FamilyName, "xiphong") || Has(f.FamilyName, "siphon"));
            cmbTrap.SelectedIndex = i >= 0 ? i + 1 : 0;
            if (cmbClean != null) LoadCleanList(prefer);
        }

        private List<FamilySymbol> _cleans = new List<FamilySymbol>();
        private FamilySymbol SelectedClean { get { int i = cmbClean.SelectedIndex - 1; return i >= 0 && i < _cleans.Count ? _cleans[i] : null; } }

        private void LoadCleanList(string prefer)
        {
            _cleans = _traps.ToList();
            cmbClean.Items.Clear();
            cmbClean.Items.Add("(không đặt nắp)");
            foreach (FamilySymbol f in _cleans) cmbClean.Items.Add(f.FamilyName + " : " + f.Name);
            int i = prefer != null ? _cleans.FindIndex(f => f.FamilyName == prefer) : -1;
            if (i < 0) i = _cleans.FindIndex(f => Has(f.FamilyName, "thông tắc") || Has(f.FamilyName, "cleanout") || Has(f.FamilyName, "clean out"));
            if (i < 0) i = _cleans.FindIndex(f => Has(f.FamilyName, "nắp") || Has(f.FamilyName, "cap") || Has(f.FamilyName, "plug"));
            cmbClean.SelectedIndex = i >= 0 ? i + 1 : 0;
        }

        private FamilySymbol SelectedTrap { get { int i = cmbTrap.SelectedIndex - 1; return i >= 0 && i < _traps.Count ? _traps[i] : null; } }
        private PipeType SelectedType { get { int i = cmbType.SelectedIndex - 1; return i >= 0 && i < _pipeTypes.Count ? _pipeTypes[i] : null; } }

        /// <summary>Đường kính ngoài (mm) theo Pipe Type đang chọn; 0 nếu không khớp.</summary>
        private double OdFor(string key)
        {
            PipeType pt = SelectedType;
            if (pt == null || string.IsNullOrEmpty(key)) return 0;
            int num = CadWaterService.SizeNum(key); bool dn = CadWaterService.IsDn(key);
            List<double[]> l; _typeSizes.TryGetValue(pt.Id, out l);
            if (l == null) return 0;
            double[] m = l.FirstOrDefault(s => dn ? Math.Abs(s[0] - num) < 0.6 : Math.Abs(s[1] - num) < 0.6);
            return m != null ? m[1] : 0;
        }

        private string SizeInfo(string key, out bool ok)
        {
            ok = false;
            PipeType pt = SelectedType;
            if (pt == null) return "Chưa chọn Pipe Type";
            double od = OdFor(key);
            if (od > 0) { ok = true; return pt.Name + " · " + key + " (Ø" + od.ToString("0.#", CultureInfo.InvariantCulture) + ")"; }
            return pt.Name + " · không có size " + key;
        }

        private void LoadTrapFamily()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Revit Family (*.rfa)|*.rfa"; dlg.Title = "Chọn family xi phông (Pipe Fitting / Pipe Accessory)";
            string def = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "ADDIN REVIT", "FAMILY");
            if (Directory.Exists(def)) dlg.InitialDirectory = def;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            string path = dlg.FileName;
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    Family fam = null;
                    using (Transaction t = new Transaction(_doc, "HDTOOL - Load Family Xi Phông"))
                    {
                        t.Start();
                        if (!_doc.LoadFamily(path, out fam)) fam = null;
                        t.Commit();
                    }
                    string name = fam != null ? fam.Name : Path.GetFileNameWithoutExtension(path);
                    BeginInvoke((MethodInvoker)(() => { LoadTrapList(name); SetStatus("Đã load family " + name + ".", false); }));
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
                    Reference r = _uidoc.Selection.PickObject(ObjectType.Element, "Click chọn bản vẽ CAD Link chứa hệ thống thoát nước:");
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
            _raw = null; _rawCad = ElementId.InvalidElementId; _layers.Clear(); _net = null; _model = null;
            FillLayerRows(); FillTables();
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    WaterRawData r = CadWaterService.LoadFromCadLink(_doc, cad, false, true);
                    if (r.Lines.Count + r.Polys.Count == 0) return;
                    BeginInvoke((MethodInvoker)(() => { SetRaw(r, cad.Id); FillLayerRows(); }));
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
                foreach (WaterLayerInfo li in _layers.Where(l => _guess.ContainsKey(l.Name))) AddLayerRow(li, true);
                cmbAddLayer.Items.Clear();
                cmbAddLayer.Items.Add("+ Chọn thêm layer nét ống...");
                foreach (WaterLayerInfo li in _layers.Where(l => !_guess.ContainsKey(l.Name))) cmbAddLayer.Items.Add(li.Name);
                _filling = true; cmbAddLayer.SelectedIndex = 0; _filling = false;
                lblLayerHint.Text = _layers.Count == 0
                    ? "Bấm [Quét Toàn Bộ CAD]: tool tự tìm layer ống thoát nước (có ghi chú size hoặc tên NB / NS / NK / NM / NV)."
                    : _rows.Count == 0 ? "Không tìm thấy layer thoát nước. Chọn tay ở ô \"Thêm layer khác\"."
                    : "Layer thoát nước được chọn sẵn, hệ đoán theo tên layer và tiền tố ghi chú (SP / WP / RWP / VP). Bỏ tick layer không phải ống.";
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
            foreach (string s in CadDrainService.SysVi) r.Sys.Items.Add(s);
            int g; r.Sys.SelectedIndex = _guess.TryGetValue(li.Name, out g) && g >= 0 ? g : CadDrainService.WP;
            Put(r.Box, r.Chk); Put(r.Box, r.Cap); Put(r.Box, r.Sys);
            Put(_layerStack, r.Box);
            _rows.Add(r);
            UpdateLayerCap(r);
            r.Chk.CheckedChanged += (s_, e_) => { UpdateLayerCap(r); Recognize(); };
            r.Sys.SelectedIndexChanged += (s_, e_) => { UpdateLayerCap(r); Recognize(); };
        }

        private void UpdateLayerCap(LayerRow r)
        {
            int n = _net == null ? -1 : _net.Live.Count(p => p.Layer == r.Info.Name);
            r.Cap.Text = r.Info.Lines + " nét · " + r.Info.SizeHits + " ghi chú size" + (n >= 0 && r.Chk.Checked ? " · " + n + " đoạn dựng" : "");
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
                    WaterRawData raw = _raw;
                    if (needRead)
                    {
                        raw = CadWaterService.LoadFromCadLink(_doc, cad, false);
                        if (raw.Lines.Count + raw.Polys.Count == 0)
                        {
                            string st = raw.Status;
                            BeginInvoke((MethodInvoker)(() => SetStatus("Không đọc được nét CAD: " + st, true)));
                            return;
                        }
                    }
                    double[] box = null; GasP? pick = null;
                    if (mode == 1)
                    {
                        BeginInvoke((MethodInvoker)(() => Hide())); hidden = true;
                        PickedBox pb = _uidoc.Selection.PickBox(PickBoxStyle.Crossing, "Kéo khung bao vùng ống thoát nước cần dựng:");
                        box = new[] { Math.Min(pb.Min.X, pb.Max.X) * 304.8, Math.Min(pb.Min.Y, pb.Max.Y) * 304.8, Math.Max(pb.Min.X, pb.Max.X) * 304.8, Math.Max(pb.Min.Y, pb.Max.Y) * 304.8 };
                    }
                    else if (mode == 2)
                    {
                        BeginInvoke((MethodInvoker)(() => Hide())); hidden = true;
                        XYZ gp = null;
                        try { Reference r = _uidoc.Selection.PickObject(ObjectType.PointOnElement, "Click vào 1 nét ống thoát nước trên CAD Link:"); if (r != null) gp = r.GlobalPoint; }
                        catch (Autodesk.Revit.Exceptions.OperationCanceledException) { throw; }
                        catch { }
                        if (gp == null) gp = _uidoc.Selection.PickPoint("Click vào 1 nét ống thoát nước trên CAD Link:");
                        pick = new GasP(gp.X * 304.8, gp.Y * 304.8);
                    }
                    BeginInvoke((MethodInvoker)(() =>
                    {
                        if (needRead) { SetRaw(raw, cad.Id); FillLayerRows(); }
                        _lastBox = box; _lastPick = pick;
                        Recognize();
                        if (_model != null) CadGasBuilder.WriteLog("CadDrain_scan.log", "HDTOOL - Quét ống thoát nước " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + _raw.Status + "\r\n" + CadDrainService.Describe(_model));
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

        /// <summary>Nhận diện lại theo layer đang tick, giữ size chọn tay, điểm cao nhất / cuối, đảo hướng, độ dốc, loại đầu thoát.</summary>
        private void Recognize()
        {
            if (_filling || _raw == null) return;
            WaterNetwork old = _net;
            WaterNetwork net = CadWaterService.Recognize(_raw, LayerMap(), _lastBox, _lastPick);
            if (old != null)
            {
                bool changed = false;
                foreach (WPiece p in old.Pieces.Where(x => !string.IsNullOrEmpty(x.Manual) || !x.Gray))
                {
                    WPiece q = net.Pieces.FirstOrDefault(x => GasP.Dist(x.A, p.A) < 1 && GasP.Dist(x.B, p.B) < 1);
                    if (q == null) continue;
                    if (!string.IsNullOrEmpty(p.Manual)) { q.Manual = p.Manual; changed = true; }
                    if (!p.Gray && q.Gray) { foreach (WPiece g in net.Pieces.Where(x => x.Group == q.Group)) g.Gray = false; changed = true; }
                }
                if (changed) CadWaterService.Finish(net);
            }
            _net = net; _builtOnce = false;
            _model = CadDrainService.Create(net, _raw, _model);
            ApplyParams(false);
            canvas.Model = _model; canvas.SelectedPiece = -1;
            FillTables();
            canvas.Fit();
            foreach (LayerRow r in _rows) UpdateLayerCap(r);
            lblDiag.Text = string.Format("{0} · {1} ghi chú size · {2} cụm · {3} đầu có block thiết bị{4}",
                _raw.Status, net.SizeTexts.Count, _model.Clusters.Count, _model.Ends.Values.Count(c => !string.IsNullOrEmpty(c.Block)),
                _lastBox != null ? " · vùng chọn" : _lastPick.HasValue ? " · 1 tuyến pick" : "");
        }

        /// <summary>Đọc độ dốc chung / đỉnh ống đứng / cao độ VP vào mô hình rồi giải lại.</summary>
        private void ApplyParams() { ApplyParams(true); }

        private void ApplyParams(bool refill)
        {
            double v;
            if (_model != null)
            {
                if (TryNum(txtSlope, out v) && v > 0 && v < 50) _model.Slope = v;
                if (TryNum(txtTop, out v)) _model.TopMm = v;
                if (TryNum(txtVp, out v)) _model.VpMm = v;
                _model.Od = OdFor;
                _model.Solve();
            }
            txtSlope.BackColor = TryNum(txtSlope, out v) && v > 0 && v < 50 ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            txtTop.BackColor = TryNum(txtTop, out v) ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            txtVp.BackColor = TryNum(txtVp, out v) ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            if (refill && !_filling) FillTables();
        }

        /// <summary>Đầu ống mới hiện ra (bật lại nhóm nét): dò block thiết bị gần đó.</summary>
        private void SyncEnds()
        {
            foreach (WEnd e in _net.Ends)
                if (e.P.Sys != CadDrainService.VP && !_model.Ends.ContainsKey(e.N))
                {
                    string b = CadDrainService.DeviceBlockNear(_raw, e.N.P, 120);
                    _model.Ends[e.N] = new DrainEndCfg { Block = b, Fix = b.Length > 0 ? CadDrainService.FIX_DEV : CadDrainService.FIX_NONE,
                        CleanSet = CadDrainService.CleanBlockNear(_raw, e.N.P, 300) ? 1 : -1 };
                }
            _model.Refresh();
        }

        // =============================== THAO TÁC MẶT BẰNG ===============================
        private void OnPieceClicked(int id)
        {
            if (_model == null) return;
            if (canvas.Mode == 3)
            {
                WPiece p = _net.Pieces[id];
                if (p.Gray || p.Sys == CadDrainService.VP) return;
                if (!_model.Flip.Remove(p)) _model.Flip.Add(p);
                _model.Solve(); FillTables();
                canvas.ShowTip(_model.Flip.Contains(p) ? "Đã ĐẢO hướng đoạn " + (id + 1) : "Trả đoạn " + (id + 1) + " về hướng tự suy", canvas.PointToClient(Cursor.Position));
            }
            SelectPieceRow(id);
        }

        private void OnNodeClicked(WNode n, Point at, MouseButtons b)
        {
            if (_model == null) return;
            DrainCluster c = _model.ClusterOf(n);
            if (b == MouseButtons.Right) { NodeMenu(n, c, at); return; }
            if (canvas.Mode == 1) { if (c != null) AskHigh(c, n, at); }
            else if (canvas.Mode == 2) { if (c != null) { c.Out = c.Out == n ? null : n; Changed(n); } }
            else if (canvas.Mode == 5)
            {
                WEnd we = _net.Ends.FirstOrDefault(x => x.N == n);
                if (we == null || n.Pcs[0].Sys == CadDrainService.VP || (c != null && c.Out == n)) return;
                _model.Cfg(n).CleanSet = _model.HasClean(we) ? 0 : 1;
                Changed(n);
            }
            else if (canvas.Mode == 4)
            {
                if (n.Pcs.Count == 0 || n.Pcs[0].Sys == CadDrainService.VP) return;
                DrainEndCfg cfg = _model.Cfg(n);
                cfg.Fix = cfg.Fix == canvas.FixBrush ? CadDrainService.FIX_NONE : canvas.FixBrush;
                Changed(n);
            }
        }

        private void Changed(WNode n)
        {
            _model.Solve(); FillTables();
            int li = _net.Ends.FindIndex(e => e.N == n);
            if (li >= 0)
                foreach (DataGridViewRow r in gridEnds.Rows)
                    if (r.Tag is int && (int)r.Tag == li) { _filling = true; try { gridEnds.CurrentCell = r.Cells[0]; } catch { } finally { _filling = false; } break; }
        }

        private void NodeMenu(WNode n, DrainCluster c, Point at)
        {
            ContextMenuStrip cm = new ContextMenuStrip();
            bool isEnd = _net.Ends.Any(e => e.N == n);
            bool vp = n.Pcs.Count > 0 && n.Pcs[0].Sys == CadDrainService.VP;
            ToolStripMenuItem head = new ToolStripMenuItem((c != null ? "Cụm " + (_model.Clusters.IndexOf(c) + 1) + " · " : "") + (n.Pcs.Count > 0 ? n.Pcs[0].Eff : ""));
            head.Enabled = false; cm.Items.Add(head); cm.Items.Add(new ToolStripSeparator());
            if (c != null)
            {
                ToolStripMenuItem hi = new ToolStripMenuItem("Đặt làm điểm cao nhất (nhập cao độ đáy)...");
                hi.Checked = c.High == n; hi.Click += delegate { BeginInvoke((MethodInvoker)(() => AskHigh(c, n, at))); };
                cm.Items.Add(hi);
                if (isEnd)
                {
                    ToolStripMenuItem lo = new ToolStripMenuItem("Đặt làm điểm cuối (đầu xả)");
                    lo.Checked = c.Out == n; lo.Click += delegate { c.Out = c.Out == n ? null : n; Changed(n); };
                    cm.Items.Add(lo);
                }
            }
            if (isEnd && !vp)
            {
                cm.Items.Add(new ToolStripSeparator());
                DrainEndCfg cfg = _model.Cfg(n);
                ToolStripMenuItem fx = new ToolStripMenuItem("Loại đầu thoát");
                for (int i = 0; i < CadDrainService.FixNames.Length; i++)
                {
                    int code = i;
                    ToolStripMenuItem it = new ToolStripMenuItem(CadDrainService.FixNames[i]);
                    it.Checked = cfg.Fix == i; it.Click += delegate { cfg.Fix = code; Changed(n); };
                    fx.DropDownItems.Add(it);
                }
                cm.Items.Add(fx);
                WEnd we = _net.Ends.First(x => x.N == n);
                if (c == null || c.Out != n)
                {
                    ToolStripMenuItem tt = new ToolStripMenuItem("Thông tắc tại điểm này (kéo dài 200mm + chếch + nắp)");
                    tt.Checked = _model.HasClean(we); tt.Click += delegate { cfg.CleanSet = _model.HasClean(we) ? 0 : 1; Changed(n); };
                    cm.Items.Add(tt);
                }
            }
            try { HDToolTheme.StyleToolStrip(cm); } catch { }
            cm.Closed += delegate { BeginInvoke((MethodInvoker)cm.Dispose); };
            cm.Show(canvas, at);
        }

        /// <summary>Ô nhập cao độ đáy ống tại điểm cao nhất (popup ngay cạnh chuột, Enter = áp).</summary>
        private void AskHigh(DrainCluster c, WNode n, Point at)
        {
            ToolStripDropDown dd = new ToolStripDropDown(); dd.Padding = new Padding(8); dd.AutoClose = true;
            TableLayoutPanel p = Stack(); p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Dock = DockStyle.None; p.BackColor = HDToolTheme.Surface;
            WinForms.Label l = new WinForms.Label(); l.AutoSize = true; l.Font = HDToolTheme.BodyBold; l.Margin = new Padding(0, 0, 0, 4);
            l.Text = "Cụm " + (_model.Clusters.IndexOf(c) + 1) + " · cao độ ĐÁY ống tại điểm cao nhất (mm, so với tầng):";
            TextBox t = new TextBox(); t.Width = 110; t.Margin = new Padding(0, 2, 8, 2);
            t.Text = (c.High == n && !double.IsNaN(c.HighMm) ? c.HighMm : _lastHigh).ToString("0", CultureInfo.InvariantCulture);
            HDToolButton ok = B("Áp (Enter)", true);
            FlowLayoutPanel r = new FlowLayoutPanel(); r.AutoSize = true; r.AutoSizeMode = AutoSizeMode.GrowAndShrink; r.WrapContents = false; r.Margin = new Padding(0);
            r.Controls.Add(t); r.Controls.Add(ok);
            Put(p, l); Put(p, r);
            Action apply = () =>
            {
                double v;
                if (!TryNum(t, out v)) { t.BackColor = HDToolTheme.ErrSoft; return; }
                c.High = n; c.HighMm = v; _lastHigh = v;
                dd.Close();
                if (c.Out == null) SetStatus("Đã đặt điểm cao nhất cụm " + (_model.Clusters.IndexOf(c) + 1) + ". Tiếp: chỉ điểm cuối (đầu xả) của cụm.", false);
                Changed(n);
            };
            ok.Click += (s_, e_) => apply();
            t.KeyDown += (s_, e_) => { if (e_.KeyCode == Keys.Enter) { e_.SuppressKeyPress = true; apply(); } };
            ToolStripControlHost host = new ToolStripControlHost(p); host.Margin = new Padding(0); host.Padding = new Padding(0);
            dd.Items.Add(host);
            dd.Closed += delegate { BeginInvoke((MethodInvoker)dd.Dispose); };
            dd.Show(canvas, new Point(at.X + 12, at.Y + 12));
            t.Focus(); t.SelectAll();
        }

        // =============================== BẢNG ===============================
        private static string F0(double v) { return double.IsNaN(v) ? "—" : v.ToString("0", CultureInfo.InvariantCulture); }
        private static string SC(int s) { return CadDrainService.SysCode[Math.Max(0, Math.Min(3, s))]; }

        private List<KeyValuePair<int, string>> _warn = new List<KeyValuePair<int, string>>();

        private void FillTables()
        {
            _filling = true;
            try
            {
                gridMap.Rows.Clear(); gridRuns.Rows.Clear(); gridEnds.Rows.Clear(); gridWarn.Rows.Clear();
                if (_net == null || _model == null)
                {
                    foreach (HDToolKpiCard k in new[] { kPieces, kLen, kClus, kRiser, kErr }) k.Value = "—";
                    segTab.SetItemText(0, "Ghi chú (0)"); segTab.SetItemText(1, "Đoạn ống (0)"); segTab.SetItemText(2, "Đầu ống (0)"); segTab.SetItemText(3, "Cảnh báo (0)"); FitSeg(segTab);
                    lblSub.Text = "Chưa quét CAD";
                    canvas.Model = null; canvas.Invalidate(); _warn.Clear();
                    UpdateSum(); return;
                }
                List<WPiece> live = _net.Live.ToList();

                // Ghi chú -> ống
                int badMap = 0;
                foreach (IGrouping<string, WPiece> g in live.Where(p => !string.IsNullOrEmpty(p.Eff)).GroupBy(p => p.Eff).OrderBy(g => CadWaterService.SizeNum(g.Key)))
                {
                    bool ok; string info = SizeInfo(g.Key, out ok);
                    string notes = string.Join(", ", g.Where(p => !string.IsNullOrEmpty(p.Note)).Select(p => p.Note).Distinct().Take(3).ToArray());
                    int row = gridMap.Rows.Add(g.Key + (notes.Length > 0 ? "  (" + notes + ")" : ""), g.Count(), info);
                    if (!ok) { gridMap.Rows[row].DefaultCellStyle.BackColor = HDToolTheme.ErrSoft; badMap++; }
                }
                int miss = live.Count(p => string.IsNullOrEmpty(p.Eff));
                if (miss > 0) { int row = gridMap.Rows.Add("(chưa có size)", miss, "Chọn size ở bảng Đoạn ống"); gridMap.Rows[row].DefaultCellStyle.BackColor = HDToolTheme.ErrSoft; }

                // Đoạn ống
                foreach (WPiece p in _net.Pieces.OrderBy(x => x.Gray).ThenBy(x => x.Id))
                {
                    string sz = string.IsNullOrEmpty(p.Eff) ? NONE : p.Eff;
                    DataGridViewComboBoxColumn cc = (DataGridViewComboBoxColumn)gridRuns.Columns[4];
                    if (!cc.Items.Contains(sz)) cc.Items.Add(sz);
                    DrainCluster cl = _model.ClusterOf(p);
                    WNode up = _model.Upstream(p);
                    WNode a = up ?? p.N1, b = p.OtherNode(a);
                    bool vp = p.Sys == CadDrainService.VP;
                    double sl; bool own = _model.SlopePct.TryGetValue(p, out sl);
                    int row = gridRuns.Rows.Add(!p.Gray, (p.Id + 1).ToString(), SC(p.Sys), cl != null ? (_model.Clusters.IndexOf(cl) + 1).ToString() : vp ? "VP" : "",
                        sz, (p.Len / 1000.0).ToString("0.00", CultureInfo.InvariantCulture),
                        vp ? "0" : own ? sl.ToString("0.##", CultureInfo.InvariantCulture) : "",
                        p.Gray ? "" : F0(_model.Bottom(p, a)) + " → " + F0(_model.Bottom(p, b)), _model.Flip.Contains(p));
                    DataGridViewRow gr = gridRuns.Rows[row]; gr.Tag = p.Id;
                    gr.Cells[2].Style.ForeColor = CadDrainCanvas.SysCol[Math.Max(0, Math.Min(3, p.Sys))];
                    if (!own && !vp) { gr.Cells[6].Style.ForeColor = HDToolTheme.Text3; gr.Cells[6].ToolTipText = "Đang dùng độ dốc chung " + _model.Slope.ToString("0.##") + "%"; }
                    gr.Cells[6].ReadOnly = vp || p.Gray;
                    gr.Cells[8].ReadOnly = vp || p.Gray;
                    if (p.Gray) gr.DefaultCellStyle.ForeColor = HDToolTheme.Text3;
                    else if (string.IsNullOrEmpty(p.Eff)) gr.DefaultCellStyle.BackColor = HDToolTheme.ErrSoft;
                    else if (_model.Flip.Contains(p)) gr.DefaultCellStyle.BackColor = HDToolTheme.WarnSoft;
                }

                // Đầu ống
                for (int i = 0; i < _net.Ends.Count; i++)
                {
                    WEnd e = _net.Ends[i];
                    bool vp = e.P.Sys == CadDrainService.VP;
                    DrainCluster cl = _model.ClusterOf(e.P);
                    DrainEndCfg cfg; _model.Ends.TryGetValue(e.N, out cfg);
                    string role = cl == null ? (vp ? "Thông hơi" : "") : cl.High == e.N ? "▲ Cao nhất" : cl.Out == e.N ? "▼ Cuối" : "";
                    bool riser = _model.HasRiser(e);
                    int row = gridEnds.Rows.Add((e.P.Id + 1).ToString(), cl != null ? (_model.Clusters.IndexOf(cl) + 1).ToString() : "", string.IsNullOrEmpty(e.P.Eff) ? "?" : e.P.Eff, role,
                        CadDrainService.FixNames[cfg != null ? cfg.Fix : 0], riser ? F0(_model.TopOf(e.N)) : "", F0(_model.Bottom(e.P, e.N)), cfg != null ? cfg.Block : "", _model.HasClean(e));
                    DataGridViewRow gr = gridEnds.Rows[row]; gr.Tag = i;
                    gr.Cells[4].ReadOnly = vp || (cl != null && cl.Out == e.N);
                    gr.Cells[5].ReadOnly = !riser;
                    gr.Cells[8].ReadOnly = vp || (cl != null && cl.Out == e.N);
                    if (_model.HasClean(e)) { gr.Cells[8].Style.BackColor = DColor.FromArgb(255, 214, 153); if (cfg != null && cfg.CleanSet < 0) gr.Cells[8].ToolTipText = "Tự động: đầu tuyến chính thoát xí / thoát sàn"; }
                    if (riser)
                    {
                        gr.DefaultCellStyle.BackColor = HDToolTheme.AccentSoft;
                        bool own = cfg != null && !double.IsNaN(cfg.TopMm);
                        if (!own) gr.Cells[5].Style.ForeColor = HDToolTheme.Text3;
                    }
                    if (cl != null && (cl.High == e.N || cl.Out == e.N)) { gr.Cells[3].Style.Font = HDToolTheme.BodyBold; gr.Cells[3].Style.ForeColor = cl.High == e.N ? DColor.FromArgb(220, 38, 38) : DColor.FromArgb(79, 70, 229); }
                    if (vp) gr.DefaultCellStyle.ForeColor = HDToolTheme.Text3;
                }

                // Cảnh báo
                _warn = _model.Warnings();
                if (badMap > 0) _warn.Insert(0, new KeyValuePair<int, string>(0, badMap + " size không có trong Routing Preferences của Pipe Type đã chọn (dòng đỏ ở bảng Ghi chú)."));
                if (SelectedTrap == null && _model.Ends.Values.Any(c => c.Fix == CadDrainService.FIX_SAN))
                    _warn.Add(new KeyValuePair<int, string>(1, "Chưa chọn family xi phông: các đầu Thoát sàn sẽ nối 2 chếch 45°."));
                if (SelectedClean == null && _net.Ends.Any(_model.HasClean))
                    _warn.Add(new KeyValuePair<int, string>(1, "Chưa chọn family nắp thông tắc: dựng chếch 45° + ống 50mm, không đặt nắp."));
                foreach (KeyValuePair<int, string> w in _warn)
                {
                    string lv = w.Key == 0 ? "Lỗi" : w.Key == 1 ? "Kiểm tra" : "Thông tin";
                    int r = gridWarn.Rows.Add(lv, w.Value);
                    gridWarn.Rows[r].Cells[0].Style.ForeColor = w.Key == 0 ? HDToolTheme.Err : w.Key == 1 ? HDToolTheme.Warn : HDToolTheme.Text2;
                    gridWarn.Rows[r].Cells[0].Style.Font = HDToolTheme.BodyBold;
                }

                // KPI
                int errs = _warn.Count(w => w.Key == 0);
                kPieces.Value = live.Count.ToString();
                kLen.Value = (live.Sum(p => p.Len) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);
                kClus.Value = _model.Clusters.Count(c => c.Ready) + "/" + _model.Clusters.Count;
                kRiser.Value = _net.Ends.Count(e => _model.HasRiser(e)).ToString(); kRiser.Unit = "/ " + _net.Ends.Count + " đầu";
                kErr.KpiColor = errs > 0 ? HDToolTheme.Err : HDToolTheme.Ok; kErr.Value = errs.ToString();
                foreach (HDToolKpiCard k in new[] { kClus, kRiser, kErr }) k.Invalidate();
                segTab.SetItemText(0, "Ghi chú (" + gridMap.Rows.Count + ")"); segTab.SetItemText(1, "Đoạn ống (" + live.Count + ")");
                segTab.SetItemText(2, "Đầu ống (" + _net.Ends.Count + ")"); segTab.SetItemText(3, "Cảnh báo (" + gridWarn.Rows.Count + ")"); FitSeg(segTab);
                lblSub.Text = string.Format("{0} đoạn dựng · {1} cụm · {2} layer · độ dốc chung {3}% · bấm vào ống để xem dòng tương ứng", live.Count, _model.Clusters.Count, live.Select(p => p.Layer).Distinct().Count(), _model.Slope.ToString("0.##"));
                UpdateSum();
            }
            finally { _filling = false; }
            canvas.Invalidate();
            UpdateStatus();
        }

        private void UpdateSum()
        {
            if (lblSum == null) return;
            if (_net == null) { lblSum.Text = "Chưa có dữ liệu. Chọn CAD Link rồi bấm [Quét Toàn Bộ CAD]."; return; }
            switch (segTab.SelectedIndex)
            {
                case 0: lblSum.Text = "Ghi chú DN·· ghép size danh định của Pipe Type ống thoát. Đổi Pipe Type ở thẻ \"Loại ống & phụ kiện\"."; break;
                case 1: lblSum.Text = "Đỏ = chưa có size · vàng = đã đảo hướng. Dốc %: để trống = độ dốc chung, gõ số để sửa riêng đoạn. Đáy đầu → cuối theo hướng chảy (mm so với tầng). Shift / Ctrl + bấm: chọn nhiều dòng, tích Đảo / Dựng cả vùng, chuột phải: đặt Size hàng loạt."; break;
                case 2: lblSum.Text = "Mỗi cụm cần ▲ điểm cao nhất (cao độ đáy) và ▼ điểm cuối. Loại đầu thoát ≠ (không) = dựng ống đứng: tim đúng đầu ống CAD, nối 2 chếch 45° + bù 50mm, Thoát sàn nối xi phông. Thông tắc (tự đặt ở đầu tuyến chính thoát xí / thoát sàn): ống đứng nối Y 45° + 1 chếch 45°, ống ngang kéo dài 200mm + chếch 45° + ống 50mm + nắp; tích / bỏ cột Thông tắc hoặc chế độ [Điểm thông tắc]. Đỉnh ống đứng để trống = đỉnh chung. Shift / Ctrl + bấm, chuột phải: đặt loại hàng loạt."; break;
                default: lblSum.Text = "Lỗi phải xử lý trước khi dựng; mục Kiểm tra và Thông tin không chặn nút Dựng."; break;
            }
        }

        private void GridRuns_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0 || _model == null) return;
            int id = (int)gridRuns.Rows[e.RowIndex].Tag;
            WPiece p = _net.Pieces[id];
            DataGridViewRow r = gridRuns.Rows[e.RowIndex];
            if (e.ColumnIndex == 0)
            {
                CadWaterService.SetGroupGray(_net, p.Group, !Convert.ToBoolean(r.Cells[0].Value));
                SyncEnds();
            }
            else if (e.ColumnIndex == 4)
            {
                string v = Convert.ToString(r.Cells[4].Value);
                if (v == NONE) v = "";
                p.Manual = v == p.Size ? "" : v;
                CadWaterService.Finish(_net);
                _model.Solve();
            }
            else if (e.ColumnIndex == 6)
            {
                string s = Convert.ToString(r.Cells[6].Value).Trim().Replace(',', '.');
                double v;
                if (s.Length == 0) _model.SlopePct.Remove(p);
                else if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0 && v < 50) _model.SlopePct[p] = v;
                _model.Solve();
            }
            else if (e.ColumnIndex == 8)
            {
                if (Convert.ToBoolean(r.Cells[8].Value)) _model.Flip.Add(p); else _model.Flip.Remove(p);
                _model.Solve();
            }
            else return;
            HDToolGridMulti.Defer(this, () => { FillTables(); SelectPieceRow(id); });
        }

        private void GridEnds_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0 || _model == null) return;
            int i = (int)gridEnds.Rows[e.RowIndex].Tag;
            if (i < 0 || i >= _net.Ends.Count) return;
            WEnd en = _net.Ends[i];
            DrainEndCfg cfg = _model.Cfg(en.N);
            DataGridViewRow r = gridEnds.Rows[e.RowIndex];
            if (e.ColumnIndex == 4)
            {
                int f = Array.IndexOf(CadDrainService.FixNames, Convert.ToString(r.Cells[4].Value));
                cfg.Fix = f < 0 ? 0 : f;
            }
            else if (e.ColumnIndex == 5)
            {
                string s = Convert.ToString(r.Cells[5].Value).Trim().Replace(',', '.');
                double v;
                if (s.Length == 0) cfg.TopMm = double.NaN;
                else if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) cfg.TopMm = v;
            }
            else if (e.ColumnIndex == 8) cfg.CleanSet = Convert.ToBoolean(r.Cells[8].Value) ? 1 : 0;
            else return;
            int keep = e.RowIndex;
            HDToolGridMulti.Defer(this, () =>
            {
                FillTables();
                if (keep < gridEnds.Rows.Count) { _filling = true; try { gridEnds.CurrentCell = gridEnds.Rows[keep].Cells[0]; } catch { } finally { _filling = false; } }
            });
        }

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
            if (segTab.SelectedIndex != 1 && canvas.Mode != 1 && canvas.Mode != 2 && canvas.Mode < 4) segTab.SelectedIndex = 1;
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

        private bool SysOk(out string missing)
        {
            missing = "";
            if (_net == null) return true;
            foreach (int s in _net.Live.Select(p => p.Sys).Distinct())
                if (s >= 0 && s < 4 && cmbSys[s].SelectedIndex < 0) { missing = CadDrainService.SysVi[s]; return false; }
            return true;
        }

        private void UpdateStatus()
        {
            if (lblStatus == null || btnBuild == null) return;
            int live = _net == null ? 0 : _net.Live.Count();
            int errs = _warn.Count(w => w.Key == 0);
            int notReady = _model == null ? 0 : _model.Clusters.Count(c => !c.Ready);
            string ms; bool sysOk = SysOk(out ms);
            bool typeOk = cmbType.SelectedIndex > 0;
            double v; bool numOk = TryNum(txtSlope, out v) && v > 0 && TryNum(txtTop, out v) && TryNum(txtVp, out v);
            steps.Current = live == 0 ? 0 : notReady > 0 ? 1 : errs > 0 || !typeOk || !sysOk || !numOk ? 2 : _builtOnce ? 4 : 3;
            btnBuild.Enabled = live > 0 && errs == 0 && typeOk && sysOk && numOk && !_busy && cmbLevel.SelectedIndex >= 0;
            if (_busy) return;
            if (_net == null) SetStatus("Sẵn sàng. Chọn CAD Link, bấm [Quét Toàn Bộ CAD].", false);
            else if (live == 0) SetStatus("Không có nét ống nào để dựng trên layer đã tick.", true);
            else if (notReady > 0) SetStatus("Còn " + notReady + " cụm chưa đủ ▲ điểm cao nhất / ▼ điểm cuối: chọn chế độ trên mặt bằng rồi bấm vào đầu ống.", true);
            else if (errs > 0) SetStatus("Còn " + errs + " lỗi ở tab Cảnh báo cần xử lý trước khi dựng.", true);
            else if (!typeOk) SetStatus("Chọn Pipe Type ống thoát nước.", true);
            else if (!sysOk) SetStatus("Chọn hệ thống Revit cho " + ms + ".", true);
            else if (!numOk) SetStatus("Nhập độ dốc chung, đỉnh ống đứng và cao độ VP (ô đỏ).", true);
            else SetStatus("Sẵn sàng dựng " + live + " đoạn ống, " + _model.Clusters.Count + " cụm, " + _net.Ends.Count(e => _model.HasRiser(e)) + " ống đứng.", false);
        }

        private void Build()
        {
            if (_model == null || _busy) return;
            if (cmbLevel.SelectedIndex < 0) { SetStatus("Chưa chọn tầng.", true); return; }
            if (_builtOnce)
            {
                TaskDialog td = new TaskDialog("HDTOOL - Dựng ống thoát nước");
                td.MainInstruction = "Kết quả quét này đã được dựng 1 lần.";
                td.MainContent = "Dựng thêm sẽ tạo một lớp ống chồng lên ống cũ.";
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Huỷ, không dựng chồng");
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Vẫn dựng thêm một lớp");
                if (td.Show() != TaskDialogResult.CommandLink2) return;
            }
            ApplyParams(false);
            DrainBuildOptions o = new DrainBuildOptions();
            o.LevelId = _levels[cmbLevel.SelectedIndex].Id;
            o.PipeTypeId = SelectedType != null ? SelectedType.Id : ElementId.InvalidElementId;
            for (int i = 0; i < 4; i++) o.SystemIds[i] = cmbSys[i].SelectedIndex >= 0 ? _systems[cmbSys[i].SelectedIndex].Id : ElementId.InvalidElementId;
            o.Trap = SelectedTrap;
            o.Clean = SelectedClean;
            DrainModel model = _model;
            _busy = true; btnBuild.Enabled = false; btnBuild.Text = "Đang dựng...";
            SetStatus("Đang dựng mô hình...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                DrainBuildResult res = null;
                try { res = CadDrainBuilder.Build(_doc, model, o); }
                catch (Exception ex) { res = new DrainBuildResult(); res.Failures.Add("Lỗi: " + ex.Message); }
                finally
                {
                    _busy = false;
                    BeginInvoke((MethodInvoker)(() => { btnBuild.Text = "Dựng Mô Hình Revit 3D"; UpdateStatus(); }));
                }
                if (res.Pipes > 0) _builtOnce = true;
                string msg = string.Format("Ống: {0} · Cút / chếch: {1} · Tê / Y: {2} · Côn: {3} · Chữ thập: {4}\nỐng đứng: {5} · Xi phông: {6} · Thông tắc: {10} (nắp {11})\nĐộ dốc chung {7}% · đỉnh ống đứng Level + {8} mm.\nChưa dựng được / cần kiểm tra: {9}.",
                    res.Pipes, res.Elbows, res.Tees, res.Transitions, res.Crosses, res.Risers, res.Traps, model.Slope.ToString("0.##", CultureInfo.InvariantCulture), model.TopMm.ToString("0", CultureInfo.InvariantCulture), res.Failures.Count, res.Cleanouts, res.Caps);
                TaskDialog d = new TaskDialog("HDTOOL - Dựng ống thoát nước xong");
                d.MainInstruction = res.Pipes > 0 ? "Đã dựng hệ thống ống thoát nước." : "Chưa dựng được ống nào.";
                d.MainContent = msg;
                if (res.Failures.Count > 0) d.ExpandedContent = string.Join("\n", res.Failures.Take(40).ToArray()) + (res.Failures.Count > 40 ? "\n..." : "") + "\n\nNhật ký: %LOCALAPPDATA%\\HDTOOL\\Logs\\CadDrain_build.log";
                d.Show();
            });
        }
    }
}
