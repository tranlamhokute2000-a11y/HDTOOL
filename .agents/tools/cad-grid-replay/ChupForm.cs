using System; using System.Drawing; using System.Drawing.Imaging; using System.Reflection; using System.Windows.Forms; using System.IO; using HDTool;
// Dung form Dung Luoi Truc (khong can Revit), nap ket qua nhan dien tu cache.txt, chup anh kiem tra chu / bo cuc.
// Chay: ChupForm.exe <cache.txt> <thu muc ra>
static class ChupForm {
  [STAThread] static int Main(string[] a) {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string n = new AssemblyName(e.Name).Name; string p = Path.Combine(@"C:\Program Files\Autodesk\Revit 2024", n + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    try { return Run(a[0], a[1]); } catch (Exception ex) { File.WriteAllText(Path.Combine(a[1], "form_loi.txt"), ex.ToString()); return 1; }
  }
  static void Snap(Form f, string dir, string name) {
    Application.DoEvents();
    using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(dir, name), ImageFormat.Png); }
  }
  static int Run(string cache, string dir) {
    GridRawFile raw = CadGridService.ParseGridCache(cache);
    double u = CadGasService.UnitToMm(raw.InsUnits);
    CadGridResult res = CadGridService.Recognize(CadGridService.Flatten(raw, p => new GasP(p.X * u, p.Y * u), u));
    Type t = typeof(CadToGridForm); BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
    Form form = (Form)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
    foreach (FieldInfo fi in t.GetFields(f)) if (fi.DeclaringType == t && fi.Name != "_uidoc" && fi.FieldType.IsGenericType && fi.GetValue(form) == null && fi.FieldType.GetConstructor(Type.EmptyTypes) != null) fi.SetValue(form, Activator.CreateInstance(fi.FieldType));
    t.BaseType.GetConstructor(Type.EmptyTypes).Invoke(form, null);
    t.GetMethod("BuildUi", f).Invoke(form, null);
    ((ComboBox)t.GetField("cmbDup", f).GetValue(form)).SelectedIndex = 0;
    ((ComboBox)t.GetField("cmbCad", f).GetValue(form)).Items.Add("mau_luoi_truc.dwg"); ((ComboBox)t.GetField("cmbCad", f).GetValue(form)).SelectedIndex = 0;
    ((ComboBox)t.GetField("cmbType", f).GetValue(form)).Items.Add("6.5mm Bubble"); ((ComboBox)t.GetField("cmbType", f).GetValue(form)).SelectedIndex = 0;
    form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0);
    form.Show(); Application.DoEvents();
    t.GetField("_res", f).SetValue(form, res);
    ((Label)t.GetField("lblDiag", f).GetValue(form)).Text = "Dùng dữ liệu đã đọc (mau_luoi_truc.dwg)\nĐọc " + res.Segs + " nét, " + res.Circles + " vòng tròn, " + res.Dims + " DIM · nhận " + res.Bubbles + " bubble -> " + res.Systems.Count + " hệ lưới.\n- " + string.Join("\n- ", res.Notes.ToArray());
    t.GetMethod("FillSystems", f).Invoke(form, null);
    Snap(form, dir, "form_full.png");
    form.Size = new Size(1100, 720); Application.DoEvents(); Snap(form, dir, "form_small.png");
    ComboBox cs = (ComboBox)t.GetField("cmbSystem", f).GetValue(form);
    for (int i = 1; i < cs.Items.Count; i++) { form.Size = new Size(1280, 800); cs.SelectedIndex = i; Application.DoEvents(); Snap(form, dir, "form_he" + (i + 1) + ".png"); }
    form.Close();
    return 0;
  }
}
