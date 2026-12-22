using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;

namespace HDTool
{
    /// <summary>Độ hở mỗi bên (mm) nhập trên form.</summary>
    public class OpeningConfig
    {
        public double Ox = 50, Oy = 50, Or = 25;
        public bool Insulation = true;
        public bool CutLink;
    }

    /// <summary>1 ống gió / ống nước / máng cáp thẳng. Kích thước ngoài, mm, đã quy về bề ngang / bề đứng thật.</summary>
    public class OpeningRun
    {
        public ElementId Id = ElementId.InvalidElementId;
        public string Uid = "", Kind = "", SizeText = "";
        public bool Round;
        public double W, H, Ins;
        public Line Axis;
    }

    /// <summary>File chứa cấu kiện: file đang mở hoặc 1 link.</summary>
    public class OpeningSource
    {
        public string Name = "";
        public Document Doc;
        public Transform T = Transform.Identity;
        public ElementId LinkInstId = ElementId.InvalidElementId, LinkTypeId = ElementId.InvalidElementId;
        public string LinkInstUid = "";
        public bool IsLink { get { return LinkInstId != ElementId.InvalidElementId; } }
    }

    /// <summary>1 chỗ ống xuyên tường / dầm. Độ dài mm; C, N theo tọa độ file đang mở; Cs, Ns theo tọa độ file chứa cấu kiện.</summary>
    public class OpeningHit
    {
        public OpeningRun Run;
        public OpeningSource Src;
        public string HostUid = "", HostName = "", HostType = "", HostIdText = "";
        public bool Beam;
        public int K;
        public double T, AngDeg, Slope, BeamH, BeamDz, LevelZ;
        public double[] C, N, Cs, Ns;
        public double ExtraDepth;
        public string Block = "", Ask = "", Overlap = "";
        public double? OxOv, OyOv;
        public bool? Check;
        public string Result = ""; public bool ResultOk;
        public bool HasOld; public double OldW, OldH; public double[] OldC;

        public string BaseKey { get { return Run.Uid + "|" + HostUid + "|" + K.ToString(CultureInfo.InvariantCulture); } }
        public string BoxKey { get { return BaseKey + "|" + (Src != null ? Src.LinkInstUid : ""); } }
    }

    public struct OpeningSize
    {
        public double W, H, Ox, Oy;
        public bool Round;
        public string Text { get { return Round ? "D" + R(W) : R(W) + "x" + R(H); } }
        public static string R(double v) { return Math.Round(v).ToString("0", CultureInfo.InvariantCulture); }
    }

    /// <summary>Phần tính thuần số, chạy thử được ngoài Revit.</summary>
    public static class OpeningCalc
    {
        public const double MaxAngle = 60;       // xiên hơn = coi như chạy dọc trong cấu kiện
        public const double BeamRatio = 1.0 / 3; // lỗ cao hơn 1/3 dầm -> cần kết cấu duyệt
        public const double BeamEdge = 100;      // mép lỗ cách mép dầm (mm)

        /// <summary>Lỗ vuông góc mặt cấu kiện dày t; ống xiên ang (độ) trên mặt bằng, dốc slope -> nới đủ để độ hở vẫn đúng.</summary>
        public static OpeningSize Size(bool round, double w, double h, double ins, double t, double angDeg, double slope, double ox, double oy)
        {
            double a = Math.Min(Math.Abs(angDeg), MaxAngle) * Math.PI / 180, c = Math.Cos(a), tg = Math.Tan(a);
            double run = t / c, k = Math.Sqrt(1 + slope * slope);
            double nw = (w + 2 * ins) / c + t * tg, nh = (h + 2 * ins) * k + run * Math.Abs(slope);
            OpeningSize s = new OpeningSize(); s.Round = round;
            if (round) { s.Ox = ox; s.Oy = ox; s.W = s.H = Math.Max(nw, nh) + 2 * ox; }
            else { s.Ox = ox; s.Oy = oy; s.W = nw + 2 * ox; s.H = nh + 2 * oy; }
            return s;
        }

        public static OpeningSize Size(OpeningHit h, OpeningConfig cfg)
        {
            OpeningRun r = h.Run;
            double ox = h.OxOv ?? (r.Round ? cfg.Or : cfg.Ox), oy = h.OyOv ?? cfg.Oy;
            return Size(r.Round, r.W, r.H, cfg.Insulation ? r.Ins : 0, h.T, h.AngDeg, h.Slope, ox, oy);
        }

        /// <summary>Lý do cần người dùng xem lại (rỗng = tự tích).</summary>
        public static string Warn(OpeningHit h, OpeningSize s)
        {
            if (h.Block.Length > 0) return h.Block;
            if (h.Ask.Length > 0) return h.Ask;
            if (h.Beam && h.BeamH > 0)
            {
                if (s.H > h.BeamH * BeamRatio + 0.5) return "Lỗ cao hơn 1/3 dầm, cần kết cấu duyệt";
                if (h.BeamH / 2 - Math.Abs(h.BeamDz) - s.H / 2 < BeamEdge - 0.5) return "Sát mép dầm, cần kết cấu duyệt";
            }
            return h.Overlap;
        }

        /// <summary>Lỗ cũ đã đúng size và đúng chỗ.</summary>
        public static bool SameAsOld(OpeningHit h, OpeningSize s)
        {
            if (!h.HasOld || h.OldC == null) return false;
            double dx = h.OldC[0] - h.C[0], dy = h.OldC[1] - h.C[1], dz = h.OldC[2] - h.C[2];
            double dn = dx * h.N[0] + dy * h.N[1];                          // lệch dọc trục lỗ không tính
            double du = Math.Sqrt(Math.Max(0, dx * dx + dy * dy - dn * dn));
            return Math.Abs(h.OldW - s.W) < 1 && Math.Abs(h.OldH - s.H) < 1 && du < 1 && Math.Abs(dz) < 1;
        }

        public static void MarkOverlaps(IList<OpeningHit> hits, OpeningConfig cfg)
        {
            foreach (OpeningHit h in hits) h.Overlap = "";
            foreach (IGrouping<string, OpeningHit> g in hits.Where(x => x.Block.Length == 0).GroupBy(x => x.HostUid + "|" + (x.Src != null ? x.Src.LinkInstUid : "")))
            {
                List<OpeningHit> l = g.ToList();
                for (int i = 0; i < l.Count; i++)
                    for (int j = i + 1; j < l.Count; j++)
                    {
                        OpeningHit a = l[i], b = l[j];
                        OpeningSize sa = Size(a, cfg), sb = Size(b, cfg);
                        double du = Math.Abs(-(a.C[0] - b.C[0]) * a.N[1] + (a.C[1] - b.C[1]) * a.N[0]), dz = Math.Abs(a.C[2] - b.C[2]);
                        bool hit = sa.Round && sb.Round ? Math.Sqrt(du * du + dz * dz) < (sa.W + sb.W) / 2 : du < (sa.W + sb.W) / 2 && dz < (sa.H + sb.H) / 2;
                        if (hit) { a.Overlap = "Lỗ đè lên lỗ bên cạnh"; b.Overlap = a.Overlap; }
                    }
            }
        }
    }

    /// <summary>Dấu gắn trên lỗ do tool tạo, để lần sau cập nhật thay vì sinh thêm.</summary>
    public static class OpeningTag
    {
        private static readonly Guid Id = new Guid("5b0a3c1e-7a52-4a0d-9a56-3f0c6d1e8b47");

        public class Rec { public ElementId Inst; public string Key; public double T, W, H; public double[] C, N; }

        private static Schema Get()
        {
            Schema s = Schema.Lookup(Id);
            if (s != null) return s;
            SchemaBuilder b = new SchemaBuilder(Id);
            b.SetReadAccessLevel(AccessLevel.Public); b.SetWriteAccessLevel(AccessLevel.Public);
            b.SetSchemaName("HDTOOL_MepOpening");
            b.AddSimpleField("Data", typeof(string));
            return b.Finish();
        }

        private static string S(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        public static void Write(Element e, string key, double t, double w, double h, double[] c, double[] n)
        {
            Schema s = Get(); Entity en = new Entity(s);
            en.Set<string>(s.GetField("Data"), string.Join(";", new string[] { key, S(t), S(w), S(h), S(c[0]), S(c[1]), S(c[2]),
                n[0].ToString("R", CultureInfo.InvariantCulture), n[1].ToString("R", CultureInfo.InvariantCulture) }));
            e.SetEntity(en);
        }

        public static List<Rec> ReadAll(Document doc)
        {
            List<Rec> r = new List<Rec>();
            Schema s = Schema.Lookup(Id); if (s == null) return r;
            foreach (Element e in new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).WherePasses(new ExtensibleStorageFilter(Id)))
            {
                try
                {
                    string[] p = e.GetEntity(s).Get<string>(s.GetField("Data")).Split(';');
                    if (p.Length < 9) continue;
                    double[] v = p.Skip(1).Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    XYZ now = e.Location is LocationPoint ? ((LocationPoint)e.Location).Point : null;
                    double[] c = now != null ? new double[] { now.X * MepOpeningService.F, now.Y * MepOpeningService.F, now.Z * MepOpeningService.F } : new double[] { v[3], v[4], v[5] };
                    r.Add(new Rec { Inst = e.Id, Key = p[0], T = v[0], W = v[1], H = v[2], C = c, N = new double[] { v[6], v[7], 0 } });
                }
                catch { }
            }
            return r;
        }
    }

    /// <summary>Quét ống và tìm chỗ xuyên tường / dầm trong file đang mở + các file link.</summary>
    public static class MepOpeningService
    {
        public const double F = 304.8;

        public static bool IsRun(Element e) { return e is Duct || e is Pipe || e is CableTray; }

        public static List<OpeningRun> ReadRuns(Document doc, IEnumerable<ElementId> ids)
        {
            List<OpeningRun> l = new List<OpeningRun>();
            foreach (ElementId id in ids)
            {
                try
                {
                    MEPCurve m = doc.GetElement(id) as MEPCurve;
                    if (m == null || !IsRun(m)) continue;
                    LocationCurve lc = m.Location as LocationCurve; Line ln = lc != null ? lc.Curve as Line : null;
                    if (ln == null || !ln.IsBound) continue;
                    OpeningRun r = new OpeningRun(); r.Id = id; r.Uid = m.UniqueId; r.Axis = ln;
                    Connector cn = null;
                    if (m.ConnectorManager != null)
                        foreach (Connector c in m.ConnectorManager.Connectors) if (c.ConnectorType == ConnectorType.End) { cn = c; break; }
                    Pipe p = m as Pipe;
                    if (p != null)
                    {
                        r.Kind = "Ống nước"; r.Round = true;
                        double dn = p.Diameter * F, od = dn;
                        Parameter op = p.get_Parameter(BuiltInParameter.RBS_PIPE_OUTER_DIAMETER);
                        if (op != null && op.AsDouble() > 0) od = op.AsDouble() * F;
                        r.W = r.H = od;
                        r.SizeText = Math.Abs(od - dn) < 0.6 ? "D" + OpeningSize.R(od) : "DN" + OpeningSize.R(dn) + " (D" + OpeningSize.R(od) + ")";
                    }
                    else if (m is Duct && cn != null && cn.Shape == ConnectorProfileType.Round)
                    {
                        r.Kind = "Ống gió"; r.Round = true; r.W = r.H = cn.Radius * 2 * F; r.SizeText = "D" + OpeningSize.R(r.W);
                    }
                    else
                    {
                        r.Kind = m is Duct ? "Ống gió" : "Máng cáp";
                        double w = m.Width * F, h = m.Height * F;
                        r.SizeText = OpeningSize.R(w) + "x" + OpeningSize.R(h);
                        // Ống xoay quanh tim: quy về bề ngang / bề đứng thật (bao ngoài)
                        double xz = 0, yz = 1;
                        if (cn != null)
                        {
                            xz = Math.Abs(cn.CoordinateSystem.BasisX.Z); yz = Math.Abs(cn.CoordinateSystem.BasisY.Z);
                            double q = Math.Sqrt(xz * xz + yz * yz);
                            if (q > 1e-3) { xz /= q; yz /= q; } else { xz = 0; yz = 1; }
                        }
                        r.W = w * yz + h * xz; r.H = w * xz + h * yz;
                    }
                    if (!(m is CableTray))
                    {
                        Parameter ip = m.get_Parameter(BuiltInParameter.RBS_REFERENCE_INSULATION_THICKNESS);
                        if (ip != null && ip.StorageType == StorageType.Double) r.Ins = Math.Max(0, ip.AsDouble() * F);
                    }
                    l.Add(r);
                }
                catch { }
            }
            return l;
        }

        public static List<OpeningSource> Sources(Document doc)
        {
            List<OpeningSource> l = new List<OpeningSource>();
            l.Add(new OpeningSource { Name = "File đang mở", Doc = doc });
            foreach (RevitLinkInstance li in new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>())
            {
                try
                {
                    Document ld = li.GetLinkDocument(); if (ld == null) continue;     // link đang gỡ
                    RevitLinkType lt = doc.GetElement(li.GetTypeId()) as RevitLinkType;
                    if (lt == null || lt.IsNestedLink) continue;
                    string n = lt.Name;
                    int same = l.Count(x => x.LinkTypeId == lt.Id);
                    l.Add(new OpeningSource { Name = same > 0 ? n + " (" + (same + 1) + ")" : n, Doc = ld, T = li.GetTotalTransform(), LinkInstId = li.Id, LinkTypeId = lt.Id, LinkInstUid = li.UniqueId });
                }
                catch { }
            }
            return l;
        }

        private class Host { public Element E; public XYZ Min, Max; public List<Solid> Solids; public bool Beam; }

        private static List<Host> Hosts(Document d)
        {
            List<Host> l = new List<Host>();
            List<Element> es = new List<Element>();
            es.AddRange(new FilteredElementCollector(d).OfClass(typeof(Wall)));
            es.AddRange(new FilteredElementCollector(d).OfClass(typeof(FamilyInstance)).OfCategory(BuiltInCategory.OST_StructuralFraming));
            foreach (Element e in es)
            {
                try
                {
                    Wall w = e as Wall;
                    if (w != null && (w.WallType.Kind == WallKind.Curtain || w.WallType.Kind == WallKind.Stacked)) continue;   // tường xếp tầng: xét từng tường con
                    if (e.DemolishedPhaseId != null && e.DemolishedPhaseId != ElementId.InvalidElementId) continue;
                    BoundingBoxXYZ b = e.get_BoundingBox(null); if (b == null) continue;
                    l.Add(new Host { E = e, Min = b.Min, Max = b.Max, Beam = w == null });
                }
                catch { }
            }
            return l;
        }

        private static void Collect(GeometryElement ge, List<Solid> l)
        {
            if (ge == null) return;
            foreach (GeometryObject o in ge)
            {
                Solid s = o as Solid;
                if (s != null) { if (s.Faces.Size > 0 && s.Volume > 1e-9) l.Add(s); continue; }
                GeometryInstance gi = o as GeometryInstance;
                if (gi != null) Collect(gi.GetInstanceGeometry(), l);
            }
        }

        private static XYZ Flat(XYZ v) { XYZ f = new XYZ(v.X, v.Y, 0); return f.GetLength() < 1e-6 ? null : f.Normalize(); }

        private static XYZ NormalOf(Host h, XYZ at)
        {
            LocationCurve lc = h.E.Location as LocationCurve;
            Wall w = h.E as Wall;
            if (w != null)
            {
                Arc a = lc != null ? lc.Curve as Arc : null;
                return Flat(a != null ? at - a.Center : w.Orientation);
            }
            XYZ d = null;
            if (lc != null) { Curve c = lc.Curve; try { d = c is Line ? ((Line)c).Direction : c.ComputeDerivatives(c.Project(at).Parameter, false).BasisX; } catch { d = c.GetEndPoint(1) - c.GetEndPoint(0); } }
            else { FamilyInstance fi = h.E as FamilyInstance; if (fi != null) d = fi.GetTransform().BasisX; }
            d = d != null ? Flat(d) : null;
            return d == null ? null : new XYZ(-d.Y, d.X, 0);
        }

        private static double[] A(XYZ p, double k) { return new double[] { p.X * k, p.Y * k, p.Z * k }; }

        public static List<OpeningHit> Find(Document doc, List<OpeningRun> runs, List<OpeningSource> sources, double levelZmm, List<string> log)
        {
            List<OpeningHit> res = new List<OpeningHit>();
            Options opt = new Options(); opt.DetailLevel = ViewDetailLevel.Fine; opt.ComputeReferences = false; opt.IncludeNonVisibleObjects = false;
            SolidCurveIntersectionOptions sco = new SolidCurveIntersectionOptions();
            Dictionary<string, OpeningTag.Rec> hostRecs = Index(OpeningTag.ReadAll(doc));

            foreach (OpeningSource src in sources)
            {
                List<Host> hosts;
                try { hosts = Hosts(src.Doc); } catch (Exception ex) { log.Add(src.Name + ": " + ex.Message); continue; }
                Dictionary<string, OpeningTag.Rec> srcRecs = src.IsLink ? Index(OpeningTag.ReadAll(src.Doc)) : hostRecs;
                Transform inv = src.T.Inverse;
                foreach (OpeningRun r in runs)
                {
                    XYZ a = inv.OfPoint(r.Axis.GetEndPoint(0)), b = inv.OfPoint(r.Axis.GetEndPoint(1));
                    double len = a.DistanceTo(b); if (len < 0.01) continue;
                    XYZ dir = (b - a) / len; Line ln = Line.CreateBound(a, b);
                    const double tol = 0.02;
                    foreach (Host h in hosts)
                    {
                        if (Math.Min(a.X, b.X) > h.Max.X + tol || Math.Max(a.X, b.X) < h.Min.X - tol || Math.Min(a.Y, b.Y) > h.Max.Y + tol || Math.Max(a.Y, b.Y) < h.Min.Y - tol
                            || Math.Min(a.Z, b.Z) > h.Max.Z + tol || Math.Max(a.Z, b.Z) < h.Min.Z - tol) continue;
                        try { FindOne(r, src, h, a, b, dir, len, ln, opt, sco, srcRecs, hostRecs, levelZmm, res); }
                        catch (Exception ex) { log.Add(string.Format("{0} {1} x {2} (Id {3}): {4}", r.Kind, r.SizeText, h.E.Name, h.E.Id, ex.Message)); }
                    }
                }
            }
            return res;
        }

        private static Dictionary<string, OpeningTag.Rec> Index(List<OpeningTag.Rec> l)
        {
            Dictionary<string, OpeningTag.Rec> d = new Dictionary<string, OpeningTag.Rec>();
            foreach (OpeningTag.Rec r in l) d[r.Key] = r;
            return d;
        }

        private static void FindOne(OpeningRun r, OpeningSource src, Host h, XYZ a, XYZ b, XYZ dir, double len, Line ln, Options opt, SolidCurveIntersectionOptions sco,
            Dictionary<string, OpeningTag.Rec> srcRecs, Dictionary<string, OpeningTag.Rec> hostRecs, double levelZmm, List<OpeningHit> res)
        {
            if (h.Solids == null) { h.Solids = new List<Solid>(); Collect(h.E.get_Geometry(opt), h.Solids); }
            List<double[]> seg = new List<double[]>();
            foreach (Solid s in h.Solids)
            {
                SolidCurveIntersection x;
                try { x = s.IntersectWithCurve(ln, sco); } catch { continue; }
                if (x == null) continue;
                for (int i = 0; i < x.SegmentCount; i++)
                {
                    Curve c = x.GetCurveSegment(i);
                    double t0 = (c.GetEndPoint(0) - a).DotProduct(dir), t1 = (c.GetEndPoint(1) - a).DotProduct(dir);
                    seg.Add(new double[] { Math.Min(t0, t1), Math.Max(t0, t1) });
                }
            }
            seg.Sort((p, q) => p[0].CompareTo(q[0]));
            List<double[]> mg = new List<double[]>();
            double gap = h.Beam ? double.MaxValue : 50 / F;     // dầm hộp / dầm chữ I: gộp thành 1 lần xuyên
            foreach (double[] s in seg)
            {
                if (mg.Count > 0 && s[0] - mg[mg.Count - 1][1] < gap) mg[mg.Count - 1][1] = Math.Max(mg[mg.Count - 1][1], s[1]);
                else mg.Add(new double[] { s[0], s[1] });
            }
            mg.RemoveAll(s => s[1] - s[0] < 3 / F);

            // Lỗ cũ đã cắt trong chính file chứa cấu kiện: tim ống nằm trong lỗ nên không còn chạm khối
            OpeningTag.Rec old; string key0 = r.Uid + "|" + h.E.UniqueId + "|0";
            srcRecs.TryGetValue(key0, out old);
            if (old != null)
            {
                XYZ on = new XYZ(old.N[0], old.N[1], 0), oc = new XYZ(old.C[0] / F, old.C[1] / F, old.C[2] / F);
                double dn = dir.DotProduct(on);
                double at = Math.Abs(dn) > 0.05 ? (oc - a).DotProduct(on) / dn : -1;
                bool full = mg.Count > 0 && (mg[0][1] - mg[0][0]) * Math.Abs(dn) * F > 0.9 * old.T;
                if (!full && at >= 0 && at <= len)
                {
                    double hw = old.T / F / Math.Abs(dn) / 2;
                    Add(r, src, h, a, dir, len, at - hw, at + hw, on, old.T, 0, old, hostRecs, levelZmm, res);
                    return;
                }
            }
            for (int k = 0; k < mg.Count; k++)
            {
                XYZ mid = a + dir * ((mg[k][0] + mg[k][1]) / 2);
                OpeningTag.Rec o2; srcRecs.TryGetValue(r.Uid + "|" + h.E.UniqueId + "|" + k, out o2);
                Add(r, src, h, a, dir, len, mg[k][0], mg[k][1], NormalOf(h, mid), -1, k, o2, hostRecs, levelZmm, res);
            }
        }

        private static void Add(OpeningRun r, OpeningSource src, Host h, XYZ a, XYZ dir, double len, double s0, double s1, XYZ n, double knownT, int k,
            OpeningTag.Rec old, Dictionary<string, OpeningTag.Rec> hostRecs, double levelZmm, List<OpeningHit> res)
        {
            if (n == null) return;
            OpeningHit x = new OpeningHit();
            x.Run = r; x.Src = src; x.HostUid = h.E.UniqueId; x.HostIdText = h.E.Id.ToString(); x.Beam = h.Beam; x.K = k; x.LevelZ = levelZmm;
            Wall w = h.E as Wall;
            XYZ mid = a + dir * ((s0 + s1) / 2), fd = Flat(dir);
            double horiz = Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y);
            string what = h.Beam ? "dầm" : "tường";
            if (horiz < 0.7) x.Block = h.Beam ? "Ống đứng trong dầm, cần xử lý tay" : "Ống đứng chạy trong tường";
            double cos = fd == null ? 0 : Math.Min(1, Math.Abs(fd.DotProduct(n)));
            x.AngDeg = Math.Acos(cos) * 180 / Math.PI;
            x.Slope = horiz > 0.05 ? Math.Abs(dir.Z) / horiz : 0;
            if (x.Block.Length == 0 && x.AngDeg > OpeningCalc.MaxAngle) x.Block = "Ống chạy dọc trong " + what;
            double segT = (s1 - s0) * horiz * cos * F;
            x.T = knownT > 0 ? knownT : w != null ? w.Width * F : Math.Max(5, segT);
            if (knownT <= 0 && x.Block.Length == 0)
            {
                bool ends = s0 < 2 / F || s1 > len - 2 / F;
                if (ends) { x.Ask = "Ống dừng trong " + what; x.ExtraDepth = 1.2 * x.T; }
                else if (w != null && segT < 0.9 * x.T) { x.Ask = "Ống sát mép tường / lỗ có sẵn"; x.ExtraDepth = 1.2 * x.T; }
            }
            LocationCurve lc = h.E.Location as LocationCurve;
            if (w != null && lc != null && lc.Curve is Arc) x.ExtraDepth = Math.Max(x.ExtraDepth, r.W * 0.5);
            if (h.Beam)
            {
                double fall = 0, zmid = (h.Min.Z + h.Max.Z) / 2;
                if (lc != null)
                {
                    XYZ e0 = lc.Curve.GetEndPoint(0), e1 = lc.Curve.GetEndPoint(1); fall = Math.Abs(e0.Z - e1.Z);
                    if (fall > 1 / F && lc.Curve is Line)
                    {   // dầm dốc: cao độ giữa dầm tại chỗ xuyên
                        XYZ bd = e1 - e0; double hl = bd.X * bd.X + bd.Y * bd.Y;
                        double u = hl > 1e-9 ? ((mid.X - e0.X) * bd.X + (mid.Y - e0.Y) * bd.Y) / hl : 0.5;
                        zmid += (u - 0.5) * bd.Z;
                    }
                }
                x.BeamH = Math.Max(0, (h.Max.Z - h.Min.Z - fall) * F); x.BeamDz = (mid.Z - zmid) * F;
            }
            string type = "";
            try { Element te = h.E.Document.GetElement(h.E.GetTypeId()); if (te != null) type = te.Name; } catch { }
            x.HostType = type;
            if (w != null)
            {
                bool st = false; try { st = w.StructuralUsage != Autodesk.Revit.DB.Structure.StructuralWallUsage.NonBearing; } catch { }
                x.HostName = (st ? "Vách " : "Tường ") + OpeningSize.R(w.Width * F);
            }
            else x.HostName = type.StartsWith("Dầm", StringComparison.OrdinalIgnoreCase) ? type : "Dầm " + type;
            XYZ ch = src.T.OfPoint(mid), nh = Flat(src.T.OfVector(n)); if (nh == null) return;
            x.Cs = A(mid, F); x.Ns = A(n, 1); x.C = A(ch, F); x.N = A(nh, 1);
            OpeningTag.Rec box; if (src.IsLink && old == null && hostRecs.TryGetValue(x.BoxKey, out box)) { x.HasOld = true; x.OldW = box.W; x.OldH = box.H; x.OldC = box.C; }
            if (old != null)
            {
                x.HasOld = true; x.OldW = old.W; x.OldH = old.H;
                x.OldC = A(src.T.OfPoint(new XYZ(old.C[0] / F, old.C[1] / F, old.C[2] / F)), F);
            }
            res.Add(x);
        }
    }
}
