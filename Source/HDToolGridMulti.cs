using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace HDTool
{
    /// <summary>
    /// Chọn nhiều ô kiểu Excel cho MỌI bảng DataGridView của HDTOOL (V147). Gắn tự động trong HDToolTheme (Skin -> DataGridView).
    /// - Shift + bấm: chọn dải từ ô đang đứng tới ô bấm. Ctrl + bấm: thêm / bớt từng dòng. Ctrl + A: chọn tất cả.
    /// - Bấm ô tích (checkbox) nằm trong vùng đang chọn nhiều dòng: tích / bỏ tích CẢ vùng, vùng chọn được giữ nguyên.
    /// - Phím cách: tích / bỏ tích các dòng đang chọn (còn dòng chưa tích -> tích hết, đã tích hết -> bỏ hết).
    /// - Chuột phải (bảng chưa có menu riêng): Tích / Bỏ tích từng cột tích, Đặt giá trị cột chọn sẵn (ComboBox) cho các dòng đang chọn.
    /// Ô ReadOnly không bị đổi. Mỗi ô đổi -> sự kiện CellValueChanged như khi người dùng tự bấm.
    /// </summary>
    public sealed class HDToolGridMulti : NativeWindow
    {
        private static readonly ConditionalWeakTable<DataGridView, HDToolGridMulti> Map = new ConditionalWeakTable<DataGridView, HDToolGridMulti>();
        private static readonly Dictionary<Control, Action> Pending = new Dictionary<Control, Action>();

        private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_CHAR = 0x0102, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_LBUTTONDBLCLK = 0x0203;
        private readonly DataGridView _g;
        private bool _eatUp, _eatChar, _spaceHeld;

        public static void Attach(DataGridView g)
        {
            if (g == null || g.IsDisposed) return;
            HDToolGridMulti m;
            if (Map.TryGetValue(g, out m)) return;
            Map.Add(g, new HDToolGridMulti(g));
        }

        /// <summary>Gộp nhiều lần làm mới bảng (mỗi ô đổi 1 lần) thành 1 lần chạy sau cùng — dùng thay cho BeginInvoke(FillTables).</summary>
        public static void Defer(Control owner, Action a)
        {
            if (owner == null || owner.IsDisposed || a == null) return;
            bool queued = Pending.ContainsKey(owner);
            Pending[owner] = a;
            if (queued) return;
            try
            {
                owner.BeginInvoke((MethodInvoker)delegate
                {
                    Action run;
                    if (!Pending.TryGetValue(owner, out run)) return;
                    Pending.Remove(owner);
                    if (!owner.IsDisposed) run();
                });
            }
            catch { Pending.Remove(owner); }
        }

        private HDToolGridMulti(DataGridView g)
        {
            _g = g;
            try { g.MultiSelect = true; } catch { }
            if (g.IsHandleCreated) AssignHandle(g.Handle);
            g.HandleCreated += delegate { if (Handle == IntPtr.Zero) AssignHandle(_g.Handle); };
            g.HandleDestroyed += delegate { if (Handle != IntPtr.Zero) ReleaseHandle(); };
            if (g.ContextMenuStrip == null)
            {
                ContextMenuStrip cm = new ContextMenuStrip();
                cm.Opening += Menu_Opening;
                g.ContextMenuStrip = cm;
                try { HDToolTheme.StyleToolStrip(cm); } catch { }
                g.Disposed += delegate { cm.Dispose(); };
            }
        }

        // ============================== Bàn phím / chuột ==============================
        protected override void WndProc(ref Message m)
        {
            try
            {
                switch (m.Msg)
                {
                    case WM_LBUTTONDOWN:
                    case WM_LBUTTONDBLCLK:
                        if (LeftDown(m.LParam)) { _eatUp = true; return; }
                        break;
                    case WM_LBUTTONUP:
                        if (_eatUp) { _eatUp = false; return; }
                        break;
                    case WM_KEYDOWN:
                        if ((long)m.WParam == 0x20)
                        {
                            if (_spaceHeld && ((m.LParam.ToInt64() & 0x40000000) != 0)) { _eatChar = true; return; }   // giữ phím: không bật / tắt liên tục
                            if (Space()) { _eatChar = true; _spaceHeld = true; return; }
                        }
                        break;
                    case WM_KEYUP:
                        if ((long)m.WParam == 0x20 && _spaceHeld) { _spaceHeld = false; return; }
                        break;
                    case WM_CHAR:
                        if (_eatChar && (long)m.WParam == 0x20) { _eatChar = false; return; }
                        break;
                }
            }
            catch { }
            base.WndProc(ref m);
        }

        private bool LeftDown(IntPtr lp)
        {
            long v = lp.ToInt64();
            int x = (short)(v & 0xFFFF), y = (short)((v >> 16) & 0xFFFF);
            DataGridView.HitTestInfo hit = _g.HitTest(x, y);
            if (hit.Type != DataGridViewHitTestType.Cell || hit.RowIndex < 0 || hit.ColumnIndex < 0) return false;
            DataGridViewCell cell = _g.Rows[hit.RowIndex].Cells[hit.ColumnIndex];
            bool isCheck = cell is DataGridViewCheckBoxCell;
            Keys mod = Control.ModifierKeys;
            bool shift = (mod & Keys.Shift) != 0, ctrl = (mod & Keys.Control) != 0;
            if (shift || ctrl)
            {
                // Ô tích / ô chọn sẵn / bảng gõ ngay khi vào ô: tự chọn vùng, không tích, không mở ô sửa
                if (!(isCheck || cell is DataGridViewComboBoxCell || _g.EditMode == DataGridViewEditMode.EditOnEnter)) return false;
                if (!_g.Focused) _g.Focus();
                SelectByModifier(hit.RowIndex, hit.ColumnIndex, shift, ctrl);
                return true;
            }
            if (!isCheck || cell.ReadOnly) return false;
            List<DataGridViewRow> rows = SelectedRows();
            if (rows.Count < 2 || !rows.Contains(cell.OwningRow)) return false;
            if (!_g.Focused) _g.Focus();
            SetCheck(rows, hit.ColumnIndex, !IsChecked(cell));
            return true;
        }

        private bool Space()
        {
            if (Control.ModifierKeys != Keys.None) return false;
            DataGridViewCell cur = _g.CurrentCell;
            if (_g.IsCurrentCellInEditMode && !(cur is DataGridViewCheckBoxCell)) return false;
            int col = cur is DataGridViewCheckBoxCell ? cur.ColumnIndex : CheckColumns().Select(c => c.Index).DefaultIfEmpty(-1).First();
            if (col < 0) return false;
            List<DataGridViewRow> rows = SelectedRows();
            if (rows.Count == 0) return false;
            bool anyOff = rows.Any(r => !r.Cells[col].ReadOnly && !IsChecked(r.Cells[col]));
            SetCheck(rows, col, anyOff);
            return true;
        }

        private void SelectByModifier(int row, int col, bool shift, bool ctrl)
        {
            bool full = _g.SelectionMode == DataGridViewSelectionMode.FullRowSelect || _g.SelectionMode == DataGridViewSelectionMode.RowHeaderSelect;
            Point anchor = _g.CurrentCellAddress;
            if (anchor.Y < 0) { _g.CurrentCell = _g.Rows[row].Cells[col]; return; }
            if (shift)
            {
                if (!ctrl) _g.ClearSelection();
                int r0 = Math.Min(anchor.Y, row), r1 = Math.Max(anchor.Y, row);
                int c0 = Math.Min(Math.Max(anchor.X, 0), col), c1 = Math.Max(Math.Max(anchor.X, 0), col);
                for (int r = r0; r <= r1; r++)
                {
                    DataGridViewRow gr = _g.Rows[r];
                    if (!gr.Visible) continue;
                    if (full) gr.Selected = true;
                    else for (int c = c0; c <= c1; c++) if (_g.Columns[c].Visible) gr.Cells[c].Selected = true;
                }
            }
            else
            {
                if (full) _g.Rows[row].Selected = !_g.Rows[row].Selected;
                else _g.Rows[row].Cells[col].Selected = !_g.Rows[row].Cells[col].Selected;
            }
        }

        // ============================== Tích / đặt giá trị hàng loạt ==============================
        private List<DataGridViewRow> SelectedRows()
        {
            HashSet<DataGridViewRow> set = new HashSet<DataGridViewRow>();
            foreach (DataGridViewRow r in _g.SelectedRows) set.Add(r);
            foreach (DataGridViewCell c in _g.SelectedCells) if (c.RowIndex >= 0) set.Add(c.OwningRow);
            return set.Where(r => r.Index >= 0 && r.Visible).OrderBy(r => r.Index).ToList();
        }

        private IEnumerable<DataGridViewColumn> CheckColumns()
        {
            return _g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && !c.ReadOnly && c is DataGridViewCheckBoxColumn).OrderBy(c => c.DisplayIndex);
        }

        private IEnumerable<DataGridViewComboBoxColumn> ComboColumns()
        {
            return _g.Columns.OfType<DataGridViewComboBoxColumn>().Where(c => c.Visible && !c.ReadOnly && c.DataSource == null).OrderBy(c => c.DisplayIndex);
        }

        private static bool IsChecked(DataGridViewCell cell)
        {
            object o = cell.Value;
            DataGridViewCheckBoxCell cb = cell as DataGridViewCheckBoxCell;
            if (cb != null && cb.TrueValue != null) return Equals(o, cb.TrueValue);
            if (o is bool) return (bool)o;
            if (o is CheckState) return (CheckState)o == CheckState.Checked;
            if (o == null || o == DBNull.Value) return false;
            try { return Convert.ToBoolean(o); } catch { return false; }
        }

        private void SetCheck(List<DataGridViewRow> rows, int col, bool on)
        {
            SetValues(rows, col, delegate(DataGridViewCell c)
            {
                if (IsChecked(c) == on) return null;
                DataGridViewCheckBoxCell cb = c as DataGridViewCheckBoxCell;
                object tv = cb != null ? (on ? cb.TrueValue : cb.FalseValue) : null;
                if (tv != null) return tv;
                if (cb != null && cb.ThreeState) return on ? CheckState.Checked : CheckState.Unchecked;
                return on;
            });
        }

        /// <summary>Đặt giá trị cho cột col ở các dòng rows (bỏ ô ReadOnly), rồi giữ lại vùng đang chọn (kể cả khi form dựng lại bảng).</summary>
        private void SetValues(List<DataGridViewRow> rows, int col, Func<DataGridViewCell, object> valueOf)
        {
            if (rows.Count == 0) return;
            if (_g.IsCurrentCellInEditMode) { try { _g.EndEdit(); } catch { } }
            List<object> tags = rows.Select(r => r.Tag).ToList();
            List<int> idx = rows.Select(r => r.Index).ToList();
            foreach (DataGridViewRow r in rows)
            {
                if (r.DataGridView != _g || col >= r.Cells.Count) continue;
                DataGridViewCell c = r.Cells[col];
                if (c.ReadOnly) continue;
                object v = valueOf(c);
                if (v == null) continue;
                try { c.Value = v; } catch { }
            }
            _g.InvalidateColumn(col);
            try { _g.BeginInvoke((MethodInvoker)delegate { Reselect(tags, idx, col); }); } catch { }
        }

        private void Reselect(List<object> tags, List<int> idx, int col)
        {
            if (_g.IsDisposed || _g.Rows.Count == 0) return;
            List<DataGridViewRow> want = new List<DataGridViewRow>();
            bool byTag = tags.All(t => t != null);
            foreach (DataGridViewRow r in _g.Rows)
            {
                if (!r.Visible) continue;
                if (byTag ? tags.Any(t => Equals(t, r.Tag)) : idx.Contains(r.Index)) want.Add(r);
            }
            if (want.Count == 0) return;
            List<DataGridViewRow> now = SelectedRows();
            if (now.Count == want.Count && want.All(now.Contains)) return;
            bool full = _g.SelectionMode == DataGridViewSelectionMode.FullRowSelect || _g.SelectionMode == DataGridViewSelectionMode.RowHeaderSelect;
            DataGridViewCell first = want[0].Cells[Math.Min(col, want[0].Cells.Count - 1)];
            if (!first.Visible) first = want[0].Cells.Cast<DataGridViewCell>().FirstOrDefault(c => c.Visible);
            if (first == null) return;
            try { _g.CurrentCell = first; } catch { return; }
            foreach (DataGridViewRow r in want)
            {
                if (full) r.Selected = true;
                else if (col < r.Cells.Count) r.Cells[col].Selected = true;
            }
        }

        // ============================== Menu chuột phải ==============================
        private void Menu_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            ContextMenuStrip cm = (ContextMenuStrip)sender;
            cm.Items.Clear();
            List<DataGridViewColumn> checks = CheckColumns().ToList();
            List<DataGridViewComboBoxColumn> combos = ComboColumns().ToList();
            if (_g.Rows.Count == 0 || (checks.Count == 0 && combos.Count == 0)) { e.Cancel = true; return; }

            // Chuột phải vào dòng chưa chọn -> chọn dòng đó (như Excel)
            Point p = _g.PointToClient(Cursor.Position);
            DataGridView.HitTestInfo hit = _g.HitTest(p.X, p.Y);
            if (hit.Type == DataGridViewHitTestType.Cell && hit.RowIndex >= 0)
            {
                DataGridViewRow hr = _g.Rows[hit.RowIndex];
                if (!SelectedRows().Contains(hr)) { try { _g.CurrentCell = hr.Cells[hit.ColumnIndex]; } catch { } }
            }
            List<DataGridViewRow> rows = SelectedRows();
            int n = rows.Count;
            string tail = " cho " + n + " dòng đang chọn";

            foreach (DataGridViewColumn c in checks)
            {
                int ci = c.Index;
                string h = HeaderOf(c);
                ToolStripMenuItem on = new ToolStripMenuItem("Tích \"" + h + "\"" + tail);
                on.ShortcutKeyDisplayString = checks.Count == 1 || c == checks[0] ? "Phím cách" : "";
                on.Enabled = n > 0;
                on.Click += delegate { SetCheck(SelectedRows(), ci, true); };
                ToolStripMenuItem off = new ToolStripMenuItem("Bỏ tích \"" + h + "\"" + tail);
                off.Enabled = n > 0;
                off.Click += delegate { SetCheck(SelectedRows(), ci, false); };
                cm.Items.Add(on); cm.Items.Add(off);
            }
            foreach (DataGridViewComboBoxColumn c in combos)
            {
                int ci = c.Index;
                List<object> items = new List<object>();
                DataGridViewComboBoxCell cc = n > 0 && ci < rows[0].Cells.Count ? rows[0].Cells[ci] as DataGridViewComboBoxCell : null;
                foreach (object o in (cc != null && cc.Items.Count > 0 ? cc.Items : c.Items)) items.Add(o);
                if (items.Count == 0) continue;
                if (cm.Items.Count > 0) cm.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem sub = new ToolStripMenuItem("Đặt \"" + HeaderOf(c) + "\"" + tail);
                sub.Enabled = n > 0;
                foreach (object o in items.Take(60))
                {
                    object val = o;
                    ToolStripMenuItem it = new ToolStripMenuItem(Convert.ToString(o));
                    it.Click += delegate { SetValues(SelectedRows(), ci, delegate(DataGridViewCell cell) { return Equals(cell.Value, val) ? null : val; }); };
                    sub.DropDownItems.Add(it);
                }
                cm.Items.Add(sub);
            }
            cm.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem all = new ToolStripMenuItem("Chọn tất cả dòng");
            all.ShortcutKeyDisplayString = "Ctrl+A";
            all.Click += delegate { _g.SelectAll(); };
            ToolStripMenuItem none = new ToolStripMenuItem("Bỏ chọn");
            none.Enabled = n > 0;
            none.Click += delegate { _g.ClearSelection(); };
            ToolStripMenuItem tip = new ToolStripMenuItem("Shift + bấm: chọn dải · Ctrl + bấm: thêm / bớt dòng");
            tip.Enabled = false;
            cm.Items.Add(all); cm.Items.Add(none); cm.Items.Add(tip);
            try { HDToolTheme.StyleToolStrip(cm); } catch { }
        }

        private static string HeaderOf(DataGridViewColumn c)
        {
            string h = (c.HeaderText ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            return h.Length == 0 ? c.Name : h;
        }
    }
}
