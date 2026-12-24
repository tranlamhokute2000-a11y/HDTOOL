using System; using System.Drawing; using System.Drawing.Imaging; using System.Reflection; using System.Windows.Forms; using System.Collections.Generic; using System.Linq;
// Dựng CadToWaterForm ngoài Revit (bỏ constructor cần UIDocument), nạp dữ liệu cache DWG mẫu, chụp 4 tab
static class ChupNuoc {
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
  [STAThread] static int Main(string[] a) {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string n = new AssemblyName(e.Name).Name; string p = System.IO.Path.Combine(@"C:\Program Files\Autodesk\Revit 2024", n + ".dll"); return System.IO.File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    return Run(a[0], a[1]);
  }
  static int Run(string cache, string outDir) {
    Assembly asm = Assembly.LoadFrom(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HDTOOL_KiemTra.dll"));
    Type t = asm.GetType("HDTool.CadToWaterForm"); BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
    Form form = (Form)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
    foreach (FieldInfo fi in t.GetFields(f)) if (fi.DeclaringType == t && fi.Name != "_uidoc" && fi.GetValue(form) == null && fi.FieldType.IsGenericType && fi.FieldType.GetConstructor(Type.EmptyTypes) != null) fi.SetValue(form, Activator.CreateInstance(fi.FieldType));
    t.BaseType.GetConstructor(Type.EmptyTypes).Invoke(form, null);
    t.GetMethod("BuildUi", f).Invoke(form, null);
    Type svc = asm.GetType("HDTool.CadWaterService");
    object raw = svc.GetMethod("ParseWaterCache").Invoke(null, new object[] { cache });
    Type gp = asm.GetType("HDTool.GasP");
    var fn = typeof(ChupNuoc).GetMethod("Id", BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(gp);
    Delegate d = Delegate.CreateDelegate(typeof(Func<,>).MakeGenericType(gp, gp), fn);
    raw = svc.GetMethod("Transform").Invoke(null, new object[] { raw, d });
    object layers = svc.GetMethod("AnalyzeLayers").Invoke(null, new object[] { raw });
    t.GetField("_raw", f).SetValue(form, raw); t.GetField("_layers", f).SetValue(form, layers);
    form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0);
    form.Show(); Application.DoEvents();
    t.GetMethod("FillLayerRows", f).Invoke(form, null);
    System.Collections.IList rows = (System.Collections.IList)t.GetField("_rows", f).GetValue(form);
    int k = 0;
    foreach (object r in rows) { ComboBox cb = (ComboBox)r.GetType().GetField("Sys").GetValue(r); cb.Items.Add("Domestic Cold Water"); cb.Items.Add("Domestic Hot Water"); cb.SelectedIndex = k++ == 0 ? 0 : 1; }
    ((TextBox)t.GetField("txtElev", f).GetValue(form)).Text = "2900";
    t.GetMethod("Recognize", f).Invoke(form, null);
    Application.DoEvents();
    object seg = t.GetField("segTab", f).GetValue(form);
    for (int i = 0; i < 4; i++) {
      seg.GetType().GetProperty("SelectedIndex").SetValue(seg, i, null); Application.DoEvents();
      using (Bitmap bmp = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height)); bmp.Save(System.IO.Path.Combine(outDir, "form" + i + ".png"), ImageFormat.Png); }
    }
    // V140: bấm dòng chưa có size -> zoom + nhấp nháy; rồi chụp chế độ Tối
    seg.GetType().GetProperty("SelectedIndex").SetValue(seg, 1, null); Application.DoEvents();
    DataGridView gr = (DataGridView)t.GetField("gridRuns", f).GetValue(form);
    object net = t.GetField("_net", f).GetValue(form);
    System.Collections.IList pcs = (System.Collections.IList)net.GetType().GetField("Pieces").GetValue(net);
    int miss = 0;
    foreach (DataGridViewRow r in gr.Rows) { if (!(r.Tag is int)) continue; object p = pcs[(int)r.Tag]; if (string.IsNullOrEmpty((string)p.GetType().GetProperty("Eff").GetValue(p, null))) { miss = r.Index; break; } }
    gr.ClearSelection(); gr.Rows[miss].Selected = true; gr.CurrentCell = gr.Rows[miss].Cells[1];
    t.GetMethod("FocusRunRow", f).Invoke(form, new object[] { miss, true });
    for (int i = 0; i < 4; i++) { System.Threading.Thread.Sleep(70); Application.DoEvents(); }
    Snap(form, outDir, "focus.png");
    // V142: bật Chọn trục đứng, quét khung nửa trái mặt bằng, cao độ 1200, sinh cút chân, đổi hướng 1 điểm
    object segPick = t.GetField("segPick", f).GetValue(form);
    ((TextBox)t.GetField("txtPickEl", f).GetValue(form)).Text = "1200";
    segPick.GetType().GetProperty("SelectedIndex").SetValue(segPick, 1, null); Application.DoEvents();
    Control cv = (Control)t.GetField("canvas", f).GetValue(form);
    cv.GetType().GetMethod("BoxPick", f).Invoke(cv, new object[] { new Rectangle(0, 0, cv.Width * 2 / 3, cv.Height), false }); Application.DoEvents();
    t.GetMethod("ApplyPick", f).Invoke(form, new object[] { 1 }); Application.DoEvents();
    DataGridView ge = (DataGridView)t.GetField("gridEnds", f).GetValue(form);
    foreach (DataGridViewRow r in ge.Rows) if (Convert.ToBoolean(r.Cells[0].Value)) { r.Cells[6].Value = "↑ Bắc"; break; }
    Application.DoEvents();
    Snap(form, outDir, "pick1.png");
    object segView = t.GetField("segView", f).GetValue(form);
    segView.GetType().GetProperty("SelectedIndex").SetValue(segView, 1, null); Application.DoEvents();
    Snap(form, outDir, "pick3d.png");
    Console.WriteLine("pickMode sau 3D=" + cv.GetType().GetField("PickMode").GetValue(cv));
    // V147: về 2D, bấm thẳng đầu trục đứng có cút trên mặt bằng -> bỏ cút; bấm lần nữa -> sinh lại
    segView.GetType().GetProperty("SelectedIndex").SetValue(segView, 0, null); Application.DoEvents();
    System.Collections.IList ends = (System.Collections.IList)net.GetType().GetField("Ends").GetValue(net);
    object en0 = null; foreach (object en in ends) if ((bool)en.GetType().GetField("Tick").GetValue(en) && (bool)en.GetType().GetField("Elbow").GetValue(en)) { en0 = en; break; }
    if (en0 != null)
    {
      object nd = en0.GetType().GetField("N").GetValue(en0); object gpt = nd.GetType().GetField("P").GetValue(nd);
      PointF sp = (PointF)cv.GetType().GetMethod("S", f).Invoke(cv, new object[] { gpt });
      MouseEventArgs me = new MouseEventArgs(MouseButtons.Left, 1, (int)sp.X, (int)sp.Y, 0);
      MethodInfo md = cv.GetType().GetMethod("OnMouseDown", f), mu = cv.GetType().GetMethod("OnMouseUp", f);
      md.Invoke(cv, new object[] { me }); mu.Invoke(cv, new object[] { me }); Application.DoEvents();
      Console.WriteLine("V147 bam dau truc -> Elbow=" + en0.GetType().GetField("Elbow").GetValue(en0) + " (mong False), dong dang chon=" + (ge.CurrentRow == null ? -1 : ge.CurrentRow.Index));
      Snap(form, outDir, "elbow_off.png");
      md.Invoke(cv, new object[] { me }); mu.Invoke(cv, new object[] { me }); Application.DoEvents();
      Console.WriteLine("V147 bam lan 2 -> Elbow=" + en0.GetType().GetField("Elbow").GetValue(en0) + " (mong True)");
    }
    // V147: bảng Đầu ống chọn 3 dòng trục đứng, bấm ô Cút dòng giữa -> bỏ cút cả 3, vùng chọn giữ nguyên sau khi bảng dựng lại
    List<int> tk = new List<int>(); foreach (DataGridViewRow r in ge.Rows) if (Convert.ToBoolean(r.Cells[0].Value) && Convert.ToBoolean(r.Cells[5].Value)) tk.Add(r.Index);
    if (tk.Count >= 3)
    {
      ge.CurrentCell = ge.Rows[tk[0]].Cells[1]; ge.Rows[tk[1]].Selected = true; ge.Rows[tk[2]].Selected = true;
      Rectangle rc = ge.GetCellDisplayRectangle(5, tk[1], false);
      IntPtr lp = (IntPtr)(((rc.Y + rc.Height / 2) << 16) | (rc.X + rc.Width / 2));
      SendMessage(ge.Handle, 0x0201, (IntPtr)1, lp); SendMessage(ge.Handle, 0x0202, IntPtr.Zero, lp);
      for (int i = 0; i < 3; i++) Application.DoEvents();
      int off = 0; foreach (int i in tk.Take(3)) if (!Convert.ToBoolean(ge.Rows[i].Cells[5].Value)) off++;
      Console.WriteLine("V147 bang Dau ong: bo cut " + off + "/3, dang chon " + ge.SelectedRows.Count + " dong");
      Snap(form, outDir, "grid_multi.png");
    }
    foreach (string ln in ((string)svc.GetMethod("Describe").Invoke(null, new object[] { net })).Split('\n')) if (ln.StartsWith("DAU") && ln.Contains("tick=True")) Console.WriteLine(ln.Trim());
    foreach (string g in new[] { "gridMap", "gridRuns", "gridEnds", "gridWarn" }) { DataGridView dg = (DataGridView)t.GetField(g, f).GetValue(form); Console.WriteLine(g + " rows=" + dg.Rows.Count + " cols=" + string.Join(",", dg.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText + ":" + c.Width).ToArray())); }
    Console.WriteLine("status=" + ((Label)t.GetField("lblStatus", f).GetValue(form)).Text);
    form.Close(); return 0;
  }
  static void Snap(Form form, string dir, string name) { using (Bitmap bmp = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height)); bmp.Save(System.IO.Path.Combine(dir, name), ImageFormat.Png); } }
  static T Id<T>(T p) { return p; }
}
