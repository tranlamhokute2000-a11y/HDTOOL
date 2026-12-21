using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Autodesk.Revit.UI;

namespace HDTool
{
    /// <summary>
    /// Trình xử lý ExternalEvent dùng chung cho tất cả các Tool Modeless của HDTOOL
    /// Cho phép chạy mọi tác vụ Revit API (Transaction, Pick, Selection, Zoom...)
    /// hoàn toàn mượt mà trong khi người dùng vẫn thao tác chuột, pan/zoom bản vẽ 60 FPS
    /// </summary>
    public class HDToolExternalEventHandler : IExternalEventHandler
    {
        private readonly Queue<Action<UIApplication>> _actionQueue = new Queue<Action<UIApplication>>();
        private readonly object _lock = new object();

        public void Run(Action<UIApplication> action, ExternalEvent exEvent)
        {
            if (action == null || exEvent == null) return;
            lock (_lock)
            {
                _actionQueue.Enqueue(action);
            }
            exEvent.Raise();
        }

        public void Execute(UIApplication app)
        {
            List<Action<UIApplication>> actionsToRun = new List<Action<UIApplication>>();
            lock (_lock)
            {
                while (_actionQueue.Count > 0)
                {
                    actionsToRun.Add(_actionQueue.Dequeue());
                }
            }

            foreach (var act in actionsToRun)
            {
                try
                {
                    act(app);
                }
                catch (Exception ex)
                {
                    TaskDialog.Show("HDTOOL", "Lỗi tác vụ: " + ex.Message);
                }
            }
        }

        public string GetName()
        {
            return "HDToolExternalEventHandler";
        }
    }

    /// <summary>
    /// Trình quản lý Modeless Host toàn cục của HDTOOL:
    /// Đảm bảo tất cả các cửa sổ công cụ khi mở lên đều cho phép người dùng
    /// tự do tương tác, pan/zoom, chọn đối tượng trên bản vẽ Revit mà không bị khóa.
    /// Mọi lệnh can thiệp dữ liệu Revit API (Transaction, Pick) đều được nạp vào ExternalEvent an toàn.
    /// </summary>
    public static class HDToolModelessHost
    {
        private static HDToolExternalEventHandler _sharedHandler = null;
        private static ExternalEvent _sharedExternalEvent = null;

        public static void EnsureInitialized()
        {
            if (_sharedHandler == null)
            {
                _sharedHandler = new HDToolExternalEventHandler();
            }
            if (_sharedExternalEvent == null)
            {
                try
                {
                    _sharedExternalEvent = ExternalEvent.Create(_sharedHandler);
                }
                catch
                {
                    // Đã khởi tạo hoặc đang trong luồng không có API context
                }
            }
        }

        public static HDToolExternalEventHandler Handler
        {
            get
            {
                EnsureInitialized();
                return _sharedHandler;
            }
        }

        public static ExternalEvent ExEvent
        {
            get
            {
                EnsureInitialized();
                return _sharedExternalEvent;
            }
        }

        public static void Run(Action<UIApplication> action)
        {
            if (action == null) return;
            EnsureInitialized();
            if (_sharedHandler != null && _sharedExternalEvent != null)
            {
                _sharedHandler.Run(action, _sharedExternalEvent);
            }
            else
            {
                // KHÔNG gọi trực tiếp Revit API ngoài API context (Revit sẽ từ chối Transaction/Pick)
                ReportNoApiContext();
            }
        }

        /// <summary>
        /// Thông báo khi không thể đưa tác vụ vào ExternalEvent (không được gọi Revit API trực tiếp từ Form Modeless).
        /// </summary>
        public static void ReportNoApiContext()
        {
            MessageBox.Show(
                "Không thể thực hiện thao tác lên mô hình Revit lúc này (ExternalEvent chưa sẵn sàng).\n\nVui lòng đóng cửa sổ công cụ và mở lại từ thanh Ribbon HDTOOL.",
                "HDTOOL - Thông Báo",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        /// <summary>
        /// Trả về đúng Document gốc mà cửa sổ công cụ đang làm việc.
        /// Form Modeless có thể vẫn mở khi người dùng chuyển sang dự án khác: KHÔNG được ghi vào ActiveUIDocument
        /// (sẽ sửa nhầm dự án). Trả về null nếu dự án gốc đã bị đóng.
        /// </summary>
        public static Autodesk.Revit.DB.Document ResolveOwnerDocument(Autodesk.Revit.DB.Document ownerDoc)
        {
            try
            {
                if (ownerDoc != null && ownerDoc.IsValidObject) return ownerDoc;
            }
            catch { }
            return null;
        }

        public static void EnableEscToClose(Form form, Button cancelButton = null)
        {
            if (form == null || form.IsDisposed) return;

            form.KeyPreview = true;
            if (cancelButton != null && form.CancelButton == null)
            {
                form.CancelButton = cancelButton;
            }

            if (form is HDToolBaseForm) return;
            if (object.Equals(form.Tag, "HDTOOL_ESC_BOUND")) return;

            if (form.Tag == null)
            {
                form.Tag = "HDTOOL_ESC_BOUND";
            }

            form.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    if (form.Modal)
                    {
                        form.DialogResult = DialogResult.Cancel;
                    }
                    form.Close();
                }
            };
        }

        public static void ShowModeless(Form form, IntPtr revitMainHwnd)
        {
            if (form == null || form.IsDisposed) return;

            EnableEscToClose(form);

            if (form.WindowState == FormWindowState.Minimized)
            {
                form.WindowState = FormWindowState.Normal;
            }

            if (!form.Visible)
            {
                if (revitMainHwnd != IntPtr.Zero)
                {
                    form.Show(new RevitWindowWrapper(revitMainHwnd));
                }
                else
                {
                    form.Show();
                }
            }

            form.BringToFront();
            form.Activate();
        }
    }

    /// <summary>
    /// Bộ lọc thông điệp Windows toàn cục: Bắt phím ESC ở cấp Message Loop trước khi bất kỳ Control nào
    /// (TextBox, DataGridView, ComboBox...) kịp nuốt phím, đảm bảo 100% ấn ESC là thoát lệnh ngay lập tức.
    /// </summary>
    public class HDToolEscapeMessageFilter : IMessageFilter
    {
        private static HDToolEscapeMessageFilter _instance;
        private static bool _registered = false;
        private static readonly object _filterLock = new object();

        public static void EnsureRegistered()
        {
            if (!_registered)
            {
                lock (_filterLock)
                {
                    if (!_registered)
                    {
                        try
                        {
                            if (_instance == null) _instance = new HDToolEscapeMessageFilter();
                            Application.AddMessageFilter(_instance);
                            _registered = true;
                        }
                        catch { }
                    }
                }
            }
        }

        public bool PreFilterMessage(ref Message m)
        {
            const int WM_KEYDOWN = 0x0100;
            const int VK_ESCAPE = 0x1B;

            if (m.Msg == WM_KEYDOWN && (int)m.WParam == VK_ESCAPE)
            {
                // Kiểm tra Form đang Active
                Form activeForm = Form.ActiveForm;
                if (activeForm is HDToolBaseForm)
                {
                    try
                    {
                        if (activeForm.Modal)
                        {
                            activeForm.DialogResult = DialogResult.Cancel;
                        }
                        activeForm.Close();
                        return true;
                    }
                    catch { }
                }

                // Quét trong Application.OpenForms nếu Form chứa Focus
                FormCollection openForms = Application.OpenForms;
                if (openForms != null)
                {
                    for (int i = openForms.Count - 1; i >= 0; i--)
                    {
                        Form f = openForms[i];
                        if (f is HDToolBaseForm && f.Visible && (f.ContainsFocus || f.Focused))
                        {
                            try
                            {
                                if (f.Modal)
                                {
                                    f.DialogResult = DialogResult.Cancel;
                                }
                                f.Close();
                                return true;
                            }
                            catch { }
                        }
                    }
                }
            }
            return false;
        }
    }

    /// <summary>
    /// Lớp Form chuẩn toàn cục của HDTOOL (Modeless & Modal):
    /// Mọi cửa sổ công cụ hiện tại và phát triển mới sau này BẮT BUỘC kế thừa lớp này
    /// để luôn hỗ trợ ấn phím ESC thoát lệnh ngay lập tức (không cần di chuột bấm Đóng/X).
    /// </summary>
    public class HDToolBaseForm : System.Windows.Forms.Form
    {
        public HDToolBaseForm()
        {
            this.KeyPreview = true;
            // Tự co giãn bố cục theo DPI Windows (125% / 150%...): kích thước control tính theo 96 DPI sẽ được nhân đúng tỷ lệ,
            // khớp với font (pt) vốn đã tự to lên -> không còn chữ bị cắt / đè.
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = AutoScaleMode.Dpi;
            HDToolEscapeMessageFilter.EnsureRegistered();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try { this.PerformAutoScale(); } catch { }
            // Thanh tiêu đề kiểu Mac (3 nút tròn) - chỉ khi theme Mac Sáng
            if (HDToolTheme.IsMac) ApplyMacChrome();
            // Khoác giao diện (HDToolTheme) cho toàn bộ control của Form
            HDToolTheme.ApplyTo(this);
        }

        // ===================== THANH TIÊU ĐỀ KIỂU MAC (Version 113) =====================
        // Form chuyển sang không viền, nội dung dời xuống đúng chiều cao thanh tiêu đề tự vẽ:
        // control Dock -> qua Padding.Top; control tọa độ tự do -> dời Top theo Anchor. Lỗi -> trả lại viền Windows.
        private int _macTitleH;
        private bool _macSizable;
        private int _macHot = -1; // 0 đóng, 1 thu nhỏ, 2 phóng to
        private const int MacGrip = 6;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public int MacTitleHeight { get { return _macTitleH; } }

        private float MacScale()
        {
            try { using (System.Drawing.Graphics g = CreateGraphics()) return g.DpiX / 96f; } catch { return 1f; }
        }

        private void ApplyMacChrome()
        {
            if (_macTitleH > 0 || FormBorderStyle == FormBorderStyle.None) return;
            System.Drawing.Size client = ClientSize;
            FormBorderStyle oldStyle = FormBorderStyle;
            try
            {
                int th = (int)Math.Round(46 * MacScale()); // V144: thanh trên Web Portal cao 46px
                _macSizable = oldStyle == FormBorderStyle.Sizable || oldStyle == FormBorderStyle.SizableToolWindow;
                SuspendLayout();
                FormBorderStyle = FormBorderStyle.None;
                ClientSize = new System.Drawing.Size(client.Width, client.Height + th);
                if (MinimumSize.Height > 0) MinimumSize = new System.Drawing.Size(MinimumSize.Width, MinimumSize.Height + th);
                foreach (Control c in Controls)
                {
                    if (c.Dock != DockStyle.None) continue;
                    bool top = (c.Anchor & AnchorStyles.Top) != 0, bottom = (c.Anchor & AnchorStyles.Bottom) != 0;
                    if (top)
                    {
                        c.Top += th;
                        if (bottom) c.Height -= th;
                    }
                    else if (!bottom)
                    {
                        c.Top += th / 2;
                    }
                }
                int g = _macSizable ? 2 : 1;
                Padding = new Padding(Padding.Left + g, Padding.Top + th, Padding.Right + g, Padding.Bottom + g);
                _macTitleH = th;
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
                ResumeLayout(true);
                try
                {
                    int round = 2; // DWMWCP_ROUND (Windows 11)
                    DwmSetWindowAttribute(Handle, 33, ref round, 4);
                    System.Drawing.Color bc = HDToolTheme.LineStrong;
                    int border = bc.R | (bc.G << 8) | (bc.B << 16);
                    DwmSetWindowAttribute(Handle, 34, ref border, 4);
                }
                catch { }
                Invalidate();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Mac chrome lỗi, trả lại viền Windows: " + ex.Message);
                _macTitleH = 0;
                try { FormBorderStyle = oldStyle; ClientSize = client; ResumeLayout(true); } catch { }
            }
        }

        /// <summary>Nút cửa sổ phẳng ở góc phải thanh trên (0 đóng, 1 thu nhỏ, 2 phóng to); thứ tự từ phải: đóng, phóng to, thu nhỏ. Nút không dùng -> Empty.</summary>
        private System.Drawing.Rectangle MacLightRect(int i)
        {
            if (!MacLightEnabled(i)) return System.Drawing.Rectangle.Empty;
            int bw = (int)Math.Round(44 * MacScale());
            int x = ClientSize.Width;
            int[] order = { 0, 2, 1 };
            foreach (int k in order)
            {
                if (!MacLightEnabled(k)) continue;
                x -= bw;
                if (k == i) return new System.Drawing.Rectangle(x, 0, bw, _macTitleH);
            }
            return System.Drawing.Rectangle.Empty;
        }

        /// <summary>Bề rộng (px @96 DPI) dành sẵn trên thanh trên, bên trái công tắc Sáng | Tối, để Form đặt control con (vd. ô tìm của Menu). 0 = không dùng.</summary>
        protected int TitleSlotWidth;

        /// <summary>Vị trí ô dành sẵn trên thanh trên (Empty nếu không dùng / Form không có thanh trên Portal).</summary>
        protected System.Drawing.Rectangle TitleSlotRect()
        {
            if (_macTitleH <= 0 || TitleSlotWidth <= 0) return System.Drawing.Rectangle.Empty;
            float s = MacScale();
            System.Drawing.Rectangle ttr = ThemeToggleRect();
            int right = (ttr.IsEmpty ? MacButtonsLeft() : ttr.X) - (int)Math.Round(10 * s);
            int w = (int)Math.Round(TitleSlotWidth * s), h = (int)Math.Round(32 * s);
            int minLeft = (int)Math.Round(300 * s); // chừa chỗ cho logo + đường dẫn
            if (right - w < minLeft) w = Math.Max((int)Math.Round(140 * s), right - minLeft);
            return new System.Drawing.Rectangle(right - w, (_macTitleH - h) / 2, w, h);
        }

        private int MacButtonsLeft()
        {
            int x = ClientSize.Width;
            for (int i = 0; i < 3; i++) { System.Drawing.Rectangle r = MacLightRect(i); if (!r.IsEmpty) x = Math.Min(x, r.X); }
            return x;
        }

        /// <summary>Đường dẫn kiểu Portal: nhóm công cụ (đoán theo tiêu đề) + tên công cụ (bỏ tiền tố "HDTOOL - ").</summary>
        private void MacCrumb(out string group, out string title)
        {
            title = (Text ?? "").Trim();
            string up = title.ToUpperInvariant();
            if (up.StartsWith("HDTOOL"))
            {
                title = title.Substring(6).TrimStart(' ', '-', '–', '—', ':', '|');
                up = title.ToUpperInvariant();
            }
            if (title.Length == 0) title = "Menu";
            group = "";
            // Đường dẫn trên thanh trên = đầu mục Ribbon (V177)
            if (up.Contains("CỬA KÍNH")) group = App.TabArt;
            else if (up.Contains("LƯỚI TRỤC") || up.Contains("FAMILY")) group = App.PanelXayDung;
            else if (up.Contains("XUẤT CAD") || up.Contains("GRID") || up.Contains("LEVEL") || up.Contains("CROP") || up.Contains("CĂN CHỈNH")
                || up.Contains("SHEET") || up.Contains("DANH MỤC") || up.Contains("BẢN VẼ")) group = App.PanelTrinhBay;
            else if (up.Contains("CAD") || up.Contains("DỰNG") || up.Contains("ỐNG") || up.Contains("THỐNG KÊ") || up.Contains("KHỐI LƯỢNG")) group = App.PanelCoDien;
            else if (up.Contains("CẬP NHẬT") || up.Contains("MENU") || up.Contains("CÀI ĐẶT")) group = App.PanelHeThong;
        }

        private bool MacLightEnabled(int i)
        {
            return i == 0 || (i == 1 && MinimizeBox) || (i == 2 && MaximizeBox && _macSizable);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_macTitleH <= 0) return;
            System.Drawing.Graphics g = e.Graphics;
            int w = ClientSize.Width, th = _macTitleH;
            float s = MacScale();
            // V144 Web Portal: thanh trên xanh đen
            using (System.Drawing.SolidBrush b = new System.Drawing.SolidBrush(HDToolTheme.TopBar))
                g.FillRectangle(b, 0, 0, w, th);

            // Nút cửa sổ phẳng (đóng: rê chuột nền đỏ)
            for (int i = 0; i < 3; i++)
            {
                System.Drawing.Rectangle r = MacLightRect(i);
                if (r.IsEmpty) continue;
                bool hot = _macHot == i;
                if (hot)
                    using (System.Drawing.SolidBrush b = new System.Drawing.SolidBrush(i == 0 ? System.Drawing.Color.FromArgb(220, 38, 38) : HDToolTheme.TopHover))
                        g.FillRectangle(b, r);
                System.Drawing.Color ink = hot && i == 0 ? System.Drawing.Color.White : HDToolTheme.TopText;
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, k = 5f * s;
                using (System.Drawing.Pen p = new System.Drawing.Pen(ink, Math.Max(1f, 1.2f * s)))
                {
                    g.SmoothingMode = i == 0 ? System.Drawing.Drawing2D.SmoothingMode.AntiAlias : System.Drawing.Drawing2D.SmoothingMode.None;
                    if (i == 0) { g.DrawLine(p, cx - k, cy - k, cx + k, cy + k); g.DrawLine(p, cx - k, cy + k, cx + k, cy - k); }
                    else if (i == 1) g.DrawLine(p, cx - k, cy, cx + k, cy);
                    else if (WindowState == FormWindowState.Maximized)
                    {
                        g.DrawRectangle(p, cx - k, cy - k + 2 * s, 2 * k - 2 * s, 2 * k - 2 * s);
                        g.DrawLines(p, new System.Drawing.PointF[] { new System.Drawing.PointF(cx - k + 2 * s, cy - k), new System.Drawing.PointF(cx + k, cy - k), new System.Drawing.PointF(cx + k, cy + k - 2 * s) });
                    }
                    else g.DrawRectangle(p, cx - k, cy - k, 2 * k, 2 * k);
                }
            }
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;

            // Công tắc Sáng | Tối + (ô dành sẵn cho control con, vd. ô tìm Menu) + chip "ESC để đóng"
            PaintThemeToggle(g);
            System.Drawing.Rectangle ttr = ThemeToggleRect();
            int right = ttr.IsEmpty ? MacButtonsLeft() : ttr.X;
            System.Drawing.Rectangle slot = TitleSlotRect();
            if (!slot.IsEmpty) right = slot.X;
            using (System.Drawing.Font cf = new System.Drawing.Font("Segoe UI", 8.25f))
            {
                string esc = "ESC để đóng";
                System.Drawing.Size es = TextRenderer.MeasureText(g, esc, cf, System.Drawing.Size.Empty, TextFormatFlags.NoPadding);
                int ew = es.Width + (int)Math.Round(18 * s), eh = (int)Math.Round(22 * s);
                if (w >= (int)(640 * s))
                {
                    System.Drawing.Rectangle er = new System.Drawing.Rectangle(right - ew - (int)Math.Round(10 * s), (th - eh) / 2, ew, eh);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    HDDraw.StrokeRound(g, er, eh / 2, System.Drawing.Color.FromArgb(51, 65, 85), 1f);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                    TextRenderer.DrawText(g, esc, cf, er, HDToolTheme.TopSub, TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    right = er.X;
                }
            }

            // Logo HD + HDTOOL / Nhóm / Công cụ
            int x = (int)Math.Round(14 * s), lg = (int)Math.Round(26 * s);
            System.Drawing.Rectangle lr = new System.Drawing.Rectangle(x, (th - lg) / 2, lg, lg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            HDDraw.FillRound(g, lr, (int)Math.Round(7 * s), HDToolTheme.Accent);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            TextFormatFlags one = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            using (System.Drawing.Font lf = new System.Drawing.Font("Segoe UI", 8.25f, System.Drawing.FontStyle.Bold))
                TextRenderer.DrawText(g, "HD", lf, lr, System.Drawing.Color.White, one | TextFormatFlags.HorizontalCenter);
            x = lr.Right + (int)Math.Round(10 * s);
            string group, title;
            MacCrumb(out group, out title);
            int maxR = right - (int)Math.Round(12 * s);
            using (System.Drawing.Font bf = new System.Drawing.Font("Segoe UI", 9.75f, System.Drawing.FontStyle.Bold))
            using (System.Drawing.Font nf = new System.Drawing.Font("Segoe UI", 9f))
            using (System.Drawing.Font tf = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold))
            {
                string[] parts = group.Length > 0 ? new string[] { "HDTOOL", "/", group, "/", title } : new string[] { "HDTOOL", "/", title };
                if (group.Length > 0)
                {
                    // Không đủ chỗ thì bỏ tên nhóm để tên công cụ luôn hiện đủ
                    int need = 0;
                    for (int i = 0; i < parts.Length; i++)
                        need += TextRenderer.MeasureText(g, parts[i], i == 0 ? bf : (i == parts.Length - 1 ? tf : nf), System.Drawing.Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + (int)Math.Round(8 * s);
                    if (x + need > maxR) parts = new string[] { "HDTOOL", "/", title };
                }
                for (int i = 0; i < parts.Length && x < maxR; i++)
                {
                    bool last = i == parts.Length - 1;
                    System.Drawing.Font f = i == 0 ? bf : (last ? tf : nf);
                    System.Drawing.Color c = i == 0 || last ? HDToolTheme.TopText : (parts[i] == "/" ? System.Drawing.Color.FromArgb(71, 85, 105) : HDToolTheme.TopSub);
                    int pw = TextRenderer.MeasureText(g, parts[i], f, System.Drawing.Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                    int avail = maxR - x;
                    TextRenderer.DrawText(g, parts[i], f, new System.Drawing.Rectangle(x, 0, Math.Min(pw + 2, avail), th), c, one | TextFormatFlags.EndEllipsis);
                    x += pw + (int)Math.Round(8 * s);
                }
            }
            using (System.Drawing.Pen p = new System.Drawing.Pen(HDToolTheme.LineStrong))
                g.DrawRectangle(p, 0, 0, w - 1, ClientSize.Height - 1);
        }


        // ===================== CÔNG TẮC SÁNG | TỐI TRÊN THANH TIÊU ĐỀ (V140) =====================
        private bool _themeHot;

        /// <summary>Ô công tắc "Sáng | Tối" ở góc phải thanh tiêu đề (chỉ hiện ở cửa sổ đủ rộng).</summary>
        private System.Drawing.Rectangle ThemeToggleRect()
        {
            float s = MacScale();
            int tw = (int)Math.Round(112 * s), th = (int)Math.Round(22 * s);
            if (_macTitleH <= 0 || ClientSize.Width < (int)(520 * s)) return System.Drawing.Rectangle.Empty;
            return new System.Drawing.Rectangle(MacButtonsLeft() - tw - (int)Math.Round(10 * s), (_macTitleH - th) / 2, tw, th);
        }

        private void PaintThemeToggle(System.Drawing.Graphics g)
        {
            System.Drawing.Rectangle r = ThemeToggleRect();
            if (r.IsEmpty) return;
            bool dark = HDToolTheme.MacDark;
            int rad = r.Height;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            // V144: viên thuốc tối trên thanh xanh đen, nửa đang chọn tô màu chính
            HDDraw.FillRound(g, r, rad / 2, _themeHot ? System.Drawing.Color.FromArgb(51, 65, 85) : HDToolTheme.TopHover);
            HDDraw.StrokeRound(g, r, rad / 2, System.Drawing.Color.FromArgb(51, 65, 85), 1f);
            int half = r.Width / 2;
            System.Drawing.Rectangle on = dark ? new System.Drawing.Rectangle(r.X + half, r.Y + 2, half - 2, r.Height - 4)
                                               : new System.Drawing.Rectangle(r.X + 2, r.Y + 2, half - 2, r.Height - 4);
            HDDraw.FillRound(g, on, (r.Height - 4) / 2, HDToolTheme.Accent);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            using (System.Drawing.Font f = new System.Drawing.Font("Segoe UI", 8.25f, System.Drawing.FontStyle.Bold))
            {
                TextFormatFlags tf = TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g, "Sáng", f, new System.Drawing.Rectangle(r.X, r.Y, half, r.Height), dark ? HDToolTheme.TopSub : System.Drawing.Color.White, tf);
                TextRenderer.DrawText(g, "Tối", f, new System.Drawing.Rectangle(r.X + half, r.Y, r.Width - half, r.Height), dark ? System.Drawing.Color.White : HDToolTheme.TopSub, tf);
            }
        }

        /// <summary>Sau khi đổi Sáng/Tối: cập nhật màu viền cửa sổ (Windows 11) và vẽ lại thanh tiêu đề.</summary>
        public void RefreshThemeChrome()
        {
            try
            {
                System.Drawing.Color bc = HDToolTheme.LineStrong;
                int border = bc.R | (bc.G << 8) | (bc.B << 16);
                if (_macTitleH > 0) DwmSetWindowAttribute(Handle, 34, ref border, 4);
            }
            catch { }
            Invalidate(true);
        }
        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (_macTitleH > 0) Invalidate(new System.Drawing.Rectangle(0, 0, ClientSize.Width, _macTitleH));
        }

        private int MacHitLight(System.Drawing.Point pt)
        {
            for (int i = 0; i < 3; i++)
            {
                System.Drawing.Rectangle r = MacLightRect(i);
                if (!r.IsEmpty && r.Contains(pt)) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_macTitleH <= 0) return;
            int hot = MacHitLight(e.Location);
            if (hot != _macHot) { _macHot = hot; Invalidate(new System.Drawing.Rectangle(0, 0, ClientSize.Width, _macTitleH)); }
            System.Drawing.Rectangle tgr = ThemeToggleRect();
            bool th = !tgr.IsEmpty && tgr.Contains(e.Location);
            if (th != _themeHot) { _themeHot = th; Cursor = th ? Cursors.Hand : Cursors.Default; Invalidate(new System.Drawing.Rectangle(0, 0, ClientSize.Width, _macTitleH)); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_macTitleH > 0 && (_macHot >= 0 || _themeHot)) { _macHot = -1; _themeHot = false; Cursor = Cursors.Default; Invalidate(new System.Drawing.Rectangle(0, 0, ClientSize.Width, _macTitleH)); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_macTitleH <= 0 || e.Button != MouseButtons.Left || e.Y >= _macTitleH) return;
            int light = MacHitLight(e.Location);
            if (light >= 0) return; // xử lý ở OnMouseUp
            if (ThemeToggleRect().Contains(e.Location)) return; // công tắc Sáng/Tối: xử lý ở OnMouseUp
            if (e.Clicks == 2 && MaximizeBox && _macSizable) { ToggleMacMaximize(); return; }
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN + HTCAPTION: kéo cửa sổ
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_macTitleH <= 0 || e.Button != MouseButtons.Left) return;
            System.Drawing.Rectangle tgu = ThemeToggleRect();
            if (!tgu.IsEmpty && tgu.Contains(e.Location)) { HDToolTheme.SetDark(!HDToolTheme.MacDark); return; }
            int light = MacHitLight(e.Location);
            if (light < 0 || !MacLightEnabled(light)) return;
            if (light == 0) Close();
            else if (light == 1) WindowState = FormWindowState.Minimized;
            else ToggleMacMaximize();
        }

        private void ToggleMacMaximize()
        {
            if (WindowState == FormWindowState.Maximized) { WindowState = FormWindowState.Normal; return; }
            MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
            WindowState = FormWindowState.Maximized;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // Kéo mép để đổi kích thước (cửa sổ không viền)
            if (m.Msg == 0x84 && _macTitleH > 0 && _macSizable && WindowState == FormWindowState.Normal)
            {
                System.Drawing.Point p = PointToClient(new System.Drawing.Point((short)((long)m.LParam & 0xFFFF), (short)(((long)m.LParam >> 16) & 0xFFFF)));
                int w = ClientSize.Width, h = ClientSize.Height;
                bool l = p.X < MacGrip, r = p.X >= w - MacGrip, t = p.Y < 4, b = p.Y >= h - MacGrip;
                if (t && l) m.Result = (IntPtr)13; else if (t && r) m.Result = (IntPtr)14;
                else if (b && l) m.Result = (IntPtr)16; else if (b && r) m.Result = (IntPtr)17;
                else if (l) m.Result = (IntPtr)10; else if (r) m.Result = (IntPtr)11;
                else if (t) m.Result = (IntPtr)12; else if (b) m.Result = (IntPtr)15;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                this.Activate();
                this.Focus();
            }
            catch { }
        }

        /// <summary>
        /// Cho phép Form con thực hiện dọn dẹp trước khi đóng (VD: tắt highlight 3D, hủy ô đang edit).
        /// Dù trả về gì thì sau khi dọn dẹp xong Form VẪN LUÔN LUÔN ĐƯỢC ĐÓNG ngay lập tức khi ấn ESC.
        /// </summary>
        protected virtual bool OnBeforeEscapeClose()
        {
            return false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Escape)
            {
                try { OnBeforeEscapeClose(); } catch { }
                if (this.Modal)
                {
                    this.DialogResult = DialogResult.Cancel;
                }
                this.Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                try { OnBeforeEscapeClose(); } catch { }
                if (this.Modal)
                {
                    this.DialogResult = DialogResult.Cancel;
                }
                this.Close();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }
    }
}
