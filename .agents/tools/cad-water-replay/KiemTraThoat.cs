using System; using System.IO; using System.Linq; using System.Drawing; using System.Collections.Generic; using HDTool;
// Kiem tra Dung Ong Thoat Nuoc Tu CAD ngoai Revit: doan he theo layer, cum, tu chi diem cao nhat / diem cuoi, giai cao do, ve drain.png
class KiemTraThoat {
  static void Main(string[] a) {
    Console.OutputEncoding = System.Text.Encoding.UTF8; string dwg = a[0], outDir = a[1];
    string cache = Path.Combine(outDir, "cache.txt");
    if (!File.Exists(cache)) Console.WriteLine(CadWaterService.RunWaterExtraction(CadDwgExtractor.FindAcCoreConsolePath(), dwg, cache));
    WaterRawData raw = CadWaterService.ParseWaterCache(cache);
    double u = CadWaterService.UnitToMm(raw.InsUnits);
    WaterRawData mm = CadWaterService.Transform(raw, p => new GasP(p.X*u, p.Y*u));
    var layers = CadWaterService.AnalyzeLayers(mm);
    var guess = CadDrainService.GuessLayers(mm, layers);
    foreach (var kv in guess) Console.WriteLine("LAYER|" + kv.Key + "|" + CadDrainService.SysCode[kv.Value]);
    WaterNetwork net = CadWaterService.Recognize(mm, guess, null, null);
    // bat lai moi nhom xam tren layer thoat nuoc (VP thuong khong co ghi chu)
    foreach (var p in net.Pieces) p.Gray = false;
    CadWaterService.Finish(net);
    var asks = CadDrainService.FindJoins(net, mm, new List<KeyValuePair<GasP, int>>());
    Console.WriteLine("HOI|tong=" + asks.Count + "|cheo=" + asks.Count(x => x.Cross) + "|nut=" + asks.Count(x => !x.Cross) + "|tu=" + asks.Count(x => x.Auto) + "|giao truoc=" + net.Crosses.Count + "|doan=" + net.Pieces.Count);
    if (a.Length > 2) { foreach (var q in asks) if (q.Ans == 0) q.Ans = q.Cross ? 1 : 2; }
    bool chg = CadDrainService.ApplyJoins(net, asks); if (chg) CadWaterService.Finish(net);
    Console.WriteLine("HOI|apdung=" + chg + "|doan=" + net.Pieces.Count + "|nut=" + net.Nodes.Count + "|giao=" + net.Crosses.Count + "|nhom=" + net.Pieces.Select(p => p.Group).Distinct().Count());
    DrainModel m = CadDrainService.Create(net, mm, null);
    m.Asks = asks; m.VpMm = 2800;
    // Diem cuoi = dau ong size lon nhat (thap nhat Y neu bang), diem cao nhat = dau xa diem cuoi nhat
    foreach (var c in m.Clusters) {
      var ends = net.Ends.Where(e => e.P.Group == c.Group).ToList();
      if (ends.Count < 2) continue;
      var o = ends.OrderByDescending(e => CadWaterService.SizeNum(e.P.Eff)).ThenBy(e => e.N.P.Y).First();
      var h = ends.Where(e => e != o).OrderByDescending(e => GasP.Dist(e.N.P, o.N.P)).First();
      c.Out = o.N; c.High = h.N; c.HighMm = -300;
    }
    m.Solve();
    foreach (var c in m.Clusters) { var e = net.Ends.Where(x => x.P.Group == c.Group && m.StackMarkNear(x.N.P, 300) != null).FirstOrDefault(); if (e != null && e.N != c.High) { c.Out = e.N; } else if (e != null) { var hh = c.Out; c.Out = c.High; c.High = hh; c.Out = e.N; } }
    m.Solve();
    // Thong tac: cum 0 gan XI, cum 1 gan SAN cho moi dau (tru diem cuoi) -> kiem tra tu dat dau tuyen
    var big = m.Clusters.OrderByDescending(c => net.Ends.Count(x => x.P.Group == c.Group)).Take(2).ToList();
    for (int ci = 0; ci < big.Count; ci++) {
      var c = big[ci];
      foreach (var e in net.Ends.Where(x => x.P.Group == c.Group && x.N != c.Out)) m.Cfg(e.N).Fix = ci == 0 ? CadDrainService.FIX_XI : CadDrainService.FIX_SAN;
    }
    m.Solve();
    foreach (var c in m.Clusters) {
      var ends = net.Ends.Where(x => x.P.Group == c.Group).ToList();
      Console.WriteLine("TT|cum " + c.Group + "|dau=" + ends.Count + "|thongtac=" + string.Join(";", ends.Where(m.HasClean).Select(e => (e.P.Id+1) + "@" + e.N.P.X.ToString("0") + "," + e.N.P.Y.ToString("0") + (m.Cfg(e.N).CleanSet >= 0 ? "(tay)" : "(tu)"))));
    }
    Console.WriteLine("TD|vongtron=" + mm.Circles.Count + "|kyhieu=" + m.StackMarks.Count);
    foreach (var c in m.Clusters) if (c.Out != null) {
      var mk = m.StackMarks.OrderBy(k => GasP.Dist(k.Key, c.Out.P) - k.Value).FirstOrDefault();
      Console.WriteLine("TD|cum " + c.Group + "|cuoi=" + c.Out.P + "|truc=" + (c.Stack != null ? c.Stack.Value.ToString() : "-") + "|vong gan nhat cach mep=" + (m.StackMarks.Count > 0 ? (GasP.Dist(mk.Key, c.Out.P) - mk.Value).ToString("0") + " r=" + mk.Value.ToString("0") : "-"));
    }
    // Cao do theo Level duoi: tang thiet bi = Level ong + 3500 -> loi giu nguyen, Zc dich +3500, dinh dau cho van so voi tang thiet bi
    {
      int e0 = m.Warnings().Count(w => w.Key == 0); var z0 = m.Zc.ToDictionary(k => k.Key, k => k.Value);
      m.FixMm = 3500; m.VpMm += 3500; m.StackBotMm += 3500; m.StackTopMm += 3500; foreach (var c in m.Clusters) if (!double.IsNaN(c.HighMm)) c.HighMm += 3500; m.Solve();
      int e1 = m.Warnings().Count(w => w.Key == 0); bool sh = z0.All(k => !m.Zc.ContainsKey(k.Key) || Math.Abs(m.Zc[k.Key] - k.Value - 3500) < 0.01);
      var r = net.Ends.FirstOrDefault(e => m.HasRiser(e));
      Console.WriteLine("LEVEL|loi " + e0 + "->" + e1 + "|Zc dich 3500=" + sh + "|dinh dau cho=" + (r != null ? m.TopRaw(r.N) + " (Level ong " + m.TopOf(r.N) + ")" : "-"));
      m.FixMm = 0; m.VpMm -= 3500; m.StackBotMm -= 3500; m.StackTopMm -= 3500; foreach (var c in m.Clusters) if (!double.IsNaN(c.HighMm)) c.HighMm -= 3500; m.Solve();
    }
    // Luu / mo lai tuyen ong (V163): luu -> doc -> ap len mang moi nhan dien -> so sanh
    {
      var first = net.Pieces.First(p => !p.Gray); m.Flip.Add(first); m.SlopePct[first] = 3.5;
      var j0 = new List<KeyValuePair<GasP, int>> { new KeyValuePair<GasP, int>(new GasP(1, 2), 1) };
      string txt = CadDrainService.SaveRoute(m, "mau.dwg", new double[] { 0, 0, 10, 10 }, null, j0);
      var rs = CadDrainService.LoadRoute(txt);
      var m2 = CadDrainService.Create(net, mm, rs.Model); m2.VpMm = m.VpMm; m2.Solve();
      Console.WriteLine("LUU|dong=" + txt.Split('\n').Length + "|cum du diem " + m.Clusters.Count(c => c.Ready) + "->" + m2.Clusters.Count(c => c.Ready)
        + "|dao " + m.Flip.Count + "->" + m2.Flip.Count + "|doc rieng " + m.SlopePct.Count + "->" + m2.SlopePct.Count
        + "|loai dau " + m.Ends.Values.Count(c => c.Fix != 0) + "->" + m2.Ends.Values.Count(c => c.Fix != 0)
        + "|thong tac " + net.Ends.Count(m.HasClean) + "->" + net.Ends.Count(m2.HasClean) + "|cao do " + m.Zc.Count + "->" + m2.Zc.Count
        + "|truc " + m.Clusters.Count(c => c.Stack != null) + "->" + m2.Clusters.Count(c => c.Stack != null) + "|hoi " + rs.Joins.Count + "|box " + (rs.Box != null));
      m.Flip.Remove(first); m.SlopePct.Remove(first); m.Solve();
    }
    // Truc dung thong hoi (V164): tu do ky hieu CAD + bat tay 1 dau VP -> luu / mo lai
    {
      int auto0 = m.VpStacks.Count;
      var ve = net.Ends.FirstOrDefault(e => e.P.Sys == CadDrainService.VP && !m.VpStacks.Contains(e) && !m.VpJoins.Any(j => j.End.N == e.N));
      if (ve != null) { m.VpStackSet[ve.N] = 1; m.Solve(); }
      string txt = CadDrainService.SaveRoute(m, "mau.dwg", null, null, new List<KeyValuePair<GasP, int>>());
      var m2 = CadDrainService.Create(net, mm, CadDrainService.LoadRoute(txt).Model); m2.VpMm = m.VpMm; m2.Solve();
      Console.WriteLine("TRUCVP|tu do " + auto0 + "|bat tay " + (ve != null) + " -> " + m.VpStacks.Count + "|mo lai " + m2.VpStacks.Count);
      if (ve != null) { m.VpStackSet.Remove(ve.N); m.Solve(); }
    }
    string desc = CadDrainService.Describe(m);
    File.WriteAllText(Path.Combine(outDir, "drain.txt"), desc);
    Console.WriteLine("doan=" + net.Live.Count() + " cum=" + m.Clusters.Count + " dau=" + net.Ends.Count + " ongdung=" + net.Ends.Count(e => m.HasRiser(e)) + " daGiai=" + m.Zc.Count);
    foreach (var l in desc.Split('\n').Where(x => !x.StartsWith("PC|"))) Console.WriteLine(l.TrimEnd());
    var pts = net.Pieces.SelectMany(p => new[] { p.A, p.B }).ToList();
    double x0 = pts.Min(p=>p.X), x1 = pts.Max(p=>p.X), y0 = pts.Min(p=>p.Y), y1 = pts.Max(p=>p.Y);
    int W = 2000; double s = (W-80)/Math.Max(x1-x0, y1-y0); int H = (int)((y1-y0)*s)+80;
    using (var bmp = new Bitmap(W, H)) using (var g = Graphics.FromImage(bmp)) {
      g.Clear(Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      Func<GasP,PointF> S = p => new PointF((float)((p.X-x0)*s+40), (float)(H-40-(p.Y-y0)*s));
      var f = new Font("Arial", 8);
      foreach (var p in net.Pieces) {
        Color c = CadDrainCanvas.SysCol[Math.Max(0, Math.Min(3, p.Sys))];
        g.DrawLine(new Pen(c, 3), S(p.A), S(p.B));
        int d; m.Dir.TryGetValue(p, out d);
        var mid = S(p.A + (p.B - p.A) * 0.5);
        g.DrawString((p.Id+1) + (d > 0 ? ">" : d < 0 ? "<" : "") + " " + m.Bottom(p, p.N1).ToString("0") + "/" + m.Bottom(p, p.N2).ToString("0"), f, Brushes.Black, mid);
      }
      foreach (var c in m.Clusters) {
        if (c.High != null) { var q = S(c.High.P); g.FillEllipse(Brushes.Red, q.X-6, q.Y-6, 12, 12); }
        if (c.Out != null) { var q = S(c.Out.P); g.FillRectangle(Brushes.Blue, q.X-6, q.Y-6, 12, 12); }
      }
      foreach (var e in net.Ends) if (m.HasRiser(e)) { var q = S(e.N.P); g.DrawEllipse(new Pen(Color.Teal, 2), q.X-8, q.Y-8, 16, 16); }
      bmp.Save(Path.Combine(outDir, "drain.png"));
    }
  }
}
