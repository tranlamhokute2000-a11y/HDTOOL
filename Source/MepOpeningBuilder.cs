using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace HDTool
{
    public class OpeningBuildResult
    {
        public int Cut, Box, LinkCut, Updated, Failed;
        public List<string> Log = new List<string>();
        public string Backup = "", Note = "";
        public void L(string s) { Log.Add(s); }
    }

    /// <summary>
    /// Tạo lỗ: khối rỗng cắt tường / dầm trong file đang mở, khối lỗ chờ cho cấu kiện trong link,
    /// hoặc mở file link cắt thật (sao lưu -> gỡ link -> cắt -> lưu -> nạp lại).
    /// </summary>
    public static class MepOpeningBuilder
    {
        private const double F = MepOpeningService.F;
        private const string PW = "Rộng", PH = "Cao", PT = "Sâu", PD = "Đường kính";

        // =============================== FAMILY ===============================
        /// <summary>Tìm mẫu Metric Generic Model.rft của đúng bản Revit đang chạy.</summary>
        public static string FindTemplate(Autodesk.Revit.ApplicationServices.Application app, string remembered)
        {
            if (!string.IsNullOrEmpty(remembered) && File.Exists(remembered) && remembered.IndexOf(app.VersionNumber, StringComparison.Ordinal) >= 0) return remembered;
            List<string> dirs = new List<string>();
            try { if (!string.IsNullOrEmpty(app.FamilyTemplatePath)) dirs.Add(app.FamilyTemplatePath); } catch { }
            dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk", "RVT " + app.VersionNumber, "Family Templates"));
            foreach (string name in new string[] { "Metric Generic Model.rft", "Generic Model.rft" })
                foreach (string d in dirs)
                {
                    try { if (Directory.Exists(d)) { string f = Directory.GetFiles(d, name, SearchOption.AllDirectories).FirstOrDefault(); if (f != null) return f; } } catch { }
                }
            return null;
        }

        private class LoadOpts : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool inUse, out bool overwrite) { overwrite = false; return true; }
            public bool OnSharedFamilyFound(Family f, bool inUse, out FamilySource src, out bool overwrite) { src = FamilySource.Family; overwrite = false; return true; }
        }

        private class Quiet : IFailuresPreprocessor
        {
            public readonly List<string> Errors = new List<string>();
            public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
            {
                bool err = false;
                foreach (FailureMessageAccessor m in fa.GetFailureMessages())
                {
                    if (m.GetSeverity() == FailureSeverity.Warning) { fa.DeleteWarning(m); continue; }
                    err = true; Errors.Add(m.GetDescriptionText());
                }
                return err ? FailureProcessingResult.ProceedWithRollBack : FailureProcessingResult.Continue;
            }
        }

        private static Quiet SetQuiet(Transaction t)
        {
            Quiet q = new Quiet();
            FailureHandlingOptions o = t.GetFailureHandlingOptions(); o.SetFailuresPreprocessor(q); o.SetClearAfterRollback(true); t.SetFailureHandlingOptions(o);
            return q;
        }

        private static string FamName(bool isVoid, bool round) { return (isVoid ? "HD_LoMo_" : "HD_LoCho_") + (round ? "Tron" : "ChuNhat"); }

        /// <summary>
        /// Trả FamilySymbol đã nạp trong doc. Tham số được (Rộng / Cao / Sâu / Đường kính) thì dùng 1 family chung;
        /// Revit không cho dựng tham số thì tự tạo family riêng cho từng size (vẫn cắt lỗ đúng). Gọi NGOÀI transaction.
        /// </summary>
        private static FamilySymbol Symbol(Autodesk.Revit.ApplicationServices.Application app, Document doc, string rft, bool isVoid, bool round, double w, double h, double depth,
            out bool parametric, OpeningBuildResult res, Dictionary<string, bool> bad)
        {
            parametric = true;
            string name = FamName(isVoid, round);
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HDTOOL", "Families", app.VersionNumber + "_v1");
            Directory.CreateDirectory(dir);
            if (!bad.ContainsKey(name))
            {
                FamilySymbol s = Loaded(doc, name);
                if (s != null) return s;
                try
                {
                    string path = Path.Combine(dir, name + ".rfa");
                    if (!File.Exists(path)) Make(app, rft, path, isVoid, round, 500, 300, 400, true);
                    return Load(doc, path, name);
                }
                catch (Exception ex) { bad[name] = true; res.L("Family tham số " + name + " không dựng được (" + ex.Message + ") -> dùng family theo từng size."); }
            }
            parametric = false;
            string fixedName = name + "_" + (round ? "D" + OpeningSize.R(w) : OpeningSize.R(w) + "x" + OpeningSize.R(h)) + "x" + OpeningSize.R(depth);
            FamilySymbol s2 = Loaded(doc, fixedName); if (s2 != null) return s2;
            string p2 = Path.Combine(dir, fixedName + ".rfa");
            if (!File.Exists(p2)) Make(app, rft, p2, isVoid, round, Math.Round(w), Math.Round(h), Math.Round(depth), false);
            return Load(doc, p2, fixedName);
        }

        private static FamilySymbol Loaded(Document doc, string name)
        {
            Family f = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().FirstOrDefault(x => x.Name == name);
            if (f == null) return null;
            ElementId id = f.GetFamilySymbolIds().FirstOrDefault();
            return id == null ? null : doc.GetElement(id) as FamilySymbol;
        }

        private static FamilySymbol Load(Document doc, string path, string name)
        {
            using (Transaction t = new Transaction(doc, "HDTOOL - Nạp family lỗ mở"))
            {
                t.Start(); SetQuiet(t);
                Family f; doc.LoadFamily(path, new LoadOpts(), out f);
                t.Commit();
            }
            FamilySymbol s = Loaded(doc, name);
            if (s == null) throw new InvalidOperationException("Không nạp được family " + Path.GetFileName(path));
            return s;
        }

        /// <summary>Tạo .rfa: khối tâm tại gốc, trục lỗ theo X, bề ngang theo Y, bề cao theo Z.</summary>
        private static void Make(Autodesk.Revit.ApplicationServices.Application app, string rft, string path, bool isVoid, bool round, double w, double h, double depth, bool param)
        {
            Document fd = app.NewFamilyDocument(rft);
            if (fd == null) throw new InvalidOperationException("Không mở được mẫu family " + rft);
            try
            {
                using (Transaction t = new Transaction(fd, "HDTOOL - Family lỗ mở"))
                {
                    t.Start(); Quiet q = SetQuiet(t);
                    FamilyManager fm = fd.FamilyManager;
                    if (fm.CurrentType == null) fm.NewType("HDTOOL");
                    double y = w / F / 2, z = h / F / 2, d = depth / F;
                    CurveArray ca = new CurveArray();
                    if (round && param) ca.Append(Arc.Create(XYZ.Zero, y, 0, 2 * Math.PI, XYZ.BasisY, XYZ.BasisZ));   // 1 cung kín để tham số đường kính kéo được cả vòng
                    else if (round)
                    {
                        ca.Append(Arc.Create(XYZ.Zero, y, 0, Math.PI, XYZ.BasisY, XYZ.BasisZ));
                        ca.Append(Arc.Create(XYZ.Zero, y, Math.PI, 2 * Math.PI, XYZ.BasisY, XYZ.BasisZ));
                    }
                    else
                    {
                        XYZ a = new XYZ(0, -y, -z), b = new XYZ(0, y, -z), c = new XYZ(0, y, z), e = new XYZ(0, -y, z);
                        ca.Append(Line.CreateBound(a, b)); ca.Append(Line.CreateBound(b, c)); ca.Append(Line.CreateBound(c, e)); ca.Append(Line.CreateBound(e, a));
                    }
                    CurveArrArray caa = new CurveArrArray(); caa.Append(ca);
                    SketchPlane sp = SketchPlane.Create(fd, Plane.CreateByNormalAndOrigin(XYZ.BasisX, XYZ.Zero));
                    Extrusion ex = fd.FamilyCreate.NewExtrusion(true, caa, sp, d / 2);
                    ex.StartOffset = -d / 2; ex.EndOffset = d / 2;
                    fd.Regenerate();

                    if (param) Parametrize(fd, fm, ex, round, w, h, depth);

                    if (isVoid)
                    {
                        Parameter cut = ex.get_Parameter(BuiltInParameter.ELEMENT_IS_CUTTING);
                        if (cut == null || cut.IsReadOnly || !cut.Set(1)) throw new InvalidOperationException("không chuyển được sang khối rỗng");
                        Parameter al = fd.OwnerFamily.get_Parameter(BuiltInParameter.FAMILY_ALLOW_CUT_WITH_VOIDS);
                        if (al == null || al.IsReadOnly || !al.Set(1)) throw new InvalidOperationException("không bật được Cut with Voids When Loaded");
                    }
                    else
                    {
                        try
                        {
                            Material m = fd.GetElement(Material.Create(fd, "HDTOOL - Lỗ chờ")) as Material;
                            m.Color = new Color(239, 68, 68); m.Transparency = 55;
                            Parameter mp = ex.get_Parameter(BuiltInParameter.MATERIAL_ID_PARAM); if (mp != null && !mp.IsReadOnly) mp.Set(m.Id);
                        }
                        catch { }
                    }
                    if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException(q.Errors.Count > 0 ? q.Errors[0] : "Revit từ chối family");
                }
                SaveAsOptions so = new SaveAsOptions(); so.OverwriteExistingFile = true; so.MaximumBackups = 1;
                fd.SaveAs(path, so);
            }
            finally { try { fd.Close(false); } catch { } }
        }

        private static void Parametrize(Document fd, FamilyManager fm, Extrusion ex, bool round, double w, double h, double depth)
        {
            FamilyParameter pt = fm.AddParameter(PT, GroupTypeId.Geometry, SpecTypeId.Length, true);
            fm.Set(pt, depth / F);
            FamilyParameter p0 = fm.AddParameter("Sâu đầu", GroupTypeId.Constraints, SpecTypeId.Length, true), p1 = fm.AddParameter("Sâu cuối", GroupTypeId.Constraints, SpecTypeId.Length, true);
            fm.SetFormula(p1, "[" + PT + "] / 2"); fm.SetFormula(p0, "-[" + PT + "] / 2");
            fm.AssociateElementParameterToFamilyParameter(ex.get_Parameter(BuiltInParameter.EXTRUSION_START_PARAM), p0);
            fm.AssociateElementParameterToFamilyParameter(ex.get_Parameter(BuiltInParameter.EXTRUSION_END_PARAM), p1);

            View side = new FilteredElementCollector(fd).OfClass(typeof(View)).Cast<View>()
                .FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.Elevation && Math.Abs(v.ViewDirection.X) > 0.9);
            if (side == null) throw new InvalidOperationException("mẫu không có mặt đứng trái / phải");
            FamilyParameter pw = fm.AddParameter(round ? PD : PW, GroupTypeId.Geometry, SpecTypeId.Length, true), ph = null;
            fm.Set(pw, w / F);
            if (round)
            {
                Reference r = null;
                foreach (ElementId id in ex.Sketch.GetAllElements())
                {
                    CurveElement ce = fd.GetElement(id) as CurveElement;
                    if (ce != null && ce.GeometryCurve is Arc) { r = ce.GeometryCurve.Reference; if (r != null) break; }
                }
                if (r == null) throw new InvalidOperationException("không lấy được cung tròn");
                DiameterDimension1(fd, side, r, w / F / 2, pw);
            }
            else
            {
                ph = fm.AddParameter(PH, GroupTypeId.Geometry, SpecTypeId.Length, true); fm.Set(ph, h / F);
                double y = w / F / 2, z = h / F / 2;
                ReferencePlane cy = new FilteredElementCollector(fd).OfClass(typeof(ReferencePlane)).Cast<ReferencePlane>()
                    .FirstOrDefault(p => Math.Abs(p.Normal.Y) > 0.99 && Math.Abs(p.BubbleEnd.Y) < 1e-6);
                Level lv = new FilteredElementCollector(fd).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => Math.Abs(l.Elevation)).FirstOrDefault();
                if (cy == null || lv == null) throw new InvalidOperationException("mẫu thiếu mặt phẳng tâm");
                ReferencePlane yn = Plane1(fd, new XYZ(0, -y, -3), new XYZ(0, -y, 3), side), yp = Plane1(fd, new XYZ(0, y, -3), new XYZ(0, y, 3), side);
                ReferencePlane zn = Plane1(fd, new XYZ(0, -3, -z), new XYZ(0, 3, -z), side), zp = Plane1(fd, new XYZ(0, -3, z), new XYZ(0, 3, z), side);
                fd.Regenerate();
                Line ly = Line.CreateBound(new XYZ(0, -y, 2), new XYZ(0, y, 2)), ly2 = Line.CreateBound(new XYZ(0, -y, 2.4), new XYZ(0, y, 2.4));
                Line lz = Line.CreateBound(new XYZ(0, 2, -z), new XYZ(0, 2, z)), lz2 = Line.CreateBound(new XYZ(0, 2.4, -z), new XYZ(0, 2.4, z));
                fd.FamilyCreate.NewLinearDimension(side, ly, Refs(yn.GetReference(), cy.GetReference(), yp.GetReference())).AreSegmentsEqual = true;
                fd.FamilyCreate.NewLinearDimension(side, lz, Refs(zn.GetReference(), lv.GetPlaneReference(), zp.GetReference())).AreSegmentsEqual = true;
                fd.FamilyCreate.NewLinearDimension(side, ly2, Refs(yn.GetReference(), yp.GetReference())).FamilyLabel = pw;
                fd.FamilyCreate.NewLinearDimension(side, lz2, Refs(zn.GetReference(), zp.GetReference())).FamilyLabel = ph;
                Options o = new Options(); o.ComputeReferences = true;
                foreach (GeometryObject go in ex.get_Geometry(o))
                {
                    Solid s = go as Solid; if (s == null) continue;
                    foreach (Face fc in s.Faces)
                    {
                        PlanarFace pf = fc as PlanarFace; if (pf == null || Math.Abs(pf.FaceNormal.X) > 0.5) continue;
                        ReferencePlane rp = pf.FaceNormal.Y < -0.9 ? yn : pf.FaceNormal.Y > 0.9 ? yp : pf.FaceNormal.Z < -0.9 ? zn : zp;
                        fd.FamilyCreate.NewAlignment(side, rp.GetReference(), pf.Reference);
                    }
                }
            }
            // Đổi thử size rồi đo lại khối: tham số phải kéo đúng khối mới dùng
            fm.Set(pw, 700 / F); if (ph != null) fm.Set(ph, 420 / F); fm.Set(pt, 250 / F);
            fd.Regenerate();
            BoundingBoxXYZ bb = ex.get_BoundingBox(null);
            double gx = (bb.Max.X - bb.Min.X) * F, gy = (bb.Max.Y - bb.Min.Y) * F, gz = (bb.Max.Z - bb.Min.Z) * F;
            double cy0 = Math.Abs(bb.Max.Y + bb.Min.Y) * F, cz0 = Math.Abs(bb.Max.Z + bb.Min.Z) * F, cx0 = Math.Abs(bb.Max.X + bb.Min.X) * F;
            double tol = round ? 5 : 1;
            if (Math.Abs(gx - 250) > 1 || Math.Abs(gy - 700) > tol || Math.Abs(gz - (round ? 700 : 420)) > tol || cx0 > 1 || cy0 > 1 || cz0 > 1)
                throw new InvalidOperationException(string.Format("đổi size không theo tham số: {0:0}x{1:0}x{2:0}", gy, gz, gx));
        }

        private static void DiameterDimension1(Document fd, View v, Reference r, double rad, FamilyParameter p)
        {
            Dimension d = fd.FamilyCreate.NewDiameterDimension(v, r, new XYZ(0, rad * 0.7, rad * 0.7));
            d.FamilyLabel = p;
        }

        private static ReferencePlane Plane1(Document fd, XYZ a, XYZ b, View v) { return fd.FamilyCreate.NewReferencePlane(a, b, XYZ.BasisX, v); }

        private static ReferenceArray Refs(params Reference[] rs) { ReferenceArray a = new ReferenceArray(); foreach (Reference r in rs) a.Append(r); return a; }

        // =============================== TẠO LỖ ===============================
        private class Job { public OpeningHit H; public OpeningSize S; public double[] C, N; public string Key; public double Depth; }

        private static void Put(FamilyInstance fi, string name, double mm)
        {
            Parameter p = fi.LookupParameter(name);
            if (p == null || p.IsReadOnly || !p.Set(mm / F)) throw new InvalidOperationException("Family thiếu tham số " + name);
        }

        private static string FirstLine(string s) { if (string.IsNullOrEmpty(s)) return ""; int i = s.IndexOfAny(new char[] { '\r', '\n' }); return i > 0 ? s.Substring(0, i) : s; }

        private static void Fail(OpeningHit h, string why, OpeningBuildResult res)
        {
            h.Result = "Lỗi: " + FirstLine(why); h.ResultOk = false; res.Failed++;
            res.L(string.Format("LOI|{0} {1} x {2} (Id {3}, {4})|{5}", h.Run.Kind, h.Run.SizeText, h.HostName, h.HostIdText, h.Src.Name, why));
        }

        /// <summary>Đặt lỗ vào 1 file. cut = true: khối rỗng + cắt cấu kiện; false: khối lỗ chờ.</summary>
        private static int Place(Autodesk.Revit.ApplicationServices.Application app, Document doc, string rft, List<Job> jobs, bool cut, string okText, OpeningBuildResult res)
        {
            if (jobs.Count == 0) return 0;
            Dictionary<string, bool> bad = new Dictionary<string, bool>();
            Dictionary<Job, KeyValuePair<FamilySymbol, bool>> syms = new Dictionary<Job, KeyValuePair<FamilySymbol, bool>>();
            foreach (Job j in jobs)
            {
                try { bool pr; FamilySymbol s = Symbol(app, doc, rft, cut, j.S.Round, j.S.W, j.S.H, j.Depth, out pr, res, bad); syms[j] = new KeyValuePair<FamilySymbol, bool>(s, pr); }
                catch (Exception ex) { Fail(j.H, "Family lỗ: " + ex.Message, res); }
            }
            Dictionary<string, ElementId> olds = new Dictionary<string, ElementId>();
            foreach (OpeningTag.Rec r in OpeningTag.ReadAll(doc)) olds[r.Key] = r.Inst;
            List<Level> lv = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation).ToList();
            List<OpeningHit> done = new List<OpeningHit>(); int upd = 0;
            using (Transaction t = new Transaction(doc, cut ? "HDTOOL - Mở lỗ xuyên tường / dầm" : "HDTOOL - Đặt khối lỗ chờ"))
            {
                t.Start(); Quiet q = SetQuiet(t);
                foreach (Job j in jobs)
                {
                    KeyValuePair<FamilySymbol, bool> sy; if (!syms.TryGetValue(j, out sy)) continue;
                    using (SubTransaction st = new SubTransaction(doc))
                    {
                        st.Start();
                        try
                        {
                            ElementId old; bool had = olds.TryGetValue(j.Key, out old);
                            if (had) doc.Delete(old);
                            Element host = null;
                            if (cut)
                            {
                                host = doc.GetElement(j.H.HostUid);
                                if (host == null) throw new InvalidOperationException("Không còn thấy cấu kiện trong file");
                                if (!InstanceVoidCutUtils.CanBeCutWithVoid(host))
                                {
                                    Wall hw = host as Wall;
                                    if (hw != null && hw.IsStackedWallMember) host = doc.GetElement(hw.StackedWallOwnerId);
                                    if (host == null || !InstanceVoidCutUtils.CanBeCutWithVoid(host)) throw new InvalidOperationException("Revit không cho cắt cấu kiện này bằng khối rỗng");
                                }
                            }
                            if (!sy.Key.IsActive) { sy.Key.Activate(); doc.Regenerate(); }
                            XYZ c = new XYZ(j.C[0] / F, j.C[1] / F, j.C[2] / F);
                            Level l = lv.LastOrDefault(x => x.ProjectElevation <= c.Z + 1e-6) ?? lv.FirstOrDefault();
                            FamilyInstance fi = l != null ? doc.Create.NewFamilyInstance(c, sy.Key, l, StructuralType.NonStructural) : doc.Create.NewFamilyInstance(c, sy.Key, StructuralType.NonStructural);
                            if (sy.Value)
                            {
                                if (j.S.Round) Put(fi, PD, j.S.W); else { Put(fi, PW, j.S.W); Put(fi, PH, j.S.H); }
                                Put(fi, PT, j.Depth);
                            }
                            doc.Regenerate();
                            XYZ now = ((LocationPoint)fi.Location).Point;
                            if (now.DistanceTo(c) > 1e-5) ElementTransformUtils.MoveElement(doc, fi.Id, c - now);
                            double ang = Math.Atan2(j.N[1], j.N[0]);
                            if (Math.Abs(ang) > 1e-9) ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateUnbound(c, XYZ.BasisZ), ang);
                            doc.Regenerate();
                            now = ((LocationPoint)fi.Location).Point;
                            if (now.DistanceTo(c) > 0.5 / F) throw new InvalidOperationException("Khối lỗ không nằm đúng tâm ống");
                            if (cut)
                            {
                                InstanceVoidCutUtils.AddInstanceVoidCut(doc, host, fi);
                                doc.Regenerate();
                                if (!InstanceVoidCutUtils.InstanceVoidCutExists(host, fi)) throw new InvalidOperationException("Revit không cắt được cấu kiện");
                            }
                            Parameter cm = fi.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
                            if (cm != null && !cm.IsReadOnly)
                                cm.Set(string.Format("LỖ {0} | đáy {1} | {2} {3} | {4} | {5} Id {6}", j.S.Text, Signed(j.H.C[2] - j.H.LevelZ - j.S.H / 2), j.H.Run.Kind, j.H.Run.SizeText, j.H.HostName, j.H.Src.Name, j.H.HostIdText));
                            OpeningTag.Write(fi, j.Key, j.H.T, j.S.W, j.S.H, j.C, j.N);
                            st.Commit();
                            done.Add(j.H); if (had) upd++;
                        }
                        catch (Exception ex) { if (st.HasStarted() && !st.HasEnded()) st.RollBack(); Fail(j.H, ex.Message, res); }
                    }
                }
                if (done.Count == 0) { t.RollBack(); return 0; }
                if (t.Commit() != TransactionStatus.Committed)
                {
                    string why = q.Errors.Count > 0 ? string.Join(" / ", q.Errors.Distinct().ToArray()) : "Revit hủy lệnh";
                    foreach (OpeningHit h in done) Fail(h, why, res);
                    return 0;
                }
            }
            foreach (OpeningHit h in done) { h.Result = okText; h.ResultOk = true; }
            res.Updated += upd;
            return done.Count;
        }

        public static string Signed(double mm) { return (mm >= 0 ? "+" : "-") + OpeningSize.R(Math.Abs(mm)); }

        private static Job MakeJob(OpeningHit h, OpeningConfig cfg, bool inSource, string key)
        {
            Job j = new Job(); j.H = h; j.S = OpeningCalc.Size(h, cfg); j.Key = key;
            j.C = inSource ? h.Cs : h.C; j.N = inSource ? h.Ns : h.N; j.Depth = Math.Ceiling(h.T + 100 + 2 * h.ExtraDepth);
            return j;
        }

        /// <summary>Lý do không cắt được thẳng vào file link (rỗng = được). path = đường dẫn file.</summary>
        public static string LinkBlock(Autodesk.Revit.ApplicationServices.Application app, Document doc, ElementId linkTypeId, out string path)
        {
            path = "";
            RevitLinkType lt = doc.GetElement(linkTypeId) as RevitLinkType;
            if (lt == null) return "không thấy link";
            try
            {
                if (!lt.IsExternalFileReference()) return "link trên cloud";
                ModelPath mp = lt.GetExternalFileReference().GetAbsolutePath();
                if (mp == null || mp.ServerPath || mp.CloudPath) return "link nằm trên server / cloud";
                path = ModelPathUtils.ConvertModelPathToUserVisiblePath(mp);
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "không thấy file trên máy";
                if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) return "file chỉ đọc";
                BasicFileInfo bi = BasicFileInfo.Extract(path);
                if (bi.IsWorkshared) return "file workshared (nhiều người dùng chung)";
                if (bi.Format != app.VersionNumber) return "file lưu bằng Revit " + bi.Format;
                string full = Path.GetFullPath(path);
                foreach (Document d in app.Documents)
                    if (!d.IsLinked && !string.IsNullOrEmpty(d.PathName) && string.Equals(d.PathName, full, StringComparison.OrdinalIgnoreCase)) return "file đang mở trong Revit";
                return "";
            }
            catch (Exception ex) { return FirstLine(ex.Message); }
        }

        public static OpeningBuildResult Build(Autodesk.Revit.ApplicationServices.Application app, Document doc, string rft, List<OpeningHit> hits, OpeningConfig cfg)
        {
            OpeningBuildResult res = new OpeningBuildResult();
            res.L(string.Format(CultureInfo.InvariantCulture, "Revit {0} | mẫu {1} | hở {2}/{3}/{4} | bảo ôn {5} | {6} chỗ", app.VersionNumber, rft, cfg.Ox, cfg.Oy, cfg.Or, cfg.Insulation, hits.Count));
            foreach (OpeningHit h in hits) { h.Result = ""; h.ResultOk = false; }

            // File đang mở: cắt trực tiếp
            res.Cut = Place(app, doc, rft, hits.Where(h => !h.Src.IsLink).Select(h => MakeJob(h, cfg, false, h.BaseKey)).ToList(), true, "Đã cắt lỗ", res);

            // File link
            List<OpeningHit> boxes = new List<OpeningHit>();
            foreach (IGrouping<string, OpeningHit> g in hits.Where(h => h.Src.IsLink).GroupBy(h => h.Src.LinkTypeId.ToString()))
            {
                List<OpeningHit> l = g.ToList();
                if (!cfg.CutLink) { boxes.AddRange(l); continue; }
                string path, why = LinkBlock(app, doc, l[0].Src.LinkTypeId, out path);
                if (why.Length > 0) { res.L("LINK|" + l[0].Src.Name + "|không cắt được: " + why + " -> đặt khối lỗ chờ"); boxes.AddRange(l); continue; }
                CutLink(app, doc, rft, l, cfg, path, res);
            }
            res.Box = Place(app, doc, rft, boxes.Select(h => MakeJob(h, cfg, false, h.BoxKey)).ToList(), false, "Đã đặt khối lỗ chờ", res);
            res.L(string.Format("Cắt trực tiếp {0} | cắt vào link {1} | khối lỗ chờ {2} | cập nhật lỗ cũ {3} | lỗi {4}", res.Cut, res.LinkCut, res.Box, res.Updated, res.Failed));
            CadGasBuilder.WriteLog("MepOpening_build.log", string.Join("\r\n", res.Log.ToArray()));
            return res;
        }

        private static void CutLink(Autodesk.Revit.ApplicationServices.Application app, Document doc, string rft, List<OpeningHit> hits, OpeningConfig cfg, string path, OpeningBuildResult res)
        {
            // Dữ liệu file link hết hiệu lực sau khi gỡ: chuẩn bị xong hết trước
            List<Job> jobs = hits.GroupBy(h => h.BaseKey).Select(g => MakeJob(g.First(), cfg, true, g.Key)).ToList();
            RevitLinkType lt = (RevitLinkType)doc.GetElement(hits[0].Src.LinkTypeId);
            string bak;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HDTOOL", "Backup");
                Directory.CreateDirectory(dir);
                bak = Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".rvt");
                File.Copy(path, bak, false); res.Backup = dir;
            }
            catch (Exception ex) { foreach (OpeningHit h in hits) Fail(h, "Không sao lưu được file link nên không cắt: " + ex.Message, res); return; }

            int ok = 0; bool saved = false; Document ld = null; string err = null;
            try
            {
                lt.Unload(null);
                ld = app.OpenDocumentFile(path);
                ok = Place(app, ld, rft, jobs, true, "Đã cắt vào file link", res);
                if (ok > 0) { ld.Save(); saved = true; }
            }
            catch (Exception ex) { err = ex.Message; }
            finally
            {
                if (ld != null) { try { ld.Close(false); } catch (Exception ex) { res.L("LINK|đóng file: " + ex.Message); } }
                try
                {
                    LinkLoadResult lr = lt.Reload();
                    if (!LinkLoadResult.IsCodeSuccess(lr.LoadResult)) { res.L("LOI|Nạp lại link: " + lr.LoadResult); res.Note = "link chưa nạp lại được, vào Manage Links bấm Reload"; }
                }
                catch (Exception ex) { res.L("LOI|Nạp lại link " + Path.GetFileName(path) + ": " + ex.Message + ""); res.Note = "link chưa nạp lại được, vào Manage Links bấm Reload"; }
            }
            if (!saved)
            {
                foreach (Job j in jobs) if (j.H.ResultOk || j.H.Result.Length == 0) Fail(j.H, "File link chưa được lưu: " + (err ?? "không có lỗ nào cắt được"), res);
                return;
            }
            res.LinkCut += ok;
            foreach (Job j in jobs) foreach (OpeningHit h in hits) if (h != j.H && h.BaseKey == j.Key) { h.Result = j.H.Result; h.ResultOk = j.H.ResultOk; }
            res.L("LINK|" + path + "|cắt " + ok + " lỗ|sao lưu " + bak);
            // Đã cắt thật thì bỏ khối lỗ chờ cũ của đúng chỗ đó
            try
            {
                HashSet<string> okKeys = new HashSet<string>(hits.Where(h => h.ResultOk).Select(h => h.BoxKey));
                List<ElementId> del = OpeningTag.ReadAll(doc).Where(r => okKeys.Contains(r.Key)).Select(r => r.Inst).ToList();
                if (del.Count > 0) using (Transaction t = new Transaction(doc, "HDTOOL - Bỏ khối lỗ chờ đã cắt thật")) { t.Start(); SetQuiet(t); doc.Delete(del); t.Commit(); }
            }
            catch (Exception ex) { res.L("Bỏ khối lỗ chờ cũ: " + ex.Message); }
        }
    }
}
