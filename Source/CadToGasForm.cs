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
    /// Dựng Ống Gas Từ CAD (Version 131): nhận diện tuyến ống gas 1 nét theo layer, đọc ghi chú size (mũi tên trước, text gần sau,
    /// lan truyền qua cút, dừng ở refnet), ghép Type gas có sẵn, dựng ống Ø41.3 + cút chếch + DAIKIN Refnet. Modeless, ESC để đóng.
    /// </summary>
    public class CadToGasForm : HDToolBaseForm
    {
        private UIDocument _uidoc;
        private Document _doc;
        private List<ImportInstance> _cads = new List<ImportInstance>();
        private List<PipeType> _pipeTypes = new List<PipeType>();
        private List<PipingSystemType> _systems = new List<PipingSystemType>();
        private List<Level> _levels = new List<Level>();
        private List<FamilySymbol> _accessories = new List<FamilySymbol>();
        private GasRawData _raw; private ElementId _rawCad = ElementId.InvalidElementId;
        private GasNetwork _net;
        private Dictionary<string, string> _keyType = new Dictionary<string, string>();
        private Dictionary<string, string> _keyText = new Dictionary<string, string>();
        private bool _builtOnce, _busy, _filling;
        private const string NONE = "-- chọn --";

        private ComboBox cmbCad, cmbLayer, cmbSystem, cmbLevel, cmbRefnet;
        private TextBox txtElev;
        private WinForms.Label lblDiag, lblSum, lblStatus, lblElevReq;
        private DataGridView gridMap, gridRuns;
        private CadGasCanvas canvas;
        private CheckBox chkAutoRefnet, chkStraighten;
        private Button btnBuild;
        private HDToolStepBar steps;
        private HDToolSegmented seg3D, segTab;
        private HDToolKpiCard kRuns, kLen, kRefnet, kElbow, kMiss;

        private static readonly DColor[] Palette = {
            DColor.FromArgb(96,165,250), DColor.FromArgb(52,211,153), DColor.FromArgb(251,191,36), DColor.FromArgb(167,139,250),
            DColor.FromArgb(244,114,182), DColor.FromArgb(45,212,191), DColor.FromArgb(251,146,60), DColor.FromArgb(163,230,53),
            DColor.FromArgb(232,121,249), DColor.FromArgb(56,189,248), DColor.FromArgb(250,204,21), DColor.FromArgb(74,222,128), DColor.FromArgb(248,113,113) };

        public CadToGasForm(UIDocument uidoc)
        {
            _uidoc = uidoc; _doc = uidoc.Document;
            BuildUi();
            LoadRevitData();
        }

        public void UpdateContext(UIDocument uidoc)
        {
            if (uidoc == null || uidoc.Document.Equals(_doc)) return;
            _uidoc = uidoc; _doc = uidoc.Document; _raw = null; _net = null;
            LoadRevitData(); FillTables();
        }

        // =============================== GIAO DIỆN (Version 136: header + thanh bước + KPI + thẻ bo góc) ===============================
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

        private WinForms.Label Hint(string t, int left)
        {
            WinForms.Label l = new WinForms.Label();
            l.Text = t; l.AutoSize = true; l.Font = HDToolTheme.Caption; l.ForeColor = HDToolTheme.Text3;
            l.Anchor = AnchorStyles.Left; l.Margin = new Padding(left, 0, 0, 4);
            _wrapLabels.Add(l);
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

        /// <summary>Hàng 2 ô: half = chia đôi 50/50, ngược lại ô trái giãn hết, ô phải vừa nội dung.</summary>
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
            HDToolSegmented s = new HDToolSegmented(); s.Items = items; s.Height = 32; s.Anchor = AnchorStyles.Left; s.Margin = new Padding(0, 7, 8, 7);
            s.Width = s.PreferredWidth;
            return s;
        }

        private static void FitSeg(HDToolSegmented s) { s.Width = s.PreferredWidth; }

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
            Text = "HDTOOL - Dựng Ống Gas (VRV) 3D Từ CAD Link";
            ClientSize = new Size(1280, 880);
            MinimumSize = new Size(1120, 760);
            StartPosition = FormStartPosition.CenterScreen;
            Font = HDToolTheme.Body;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 4; root.Margin = new Padding(0); root.Padding = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            Controls.Add(root);

            // --- Header + thanh bước ---
            HDToolHeader head = new HDToolHeader();
            head.IconKey = "cad2gas"; head.Title = "Dựng Ống Gas (VRV) 3D Từ CAD Link";
            head.Subtitle = "1 nét CAD = 1 ống Revit · size đọc từ ghi chú · Refnet tự xoay theo hướng CAD";
            head.Chips = new string[] { "Không khoá Revit", "ESC đóng" };
            head.Dock = DockStyle.Fill; head.Margin = new Padding(0);
            root.Controls.Add(head, 0, 0);
            steps = new HDToolStepBar();
            steps.Steps = new string[] { "Chọn CAD & quét tuyến", "Kiểm tra Type ống", "Thiết lập Revit", "Dựng mô hình" };
            steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0);
            root.Controls.Add(steps, 0, 1);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0); body.Padding = new Padding(0);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 2);

            // --- Cột trái: thẻ 1 (Nguồn CAD & nhận diện) + thẻ 3 (Thiết lập Revit) ---
            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0);
            body.Controls.Add(_side, 0, 0);

            HDToolCardPanel c1 = new HDToolCardPanel(); c1.Padding = new Padding(14, 8, 14, 12);
            TableLayoutPanel s1 = Stack();
            HDToolSectionLabel sec1 = new HDToolSectionLabel(); sec1.Text = "1 · Nguồn CAD & nhận diện"; sec1.DotColor = DColor.FromArgb(37, 99, 235); sec1.Height = 26; sec1.Dock = DockStyle.Fill; sec1.Margin = new Padding(0);
            Put(s1, sec1);
            cmbCad = Combo(); cmbLayer = Combo();
            HDToolButton bPickCad = B("Pick CAD", false);
            Put(s1, Field(Cap("File CAD Link"), Row(cmbCad, bPickCad, false)));
            Put(s1, Field(Cap("Layer ống gas (tự chọn layer có chữ GAS)"), cmbLayer));
            HDToolButton bScan = B("Quét Toàn Bộ CAD", true); bScan.Height = 36; bScan.Anchor = AnchorStyles.Left | AnchorStyles.Right; bScan.Margin = new Padding(0, 8, 0, 4);
            Put(s1, bScan);
            HDToolButton bPick = B("Pick chọn tuyến", false), bBox = B("Quét vùng (Box)", false);
            Put(s1, Row(bPick, bBox, true));
            lblDiag = Hint("Chưa quét. Bấm [Quét Toàn Bộ CAD] (lần đầu đọc DWG mất vài giây).", 0); lblDiag.ForeColor = HDToolTheme.Text2; lblDiag.Margin = new Padding(0, 8, 0, 0);
            Put(s1, lblDiag);
            c1.Controls.Add(s1);

            HDToolCardPanel c3 = new HDToolCardPanel(); c3.Padding = new Padding(14, 8, 14, 12);
            TableLayoutPanel s3 = Stack();
            HDToolSectionLabel sec3 = new HDToolSectionLabel(); sec3.Text = "3 · Thiết lập Revit"; sec3.DotColor = DColor.FromArgb(234, 88, 12); sec3.Height = 26; sec3.Dock = DockStyle.Fill; sec3.Margin = new Padding(0);
            Put(s3, sec3);
            cmbSystem = Combo(); cmbLevel = Combo(); cmbRefnet = Combo();
            Put(s3, Row(Field(Cap("Hệ thống ống"), cmbSystem), Field(Cap("Tầng đang vẽ"), cmbLevel), true));
            txtElev = new TextBox(); txtElev.Width = 110; txtElev.Anchor = AnchorStyles.Left; txtElev.Margin = new Padding(0, 2, 8, 2);
            lblElevReq = new WinForms.Label(); lblElevReq.AutoSize = true; lblElevReq.Anchor = AnchorStyles.Left; lblElevReq.Margin = new Padding(0, 2, 0, 2); lblElevReq.Text = "mm · bắt buộc tự nhập";
            FlowLayoutPanel elevP = new FlowLayoutPanel(); elevP.AutoSize = true; elevP.AutoSizeMode = AutoSizeMode.GrowAndShrink; elevP.WrapContents = false; elevP.Margin = new Padding(0); elevP.Anchor = AnchorStyles.Left;
            elevP.Controls.Add(txtElev); elevP.Controls.Add(lblElevReq);
            WinForms.Label capElev = Cap("Cao độ tim ống so với sàn (mm) *");
            Put(s3, Field(capElev, elevP));
            HDToolButton bLoad = B("Load...", false);
            Put(s3, Field(Cap("Bộ chia (Refnet)"), Row(cmbRefnet, bLoad, false)));
            HDToolSwitch swRef = new HDToolSwitch(); swRef.Text = "Refnet theo hướng block CAD"; swRef.Checked = true; swRef.Anchor = AnchorStyles.Left | AnchorStyles.Right; swRef.Margin = new Padding(0, 10, 0, 0);
            chkAutoRefnet = swRef;
            Put(s3, swRef); Put(s3, Hint("Chữ T không có block thì tự đặt Refnet", 44));
            HDToolSwitch swStr = new HDToolSwitch(); swStr.Text = "Nắn nhánh thẳng vào Refnet"; swStr.Checked = true; swStr.Anchor = AnchorStyles.Left | AnchorStyles.Right; swStr.Margin = new Padding(0, 4, 0, 0);
            chkStraighten = swStr;
            Put(s3, swStr); Put(s3, Hint("Không bẻ cút ở đầu nhánh", 44));
            WinForms.Label fixedInfo = Hint("Ø ống 41.3 mm cố định · cút theo Routing Preferences", 0);
            fixedInfo.Margin = new Padding(0, 10, 0, 0);
            Put(s3, fixedInfo);
            c3.Controls.Add(s3);

            _sideCards = new HDToolCardPanel[] { c1, c3 };
            _side.Controls.Add(c1); _side.Controls.Add(c3);
            _side.Resize += (s1_, e1_) => LayoutSide();
            lblDiag.TextChanged += (s1_, e1_) => LayoutSide();

            // --- Vùng chính: KPI + mặt bằng + bảng ---
            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill; main.ColumnCount = 1; main.RowCount = 2; main.Margin = new Padding(0); main.Padding = new Padding(2, 12, 12, 12);
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 88)); main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(main, 1, 0);

            TableLayoutPanel kp = new TableLayoutPanel();
            kp.Dock = DockStyle.Fill; kp.ColumnCount = 5; kp.RowCount = 1; kp.Margin = new Padding(0, 0, 0, 12); kp.Padding = new Padding(0);
            for (int i = 0; i < 5; i++) kp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            kp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            kRuns = Kpi("hash", DColor.FromArgb(37, 99, 235), "Đoạn ống", "đoạn");
            kLen = Kpi("ruler", DColor.FromArgb(124, 58, 237), "Tổng chiều dài", "m");
            kRefnet = Kpi("valve", DColor.FromArgb(234, 88, 12), "Refnet", "bộ");
            kElbow = Kpi("pipe", DColor.FromArgb(22, 163, 74), "Cút chếch", "cái");
            kMiss = Kpi("hash", HDToolTheme.Ok, "Chưa có Type", "đoạn"); kMiss.Margin = new Padding(0);
            kp.Controls.Add(kRuns, 0, 0); kp.Controls.Add(kLen, 1, 0); kp.Controls.Add(kRefnet, 2, 0); kp.Controls.Add(kElbow, 3, 0); kp.Controls.Add(kMiss, 4, 0);
            main.Controls.Add(kp, 0, 0);

            TableLayoutPanel work = new TableLayoutPanel();
            work.Dock = DockStyle.Fill; work.ColumnCount = 2; work.RowCount = 1; work.Margin = new Padding(0); work.Padding = new Padding(0);
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); work.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 470));
            work.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.Controls.Add(work, 0, 1);

            // Thẻ mặt bằng
            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0, 0, 12, 0); cv.Padding = new Padding(1);
            TableLayoutPanel cvl = new TableLayoutPanel(); cvl.Dock = DockStyle.Fill; cvl.ColumnCount = 1; cvl.RowCount = 2; cvl.Margin = new Padding(0);
            cvl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); cvl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            TableLayoutPanel cvh = new TableLayoutPanel(); cvh.Dock = DockStyle.Fill; cvh.ColumnCount = 3; cvh.RowCount = 1; cvh.Margin = new Padding(0); cvh.Padding = new Padding(13, 0, 8, 0);
            cvh.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); cvh.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); cvh.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            cvh.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            WinForms.Label cvt = new WinForms.Label(); cvt.Text = "Xem trước mặt bằng"; cvt.Font = HDToolTheme.CardTitle; cvt.AutoSize = true; cvt.Anchor = AnchorStyles.Left;
            seg3D = Seg("Mặt bằng 2D", "3D");
            HDToolButton bFit = B("Vừa khung", false); bFit.Anchor = AnchorStyles.Left;
            cvh.Controls.Add(cvt, 0, 0); cvh.Controls.Add(seg3D, 1, 0); cvh.Controls.Add(bFit, 2, 0);
            canvas = new CadGasCanvas(); canvas.Dock = DockStyle.Fill; canvas.Margin = new Padding(0);
            canvas.TypeNameOf = EffectiveType; canvas.TypeColor = ColorOf;
            cvl.Controls.Add(cvh, 0, 0); cvl.Controls.Add(canvas, 0, 1);
            cv.Controls.Add(cvl);
            work.Controls.Add(cv, 0, 0);

            // Thẻ bảng (2 tab)
            HDToolCardPanel tb = new HDToolCardPanel(); tb.Dock = DockStyle.Fill; tb.Margin = new Padding(0); tb.Padding = new Padding(1);
            TableLayoutPanel tbl = new TableLayoutPanel(); tbl.Dock = DockStyle.Fill; tbl.ColumnCount = 1; tbl.RowCount = 3; tbl.Margin = new Padding(0);
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            FlowLayoutPanel tbh = new FlowLayoutPanel(); tbh.Dock = DockStyle.Fill; tbh.WrapContents = false; tbh.Margin = new Padding(0); tbh.Padding = new Padding(10, 0, 0, 0);
            segTab = Seg("2 · Ghi chú → Type (0)", "Danh sách đoạn (0)");
            tbh.Controls.Add(segTab);
            Panel gh = new Panel(); gh.Dock = DockStyle.Fill; gh.Margin = new Padding(0);
            gridMap = MakeGrid();
            gridMap.Columns.Add(TextCol("Ghi chú trong CAD", 150, true));
            gridMap.Columns.Add(TextCol("Số đoạn", 60, false));
            gridMap.Columns.Add(ComboCol("Type Revit", 150));
            gridMap.Columns.Add(TextCol("Ø (mm)", 60, false));
            gridRuns = MakeGrid(); gridRuns.Visible = false;
            gridRuns.Columns.Add(TextCol("STT", 40, false));
            gridRuns.Columns.Add(TextCol("Ghi chú", 100, false));
            gridRuns.Columns.Add(ComboCol("Type Revit", 130));
            gridRuns.Columns.Add(TextCol("Dài (m)", 60, false));
            gridRuns.Columns.Add(TextCol("Cút", 90, false));
            gridRuns.Columns.Add(TextCol("Nguồn cỡ ống", 110, true));
            gh.Controls.Add(gridMap); gh.Controls.Add(gridRuns);
            lblSum = new WinForms.Label(); lblSum.Dock = DockStyle.Fill; lblSum.TextAlign = ContentAlignment.MiddleLeft; lblSum.Font = HDToolTheme.Caption; lblSum.ForeColor = HDToolTheme.Text2;
            lblSum.AutoEllipsis = true; lblSum.Padding = new Padding(10, 0, 8, 0); lblSum.Margin = new Padding(0); lblSum.Text = "Chưa có dữ liệu. Quét CAD ở thẻ 1 bên trái.";
            tbl.Controls.Add(tbh, 0, 0); tbl.Controls.Add(gh, 0, 1); tbl.Controls.Add(lblSum, 0, 2);
            tb.Controls.Add(tbl);
            work.Controls.Add(tb, 1, 0);

            // --- Chân: trạng thái + nút ---
            TableLayoutPanel foot = new TableLayoutPanel(); foot.Dock = DockStyle.Fill; foot.ColumnCount = 3; foot.RowCount = 1; foot.Margin = new Padding(0); foot.Padding = new Padding(16, 0, 16, 0);
            foot.BackColor = HDToolTheme.Surface;
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foot.Paint += (s1_, e1_) => { using (Pen p = new Pen(HDToolTheme.Line)) e1_.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold;
            lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            foot.Resize += (s1_, e1_) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - 520), 0); };
            HDToolButton bClose = B("Đóng (ESC)", false); bClose.Height = 40; bClose.Anchor = AnchorStyles.Right; bClose.Margin = new Padding(0, 0, 10, 0);
            HDToolButton bBuild = B("DỰNG MÔ HÌNH REVIT 3D", true); bBuild.Height = 40; bBuild.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            bBuild.AutoSize = false; bBuild.Size = new Size(260, 40); bBuild.Anchor = AnchorStyles.Right; bBuild.Margin = new Padding(0);
            btnBuild = bBuild;
            foot.Controls.Add(lblStatus, 0, 0); foot.Controls.Add(bClose, 1, 0); foot.Controls.Add(bBuild, 2, 0);
            root.Controls.Add(foot, 0, 3);

            // --- Sự kiện ---
            bPickCad.Click += (s1_, e1_) => PickCad();
            cmbCad.SelectedIndexChanged += (s1_, e1_) => LoadLayers();
            bScan.Click += (s1_, e1_) => Scan(0);
            bBox.Click += (s1_, e1_) => Scan(1);
            bPick.Click += (s1_, e1_) => Scan(2);
            bFit.Click += (s1_, e1_) => canvas.Fit();
            seg3D.SelectedIndexChanged += (s1_, e1_) => { canvas.Is3D = seg3D.SelectedIndex == 1; canvas.Fit(); };
            segTab.SelectedIndexChanged += (s1_, e1_) => { gridMap.Visible = segTab.SelectedIndex == 0; gridRuns.Visible = segTab.SelectedIndex == 1; UpdateSum(); };
            canvas.RunClicked += SelectRunRow;
            txtElev.TextChanged += (s1_, e1_) => { double v; if (TryElev(out v)) canvas.ElevationMm = v; UpdateStatus(); };
            gridMap.CurrentCellDirtyStateChanged += (s1_, e1_) => { if (gridMap.IsCurrentCellDirty) gridMap.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            gridRuns.CurrentCellDirtyStateChanged += (s1_, e1_) => { if (gridRuns.IsCurrentCellDirty) gridRuns.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            gridMap.CellValueChanged += GridMap_CellValueChanged;
            gridRuns.CellValueChanged += GridRuns_CellValueChanged;
            // Bấm / gõ vào bất kỳ ô nào của dòng (kể cả ô chọn Type) -> canvas zoom tới tuyến + nhấp nháy (V140)
            gridRuns.CellMouseDown += (s1_, e1_) => { if (e1_.RowIndex >= 0) FocusRunRow(e1_.RowIndex, true); };
            gridRuns.SelectionChanged += (s1_, e1_) => { if (!_filling && gridRuns.ContainsFocus && gridRuns.CurrentRow != null) FocusRunRow(gridRuns.CurrentRow.Index, false); };
            HDToolTheme.StrongRowSelect(gridRuns);
            bLoad.Click += (s1_, e1_) => LoadRefnetFamily();
            btnBuild.Click += (s1_, e1_) => Build();
            bClose.Click += (s1_, e1_) => Close();
            Shown += (s1_, e1_) => LayoutSide();
            UpdateStatus();
        }

        /// <summary>Dòng chú thích dưới bảng, theo tab đang mở.</summary>
        private void UpdateSum()
        {
            if (lblSum == null) return;
            if (_net == null) { lblSum.Text = "Chưa có dữ liệu. Quét CAD ở thẻ 1 bên trái."; lblSum.ForeColor = HDToolTheme.Text2; return; }
            if (segTab.SelectedIndex == 0)
            {
                int n = _keyText.Count, m = _keyText.Keys.Count(k => { string t; return _keyType.TryGetValue(k, out t) && !string.IsNullOrEmpty(t); });
                lblSum.Text = m < n ? string.Format("Đã ghép {0}/{1} ghi chú · dòng đỏ: chọn Type ở cột Type Revit", m, n) : string.Format("Đã ghép đủ {0}/{1} ghi chú với Type gas Revit", m, n);
                lblSum.ForeColor = m < n ? HDToolTheme.Err : HDToolTheme.Ok;
            }
            else
            {
                int nb = _net.Junctions.Count(j => j.FromBlock);
                lblSum.Text = string.Format("Bấm 1 dòng để zoom tới đoạn ống · Refnet: {0} theo block, {1} tự đặt", nb, _net.Junctions.Count - nb);
                lblSum.ForeColor = HDToolTheme.Text2;
            }
        }

        private DataGridView MakeGrid()
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill; g.BorderStyle = BorderStyle.None; g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false;
            g.RowHeadersVisible = false; g.SelectionMode = DataGridViewSelectionMode.FullRowSelect; g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; g.EditMode = DataGridViewEditMode.EditOnEnter;
            g.RowTemplate.Height = 26; g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            g.DataError += (s, e) => { e.ThrowException = false; };
            return g;
        }

        private DataGridViewTextBoxColumn TextCol(string h, int w, bool fill)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = h; c.ReadOnly = true; c.FillWeight = w; c.MinimumWidth = Math.Max(40, TextRenderer.MeasureText(h, Font).Width + 18);
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }

        private DataGridViewComboBoxColumn ComboCol(string h, int w)
        {
            DataGridViewComboBoxColumn c = new DataGridViewComboBoxColumn();
            c.HeaderText = h; c.FillWeight = w; c.MinimumWidth = 120; c.FlatStyle = FlatStyle.Flat;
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
        private void LoadRevitData()
        {
            _cads = new FilteredElementCollector(_doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().ToList();
            cmbCad.Items.Clear();
            foreach (ImportInstance c in _cads) cmbCad.Items.Add(CadName(c));
            if (_cads.Count > 0) cmbCad.SelectedIndex = 0; else cmbLayer.Items.Clear();

            _pipeTypes = new FilteredElementCollector(_doc).OfClass(typeof(PipeType)).Cast<PipeType>().ToList();
            _pipeTypes.Sort((a, b) =>
            {
                double a1, a2, b1, b2;
                bool pa = CadGasService.TryParseTypeName(a.Name, out a1, out a2), pb = CadGasService.TryParseTypeName(b.Name, out b1, out b2);
                if (pa != pb) return pa ? -1 : 1;
                if (pa) { int c = a1.CompareTo(b1); return c != 0 ? c : a2.CompareTo(b2); }
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            List<string> names = new List<string> { NONE };
            names.AddRange(_pipeTypes.Select(p => p.Name).Distinct());
            foreach (DataGridView g in new[] { gridMap, gridRuns })
            {
                DataGridViewComboBoxColumn c = (DataGridViewComboBoxColumn)g.Columns[g == gridMap ? 2 : 2];
                c.Items.Clear(); foreach (string n in names) c.Items.Add(n);
            }

            _systems = new FilteredElementCollector(_doc).OfClass(typeof(PipingSystemType)).Cast<PipingSystemType>().OrderBy(x => x.Name).ToList();
            cmbSystem.Items.Clear(); foreach (PipingSystemType st in _systems) cmbSystem.Items.Add(st.Name);
            int si = _systems.FindIndex(x => Has(x.Name, "refriger") || Has(x.Name, "gas") || Has(x.Name, "lạnh"));
            if (cmbSystem.Items.Count > 0) cmbSystem.SelectedIndex = si >= 0 ? si : 0;

            _levels = new FilteredElementCollector(_doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).ToList();
            cmbLevel.Items.Clear(); foreach (Level l in _levels) cmbLevel.Items.Add(l.Name);
            int li = -1;
            try { if (_uidoc.ActiveView.GenLevel != null) li = _levels.FindIndex(l => l.Id == _uidoc.ActiveView.GenLevel.Id); } catch { }
            if (cmbLevel.Items.Count > 0) cmbLevel.SelectedIndex = li >= 0 ? li : 0;

            LoadRefnetList(null);
        }

        private static bool Has(string s, string k) { return (s ?? "").IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0; }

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

        private void LoadLayers()
        {
            cmbLayer.Items.Clear();
            if (cmbCad.SelectedIndex < 0) return;
            List<string> layers = CadToDuctService.GetLayersFromCadLink(_cads[cmbCad.SelectedIndex], _doc);
            foreach (string l in layers) cmbLayer.Items.Add(l);
            int i = layers.FindIndex(l => Has(l, "GAS")); if (i < 0) i = layers.FindIndex(l => Has(l, "REF"));
            if (cmbLayer.Items.Count > 0) cmbLayer.SelectedIndex = i >= 0 ? i : 0;
        }

        private void LoadRefnetList(string prefer)
        {
            _accessories = new FilteredElementCollector(_doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_PipeAccessory)
                .Cast<FamilySymbol>().OrderBy(f => f.FamilyName + " : " + f.Name).ToList();
            cmbRefnet.Items.Clear();
            cmbRefnet.Items.Add("(không đặt Refnet)");
            foreach (FamilySymbol f in _accessories) cmbRefnet.Items.Add(f.FamilyName + " : " + f.Name);
            int i = prefer != null ? _accessories.FindIndex(f => f.FamilyName == prefer) : _accessories.FindIndex(f => Has(f.FamilyName, "refnet") && Has(f.FamilyName, "thangtam")); // ưu tiên refnet đồng tâm
            if (i < 0 && prefer == null) i = _accessories.FindIndex(f => Has(f.FamilyName, "refnet"));
            cmbRefnet.SelectedIndex = i >= 0 ? i + 1 : 0;
        }

        private FamilySymbol SelectedRefnet { get { int i = cmbRefnet.SelectedIndex - 1; return i >= 0 && i < _accessories.Count ? _accessories[i] : null; } }

        private void LoadRefnetFamily()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Revit Family (*.rfa)|*.rfa"; dlg.Title = "Chọn family bộ chia gas (DAIKIN Refnet.rfa)";
            string def = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "ADDIN REVIT", "FAMILY");
            if (Directory.Exists(def)) dlg.InitialDirectory = def;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            string path = dlg.FileName;
            HDToolModelessHost.Run(uiapp =>
            {
                try
                {
                    Family fam = null;
                    using (Transaction t = new Transaction(_doc, "HDTOOL - Load Family Refnet"))
                    {
                        t.Start();
                        if (!_doc.LoadFamily(path, out fam)) fam = null;
                        t.Commit();
                    }
                    string name = fam != null ? fam.Name : Path.GetFileNameWithoutExtension(path);
                    BeginInvoke((MethodInvoker)(() => { LoadRefnetList(name); SetStatus("Đã load family " + name + ".", false); }));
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
                    Reference r = _uidoc.Selection.PickObject(ObjectType.Element, "Click chọn bản vẽ CAD Link chứa tuyến ống gas:");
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

        // =============================== QUÉT ===============================
        /// <param name="mode">0 = toàn bộ, 1 = khoanh vùng, 2 = pick 1 tuyến (lấy cả cụm nối liền)</param>
        private void Scan(int mode)
        {
            if (_busy) return;
            if (cmbCad.SelectedIndex < 0) { SetStatus("Chưa có CAD Link. Bấm [Pick CAD] để chọn.", true); return; }
            if (cmbLayer.SelectedItem == null) { SetStatus("Chưa chọn layer ống gas.", true); return; }
            ImportInstance cad = _cads[cmbCad.SelectedIndex];
            string layer = cmbLayer.SelectedItem.ToString();
            _busy = true;
            SetStatus("Đang đọc bản vẽ CAD...", false);
            HDToolModelessHost.Run(uiapp =>
            {
                bool hidden = false;
                try
                {
                    if (_raw == null || _rawCad != cad.Id) { _raw = CadGasService.LoadFromCadLink(_doc, cad, false); _rawCad = cad.Id; }
                    if (_raw.Polys.Count == 0)
                    {
                        string st = _raw.Status; _raw = null;
                        BeginInvoke((MethodInvoker)(() => SetStatus("Không đọc được nét CAD: " + st, true)));
                        return;
                    }
                    GasP? bmin = null, bmax = null; GasP? pick = null;
                    if (mode == 1)
                    {
                        BeginInvoke((MethodInvoker)(() => Hide())); hidden = true;
                        PickedBox box = _uidoc.Selection.PickBox(PickBoxStyle.Crossing, "Kéo khung bao vùng tuyến ống gas cần dựng:");
                        bmin = new GasP(Math.Min(box.Min.X, box.Max.X) * CadGasService.FT, Math.Min(box.Min.Y, box.Max.Y) * CadGasService.FT);
                        bmax = new GasP(Math.Max(box.Min.X, box.Max.X) * CadGasService.FT, Math.Max(box.Min.Y, box.Max.Y) * CadGasService.FT);
                    }
                    else if (mode == 2)
                    {
                        BeginInvoke((MethodInvoker)(() => Hide())); hidden = true;
                        XYZ gp = null;
                        try { Reference r = _uidoc.Selection.PickObject(ObjectType.PointOnElement, "Click vào 1 nét ống gas trên CAD Link:"); if (r != null) gp = r.GlobalPoint; }
                        catch (Autodesk.Revit.Exceptions.OperationCanceledException) { throw; }
                        catch { }
                        if (gp == null) gp = _uidoc.Selection.PickPoint("Click vào 1 nét ống gas trên CAD Link:");
                        pick = new GasP(gp.X * CadGasService.FT, gp.Y * CadGasService.FT);
                    }
                    GasNetwork net = CadGasService.Recognize(_raw, layer, bmin, bmax);
                    if (pick.HasValue && net.Runs.Count > 0) net = CadGasService.KeepConnected(net, pick.Value);
                    net.Diag = _raw.Status;
                    CadGasBuilder.WriteLog("CadGas_scan.log", "HDTOOL - Quét ống gas " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + _raw.Status + "\r\n" + CadGasService.Describe(net));
                    BeginInvoke((MethodInvoker)(() => ApplyNetwork(net)));
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { BeginInvoke((MethodInvoker)(() => SetStatus("Đã huỷ chọn.", false))); }
                catch (Exception ex) { BeginInvoke((MethodInvoker)(() => SetStatus("Lỗi quét: " + ex.Message, true))); }
                finally
                {
                    _busy = false;
                    if (hidden) BeginInvoke((MethodInvoker)(() => { Show(); Activate(); }));
                }
            });
        }

        private void ApplyNetwork(GasNetwork net)
        {
            _net = net; _builtOnce = false;
            // Ghép ghi chú -> Type (giữ lựa chọn cũ của người dùng nếu cùng ghi chú)
            List<string> typeNames = _pipeTypes.Select(p => p.Name).ToList();
            _keyText.Clear();
            foreach (GasRun r in net.Runs)
            {
                if (!r.HasLabel) continue;
                string k = r.Key;
                if (!_keyText.ContainsKey(k)) _keyText[k] = r.LabelRaw;
                else if (!_keyText[k].Split(new[] { " ; " }, StringSplitOptions.None).Contains(r.LabelRaw)) _keyText[k] += " ; " + r.LabelRaw;
                if (!_keyType.ContainsKey(k)) _keyType[k] = CadGasService.MatchTypeName(r.A, r.B, typeNames);
            }
            canvas.Network = net; canvas.SelectedRun = -1;
            FillTables();
            canvas.Fit();
            lblDiag.Text = string.Format("{0} · ghi chú: {1} có mũi tên, {2} không mũi tên · {3} cỡ ống.", net.Diag, net.ArrowTextCount, net.PlainTextCount, _keyText.Count);
        }

        private string EffectiveType(GasRun r)
        {
            if (!string.IsNullOrEmpty(r.ManualType)) return r.ManualType;
            string t;
            return r.HasLabel && _keyType.TryGetValue(r.Key, out t) ? t : "";
        }

        private DColor ColorOf(string typeName)
        {
            int i = _pipeTypes.FindIndex(p => p.Name == typeName);
            return Palette[(i < 0 ? 0 : i) % Palette.Length];
        }

        private void FillTables()
        {
            _filling = true;
            try
            {
                gridMap.Rows.Clear(); gridRuns.Rows.Clear();
                if (_net == null)
                {
                    foreach (HDToolKpiCard k in new HDToolKpiCard[] { kRuns, kLen, kRefnet, kElbow, kMiss }) k.Value = "—";
                    segTab.SetItemText(0, "2 · Ghi chú → Type (0)"); segTab.SetItemText(1, "Danh sách đoạn (0)"); FitSeg(segTab);
                    UpdateSum(); return;
                }
                foreach (string k in _keyText.Keys.OrderBy(x => x, StringComparer.Ordinal).OrderBy(x => ParseKeyB(x)).ToList())
                {
                    int n = _net.Runs.Count(r => r.HasLabel && r.Key == k);
                    string tn; _keyType.TryGetValue(k, out tn);
                    int row = gridMap.Rows.Add(_keyText[k], n, string.IsNullOrEmpty(tn) ? NONE : tn, "41.3");
                    gridMap.Rows[row].Tag = k;
                    if (string.IsNullOrEmpty(tn)) gridMap.Rows[row].DefaultCellStyle.BackColor = HDToolTheme.ErrSoft;
                }
                foreach (GasRun r in _net.Runs)
                {
                    string tn = EffectiveType(r);
                    List<double> el = r.ElbowAngles;
                    string elb = el.Count == 0 ? "—" : el.Count + " (" + string.Join("°, ", el.Distinct().Select(a => a.ToString("0")).ToArray()) + "°)";
                    int row = gridRuns.Rows.Add((r.Id + 1).ToString(), r.HasLabel ? r.LabelRaw : "—", string.IsNullOrEmpty(tn) ? NONE : tn,
                        (r.LengthMm / 1000.0).ToString("0.00", CultureInfo.InvariantCulture), elb, SourceText(r));
                    DataGridViewRow gr = gridRuns.Rows[row];
                    gr.Tag = r.Id;
                    if (string.IsNullOrEmpty(tn)) { gr.DefaultCellStyle.BackColor = HDToolTheme.ErrSoft; gr.Cells[5].Style.ForeColor = HDToolTheme.Err; }
                }
                int bad = _net.Runs.Count(r => string.IsNullOrEmpty(EffectiveType(r)));
                int ne = _net.Runs.Sum(r => r.ElbowAngles.Count);
                int nb = _net.Junctions.Count(j => j.FromBlock);
                kRuns.Value = _net.Runs.Count.ToString();
                kLen.Value = (_net.Runs.Sum(r => r.LengthMm) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);
                kRefnet.Value = _net.Junctions.Count.ToString();
                kElbow.Value = ne.ToString();
                kMiss.KpiColor = bad > 0 ? HDToolTheme.Err : HDToolTheme.Ok; kMiss.Value = bad.ToString();
                segTab.SetItemText(0, "2 · Ghi chú → Type (" + _keyText.Count + ")"); segTab.SetItemText(1, "Danh sách đoạn (" + _net.Runs.Count + ")"); FitSeg(segTab);
                UpdateSum();
            }
            finally { _filling = false; }
            canvas.Invalidate();
            UpdateStatus();
        }

        private static double ParseKeyB(string k) { string[] p = k.Split('/'); double v = 0; if (p.Length == 2) double.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v); return v; }

        private string SourceText(GasRun r)
        {
            if (!string.IsNullOrEmpty(r.ManualType)) return "Chọn tay";
            switch (r.Source)
            {
                case GasSizeSource.Arrow: return r.SourcePolys.Count > 1 ? "Mũi tên + lan truyền" : "Mũi tên";
                case GasSizeSource.Text: return "Text gần";
                case GasSizeSource.Propagated: return "Text gần + lan truyền";
                default: return "Chưa có";
            }
        }

        private void GridMap_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0 || e.ColumnIndex != 2) return;
            string k = gridMap.Rows[e.RowIndex].Tag as string; if (k == null) return;
            string v = Convert.ToString(gridMap.Rows[e.RowIndex].Cells[2].Value);
            _keyType[k] = v == NONE ? "" : v;
            HDToolGridMulti.Defer(this, FillTables);
        }

        private void GridRuns_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0 || e.ColumnIndex != 2 || _net == null) return;
            int id = (int)gridRuns.Rows[e.RowIndex].Tag;
            GasRun r = _net.Runs[id];
            string v = Convert.ToString(gridRuns.Rows[e.RowIndex].Cells[2].Value);
            if (v == NONE) v = "";
            string mapped; _keyType.TryGetValue(r.Key ?? "", out mapped);
            r.ManualType = (r.HasLabel && v == mapped) ? "" : v;
            HDToolGridMulti.Defer(this, () => { FillTables(); SelectRunRow(id); });
        }

        /// <summary>Dòng bảng Tuyến ống -> zoom canvas tới tuyến đó và cho nhấp nháy. force = người dùng bấm chuột (luôn nhấp nháy lại).</summary>
        private void FocusRunRow(int id, bool force)
        {
            if (_net == null || id < 0 || id >= _net.Runs.Count) return;
            if (!force && id == canvas.SelectedRun) return;
            canvas.SelectedRun = id; canvas.FitRun(id); canvas.Flash();
        }

        private void SelectRunRow(int id)
        {
            if (id < 0 || id >= gridRuns.Rows.Count) return;
            if (segTab.SelectedIndex != 1) segTab.SelectedIndex = 1;
            _filling = true;
            try { gridRuns.ClearSelection(); gridRuns.Rows[id].Selected = true; gridRuns.FirstDisplayedScrollingRowIndex = Math.Max(0, id - 2); gridRuns.CurrentCell = gridRuns.Rows[id].Cells[0]; }
            catch { }
            finally { _filling = false; }
            canvas.SelectedRun = id; canvas.Invalidate();
        }

        // =============================== TRẠNG THÁI / DỰNG ===============================
        private bool TryElev(out double v)
        {
            return double.TryParse(txtElev.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        private void SetStatus(string s, bool warn)
        {
            lblStatus.Text = "● " + s;
            lblStatus.ForeColor = warn ? HDToolTheme.Err : HDToolTheme.Ok;
            lblStatus.BackColor = warn ? HDToolTheme.ErrSoft : HDToolTheme.OkSoft;
        }

        private void UpdateStatus()
        {
            double v; bool ok = TryElev(out v);
            lblElevReq.Text = ok ? "mm · bắt buộc tự nhập" : "mm · chưa nhập (ví dụ 2850)";
            lblElevReq.ForeColor = ok ? HDToolTheme.Text3 : HDToolTheme.Err;
            txtElev.BackColor = ok ? HDToolTheme.Input : HDToolTheme.ErrSoft;
            int bad = _net == null ? 0 : _net.Runs.Count(r => string.IsNullOrEmpty(EffectiveType(r)));
            steps.Current = _net == null || _net.Runs.Count == 0 ? 0 : bad > 0 ? 1 : !ok ? 2 : _builtOnce ? 4 : 3;
            btnBuild.Enabled = _net != null && _net.Runs.Count > 0 && bad == 0 && ok && !_busy;
            if (_net == null) SetStatus("Sẵn sàng. Chọn CAD Link và layer, bấm [Quét Toàn Bộ CAD].", false);
            else if (_net.Runs.Count == 0) SetStatus("Không tìm thấy nét ống nào trên layer đã chọn.", true);
            else if (bad > 0) SetStatus("Còn " + bad + " tuyến ống chưa có size (dòng đỏ): chọn Type ở cột \"Type Revit\".", true);
            else if (!ok) SetStatus("Nhập cao độ tim ống so với sàn (mm) để bật nút Dựng.", true);
            else SetStatus("Sẵn sàng dựng " + _net.Runs.Count + " tuyến ống gas.", false);
        }

        private void Build()
        {
            if (_net == null || _busy) return;
            double elev; if (!TryElev(out elev)) { UpdateStatus(); return; }
            if (cmbSystem.SelectedIndex < 0 || cmbLevel.SelectedIndex < 0) { SetStatus("Chưa chọn hệ thống ống / tầng.", true); return; }
            if (_builtOnce)
            {
                TaskDialog td = new TaskDialog("HDTOOL - Dựng ống gas");
                td.MainInstruction = "Kết quả quét này đã được dựng 1 lần.";
                td.MainContent = "Dựng thêm sẽ tạo một lớp ống chồng lên ống cũ.";
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Huỷ, không dựng chồng");
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Vẫn dựng thêm một lớp");
                if (td.Show() != TaskDialogResult.CommandLink2) return;
            }
            GasBuildOptions o = new GasBuildOptions();
            o.SystemTypeId = _systems[cmbSystem.SelectedIndex].Id;
            o.LevelId = _levels[cmbLevel.SelectedIndex].Id;
            o.OffsetMm = elev;
            o.Refnet = SelectedRefnet;
            o.AutoRefnet = chkAutoRefnet.Checked;
            o.Straighten = chkStraighten.Checked;
            Dictionary<string, ElementId> byName = new Dictionary<string, ElementId>();
            foreach (PipeType p in _pipeTypes) if (!byName.ContainsKey(p.Name)) byName[p.Name] = p.Id;
            o.TypeOf = r => { string n = EffectiveType(r); ElementId id; return !string.IsNullOrEmpty(n) && byName.TryGetValue(n, out id) ? id : ElementId.InvalidElementId; };
            GasNetwork net = _net;
            _busy = true; btnBuild.Enabled = false; btnBuild.Text = "ĐANG DỰNG...";
            HDToolModelessHost.Run(uiapp =>
            {
                GasBuildResult res = null;
                try { res = CadGasBuilder.Build(_doc, net, o); }
                catch (Exception ex) { res = new GasBuildResult(); res.Failures.Add("Lỗi: " + ex.Message); }
                finally
                {
                    _busy = false;
                    BeginInvoke((MethodInvoker)(() => { btnBuild.Text = "DỰNG MÔ HÌNH REVIT 3D"; UpdateStatus(); }));
                }
                if (res.Pipes > 0) _builtOnce = true;
                string msg = string.Format("Đã dựng {0} tuyến ({1} ống Ø41.3) ở cao độ {2} mm so với sàn.\nCút chếch: {3} · Refnet: {4} ({5} tự đặt).\nChưa dựng được: {6}.",
                    res.RunsBuilt, res.Pipes, elev.ToString("0", CultureInfo.InvariantCulture), res.Elbows, res.Refnets, res.RefnetAuto, res.Failures.Count);
                TaskDialog d = new TaskDialog("HDTOOL - Dựng ống gas xong");
                d.MainInstruction = res.Pipes > 0 ? "Đã dựng hệ thống ống gas." : "Chưa dựng được ống nào.";
                d.MainContent = msg;
                if (res.Failures.Count > 0) d.ExpandedContent = string.Join("\n", res.Failures.Take(40).ToArray()) + (res.Failures.Count > 40 ? "\n..." : "") + "\n\nNhật ký: %LOCALAPPDATA%\\HDTOOL\\Logs\\CadGas_build.log";
                d.Show();
            });
        }
    }
}
