using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Cửa sổ ảnh đã chụp kiểu WebView2 (V198): xem, render, lưu, chép; kho ảnh theo dự án (V200). Ảnh thật giữ ở C#, trang chỉ nhận ảnh xem trước.</summary>
    public class ViewShotWebForm : HDToolRevitWebForm
    {
        private static Form _one;
        private ViewShot _cur, _rtOf, _sceneOf;
        private bool _ren, _busy, _stopping, _gone;
        private RtRender _rt; private RtScene _scene; private DateTime _t0; private int _snap;
        private readonly Dictionary<int, ViewShot> _by = new Dictionary<int, ViewShot>();
        private readonly System.Windows.Forms.Timer _tick = new System.Windows.Forms.Timer();
        private static readonly int[] Spp = { 12, 40, 120 };
        private static int _seq;
        private ViewShotProject _p; private List<ViewShotDoc> _docs = new List<ViewShotDoc>(); private bool _chosen; private int _tok; private DateTime _asked;

        /// <summary>Mở cửa sổ ảnh, s != null thì thêm ảnh vừa chụp vào danh sách.</summary>
        public static void Open(ViewShot s)
        {
            if (s != null) ViewShotStore.Add(s);
            ViewShotWebForm w = _one as ViewShotWebForm;
            if (w == null || w.IsDisposed)
            {
                if (_one != null && !_one.IsDisposed) _one.Close(); // giao diện cũ: mở lại để thấy ảnh mới
                Func<Form> old = delegate { return new ViewShotForm(); };
                Form f = HDToolWeb.CreateForm(delegate { return new ViewShotWebForm(old); }, old);
                _one = f; f.FormClosed += delegate { if (_one == f) _one = null; };
            }
            else if (w.PageReady && s == null) { w._chosen = false; w.AskDocs(); }
            if (s != null) { w = _one as ViewShotWebForm; if (w != null) { w._cur = s; w._chosen = true; if (w.PageReady) w.Show(s); } }
            HDToolModelessHost.ShowModeless(_one, ViewShotStore.Main);
        }

        protected ViewShotWebForm(Func<Form> old) : base("viewshot", "HDTOOL - Ảnh Đã Chụp", new Size(1240, 800), old)
        {
            MinimumSize = new Size(960, 620);
            _tick.Interval = 200; _tick.Tick += delegate { Progress(); };
        }

        protected override void Begin()
        {
            ViewShotLib.Failed = delegate(string m) { Ui(delegate { Tell("Kho ảnh: " + m, true); }); }; ViewShotLib.Saved = delegate { Ui(SendKho); };
            List<ViewShotProject> l = ViewShotLib.Projects(); if (_cur == null && l.Count > 0) _cur = l[0].L[0];
            Show(_cur); AskDocs();
        }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (PageReady && (DateTime.Now - _asked).TotalSeconds > 2) AskDocs(); }

        // ---------- Dự án đang mở trong Revit ----------

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void AskDocs()
        {
            _asked = DateTime.Now; if (HDToolModelessHost.ExEvent == null) return;
            HDToolModelessHost.Run(app =>
            {
                List<ViewShotDoc> l = new List<ViewShotDoc>();
                try
                {
                    Autodesk.Revit.DB.Document a = app.ActiveUIDocument == null ? null : app.ActiveUIDocument.Document;
                    foreach (Autodesk.Revit.DB.Document d in app.Application.Documents) { if (d.IsLinked || d.IsFamilyDocument && !d.Equals(a)) continue; ViewShotDoc x = ViewShotLib.Who(d); x.Active = d.Equals(a); l.Add(x); }
                }
                catch (Exception ex) { HDToolWeb.Log("Kho ảnh, đọc dự án đang mở: " + ex.Message); }
                Ui(delegate { GotDocs(l); });
            });
        }

        /// <summary>Lần đầu mở: chuyển sang dự án đang làm việc, dự án đó chưa có ảnh thì để trống.</summary>
        protected void GotDocs(List<ViewShotDoc> l)
        {
            Func<List<ViewShotDoc>, string> sig = x => string.Join("|", x.Select(d => d.Name + "/" + d.Guid + (d.Active ? "*" : "")).ToArray());
            bool same = sig(l) == sig(_docs); _docs = l; ViewShotDoc a = l.FirstOrDefault(d => d.Active);
            if (!_chosen && a != null) { _chosen = true; ViewShotProject p = ViewShotLib.Find(a.Name, a.Guid, true); if (p != _p) { Pick(p); return; } }
            if (!same) { SendKho(); SendShots(null, false); }
        }
        private ViewShotDoc DocOf(ViewShotProject p) { return p == null ? null : _docs.FirstOrDefault(d => string.Equals(d.Name, p.Name, StringComparison.OrdinalIgnoreCase) && (d.Guid == p.Guid || d.Guid.Length == 0 || p.Guid.Length == 0)); }

        /// <summary>Dự án của ảnh còn đang mở (để render lại). File chưa lưu thì chỉ nhận đúng phiên đã chụp.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual bool IsOpen(ViewShot s)
        {
            if (s.Doc != null && s.Doc.IsValidObject) return true;
            ViewShotDoc d = DocOf(s.P); if (d == null || d.Unsaved || d.Doc == null || !d.Doc.IsValidObject) return false;
            s.Doc = d.Doc; return true;
        }

        private void Pick(ViewShotProject p) { _p = p; _cur = p.L.FirstOrDefault(); Show(_cur); }

        private int Key(ViewShot s)
        {
            foreach (KeyValuePair<int, ViewShot> p in _by) if (p.Value == s) return p.Key;
            _by[++_seq] = s; return _seq;
        }
        private ViewShot At(int i) { ViewShot s; return _by.TryGetValue(i, out s) && s.P != null && s.P.L.Contains(s) ? s : null; }

        // ---------- Gửi xuống trang ----------

        private void SendCfg()
        {
            Dictionary<string, object> c = O("dir", ViewShotStore.Folder(_cur));
            foreach (string k in new string[] { "RES", "STYLE", "ENGINE", "LIGHT", "FORMAT" }) c[k] = ViewShotStore.MemInt(k, 0, k == "STYLE" || k == "ENGINE" || k == "FORMAT" ? 1 : 2).ToString(Inv);
            c["QUALITY"] = ViewShotStore.MemInt("QUALITY", 1, 2).ToString(Inv); c["HIDE"] = ViewShotStore.Mem("HIDE", "1");
            Post(O("t", "cfg", "c", c));
        }

        private static string Jpg(Bitmap b, int max)
        {
            Bitmap o = b; double k = Math.Min(1, (double)max / b.Width);
            if (k < 1)
            {
                o = new Bitmap((int)(b.Width * k), (int)(b.Height * k), PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(b, 0, 0, o.Width, o.Height); }
            }
            try
            {
                using (MemoryStream s = new MemoryStream()) using (EncoderParameters p = new EncoderParameters(1))
                {
                    p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                    o.Save(s, ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid), p);
                    return "data:image/jpeg;base64," + Convert.ToBase64String(s.ToArray());
                }
            }
            finally { if (o != b) o.Dispose(); }
        }

        /// <summary>Tên dự án; trùng tên với dự án khác thì kèm số thứ tự như tên thư mục.</summary>
        private static string Title(ViewShotProject p) { System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(p.Key, @" \(\d+\)$"); return m.Success && !p.Name.EndsWith(m.Value) ? p.Name + m.Value : p.Name; }

        /// <summary>Danh sách dự án có ảnh + dự án đang xem.</summary>
        private void SendKho()
        {
            List<object> l = new List<object>(); List<ViewShotProject> a = ViewShotLib.Projects(); if (_p != null && !a.Contains(_p)) a.Insert(0, _p);
            foreach (ViewShotProject p in a.OrderByDescending(x => DocOf(x) != null)) l.Add(O("k", p.Key, "n", Title(p), "c", p.L.Count, "open", DocOf(p) != null));
            double mb = ViewShotLib.Size() / 1048576.0; string z = mb >= 1000 ? (mb / 1024).ToString("0.0", Inv).Replace('.', ',') + " GB" : Math.Ceiling(mb).ToString("0", Inv) + " MB";
            Post(O("t", "kho", "l", l, "p", _p == null ? null : _p.Key, "size", z, "dir", ViewShotLib.Root));
        }

        /// <summary>Ảnh của dự án đang xem, ảnh đang chọn và câu báo.</summary>
        private void SendShots(string msg, bool error)
        {
            List<object> l = new List<object>();
            if (_p != null) foreach (ViewShot s in _p.L)
            {
                bool op = IsOpen(s);
                l.Add(O("i", Key(s), "n", s.Name, "v", s.ViewName, "r", s.HasRender, "can", s.Cam != null && op, "op", op, "d3", s.Is3D, "why", WhyNot(s, op), "d", s.Time.ToString("yyyy-MM-dd HH:mm", Inv)));
            }
            Post(O("t", "shots", "l", l, "cur", _cur == null ? null : (object)Key(_cur), "r", _ren, "run", _rtOf == null ? null : (object)Key(_rtOf), "m", msg, "er", error));
        }
        private static string WhyNot(ViewShot s, bool op) { return !s.Is3D ? s.Why : !op ? "Mở lại dự án này trong Revit để render ảnh cũ." : s.Cam == null ? s.Why : ""; }

        private void SendImage(Bitmap b) { SendSrc(b == null ? null : Jpg(b, 2560), b == null ? 0 : b.Width, b == null ? 0 : b.Height); }
        private void SendSrc(string src, int w, int h) { Post(O("t", "img", "i", _cur == null ? null : (object)Key(_cur), "r", _ren, "src", src, "w", w, "h", h)); }

        /// <summary>Gửi ảnh đang xem. Ảnh cũ đọc từ kho ở luồng nền để Revit không khựng.</summary>
        private void SendSeen()
        {
            ViewShot s = _cur; bool r = _ren; int t = ++_tok; Trim();
            if (s == null || r && (!s.HasRender || _rtOf == s)) { SendImage(null); return; }
            Bitmap b = r ? s.Render : s.Shot; if (b != null) { SendImage(b); return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap x = null; string j = null; try { x = ViewShotLib.Read(s, r); if (x != null) j = Jpg(x, 2560); } catch (Exception ex) { HDToolWeb.Log("Kho ảnh: " + ex.Message); }
                Ui(delegate
                {
                    if (t != _tok) { if (x != null) x.Dispose(); return; }
                    if (j == null) { if (x != null) x.Dispose(); SendImage(null); Tell("Không đọc được ảnh này trong kho.", true); return; }
                    Bitmap o = r ? s.Render : s.Shot; if (o != null) x.Dispose(); else if (r) s.Render = x; else s.Shot = x;
                    o = r ? s.Render : s.Shot; SendSrc(j, o.Width, o.Height);
                });
            });
        }
        /// <summary>Chỉ giữ ảnh gốc đang xem / đang render trong bộ nhớ, ảnh khác đã có trong kho thì nhả ra.</summary>
        private void Trim()
        {
            foreach (ViewShot s in _by.Values)
            {
                if (s == _cur || s == _rtOf) continue;
                if (s.Shot != null && s.ShotOk) { s.Shot.Dispose(); s.Shot = null; }
                if (s.Render != null && s.RenderOk) { s.Render.Dispose(); s.Render = null; }
            }
        }
        /// <summary>Ảnh gốc để lưu / chép: bản render nếu cần và có, không thì ảnh chụp.</summary>
        private Bitmap Need(ViewShot s, bool render, out bool isRender)
        {
            isRender = render && s.HasRender && _rtOf != s;
            if (isRender) return s.Render ?? (s.Render = ViewShotLib.Read(s, true));
            return s.Shot ?? (s.Shot = ViewShotLib.Read(s, false));
        }

        private void Show(ViewShot s)
        {
            _cur = s; if (s != null) _p = s.P; _ren = s != null && s.HasRender; SendCfg(); SendKho();
            SendShots(s == null ? "Dự án này chưa có ảnh. Bấm Chụp tiếp để chụp." : s.Shot != null && !s.HasRender && s.Cam != null ? "Đã chụp và lưu vào kho. Bấm Render ảnh để làm đẹp thêm." : WhyNot(s, IsOpen(s)), false);
            SendSeen();
        }

        // ---------- Lệnh từ trang ----------

        protected override void Command(string type, Dictionary<string, object> m)
        {
            ViewShot s = At(Int(m, "i"));
            switch (type)
            {
                case "pick": _cur = s; _ren = Yes(m, "r"); _chosen = true; SendCfg(); SendSeen(); break;
                case "prj": ViewShotProject p = _p != null && _p.Key == Str(m, "k") ? _p : ViewShotLib.Projects().FirstOrDefault(x => x.Key == Str(m, "k")); if (p != null) { _chosen = true; Pick(p); } break;
                case "th": foreach (string q in Texts(m, "l")) { int n; ViewShot x = int.TryParse(q, out n) ? At(n) : null; byte[] j = x == null ? null : ViewShotLib.Thumb(x); if (j != null) Post(O("t", "th", "i", n, "src", "data:image/jpeg;base64," + Convert.ToBase64String(j))); } break;
                case "name": if (s != null) { s.Name = Str(m, "n"); ViewShotLib.SaveText(s); } break;
                case "cfg": string k = Str(m, "k"); if (Array.IndexOf(new string[] { "RES", "STYLE", "HIDE", "ENGINE", "LIGHT", "QUALITY", "FORMAT" }, k) >= 0) ViewShotStore.Remember(k, Str(m, "v")); break;
                case "dir": string f = AskFolder(ViewShotStore.Folder(_cur)); if (f != null) { ViewShotStore.Remember("DIR", f); SendCfg(); } break;
                case "opendir": string d = ViewShotStore.Folder(_cur); Directory.CreateDirectory(d); OpenFolder(d); break;
                case "next": if (_rt == null) Close(); else WindowState = FormWindowState.Minimized; ShootMore(); break;
                case "copy": if (s == null) s = _cur; bool isr; Bitmap c = s == null ? null : Need(s, Yes(m, "r"), out isr); if (c == null) { Tell("Không đọc được ảnh này trong kho.", true); break; } CopyImage(c); Trim(); Tell("Đã chép ảnh. Dán vào Zalo, Word, Excel bằng Ctrl + V.", false); break;
                case "save": Save(); break;
                case "drops": Drop(Some(m)); break;
                case "out": SaveMany(Some(m)); break;
                case "khodir": string kd = _p != null && Directory.Exists(_p.Dir) ? _p.Dir : ViewShotLib.Root; Directory.CreateDirectory(kd); OpenFolder(kd); break;
                case "go": if (s != null) Go(s); break;
                case "stop": if (_rt != null) { _stopping = true; _rt.Cancel(); } break;
            }
        }
        private void Tell(string s, bool error) { Post(O("t", "msg", "m", Clean(s), "er", error)); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual string AskFolder(string now)
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "Chọn thư mục lưu ảnh"; if (Directory.Exists(now)) d.SelectedPath = now;
                return d.ShowDialog(this) == DialogResult.OK ? d.SelectedPath : null;
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void OpenFolder(string d) { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + d + "\"")); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void CopyImage(Bitmap b) { Clipboard.SetImage(b); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void ShootMore() { ViewShotBar.Open(IntPtr.Zero); }

        private void Save()
        {
            if (_cur == null) return;
            try
            {
                bool r; Bitmap b = Need(_cur, _ren, out r); if (b == null) { Tell("Không đọc được ảnh này trong kho.", true); return; }
                string dir = ViewShotStore.Folder(_cur); Directory.CreateDirectory(dir);
                string p = ViewShotCalc.FreePath(dir, _cur.Name + (r ? " render" : ""), ViewShotStore.MemInt("FORMAT", 0, 1) == 1 ? ".jpg" : ".png");
                ViewShotCalc.Save(b, p); Tell("Đã lưu " + Path.GetFileName(p) + ".", false);
            }
            catch (Exception ex) { Tell("Không lưu được: " + ex.Message, true); }
        }

        private List<ViewShot> Some(Dictionary<string, object> m) { List<ViewShot> l = new List<ViewShot>(); foreach (string q in Texts(m, "l")) { int n; ViewShot s = int.TryParse(q, out n) ? At(n) : null; if (s != null) l.Add(s); } return l; }

        /// <summary>Lưu nhiều ảnh ra thư mục đã chọn: ảnh có bản render thì lưu bản render.</summary>
        private void SaveMany(List<ViewShot> l)
        {
            if (l.Count == 0) return;
            string dir = ViewShotStore.Folder(l[0]), ext = ViewShotStore.MemInt("FORMAT", 0, 1) == 1 ? ".jpg" : ".png"; string[] name = l.Select(s => s.Name).ToArray(); bool[] ren = l.Select(s => s.HasRender && s != _rtOf).ToArray();
            Tell("Đang lưu " + l.Count + " ảnh.", false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                int ok = 0; string err = null;
                try
                {
                    ViewShotLib.Flush(30000); Directory.CreateDirectory(dir);
                    for (int i = 0; i < l.Count; i++) try
                    {
                        string src = ViewShotLib.FileOf(l[i], ren[i]); if (src == null) { err = "không đọc được " + name[i] + "."; continue; }
                        string p = ViewShotCalc.FreePath(dir, name[i] + (ren[i] ? " render" : ""), ext);
                        if (ext == ".png") File.Copy(src, p); else using (Bitmap b = ViewShotLib.Read(l[i], ren[i])) ViewShotCalc.Save(b, p);
                        ok++;
                    }
                    catch (Exception ex) { err = ex.Message; }
                }
                catch (Exception ex) { err = ex.Message; }
                Ui(delegate { Tell("Đã lưu " + ok + " trong " + l.Count + " ảnh ra " + dir + "." + (err == null ? "" : " Lỗi: " + err), err != null); });
            });
        }

        private void Drop(List<ViewShot> l)
        {
            l.Remove(_rtOf); if (l.Count == 0) return;
            foreach (ViewShot s in l)
            {
                ViewShotStore.Shots.Remove(s); if (_sceneOf == s) { _scene = null; _sceneOf = null; }
                if (_cur == s) { _cur = null; ++_tok; }
                foreach (Bitmap b in new Bitmap[] { s.Shot, s.Render, s.Thumb }) if (b != null) b.Dispose();
                s.Shot = s.Render = s.Thumb = null;
            }
            ViewShotLib.Delete(l);
        }

        // ---------- Render ----------

        private void Go(ViewShot s)
        {
            if (_busy) return;
            if (ViewShotStore.MemInt("ENGINE", 0, 1) == 1) { if (IsOpen(s)) RevitRender(s); else Tell(WhyNot(s, false), true); return; }
            if (!IsOpen(s) || s.Cam == null) { Tell(WhyNot(s, IsOpen(s)), true); return; }
            _busy = true; _rtOf = s; _cur = s; _ren = true;
            SendShots("Đang lấy mô hình, Revit bận một chút.", false); SendImage(null);
            if (_scene != null && _sceneOf == s) { Run(s, _scene); return; }
            _scene = null; _sceneOf = null; GetScene(s);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void RevitRender(ViewShot s)
        {
            HDToolModelessHost.Run(app =>
            {
                string err; try { err = ViewShotService.OpenRevitRender(app, s); } catch (Exception ex) { err = ex.Message; }
                Ui(delegate { Tell(err ?? "Đã gọi hộp Render của Revit.", err != null); });
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void GetScene(ViewShot s)
        {
            HDToolModelessHost.Run(app =>
            {
                RtScene sc = null; string err = null, log = "";
                try { if (s.Doc == null || !s.Doc.IsValidObject) err = "Dự án của ảnh này đã đóng."; else sc = ViewShotService.Scene(s, out log); } catch (Exception ex) { err = ex.Message; log += "\r\n" + ex; }
                CadGasBuilder.WriteLog("ViewShot.log", DateTime.Now + "\r\n" + log);
                Ui(delegate { GotScene(s, sc, err); });
            });
        }

        protected void GotScene(ViewShot s, RtScene sc, string err)
        {
            if (err != null || sc == null) { End(); _ren = _cur != null && _cur.HasRender; SendShots("Chưa render được: " + err, true); SendSeen(); return; }
            _scene = sc; _sceneOf = s; Run(s, sc);
        }

        private void Run(ViewShot s, RtScene sc)
        {
            RtRender rt = new RtRender(sc, s.Cam, s.W, s.H, Spp[ViewShotStore.MemInt("QUALITY", 1, 2)], ViewShotStore.MemInt("LIGHT", 0, 2));
            _rt = rt; _t0 = DateTime.Now; _snap = 0; _stopping = false;
            Post(O("t", "prog", "p", 0, "m", "Đang render 0%")); Tell("Đang render, vẫn thao tác được trên bản vẽ.", false);
            rt.Done = delegate
            {
                Bitmap b = null; Exception ex = rt.Error;
                try { if (ex == null && !_gone && rt.Progress > .02) b = rt.Snapshot(true); } catch (Exception e2) { ex = e2; }
                Ui(delegate
                {
                    double sec = (DateTime.Now - _t0).TotalSeconds; bool full = !rt.Stopped; End();
                    if (b != null)
                    {
                        Bitmap r0 = s.Render, t0 = s.Thumb; s.Render = b; s.Thumb = ViewShotThumb.Make(b); if (r0 != null) r0.Dispose(); if (t0 != null) t0.Dispose(); ViewShotLib.SaveRender(s);
                        if (_cur == s) _ren = true; Post(O("t", "thx", "i", Key(s)));
                        SendShots((full ? "Render xong sau " : "Đã dừng sau ") + sec.ToString("0") + " giây, đã lưu vào kho.", false);
                        if (_cur == s) SendSeen();
                    }
                    else { if (_cur == s) _ren = s.HasRender; SendShots(ex != null ? "Render lỗi: " + ex.Message : "Đã dừng render.", ex != null); if (_cur == s) SendSeen(); }
                });
            };
            _tick.Start(); rt.Start();
        }

        private void End() { _tick.Stop(); _rt = null; _rtOf = null; _busy = false; }

        /// <summary>Báo tiến độ, thỉnh thoảng gửi ảnh đang chạy (tính trên luồng nền).</summary>
        private void Progress()
        {
            RtRender rt = _rt; if (rt == null) return;
            double p = rt.Progress, sec = (DateTime.Now - _t0).TotalSeconds;
            Post(O("t", "prog", "p", p, "m", _stopping ? "Đang dừng" : "Đang render " + (int)(p * 100) + "%" + (p > .06 && p < .99 ? ", còn khoảng " + Math.Max(1, (int)(sec / p - sec)) + " giây" : "")));
            if (p < .01 || p > .97 || sec < 1 || Interlocked.CompareExchange(ref _snap, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap b = null; try { b = rt.Snapshot(false); } catch { }
                Thread.Sleep(1200);
                Ui(delegate { if (b != null) { if (_rt == rt && _cur == _rtOf && _ren) SendImage(b); b.Dispose(); } });
                Interlocked.Exchange(ref _snap, 0);
            });
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _gone = true; ++_tok; ViewShotLib.Failed = null; ViewShotLib.Saved = null; if (_rt != null) _rt.Cancel(); _tick.Stop(); _tick.Dispose(); _scene = null; ViewShot k = _cur; _cur = null; ViewShot rk = _rtOf; _rtOf = null; Trim(); _cur = k; _rtOf = rk;
            base.OnFormClosed(e);
        }
    }
}
