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
        private double _lastHigh = double.NaN;   // NaN = mặc định (tầng thiết bị - 300)
        private const string NONE = "-- chọn --";
        private static readonly string[] StdSizes = { "DN32", "DN40", "DN50", "DN65", "DN80", "DN100", "DN125", "DN150", "DN200" };
        private static readonly int[] FixOrder = { CadDrainService.FIX_SAN, CadDrainService.FIX_XI, CadDrainService.FIX_TIEU, CadDrainService.FIX_LAVABO, CadDrainService.FIX_BEP, CadDrainService.FIX_GIAT, CadDrainService.FIX_DEV, CadDrainService.FIX_NONE };

        private class LayerRow { public WaterLayerInfo Info; public CheckBox Chk; public ComboBox Sys; public WinForms.Label Cap; public TableLayoutPanel Box; }
        private readonly List<LayerRow> _rows = new List<LayerRow>();

        private ComboBox cmbCad, cmbAddLayer, cmbType, cmbTrap, cmbClean, cmbCap, cmbVpTee, cmbWye, cmbLevel, cmbRef;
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

            cmbType = Combo(); cmbTrap = Combo(); cmbClean = Combo(); cmbCap = Combo(); cmbVpTee = Combo(); cmbWye = Combo();
            HDToolButton bLoad = B("Load...", false);
            HDToolCardPanel c4 = Card(Group("Loại ống & phụ kiện"),
                Field(Cap("Pipe Type ống thoát"), cmbType), Hint("Cút · Côn theo Routing Preferences của Pipe Type"),
                Field(Cap("Y 45° nối nhánh (cùng tuyến, trục đứng, thông tắc)"), cmbWye), Hint("Tool tự đặt family này tại mọi điểm nhập nhánh (không cần sửa Routing Preferences). Mục đầu = theo Routing Preferences"),
                Field(Cap("Xi phông cho Thoát sàn"), Row(cmbTrap, bLoad, false)), Hint("Không chọn = Thoát sàn cũng nối 2 chếch 45°"),
                Field(Cap("Nắp thông tắc"), cmbClean), Hint("Thông tắc: ống kéo dài 200mm + chếch 45° hướng lên + ống 50mm + nắp; ống đứng nối Y 45° + 1 chếch 45°"),
                Field(Cap("Nắp bịt đầu chờ ống đứng"), cmbCap), Hint("Đặt ở đỉnh mọi ống đứng (đầu chờ thiết bị). Mục đầu = nắp theo Routing Preferences của Pipe Type"),
                Field(Cap("Tê nối ống thông hơi (VP)"), cmbVpTee), Hint("VP nối T 90° vào ống thoát bằng family này (tool tự đặt, không cần sửa Routing Preferences). Không chọn = Y 45° + chếch 45°"));

            cmbLevel = Combo(); cmbRef = Combo();
            txtSlope = Num(MemNumText("SLOPE", "2")); txtTop = Num(MemNumText("TOP", "500")); txtVp = Num(MemNumText("VPZ"));
            HDToolCardPanel c5 = Card(Group("Cao độ & độ dốc"), Field(Cap("Tầng đặt thiết bị (đầu chờ)"), cmbLevel),
                Field(Cap("Cao độ ống ngang tính theo Level"), cmbRef), Hint("Mặc định Level dưới: vẽ tầng 2 thì cao độ ống tính theo Level 1 (ống treo dưới sàn tầng 2)"),
                Field(Cap("Độ dốc chung"), Unit(txtSlope, "%  (sửa từng đoạn ở bảng)")),
                Field(Cap("Đỉnh ống đứng / đầu chờ"), Unit(txtTop, "mm so với tầng thiết bị")),
                Field(Cap("Đáy ống thông hơi VP (bắt buộc nhập, dựng phẳng)"), Unit(txtVp, "mm so với Level ống ngang")),
                Hint("Cao độ điểm cao nhất mỗi cụm nhập khi bấm điểm đó trên mặt bằng (cao độ đáy ống, so với Level ống ngang)."));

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
            segView = Seg("2D", "3D"); segMode = Seg("Xem", "Điểm cao nhất", "Điểm cuối", "Đảo hướng", "Gán đầu thoát", "Thông tắc", "Trục đứng");
            HDToolButton bFit = B("Vừa khung", false); bFit.Margin = new Padding(0, 7, 0, 7);
            cvh.Controls.Add(segView); cvh.Controls.Add(bFit); cvh.Controls.Add(segMode);
            // 7 chế độ: khung hẹp thì đổi nhãn ngắn để không bị che chữ (gợi ý đầy đủ hiện trên mặt bằng)
            string[] modeFull = { "Xem", "Điểm cao nhất", "Điểm cuối", "Đảo hướng", "Gán đầu thoát", "Thông tắc", "Trục đứng" };
            string[] modeShort = { "Xem", "Cao nhất", "Cuối", "Đảo", "Gán loại", "Thông tắc", "Trục đứng" };
            cvh.Resize += (s_, e_) =>
            {
                int avail = cvh.ClientSize.Width - cvh.Padding.Horizontal - 8;
                for (int i = 0; i < modeFull.Length; i++) segMode.SetItemText(i, modeFull[i]);
                if (segMode.PreferredWidth > avail) for (int i = 0; i < modeShort.Length; i++) segMode.SetItemText(i, modeShort[i]);
                FitSeg(segMode);
            };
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
            DataGridViewTextBoxColumn cday = TextCol("Đáy đầu → cuối", 96); cday.ToolTipText = "Cao độ đáy ống đầu thượng lưu → hạ lưu (mm so với Level ống ngang)";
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
            DataGridViewTextBoxColumn ctop = TextCol("Đỉnh đứng", 56); ctop.ReadOnly = false; ctop.ToolTipText = "Cao độ đỉnh ống đứng / đầu chờ (mm so với tầng đặt thiết bị), để trống = đỉnh chung";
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
            TableLayoutPanel foot = new TableLayoutPanel(); foot.Dock = DockStyle.Fill; foot.ColumnCount = 5; foot.RowCount = 1; foot.Margin = new Padding(0); foot.Padding = new Padding(16, 0, 16, 0);
            foot.BackColor = HDToolTheme.Surface;
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int fc = 0; fc < 4; fc++) foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foot.Paint += (s_, e_) => { using (Pen p = new Pen(HDToolTheme.Line)) e_.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold;
            lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            foot.Resize += (s_, e_) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - 820), 0); };
            HDToolButton bSave = B("Lưu Cấu Hình", false); bSave.Height = 38; bSave.Anchor = AnchorStyles.Right; bSave.Margin = new Padding(0, 0, 10, 0);
            new ToolTip().SetToolTip(bSave,"Lưu toàn bộ cài đặt (layer → hệ, hệ Revit, Pipe Type, xi phông, nắp, tê VP, Level ống ngang, độ dốc, đầu chờ, đáy VP). Lần sau mở form tự áp dụng, không phải cài lại.");
            bSave.Click += (s_, e_) => SaveConfig();
            HDToolButton bNew = B("Làm Mới", false); bNew.Height = 38; bNew.Anchor = AnchorStyles.Right; bNew.Margin = new Padding(0, 0, 10, 0);
            new ToolTip().SetToolTip(bNew, "Bỏ tuyến ống đã thiết lập lần trước (điểm cao nhất / cuối, đảo hướng, size tay, điểm giao...) và quét lại từ đầu. Cấu hình chung (hệ, Pipe Type, cao độ) vẫn giữ.");
            bNew.Click += (s_, e_) => ResetRoute();
            HDToolButton bClose = B("Đóng (ESC)", false); bClose.Height = 38; bClose.Anchor = AnchorStyles.Right; bClose.Margin = new Padding(0, 0, 10, 0);
            HDToolButton bBuild = B("Dựng Mô Hình Revit 3D", true); bBuild.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            bBuild.AutoSize = false; bBuild.Size = new Size(250, 38); bBuild.Anchor = AnchorStyles.Right; bBuild.Margin = new Padding(0);
            btnBuild = bBuild;
            foot.Controls.Add(lblStatus, 0, 0); foot.Controls.Add(bNew, 1, 0); foot.Controls.Add(bSave, 2, 0); foot.Controls.Add(bClose, 3, 0); foot.Controls.Add(bBuild, 4, 0);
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
            // Nhớ mọi lựa chọn cho lần sau (%APPDATA%\HDTOOL\caddrain_systems.txt)
            string[] numKeys = { "SLOPE", "TOP", "VPZ" }; TextBox[] numBoxes = { txtSlope, txtTop, txtVp };   // VPZ: tránh trùng khoá hệ "VP"
            for (int i = 0; i < 3; i++)
            {
                TextBox t = numBoxes[i]; string key = numKeys[i];
                t.TextChanged += (s_, e_) => { double v; if (!_filling && TryNum(t, out v)) Remember(key, t.Text.Trim()); ApplyParams(); };
            }
            cmbType.SelectedIndexChanged += (s_, e_) => { if (!_filling) { if (cmbType.SelectedIndex > 0) Remember("TYPE", cmbType.SelectedItem.ToString()); ApplyParams(); } };
            cmbTrap.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbTrap.SelectedIndex >= 0) Remember("TRAP", cmbTrap.SelectedIndex == 0 ? "-" : cmbTrap.SelectedItem.ToString()); };
            cmbClean.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbClean.SelectedIndex >= 0) Remember("CLEAN", cmbClean.SelectedIndex == 0 ? "-" : cmbClean.SelectedItem.ToString()); };
            cmbCap.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbCap.SelectedIndex >= 0) Remember("CAP", cmbCap.SelectedIndex == 0 ? "-" : cmbCap.SelectedItem.ToString()); };
            cmbWye.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbWye.SelectedIndex >= 0) Remember("WYE", cmbWye.SelectedIndex == 0 ? "-" : cmbWye.SelectedItem.ToString()); };
            cmbVpTee.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbVpTee.SelectedIndex >= 0) Remember("VPTEE", cmbVpTee.SelectedIndex == 0 ? "-" : cmbVpTee.SelectedItem.ToString()); };
            cmbLevel.SelectedIndexChanged += (s_, e_) => { if (cmbLevel.SelectedIndex >= 0 && cmbRef.Items.Count > 0) { bool f0 = _filling; _filling = true; cmbRef.SelectedIndex = Math.Max(0, cmbLevel.SelectedIndex - RefDown()); _filling = f0; } if (_model != null) ApplyParams(); else UpdateStatus(); };
            cmbRef.SelectedIndexChanged += (s_, e_) => { if (!_filling && cmbLevel.SelectedIndex >= 0 && cmbRef.SelectedIndex >= 0) Remember("REFDOWN", (cmbLevel.SelectedIndex - cmbRef.SelectedIndex).ToString(CultureInfo.InvariantCulture)); if (_model != null) ApplyParams(); else UpdateStatus(); };
            canvas.PointClicked += OnPointClicked;
            canvas.JoinClicked += OnJoinClicked;
            gridWarn.CellMouseDown += (s_, e_) => { if (e_.RowIndex >= 0) FocusWarnRow(e_.RowIndex); };
            gridWarn.SelectionChanged += (s_, e_) => { if (!_filling && gridWarn.ContainsFocus && gridWarn.CurrentRow != null) FocusWarnRow(gridWarn.CurrentRow.Index); };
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
                PickMem(cmbType, "TYPE");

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
                cmbLevel.Items.Clear(); cmbRef.Items.Clear(); foreach (Level l in _levels) { cmbLevel.Items.Add(l.Name); cmbRef.Items.Add(l.Name); }
                int li = -1;
                try { if (_uidoc.ActiveView.GenLevel != null) li = _levels.FindIndex(l => l.Id == _uidoc.ActiveView.GenLevel.Id); } catch { }
                if (cmbLevel.Items.Count > 0) { cmbLevel.SelectedIndex = li >= 0 ? li : 0; cmbRef.SelectedIndex = Math.Max(0, cmbLevel.SelectedIndex - RefDown()); }

                LoadTrapList(null);
                PickMem(cmbTrap, "TRAP"); PickMem(cmbClean, "CLEAN"); PickMem(cmbCap, "CAP"); PickMem(cmbVpTee, "VPTEE"); PickMem(cmbWye, "WYE");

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
            TryRestoreRoute();
        }

        // ======================= Tuyến ống lần trước: tự lưu sau mỗi thay đổi, tự mở lại khi mở tool =======================
        private CadDrainService.DrainRouteSave _restore;
        private string _pendingStatus;

        private string RouteDir { get { return Path.Combine(Path.GetDirectoryName(SysMemoryFile), "caddrain_routes"); } }

        private string RouteFile(string cad)
        {
            string key = (_doc != null ? _doc.Title : "") + "__" + cad;
            foreach (char ch in Path.GetInvalidFileNameChars()) key = key.Replace(ch, '_');
            return Path.Combine(RouteDir, key + ".txt");
        }

        private string CurrentCadName() { int i = _cads.FindIndex(c => c.Id == _rawCad); return i >= 0 ? CadName(_cads[i]) : null; }

        private void SaveRoute()
        {
            try
            {
                string cad = CurrentCadName();
                if (_model == null || _net == null || cad == null) return;
                Directory.CreateDirectory(RouteDir);
                File.WriteAllText(RouteFile(cad), CadDrainService.SaveRoute(_model, cad, _lastBox, _lastPick, _joins), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>Mở tool: có tuyến đã lưu của bản vẽ CAD nào trong dự án thì chọn CAD đó, đọc dữ liệu (bộ đệm) và nhận diện lại kèm mọi thiết lập cũ.</summary>
        private void TryRestoreRoute()
        {
            try
            {
                if (!Directory.Exists(RouteDir) || _cads.Count == 0) return;
                int best = -1; DateTime bt = DateTime.MinValue;
                for (int i = 0; i < _cads.Count; i++)
                {
                    string f = RouteFile(CadName(_cads[i]));
                    if (File.Exists(f) && File.GetLastWriteTime(f) > bt) { bt = File.GetLastWriteTime(f); best = i; }
                }
                if (best < 0) return;
                CadDrainService.DrainRouteSave rs = CadDrainService.LoadRoute(File.ReadAllText(RouteFile(CadName(_cads[best])), System.Text.Encoding.UTF8));
                if (rs == null) return;
                if (_rawCad != _cads[best].Id)
                {
                    _filling = true;
                    try { cmbCad.SelectedIndex = best; } finally { _filling = false; }
                    WaterRawData r = CadWaterService.LoadFromCadLink(_doc, _cads[best], false, true);
                    if (r.Lines.Count + r.Polys.Count > 0) { SetRaw(r, _cads[best].Id); FillLayerRows(); }
                }
                _restore = rs;
                if (_raw == null) { SetStatus("Có tuyến ống thiết lập lần trước (" + rs.Time + "). Bấm [Quét Toàn Bộ CAD] để mở lại, hoặc [Làm Mới] để bỏ.", false); return; }
                Recognize(true);
            }
            catch (Exception ex) { _restore = null; SetStatus("Không mở lại được tuyến lần trước: " + ex.Message, true); }
        }

        /// <summary>Nút Làm Mới: bỏ tuyến đã lưu của bản vẽ, quét lại từ đầu (giữ cấu hình chung: hệ, Pipe Type, cao độ...).</summary>
        private void ResetRoute()
        {
            string cad = CurrentCadName();
            try { if (cad != null && File.Exists(RouteFile(cad))) File.Delete(RouteFile(cad)); } catch { }
            _restore = null; _net = null; _model = null; _joins.Clear(); _lastBox = null; _lastPick = null;
            if (_raw != null) { Recognize(true); SetStatus("Đã làm mới: quét lại toàn bộ CAD, bỏ thiết lập tuyến ống cũ.", false); }
            else SetStatus("Đã bỏ tuyến ống lưu lần trước. Bấm [Quét Toàn Bộ CAD] để bắt đầu.", false);
        }

        private void SetStatusLater(string s) { _pendingStatus = s; }

        private void SetRaw(WaterRawData r, ElementId cad)
        {
            _raw = r; _rawCad = cad; _layers = CadWaterService.AnalyzeLayers(r);
            _guess = CadDrainService.GuessLayers(r, _layers);
        }

        // Nhớ hệ Revit đã chọn cho SP / WP / RWP / VP: %APPDATA%\HDTOOL\caddrain_systems.txt
        private static string SysMemoryFile
        {
            get
            {
                string dir = Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR");   // công cụ thử ngoài Revit ghi vào thư mục tạm, không đè cấu hình thật
                if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL");
                return Path.Combine(dir, "caddrain_systems.txt");
            }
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
                        if (p.Length == 2 && p[1].Length > 0) m[p[0]] = p[1];
                    }
            }
            catch { }
            return m;
        }

        private static void RememberSys(int code, string sys) { Remember(CadDrainService.SysCode[code], sys); }

        private static string Mem(string key, string def) { string v; return LoadSysMemory().TryGetValue(key, out v) ? v : def; }
        private static double MemNum(string key, double def) { double v; return double.TryParse(Mem(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def; }
        /// <summary>Chữ số đã nhớ cho ô nhập (không phải số = bỏ, trả def).</summary>
        private static string MemNumText(string key, string def = "") { string s = Mem(key, ""); double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? s : def; }

        /// <summary>Số Level ống ngang nằm dưới tầng thiết bị (mặc định 1 = Level dưới).</summary>
        private static int RefDown() { int n; return int.TryParse(Mem("REFDOWN", "1"), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 0 && n < 10 ? n : 1; }

        /// <summary>Chọn mục đã nhớ trong ComboBox (đúng tên); "-" = mục đầu (không chọn). Trả về true nếu có nhớ.</summary>
        private static bool PickMem(ComboBox c, string key)
        {
            string v = Mem(key, null);
            if (v == null) return false;
            if (v == "-") { if (c.Items.Count > 0) c.SelectedIndex = 0; return true; }
            for (int i = 0; i < c.Items.Count; i++) if (string.Equals(Convert.ToString(c.Items[i]), v, StringComparison.OrdinalIgnoreCase)) { c.SelectedIndex = i; return true; }
            return false;
        }

        private static void Remember(string key, string val)
        {
            try
            {
                Dictionary<string, string> m = LoadSysMemory();
                m[key] = val;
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
            if (cmbCap == null) return;
            // nắp bịt đầu chờ: Pipe Fitting loại nắp
            cmbCap.Items.Clear();
            cmbCap.Items.Add("(nắp theo Routing Preferences)");
            foreach (FamilySymbol f in _cleans) cmbCap.Items.Add(f.FamilyName + " : " + f.Name);
            int k = _cleans.FindIndex(f => (Has(f.FamilyName, "nắp bịt") || Has(f.FamilyName, "bịt") || Has(f.FamilyName, "end cap")) && !Has(f.FamilyName, "thông tắc"));
            if (k < 0) k = _cleans.FindIndex(f => (Has(f.FamilyName, "nắp") || Has(f.FamilyName, "cap")) && !Has(f.FamilyName, "thông tắc") && !Has(f.FamilyName, "clean"));
            cmbCap.SelectedIndex = k >= 0 ? k + 1 : 0;
            // tê 90° nối VP: Pipe Fitting có Part Type = Tee
            _tees = _traps.Where(f => PartOf(f) == PartType.Tee).ToList();
            cmbVpTee.Items.Clear();
            cmbVpTee.Items.Add("(không - Y 45° + chếch 45°)");
            foreach (FamilySymbol f in _tees) cmbVpTee.Items.Add(f.FamilyName + " : " + f.Name);
            string brand = SelectedType != null ? SelectedType.Name : "";
            int ti = _tees.FindIndex(f => brand.Length > 0 && brand.Split(new[] { '_', ' ', '-' }, StringSplitOptions.RemoveEmptyEntries).Any(w => w.Length >= 4 && Has(f.FamilyName, w)) && !Has(f.FamilyName, "y "));
            if (ti < 0) ti = _tees.FindIndex(f => (Has(f.FamilyName, "pvc") || Has(f.FamilyName, "hdpe") || Has(f.FamilyName, "nhựa")) && (Has(f.FamilyName, "tê") || Has(f.FamilyName, "tee")));
            if (ti < 0) ti = _tees.FindIndex(f => Has(f.FamilyName, "pvc") || Has(f.FamilyName, "hdpe") || Has(f.FamilyName, "nhựa"));
            cmbVpTee.SelectedIndex = ti >= 0 ? ti + 1 : 0;   // không đoán được thì để trống, Sếp tự chọn (tool nhớ)
            // Y 45°: Pipe Fitting tên có chữ Y / wye / lateral / chếch nhánh (ưu tiên cùng hãng Pipe Type)
            _wyes = _traps.Where(f => f.Category != null && f.Category.Id.IntegerValue == (int)BuiltInCategory.OST_PipeFitting).ToList();
            cmbWye.Items.Clear();
            cmbWye.Items.Add("(theo Routing Preferences của Pipe Type)");
            foreach (FamilySymbol f in _wyes) cmbWye.Items.Add(f.FamilyName + " : " + f.Name);
            Func<FamilySymbol, bool> isY = f => IsWyeName(f.FamilyName) || IsWyeName(f.Name);
            Func<FamilySymbol, bool> sameBrand = f => brand.Length > 0 && brand.Split(new[] { '_', ' ', '-' }, StringSplitOptions.RemoveEmptyEntries).Any(w => w.Length >= 4 && Has(f.FamilyName, w));
            int yi = _wyes.FindIndex(f => isY(f) && sameBrand(f) && IsWyeName(f.Name));
            if (yi < 0) yi = _wyes.FindIndex(f => isY(f) && sameBrand(f));
            if (yi < 0) yi = _wyes.FindIndex(f => isY(f) && (Has(f.FamilyName, "pvc") || Has(f.FamilyName, "hdpe") || Has(f.FamilyName, "nhựa")));
            cmbWye.SelectedIndex = yi >= 0 ? yi + 1 : 0;
        }

        private List<FamilySymbol> _tees = new List<FamilySymbol>();
        private List<FamilySymbol> _wyes = new List<FamilySymbol>();
        private FamilySymbol SelectedWye { get { int i = cmbWye.SelectedIndex - 1; return i >= 0 && i < _wyes.Count ? _wyes[i] : null; } }

        /// <summary>Tên family / type có nghĩa Y 45°: chữ "Y" đứng riêng (Tee+Y, Y_45, chữ Y), wye, lateral, chếch nhánh.</summary>
        private static bool IsWyeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(s, @"(^|[^A-Za-z])[Yy]([^A-Za-z]|$)") || Has(s, "wye") || Has(s, "lateral") || Has(s, "chữ y") || Has(s, "chếch nhánh") || Has(s, "y 45") || Has(s, "y45");
        }
        private FamilySymbol SelectedCap { get { int i = cmbCap.SelectedIndex - 1; return i >= 0 && i < _cleans.Count ? _cleans[i] : null; } }
        private FamilySymbol SelectedVpTee { get { int i = cmbVpTee.SelectedIndex - 1; return i >= 0 && i < _tees.Count ? _tees[i] : null; } }

        private static PartType PartOf(FamilySymbol f)
        {
            try
            {
                Parameter p = f.Family.get_Parameter(BuiltInParameter.FAMILY_CONTENT_PART_TYPE);
                return p != null ? (PartType)p.AsInteger() : PartType.Undefined;
            }
            catch { return PartType.Undefined; }
        }

        private FamilySymbol SelectedTrap { get { int i = cmbTrap.SelectedIndex - 1; return i >= 0 && i < _traps.Count ? _traps[i] : null; } }
        private PipeType SelectedType { get { int i = cmbType.SelectedIndex - 1; return i >= 0 && i < _pipeTypes.Count ? _pipeTypes[i] : null; } }

        /// <summary>Đường kính ngoài (mm) theo Pipe Type đang chọn; 0 nếu không khớp.</summary>
        private double OdFor(string key)
        {
            PipeType pt = SelectedType;
            if (pt == null || string.IsNullOrEmpty(key)) return 0;
            List<double[]> l; _typeSizes.TryGetValue(pt.Id, out l);
            int i = CadDrainService.MatchSize(key, l);
            return i >= 0 ? l[i][1] : 0;
        }

        private string SizeInfo(string key, out bool ok)
        {
            ok = false;
            PipeType pt = SelectedType;
            if (pt == null) return "Chưa chọn Pipe Type";
            double od = OdFor(key);
            if (od > 0) { ok = true; return pt.Name + " · " + key + " (Ø" + od.ToString("0.#", CultureInfo.InvariantCulture) + ")"; }
            List<double[]> l; _typeSizes.TryGetValue(pt.Id, out l);
            string has = l == null || l.Count == 0 ? "Pipe Type không có size nào trong Routing Preferences"
                : "có: " + string.Join(", ", l.Select(s => s[0].ToString("0.#", CultureInfo.InvariantCulture) + "/Ø" + s[1].ToString("0.#", CultureInfo.InvariantCulture)).Distinct().Take(14));
            return pt.Name + " · không có size " + key + " (" + has + ")";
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
                    BeginInvoke((MethodInvoker)(() =>
                    {
                        SetRaw(r, cad.Id); FillLayerRows();
                        try
                        {
                            string f = RouteFile(CadName(cad));
                            if (File.Exists(f)) { _restore = CadDrainService.LoadRoute(File.ReadAllText(f, System.Text.Encoding.UTF8)); if (_restore != null) Recognize(true); }
                        }
                        catch { _restore = null; }
                    }));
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
                // layer đã lưu cấu hình (tick + hệ) ưu tiên hơn đoán; layer lưu là bỏ tick vẫn hiện để bật lại
                Dictionary<string, string> mem = LoadSysMemory();
                Func<WaterLayerInfo, bool> shown = l => _guess.ContainsKey(l.Name) || mem.ContainsKey("L:" + l.Name);
                foreach (WaterLayerInfo li in _layers.Where(shown)) AddLayerRow(li, true);
                cmbAddLayer.Items.Clear();
                cmbAddLayer.Items.Add("+ Chọn thêm layer nét ống...");
                foreach (WaterLayerInfo li in _layers.Where(l => !shown(l))) cmbAddLayer.Items.Add(li.Name);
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
            // cấu hình đã lưu: "L:<layer>" = "<hệ>|<tick 1/0>"
            string[] lm = (Mem("L:" + li.Name, "") ?? "").Split('|'); int ms;
            if (lm.Length == 2 && int.TryParse(lm[0], out ms) && ms >= 0 && ms < r.Sys.Items.Count) { r.Sys.SelectedIndex = ms; r.Chk.Checked = lm[1] == "1"; }
            Put(r.Box, r.Chk); Put(r.Box, r.Cap); Put(r.Box, r.Sys);
            Put(_layerStack, r.Box);
            _rows.Add(r);
            UpdateLayerCap(r);
            r.Chk.CheckedChanged += (s_, e_) => { RememberLayer(r); UpdateLayerCap(r); Recognize(); };
            r.Sys.SelectedIndexChanged += (s_, e_) => { RememberLayer(r); UpdateLayerCap(r); Recognize(); };
        }

        private void RememberLayer(LayerRow r)
        {
            if (_filling || r.Sys.SelectedIndex < 0) return;
            Remember("L:" + r.Info.Name, r.Sys.SelectedIndex + "|" + (r.Chk.Checked ? "1" : "0"));
        }

        /// <summary>Nút Lưu Cấu Hình: ghi lại toàn bộ cài đặt đang chọn (kể cả mục chưa từng đổi) để lần sau mở form tự áp dụng.</summary>
        private void SaveConfig()
        {
            int n = 0;
            Action<string, string> put = (key, val) => { if (val != null) { Remember(key, val); n++; } };
            for (int i = 0; i < 4; i++) if (cmbSys[i].SelectedIndex >= 0) put(CadDrainService.SysCode[i], cmbSys[i].SelectedItem.ToString());
            if (cmbType.SelectedIndex > 0) put("TYPE", cmbType.SelectedItem.ToString());
            if (cmbTrap.SelectedIndex >= 0) put("TRAP", cmbTrap.SelectedIndex == 0 ? "-" : cmbTrap.SelectedItem.ToString());
            if (cmbClean.SelectedIndex >= 0) put("CLEAN", cmbClean.SelectedIndex == 0 ? "-" : cmbClean.SelectedItem.ToString());
            if (cmbCap.SelectedIndex >= 0) put("CAP", cmbCap.SelectedIndex == 0 ? "-" : cmbCap.SelectedItem.ToString());
            if (cmbWye.SelectedIndex >= 0) put("WYE", cmbWye.SelectedIndex == 0 ? "-" : cmbWye.SelectedItem.ToString());
            if (cmbVpTee.SelectedIndex >= 0) put("VPTEE", cmbVpTee.SelectedIndex == 0 ? "-" : cmbVpTee.SelectedItem.ToString());
            if (cmbLevel.SelectedIndex >= 0 && cmbRef.SelectedIndex >= 0) put("REFDOWN", (cmbLevel.SelectedIndex - cmbRef.SelectedIndex).ToString(CultureInfo.InvariantCulture));
            double v;
            if (TryNum(txtSlope, out v)) put("SLOPE", txtSlope.Text.Trim());
            if (TryNum(txtTop, out v)) put("TOP", txtTop.Text.Trim());
            if (TryNum(txtVp, out v)) put("VPZ", txtVp.Text.Trim());
            int nl = 0;
            foreach (LayerRow r in _rows) if (r.Sys.SelectedIndex >= 0) { Remember("L:" + r.Info.Name, r.Sys.SelectedIndex + "|" + (r.Chk.Checked ? "1" : "0")); nl++; }
            SaveRoute();
            SetStatus("Đã lưu cấu hình: " + n + " cài đặt + " + nl + " layer" + (_model != null ? " + tuyến ống" : "") + ". Lần sau mở form tự áp dụng, không phải cài lại.", false);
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
        /// <summary>Câu trả lời điểm giao theo vị trí (giữ khi quét lại): 1 cùng 1 tuyến, 2 tách rời.</summary>
        private List<KeyValuePair<GasP, int>> _joins = new List<KeyValuePair<GasP, int>>();

        private void Recognize() { Recognize(true); }

        private void Recognize(bool fit)
        {
            if (_filling || _raw == null) return;
            WaterNetwork old = _net;
            CadDrainService.DrainRouteSave rs = old == null ? _restore : null;   // mở lại tuyến lần trước: áp lên lần nhận diện đầu tiên
            _restore = null;
            if (rs != null) { old = rs.Net; _lastBox = rs.Box; _lastPick = rs.Pick; _joins = rs.Joins.ToList(); }
            WaterNetwork net = CadWaterService.Recognize(_raw, LayerMap(), _lastBox, _lastPick);
            if (old != null)
            {
                bool changed = false;
                foreach (WPiece p in old.Pieces.Where(x => rs != null || !string.IsNullOrEmpty(x.Manual) || !x.Gray))
                {
                    WPiece q = net.Pieces.FirstOrDefault(x => (GasP.Dist(x.A, p.A) < 1 && GasP.Dist(x.B, p.B) < 1) || (rs != null && GasP.Dist(x.A, p.B) < 1 && GasP.Dist(x.B, p.A) < 1));
                    if (q == null) continue;
                    if (!string.IsNullOrEmpty(p.Manual)) { q.Manual = p.Manual; changed = true; }
                    if (q.Gray != p.Gray && (rs != null || !p.Gray)) { foreach (WPiece g in net.Pieces.Where(x => x.Group == q.Group)) g.Gray = p.Gray; changed = true; }
                }
                if (changed) CadWaterService.Finish(net);
            }
            List<DrainJoinAsk> asks = CadDrainService.FindJoins(net, _raw, _joins);
            if (CadDrainService.ApplyJoins(net, asks)) CadWaterService.Finish(net);
            _net = net; _builtOnce = false;
            _model = CadDrainService.Create(net, _raw, rs != null ? rs.Model : _model);
            if (rs != null) SetStatusLater("Đã mở lại tuyến ống thiết lập lần trước (" + rs.Time + "): " + _model.Clusters.Count(c => c.Ready) + " cụm đủ điểm. Sửa tiếp rồi Dựng, hoặc bấm [Làm Mới] để quét lại từ đầu.");
            _model.Asks = asks;
            ApplyParams(false);
            canvas.Model = _model; canvas.SelectedPiece = -1;
            FillTables();
            if (fit) canvas.Fit(); else canvas.Invalidate();
            foreach (LayerRow r in _rows) UpdateLayerCap(r);
            lblDiag.Text = string.Format("{0} · {1} ghi chú size · {2} cụm · {3} đầu có block thiết bị{4}",
                _raw.Status, net.SizeTexts.Count, _model.Clusters.Count, _model.Ends.Values.Count(c => !string.IsNullOrEmpty(c.Block)),
                _lastBox != null ? " · vùng chọn" : _lastPick.HasValue ? " · 1 tuyến pick" : "");
        }

        /// <summary>Đọc độ dốc chung / đỉnh ống đứng / cao độ VP vào mô hình rồi giải lại.</summary>
        private void ApplyParams() { ApplyParams(true); }

        private int RefIndex()
        {
            int ri = cmbRef.SelectedIndex;
            if (ri < 0 || ri >= _levels.Count) ri = Math.Max(0, cmbLevel.SelectedIndex - 1);
            return Math.Min(ri, Math.Max(0, _levels.Count - 1));
        }

        private string RefName() { return _levels.Count > 0 ? _levels[RefIndex()].Name : "tầng"; }

        private void ApplyParams(bool refill)
        {
            double v;
            if (_model != null)
            {
                if (TryNum(txtSlope, out v) && v > 0 && v < 50) _model.Slope = v;
                if (TryNum(txtTop, out v)) _model.TopMm = v;
                _model.VpMm = TryNum(txtVp, out v) ? v : double.NaN;   // trống = chưa nhập -> lỗi chặn Dựng nếu có ống VP
                // Mọi cao độ ống tính theo Level ống ngang (cmbRef); đầu chờ / VP nhập theo tầng thiết bị (cmbLevel), cộng FixMm
                // Trục đứng: Level dưới -> Level trên của tầng thiết bị (không có thì -1000 / +3500)
                int li = cmbLevel.SelectedIndex;
                if (li >= 0 && li < _levels.Count)
                {
                    double z0 = _levels[RefIndex()].Elevation * 304.8, zf = _levels[li].Elevation * 304.8;
                    _model.FixMm = zf - z0;
                    _model.StackBotMm = li > 0 ? _levels[li - 1].Elevation * 304.8 - z0 : zf - z0 - 1000;
                    _model.StackTopMm = li < _levels.Count - 1 ? _levels[li + 1].Elevation * 304.8 - z0 : zf - z0 + 3500;
                }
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
            else if (canvas.Mode == 2) { if (c != null) { c.Out = c.Out == n ? null : n; c.StackSet = -1; c.StackP = null; Changed(n); } }
            else if (canvas.Mode == 6)
            {
                WEnd ve = _net.Ends.FirstOrDefault(x => x.N == n);
                if (ve != null && ve.P.Sys == CadDrainService.VP) { ToggleVpStack(ve); return; }
                if (c == null) return;
                if (c.Out == n) { c.StackSet = c.Stack != null ? 0 : 1; c.StackP = null; Changed(n); }
                else OnPointClicked(n.P, at);
            }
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

        /// <summary>Chế độ Trục đứng: đặt trục (bắt vào tâm vòng tròn / block trục CAD gần chỗ bấm) cho điểm cuối gần nhất.</summary>
        private void OnPointClicked(GasP p, Point at)
        {
            if (_model == null) return;
            DrainCluster best = null; double bd = double.MaxValue;
            foreach (DrainCluster c in _model.Clusters)
                if (c.Out != null) { double d = GasP.Dist(c.Out.P, p); if (d < bd) { bd = d; best = c; } }
            if (best == null) { canvas.ShowTip("Chưa có ▼ điểm cuối nào - chỉ điểm cuối trước (chế độ [Điểm cuối]).", at); return; }
            if (bd > 3000) { canvas.ShowTip("Bấm gần ▼ điểm cuối hơn (trong 3m) để đặt trục cho cụm đó.", at); return; }
            GasP snap = _model.StackMarkNear(p, 150) ?? p;
            best.StackSet = 1; best.StackP = snap;
            Changed(best.Out);
            canvas.ShowTip("Cụm " + (_model.Clusters.IndexOf(best) + 1) + ": đặt trục đứng" + (GasP.Dist(snap, p) > 0.01 ? " vào tâm ký hiệu CAD" : " tại chỗ bấm"), at);
        }

        private void ToggleVpStack(WEnd e)
        {
            bool on = _model.VpStacks.Contains(e);
            if (!on && _model.VpJoins.Any(j => j.End.N == e.N)) { canvas.ShowTip("Đầu ống VP này chạm ống thoát - đã nối T vào ống thoát, không đặt trục.", canvas.PointToClient(Cursor.Position)); return; }
            _model.VpStackSet[e.N] = on ? 0 : 1;
            Changed(e.N);
            canvas.ShowTip(on ? "Bỏ trục đứng thông hơi tại đoạn " + (e.P.Id + 1) : "Đặt trục đứng thông hơi tại đoạn " + (e.P.Id + 1) + " (Level dưới → Level trên)", canvas.PointToClient(Cursor.Position));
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
                    lo.Checked = c.Out == n; lo.Click += delegate { c.Out = c.Out == n ? null : n; c.StackSet = -1; c.StackP = null; Changed(n); };
                    cm.Items.Add(lo);
                    if (c.Out == n)
                    {
                        ToolStripMenuItem st = new ToolStripMenuItem("Nối vào trục đứng (Y 45° + 1 chếch 45°, Level dưới → Level trên)");
                        st.Checked = c.Stack != null; st.Click += delegate { c.StackSet = c.Stack != null ? 0 : 1; c.StackP = null; Changed(n); };
                        cm.Items.Add(st);
                    }
                }
            }
            WEnd vend = _net.Ends.FirstOrDefault(x => x.N == n);
            if (vend != null && vp)
            {
                ToolStripMenuItem vs = new ToolStripMenuItem("Trục đứng thông hơi tại đầu ống này (Level dưới → Level trên, Y 45° + chếch 45° hướng lên)");
                vs.Checked = _model.VpStacks.Contains(vend); vs.Click += delegate { ToggleVpStack(vend); };
                cm.Items.Add(vs);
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
            l.Text = "Cụm " + (_model.Clusters.IndexOf(c) + 1) + " · cao độ ĐÁY ống tại điểm cao nhất (mm, so với " + RefName() + "):";
            TextBox t = new TextBox(); t.Width = 110; t.Margin = new Padding(0, 2, 8, 2);
            t.Text = (c.High == n && !double.IsNaN(c.HighMm) ? c.HighMm : !double.IsNaN(_lastHigh) ? _lastHigh : _model.FixMm + MemNum("HIGH", -300)).ToString("0", CultureInfo.InvariantCulture);
            HDToolButton ok = B("Áp (Enter)", true);
            FlowLayoutPanel r = new FlowLayoutPanel(); r.AutoSize = true; r.AutoSizeMode = AutoSizeMode.GrowAndShrink; r.WrapContents = false; r.Margin = new Padding(0);
            r.Controls.Add(t); r.Controls.Add(ok);
            Put(p, l); Put(p, r);
            Action apply = () =>
            {
                double v;
                if (!TryNum(t, out v)) { t.BackColor = HDToolTheme.ErrSoft; return; }
                c.High = n; c.HighMm = v; _lastHigh = v;
                Remember("HIGH", (v - _model.FixMm).ToString("0", CultureInfo.InvariantCulture));   // nhớ theo độ sâu dưới tầng thiết bị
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
                    string role = cl == null ? (vp ? "Thông hơi" : "") : cl.High == e.N ? "▲ Cao nhất" : cl.Out == e.N ? (cl.Stack != null ? "▼ Cuối → trục" : "▼ Cuối") : "";
                    bool riser = _model.HasRiser(e);
                    int row = gridEnds.Rows.Add((e.P.Id + 1).ToString(), cl != null ? (_model.Clusters.IndexOf(cl) + 1).ToString() : "", string.IsNullOrEmpty(e.P.Eff) ? "?" : e.P.Eff, role,
                        CadDrainService.FixNames[cfg != null ? cfg.Fix : 0], riser ? F0(_model.TopRaw(e.N)) : "", F0(_model.Bottom(e.P, e.N)), cfg != null ? cfg.Block : "", _model.HasClean(e));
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
                if (SelectedVpTee == null && _model.VpJoins.Count > 0)
                    _warn.Add(new KeyValuePair<int, string>(1, "Chưa chọn family Tê nối ống thông hơi: VP sẽ nối Y 45° + chếch 45° thay cho T (dự án chưa load family Pipe Fitting loại Tee)."));
                foreach (KeyValuePair<int, string> w in _warn)
                {
                    string lv = w.Key == 0 ? "Lỗi" : w.Key == 1 ? "Kiểm tra" : "Thông tin";
                    int r = gridWarn.Rows.Add(lv, w.Value);
                    gridWarn.Rows[r].Tag = w.Value;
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
            SaveRoute();   // V163: tự lưu tuyến ống sau mỗi thay đổi -> lần sau mở tool tự mở lại
        }

        private void UpdateSum()
        {
            if (lblSum == null) return;
            if (_net == null) { lblSum.Text = "Chưa có dữ liệu. Chọn CAD Link rồi bấm [Quét Toàn Bộ CAD]."; return; }
            switch (segTab.SelectedIndex)
            {
                case 0: lblSum.Text = "Ghi chú DN·· ghép size danh định của Pipe Type ống thoát. Đổi Pipe Type ở thẻ \"Loại ống & phụ kiện\"."; break;
                case 1: lblSum.Text = "Đỏ = chưa có size · vàng = đã đảo hướng. Dốc %: để trống = độ dốc chung, gõ số để sửa riêng đoạn. Đáy đầu → cuối theo hướng chảy (mm so với Level ống ngang). Shift / Ctrl + bấm: chọn nhiều dòng, tích Đảo / Dựng cả vùng, chuột phải: đặt Size hàng loạt."; break;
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

        /// <summary>Bấm dòng cảnh báo: phóng tới vị trí lỗi; nếu là điểm giao chưa xác nhận thì hỏi luôn.</summary>
        private void FocusWarnRow(int row)
        {
            if (_model == null || row < 0 || row >= gridWarn.Rows.Count) return;
            string s = gridWarn.Rows[row].Tag as string;
            if (s == null) return;
            int pid; GasP at;
            if (_model.WarnPiece.TryGetValue(s, out pid) && pid >= 0 && pid < _net.Pieces.Count) FocusPiece(pid, true);
            else if (_model.WarnAt.TryGetValue(s, out at))
            {
                canvas.FocusPoint(at);
                DrainJoinAsk a = _model.Asks.FirstOrDefault(x => x.Ans == 0 && GasP.Dist(x.P, at) < 1);
                if (a != null) BeginInvoke((MethodInvoker)(() => OnJoinClicked(a, canvas.ScreenOf(a.P))));
            }
            else canvas.ShowTip("Cảnh báo chung - không gắn với vị trí cụ thể.", canvas.PointToClient(Cursor.Position));
        }

        /// <summary>Điểm giao: hỏi cùng 1 tuyến (nối) hay 2 tuyến tách rời (đi vượt, không nối).</summary>
        private void OnJoinClicked(DrainJoinAsk a, Point at)
        {
            ContextMenuStrip cm = new ContextMenuStrip();
            ToolStripMenuItem head = new ToolStripMenuItem("Điểm giao " + (a.Cross ? "cắt chéo" : "nhánh vuông góc") + (a.Auto ? " (tự nhận: " + a.Why + ")" : "") + " - thoát nước không nối bằng T vuông góc");
            head.Enabled = false; cm.Items.Add(head); cm.Items.Add(new ToolStripSeparator());
            Action<int> set = v =>
            {
                _joins.RemoveAll(x => GasP.Dist(x.Key, a.P) < 20);
                if (v > 0) _joins.Add(new KeyValuePair<GasP, int>(a.P, v));
                Recognize(false);
                canvas.FocusPoint(a.P);
            };
            ToolStripMenuItem same = new ToolStripMenuItem("Cùng 1 tuyến (nối Y 45°)"); same.Checked = a.Ans == 1; same.Click += delegate { set(1); };
            ToolStripMenuItem sep = new ToolStripMenuItem("2 tuyến tách rời (đi vượt, không nối)"); sep.Checked = a.Ans == 2; sep.Click += delegate { set(2); };
            cm.Items.Add(same); cm.Items.Add(sep);
            List<DrainJoinAsk> left = _model.Asks.Where(x => x.Ans == 0 && x != a).ToList();
            if (left.Count > 0)
            {
                cm.Items.Add(new ToolStripSeparator());
                Action<int> all = v =>
                {
                    foreach (DrainJoinAsk x in left.Concat(new[] { a })) { _joins.RemoveAll(y => GasP.Dist(y.Key, x.P) < 20); _joins.Add(new KeyValuePair<GasP, int>(x.P, v)); }
                    Recognize(false); canvas.Invalidate();
                };
                ToolStripMenuItem as1 = new ToolStripMenuItem("Tất cả " + (left.Count + 1) + " điểm chưa trả lời: cùng 1 tuyến"); as1.Click += delegate { all(1); };
                ToolStripMenuItem as2 = new ToolStripMenuItem("Tất cả " + (left.Count + 1) + " điểm chưa trả lời: tách rời"); as2.Click += delegate { all(2); };
                cm.Items.Add(as1); cm.Items.Add(as2);
            }
            if (a.Ans != 0 && !a.Auto) { ToolStripMenuItem rs = new ToolStripMenuItem("Bỏ lựa chọn (hỏi lại)"); rs.Click += delegate { set(0); }; cm.Items.Add(rs); }
            cm.Closed += (s_, e_) => BeginInvoke((MethodInvoker)(() => cm.Dispose()));
            cm.Show(canvas, at);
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
            double v; bool numOk = TryNum(txtSlope, out v) && v > 0 && TryNum(txtTop, out v) && (TryNum(txtVp, out v) || _net == null || !_net.Live.Any(p => p.Sys == CadDrainService.VP));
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
            if (_pendingStatus != null) { SetStatus(_pendingStatus, false); _pendingStatus = null; }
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
            o.LevelId = _levels[RefIndex()].Id;   // ống dựng theo Level ống ngang; đầu chờ đã cộng FixMm
            o.PipeTypeId = SelectedType != null ? SelectedType.Id : ElementId.InvalidElementId;
            for (int i = 0; i < 4; i++) o.SystemIds[i] = cmbSys[i].SelectedIndex >= 0 ? _systems[cmbSys[i].SelectedIndex].Id : ElementId.InvalidElementId;
            o.Trap = SelectedTrap;
            o.Clean = SelectedClean;
            o.EndCap = SelectedCap;
            o.VpTee = SelectedVpTee;
            o.Wye = SelectedWye;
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
                string msg = string.Format("Ống: {0} · Cút / chếch: {1} · Tê / Y: {2} · Côn: {3} · Chữ thập: {4}\nỐng đứng: {5} · Xi phông: {6} · Thông tắc: {10} (nắp {11}) · Trục đứng: {12}\nNắp bịt đầu chờ: {13} · VP nối T: {14} · Trục thông hơi: {15} · Y / tê đặt trực tiếp: {16}\nĐộ dốc chung {7}% · đỉnh ống đứng Level + {8} mm.\nChưa dựng được / cần kiểm tra: {9}.",
                    res.Pipes, res.Elbows, res.Tees, res.Transitions, res.Crosses, res.Risers, res.Traps, model.Slope.ToString("0.##", CultureInfo.InvariantCulture), model.TopMm.ToString("0", CultureInfo.InvariantCulture), res.Failures.Count, res.Cleanouts, res.Caps, res.Stacks, res.EndCaps, res.VpTees, res.VpStacks, res.Direct);
                TaskDialog d = new TaskDialog("HDTOOL - Dựng ống thoát nước xong");
                d.MainInstruction = res.Pipes > 0 ? "Đã dựng hệ thống ống thoát nước." : "Chưa dựng được ống nào.";
                d.MainContent = msg;
                if (res.Failures.Count > 0) d.ExpandedContent = string.Join("\n", res.Failures.Take(40).ToArray()) + (res.Failures.Count > 40 ? "\n..." : "") + "\n\nNhật ký: %LOCALAPPDATA%\\HDTOOL\\Logs\\CadDrain_build.log";
                d.Show();
            });
        }
    }
}
