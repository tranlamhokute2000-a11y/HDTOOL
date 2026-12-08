using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HDTool
{
    /// <summary>Một cụm ống thoát nước nối liền (cùng nhóm nét): điểm cao nhất + cao độ đáy, điểm cuối (đầu xả).</summary>
    public class DrainCluster
    {
        public int Group; public int Sys;
        public List<WPiece> Pcs = new List<WPiece>();
        public WNode High; public double HighMm = double.NaN;   // cao độ ĐÁY ống tại điểm cao nhất, so với tầng
        public WNode Out;                                        // điểm cuối: ống ngang dừng tại đây (hoặc nối vào trục đứng)
        public int StackSet = -1;                                // trục đứng: -1 tự dò vòng tròn CAD, 0 tắt, 1 bật (chỉ định tay)
        public GasP? StackP;                                      // vị trí trục chỉ định tay (null = tự dò / đúng điểm cuối)
        public GasP? Stack;                                       // kết quả: vị trí trục đứng (null = không có trục)
        public bool Ready { get { return High != null && Out != null && !double.IsNaN(HighMm); } }
    }

    /// <summary>Điểm giao cần hỏi: 2 nét cùng hệ cắt chéo nhau (Cross) hoặc nút nhánh vuông góc (chữ T / chữ thập). Ans: 0 chưa trả lời, 1 cùng 1 tuyến (nối), 2 tách rời (không nối).</summary>
    public class DrainJoinAsk
    {
        public GasP P; public bool Cross; public int Ans; public bool Auto; public string Why = "";
        public WPiece A, B;          // Cross: 2 đoạn cắt nhau
        public WNode N;              // nút: điểm giao trên mạng gốc
    }

    /// <summary>Ống thông hơi VP chạm thân ống thoát: nối T, ống đứng từ ống thoát lên cao độ VP.</summary>
    public class DrainVpJoin { public WEnd End; public WPiece Pipe; public GasP P; public double T; }

    /// <summary>Thiết lập 1 đầu ống: loại đầu thoát (ống đứng), đỉnh ống đứng riêng, block CAD gần đó.</summary>
    public class DrainEndCfg
    {
        public int Fix;                          // CadDrainService.FIX_*
        public double TopMm = double.NaN;        // NaN = dùng đỉnh chung (Level + 500)
        public string Block = "";                // tên block thiết bị CAD gần đầu ống ("" = không có)
        public int CleanSet = -1;                // thông tắc: -1 tự động, 0 tắt, 1 bật (chỉ định tay / block CAD)
    }

    /// <summary>Mô hình thoát nước dựng trên WaterNetwork: cụm, hướng chảy, độ dốc, cao độ tim tại nút.</summary>
    public class DrainModel
    {
        public WaterNetwork Net;
        public List<DrainCluster> Clusters = new List<DrainCluster>();
        public Dictionary<WNode, DrainEndCfg> Ends = new Dictionary<WNode, DrainEndCfg>();
        public HashSet<WPiece> Flip = new HashSet<WPiece>();
        public Dictionary<WPiece, double> SlopePct = new Dictionary<WPiece, double>();
        public double Slope = 2.0;        // % độ dốc chung
        public double TopMm = 500;        // đỉnh ống đứng chung (so với tầng)
        public double VpMm = double.NaN;   // cao độ đáy ống thông hơi VP (so với Level ống ngang) - người dùng bắt buộc nhập
        public double FixMm = 0;          // tầng đặt thiết bị so với Level tính cao độ ống (vẽ tầng 2, ống theo Level 1: +3500)
        public double StackBotMm = -3500; // đáy trục đứng = Level dưới (so với tầng)
        public double StackTopMm = 3500;  // đỉnh trục đứng = Level trên (so với tầng)
        public List<KeyValuePair<GasP, double>> StackMarks = new List<KeyValuePair<GasP, double>>();   // ký hiệu trục CAD: tâm, bán kính
        public List<DrainJoinAsk> Asks = new List<DrainJoinAsk>();      // điểm giao cần hỏi (cả điểm đã trả lời)
        public List<DrainVpJoin> VpJoins = new List<DrainVpJoin>();     // VP nối T vào ống thoát (tính trong Solve)
        public Dictionary<WNode, int> VpStackSet = new Dictionary<WNode, int>();   // trục đứng thông hơi tại đầu ống VP: -1 tự dò ký hiệu CAD, 0 tắt, 1 bật
        public List<WEnd> VpStacks = new List<WEnd>();                   // kết quả: đầu ống VP nối T vào trục đứng thông hơi (Level dưới -> Level trên)
        public Dictionary<string, GasP> WarnAt = new Dictionary<string, GasP>();   // cảnh báo -> vị trí (bấm để xem)
        public Dictionary<string, int> WarnPiece = new Dictionary<string, int>();  // cảnh báo -> đoạn ống

        /// <summary>Cao độ tim ống thoát tại điểm nối VP (nội suy theo đoạn), NaN nếu chưa giải.</summary>
        public double DrainZAt(DrainVpJoin j)
        {
            double a, b;
            if (!Zc.TryGetValue(j.Pipe.N1, out a) || !Zc.TryGetValue(j.Pipe.N2, out b)) return double.NaN;
            return a + (b - a) * j.T;
        }

        /// <summary>Ký hiệu trục đứng CAD gần điểm (mép cách ≤ 300mm), null nếu không có.</summary>
        public GasP? StackMarkNear(GasP p, double gap)
        {
            GasP? best = null; double bd = double.MaxValue;
            foreach (KeyValuePair<GasP, double> m in StackMarks)
            {
                double d = GasP.Dist(m.Key, p) - m.Value;
                if (d <= gap && d < bd) { bd = d; best = m.Key; }
            }
            return best;
        }

        /// <summary>Hạ từ tim ống ngang xuống điểm Y trên trục (ngang = đứng = h, Y 45° + chếch 45° + bù 50mm).</summary>
        /// <summary>Tim trục đứng thông hơi: tâm ký hiệu trục CAD gần đầu ống VP (≤ 300mm), không có thì đúng đầu ống.</summary>
        public GasP VpStackAxis(WEnd e) { return StackMarkNear(e.N.P, 300) ?? e.N.P; }

        public double StackDropMm(WPiece p) { double take = 0.78 * OdOf(p) + 2; /* ước lượng (uPVC Tiền Phong đo: Ø60 ~49, Ø90 ~71, Ø110 ~86mm); lúc dựng đo thật */ return (CadDrainService.WyeSpacerMm + 2 * take) / Math.Sqrt(2); }
        public Func<string, double> Od;   // size -> đường kính ngoài mm

        // ---- kết quả giải ----
        public Dictionary<WPiece, int> Dir = new Dictionary<WPiece, int>();     // +1 chảy N1->N2, -1 chảy N2->N1, 0 chưa rõ
        public Dictionary<WNode, double> Zc = new Dictionary<WNode, double>();  // cao độ TIM ống tại nút (mm so với tầng)

        public DrainCluster ClusterOf(WPiece p) { return Clusters.FirstOrDefault(c => c.Group == p.Group); }
        public DrainCluster ClusterOf(WNode n) { return n.Pcs.Count == 0 ? null : ClusterOf(n.Pcs[0]); }
        public double SlopeOf(WPiece p) { double s; return SlopePct.TryGetValue(p, out s) ? s : Slope; }
        public DrainEndCfg Cfg(WNode n) { DrainEndCfg c; if (!Ends.TryGetValue(n, out c)) { c = new DrainEndCfg(); Ends[n] = c; } return c; }
        public double OdOf(WPiece p) { double d = Od != null ? Od(p.Eff) : 0; return d > 1 ? d : CadDrainService.OdDefault(p.Eff); }

        /// <summary>Đáy ống tại đầu N1 / N2 của đoạn (mm so với tầng), NaN nếu chưa giải.</summary>
        public double Bottom(WPiece p, WNode n) { double z; return Zc.TryGetValue(n, out z) ? z - OdOf(p) / 2 : double.NaN; }

        /// <summary>Đầu thượng lưu của đoạn theo hướng chảy (null nếu chưa rõ).</summary>
        public WNode Upstream(WPiece p) { int d; Dir.TryGetValue(p, out d); return d > 0 ? p.N1 : d < 0 ? p.N2 : null; }

        /// <summary>Đầu ống có dựng ống đứng: có loại đầu thoát, không phải điểm cuối, không phải VP.</summary>
        public bool HasRiser(WEnd e)
        {
            if (e.P.Gray || e.P.Sys == CadDrainService.VP) return false;
            DrainEndCfg c; if (!Ends.TryGetValue(e.N, out c) || c.Fix == CadDrainService.FIX_NONE) return false;
            DrainCluster cl = ClusterOf(e.P);
            return cl == null || cl.Out != e.N;
        }

        /// <summary>Đầu ống tự sinh thông tắc: đầu tuyến chính thoát xí / thoát sàn của mỗi cụm (tính trong Solve).</summary>
        public HashSet<WNode> AutoClean = new HashSet<WNode>();

        /// <summary>Đầu ống có thông tắc (kéo dài 200mm + chếch 45° + ống 50mm + nắp): chỉ định tay / block CAD, nếu không thì tự động.</summary>
        public bool HasClean(WEnd e)
        {
            if (e.P.Gray || e.P.Sys == CadDrainService.VP) return false;
            DrainCluster cl = ClusterOf(e.P);
            if (cl != null && cl.Out == e.N) return false;
            DrainEndCfg c; Ends.TryGetValue(e.N, out c);
            if (c != null && c.CleanSet >= 0) return c.CleanSet == 1;
            return AutoClean.Contains(e.N);
        }

        /// <summary>Đi ngược dòng từ điểm cuối theo tuyến chứa các đầu loại fix: ưu tiên đi thẳng, rồi nhánh nhiều đầu loại đó nhất -> đầu tuyến.</summary>
        private WNode HeadOf(DrainCluster c, int fix)
        {
            HashSet<WPiece> mine = new HashSet<WPiece>(c.Pcs);
            HashSet<WNode> targets = new HashSet<WNode>(Net.Ends.Where(e => mine.Contains(e.P) && e.N != c.Out && Ends.ContainsKey(e.N) && Ends[e.N].Fix == fix).Select(e => e.N));
            if (targets.Count == 0) return null;
            Dictionary<WPiece, int> memo = new Dictionary<WPiece, int>();
            Func<WPiece, WNode, int> count = null;   // số đầu đích phía thượng lưu của đoạn p (đi vào từ nút n)
            count = (p, n) =>
            {
                int v; if (memo.TryGetValue(p, out v)) return v;
                memo[p] = 0;
                WNode o = p.OtherNode(n);
                int s = targets.Contains(o) ? 1 : 0;
                foreach (WPiece q in o.Pcs) if (q != p && mine.Contains(q) && Upstream(q) == q.OtherNode(o)) s += count(q, o);
                memo[p] = s; return s;
            };
            WNode cur = c.Out; WPiece down = null;
            for (int guard = 0; guard < 10000; guard++)
            {
                List<WPiece> ups = cur.Pcs.Where(q => q != down && mine.Contains(q) && Upstream(q) == q.OtherNode(cur) && count(q, cur) > 0).ToList();
                if (ups.Count == 0) return targets.Contains(cur) ? cur : null;
                WPiece nx = down != null ? ups.FirstOrDefault(q => CadWaterService.Par(q.Dir, down.Dir)) : null;
                if (nx == null) nx = ups.OrderByDescending(q => count(q, cur)).ThenByDescending(q => q.Len).First();
                down = nx; cur = nx.OtherNode(cur);
            }
            return null;
        }

        public double TopRaw(WNode n) { DrainEndCfg c; return Ends.TryGetValue(n, out c) && !double.IsNaN(c.TopMm) ? c.TopMm : TopMm; }   // so với tầng đặt thiết bị
        public double TopOf(WNode n) { return TopRaw(n) + FixMm; }   // so với Level tính cao độ ống

        /// <summary>Dựng lại danh sách cụm theo nhóm nét đang dựng, giữ điểm cao nhất / điểm cuối đã chỉ.</summary>
        public void Refresh()
        {
            Dictionary<int, DrainCluster> old = Clusters.ToDictionary(c => c.Group, c => c);
            Clusters = new List<DrainCluster>();
            foreach (IGrouping<int, WPiece> g in Net.Live.Where(p => p.Sys != CadDrainService.VP).GroupBy(p => p.Group).OrderBy(g => g.Min(p => p.Id)))
            {
                DrainCluster c; if (!old.TryGetValue(g.Key, out c)) c = new DrainCluster { Group = g.Key };
                c.Pcs = g.ToList();
                c.Sys = g.GroupBy(p => p.Sys).OrderByDescending(x => x.Count()).First().Key;
                HashSet<WNode> nodes = new HashSet<WNode>(c.Pcs.SelectMany(p => new[] { p.N1, p.N2 }));
                if (c.High != null && !nodes.Contains(c.High)) c.High = null;
                if (c.Out != null && !nodes.Contains(c.Out)) c.Out = null;
                Clusters.Add(c);
            }
            Solve();
        }

        /// <summary>Hướng chảy: cây BFS từ điểm cuối (mọi đoạn chảy về điểm cuối), đảo các đoạn người dùng đánh dấu.
        /// Cao độ: tim tại điểm cao nhất = đáy + OD/2, đi xuôi dòng trừ dốc·L, ngược dòng cộng dốc·L. VP: phẳng.</summary>
        public void Solve()
        {
            Dir.Clear(); Zc.Clear();
            foreach (DrainCluster c in Clusters)
            {
                HashSet<WPiece> mine = new HashSet<WPiece>(c.Pcs);
                if (c.Out == null) continue;
                HashSet<WNode> seen = new HashSet<WNode> { c.Out };
                Queue<WNode> q = new Queue<WNode>(); q.Enqueue(c.Out);
                while (q.Count > 0)
                {
                    WNode n = q.Dequeue();
                    foreach (WPiece p in n.Pcs)
                    {
                        if (!mine.Contains(p) || Dir.ContainsKey(p)) continue;
                        WNode o = p.OtherNode(n);
                        int d = p.N2 == n ? 1 : -1;               // chảy từ o về n
                        if (Flip.Contains(p)) d = -d;
                        Dir[p] = d;
                        if (seen.Add(o)) q.Enqueue(o);
                    }
                }
                if (c.High == null || double.IsNaN(c.HighMm) || c.High.Pcs.Count == 0) continue;
                WPiece h0 = c.High.Pcs.FirstOrDefault(p => mine.Contains(p));
                if (h0 == null) continue;
                Zc[c.High] = c.HighMm + OdOf(h0) / 2;
                Stack<WNode> st = new Stack<WNode>(); st.Push(c.High);
                while (st.Count > 0)
                {
                    WNode n = st.Pop();
                    foreach (WPiece p in n.Pcs)
                    {
                        if (!mine.Contains(p)) continue;
                        WNode o = p.OtherNode(n);
                        if (Zc.ContainsKey(o)) continue;
                        int d; Dir.TryGetValue(p, out d);
                        bool down = (d == 1 && p.N1 == n) || (d == -1 && p.N2 == n);
                        Zc[o] = Zc[n] + (down ? -1 : 1) * SlopeOf(p) / 100.0 * p.Len;
                        st.Push(o);
                    }
                }
            }
            if (!double.IsNaN(VpMm))
            foreach (WPiece p in Net.Live.Where(x => x.Sys == CadDrainService.VP))
                foreach (WNode n in new[] { p.N1, p.N2 })
                    if (!Zc.ContainsKey(n)) Zc[n] = VpMm + OdOf(p) / 2;   // VP theo Level ống ngang như ống thoát
            // Trục đứng tại điểm cuối: tự dò vòng tròn / block trục CAD, hoặc chỉ định tay
            foreach (DrainCluster c in Clusters)
            {
                c.Stack = null;
                if (c.Out == null || c.StackSet == 0) continue;
                if (c.StackSet == 1) c.Stack = c.StackP ?? StackMarkNear(c.Out.P, 300) ?? c.Out.P;
                else c.Stack = StackMarkNear(c.Out.P, 300);
            }
            // VP chạm thân ống thoát (≤ 60mm): nối T
            VpJoins.Clear();
            foreach (WEnd e in Net.Ends)
            {
                if (e.P.Sys != CadDrainService.VP) continue;
                WPiece best = null; double bd = 60;
                foreach (WPiece p in Net.Live) { if (p.Sys == CadDrainService.VP) continue; double d = CadWaterService.DistSeg(e.N.P, p.A, p.B); if (d < bd) { bd = d; best = p; } }
                if (best == null) continue;
                GasP ab = best.B - best.A; double l2 = GasP.Dot(ab, ab);
                double tt = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, GasP.Dot(e.N.P - best.A, ab) / l2));
                VpJoins.Add(new DrainVpJoin { End = e, Pipe = best, T = tt, P = best.A + ab * tt });
            }
            // Trục đứng thông hơi: đầu ống VP không chạm ống thoát, có ký hiệu trục CAD (hoặc chỉ định tay)
            VpStacks.Clear();
            foreach (WEnd e in Net.Ends)
            {
                if (e.P.Sys != CadDrainService.VP || e.P.Gray || VpJoins.Any(j => j.End.N == e.N)) continue;
                int s; if (!VpStackSet.TryGetValue(e.N, out s)) s = -1;
                if (s == 1 || (s == -1 && StackMarkNear(e.N.P, 300) != null)) VpStacks.Add(e);
            }
            // Thông tắc tự động: đầu tuyến chính thoát xí / thoát sàn
            AutoClean.Clear();
            foreach (DrainCluster c in Clusters)
            {
                if (c.Out == null) continue;
                foreach (int fx in new[] { CadDrainService.FIX_XI, CadDrainService.FIX_SAN })
                {
                    WNode h = HeadOf(c, fx);
                    if (h != null) AutoClean.Add(h);
                }
            }
        }

        /// <summary>Cảnh báo: {mức 0 lỗi / 1 kiểm tra / 2 thông tin, nội dung}.</summary>
        public List<KeyValuePair<int, string>> Warnings()
        {
            List<KeyValuePair<int, string>> w = new List<KeyValuePair<int, string>>();
            WarnAt.Clear(); WarnPiece.Clear();
            Action<int, string> add = (lv, s) => w.Add(new KeyValuePair<int, string>(lv, s));
            Action<int, string, GasP> addAt = (lv, s, p) => { add(lv, s); WarnAt[s] = p; };
            Action<int, string, WPiece> addPc = (lv, s, p) => { add(lv, s); WarnPiece[s] = p.Id; WarnAt[s] = p.A + (p.B - p.A) * 0.5; };
            // Điểm giao chưa xác nhận: thoát nước không nối bằng T vuông góc -> hỏi người dùng
            foreach (DrainJoinAsk a in Asks.Where(x => x.Ans == 0))
                addAt(0, "Điểm giao " + (a.Cross ? "cắt chéo" : "nhánh vuông góc") + " tại " + a.P.X.ToString("0") + "; " + a.P.Y.ToString("0") + ": 2 tuyến tách rời hay cùng 1 tuyến? Bấm dòng này để xem và chọn.", a.P);
            for (int i = 0; i < Clusters.Count; i++)
            {
                DrainCluster c = Clusters[i]; string nm = "Cụm " + (i + 1) + " (" + CadDrainService.SysCode[c.Sys] + ")";
                if (c.High == null || double.IsNaN(c.HighMm)) addPc(0, nm + ": chưa chỉ điểm cao nhất (chế độ [Điểm cao nhất], bấm đầu ống, nhập cao độ đáy).", c.Pcs[0]);
                if (c.Out == null) addPc(0, nm + ": chưa chỉ điểm cuối / đầu xả (chế độ [Điểm cuối]).", c.Pcs[0]);
                if (!c.Ready) continue;
                double zh = Zc[c.High];
                if (c.Stack != null && Zc.ContainsKey(c.Out))
                {
                    WPiece po = c.Out.Pcs.First(p => c.Pcs.Contains(p));
                    double zj = Zc[c.Out] - StackDropMm(po);
                    if (zj - OdOf(po) < StackBotMm + 100) addAt(0, nm + ": điểm nối Y vào trục đứng (" + zj.ToString("0") + ") thấp hơn đáy trục (Level dưới " + StackBotMm.ToString("0") + ").", c.Out.P);
                    if (StackTopMm < zj + 300) addAt(0, nm + ": đỉnh trục đứng (Level trên " + StackTopMm.ToString("0") + ") thấp hơn điểm nối ống ngang.", c.Out.P);
                    double off = CadWaterService.DistSeg(c.Stack.Value, po.OtherNode(c.Out).P, c.Out.P + (c.Out.P - po.OtherNode(c.Out).P).Unit * 5000);
                    if (off > 300) addAt(1, nm + ": trục đứng lệch " + off.ToString("0") + "mm khỏi phương ống cuối - đoạn cuối sẽ bẻ hướng về trục.", c.Stack.Value);
                }
                WPiece over = c.Pcs.FirstOrDefault(p => new[] { p.N1, p.N2 }.Any(n => n != c.High && Zc.ContainsKey(n) && Zc[n] > zh + 0.5));
                if (over != null) addPc(1, nm + ": đoạn " + (over.Id + 1) + " cao hơn điểm cao nhất - kiểm tra hướng chảy / điểm cao nhất.", over);
                HashSet<WPiece> mine = new HashSet<WPiece>(c.Pcs);
                foreach (WNode n in c.Pcs.SelectMany(p => new[] { p.N1, p.N2 }).Distinct())
                {
                    List<WPiece> l = n.Pcs.Where(mine.Contains).ToList();
                    if (l.Count < 2 || n == c.Out) continue;
                    int outs = l.Count(p => Upstream(p) == n);
                    if (outs == 0) addAt(0, nm + ": nước dồn về nút gần đoạn " + (l[0].Id + 1) + " mà không có đường ra - đảo hướng đoạn sai.", n.P);
                    else if (outs > 1) addAt(1, nm + ": nút gần đoạn " + (l[0].Id + 1) + " chảy ra " + outs + " phía - kiểm tra hướng.", n.P);
                }
            }
            foreach (WPiece p in Net.Live.Where(x => string.IsNullOrEmpty(x.Eff)))
                addPc(0, "Đoạn " + (p.Id + 1) + " chưa có size - chọn ở bảng Đoạn ống.", p);
            List<string> dev = new List<string>();
            foreach (WEnd e in Net.Ends)
            {
                DrainEndCfg c; Ends.TryGetValue(e.N, out c);
                if (c == null || e.P.Sys == CadDrainService.VP) continue;
                if (!string.IsNullOrEmpty(c.Block) && c.Fix == CadDrainService.FIX_DEV && HasRiser(e)) dev.Add((e.P.Id + 1).ToString());
                double zc; Zc.TryGetValue(e.N, out zc);
                if (HasRiser(e) && Zc.ContainsKey(e.N) && TopOf(e.N) < zc + 150)
                    addAt(0, "Đầu ống đoạn " + (e.P.Id + 1) + ": đỉnh ống đứng " + TopOf(e.N).ToString("0") + " (tầng thiết bị +" + TopRaw(e.N).ToString("0") + ") thấp hơn ống ngang (" + (zc - OdOf(e.P) / 2).ToString("0") + ") - sửa cột Đỉnh ống đứng.", e.N.P);
            }
            foreach (DrainVpJoin j in VpJoins)
            {
                double zd = DrainZAt(j), zv; Zc.TryGetValue(j.End.N, out zv);
                if (!double.IsNaN(zd) && Zc.ContainsKey(j.End.N) && zv < zd + OdOf(j.Pipe) / 2 + 150)
                    addAt(0, "Ống thông hơi đoạn " + (j.End.P.Id + 1) + ": cao độ VP (" + (zv - OdOf(j.End.P) / 2).ToString("0") + ") thấp hơn ống thoát (" + (zd - OdOf(j.Pipe) / 2).ToString("0") + ") - tăng Cao độ VP.", j.P);
            }
            WPiece vp0 = Net.Live.FirstOrDefault(x => x.Sys == CadDrainService.VP);
            if (vp0 != null && double.IsNaN(VpMm)) addPc(0, "Chưa nhập cao độ đáy ống thông hơi VP (thẻ Cao độ & độ dốc, ô Đáy ống thông hơi VP, mm so với Level ống ngang).", vp0);
            if (VpJoins.Count > 0) add(2, VpJoins.Count + " ống thông hơi chạm ống thoát: tự nối T, ống đứng từ ống thoát lên cao độ đáy VP đã nhập.");
            if (VpStacks.Count > 0) add(2, VpStacks.Count + " trục đứng thông hơi (Level dưới " + StackBotMm.ToString("0") + " → Level trên +" + StackTopMm.ToString("0") + "): ống VP ngang chếch 45° hướng lên vào Y 45° (ống bù " + CadDrainService.WyeSpacerMm.ToString("0") + "mm). Bật / tắt bằng chế độ [Trục đứng], bấm đầu ống VP.");
            foreach (WEnd e in VpStacks)
            {
                double zv; if (!Zc.TryGetValue(e.N, out zv)) continue;
                double zj = zv + StackDropMm(e.P);
                if (StackTopMm < zj + 300) addAt(0, "Trục thông hơi đoạn " + (e.P.Id + 1) + ": điểm nối Y (" + zj.ToString("0") + ") cao hơn đỉnh trục (Level trên " + StackTopMm.ToString("0") + ").", e.N.P);
                if (zv - OdOf(e.P) < StackBotMm + 100) addAt(0, "Trục thông hơi đoạn " + (e.P.Id + 1) + ": ống VP thấp hơn đáy trục (Level dưới " + StackBotMm.ToString("0") + ").", e.N.P);
            }
            int nst = Clusters.Count(c => c.Stack != null);
            if (nst > 0) add(2, nst + " cụm nối vào trục đứng (Level dưới " + StackBotMm.ToString("0") + " → Level trên +" + StackTopMm.ToString("0") + "): ống ngang vào Y 45° + 1 chếch 45°. Chỉ định / sửa vị trí bằng chế độ [Trục đứng].");
            int tt = Net.Ends.Count(HasClean);
            if (tt > 0) add(2, tt + " điểm thông tắc (đầu tuyến chính thoát xí / thoát sàn, block CAD hoặc chỉ định tay): kéo dài ống 200mm + chếch 45° + ống 50mm + nắp. Bật / tắt bằng chế độ [Điểm thông tắc] hoặc cột Thông tắc.");
            if (dev.Count > 0) add(2, dev.Count + " đầu ống có block thiết bị CAD, loại \"Thiết bị (block)\" = ống đứng nối 2 chếch 45° (đoạn " + string.Join(", ", dev.ToArray()) + "). Đổi loại ở bảng Đầu ống / chế độ Gán đầu thoát nếu cần.");
            int ng = Net.Pieces.Where(p => p.Gray).Select(p => p.Group).Distinct().Count();
            if (ng > 0) add(2, ng + " nhóm nét không có ghi chú size → không dựng (tích cột Dựng ở bảng Đoạn ống để bật lại).");
            if (Net.Crosses.Count > 0) add(2, Net.Crosses.Count + " chỗ ống giao nhau không có điểm nối: dựng đi vượt, không nối.");
            return w;
        }

        /// <summary>Gắn lại lựa chọn của người dùng sang mạng mới (quét lại) theo vị trí.</summary>
        public void TakeOver(DrainModel old)
        {
            if (old == null || old.Net == null) return;
            Slope = old.Slope; TopMm = old.TopMm; VpMm = old.VpMm; FixMm = old.FixMm; StackBotMm = old.StackBotMm; StackTopMm = old.StackTopMm;
            Func<WNode, WNode> nn = n => n == null ? null : Net.Nodes.FirstOrDefault(x => x.Pcs.Count > 0 && GasP.Dist(x.P, n.P) < 1);
            Func<WPiece, WPiece> pp = p => Net.Pieces.FirstOrDefault(x => (GasP.Dist(x.A, p.A) < 1 && GasP.Dist(x.B, p.B) < 1) || (GasP.Dist(x.A, p.B) < 1 && GasP.Dist(x.B, p.A) < 1));
            foreach (KeyValuePair<WNode, DrainEndCfg> kv in old.Ends) { WNode n = nn(kv.Key); if (n != null) Ends[n] = kv.Value; }
            foreach (KeyValuePair<WNode, int> kv in old.VpStackSet) { WNode n = nn(kv.Key); if (n != null) VpStackSet[n] = kv.Value; }
            foreach (WPiece p in old.Flip) { WPiece q = pp(p); if (q != null) Flip.Add(q); }
            foreach (KeyValuePair<WPiece, double> kv in old.SlopePct) { WPiece q = pp(kv.Key); if (q != null) SlopePct[q] = kv.Value; }
            List<KeyValuePair<WNode, double>> hi = old.Clusters.Where(c => c.High != null).Select(c => new KeyValuePair<WNode, double>(nn(c.High), c.HighMm)).ToList();
            List<WNode> outs = old.Clusters.Where(c => c.Out != null).Select(c => nn(c.Out)).ToList();
            List<DrainCluster> oldSt = old.Clusters.Where(c => c.Out != null).ToList();
            Refresh();
            foreach (DrainCluster c in Clusters)
            {
                HashSet<WNode> nodes = new HashSet<WNode>(c.Pcs.SelectMany(p => new[] { p.N1, p.N2 }));
                foreach (KeyValuePair<WNode, double> h in hi) if (h.Key != null && nodes.Contains(h.Key)) { c.High = h.Key; c.HighMm = h.Value; }
                foreach (WNode o in outs) if (o != null && nodes.Contains(o)) c.Out = o;
                if (c.Out != null) foreach (DrainCluster oc in oldSt) if (GasP.Dist(oc.Out.P, c.Out.P) < 1) { c.StackSet = oc.StackSet; c.StackP = oc.StackP; }
            }
            Solve();
        }
    }

    public static class CadDrainService
    {
        public const int SP = 0, WP = 1, RWP = 2, VP = 3;
        public static readonly string[] SysCode = { "SP", "WP", "RWP", "VP" };
        public static readonly string[] SysVi = { "Phân (SP)", "Thải (WP)", "Mưa (RWP)", "Thông hơi (VP)" };

        public const int FIX_NONE = 0, FIX_DEV = 1, FIX_SAN = 2, FIX_XI = 3, FIX_TIEU = 4, FIX_LAVABO = 5, FIX_BEP = 6, FIX_GIAT = 7;
        public static readonly string[] FixNames = { "(không)", "Thiết bị (block)", "Thoát sàn", "Thoát xí", "Thoát tiểu", "Thoát lavabo / chậu", "Thoát chậu bếp", "Thoát máy giặt" };
        public static readonly string[] FixShort = { "", "TB", "S", "X", "T", "L", "B", "G" };

        public const double SpacerMm = 50;   // đoạn bù giữa 2 chếch 45°
        public const double WyeSpacerMm = 100;   // ống bù giữa Y 45° và chếch 45° (trục đứng, ống đứng thông tắc, VP nối Y)

        /// <summary>Đường kính ngoài mặc định theo DN (uPVC / HDPE thoát nước); D·· = đường kính ngoài.</summary>
        /// <summary>Đường kính ngoài thường gặp theo DN (uPVC VN / thép) để ghép với Pipe Type đặt tên size theo Ø ngoài.</summary>
        private static double[] DnOds(int dn)
        {
            switch (dn)
            {
                case 15: return new double[] { 21 }; case 20: return new double[] { 27 }; case 25: return new double[] { 34 };
                case 32: return new double[] { 42 }; case 40: return new double[] { 48, 49 }; case 50: return new double[] { 60 };
                case 65: return new double[] { 75, 76 }; case 80: return new double[] { 90, 89 }; case 100: return new double[] { 110, 114 };
                case 125: return new double[] { 140 }; case 150: return new double[] { 160, 168 }; case 200: return new double[] { 200, 220, 225 };
                default: return new double[0];
            }
        }

        /// <summary>Tìm size của Pipe Type ({danh định, Ø ngoài} mm) cho ghi chú CAD; -1 nếu không có.
        /// DNxx: danh định = xx, không có thì Ø ngoài / danh định = Ø ngoài chuẩn của DN (DN50 -> Ø60, DN100 -> Ø110 / 114...).
        /// Dxx / Øxx: Ø ngoài = xx, không có thì danh định = xx.</summary>
        public static int MatchSize(string key, IList<double[]> sizes)
        {
            if (sizes == null || sizes.Count == 0 || string.IsNullOrEmpty(key)) return -1;
            int num = CadWaterService.SizeNum(key); bool dn = CadWaterService.IsDn(key);
            if (num <= 0) return -1;
            for (int i = 0; i < sizes.Count; i++) if (Math.Abs(sizes[i][dn ? 0 : 1] - num) < 0.6) return i;
            if (!dn) for (int i = 0; i < sizes.Count; i++) if (Math.Abs(sizes[i][0] - num) < 0.6) return i;
            if (dn)
                foreach (double od in DnOds(num))
                {
                    for (int i = 0; i < sizes.Count; i++) if (Math.Abs(sizes[i][1] - od) < 1.5) return i;
                    for (int i = 0; i < sizes.Count; i++) if (Math.Abs(sizes[i][0] - od) < 1.5) return i;
                }
            return -1;
        }

        public static double OdDefault(string key)
        {
            int n = CadWaterService.SizeNum(key);
            if (n <= 0) return 60;
            if (!CadWaterService.IsDn(key)) return n;
            switch (n)
            {
                case 32: return 42; case 40: return 48; case 50: return 60; case 65: return 75; case 80: return 90;
                case 100: return 114; case 125: return 140; case 150: return 168; case 200: return 220;
                default: return n * 1.15;
            }
        }

        /// <summary>Đoán hệ thoát nước theo tên layer: NB / phân = SP, NS / NK / thải = WP, NM / mưa = RWP, NV / thông hơi = VP; -1 nếu không rõ.</summary>
        public static int GuessByName(string layer)
        {
            string f = CadWaterService.Fold(layer);
            Func<string, bool> tok = t => System.Text.RegularExpressions.Regex.IsMatch(f, @"(^|[^a-z])" + t + @"([^a-z]|$)");
            if (tok("nv") || tok("vp") || System.Text.RegularExpressions.Regex.IsMatch(f, @"th.{1,3}ng ?h.{1,2}i") || f.Contains("vent")) return VP;
            if (tok("nm") || tok("rwp") || f.Contains("mua") || f.Contains("rain") || f.Contains("storm")) return RWP;
            if (tok("nb") || tok("sp") || f.Contains("phan") || f.Contains("soil") || f.Contains("sewage")) return SP;
            if (tok("ns") || tok("nk") || tok("wp") || f.Contains("thai") || f.Contains("waste")) return WP;
            return -1;
        }

        /// <summary>Tiền tố ghi chú "SP-DN100", "WP DN50"... -> mã hệ, -1 nếu không có.</summary>
        public static int PrefixSys(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(text.Trim().ToUpperInvariant(), @"^(RWP|SP|WP|VP)(?![A-Z])");
            if (!m.Success) return -1;
            return Array.IndexOf(SysCode, m.Groups[1].Value);
        }

        /// <summary>Layer thoát nước: layer có ghi chú size (AnalyzeLayers) hoặc tên giống layer thoát nước. Trả về hệ đoán cho mỗi layer.</summary>
        public static Dictionary<string, int> GuessLayers(WaterRawData raw, List<WaterLayerInfo> layers)
        {
            Dictionary<string, int> r = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<WaterRawLine> segs = CadWaterService.Segments(raw);
            Dictionary<string, int[]> votes = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
            foreach (WaterRawText t in raw.Texts)
            {
                int s = PrefixSys(t.Content);
                if (s < 0) continue;
                GasP c = t.Center; WaterRawLine best = null; double bd = 400;
                foreach (WaterRawLine l in segs) { double d = CadWaterService.DistSeg(c, l.A, l.B); if (d < bd) { bd = d; best = l; } }
                if (best == null) continue;
                int[] v; if (!votes.TryGetValue(best.Layer, out v)) { v = new int[4]; votes[best.Layer] = v; }
                v[s]++;
            }
            foreach (WaterLayerInfo li in layers)
            {
                int g = GuessByName(li.Name);
                int[] v;
                if (votes.TryGetValue(li.Name, out v) && v.Max() > 0 && (g < 0 || v[g] == 0)) g = Array.IndexOf(v, v.Max());
                if (li.Suggested || g >= 0) r[li.Name] = g < 0 ? WP : g;
            }
            return r;
        }

        /// <summary>Block thiết bị CAD (bỏ qua giá đỡ, ký hiệu cút / tê / thông hơi). Trả về tên block gần điểm, "" nếu không có.</summary>
        public static string DeviceBlockNear(WaterRawData raw, GasP p, double margin)
        {
            foreach (WaterRawBlock b in raw.Blocks)
            {
                string f = CadWaterService.Fold(b.Name);
                if (f.Contains("support") || f.Contains("ong 114") || f.Contains("co 90") || f.StartsWith("s-1") || f.Contains("tee") || f.Contains("elbow") || f.StartsWith("*")) continue;
                if (System.Text.RegularExpressions.Regex.IsMatch(f, @"th.{1,3}ng ?h.{1,2}i|vent")) continue;   // "THÔNG HƠI" (kể cả lỗi mã dấu)
                if (CadWaterService.IsReducerBlock(b.Name) || CadWaterService.IsValveBlock(b.Name)) continue;
                if (p.X > b.Min.X - margin && p.X < b.Max.X + margin && p.Y > b.Min.Y - margin && p.Y < b.Max.Y + margin) return b.Name;
            }
            return "";
        }

        /// <summary>Có block thông tắc CAD (tên "thông tắc" / "TT" / "cleanout" / "clean out") gần điểm.</summary>
        public static bool CleanBlockNear(WaterRawData raw, GasP p, double margin)
        {
            foreach (WaterRawBlock b in raw.Blocks)
            {
                string f = CadWaterService.Fold(b.Name);
                if (!(f.Contains("cleanout") || f.Contains("clean out") || System.Text.RegularExpressions.Regex.IsMatch(f, @"th.{1,3}ng ?t.{1,2}c|(^|[^a-z])tt([^a-z]|$)"))) continue;
                if (p.X > b.Min.X - margin && p.X < b.Max.X + margin && p.Y > b.Min.Y - margin && p.Y < b.Max.Y + margin) return true;
            }
            return false;
        }

        /// <summary>Block CAD là phụ kiện nối (tê / Y / chếch) gần điểm -> tự hiểu là cùng 1 tuyến.</summary>
        private static string JoinBlockNear(WaterRawData raw, GasP p)
        {
            if (raw == null) return null;
            foreach (WaterRawBlock b in raw.Blocks)
            {
                string f = CadWaterService.Fold(b.Name);
                if (!(f.Contains("tee") || f.Contains("wye") || f.Contains("chech") || System.Text.RegularExpressions.Regex.IsMatch(f, @"(^|[^a-z])(y|te)([^a-z]|$)"))) continue;
                if (p.X > b.Min.X - 150 && p.X < b.Max.X + 150 && p.Y > b.Min.Y - 150 && p.Y < b.Max.Y + 150) return b.Name;
            }
            return null;
        }

        /// <summary>Tìm điểm giao cần hỏi trên mạng gốc: nét cùng hệ cắt chéo (khác hệ = tự tách rời) và nút có nhánh vuông góc với tuyến thẳng.
        /// Lấy câu trả lời cũ theo vị trí (≤ 20mm), có block tê / Y / chếch CAD gần đó thì tự hiểu cùng tuyến.</summary>
        public static List<DrainJoinAsk> FindJoins(WaterNetwork net, WaterRawData raw, List<KeyValuePair<GasP, int>> dec)
        {
            List<DrainJoinAsk> r = new List<DrainJoinAsk>();
            foreach (WCross c in net.Crosses)
                if (c.A.Sys == c.B.Sys && !c.A.Gray && !c.B.Gray) r.Add(new DrainJoinAsk { P = c.P, Cross = true, A = c.A, B = c.B });
            foreach (WNode n in net.Nodes)
            {
                List<WPiece> l = n.Pcs.Where(p => !p.Gray).ToList();
                if (l.Count < 3 || l.Count != n.Pcs.Count || l.Any(p => p.Sys != l[0].Sys)) continue;
                Func<WPiece, GasP> dir = p => (p.OtherNode(n).P - n.P).Unit;
                bool perp = false;
                for (int i = 0; i < l.Count && !perp; i++)
                    for (int j = i + 1; j < l.Count && !perp; j++)
                        if (GasP.Dot(dir(l[i]), dir(l[j])) < -0.985)
                            perp = l.Where(q => q != l[i] && q != l[j]).Any(q => Math.Abs(GasP.Cross(dir(q), dir(l[i]))) > 0.94);
                if (perp) r.Add(new DrainJoinAsk { P = n.P, N = n });
            }
            foreach (DrainJoinAsk a in r)
            {
                foreach (KeyValuePair<GasP, int> d in dec) if (GasP.Dist(d.Key, a.P) < 20) a.Ans = d.Value;
                if (a.Ans != 0) continue;
                string bn = JoinBlockNear(raw, a.P);
                if (bn != null) { a.Ans = 1; a.Auto = true; a.Why = "block " + bn; }
            }
            return r;
        }

        private static WPiece ClonePiece(WPiece p, WNode a, WNode b)
        {
            WPiece q = new WPiece { Layer = p.Layer, Sys = p.Sys, N1 = a, N2 = b, Size = p.Size, Lvl = p.Lvl, Src = p.Src, Prop = p.Prop, Manual = p.Manual, Gray = p.Gray, Group = p.Group, Note = p.Note };
            a.Pcs.Add(q); b.Pcs.Add(q);
            return q;
        }

        /// <summary>Áp câu trả lời: chéo + cùng tuyến -> cắt 2 nét, tạo nút chung; nút + tách rời -> nhánh / cặp thẳng thứ 2 sang nút riêng (đi vượt).
        /// Đánh lại nhóm nét nối liền và số thứ tự. Trả về true nếu mạng thay đổi.</summary>
        public static bool ApplyJoins(WaterNetwork net, List<DrainJoinAsk> asks)
        {
            bool ch = false;
            foreach (DrainJoinAsk a in asks)
            {
                if (a.Cross && a.Ans == 1)
                {
                    // 1 nét có thể cắt nhiều nét khác: tìm đoạn hiện tại (sau các lần cắt trước) đi qua điểm giao
                    Func<WPiece, WPiece> cur = o => net.Pieces.FirstOrDefault(p => p.Sys == o.Sys && p.Layer == o.Layer && CadWaterService.Par(p.Dir, o.Dir)
                        && CadWaterService.DistSeg(a.P, p.A, p.B) < 1 && GasP.Dist(a.P, p.A) > CadWaterService.TOL && GasP.Dist(a.P, p.B) > CadWaterService.TOL);
                    WPiece pa = cur(a.A), pb = cur(a.B);
                    if (pa == null || pb == null || pa == pb) continue;
                    WNode m = new WNode { P = a.P, Sys = a.A.Sys }; net.Nodes.Add(m);
                    foreach (WPiece p in new[] { pa, pb })
                    {
                        p.N1.Pcs.Remove(p); p.N2.Pcs.Remove(p); net.Pieces.Remove(p);
                        net.Pieces.Add(ClonePiece(p, p.N1, m)); net.Pieces.Add(ClonePiece(p, m, p.N2));
                    }
                    ch = true;
                }
                else if (!a.Cross && a.Ans == 2 && a.N != null)
                {
                    WNode n = a.N;
                    List<WPiece> l = n.Pcs.ToList();
                    Func<WPiece, GasP> dir = p => (p.OtherNode(n).P - n.P).Unit;
                    WPiece m1 = null, m2 = null;
                    for (int i = 0; i < l.Count && m1 == null; i++)
                        for (int j = i + 1; j < l.Count && m1 == null; j++)
                            if (GasP.Dot(dir(l[i]), dir(l[j])) < -0.985) { m1 = l[i]; m2 = l[j]; }
                    if (m1 == null) continue;
                    WNode nn = new WNode { P = n.P, Sys = n.Sys }; net.Nodes.Add(nn);
                    foreach (WPiece p in l.Where(q => q != m1 && q != m2))
                    {
                        n.Pcs.Remove(p); nn.Pcs.Add(p);
                        if (p.N1 == n) p.N1 = nn; else p.N2 = nn;
                    }
                    ch = true;
                }
            }
            if (!ch) return false;
            // nhóm nét nối liền lại
            foreach (WPiece p in net.Pieces) p.Group = -1;
            int gid = 0;
            foreach (WPiece p in net.Pieces)
            {
                if (p.Group >= 0) continue;
                Stack<WPiece> st = new Stack<WPiece>(); st.Push(p); p.Group = gid;
                while (st.Count > 0) { WPiece q = st.Pop(); foreach (WNode n in new[] { q.N1, q.N2 }) foreach (WPiece x in n.Pcs) if (x.Group < 0) { x.Group = gid; st.Push(x); } }
                gid++;
            }
            net.Nodes = net.Nodes.Where(n => n.Pcs.Count > 0).ToList();
            for (int i = 0; i < net.Pieces.Count; i++) net.Pieces[i].Id = i;
            for (int i = 0; i < net.Nodes.Count; i++) net.Nodes[i].Id = i;
            return true;
        }

        /// <summary>Tạo mô hình thoát nước từ mạng vừa nhận diện: cụm, đầu ống có block -> loại "Thiết bị (block)".</summary>
        public static DrainModel Create(WaterNetwork net, WaterRawData raw, DrainModel old)
        {
            DrainModel m = new DrainModel { Net = net };
            foreach (WEnd e in net.Ends)
            {
                if (e.P.Sys == VP) continue;
                string b = raw != null ? DeviceBlockNear(raw, e.N.P, 120) : "";
                m.Ends[e.N] = new DrainEndCfg { Block = b, Fix = b.Length > 0 ? FIX_DEV : FIX_NONE, CleanSet = raw != null && CleanBlockNear(raw, e.N.P, 300) ? 1 : -1 };
            }
            if (raw != null)
            {
                foreach (WaterRawCircle c in raw.Circles) if (c.R >= 25 && c.R <= 450) m.StackMarks.Add(new KeyValuePair<GasP, double>(c.C, c.R));
                foreach (WaterRawBlock b in raw.Blocks)
                {
                    string f = CadWaterService.Fold(b.Name);
                    System.Text.RegularExpressions.Match od = System.Text.RegularExpressions.Regex.Match(f, @"^ong ?(\d{2,3})\b");   // "ONG 114" = ký hiệu ống đứng Ø114
                    if (!od.Success && !System.Text.RegularExpressions.Regex.IsMatch(f, @"tr.{1,2}c|(^|[^a-z])(td|od)([^a-z0-9]|$)|stack|riser|ng d.{1,2}ng")) continue;
                    double rb = Math.Max(b.Max.X - b.Min.X, b.Max.Y - b.Min.Y) / 2;
                    if (rb < 10) rb = od.Success ? int.Parse(od.Groups[1].Value) / 2.0 : 60;
                    m.StackMarks.Add(new KeyValuePair<GasP, double>(b.Center, rb));
                }
            }
            m.Refresh();
            if (old != null) m.TakeOver(old);
            return m;
        }

        // ======================= Lưu / mở lại tuyến ống đã thiết lập (V163) =======================
        private static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        private static string Pt(GasP p) { return F(p.X) + "," + F(p.Y); }
        private static GasP? ParsePt(string s)
        {
            if (string.IsNullOrEmpty(s) || s == "-") return null;
            string[] a = s.Split(','); double x, y;
            if (a.Length != 2 || !double.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !double.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) return null;
            return new GasP(x, y);
        }
        private static double Num(string s) { double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN; }
        private static string Esc(string s) { return (s ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " "); }

        /// <summary>Ghi thiết lập tuyến ống (điểm cao nhất / cuối, đảo hướng, độ dốc riêng, size tay, bật / tắt dựng, loại đầu thoát, thông tắc, trục đứng, trả lời điểm giao, vùng quét) theo toạ độ.</summary>
        public static string SaveRoute(DrainModel m, string cad, double[] box, GasP? pick, IEnumerable<KeyValuePair<GasP, int>> joins)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("HDTOOL_DRAIN_ROUTE|1");
            sb.AppendLine("CAD|" + Esc(cad));
            sb.AppendLine("TIME|" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            if (box != null && box.Length == 4) sb.AppendLine("BOX|" + string.Join(",", box.Select(F)));
            if (pick.HasValue) sb.AppendLine("PICK|" + Pt(pick.Value));
            foreach (KeyValuePair<GasP, int> j in joins) sb.AppendLine("J|" + Pt(j.Key) + "|" + j.Value);
            foreach (WPiece p in m.Net.Pieces)
            {
                double s; bool hasS = m.SlopePct.TryGetValue(p, out s);
                sb.AppendLine("P|" + Pt(p.A) + "|" + Pt(p.B) + "|" + Esc(p.Manual) + "|" + (p.Gray ? 1 : 0) + "|" + (m.Flip.Contains(p) ? 1 : 0) + "|" + (hasS ? F(s) : ""));
            }
            foreach (KeyValuePair<WNode, DrainEndCfg> kv in m.Ends)
                sb.AppendLine("E|" + Pt(kv.Key.P) + "|" + kv.Value.Fix + "|" + (double.IsNaN(kv.Value.TopMm) ? "" : F(kv.Value.TopMm)) + "|" + Esc(kv.Value.Block) + "|" + kv.Value.CleanSet);
            foreach (KeyValuePair<WNode, int> kv in m.VpStackSet) sb.AppendLine("V|" + Pt(kv.Key.P) + "|" + kv.Value);
            foreach (DrainCluster c in m.Clusters)
                if (c.High != null || c.Out != null || c.StackSet != -1)
                    sb.AppendLine("C|" + (c.High != null ? Pt(c.High.P) : "-") + "|" + (double.IsNaN(c.HighMm) ? "" : F(c.HighMm)) + "|" + (c.Out != null ? Pt(c.Out.P) : "-") + "|" + c.StackSet + "|" + (c.StackP.HasValue ? Pt(c.StackP.Value) : "-"));
            return sb.ToString();
        }

        /// <summary>Tuyến ống đã lưu, dựng thành mạng "bóng" (chỉ toạ độ) để TakeOver áp lên kết quả nhận diện mới.</summary>
        public class DrainRouteSave
        {
            public string Cad = "", Time = "";
            public double[] Box; public GasP? Pick;
            public List<KeyValuePair<GasP, int>> Joins = new List<KeyValuePair<GasP, int>>();
            public WaterNetwork Net = new WaterNetwork();
            public DrainModel Model;
            public int Clusters { get { return Model == null ? 0 : Model.Clusters.Count(c => c.High != null || c.Out != null); } }
        }

        public static DrainRouteSave LoadRoute(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.StartsWith("HDTOOL_DRAIN_ROUTE|")) return null;
            DrainRouteSave r = new DrainRouteSave();
            DrainModel m = new DrainModel { Net = r.Net };
            r.Model = m;
            Dictionary<string, WNode> nodes = new Dictionary<string, WNode>();
            Func<string, WNode> node = s =>
            {
                GasP? p = ParsePt(s); if (!p.HasValue) return null;
                WNode n; string k = Pt(p.Value);
                if (!nodes.TryGetValue(k, out n)) { n = new WNode { P = p.Value, Id = nodes.Count }; nodes[k] = n; r.Net.Nodes.Add(n); }
                return n;
            };
            foreach (string raw in text.Split('\n'))
            {
                string ln = raw.TrimEnd('\r'); string[] a = ln.Split('|');
                try
                {
                    switch (a[0])
                    {
                        case "CAD": r.Cad = a[1]; break;
                        case "TIME": r.Time = a[1]; break;
                        case "BOX": { double[] b = a[1].Split(',').Select(Num).ToArray(); if (b.Length == 4 && !b.Any(double.IsNaN)) r.Box = b; break; }
                        case "PICK": r.Pick = ParsePt(a[1]); break;
                        case "J": { GasP? p = ParsePt(a[1]); int v; if (p.HasValue && int.TryParse(a[2], out v)) r.Joins.Add(new KeyValuePair<GasP, int>(p.Value, v)); break; }
                        case "P":
                            {
                                WNode n1 = node(a[1]), n2 = node(a[2]); if (n1 == null || n2 == null) break;
                                WPiece p = new WPiece { Id = r.Net.Pieces.Count, N1 = n1, N2 = n2, Manual = a[3], Gray = a[4] == "1" };
                                n1.Pcs.Add(p); n2.Pcs.Add(p); r.Net.Pieces.Add(p);
                                if (a[5] == "1") m.Flip.Add(p);
                                double s = Num(a[6]); if (!double.IsNaN(s)) m.SlopePct[p] = s;
                                break;
                            }
                        case "E":
                            {
                                WNode n = node(a[1]); int fix, cl; if (n == null) break;
                                int.TryParse(a[2], out fix); int.TryParse(a[5], out cl);
                                m.Ends[n] = new DrainEndCfg { Fix = fix, TopMm = Num(a[3]), Block = a[4], CleanSet = cl };
                                break;
                            }
                        case "V": { WNode n = node(a[1]); int v; if (n != null && int.TryParse(a[2], out v)) m.VpStackSet[n] = v; break; }
                        case "C":
                            {
                                int ss; int.TryParse(a[4], out ss);
                                m.Clusters.Add(new DrainCluster { High = node(a[1]), HighMm = Num(a[2]), Out = node(a[3]), StackSet = ss, StackP = ParsePt(a[5]) });
                                break;
                            }
                    }
                }
                catch { }
            }
            return r;
        }

        public static string Describe(DrainModel m)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < m.Clusters.Count; i++)
            {
                DrainCluster c = m.Clusters[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "CUM|{0}|{1}|doan={2}|cao={3}|day={4:0}|cuoi={5}|truc={6}", i + 1, SysCode[c.Sys], c.Pcs.Count, c.High != null ? c.High.P.ToString() : "-", c.HighMm, c.Out != null ? c.Out.P.ToString() : "-", c.Stack != null ? c.Stack.Value.ToString() : "-"));
            }
            foreach (WPiece p in m.Net.Live)
            {
                double a = m.Bottom(p, p.N1), b = m.Bottom(p, p.N2); int d; m.Dir.TryGetValue(p, out d);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "PC|{0}|{1}|{2}|L={3:0}|day1={4:0.0}|day2={5:0.0}|huong={6}|doc={7}", p.Id + 1, SysCode[Math.Max(0, Math.Min(3, p.Sys))], p.Eff, p.Len, a, b, d, m.SlopeOf(p)));
            }
            foreach (WEnd e in m.Net.Ends)
            {
                DrainEndCfg c; m.Ends.TryGetValue(e.N, out c);
                sb.AppendLine("DAU|" + e.N.P + "|" + e.P.Eff + "|" + (c == null ? "-" : FixNames[c.Fix] + "|" + c.Block) + "|ongdung=" + m.HasRiser(e) + "|thongtac=" + m.HasClean(e));
            }
            foreach (DrainJoinAsk a in m.Asks) sb.AppendLine("HOI|" + a.P + "|" + (a.Cross ? "cheo" : "nut") + "|tl=" + a.Ans + (a.Auto ? "|tu:" + a.Why : ""));
            foreach (DrainVpJoin j in m.VpJoins) sb.AppendLine("VPT|" + j.P + "|doan thoat " + (j.Pipe.Id + 1));
            foreach (WEnd e in m.VpStacks) sb.AppendLine("VPS|" + e.N.P + "|doan " + (e.P.Id + 1));
            foreach (KeyValuePair<int, string> w in m.Warnings()) sb.AppendLine("CB|" + w.Key + "|" + w.Value + (m.WarnAt.ContainsKey(w.Value) ? "|@" + m.WarnAt[w.Value] : ""));
            return sb.ToString();
        }
    }
}
