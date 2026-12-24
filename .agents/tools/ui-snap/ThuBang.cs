using System; using System.Drawing; using System.Reflection; using System.Runtime.InteropServices; using System.Windows.Forms;
// Thử HDToolGridMulti ngoài Revit: chọn 3 dòng -> bấm ô tích dòng giữa (tích cả 3, giữ vùng chọn) -> phím cách (bỏ cả 3) -> menu chuột phải (đặt Size).
// Chạy: ThuBang.exe  (cạnh HDTOOL_KiemTra.dll)
static class ThuBang {
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
  [STAThread] static int Main() {
    System.Windows.Forms.Application.ThreadException += (s_, e_) => { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HDTOOL_Replay", "loi_giao_dien.txt"), System.AppDomain.CurrentDomain.FriendlyName + ": " + e_.Exception + "\r\n"); System.Environment.Exit(8); }; // loi thi ghi file va thoat ma 8, khong bat hop thoai len man hinh
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string n = new AssemblyName(e.Name).Name; string p = System.IO.Path.Combine(@"C:\Program Files\Autodesk\Revit 2024", n + ".dll"); return System.IO.File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    return Run();
  }
  static int fails;
  static void Ok(bool b, string what) { Console.WriteLine((b ? "[OK]   " : "[LOI]  ") + what); if (!b) fails++; }
  static bool Chk(DataGridView g, int r) { return Convert.ToBoolean(g.Rows[r].Cells[0].Value); }
  static int Run() {
    Assembly asm = Assembly.LoadFrom(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HDTOOL_KiemTra.dll"));
    Type gm = asm.GetType("HDTool.HDToolGridMulti");
    Form f = new Form(); f.Size = new Size(500, 400);
    DataGridView g = new DataGridView(); g.Dock = DockStyle.Fill; g.AllowUserToAddRows = false; g.RowHeadersVisible = false;
    g.SelectionMode = DataGridViewSelectionMode.FullRowSelect; g.MultiSelect = false;
    g.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Dựng" });
    g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "#", ReadOnly = true });
    DataGridViewComboBoxColumn cc = new DataGridViewComboBoxColumn { HeaderText = "Size" }; cc.Items.AddRange("d20", "d25", "d32"); g.Columns.Add(cc);
    for (int i = 0; i < 6; i++) { int r = g.Rows.Add(false, (i + 1).ToString(), "d20"); g.Rows[r].Tag = i; }
    g.Rows[5].Cells[0].ReadOnly = true;
    int changed = 0; g.CellValueChanged += (s, e) => changed++;
    f.Controls.Add(g);
    gm.GetMethod("Attach").Invoke(null, new object[] { g });
    f.Show(); Application.DoEvents();
    Ok(g.MultiSelect, "MultiSelect bật tự động");
    g.CurrentCell = g.Rows[1].Cells[1]; g.Rows[2].Selected = true; g.Rows[3].Selected = true; g.Rows[5].Selected = true;
    Rectangle rc = g.GetCellDisplayRectangle(0, 2, false);
    IntPtr lp = (IntPtr)(((rc.Y + rc.Height / 2) << 16) | (rc.X + rc.Width / 2));
    SendMessage(g.Handle, 0x0201, (IntPtr)1, lp); SendMessage(g.Handle, 0x0202, IntPtr.Zero, lp); Application.DoEvents();
    Ok(Chk(g, 1) && Chk(g, 2) && Chk(g, 3), "Bấm ô tích dòng 3 -> tích cả dòng 2,3,4");
    Ok(!Chk(g, 0) && !Chk(g, 4), "Dòng không chọn giữ nguyên");
    Ok(!Chk(g, 5), "Ô ReadOnly (dòng 6) không bị đổi");
    Ok(g.SelectedRows.Count == 4, "Vùng chọn giữ nguyên (" + g.SelectedRows.Count + " dòng)");
    Ok(changed == 3, "CellValueChanged bắn 3 lần (" + changed + ")");
    g.Focus(); SendMessage(g.Handle, 0x0100, (IntPtr)0x20, (IntPtr)1); SendMessage(g.Handle, 0x0102, (IntPtr)0x20, (IntPtr)1); SendMessage(g.Handle, 0x0101, (IntPtr)0x20, unchecked((IntPtr)0xC0000001)); Application.DoEvents();
    Ok(!Chk(g, 1) && !Chk(g, 2) && !Chk(g, 3), "Phím cách -> bỏ tích cả vùng (đã tích hết)");
    SendMessage(g.Handle, 0x0100, (IntPtr)0x20, (IntPtr)1); SendMessage(g.Handle, 0x0101, (IntPtr)0x20, unchecked((IntPtr)0xC0000001)); Application.DoEvents();
    Ok(Chk(g, 1) && Chk(g, 2) && Chk(g, 3), "Phím cách lần 2 -> tích cả vùng");
    // Bấm ô tích dòng KHÔNG nằm trong vùng chọn -> hành vi thường (chỉ dòng đó)
    rc = g.GetCellDisplayRectangle(0, 0, false); lp = (IntPtr)(((rc.Y + rc.Height / 2) << 16) | (rc.X + rc.Width / 2));
    SendMessage(g.Handle, 0x0201, (IntPtr)1, lp); SendMessage(g.Handle, 0x0202, IntPtr.Zero, lp); Application.DoEvents();
    Ok(g.SelectedRows.Count == 1 && g.SelectedRows[0].Index == 0, "Bấm dòng ngoài vùng -> chỉ chọn dòng đó");
    // Menu chuột phải: đặt Size cho vùng chọn
    g.ClearSelection(); g.Rows[2].Selected = true; g.Rows[4].Selected = true;
    ContextMenuStrip cm = g.ContextMenuStrip; Ok(cm != null, "Có menu chuột phải");
    MethodInfo op = gm.GetMethod("Menu_Opening", BindingFlags.NonPublic | BindingFlags.Instance);
    object inst = null; var tbl = gm.GetField("Map", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
    object[] args = { g, null }; tbl.GetType().GetMethod("TryGetValue").Invoke(tbl, args); inst = args[1];
    Cursor.Position = g.PointToScreen(new Point(5, g.Height - 5));
    op.Invoke(inst, new object[] { cm, new System.ComponentModel.CancelEventArgs() });
    string items = ""; foreach (ToolStripItem it in cm.Items) items += " | " + it.Text; Console.WriteLine("       Menu:" + items);
    ToolStripMenuItem sub = null; foreach (ToolStripItem it in cm.Items) if (it.Text.StartsWith("Đặt \"Size\"")) sub = (ToolStripMenuItem)it;
    Ok(sub != null && sub.Text.Contains("2 dòng"), "Menu 'Đặt Size cho 2 dòng đang chọn'");
    if (sub != null) { foreach (ToolStripItem it in sub.DropDownItems) if (it.Text == "d32") it.PerformClick(); Application.DoEvents(); }
    Ok((string)g.Rows[2].Cells[2].Value == "d32" && (string)g.Rows[4].Cells[2].Value == "d32" && (string)g.Rows[3].Cells[2].Value == "d20", "Đặt d32 cho dòng 3 và 5, dòng 4 giữ d20");
    f.Close();
    Console.WriteLine(fails == 0 ? "TAT CA DAT" : ("LOI: " + fails));
    return fails;
  }
}
