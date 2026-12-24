using System; using System.Drawing; using System.Drawing.Imaging; using System.Reflection; using System.Windows.Forms; using System.Collections.Generic; using System.Linq;
// Dựng CadToDrainForm ngoài Revit (bỏ constructor cần UIDocument), nạp cache DWG thoát nước mẫu, chỉ điểm cao nhất / cuối, thử các thao tác, chụp ảnh
static class ChupThoat {
  [STAThread] static int Main(string[] a) {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
    // khong ghi de cau hinh that cua Sep (%APPDATA%\HDTOOL): form doc / ghi nho vao thu muc tam
    string mem = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "mem"); System.IO.Directory.CreateDirectory(mem);
    Environment.SetEnvironmentVariable("HDTOOL_MEM_DIR", mem);
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string n = new AssemblyName(e.Name).Name; string p = System.IO.Path.Combine(@"C:\Program Files\Autodesk\Revit 2024", n + ".dll"); return System.IO.File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    return Run(a[0], a[1]);
  }
  static T Id<T>(T x) { return x; }
  static int Run(string cache, string outDir) {
    Assembly asm = Assembly.LoadFrom(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HDTOOL_KiemTra.dll"));
    Type t = asm.GetType("HDTool.CadToDrainForm"); BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
    Form form = (Form)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
    foreach (FieldInfo fi in t.GetFields(f)) if (fi.DeclaringType == t && fi.Name != "_uidoc" && fi.GetValue(form) == null && fi.FieldType.IsGenericType && fi.FieldType.GetConstructor(Type.EmptyTypes) != null) fi.SetValue(form, Activator.CreateInstance(fi.FieldType));
    t.GetField("cmbSys", f).SetValue(form, new ComboBox[4]);
    t.BaseType.GetConstructor(Type.EmptyTypes).Invoke(form, null);
    t.GetMethod("BuildUi", f).Invoke(form, null);
    Type svc = asm.GetType("HDTool.CadWaterService"), dsv = asm.GetType("HDTool.CadDrainService");
    object raw = svc.GetMethod("ParseWaterCache").Invoke(null, new object[] { cache });
    Type gp = asm.GetType("HDTool.GasP");
    var fn = typeof(ChupThoat).GetMethod("Id", BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(gp);
    raw = svc.GetMethod("Transform").Invoke(null, new object[] { raw, Delegate.CreateDelegate(typeof(Func<,>).MakeGenericType(gp, gp), fn) });
    object layers = svc.GetMethod("AnalyzeLayers").Invoke(null, new object[] { raw });
    t.GetField("_raw", f).SetValue(form, raw); t.GetField("_layers", f).SetValue(form, layers);
    t.GetField("_guess", f).SetValue(form, dsv.GetMethod("GuessLayers").Invoke(null, new object[] { raw, layers }));
    foreach (ComboBox cb in (ComboBox[])t.GetField("cmbSys", f).GetValue(form)) { cb.Items.Add("Sanitary"); cb.SelectedIndex = 0; }
    form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0);
    form.Show(); Application.DoEvents();
    t.GetMethod("FillLayerRows", f).Invoke(form, null);
    t.GetMethod("Recognize", f, null, Type.EmptyTypes, null).Invoke(form, null); Application.DoEvents();
    dynamic m = t.GetField("_model", f).GetValue(form);
    object net = t.GetField("_net", f).GetValue(form);
    // chỉ điểm cao nhất / cuối qua đúng đường người dùng: chế độ 2 bấm nút, chế độ 1 gọi thẳng (popup cần nhập)
    var cv = t.GetField("canvas", f).GetValue(form);
    MethodInfo click = t.GetMethod("OnNodeClicked", f);
    object segMode = t.GetField("segMode", f).GetValue(form);
    segMode.GetType().GetProperty("SelectedIndex").SetValue(segMode, 2, null); Application.DoEvents();
    var ends = (System.Collections.IList)net.GetType().GetField("Ends").GetValue(net);
    foreach (dynamic c in (System.Collections.IList)m.Clusters) {
      var mine = new List<object>(); foreach (dynamic e in ends) if (e.P.Group == c.Group) mine.Add(e);
      if (mine.Count < 2) continue;
      dynamic o = mine.OrderByDescending(e => (int)svc.GetMethod("SizeNum").Invoke(null, new object[] { ((dynamic)e).P.Eff })).ThenBy(e => (double)((dynamic)e).N.P.Y).First();
      click.Invoke(form, new object[] { o.N, new Point(10, 10), MouseButtons.Left });
      dynamic h = mine.Where(e => e != (object)o).OrderByDescending(e => Math.Abs((double)((dynamic)e).N.P.X - (double)o.N.P.X) + Math.Abs((double)((dynamic)e).N.P.Y - (double)o.N.P.Y)).First();
      c.High = h.N; c.HighMm = -300.0;
    }
    m.Solve(); t.GetMethod("FillTables", f).Invoke(form, null);
    Console.WriteLine("Cum du diem: " + ((System.Collections.IEnumerable)m.Clusters).Cast<dynamic>().Count(c => (bool)c.Ready) + "/" + m.Clusters.Count);
    // chế độ 4: gán Thoát sàn cho 1 đầu không block
    segMode.GetType().GetProperty("SelectedIndex").SetValue(segMode, 4, null); Application.DoEvents();
    foreach (dynamic e in ends) { dynamic cfg; if (((System.Collections.IDictionary)m.Ends).Contains(e.N)) { cfg = m.Ends[e.N]; if (cfg.Fix == 0 && cfg.Block == "") { click.Invoke(form, new object[] { e.N, new Point(10, 10), MouseButtons.Left }); Console.WriteLine("Gan Thoat san: fix=" + m.Ends[e.N].Fix + " ongdung=" + m.HasRiser(e)); break; } } }
    Snap(form, outDir, "thoat_mode4");
    // chế độ 3: đảo 1 đoạn rồi đảo lại
    segMode.GetType().GetProperty("SelectedIndex").SetValue(segMode, 3, null); Application.DoEvents();
    MethodInfo pc = t.GetMethod("OnPieceClicked", f);
    pc.Invoke(form, new object[] { 10 }); Console.WriteLine("Dao doan 11: flip=" + m.Flip.Count);
    pc.Invoke(form, new object[] { 10 }); Console.WriteLine("Dao lai: flip=" + m.Flip.Count);
    segMode.GetType().GetProperty("SelectedIndex").SetValue(segMode, 6, null); Application.DoEvents(); Snap(form, outDir, "thoat_mode6");
    segMode.GetType().GetProperty("SelectedIndex").SetValue(segMode, 0, null); Application.DoEvents();
    object stab = t.GetField("segTab", f).GetValue(form); stab.GetType().GetProperty("SelectedIndex").SetValue(stab, 3, null); Application.DoEvents();
    t.GetMethod("FocusWarnRow", f).Invoke(form, new object[] { 1 }); for (int z = 0; z < 5; z++) Application.DoEvents();
    Snap(form, outDir, "thoat_warnfocus");
    segMode.GetType().GetProperty("SelectedIndex").SetValue(segMode, 0, null); Application.DoEvents();
    object seg = t.GetField("segTab", f).GetValue(form);
    for (int i = 0; i < 4; i++) { seg.GetType().GetProperty("SelectedIndex").SetValue(seg, i, null); Application.DoEvents(); Snap(form, outDir, "thoat" + i); }
    object segView = t.GetField("segView", f).GetValue(form);
    segView.GetType().GetProperty("SelectedIndex").SetValue(segView, 1, null); Application.DoEvents(); Snap(form, outDir, "thoat_3d");
    Console.WriteLine("Trang thai: " + ((Label)t.GetField("lblStatus", f).GetValue(form)).Text);
    foreach (DataGridViewRow r in ((DataGridView)t.GetField("gridWarn", f).GetValue(form)).Rows) Console.WriteLine("CB|" + r.Cells[0].Value + "|" + r.Cells[1].Value);
    form.Close();
    return 0;
  }
  static void Snap(Form form, string dir, string name) { using (Bitmap bmp = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height)); bmp.Save(System.IO.Path.Combine(dir, name + ".png"), ImageFormat.Png); } }
}
