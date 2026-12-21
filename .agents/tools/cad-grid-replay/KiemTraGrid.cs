using System; using System.IO; using System.Linq; using System.Drawing; using System.Collections.Generic; using HDTool;
class KiemTraGrid {
  static void Main(string[] a) {
    string dwg = a[0], outDir = a[1];
    string cache = Path.Combine(outDir, "cache.txt");
    if (!File.Exists(cache)) Console.WriteLine(CadGridService.RunGridExtraction(CadDwgExtractor.FindAcCoreConsolePath(), dwg, cache));
    GridRawFile raw = CadGridService.ParseGridCache(cache);
    double u = CadGasService.UnitToMm(raw.InsUnits);
    var sw = System.Diagnostics.Stopwatch.StartNew();
    GridFlat flat = CadGridService.Flatten(raw, p => new GasP(p.X * u, p.Y * u), u);
    if (a.Length > 2 && a[2] == "khongchu") { flat.Labels.Clear(); flat.NoText = true; } // gia lap doc hinh CAD trong Revit (khong co chu)
    CadGridResult r = CadGridService.Recognize(flat);
    Console.WriteLine("INSUNITS=" + raw.InsUnits + " owners=" + raw.Owners.Count + " thoi gian " + sw.ElapsedMilliseconds + " ms");
    string desc = CadGridService.Describe(r);
    File.WriteAllText(Path.Combine(outDir, "luoi.txt"), desc);
    Console.Write(desc);
    if (r.Systems.Count == 0) return;
    var all = r.Systems.SelectMany(s => s.Grids).SelectMany(g => g.Samples()).ToList();
    double x0 = all.Min(p => p.X), x1 = all.Max(p => p.X), y0 = all.Min(p => p.Y), y1 = all.Max(p => p.Y);
    int W = 2000; double s0 = (W - 120) / Math.Max(x1 - x0, y1 - y0); int H = (int)((y1 - y0) * s0) + 120;
    Color[] pal = { Color.FromArgb(96,165,250), Color.FromArgb(52,211,153), Color.FromArgb(251,191,36), Color.FromArgb(244,114,182), Color.FromArgb(167,139,250) };
    using (var bmp = new Bitmap(W, H)) using (var gr = Graphics.FromImage(bmp)) {
      gr.Clear(Color.FromArgb(16,21,31)); gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      Func<GasP,PointF> S = p => new PointF((float)((p.X-x0)*s0+60), (float)(H-60-(p.Y-y0)*s0));
      var f = new Font("Arial", 10, FontStyle.Bold);
      foreach (var sy in r.Systems) foreach (var g in sy.Grids) {
        var c = g.NeedsConfirm ? Color.Red : pal[(sy.Id * 2 + g.Family) % pal.Length];
        gr.DrawLines(new Pen(c, 2), g.Samples().Select(S).ToArray());
        float rr = (float)Math.Max(10, g.BubbleR * s0);
        if (g.Bubble0) { var p = S(g.P0 + g.OutDir(0) * g.BubbleR); gr.DrawEllipse(new Pen(c, 2), p.X-rr, p.Y-rr, 2*rr, 2*rr); gr.DrawString(g.Name, f, Brushes.White, p.X-8, p.Y-8); }
        if (g.Bubble1) { var p = S(g.P1 + g.OutDir(1) * g.BubbleR); gr.DrawEllipse(new Pen(c, 2), p.X-rr, p.Y-rr, 2*rr, 2*rr); gr.DrawString(g.Name, f, Brushes.White, p.X-8, p.Y-8); }
      }
      bmp.Save(Path.Combine(outDir, "luoi.png"));
    }
  }
}
