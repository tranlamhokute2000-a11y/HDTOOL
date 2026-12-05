using System; using System.IO; using System.Linq; using System.Drawing; using System.Collections.Generic; using HDTool;
class KiemTraGas {
  static void Main(string[] a) {
    string dwg = a[0], outDir = a[1], layer = a.Length > 2 ? a[2] : "NDC_M_PIPE_GAS PIPE";
    string cache = Path.Combine(outDir, "cache.txt");
    if (!File.Exists(cache)) Console.WriteLine(CadGasService.RunGasExtraction(CadDwgExtractor.FindAcCoreConsolePath(), dwg, cache));
    GasRawData raw = CadGasService.ParseGasCache(cache);
    double u = CadGasService.UnitToMm(raw.InsUnits);
    GasRawData mm = CadGasService.Transform(raw, p => new GasP(p.X*u, p.Y*u), r => r, u);
    Console.WriteLine("polys=" + mm.Polys.Count + " texts=" + mm.Texts.Count + " leaders=" + mm.Leaders.Count + " ins=" + mm.Inserts.Count + " layers=" + mm.Layers.Count);
    GasNetwork net = CadGasService.Recognize(mm, layer, null, null);
    string desc = CadGasService.Describe(net);
    File.WriteAllText(Path.Combine(outDir, "net.txt"), desc);
    Console.Write(string.Join("\n", desc.Split('\n').Where(l => !l.StartsWith("RUN")).ToArray()));
    foreach (var t in net.SizeTexts) {
      var near = net.Runs.Select(r => new { r, d = CadGasService.DistTextToRun(t, r.Pts) }).OrderBy(x => x.d).First();
      Console.WriteLine("TEXT|" + t.Content.Substring(0, Math.Min(28, t.Content.Length)) + "|pos=" + t.Pos.X.ToString("0") + "," + t.Pos.Y.ToString("0") + "|mui ten=" + t.Arrows.Count + (t.Arrows.Count > 0 ? "@" + t.Arrows[0].X.ToString("0") + "," + t.Arrows[0].Y.ToString("0") : "") + "|gan nhat RUN " + (near.r.Id + 1) + " cach " + near.d.ToString("0") + "mm");
    }
    Console.WriteLine("runs no label: " + net.Runs.Count(r => !r.HasLabel) + " / " + net.Runs.Count + ", keys: " + string.Join(", ", net.Runs.Where(r=>r.HasLabel).Select(r=>r.Key).Distinct().ToArray()));
    // ve
    var pts = net.Runs.SelectMany(r => r.Pts).ToList();
    double x0 = pts.Min(p=>p.X), x1 = pts.Max(p=>p.X), y0 = pts.Min(p=>p.Y), y1 = pts.Max(p=>p.Y);
    int W = 2400; double s = (W-80)/Math.Max(x1-x0, y1-y0); int H = (int)((y1-y0)*s)+80;
    using (var bmp = new Bitmap(W, H)) using (var g = Graphics.FromImage(bmp)) {
      g.Clear(Color.FromArgb(16,21,31)); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      Func<GasP,PointF> S = p => new PointF((float)((p.X-x0)*s+40), (float)(H-40-(p.Y-y0)*s));
      var f = new Font("Arial", 9);
      foreach (var r in net.Runs) { var pen = new Pen(r.HasLabel ? Color.FromArgb(96,165,250) : Color.Red, 3); g.DrawLines(pen, r.Pts.Select(S).ToArray()); var m = S(r.Pts[r.Pts.Count/2 > 0 ? r.Pts.Count/2 : 0]); g.DrawString((r.Id+1)+" "+(r.HasLabel?r.Key:"?"), f, Brushes.White, m); }
      foreach (var j in net.Junctions) { foreach (var l in j.Legs) { var c = l.Role==GasLegRole.Inlet?Color.Lime: l.Role==GasLegRole.Straight?Color.Yellow: l.Role==GasLegRole.Branch?Color.Magenta:Color.Gray; var p = S(l.P); g.FillEllipse(new SolidBrush(c), p.X-5,p.Y-5,10,10);} var cc=S(j.Center); g.DrawString("J"+(j.Id+1)+(j.FromBlock?"b":""), f, Brushes.Orange, cc.X+6, cc.Y+6); }
      bmp.Save(Path.Combine(outDir, "net.png"));
    }
  }
}
