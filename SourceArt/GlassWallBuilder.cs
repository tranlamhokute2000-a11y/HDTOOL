using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;

namespace HDTool
{
    /// <summary>Phần đụng Revit của Dựng Cửa Kính Mullion, dùng chung cho giao diện WebView2 và cửa sổ cũ.</summary>
    public class GlassWallBuilder
    {
        private const double MM = 304.8;
        private readonly Document _doc;
        public GlassWallBuilder(Document doc) { _doc = doc; }

        // ---------- Lựa chọn nhớ lại (GlassWall.txt) ----------
        private static string MemPath { get { return Path.Combine(HDToolWeb.MemDir, "GlassWall.txt"); } }

        public static Dictionary<string, string> LoadMem()
        {
            Dictionary<string, string> m = new Dictionary<string, string>();
            try
            {
                if (File.Exists(MemPath))
                    foreach (string l in File.ReadAllLines(MemPath, System.Text.Encoding.UTF8))
                    {
                        int i = l.IndexOf('='); if (i > 0) m[l.Substring(0, i)] = l.Substring(i + 1);
                    }
            }
            catch { }
            return m;
        }

        public static string Mem(string key, string def) { string v; return LoadMem().TryGetValue(key, out v) ? v : def; }

        public static void Remember(string key, string val)
        {
            try
            {
                Dictionary<string, string> m = LoadMem(); m[key] = val ?? "";
                Directory.CreateDirectory(Path.GetDirectoryName(MemPath));
                File.WriteAllLines(MemPath, m.Select(kv => kv.Key + "=" + kv.Value).ToArray(), System.Text.Encoding.UTF8);
            }
            catch { }
        }

        // ---------- Tên, loại cửa ----------
        public static string SymName(FamilySymbol s) { return s.FamilyName + " : " + s.Name; }

        public static string MulName(MullionType m) { return m.FamilyName + " : " + m.Name; }

        public static bool CatIs(FamilySymbol s, BuiltInCategory c)
        {
            return s.Category != null && s.Category.Id.Equals(new ElementId(c));
        }

        /// <summary>Loại đặt được vào ô Curtain Wall: cửa / cửa sổ / panel family có sẵn trong dự án (Door-Curtain-Wall, Dbl Glass, Spider Panel...).</summary>
        public static bool IsCurtainDoor(FamilySymbol s)
        {
            bool door = CatIs(s, BuiltInCategory.OST_Doors), panel = CatIs(s, BuiltInCategory.OST_CurtainWallPanels), win = CatIs(s, BuiltInCategory.OST_Windows);
            if (!door && !panel && !win) return false;
            try { if (s.Family != null && s.Family.IsCurtainPanelFamily) return true; } catch { }
            if (panel) return true;
            string n = (s.FamilyName ?? "").ToUpperInvariant();
            return n.Contains("CURTAIN") || n.Contains("STOREFRONT");
        }

        public static bool IsDoubleDoor(string name)
        {
            string n = (name ?? "").ToUpperInvariant();
            return n.Contains("DOUBLE") || n.Contains("2 CÁNH") || n.Contains("HAI CÁNH") || n.Contains("DBL");
        }

        public static bool ParseKey(string k, out int i, out int j)
        {
            i = j = -1;
            string[] p = (k ?? "").Split(',');
            return p.Length == 2 && int.TryParse(p[0], out i) && int.TryParse(p[1], out j) && i >= 0 && j >= 0;
        }

        // ---------- Nạp family cửa ----------
        private class LoadOpts : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues) { overwriteParameterValues = false; return true; }
            public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
            { source = FamilySource.Family; overwriteParameterValues = false; return true; }
        }

        private static void FindRfa(string dir, List<string> found, int depth)
        {
            if (depth > 8 || found.Count > 40) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.rfa"))
                {
                    string n = Path.GetFileNameWithoutExtension(f).ToUpperInvariant().Replace('_', '-').Replace(' ', '-');
                    if (n.Contains("CURTAIN-WALL") && n.Contains("DOOR")) found.Add(f);
                }
                foreach (string d in Directory.GetDirectories(dir)) FindRfa(d, found, depth + 1);
            }
            catch { }
        }

        /// <summary>File cửa Curtain Wall chưa có trong dự án. want: true = 2 cánh, false = 1 cánh, null = tất cả.</summary>
        public List<string> Library(bool? wantDouble, List<FamilySymbol> have0)
        {
            List<string> roots = new List<string>();
            try { foreach (string d in Directory.GetDirectories(@"C:\ProgramData\Autodesk", "RVT *")) roots.Add(Path.Combine(d, "Libraries")); } catch { }
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HDTOOL", "Families"));
            string last = Mem("RFA_DIR", null); if (!string.IsNullOrEmpty(last)) roots.Add(last);
            List<string> found = new List<string>();
            foreach (string r in roots) if (Directory.Exists(r)) FindRfa(r, found, 0);
            bool metric = true;
            try { metric = _doc.DisplayUnitSystem == DisplayUnit.METRIC; } catch { }
            HashSet<string> have = new HashSet<string>(have0.Select(s => s.FamilyName.ToUpperInvariant()));
            return found
                .Where(f => !have.Contains(Path.GetFileNameWithoutExtension(f).ToUpperInvariant()))
                .Where(f => wantDouble == null || IsDoubleDoor(Path.GetFileName(f)) == wantDouble.Value)
                .GroupBy(f => Path.GetFileNameWithoutExtension(f).ToUpperInvariant().TrimStart('M', '_'))
                .Select(g => g.OrderBy(f => (Path.GetFileName(f).StartsWith("M_", StringComparison.OrdinalIgnoreCase) == metric) ? 0 : 1).First())
                .ToList();
        }

        public void Load(List<string> files, List<string> ok, List<string> bad)
        {
            using (Transaction t = new Transaction(_doc, "HDTOOL - Nạp cửa kính"))
            {
                t.Start();
                foreach (string f in files)
                {
                    Family fam = null;
                    try { _doc.LoadFamily(f, new LoadOpts(), out fam); } catch { }
                    if (fam == null)
                    {
                        string n = Path.GetFileNameWithoutExtension(f);
                        fam = new FilteredElementCollector(_doc).OfClass(typeof(Family)).Cast<Family>().FirstOrDefault(x => x.Name == n);
                    }
                    bool cw = false;
                    if (fam != null)
                        foreach (ElementId sid in fam.GetFamilySymbolIds())
                        {
                            FamilySymbol s = _doc.GetElement(sid) as FamilySymbol;
                            if (s != null && IsCurtainDoor(s)) cw = true;
                        }
                    (cw ? ok : bad).Add(Path.GetFileName(f));
                }
                t.Commit();
            }
        }

        // ---------- Dựng vách ----------
        private class WarnSwallower : IFailuresPreprocessor
        {
            public FailureProcessingResult PreprocessFailures(FailuresAccessor a)
            {
                foreach (FailureMessageAccessor f in a.GetFailureMessages())
                    if (f.GetSeverity() == FailureSeverity.Warning) a.DeleteWarning(f);
                return FailureProcessingResult.Continue;
            }
        }

        private static Parameter Bip(Element e, string name)
        {
            BuiltInParameter b;
            if (Enum.TryParse(name, out b)) { try { return e.get_Parameter(b); } catch { } }
            return null;
        }

        private static void SetInt(Element e, string bip, string uiName, int v)
        {
            Parameter p = Bip(e, bip);
            if (p == null && uiName != null) p = e.LookupParameter(uiName);
            if (p != null && !p.IsReadOnly) { try { p.Set(v); } catch { } }
        }

        private static void SetId(Element e, string bip, ElementId id)
        {
            Parameter p = Bip(e, bip);
            if (p != null && !p.IsReadOnly) { try { p.Set(id); } catch { } }
        }

        private WallType EnsureType(WallType baseType, MullionType mul)
        {
            string name = "HDTOOL Vách Kính - " + baseType.Name + " - " + (mul != null ? mul.Name : "Không đố");
            WallType wt = new FilteredElementCollector(_doc).OfClass(typeof(WallType)).Cast<WallType>().FirstOrDefault(t => t.Name == name);
            if (wt == null) wt = baseType.Duplicate(name) as WallType;
            SetInt(wt, "SPACING_LAYOUT_VERT", null, 0);
            SetInt(wt, "SPACING_LAYOUT_HORIZ", null, 0);
            SetInt(wt, "ALLOW_AUTO_EMBED", "Automatically Embed", 1);
            ElementId mid = mul != null ? mul.Id : ElementId.InvalidElementId;
            foreach (string b in new string[] { "AUTO_MULLION_INTERIOR_GRID1", "AUTO_MULLION_INTERIOR_GRID2", "AUTO_MULLION_BORDER1_GRID1",
                "AUTO_MULLION_BORDER2_GRID1", "AUTO_MULLION_BORDER1_GRID2", "AUTO_MULLION_BORDER2_GRID2" })
                SetId(wt, b, mid);
            return wt;
        }

        private static bool IsVertical(CurtainGridLine gl)
        {
            Curve c = gl.FullCurve;
            XYZ d = (c.GetEndPoint(1) - c.GetEndPoint(0)).Normalize();
            return Math.Abs(d.Z) > 0.9;
        }

        /// <summary>Thêm đường lưới đứng / ngang; tự dò cờ U/V của Revit (kiểm tra phương đường vừa tạo).</summary>
        private CurtainGridLine AddLine(CurtainGrid cg, XYZ pt, bool wantVertical, ref int vertFlag)
        {
            bool flag = vertFlag < 0 ? !wantVertical : (vertFlag == 1) == wantVertical;
            CurtainGridLine gl = cg.AddGridLine(flag, pt, false);
            if (gl != null && vertFlag < 0)
            {
                bool v = IsVertical(gl);
                if (v == wantVertical) vertFlag = (flag == wantVertical) ? 1 : 0;
                else
                {
                    _doc.Delete(gl.Id);
                    gl = cg.AddGridLine(!flag, pt, false);
                    vertFlag = (!flag == wantVertical) ? 1 : 0;
                }
            }
            return gl;
        }

        private void EnsureMullions(CurtainGrid cg, MullionType mul)
        {
            if (mul == null) return;
            List<XYZ> mids = new List<XYZ>();
            foreach (ElementId id in cg.GetMullionIds())
            {
                Mullion m = _doc.GetElement(id) as Mullion;
                Curve c = m != null ? m.LocationCurve : null;
                if (c != null) mids.Add(c.Evaluate(0.5, true));
            }
            List<ElementId> lines = new List<ElementId>(cg.GetUGridLineIds()); lines.AddRange(cg.GetVGridLineIds());
            foreach (ElementId id in lines)
            {
                CurtainGridLine gl = _doc.GetElement(id) as CurtainGridLine;
                if (gl == null) continue;
                Curve full = gl.FullCurve;
                if (mids.Any(p => full.Distance(p) < 0.01)) continue;
                try
                {
                    CurveArray segs = gl.AllSegmentCurves;
                    if (segs != null && segs.Size > 0) gl.AddMullions(segs.get_Item(0), mul, false);
                }
                catch { }
            }
        }

        /// <summary>
        /// Bỏ đoạn lưới đứng tại vị trí xMm (dọc vách) ở hàng có cao độ giữa zMidMm: xóa đố trên đoạn đó rồi RemoveSegment,
        /// để 2 ô 2 bên nhập thành 1 Panel (cho cửa 2 cánh gộp 2 ô).
        /// </summary>
        private bool RemoveSegment(CurtainGrid cg, XYZ a, XYZ dir, double zb, double xMm, double zMidMm)
        {
            List<ElementId> ids = new List<ElementId>(cg.GetUGridLineIds()); ids.AddRange(cg.GetVGridLineIds());
            foreach (ElementId id in ids)
            {
                CurtainGridLine gl = _doc.GetElement(id) as CurtainGridLine;
                if (gl == null || !IsVertical(gl)) continue;
                XYZ p0 = gl.FullCurve.GetEndPoint(0);
                if (Math.Abs(new XYZ(p0.X - a.X, p0.Y - a.Y, 0).DotProduct(dir) * MM - xMm) > 5) continue;
                CurveArray segs = gl.ExistingSegmentCurves;
                if (segs == null) return false;
                foreach (Curve seg in segs)
                {
                    double z0 = (Math.Min(seg.GetEndPoint(0).Z, seg.GetEndPoint(1).Z) - zb) * MM, z1 = (Math.Max(seg.GetEndPoint(0).Z, seg.GetEndPoint(1).Z) - zb) * MM;
                    if (zMidMm < z0 || zMidMm > z1) continue;
                    // Xóa đố nằm trên đoạn này trước
                    foreach (ElementId mid in cg.GetMullionIds())
                    {
                        Mullion mu = _doc.GetElement(mid) as Mullion;
                        Curve mc = mu != null ? mu.LocationCurve : null;
                        if (mc == null || seg.Distance(mc.Evaluate(0.5, true)) > 0.01) continue;
                        try { mu.Pinned = false; _doc.Delete(mid); } catch { }
                    }
                    try { gl.RemoveSegment(seg); return true; } catch { return false; }
                }
                return false;
            }
            return false;
        }

        /// <summary>Dựng vách trong một Transaction. Kích thước tính bằng mm, start / dir theo feet.</summary>
        public string Create(WallType baseType, MullionType mul, List<double> xs, List<double> zs, Dictionary<string, FamilySymbol> doors, Dictionary<string, int> spans,
            XYZ start, XYZ dir, ElementId levelId, ElementId hostId, double L, double H, double B, out bool warn, out ElementId built)
        {
            string msg = null; warn = false; built = ElementId.InvalidElementId;
            double Lf = L / MM, Hf = H / MM, Bf = B / MM;
            try
            {
                using (Transaction t = new Transaction(_doc, "HDTOOL - Dựng vách kính"))
                {
                    t.Start();
                    FailureHandlingOptions fo = t.GetFailureHandlingOptions(); fo.SetFailuresPreprocessor(new WarnSwallower()); t.SetFailureHandlingOptions(fo);

                    WallType wt = EnsureType(baseType, mul);
                    Level lv = _doc.GetElement(levelId) as Level;
                    double z0 = lv != null ? lv.ProjectElevation : 0;
                    XYZ a = new XYZ(start.X, start.Y, z0);
                    Line line = Line.CreateBound(a, a + dir * Lf);
                    Wall w = Wall.Create(_doc, line, wt.Id, levelId, Hf, Bf, false, false);
                    _doc.Regenerate();
                    CurtainGrid cg = w.CurtainGrid;
                    if (cg == null) throw new Exception("Loại tường đã chọn không phải Curtain Wall.");
                    BoundingBoxXYZ bb = w.get_BoundingBox(null);
                    double zb = bb != null ? bb.Min.Z : z0 + Bf;

                    int vertFlag = -1, nU = 0, nV = 0, fail = 0;
                    for (int i = 1; i < xs.Count - 1; i++)
                    {
                        try { if (AddLine(cg, a + dir * (xs[i] / MM) + XYZ.BasisZ * (zb - a.Z + Hf / 2), true, ref vertFlag) != null) nU++; else fail++; }
                        catch { fail++; }
                    }
                    for (int j = 1; j < zs.Count - 1; j++)
                    {
                        try { if (AddLine(cg, a + dir * (Lf / 2) + XYZ.BasisZ * (zb - a.Z + zs[j] / MM), false, ref vertFlag) != null) nV++; else fail++; }
                        catch { fail++; }
                    }
                    _doc.Regenerate();
                    EnsureMullions(cg, mul);
                    _doc.Regenerate();

                    // Cửa 2 cánh gộp 2 ô: bỏ đoạn lưới đứng (và đố) giữa 2 ô ở hàng đó -> 2 Panel nhập làm 1
                    int mergeFail = 0;
                    foreach (KeyValuePair<string, int> sp in spans)
                    {
                        int i, j;
                        if (sp.Value != 2 || !doors.ContainsKey(sp.Key) || !ParseKey(sp.Key, out i, out j) || i + 2 >= xs.Count) continue;
                        if (!RemoveSegment(cg, a, dir, zb, xs[i + 1], (zs[j] + zs[j + 1]) / 2)) mergeFail++;
                    }
                    if (spans.Count > 0) _doc.Regenerate();

                    // Ánh xạ Panel -> cửa: tâm Panel trùng tâm vùng cửa (dọc vách + cao độ) thì thay bằng cửa đi
                    int nd = 0, ndFail = 0;
                    List<KeyValuePair<ElementId, FamilySymbol>> todo = new List<KeyValuePair<ElementId, FamilySymbol>>();
                    List<KeyValuePair<ElementId, double[]>> pcs = new List<KeyValuePair<ElementId, double[]>>();
                    foreach (ElementId pid in cg.GetPanelIds())
                    {
                        Element pe = _doc.GetElement(pid);
                        BoundingBoxXYZ pb = pe != null ? pe.get_BoundingBox(null) : null;
                        if (pb == null) continue;
                        XYZ c = (pb.Min + pb.Max) / 2;
                        pcs.Add(new KeyValuePair<ElementId, double[]>(pid, new double[] { new XYZ(c.X - a.X, c.Y - a.Y, 0).DotProduct(dir) * MM, (c.Z - zb) * MM }));
                    }
                    foreach (KeyValuePair<string, FamilySymbol> d in doors)
                    {
                        int i, j; if (!ParseKey(d.Key, out i, out j)) continue;
                        int sn; if (!spans.TryGetValue(d.Key, out sn)) sn = 1;
                        if (i + sn >= xs.Count || j + 1 >= zs.Count) continue;
                        double cx = (xs[i] + xs[i + sn]) / 2, cz = (zs[j] + zs[j + 1]) / 2;
                        double tol = Math.Min(xs[i + 1] - xs[i], zs[j + 1] - zs[j]) / 3;
                        ElementId best = null; double bd = double.MaxValue;
                        foreach (KeyValuePair<ElementId, double[]> p in pcs)
                        {
                            double dd = Math.Max(Math.Abs(p.Value[0] - cx), Math.Abs(p.Value[1] - cz));
                            if (dd < tol && dd < bd) { bd = dd; best = p.Key; }
                        }
                        if (best != null) todo.Add(new KeyValuePair<ElementId, FamilySymbol>(best, d.Value));
                    }
                    foreach (KeyValuePair<ElementId, FamilySymbol> kv in todo)
                    {
                        try
                        {
                            if (!kv.Value.IsActive) { kv.Value.Activate(); _doc.Regenerate(); }
                            Element pe = _doc.GetElement(kv.Key);
                            try { pe.Pinned = false; } catch { }
                            pe.ChangeTypeId(kv.Value.Id);
                            nd++;
                        }
                        catch { ndFail++; }
                    }
                    _doc.Regenerate();

                    string embed = "";
                    if (hostId != ElementId.InvalidElementId)
                    {
                        Wall host = _doc.GetElement(hostId) as Wall;
                        bool ok = false;
                        try { ok = host != null && host.FindInserts(true, false, true, true).Contains(w.Id); } catch { }
                        embed = ok ? ", đã khoét vào tường" : ". Revit chưa tự khoét tường, kiểm tra lại tường chủ";
                        if (!ok) warn = true;
                    }
                    t.Commit();
                    built = w.Id;
                    int nMerge = spans.Count(x => x.Value == 2 && doors.ContainsKey(x.Key)) - mergeFail;
                    int bad = fail + ndFail + (doors.Count - todo.Count);
                    msg = string.Format("Đã dựng vách kính Id {0}, {1} đố đứng, {2} đố ngang, {3} cửa đi{4}{5}{6}", w.Id, nU, nV, nd,
                        nMerge > 0 ? " (" + nMerge + " cửa gộp 2 ô)" : "", embed,
                        (bad > 0 ? ". " + bad + " mục không dựng được" : "") + (mergeFail > 0 ? ". " + mergeFail + " chỗ không bỏ được đố giữa" : ""));
                    if (bad + mergeFail > 0) warn = true;
                }
            }
            catch (Exception ex) { msg = "Lỗi dựng vách kính: " + ex.Message; warn = true; }
            return msg;
        }
    }
}
