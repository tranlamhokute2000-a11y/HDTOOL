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
    public class DrainBuildOptions
    {
        public ElementId LevelId = ElementId.InvalidElementId;
        public ElementId PipeTypeId = ElementId.InvalidElementId;
        public ElementId[] SystemIds = new ElementId[4];   // SP, WP, RWP, VP -> Piping System Type
        public FamilySymbol Trap;                          // xi phông cho Thoát sàn (null = dùng 2 chếch 45°)
        public FamilySymbol Clean;                         // nắp thông tắc (null = chỉ dựng chếch + ống 50mm)
        public FamilySymbol EndCap;                        // nắp bịt đầu chờ ống đứng (null = nắp theo Routing Preferences)
        public FamilySymbol VpTee;                         // tê 90° nối ống thông hơi vào ống thoát (null = Y 45° + chếch 45°)
        public FamilySymbol Wye;                           // Y 45° nối nhánh cùng tuyến / trục đứng / thông tắc (null = theo Routing Preferences)
    }

    public class DrainBuildResult
    {
        public int Pipes, Elbows, Tees, Crosses, Transitions, Risers, Traps, Cleanouts, Caps, Stacks, VpTees;
        public List<string> Failures = new List<string>();
        public int EndCaps, VpStacks, Direct;   // trục thông hơi, Y / tê đặt trực tiếp family (Revit không nhận góc qua NewTeeFitting)
        internal List<string> Notes = new List<string>();   // ống bù Y - chếch đo thực tế
        internal List<KeyValuePair<Pipe, XYZ>> Tops = new List<KeyValuePair<Pipe, XYZ>>();   // đỉnh ống đứng (đầu chờ) cần nắp bịt
        public List<ElementId> Created = new List<ElementId>();
    }

    /// <summary>
    /// Dựng ống thoát nước: ống dốc theo cao độ tim đã giải (DrainModel.Zc), cút / tê (Y 45°) / côn / chữ thập theo Routing Preferences;
    /// ống đứng tại đầu thoát: tim đúng đầu ống CAD, nối ống ngang bằng 2 chếch 45° + đoạn bù 50mm, Thoát sàn nối bằng xi phông.
    /// </summary>
    public static class CadDrainBuilder
    {
        private const double FT = 304.8;

        private class CleanExt { public XYZ P, E, Dh; }
        private class StackJoin { public DrainCluster C; public XYZ Q, J; public GasP S; }

        private class Run { public List<WPiece> Pcs = new List<WPiece>(); public WNode S, E; public string Size; public int Sys; }

        private static List<WPiece> LivePcs(WNode n) { return n.Pcs.Where(p => !p.Gray).ToList(); }

        /// <summary>Gộp 2 đoạn thành 1 ống: thẳng hàng, cùng size, cùng hệ, cùng độ dốc, cùng chiều chảy.</summary>
        private static bool PassThrough(DrainModel m, WNode n)
        {
            List<WPiece> l = LivePcs(n);
            if (l.Count != 2 || n.Con) return false;
            WPiece a = l[0], b = l[1];
            if (!CadWaterService.Par(a.Dir, b.Dir) || a.Eff != b.Eff || a.Sys != b.Sys) return false;
            if (a.Sys == CadDrainService.VP) return true;
            if (Math.Abs(m.SlopeOf(a) - m.SlopeOf(b)) > 1e-6) return false;
            return m.Upstream(a) != n ^ m.Upstream(b) != n;   // nước đi qua: 1 đoạn vào, 1 đoạn ra
        }

        private static List<Run> BuildRuns(DrainModel m)
        {
            List<Run> runs = new List<Run>();
            HashSet<WPiece> seen = new HashSet<WPiece>();
            foreach (WPiece p0 in m.Net.Live)
            {
                if (seen.Contains(p0) || string.IsNullOrEmpty(p0.Eff)) continue;
                Run r = new Run { Size = p0.Eff, Sys = p0.Sys };
                r.Pcs.Add(p0); seen.Add(p0);
                WNode[] ends = new WNode[2];
                for (int side = 0; side < 2; side++)
                {
                    WPiece cur = p0; WNode n = side == 0 ? p0.N1 : p0.N2;
                    while (PassThrough(m, n))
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

        private static double ResolveDiameter(Document doc, PipeType pt, string key, Dictionary<string, double> cache, DrainBuildResult res)
        {
            string ck = pt.Id.IntegerValue + "|" + key;
            double v;
            if (cache.TryGetValue(ck, out v)) return v;
            int num = CadWaterService.SizeNum(key);
            double best = -1;
            List<double[]> sz = new List<double[]>();
            try
            {
                RoutingPreferenceManager rpm = pt.RoutingPreferenceManager;
                int nr = rpm.GetNumberOfRules(RoutingPreferenceRuleGroupType.Segments);
                for (int i = 0; i < nr; i++)
                {
                    PipeSegment seg = doc.GetElement(rpm.GetRule(RoutingPreferenceRuleGroupType.Segments, i).MEPPartId) as PipeSegment;
                    if (seg == null) continue;
                    foreach (MEPSize s in seg.GetSizes()) sz.Add(new[] { s.NominalDiameter * FT, s.OuterDiameter * FT });
                }
            }
            catch { }
            int mi = CadDrainService.MatchSize(key, sz);              // DN50 -> Ø60, DN100 -> Ø110 / 114 nếu Type đặt tên size theo Ø ngoài
            if (mi >= 0) best = sz[mi][0] / FT;
            if (best < 0) { best = num / FT; res.Failures.Add(string.Format("{0}: Routing Preferences của \"{1}\" không có size này - đặt đường kính {2}mm.", key, pt.Name, num)); }
            cache[ck] = best;
            return best;
        }

        private static string Fmt(GasP p) { return (p.X / 1000).ToString("0.00", CultureInfo.InvariantCulture) + "; " + (p.Y / 1000).ToString("0.00", CultureInfo.InvariantCulture) + " m"; }
        private static string FirstLine(string s) { if (string.IsNullOrEmpty(s)) return ""; int i = s.IndexOfAny(new char[] { '\r', '\n' }); return i > 0 ? s.Substring(0, i) : s; }

        private static void SetSilent(Transaction t)
        {
            FailureHandlingOptions fo = t.GetFailureHandlingOptions();
            fo.SetFailuresPreprocessor(new DrainFailures());
            fo.SetClearAfterRollback(true);
            t.SetFailureHandlingOptions(fo);
        }

        [ThreadStatic] private static List<string> _revitFix;   // lỗi Revit báo lúc lưu, tool tự chọn cách xử lý mặc định (không hiện hộp thoại)

        /// <summary>Bỏ cảnh báo; lỗi "cannot be ignored" (mất kết nối / ống bị đảo chiều...) tự áp cách xử lý mặc định của Revit
        /// (Disconnect / Delete) thay vì hiện hộp thoại, ghi lại để báo trong log.</summary>
        private class DrainFailures : IFailuresPreprocessor
        {
            public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
            {
                bool fixedAny = false;
                foreach (FailureMessageAccessor f in fa.GetFailureMessages())
                {
                    try
                    {
                        if (f.GetSeverity() == FailureSeverity.Warning) { fa.DeleteWarning(f); continue; }
                        if (!f.HasResolutions()) continue;
                        if (_revitFix != null) _revitFix.Add(FirstLine(f.GetDescriptionText()) + " (" + f.GetFailingElementIds().Count + " phần tử, Revit tự " + f.GetCurrentResolutionType() + ")");
                        fa.ResolveFailure(f);
                        fixedAny = true;
                    }
                    catch { }
                }
                return fixedAny ? FailureProcessingResult.ProceedWithCommit : FailureProcessingResult.Continue;
            }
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

        private static Connector EndAt(MEPCurve p, XYZ at)
        {
            foreach (Connector c in p.ConnectorManager.Connectors)
                if (c.ConnectorType == ConnectorType.End && c.Origin.DistanceTo(at) < 2 / FT) return c;
            return null;
        }

        private static Pipe NewPipe(Document doc, ElementId sys, ElementId type, ElementId lvl, XYZ a, XYZ b, double dia, DrainBuildResult res, List<ElementId> ids)
        {
            Pipe p = Pipe.Create(doc, sys, type, lvl, a, b);
            Parameter dp = p.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
            if (dp != null && !dp.IsReadOnly) dp.Set(dia);
            ids.Add(p.Id); res.Created.Add(p.Id); res.Pipes++;
            return p;
        }

        private static void Elbow(Document doc, Connector a, Connector b, DrainBuildResult res, string where)
        {
            try
            {
                FamilyInstance f = doc.Create.NewElbowFitting(a, b);
                if (f != null) { res.Elbows++; res.Created.Add(f.Id); }
            }
            catch (Exception ex) { res.Failures.Add("Chếch / cút" + where + ": " + FirstLine(ex.Message) + " - kiểm tra Routing Preferences (Elbow)."); }
        }

        public static DrainBuildResult Build(Document doc, DrainModel m, DrainBuildOptions o)
        {
            DrainBuildResult res = new DrainBuildResult();
            StringBuilder log = new StringBuilder();
            _wyeSym = o.Wye; _direct = 0; _revitFix = new List<string>(); _takes = new Dictionary<string, double>();
            Level lvl = doc.GetElement(o.LevelId) as Level;
            PipeType pt = doc.GetElement(o.PipeTypeId) as PipeType;
            if (lvl == null) { res.Failures.Add("Chưa chọn tầng."); return res; }
            if (pt == null) { res.Failures.Add("Chưa chọn Pipe Type."); return res; }
            double z0 = lvl.Elevation;
            Func<WNode, XYZ> P3 = n => new XYZ(n.P.X / FT, n.P.Y / FT, z0 + m.Zc[n] / FT);

            // Đầu ống có ống đứng: điểm ống ngang dừng (lùi lại để chừa 2 chếch 45°)
            List<WEnd> risers = m.Net.Ends.Where(e => m.HasRiser(e) && m.Zc.ContainsKey(e.N)).ToList();
            Dictionary<WNode, XYZ> endAt = new Dictionary<WNode, XYZ>();
            Dictionary<string, double> dcache = new Dictionary<string, double>();
            Dictionary<WNode, double> back = new Dictionary<WNode, double>();
            // Đầu thông tắc: ống kéo dài 200mm ra phía sau (theo phương ống, giữ độ dốc)
            Dictionary<WNode, CleanExt> ext = new Dictionary<WNode, CleanExt>();
            foreach (WEnd e in m.Net.Ends)
            {
                WNode on = e.P.OtherNode(e.N);
                if (!m.HasClean(e) || !m.Zc.ContainsKey(e.N) || !m.Zc.ContainsKey(on)) continue;
                XYZ p = P3(e.N), d3 = p - P3(on);
                double hl = Math.Sqrt(d3.X * d3.X + d3.Y * d3.Y);
                if (hl < 1e-6) continue;
                ext[e.N] = new CleanExt { P = p, E = p + d3 * (200 / FT / hl), Dh = new XYZ(d3.X / hl, d3.Y / hl, 0) };
            }
            foreach (WEnd e in risers)
            {
                if (ext.ContainsKey(e.N)) continue;                                // thông tắc: nối Y 45° + 1 chếch, không lùi
                double od = m.OdOf(e.P);
                DrainEndCfg cfg = m.Cfg(e.N);
                if (cfg.Fix == CadDrainService.FIX_SAN && o.Trap != null) continue;   // xi phông: tính sau khi đặt family
                double take = 0.45 * od + 15;                                     // ước lượng tâm -> đầu chếch 45°
                double h = (CadDrainService.SpacerMm + 2 * take) / Math.Sqrt(2);  // lùi ngang = hạ đứng
                if (e.P.Len < h + 1.2 * od) { res.Failures.Add("Đầu ống đoạn " + (e.P.Id + 1) + " tại " + Fmt(e.N.P) + ": đoạn ngang " + e.P.Len.ToString("0") + "mm quá ngắn để đặt 2 chếch 45°."); continue; }
                back[e.N] = h;
            }

            // Trục đứng tại điểm cuối: ống ngang dừng ở Q (cách trục h theo phương ngang), nhánh nghiêng 45° xuống điểm Y trên trục
            Dictionary<WNode, StackJoin> sj = new Dictionary<WNode, StackJoin>();
            foreach (DrainCluster c in m.Clusters)
            {
                if (c.Stack == null || c.Out == null || !m.Zc.ContainsKey(c.Out)) continue;
                WPiece po = c.Out.Pcs.FirstOrDefault(p => !p.Gray && c.Pcs.Contains(p));
                if (po == null) continue;
                WNode an = po.OtherNode(c.Out);
                if (!m.Zc.ContainsKey(an)) continue;
                double h = YDropMm(doc, o.SystemIds[Math.Max(0, Math.Min(3, po.Sys))], pt.Id, o.LevelId, ResolveDiameter(doc, pt, po.Eff, dcache, res));
                GasP stk = c.Stack.Value, dA = stk - an.P;
                if (dA.Len < h + 60) { res.Failures.Add("Trục đứng tại " + Fmt(stk) + ": quá gần nút trước điểm cuối - không đủ chỗ Y 45° + chếch."); continue; }
                double lao = Math.Max(1, GasP.Dist(an.P, c.Out.P)), s = (m.Zc[an] - m.Zc[c.Out]) / lao;
                GasP qh = stk - dA.Unit * h;
                double zq = m.Zc[an] - s * GasP.Dist(an.P, qh);
                sj[c.Out] = new StackJoin { C = c, S = stk, Q = new XYZ(qh.X / FT, qh.Y / FT, z0 + zq / FT), J = new XYZ(stk.X / FT, stk.Y / FT, z0 + (zq - h) / FT) };
            }

            // VP chạm ống thoát: đầu ống VP dời đúng lên trên điểm nối (cùng XY) để ống đứng thẳng
            Dictionary<WNode, DrainVpJoin> vj = new Dictionary<WNode, DrainVpJoin>();
            foreach (DrainVpJoin j in m.VpJoins) if (m.Zc.ContainsKey(j.End.N) && !double.IsNaN(m.DrainZAt(j))) vj[j.End.N] = j;

            // Trục đứng thông hơi: ống VP ngang dừng ở Q (cách trục h theo phương ngang), chếch 45° lên điểm Y trên trục (J = Q + h)
            Dictionary<WNode, XYZ[]> vs = new Dictionary<WNode, XYZ[]>();
            foreach (WEnd e in m.VpStacks)
            {
                if (!m.Zc.ContainsKey(e.N)) continue;
                WNode an = e.P.OtherNode(e.N);
                double h = YDropMm(doc, o.SystemIds[CadDrainService.VP], pt.Id, o.LevelId, ResolveDiameter(doc, pt, e.P.Eff, dcache, res));
                GasP stk = m.VpStackAxis(e), dA = stk - an.P;
                if (dA.Len < h + 60) { res.Failures.Add("Trục thông hơi tại " + Fmt(stk) + ": quá gần nút trước đầu ống VP - không đủ chỗ Y 45° + chếch."); continue; }
                GasP qh = stk - dA.Unit * h;
                double zq = z0 + m.Zc[e.N] / FT;
                vs[e.N] = new[] { new XYZ(qh.X / FT, qh.Y / FT, zq), new XYZ(stk.X / FT, stk.Y / FT, zq + h / FT) };
            }

            List<Run> runs = BuildRuns(m);
            List<ElementId> pipeIds = new List<ElementId>();

            using (TransactionGroup tg = new TransactionGroup(doc, "HDTOOL - Dựng Ống Thoát Nước"))
            {
                tg.Start();
                using (Transaction t = new Transaction(doc, "HDTOOL - Dựng Ống Thoát Nước"))
                {
                    t.Start();
                    SetSilent(t);

                    // ---------- 1. Ống ngang dốc ----------
                    foreach (Run r in runs)
                    {
                        ElementId sysId = o.SystemIds[Math.Max(0, Math.Min(3, r.Sys))];
                        if (sysId == null || sysId == ElementId.InvalidElementId) { res.Failures.Add("Chưa chọn hệ Revit cho " + CadDrainService.SysVi[r.Sys] + " (đoạn tại " + Fmt(r.S.P) + ")."); continue; }
                        if (!m.Zc.ContainsKey(r.S) || !m.Zc.ContainsKey(r.E)) { res.Failures.Add("Đoạn " + r.Size + " tại " + Fmt(r.S.P) + ": chưa có cao độ (cụm chưa chỉ điểm cao nhất / điểm cuối)."); continue; }
                        XYZ a = P3(r.S), b = P3(r.E);
                        foreach (WNode n in new[] { r.S, r.E })
                        {
                            XYZ[] vq; if (vs.TryGetValue(n, out vq)) { if (n == r.S) a = vq[0]; else b = vq[0]; continue; }
                            DrainVpJoin vx;
                            if (vj.TryGetValue(n, out vx)) { XYZ top = new XYZ(vx.P.X / FT, vx.P.Y / FT, z0 + m.Zc[n] / FT); if (n == r.S) a = top; else b = top; continue; }
                            StackJoin sx;
                            if (sj.TryGetValue(n, out sx)) { if (n == r.S) a = sx.Q; else b = sx.Q; continue; }
                            CleanExt cx;
                            if (ext.TryGetValue(n, out cx) && !risers.Any(x => x.N == n)) { if (n == r.S) a = cx.E; else b = cx.E; continue; }
                            double h; if (!back.TryGetValue(n, out h)) continue;
                            XYZ me = n == r.S ? a : b, other = n == r.S ? b : a;
                            XYZ d = (other - me); double L = d.GetLength(); if (L < 1e-6) continue;
                            XYZ q = me + d.Normalize() * (h / FT * L / Math.Sqrt(d.X * d.X + d.Y * d.Y));   // lùi h theo phương ngang
                            if (n == r.S) a = q; else b = q;
                            endAt[n] = q;
                        }
                        if (a.DistanceTo(b) * FT < 3) continue;
                        try { NewPipe(doc, sysId, pt.Id, o.LevelId, a, b, ResolveDiameter(doc, pt, r.Size, dcache, res), res, pipeIds); }
                        catch (Exception ex) { res.Failures.Add("Không tạo được ống " + r.Size + " tại " + Fmt(r.S.P) + " (" + FirstLine(ex.Message) + ")"); }
                    }
                    doc.Regenerate();

                    // ---------- 2. Phụ kiện tại nút ----------
                    foreach (WNode n in m.Net.Nodes)
                    {
                        int k = LivePcs(n).Count;
                        if (k < 2 || PassThrough(m, n) || !m.Zc.ContainsKey(n)) continue;
                        List<Connector> cs = FreeEnds(doc, pipeIds, P3(n), 3 / FT);
                        if (cs.Count < 2) continue;
                        string where = " tại " + Fmt(n.P);
                        try
                        {
                            if (cs.Count == 2)
                            {
                                double dot = cs[0].CoordinateSystem.BasisZ.DotProduct(cs[1].CoordinateSystem.BasisZ);
                                if (dot < -0.985)
                                {
                                    if (Math.Abs(cs[0].Radius - cs[1].Radius) * FT < 0.3) cs[0].ConnectTo(cs[1]);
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
                                FamilyInstance f = Wye(doc, m1, m2, br);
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
                            string kind = cs.Count == 2 ? "Cút" : cs.Count == 3 ? "Tê / Y" : "Chữ thập";
                            res.Failures.Add(kind + where + ": không tạo được (" + FirstLine(ex.Message) + ") - kiểm tra Routing Preferences (Junction Y 45°).");
                        }
                    }

                    // ---------- 3. Ống đứng tại đầu thoát ----------
                    foreach (WEnd e in risers)
                    {
                        DrainEndCfg cfg = m.Cfg(e.N);
                        string where = " tại " + Fmt(e.N.P) + " (" + CadDrainService.FixNames[cfg.Fix] + ")";
                        try
                        {
                            if (ext.ContainsKey(e.N)) { CleanRiser(doc, m, e, ext[e.N], o, z0, pipeIds, res, where); continue; }
                            if (cfg.Fix == CadDrainService.FIX_SAN && o.Trap != null) { Trap(doc, m, e, o, lvl, P3, pipeIds, res, where); continue; }
                            XYZ q; if (!endAt.TryGetValue(e.N, out q)) continue;
                            List<Connector> cs = FreeEnds(doc, pipeIds, q, 3 / FT);
                            if (cs.Count != 1) { res.Failures.Add("Ống đứng" + where + ": không tìm thấy đầu ống ngang."); continue; }
                            Connector c0 = cs[0]; Pipe hp = (Pipe)c0.Owner;
                            double dia = hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
                            ElementId sysId = hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
                            double h = back[e.N] / FT;
                            XYZ v = new XYZ(e.N.P.X / FT, e.N.P.Y / FT, q.Z + h);              // điểm gãy trên: đúng tim đầu ống CAD
                            double top = z0 + m.TopOf(e.N) / FT;
                            if (top - v.Z < 50 / FT) { res.Failures.Add("Ống đứng" + where + ": đỉnh " + m.TopOf(e.N).ToString("0") + " thấp hơn điểm nối chếch (" + ((v.Z - z0) * FT).ToString("0") + ") - tăng Đỉnh ống đứng."); continue; }
                            Pipe inc = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, q, v, dia, res, pipeIds);
                            Pipe ver = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, v, new XYZ(v.X, v.Y, top), dia, res, pipeIds);
                            res.Pipes -= 2; res.Risers++; res.Tops.Add(new KeyValuePair<Pipe, XYZ>(ver, new XYZ(v.X, v.Y, top)));
                            doc.Regenerate();
                            Connector i0 = EndAt(inc, q), i1 = EndAt(inc, v), v0 = EndAt(ver, v);
                            if (i0 != null) Elbow(doc, c0, i0, res, where);
                            if (i1 != null && v0 != null) Elbow(doc, i1, v0, res, where);
                        }
                        catch (Exception ex) { res.Failures.Add("Ống đứng" + where + ": " + FirstLine(ex.Message)); }
                    }
                    // ---------- 3b. Trục đứng: Level dưới -> Level trên, Y 45° tại mỗi điểm nối ----------
                    foreach (List<StackJoin> grp in GroupStacks(sj.Values))
                    {
                        string where = " tại " + Fmt(grp[0].S);
                        try { BuildStack(doc, m, grp, o, z0, pipeIds, res, where); }
                        catch (Exception ex) { res.Failures.Add("Trục đứng" + where + ": " + FirstLine(ex.Message)); }
                    }

                    // ---------- 4. Thông tắc: chếch 45° hướng lên + ống 50mm + nắp ----------
                    foreach (KeyValuePair<WNode, CleanExt> kv in ext)
                    {
                        string where = " tại " + Fmt(kv.Key.P);
                        try { Cleanout(doc, m, kv.Key, kv.Value, o, lvl, pipeIds, res, where); }
                        catch (Exception ex) { res.Failures.Add("Thông tắc" + where + ": " + FirstLine(ex.Message)); }
                    }
                    // ---------- 5. VP nối T vào ống thoát: ống đứng từ ống thoát lên cao độ VP ----------
                    foreach (DrainVpJoin j in vj.Values)
                    {
                        string where = " tại " + Fmt(j.P);
                        try { VpTee(doc, m, j, o, z0, pt, dcache, pipeIds, res, where); }
                        catch (Exception ex) { res.Failures.Add("VP nối T" + where + ": " + FirstLine(ex.Message)); }
                    }
                    // ---------- 5b. Trục đứng thông hơi: Level dưới -> Level trên, ống VP ngang chếch 45° lên vào Y 45° ----------
                    foreach (WEnd e in m.VpStacks)
                    {
                        string where = " tại " + Fmt(m.VpStackAxis(e));
                        XYZ[] qj; if (!vs.TryGetValue(e.N, out qj)) continue;
                        try { VpStack(doc, m, e, o, z0, qj[0], qj[1], pipeIds, res, where); }
                        catch (Exception ex) { res.Failures.Add("Trục thông hơi" + where + ": " + FirstLine(ex.Message)); }
                    }
                    // ---------- 6. Nắp bịt đầu chờ ống đứng ----------
                    foreach (KeyValuePair<Pipe, XYZ> tp in res.Tops)
                    {
                        string where = " tại " + (tp.Value.X * FT / 1000).ToString("0.00", CultureInfo.InvariantCulture) + "; " + (tp.Value.Y * FT / 1000).ToString("0.00", CultureInfo.InvariantCulture) + " m";
                        try
                        {
                            if (!tp.Key.IsValidObject) continue;
                            Connector c = EndAt(tp.Key, tp.Value);
                            if (c == null || c.IsConnected) continue;
                            int before = res.Caps;
                            PlaceCap(doc, tp.Key, tp.Value, XYZ.BasisZ, tp.Key.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble(), o.EndCap, lvl, res, where, "Nắp bịt đầu chờ");
                            if (res.Caps > before) { res.Caps = before; res.EndCaps++; }
                        }
                        catch (Exception ex) { res.Failures.Add("Nắp bịt đầu chờ" + where + ": " + FirstLine(ex.Message)); }
                    }
                    t.Commit();
                }
                tg.Assimilate();
            }
            res.Direct = _direct;

            log.AppendLine(string.Format("Ống: {0} | Cút/chếch: {1} | Tê/Y: {2} | Chữ thập: {3} | Côn: {4} | Ống đứng: {5} | Xi phông: {6} | Thông tắc: {7} (nắp {8}) | Trục đứng: {9} | VP nối T: {10} | Nắp đầu chờ: {11} | Trục thông hơi: {12} | Y/tê đặt trực tiếp: {13}", res.Pipes, res.Elbows, res.Tees, res.Crosses, res.Transitions, res.Risers, res.Traps, res.Cleanouts, res.Caps, res.Stacks, res.VpTees, res.EndCaps, res.VpStacks, res.Direct));
            foreach (string f in res.Failures) log.AppendLine("LOI|" + f);
            foreach (string f in res.Notes) log.AppendLine("BU|" + f);
            foreach (string f in _revitFix) log.AppendLine("LOI|Revit báo lúc lưu, đã tự xử lý: " + f);
            res.Failures.AddRange(_revitFix.Select(x => "Revit báo lúc lưu, đã tự xử lý: " + x));
            log.AppendLine(CadDrainService.Describe(m));
            CadGasBuilder.WriteLog("CadDrain_build.log", log.ToString());
            return res;
        }

        private static void SetDia(FamilyInstance fi, double dia)
        {
            foreach (Parameter p in fi.Parameters)
            {
                if (p.IsReadOnly || p.StorageType != StorageType.Double) continue;
                string n = CadWaterService.Fold(p.Definition.Name);
                if (n.Contains("nominal diameter") || n == "diameter" || n == "dn" || n.Contains("duong kinh")) { try { p.Set(dia); } catch { } }
                else if (n.Contains("nominal radius") || n == "radius") { try { p.Set(dia / 2); } catch { } }
            }
        }

        private static Connector OneFree(Document doc, List<ElementId> pipeIds, XYZ at, DrainBuildResult res, string what)
        {
            List<Connector> cs = FreeEnds(doc, pipeIds, at, 3 / FT);
            if (cs.Count != 1) { res.Failures.Add(what + ": không tìm thấy đầu ống ngang."); return null; }
            return cs[0];
        }

        /// <summary>VP nối T: cắt ống thoát tại điểm nối (BreakCurve) hoặc lấy 2 đầu ống sẵn có, ống đứng VP lên tới đầu ống VP ngang, tê + cút.</summary>
        /// <summary>Tê / Y 45°: thử 2 thứ tự đầu ống chính (Revit đo góc nhánh theo đầu thứ nhất, sai thứ tự = "angle too small or too large").
        /// Ưu tiên đầu chính tạo góc nhọn với nhánh.</summary>
        [ThreadStatic] private static FamilySymbol _wyeSym;   // family Y 45° chọn trong form (null = theo Routing Preferences)

        private static FamilyInstance Wye(Document doc, Connector m1, Connector m2, Connector br)
        {
            XYZ b = br.CoordinateSystem.BasisZ;
            Connector a = m1, c = m2;
            if (m2.CoordinateSystem.BasisZ.DotProduct(b) < m1.CoordinateSystem.BasisZ.DotProduct(b) && Math.Abs(m1.Radius - m2.Radius) * FT < 0.3) { a = m2; c = m1; }
            Pipe mp = a.Owner as Pipe;
            string ang = AngleInfo(a, c, br), err;
            // family Y chọn trong form: tạm đặt lên đầu nhóm Junctions (Routing Preferences có thể để tê 90° trước -> nhánh 45° báo lỗi góc)
            if (_wyeSym != null && mp != null)
            {
                try { return TeeWith(doc, mp.PipeType, _wyeSym, a, c, br); }
                catch (Exception ex) { err = FirstLine(ex.Message); }
            }
            else
            {
                try { return doc.Create.NewTeeFitting(a, c, br); }
                catch (Exception ex)
                {
                    err = FirstLine(ex.Message);
                    try { return doc.Create.NewTeeFitting(c, a, br); } catch (Exception) { }
                }
            }
            // Revit không nhận góc nhánh qua NewTeeFitting -> đặt thẳng family, xoay khớp 3 ống rồi nối
            FamilySymbol sym = _wyeSym ?? FirstJunctionSym(doc, mp);
            string e2 = "không có family Junction";
            if (sym != null)
            {
                FamilyInstance f = PlaceDirect(doc, sym, a, c, br, out e2);
                if (f != null) { _direct++; return f; }
            }
            throw new InvalidOperationException(err + " [family " + (sym != null ? sym.FamilyName + " : " + sym.Name : "?") + ", góc nhánh " + ang + "; đặt trực tiếp: " + e2 + "]");
        }

        [ThreadStatic] private static int _direct;
        [ThreadStatic] private static Dictionary<string, double> _takes;   // tổng chiều dài Y 45° (nhánh) + chếch 45° đo thật theo đường kính, mm

        /// <summary>Đo thật tổng phần ống bị Y 45° (phía nhánh) + chếch 45° chiếm: dựng thử ở chỗ xa (ống ngang -> chếch 45° xuống -> Y trên trục đứng)
        /// trong giao dịch tạm rồi trả lại. Lỗi thì dùng ước lượng fb.</summary>
        private static double TakeSumMm(Document doc, ElementId sys, ElementId type, ElementId lvl, double dia, double fb)
        {
            if (_takes == null) _takes = new Dictionary<string, double>();
            if (sys == null || sys == ElementId.InvalidElementId) return fb;
            string key = type.IntegerValue + "|" + (dia * FT).ToString("0.0", CultureInfo.InvariantCulture);
            double r;
            if (_takes.TryGetValue(key, out r)) return r;
            r = fb;
            int keep = _direct;
            bool sub = doc.IsModifiable;
            SubTransaction st = null; Transaction tr = null;
            try
            {
                if (sub) { st = new SubTransaction(doc); st.Start(); }
                else { tr = new Transaction(doc, "HDTOOL - đo phụ kiện"); tr.Start(); SetSilent(tr); }
                double L = 1000 / FT, d = L / Math.Sqrt(2);
                XYZ O = new XYZ(3000, 3000, 300), J = O + new XYZ(d, 0, -d);
                Func<XYZ, XYZ, Pipe> mk = (a, b) => { Pipe p = Pipe.Create(doc, sys, type, lvl, a, b); Parameter dp = p.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM); if (dp != null && !dp.IsReadOnly) dp.Set(dia); return p; };
                Pipe h1 = mk(O - XYZ.BasisX * L, O), inc = mk(O, J), lo = mk(J - XYZ.BasisZ * L, J), up = mk(J, J + XYZ.BasisZ * L);
                doc.Regenerate();
                doc.Create.NewElbowFitting(EndAt(h1, O), EndAt(inc, O));
                Wye(doc, EndAt(lo, J), EndAt(up, J), EndAt(inc, J));
                doc.Regenerate();
                double len = ((LocationCurve)inc.Location).Curve.Length * FT, sum = 1000 - len;
                if (sum > 20 && sum < 800) r = sum;
            }
            catch { }
            finally
            {
                try { if (st != null) st.RollBack(); if (tr != null) tr.RollBack(); } catch { }
                _direct = keep;
            }
            _takes[key] = r;
            return r;
        }

        /// <summary>Hạ / nâng (ngang = đứng) từ tim ống ngang tới điểm Y trên trục để ống bù giữa Y và chếch đúng WyeSpacerMm.</summary>
        private static double YDropMm(Document doc, ElementId sys, ElementId type, ElementId lvl, double dia)
        {
            double od = dia * FT, fb = 2 * (0.78 * od + 2);
            return (CadDrainService.WyeSpacerMm + TakeSumMm(doc, sys, type, lvl, dia, fb)) / Math.Sqrt(2);
        }

        private static FamilySymbol FirstJunctionSym(Document doc, Pipe p)
        {
            try
            {
                RoutingPreferenceManager rpm = p.PipeType.RoutingPreferenceManager;
                if (rpm.GetNumberOfRules(RoutingPreferenceRuleGroupType.Junctions) == 0) return null;
                return doc.GetElement(rpm.GetRule(RoutingPreferenceRuleGroupType.Junctions, 0).MEPPartId) as FamilySymbol;
            }
            catch { return null; }
        }

        private static List<Connector> FitConns(FamilyInstance fi)
        {
            List<Connector> r = new List<Connector>();
            if (fi.MEPModel == null || fi.MEPModel.ConnectorManager == null) return r;
            foreach (Connector c in fi.MEPModel.ConnectorManager.Connectors) if (c.ConnectorType == ConnectorType.End) r.Add(c);
            return r.OrderBy(c => c.Id).ToList();
        }

        private static double Deg(XYZ u, XYZ v) { return Math.Acos(Math.Max(-1, Math.Min(1, u.Normalize().DotProduct(v.Normalize())))) * 180 / Math.PI; }

        /// <summary>Đặt thẳng family tê / Y tại điểm nối: chỉnh size theo ống, chỉnh tham số góc (Angle / Góc) nếu có, xoay khớp phương 3 ống,
        /// dời đầu 3 ống tới đầu nối phụ kiện rồi nối. Lỗi thì trả lại như cũ (SubTransaction), err = lý do.</summary>
        private static FamilyInstance PlaceDirect(Document doc, FamilySymbol sym, Connector a, Connector c, Connector br, out string err)
        {
            err = null;
            Pipe pa = a.Owner as Pipe, pc = c.Owner as Pipe, pb = br.Owner as Pipe;
            if (pa == null || pc == null || pb == null) { err = "đầu nối không phải ống"; return null; }
            XYZ P = a.Origin, pA = a.Origin, pC = c.Origin, pB = br.Origin;
            XYZ ta = a.CoordinateSystem.BasisZ.Negate(), tc = c.CoordinateSystem.BasisZ.Negate(), tb = br.CoordinateSystem.BasisZ.Negate();
            double ra = a.Radius, rc = c.Radius, rb = br.Radius;
            double want = Deg(tb, ta);   // góc giữa đầu nhánh và đầu chính phía ống a
            SubTransaction st = new SubTransaction(doc);
            st.Start();
            try
            {
                if (!sym.IsActive) { sym.Activate(); doc.Regenerate(); }
                FamilyInstance fi = doc.Create.NewFamilyInstance(P, sym, StructuralType.NonStructural);
                doc.Regenerate();
                List<Connector> fc = FitConns(fi);
                if (fc.Count != 3) throw new InvalidOperationException("family có " + fc.Count + " đầu nối (cần 3)");
                // cặp đầu chính = 2 đầu ngược chiều nhất, còn lại là nhánh
                int i0 = 0, i1 = 1; double bd = 2;
                for (int x = 0; x < 3; x++) for (int y = x + 1; y < 3; y++) { double d = fc[x].CoordinateSystem.BasisZ.DotProduct(fc[y].CoordinateSystem.BasisZ); if (d < bd) { bd = d; i0 = x; i1 = y; } }
                int ib = 3 - i0 - i1;
                int idA = fc[i0].Id, idC = fc[i1].Id, idB = fc[ib].Id;
                Func<int, Connector> F = id => FitConns(fi).First(x => x.Id == id);
                // size theo ống
                foreach (KeyValuePair<int, double> kv in new[] { new KeyValuePair<int, double>(idA, ra), new KeyValuePair<int, double>(idC, rc), new KeyValuePair<int, double>(idB, rb) })
                    try { F(kv.Key).Radius = kv.Value; } catch { }
                doc.Regenerate();
                if (Math.Abs(F(idA).Radius - ra) * FT > 0.5) { SetDia(fi, ra * 2); doc.Regenerate(); }
                // góc nhánh: đầu chính khớp ống a = đầu có góc với nhánh gần góc cần nhất
                Func<int, double> fam = id => Deg(F(idB).CoordinateSystem.BasisZ, F(id).CoordinateSystem.BasisZ);
                Func<double> miss = () => Math.Min(Math.Abs(fam(idA) - want), Math.Abs(fam(idC) - want));
                if (miss() > 1)
                {
                    double acute = Math.Min(want, 180 - want) * Math.PI / 180;
                    foreach (Parameter p in fi.Parameters)
                    {
                        if (p.IsReadOnly || p.StorageType != StorageType.Double) continue;
                        string n = CadWaterService.Fold(p.Definition.Name);
                        if (!(n.Contains("angle") || n.Contains("goc"))) continue;
                        double old = p.AsDouble();
                        foreach (double v in new[] { acute, Math.PI - acute, Math.PI / 2 - acute })
                        {
                            try { p.Set(v); doc.Regenerate(); } catch { continue; }
                            if (miss() <= 1) break;
                        }
                        if (miss() <= 1) break;
                        try { p.Set(old); doc.Regenerate(); } catch { }
                    }
                }
                if (Math.Abs(fam(idC) - want) < Math.Abs(fam(idA) - want)) { int t = idA; idA = idC; idC = t; }
                if (Math.Abs(fam(idA) - want) > 3) throw new InvalidOperationException("nhánh family " + fam(idA).ToString("0.#", CultureInfo.InvariantCulture) + "° khác ống " + want.ToString("0.#", CultureInfo.InvariantCulture) + "°, không có tham số góc chỉnh được");
                // xoay: khung (đầu a, nhánh) của family -> khung (ống a, ống nhánh)
                XYZ uf = F(idA).CoordinateSystem.BasisZ.Normalize(), bf = F(idB).CoordinateSystem.BasisZ;
                XYZ vf = (bf - uf * bf.DotProduct(uf)).Normalize(), wf = uf.CrossProduct(vf);
                XYZ ut = ta.Normalize(), vt = (tb - ut * tb.DotProduct(ut)).Normalize(), wt = ut.CrossProduct(vt);
                double[,] R = new double[3, 3];
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) R[i, j] = ut[i] * uf[j] + vt[i] * vf[j] + wt[i] * wf[j];
                double tr = R[0, 0] + R[1, 1] + R[2, 2], th = Math.Acos(Math.Max(-1, Math.Min(1, (tr - 1) / 2)));
                if (th > 1e-6)
                {
                    XYZ ax;
                    if (Math.PI - th < 1e-4)
                    {
                        int k = R[0, 0] >= R[1, 1] && R[0, 0] >= R[2, 2] ? 0 : R[1, 1] >= R[2, 2] ? 1 : 2;
                        ax = new XYZ(R[0, k] + (k == 0 ? 1 : 0), R[1, k] + (k == 1 ? 1 : 0), R[2, k] + (k == 2 ? 1 : 0)).Normalize();
                    }
                    else ax = new XYZ(R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]).Normalize();
                    XYZ org = ((LocationPoint)fi.Location).Point;
                    ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateUnbound(org, ax), th);
                    doc.Regenerate();
                    if (Deg(F(idA).CoordinateSystem.BasisZ, ta) > 2) { ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateUnbound(org, ax), -2 * th); doc.Regenerate(); }
                }
                if (Deg(F(idA).CoordinateSystem.BasisZ, ta) > 2 || Deg(F(idB).CoordinateSystem.BasisZ, tb) > 4)
                    throw new InvalidOperationException("xoay phụ kiện không khớp phương ống");
                // dời: giao tim đầu chính và tim nhánh của phụ kiện -> đúng điểm nối
                XYZ o1 = F(idA).Origin, u1 = F(idA).CoordinateSystem.BasisZ, o2 = F(idB).Origin, d2 = F(idB).CoordinateSystem.BasisZ;
                double bb = u1.DotProduct(d2), den = 1 - bb * bb;
                XYZ w0 = o1 - o2;
                XYZ I = den < 1e-9 ? o1 : o1 + u1 * ((bb * d2.DotProduct(w0) - u1.DotProduct(w0)) / den);
                ElementTransformUtils.MoveElement(doc, fi.Id, P - I);
                doc.Regenerate();
                Func<Pipe, double> pe0R = x => x.Diameter / 2;
                // dời đầu 3 ống tới đầu nối phụ kiện rồi nối
                foreach (KeyValuePair<Pipe, KeyValuePair<XYZ, int>> q in new[] {
                    new KeyValuePair<Pipe, KeyValuePair<XYZ, int>>(pa, new KeyValuePair<XYZ, int>(pA, idA)),
                    new KeyValuePair<Pipe, KeyValuePair<XYZ, int>>(pc, new KeyValuePair<XYZ, int>(pC, idC)),
                    new KeyValuePair<Pipe, KeyValuePair<XYZ, int>>(pb, new KeyValuePair<XYZ, int>(pB, idB)) })
                {
                    Connector f = F(q.Value.Value);
                    LocationCurve lc = (LocationCurve)q.Key.Location;
                    XYZ e0 = lc.Curve.GetEndPoint(0), e1 = lc.Curve.GetEndPoint(1);
                    bool first = e0.DistanceTo(q.Value.Key) < e1.DistanceTo(q.Value.Key);
                    XYZ other = first ? e1 : e0, to = f.Origin;
                    double need = Math.Abs(pe0R(q.Key) - f.Radius) * FT < 0.3 ? 20 : 4 * Math.Max(pe0R(q.Key), f.Radius) * FT + 50;   // khác size: chừa chỗ côn
                    if (other.DistanceTo(to) * FT < need || (to - other).DotProduct(q.Value.Key - other) <= 0)
                        throw new InvalidOperationException("ống dài " + (other.DistanceTo(q.Value.Key) * FT).ToString("0") + "mm, phụ kiện chiếm " + (to.DistanceTo(q.Value.Key) * FT).ToString("0") + "mm" + (need > 20 ? " + côn" : "") + " - 2 điểm nối quá gần nhau");
                    lc.Curve = first ? Line.CreateBound(to, e1) : Line.CreateBound(e0, to);
                    doc.Regenerate();
                    Connector pe = EndAt(q.Key, to);
                    if (pe == null) throw new InvalidOperationException("không tìm thấy đầu ống sau khi dời");
                    f = F(q.Value.Value);
                    if (Math.Abs(pe.Radius - f.Radius) * FT < 0.3) pe.ConnectTo(f);
                    else doc.Create.NewTransitionFitting(f, pe);
                }
                st.Commit();
                return fi;
            }
            catch (Exception ex)
            {
                err = FirstLine(ex.Message);
                try { st.RollBack(); } catch { }
                return null;
            }
        }

        // ---------------- Trục đứng thông hơi: ống VP Level dưới -> Level trên; ống VP ngang dừng ở Q, chếch 45° hướng LÊN vào Y 45° trên trục (J cao hơn Q) ----------------
        private static void VpStack(Document doc, DrainModel m, WEnd e, DrainBuildOptions o, double z0, XYZ q, XYZ j, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            Connector h0 = OneFree(doc, pipeIds, q, res, "Trục thông hơi" + where); if (h0 == null) return;
            Pipe hp = (Pipe)h0.Owner;
            double zb = z0 + m.StackBotMm / FT, zt = z0 + m.StackTopMm / FT;
            if (q.Z - zb < 150 / FT || zt - j.Z < 150 / FT) { res.Failures.Add("Trục thông hơi" + where + ": điểm nối Y (" + ((j.Z - z0) * FT).ToString("0") + ") nằm ngoài Level dưới / trên."); return; }
            double dia = hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
            ElementId sid = hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
            Pipe inc = NewPipe(doc, sid, hp.GetTypeId(), o.LevelId, q, j, dia, res, pipeIds);
            Pipe lo = NewPipe(doc, sid, hp.GetTypeId(), o.LevelId, new XYZ(j.X, j.Y, zb), j, dia, res, pipeIds);
            Pipe up = NewPipe(doc, sid, hp.GetTypeId(), o.LevelId, j, new XYZ(j.X, j.Y, zt), dia, res, pipeIds);
            res.Pipes -= 3; res.VpStacks++;
            doc.Regenerate();
            Connector i0 = EndAt(inc, q); h0 = EndAt(hp, q);
            if (i0 != null && h0 != null) Elbow(doc, h0, i0, res, where);
            Connector l1 = EndAt(lo, j), u0 = EndAt(up, j), i1 = EndAt(inc, j);
            if (l1 == null || u0 == null || i1 == null) { res.Failures.Add("Trục thông hơi" + where + ": không tìm thấy đầu ống tại điểm nối Y."); return; }
            try
            {
                FamilyInstance f = Wye(doc, l1, u0, i1);
                if (f != null) { res.Tees++; res.Created.Add(f.Id); }
            }
            catch (Exception ex) { res.Failures.Add("Y 45° trục thông hơi" + where + ": " + FirstLine(ex.Message) + " - kiểm tra family Y 45° nối nhánh."); }
            SpacerNote(inc, "Trục thông hơi" + where, res);
        }

        private static string AngleInfo(Connector a, Connector c, Connector br)
        {
            XYZ b = br.CoordinateSystem.BasisZ;
            Func<Connector, double> deg = x => Math.Acos(Math.Max(-1, Math.Min(1, x.CoordinateSystem.BasisZ.DotProduct(b)))) * 180 / Math.PI;
            return deg(a).ToString("0.#", CultureInfo.InvariantCulture) + "° / " + deg(c).ToString("0.#", CultureInfo.InvariantCulture) + "°";
        }

        private static string FirstJunction(Document doc, Pipe p)
        {
            try
            {
                RoutingPreferenceManager rpm = p.PipeType.RoutingPreferenceManager;
                if (rpm.GetNumberOfRules(RoutingPreferenceRuleGroupType.Junctions) == 0) return "(không có)";
                FamilySymbol s = doc.GetElement(rpm.GetRule(RoutingPreferenceRuleGroupType.Junctions, 0).MEPPartId) as FamilySymbol;
                return s != null ? s.FamilyName + " : " + s.Name : "?";
            }
            catch { return "?"; }
        }

        /// <summary>Ống thoát (không phải VP) đi qua điểm p, cách 2 đầu ≥ 30mm; null nếu không có.</summary>
        private static Pipe DrainPipeAt(Document doc, IEnumerable<ElementId> ids, XYZ p, ElementId vsys, bool inner)
        {
            foreach (ElementId id in ids)
            {
                Pipe q = doc.GetElement(id) as Pipe;
                if (q == null || !q.IsValidObject) continue;
                if (q.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId() == vsys) continue;
                Line l = ((LocationCurve)q.Location).Curve as Line;
                if (l == null || l.Distance(p) > 3 / FT) continue;
                if (inner && (l.GetEndPoint(0).DistanceTo(p) < 30 / FT || l.GetEndPoint(1).DistanceTo(p) < 30 / FT)) continue;
                return q;
            }
            return null;
        }

        // ---------------- VP nối ống thoát khi chưa có family tê: Y 45° (nhánh xoay lên, ngược chiều chảy) + chếch 45° + ống đứng lên cao độ VP + cút ----------------
        private static void VpWye(Document doc, DrainModel m, DrainVpJoin j, DrainBuildOptions o, double z0, PipeType pt, Dictionary<string, double> dcache, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            XYZ bot = new XYZ(j.P.X / FT, j.P.Y / FT, z0 + m.DrainZAt(j) / FT), top = new XYZ(bot.X, bot.Y, z0 + m.Zc[j.End.N] / FT);
            ElementId vsys = o.SystemIds[CadDrainService.VP];
            if (vsys == null || vsys == ElementId.InvalidElementId) { res.Failures.Add("VP nối T" + where + ": chưa chọn hệ Revit cho Thông hơi (VP)."); return; }
            Pipe hostAt = DrainPipeAt(doc, pipeIds, bot, vsys, false);
            if (hostAt == null) { res.Failures.Add("VP nối T" + where + ": không tìm thấy ống thoát tại điểm nối."); return; }
            // phương ống thoát theo chiều chảy
            XYZ d = ((Line)((LocationCurve)hostAt.Location).Curve).Direction;
            WNode up = m.Upstream(j.Pipe);
            if (up != null)
            {
                GasP q = j.Pipe.OtherNode(up).P;
                if (d.X * (q.X - up.P.X) + d.Y * (q.Y - up.P.Y) < 0) d = d.Negate();
            }
            double odd = m.OdOf(j.Pipe), odv = m.OdOf(j.End.P);
            double L = (CadDrainService.WyeSpacerMm + 0.45 * odd + 15 + 0.45 * odv + 15) / FT;   // nhánh Y -> chếch 45°
            XYZ W = null, K = null, leg = null; Pipe host = null;
            foreach (XYZ a in new[] { d, d.Negate() })                                          // ưu tiên nhánh ngược chiều chảy
            {
                XYZ n = (XYZ.BasisZ - a * XYZ.BasisZ.DotProduct(a)).Normalize();
                XYZ lg = (n - a).Normalize();
                double ah = Math.Sqrt(a.X * a.X + a.Y * a.Y), lh = Math.Sqrt(lg.X * lg.X + lg.Y * lg.Y);
                if (ah < 1e-6) break;
                XYZ w = bot + a * (lh * L / ah);                                                // điểm Y lệch xuôi dòng để ống đứng đúng dưới đầu VP
                Pipe h = DrainPipeAt(doc, pipeIds, w, vsys, true);
                if (h == null) continue;
                W = w; leg = lg; K = w + lg * L; host = h; break;
            }
            if (host == null) { res.Failures.Add("VP nối T" + where + ": ống thoát quá ngắn quanh điểm nối để đặt Y 45° + chếch 45°."); return; }
            top = new XYZ(K.X, K.Y, top.Z);
            if (top.Z - K.Z < 100 / FT) { res.Failures.Add("VP nối T" + where + ": cao độ VP (" + ((top.Z - z0) * FT).ToString("0") + ") không đủ cao hơn ống thoát để đặt Y 45° + chếch 45° (cần > " + ((K.Z - z0) * FT + 100).ToString("0") + ")."); return; }
            ElementId nid = PlumbingUtils.BreakCurve(doc, host.Id, W);
            pipeIds.Add(nid); res.Created.Add(nid);
            doc.Regenerate();
            List<Connector> mains = FreeEnds(doc, new[] { host.Id, nid }, W, 3 / FT);
            if (mains.Count != 2) { res.Failures.Add("VP nối T" + where + ": điểm nối có " + mains.Count + " đầu ống thoát."); return; }
            double dia = ResolveDiameter(doc, pt, j.End.P.Eff, dcache, res);
            Pipe lp = NewPipe(doc, vsys, pt.Id, o.LevelId, W, K, dia, res, pipeIds);
            Pipe ver = NewPipe(doc, vsys, pt.Id, o.LevelId, K, top, dia, res, pipeIds);
            res.Pipes -= 2;
            doc.Regenerate();
            Connector l0 = EndAt(lp, W), l1 = EndAt(lp, K), v0 = EndAt(ver, K), v1 = EndAt(ver, top);
            try
            {
                FamilyInstance f = Wye(doc, mains[0], mains[1], l0);
                if (f != null) { res.Tees++; res.VpTees++; res.Created.Add(f.Id); }
            }
            catch (Exception ex) { res.Failures.Add("VP nối Y 45°" + where + ": " + FirstLine(ex.Message) + " - kiểm tra Routing Preferences (Junction Y 45°)."); }
            if (l1 != null && v0 != null) Elbow(doc, l1, v0, res, where);
            JoinVpTop(doc, pipeIds, new XYZ(bot.X, bot.Y, top.Z), top, ver, v1, res, where);
        }

        // ---------------- VP nối T 90° vào ống thoát: ống đứng từ tim ống thoát lên cao độ VP + cút ----------------
        private static void VpTee(Document doc, DrainModel m, DrainVpJoin j, DrainBuildOptions o, double z0, PipeType pt, Dictionary<string, double> dcache, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            if (o.VpTee == null) { VpWye(doc, m, j, o, z0, pt, dcache, pipeIds, res, where); return; }
            XYZ bot = new XYZ(j.P.X / FT, j.P.Y / FT, z0 + m.DrainZAt(j) / FT), top = new XYZ(bot.X, bot.Y, z0 + m.Zc[j.End.N] / FT);
            ElementId vsys = o.SystemIds[CadDrainService.VP];
            if (vsys == null || vsys == ElementId.InvalidElementId) { res.Failures.Add("VP nối T" + where + ": chưa chọn hệ Revit cho Thông hơi (VP)."); return; }
            if (top.Z - bot.Z < 100 / FT) { res.Failures.Add("VP nối T" + where + ": cao độ VP không cao hơn ống thoát."); return; }
            List<Connector> mains = FreeEnds(doc, pipeIds, bot, 3 / FT);
            if (mains.Count < 2)
            {
                Pipe host = DrainPipeAt(doc, pipeIds, bot, vsys, true);
                if (host == null) { res.Failures.Add("VP nối T" + where + ": không tìm thấy ống thoát tại điểm nối."); return; }
                ElementId nid = PlumbingUtils.BreakCurve(doc, host.Id, bot);
                pipeIds.Add(nid); res.Created.Add(nid);
                doc.Regenerate();
                mains = FreeEnds(doc, new[] { host.Id, nid }, bot, 3 / FT);
            }
            if (mains.Count != 2) { res.Failures.Add("VP nối T" + where + ": điểm nối có " + mains.Count + " đầu ống thoát."); return; }
            double dia = ResolveDiameter(doc, pt, j.End.P.Eff, dcache, res);
            PipeType mt = ((Pipe)mains[0].Owner).PipeType;
            // ống đứng thẳng đứng; Revit không nhận (ống thoát dốc -> lệch 90°) thì ống nhánh vuông góc ống thoát
            XYZ a = mains[0].CoordinateSystem.BasisZ;
            XYZ n = (XYZ.BasisZ - a * XYZ.BasisZ.DotProduct(a)).Normalize();
            string err = null;
            foreach (XYZ dir in new[] { XYZ.BasisZ, n })
            {
                XYZ tp = bot + dir * ((top.Z - bot.Z) / dir.Z);
                Pipe ver = NewPipe(doc, vsys, pt.Id, o.LevelId, bot, tp, dia, res, pipeIds);
                res.Pipes--;
                doc.Regenerate();
                Connector v0 = EndAt(ver, bot), v1 = EndAt(ver, tp);
                try
                {
                    FamilyInstance f = TeeWith(doc, mt, o.VpTee, mains[0], mains[1], v0);
                    if (f != null) { res.Tees++; res.VpTees++; res.Created.Add(f.Id); }
                    JoinVpTop(doc, pipeIds, new XYZ(bot.X, bot.Y, top.Z), tp, ver, v1, res, where);
                    return;
                }
                catch (Exception ex)
                {
                    err = FirstLine(ex.Message);
                    pipeIds.Remove(ver.Id); res.Created.Remove(ver.Id); doc.Delete(ver.Id);
                    doc.Regenerate();
                }
            }
            res.Failures.Add("VP nối T" + where + ": " + err + " - kiểm tra family Tê nối thông hơi.");
        }

        /// <summary>Đặt tê bằng family chỉ định: tạm thêm luật Junction (Tee) lên đầu Routing Preferences của Pipe Type rồi trả lại như cũ.</summary>
        private static FamilyInstance TeeWith(Document doc, PipeType mt, FamilySymbol sym, Connector m1, Connector m2, Connector br)
        {
            if (!sym.IsActive) { sym.Activate(); doc.Regenerate(); }
            RoutingPreferenceManager rpm = mt.RoutingPreferenceManager;
            PreferredJunctionType oldJ = rpm.PreferredJunctionType;
            rpm.PreferredJunctionType = PreferredJunctionType.Tee;
            rpm.AddRule(RoutingPreferenceRuleGroupType.Junctions, new RoutingPreferenceRule(sym.Id, "HDTOOL tạm - tê VP"), 0);
            try { return doc.Create.NewTeeFitting(m1, m2, br); }
            catch (Exception) { try { return doc.Create.NewTeeFitting(m2, m1, br); } catch (Exception) { } throw; }
            finally
            {
                try { rpm.RemoveRule(RoutingPreferenceRuleGroupType.Junctions, 0); } catch { }
                try { rpm.PreferredJunctionType = oldJ; } catch { }
            }
        }

        /// <summary>Nối đỉnh ống đứng VP với ống VP ngang (dời đầu ống ngang về đúng đỉnh ống đứng) bằng cút.</summary>
        private static void JoinVpTop(Document doc, List<ElementId> pipeIds, XYZ near, XYZ top, Pipe ver, Connector v1, DrainBuildResult res, string where)
        {
            List<Connector> hz = FreeEnds(doc, pipeIds, near, 3 / FT).Where(c => c.Owner.Id != ver.Id).ToList();
            if (hz.Count == 1 && v1 != null)
            {
                Pipe hp = hz[0].Owner as Pipe;
                if (hp != null && top.DistanceTo(hz[0].Origin) > 1e-6)
                {
                    LocationCurve lc = (LocationCurve)hp.Location;
                    XYZ e0 = lc.Curve.GetEndPoint(0), e1 = lc.Curve.GetEndPoint(1);
                    bool first = e0.DistanceTo(hz[0].Origin) < e1.DistanceTo(hz[0].Origin);
                    lc.Curve = first ? Line.CreateBound(top, e1) : Line.CreateBound(e0, top);
                    doc.Regenerate();
                    hz[0] = EndAt(hp, top);
                }
                if (hz[0] != null) Elbow(doc, hz[0], v1, res, where);
            }
        }

        private static List<List<StackJoin>> GroupStacks(IEnumerable<StackJoin> all)
        {
            List<List<StackJoin>> r = new List<List<StackJoin>>();
            foreach (StackJoin s in all)
            {
                List<StackJoin> g = r.FirstOrDefault(x => GasP.Dist(x[0].S, s.S) < 30);
                if (g == null) { g = new List<StackJoin>(); r.Add(g); }
                g.Add(s);
            }
            return r;
        }

        // ---------------- Trục đứng: chếch 45° từ ống ngang xuống Y 45° trên trục, trục Level dưới -> Level trên ----------------
        private static void BuildStack(Document doc, DrainModel m, List<StackJoin> grp, DrainBuildOptions o, double z0, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            double zb = z0 + m.StackBotMm / FT, zt = z0 + m.StackTopMm / FT;
            XYZ axis0 = new XYZ(grp[0].S.X / FT, grp[0].S.Y / FT, 0);
            List<KeyValuePair<StackJoin, Pipe>> joins = new List<KeyValuePair<StackJoin, Pipe>>();
            double dia = 0; ElementId sysId = null, typeId = null;
            foreach (StackJoin s in grp.OrderBy(x => x.J.Z))
            {
                List<Connector> cs = FreeEnds(doc, pipeIds, s.Q, 3 / FT);
                if (cs.Count != 1) { res.Failures.Add("Trục đứng" + where + ": không tìm thấy đầu ống ngang cụm " + (m.Clusters.IndexOf(s.C) + 1) + "."); continue; }
                Pipe hp = (Pipe)cs[0].Owner;
                double d = hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
                XYZ j = new XYZ(axis0.X, axis0.Y, s.J.Z);
                if (j.Z < zb + 150 / FT || j.Z > zt - 150 / FT) { res.Failures.Add("Trục đứng" + where + ": điểm nối Y (" + ((j.Z - z0) * FT).ToString("0") + ") nằm ngoài Level dưới / trên."); continue; }
                if (joins.Count > 0 && j.Z - joins[joins.Count - 1].Key.J.Z < 300 / FT) { res.Failures.Add("Trục đứng" + where + ": 2 điểm nối Y cách nhau < 300mm - bỏ nhánh cụm " + (m.Clusters.IndexOf(s.C) + 1) + "."); continue; }
                ElementId sid = hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
                Pipe inc = NewPipe(doc, sid, hp.GetTypeId(), o.LevelId, s.Q, j, d, res, pipeIds);
                doc.Regenerate();
                Connector i0 = EndAt(inc, s.Q);
                if (i0 != null) Elbow(doc, cs[0], i0, res, where);
                s.J = j;
                joins.Add(new KeyValuePair<StackJoin, Pipe>(s, inc));
                if (d > dia) { dia = d; sysId = sid; typeId = hp.GetTypeId(); }
            }
            if (joins.Count == 0) return;
            List<double> zs = new List<double> { zb };
            zs.AddRange(joins.Select(x => x.Key.J.Z)); zs.Add(zt);
            List<Pipe> segs = new List<Pipe>();
            for (int i = 0; i + 1 < zs.Count; i++)
                segs.Add(NewPipe(doc, sysId, typeId, o.LevelId, new XYZ(axis0.X, axis0.Y, zs[i]), new XYZ(axis0.X, axis0.Y, zs[i + 1]), dia, res, pipeIds));
            res.Pipes -= segs.Count; res.Stacks++;
            doc.Regenerate();
            for (int i = 0; i < joins.Count; i++)
            {
                XYZ j = joins[i].Key.J;
                Connector lo = EndAt(segs[i], j), up = EndAt(segs[i + 1], j), br = EndAt(joins[i].Value, j);
                if (lo == null || up == null || br == null) continue;
                try
                {
                    FamilyInstance f = Wye(doc, lo, up, br);
                    if (f != null) { res.Tees++; res.Created.Add(f.Id); }
                }
                catch (Exception ex) { res.Failures.Add("Y 45° trục đứng" + where + ": " + FirstLine(ex.Message) + " - kiểm tra Routing Preferences (Junction Y 45°)."); }
                SpacerNote(joins[i].Value, "Trục đứng" + where, res);
            }
        }

        // ---------------- Ống đứng tại đầu thông tắc: Y 45° đúng tim CAD + 1 chếch 45° lên ống đứng ----------------
        private static void CleanRiser(Document doc, DrainModel m, WEnd e, CleanExt cx, DrainBuildOptions o, double z0, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            Connector c0 = OneFree(doc, pipeIds, cx.P, res, "Ống đứng" + where); if (c0 == null) return;
            Pipe hp = (Pipe)c0.Owner;
            double dia = hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
            ElementId sysId = hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
            double od = m.OdOf(e.P), take = 0.45 * od + 15;
            double h = YDropMm(doc, sysId, hp.GetTypeId(), o.LevelId, dia) / FT;      // nhánh Y 45° nghiêng lên, ngang = đứng = h (ống bù đúng 100mm theo phụ kiện đo thật)
            XYZ v = cx.P + cx.Dh * h + XYZ.BasisZ * h;
            double top = z0 + m.TopOf(e.N) / FT;
            if (top - v.Z < 50 / FT) { res.Failures.Add("Ống đứng" + where + ": đỉnh " + m.TopOf(e.N).ToString("0") + " thấp hơn điểm nối chếch (" + ((v.Z - z0) * FT).ToString("0") + ") - tăng Đỉnh ống đứng."); return; }
            Pipe xp = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, cx.P, cx.E, dia, res, pipeIds);   // đoạn kéo dài 200mm
            Pipe inc = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, cx.P, v, dia, res, pipeIds);
            Pipe ver = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, v, new XYZ(v.X, v.Y, top), dia, res, pipeIds);
            res.Pipes -= 2; res.Risers++; res.Tops.Add(new KeyValuePair<Pipe, XYZ>(ver, new XYZ(v.X, v.Y, top)));
            doc.Regenerate();
            Connector x0 = EndAt(xp, cx.P), i0 = EndAt(inc, cx.P), i1 = EndAt(inc, v), v0 = EndAt(ver, v);
            try
            {
                FamilyInstance f = Wye(doc, c0, x0, i0);
                if (f != null) { res.Tees++; res.Created.Add(f.Id); }
            }
            catch (Exception ex) { res.Failures.Add("Y 45°" + where + ": " + FirstLine(ex.Message) + " - kiểm tra Routing Preferences (Junction Y 45°)."); }
            if (i1 != null && v0 != null) Elbow(doc, i1, v0, res, where);
            SpacerNote(inc, "Ống đứng thông tắc" + where, res);
        }

        /// <summary>Ghi chiều dài ống bù Y 45° - chếch 45° sau khi Revit đã cắt ống theo phụ kiện (chuẩn 100mm).</summary>
        private static void SpacerNote(Pipe p, string where, DrainBuildResult res)
        {
            try
            {
                if (p == null || !p.IsValidObject) return;
                double L = ((LocationCurve)p.Location).Curve.Length * FT;
                res.Notes.Add(where + ": ống bù Y - chếch " + L.ToString("0") + " mm (chuẩn " + CadDrainService.WyeSpacerMm.ToString("0") + ")");
            }
            catch { }
        }

        // ---------------- Thông tắc: cuối đoạn kéo dài 200mm -> chếch 45° hướng lên + ống 50mm + nắp ----------------
        private static void Cleanout(Document doc, DrainModel m, WNode n, CleanExt cx, DrainBuildOptions o, Level lvl, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            Connector c0 = OneFree(doc, pipeIds, cx.E, res, "Thông tắc" + where); if (c0 == null) return;
            Pipe hp = (Pipe)c0.Owner;
            double dia = hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
            ElementId sysId = hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
            WPiece pc = n.Pcs.FirstOrDefault(p => !p.Gray);
            double od = pc != null ? m.OdOf(pc) : dia * FT, take = 0.45 * od + 15;
            XYZ u = (cx.Dh + XYZ.BasisZ).Normalize();
            XYZ c = cx.E + u * ((take + CadDrainService.SpacerMm) / FT);
            Pipe sp = NewPipe(doc, sysId, hp.GetTypeId(), lvl.Id, cx.E, c, dia, res, pipeIds);
            doc.Regenerate();
            Connector s0 = EndAt(sp, cx.E);
            if (s0 != null) Elbow(doc, c0, s0, res, where);
            res.Cleanouts++;
            if (o.Clean != null) PlaceCap(doc, sp, c, u, dia, o.Clean, lvl, res, where, "Nắp thông tắc");
        }

        private static void PlaceCap(Document doc, Pipe sp, XYZ c, XYZ u, double dia, FamilySymbol sym, Level lvl, DrainBuildResult res, string where, string what)
        {
            if (sym != null && !sym.IsActive) { sym.Activate(); doc.Regenerate(); }
            // 1. Pipe Fitting loại Cap (chưa chọn family = nắp theo Routing Preferences): để Revit tự đặt
            try
            {
                if (sym == null || (sym.Category != null && sym.Category.Id.IntegerValue == (int)BuiltInCategory.OST_PipeFitting))
                {
                    PlumbingUtils.PlaceCapOnOpenEnds(doc, sp.Id, sym != null ? sym.Id : ElementId.InvalidElementId);
                    doc.Regenerate();
                    Connector cc = EndAt(sp, c);
                    if (cc != null && cc.IsConnected)
                    {
                        foreach (Connector r in cc.AllRefs) if (r.Owner.Id != sp.Id) res.Created.Add(r.Owner.Id);
                        res.Caps++; return;
                    }
                }
            }
            catch { }
            if (sym == null) { res.Failures.Add(what + where + ": chưa chọn family nắp và Routing Preferences của Pipe Type không có nắp (Cap) - chọn ô Nắp bịt đầu chờ."); return; }
            // 2. Đặt family, quay đầu nối ngược hướng ống rồi nối
            FamilyInstance fi = null;
            try
            {
                fi = doc.Create.NewFamilyInstance(c, sym, lvl, StructuralType.NonStructural);
                SetDia(fi, dia);
                doc.Regenerate();
                List<Connector> ce = InstEnds(fi);
                if (ce.Count == 0) { doc.Delete(fi.Id); res.Failures.Add(what + where + ": family không có đầu nối ống."); return; }
                Connector k = ce[0];
                XYZ want = u.Negate(), have = k.CoordinateSystem.BasisZ;
                double dot = Math.Max(-1, Math.Min(1, have.DotProduct(want)));
                XYZ axis = have.CrossProduct(want);
                if (axis.GetLength() < 1e-6) axis = dot < 0 ? (Math.Abs(have.Z) < 0.9 ? XYZ.BasisZ : XYZ.BasisX).CrossProduct(have) : null;
                if (axis != null && Math.Acos(dot) > 1e-6)
                {
                    ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateBound(k.Origin, k.Origin + axis.Normalize()), Math.Acos(dot));
                    doc.Regenerate();
                }
                k = InstEnds(fi)[0];
                XYZ mv = c - k.Origin;
                if (mv.GetLength() > 1e-9) { ElementTransformUtils.MoveElement(doc, fi.Id, mv); doc.Regenerate(); }
                k = InstEnds(fi)[0];
                Connector pcn = EndAt(sp, c);
                if (pcn != null && !pcn.IsConnected) pcn.ConnectTo(k);
                res.Caps++; res.Created.Add(fi.Id);
            }
            catch (Exception ex)
            {
                try { if (fi != null && fi.IsValidObject) doc.Delete(fi.Id); } catch { }
                res.Failures.Add(what + where + ": " + FirstLine(ex.Message));
            }
        }

        // ---------------- Xi phông (Thoát sàn): đầu vào thẳng đứng đúng tim đầu ống CAD, đầu ra nằm ngang hướng về ống ----------------
        private static List<Connector> InstEnds(FamilyInstance fi)
        {
            List<Connector> r = new List<Connector>();
            try { foreach (Connector c in fi.MEPModel.ConnectorManager.Connectors) if (c.ConnectorType == ConnectorType.End) r.Add(c); } catch { }
            return r;
        }

        private static void Trap(Document doc, DrainModel m, WEnd e, DrainBuildOptions o, Level lvl, Func<WNode, XYZ> P3, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            // ống ngang của đầu này (đầu tự do tại tim CAD)
            List<Connector> cs = FreeEnds(doc, pipeIds, P3(e.N), 3 / FT);
            if (cs.Count != 1) { res.Failures.Add("Xi phông" + where + ": không tìm thấy đầu ống ngang."); return; }
            Connector c0 = cs[0]; Pipe hp = (Pipe)c0.Owner;
            double dia = hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
            ElementId sysId = hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
            Line hl = (Line)((LocationCurve)hp.Location).Curve;
            XYZ endPt = c0.Origin, farPt = hl.GetEndPoint(0).DistanceTo(endPt) < 1e-6 ? hl.GetEndPoint(1) : hl.GetEndPoint(0);
            XYZ toPipe = new XYZ(farPt.X - endPt.X, farPt.Y - endPt.Y, 0).Normalize();   // hướng đầu ra xi phông (về phía ống)

            FamilySymbol sym = o.Trap;
            if (!sym.IsActive) { sym.Activate(); doc.Regenerate(); }
            FamilyInstance fi = null;
            try
            {
                fi = doc.Create.NewFamilyInstance(endPt, sym, lvl, StructuralType.NonStructural);
                SetDia(fi, dia);
                doc.Regenerate();
                List<Connector> ce = InstEnds(fi);
                if (ce.Count != 2) { doc.Delete(fi.Id); res.Failures.Add("Xi phông" + where + ": family cần đúng 2 đầu nối (1 đứng, 1 ngang)."); return; }
                Connector cin = ce.OrderByDescending(c => Math.Abs(c.CoordinateSystem.BasisZ.Z)).First(), cout = ce.First(c => c != cin);
                if (Math.Abs(cin.CoordinateSystem.BasisZ.Z) < 0.7) { doc.Delete(fi.Id); res.Failures.Add("Xi phông" + where + ": family không có đầu nối thẳng đứng."); return; }
                // quay quanh trục đứng qua đầu vào để đầu ra hướng về ống
                XYZ od = cout.CoordinateSystem.BasisZ;
                double ang = Math.Atan2(toPipe.Y, toPipe.X) - Math.Atan2(od.Y, od.X);
                if (Math.Abs(ang) > 1e-6) { ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateBound(cin.Origin, cin.Origin + XYZ.BasisZ), ang); doc.Regenerate(); }
                ce = InstEnds(fi);
                cin = ce.OrderByDescending(c => Math.Abs(c.CoordinateSystem.BasisZ.Z)).First(); cout = ce.First(c => c != cin);
                // dời: đầu vào đúng tim CAD (XY), đầu ra đúng cao độ ống ngang tại vị trí đó
                XYZ moveXY = new XYZ(endPt.X - cin.Origin.X, endPt.Y - cin.Origin.Y, 0);
                XYZ outXY = cout.Origin + moveXY;
                double slopeZ = (farPt.Z - endPt.Z) / Math.Max(1e-9, new XYZ(farPt.X - endPt.X, farPt.Y - endPt.Y, 0).GetLength());
                double dOut = new XYZ(outXY.X - endPt.X, outXY.Y - endPt.Y, 0).GetLength();
                double zOut = endPt.Z + slopeZ * dOut;
                XYZ mv = moveXY + new XYZ(0, 0, zOut - cout.Origin.Z);
                if (mv.GetLength() > 1e-9) { ElementTransformUtils.MoveElement(doc, fi.Id, mv); doc.Regenerate(); }
                ce = InstEnds(fi);
                cin = ce.OrderByDescending(c => Math.Abs(c.CoordinateSystem.BasisZ.Z)).First(); cout = ce.First(c => c != cin);
                // co ống ngang về đầu ra xi phông
                if (farPt.DistanceTo(cout.Origin) < 20 / FT) { doc.Delete(fi.Id); res.Failures.Add("Xi phông" + where + ": ống ngang quá ngắn."); return; }
                LocationCurve lc = (LocationCurve)hp.Location;
                bool firstIsEnd = hl.GetEndPoint(0).DistanceTo(endPt) < 1e-6;
                lc.Curve = firstIsEnd ? Line.CreateBound(cout.Origin, farPt) : Line.CreateBound(farPt, cout.Origin);
                doc.Regenerate();
                Connector hc = EndAt(hp, cout.Origin);
                if (hc != null && !hc.IsConnected) hc.ConnectTo(cout);
                res.Traps++; res.Created.Add(fi.Id);
                // ống đứng từ đầu vào xi phông lên đỉnh
                double top = lvl.Elevation + m.TopOf(e.N) / FT;
                if (top - cin.Origin.Z < 30 / FT) { res.Failures.Add("Xi phông" + where + ": đỉnh ống đứng thấp hơn đầu vào xi phông - tăng Đỉnh ống đứng."); return; }
                Pipe ver = NewPipe(doc, sysId, hp.GetTypeId(), lvl.Id, cin.Origin, new XYZ(cin.Origin.X, cin.Origin.Y, top), dia, res, pipeIds);
                res.Tops.Add(new KeyValuePair<Pipe, XYZ>(ver, new XYZ(cin.Origin.X, cin.Origin.Y, top)));
                res.Pipes--; res.Risers++;
                doc.Regenerate();
                Connector v0 = EndAt(ver, cin.Origin);
                if (v0 != null) v0.ConnectTo(cin);
            }
            catch (Exception ex)
            {
                try { if (fi != null && fi.IsValidObject && !res.Created.Contains(fi.Id)) doc.Delete(fi.Id); } catch { }
                res.Failures.Add("Xi phông" + where + ": " + FirstLine(ex.Message));
            }
        }
    }
}
