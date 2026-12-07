using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.DB.Structure;

namespace HDTool
{
    public class WaterBuildOptions
    {
        public ElementId LevelId = ElementId.InvalidElementId;
        public double ElevMm = 2800;                    // cao độ tim ống ngang so với tầng
        public ElementId PprTypeId = ElementId.InvalidElementId;   // ghi chú D·· (đường kính ngoài)
        public ElementId SteelTypeId = ElementId.InvalidElementId; // ghi chú DN·· (size danh định)
        public Func<int, ElementId> SystemOf;           // mã hệ -> Piping System Type
        public FamilySymbol Valve;
        public bool PlaceValves = true;
        public bool ExtendShort = true;
    }

    public class WaterBuildResult
    {
        public int Pipes, Elbows, Tees, Crosses, Transitions, Valves, Drops, Extended, FootElbows;
        public List<string> Failures = new List<string>();
        public List<ElementId> Created = new List<ElementId>();
    }

    /// <summary>Dựng ống cấp nước: ống thẳng giữa các điểm phụ kiện, cút / tê / côn / chữ thập theo Routing Preferences, van, trục đứng lên / xuống + cút chân.</summary>
    public static class CadWaterBuilder
    {
        private const double FT = 304.8;

        private class Run
        {
            public List<WPiece> Pcs = new List<WPiece>();
            public WNode S, E;
            public string Size;
            public int Sys;
        }

        private static List<WPiece> LivePcs(WNode n) { return n.Pcs.Where(p => !p.Gray).ToList(); }

        /// <summary>Nút đi xuyên (gộp 2 đoạn thành 1 ống): 2 đoạn thẳng hàng, cùng size, không có côn.</summary>
        private static bool PassThrough(WNode n)
        {
            List<WPiece> l = LivePcs(n);
            if (l.Count != 2 || n.Con) return false;
            return CadWaterService.Par(l[0].Dir, l[1].Dir) && l[0].Eff == l[1].Eff;
        }

        private static List<Run> BuildRuns(WaterNetwork net)
        {
            List<Run> runs = new List<Run>();
            HashSet<WPiece> seen = new HashSet<WPiece>();
            foreach (WPiece p0 in net.Live)
            {
                if (seen.Contains(p0) || string.IsNullOrEmpty(p0.Eff)) continue;
                Run r = new Run { Size = p0.Eff, Sys = p0.Sys };
                r.Pcs.Add(p0); seen.Add(p0);
                // đi về 2 phía
                WNode[] ends = new WNode[2];
                for (int side = 0; side < 2; side++)
                {
                    WPiece cur = p0; WNode n = side == 0 ? p0.N1 : p0.N2;
                    while (PassThrough(n))
                    {
                        WPiece nx = LivePcs(n).First(q => q != cur);
                        if (seen.Contains(nx)) break;
                        seen.Add(nx); r.Pcs.Add(nx); cur = nx; n = nx.OtherNode(n);
                    }
                    ends[side] = n;
                }
                r.S = ends[0]; r.E = ends[1];
                if (r.S != r.E) runs.Add(r);
            }
            return runs;
        }

        private static double OdMm(string key) { return CadWaterService.SizeNum(key) * (CadWaterService.IsDn(key) ? 1.25 : 1.0); }

        /// <summary>Khoảng phụ kiện chiếm trên ống tại 1 nút (mm).</summary>
        private static double Allow(string size) { return Math.Max(40, 1.5 * OdMm(size)); }

        private static bool NeedsFitting(WNode n, HashSet<WNode> drops)
        {
            int k = LivePcs(n).Count;
            return k >= 2 || (k == 1 && drops.Contains(n));
        }

        /// <summary>Đoạn quá ngắn để đặt phụ kiện: kéo dài đầu tự do ra ngoài hoặc trượt côn dọc ống bên cạnh.</summary>
        private static void AdjustShort(List<Run> runs, Dictionary<WNode, GasP> pos, HashSet<WNode> drops, WaterBuildResult res, bool extend)
        {
            Func<Run, double> len = r => GasP.Dist(pos[r.S], pos[r.E]);
            Func<Run, double> need = r => (NeedsFitting(r.S, drops) ? Allow(r.Size) : 0) + (NeedsFitting(r.E, drops) ? Allow(r.Size) : 0) + 10;
            Dictionary<WNode, List<Run>> at = new Dictionary<WNode, List<Run>>();
            foreach (Run r in runs) foreach (WNode n in new[] { r.S, r.E }) { if (!at.ContainsKey(n)) at[n] = new List<Run>(); at[n].Add(r); }
            foreach (Run r in runs)
            {
                double def = need(r) - len(r);
                if (def <= 0) continue;
                bool done = false;
                foreach (WNode n in new[] { r.S, r.E })
                {
                    WNode o = n == r.S ? r.E : r.S;
                    GasP outDir = (pos[n] - pos[o]).Unit;
                    if (LivePcs(n).Count == 1 && extend)
                    {
                        pos[n] = pos[n] + outDir * def; res.Extended++; done = true; break;
                    }
                    if (n.Con && at[n].Count == 2)
                    {
                        Run nb = at[n].First(x => x != r);
                        if (len(nb) - need(nb) > def + 5) { pos[n] = pos[n] + outDir * def; done = true; break; }
                    }
                }
                if (!done)
                    res.Failures.Add(string.Format(CultureInfo.InvariantCulture, "Đoạn {0} dài {1:0}mm tại ({2}) ngắn hơn cần {3:0}mm để đặt phụ kiện - có thể thiếu cút/tê.", r.Size, len(r), pos[r.S], need(r)));
            }
        }

        // ---------------- Size theo Routing Preferences ----------------
        private static double ResolveDiameter(Document doc, PipeType pt, string key, Dictionary<string, double> cache, WaterBuildResult res)
        {
            string ck = pt.Id.IntegerValue + "|" + key;
            double v;
            if (cache.TryGetValue(ck, out v)) return v;
            int num = CadWaterService.SizeNum(key); bool dn = CadWaterService.IsDn(key);
            double best = -1, nomMatch = -1;
            try
            {
                RoutingPreferenceManager rpm = pt.RoutingPreferenceManager;
                int nr = rpm.GetNumberOfRules(RoutingPreferenceRuleGroupType.Segments);
                for (int i = 0; i < nr && best < 0; i++)
                {
                    PipeSegment seg = doc.GetElement(rpm.GetRule(RoutingPreferenceRuleGroupType.Segments, i).MEPPartId) as PipeSegment;
                    if (seg == null) continue;
                    foreach (MEPSize s in seg.GetSizes())
                    {
                        double nom = s.NominalDiameter * FT, od = s.OuterDiameter * FT;
                        if (dn ? Math.Abs(nom - num) < 0.6 : Math.Abs(od - num) < 0.6) { best = s.NominalDiameter; break; }
                        if (nomMatch < 0 && Math.Abs(nom - num) < 0.6) nomMatch = s.NominalDiameter;
                    }
                }
            }
            catch { }
            if (best < 0 && nomMatch > 0) { best = nomMatch; res.Failures.Add(string.Format("{0}: không có ống đường kính ngoài {1}mm trong Routing Preferences của \"{2}\" - dùng size danh định {1}.", key, num, pt.Name)); }
            if (best < 0) { best = num / FT; res.Failures.Add(string.Format("{0}: Routing Preferences của \"{1}\" không có size này - đặt đường kính {2}mm (Revit có thể làm tròn).", key, pt.Name, num)); }
            cache[ck] = best;
            return best;
        }

        private static XYZ X(GasP p, double z) { return new XYZ(p.X / FT, p.Y / FT, z); }
        private static string Fmt(GasP p) { return (p.X / 1000).ToString("0.00", CultureInfo.InvariantCulture) + "; " + (p.Y / 1000).ToString("0.00", CultureInfo.InvariantCulture) + " m"; }
        private static string FirstLine(string s) { if (string.IsNullOrEmpty(s)) return ""; int i = s.IndexOfAny(new char[] { '\r', '\n' }); return i > 0 ? s.Substring(0, i) : s; }

        private static void SetSilent(Transaction t)
        {
            FailureHandlingOptions fo = t.GetFailureHandlingOptions();
            fo.SetFailuresPreprocessor(new HDToolSilentFailures());
            t.SetFailureHandlingOptions(fo);
        }

        private static List<Connector> FreeEnds(Document doc, IEnumerable<ElementId> ids, XYZ at, double tolFt)
        {
            List<Connector> r = new List<Connector>();
            foreach (ElementId id in ids)
            {
                Pipe p = doc.GetElement(id) as Pipe;
                if (p == null || !p.IsValidObject) continue;
                foreach (Connector c in p.ConnectorManager.Connectors)
                    if (c.ConnectorType == ConnectorType.End && !c.IsConnected && c.Origin.DistanceTo(at) < tolFt) r.Add(c);
            }
            return r;
        }

        public static WaterBuildResult Build(Document doc, WaterNetwork net, WaterBuildOptions o)
        {
            WaterBuildResult res = new WaterBuildResult();
            StringBuilder log = new StringBuilder();
            Level lvl = doc.GetElement(o.LevelId) as Level;
            if (lvl == null) { res.Failures.Add("Chưa chọn tầng."); return res; }
            double zH = lvl.Elevation + o.ElevMm / FT;

            HashSet<WNode> drops = new HashSet<WNode>(net.Ends.Where(e => e.Tick && !e.P.Gray && Math.Abs(e.ElevMm - o.ElevMm) > 1).Select(e => e.N));
            Dictionary<WNode, GasP> pos = net.Nodes.ToDictionary(n => n, n => n.P);
            List<Run> runs = BuildRuns(net);
            AdjustShort(runs, pos, drops, res, o.ExtendShort);
            Dictionary<string, double> dcache = new Dictionary<string, double>();
            List<ElementId> pipeIds = new List<ElementId>();
            Dictionary<Run, Pipe> runPipe = new Dictionary<Run, Pipe>();

            using (TransactionGroup tg = new TransactionGroup(doc, "HDTOOL - Dựng Ống Cấp Nước"))
            {
                tg.Start();
                using (Transaction t = new Transaction(doc, "HDTOOL - Dựng Ống Cấp Nước"))
                {
                    t.Start();
                    SetSilent(t);

                    // ---------- 1. Ống ngang ----------
                    foreach (Run r in runs)
                    {
                        ElementId typeId = CadWaterService.IsDn(r.Size) ? o.SteelTypeId : o.PprTypeId;
                        ElementId sysId = o.SystemOf != null ? o.SystemOf(r.Sys) : ElementId.InvalidElementId;
                        PipeType pt = doc.GetElement(typeId) as PipeType;
                        if (pt == null) { res.Failures.Add("Chưa chọn Pipe Type cho ghi chú " + (CadWaterService.IsDn(r.Size) ? "DN··" : "D··") + " (đoạn " + r.Size + " tại " + Fmt(pos[r.S]) + ")."); continue; }
                        if (sysId == null || sysId == ElementId.InvalidElementId) { res.Failures.Add("Chưa chọn hệ thống Revit cho layer của đoạn tại " + Fmt(pos[r.S]) + "."); continue; }
                        GasP a = pos[r.S], b = pos[r.E];
                        if (GasP.Dist(a, b) < 3) continue;
                        try
                        {
                            Pipe p = Pipe.Create(doc, sysId, typeId, o.LevelId, X(a, zH), X(b, zH));
                            Parameter dp = p.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
                            if (dp != null && !dp.IsReadOnly) dp.Set(ResolveDiameter(doc, pt, r.Size, dcache, res));
                            runPipe[r] = p; pipeIds.Add(p.Id); res.Created.Add(p.Id); res.Pipes++;
                        }
                        catch (Exception ex) { res.Failures.Add("Không tạo được ống " + r.Size + " tại " + Fmt(a) + " (" + FirstLine(ex.Message) + ")"); }
                    }
                    doc.Regenerate();

                    // ---------- 2. Phụ kiện tại nút ----------
                    foreach (WNode n in net.Nodes)
                    {
                        int k = LivePcs(n).Count;
                        if (k < 2 || PassThrough(n)) continue;
                        List<Connector> cs = FreeEnds(doc, pipeIds, X(pos[n], zH), 3 / FT);
                        if (cs.Count < 2) continue;
                        string where = " tại " + Fmt(pos[n]);
                        try
                        {
                            if (cs.Count == 2)
                            {
                                double dot = cs[0].CoordinateSystem.BasisZ.DotProduct(cs[1].CoordinateSystem.BasisZ);
                                if (dot < -0.985)
                                {
                                    if (Math.Abs(cs[0].Radius - cs[1].Radius) * FT < 0.3 && cs[0].Owner.GetTypeId() == cs[1].Owner.GetTypeId()) cs[0].ConnectTo(cs[1]);
                                    else { FamilyInstance f = doc.Create.NewTransitionFitting(cs[0], cs[1]); if (f != null) { res.Transitions++; res.Created.Add(f.Id); } }
                                }
                                else { FamilyInstance f = doc.Create.NewElbowFitting(cs[0], cs[1]); if (f != null) { res.Elbows++; res.Created.Add(f.Id); } }
                            }
                            else if (cs.Count == 3)
                            {
                                int bi = 0, bj = 1; double bd = 2;
                                for (int x = 0; x < 3; x++)
                                    for (int y = x + 1; y < 3; y++)
                                    {
                                        double d = cs[x].CoordinateSystem.BasisZ.DotProduct(cs[y].CoordinateSystem.BasisZ);
                                        if (d < bd) { bd = d; bi = x; bj = y; }
                                    }
                                Connector m1 = cs[bi], m2 = cs[bj], br = cs[3 - bi - bj];
                                if (m1.Radius < m2.Radius) { Connector tmp = m1; m1 = m2; m2 = tmp; }
                                FamilyInstance f = doc.Create.NewTeeFitting(m1, m2, br);
                                if (f != null) { res.Tees++; res.Created.Add(f.Id); }
                            }
                            else if (cs.Count == 4)
                            {
                                Connector a1 = cs[0], a2 = null;
                                foreach (Connector c in cs.Skip(1)) if (a1.CoordinateSystem.BasisZ.DotProduct(c.CoordinateSystem.BasisZ) < -0.94) a2 = c;
                                if (a2 == null) throw new InvalidOperationException("4 nhánh không thành 2 cặp thẳng hàng");
                                List<Connector> rest = cs.Where(c => c != a1 && c != a2).ToList();
                                FamilyInstance f = doc.Create.NewCrossFitting(a1, a2, rest[0], rest[1]);
                                if (f != null) { res.Crosses++; res.Created.Add(f.Id); }
                            }
                            else res.Failures.Add(cs.Count + " ống chung 1 điểm" + where + " - không có phụ kiện phù hợp.");
                        }
                        catch (Exception ex)
                        {
                            string kind = cs.Count == 2 ? (cs[0].CoordinateSystem.BasisZ.DotProduct(cs[1].CoordinateSystem.BasisZ) < -0.985 ? "Côn" : "Cút") : cs.Count == 3 ? "Tê" : "Chữ thập";
                            res.Failures.Add(kind + where + ": không tạo được (" + FirstLine(ex.Message) + ") - kiểm tra Routing Preferences.");
                        }
                    }

                    // ---------- 3. Ống đứng xuống thiết bị ----------
                    foreach (WEnd e in net.Ends)
                    {
                        if (!drops.Contains(e.N)) continue;
                        List<Connector> cs = FreeEnds(doc, pipeIds, X(pos[e.N], zH), 3 / FT);
                        if (cs.Count != 1) { res.Failures.Add("Đầu ống tại " + Fmt(pos[e.N]) + ": không tìm thấy đầu ống để dựng trục đứng."); continue; }
                        Connector c0 = cs[0]; Pipe hp = (Pipe)c0.Owner;
                        double zD = lvl.Elevation + e.ElevMm / FT;
                        if (Math.Abs(zD - zH) * FT < 2 * Allow(e.P.Eff)) { res.Failures.Add("Đầu ống tại " + Fmt(pos[e.N]) + ": trục đứng quá ngắn (" + (Math.Abs(zH - zD) * FT).ToString("0") + "mm)."); continue; }
                        try
                        {
                            Pipe vp = Pipe.Create(doc, hp.MEPSystem != null ? hp.MEPSystem.GetTypeId() : hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId(), hp.GetTypeId(), o.LevelId, c0.Origin, new XYZ(c0.Origin.X, c0.Origin.Y, zD));
                            Parameter dp = vp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
                            if (dp != null && !dp.IsReadOnly) dp.Set(hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble());
                            pipeIds.Add(vp.Id); res.Created.Add(vp.Id); res.Drops++;
                            doc.Regenerate();
                            Connector top = null;
                            foreach (Connector c in vp.ConnectorManager.Connectors) if (c.ConnectorType == ConnectorType.End && c.Origin.DistanceTo(c0.Origin) < 1 / FT) top = c;
                            if (top != null)
                            {
                                FamilyInstance f = doc.Create.NewElbowFitting(c0, top);
                                if (f != null) { res.Elbows++; res.Created.Add(f.Id); }
                            }
                            // V142: cút chân trục đứng - quay ngang theo hướng đã chọn (ống mồi ngắn rồi xoá, giữ lại cút)
                            if (e.Elbow) FootElbow(doc, vp, e, zD, o.LevelId, res);
                        }
                        catch (Exception ex) { res.Failures.Add("Trục đứng tại " + Fmt(pos[e.N]) + ": " + FirstLine(ex.Message)); }
                    }
                    t.Commit();
                }

                // ---------- 4. Van ----------
                if (o.PlaceValves && o.Valve != null)
                {
                    using (Transaction t = new Transaction(doc, "HDTOOL - Đặt Van Cấp Nước"))
                    {
                        t.Start();
                        SetSilent(t);
                        if (!o.Valve.IsActive) { o.Valve.Activate(); doc.Regenerate(); }
                        foreach (WValve v in net.Valves)
                        {
                            if (v.Piece.Gray) continue;
                            string err = PlaceValve(doc, v, o, lvl, zH, pipeIds, res);
                            if (!string.IsNullOrEmpty(err)) res.Failures.Add("Van tại " + Fmt(v.P) + ": " + err);
                        }
                        t.Commit();
                    }
                }
                else if (net.Valves.Count(v => !v.Piece.Gray) > 0 && o.PlaceValves) res.Failures.Add("Chưa chọn family van: " + net.Valves.Count(v => !v.Piece.Gray) + " vị trí van chưa đặt.");
                tg.Assimilate();
            }

            log.AppendLine(string.Format("Ống: {0} | Cút: {1} | Tê: {2} | Chữ thập: {3} | Côn: {4} | Van: {5} | Trục đứng: {6} | Cút chân: {8} | Kéo dài: {7}", res.Pipes, res.Elbows, res.Tees, res.Crosses, res.Transitions, res.Valves, res.Drops, res.Extended, res.FootElbows));
            foreach (string f in res.Failures) log.AppendLine("LOI|" + f);
            CadGasBuilder.WriteLog("CadWater_build.log", log.ToString());
            return res;
        }

        /// <summary>Đặt cút ở đầu xa của trục đứng, quay ngang theo e.ElbowDir: tạo ống mồi ngang, NewElbowFitting, xoá ống mồi.</summary>
        private static void FootElbow(Document doc, Pipe vp, WEnd e, double zD, ElementId levelId, WaterBuildResult res)
        {
            string where = "Cút chân trục đứng tại " + Fmt(e.N.P) + " (" + WEnd.DirName(e.ElbowDir) + ")";
            Pipe stub = null;
            try
            {
                Connector foot = null;
                foreach (Connector c in vp.ConnectorManager.Connectors)
                    if (c.ConnectorType == ConnectorType.End && Math.Abs(c.Origin.Z - zD) < 1 / FT) foot = c;
                if (foot == null) { res.Failures.Add(where + ": không tìm thấy đầu trục đứng."); return; }
                GasP dv = WEnd.DirVec(e.ElbowDir);
                double dia = vp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble() * FT;
                double len = Math.Max(400, dia * 10) / FT;
                XYZ a = foot.Origin, b = new XYZ(a.X + dv.X * len, a.Y + dv.Y * len, a.Z);
                ElementId sysId = vp.MEPSystem != null ? vp.MEPSystem.GetTypeId() : vp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
                stub = Pipe.Create(doc, sysId, vp.GetTypeId(), levelId, a, b);
                Parameter dp = stub.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
                if (dp != null && !dp.IsReadOnly) dp.Set(dia / FT);
                doc.Regenerate();
                Connector s0 = null;
                foreach (Connector c in stub.ConnectorManager.Connectors)
                    if (c.ConnectorType == ConnectorType.End && c.Origin.DistanceTo(a) < 1 / FT) s0 = c;
                FamilyInstance f = s0 == null ? null : doc.Create.NewElbowFitting(foot, s0);
                if (f != null) { res.Elbows++; res.FootElbows++; res.Created.Add(f.Id); }
                else res.Failures.Add(where + ": không tạo được cút.");
            }
            catch (Exception ex) { res.Failures.Add(where + ": " + FirstLine(ex.Message) + " - kiểm tra Routing Preferences."); }
            finally
            {
                if (stub != null) try { doc.Delete(stub.Id); doc.Regenerate(); } catch { }
            }
        }

        // ---------------- Van: cắt ống, đặt van theo hướng ống, nối 2 đầu ----------------
        private static FamilySymbol PickValveType(Document doc, FamilySymbol sym, string size)
        {
            int num = CadWaterService.SizeNum(size);
            try
            {
                foreach (ElementId id in sym.Family.GetFamilySymbolIds())
                {
                    FamilySymbol s = doc.GetElement(id) as FamilySymbol;
                    if (s == null) continue;
                    if (System.Text.RegularExpressions.Regex.IsMatch(s.Name, @"(?<!\d)" + num + @"(?!\d)")) return s;
                }
            }
            catch { }
            return sym;
        }

        private static List<Connector> InstEnds(FamilyInstance fi)
        {
            List<Connector> r = new List<Connector>();
            try { foreach (Connector c in fi.MEPModel.ConnectorManager.Connectors) if (c.ConnectorType == ConnectorType.End) r.Add(c); } catch { }
            return r;
        }

        private static string PlaceValve(Document doc, WValve v, WaterBuildOptions o, Level lvl, double zH, List<ElementId> pipeIds, WaterBuildResult res)
        {
            XYZ pt = X(v.P, zH);
            // ống chứa điểm van
            Pipe host = null;
            foreach (ElementId id in pipeIds)
            {
                Pipe p = doc.GetElement(id) as Pipe;
                if (p == null || !p.IsValidObject) continue;
                Line ln = (p.Location as LocationCurve).Curve as Line;
                if (ln == null || Math.Abs(ln.GetEndPoint(0).Z - zH) > 1 / FT || Math.Abs(ln.GetEndPoint(1).Z - zH) > 1 / FT) continue;
                IntersectionResult ir = ln.Project(pt);
                if (ir != null && ir.Distance < 5 / FT && ir.XYZPoint.DistanceTo(ln.GetEndPoint(0)) > 30 / FT && ir.XYZPoint.DistanceTo(ln.GetEndPoint(1)) > 30 / FT) { host = p; pt = ir.XYZPoint; break; }
            }
            if (host == null) return "không tìm thấy ống đủ dài tại vị trí van.";
            XYZ dir = ((host.Location as LocationCurve).Curve as Line).Direction;
            double dia = host.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
            FamilySymbol sym = PickValveType(doc, o.Valve, v.Piece.Eff);
            if (!sym.IsActive) { sym.Activate(); doc.Regenerate(); }

            FamilyInstance fi = null;
            try
            {
                fi = doc.Create.NewFamilyInstance(pt, sym, lvl, StructuralType.NonStructural);
                // size van theo ống
                foreach (Parameter p in fi.Parameters)
                {
                    if (p.IsReadOnly || p.StorageType != StorageType.Double) continue;
                    string n = CadWaterService.Fold(p.Definition.Name);
                    if (n.Contains("nominal diameter") || n == "diameter" || n == "dn" || n.Contains("duong kinh")) { try { p.Set(dia); } catch { } }
                    else if (n.Contains("nominal radius") || n == "radius") { try { p.Set(dia / 2); } catch { } }
                }
                doc.Regenerate();
                List<Connector> cs = InstEnds(fi);
                if (cs.Count != 2) { doc.Delete(fi.Id); return "family van không có đúng 2 đầu nối ống."; }
                XYZ ax = cs[1].Origin - cs[0].Origin;
                if (ax.GetLength() < 1e-6) ax = cs[0].CoordinateSystem.BasisZ;
                ax = ax.Normalize();
                if (Math.Abs(ax.Z) > 0.5) { doc.Delete(fi.Id); return "family van có trục đầu nối không nằm ngang."; }
                double ang = Math.Atan2(dir.Y, dir.X) - Math.Atan2(ax.Y, ax.X);
                XYZ mid = (cs[0].Origin + cs[1].Origin) / 2;
                if (Math.Abs(ang) > 1e-6) { ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateBound(mid, mid + XYZ.BasisZ), ang); doc.Regenerate(); }
                cs = InstEnds(fi);
                mid = (cs[0].Origin + cs[1].Origin) / 2;
                XYZ mv = pt - mid;
                if (mv.GetLength() > 1e-9) { ElementTransformUtils.MoveElement(doc, fi.Id, mv); doc.Regenerate(); }
                cs = InstEnds(fi);

                // cắt ống tại van rồi co 2 nửa ống về đầu nối van
                ElementId nid = PlumbingUtils.BreakCurve(doc, host.Id, pt);
                Pipe other = doc.GetElement(nid) as Pipe;
                if (other == null) { doc.Delete(fi.Id); return "không cắt được ống."; }
                pipeIds.Add(nid); res.Created.Add(nid);
                doc.Regenerate();
                foreach (Pipe p in new[] { host, other })
                {
                    LocationCurve lc = (LocationCurve)p.Location;
                    Line ln = (Line)lc.Curve;
                    XYZ a = ln.GetEndPoint(0), b = ln.GetEndPoint(1);
                    bool aAtPt = a.DistanceTo(pt) < b.DistanceTo(pt);
                    XYZ far = aAtPt ? b : a;
                    Connector vc = cs.OrderBy(c => c.Origin.DistanceTo(far)).First();
                    XYZ near = vc.Origin;
                    if (far.DistanceTo(near) < 5 / FT) return "ống quá ngắn so với chiều dài van.";
                    lc.Curve = aAtPt ? Line.CreateBound(near, far) : Line.CreateBound(far, near);
                    doc.Regenerate();
                    foreach (Connector c in p.ConnectorManager.Connectors)
                        if (c.ConnectorType == ConnectorType.End && c.Origin.DistanceTo(near) < 1 / FT && !c.IsConnectedTo(vc)) c.ConnectTo(vc);
                }
                res.Valves++; res.Created.Add(fi.Id);
                return "";
            }
            catch (Exception ex)
            {
                try { if (fi != null && fi.IsValidObject && !res.Created.Contains(fi.Id)) doc.Delete(fi.Id); } catch { }
                return FirstLine(ex.Message);
            }
        }
    }
}
