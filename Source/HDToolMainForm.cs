using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace HDTool
{
    public class HDToolMainForm : HDToolBaseForm
    {
        private UIDocument _uidoc;
        private Document _doc;
        private Autodesk.Revit.DB.View _activeView;

        // UI Controls (giao diện Web Portal V146: ô tìm trên thanh trên, cột điều hướng trái, lưới thẻ công cụ; mẫu PreviewStudio/HDTool_WebPortal.html)
        private HDToolSidebar sideNav;
        private System.Windows.Forms.Panel pnlSide;
        private System.Windows.Forms.Panel pnlNavFoot;
        private System.Windows.Forms.Panel pnlContent;
        private System.Windows.Forms.Panel pnlStats;
        private HDToolSearchBox txtSearch;
        private string _ver = "";
        private readonly List<string> _groupTitles = new List<string>();
        private Label lblHeading;
        private Label lblSub;
        private Label lblEmpty;
        private string _selGroup = "all";
        private readonly List<System.Windows.Forms.Control> _flow = new List<System.Windows.Forms.Control>();
        private readonly Dictionary<System.Windows.Forms.Control, int> _gapAfter = new Dictionary<System.Windows.Forms.Control, int>();
        private readonly List<KeyValuePair<HDToolSectionLabel, HDToolCardGrid>> _groups = new List<KeyValuePair<HDToolSectionLabel, HDToolCardGrid>>();
        private readonly List<string> _groupKeys = new List<string>();
        private readonly List<HDToolToolCard> _cards = new List<HDToolToolCard>();
        private readonly Dictionary<string, EventHandler> _actions = new Dictionary<string, EventHandler>();

        public HDToolMainForm(UIDocument uidoc)
        {
            _uidoc = uidoc;
            _doc = uidoc != null ? uidoc.Document : null;
            _activeView = uidoc != null ? uidoc.ActiveView : null;

            InitializeComponent();
        }

        private static string ReadVersion()
        {
            try
            {
                using (System.IO.Stream s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("version.txt"))
                {
                    if (s == null) return "";
                    using (System.IO.StreamReader r = new System.IO.StreamReader(s)) return r.ReadToEnd().Trim();
                }
            }
            catch { return ""; }
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();

            string ver = ReadVersion();
            _ver = ver;
            this.Text = "HDTOOL - Portal";
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.TopMost = true;
            this.BackColor = HDToolTheme.Bg;
            this.Font = HDToolTheme.Body;
            this.ClientSize = new Size(1240, 780);
            this.MinimumSize = new Size(760, 500);
            this.TitleSlotWidth = 300; // ô tìm công cụ nằm trên thanh trên xanh đen

            // Ô TÌM CÔNG CỤ: đặt lên thanh trên sau khi khung Portal dựng xong (PlaceSearch); khung lỗi -> nằm đầu cột trái
            txtSearch = new HDToolSearchBox();
            txtSearch.Placeholder = "Tìm công cụ...";
            txtSearch.KeyHint = "Ctrl F";
            txtSearch.Dock = DockStyle.Top;
            txtSearch.Height = 34;
            txtSearch.Box.TextChanged += (s, e) => ApplyFilter();
            txtSearch.Box.KeyDown += SearchBox_KeyDown;

            // CỘT TRÁI: điều hướng theo nhóm Panel + khung thông tin phiên bản
            pnlSide = new System.Windows.Forms.Panel();
            pnlSide.Dock = DockStyle.Left;
            pnlSide.Width = 232;
            pnlSide.BackColor = HDToolTheme.Surface;
            pnlSide.Padding = new Padding(8, 10, 9, 12);
            sideNav = new HDToolSidebar();
            sideNav.Dock = DockStyle.Fill;
            sideNav.ItemClick += SideNav_ItemClick;
            pnlNavFoot = new System.Windows.Forms.Panel();
            pnlNavFoot.Dock = DockStyle.Bottom;
            pnlNavFoot.Height = 96;
            pnlNavFoot.BackColor = HDToolTheme.Surface;
            pnlNavFoot.Paint += NavFoot_Paint;
            pnlNavFoot.Resize += (s, e) => pnlNavFoot.Invalidate();
            pnlSide.Controls.Add(sideNav);
            pnlSide.Controls.Add(pnlNavFoot);
            pnlSide.Controls.Add(txtSearch);
            pnlSide.Paint += (s, e) => { using (Pen p = new Pen(HDToolTheme.Line)) e.Graphics.DrawLine(p, pnlSide.Width - 1, 0, pnlSide.Width - 1, pnlSide.Height); };

            // NỘI DUNG: lời chào + 4 ô số liệu + lưới thẻ công cụ theo nhóm (cuộn được)
            pnlContent = new System.Windows.Forms.Panel();
            pnlContent.Dock = DockStyle.Fill;
            // Chỉ cuộn dọc: tắt hẳn thanh cuộn ngang (bố cục luôn vừa bề rộng)
            pnlContent.AutoScroll = false;
            pnlContent.HorizontalScroll.Enabled = false;
            pnlContent.HorizontalScroll.Visible = false;
            pnlContent.HorizontalScroll.Maximum = 0;
            pnlContent.AutoScroll = true;
            pnlContent.BackColor = HDToolTheme.Bg;
            pnlContent.Padding = new Padding(26, 22, 26, 22);

            lblHeading = new Label();
            lblHeading.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            lblHeading.ForeColor = HDToolTheme.Text;
            lblHeading.BackColor = Color.Transparent;
            lblHeading.AutoSize = false;
            lblHeading.AutoEllipsis = true;
            lblHeading.UseMnemonic = false;
            lblHeading.Height = 38;
            lblHeading.Text = "Tất cả công cụ";
            AddFlow(lblHeading, 0);

            lblSub = new Label();
            lblSub.ForeColor = HDToolTheme.Text2;
            lblSub.BackColor = Color.Transparent;
            lblSub.AutoSize = false;
            lblSub.AutoEllipsis = false; // tự xuống dòng (chiều cao tính lại trong LayoutFlow)
            lblSub.UseMnemonic = false;
            lblSub.Height = 24;
            lblSub.Text = "Chọn công cụ để mở · mọi cửa sổ không khoá Revit, ấn ESC để đóng · Đang mở: " + (_activeView != null
                ? _activeView.Name + " · " + _activeView.ViewType.ToString() + (_activeView.Scale > 0 ? " · 1:" + _activeView.Scale : "")
                : "Chưa mở View");
            AddFlow(lblSub, 16);

            // 4 ô số liệu (chỉ hiện ở "Tất cả công cụ" khi không tìm kiếm)
            pnlStats = new System.Windows.Forms.Panel();
            pnlStats.BackColor = HDToolTheme.Bg;
            pnlStats.Height = 76;
            AddFlow(pnlStats, 22);

            sideNav.AddHeader("ĐIỀU HƯỚNG");
            sideNav.Add("all", "Tất cả công cụ", "menu", "");
            sideNav.SelectedKey = "all";
            sideNav.AddHeader("NHÓM PANEL");

            // Các nhóm công cụ (theo Panel Ribbon)
            // Theo đầu mục như Ribbon (V177): Xây Dựng -> Cơ Điện -> Trình Bày Bản Vẽ -> Hệ Thống
            AddGroup("Xây Dựng", "cad2grid", "Xây dựng", new string[][] {
                new string[] { "cad2grid", "Dựng Lưới Trục Từ CAD", "Tên trong vòng tròn + nét dài · cùng tên, vị trí, đầu bubble · 1 lần bấm", "cad dwg dung luoi truc grid bubble xay dung" },
                new string[] { "family", "Tổng Hợp Family 3D", "Xem trước 3D · tìm nhanh · đặt vào bản vẽ", "family thu vien 3d dat xay dung" }
            });
            AddGroup("HTOOL ART", "glasswall", "Kiến trúc", new string[][] {
                new string[] { "glasswall", "Dựng Cửa Kính Mullion", "Curtain Wall · chia đố đứng / ngang · cửa 1 cánh / 2 cánh có sẵn", "vach kinh cua di curtain wall mullion do cua kinh 2 canh htool art kien truc" }
            });
            AddGroup("Cơ Điện", "duct", "Cơ điện", new string[][] {
                new string[] { "cad2duct", "Dựng Ống Gió Từ CAD", "Nhận diện tuyến, size WxH · dựng mô hình 3D", "cad dwg dung ong gio link co dien mep" },
                new string[] { "cad2gas", "Dựng Ống Gas Từ CAD", "Ống gas VRV 1 nét · size theo ghi chú · Refnet DAIKIN", "cad dwg dung ong gas vrv refnet daikin lanh co dien mep" },
                new string[] { "cad2water", "Dựng Ống Cấp Nước Từ CAD", "Lạnh / nóng theo layer · size theo ghi chú · cút tê côn, van", "cad dwg dung ong cap nuoc ppr thep lanh nong co dien mep" },
                new string[] { "cad2drain", "Dựng Ống Thoát Nước Từ CAD", "Phân / thải / mưa / thông hơi · điểm cao nhất + độ dốc · ống đứng 2 chếch 45°", "cad dwg dung ong thoat nuoc phan thai mua thong hoi do doc xi phong co dien mep" },
                new string[] { "mepopening", "Mở Lỗ Tường / Dầm", "Quét ống · nhập độ hở · cắt lỗ xuyên tường, dầm, cả file link", "mo lo xuyen tuong dam ong gio ong nuoc mang cap link sleeve opening co dien mep" },
                new string[] { "pipe", "Thống Kê Ống Nước", "Ống & phụ kiện · soi sáng mô hình · đưa vào Sheet", "ong nuoc pipe thong ke phu kien khoi luong co dien mep" },
                new string[] { "duct", "Khối Lượng Ống Gió", "m² tôn theo TCVN 5687:2010 · cút, côn, van, miệng gió", "ong gio duct khoi luong ton m2 hvac co dien mep" }
            });
            AddGroup("Trình Bày Bản Vẽ", "sheetlist", "Trình bày", new string[][] {
                new string[] { "align", "Tự Nhận Theo View", "Plan / Sheet → Grids · Mặt cắt / Mặt đứng → Level", "tu nhan view grids level smart trinh bay" },
                new string[] { "grid", "Căn Chỉnh Grids", "Căn đầu trục theo mm tới mép Crop View hoặc Sheet", "truc luoi grids can chinh trinh bay" },
                new string[] { "level", "Căn Chỉnh Level", "Căn 2 đầu cao độ trên Mặt cắt / Mặt đứng / Sheet", "cao do level can chinh mat cat trinh bay" },
                new string[] { "gridhead", "Cỡ Đầu Trục Theo View", "Vòng tròn tên trục to / nhỏ riêng từng view · view khác giữ nguyên", "co dau truc luoi truc bubble grid head to nho view sheet trinh bay" },
                new string[] { "crop", "Tự Động Crop View", "Khung Crop ôm khít đối tượng · Plan / Section / 3D", "crop view khung cat tu dong trinh bay" },
                new string[] { "sheetlist", "Xuất Danh Mục Bản Vẽ", "Excel / CSV · sửa số hiệu & tên trực tiếp", "danh muc ban ve sheet xuat excel trinh bay" },
                new string[] { "sheetsync", "Cập Nhật Danh Mục", "Đối chiếu file Excel → cập nhật Sheet trong Revit", "cap nhat danh muc sheet excel trinh bay" },
                new string[] { "layers", "Xuất CAD Quy Đổi Layer", "DWG · Layer & màu ACI theo hệ thống MEP", "xuat cad dwg layer aci trinh bay" }
            });
            AddGroup("Hệ Thống", "update", "Hệ thống", new string[][] {
                new string[] { "update", "Cập Nhật Tool", "Nạp phiên bản mới không cần tắt Revit", "cap nhat tool hot reload phien ban he thong" }
            });

            lblEmpty = new Label();
            lblEmpty.Text = "Không tìm thấy công cụ phù hợp. Thử từ khóa khác.";
            lblEmpty.ForeColor = HDToolTheme.Text3;
            lblEmpty.BackColor = Color.Transparent;
            lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblEmpty.UseMnemonic = false;
            lblEmpty.Height = 60;
            lblEmpty.Visible = false;
            AddFlow(lblEmpty, 0);

            // Dùng gần đây (cuối cột trái)
            BuildRecent();

            _actions["grid"] = BtnGrids_Click;
            _actions["level"] = BtnLevel_Click;
            _actions["crop"] = BtnAutoCrop_Click;
            _actions["align"] = BtnSmart_Click;
            _actions["pipe"] = BtnMepQuantity_Click;
            _actions["duct"] = BtnDuctQuantity_Click;
            _actions["cad2duct"] = BtnCadToDuct_Click;
            _actions["cad2gas"] = BtnCadToGas_Click;
            _actions["cad2water"] = BtnCadToWater_Click;
            _actions["cad2drain"] = (s_, e_) => { try { HDToolModelessHost.EnsureInitialized(); OpenChildModeless(new CadToDrainForm(_uidoc)); } catch (Exception ex) { TaskDialog.Show("HDTOOL", ex.Message); } };
            _actions["mepopening"] = (s_, e_) => { try { HDToolModelessHost.EnsureInitialized(); OpenChildModeless(new MepOpeningForm(_uidoc)); } catch (Exception ex) { TaskDialog.Show("HDTOOL", ex.Message); } };
            _actions["gridhead"] = (s_, e_) => { try { HDToolModelessHost.EnsureInitialized(); OpenChildModeless(new GridHeadForm(_uidoc)); } catch (Exception ex) { TaskDialog.Show("HDTOOL", ex.Message); } };
            _actions["cad2grid"] = (s_, e_) => { try { HDToolModelessHost.EnsureInitialized(); OpenChildModeless(new CadToGridForm(_uidoc)); } catch (Exception ex) { TaskDialog.Show("HDTOOL", ex.Message); } };
            _actions["sheetlist"] = BtnSheetList_Click;
            _actions["sheetsync"] = BtnUpdateSheetList_Click;
            _actions["layers"] = BtnExportCad_Click;
            _actions["family"] = BtnFamilyPalette_Click;
            _actions["glasswall"] = (s_, e_) => { try { HDToolModelessHost.EnsureInitialized(); OpenChildModeless(new GlassWallForm(_uidoc)); } catch (Exception ex) { TaskDialog.Show("HDTOOL", ex.Message); } };
            _actions["update"] = BtnReloadTool_Click;

            // Đếm "Tất cả công cụ" + 4 ô số liệu
            sideNav.Items.Find(it => it.Key == "all").Count = _cards.Count.ToString();
            int mep = _cards.FindAll(c => c.Badge == "MEP").Count, sheet = _cards.FindAll(c => c.Badge == "Sheet").Count;
            AddStat("menu", "Công cụ", _cards.Count.ToString(), "");
            AddStat("pipe", "Công cụ MEP", mep.ToString(), "");
            AddStat("sheetlist", "Bản vẽ & Sheet", sheet.ToString(), "");
            AddStat("update", "Phiên bản",string.IsNullOrEmpty(_ver) ? "—" : "V" + _ver, "");

            pnlContent.Resize += (s, e) => LayoutFlow();

            this.Controls.Add(pnlContent);
            this.Controls.Add(pnlSide);

            this.ResumeLayout(false);
            ApplyFilter(); // tiêu đề nhóm kèm số lượng + bố cục lần đầu
            this.Shown += (s, e) => { PlaceSearch(); LayoutFlow(); };
            this.Resize += (s, e) => PlaceSearch();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e); // dựng khung Portal (thanh trên) + khoác áo
            PlaceSearch();
        }

        /// <summary>Đưa ô tìm lên thanh trên xanh đen (ô dành sẵn TitleSlotRect); không có thanh trên thì để đầu cột trái.</summary>
        private void PlaceSearch()
        {
            if (txtSearch == null) return;
            Rectangle slot = TitleSlotRect();
            if (slot.IsEmpty) return;
            if (txtSearch.Parent != this)
            {
                txtSearch.Parent.Controls.Remove(txtSearch);
                txtSearch.Dock = DockStyle.None;
                txtSearch.OnTopBar = true;
                this.Controls.Add(txtSearch);
            }
            txtSearch.Bounds = slot;
            txtSearch.BringToFront();
            txtSearch.Invalidate(true);
        }

        private void AddStat(string icon, string label, string value, string unit)
        {
            HDToolKpiCard k = new HDToolKpiCard();
            k.IconKey = icon;
            k.Label = label;
            k.Value = value;
            k.Unit = unit;
            pnlStats.Controls.Add(k);
        }

        private void NavFoot_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(HDToolTheme.Surface);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, pnlNavFoot.Width - 1, pnlNavFoot.Height - 1);
            HDDraw.FillRound(g, r, HDDraw.S(g, 10), HDToolTheme.Surface2);
            HDDraw.StrokeRound(g, new Rectangle(0, 0, pnlNavFoot.Width, pnlNavFoot.Height), HDDraw.S(g, 10), HDToolTheme.Line, 1f);
            int pad = HDDraw.S(g, 10);
            Rectangle tr = new Rectangle(pad, pad, Math.Max(10, r.Width - pad * 2), Math.Max(10, r.Height - pad * 2));
            string head = "HDTOOL" + (string.IsNullOrEmpty(_ver) ? "" : " Version " + _ver);
            Size hs = TextRenderer.MeasureText(g, head, HDToolTheme.BodyBold, new Size(tr.Width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, head, HDToolTheme.BodyBold, new Rectangle(tr.X, tr.Y, tr.Width, hs.Height), HDToolTheme.Text, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "Revit 2024 / 2025 · Modeless\nPhím 1–9 mở nhanh · Ctrl+F tìm\nESC để đóng mọi cửa sổ", HDToolTheme.Caption,
                new Rectangle(tr.X, tr.Y + hs.Height + HDDraw.S(g, 3), tr.Width, Math.Max(4, tr.Bottom - tr.Y - hs.Height)), HDToolTheme.Text2,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        // ---------- Dựng các khối ----------
        private void AddFlow(System.Windows.Forms.Control c, int gapAfter)
        {
            pnlContent.Controls.Add(c);
            _flow.Add(c);
            _gapAfter[c] = gapAfter;
        }

        private void AddGroup(string title, string colorKey, string badge, string[][] tools)
        {
            HDToolSectionLabel sec = new HDToolSectionLabel();
            sec.Text = title;
            sec.DotColor = HDToolTheme.Accent;
            sec.Height = 30;
            AddFlow(sec, 8);

            // Web Portal: lưới thẻ (3 / 2 / 1 cột theo bề rộng), mỗi thẻ: icon 3D, tên, mô tả, nhãn nhóm, nút "Mở công cụ"
            HDToolCardGrid grid = new HDToolCardGrid();
            grid.Columns = 3;
            grid.Gap = 14;
            foreach (string[] t in tools)
            {
                HDToolToolCard card = new HDToolToolCard();
                card.OpenButton = true;
                card.Badge = badge;
                card.IconKey = t[0];
                card.Title = t[1];
                card.Description = t[2];
                card.Keywords = t[3];
                card.Height = 152; // đủ 2 dòng mô tả + chân thẻ
                if (_cards.Count < 9) card.Shortcut = (_cards.Count + 1).ToString();
                card.Click += Card_Click;
                _cards.Add(card);
                grid.Controls.Add(card);
            }
            AddFlow(grid, 24);
            _groups.Add(new KeyValuePair<HDToolSectionLabel, HDToolCardGrid>(sec, grid));
            _groupKeys.Add(colorKey);
            _groupTitles.Add(title);
            sideNav.Add(colorKey, title, colorKey, tools.Length.ToString());
        }

        private void BuildRecent()
        {
            List<string> keys = HDToolRecent.Load();
            bool header = false;
            int n = 0;
            foreach (string k in keys)
            {
                HDToolToolCard c = _cards.Find(x => x.IconKey == k);
                if (c == null) continue;
                if (!header) { sideNav.AddHeader("GẦN ĐÂY"); header = true; }
                sideNav.Add("recent:" + k, c.Title, k, "");
                if (++n >= 3) break;
            }
        }

        private void SideNav_ItemClick(object sender, HDToolSidebarEventArgs e)
        {
            string key = e.Item.Key;
            if (key.StartsWith("recent:"))
            {
                HDToolToolCard c = _cards.Find(x => x.IconKey == key.Substring(7));
                if (c != null) Card_Click(c, EventArgs.Empty);
                return;
            }
            _selGroup = key;
            sideNav.SelectedKey = key;
            sideNav.Invalidate();
            pnlContent.AutoScrollPosition = new Point(0, 0);
            if (txtSearch.Box.Text.Length > 0) txtSearch.Box.Text = ""; // tự gọi ApplyFilter
            else ApplyFilter();
        }

        private float UiScale()
        {
            return this.AutoScaleDimensions.Width > 0 ? Math.Max(1f, this.CurrentAutoScaleDimensions.Width / this.AutoScaleDimensions.Width) : 1f;
        }

        private void LayoutFlow()
        {
            if (pnlContent == null) return;
            float sc = UiScale();
            pnlContent.SuspendLayout();
            Point scroll = pnlContent.AutoScrollPosition;
            int x = pnlContent.Padding.Left;
            // Luôn chừa chỗ thanh cuộn dọc -> không bao giờ hiện thanh cuộn ngang
            int sbw = pnlContent.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth;
            int w = Math.Max(120, pnlContent.ClientSize.Width - pnlContent.Padding.Horizontal - sbw);
            int y = pnlContent.Padding.Top + scroll.Y;
            // Số cột thẻ theo bề rộng: >= 900px 3 cột, >= 520px 2 cột, còn lại 1 cột (@96 DPI)
            int cols = w >= (int)(900 * sc) ? 3 : (w >= (int)(520 * sc) ? 2 : 1);
            foreach (System.Windows.Forms.Control c in _flow)
            {
                if (!c.Visible) continue;
                if (c == lblSub)
                    lblSub.Height = TextRenderer.MeasureText(lblSub.Text, lblSub.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + (int)Math.Round(4 * sc);
                HDToolCardGrid grid = c as HDToolCardGrid;
                if (grid != null) { grid.Columns = cols; grid.Relayout(w); }
                c.SetBounds(x, y, w, c.Height);
                if (c == pnlStats) LayoutStats(w, sc);
                y += c.Height + (int)Math.Round(_gapAfter[c] * sc);
            }
            pnlContent.ResumeLayout(true);
        }

        /// <summary>4 ô số liệu chia đều (2 x 2 khi hẹp).</summary>
        private void LayoutStats(int w, float sc)
        {
            int n = pnlStats.Controls.Count;
            if (n == 0) return;
            int gap = (int)Math.Round(14 * sc), kh = (int)Math.Round(76 * sc);
            int per = w >= (int)(760 * sc) ? n : 2;
            int rows = (n + per - 1) / per;
            int kw = Math.Max(60, (w - gap * (per - 1)) / per);
            for (int i = 0; i < n; i++)
                pnlStats.Controls[i].SetBounds((i % per) * (kw + gap), (i / per) * (kh + gap), kw, kh);
            pnlStats.Height = rows * kh + (rows - 1) * gap;
        }

        // ---------- Tìm kiếm & phím tắt ----------
        private static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = s.ToLowerInvariant().Replace('đ', 'd').Normalize(System.Text.NormalizationForm.FormD);
            System.Text.StringBuilder sb = new System.Text.StringBuilder(d.Length);
            foreach (char ch in d)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(ch);
            }
            return sb.ToString();
        }

        /// <summary>Lọc theo nhóm chọn ở cột trái; khi gõ tìm kiếm thì tìm trên tất cả nhóm.</summary>
        private void ApplyFilter()
        {
            string q = Norm(txtSearch.Box.Text.Trim());
            if (q.Length > 0 && _selGroup != "all")
            {
                _selGroup = "all";
                sideNav.SelectedKey = "all";
                sideNav.Invalidate();
            }
            bool any = false;
            string heading = "Tất cả công cụ";
            for (int i = 0; i < _groups.Count; i++)
            {
                KeyValuePair<HDToolSectionLabel, HDToolCardGrid> g = _groups[i];
                bool inGroup = _selGroup == "all" || _selGroup == _groupKeys[i];
                if (inGroup && _selGroup != "all") heading = _groupTitles[i];
                int shown = 0;
                foreach (System.Windows.Forms.Control c in g.Value.Controls)
                {
                    HDToolToolCard card = (HDToolToolCard)c;
                    bool ok = inGroup && (q.Length == 0 || Norm(card.Title + " " + card.Description + " " + card.Keywords).Contains(q));
                    card.Visible = ok;
                    if (ok) shown++;
                }
                g.Key.Text = _groupTitles[i] + "  ·  " + shown; // tiêu đề nhóm kèm số công cụ đang hiện
                g.Key.Visible = shown > 0;
                g.Value.Visible = shown > 0;
                if (shown > 0) any = true;
            }
            lblHeading.Text = q.Length > 0 ? "Kết quả tìm kiếm" : heading;
            pnlStats.Visible = q.Length == 0 && _selGroup == "all";
            lblEmpty.Visible = !any;
            LayoutFlow();
        }

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                HDToolToolCard first = _cards.Find(c => c.Visible && c.Parent != null && c.Parent.Visible);
                if (first != null) Card_Click(first, EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        /// <summary>Gõ chữ ở bất kỳ đâu trong Menu -> tự nhảy vào ô tìm kiếm.</summary>
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (txtSearch != null && !txtSearch.Box.Focused && (char.IsLetter(e.KeyChar) || e.KeyChar == ' '))
            {
                txtSearch.Box.Focus();
                txtSearch.Box.AppendText(e.KeyChar.ToString());
                txtSearch.Box.SelectionStart = txtSearch.Box.TextLength;
                e.Handled = true;
                return;
            }
            base.OnKeyPress(e);
        }

        private void Card_Click(object sender, EventArgs e)
        {
            HDToolToolCard card = sender as HDToolToolCard;
            if (card == null) return;
            EventHandler h;
            if (!_actions.TryGetValue(card.IconKey, out h)) return;
            HDToolRecent.Touch(card.IconKey);
            h(card, EventArgs.Empty);
        }

        /// <summary>Mở Khối Lượng Ống Gió bằng đúng lệnh trên Ribbon (PostCommand) để dùng chung ExternalEvent của lệnh gốc.</summary>
        private void BtnDuctQuantity_Click(object sender, EventArgs e)
        {
            PostRibbonCommand(App.PanelCoDien, "cmdHDToolDuctQuantity", "Khối Lượng Ống Gió");
        }

        private void PostRibbonCommand(string panelName, string buttonName, string friendlyName)
        {
            HDToolModelessHost.EnsureInitialized();
            HDToolModelessHost.Run(app =>
            {
                RevitCommandId id = null;
                try { id = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%HDTOOL%" + panelName + "%" + buttonName); }
                catch { }
                // Revit chưa mở lại sau khi đổi Ribbon theo đầu mục (V177): nút còn ở Panel cũ
                if (id == null) { try { id = RevitCommandId.LookupCommandId("CustomCtrl_%CustomCtrl_%HDTOOL%Khối Lượng MEP%" + buttonName); } catch { } }
                if (id != null && app.CanPostCommand(id))
                {
                    app.PostCommand(id);
                }
                else
                {
                    TaskDialog.Show("HDTOOL", "Vui lòng mở \"" + friendlyName + "\" từ thanh Ribbon HDTOOL > " + panelName + ".");
                }
            });
            this.Close();
        }

        private void BtnFamilyPalette_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                FamilyPaletteForm form = new FamilyPaletteForm(_uidoc);
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL PALETTE FAMILY", "Lỗi mở Palette Family 3D: " + ex.Message);
            }
        }

        private void BtnExportCad_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                ExportCadOptionsForm form = (_uidoc != null) ? new ExportCadOptionsForm(_uidoc) : new ExportCadOptionsForm(_doc);
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL XUẤT CAD", "Lỗi mở giao diện Xuất CAD & Quy Đổi Layer MEP: " + ex.Message);
            }
        }

        private void BtnCadToWater_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                OpenChildModeless(new CadToWaterForm(_uidoc));
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở Dựng Ống Cấp Nước Từ CAD: " + ex.Message);
            }
        }

        private void BtnCadToGas_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                OpenChildModeless(new CadToGasForm(_uidoc));
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở Dựng Ống Gas Từ CAD: " + ex.Message);
            }
        }

        private void BtnCadToDuct_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                CadToDuctForm form = new CadToDuctForm(_uidoc);
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở Dựng Ống Gió Từ CAD: " + ex.Message);
            }
        }

        private void OpenChildModeless(System.Windows.Forms.Form childForm)
        {
            HDToolModelessHost.EnsureInitialized();
            IntPtr mainHwnd = IntPtr.Zero;
            try { mainHwnd = _uidoc.Application.MainWindowHandle; } catch { }
            this.Close();
            HDToolModelessHost.ShowModeless(childForm, mainHwnd);
        }

        private void BtnAutoCrop_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                AutoCropForm form = new AutoCropForm(_uidoc, HDToolModelessHost.ExEvent, HDToolModelessHost.Handler);
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL CROP VIEW", "Lỗi mở giao diện Tự Động Crop View: " + ex.Message);
            }
        }

        private void BtnMepQuantity_Click(object sender, EventArgs e)
        {
            try
            {
                // ExternalEvent.Create chỉ hợp lệ trong API context -> tạo bên trong ExternalEvent dùng chung,
                // sau đó quay về luồng UI để mở Form (không gọi Create trực tiếp từ sự kiện Click của Form Modeless)
                HDToolModelessHost.EnsureInitialized();
                HDToolModelessHost.Run(app =>
                {
                    MepInspectorExternalEventHandler handler = new MepInspectorExternalEventHandler();
                    ExternalEvent extEvent = ExternalEvent.Create(handler);
                    if (this.IsDisposed || !this.IsHandleCreated) return;
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        try
                        {
                            MepQuantityInspectorForm form = new MepQuantityInspectorForm(_uidoc, extEvent, handler);
                            OpenChildModeless(form);
                        }
                        catch (Exception ex2)
                        {
                            TaskDialog.Show("HDTOOL MEP", "Lỗi mở giao diện Thống kê khối lượng MEP: " + ex2.Message);
                        }
                    });
                });
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL MEP", "Lỗi mở giao diện Thống kê khối lượng MEP: " + ex.Message);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                this.Close();
                return true;
            }
            if (keyData == (Keys.Control | Keys.F) && txtSearch != null)
            {
                txtSearch.Box.Focus();
                txtSearch.Box.SelectAll();
                return true;
            }
            // Phím 1–9 mở nhanh công cụ (khi ô tìm kiếm đang trống)
            Keys k = keyData & Keys.KeyCode;
            bool plain = (keyData & (Keys.Control | Keys.Alt | Keys.Shift)) == Keys.None;
            if (plain && txtSearch != null && txtSearch.Box.Text.Length == 0 &&
                ((k >= Keys.D1 && k <= Keys.D9) || (k >= Keys.NumPad1 && k <= Keys.NumPad9)))
            {
                string digit = (k >= Keys.NumPad1 ? (int)(k - Keys.NumPad0) : (int)(k - Keys.D0)).ToString();
                HDToolToolCard card = _cards.Find(c => c.Shortcut == digit);
                if (card != null)
                {
                    Card_Click(card, EventArgs.Empty);
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BtnReloadTool_Click(object sender, EventArgs e)
        {
            try
            {
                UpdateToolForm form = new UpdateToolForm(_uidoc.Application);
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở cập nhật tool: " + ex.Message);
            }
        }

        private void BtnUpdateSheetList_Click(object sender, EventArgs e)
        {
            try
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "Chọn File Excel hoặc CSV Đã Đổi Tên Bản Vẽ";
                ofd.Filter = "Tất cả file bảng tính (*.xls;*.xlsx;*.csv)|*.xls;*.xlsx;*.csv|" +
                             "Excel 97-2003 / XML (*.xls)|*.xls|" +
                             "Excel Workbook (*.xlsx)|*.xlsx|" +
                             "File CSV chuẩn UTF-8 (*.csv)|*.csv|" +
                             "Tất cả các file (*.*)|*.*";
                ofd.FilterIndex = 1;
                ofd.RestoreDirectory = true;

                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    List<List<string>> rawRows = UpdateSheetListService.ReadRowsFromFile(ofd.FileName);
                    if (rawRows != null && rawRows.Count > 0)
                    {
                        List<SheetUpdateItem> items = UpdateSheetListService.MatchAndCompare(_doc, rawRows);
                        if (items.Count > 0)
                        {
                            UpdateSheetListPreviewForm preview = new UpdateSheetListPreviewForm(_doc, items);
                            OpenChildModeless(preview);
                            return;
                        }
                        else
                        {
                            TaskDialog.Show("Thông Báo", "Không tìm thấy số hiệu bản vẽ nào trong file khớp với dự án Revit.");
                        }
                    }
                    else
                    {
                        TaskDialog.Show("Thông Báo", "File đã chọn không có dữ liệu bảng tính hợp lệ.");
                    }
                }
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Lỗi Cập Nhật", "Lỗi: " + ex.Message);
            }
            this.Close();
        }

        private void BtnSheetList_Click(object sender, EventArgs e)
        {
            try
            {
                ExportSheetListForm form = new ExportSheetListForm(_doc);
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở Danh mục bản vẽ: " + ex.Message);
            }
        }

        private void BtnGrids_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                GridCropForm form = new GridCropForm(_uidoc, HDToolModelessHost.ExEvent, HDToolModelessHost.Handler);
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở Căn Grids: " + ex.Message);
            }
        }

        private void BtnLevel_Click(object sender, EventArgs e)
        {
            try
            {
                LevelCropForm form = new LevelCropForm(_uidoc, new List<Level>());
                OpenChildModeless(form);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở Căn Level: " + ex.Message);
            }
        }

        private void BtnSmart_Click(object sender, EventArgs e)
        {
            try
            {
                if (GridCropService.IsPlanView(_activeView) || _activeView is ViewSheet)
                {
                    HDToolModelessHost.EnsureInitialized();
                    GridCropForm form = new GridCropForm(_uidoc, HDToolModelessHost.ExEvent, HDToolModelessHost.Handler);
                    OpenChildModeless(form);
                    return;
                }

                string errorMsg;
                if (LevelCropService.IsValidContext(_activeView, out errorMsg))
                {
                    LevelCropForm form = new LevelCropForm(_uidoc, new List<Level>());
                    OpenChildModeless(form);
                    return;
                }

                TaskDialog.Show("HDTOOL", errorMsg);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi: " + ex.Message);
            }
            this.Close();
        }
    }
}
