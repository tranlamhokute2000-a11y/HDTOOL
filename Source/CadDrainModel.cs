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
        public WNode Out;                                        // điểm cuối: ống ngang dừng tại đây
        public bool Ready { get { return High != null && Out != null && !double.IsNaN(HighMm); } }
    }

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
        public double VpMm = 2800;        // cao độ đáy ống thông hơi VP (so với tầng)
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

        public double TopOf(WNode n) { DrainEndCfg c; return Ends.TryGetValue(n, out c) && !double.IsNaN(c.TopMm) ? c.TopMm : TopMm; }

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
            foreach (WPiece p in Net.Live.Where(x => x.Sys == CadDrainService.VP))
                foreach (WNode n in new[] { p.N1, p.N2 })
                    if (!Zc.ContainsKey(n)) Zc[n] = VpMm + OdOf(p) / 2;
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
            Action<int, string> add = (lv, s) => w.Add(new KeyValuePair<int, string>(lv, s));
            for (int i = 0; i < Clusters.Count; i++)
            {
                DrainCluster c = Clusters[i]; string nm = "Cụm " + (i + 1) + " (" + CadDrainService.SysCode[c.Sys] + ")";
                if (c.High == null || double.IsNaN(c.HighMm)) add(0, nm + ": chưa chỉ điểm cao nhất (chế độ [Điểm cao nhất], bấm đầu ống, nhập cao độ đáy).");
                if (c.Out == null) add(0, nm + ": chưa chỉ điểm cuối / đầu xả (chế độ [Điểm cuối]).");
                if (!c.Ready) continue;
                double zh = Zc[c.High];
                WPiece over = c.Pcs.FirstOrDefault(p => new[] { p.N1, p.N2 }.Any(n => n != c.High && Zc.ContainsKey(n) && Zc[n] > zh + 0.5));
                if (over != null) add(1, nm + ": đoạn " + (over.Id + 1) + " cao hơn điểm cao nhất - kiểm tra hướng chảy / điểm cao nhất.");
                HashSet<WPiece> mine = new HashSet<WPiece>(c.Pcs);
                foreach (WNode n in c.Pcs.SelectMany(p => new[] { p.N1, p.N2 }).Distinct())
                {
                    List<WPiece> l = n.Pcs.Where(mine.Contains).ToList();
                    if (l.Count < 2 || n == c.Out) continue;
                    int outs = l.Count(p => Upstream(p) == n);
                    if (outs == 0) add(0, nm + ": nước dồn về nút gần đoạn " + (l[0].Id + 1) + " mà không có đường ra - đảo hướng đoạn sai.");
                    else if (outs > 1) add(1, nm + ": nút gần đoạn " + (l[0].Id + 1) + " chảy ra " + outs + " phía - kiểm tra hướng.");
                }
            }
            foreach (WPiece p in Net.Live.Where(x => string.IsNullOrEmpty(x.Eff)))
                add(0, "Đoạn " + (p.Id + 1) + " chưa có size - chọn ở bảng Đoạn ống.");
            List<string> dev = new List<string>();
            foreach (WEnd e in Net.Ends)
            {
                DrainEndCfg c; Ends.TryGetValue(e.N, out c);
                if (c == null || e.P.Sys == CadDrainService.VP) continue;
                if (!string.IsNullOrEmpty(c.Block) && c.Fix == CadDrainService.FIX_DEV && HasRiser(e)) dev.Add((e.P.Id + 1).ToString());
                double zc; Zc.TryGetValue(e.N, out zc);
                if (HasRiser(e) && Zc.ContainsKey(e.N) && TopOf(e.N) < zc + 150)
                    add(0, "Đầu ống đoạn " + (e.P.Id + 1) + ": đỉnh ống đứng " + TopOf(e.N).ToString("0") + " thấp hơn ống ngang (" + (zc - OdOf(e.P) / 2).ToString("0") + ") - sửa cột Đỉnh ống đứng.");
            }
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
            Slope = old.Slope; TopMm = old.TopMm; VpMm = old.VpMm;
            Func<WNode, WNode> nn = n => n == null ? null : Net.Nodes.FirstOrDefault(x => x.Pcs.Count > 0 && GasP.Dist(x.P, n.P) < 1);
            Func<WPiece, WPiece> pp = p => Net.Pieces.FirstOrDefault(x => (GasP.Dist(x.A, p.A) < 1 && GasP.Dist(x.B, p.B) < 1) || (GasP.Dist(x.A, p.B) < 1 && GasP.Dist(x.B, p.A) < 1));
            foreach (KeyValuePair<WNode, DrainEndCfg> kv in old.Ends) { WNode n = nn(kv.Key); if (n != null) Ends[n] = kv.Value; }
            foreach (WPiece p in old.Flip) { WPiece q = pp(p); if (q != null) Flip.Add(q); }
            foreach (KeyValuePair<WPiece, double> kv in old.SlopePct) { WPiece q = pp(kv.Key); if (q != null) SlopePct[q] = kv.Value; }
            List<KeyValuePair<WNode, double>> hi = old.Clusters.Where(c => c.High != null).Select(c => new KeyValuePair<WNode, double>(nn(c.High), c.HighMm)).ToList();
            List<WNode> outs = old.Clusters.Where(c => c.Out != null).Select(c => nn(c.Out)).ToList();
            Refresh();
            foreach (DrainCluster c in Clusters)
            {
                HashSet<WNode> nodes = new HashSet<WNode>(c.Pcs.SelectMany(p => new[] { p.N1, p.N2 }));
                foreach (KeyValuePair<WNode, double> h in hi) if (h.Key != null && nodes.Contains(h.Key)) { c.High = h.Key; c.HighMm = h.Value; }
                foreach (WNode o in outs) if (o != null && nodes.Contains(o)) c.Out = o;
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

        /// <summary>Đường kính ngoài mặc định theo DN (uPVC / HDPE thoát nước); D·· = đường kính ngoài.</summary>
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
            m.Refresh();
            if (old != null) m.TakeOver(old);
            return m;
        }

        public static string Describe(DrainModel m)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < m.Clusters.Count; i++)
            {
                DrainCluster c = m.Clusters[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "CUM|{0}|{1}|doan={2}|cao={3}|day={4:0}|cuoi={5}", i + 1, SysCode[c.Sys], c.Pcs.Count, c.High != null ? c.High.P.ToString() : "-", c.HighMm, c.Out != null ? c.Out.P.ToString() : "-"));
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
            foreach (KeyValuePair<int, string> w in m.Warnings()) sb.AppendLine("CB|" + w.Key + "|" + w.Value);
            return sb.ToString();
        }
    }
}
