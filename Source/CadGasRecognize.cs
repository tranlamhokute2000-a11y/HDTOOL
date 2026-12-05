using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HDTool
{
    /// <summary>
    /// Nhận diện mạng ống gas 1 nét: ghép tuyến qua cút, tìm chỗ chia (refnet vẽ hở / chữ T / 3 nét chung điểm),
    /// xác định đầu vào - nhánh thẳng - nhánh rẽ, gán size từ ghi chú (mũi tên trước, text gần sau).
    /// </summary>
    public static partial class CadGasService
    {
        public static bool LayerEq(string a, string b)
        {
            Func<string, string> n = s => (s ?? "").Replace('|', '!').Trim();
            return string.Equals(n(a), n(b), StringComparison.OrdinalIgnoreCase);
        }

        private static double DistPtSeg(GasP p, GasP a, GasP b, out double t, out GasP q)
        {
            GasP ab = b - a;
            double L = GasP.Dot(ab, ab);
            t = L < 1e-12 ? 0 : GasP.Dot(p - a, ab) / L;
            if (t < 0) t = 0; if (t > 1) t = 1;
            q = a + ab * t;
            return GasP.Dist(p, q);
        }

        public static double DistToRun(GasP p, List<GasP> pts)
        {
            double best = double.MaxValue, t; GasP q;
            for (int i = 0; i + 1 < pts.Count; i++) best = Math.Min(best, DistPtSeg(p, pts[i], pts[i + 1], out t, out q));
            return best;
        }

        private const double FILLET_MAX = 450.0; // tổng chiều dài đoạn bo cong / vát góc trong CAD tối đa (mm)

        /// <summary>
        /// Góc bo cong / vát trong CAD (cung -> dây cung, 1 hoặc vài đoạn ngắn nối 2 ống thẳng) -> bỏ đoạn ngắn, kéo dài 2 ống thẳng
        /// tới giao điểm tiếp tuyến: 1 góc = 1 cút (vuông hoặc chếch) theo Routing Preferences, không dựng 2 cút 45° bám đường cong.
        /// Chỉ áp cho đoạn ngắn nằm giữa tuyến (không đụng đầu nối chỗ chia), 2 ống không song song, các đoạn ngắn rẽ cùng chiều.
        /// </summary>
        public static List<GasP> SquareCorners(List<GasP> src)
        {
            List<GasP> p = new List<GasP>(src);
            bool changed = true;
            while (changed && p.Count > 3)
            {
                changed = false;
                for (int i = 1; i + 2 < p.Count && !changed; i++)
                {
                    // Chuỗi đoạn ngắn p[i]..p[j] nằm giữa 2 đoạn dài (p[i-1],p[i]) và (p[j],p[j+1])
                    int j = i; double sl = 0;
                    while (j + 1 < p.Count - 1 && sl + GasP.Dist(p[j], p[j + 1]) <= FILLET_MAX) { sl += GasP.Dist(p[j], p[j + 1]); j++; }
                    if (j == i) continue;
                    double l0 = GasP.Dist(p[i - 1], p[i]), l1 = GasP.Dist(p[j], p[j + 1]);
                    if (l0 < 1 || l1 < 1) continue;
                    GasP d0 = (p[i] - p[i - 1]) * (1.0 / l0), d1 = (p[j + 1] - p[j]) * (1.0 / l1);
                    double cr = GasP.Cross(d0, d1);
                    if (Math.Abs(cr) < 0.09) continue; // song song (lệch tim kiểu chữ Z) -> giữ nguyên
                    // Các đoạn ngắn phải rẽ cùng chiều với góc tổng (là đường cong/vát, không phải khúc gấp)
                    bool fillet = true; GasP prev = d0;
                    for (int k = i; k < j && fillet; k++)
                    {
                        double lk = GasP.Dist(p[k], p[k + 1]); if (lk < 1e-6) continue;
                        GasP dk = (p[k + 1] - p[k]) * (1.0 / lk);
                        if (GasP.Cross(prev, dk) * cr < -1e-6 || GasP.Cross(dk, d1) * cr < -1e-6) fillet = false;
                        prev = dk;
                    }
                    if (!fillet) continue;
                    // Giao điểm 2 đường thẳng: p[i] + d0*t = p[j] + d1*u
                    double t = GasP.Cross(p[j] - p[i], d1) / cr;
                    GasP x = p[i] + d0 * t;
                    double u = GasP.Dot(x - p[j], d1);
                    if (t < -1 || u > 1 || t > FILLET_MAX * 1.5 || -u > FILLET_MAX * 1.5) continue;
                    if (GasP.Dot(x - p[i - 1], d0) < 1 || GasP.Dot(p[j + 1] - x, d1) < 1) continue;
                    p.RemoveRange(i, j - i + 1); p.Insert(i, x);
                    changed = true;
                }
            }
            return p;
        }

        /// <summary>Khoảng cách từ dòng chữ chứa size (trục đầu-cuối) tới tuyến ống; không có trục thì dùng tâm chữ.</summary>
        public static double DistTextToRun(GasRawText t, List<GasP> pts)
        {
            if (!t.HasAxis) return DistToRun(t.Pos, pts);
            double best = double.MaxValue, u; GasP q;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                GasP a = pts[i], b = pts[i + 1];
                if (SegCross(t.AxisA, t.AxisB, a, b)) return 0;
                best = Math.Min(best, Math.Min(DistPtSeg(t.AxisA, a, b, out u, out q), DistPtSeg(t.AxisB, a, b, out u, out q)));
                best = Math.Min(best, Math.Min(DistPtSeg(a, t.AxisA, t.AxisB, out u, out q), DistPtSeg(b, t.AxisA, t.AxisB, out u, out q)));
            }
            return best;
        }

        private static bool SegCross(GasP p1, GasP p2, GasP p3, GasP p4)
        {
            double d1 = GasP.Cross(p4 - p3, p1 - p3), d2 = GasP.Cross(p4 - p3, p2 - p3), d3 = GasP.Cross(p2 - p1, p3 - p1), d4 = GasP.Cross(p2 - p1, p4 - p1);
            return d1 * d2 < 0 && d3 * d4 < 0;
        }

        public static List<GasP> CleanPath(List<GasP> src)
        {
            List<GasP> r = new List<GasP>();
            foreach (GasP p in src) if (r.Count == 0 || GasP.Dist(r[r.Count - 1], p) > 1.0) r.Add(p);
            bool changed = true;
            while (changed && r.Count > 2)
            {
                changed = false;
                for (int i = 1; i + 1 < r.Count; i++)
                {
                    GasP u = (r[i] - r[i - 1]).Unit, v = (r[i + 1] - r[i]).Unit;
                    if (Math.Abs(GasP.Cross(u, v)) < 0.0175 && GasP.Dot(u, v) > 0) { r.RemoveAt(i); changed = true; break; }
                }
            }
            return r;
        }

        private class EndRec { public int Piece; public bool AtStart; public int Node; }

        public static GasNetwork Recognize(GasRawData d, string layer, GasP? boxMin, GasP? boxMax)
        {
            GasNetwork net = new GasNetwork();
            net.Layer = layer;

            // ---------- 1. Nét trên layer ống (cắt theo vùng chọn nếu có) ----------
            List<List<GasP>> pcs = new List<List<GasP>>();
            List<int> pcSrc = new List<int>();
            for (int pi = 0; pi < d.Polys.Count; pi++)
            {
                GasRawPoly rp = d.Polys[pi];
                if (!LayerEq(rp.Layer, layer)) continue;
                List<GasP> cur = new List<GasP>();
                for (int k = 0; k + 1 < rp.Pts.Count; k++)
                {
                    bool keep = true;
                    if (boxMin.HasValue && boxMax.HasValue)
                    {
                        GasP m = (rp.Pts[k] + rp.Pts[k + 1]) * 0.5;
                        keep = m.X >= boxMin.Value.X && m.X <= boxMax.Value.X && m.Y >= boxMin.Value.Y && m.Y <= boxMax.Value.Y;
                    }
                    if (keep) { if (cur.Count == 0) cur.Add(rp.Pts[k]); cur.Add(rp.Pts[k + 1]); }
                    else if (cur.Count > 0) { AddPiece(pcs, pcSrc, cur, pi); cur = new List<GasP>(); }
                }
                if (cur.Count > 0) AddPiece(pcs, pcSrc, cur, pi);
            }

            // ---------- 2. Chữ T: đầu ống chạm giữa ống khác -> cắt ống đó ----------
            Dictionary<int, List<KeyValuePair<double, GasP>>> splits = new Dictionary<int, List<KeyValuePair<double, GasP>>>();
            List<GasP> tPoints = new List<GasP>();
            for (int a = 0; a < pcs.Count; a++)
            {
                for (int e = 0; e < 2; e++)
                {
                    List<GasP> pa = pcs[a];
                    GasP p = e == 0 ? pa[0] : pa[pa.Count - 1];
                    GasP dIn = e == 0 ? (pa[1] - pa[0]).Unit : (pa[pa.Count - 2] - pa[pa.Count - 1]).Unit;
                    double bestD = TOL_T; int bestB = -1; double bestKey = 0; GasP bestQ = p;
                    for (int b = 0; b < pcs.Count; b++)
                    {
                        if (b == a) continue;
                        List<GasP> pb = pcs[b];
                        if (GasP.Dist(p, pb[0]) < TOL_NODE || GasP.Dist(p, pb[pb.Count - 1]) < TOL_NODE) continue;
                        for (int k = 0; k + 1 < pb.Count; k++)
                        {
                            double t; GasP q;
                            double dd = DistPtSeg(p, pb[k], pb[k + 1], out t, out q);
                            if (dd >= bestD) continue;
                            if (GasP.Dist(q, pb[0]) < TOL_NODE || GasP.Dist(q, pb[pb.Count - 1]) < TOL_NODE) continue;
                            if (Math.Abs(GasP.Dot((pb[k + 1] - pb[k]).Unit, dIn)) > 0.9) continue; // chồng thẳng hàng, không phải chữ T
                            bestD = dd; bestB = b; bestKey = k + t; bestQ = q;
                        }
                    }
                    if (bestB < 0) continue;
                    if (e == 0) pa[0] = bestQ; else pa[pa.Count - 1] = bestQ;
                    if (!splits.ContainsKey(bestB)) splits[bestB] = new List<KeyValuePair<double, GasP>>();
                    if (!splits[bestB].Any(s => GasP.Dist(s.Value, bestQ) < TOL_NODE)) splits[bestB].Add(new KeyValuePair<double, GasP>(bestKey, bestQ));
                    tPoints.Add(bestQ);
                }
            }
            if (splits.Count > 0)
            {
                List<List<GasP>> np = new List<List<GasP>>(); List<int> ns = new List<int>();
                for (int b = 0; b < pcs.Count; b++)
                {
                    if (!splits.ContainsKey(b)) { np.Add(pcs[b]); ns.Add(pcSrc[b]); continue; }
                    List<GasP> pb = pcs[b];
                    List<KeyValuePair<double, GasP>> sp = splits[b].OrderBy(s => s.Key).ToList();
                    List<GasP> cur = new List<GasP>(); cur.Add(pb[0]);
                    int si = 0;
                    for (int k = 0; k + 1 < pb.Count; k++)
                    {
                        while (si < sp.Count && sp[si].Key < k + 1)
                        {
                            cur.Add(sp[si].Value); np.Add(CleanPath(cur)); ns.Add(pcSrc[b]);
                            cur = new List<GasP>(); cur.Add(sp[si].Value); si++;
                        }
                        cur.Add(pb[k + 1]);
                    }
                    np.Add(CleanPath(cur)); ns.Add(pcSrc[b]);
                }
                pcs = new List<List<GasP>>(); pcSrc = new List<int>();
                for (int i = 0; i < np.Count; i++) if (np[i].Count >= 2) { pcs.Add(np[i]); pcSrc.Add(ns[i]); }
            }

            // ---------- 3. Gom đầu ống chung điểm thành nút ----------
            List<EndRec> ends = new List<EndRec>();
            for (int i = 0; i < pcs.Count; i++) { ends.Add(new EndRec { Piece = i, AtStart = true }); ends.Add(new EndRec { Piece = i, AtStart = false }); }
            int[] uf = new int[ends.Count];
            for (int i = 0; i < uf.Length; i++) uf[i] = i;
            Func<int, int> find = null;
            find = x => { while (uf[x] != x) { uf[x] = uf[uf[x]]; x = uf[x]; } return x; };
            Action<int, int> union = (x, y) => { int rx = find(x), ry = find(y); if (rx != ry) uf[rx] = ry; };
            Func<EndRec, GasP> endPt = er => er.AtStart ? pcs[er.Piece][0] : pcs[er.Piece][pcs[er.Piece].Count - 1];
            Func<EndRec, GasP> endDir = er =>
            {
                List<GasP> p = pcs[er.Piece];
                return er.AtStart ? (p[1] - p[0]).Unit : (p[p.Count - 2] - p[p.Count - 1]).Unit;
            };
            for (int i = 0; i < ends.Count; i++)
                for (int j = i + 1; j < ends.Count; j++)
                    if (GasP.Dist(endPt(ends[i]), endPt(ends[j])) < TOL_NODE) union(i, j);

            // ---------- 4. Refnet vẽ hở: cụm 3 đầu tự do (2 đầu thẳng hàng đối nhau + 1 nhánh) ----------
            Func<int, int> degree = x => { int r = find(x), c = 0; for (int i = 0; i < ends.Count; i++) if (find(i) == r) c++; return c; };
            List<int> free = new List<int>();
            for (int i = 0; i < ends.Count; i++) if (degree(i) == 1) free.Add(i);
            HashSet<int> gapRoots = new HashSet<int>();
            List<Tuple<double, int, int, int>> cands = new List<Tuple<double, int, int, int>>();
            for (int x = 0; x < free.Count; x++)
            {
                int i = free[x]; GasP pi = endPt(ends[i]), di = endDir(ends[i]);
                for (int y = 0; y < free.Count; y++)
                {
                    if (x == y) continue;
                    int j = free[y];
                    if (ends[j].Piece == ends[i].Piece) continue;
                    GasP pj = endPt(ends[j]), dj = endDir(ends[j]);
                    if (GasP.Dist(pi, pj) > GAP_R || GasP.Dot(di, dj) > -0.94) continue;
                    double s = GasP.Dot(pj - pi, di), lat = Math.Abs(GasP.Cross(di, pj - pi));
                    if (s > 150 || lat > 80) continue;
                    int bestK = -1; double bestScore = double.MaxValue;
                    foreach (int k in free)
                    {
                        if (k == i || k == j || ends[k].Piece == ends[i].Piece || ends[k].Piece == ends[j].Piece) continue;
                        GasP pk = endPt(ends[k]);
                        double m = Math.Min(GasP.Dist(pk, pi), GasP.Dist(pk, pj));
                        double latK = Math.Abs(GasP.Cross(di, pk - pi));
                        if (m > GAP_R || latK > 600) continue;
                        double sc = lat + m * 0.2 + latK * 0.1 + Math.Abs(s) * 0.05;
                        if (sc < bestScore) { bestScore = sc; bestK = k; }
                    }
                    if (bestK >= 0 && i < j) cands.Add(Tuple.Create(bestScore, i, j, bestK));
                }
            }
            HashSet<int> used = new HashSet<int>();
            foreach (Tuple<double, int, int, int> c in cands.OrderBy(c => c.Item1))
            {
                if (used.Contains(c.Item2) || used.Contains(c.Item3) || used.Contains(c.Item4)) continue;
                used.Add(c.Item2); used.Add(c.Item3); used.Add(c.Item4);
                union(c.Item2, c.Item3); union(c.Item2, c.Item4);
                gapRoots.Add(find(c.Item2));
            }
            // 2 đầu thẳng hàng hở nhau (nét vẽ đứt) -> nối liền
            for (int x = 0; x < free.Count; x++)
            {
                int i = free[x]; if (used.Contains(i)) continue;
                for (int y = x + 1; y < free.Count; y++)
                {
                    int j = free[y]; if (used.Contains(j) || used.Contains(i) || ends[i].Piece == ends[j].Piece) continue;
                    GasP pi = endPt(ends[i]), pj = endPt(ends[j]), di = endDir(ends[i]), dj = endDir(ends[j]);
                    if (GasP.Dist(pi, pj) > GAP_JOIN || GasP.Dot(di, dj) > -0.94) continue;
                    if (Math.Abs(GasP.Cross(di, pj - pi)) > 30 || GasP.Dot(pj - pi, di) > 150) continue;
                    union(i, j); used.Add(i); used.Add(j);
                }
            }
            foreach (int r in gapRoots.ToList()) { gapRoots.Remove(r); gapRoots.Add(find(r)); }
            for (int i = 0; i < ends.Count; i++) ends[i].Node = find(i);
            Dictionary<int, int> deg = new Dictionary<int, int>();
            foreach (EndRec er in ends) { int v; deg.TryGetValue(er.Node, out v); deg[er.Node] = v + 1; }

            // ---------- 5. Ghép tuyến qua nút bậc 2 (cút / nét nối tiếp) ----------
            bool[] vis = new bool[pcs.Count];
            List<int> runStartNode = new List<int>(), runEndNode = new List<int>();
            Func<int, bool, EndRec> endOf = (piece, atStart) => ends[piece * 2 + (atStart ? 0 : 1)];
            Action<int, bool> walk = null;
            walk = (startPiece, fromStart) =>
            {
                GasRun run = new GasRun();
                int piece = startPiece; bool enterAtStart = fromStart;
                int firstNode = endOf(piece, enterAtStart).Node, lastNode = firstNode;
                List<GasP> path = new List<GasP>();
                while (true)
                {
                    vis[piece] = true;
                    if (!run.SourcePolys.Contains(pcSrc[piece])) run.SourcePolys.Add(pcSrc[piece]);
                    List<GasP> seg = new List<GasP>(pcs[piece]);
                    if (!enterAtStart) seg.Reverse();
                    if (path.Count == 0) path.AddRange(seg);
                    else
                    {
                        GasP L = path[path.Count - 1], F = seg[0];
                        bool collinear = path.Count >= 2 && seg.Count >= 2 &&
                            GasP.Dot((L - path[path.Count - 2]).Unit, (seg[1] - F).Unit) > 0.99;
                        if (collinear) { path.RemoveAt(path.Count - 1); path.AddRange(seg.Skip(1)); }
                        else path.AddRange(seg.Skip(1));
                    }
                    EndRec exit = endOf(piece, !enterAtStart);
                    lastNode = exit.Node;
                    if (deg[lastNode] != 2) break;
                    EndRec next = ends.FirstOrDefault(er => er.Node == lastNode && !(er.Piece == piece && er.AtStart == exit.AtStart));
                    if (next == null || vis[next.Piece]) break;
                    piece = next.Piece; enterAtStart = next.AtStart;
                }
                run.Pts = SquareCorners(CleanPath(path));
                if (run.Pts.Count < 2) return;
                run.Id = net.Runs.Count;
                net.Runs.Add(run);
                runStartNode.Add(firstNode); runEndNode.Add(lastNode);
            };
            for (int i = 0; i < pcs.Count; i++)
            {
                if (vis[i]) continue;
                if (deg[endOf(i, true).Node] != 2) walk(i, true);
                else if (deg[endOf(i, false).Node] != 2) walk(i, false);
            }
            for (int i = 0; i < pcs.Count; i++) if (!vis[i]) walk(i, true); // vòng kín

            // ---------- 6. Chỗ chia ----------
            Dictionary<int, GasJunction> jByNode = new Dictionary<int, GasJunction>();
            for (int r = 0; r < net.Runs.Count; r++)
            {
                for (int e = 0; e < 2; e++)
                {
                    int node = e == 0 ? runStartNode[r] : runEndNode[r];
                    if (deg[node] < 3) continue;
                    GasJunction j;
                    if (!jByNode.TryGetValue(node, out j))
                    {
                        j = new GasJunction(); j.Id = net.Junctions.Count; jByNode[node] = j; net.Junctions.Add(j);
                        j.Kind = gapRoots.Contains(node) ? "Khe" : "Diem";
                    }
                    GasRun run = net.Runs[r];
                    GasLeg leg = new GasLeg();
                    leg.RunId = r; leg.AtStart = e == 0;
                    leg.P = leg.AtStart ? run.Pts[0] : run.Pts[run.Pts.Count - 1];
                    leg.Dir = leg.AtStart ? (run.Pts[1] - run.Pts[0]).Unit : (run.Pts[run.Pts.Count - 2] - run.Pts[run.Pts.Count - 1]).Unit;
                    j.Legs.Add(leg);
                    if (leg.AtStart) run.StartJunction = j.Id; else run.EndJunction = j.Id;
                }
            }
            foreach (GasJunction j in net.Junctions)
            {
                double sx = 0, sy = 0; foreach (GasLeg l in j.Legs) { sx += l.P.X; sy += l.P.Y; }
                j.Center = new GasP(sx / j.Legs.Count, sy / j.Legs.Count);
                if (j.Kind != "Khe" && tPoints.Any(t => GasP.Dist(t, j.Center) < TOL_NODE)) j.Kind = "T";
                // Block refnet gần chỗ chia
                double bd = 700; GasRawInsert bi = null;
                foreach (GasRawInsert ins in d.Inserts)
                {
                    bool cand = LayerEq(ins.Layer, layer) || ins.Name.IndexOf("REF", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!cand) continue;
                    double dd = GasP.Dist(ins.Pos, j.Center);
                    if (dd < bd) { bd = dd; bi = ins; }
                }
                if (bi != null) { j.FromBlock = true; j.BlockName = bi.Name; }
            }
            foreach (GasRawInsert ins in d.Inserts)
                if ((LayerEq(ins.Layer, layer) || ins.Name.IndexOf("REF", StringComparison.OrdinalIgnoreCase) >= 0) &&
                    net.Runs.Any(r => DistToRun(ins.Pos, r.Pts) < 1500)) net.Blocks.Add(ins);

            // ---------- 7. Gán size từ ghi chú ----------
            List<GasRawText> texts = d.Texts.Select(t => new GasRawText { Layer = t.Layer, Content = t.Content, Pos = t.Pos, Height = t.Height, Rot = t.Rot, IsMLeader = t.IsMLeader, Arrows = new List<GasP>(t.Arrows),
                Lines = new List<string>(t.Lines), AxisA = t.AxisA, AxisB = t.AxisB, HasAxis = t.HasAxis }).ToList();
            foreach (List<GasP> ld in d.Leaders)
            {
                GasP tail = ld[ld.Count - 1]; GasRawText best = null; double bd = 1500;
                foreach (GasRawText t in texts)
                {
                    if (t.IsMLeader) continue;
                    double dd = GasP.Dist(t.Pos, tail);
                    if (dd < bd) { bd = dd; best = t; }
                }
                if (best != null) best.Arrows.Add(ld[0]);
            }
            foreach (GasRawText t in texts)
            {
                double a, b;
                if (!TryParseSize(t.Content, out a, out b)) continue;
                net.SizeTexts.Add(t);
                bool hit = false;
                foreach (GasP ar in t.Arrows)
                {
                    GasRun bestRun = null; double bd = ARROW_TOL;
                    foreach (GasRun r in net.Runs) { double dd = DistToRun(ar, r.Pts); if (dd < bd) { bd = dd; bestRun = r; } }
                    if (bestRun == null) continue;
                    hit = true;
                    if (bestRun.Source != GasSizeSource.Arrow || bd < bestRun.LabelDist)
                    { bestRun.A = a; bestRun.B = b; bestRun.LabelRaw = t.Content; bestRun.Source = GasSizeSource.Arrow; bestRun.LabelDist = bd; }
                }
                if (hit) { net.ArrowTextCount++; continue; }
                net.PlainTextCount++;
                GasRun nr = null; double nd = TEXT_TOL;
                foreach (GasRun r in net.Runs)
                {
                    if (r.Source == GasSizeSource.Arrow) continue;
                    double dd = DistToRun(t.Pos, r.Pts);
                    if (dd < nd) { nd = dd; nr = r; }
                }
                // Tâm chữ xa mọi ống (chữ dài đặt cạnh ống đứng...) -> đo theo cả dòng chứa size
                if (nr == null && t.HasAxis)
                    foreach (GasRun r in net.Runs)
                    {
                        if (r.Source == GasSizeSource.Arrow) continue;
                        double dd = DistTextToRun(t, r.Pts);
                        if (dd < nd) { nd = dd; nr = r; }
                    }
                if (nr != null && nd < nr.LabelDist) { nr.A = a; nr.B = b; nr.LabelRaw = t.Content; nr.Source = GasSizeSource.Text; nr.LabelDist = nd; }
            }
            foreach (GasRun r in net.Runs) if (r.HasLabel && r.SourcePolys.Count > 1 && r.Source == GasSizeSource.Text) r.Source = GasSizeSource.Propagated;

            // ---------- 8. Đầu vào / nhánh thẳng / nhánh rẽ ----------
            AssignRoles(net);
            return net;
        }

        private static void AddPiece(List<List<GasP>> pcs, List<int> src, List<GasP> pts, int s)
        {
            List<GasP> c = CleanPath(pts);
            if (c.Count >= 2 && GasP.Dist(c[0], c[c.Count - 1]) + c.Count > 2 && TotalLen(c) > 5) { pcs.Add(c); src.Add(s); }
        }

        private static double TotalLen(List<GasP> p) { double s = 0; for (int i = 0; i + 1 < p.Count; i++) s += GasP.Dist(p[i], p[i + 1]); return s; }

        private static int CmpSize(GasRun a, GasRun b)
        {
            if (!a.HasLabel || !b.HasLabel) return 0;
            int c = a.B.CompareTo(b.B);
            return c != 0 ? c : a.A.CompareTo(b.A);
        }

        public static void AssignRoles(GasNetwork net)
        {
            // Gốc mạng (về dàn nóng): đầu tự do của tuyến có size lớn nhất
            GasRun root = null;
            foreach (GasRun r in net.Runs)
            {
                if (r.StartJunction >= 0 && r.EndJunction >= 0) continue;
                if (root == null || CmpSize(r, root) > 0 || (CmpSize(r, root) == 0 && !root.HasLabel && r.LengthMm > root.LengthMm)) root = r;
            }
            Dictionary<int, int> dist = new Dictionary<int, int>(); // junction id -> số tuyến tới gốc
            if (root != null)
            {
                Queue<int> q = new Queue<int>();
                int first = root.StartJunction >= 0 ? root.StartJunction : root.EndJunction;
                if (first >= 0) { dist[first] = 1; q.Enqueue(first); }
                while (q.Count > 0)
                {
                    int jid = q.Dequeue();
                    foreach (GasLeg l in net.Junctions[jid].Legs)
                    {
                        GasRun r = net.Runs[l.RunId];
                        int other = l.AtStart ? r.EndJunction : r.StartJunction;
                        if (other >= 0 && !dist.ContainsKey(other)) { dist[other] = dist[jid] + 1; q.Enqueue(other); }
                    }
                }
            }
            Func<GasLeg, int> legDist = l =>
            {
                GasRun r = net.Runs[l.RunId];
                if (root != null && r.Id == root.Id) return 0;
                int other = l.AtStart ? r.EndJunction : r.StartJunction;
                int v; return other >= 0 && dist.TryGetValue(other, out v) ? v : int.MaxValue;
            };

            foreach (GasJunction j in net.Junctions)
            {
                foreach (GasLeg l in j.Legs) l.Role = GasLegRole.Unknown;
                if (j.Legs.Count != 3) { j.Note = j.Legs.Count + " nhánh gặp nhau (không đặt refnet)"; net.Warnings.Add("Chỗ chia #" + (j.Id + 1) + ": " + j.Note); continue; }
                int bi = 0, bj = 1; double bd = 2;
                for (int x = 0; x < 3; x++) for (int y = x + 1; y < 3; y++) { double dd = GasP.Dot(j.Legs[x].Dir, j.Legs[y].Dir); if (dd < bd) { bd = dd; bi = x; bj = y; } }
                GasLeg li = j.Legs[bi], lj = j.Legs[bj], lk = j.Legs[3 - bi - bj];
                lk.Role = GasLegRole.Branch;
                j.BranchParallel = Math.Abs(GasP.Dot(lk.Dir, li.Dir)) > 0.85;
                GasLeg inlet;
                if (j.BranchParallel)
                {
                    // Refnet vẽ hở: đầu vào ngược hướng 2 đầu ra; trong 2 đầu ra, nhánh THẲNG là nét đồng trục với ống vào,
                    // nhánh RẼ là nét lệch ngang (2 đầu ra song song nên không phân biệt được bằng hướng)
                    inlet = GasP.Dot(li.Dir, lk.Dir) > 0 ? lj : li;
                    GasLeg o1 = inlet == li ? lj : li, o2 = lk;
                    double l1 = Math.Abs(GasP.Cross(inlet.Dir, o1.P - inlet.P)), l2 = Math.Abs(GasP.Cross(inlet.Dir, o2.P - inlet.P));
                    bool swap = Math.Abs(l1 - l2) > 10 ? l2 < l1 : GasP.Dist(o2.P, inlet.P) < GasP.Dist(o1.P, inlet.P);
                    if (swap) { o1.Role = GasLegRole.Branch; o2.Role = GasLegRole.Unknown; lk = o1; if (inlet == li) lj = o2; else li = o2; }
                    j.Note = "theo hình refnet";
                }
                else
                {
                    int c = CmpSize(net.Runs[li.RunId], net.Runs[lj.RunId]);
                    if (c != 0) { inlet = c > 0 ? li : lj; j.Note = "ống lớn là đầu vào"; }
                    else
                    {
                        int di = legDist(li), dj = legDist(lj);
                        inlet = di <= dj ? li : lj;
                        j.Note = di == dj ? "chưa rõ hướng" : "theo hướng về dàn nóng";
                        if (di == dj) net.Warnings.Add("Chỗ chia #" + (j.Id + 1) + ": chưa rõ đầu vào, tạm lấy 1 phía");
                    }
                }
                inlet.Role = GasLegRole.Inlet;
                (inlet == li ? lj : li).Role = GasLegRole.Straight;
            }
        }

        /// <summary>Giữ lại cụm ống nối liền với tuyến gần điểm pick nhất.</summary>
        public static GasNetwork KeepConnected(GasNetwork net, GasP pick)
        {
            GasRun seed = null; double bd = double.MaxValue;
            foreach (GasRun r in net.Runs) { double dd = DistToRun(pick, r.Pts); if (dd < bd) { bd = dd; seed = r; } }
            if (seed == null) return net;
            HashSet<int> keepRuns = new HashSet<int>(); HashSet<int> keepJ = new HashSet<int>();
            Stack<int> st = new Stack<int>(); st.Push(seed.Id);
            while (st.Count > 0)
            {
                int rid = st.Pop(); if (!keepRuns.Add(rid)) continue;
                GasRun r = net.Runs[rid];
                foreach (int jid in new int[] { r.StartJunction, r.EndJunction })
                {
                    if (jid < 0) continue; keepJ.Add(jid);
                    foreach (GasLeg l in net.Junctions[jid].Legs) if (!keepRuns.Contains(l.RunId)) st.Push(l.RunId);
                }
            }
            GasNetwork n = new GasNetwork();
            n.Layer = net.Layer; n.SizeTexts = net.SizeTexts; n.Blocks = net.Blocks; n.ArrowTextCount = net.ArrowTextCount; n.PlainTextCount = net.PlainTextCount;
            Dictionary<int, int> rmap = new Dictionary<int, int>(), jmap = new Dictionary<int, int>();
            foreach (GasRun r in net.Runs) if (keepRuns.Contains(r.Id)) { rmap[r.Id] = n.Runs.Count; n.Runs.Add(r); }
            foreach (GasJunction j in net.Junctions) if (keepJ.Contains(j.Id)) { jmap[j.Id] = n.Junctions.Count; n.Junctions.Add(j); }
            foreach (GasRun r in n.Runs)
            {
                r.Id = rmap[r.Id];
                r.StartJunction = r.StartJunction >= 0 ? jmap[r.StartJunction] : -1;
                r.EndJunction = r.EndJunction >= 0 ? jmap[r.EndJunction] : -1;
            }
            foreach (GasJunction j in n.Junctions) { j.Id = jmap[j.Id]; foreach (GasLeg l in j.Legs) l.RunId = rmap[l.RunId]; }
            foreach (string w in net.Warnings) n.Warnings.Add(w);
            return n;
        }

        public static string Describe(GasNetwork net)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("LAYER|" + net.Layer + "|tuyen=" + net.Runs.Count + "|chia=" + net.Junctions.Count + "|ghichu mui ten=" + net.ArrowTextCount + "|text=" + net.PlainTextCount);
            foreach (GasRun r in net.Runs)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "RUN|{0}|{1}|{2}|{3:0}mm|cut={4}|J={5},{6}|{7}",
                    r.Id + 1, r.HasLabel ? r.Key : "-", r.Source, r.LengthMm, r.ElbowAngles.Count, r.StartJunction + 1, r.EndJunction + 1,
                    string.Join(";", r.Pts.Select(p => p.ToString()).ToArray())));
            foreach (GasJunction j in net.Junctions)
                sb.AppendLine("CHIA|" + (j.Id + 1) + "|" + j.Kind + "|" + (j.FromBlock ? "block " + j.BlockName : "tu dat") + "|" + j.Center + "|" +
                    string.Join(" ", j.Legs.Select(l => (l.Role.ToString()) + ":" + (l.RunId + 1)).ToArray()) + "|" + j.Note);
            foreach (string w in net.Warnings) sb.AppendLine("CANH-BAO|" + w);
            return sb.ToString();
        }
    }
}
