using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Color = Autodesk.Revit.DB.Color;
using View = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>1 ảnh đã chụp, kèm máy ảnh lúc chụp để render đúng góc nhìn đó.</summary>
    public class ViewShot
    {
        public string Name = "", ViewName = "", Note = "";
        public Bitmap Shot, Render, Thumb;
        public Document Doc; public ElementId ViewId; public string DocPath = "", DocTitle = "";
        /// <summary>null = không render được, lý do ở Why.</summary>
        public RtCamera Cam; public string Why = ""; public List<RtClip> Clips = new List<RtClip>();
        public bool Is3D;
        // Kho ảnh (ViewShotLib): dự án, mã ảnh, đã ghi ra đĩa chưa
        public string Prj = "", Guid = "", ViewUid = "", Id = ""; public ViewShotProject P; public DateTime Time = DateTime.Now; public int W, H;
        public bool HasRender; public volatile bool ShotOk, RenderOk, Deleted;
        public Bitmap Best { get { return Render ?? Shot; } }
    }

    public class ViewShotOptions { public int W = 1920; public bool Hide = true; public bool Shaded; public int H { get { return W * 9 / 16; } } }

    /// <summary>Phép tính khung chụp, không dùng Revit API.</summary>
    public static class ViewShotCalc
    {
        /// <summary>Khung 16:9 lớn nhất nằm giữa cửa sổ view, chừa lề.</summary>
        public static System.Drawing.Rectangle Frame(System.Drawing.Rectangle win, int margin)
        {
            int w = Math.Max(16, win.Width - 2 * margin), h = Math.Max(9, win.Height - 2 * margin);
            if (w * 9 > h * 16) w = h * 16 / 9; else h = w * 9 / 16;
            return new System.Drawing.Rectangle(win.X + (win.Width - w) / 2, win.Y + (win.Height - h) / 2, w, h);
        }
        /// <summary>Nới vùng quét cho đúng 16:9, giữ tâm, không cắt mất phần đã quét.</summary>
        public static RectangleF Widen(RectangleF r)
        {
            float w = Math.Max(r.Width, r.Height * 16 / 9f), h = w * 9 / 16f;
            return new RectangleF(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }
        /// <summary>Số điểm ảnh bề ngang cần xuất cho cả cửa sổ để phần trong khung đủ W điểm (gấp đôi nếu được, để khử răng cưa).</summary>
        public static int ExportWidth(int w, double frac)
        {
            double need = w / Math.Max(.01, Math.Min(1, frac)); double ss = Math.Max(1, Math.Min(2, 9000 / need));
            return (int)Math.Min(15000, Math.Ceiling(need * ss));
        }
        /// <summary>Cắt phần src của ảnh ra đúng cỡ. fit = giữ trọn ảnh, bù trắng 2 bên.</summary>
        public static Bitmap Cut(Bitmap b, RectangleF src, int w, int h)
        {
            Bitmap o = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(o)) using (ImageAttributes a = new ImageAttributes())
            {
                g.Clear(System.Drawing.Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingQuality = CompositingQuality.HighQuality; g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(b, new RectangleF(0, 0, w, h), src, GraphicsUnit.Pixel);
            }
            return o;
        }
        public static Bitmap Fit(Bitmap b, int w, int h)
        {
            double k = Math.Min((double)w / b.Width, (double)h / b.Height); int nw = (int)Math.Round(b.Width * k), nh = (int)Math.Round(b.Height * k);
            Bitmap o = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(o)) { g.Clear(System.Drawing.Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(b, new System.Drawing.Rectangle((w - nw) / 2, (h - nh) / 2, nw, nh)); }
            return o;
        }
        /// <summary>Tên file không trùng và không chứa ký tự cấm.</summary>
        public static string FreePath(string dir, string name, string ext)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '-');
            name = name.Trim().TrimEnd('.'); if (name.Length == 0) name = "Ảnh";
            string p = Path.Combine(dir, name + ext); for (int i = 2; File.Exists(p); i++) p = Path.Combine(dir, name + " (" + i + ")" + ext);
            return p;
        }
        public static void Save(Bitmap b, string path)
        {
            if (Path.GetExtension(path).ToLowerInvariant() == ".jpg")
            {
                ImageCodecInfo c = ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid);
                using (EncoderParameters p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L); b.Save(path, c, p); }
            }
            else b.Save(path, ImageFormat.Png);
        }
    }

    /// <summary>Cửa sổ view đang mở: vị trí trên màn hình + loại view.</summary>
    public class ViewShotTarget { public System.Drawing.Rectangle Win; public bool Persp, Is3D; public string Name = "", Error = ""; public string Key = ""; }

    public static class ViewShotService
    {
        private static UIView FindUi(UIDocument u, View v) { return u.GetOpenUIViews().FirstOrDefault(x => x.ViewId == v.Id); }
        private static double[] A(XYZ p) { return new double[] { p.X, p.Y, p.Z }; }

        public static ViewShotTarget Target(UIDocument u)
        {
            ViewShotTarget t = new ViewShotTarget(); View v = u == null ? null : u.ActiveGraphicalView;
            if (v == null) { t.Error = "Chưa có view nào đang mở."; return t; }
            UIView ui = FindUi(u, v); if (ui == null) { t.Error = "Không tìm thấy cửa sổ của view đang mở."; return t; }
            Autodesk.Revit.DB.Rectangle r = ui.GetWindowRectangle(); t.Win = System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            View3D d = v as View3D; t.Is3D = d != null; t.Persp = d != null && d.IsPerspective; t.Name = v.Name; t.Key = u.Document.Title + "|" + v.UniqueId;
            if (t.Win.Width < 40 || t.Win.Height < 40) t.Error = "Cửa sổ view đang quá nhỏ.";
            return t;
        }

        /// <summary>Phóng view cho vùng quét (tỷ lệ 0..1 trong cửa sổ) đầy khung chụp. Trả về 2 góc cũ để trả lại sau khi chụp.</summary>
        public static XYZ[] ZoomTo(UIDocument u, RectangleF area, RectangleF frame)
        {
            View v = u.ActiveGraphicalView; UIView ui = FindUi(u, v); IList<XYZ> z = ui.GetZoomCorners(); XYZ r = v.RightDirection, up = v.UpDirection, f = v.ViewDirection;
            double x0 = Math.Min(z[0].DotProduct(r), z[1].DotProduct(r)), x1 = Math.Max(z[0].DotProduct(r), z[1].DotProduct(r)), y0 = Math.Min(z[0].DotProduct(up), z[1].DotProduct(up)), y1 = Math.Max(z[0].DotProduct(up), z[1].DotProduct(up));
            double w = x1 - x0, h = y1 - y0, k = area.Width / frame.Width;                 // cửa sổ mới rộng gấp k lần cửa sổ cũ
            double cx = x0 + (area.X + area.Width / 2) * w, cy = y1 - (area.Y + area.Height / 2) * h, dx = (.5 - (frame.X + frame.Width / 2)) * w * k, dy = -(.5 - (frame.Y + frame.Height / 2)) * h * k;
            cx += dx; cy += dy; XYZ d = f * z[0].DotProduct(f), a = r * (cx - w * k / 2) + up * (cy - h * k / 2) + d, b = r * (cx + w * k / 2) + up * (cy + h * k / 2) + d;
            ui.ZoomAndCenterRectangle(a, b); u.RefreshActiveView();
            return new XYZ[] { z[0], z[1] };
        }
        public static void ZoomBack(UIDocument u, XYZ[] c) { UIView ui = FindUi(u, u.ActiveGraphicalView); if (ui != null && c != null) ui.ZoomAndCenterRectangle(c[0], c[1]); }

        private static readonly BuiltInCategory[] HideCats = { BuiltInCategory.OST_Grids, BuiltInCategory.OST_Levels, BuiltInCategory.OST_SectionBox, BuiltInCategory.OST_CLines, BuiltInCategory.OST_VolumeOfInterest, BuiltInCategory.OST_Sections, BuiltInCategory.OST_Elev, BuiltInCategory.OST_Viewers, BuiltInCategory.OST_Cameras };

        /// <summary>Chụp view đang mở. frame = khung chụp theo tỷ lệ 0..1 trong cửa sổ view (phối cảnh thì chụp trọn khung camera).</summary>
        public static ViewShot Capture(UIDocument u, RectangleF frame, ViewShotOptions o)
        {
            Document doc = u.Document; View v = u.ActiveGraphicalView; UIView ui = FindUi(u, v); View3D v3 = v as View3D; bool persp = v3 != null && v3.IsPerspective;
            ViewShot s = new ViewShot { Doc = doc, ViewId = v.Id, ViewName = v.Name, Is3D = v3 != null, DocPath = doc.PathName ?? "", DocTitle = doc.Title ?? "" };
            s.ViewUid = v.UniqueId ?? ""; try { ViewShotDoc w = ViewShotLib.Who(doc); s.Prj = w.Name; s.Guid = w.Guid; } catch { s.Prj = s.DocTitle; }
            if (persp) { s.Cam = CameraOf(doc, v3, o); if (s.Cam == null) s.Why = "Không đọc được góc máy của view phối cảnh này."; }
            string dir = Path.Combine(Path.GetTempPath(), "HDTOOL_Shot_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            try
            {
                using (TransactionGroup tg = new TransactionGroup(doc, "HDTOOL - Chụp ảnh"))
                {
                    bool open = false;
                    if (!doc.IsReadOnly) { tg.Start(); open = true; }
                    try
                    {
                        if (open) { Prepare(doc, v, o); u.RefreshActiveView(); }
                        ImageExportOptions x = new ImageExportOptions();
                        x.ExportRange = persp ? ExportRange.CurrentView : ExportRange.VisibleRegionOfCurrentView; x.ZoomType = ZoomFitType.FitToPage; x.FitDirection = FitDirectionType.Horizontal;
                        x.PixelSize = persp ? Math.Min(8000, o.W * 2) : ViewShotCalc.ExportWidth(o.W, frame.Width); x.ImageResolution = ImageResolution.DPI_150;
                        x.HLRandWFViewsFileType = ImageFileType.PNG; x.ShadowViewsFileType = ImageFileType.PNG; x.FilePath = Path.Combine(dir, "anh");
                        doc.ExportImage(x);
                    }
                    finally { if (open && tg.GetStatus() == TransactionStatus.Started) tg.RollBack(); }   // trả view về như cũ
                }
                string file = Directory.GetFiles(dir).OrderByDescending(p => new FileInfo(p).Length).FirstOrDefault(); if (file == null) throw new Exception("Revit không xuất được ảnh của view này.");
                using (Bitmap b = new Bitmap(file))
                {
                    if (persp) s.Shot = ViewShotCalc.Fit(b, o.W, o.H);
                    else
                    {
                        float w = frame.Width * b.Width, h = w * 9 / 16f; RectangleF src = new RectangleF((frame.X + frame.Width / 2) * b.Width - w / 2, (frame.Y + frame.Height / 2) * b.Height - h / 2, w, h);
                        s.Shot = ViewShotCalc.Cut(b, src, o.W, o.H);
                    }
                    s.Note = b.Width + "x" + b.Height;
                }
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
            if (v3 != null && !persp) s.Cam = OrthoCamera(v, ui, frame);
            if (v3 == null) s.Why = "Mặt bằng, mặt cắt chỉ chụp được. Muốn render hãy chụp ở view 3D.";
            if (v3 != null) AddClips(v3, persp, s.Clips);
            return s;
        }

        private static void Prepare(Document doc, View v, ViewShotOptions o)
        {
            using (Transaction t = new Transaction(doc, "HDTOOL - Chuẩn bị chụp"))
            {
                t.Start();
                try { if (v.ViewTemplateId != ElementId.InvalidElementId && !v.IsTemporaryViewPropertiesModeEnabled()) v.EnableTemporaryViewPropertiesMode(v.Id); } catch { }
                if (o.Hide) foreach (BuiltInCategory c in HideCats) try { ElementId id = new ElementId(c); if (v.CanCategoryBeHidden(id) && !v.GetCategoryHidden(id)) v.SetCategoryHidden(id, true); } catch { }
                if (o.Hide) try { if (v.CropBoxVisible) v.CropBoxVisible = false; } catch { }
                if (o.Shaded) try { v.DisplayStyle = DisplayStyle.Shading; } catch { }
                try { ViewDisplayModel m = v.GetViewDisplayModel(); if (!m.SmoothEdges) { m.SmoothEdges = true; v.SetViewDisplayModel(m); } } catch { }
                t.Commit();
            }
        }

        private static RtCamera OrthoCamera(View v, UIView ui, RectangleF f)
        {
            IList<XYZ> z = ui.GetZoomCorners(); XYZ r = v.RightDirection, up = v.UpDirection, d = v.ViewDirection;
            double x0 = Math.Min(z[0].DotProduct(r), z[1].DotProduct(r)), x1 = Math.Max(z[0].DotProduct(r), z[1].DotProduct(r)), y0 = Math.Min(z[0].DotProduct(up), z[1].DotProduct(up)), y1 = Math.Max(z[0].DotProduct(up), z[1].DotProduct(up));
            XYZ c = r * (x0 + (f.X + f.Width / 2) * (x1 - x0)) + up * (y1 - (f.Y + f.Height / 2) * (y1 - y0)) + d * v.Origin.DotProduct(d); double hw = (x1 - x0) * f.Width / 2;
            return new RtCamera { Eye = A(c), R = A(r), U = A(up), F = A(d.Negate()), HalfW = hw, HalfH = hw * 9 / 16 };
        }

        private static RtCamera CameraOf(Document doc, View3D v, ViewShotOptions o)
        {
            try
            {
                CameraContext c = new CameraContext(); using (CustomExporter e = new CustomExporter(doc, c)) { e.IncludeGeometricObjects = false; e.ShouldStopOnError = false; e.Export(v); }
                if (c.W <= 0 || c.H <= 0 || c.D <= 0) return null; ViewOrientation3D q = v.GetOrientation(); XYZ f = q.ForwardDirection, up = q.UpDirection, r = f.CrossProduct(up);
                double hw = c.W / 2, hh = c.H / 2; if (hw / hh > 16 / 9.0) hh = hw * 9 / 16; else hw = hh * 16 / 9;
                return new RtCamera { Persp = true, Eye = A(q.EyePosition), F = A(f), U = A(up), R = A(r), HalfW = hw, HalfH = hh, Dist = c.D, OffX = c.X, OffY = c.Y };
            }
            catch { return null; }
        }

        private static RtClip Box(BoundingBoxXYZ b, bool noDepth)
        {
            Transform t = b.Transform; RtClip c = new RtClip { O = A(t.Origin), X = A(t.BasisX), Y = A(t.BasisY), Z = A(t.BasisZ), Min = A(b.Min), Max = A(b.Max) };
            if (noDepth) { c.Min[2] = -1e7; c.Max[2] = 1e7; }
            return c;
        }
        private static void AddClips(View3D v, bool persp, List<RtClip> l)
        {
            try { if (v.IsSectionBoxActive) l.Add(Box(v.GetSectionBox(), false)); } catch { }
            try { if (!persp && v.CropBoxActive) l.Add(Box(v.CropBox, true)); } catch { }
        }

        /// <summary>View 3D của ảnh. Ảnh lấy từ kho chỉ có UniqueId.</summary>
        private static View3D ViewOf(ViewShot s) { return (s.ViewUid.Length > 0 ? s.Doc.GetElement(s.ViewUid) : s.ViewId == null ? null : s.Doc.GetElement(s.ViewId)) as View3D; }

        /// <summary>Lấy hình của view 3D thành tam giác + màu để render. Phải gọi trong API context.</summary>
        public static RtScene Scene(ViewShot s, out string log)
        {
            View3D v = ViewOf(s); if (v == null) throw new Exception("View 3D của ảnh này không còn trong dự án.");
            SceneContext c = new SceneContext(s.Doc, v, s); System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            using (CustomExporter e = new CustomExporter(s.Doc, c)) { e.IncludeGeometricObjects = false; e.ShouldStopOnError = false; e.Export(v); }
            log = "View: " + s.ViewName + "\r\nTam giác: " + c.S.Count + (c.S.Full ? " (đã đầy, bỏ bớt)" : "") + "\r\nĐối tượng: " + c.Elements + ", bỏ qua ngoài khung: " + c.Skipped + "\r\nLấy hình: " + w.ElapsedMilliseconds + " ms\r\nẢnh gốc: " + s.Note + (c.Err.Length > 0 ? "\r\nLỗi: " + c.Err : "");
            if (c.S.Count == 0) throw new Exception("Trong khung chụp không có khối 3D nào để render.");
            c.S.Clips = s.Clips.ToArray(); return c.S;
        }

        /// <summary>Mở đúng view rồi bật hộp Render của Revit.</summary>
        public static string OpenRevitRender(UIApplication app, ViewShot s)
        {
            UIDocument u = app.ActiveUIDocument; if (u == null || !u.Document.Equals(s.Doc)) return "Hãy chuyển về đúng dự án của ảnh này rồi bấm lại.";
            View v = ViewOf(s); if (v == null) return "View 3D của ảnh này không còn trong dự án.";
            if (u.ActiveView.Id != v.Id) u.ActiveView = v;
            RevitCommandId id = RevitCommandId.LookupPostableCommandId(PostableCommand.Render); if (id == null || !app.CanPostCommand(id)) return "Revit đang bận hoặc bản cài không có chức năng Render.";
            app.PostCommand(id); return null;
        }

        // =============================== LẤY HÌNH ===============================
        private class CameraContext : IPhotoRenderContext
        {
            public double W, H, D, X, Y; private bool _got;
            public bool Start() { return true; }
            public void Finish() { }
            public bool IsCanceled() { return _got; }
            public RenderNodeAction OnViewBegin(ViewNode n) { CameraInfo c = n.GetCameraInfo(); if (c != null && c.IsPerspective) { W = c.HorizontalExtent; H = c.VerticalExtent; D = c.TargetDistance; X = c.RightOffset; Y = c.UpOffset; } _got = true; return RenderNodeAction.Skip; }
            public void OnViewEnd(ElementId id) { }
            public RenderNodeAction OnElementBegin(ElementId id) { return RenderNodeAction.Skip; }
            public void OnElementEnd(ElementId id) { }
            public RenderNodeAction OnInstanceBegin(InstanceNode n) { return RenderNodeAction.Skip; }
            public void OnInstanceEnd(InstanceNode n) { }
            public RenderNodeAction OnLinkBegin(LinkNode n) { return RenderNodeAction.Skip; }
            public void OnLinkEnd(LinkNode n) { }
            public RenderNodeAction OnFaceBegin(FaceNode n) { return RenderNodeAction.Skip; }
            public void OnFaceEnd(FaceNode n) { }
            public void OnRPC(RPCNode n) { }
            public void OnLight(LightNode n) { }
            public void OnMaterial(MaterialNode n) { }
            public void OnPolymesh(PolymeshTopology n) { }
        }

        private class SceneContext : IPhotoRenderContext
        {
            public readonly RtScene S = new RtScene(); public int Elements, Skipped; public string Err = "";
            private readonly View3D _v; private readonly ViewShot _s; private readonly Stack<Transform> _t = new Stack<Transform>(); private readonly Stack<Document> _d = new Stack<Document>();
            private readonly List<FilterRule> _f = new List<FilterRule>(); private readonly int _lod;
            private bool _shiny; private Color _over; private double _overA = -1; private Color _sys; private int _col = RtScene.PackColor(190, 190, 190, 1, false);
            private class FilterRule { public ElementFilter F; public HashSet<ElementId> Cats, Ids; public Color C; public double A; }

            public SceneContext(Document doc, View3D v, ViewShot s)
            {
                _v = v; _s = s; _t.Push(Transform.Identity); _d.Push(doc); _lod = s.Cam.HalfW > 100 ? 4 : s.Cam.HalfW > 30 ? 6 : 8;
                try
                {
                    foreach (ElementId id in v.GetOrderedFilters())
                    {
                        if (!v.GetFilterVisibility(id) || !v.GetIsFilterEnabled(id)) continue;
                        FilterRule r = new FilterRule { A = -1 }; OverrideGraphicSettings o = v.GetFilterOverrides(id); Read(o, ref r.C, ref r.A); if (r.C == null && r.A < 0) continue;
                        Element e = doc.GetElement(id); ParameterFilterElement p = e as ParameterFilterElement; SelectionFilterElement q = e as SelectionFilterElement;
                        if (p != null) { r.Cats = new HashSet<ElementId>(p.GetCategories()); r.F = p.GetElementFilter(); } else if (q != null) r.Ids = new HashSet<ElementId>(q.GetElementIds()); else continue;
                        _f.Add(r);
                    }
                }
                catch (Exception ex) { Err = ex.Message; }
            }
            private static void Read(OverrideGraphicSettings o, ref Color c, ref double a)
            {
                if (o == null) return;
                if (c == null && o.IsSurfaceForegroundPatternVisible && o.SurfaceForegroundPatternColor.IsValid) c = o.SurfaceForegroundPatternColor;
                if (a < 0 && o.Transparency > 0) a = 1 - o.Transparency / 100.0;
            }

            public bool Start() { return true; }
            public void Finish() { }
            public bool IsCanceled() { return S.Full; }
            public RenderNodeAction OnViewBegin(ViewNode n) { n.LevelOfDetail = _lod; return RenderNodeAction.Proceed; }
            public void OnViewEnd(ElementId id) { }

            public RenderNodeAction OnElementBegin(ElementId id)
            {
                _over = null; _overA = -1; _sys = null; _shiny = false;
                try
                {
                    Document d = _d.Peek(); Element e = d.GetElement(id); if (e == null) return RenderNodeAction.Proceed;
                    if (!(e is RevitLinkInstance) && !(e is ImportInstance) && Outside(e.get_BoundingBox(null))) { Skipped++; return RenderNodeAction.Skip; }
                    Elements++; Category c = e.Category; bool host = _d.Count == 1;
                    if (c != null) { try { _shiny = Shiny(c.BuiltInCategory); } catch { } }
                    if (host) Read(_v.GetElementOverrides(id), ref _over, ref _overA);
                    if (c != null) foreach (FilterRule r in _f)
                    {
                        if (_over != null && _overA >= 0) break;
                        bool ok = false; try { ok = r.Ids != null ? host && r.Ids.Contains(id) : r.Cats.Contains(c.Id) && (r.F == null || r.F.PassesFilter(d, id)); } catch { }
                        if (!ok) continue; if (_over == null) _over = r.C; if (_overA < 0) _overA = r.A;
                    }
                    if (c != null && host) try { Read(_v.GetCategoryOverrides(c.Id), ref _over, ref _overA); } catch { }
                    if (_over == null && _shiny) _sys = SystemColor(d, e);
                }
                catch (Exception ex) { if (Err.Length == 0) Err = ex.Message; }
                return RenderNodeAction.Proceed;
            }
            public void OnElementEnd(ElementId id) { }

            private static bool Shiny(BuiltInCategory c)
            {
                switch (c)
                {
                    case BuiltInCategory.OST_DuctCurves: case BuiltInCategory.OST_DuctFitting: case BuiltInCategory.OST_DuctAccessory: case BuiltInCategory.OST_DuctTerminal: case BuiltInCategory.OST_FlexDuctCurves:
                    case BuiltInCategory.OST_PipeCurves: case BuiltInCategory.OST_PipeFitting: case BuiltInCategory.OST_PipeAccessory: case BuiltInCategory.OST_FlexPipeCurves: case BuiltInCategory.OST_CableTray: case BuiltInCategory.OST_CableTrayFitting:
                    case BuiltInCategory.OST_Conduit: case BuiltInCategory.OST_ConduitFitting: case BuiltInCategory.OST_MechanicalEquipment: case BuiltInCategory.OST_Sprinklers: case BuiltInCategory.OST_PlumbingFixtures: return true;
                }
                return false;
            }
            /// <summary>Ống không gán vật liệu: lấy màu của hệ thống (System Type).</summary>
            private readonly Dictionary<string, Color> _sysC = new Dictionary<string, Color>();
            private Color SystemColor(Document d, Element e)
            {
                Parameter p = e.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM); if (p == null || p.AsElementId() == ElementId.InvalidElementId) p = e.get_Parameter(BuiltInParameter.RBS_DUCT_SYSTEM_TYPE_PARAM);
                if (p == null) return null; ElementId id = p.AsElementId(); if (id == null || id == ElementId.InvalidElementId) return null;
                string k = d.Title + "|" + id; Color c; if (_sysC.TryGetValue(k, out c)) return c;
                MEPSystemType t = d.GetElement(id) as MEPSystemType;
                if (t != null) { Material m = d.GetElement(t.MaterialId) as Material; if (m != null && m.Color.IsValid) c = m.Color; else if (t.LineColor != null && t.LineColor.IsValid) c = t.LineColor; }
                _sysC[k] = c; return c;
            }

            /// <summary>Bỏ đối tượng nằm hẳn ngoài khung chụp (chừa rộng để vẫn có bóng đổ) hoặc ngoài hộp cắt.</summary>
            private bool Outside(BoundingBoxXYZ b)
            {
                if (b == null) return false; Transform t = _t.Peek().Multiply(b.Transform); double[] lo = { 1e30, 1e30, 1e30 }, hi = { -1e30, -1e30, -1e30 }; RtCamera m = _s.Cam;
                List<double[]> cl = _s.Clips.Select(x => new double[] { 1e30, 1e30, 1e30, -1e30, -1e30, -1e30 }).ToList();
                for (int i = 0; i < 8; i++)
                {
                    XYZ p = t.OfPoint(new XYZ((i & 1) > 0 ? b.Max.X : b.Min.X, (i & 2) > 0 ? b.Max.Y : b.Min.Y, (i & 4) > 0 ? b.Max.Z : b.Min.Z)); double[] q = { p.X, p.Y, p.Z };
                    for (int j = 0; j < 3; j++) { double w = Dot(q, m.Eye, j == 0 ? m.R : j == 1 ? m.U : m.F); lo[j] = Math.Min(lo[j], w); hi[j] = Math.Max(hi[j], w); }
                    for (int k = 0; k < cl.Count; k++) { RtClip c = _s.Clips[k]; for (int j = 0; j < 3; j++) { double w = Dot(q, c.O, j == 0 ? c.X : j == 1 ? c.Y : c.Z); cl[k][j] = Math.Min(cl[k][j], w); cl[k][j + 3] = Math.Max(cl[k][j + 3], w); } }
                }
                for (int k = 0; k < cl.Count; k++) for (int j = 0; j < 3; j++) if (cl[k][j] > _s.Clips[k].Max[j] || cl[k][j + 3] < _s.Clips[k].Min[j]) return true;
                if (m.Persp) return hi[2] < -30;
                double mx = m.HalfW + Math.Max(m.HalfW * .5, 20), my = m.HalfH + Math.Max(m.HalfW * .5, 20); return lo[0] > mx || hi[0] < -mx || lo[1] > my || hi[1] < -my;
            }
            private static double Dot(double[] p, double[] o, double[] a) { return (p[0] - o[0]) * a[0] + (p[1] - o[1]) * a[1] + (p[2] - o[2]) * a[2]; }

            public RenderNodeAction OnInstanceBegin(InstanceNode n) { _t.Push(_t.Peek().Multiply(n.GetTransform())); return RenderNodeAction.Proceed; }
            public void OnInstanceEnd(InstanceNode n) { _t.Pop(); }
            public RenderNodeAction OnLinkBegin(LinkNode n) { _t.Push(_t.Peek().Multiply(n.GetTransform())); _d.Push(n.GetDocument() ?? _d.Peek()); return RenderNodeAction.Proceed; }
            public void OnLinkEnd(LinkNode n) { _t.Pop(); _d.Pop(); }
            public RenderNodeAction OnFaceBegin(FaceNode n) { return RenderNodeAction.Proceed; }
            public void OnFaceEnd(FaceNode n) { }
            public void OnRPC(RPCNode n) { }
            public void OnLight(LightNode n) { }

            public void OnMaterial(MaterialNode n)
            {
                Color c = _over; double a = _overA;
                if (c == null) c = n.MaterialId == ElementId.InvalidElementId && _sys != null ? _sys : n.Color; if (a < 0) a = 1 - Math.Max(0, Math.Min(1, n.Transparency));
                bool ok = c != null && c.IsValid; _col = RtScene.PackColor(ok ? c.Red : 190, ok ? c.Green : 190, ok ? c.Blue : 190, Math.Max(.12, a), _shiny || a < .7);
            }

            public void OnPolymesh(PolymeshTopology m)
            {
                Transform t = _t.Peek(); IList<XYZ> p = m.GetPoints(); int k = p.Count; double[] q = new double[k * 3]; int[] nn = null;
                for (int i = 0; i < k; i++) { XYZ w = t.OfPoint(p[i]); q[i * 3] = w.X; q[i * 3 + 1] = w.Y; q[i * 3 + 2] = w.Z; }
                if (m.DistributionOfNormals == DistributionOfNormals.AtEachPoint) { IList<XYZ> l = m.GetNormals(); if (l.Count == k) { nn = new int[k]; for (int i = 0; i < k; i++) { XYZ w = t.OfVector(l[i]); nn[i] = RtScene.PackNormal(w.X, w.Y, w.Z); } } }
                foreach (PolymeshFacet f in m.GetFacets())
                {
                    int a = f.V1 * 3, b = f.V2 * 3, c = f.V3 * 3;
                    S.Add(q[a], q[a + 1], q[a + 2], q[b], q[b + 1], q[b + 2], q[c], q[c + 1], q[c + 2], nn == null ? int.MinValue : nn[f.V1], nn == null ? int.MinValue : nn[f.V2], nn == null ? int.MinValue : nn[f.V3], _col);
                }
            }
        }
    }
}
