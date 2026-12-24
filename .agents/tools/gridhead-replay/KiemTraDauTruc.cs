using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Reflection; using System.Windows.Forms; using HDTool;
// Kiem tra Co Dau Truc Theo View ngoai Revit: phep tinh + form. Chay: KiemTraDauTruc.exe <thu muc ra>
static class KiemTraDauTruc {
  [STAThread] static int Main(string[] a) {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(@"C:\Program Files\Autodesk\Revit 2024", new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    try { return Run(a[0]); } catch (Exception ex) { File.WriteAllText(Path.Combine(a[0], "loi.txt"), ex.ToString()); return 9; }
  }
  static List<string> o = new List<string>(); static int bad = 0;
  static void Eq(string what, object got, object want) { bool ok = Equals(got, want); if (!ok) bad++; o.Add((ok ? "OK   " : "SAI  ") + what + ": " + got + (ok ? "" : " (can " + want + ")")); }
  static string P(double[] p) { return p == null ? "null" : Math.Round(p[0], 3) + ";" + Math.Round(p[1], 3); }
  static int Run(string dir) {
    GridHeadNative n = new GridHeadNative { Dia = 10, Text = 4.5 };
    Eq("chu tu dong D7", GridHeadCalc.AutoText(7, n), 3.2); Eq("ten ngan giu nguyen be ngang", GridHeadCalc.WidthScale("1", 10, 4.5, "Arial"), 1.0);
    foreach (string s in new string[] { "Y.1", "Y.10", "X.12A" }) foreach (double d in new double[] { 5, 7, 12 }) {
      double t = GridHeadCalc.AutoText(d, n), k = GridHeadCalc.WidthScale(s, d, t, "Arial"), w = GridHeadCalc.TextWidth(s, t, "Arial") * k;
      Eq("chu " + s + " nam trong vong D" + d + " (k=" + k + ")", Math.Sqrt(w * w / 4 + t * t / 4) <= d / 2, true); }
    Eq("keo dau truc ve mep khung", P(GridHeadCalc.Clip(-50, 5, 100, 5, 0, 0, 60, 40)), "0;5"); Eq("truc xien", P(GridHeadCalc.Clip(20, 60, 20, -10, 0, 0, 60, 40)), "20;40"); Eq("truc ngoai khung", P(GridHeadCalc.Clip(-50, 90, 100, 90, 0, 0, 60, 40)), "null");

    Type ty = typeof(GridHeadForm); BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
    Form form = (Form)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(ty);
    Action<string, object> Set = (x, v) => ty.GetField(x, f).SetValue(form, v); Func<string, object> Get = x => ty.GetField(x, f).GetValue(form); Action<string, object[]> Call = (x, v) => ty.GetMethod(x, f).Invoke(form, v);
    Set("_wrapLabels", new List<Label>()); Set("_preV", new double[] { 5, 6, 7, 8, 10, 12 }); Set("_views", new List<GridHeadView>()); Set("_native", new GridHeadNative());
    ty.BaseType.GetConstructor(Type.EmptyTypes).Invoke(form, null); Call("BuildUi", null); Call("LoadChoices", null);
    List<GridHeadView> l = new List<GridHeadView>(); string[][] d0 = { new[] { "M-101", "Mặt bằng ống gió tầng 1", "100" }, new[] { "M-102", "Mặt bằng ống gió tầng 2", "100" }, new[] { "M-201", "Chi tiết phòng máy", "50" }, new[] { "P-101", "Mặt bằng cấp nước tầng 1", "100" }, new[] { "", "Mặt bằng làm việc tầng 1", "100" } };
    foreach (string[] x in d0) l.Add(new GridHeadView { Uid = x[1], Sheet = x[0], Name = x[1], Scale = int.Parse(x[2]) }); l[3].Dia = 8; l[3].Text = 3.6; l[0].Check = true; l[2].Result = "View không có đầu trục nào đang hiện (trục nằm trong file link thì không chỉnh được)";
    form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0); form.Show();
    Call("SetNative", new object[] { n }); Call("SetNames", new object[] { new List<string> { "Y.2", "X.10", "X.2", "Y.1", "X.1", "Y.3", "X.3" } }); Call("SetViews", new object[] { l }); Call("FillRows", null); Call("SetStatus", new object[] { "Chọn view, chỉnh cỡ rồi bấm Áp Dụng.", false });
    DataGridView g = (DataGridView)Get("grid"); TextBox dia = (TextBox)Get("txtDia"), h = (TextBox)Get("txtH"); TrackBar bar = (TrackBar)Get("bar"); Button go = (Button)Get("btnGo"); GridHeadCanvas cv = (GridHeadCanvas)Get("canvas");
    dia.Text = "12"; Eq("form: chu theo vong", h.Text, "5,4"); Eq("form: thanh keo theo so", bar.Value, 24); Eq("form: cot co moi", g.Rows[0].Cells[5].Value + " | " + g.Rows[1].Cells[5].Value, "D12 mm | -");
    bar.Value = 13; Eq("form: keo thanh doi so", dia.Text, "6,5"); double a1, a2; cv.SizeOf(l[1], false, out a1, out a2); Eq("view khong tich giu goc", a1, 10.0); cv.SizeOf(l[3], false, out a1, out a2); Eq("view co co rieng giu nguyen", a1, 8.0);
    dia.Text = "abc"; Eq("form: so sai khoa nut", go.Enabled, false); dia.Text = "7"; Eq("form: nut", go.Text + go.Enabled, "ÁP DỤNG CHO 1 VIEWTrue");
    g.Rows[1].Cells[0].Value = true; for (int i = 0; i < 5; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); } Eq("form: tich them", go.Text, "ÁP DỤNG CHO 2 VIEW"); g.Rows[1].Cells[0].Value = false; for (int i = 0; i < 5; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
    TextBox fi = (TextBox)Get("txtFind"); fi.Text = "nước"; Eq("form: tim", g.Rows.Count, 1); fi.Text = "";
    Snap(form, dir, "form_full.png"); form.Size = new Size(1100, 700); Snap(form, dir, "form_small.png"); Eq("form nho: khong co thanh cuon ngang", ((Panel)Get("_side")).HorizontalScroll.Visible, false);
    using (Bitmap b = new Bitmap(128, 96)) using (Graphics gr = Graphics.FromImage(b)) { gr.Clear(Color.White); HDToolIcons3D.Draw(gr, "gridhead", new RectangleF(0, 0, 96, 96)); HDToolIcons3D.Draw(gr, "gridhead", new RectangleF(96, 0, 32, 32)); b.Save(Path.Combine(dir, "icon.png")); }
    form.Close(); File.WriteAllLines(Path.Combine(dir, "ketqua.txt"), o.ToArray()); return bad;
  }
  static void Snap(Form f, string dir, string n) { Application.DoEvents(); using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(dir, n), ImageFormat.Png); } }
}
