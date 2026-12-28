using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>Kiểu chữ trong family đầu mặt cắt mà loại Section đang dùng.</summary>
    public class SectionMarkFont { public string Name = "Arial"; public bool Bold, Italic; public int Color; }

    /// <summary>1 mặt cắt nhìn thấy trên mặt bằng. Tọa độ mm, gốc ở góc dưới trái khung Crop. Far = -1: Revit đang để không giới hạn.</summary>
    public class SectionMarkItem
    {
        public string Id, Name = "", Detail = "", Sheet = "", Note = "";
        public double Px, Py, Ux, Uy, Vx, Vy, A0, A1, Far = -1;
        public bool Lock, Split;            // Lock: độ sâu bị View Template khóa; Split: đường cắt gãy khúc, tool giữ nguyên
        public SectionMarkFont Font = new SectionMarkFont(); // chữ của ký hiệu gốc trong Revit
        public SectionMarkStyle Mine;       // đang có ký hiệu riêng do tool vẽ
    }

    /// <summary>Đối tượng vẽ nền: 4 góc trên mặt bằng, cao độ dưới / trên. Kind: du, pi, eq, wa, cl.</summary>
    public class SectionMarkObj { public string Kind; public double[] Q; public double Z0, Z1; }
    public class SectionMarkGrid { public string Name; public double[] L; }

    public class SectionMarkPlan
    {
        public string ViewId, Name = "", Error;
        public double W, H, Level; public int Scale = 100;
        public readonly List<SectionMarkItem> Items = new List<SectionMarkItem>();
        public readonly List<SectionMarkGrid> Grids = new List<SectionMarkGrid>();
        public readonly List<SectionMarkObj> Objs = new List<SectionMarkObj>();
    }

    /// <summary>Cách vẽ người dùng chọn; ghi kèm trên từng ký hiệu để Cập nhật lại.</summary>
    public class SectionMarkStyle
    {
        public double Dia = 10; public double[] E = { 1500, 1500, 1500, 1500 }; // trái, phải, trên, dưới
        public double[] X; // khác null: đường cắt dài bằng vùng nhìn, cộng thêm X[0] ở đầu A, X[1] ở đầu B; null: chạy tới khung Crop theo E
        public string Zone = "to"; public int Color = 0x4F46E5; public bool Label = true, Wide; public string Text = "ten"; // chữ trong vòng: ten, mot, so (SectionMarkCalc.Lines)

        public string Pack()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return string.Join(";", new string[] { Dia.ToString("R", c), E[0].ToString("R", c), E[1].ToString("R", c), E[2].ToString("R", c), E[3].ToString("R", c), Zone, Color.ToString(c), Label ? "1" : "0", Text == "so" ? "1" : Text == "mot" ? "c" : "0", Wide ? "1" : "0" }) + (X == null ? "" : ";" + X[0].ToString("R", c) + ";" + X[1].ToString("R", c));
        }
        public SectionMarkStyle With(double[] x) { SectionMarkStyle s = Unpack(Pack()); s.X = x; return s; }
        public static SectionMarkStyle Unpack(string s)
        {
            string[] p = (s ?? "").Split(';'); if (p.Length < 10) return null; CultureInfo c = CultureInfo.InvariantCulture;
            SectionMarkStyle o = new SectionMarkStyle(); double[] n = new double[5];
            for (int i = 0; i < 5; i++) if (!double.TryParse(p[i], NumberStyles.Float, c, out n[i])) return null;
            int k; if (!int.TryParse(p[6], NumberStyles.Integer, c, out k)) return null;
            o.Dia = n[0]; o.E = new double[] { n[1], n[2], n[3], n[4] }; o.Zone = p[5]; o.Color = k; o.Label = p[7] == "1"; o.Text = p[8] == "1" ? "so" : p[8] == "c" ? "mot" : "ten"; o.Wide = p[9] == "1";
            double x0, x1; if (p.Length >= 12 && double.TryParse(p[10], NumberStyles.Float, c, out x0) && double.TryParse(p[11], NumberStyles.Float, c, out x1)) o.X = new double[] { x0, x1 };
            return o;
        }
    }

    /// <summary>
    /// Thẻ Mặt cắt của Căn Chỉnh Khung Nhìn (mẫu PreviewStudio/HDTool_MatCat.html). Revit chỉ có 1 cỡ ký hiệu theo loại mặt cắt và không giữ được vạch Far Clip
    /// luôn hiện, nên trong mặt bằng được chọn: ẩn ký hiệu gốc rồi vẽ ký hiệu thay thế, tất cả chỉ thuộc view đó.
    /// Phần nét nằm ngoài khung Crop nằm trong family chú thích, vì Detail Line bị khung Crop cắt mất.
    /// </summary>
    public static class SectionMarkService
    {
        private const double F = 304.8;
        private static readonly Guid Sid = new Guid("5e0b7c1d-92f4-4d6b-a3c8-7f1e60b9d2a4");

        private class Tag { public Element El; public string SecUid, MarkUid; public SectionMarkStyle Style; }

        // =============================== DỮ LIỆU GẮN TRÊN KÝ HIỆU THAY THẾ ===============================
        private static Schema GetSchema()
        {
            Schema s = Schema.Lookup(Sid); if (s != null) return s;
            SchemaBuilder b = new SchemaBuilder(Sid);
            b.SetReadAccessLevel(AccessLevel.Public); b.SetWriteAccessLevel(AccessLevel.Public);
            b.SetSchemaName("HDTOOL_SectionMark"); b.AddSimpleField("Data", typeof(string));
            return b.Finish();
        }

        private static List<Tag> ReadTags(Document doc, RView v)
        {
            List<Tag> r = new List<Tag>(); Schema s = Schema.Lookup(Sid); if (s == null) return r;
            foreach (Element e in new FilteredElementCollector(doc).WhereElementIsNotElementType().WherePasses(new ExtensibleStorageFilter(Sid)))
            {
                try
                {
                    string[] p = e.GetEntity(s).Get<string>(s.GetField("Data")).Split('|'); if (p.Length < 4) continue;
                    RView own = doc.GetElement(e.OwnerViewId) as RView, st = doc.GetElement(p[3]) as RView; if (own == null) continue;
                    // View nhân đôi: chữ ghi view cũ nhưng nét nằm ở view mới thì tính là của view mới
                    RView at = st != null && GridHeadService.Primary(st) == GridHeadService.Primary(own) ? st : own;
                    if (at.Id != v.Id) continue;
                    r.Add(new Tag { El = e, SecUid = p[0], MarkUid = p[1], Style = SectionMarkStyle.Unpack(p[2]) });
                }
                catch { }
            }
            return r;
        }

        // =============================== ĐỌC ===============================
        /// <summary>Khung nhìn mà ký hiệu này dẫn tới; null = không phải mặt cắt đứng.</summary>
        private static ViewSection SectionOf(Document doc, Element mark, Dictionary<string, ViewSection> byName)
        {
            ViewSection s = null;
            try { Parameter p = mark.get_Parameter(BuiltInParameter.ID_PARAM); if (p != null && p.StorageType == StorageType.ElementId) s = doc.GetElement(p.AsElementId()) as ViewSection; } catch { }
            if (s == null) byName.TryGetValue(mark.Name ?? "", out s);
            if (s == null || s.IsTemplate || (s.ViewType != ViewType.Section && s.ViewType != ViewType.Detail)) return null;
            return Math.Abs(s.ViewDirection.Z) < 0.02 ? s : null;
        }

        private class Pair { public Element Mark; public ViewSection Sec; }

        /// <summary>Mặt cắt đang hiện trên mặt bằng + mặt cắt tool đã ẩn ký hiệu gốc.</summary>
        private static List<Pair> Marks(Document doc, RView v, List<Tag> tags)
        {
            Dictionary<string, ViewSection> byName = new Dictionary<string, ViewSection>();
            foreach (ViewSection s in new FilteredElementCollector(doc).OfClass(typeof(ViewSection)).Cast<ViewSection>()) if (!s.IsTemplate) byName[s.Name] = s;
            List<Pair> l = new List<Pair>(); HashSet<string> had = new HashSet<string>();
            List<Element> marks = new FilteredElementCollector(doc, v.Id).OfCategory(BuiltInCategory.OST_Viewers).WhereElementIsNotElementType().ToList();
            foreach (Tag t in tags) { Element e = doc.GetElement(t.MarkUid); if (e != null) marks.Add(e); }
            foreach (Element e in marks)
            {
                ViewSection s = SectionOf(doc, e, byName); if (s == null || !had.Add(s.UniqueId)) continue;
                l.Add(new Pair { Mark = e, Sec = s });
            }
            l.Sort(delegate(Pair a, Pair b) { return ExportSheetListService.NativeCompare(a.Sec.Name, b.Sec.Name); });
            return l;
        }

        private class Frame
        {
            public XYZ O, X, Y; public double W, H; // O, W, H: feet
            public double[] Pt(XYZ p) { XYZ d = p - O; return new double[] { d.DotProduct(X) * F, d.DotProduct(Y) * F }; }
            public double[] Dir(XYZ d) { return new double[] { d.DotProduct(X), d.DotProduct(Y) }; }
            public XYZ World(double x, double y) { return O + X * (x / F) + Y * (y / F); }
        }

        private static Frame FrameOf(RView v)
        {
            BoundingBoxXYZ b = v.CropBox; Transform t = b.Transform; Frame f = new Frame();
            f.X = t.BasisX; f.Y = t.BasisY; f.W = b.Max.X - b.Min.X; f.H = b.Max.Y - b.Min.Y;
            XYZ p = t.OfPoint(new XYZ(b.Min.X, b.Min.Y, 0)), n = v.ViewDirection;
            f.O = p - n * (p - v.Origin).DotProduct(n); // về đúng mặt phẳng vẽ của mặt bằng
            return f;
        }

        private static string Str(Element e, BuiltInParameter p) { try { Parameter q = e.get_Parameter(p); string s = q != null ? q.AsString() : null; return s == null || s.Trim('-', ' ').Length == 0 ? "" : s.Trim(); } catch { return ""; } }

        /// <summary>Độ nhìn sâu (mm), -1 = không giới hạn.</summary>
        private static double FarOf(ViewSection s, out bool locked)
        {
            Parameter c = s.get_Parameter(BuiltInParameter.VIEWER_BOUND_FAR_CLIPPING), o = s.get_Parameter(BuiltInParameter.VIEWER_BOUND_OFFSET_FAR);
            bool off = c != null && c.StorageType == StorageType.Integer && c.AsInteger() == 0;
            locked = o == null || (off ? c.IsReadOnly : o.IsReadOnly);
            return off || o == null ? -1 : Math.Round(o.AsDouble() * F, 1);
        }

        private static readonly Dictionary<string, SectionMarkFont> Fonts = new Dictionary<string, SectionMarkFont>();
        /// <summary>Loại Section -> Section Tag -> family đầu mặt cắt -> kiểu chữ to nhất trong family. Phải đọc 1 lần trước Transaction (EditFamily); trong Transaction lấy bản đã nhớ.</summary>
        private static SectionMarkFont HeadFont(Document doc, ViewSection s)
        {
            SectionMarkFont o = new SectionMarkFont(); Document fd = null;
            try
            {
                Func<Element, BuiltInParameter, Element> to = delegate(Element e, BuiltInParameter b) { Parameter q = e != null ? e.get_Parameter(b) : null; return q != null && q.StorageType == StorageType.ElementId ? doc.GetElement(q.AsElementId()) : null; };
                FamilySymbol fs = to(to(doc.GetElement(s.GetTypeId()), BuiltInParameter.SECTION_TAG), BuiltInParameter.SECTION_ATTR_HEAD_TAG) as FamilySymbol;
                if (fs == null || !fs.Family.IsEditable) return o;
                string key = fs.Family.UniqueId + fs.Family.VersionGuid; SectionMarkFont had; if (Fonts.TryGetValue(key, out had)) return had;
                if (doc.IsModifiable) return o;
                Fonts[key] = o; fd = doc.EditFamily(fs.Family); double big = 0; string ghi = "";
                foreach (TextElement t in new FilteredElementCollector(fd).OfClass(typeof(TextElement)).Cast<TextElement>())
                {
                    Element tt = fd.GetElement(t.GetTypeId()); if (tt == null) continue;
                    Func<BuiltInParameter, Parameter> P = delegate(BuiltInParameter b) { return tt.get_Parameter(b); };
                    Parameter z = P(BuiltInParameter.TEXT_SIZE), n = P(BuiltInParameter.TEXT_FONT), d = P(BuiltInParameter.TEXT_STYLE_BOLD), g = P(BuiltInParameter.TEXT_STYLE_ITALIC), m = P(BuiltInParameter.LINE_COLOR);
                    ghi += " [" + t.Text.Trim() + ": " + tt.Name + "]"; if (z == null || z.AsDouble() <= big) continue;
                    big = z.AsDouble(); if (n != null && !string.IsNullOrEmpty(n.AsString())) o.Name = n.AsString();
                    o.Bold = d != null && d.AsInteger() == 1; o.Italic = g != null && g.AsInteger() == 1; o.Color = m != null ? m.AsInteger() : 0;
                }
                HDToolWeb.Log("Chữ đầu mặt cắt " + fs.FamilyName + ": " + o.Name + (o.Bold ? " đậm" : "") + (o.Italic ? " nghiêng" : "") + " màu " + o.Color + ghi);
            }
            catch (Exception ex) { HDToolWeb.Log("Đọc chữ đầu mặt cắt lỗi: " + ex.Message); }
            finally { try { if (fd != null) fd.Close(false); } catch (Exception ex) { HDToolWeb.Log("Đóng family đầu mặt cắt lỗi: " + ex.Message); } }
            return o;
        }

        private static SectionMarkItem Item(ViewSection s, Frame f)
        {
            SectionMarkItem i = new SectionMarkItem(); BoundingBoxXYZ b = s.CropBox; bool lk;
            i.Id = s.Id.ToString(); i.Name = s.Name; i.Detail = Str(s, BuiltInParameter.VIEWPORT_DETAIL_NUMBER); if (i.Detail.Length == 0) i.Detail = Str(s, BuiltInParameter.VIEWER_DETAIL_NUMBER);
            i.Sheet = Str(s, BuiltInParameter.VIEWPORT_SHEET_NUMBER); if (i.Sheet.Length == 0) i.Sheet = Str(s, BuiltInParameter.VIEWER_SHEET_NUMBER);
            double[] p = f.Pt(s.Origin), u = f.Dir(s.RightDirection), v = f.Dir(s.ViewDirection.Negate());
            i.Px = p[0]; i.Py = p[1]; i.Ux = u[0]; i.Uy = u[1]; i.Vx = v[0]; i.Vy = v[1];
            double a = (b.Transform.OfPoint(b.Min) - s.Origin).DotProduct(s.RightDirection) * F, c = (b.Transform.OfPoint(b.Max) - s.Origin).DotProduct(s.RightDirection) * F;
            i.A0 = Math.Min(a, c); i.A1 = Math.Max(a, c);
            i.Far = FarOf(s, out lk); i.Lock = lk; i.Font = HeadFont(s.Document, s);
            try { i.Split = s.IsSplitSection(); } catch { }
            if (i.Split) i.Note = "Đường cắt gãy khúc, giữ nguyên";
            return i;
        }

        public static SectionMarkPlan Read(Document doc, RView v)
        {
            SectionMarkPlan r = new SectionMarkPlan(); r.ViewId = v.Id.ToString(); r.Name = v.Name; r.Scale = v.Scale;
            if (!v.CropBoxActive) { r.Error = "Mặt bằng chưa bật khung Crop. Sang thẻ Khung Crop căn trước rồi quay lại."; return r; }
            Frame f = FrameOf(v); r.W = f.W * F; r.H = f.H * F;
            try { r.Level = v.GenLevel != null ? v.GenLevel.ProjectElevation * F : 0; } catch { }
            List<Tag> tags = ReadTags(doc, v); Dictionary<string, SectionMarkStyle> mine = new Dictionary<string, SectionMarkStyle>();
            foreach (Tag t in tags) if (t.Style != null) mine[t.SecUid] = t.Style;
            foreach (Pair p in Marks(doc, v, tags))
            {
                try { SectionMarkItem i = Item(p.Sec, f); SectionMarkStyle st; if (mine.TryGetValue(p.Sec.UniqueId, out st)) i.Mine = st; r.Items.Add(i); }
                catch (Exception ex) { HDToolWeb.Log("Đọc mặt cắt " + p.Sec.Name + " lỗi: " + ex.Message); }
            }
            foreach (Grid g in new FilteredElementCollector(doc, v.Id).OfClass(typeof(Grid)).Cast<Grid>())
            {
                Line l = g.Curve as Line; if (l == null || !l.IsBound) continue;
                double[] a = f.Pt(l.GetEndPoint(0)), b = f.Pt(l.GetEndPoint(1)); r.Grids.Add(new SectionMarkGrid { Name = g.Name, L = new double[] { a[0], a[1], b[0], b[1] } });
            }
            if (r.Items.Count == 0) return r;
            Stopwatch k = Stopwatch.StartNew();
            try { Objects(new FilteredElementCollector(doc, v.Id), Transform.Identity, f, r, k, 1200, true); } catch (Exception ex) { HDToolWeb.Log("Đọc đối tượng nền lỗi: " + ex.Message); }
            try { LinkObjects(doc, v, f, r, k); } catch (Exception ex) { HDToolWeb.Log("Đọc file link lỗi: " + ex.Message); }
            return r;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LinkObjects(Document doc, RView v, Frame f, SectionMarkPlan r, Stopwatch k)
        {
            foreach (RevitLinkInstance li in new FilteredElementCollector(doc, v.Id).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>().ToList())
            {
                if (k.ElapsedMilliseconds > 1500) return;
                if (li.GetLinkDocument() == null) continue;
                Objects(new FilteredElementCollector(doc, v.Id, li.Id), li.GetTotalTransform(), f, r, k, 2200, false);
            }
        }

        /// <summary>Vật vẽ nền cho hình xem trước, tối đa 1500 cái và dừng khi quá giờ.</summary>
        private static void Objects(FilteredElementCollector col, Transform t, Frame f, SectionMarkPlan r, Stopwatch k, int ms, bool mep)
        {
            Dictionary<BuiltInCategory, string> kind = new Dictionary<BuiltInCategory, string>();
            kind[BuiltInCategory.OST_Walls] = "wa"; kind[BuiltInCategory.OST_Columns] = "cl"; kind[BuiltInCategory.OST_StructuralColumns] = "cl";
            if (mep)
            {
                kind[BuiltInCategory.OST_DuctCurves] = "du"; kind[BuiltInCategory.OST_CableTray] = "du"; kind[BuiltInCategory.OST_PipeCurves] = "pi"; kind[BuiltInCategory.OST_Conduit] = "pi";
                kind[BuiltInCategory.OST_MechanicalEquipment] = "eq"; kind[BuiltInCategory.OST_DuctTerminal] = "eq"; kind[BuiltInCategory.OST_ElectricalEquipment] = "eq"; kind[BuiltInCategory.OST_PlumbingFixtures] = "eq";
            }
            Dictionary<ElementId, string> byId = new Dictionary<ElementId, string>();
            foreach (KeyValuePair<BuiltInCategory, string> x in kind) byId[new ElementId(x.Key)] = x.Value;
            foreach (Element e in col.WherePasses(new ElementMulticategoryFilter(kind.Keys.ToList())).WhereElementIsNotElementType())
            {
                if (r.Objs.Count >= 1500 || k.ElapsedMilliseconds > ms) return;
                try
                {
                    BoundingBoxXYZ b = e.get_BoundingBox(null); string s; if (b == null || e.Category == null || !byId.TryGetValue(e.Category.Id, out s)) continue;
                    double[] q = null; double w = 0; LocationCurve lc = e.Location as LocationCurve; Line l = lc != null ? lc.Curve as Line : null;
                    if (l != null && l.IsBound)
                    {
                        MEPCurve m = e as MEPCurve; Wall wl = e as Wall;
                        if (wl != null) w = wl.Width; else if (m != null) { try { w = m.Diameter; } catch { try { w = m.Width; } catch { } } }
                        double[] a = f.Pt(t.OfPoint(l.GetEndPoint(0))), c = f.Pt(t.OfPoint(l.GetEndPoint(1))); double dx = c[0] - a[0], dy = c[1] - a[1], n = Math.Sqrt(dx * dx + dy * dy);
                        if (w > 0 && n > 1) { dx *= w * F / 2 / n; dy *= w * F / 2 / n; q = new double[] { a[0] - dy, a[1] + dx, c[0] - dy, c[1] + dx, c[0] + dy, c[1] - dx, a[0] + dy, a[1] - dx }; }
                    }
                    if (q == null)
                    {
                        q = new double[8]; XYZ[] c = { b.Min, new XYZ(b.Max.X, b.Min.Y, b.Min.Z), new XYZ(b.Max.X, b.Max.Y, b.Min.Z), new XYZ(b.Min.X, b.Max.Y, b.Min.Z) };
                        for (int i = 0; i < 4; i++) { double[] a = f.Pt(t.OfPoint(b.Transform.OfPoint(c[i]))); q[i * 2] = a[0]; q[i * 2 + 1] = a[1]; }
                    }
                    double x0 = Math.Min(Math.Min(q[0], q[2]), Math.Min(q[4], q[6])), x1 = Math.Max(Math.Max(q[0], q[2]), Math.Max(q[4], q[6])), y0 = Math.Min(Math.Min(q[1], q[3]), Math.Min(q[5], q[7])), y1 = Math.Max(Math.Max(q[1], q[3]), Math.Max(q[5], q[7]));
                    if (x1 < 0 || x0 > r.W || y1 < 0 || y0 > r.H) continue;
                    r.Objs.Add(new SectionMarkObj { Kind = s, Q = q, Z0 = t.OfPoint(b.Min).Z * F, Z1 = t.OfPoint(b.Max).Z * F });
                }
                catch { }
            }
        }

        // =============================== FAMILY KÝ HIỆU ===============================
        private static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', '_'); }
        private static string RingName(double d) { return "HD_MatCat_Tron_D" + N(d); }
        private static string PlainName(double d) { return "HD_MatCat_Vong_D" + N(d); }
        private static string ArrowName(double d) { return "HD_MatCat_MuiTen_D" + N(d); }
        private static string StubName(double l) { return "HD_MatCat_Net_" + N(l); }
        private const double Tip = 1.4336; // cạnh tam giác = 1.4336 x bán kính: hai cạnh xiên sát ngoài vòng tròn

        private delegate void DrawFam(Document fd, RView v, GraphicsStyle nhe, GraphicsStyle dam);

        private static string MakeFamily(Autodesk.Revit.ApplicationServices.Application app, string name, DrawFam draw)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HDTOOL", "Families", app.VersionNumber + "_matcat_v1");
            string path = Path.Combine(dir, name + ".rfa"); if (File.Exists(path)) return path;
            string rft = GridHeadService.FindTemplate(app); if (rft == null) throw new InvalidOperationException("Không thấy mẫu Generic Annotation.rft của Revit " + app.VersionNumber + ". Hãy cài thêm Family Templates.");
            Directory.CreateDirectory(dir);
            Document fd = app.NewFamilyDocument(rft); if (fd == null) throw new InvalidOperationException("Không mở được mẫu " + rft);
            try
            {
                using (Transaction t = new Transaction(fd, "HDTOOL ký hiệu mặt cắt"))
                {
                    t.Start();
                    List<ElementId> txt = new FilteredElementCollector(fd).OfClass(typeof(TextNote)).ToElementIds().ToList(); if (txt.Count > 0) fd.Delete(txt); // dòng hướng dẫn có sẵn trong mẫu
                    GraphicsStyle nhe = SubStyle(fd, "HD_MatCat_Manh", 2), dam = SubStyle(fd, "HD_MatCat_Dam", 3); Exception last = null; bool ok = false;
                    foreach (RView v in new FilteredElementCollector(fd).OfClass(typeof(RView)).Cast<RView>().Where(x => !x.IsTemplate).ToList())
                    {
                        using (SubTransaction st = new SubTransaction(fd))
                        {
                            st.Start();
                            try { draw(fd, v, nhe, dam); st.Commit(); ok = true; }
                            catch (Exception ex) { last = ex; st.RollBack(); }
                        }
                        if (ok) break;
                    }
                    if (!ok) throw new InvalidOperationException("Không vẽ được family " + name + ": " + (last != null ? last.Message : "mẫu không có view"));
                    if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Revit không lưu được family " + name);
                }
                fd.SaveAs(path, new SaveAsOptions { OverwriteExistingFile = true });
            }
            finally { try { fd.Close(false); } catch { } }
            return path;
        }

        private static GraphicsStyle SubStyle(Document fd, string name, int w)
        {
            try
            {
                Category p = fd.Settings.Categories.get_Item(BuiltInCategory.OST_GenericAnnotation), c = fd.Settings.Categories.NewSubcategory(p, name); fd.Regenerate();
                c.SetLineWeight(w, GraphicsStyleType.Projection); c.LineColor = new Color(0, 0, 0); return c.GetGraphicsStyle(GraphicsStyleType.Projection);
            }
            catch { return null; }
        }

        private static void Curve2(Document fd, RView v, Curve c, GraphicsStyle s) { DetailCurve d = fd.FamilyCreate.NewDetailCurve(v, c); if (s != null) try { d.LineStyle = s; } catch { } }

        /// <summary>vach: có vạch ngang chia đôi vòng tròn.</summary>
        private static string RingFile(Autodesk.Revit.ApplicationServices.Application app, double dia, bool vach)
        {
            return MakeFamily(app, vach ? RingName(dia) : PlainName(dia), delegate(Document fd, RView v, GraphicsStyle nhe, GraphicsStyle dam)
            {
                double r = dia / 2 / F;
                Curve2(fd, v, Arc.Create(XYZ.Zero, r, 0, Math.PI, XYZ.BasisX, XYZ.BasisY), nhe); Curve2(fd, v, Arc.Create(XYZ.Zero, r, Math.PI, 2 * Math.PI, XYZ.BasisX, XYZ.BasisY), nhe);
                if (vach) Curve2(fd, v, Line.CreateBound(new XYZ(-r, 0, 0), new XYZ(r, 0, 0)), nhe);
            });
        }

        /// <summary>Tam giác đen quay mũi về +Y, khoét nửa vòng tròn ở giữa.</summary>
        private static string ArrowFile(Autodesk.Revit.ApplicationServices.Application app, double dia)
        {
            return MakeFamily(app, ArrowName(dia), delegate(Document fd, RView v, GraphicsStyle nhe, GraphicsStyle dam)
            {
                double r = dia / 2 / F, a = r * Tip; XYZ p = new XYZ(a, 0, 0), q = new XYZ(0, a, 0), s = new XYZ(-a, 0, 0), m = new XYZ(-r, 0, 0), n = new XYZ(r, 0, 0);
                List<Curve> l = new List<Curve>(); l.Add(Line.CreateBound(p, q)); l.Add(Line.CreateBound(q, s)); l.Add(Line.CreateBound(s, m)); l.Add(Arc.Create(m, n, new XYZ(0, r, 0))); l.Add(Line.CreateBound(n, p));
                try
                {
                FilledRegionType ft = (FilledRegionType)new FilteredElementCollector(fd).OfClass(typeof(FilledRegionType)).Cast<FilledRegionType>().First().Duplicate("HD_MatCat_Dac");
                FillPatternElement solid = new FilteredElementCollector(fd).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>().First(x => x.GetFillPattern().IsSolidFill);
                ft.IsMasking = true; ft.ForegroundPatternId = solid.Id; ft.ForegroundPatternColor = new Color(0, 0, 0); // trong family, nền đặc bắt buộc IsMasking
                FilledRegion.Create(fd, ft.Id, v.Id, new List<CurveLoop> { CurveLoop.Create(l) });
                }
                catch (Exception ex)
                {   // mẫu không có kiểu tô đặc: vẽ viền rồi phủ kín bằng nét sát nhau
                    HDToolWeb.Log("Tam giác mặt cắt phủ bằng nét: " + ex.Message);
                    foreach (Curve c in l) Curve2(fd, v, c, nhe);
                    for (double y = 0.2 / F; y < a; y += 0.2 / F)
                    {
                        double x0 = y < r ? Math.Sqrt(r * r - y * y) : 0, x1 = a - y; if (x1 - x0 < 0.8 / F) continue;
                        Curve2(fd, v, Line.CreateBound(new XYZ(x0, y, 0), new XYZ(x1, y, 0)), dam); Curve2(fd, v, Line.CreateBound(new XYZ(-x1, y, 0), new XYZ(-x0, y, 0)), dam);
                    }
                }
            });
        }

        /// <summary>Đoạn nét cắt nhô khỏi khung Crop, dài len mm giấy in, chạy từ gốc về +X.</summary>
        private static string StubFile(Autodesk.Revit.ApplicationServices.Application app, double len)
        {
            return MakeFamily(app, StubName(len), delegate(Document fd, RView v, GraphicsStyle nhe, GraphicsStyle dam) { Curve2(fd, v, Line.CreateBound(XYZ.Zero, new XYZ(len / F, 0, 0)), dam); });
        }

        private static FamilySymbol FindSymbol(Document doc, string n)
        {
            return new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_GenericAnnotation).Cast<FamilySymbol>().FirstOrDefault(s => s.FamilyName == n);
        }

        // =============================== KIỂU NÉT, KIỂU TÔ ===============================
        private static int Bgr(int rgb) { return ((rgb >> 16) & 255) | (rgb & 0xFF00) | ((rgb & 255) << 16); }
        private static Color Col(int rgb, double nhat) { Func<int, byte> k = delegate(int s) { double c = (rgb >> s) & 255; return (byte)Math.Round(c + (255 - c) * nhat); }; return new Color(k(16), k(8), k(0)); }

        private static GraphicsStyle LineStyle(Document doc, string name, int rgb, int w, double[] dash)
        {
            Category p = doc.Settings.Categories.get_Item(BuiltInCategory.OST_Lines), c = null;
            foreach (Category x in p.SubCategories) if (x.Name == name) c = x;
            if (c == null)
            {
                c = doc.Settings.Categories.NewSubcategory(p, name); doc.Regenerate(); c.LineColor = Col(rgb, 0); c.SetLineWeight(w, GraphicsStyleType.Projection);
                string pn = "HD_MatCat_" + string.Join("_", dash.Select(d => N(d)).ToArray());
                LinePatternElement e = new FilteredElementCollector(doc).OfClass(typeof(LinePatternElement)).Cast<LinePatternElement>().FirstOrDefault(x => x.Name == pn);
                if (e == null)
                {
                    LinePattern lp = new LinePattern(pn); List<LinePatternSegment> l = new List<LinePatternSegment>();
                    for (int i = 0; i < dash.Length; i++) l.Add(new LinePatternSegment(i % 2 == 0 ? LinePatternSegmentType.Dash : LinePatternSegmentType.Space, dash[i] / F));
                    lp.SetSegments(l); e = LinePatternElement.Create(doc, lp);
                }
                c.SetLinePatternId(e.Id, GraphicsStyleType.Projection);
            }
            return c.GetGraphicsStyle(GraphicsStyleType.Projection);
        }

        /// <summary>Tô bằng nét gạch nền trong: Filled Region tô đặc sẽ che mất ống và tường phía dưới.</summary>
        private static ElementId RegionType(Document doc, string zone, int rgb)
        {
            string name = "HD_MatCat_" + (zone == "to" ? "ToNhat" : "GachCheo") + "_" + rgb.ToString("X6");
            List<FilledRegionType> all = new FilteredElementCollector(doc).OfClass(typeof(FilledRegionType)).Cast<FilledRegionType>().ToList();
            FilledRegionType t = all.FirstOrDefault(x => x.Name == name); if (t != null) return t.Id;
            if (all.Count == 0) throw new InvalidOperationException("Dự án không có kiểu Filled Region nào");
            double step = zone == "to" ? 0.7 : 2.5; string pn = "HD_MatCat_45_" + N(step);
            FillPatternElement p = new FilteredElementCollector(doc).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>().FirstOrDefault(x => x.Name == pn);
            if (p == null) p = FillPatternElement.Create(doc, new FillPattern(pn, FillPatternTarget.Drafting, FillPatternHostOrientation.ToView, Math.PI / 4, step / F));
            t = (FilledRegionType)all[0].Duplicate(name);
            t.ForegroundPatternId = p.Id; t.ForegroundPatternColor = Col(rgb, zone == "to" ? 0.6 : 0.25); t.BackgroundPatternId = ElementId.InvalidElementId; t.IsMasking = false; t.LineWeight = 1;
            return t.Id;
        }

        // =============================== VẼ ===============================
        private class Pen
        {
            public Document Doc; public RView V, At; public Frame Fr; public string Data; public List<ElementId> Made = new List<ElementId>();
            private double _z; private bool _zOk;

            public void Keep(Element e) { Schema s = GetSchema(); Entity en = new Entity(s); en.Set<string>(s.GetField("Data"), Data); e.SetEntity(en); Made.Add(e.Id); }

            private XYZ P(double x, double y, double z) { XYZ p = Fr.World(x, y); return new XYZ(p.X, p.Y, z); }

            /// <summary>Detail Line phải nằm đúng mặt phẳng vẽ của mặt bằng: thử cao độ của view, rồi của level.</summary>
            public void Seg(double[] s, GraphicsStyle st)
            {
                if (s == null) return; double dx = s[2] - s[0], dy = s[3] - s[1]; if (Math.Sqrt(dx * dx + dy * dy) < 2) return; // Revit không vẽ nét quá ngắn
                List<double> zs = new List<double>(); if (_zOk) zs.Add(_z); else { zs.Add(Fr.O.Z); if (V.GenLevel != null) { zs.Add(V.GenLevel.ProjectElevation); zs.Add(V.GenLevel.Elevation); } zs.Add(0); }
                for (int i = 0; i < zs.Count; i++)
                    try { DetailCurve c = Doc.Create.NewDetailCurve(At, Line.CreateBound(P(s[0], s[1], zs[i]), P(s[2], s[3], zs[i]))); c.LineStyle = st; _z = zs[i]; _zOk = true; Keep(c); return; }
                    catch { if (i == zs.Count - 1) throw; }
            }

            public void Region(List<double[]> z, ElementId type)
            {
                if (z == null || z.Count < 3) return; List<Curve> l = new List<Curve>();
                for (int i = 0; i < z.Count; i++) { double[] a = z[i], b = z[(i + 1) % z.Count]; l.Add(Line.CreateBound(P(a[0], a[1], Fr.O.Z), P(b[0], b[1], Fr.O.Z))); }
                FilledRegion r = FilledRegion.Create(Doc, type, At.Id, new List<CurveLoop> { CurveLoop.Create(l) });
                try { GraphicsStyle inv = new FilteredElementCollector(Doc).OfClass(typeof(GraphicsStyle)).Cast<GraphicsStyle>().FirstOrDefault(x => x.GraphicsStyleCategory != null && x.GraphicsStyleCategory.Id == new ElementId(BuiltInCategory.OST_InvisibleLines)); if (inv != null) r.SetLineStyleId(inv.Id); } catch { }
                Keep(r);
            }

            /// <summary>Đặt family tại điểm, trục +X của family quay theo (dx, dy) trong khung nhìn.</summary>
            public void Sym(FamilySymbol s, double[] p, double dx, double dy)
            {
                XYZ c = Fr.World(p[0], p[1]), d = Fr.X * dx + Fr.Y * dy; FamilyInstance f = Doc.Create.NewFamilyInstance(c, s, At);
                double a = V.RightDirection.AngleOnPlaneTo(d, V.ViewDirection); if (a > 1e-4 && a < 2 * Math.PI - 1e-4) ElementTransformUtils.RotateElement(Doc, f.Id, Line.CreateUnbound(c, V.ViewDirection), a);
                Keep(f);
            }

            public void Text(string s, double[] p, ElementId type)
            {
                XYZ c = Fr.World(p[0], p[1]); TextNoteOptions o = new TextNoteOptions(type); o.HorizontalAlignment = HorizontalTextAlignment.Center; o.VerticalAlignment = VerticalTextAlignment.Middle;
                TextNote n = TextNote.Create(Doc, At.Id, c, s, o); double a = n.BaseDirection.AngleOnPlaneTo(V.RightDirection, V.ViewDirection);
                if (a > 1e-4 && a < 2 * Math.PI - 1e-4) ElementTransformUtils.RotateElement(Doc, n.Id, Line.CreateUnbound(c, V.ViewDirection), a);
                Keep(n);
            }
        }

        private static string Num(double mm) { return mm.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ','); }
        /// <summary>Chiều dài đoạn nhô trên giấy. Revit không vẽ được nét dưới 0,78 mm nên ngắn nhất là 0,8 (phần dư nằm chồng vào trong khung).</summary>
        public static double StubLen(double mm, int scale) { double l = Math.Round(mm / scale, 1); return l < 0.1 ? 0 : Math.Max(0.8, l); }

        private static SectionMarkLayout Layout(Frame f, SectionMarkItem i, SectionMarkStyle s, int scale)
        {
            return SectionMarkCalc.Make(f.W * F, f.H * F, i.Px, i.Py, i.Ux, i.Uy, i.Vx, i.Vy, i.A0, i.A1, s.Zone == "tat" ? 0 : i.Far, s.E, s.Dia / 2 * scale, s.Wide, s.X);
        }

        private static void Draw(Document doc, Pen pen, SectionMarkItem i, SectionMarkLayout o, SectionMarkStyle s, Dictionary<string, ElementId> types)
        {
            int sc = pen.V.Scale; double w = pen.Fr.W * F, h = pen.Fr.H * F, d = s.Dia; string hex = s.Color.ToString("X6");
            if (o.Zone != null && (s.Zone == "to" || s.Zone == "gach")) pen.Region(o.Zone, RegionType(doc, s.Zone, s.Color));
            if (o.Far != null) pen.Seg(o.Far, LineStyle(doc, "HD_MatCat_XaNhat_" + hex, s.Color, 4, new double[] { 3, 1.5 }));
            GraphicsStyle side = o.Side0 != null || o.Side1 != null ? LineStyle(doc, "HD_MatCat_CanhNhin_" + hex, s.Color, 1, new double[] { 1.5, 1 }) : null;
            pen.Seg(o.Side0, side); pen.Seg(o.Side1, side);
            pen.Seg(o.Inner, LineStyle(doc, "HD_MatCat_NetCat", 0, 3, new double[] { 6, 1.5, 1, 1.5 }));
            FamilySymbol ring = Sym(doc, s.Text != "mot" ? RingName(d) : PlainName(d)), arrow = Sym(doc, ArrowName(d));
            SectionMarkFont hf = i.Font; List<SectionMarkText> chu = SectionMarkCalc.Lines(s.Text, i.Name, i.Detail, i.Sheet, d, hf.Name, hf.Bold);
            foreach (bool a in new bool[] { true, false })
            {
                double[] c = a ? o.CA : o.CB; double k = a ? 1 : -1, stub = StubLen(a ? o.StubA : o.StubB, sc);
                if (stub > 0) pen.Sym(Sym(doc, StubName(stub)), a ? o.A : o.B, i.Ux * k, i.Uy * k);
                pen.Sym(arrow, c, i.Vy, -i.Vx); // mũi family ở +Y nên trục X của nó là chiều nhìn quay -90 độ
                pen.Sym(ring, c, 1, 0);
                foreach (SectionMarkText t in chu) pen.Text(t.Text, new double[] { c[0], c[1] + t.Y * d * sc }, GridHeadService.TextType(doc, t.Cap, t.K, hf.Name, types, "HD_MatCat_", hf.Color, false, hf.Bold, hf.Italic));
            }
            if (s.Label && o.Zone != null)
            {
                string t = "Nhìn sâu " + Num(i.Far); double tw = GridHeadCalc.TextWidth(t, 2, hf.Name) + 1;
                pen.Text(t, SectionMarkCalc.Label(w, h, i.Px, i.Py, i.Ux, i.Uy, i.Vx, i.Vy, o, i.Far, tw * sc, 3.0 * sc, 1.5 * sc), GridHeadService.TextType(doc, 2, 1, hf.Name, types, "HD_MatCat_NhinSau_" + hex + "_", Bgr(s.Color), true));
            }
        }

        private static FamilySymbol Sym(Document doc, string n)
        {
            FamilySymbol s = FindSymbol(doc, n); if (s == null) throw new InvalidOperationException("Không nạp được family " + n);
            if (!s.IsActive) { s.Activate(); doc.Regenerate(); }
            return s;
        }

        private static void Back(Document doc, RView v, string markUid) { Element m = doc.GetElement(markUid); if (m != null && m.IsHidden(v)) v.UnhideElements(new List<ElementId> { m.Id }); }

        private static void SetFar(Document doc, ViewSection s, double mm)
        {
            Parameter c = s.get_Parameter(BuiltInParameter.VIEWER_BOUND_FAR_CLIPPING), o = s.get_Parameter(BuiltInParameter.VIEWER_BOUND_OFFSET_FAR);
            if (c != null && c.StorageType == StorageType.Integer && c.AsInteger() == 0) { if (c.IsReadOnly) throw new InvalidOperationException("độ nhìn sâu bị View Template khóa"); c.Set(1); doc.Regenerate(); }
            if (o == null || o.IsReadOnly) throw new InvalidOperationException("độ nhìn sâu bị View Template khóa");
            o.Set(mm / F);
        }

        private static void Widen(ViewSection s, Frame f, SectionMarkLayout o)
        {
            BoundingBoxXYZ b = s.CropBox; Transform inv = b.Transform.Inverse; double a = inv.OfPoint(f.World(o.A[0], o.A[1])).X, c = inv.OfPoint(f.World(o.B[0], o.B[1])).X;
            b.Min = new XYZ(Math.Min(a, c), b.Min.Y, b.Min.Z); b.Max = new XYZ(Math.Max(a, c), b.Max.Y, b.Max.Z); s.CropBox = b;
        }

        /// <summary>
        /// mode: "go" vẽ cho các mặt cắt chọn; "upd" vẽ lại mọi ký hiệu tool đang có theo đúng cách đã chọn; "org" trả ký hiệu gốc (ids rỗng = tất cả).
        /// ext: phần kéo dài thêm hai đầu theo Id mặt cắt, khi đường cắt dài bằng vùng nhìn. far: độ nhìn sâu mới theo Id mặt cắt. Mỗi mặt cắt 1 SubTransaction, cả lệnh là 1 bước Undo.
        /// </summary>
        public static string Run(Document doc, RView v, string mode, ICollection<string> ids, SectionMarkStyle style, Dictionary<string, double> far, Dictionary<string, double[]> ext, out bool ok)
        {
            List<string> log = new List<string>(); log.Add("Revit " + doc.Application.VersionNumber + " | " + v.Name + " | " + mode + " | " + (style != null ? style.Pack() : "")); int done = 0; List<string> bad = new List<string>();
            try
            {
                if (mode != "org")
                {
                    if (!v.CropBoxActive) throw new InvalidOperationException("Mặt bằng chưa bật khung Crop. Sang thẻ Khung Crop căn trước.");
                    foreach (BuiltInCategory c in new BuiltInCategory[] { BuiltInCategory.OST_GenericAnnotation, BuiltInCategory.OST_TextNotes, BuiltInCategory.OST_Lines, BuiltInCategory.OST_DetailComponents })
                        if (GridHeadService.Hidden(v, c)) throw new InvalidOperationException("Mặt bằng đang tắt Generic Annotations, Text Notes, Lines hoặc Detail Items (phím VV). Bật lên rồi làm lại.");
                }
                List<Tag> tags = ReadTags(doc, v); List<Pair> marks = Marks(doc, v, tags); RView at = doc.GetElement(GridHeadService.Primary(v)) as RView ?? v;
                Dictionary<string, SectionMarkStyle> mine = new Dictionary<string, SectionMarkStyle>(); foreach (Tag t in tags) mine[t.SecUid] = t.Style;
                HashSet<string> want = new HashSet<string>(ids);
                List<Pair> job = marks.Where(p => mode == "go" ? want.Contains(p.Sec.Id.ToString()) : mine.ContainsKey(p.Sec.UniqueId) && (mode == "upd" || want.Count == 0 || want.Contains(p.Sec.Id.ToString()))).ToList();
                if (job.Count == 0 && (mode == "go" || tags.Count == 0)) { ok = false; return mode == "go" ? "Các mặt cắt này không còn trên mặt bằng. Bấm Làm mới." : "Mặt bằng này chưa có ký hiệu nào do tool vẽ"; }

                Func<Pair, SectionMarkStyle> cach = delegate(Pair p)
                {
                    if (mode == "upd") return mine[p.Sec.UniqueId]; double[] x;
                    return style == null || style.X == null ? style : style.With(ext != null && ext.TryGetValue(p.Sec.Id.ToString(), out x) ? x : new double[2]);
                };
                Dictionary<string, string> files = new Dictionary<string, string>();
                Action<string, Func<string>> need = delegate(string n, Func<string> make) { if (!files.ContainsKey(n) && FindSymbol(doc, n) == null) files[n] = make(); };
                if (mode != "org")
                    foreach (Pair p in job)
                    {
                        SectionMarkStyle s = cach(p); if (s == null) continue;
                        bool vach = s.Text != "mot"; need(vach ? RingName(s.Dia) : PlainName(s.Dia), delegate { return RingFile(doc.Application, s.Dia, vach); }); need(ArrowName(s.Dia), delegate { return ArrowFile(doc.Application, s.Dia); });
                        SectionMarkLayout o = Layout(FrameOf(v), Item(p.Sec, FrameOf(v)), s, v.Scale); if (o.Error != null) continue;
                        foreach (double m in new double[] { StubLen(o.StubA, v.Scale), StubLen(o.StubB, v.Scale) }) { double len = m; if (len > 0) need(StubName(len), delegate { return StubFile(doc.Application, len); }); }
                    }

                using (Transaction tr = new Transaction(doc, "HDTOOL: Căn mặt cắt trên mặt bằng"))
                {
                    tr.Start(); GridHeadService.Quiet q = new GridHeadService.Quiet(); FailureHandlingOptions fo = tr.GetFailureHandlingOptions(); fo.SetFailuresPreprocessor(q); fo.SetClearAfterRollback(true); tr.SetFailureHandlingOptions(fo);
                    foreach (string p in files.Values) { Family fam; doc.LoadFamily(p, new GridHeadService.Opts(), out fam); }
                    Dictionary<string, ElementId> types = new Dictionary<string, ElementId>(); List<ElementId> made = new List<ElementId>();
                    foreach (Pair p in job)
                    {
                        Dictionary<string, ElementId> tmp = new Dictionary<string, ElementId>(types);
                        using (SubTransaction st = new SubTransaction(doc))
                        {
                            st.Start();
                            try
                            {
                                List<ElementId> del = tags.Where(t => t.SecUid == p.Sec.UniqueId).Select(t => t.El.Id).ToList();
                                if (mode == "org") { doc.Delete(del); Back(doc, v, p.Mark.UniqueId); }
                                else
                                {
                                    SectionMarkStyle s = cach(p); double mm; if (s == null) throw new InvalidOperationException("không đọc được cách vẽ cũ");
                                    if (p.Sec.IsSplitSection()) throw new InvalidOperationException("đường cắt gãy khúc, giữ nguyên ký hiệu gốc");
                                    if (mode == "go" && far != null && far.TryGetValue(p.Sec.Id.ToString(), out mm)) { SetFar(doc, p.Sec, mm); doc.Regenerate(); }
                                    Frame f = FrameOf(v); SectionMarkItem i = Item(p.Sec, f); SectionMarkLayout o = Layout(f, i, s, v.Scale); if (o.Error != null) throw new InvalidOperationException(o.Error.Substring(0, 1).ToLower() + o.Error.Substring(1));
                                    SectionMarkStyle luu = s; if (s.Wide) { Widen(p.Sec, f, o); if (s.X != null) luu = s.With(new double[2]); } // view đã rộng bằng đường cắt: lần sau không cộng thêm nữa
                                    if (del.Count > 0) doc.Delete(del);
                                    Pen pen = new Pen { Doc = doc, V = v, At = at, Fr = f, Data = p.Sec.UniqueId + "|" + p.Mark.UniqueId + "|" + luu.Pack() + "|" + v.UniqueId };
                                    Draw(doc, pen, i, o, s, tmp);
                                    if (!p.Mark.IsHidden(v)) { if (!p.Mark.CanBeHidden(v)) throw new InvalidOperationException("Revit không cho ẩn ký hiệu gốc"); v.HideElements(new List<ElementId> { p.Mark.Id }); }
                                    made.AddRange(pen.Made);
                                }
                                if (st.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Revit không nhận thay đổi");
                                types = tmp; done++; log.Add(p.Sec.Name + " | xong");
                            }
                            catch (Exception ex) { try { if (st.HasStarted() && !st.HasEnded()) st.RollBack(); } catch { } bad.Add(p.Sec.Name + ": " + ex.Message); log.Add(p.Sec.Name + " | " + ex); }
                        }
                    }
                    // Mặt cắt đã bị xóa khỏi dự án: dọn ký hiệu tool vẽ còn sót
                    HashSet<string> live = new HashSet<string>(marks.Select(p => p.Sec.UniqueId));
                    if (mode != "go") { List<ElementId> rac = tags.Where(t => !live.Contains(t.SecUid)).Select(t => t.El.Id).Where(i => doc.GetElement(i) != null).ToList(); if (rac.Count > 0) { doc.Delete(rac); done++; log.Add("dọn " + rac.Count + " nét của mặt cắt đã xóa"); } }
                    // View phụ thuộc (dependent) dùng chung chú thích với view chính: ẩn ở các view còn lại
                    List<ElementId> rel = at.GetDependentViewIds().ToList(); rel.Add(at.Id);
                    if (rel.Count > 1 && made.Count > 0)
                    {
                        doc.Regenerate();
                        foreach (ElementId r in rel)
                        {
                            RView x = doc.GetElement(r) as RView; if (x == null || r == v.Id) continue;
                            List<ElementId> hs = made.Where(m => doc.GetElement(m).CanBeHidden(x)).ToList(); if (hs.Count > 0) x.HideElements(hs);
                        }
                    }
                    if (done == 0) tr.RollBack();
                    else if (tr.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Revit từ chối thay đổi: " + string.Join("; ", q.Errors.Distinct().ToArray()));
                }
            }
            catch (Exception ex) { log.Add(ex.ToString()); throw; }
            finally { CadGasBuilder.WriteLog("SectionMark.log", string.Join("\r\n", log.ToArray())); }
            ok = done > 0 && bad.Count == 0;
            string what = mode == "org" ? "Đã trả ký hiệu gốc cho " : mode == "upd" ? "Đã cập nhật " : "Đã căn ", tail = bad.Count > 0 ? "Còn " + bad.Count + " mặt cắt chưa được: " + string.Join("; ", bad.ToArray()) : "";
            Parameter ac = v.get_Parameter(BuiltInParameter.VIEWER_ANNOTATION_CROP_ACTIVE);
            if (ok && mode != "org" && ac != null && ac.AsInteger() == 1) tail = "Mặt bằng đang bật Annotation Crop nên ký hiệu sát mép có thể bị che";
            return (done > 0 ? what + done + " mặt cắt" + (tail.Length > 0 ? ". " : "") : "") + tail;
        }
    }
}
