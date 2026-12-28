using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using RView = Autodesk.Revit.DB.View;

namespace HDTool
{
    /// <summary>1 view trong bảng Cỡ Đầu Trục Theo View. Dia = 0: đang dùng đầu trục gốc.</summary>
    public class GridHeadView
    {
        public ElementId Id; public string Uid = "", Sheet = "", Name = ""; public int Scale = 100;
        public double Dia, Text; public bool Check; public string Result = ""; public bool ResultOk;
        public bool Custom { get { return Dia > 0; } }
    }

    /// <summary>Đầu trục gốc của dự án (đo trong family đầu trục). Dia = 0: không đo được.</summary>
    public class GridHeadNative { public double Dia, Text; public string Font = "Arial"; }

    /// <summary>Phép tính thuần, chạy được ngoài Revit.</summary>
    public static class GridHeadCalc
    {
        public const double MinDia = 3, MaxDia = 30;

        public static string Mm(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ','); }

        public static double AutoText(double dia, GridHeadNative n)
        {
            double k = n != null && n.Dia > 0 && n.Text > 0 ? Math.Max(0.25, Math.Min(0.6, n.Text / n.Dia)) : 0.45;
            return Math.Round(dia * k, 1);
        }

        /// <summary>Tỷ lệ bề ngang chữ để tên trục nằm gọn trong vòng, bậc 0.05, từ 0.4 đến 1. Cỡ chữ Revit = chiều cao chữ hoa.</summary>
        public static double WidthScale(string name, double dia, double text, string font)
        {
            double w = TextWidth(name, text, font); if (w <= 0) return 1;
            double r = dia / 2, h = Math.Min(text / 2, r * 0.9), chord = 2 * Math.Sqrt(r * r - h * h) * 0.94;
            double k = Math.Floor(chord / w / 0.05 + 1e-6) * 0.05;
            return Math.Round(Math.Max(0.4, Math.Min(1, k)), 2);
        }

        /// <summary>Bề ngang chữ (mm) khi chữ hoa cao h mm.</summary>
        public static double TextWidth(string s, double h, string font)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            try
            {
                using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(1, 1)) using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b))
                using (System.Drawing.Font f = new System.Drawing.Font(font, 100, System.Drawing.GraphicsUnit.Pixel))
                    return g.MeasureString(s, f, 10000, System.Drawing.StringFormat.GenericTypographic).Width / 100.0 * h / 0.716;
            }
            catch { return s.Length * h * 0.78; }
        }

        /// <summary>Kéo đầu p (ngoài khung cắt) về mép khung theo đường p-q. Tọa độ trong hệ của khung cắt.</summary>
        public static double[] Clip(double px, double py, double qx, double qy, double x0, double y0, double x1, double y1)
        {
            double t0 = 0, t1 = 1, dx = qx - px, dy = qy - py;
            double[] p = { -dx, dx, -dy, dy }, q = { px - x0, x1 - px, py - y0, y1 - py };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-9) { if (q[i] < 0) return null; continue; }
                double r = q[i] / p[i];
                if (p[i] < 0) t0 = Math.Max(t0, r); else t1 = Math.Min(t1, r);
            }
            return t0 > t1 ? null : new double[] { px + t0 * dx, py + t0 * dy };
        }
    }

    /// <summary>
    /// Cỡ đầu trục riêng từng view: Revit chỉ có 1 cỡ theo loại trục, nên ẩn đầu trục gốc trong view đó rồi đặt vòng tròn (family Generic Annotation)
    /// + chữ (TextNote), cả hai chỉ thuộc view. Không dùng Detail Line vì bị khung Crop cắt mất phần nằm ngoài.
    /// </summary>
    public static class GridHeadService
    {
        private const double F = 304.8;
        private static readonly Guid Sid = new Guid("c3d1a5f2-4b7e-4f0a-8d36-91e2b7c05a64");

        // =============================== DỮ LIỆU GẮN TRÊN ĐẦU TRỤC THAY THẾ ===============================
        private class Tag { public Element El; public string GridUid; public int End; public double Dia, Text; public string ViewUid; }

        private static Schema GetSchema()
        {
            Schema s = Schema.Lookup(Sid); if (s != null) return s;
            SchemaBuilder b = new SchemaBuilder(Sid);
            b.SetReadAccessLevel(AccessLevel.Public); b.SetWriteAccessLevel(AccessLevel.Public);
            b.SetSchemaName("HDTOOL_GridHead"); b.AddSimpleField("Data", typeof(string));
            return b.Finish();
        }

        private static void Write(Element e, Grid g, int end, double dia, double text, RView v)
        {
            Schema s = GetSchema(); Entity en = new Entity(s);
            en.Set<string>(s.GetField("Data"), string.Join("|", new string[] { g.UniqueId, end.ToString(), dia.ToString("R", CultureInfo.InvariantCulture), text.ToString("R", CultureInfo.InvariantCulture), v.UniqueId }));
            e.SetEntity(en);
        }

        internal static ElementId Primary(RView v) { ElementId p = v.GetPrimaryViewId(); return p != null && p != ElementId.InvalidElementId ? p : v.Id; }

        /// <summary>Mọi đầu trục thay thế, gom theo view. View nhân đôi (Duplicate with Detailing) tự tính là view mới.</summary>
        private static Dictionary<ElementId, List<Tag>> ReadTags(Document doc)
        {
            Dictionary<ElementId, List<Tag>> r = new Dictionary<ElementId, List<Tag>>();
            Schema s = Schema.Lookup(Sid); if (s == null) return r;
            foreach (Element e in new FilteredElementCollector(doc).WhereElementIsNotElementType().WherePasses(new ExtensibleStorageFilter(Sid)))
            {
                try
                {
                    string[] p = e.GetEntity(s).Get<string>(s.GetField("Data")).Split('|'); if (p.Length < 5) continue;
                    RView own = doc.GetElement(e.OwnerViewId) as RView, st = doc.GetElement(p[4]) as RView; if (own == null) continue;
                    RView v = st != null && Primary(st) == Primary(own) ? st : own;
                    List<Tag> l; if (!r.TryGetValue(v.Id, out l)) r[v.Id] = l = new List<Tag>();
                    l.Add(new Tag { El = e, GridUid = p[0], End = int.Parse(p[1]), Dia = double.Parse(p[2], CultureInfo.InvariantCulture), Text = double.Parse(p[3], CultureInfo.InvariantCulture), ViewUid = p[4] });
                }
                catch { }
            }
            return r;
        }

        // =============================== ĐỌC DỰ ÁN ===============================
        public static bool IsGridView(RView v)
        {
            if (v == null || v.IsTemplate) return false;
            switch (v.ViewType)
            {
                case ViewType.FloorPlan: case ViewType.CeilingPlan: case ViewType.EngineeringPlan: case ViewType.AreaPlan:
                case ViewType.Section: case ViewType.Elevation: case ViewType.Detail: return true;
            }
            return false;
        }

        public static List<GridHeadView> Views(Document doc)
        {
            Dictionary<ElementId, string> sheet = new Dictionary<ElementId, string>();
            foreach (Viewport p in new FilteredElementCollector(doc).OfClass(typeof(Viewport)).Cast<Viewport>())
            {
                ViewSheet s = doc.GetElement(p.SheetId) as ViewSheet; if (s != null) sheet[p.ViewId] = s.SheetNumber;
            }
            Dictionary<ElementId, List<Tag>> tags = ReadTags(doc);
            List<GridHeadView> r = new List<GridHeadView>();
            foreach (RView v in new FilteredElementCollector(doc).OfClass(typeof(RView)).Cast<RView>())
            {
                if (!IsGridView(v)) continue;
                GridHeadView x = new GridHeadView { Id = v.Id, Uid = v.UniqueId, Name = v.Name, Scale = v.Scale }; string n;
                if (sheet.TryGetValue(v.Id, out n)) x.Sheet = n;
                List<Tag> t; if (tags.TryGetValue(v.Id, out t) && t.Count > 0) { x.Dia = t[0].Dia; x.Text = t[0].Text; }
                r.Add(x);
            }
            return r.OrderBy(x => x.Sheet.Length == 0 ? 1 : 0).ThenBy(x => x.Sheet, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static List<string> GridNames(Document doc)
        {
            return new FilteredElementCollector(doc).OfClass(typeof(Grid)).Cast<Grid>().Select(g => g.Name).Distinct().ToList();
        }

        /// <summary>Đo đường kính vòng, cỡ chữ, font trong family đầu trục đang dùng nhiều nhất.</summary>
        public static GridHeadNative ReadNative(Document doc)
        {
            GridHeadNative n = new GridHeadNative(); Document fd = null;
            try
            {
                IGrouping<ElementId, Grid> top = new FilteredElementCollector(doc).OfClass(typeof(Grid)).Cast<Grid>().GroupBy(g => g.GetTypeId()).OrderByDescending(g => g.Count()).FirstOrDefault();
                Element gt = top != null ? doc.GetElement(top.Key) : null;
                Parameter hp = gt != null ? gt.get_Parameter(BuiltInParameter.GRID_HEAD_TAG) : null;
                FamilySymbol fs = hp != null ? doc.GetElement(hp.AsElementId()) as FamilySymbol : null;
                if (fs == null || !fs.Family.IsEditable) return n;
                fd = doc.EditFamily(fs.Family);
                foreach (CurveElement c in new FilteredElementCollector(fd).OfClass(typeof(CurveElement)).Cast<CurveElement>())
                {
                    Arc a = c.GeometryCurve as Arc; if (a != null) n.Dia = Math.Max(n.Dia, Math.Round(a.Radius * 2 * F, 1));
                }
                foreach (TextElement t in new FilteredElementCollector(fd).OfClass(typeof(TextElement)).Cast<TextElement>())
                {
                    Element tt = fd.GetElement(t.GetTypeId()); if (tt == null) continue;
                    Parameter sz = tt.get_Parameter(BuiltInParameter.TEXT_SIZE), ft = tt.get_Parameter(BuiltInParameter.TEXT_FONT);
                    if (sz != null && sz.AsDouble() * F > n.Text) { n.Text = Math.Round(sz.AsDouble() * F, 2); if (ft != null && !string.IsNullOrEmpty(ft.AsString())) n.Font = ft.AsString(); }
                }
            }
            catch { }
            finally { try { if (fd != null) fd.Close(false); } catch { } }
            return n;
        }

        // =============================== FAMILY VÒNG TRÒN ===============================
        internal static string FindTemplate(Autodesk.Revit.ApplicationServices.Application app)
        {
            List<string> dirs = new List<string>();
            try { if (!string.IsNullOrEmpty(app.FamilyTemplatePath)) dirs.Add(app.FamilyTemplatePath); } catch { }
            dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk", "RVT " + app.VersionNumber, "Family Templates"));
            foreach (string name in new string[] { "Metric Generic Annotation.rft", "Generic Annotation.rft" })
                foreach (string d in dirs)
                    try { if (Directory.Exists(d)) { string f = Directory.GetFiles(d, name, SearchOption.AllDirectories).FirstOrDefault(); if (f != null) return f; } } catch { }
            return null;
        }

        private static string FamName(double dia) { return "HD_DauTruc_D" + dia.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', '_'); }

        /// <summary>Tạo file family vòng tròn đúng đường kính (mm giấy in). Family chú thích tự theo tỷ lệ view.</summary>
        private static string MakeFamily(Autodesk.Revit.ApplicationServices.Application app, double dia)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HDTOOL", "Families", app.VersionNumber + "_dautruc_v1");
            string path = Path.Combine(dir, FamName(dia) + ".rfa"); if (File.Exists(path)) return path;
            string rft = FindTemplate(app); if (rft == null) throw new InvalidOperationException("Không thấy mẫu Generic Annotation.rft của Revit " + app.VersionNumber + ". Hãy cài thêm Family Templates.");
            Directory.CreateDirectory(dir);
            Document fd = app.NewFamilyDocument(rft); if (fd == null) throw new InvalidOperationException("Không mở được mẫu " + rft);
            try
            {
                using (Transaction t = new Transaction(fd, "HDTOOL vòng đầu trục"))
                {
                    t.Start();
                    List<ElementId> txt = new FilteredElementCollector(fd).OfClass(typeof(TextNote)).ToElementIds().ToList(); if (txt.Count > 0) fd.Delete(txt);   // dòng hướng dẫn có sẵn trong mẫu
                    double r = dia / 2 / F; Exception last = null; bool ok = false;
                    foreach (RView v in new FilteredElementCollector(fd).OfClass(typeof(RView)).Cast<RView>().Where(x => !x.IsTemplate).ToList())
                    {
                        using (SubTransaction st = new SubTransaction(fd))
                        {
                            st.Start();
                            try
                            {
                                fd.FamilyCreate.NewDetailCurve(v, Arc.Create(XYZ.Zero, r, 0, Math.PI, XYZ.BasisX, XYZ.BasisY));
                                fd.FamilyCreate.NewDetailCurve(v, Arc.Create(XYZ.Zero, r, Math.PI, 2 * Math.PI, XYZ.BasisX, XYZ.BasisY));
                                st.Commit(); ok = true;
                            }
                            catch (Exception ex) { last = ex; st.RollBack(); }
                        }
                        if (ok) break;
                    }
                    if (!ok) throw new InvalidOperationException("Không vẽ được vòng tròn trong family: " + (last != null ? last.Message : "mẫu không có view"));
                    if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Revit không lưu được family vòng tròn.");
                }
                fd.SaveAs(path, new SaveAsOptions { OverwriteExistingFile = true });
            }
            finally { try { fd.Close(false); } catch { } }
            return path;
        }

        private static FamilySymbol FindSymbol(Document doc, double dia)
        {
            string n = FamName(dia);
            return new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_GenericAnnotation).Cast<FamilySymbol>().FirstOrDefault(s => s.FamilyName == n);
        }

        /// <summary>Kiểu chữ dùng riêng cho HDTOOL. color: màu kiểu Revit (R + G*256 + B*65536); nen = true: nền trắng che nét phía dưới.</summary>
        internal static ElementId TextType(Document doc, double text, double k, string font, Dictionary<string, ElementId> cache, string pre = "HD_DauTruc_", int color = 0, bool nen = false, bool dam = false, bool nghieng = false)
        {
            string name = pre + text.ToString("0.##", CultureInfo.InvariantCulture) + "mm_" + Math.Round(k * 100).ToString(CultureInfo.InvariantCulture) + "%_" + font + (dam ? "_Dam" : "") + (nghieng ? "_Nghieng" : "") + (color != 0 && !nen ? "_" + color.ToString(CultureInfo.InvariantCulture) : "");
            ElementId id; if (cache.TryGetValue(name, out id)) return id;
            List<TextNoteType> all = new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).Cast<TextNoteType>().ToList();
            TextNoteType t = all.FirstOrDefault(x => x.Name == name);
            if (t == null)
            {
                if (all.Count == 0) throw new InvalidOperationException("Dự án không có kiểu chữ (Text Type) nào.");
                t = (TextNoteType)all[0].Duplicate(name);
                Action<BuiltInParameter, double> D = (p, v) => { Parameter q = t.get_Parameter(p); if (q != null && !q.IsReadOnly) q.Set(v); };
                Action<BuiltInParameter, int> I = (p, v) => { Parameter q = t.get_Parameter(p); if (q != null && !q.IsReadOnly) q.Set(v); };
                Parameter fp = t.get_Parameter(BuiltInParameter.TEXT_FONT); if (fp != null && !fp.IsReadOnly) fp.Set(font);
                D(BuiltInParameter.TEXT_SIZE, text / F); D(BuiltInParameter.TEXT_WIDTH_SCALE, k); D(BuiltInParameter.LEADER_OFFSET_SHEET, 0.1 / F);
                I(BuiltInParameter.TEXT_BACKGROUND, nen ? 0 : 1); I(BuiltInParameter.TEXT_BOX_VISIBILITY, 0); I(BuiltInParameter.LINE_COLOR, color);
                I(BuiltInParameter.TEXT_STYLE_BOLD, dam ? 1 : 0); I(BuiltInParameter.TEXT_STYLE_ITALIC, nghieng ? 1 : 0); I(BuiltInParameter.TEXT_STYLE_UNDERLINE, 0);
            }
            return cache[name] = t.Id;
        }

        // =============================== VẼ ===============================
        private static DatumEnds E(int i) { return i == 0 ? DatumEnds.End0 : DatumEnds.End1; }

        /// <summary>Điểm đầu trục đang hiện trong view + hướng ra ngoài. null: không đọc được.</summary>
        private static XYZ EndPoint(Grid g, int end, RView v, out XYZ dir)
        {
            dir = null; Curve c = null;
            DatumExtentType want = DatumExtentType.ViewSpecific; try { want = g.GetDatumExtentTypeInView(E(end), v); } catch { }
            foreach (DatumExtentType k in new DatumExtentType[] { want, DatumExtentType.ViewSpecific, DatumExtentType.Model })
            {
                try { IList<Curve> l = g.GetCurvesInView(k, v); if (l != null && l.Count > 0) { c = l[0]; break; } } catch { }
            }
            if (c == null || !c.IsBound) return null;
            XYZ p = c.GetEndPoint(end), n = v.ViewDirection;
            XYZ d = c.ComputeDerivatives(end, true).BasisX; if (end == 0) d = d.Negate();
            d = d - n * d.DotProduct(n); if (d.GetLength() < 1e-9) return null; dir = d.Normalize();
            if (v.CropBoxActive && c is Line)
            {   // trục 3D dài quá khung cắt: Revit hiện đầu trục ở mép khung
                try
                {
                    BoundingBoxXYZ b = v.CropBox; Transform inv = b.Transform.Inverse; XYZ a = inv.OfPoint(p), q = inv.OfPoint(c.GetEndPoint(1 - end));
                    if (a.X < b.Min.X - 1e-6 || a.X > b.Max.X + 1e-6 || a.Y < b.Min.Y - 1e-6 || a.Y > b.Max.Y + 1e-6)
                    {
                        bool threeD = want == DatumExtentType.Model; double[] r = threeD ? GridHeadCalc.Clip(a.X, a.Y, q.X, q.Y, b.Min.X, b.Min.Y, b.Max.X, b.Max.Y) : null;
                        if (r != null) p = b.Transform.OfPoint(new XYZ(r[0], r[1], a.Z));
                    }
                }
                catch { }
            }
            return p - n * (p - v.Origin).DotProduct(n);
        }

        private static bool Shown(Grid g, int end, RView v) { try { return g.IsBubbleVisibleInView(E(end), v); } catch { return false; } }

        private static void Show(Document doc, Tag t, RView v)
        {
            Grid g = doc.GetElement(t.GridUid) as Grid; if (g == null) return;
            try { g.ShowBubbleInView(E(t.End), v); } catch { }
        }

        internal static bool Hidden(RView v, BuiltInCategory c) { try { return v.GetCategoryHidden(new ElementId(c)); } catch { return false; } }

        private static string ApplyView(Document doc, RView v, List<Tag> old, FamilySymbol sym, double dia, double text, string font, Dictionary<string, ElementId> types)
        {
            if (Hidden(v, BuiltInCategory.OST_GenericAnnotation) || Hidden(v, BuiltInCategory.OST_TextNotes))
                throw new InvalidOperationException("View đang tắt Generic Annotations hoặc Text Notes (phím VV), bật lên rồi áp dụng lại");
            HashSet<string> had = new HashSet<string>(old.Select(t => t.GridUid + "|" + t.End));
            List<Grid> grids = new FilteredElementCollector(doc, v.Id).OfClass(typeof(Grid)).Cast<Grid>().ToList();
            HashSet<string> seen = new HashSet<string>(grids.Select(g => g.UniqueId));
            RView host = doc.GetElement(Primary(v)) as RView ?? v; List<ElementId> made = new List<ElementId>(); int done = 0, bent = 0, lost = 0;
            foreach (Grid g in grids)
                for (int end = 0; end < 2; end++)
                {
                    if (!Shown(g, end, v) && !had.Contains(g.UniqueId + "|" + end)) continue;
                    try { if (g.GetLeader(E(end), v) != null) { bent++; try { g.ShowBubbleInView(E(end), v); } catch { } continue; } } catch { }
                    XYZ dir, p = EndPoint(g, end, v, out dir); if (p == null) { lost++; try { g.ShowBubbleInView(E(end), v); } catch { } continue; }
                    XYZ c = p + dir * (dia / 2 * v.Scale / F);
                    FamilyInstance ring; RView at = v;
                    try { ring = doc.Create.NewFamilyInstance(c, sym, v); } catch { if (host.Id == v.Id) throw; at = host; ring = doc.Create.NewFamilyInstance(c, sym, host); }
                    TextNoteOptions o = new TextNoteOptions(TextType(doc, text, GridHeadCalc.WidthScale(g.Name, dia, text, font), font, types));
                    o.HorizontalAlignment = HorizontalTextAlignment.Center; o.VerticalAlignment = VerticalTextAlignment.Middle;
                    TextNote note = TextNote.Create(doc, at.Id, c, g.Name, o);
                    double ang = note.BaseDirection.AngleOnPlaneTo(v.RightDirection, v.ViewDirection);
                    if (ang > 1e-4 && ang < 2 * Math.PI - 1e-4) ElementTransformUtils.RotateElement(doc, note.Id, Line.CreateUnbound(c, v.ViewDirection), ang);
                    Write(ring, g, end, dia, text, v); Write(note, g, end, dia, text, v); made.Add(ring.Id); made.Add(note.Id);
                    g.HideBubbleInView(E(end), v); done++;
                }
            foreach (Tag t in old) if (!seen.Contains(t.GridUid)) Show(doc, t, v);       // trục đang bị ẩn trong view: trả đầu gốc
            List<ElementId> del = old.Select(t => t.El.Id).Where(i => doc.GetElement(i) != null).ToList(); if (del.Count > 0) doc.Delete(del);
            if (done == 0) throw new InvalidOperationException(bent > 0 ? "Các đầu trục đều có đoạn gấp khúc, tool giữ nguyên" : "View không có đầu trục nào đang hiện (trục nằm trong file link thì không chỉnh được)");

            // View phụ thuộc (dependent) dùng chung chú thích với view chính: ẩn ở các view còn lại
            List<ElementId> rel = host.GetDependentViewIds().ToList(); rel.Add(host.Id);
            if (rel.Count > 1)
            {
                doc.Regenerate();
                foreach (ElementId i in rel)
                {
                    RView x = doc.GetElement(i) as RView; if (x == null || i == v.Id) continue;
                    List<ElementId> h = made.Where(m => doc.GetElement(m).CanBeHidden(x)).ToList(); if (h.Count > 0) x.HideElements(h);
                }
            }
            string s = "Đã đổi " + done + " đầu trục";
            if (bent > 0) s += ", giữ nguyên " + bent + " đầu gấp khúc";
            if (lost > 0) s += ", " + lost + " đầu không đọc được vị trí";
            Parameter ac = v.get_Parameter(BuiltInParameter.VIEWER_ANNOTATION_CROP_ACTIVE);
            if (ac != null && ac.AsInteger() == 1) s += ". View bật Annotation Crop, đầu trục sát khung có thể bị che";
            return s;
        }

        internal class Opts : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool inUse, out bool ow) { ow = false; return true; }
            public bool OnSharedFamilyFound(Family f, bool inUse, out FamilySource src, out bool ow) { src = FamilySource.Family; ow = false; return true; }
        }

        internal class Quiet : IFailuresPreprocessor
        {
            public readonly List<string> Errors = new List<string>();
            public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
            {
                foreach (FailureMessageAccessor m in fa.GetFailureMessages())
                    if (m.GetSeverity() == FailureSeverity.Warning) fa.DeleteWarning(m); else Errors.Add(m.GetDescriptionText());
                return Errors.Count > 0 ? FailureProcessingResult.ProceedWithRollBack : FailureProcessingResult.Continue;
            }
        }

        /// <summary>
        /// Áp dụng cho các view. update = true: vẽ lại theo cỡ riêng sẵn có của từng view; restore = true: trả đầu trục gốc.
        /// Mỗi view 1 SubTransaction: view lỗi không ảnh hưởng view khác. Cả lệnh là 1 bước Undo.
        /// </summary>
        public static void Run(Document doc, List<GridHeadView> views, double dia, double text, string font, bool update, bool restore)
        {
            List<string> log = new List<string>(); string kind = restore ? "Trả về gốc" : update ? "Cập nhật lại" : "Áp dụng D" + dia + " chữ " + text;
            log.Add("Revit " + doc.Application.VersionNumber + " | " + kind + " | font " + font + " | " + views.Count + " view");
            try
            {
                Dictionary<double, string> files = new Dictionary<double, string>();
                if (!restore) foreach (double d in views.Select(x => update ? x.Dia : dia).Distinct().ToList()) if (FindSymbol(doc, d) == null) files[d] = MakeFamily(doc.Application, d);
                using (Transaction t = new Transaction(doc, "HDTOOL: Cỡ đầu trục theo view"))
                {
                    t.Start(); Quiet q = new Quiet(); FailureHandlingOptions fo = t.GetFailureHandlingOptions(); fo.SetFailuresPreprocessor(q); fo.SetClearAfterRollback(true); t.SetFailureHandlingOptions(fo);
                    foreach (string f in files.Values) { Family fam; doc.LoadFamily(f, new Opts(), out fam); }
                    Dictionary<ElementId, List<Tag>> tags = ReadTags(doc); Dictionary<string, ElementId> types = new Dictionary<string, ElementId>();
                    foreach (GridHeadView x in views)
                    {
                        RView v = doc.GetElement(x.Id) as RView; List<Tag> old; if (!tags.TryGetValue(x.Id, out old)) old = new List<Tag>();
                        double d = update ? x.Dia : dia, h = update ? x.Text : text;
                        Dictionary<string, ElementId> tmp = new Dictionary<string, ElementId>(types);
                        using (SubTransaction st = new SubTransaction(doc))
                        {
                            st.Start();
                            try
                            {
                                if (v == null) throw new InvalidOperationException("View đã bị xóa");
                                if (restore)
                                {
                                    foreach (Tag g in old) Show(doc, g, v);
                                    if (old.Count > 0) doc.Delete(old.Select(g => g.El.Id).ToList());
                                    x.Result = old.Count > 0 ? "Đã trả đầu trục gốc" : "Đang theo gốc"; x.Dia = x.Text = 0;
                                }
                                else
                                {
                                    FamilySymbol s = FindSymbol(doc, d); if (s == null) throw new InvalidOperationException("Không nạp được family vòng tròn D" + d);
                                    if (!s.IsActive) { s.Activate(); doc.Regenerate(); }
                                    x.Result = ApplyView(doc, v, old, s, d, h, font, tmp); x.Dia = d; x.Text = h;
                                }
                                st.Commit(); x.ResultOk = true; types = tmp;
                            }
                            catch (Exception ex) { try { st.RollBack(); } catch { } x.Result = ex.Message; x.ResultOk = false; log.Add(ex.ToString()); }
                        }
                        log.Add(x.Sheet + " | " + x.Name + " | " + x.Result);
                    }
                    if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Revit từ chối thay đổi: " + string.Join("; ", q.Errors.Distinct().ToArray()));
                }
            }
            catch (Exception ex) { log.Add(ex.ToString()); throw; }
            finally { CadGasBuilder.WriteLog("GridHead.log", string.Join("\r\n", log.ToArray())); }
        }
    }
}
