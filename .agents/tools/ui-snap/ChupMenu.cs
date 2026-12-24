using System; using System.Drawing; using System.Drawing.Imaging; using System.Reflection; using System.Windows.Forms;
// Dựng Menu HDTOOL (HDToolMainForm, uidoc = null) ngoài Revit, chụp: tất cả (sáng), tìm "ong", 1 nhóm, cửa sổ hẹp, chế độ Tối.
// Chạy: ChupMenu.exe <thư mục ra>  (cạnh HDTOOL_KiemTra.dll; PATH có thư mục Revit 2024)
static class ChupMenu {
  [STAThread] static int Main(string[] a) {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string n = new AssemblyName(e.Name).Name; string p = System.IO.Path.Combine(@"C:\Program Files\Autodesk\Revit 2024", n + ".dll"); return System.IO.File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    return Run(a[0]);
  }
  static void Snap(Form f, string dir, string name) {
    Application.DoEvents();
    using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(System.IO.Path.Combine(dir, name), ImageFormat.Png); }
  }
  static int Run(string dir) {
    Assembly asm = Assembly.LoadFrom(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HDTOOL_KiemTra.dll"));
    Type th = asm.GetType("HDTool.HDToolTheme");
    th.GetMethod("SetDark").Invoke(null, new object[] { false });
    Type t = asm.GetType("HDTool.HDToolMainForm"); BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
    // Không gọi constructor (tham số UIDocument cần RevitAPIUI) -> dựng đối tượng trống, tạo các List/Dictionary, gọi constructor gốc + InitializeComponent
    Form form = (Form)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
    foreach (FieldInfo fi in t.GetFields(f)) if (fi.DeclaringType == t && fi.Name != "_uidoc" && fi.FieldType.IsGenericType && fi.GetValue(form) == null && fi.FieldType.GetConstructor(Type.EmptyTypes) != null) fi.SetValue(form, Activator.CreateInstance(fi.FieldType));
    t.GetField("_selGroup", f).SetValue(form, "all");
    t.GetField("_ver", f).SetValue(form, "");
    t.BaseType.GetConstructor(Type.EmptyTypes).Invoke(form, null);
    t.GetMethod("InitializeComponent", f).Invoke(form, null);
    form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0); form.TopMost = false;
    form.Show(); Application.DoEvents();
    Snap(form, dir, "menu_all.png");
    object sb = t.GetField("txtSearch", f).GetValue(form);
    TextBox box = (TextBox)sb.GetType().GetField("Box").GetValue(sb);
    box.Text = "ong"; Snap(form, dir, "menu_search.png");
    box.Text = "";
    object nav = t.GetField("sideNav", f).GetValue(form);
    System.Collections.IList items = (System.Collections.IList)nav.GetType().GetField("Items").GetValue(nav);
    object grp = null; foreach (object it in items) if ((string)it.GetType().GetField("Key").GetValue(it) == "duct") grp = it;
    Type ea = asm.GetType("HDTool.HDToolSidebarEventArgs");
    t.GetMethod("SideNav_ItemClick", f).Invoke(form, new object[] { nav, Activator.CreateInstance(ea, new object[] { grp }) });
    Snap(form, dir, "menu_group.png");
    object all = null; foreach (object it in items) if ((string)it.GetType().GetField("Key").GetValue(it) == "all") all = it;
    t.GetMethod("SideNav_ItemClick", f).Invoke(form, new object[] { nav, Activator.CreateInstance(ea, new object[] { all }) });
    form.Size = new Size(800, 560); Snap(form, dir, "menu_narrow.png");
    form.Size = new Size(1100, 760);
    th.GetMethod("SetDark").Invoke(null, new object[] { true });
    Snap(form, dir, "menu_dark.png");
    th.GetMethod("SetDark").Invoke(null, new object[] { false });
    Console.WriteLine("ok");
    form.Close();
    return 0;
  }
}
