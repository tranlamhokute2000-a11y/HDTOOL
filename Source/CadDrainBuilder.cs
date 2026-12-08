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
    }

    public class DrainBuildResult
    {
        public int Pipes, Elbows, Tees, Crosses, Transitions, Risers, Traps, Cleanouts, Caps;
        public List<string> Failures = new List<string>();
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
            if (best < 0 && nomMatch > 0) best = nomMatch;
            if (best < 0) { best = num / FT; res.Failures.Add(string.Format("{0}: Routing Preferences của \"{1}\" không có size này - đặt đường kính {2}mm.", key, pt.Name, num)); }
            cache[ck] = best;
            return best;
        }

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
                            res.Pipes -= 2; res.Risers++;
                            doc.Regenerate();
                            Connector i0 = EndAt(inc, q), i1 = EndAt(inc, v), v0 = EndAt(ver, v);
                            if (i0 != null) Elbow(doc, c0, i0, res, where);
                            if (i1 != null && v0 != null) Elbow(doc, i1, v0, res, where);
                        }
                        catch (Exception ex) { res.Failures.Add("Ống đứng" + where + ": " + FirstLine(ex.Message)); }
                    }
                    // ---------- 4. Thông tắc: chếch 45° hướng lên + ống 50mm + nắp ----------
                    foreach (KeyValuePair<WNode, CleanExt> kv in ext)
                    {
                        string where = " tại " + Fmt(kv.Key.P);
                        try { Cleanout(doc, m, kv.Key, kv.Value, o, lvl, pipeIds, res, where); }
                        catch (Exception ex) { res.Failures.Add("Thông tắc" + where + ": " + FirstLine(ex.Message)); }
                    }
                    t.Commit();
                }
                tg.Assimilate();
            }

            log.AppendLine(string.Format("Ống: {0} | Cút/chếch: {1} | Tê/Y: {2} | Chữ thập: {3} | Côn: {4} | Ống đứng: {5} | Xi phông: {6} | Thông tắc: {7} (nắp {8})", res.Pipes, res.Elbows, res.Tees, res.Crosses, res.Transitions, res.Risers, res.Traps, res.Cleanouts, res.Caps));
            foreach (string f in res.Failures) log.AppendLine("LOI|" + f);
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

        // ---------------- Ống đứng tại đầu thông tắc: Y 45° đúng tim CAD + 1 chếch 45° lên ống đứng ----------------
        private static void CleanRiser(Document doc, DrainModel m, WEnd e, CleanExt cx, DrainBuildOptions o, double z0, List<ElementId> pipeIds, DrainBuildResult res, string where)
        {
            Connector c0 = OneFree(doc, pipeIds, cx.P, res, "Ống đứng" + where); if (c0 == null) return;
            Pipe hp = (Pipe)c0.Owner;
            double dia = hp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM).AsDouble();
            ElementId sysId = hp.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM).AsElementId();
            double od = m.OdOf(e.P), take = 0.45 * od + 15;
            double h = (CadDrainService.SpacerMm + 2 * take) / Math.Sqrt(2) / FT;      // nhánh Y 45° nghiêng lên, ngang = đứng = h
            XYZ v = cx.P + cx.Dh * h + XYZ.BasisZ * h;
            double top = z0 + m.TopOf(e.N) / FT;
            if (top - v.Z < 50 / FT) { res.Failures.Add("Ống đứng" + where + ": đỉnh " + m.TopOf(e.N).ToString("0") + " thấp hơn điểm nối chếch (" + ((v.Z - z0) * FT).ToString("0") + ") - tăng Đỉnh ống đứng."); return; }
            Pipe xp = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, cx.P, cx.E, dia, res, pipeIds);   // đoạn kéo dài 200mm
            Pipe inc = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, cx.P, v, dia, res, pipeIds);
            Pipe ver = NewPipe(doc, sysId, hp.GetTypeId(), o.LevelId, v, new XYZ(v.X, v.Y, top), dia, res, pipeIds);
            res.Pipes -= 2; res.Risers++;
            doc.Regenerate();
            Connector x0 = EndAt(xp, cx.P), i0 = EndAt(inc, cx.P), i1 = EndAt(inc, v), v0 = EndAt(ver, v);
            try
            {
                FamilyInstance f = doc.Create.NewTeeFitting(c0, x0, i0);
                if (f != null) { res.Tees++; res.Created.Add(f.Id); }
            }
            catch (Exception ex) { res.Failures.Add("Y 45°" + where + ": " + FirstLine(ex.Message) + " - kiểm tra Routing Preferences (Junction Y 45°)."); }
            if (i1 != null && v0 != null) Elbow(doc, i1, v0, res, where);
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
            if (o.Clean != null) PlaceCap(doc, sp, c, u, dia, o.Clean, lvl, res, where);
        }

        private static void PlaceCap(Document doc, Pipe sp, XYZ c, XYZ u, double dia, FamilySymbol sym, Level lvl, DrainBuildResult res, string where)
        {
            if (!sym.IsActive) { sym.Activate(); doc.Regenerate(); }
            // 1. Pipe Fitting loại Cap: để Revit tự đặt
            try
            {
                if (sym.Category != null && sym.Category.Id.IntegerValue == (int)BuiltInCategory.OST_PipeFitting)
                {
                    PlumbingUtils.PlaceCapOnOpenEnds(doc, sp.Id, sym.Id);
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
            // 2. Đặt family, quay đầu nối ngược hướng ống rồi nối
            FamilyInstance fi = null;
            try
            {
                fi = doc.Create.NewFamilyInstance(c, sym, lvl, StructuralType.NonStructural);
                SetDia(fi, dia);
                doc.Regenerate();
                List<Connector> ce = InstEnds(fi);
                if (ce.Count == 0) { doc.Delete(fi.Id); res.Failures.Add("Nắp thông tắc" + where + ": family không có đầu nối ống."); return; }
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
                res.Failures.Add("Nắp thông tắc" + where + ": " + FirstLine(ex.Message));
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
