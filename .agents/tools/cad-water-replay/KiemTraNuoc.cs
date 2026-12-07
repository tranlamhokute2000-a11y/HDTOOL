using System; using System.IO; using System.Linq; using System.Drawing; using System.Collections.Generic; using HDTool;
class KiemTraNuoc {
  static void Main(string[] a) {
    Console.OutputEncoding = System.Text.Encoding.UTF8; string dwg = a[0], outDir = a[1];
    string cache = Path.Combine(outDir, "cache.txt");
    if (!File.Exists(cache)) Console.WriteLine(CadWaterService.RunWaterExtraction(CadDwgExtractor.FindAcCoreConsolePath(), dwg, cache));
    WaterRawData raw = CadWaterService.ParseWaterCache(cache);
    double u = CadWaterService.UnitToMm(raw.InsUnits);
    WaterRawData mm = CadWaterService.Transform(raw, p => new GasP(p.X*u, p.Y*u));
    Console.WriteLine("lines=" + mm.Lines.Count + " polys=" + mm.Polys.Count + " texts=" + mm.Texts.Count + " leaders=" + mm.Leaders.Count + " blocks=" + mm.Blocks.Count);
    foreach (var b in mm.Blocks) Console.WriteLine("BLOCK|" + b.Name + "|" + b.Center + "|con=" + CadWaterService.IsReducerBlock(b.Name) + "|van=" + CadWaterService.IsValveBlock(b.Name));
    var layers = CadWaterService.AnalyzeLayers(mm);
    foreach (var l in layers) Console.WriteLine("LAYER|" + l.Name + "|net=" + l.Lines + "|size=" + l.SizeHits + "|he=" + l.SysGuess + (l.Suggested ? "|DE XUAT" : ""));
    var map = layers.Where(l => l.Suggested).ToDictionary(l => l.Name, l => l.SysGuess);
    WaterNetwork net = CadWaterService.Recognize(mm, map, null, null);
    string desc = CadWaterService.Describe(net);
    File.WriteAllText(Path.Combine(outDir, "net.txt"), desc);
    Console.WriteLine(net.Diag);
    Console.WriteLine("elbow=" + CadWaterService.CountElbows(net) + " tee=" + CadWaterService.CountTees(net) + " con=" + CadWaterService.CountReducers(net) + " unusedText=" + net.UnusedTexts);
    foreach (var l in desc.Split('\n').Where(x => !x.StartsWith("PC|"))) Console.WriteLine(l.TrimEnd());
    foreach (var p in net.Live.Where(p => string.IsNullOrEmpty(p.Eff))) Console.WriteLine("THIEU|" + p.A + "->" + p.B);
    var pts = net.Pieces.SelectMany(p => new[] { p.A, p.B }).ToList();
    double x0 = pts.Min(p=>p.X), x1 = pts.Max(p=>p.X), y0 = pts.Min(p=>p.Y), y1 = pts.Max(p=>p.Y);
    int W = 2000; double s = (W-80)/Math.Max(x1-x0, y1-y0); int H = (int)((y1-y0)*s)+80;
    using (var bmp = new Bitmap(W, H)) using (var g = Graphics.FromImage(bmp)) {
      g.Clear(Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      Func<GasP,PointF> S = p => new PointF((float)((p.X-x0)*s+40), (float)(H-40-(p.Y-y0)*s));
      var f = new Font("Arial", 8);
      foreach (var p in net.Pieces) {
        string e = p.Eff; Color c = p.Gray ? Color.LightGray : e == null ? Color.Red : e == "d20" ? Color.Green : e == "d25" ? Color.DeepSkyBlue : e == "d32" ? Color.Purple : Color.Brown;
        g.DrawLine(new Pen(c, p.Lvl == 6 ? 2 : 4), S(p.A), S(p.B));
        if (!p.Gray) { var m = S(p.A + (p.B - p.A) * 0.5); g.DrawString((p.Id+1) + ":" + (e ?? "?") + (p.Lvl <= 3 ? "*" : ""), f, Brushes.Black, m); }
      }
      foreach (var c in net.Reducers) { var q = S(c); g.FillRectangle(Brushes.Orange, q.X-5, q.Y-5, 10, 10); }
      foreach (var v in net.Valves) { var q = S(v.P); g.FillEllipse(Brushes.Magenta, q.X-5, q.Y-5, 10, 10); }
      foreach (var en in net.Ends) { var q = S(en.N.P); g.DrawEllipse(new Pen(en.Tick ? Color.Blue : Color.Gray, 2), q.X-7, q.Y-7, 14, 14); }
      foreach (var n in net.Conflicts) { var q = S(n.P); g.DrawRectangle(new Pen(Color.Red, 3), q.X-9, q.Y-9, 18, 18); }
      bmp.Save(Path.Combine(outDir, "net.png"));
    }
  }
}
