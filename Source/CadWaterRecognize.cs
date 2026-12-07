using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HDTool
{
    public class WNode
    {
        public int Id; public int Sys; public GasP P;
        public List<WPiece> Pcs = new List<WPiece>();
        public bool Con;            // có block côn CAD
        public GasP Other(WPiece p) { return p.N1 == this ? p.N2.P : p.N1.P; }
    }

    public class WPiece
    {
        public int Id; public string Layer = ""; public int Sys;
        public WNode N1, N2;
        public GasP A { get { return N1.P; } }
        public GasP B { get { return N2.P; } }
        public double Len { get { return GasP.Dist(N1.P, N2.P); } }
        public GasP Dir { get { return (N2.P - N1.P).Unit; } }
        public string Size;          // từ ghi chú (mức 1..3)
        public int Lvl = 9;          // 1 mũi tên, 2 chữ trên thân, 3 chữ cạnh đầu, 5 lan thẳng, 6 lan nhánh T
        public string Src = "";
        public string Prop;          // size lan truyền (mức 5, 6)
        public string Manual = "";   // người dùng chọn tay
        public bool Gray;            // nhóm nét không có ghi chú / côn / van -> coi là kiến trúc
        public int Group = -1;
        public string Note = "";     // chữ ghi chú gốc
        public string Eff { get { return !string.IsNullOrEmpty(Manual) ? Manual : !string.IsNullOrEmpty(Size) ? Size : Prop; } }
        public string SrcText
        {
            get
            {
                if (!string.IsNullOrEmpty(Manual)) return "Chọn tay";
                if (!string.IsNullOrEmpty(Size)) return Src;
                if (!string.IsNullOrEmpty(Prop)) return Lvl == 6 ? "Lan sang nhánh T" : "Lan truyền thẳng";
                return "Chưa có size";
            }
        }
        public WNode OtherNode(WNode n) { return N1 == n ? N2 : N1; }
    }

    public class WEnd
    {
        public WNode N; public WPiece P;
        public string Why = "Đầu cụt";
        public bool Tick; public double ElevMm = 600;
        public bool Short;
        public bool UserSet;     // người dùng tự tick / sửa cao độ -> giữ khi quét lại
        public bool Elbow;       // sinh cút ở chân trục đứng (đầu xa của ống đứng)
        public char ElbowDir = 'E';  // E / W / N / S (Đông / Tây / Bắc / Nam)
        public GasP OutDir { get { return (N.P - P.OtherNode(N).P).Unit; } }
        public static char SnapDir(GasP d) { return Math.Abs(d.X) >= Math.Abs(d.Y) ? (d.X >= 0 ? 'E' : 'W') : (d.Y >= 0 ? 'N' : 'S'); }
        public static GasP DirVec(char c) { return c == 'W' ? new GasP(-1, 0) : c == 'N' ? new GasP(0, 1) : c == 'S' ? new GasP(0, -1) : new GasP(1, 0); }
        public static string DirName(char c) { return c == 'W' ? "Tây" : c == 'N' ? "Bắc" : c == 'S' ? "Nam" : "Đông"; }
    }

    public class WValve { public GasP P; public WPiece Piece; public string Name = ""; }
    public class WCross { public GasP P; public WPiece A, B; }
    public class WFixture { public GasP Tip; public string Name = ""; }

    public class WaterLayerInfo
    {
        public string Name = ""; public int Lines; public int SizeHits; public int SysGuess; public bool Suggested;
        public bool Closed;  // chỉ có polyline kín
    }

    public class WaterNetwork
    {
        public List<WNode> Nodes = new List<WNode>();
        public List<WPiece> Pieces = new List<WPiece>();
        public List<WEnd> Ends = new List<WEnd>();
        public List<WValve> Valves = new List<WValve>();
        public List<WCross> Crosses = new List<WCross>();
        public List<WNode> Conflicts = new List<WNode>();
        public List<GasP> Reducers = new List<GasP>();
        public List<double[]> Boxes = new List<double[]>();
        public List<WaterRawText> SizeTexts = new List<WaterRawText>();
        public List<WaterRawLeader> Leaders = new List<WaterRawLeader>();
        public List<WFixture> Fixtures = new List<WFixture>();
        public List<string> Warnings = new List<string>();
        public int UnusedTexts;
        public string Diag = "";
        public IEnumerable<WPiece> Live { get { return Pieces.Where(p => !p.Gray); } }
    }

    public static partial class CadWaterService
    {
        public const double TOL = 6.0;          // 2 đầu nét coi là chung điểm / đầu nét chạm thân nét khác (mm)
        private const double CON_TOL = 40.0;    // tâm block côn cách ống
        private const double VAN_TOL = 40.0;    // tâm block van cách ống
        private const double LEADER_TXT = 400;  // chữ cách đoạn cuối leader
        private const double ARROW_TOL = 250;   // mũi tên cách ống
        private const double BODY_TOL = 400;    // chữ trên thân ống
        private const double END_TOL = 600;     // chữ cạnh đầu ống
        private const double FIX_TOL = 300;     // mũi tên tên thiết bị cách đầu ống
        private const double PAR = 0.17;        // ~10 độ

        public static bool Par(GasP a, GasP b) { return Math.Abs(GasP.Cross(a.Unit, b.Unit)) < PAR; }

        public static double DistSeg(GasP p, GasP a, GasP b)
        {
            GasP d = b - a; double l2 = GasP.Dot(d, d);
            if (l2 < 1e-12) return GasP.Dist(p, a);
            double t = Math.Max(0, Math.Min(1, GasP.Dot(p - a, d) / l2));
            return GasP.Dist(p, a + d * t);
        }

        private static double ProjT(GasP p, GasP a, GasP b)
        {
            GasP d = b - a; double l2 = GasP.Dot(d, d);
            return l2 < 1e-12 ? 0 : GasP.Dot(p - a, d) / l2;
        }

        private static bool SegX(GasP a, GasP b, GasP c, GasP d, out GasP x)
        {
            x = a;
            GasP r = b - a, s = d - c; double den = GasP.Cross(r, s);
            if (Math.Abs(den) < 1e-9) return false;
            double t = GasP.Cross(c - a, s) / den, u = GasP.Cross(c - a, r) / den;
            if (t > 0 && t < 1 && u > 0 && u < 1) { x = a + r * t; return true; }
            return false;
        }

        /// <summary>Các đoạn thẳng nét ống (LINE + từng cạnh polyline hở / ARC).</summary>
        public static List<WaterRawLine> Segments(WaterRawData raw)
        {
            List<WaterRawLine> r = new List<WaterRawLine>();
            foreach (WaterRawLine l in raw.Lines) if (GasP.Dist(l.A, l.B) > 1) r.Add(l);
            foreach (WaterRawPoly p in raw.Polys)
            {
                if (p.Closed) continue;
                for (int i = 0; i + 1 < p.Pts.Count; i++) if (GasP.Dist(p.Pts[i], p.Pts[i + 1]) > 1) r.Add(new WaterRawLine { Layer = p.Layer, A = p.Pts[i], B = p.Pts[i + 1] });
            }
            return r;
        }

        // ---------- Khoảng cách khung chữ -> đoạn ống (ống nằm phía trên đầu chữ bị phạt x1.5) ----------
        private static bool TextBodyScore(WaterRawText t, GasP a, GasP b, out double score)
        {
            score = double.MaxValue;
            if (!Par(b - a, t.V)) return false;
            double h = Math.Max(1, t.H), w = Math.Max(1, t.W);
            double s0 = GasP.Dot(a - t.Ins, t.U);
            double dist = s0 < 0 ? -s0 : s0 > h ? (s0 - h) * 1.5 : 0;
            double ta = GasP.Dot(a - t.Ins, t.V), tb = GasP.Dot(b - t.Ins, t.V);
            if (Math.Max(ta, tb) < -100 || Math.Min(ta, tb) > w + 100) return false;
            double ov = Math.Max(0, Math.Min(w, Math.Max(ta, tb)) - Math.Max(0, Math.Min(ta, tb)));
            score = dist + Math.Max(0, Math.Min(w, GasP.Dist(a, b)) - ov) * 0.5;
            return true;
        }

        private static double TextToLeader(WaterRawText t, GasP a, GasP b)
        {
            GasP c = t.Ins + t.V * (t.W / 2);
            return Math.Min(Math.Min(DistSeg(t.Ins, a, b), DistSeg(c, a, b)), DistSeg(t.Ins + t.V * t.W, a, b));
        }

        private class LeaderHit { public GasP Tip; public WaterRawText Text; }

        /// <summary>Gắn chữ cho mũi tên (LEADER: chữ gần đoạn cuối; MULTILEADER: chữ đi kèm).</summary>
        private static List<LeaderHit> LeaderHits(WaterRawData raw, HashSet<WaterRawText> used)
        {
            List<LeaderHit> r = new List<LeaderHit>();
            foreach (WaterRawText t in raw.Texts)
                if (t.FromMLeader) { used.Add(t); foreach (GasP a in t.Arrows) r.Add(new LeaderHit { Tip = a, Text = t }); }
            foreach (WaterRawLeader ld in raw.Leaders)
            {
                GasP t1 = ld.Pts[ld.Pts.Count - 2], t2 = ld.Pts[ld.Pts.Count - 1];
                WaterRawText best = null; double bd = LEADER_TXT;
                foreach (WaterRawText t in raw.Texts)
                {
                    if (t.FromMLeader) continue;
                    double d = TextToLeader(t, t1, t2);
                    if (d < bd) { bd = d; best = t; }
                }
                if (best == null) continue;
                used.Add(best);
                r.Add(new LeaderHit { Tip = ld.Pts[0], Text = best });
            }
            return r;
        }

        // ============================ PHÂN TÍCH LAYER ============================
        /// <summary>Layer nào là ống nước: layer có nét nhận được chữ size (≥2) được đề xuất. Đoán hệ lạnh/nóng theo tên layer / chú thích.</summary>
        public static List<WaterLayerInfo> AnalyzeLayers(WaterRawData raw)
        {
            List<WaterRawLine> segs = Segments(raw);
            Dictionary<string, WaterLayerInfo> map = new Dictionary<string, WaterLayerInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (WaterRawLine s in segs)
            {
                WaterLayerInfo li;
                if (!map.TryGetValue(s.Layer, out li)) { li = new WaterLayerInfo { Name = s.Layer }; map[s.Layer] = li; }
                li.Lines++;
            }
            HashSet<WaterRawText> used = new HashSet<WaterRawText>();
            foreach (LeaderHit h in LeaderHits(raw, used))
            {
                if (ParseSize(h.Text.Line) == null && ParseSize(h.Text.Content) == null) continue;
                WaterRawLine best = null; double bd = ARROW_TOL;
                foreach (WaterRawLine s in segs) { double d = DistSeg(h.Tip, s.A, s.B); if (d < bd) { bd = d; best = s; } }
                if (best != null) map[best.Layer].SizeHits++;
            }
            foreach (WaterRawText t in raw.Texts)
            {
                if (used.Contains(t) || ParseSize(t.Line) == null) continue;
                WaterRawLine best = null; double bd = BODY_TOL;
                foreach (WaterRawLine s in segs) { double sc; if (TextBodyScore(t, s.A, s.B, out sc) && sc < bd) { bd = sc; best = s; } }
                if (best != null) map[best.Layer].SizeHits++;
            }
            // Chú thích "ống cấp nước nóng / lạnh": nét mẫu song song, nằm ngang hàng đầu chữ (chỉ xét layer có ghi chú size)
            Dictionary<string, int> legend = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (WaterRawText t in raw.Texts)
            {
                if (t.FromMLeader || ParseSize(t.Content) != null) continue;
                int g = GuessSys(t.Content);
                if (g < 0) continue;
                GasP lm = t.Ins + t.U * (t.H / 2), rm = lm + t.V * t.W;
                WaterRawLine best = null; double bd = 1500;
                foreach (WaterRawLine s in segs)
                {
                    if (map[s.Layer].SizeHits == 0 || !Par(s.B - s.A, t.V)) continue;
                    double d = Math.Min(DistSeg(lm, s.A, s.B), DistSeg(rm, s.A, s.B));
                    if (d < bd) { bd = d; best = s; }
                }
                if (best != null && !legend.ContainsKey(best.Layer)) legend[best.Layer] = g;
            }
            foreach (WaterLayerInfo li in map.Values)
            {
                int g = GuessSys(li.Name);
                if (g < 0 && legend.ContainsKey(li.Name)) g = legend[li.Name];
                li.SysGuess = g < 0 ? 0 : g;
                li.Suggested = li.SizeHits >= 2;
            }
            return map.Values.OrderByDescending(x => x.SizeHits).ThenBy(x => x.Name).ToList();
        }

        /// <summary>0 = nước lạnh, 1 = nước nóng, -1 = không rõ.</summary>
        public static int GuessSys(string s)
        {
            string f = Fold(s);
            if (f.Contains("nong") || f.Contains("hot") || System.Text.RegularExpressions.Regex.IsMatch(f, @"(^|[^a-z])(nn|hw|dhw)([^a-z]|$)")) return 1;
            if (f.Contains("lanh") || f.Contains("cold") || System.Text.RegularExpressions.Regex.IsMatch(f, @"(^|[^a-z])(nl|cw|dcw)([^a-z]|$)")) return 0;
            // Mã hoá lỗi dấu: "n?ng" / "l?nh"
            if (System.Text.RegularExpressions.Regex.IsMatch(f, @"n.{1,2}ng\b")) return 1;
            if (System.Text.RegularExpressions.Regex.IsMatch(f, @"l.{1,2}nh\b")) return 0;
            return -1;
        }

        // ============================ NHẬN DIỆN ============================
        /// <summary>
        /// Nhận diện mạng ống cấp nước. layerSys: layer -> mã hệ (0 lạnh, 1 nóng, ...).
        /// box (x0,y0,x1,y1): chỉ lấy nét cắt khung. pick: chỉ giữ nhóm nét liền chứa điểm gần nhất.
        /// </summary>
        public static WaterNetwork Recognize(WaterRawData raw, Dictionary<string, int> layerSys, double[] box, GasP? pick)
        {
            WaterNetwork net = new WaterNetwork();
            List<WaterRawLine> segs = Segments(raw).Where(s => layerSys.ContainsKey(s.Layer)).ToList();
            if (box != null) segs = segs.Where(s => SegHitsBox(s.A, s.B, box)).ToList();

            // Block côn / van (mọi layer)
            List<GasP> cons = new List<GasP>(); List<WaterRawBlock> vans = new List<WaterRawBlock>();
            foreach (WaterRawBlock b in raw.Blocks)
            {
                if (IsReducerBlock(b.Name)) cons.Add(b.Center);
                else if (IsValveBlock(b.Name)) vans.Add(b);
            }

            // ---------- 1. Cắt nét tại điểm chữ T và tại côn ----------
            Func<GasP, int, WNode> node = (p, sys) =>
            {
                foreach (WNode n in net.Nodes) if (n.Sys == sys && GasP.Dist(n.P, p) < TOL) return n;
                WNode nn = new WNode { Id = net.Nodes.Count, P = p, Sys = sys };
                net.Nodes.Add(nn); return nn;
            };
            for (int li = 0; li < segs.Count; li++)
            {
                WaterRawLine r = segs[li]; int sys = layerSys[r.Layer];
                double L = GasP.Dist(r.A, r.B);
                List<KeyValuePair<double, GasP>> cuts = new List<KeyValuePair<double, GasP>>();
                cuts.Add(new KeyValuePair<double, GasP>(0, r.A)); cuts.Add(new KeyValuePair<double, GasP>(1, r.B));
                for (int oi = 0; oi < segs.Count; oi++)
                {
                    if (oi == li || layerSys[segs[oi].Layer] != sys) continue;
                    foreach (GasP q in new[] { segs[oi].A, segs[oi].B })
                    {
                        double t = ProjT(q, r.A, r.B);
                        if (t * L > TOL && (1 - t) * L > TOL && DistSeg(q, r.A, r.B) < TOL) cuts.Add(new KeyValuePair<double, GasP>(t, q));
                    }
                }
                foreach (GasP c in cons)
                {
                    double t = ProjT(c, r.A, r.B);
                    if (t * L > TOL && (1 - t) * L > TOL && DistSeg(c, r.A, r.B) < CON_TOL) cuts.Add(new KeyValuePair<double, GasP>(t, r.A + (r.B - r.A) * t));
                }
                cuts.Sort((x, y) => x.Key.CompareTo(y.Key));
                for (int i = 0; i + 1 < cuts.Count; i++)
                {
                    if ((cuts[i + 1].Key - cuts[i].Key) * L < 1) continue;
                    WNode n1 = node(cuts[i].Value, sys), n2 = node(cuts[i + 1].Value, sys);
                    if (n1 == n2) continue;
                    WPiece pc = new WPiece { Id = net.Pieces.Count, Layer = r.Layer, Sys = sys, N1 = n1, N2 = n2 };
                    net.Pieces.Add(pc); n1.Pcs.Add(pc); n2.Pcs.Add(pc);
                }
            }
            // Côn đặt ngay tại điểm nối 2 nét
            foreach (GasP c in cons)
            {
                WNode best = null; double bd = CON_TOL;
                foreach (WNode n in net.Nodes) { double d = GasP.Dist(n.P, c); if (d < bd) { bd = d; best = n; } }
                if (best != null) best.Con = true;
            }

            // ---------- 2. Nhóm nét nối liền ----------
            int gid = 0;
            foreach (WPiece p in net.Pieces)
            {
                if (p.Group >= 0) continue;
                Stack<WPiece> st = new Stack<WPiece>(); st.Push(p); p.Group = gid;
                while (st.Count > 0)
                {
                    WPiece q = st.Pop();
                    foreach (WNode n in new[] { q.N1, q.N2 }) foreach (WPiece r in n.Pcs) if (r.Group < 0) { r.Group = gid; st.Push(r); }
                }
                gid++;
            }
            if (pick.HasValue && net.Pieces.Count > 0)
            {
                WPiece bp = net.Pieces.OrderBy(p => DistSeg(pick.Value, p.A, p.B)).First();
                int g = bp.Group;
                net.Pieces = net.Pieces.Where(p => p.Group == g).ToList();
                foreach (WNode n in net.Nodes) n.Pcs = n.Pcs.Where(p => p.Group == g).ToList();
                net.Nodes = net.Nodes.Where(n => n.Pcs.Count > 0).ToList();
                for (int i = 0; i < net.Pieces.Count; i++) net.Pieces[i].Id = i;
                for (int i = 0; i < net.Nodes.Count; i++) net.Nodes[i].Id = i;
            }

            // ---------- 3. Mũi tên ghi chú (ưu tiên 1) ----------
            HashSet<WaterRawText> used = new HashSet<WaterRawText>();
            foreach (LeaderHit h in LeaderHits(raw, used))
            {
                string txt = h.Text.Content;
                string s = ParseSize(h.Text.Line) ?? ParseSize(txt);
                if (txt.Contains(";")) net.Fixtures.Add(new WFixture { Tip = h.Tip, Name = txt.Split(';')[0].Trim() });
                if (s == null) continue;
                net.SizeTexts.Add(h.Text);
                WPiece best = null; double bd = ARROW_TOL;
                foreach (WPiece pc in net.Pieces) { double d = DistSeg(h.Tip, pc.A, pc.B); if (d < bd) { bd = d; best = pc; } }
                if (best != null) SetSize(best, s, Fold(txt).StartsWith("van") ? "Mũi tên ghi chú van" : "Mũi tên ghi chú", 1, txt);
            }
            foreach (WaterRawLeader ld in raw.Leaders) net.Leaders.Add(ld);

            // ---------- 4. Chữ trên thân ống (2) / cạnh đầu ống (3) ----------
            foreach (WaterRawText t in raw.Texts)
            {
                if (used.Contains(t)) continue;
                string s = ParseSize(t.Line);
                if (s == null) continue;
                WPiece best = null; double bd = BODY_TOL;
                foreach (WPiece pc in net.Pieces) { double sc; if (TextBodyScore(t, pc.A, pc.B, out sc) && sc < bd) { bd = sc; best = pc; } }
                if (best != null) { SetSize(best, s, "Chữ trên thân ống", 2, t.Content); net.SizeTexts.Add(t); continue; }
                GasP c = t.Center; bd = END_TOL;
                foreach (WPiece pc in net.Pieces) { double d = Math.Min(GasP.Dist(c, pc.A), GasP.Dist(c, pc.B)); if (d < bd) { bd = d; best = pc; } }
                if (best != null) { SetSize(best, s, "Chữ cạnh đầu ống", 3, t.Content); net.SizeTexts.Add(t); }
                else net.UnusedTexts++;
            }

            // ---------- 5. Van trên ống ----------
            foreach (WaterRawBlock v in vans)
            {
                WPiece best = null; double bd = VAN_TOL;
                foreach (WPiece pc in net.Pieces) { double d = DistSeg(v.Center, pc.A, pc.B); if (d < bd) { bd = d; best = pc; } }
                if (best == null) continue;
                double t = Math.Max(0, Math.Min(1, ProjT(v.Center, best.A, best.B)));
                net.Valves.Add(new WValve { P = best.A + (best.B - best.A) * t, Piece = best, Name = v.Name });
            }
            foreach (GasP c in cons) if (net.Pieces.Any(p => DistSeg(c, p.A, p.B) < CON_TOL)) net.Reducers.Add(c);

            // ---------- 6. Nhóm không ghi chú / côn / van / mũi tên thiết bị -> xám (kiến trúc) ----------
            HashSet<int> live = new HashSet<int>();
            foreach (WPiece p in net.Pieces) if (p.Size != null) live.Add(p.Group);
            foreach (WNode n in net.Nodes) if (n.Con) foreach (WPiece p in n.Pcs) live.Add(p.Group);
            foreach (WValve v in net.Valves) live.Add(v.Piece.Group);
            foreach (WFixture f in net.Fixtures) foreach (WNode n in net.Nodes) if (n.Pcs.Count == 1 && GasP.Dist(n.P, f.Tip) < FIX_TOL) live.Add(n.Pcs[0].Group);
            foreach (WPiece p in net.Pieces) p.Gray = !live.Contains(p.Group);

            // ---------- 7. Khung thiết bị (polyline kín trên layer ống) ----------
            foreach (WaterRawPoly p in raw.Polys)
            {
                if (!p.Closed || !layerSys.ContainsKey(p.Layer)) continue;
                double x0 = p.Pts.Min(q => q.X), x1 = p.Pts.Max(q => q.X), y0 = p.Pts.Min(q => q.Y), y1 = p.Pts.Max(q => q.Y);
                double w = x1 - x0, h = y1 - y0;
                if (w >= 200 && h >= 200 && w <= 2500 && h <= 2500) net.Boxes.Add(new[] { x0, y0, x1, y1 });
            }

            Finish(net);
            return net;
        }

        private static void SetSize(WPiece pc, string s, string src, int lvl, string note)
        {
            if (pc.Lvl <= lvl) return;
            pc.Size = s; pc.Src = src; pc.Lvl = lvl; pc.Note = note;
        }

        private static bool SegHitsBox(GasP a, GasP b, double[] bx)
        {
            Func<GasP, bool> inside = p => p.X >= bx[0] && p.X <= bx[2] && p.Y >= bx[1] && p.Y <= bx[3];
            if (inside(a) || inside(b)) return true;
            GasP[] c = { new GasP(bx[0], bx[1]), new GasP(bx[2], bx[1]), new GasP(bx[2], bx[3]), new GasP(bx[0], bx[3]) };
            GasP x;
            for (int i = 0; i < 4; i++) if (SegX(a, b, c[i], c[(i + 1) % 4], out x)) return true;
            return false;
        }

        /// <summary>Đi thẳng qua nút: nút 2 nhánh (thẳng hoặc cút) hoặc 2 đoạn thẳng hàng tại chữ T.</summary>
        private static bool StraightThrough(WNode n, WPiece p, WPiece q)
        {
            if (n.Pcs.Count == 2) return true;
            return Par(p.Dir, q.Dir);
        }

        private static WPiece Cand(WPiece p, bool branch)
        {
            WPiece best = null;
            foreach (WNode n in new[] { p.N1, p.N2 })
            {
                if (n.Con) continue;
                foreach (WPiece q in n.Pcs)
                {
                    if (q == p || q.Gray || string.IsNullOrEmpty(q.Eff)) continue;
                    if (!branch && !StraightThrough(n, p, q)) continue;
                    if (best == null || SizeNum(q.Eff) > SizeNum(best.Eff)) best = q;
                }
            }
            return best;
        }

        /// <summary>Lan truyền: B1 đi thẳng / qua cút tới hết; B2 sang nhánh T - mỗi lần 1 đoạn có ứng viên size lớn nhất, rồi lại B1. Dừng ở côn.</summary>
        public static void Propagate(WaterNetwork net)
        {
            foreach (WPiece p in net.Pieces) { p.Prop = null; if (p.Lvl >= 5) p.Lvl = 9; }
            while (true)
            {
                bool any = true;
                while (any)
                {
                    any = false;
                    foreach (WPiece p in net.Pieces)
                    {
                        if (p.Gray || !string.IsNullOrEmpty(p.Eff)) continue;
                        WPiece q = Cand(p, false);
                        if (q != null) { p.Prop = q.Eff; p.Lvl = 5; any = true; }
                    }
                }
                WPiece bp = null, bq = null;
                foreach (WPiece p in net.Pieces)
                {
                    if (p.Gray || !string.IsNullOrEmpty(p.Eff)) continue;
                    WPiece q = Cand(p, true);
                    if (q != null && (bq == null || SizeNum(q.Eff) > SizeNum(bq.Eff))) { bp = p; bq = q; }
                }
                if (bp == null) break;
                bp.Prop = bq.Eff; bp.Lvl = 6;
            }
        }

        /// <summary>Lan truyền + đổi size không côn + đầu tự do + giao vượt (gọi lại sau khi người dùng sửa size / bật nhóm xám).</summary>
        public static void Finish(WaterNetwork net)
        {
            Propagate(net);

            net.Conflicts.Clear();
            foreach (WNode n in net.Nodes)
            {
                if (n.Con || n.Pcs.Count != 2) continue;
                WPiece p = n.Pcs[0], q = n.Pcs[1];
                if (p.Gray || q.Gray) continue;
                if (!string.IsNullOrEmpty(p.Eff) && !string.IsNullOrEmpty(q.Eff) && p.Eff != q.Eff && Par(p.Dir, q.Dir)) net.Conflicts.Add(n);
            }

            // Đầu tự do (giữ lựa chọn cũ của người dùng nếu có)
            Dictionary<WNode, WEnd> old = net.Ends.ToDictionary(e => e.N, e => e);
            net.Ends.Clear();
            foreach (WNode n in net.Nodes)
            {
                if (n.Pcs.Count != 1 || n.Con) continue;
                WPiece p = n.Pcs[0];
                if (p.Gray) continue;
                WEnd e = new WEnd { N = n, P = p };
                foreach (WFixture f in net.Fixtures)
                    if (GasP.Dist(f.Tip, n.P) < FIX_TOL) e.Why = "Leader: " + f.Name;   // V142: chỉ ghi chú, KHÔNG tự tick trục đứng
                e.ElbowDir = WEnd.SnapDir(e.OutDir);
                WNode o = p.OtherNode(n);
                e.Short = p.Len < 150 && !o.Con && o.Pcs.Count == 2 && !Par(o.Pcs[0].Dir, o.Pcs[1].Dir);
                WEnd prev;
                if (old.TryGetValue(n, out prev) && prev.UserSet) { e.Tick = prev.Tick; e.ElevMm = prev.ElevMm; e.Elbow = prev.Elbow; e.ElbowDir = prev.ElbowDir; e.UserSet = true; }
                net.Ends.Add(e);
            }
            int mx = net.Ends.Count == 0 ? 0 : net.Ends.Max(e => SizeNum(e.P.Eff));
            foreach (WEnd e in net.Ends) if (!e.Tick && e.Why == "Đầu cụt" && mx > 0 && SizeNum(e.P.Eff) == mx) e.Why = "Đầu cấp vào? (size lớn nhất)";
            net.Ends = net.Ends.OrderByDescending(e => e.N.P.Y).ThenBy(e => e.N.P.X).ToList();

            // Giao vượt (không nối)
            net.Crosses.Clear();
            List<WPiece> lv = net.Live.ToList();
            for (int i = 0; i < lv.Count; i++)
                for (int j = i + 1; j < lv.Count; j++)
                {
                    GasP x;
                    if (!SegX(lv[i].A, lv[i].B, lv[j].A, lv[j].B, out x)) continue;
                    if (GasP.Dist(x, lv[i].A) > TOL && GasP.Dist(x, lv[i].B) > TOL && GasP.Dist(x, lv[j].A) > TOL && GasP.Dist(x, lv[j].B) > TOL)
                        net.Crosses.Add(new WCross { P = x, A = lv[i], B = lv[j] });
                }

            // Chẩn đoán
            List<WPiece> live = net.Live.ToList();
            int el = 0, tee = 0, cr = 0, con = 0;
            foreach (WNode n in net.Nodes)
            {
                if (n.Pcs.Count == 0 || n.Pcs.Any(p => p.Gray)) continue;
                int k = n.Pcs.Count;
                if (n.Con && k == 2) { con++; continue; }
                if (k == 2 && !Par(n.Pcs[0].Dir, n.Pcs[1].Dir)) el++;
                if (k == 3) tee++;
                if (k == 4) cr++;
            }
            net.Diag = string.Format(CultureInfo.InvariantCulture, "doan={0}|xam={1}|cut={2}|te={3}|cheo={4}|con={5}|van={6}|giao={7}|dau={8}|tick={9}|thieu={10}|doisize={11}|nhanhT={12}",
                live.Count, net.Pieces.Count - live.Count, el, tee, cr, con, net.Valves.Count(v => !v.Piece.Gray), net.Crosses.Count, net.Ends.Count, net.Ends.Count(e => e.Tick),
                live.Count(p => string.IsNullOrEmpty(p.Eff)), net.Conflicts.Count, live.Count(p => string.IsNullOrEmpty(p.Manual) && string.IsNullOrEmpty(p.Size) && p.Lvl == 6));
        }

        public static int CountElbows(WaterNetwork net) { return net.Nodes.Count(n => !n.Con && n.Pcs.Count == 2 && !n.Pcs.Any(p => p.Gray) && !Par(n.Pcs[0].Dir, n.Pcs[1].Dir)); }
        public static int CountTees(WaterNetwork net) { return net.Nodes.Count(n => n.Pcs.Count == 3 && !n.Pcs.Any(p => p.Gray)); }
        public static int CountCrossFit(WaterNetwork net) { return net.Nodes.Count(n => n.Pcs.Count == 4 && !n.Pcs.Any(p => p.Gray)); }
        public static int CountReducers(WaterNetwork net) { return net.Nodes.Count(n => n.Con && n.Pcs.Count == 2 && !n.Pcs.Any(p => p.Gray)); }

        /// <summary>Bật / tắt cả nhóm nét liền (xám = không dựng).</summary>
        public static void SetGroupGray(WaterNetwork net, int group, bool gray)
        {
            foreach (WPiece p in net.Pieces) if (p.Group == group) p.Gray = gray;
            Finish(net);
        }

        public static string Describe(WaterNetwork net)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("DIAG|" + net.Diag);
            foreach (WPiece p in net.Pieces)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "PC|{0}|{1}|{2}->{3}|L={4:0}|{5}|{6}|{7}{8}", p.Id + 1, p.Sys, p.A, p.B, p.Len, p.Eff ?? "-", p.SrcText, p.Note, p.Gray ? "|XAM" : ""));
            foreach (WNode n in net.Conflicts) sb.AppendLine("DOISIZE|" + n.P + "|" + n.Pcs[0].Eff + "/" + n.Pcs[1].Eff);
            foreach (WEnd e in net.Ends) sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "DAU|{0}|{1}|{2}|tick={3}|{4:0}|{5}|cut={6}{7}", e.N.P, e.P.Eff, e.Why, e.Tick, e.ElevMm, e.Short ? "NGAN" : "", e.Elbow, e.ElbowDir));
            foreach (WValve v in net.Valves) sb.AppendLine("VAN|" + v.P + "|" + v.Piece.Eff + "|" + v.Name);
            foreach (GasP c in net.Reducers) sb.AppendLine("CON|" + c);
            foreach (WCross c in net.Crosses) sb.AppendLine("GIAO|" + c.P);
            return sb.ToString();
        }
    }
}
