using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Revit.UI;
using WinForms = System.Windows.Forms;
using ComboBox = System.Windows.Forms.ComboBox;
using TextBox = System.Windows.Forms.TextBox;
using Panel = System.Windows.Forms.Panel;
using DColor = System.Drawing.Color;

namespace HDTool
{
    /// <summary>Khung xem ảnh, thu vừa khung, nền tối.</summary>
    public class ViewShotPicture : Control
    {
        private Bitmap _b; public Bitmap Picture { get { return _b; } set { _b = value; Invalidate(); } }
        public ViewShotPicture() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(DColor.FromArgb(31, 36, 48));
            if (_b == null) { TextRenderer.DrawText(g, "Chưa có ảnh. Bấm Chụp Tiếp để chụp.", Font, ClientRectangle, DColor.FromArgb(148, 163, 184), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
            float k = Math.Min((float)Width / _b.Width, (float)Height / _b.Height); int w = (int)(_b.Width * k), h = (int)(_b.Height * k); g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_b, new Rectangle((Width - w) / 2, (Height - h) / 2, w, h));
        }
    }

    /// <summary>1 ô ảnh nhỏ trong dải ảnh đã chụp.</summary>
    public class ViewShotThumb : Control
    {
        public readonly ViewShot S; public bool On;
        public ViewShotThumb(ViewShot s) { S = s; Cursor = Cursors.Hand; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(HDToolTheme.Surface); g.InterpolationMode = InterpolationMode.HighQualityBilinear; int th = TextRenderer.MeasureText("Ág", HDToolTheme.Caption).Height + 8, ih = Height - th - 4;
            if (S.Thumb != null) g.DrawImage(S.Thumb, new Rectangle(2, 2, Width - 4, ih));
            if (S.Render != null) { Size z = TextRenderer.MeasureText("Render", HDToolTheme.Caption); Rectangle r = new Rectangle(Width - z.Width - 14, 6, z.Width + 8, z.Height + 4); using (Brush b = new SolidBrush(HDToolTheme.OkSoft)) g.FillRectangle(b, r); TextRenderer.DrawText(g, "Render", HDToolTheme.Caption, r, HDToolTheme.Ok, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
            TextRenderer.DrawText(g, S.Name, HDToolTheme.Caption, new Rectangle(4, ih + 2, Width - 10, th), HDToolTheme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            using (Pen p = new Pen(On ? HDToolTheme.Accent : HDToolTheme.Line, 2)) g.DrawRectangle(p, 1, 1, Width - 2, Height - 2);
        }
        public static Bitmap Make(Bitmap b) { Bitmap o = new Bitmap(480, 270); using (Graphics g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, 480, 270); } return o; }
    }

    /// <summary>Chụp Ảnh Khung Nhìn: xem ảnh đã chụp, render, lưu, chép. Modeless, ESC để đóng.</summary>
    public class ViewShotForm : HDToolBaseForm
    {
        private static ViewShotForm _one;
        private ViewShot _cur; private bool _filling, _tabRen, _busy, _fix, _closing; private RtRender _rt; private RtScene _scene; private ViewShot _sceneOf, _rtOf; private DateTime _t0; private int _snap;
        private HDToolSegmented segRes, segTab, segLit, segQua, segFmt; private ComboBox cboSty, cboEng; private HDToolSwitch swHide; private TextBox txtName, txtDir;
        private WinForms.Label lblRes, lblEng, lblTitle, lblSize, lblStatus, lblCnt, lblPg; private ViewShotPicture pic; private FlowLayoutPanel strip; private HDToolStepBar steps; private TableLayoutPanel pg, ropt; private Panel bar, _side; private double _p;
        private HDToolButton bGo, bCopy, bSave, bNext, bDel, bStop, bDir, bOpenDir; private readonly List<WinForms.Label> _wrap = new List<WinForms.Label>(); private HDToolCardPanel[] _cards; private readonly WinForms.Timer tick = new WinForms.Timer { Interval = 200 };
        private static readonly int[] Spp = { 12, 40, 120 };

        /// <summary>Mở cửa sổ ảnh, s != null thì thêm ảnh vừa chụp vào danh sách.</summary>
        public static void Open(ViewShot s)
        {
            if (s != null) { ViewShotStore.Add(s); }
            if (_one == null || _one.IsDisposed) { _one = new ViewShotForm(); _one.FormClosed += (a, b) => { _one = null; }; }
            if (s != null || _one._cur == null) _one.Pick(s ?? ViewShotStore.Shots.LastOrDefault()); else _one.Fill();
            HDToolModelessHost.ShowModeless(_one, ViewShotStore.Main);
        }

        public ViewShotForm() { BuildUi(); LoadChoices(); Pick(ViewShotStore.Shots.LastOrDefault()); }

        // =============================== GIAO DIỆN ===============================
        private WinForms.Label Cap(string t) { WinForms.Label l = new WinForms.Label(); l.Text = t; l.AutoSize = true; l.Font = HDToolTheme.BodyBold; l.ForeColor = HDToolTheme.Text2; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 6, 0, 3); return l; }
        private WinForms.Label Hint(string t) { WinForms.Label l = new WinForms.Label(); l.Text = t; l.AutoSize = true; l.Font = HDToolTheme.Caption; l.ForeColor = HDToolTheme.Text2; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 3, 0, 4); _wrap.Add(l); return l; }
        private static HDToolButton B(string t, bool pri) { HDToolButton b = new HDToolButton(); b.Text = t; b.Kind = pri ? HDToolButtonKind.Primary : HDToolButtonKind.Secondary; b.AutoSize = true; b.Height = 32; b.Margin = new Padding(0, 2, 0, 2); return b; }
        private static ComboBox Combo(params string[] it) { ComboBox c = new ComboBox(); c.DropDownStyle = ComboBoxStyle.DropDownList; c.Anchor = AnchorStyles.Left | AnchorStyles.Right; c.Margin = new Padding(0, 2, 0, 2); c.Items.AddRange(it); return c; }
        private static HDToolSegmented Seg(params string[] it) { HDToolSegmented s = new HDToolSegmented(); s.Items = it; s.Height = 34; s.Anchor = AnchorStyles.Left | AnchorStyles.Right; s.Margin = new Padding(0, 2, 0, 2); return s; }
        private static TableLayoutPanel Stack() { TableLayoutPanel t = new TableLayoutPanel(); t.ColumnCount = 1; t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); t.Dock = DockStyle.Fill; t.Margin = new Padding(0); return t; }
        private static void Put(TableLayoutPanel t, Control c) { t.RowCount++; t.RowStyles.Add(new RowStyle(SizeType.AutoSize)); t.Controls.Add(c, 0, t.RowCount - 1); }
        private static HDToolCardPanel Card(string title, DColor dot, out TableLayoutPanel body)
        {
            HDToolCardPanel c = new HDToolCardPanel(); c.Padding = new Padding(14, 8, 14, 12); body = Stack();
            HDToolSectionLabel s = new HDToolSectionLabel(); s.Text = title; s.DotColor = dot; s.Height = 26; s.Dock = DockStyle.Fill; s.Margin = new Padding(0); Put(body, s); c.Controls.Add(body); return c;
        }
        /// <summary>Hàng: cột đầu co giãn, các cột sau vừa chữ.</summary>
        private static TableLayoutPanel Row(params Control[] cs)
        {
            TableLayoutPanel t = new TableLayoutPanel(); t.ColumnCount = cs.Length; t.RowCount = 1; t.Margin = new Padding(0); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); t.Dock = DockStyle.Fill;
            for (int i = 0; i < cs.Length; i++) { t.ColumnStyles.Add(i == 0 ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize)); t.Controls.Add(cs[i], i, 0); }
            return t;
        }
        private void LayoutSide()
        {
            if (_fix || _side == null || _cards == null) return; _fix = true;
            try
            {
                for (int n = 0; n < 3; n++)
                {
                    int w0 = _side.ClientSize.Width, w = w0 - _side.Padding.Horizontal; if (w < 50) return; foreach (WinForms.Label l in _wrap) l.MaximumSize = new Size(Math.Max(40, w - 30), 0);
                    int y = _side.Padding.Top + _side.AutoScrollPosition.Y;
                    foreach (HDToolCardPanel c in _cards) { int ih = c.Controls[0].GetPreferredSize(new Size(w - c.Padding.Horizontal, 0)).Height; c.SetBounds(_side.Padding.Left, y, w, ih + c.Padding.Vertical); y += c.Height + 10; }
                    _side.PerformLayout(); if (_side.ClientSize.Width == w0) { _side.HorizontalScroll.Visible = false; break; }
                }
            }
            finally { _fix = false; }
        }

        private void BuildUi()
        {
            Text = "HDTOOL - Chụp Ảnh Khung Nhìn"; ClientSize = new Size(1280, 850); MinimumSize = new Size(1100, 700); StartPosition = FormStartPosition.CenterScreen; Font = HDToolTheme.Body;
            TableLayoutPanel root = new TableLayoutPanel(); root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 4; root.Margin = new Padding(0); root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64)); Controls.Add(root);
            HDToolHeader head = new HDToolHeader(); head.IconKey = "viewshot"; head.Title = "Chụp Ảnh Khung Nhìn"; head.Subtitle = "Chụp vị trí cần chú ý sắc nét Full HD, rồi render cho đẹp"; head.Chips = new string[] { "Không khoá Revit", "ESC đóng" }; head.Dock = DockStyle.Fill; head.Margin = new Padding(0); root.Controls.Add(head, 0, 0);
            steps = new HDToolStepBar(); steps.Steps = new string[] { "Chụp ảnh", "Render", "Lưu / chép" }; steps.Dock = DockStyle.Fill; steps.Margin = new Padding(0); root.Controls.Add(steps, 0, 1);
            TableLayoutPanel body = new TableLayoutPanel(); body.Dock = DockStyle.Fill; body.ColumnCount = 2; body.RowCount = 1; body.Margin = new Padding(0); body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); body.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.Controls.Add(body, 0, 2);
            _side = new Panel(); _side.Dock = DockStyle.Fill; _side.HorizontalScroll.Maximum = 0; _side.HorizontalScroll.Enabled = false; _side.HorizontalScroll.Visible = false; _side.AutoScroll = true; _side.Padding = new Padding(12, 12, 10, 12); _side.Margin = new Padding(0); body.Controls.Add(_side, 0, 0);

            TableLayoutPanel s1, s2, s3; HDToolCardPanel c1 = Card("Ảnh chụp", DColor.FromArgb(79, 70, 229), out s1), c2 = Card("Render", DColor.FromArgb(245, 158, 11), out s2), c3 = Card("Nơi lưu", DColor.FromArgb(22, 163, 74), out s3);
            segRes = Seg("Full HD", "2K", "4K"); Put(s1, Cap("Độ phân giải (áp dụng cho lần chụp sau)")); Put(s1, segRes); lblRes = Hint(""); Put(s1, lblRes);
            cboSty = Combo("Giữ nguyên như khung nhìn", "Màu vật liệu, không nét viền"); Put(s1, Cap("Kiểu hiển thị")); Put(s1, cboSty);
            swHide = new HDToolSwitch(); swHide.Text = "Ẩn lưới trục, cao độ, khung cắt khi chụp"; swHide.Anchor = AnchorStyles.Left | AnchorStyles.Right; swHide.Margin = new Padding(0, 6, 0, 0); Put(s1, swHide);
            cboEng = Combo("Render ngay trong HDTOOL", "Mở hộp Render của Revit"); Put(s2, Cap("Cách render")); Put(s2, cboEng); lblEng = Hint(""); Put(s2, lblEng);
            ropt = Stack(); ropt.AutoSize = true; ropt.AutoSizeMode = AutoSizeMode.GrowAndShrink; ropt.Dock = DockStyle.None; ropt.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            segLit = Seg("Ban ngày", "Nắng chiều", "Phòng chụp"); Put(ropt, Cap("Ánh sáng")); Put(ropt, segLit); segQua = Seg("Nhanh", "Đẹp", "Rất đẹp"); Put(ropt, Cap("Chất lượng")); Put(ropt, segQua); Put(ropt, Hint("Chất lượng càng cao ảnh càng mịn, chạy càng lâu.")); Put(s2, ropt);
            txtName = new TextBox(); txtName.Anchor = AnchorStyles.Left | AnchorStyles.Right; Put(s3, Cap("Tên ảnh")); Put(s3, txtName);
            txtDir = new TextBox(); txtDir.ReadOnly = true; txtDir.Anchor = AnchorStyles.Left | AnchorStyles.Right; Put(s3, Cap("Thư mục")); Put(s3, txtDir);
            bDir = B("Chọn Thư Mục", false); bOpenDir = B("Mở Thư Mục", false); FlowLayoutPanel fd = new FlowLayoutPanel(); fd.AutoSize = true; fd.AutoSizeMode = AutoSizeMode.GrowAndShrink; fd.Margin = new Padding(0, 4, 0, 4); fd.WrapContents = false; bDir.Margin = new Padding(0, 0, 8, 0); bOpenDir.Margin = new Padding(0); fd.Controls.Add(bDir); fd.Controls.Add(bOpenDir); Put(s3, fd);
            segFmt = Seg("PNG", "JPG"); Put(s3, segFmt);
            _cards = new HDToolCardPanel[] { c1, c2, c3 }; foreach (HDToolCardPanel c in _cards) _side.Controls.Add(c); _side.ClientSizeChanged += (s, e) => LayoutSide();

            TableLayoutPanel work = new TableLayoutPanel(); work.Dock = DockStyle.Fill; work.ColumnCount = 1; work.RowCount = 2; work.Margin = new Padding(0); work.Padding = new Padding(2, 12, 12, 12); work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); work.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); work.RowStyles.Add(new RowStyle(SizeType.Absolute, 182)); body.Controls.Add(work, 1, 0);
            HDToolCardPanel cv = new HDToolCardPanel(); cv.Dock = DockStyle.Fill; cv.Margin = new Padding(0, 0, 0, 12); cv.Padding = new Padding(1); TableLayoutPanel cl = Stack(); cl.RowCount = 3; cl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); cl.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); cl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            lblTitle = new WinForms.Label(); lblTitle.Font = HDToolTheme.CardTitle; lblTitle.AutoEllipsis = true; lblTitle.Dock = DockStyle.Fill; lblTitle.TextAlign = ContentAlignment.MiddleLeft; lblSize = new WinForms.Label(); lblSize.AutoSize = true; lblSize.ForeColor = HDToolTheme.Text2; lblSize.Anchor = AnchorStyles.Right; lblSize.Margin = new Padding(0, 0, 12, 0);
            segTab = Seg("Ảnh chụp", "Ảnh render"); segTab.Anchor = AnchorStyles.Right; segTab.Width = 210; TableLayoutPanel th = Row(lblTitle, lblSize, segTab); th.Padding = new Padding(13, 0, 8, 0); cl.Controls.Add(th, 0, 0);
            pic = new ViewShotPicture(); pic.Dock = DockStyle.Fill; pic.Margin = new Padding(0); cl.Controls.Add(pic, 0, 1);
            lblPg = new WinForms.Label(); lblPg.AutoSize = false; lblPg.Dock = DockStyle.Fill; lblPg.TextAlign = ContentAlignment.MiddleLeft; lblPg.Font = HDToolTheme.BodyBold; bar = new Panel(); bar.Width = 330; bar.Height = 8; bar.Anchor = AnchorStyles.Right; bar.Margin = new Padding(0, 0, 12, 0); bar.Paint += (s, e) => { e.Graphics.Clear(HDToolTheme.Line); using (Brush b = new SolidBrush(HDToolTheme.Accent)) e.Graphics.FillRectangle(b, 0, 0, (int)(bar.Width * _p), bar.Height); };
            bStop = B("Dừng", false); bStop.Anchor = AnchorStyles.Right; pg = Row(lblPg, bar, bStop); pg.Padding = new Padding(13, 0, 8, 0); pg.Height = 44; pg.Visible = false; cl.Controls.Add(pg, 0, 2); cv.Controls.Add(cl); work.Controls.Add(cv, 0, 0);

            HDToolCardPanel cs = new HDToolCardPanel(); cs.Dock = DockStyle.Fill; cs.Margin = new Padding(0); cs.Padding = new Padding(1); TableLayoutPanel sl = Stack(); sl.RowCount = 2; sl.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); sl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            WinForms.Label lt = new WinForms.Label(); lt.Text = "Ảnh đã chụp"; lt.Font = HDToolTheme.CardTitle; lt.Dock = DockStyle.Fill; lt.TextAlign = ContentAlignment.MiddleLeft; lblCnt = new WinForms.Label(); lblCnt.AutoSize = true; lblCnt.ForeColor = HDToolTheme.Text2; lblCnt.Anchor = AnchorStyles.Right; lblCnt.Margin = new Padding(0, 0, 12, 0); bDel = B("Bỏ Ảnh Này", false); bDel.Anchor = AnchorStyles.Right;
            TableLayoutPanel sh = Row(lt, lblCnt, bDel); sh.Padding = new Padding(13, 0, 8, 0); sl.Controls.Add(sh, 0, 0); strip = new FlowLayoutPanel(); strip.Dock = DockStyle.Fill; strip.AutoScroll = true; strip.WrapContents = false; strip.Margin = new Padding(0); strip.Padding = new Padding(10, 2, 10, 2); sl.Controls.Add(strip, 0, 1); cs.Controls.Add(sl); work.Controls.Add(cs, 0, 1);

            lblStatus = new WinForms.Label(); lblStatus.AutoSize = true; lblStatus.Anchor = AnchorStyles.Left; lblStatus.Font = HDToolTheme.BodyBold; lblStatus.Padding = new Padding(10, 6, 10, 6); lblStatus.Margin = new Padding(0, 0, 12, 0);
            HDToolButton bClose = B("Đóng (ESC)", false); bCopy = B("Chép Ảnh", false); bSave = B("Lưu Ảnh", false); bNext = B("Chụp Tiếp", false); foreach (HDToolButton b in new HDToolButton[] { bClose, bCopy, bSave, bNext }) { b.Height = 40; b.Anchor = AnchorStyles.Right; b.Margin = new Padding(0, 0, 10, 0); }
            bGo = B("RENDER ẢNH", true); bGo.Font = new Font("Segoe UI", 10f, FontStyle.Bold); bGo.AutoSize = false; bGo.Size = new Size(200, 40); bGo.Anchor = AnchorStyles.Right; bGo.Margin = new Padding(0);
            TableLayoutPanel foot = Row(lblStatus, bClose, bNext, bCopy, bSave, bGo); foot.Padding = new Padding(16, 0, 16, 0); foot.BackColor = HDToolTheme.Surface; foot.Paint += (s, e) => { using (Pen p = new Pen(HDToolTheme.Line)) e.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            foot.Resize += (s, e) => { lblStatus.MaximumSize = new Size(Math.Max(200, foot.ClientSize.Width - (bGo.Width + bClose.Width + bCopy.Width + bSave.Width + bNext.Width + 100)), 0); }; root.Controls.Add(foot, 0, 3);

            segRes.SelectedIndexChanged += (s, e) => Changed(); cboSty.SelectedIndexChanged += (s, e) => Changed(); swHide.CheckedChanged += (s, e) => Changed(); cboEng.SelectedIndexChanged += (s, e) => Changed(); segLit.SelectedIndexChanged += (s, e) => Changed(); segQua.SelectedIndexChanged += (s, e) => Changed(); segFmt.SelectedIndexChanged += (s, e) => Changed();
            segTab.SelectedIndexChanged += (s, e) => { if (_filling) return; _tabRen = segTab.SelectedIndex == 1; if (_tabRen && (_cur == null || _cur.Render == null) && _rtOf != _cur) SetStatus("Ảnh này chưa render, bấm RENDER ẢNH.", false); ShowPic(); };
            txtName.TextChanged += (s, e) => { if (_filling || _cur == null) return; _cur.Name = txtName.Text.Trim(); lblTitle.Text = _cur.Name; foreach (Control c in strip.Controls) c.Invalidate(); };
            bDir.Click += (s, e) => { using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = "Chọn thư mục lưu ảnh"; string f = ViewShotStore.Folder(_cur); if (Directory.Exists(f)) d.SelectedPath = f; if (d.ShowDialog(this) == DialogResult.OK) { ViewShotStore.Remember("DIR", d.SelectedPath); Fill(); } } };
            bOpenDir.Click += (s, e) => { try { string f = ViewShotStore.Folder(_cur); Directory.CreateDirectory(f); Process.Start(new ProcessStartInfo("explorer.exe", "\"" + f + "\"")); } catch (Exception ex) { SetStatus("Không mở được thư mục: " + ex.Message, true); } };
            bClose.Click += (s, e) => Close(); bNext.Click += (s, e) => { if (_rt == null) Close(); else WindowState = FormWindowState.Minimized; ViewShotBar.Open(IntPtr.Zero); };
            bCopy.Click += (s, e) => { Bitmap b = Shown_(); if (b == null) return; try { Clipboard.SetImage(b); SetStatus("Đã chép ảnh, dán vào Zalo / Word / Excel bằng Ctrl + V.", false); } catch (Exception ex) { SetStatus("Không chép được: " + ex.Message, true); } };
            bSave.Click += (s, e) => SavePic(); bDel.Click += (s, e) => Drop(); bGo.Click += (s, e) => Go(); bStop.Click += (s, e) => { if (_rt != null) { _rt.Cancel(); bStop.Enabled = false; } };
            tick.Tick += (s, e) => Tick_(); Shown += (s, e) => { segTab.Width = segTab.PreferredWidth + 2; LayoutSide(); }; FormClosing += (s, e) => { _closing = true; if (_rt != null) _rt.Cancel(); tick.Stop(); _scene = null; };
        }
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try { Rectangle wa = Screen.FromControl(this).WorkingArea; if (Width > wa.Width || Height > wa.Height) { Width = Math.Min(Width, wa.Width); Height = Math.Min(Height, wa.Height); } Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2); } catch { }
        }

        // =============================== LỰA CHỌN ===============================
        private void LoadChoices()
        {
            _filling = true;
            try { segRes.SelectedIndex = ViewShotStore.MemInt("RES", 0, 2); cboSty.SelectedIndex = ViewShotStore.MemInt("STYLE", 0, 1); swHide.Checked = ViewShotStore.Mem("HIDE", "1") != "0"; cboEng.SelectedIndex = ViewShotStore.MemInt("ENGINE", 0, 1); segLit.SelectedIndex = ViewShotStore.MemInt("LIGHT", 0, 2); segQua.SelectedIndex = ViewShotStore.MemInt("QUALITY", 1, 2); segFmt.SelectedIndex = ViewShotStore.MemInt("FORMAT", 0, 1); }
            finally { _filling = false; }
            Changed();
        }
        private void Changed()
        {
            if (_filling) return;
            ViewShotStore.Remember("RES", segRes.SelectedIndex + ""); ViewShotStore.Remember("STYLE", cboSty.SelectedIndex + ""); ViewShotStore.Remember("HIDE", swHide.Checked ? "1" : "0"); ViewShotStore.Remember("ENGINE", cboEng.SelectedIndex + ""); ViewShotStore.Remember("LIGHT", segLit.SelectedIndex + ""); ViewShotStore.Remember("QUALITY", segQua.SelectedIndex + ""); ViewShotStore.Remember("FORMAT", segFmt.SelectedIndex + "");
            int w = ViewShotStore.Widths[segRes.SelectedIndex]; lblRes.Text = "Ảnh ra đúng " + w + " x " + w * 9 / 16 + " điểm ảnh."; bool own = cboEng.SelectedIndex == 0; ropt.Visible = own;
            lblEng.Text = own ? "Tool tự tính nắng, bóng đổ và phản xạ. Chạy nền, Revit vẫn dùng được. Vật liệu lấy theo màu, chưa có vân ảnh." : "Có vân vật liệu thật. Tự bấm Render trong hộp của Revit, Revit bận tới khi xong.";
            LayoutSide(); UpdateState();
        }

        // =============================== DANH SÁCH ẢNH ===============================
        private void Pick(ViewShot s) { _cur = s; _tabRen = s != null && s.Render != null; Fill(); if (s == null) SetStatus("Chưa có ảnh. Bấm Chụp Tiếp để chụp.", false); else if (s.Render == null) SetStatus(s.Cam != null ? "Đã chụp xong. Bấm RENDER ẢNH để làm đẹp thêm." : s.Why, false); else SetStatus("Đã render xong, bấm Lưu Ảnh hoặc Chép Ảnh.", false); }
        private void Fill()
        {
            _filling = true;
            try { txtName.Text = _cur == null ? "" : _cur.Name; txtName.Enabled = _cur != null; txtDir.Text = ViewShotStore.Folder(_cur); txtDir.SelectionStart = txtDir.Text.Length; }
            finally { _filling = false; }
            List<ViewShot> l = ViewShotStore.Shots; strip.SuspendLayout(); foreach (Control c in strip.Controls.Cast<Control>().ToArray()) { strip.Controls.Remove(c); c.Dispose(); }
            int h = Math.Max(80, strip.ClientSize.Height - 26), tw = 150 * h / 104; Control on = null;
            foreach (ViewShot s in l) { ViewShotThumb t = new ViewShotThumb(s); t.On = s == _cur; t.Size = new Size(tw, h); t.Margin = new Padding(0, 0, 10, 0); ViewShot x = s; t.Click += (a, b) => Pick(x); strip.Controls.Add(t); if (t.On) on = t; }
            strip.ResumeLayout(true); if (on != null) strip.ScrollControlIntoView(on); lblCnt.Text = l.Count + " ảnh"; ShowPic();
        }
        private Bitmap Shown_() { if (_cur != null && _cur.Shot == null) _cur.Shot = ViewShotLib.Read(_cur, false); if (_cur != null && _cur.Render == null && _cur.HasRender) _cur.Render = ViewShotLib.Read(_cur, true); return _cur == null ? null : _tabRen && _cur.Render != null ? _cur.Render : _cur.Shot; }
        private Bitmap _live;
        private void ShowPic()
        {
            Bitmap b = _tabRen && _rtOf == _cur && _cur != null && _live != null ? _live : Shown_(); pic.Picture = b; lblTitle.Text = _cur == null ? "Chưa có ảnh" : _cur.Name; lblSize.Text = b == null ? "" : b.Width + " x " + b.Height;
            _filling = true; try { segTab.SelectedIndex = _tabRen ? 1 : 0; } finally { _filling = false; } UpdateState();
        }
        private void Drop()
        {
            if (_cur == null || _rtOf == _cur) return; List<ViewShot> l = ViewShotStore.Shots; int i = l.IndexOf(_cur); ViewShot d = _cur; l.Remove(d); if (_sceneOf == d) { _scene = null; _sceneOf = null; }
            Pick(l.Count == 0 ? null : l[Math.Min(i, l.Count - 1)]); foreach (Bitmap b in new Bitmap[] { d.Shot, d.Render, d.Thumb }) if (b != null) b.Dispose(); d.Shot = d.Render = d.Thumb = null;   // file vẫn còn trong kho
        }
        private void SavePic()
        {
            Bitmap b = Shown_(); if (b == null) return;
            try { string dir = ViewShotStore.Folder(_cur); Directory.CreateDirectory(dir); string p = ViewShotCalc.FreePath(dir, _cur.Name + (b == _cur.Render ? " render" : ""), segFmt.SelectedIndex == 1 ? ".jpg" : ".png"); ViewShotCalc.Save(b, p); steps.Current = 3; SetStatus("Đã lưu " + Path.GetFileName(p), false); }
            catch (Exception ex) { SetStatus("Không lưu được: " + ex.Message, true); }
        }

        // =============================== RENDER ===============================
        private void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)(() => a())); } catch { } }
        private void SetStatus(string s, bool err) { lblStatus.Text = "● " + s; lblStatus.ForeColor = err ? HDToolTheme.Err : HDToolTheme.Ok; lblStatus.BackColor = err ? HDToolTheme.ErrSoft : HDToolTheme.OkSoft; }
        private void UpdateState()
        {
            bool has = _cur != null; bGo.Enabled = has && !_busy && _cur.Is3D && (cboEng.SelectedIndex == 1 || _cur.Cam != null); bGo.Text = cboEng.SelectedIndex == 1 ? "MỞ RENDER REVIT" : has && _cur.Render != null ? "RENDER LẠI" : "RENDER ẢNH";
            bCopy.Enabled = bSave.Enabled = has; bDel.Enabled = has && _rtOf != _cur; steps.Current = !has ? 0 : _cur.Render != null ? 2 : 1;
        }
        private void Go()
        {
            if (_busy || _cur == null) return; ViewShot s = _cur;
            if (cboEng.SelectedIndex == 1) { RevitRender(s); return; }
            _busy = true; _rtOf = s; UpdateState(); SetStatus("Đang lấy mô hình, Revit bận một chút...", false);
            if (_scene != null && _sceneOf == s) { Begin(s, _scene); return; }
            _scene = null; _sceneOf = null; GetScene(s);
        }
        private void RevitRender(ViewShot s)
        {
            HDToolModelessHost.Run(app => { string err; try { err = ViewShotService.OpenRevitRender(app, s); } catch (Exception ex) { err = ex.Message; } Ui(() => { if (err != null) SetStatus(err, true); else SetStatus("Đã gọi hộp Render của Revit.", false); }); });
        }
        private void GetScene(ViewShot s)
        {
            HDToolModelessHost.Run(app =>
            {
                RtScene sc = null; string err = null, log = "";
                try { if (s.Doc == null || !s.Doc.IsValidObject) err = "Dự án của ảnh này đã đóng, không render được."; else sc = ViewShotService.Scene(s, out log); } catch (Exception ex) { err = ex.Message; log += "\r\n" + ex; }
                CadGasBuilder.WriteLog("ViewShot.log", DateTime.Now + "\r\n" + log);
                Ui(() => { if (err != null) { End(); SetStatus("Chưa render được: " + err, true); } else { _scene = sc; _sceneOf = s; Begin(s, sc); } });
            });
        }
        private void Begin(ViewShot s, RtScene sc)
        {
            _live = null; _rt = new RtRender(sc, s.Cam, s.Shot.Width, s.Shot.Height, Spp[segQua.SelectedIndex], segLit.SelectedIndex); RtRender rt = _rt; _t0 = DateTime.Now; _snap = 0; _p = 0; bStop.Enabled = true; pg.Visible = true; lblPg.Text = "Đang render 0%"; if (_cur == s) { _tabRen = true; ShowPic(); }
            SetStatus("Đang render, vẫn thao tác được trên bản vẽ.", false);
            rt.Done = () =>
            {
                Bitmap b = null; Exception ex = rt.Error; try { if (ex == null && !_closing && rt.Progress > .02) b = rt.Snapshot(true); } catch (Exception e2) { ex = e2; }
                Ui(() =>
                {
                    double sec = (DateTime.Now - _t0).TotalSeconds; bool full = !rt.Stopped; End();
                    if (b != null) { s.Render = b; s.Thumb = ViewShotThumb.Make(b); ViewShotLib.SaveRender(s); if (_cur == s) _tabRen = true; Fill(); SetStatus((full ? "Render xong sau " : "Đã dừng sau ") + sec.ToString("0") + " giây. Bấm Lưu Ảnh hoặc Chép Ảnh.", false); }
                    else { ShowPic(); SetStatus(ex != null ? "Render lỗi: " + ex.Message : "Đã dừng render.", ex != null); }
                });
            };
            tick.Start(); rt.Start();
        }
        private void End() { tick.Stop(); _rt = null; _rtOf = null; _live = null; _busy = false; pg.Visible = false; UpdateState(); }
        /// <summary>Cập nhật thanh tiến độ, thỉnh thoảng lấy ảnh đang chạy cho xem trước (tính trên luồng nền).</summary>
        private void Tick_()
        {
            RtRender rt = _rt; if (rt == null) return; _p = rt.Progress; double sec = (DateTime.Now - _t0).TotalSeconds; bar.Invalidate();
            lblPg.Text = !bStop.Enabled ? "Đang dừng..." : "Đang render " + (int)(_p * 100) + "%" + (_p > .06 && _p < .99 ? " · còn khoảng " + Math.Max(1, (int)(sec / _p - sec)) + " giây" : "");
            if (_p < .01 || _p > .97 || sec < 1 || Interlocked.CompareExchange(ref _snap, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(z =>
            {
                Bitmap b = null; try { b = rt.Snapshot(false); } catch { }
                Thread.Sleep(1200); Ui(() => { if (_rt == rt && b != null) { _live = b; if (_cur == _rtOf && _tabRen) { pic.Picture = b; lblSize.Text = b.Width + " x " + b.Height; } } }); Interlocked.Exchange(ref _snap, 0);
            });
        }
    }
}
