using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Reflection; using System.Windows.Forms; using HDTool;
// Kiem tra cong cu Mo Lo Tuong / Dam ngoai Revit: phep tinh size lo + chup form. Chay: KiemTraLo.exe <thu muc ra>
static class KiemTraLo {
  [STAThread] static int Main(string[] a) {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(@"C:\Program Files\Autodesk\Revit 2024", new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    try { return Run(a[0]); } catch (Exception ex) { File.WriteAllText(Path.Combine(a[0], "loi.txt"), ex.ToString()); return 9; }
  }
  static List<string> o = new List<string>(); static int bad = 0;
  static void Eq(string what, string got, string want) { bool ok = got == want; if (!ok) bad++; o.Add((ok ? "OK   " : "SAI  ") + what + ": " + got + (ok ? "" : " (can " + want + ")")); }
  static OpeningHit Hit(string kind, string sz, bool round, double w, double h, double ins, bool beam, string host, double t, OpeningSource src, double z) {
    OpeningHit x = new OpeningHit(); x.Run = new OpeningRun { Uid = kind + sz + z, Kind = kind, SizeText = sz, Round = round, W = w, H = h, Ins = ins };
    x.Src = src; x.Beam = beam; x.HostName = host; x.HostUid = host + src.Name; x.T = t; x.HostIdText = "1234"; x.C = x.Cs = new double[] { 0, z * 10, z }; x.N = x.Ns = new double[] { 1, 0, 0 }; if (beam) x.BeamH = 600; return x;
  }
  static int Run(string dir) {
    Eq("500x300 ho 50/30", OpeningCalc.Size(false, 500, 300, 0, 200, 0, 0, 50, 30).Text, "600x360");
    Eq("D114 ho 25", OpeningCalc.Size(true, 114, 114, 0, 200, 0, 0, 25, 0).Text, "D164");
    Eq("500x300 bao on 25", OpeningCalc.Size(false, 500, 300, 25, 200, 0, 0, 50, 50).Text, "650x450");
    Eq("800x400 xien 30, bao on 25", OpeningCalc.Size(false, 800, 400, 25, 200, 30, 0, 50, 50).Text, "1197x550");
    Eq("D114 doc 2% tuong 250", OpeningCalc.Size(true, 114, 114, 0, 250, 0, .02, 25, 0).Text, "D169");
    OpeningSource s0 = new OpeningSource { Name = "File đang mở" }, s1 = new OpeningSource { Name = "KIEN TRUC.rvt", LinkInstUid = "a" }, s2 = new OpeningSource { Name = "KET CAU.rvt", LinkInstUid = "b" };
    OpeningConfig c = new OpeningConfig();
    List<OpeningHit> l = new List<OpeningHit>();
    l.Add(Hit("Ống gió", "500x300", false, 500, 300, 25, false, "Tường 200", 200, s0, 2950));
    OpeningHit q = Hit("Ống gió", "800x400", false, 800, 400, 25, false, "Tường 200", 200, s1, 2900); q.AngDeg = 30; l.Add(q);
    q = Hit("Ống nước", "DN100 (D114)", true, 114, 114, 0, false, "Vách 250", 250, s2, 2600); q.Slope = .02; l.Add(q);
    l.Add(Hit("Ống nước", "DN50 (D60)", true, 60, 60, 19, true, "Dầm 300x600", 300, s2, 3150));
    q = Hit("Ống gió", "400x250", false, 400, 250, 25, true, "Dầm 300x600", 300, s2, 3300); q.BeamDz = 40; l.Add(q);
    q = Hit("Ống nước", "DN80 (D90)", true, 90, 90, 0, false, "Tường 200", 200, s0, 2700); q.Block = "Ống chạy dọc trong tường"; l.Add(q);
    q = Hit("Máng cáp", "300x100", false, 300, 100, 0, false, "Tường 100", 100, s0, 3000); q.HasOld = true; q.OldW = 400; q.OldH = 200; q.OldC = new double[] { 30, 30000, 3000 }; l.Add(q);
    q = Hit("Máng cáp", "200x100", false, 200, 100, 0, false, "Tường 100", 100, s0, 3010); q.C = new double[] { 0, 30250, 3000 }; l.Add(q);
    OpeningCalc.MarkOverlaps(l, c);
    Eq("dam 1/3", OpeningCalc.Warn(l[4], OpeningCalc.Size(l[4], c)), "Lỗ cao hơn 1/3 dầm, cần kết cấu duyệt");
    Eq("dam ong nho", OpeningCalc.Warn(l[3], OpeningCalc.Size(l[3], c)), "");
    Eq("2 lo de nhau", OpeningCalc.Warn(l[7], OpeningCalc.Size(l[7], c)), "Lỗ đè lên lỗ bên cạnh");
    Eq("lo cu dung size (lech doc truc bo qua)", OpeningCalc.SameAsOld(l[6], OpeningCalc.Size(l[6], c)).ToString(), "True");
    c.Ox = 80; Eq("doi do ho -> cap nhat", OpeningCalc.SameAsOld(l[6], OpeningCalc.Size(l[6], c)).ToString(), "False");

    Type t = typeof(MepOpeningForm); BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
    Form form = (Form)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
    foreach (FieldInfo fi in t.GetFields(f)) if (fi.DeclaringType == t && fi.Name != "_uidoc" && fi.FieldType.IsGenericType && fi.GetValue(form) == null && fi.FieldType.GetConstructor(Type.EmptyTypes) != null) fi.SetValue(form, Activator.CreateInstance(fi.FieldType));
    t.BaseType.GetConstructor(Type.EmptyTypes).Invoke(form, null);
    t.GetMethod("BuildUi", f).Invoke(form, null); t.GetMethod("LoadChoices", f).Invoke(form, null);
    t.GetField("_srcs", f).SetValue(form, new List<OpeningSource> { s0, s1, s2 }); t.GetMethod("FillSources", f).Invoke(form, null);
    t.GetField("_hits", f).SetValue(form, l); t.GetField("_runs", f).SetValue(form, l.Select(x => x.Run).ToList()); t.GetField("_lvName", f).SetValue(form, "TẦNG 1");
    form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0); form.Show(); t.GetMethod("FillRows", f).Invoke(form, null);
    t.GetMethod("SetStatus", f).Invoke(form, new object[] { "Tìm thấy 8 chỗ xuyên. Kiểm tra bảng rồi bấm Tạo Lỗ.", false });
    DataGridView g = (DataGridView)t.GetField("grid", f).GetValue(form);
    Func<int, string> size = i => Convert.ToString(g.Rows[i].Cells[7].Value);
    TextBox ox = (TextBox)t.GetField("txtOx", f).GetValue(form); string keep = ox.Text; ox.Text = "50"; Eq("form: size dong 1", size(0), "650x450");
    g.Rows[0].Cells[5].Value = "70"; for (int i = 0; i < 5; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); } Eq("form: sua rieng 1 dong", size(0) + " " + size(1), "690x450 1197x550");
    ox.Text = "60"; Eq("form: doi so chung", size(0), "670x450"); ox.Text = keep;
    Eq("form: dong khoa khong tich", Convert.ToString(g.Rows[5].Cells[0].Value), "False");
    ((ComboBox)t.GetField("cmbLink", f).GetValue(form)).SelectedIndex = 1;
    Snap(form, dir, "form_full.png"); form.Size = new Size(1120, 720); Snap(form, dir, "form_small.png");
    using (Bitmap b = new Bitmap(96, 96)) using (Graphics gr = Graphics.FromImage(b)) { gr.Clear(Color.White); HDToolIcons3D.Draw(gr, "mepopening", new RectangleF(0, 0, 96, 96)); b.Save(Path.Combine(dir, "icon.png")); }
    // Ghep anh khung xem truoc cua tung loai ong
    int[] pick = { 0, 1, 2, 3, 6, 0 }; using (Bitmap all = new Bitmap(1500, 250 * 3)) { using (Graphics gr = Graphics.FromImage(all)) for (int i = 0; i < pick.Length; i++) using (MepOpeningCanvas cv = new MepOpeningCanvas()) {
      cv.Size = new Size(745, 245); cv.Hit = l[pick[i]]; if (i == 5) cv.Cfg = new OpeningConfig { Insulation = false }; cv.CreateControl(); using (Bitmap b = new Bitmap(745, 245)) { cv.DrawToBitmap(b, new Rectangle(0, 0, 745, 245)); gr.DrawImage(b, (i % 2) * 750, (i / 2) * 250); } } all.Save(Path.Combine(dir, "xemtruoc.png")); }
    form.Close();
    File.WriteAllLines(Path.Combine(dir, "ketqua.txt"), o.ToArray()); return bad;
  }
  static void Snap(Form f, string dir, string n) { Application.DoEvents(); using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(dir, n), ImageFormat.Png); } }
}
