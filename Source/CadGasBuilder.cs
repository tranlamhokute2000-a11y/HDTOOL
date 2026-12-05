using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.DB.Structure;

namespace HDTool
{
    public class GasBuildOptions
    {
        public ElementId SystemTypeId = ElementId.InvalidElementId;
        public ElementId LevelId = ElementId.InvalidElementId;
        public double OffsetMm;
        public double DiameterMm = 41.3;
        public FamilySymbol Refnet;
        public bool AutoRefnet = true;     // chỗ chia không có block CAD vẫn tự đặt refnet
        public bool Straighten = true;     // nắn đoạn nhánh đầu tiên thẳng hàng đầu ra refnet
        public Func<GasRun, ElementId> TypeOf;
    }

    public class GasBuildResult
    {
        public int Pipes, Elbows, Refnets, RefnetAuto, RunsBuilt, RunsSkipped;
        public List<string> Failures = new List<string>();
        public List<ElementId> Created = new List<ElementId>();
    }

    /// <summary>Dựng ống gas, cút chếch (Routing Preferences của type) và refnet DAIKIN từ mạng đã nhận diện.</summary>
    public static class CadGasBuilder
    {
        private const double FT = 304.8;
        private const double MIN_STRAIGHT = 120.0; // đoạn thẳng tối thiểu từ đầu ra refnet tới cút đầu tiên (mm)

        private class RefnetPlaced
        {
            public FamilyInstance Inst;
            public Dictionary<GasLegRole, int> ConnId = new Dictionary<GasLegRole, int>();
            public Dictionary<GasLegRole, GasP> Origin = new Dictionary<GasLegRole, GasP>();
            public Dictionary<GasLegRole, GasP> Dir = new Dictionary<GasLegRole, GasP>();
        }

        private static XYZ ToXyz(GasP p, double zFt) { return new XYZ(p.X / FT, p.Y / FT, zFt); }
        private static GasP ToP(XYZ v) { return new GasP(v.X * FT, v.Y * FT); }

        private static List<Connector> EndConnectors(FamilyInstance fi)
        {
            List<Connector> r = new List<Connector>();
            try
            {
                if (fi.MEPModel == null || fi.MEPModel.ConnectorManager == null) return r;
                foreach (Connector c in fi.MEPModel.ConnectorManager.Connectors) if (c.ConnectorType == ConnectorType.End) r.Add(c);
            }
            catch { }
            return r;
        }

        /// <summary>Trong 3 đầu nối refnet: cặp ngược hướng = đầu vào + nhánh thẳng; đầu còn lại = nhánh rẽ.</summary>
        private static bool IdentifyRefnet(List<Connector> cs, out Connector inlet, out Connector straight, out Connector branch)
        {
            inlet = straight = branch = null;
            if (cs.Count != 3) return false;
            int bi = 0, bj = 1; double bd = 2;
            for (int x = 0; x < 3; x++)
                for (int y = x + 1; y < 3; y++)
                {
                    double d = cs[x].CoordinateSystem.BasisZ.DotProduct(cs[y].CoordinateSystem.BasisZ);
                    if (d < bd) { bd = d; bi = x; bj = y; }
                }
            branch = cs[3 - bi - bj];
            Connector a = cs[bi], b = cs[bj];
            // Refnet chữ Y 2 đầu ra song song: đầu vào ngược hướng cả 2 đầu ra -> nhánh thẳng là đầu ra đồng trục đầu vào
            Connector k = branch;
            Connector common = a.CoordinateSystem.BasisZ.DotProduct(k.CoordinateSystem.BasisZ) < -0.94 ? a
                : b.CoordinateSystem.BasisZ.DotProduct(k.CoordinateSystem.BasisZ) < -0.94 ? b : null;
            if (common != null)
            {
                Connector o1 = common == a ? b : a;
                XYZ ax = common.CoordinateSystem.BasisZ;
                double l1 = ax.CrossProduct(o1.Origin - common.Origin).GetLength(), l2 = ax.CrossProduct(k.Origin - common.Origin).GetLength();
                inlet = common;
                straight = l1 <= l2 ? o1 : k;
                branch = l1 <= l2 ? k : o1;
                return true;
            }
            double da = a.CoordinateSystem.BasisZ.DotProduct(branch.CoordinateSystem.BasisZ);
            double db = b.CoordinateSystem.BasisZ.DotProduct(branch.CoordinateSystem.BasisZ);
            if (Math.Abs(da - db) > 0.3) straight = da > db ? a : b;
            else straight = a.Origin.DistanceTo(branch.Origin) < b.Origin.DistanceTo(branch.Origin) ? a : b; // 2 đầu ra nằm cùng phía
            inlet = straight == a ? b : a;
            return true;
        }

        private static bool Intersect(GasP o, GasP d, GasP q, GasP e, out GasP x)
        {
            x = o;
            double den = GasP.Cross(d, e);
            if (Math.Abs(den) < 1e-6) return false;
            double t = GasP.Cross(q - o, e) / den;
            x = o + d * t;
            return true;
        }

        /// <summary>Khoảng từ đầu nối refnet tới cút đầu tiên của tuyến nếu nắn (mm); không xác định -> MaxValue.</summary>
        private static double FirstRun(List<GasP> pts, GasP o, GasP d)
        {
            if (pts.Count < 2) return double.MaxValue;
            GasP u = (pts[1] - pts[0]).Unit, x;
            bool par = Math.Abs(GasP.Dot(u, d)) > 0.95;
            if (par)
            {
                if (pts.Count < 3) return double.MaxValue;
                if (!Intersect(o, d, pts[1], (pts[2] - pts[1]).Unit, out x)) return double.MaxValue;
            }
            else if (!Intersect(o, d, pts[0], u, out x)) return double.MaxValue;
            return GasP.Dot(x - o, d);
        }

        /// <summary>Nắn đầu tuyến (pts[0] là đầu tại chỗ chia) vào đầu nối refnet o, hướng d.</summary>
        public static List<GasP> AdjustEnd(List<GasP> pts, GasP o, GasP d, bool straighten)
        {
            List<GasP> r = new List<GasP>();
            if (pts.Count < 2) return pts;
            if (!straighten) { r.Add(o); r.AddRange(pts.Skip(1)); return CadGasService.CleanPath(r); }
            GasP q0 = pts[0], q1 = pts[1], u = (q1 - q0).Unit, x;
            bool par = Math.Abs(GasP.Dot(u, d)) > 0.95;
            r.Add(o);
            if (par)
            {
                // Nắn đoạn đầu thẳng hàng đầu nối refnet (dời song song), nối thẳng vào phụ kiện, không bẻ cút về nét CAD
                if (pts.Count >= 3 && Intersect(o, d, q1, (pts[2] - q1).Unit, out x) && GasP.Dot(x - o, d) > 1) { r.Add(x); r.AddRange(pts.Skip(2)); }
                else if (pts.Count >= 3) r.AddRange(pts.Skip(1));
                else r.Add(o + d * GasP.Dot(q1 - o, d)); // 1 đoạn: dời song song cả đoạn
            }
            else
            {
                if (Intersect(o, d, q0, u, out x) && GasP.Dot(x - o, d) > 1) r.Add(x);
                r.AddRange(pts.Skip(1));
            }
            return CadGasService.CleanPath(r);
        }

        public static GasBuildResult Build(Document doc, GasNetwork net, GasBuildOptions o)
        {
            GasBuildResult res = new GasBuildResult();
            StringBuilder log = new StringBuilder();
            log.AppendLine("HDTOOL - Dựng ống gas " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            Level lvl = doc.GetElement(o.LevelId) as Level;
            if (lvl == null) { res.Failures.Add("Chưa chọn tầng."); return res; }
            double zFt = lvl.Elevation + o.OffsetMm / FT;
            Dictionary<int, RefnetPlaced> placed = new Dictionary<int, RefnetPlaced>();

            using (TransactionGroup tg = new TransactionGroup(doc, "HDTOOL - Dựng Ống Gas Từ CAD"))
            {
                tg.Start();

                // ---------- 1. Refnet ----------
                if (o.Refnet != null)
                {
                    using (Transaction t = new Transaction(doc, "HDTOOL - Đặt Refnet"))
                    {
                        t.Start();
                        SetSilent(t);
                        if (!o.Refnet.IsActive) { o.Refnet.Activate(); doc.Regenerate(); }
                        foreach (GasJunction j in net.Junctions)
                        {
                            if (j.Legs.Count != 3 || j.Get(GasLegRole.Inlet) == null) { res.Failures.Add("Chỗ chia #" + (j.Id + 1) + ": " + (j.Note == "" ? "không xác định được nhánh" : j.Note)); continue; }
                            if (!j.FromBlock && !o.AutoRefnet) { res.Failures.Add("Chỗ chia #" + (j.Id + 1) + ": không có block refnet trong CAD (đã tắt tự đặt)"); continue; }
                            string err;
                            RefnetPlaced rp = PlaceRefnet(doc, o.Refnet, lvl, zFt, j, net, o.Straighten, out err);
                            if (rp == null) { res.Failures.Add("Chỗ chia #" + (j.Id + 1) + ": " + err); continue; }
                            if (!string.IsNullOrEmpty(err)) res.Failures.Add("Chỗ chia #" + (j.Id + 1) + ": " + err);
                            placed[j.Id] = rp; res.Refnets++; if (!j.FromBlock) res.RefnetAuto++;
                            res.Created.Add(rp.Inst.Id);
                        }
                        t.Commit();
                    }
                }
                else if (net.Junctions.Count > 0) res.Failures.Add("Chưa chọn family Refnet: " + net.Junctions.Count + " chỗ chia không đặt bộ chia.");

                // ---------- 2. Ống + cút ----------
                using (Transaction t = new Transaction(doc, "HDTOOL - Dựng Ống Gas"))
                {
                    t.Start();
                    SetSilent(t);
                    foreach (GasRun run in net.Runs)
                    {
                        ElementId typeId = o.TypeOf != null ? o.TypeOf(run) : ElementId.InvalidElementId;
                        if (typeId == null || typeId == ElementId.InvalidElementId) { res.RunsSkipped++; res.Failures.Add("Tuyến " + (run.Id + 1) + ": chưa chọn Type ống."); continue; }
                        List<GasP> pts = new List<GasP>(run.Pts);
                        RefnetPlaced rs = null, re = null; GasLegRole roleS = GasLegRole.Unknown, roleE = GasLegRole.Unknown;
                        if (run.StartJunction >= 0 && placed.TryGetValue(run.StartJunction, out rs))
                        {
                            roleS = LegRole(net.Junctions[run.StartJunction], run.Id, true);
                            pts = AdjustEnd(pts, rs.Origin[roleS], rs.Dir[roleS], o.Straighten);
                        }
                        if (run.EndJunction >= 0 && placed.TryGetValue(run.EndJunction, out re))
                        {
                            roleE = LegRole(net.Junctions[run.EndJunction], run.Id, false);
                            pts.Reverse();
                            pts = AdjustEnd(pts, re.Origin[roleE], re.Dir[roleE], o.Straighten);
                            pts.Reverse();
                        }
                        List<Pipe> pipes = new List<Pipe>();
                        for (int i = 0; i + 1 < pts.Count; i++)
                        {
                            if (GasP.Dist(pts[i], pts[i + 1]) < 3) continue;
                            try
                            {
                                Pipe p = Pipe.Create(doc, o.SystemTypeId, typeId, o.LevelId, ToXyz(pts[i], zFt), ToXyz(pts[i + 1], zFt));
                                Parameter dp = p.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
                                if (dp != null && !dp.IsReadOnly) dp.Set(o.DiameterMm / FT);
                                pipes.Add(p); res.Created.Add(p.Id); res.Pipes++;
                            }
                            catch (Exception ex) { res.Failures.Add("Tuyến " + (run.Id + 1) + ": không tạo được ống (" + ex.Message + ")"); }
                        }
                        if (pipes.Count == 0) { res.RunsSkipped++; continue; }
                        res.RunsBuilt++;
                        doc.Regenerate();
                        for (int i = 0; i + 1 < pipes.Count; i++)
                        {
                            Connector c1, c2;
                            if (!NearestPair(pipes[i], pipes[i + 1], out c1, out c2)) continue;
                            try
                            {
                                FamilyInstance el = doc.Create.NewElbowFitting(c1, c2);
                                if (el != null) { res.Elbows++; res.Created.Add(el.Id); }
                            }
                            catch (Exception ex)
                            {
                                double ang = Math.Round(c1.CoordinateSystem.BasisZ.AngleTo(c2.CoordinateSystem.BasisZ.Negate()) * 180 / Math.PI);
                                res.Failures.Add(string.Format("Tuyến {0}: cút {1}° không tạo được ({2})", run.Id + 1, ang, FirstLine(ex.Message)));
                                try { c1.ConnectTo(c2); } catch { }
                            }
                        }
                        if (rs != null) ConnectToRefnet(pipes[0], rs, roleS, res, run);
                        if (re != null) ConnectToRefnet(pipes[pipes.Count - 1], re, roleE, res, run);
                    }
                    t.Commit();
                }
                tg.Assimilate();
            }

            log.AppendLine(string.Format("Ống: {0} | Cút: {1} | Refnet: {2} (tự đặt {3}) | Tuyến dựng: {4} | Bỏ qua: {5}", res.Pipes, res.Elbows, res.Refnets, res.RefnetAuto, res.RunsBuilt, res.RunsSkipped));
            foreach (string f in res.Failures) log.AppendLine("LOI|" + f);
            WriteLog("CadGas_build.log", log.ToString());
            return res;
        }

        private static string FirstLine(string s) { if (string.IsNullOrEmpty(s)) return ""; int i = s.IndexOfAny(new char[] { '\r', '\n' }); return i > 0 ? s.Substring(0, i) : s; }

        private static GasLegRole LegRole(GasJunction j, int runId, bool atStart)
        {
            foreach (GasLeg l in j.Legs) if (l.RunId == runId && l.AtStart == atStart) return l.Role;
            return GasLegRole.Unknown;
        }

        private static void SetSilent(Transaction t)
        {
            FailureHandlingOptions fo = t.GetFailureHandlingOptions();
            fo.SetFailuresPreprocessor(new HDToolSilentFailures());
            t.SetFailureHandlingOptions(fo);
        }

        private static bool NearestPair(Pipe a, Pipe b, out Connector ca, out Connector cb)
        {
            ca = cb = null; double bd = double.MaxValue;
            foreach (Connector x in a.ConnectorManager.Connectors)
                foreach (Connector y in b.ConnectorManager.Connectors)
                {
                    if (x.ConnectorType != ConnectorType.End || y.ConnectorType != ConnectorType.End) continue;
                    double d = x.Origin.DistanceTo(y.Origin);
                    if (d < bd) { bd = d; ca = x; cb = y; }
                }
            return ca != null && bd < 10 / FT;
        }

        private static void ConnectToRefnet(Pipe p, RefnetPlaced rp, GasLegRole role, GasBuildResult res, GasRun run)
        {
            try
            {
                Connector target = null;
                foreach (Connector c in EndConnectors(rp.Inst)) if (c.Id == rp.ConnId[role]) target = c;
                if (target == null) return;
                Connector best = null; double bd = double.MaxValue;
                foreach (Connector c in p.ConnectorManager.Connectors)
                {
                    if (c.ConnectorType != ConnectorType.End) continue;
                    double d = c.Origin.DistanceTo(target.Origin);
                    if (d < bd) { bd = d; best = c; }
                }
                if (best != null && bd < 5 / FT && !best.IsConnectedTo(target)) best.ConnectTo(target);
                else if (best != null && bd >= 5 / FT) res.Failures.Add("Tuyến " + (run.Id + 1) + ": đầu ống lệch refnet " + (bd * FT).ToString("0") + "mm");
            }
            catch (Exception ex) { res.Failures.Add("Tuyến " + (run.Id + 1) + ": không nối được vào refnet (" + FirstLine(ex.Message) + ")"); }
        }

        private static RefnetPlaced PlaceRefnet(Document doc, FamilySymbol sym, Level lvl, double zFt, GasJunction j, GasNetwork net, bool straighten, out string err)
        {
            err = "";
            GasLeg inL = j.Get(GasLegRole.Inlet), stL = j.Get(GasLegRole.Straight), brL = j.Get(GasLegRole.Branch);
            GasP dIn = inL.Dir, dSt = dIn * -1;
            GasP target = inL.P;
            FamilyInstance fi = doc.Create.NewFamilyInstance(ToXyz(target, zFt), sym, lvl, StructuralType.NonStructural);
            doc.Regenerate();
            Connector ci, cs, cb;
            if (!IdentifyRefnet(EndConnectors(fi), out ci, out cs, out cb))
            {
                doc.Delete(fi.Id); err = "family Refnet không có đúng 3 đầu nối ống"; return null;
            }
            int idIn = ci.Id;

            // Xoay quanh trục đứng để đầu vào nhìn về ống vào
            XYZ bz = ci.CoordinateSystem.BasisZ;
            double ang = Math.Atan2(dIn.Y, dIn.X) - Math.Atan2(bz.Y, bz.X);
            if (Math.Abs(ang) > 1e-6)
            {
                ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateBound(ci.Origin, ci.Origin + XYZ.BasisZ), ang);
                doc.Regenerate();
            }
            IdentifyRefnet(EndConnectors(fi), out ci, out cs, out cb);

            // Nhánh rẽ phải nằm đúng phía nhánh CAD; sai phía -> lật gương qua trục ống chính
            double sideNow = GasP.Cross(dSt, ToP(cb.Origin) - ToP(ci.Origin));
            double sideWant = GasP.Cross(dSt, (brL.P + brL.Dir * 1000) - inL.P);
            if (Math.Abs(sideNow) > 1e-6 && Math.Sign(sideNow) != Math.Sign(sideWant))
            {
                try
                {
                    Plane pl = Plane.CreateByNormalAndOrigin(new XYZ(-dSt.Y, dSt.X, 0).Normalize(), ci.Origin);
                    ElementTransformUtils.MirrorElements(doc, new List<ElementId> { fi.Id }, pl, false);
                    doc.Regenerate();
                    IdentifyRefnet(EndConnectors(fi), out ci, out cs, out cb);
                }
                catch (Exception ex) { err = "không lật được refnet sang phía nhánh (" + FirstLine(ex.Message) + ")"; }
            }

            // Đưa đầu vào đúng đầu ống vào, đúng cao độ
            XYZ mv = ToXyz(target, zFt) - ci.Origin;
            if (mv.GetLength() > 1e-9) { ElementTransformUtils.MoveElement(doc, fi.Id, mv); doc.Regenerate(); IdentifyRefnet(EndConnectors(fi), out ci, out cs, out cb); }

            // Nhánh rẽ cần >= MIN_STRAIGHT trước cút đầu tiên: thiếu thì lùi refnet về phía ống vào
            if (straighten)
            {
                GasRun brRun = net.Runs[brL.RunId];
                List<GasP> bp = new List<GasP>(brRun.Pts); if (!brL.AtStart) bp.Reverse();
                double fr = FirstRun(bp, ToP(cb.Origin), XyUnit(cb.CoordinateSystem.BasisZ));
                if (fr < MIN_STRAIGHT)
                {
                    double back = MIN_STRAIGHT - fr;
                    GasRun inRun = net.Runs[inL.RunId];
                    List<GasP> ip = new List<GasP>(inRun.Pts); if (!inL.AtStart) ip.Reverse();
                    if (ip.Count >= 2 && GasP.Dist(ip[0], ip[1]) > back + 50)
                    {
                        ElementTransformUtils.MoveElement(doc, fi.Id, new XYZ(dIn.X * back / FT, dIn.Y * back / FT, 0));
                        doc.Regenerate();
                        IdentifyRefnet(EndConnectors(fi), out ci, out cs, out cb);
                    }
                    else err = "ống vào quá ngắn để lùi refnet, nhánh rẽ có thể thiếu đoạn thẳng";
                }
            }
            if (Math.Abs(cb.Origin.Z - ci.Origin.Z) * FT > 5) err = (err == "" ? "" : err + "; ") + "family Refnet không nằm ngang (nhánh lệch cao độ)";

            RefnetPlaced rp = new RefnetPlaced();
            rp.Inst = fi;
            rp.ConnId[GasLegRole.Inlet] = ci.Id; rp.ConnId[GasLegRole.Straight] = cs.Id; rp.ConnId[GasLegRole.Branch] = cb.Id;
            rp.Origin[GasLegRole.Inlet] = ToP(ci.Origin); rp.Origin[GasLegRole.Straight] = ToP(cs.Origin); rp.Origin[GasLegRole.Branch] = ToP(cb.Origin);
            rp.Dir[GasLegRole.Inlet] = XyUnit(ci.CoordinateSystem.BasisZ); rp.Dir[GasLegRole.Straight] = XyUnit(cs.CoordinateSystem.BasisZ); rp.Dir[GasLegRole.Branch] = XyUnit(cb.CoordinateSystem.BasisZ);
            return rp;
        }

        private static GasP XyUnit(XYZ v) { return new GasP(v.X, v.Y).Unit; }

        public static void WriteLog(string name, string text)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HDTOOL", "Logs");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, name), text, Encoding.UTF8);
            }
            catch { }
        }
    }
}
