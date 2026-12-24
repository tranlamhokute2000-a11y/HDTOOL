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
    /// <summary>Cửa sổ ảnh đã chụp kiểu WebView2 (V198): xem, render, lưu, chép. Ảnh thật giữ ở C#, trang chỉ nhận ảnh xem trước.</summary>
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

        /// <summary>Mở cửa sổ ảnh, s != null thì thêm ảnh vừa chụp vào danh sách.</summary>
        public static void Open(ViewShot s)
        {
            if (s != null) { s.Name = ViewShotStore.NextName(); s.Thumb = ViewShotThumb.Make(s.Shot); ViewShotStore.Shots.Add(s); }
            ViewShotWebForm w = _one as ViewShotWebForm;
            if (w == null || w.IsDisposed)
            {
                if (_one != null && !_one.IsDisposed) _one.Close(); // giao diện cũ: mở lại để thấy ảnh mới
                Func<Form> old = delegate { return new ViewShotForm(); };
                Form f = HDToolWeb.CreateForm(delegate { return new ViewShotWebForm(old); }, old);
                _one = f; f.FormClosed += delegate { if (_one == f) _one = null; };
            }
            else if (w.PageReady) w.Show(s ?? w._cur ?? ViewShotStore.Shots.LastOrDefault());
            else if (s != null) w._cur = s;
            HDToolModelessHost.ShowModeless(_one, ViewShotStore.Main);
        }

        protected ViewShotWebForm(Func<Form> old) : base("viewshot", "HDTOOL - Ảnh Đã Chụp", new Size(1240, 800), old)
        {
            MinimumSize = new Size(960, 620);
            _tick.Interval = 200; _tick.Tick += delegate { Progress(); };
        }

        protected override void Begin() { SendCfg(); Show(_cur ?? ViewShotStore.Shots.LastOrDefault()); }

        private int Key(ViewShot s)
        {
            foreach (KeyValuePair<int, ViewShot> p in _by) if (p.Value == s) return p.Key;
            _by[++_seq] = s; return _seq;
        }
        private ViewShot At(int i) { ViewShot s; return _by.TryGetValue(i, out s) && ViewShotStore.Shots.Contains(s) ? s : null; }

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

        /// <summary>Danh sách ảnh, ảnh đang xem và câu báo.</summary>
        private void SendShots(string msg, bool error)
        {
            List<object> l = new List<object>();
            foreach (ViewShot s in ViewShotStore.Shots) l.Add(O("i", Key(s), "n", s.Name, "v", s.ViewName, "r", s.Render != null, "can", s.Cam != null, "d3", s.Is3D, "t", s.Thumb == null ? "" : Jpg(s.Thumb, 320)));
            Post(O("t", "shots", "l", l, "cur", _cur == null ? null : (object)Key(_cur), "r", _ren, "run", _rtOf == null ? null : (object)Key(_rtOf), "m", msg, "er", error));
        }
        private void SendImage(Bitmap b) { Post(O("t", "img", "i", _cur == null ? null : (object)Key(_cur), "r", _ren, "src", b == null ? null : Jpg(b, 2560), "w", b == null ? 0 : b.Width, "h", b == null ? 0 : b.Height)); }
        private Bitmap Seen() { return _cur == null ? null : _ren ? _cur.Render : _cur.Shot; }

        private void Show(ViewShot s)
        {
            _cur = s; _ren = s != null && s.Render != null;
            SendShots(s == null ? "Chưa có ảnh. Bấm Chụp tiếp để chụp." : s.Render != null ? "Đã render xong. Bấm Lưu ảnh hoặc Chép ảnh." : s.Cam != null ? "Đã chụp xong. Bấm Render ảnh để làm đẹp thêm." : s.Why, false);
            SendImage(Seen());
        }

        // ---------- Lệnh từ trang ----------

        protected override void Command(string type, Dictionary<string, object> m)
        {
            ViewShot s = At(Int(m, "i"));
            switch (type)
            {
                case "pick": _cur = s; _ren = Yes(m, "r"); SendCfg(); SendImage(_ren && _rtOf == _cur && _cur != null ? null : Seen()); break;
                case "name": if (s != null) s.Name = Str(m, "n"); break;
                case "cfg": string k = Str(m, "k"); if (Array.IndexOf(new string[] { "RES", "STYLE", "HIDE", "ENGINE", "LIGHT", "QUALITY", "FORMAT" }, k) >= 0) ViewShotStore.Remember(k, Str(m, "v")); break;
                case "dir": string f = AskFolder(ViewShotStore.Folder(_cur)); if (f != null) { ViewShotStore.Remember("DIR", f); SendCfg(); } break;
                case "opendir": string d = ViewShotStore.Folder(_cur); Directory.CreateDirectory(d); OpenFolder(d); break;
                case "next": if (_rt == null) Close(); else WindowState = FormWindowState.Minimized; ShootMore(); break;
                case "copy": Bitmap c = Seen() ?? (_cur == null ? null : _cur.Shot); if (c == null) break; CopyImage(c); Tell("Đã chép ảnh. Dán vào Zalo, Word, Excel bằng Ctrl + V.", false); break;
                case "save": Save(); break;
                case "drop": Drop(s); break;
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
            Bitmap b = Seen() ?? (_cur == null ? null : _cur.Shot); if (b == null) return;
            try
            {
                string dir = ViewShotStore.Folder(_cur); Directory.CreateDirectory(dir);
                string p = ViewShotCalc.FreePath(dir, _cur.Name + (b == _cur.Render ? " render" : ""), ViewShotStore.MemInt("FORMAT", 0, 1) == 1 ? ".jpg" : ".png");
                ViewShotCalc.Save(b, p); Tell("Đã lưu " + Path.GetFileName(p) + ".", false);
            }
            catch (Exception ex) { Tell("Không lưu được: " + ex.Message, true); }
        }

        private void Drop(ViewShot s)
        {
            if (s == null || s == _rtOf) return;
            ViewShotStore.Shots.Remove(s); if (_sceneOf == s) { _scene = null; _sceneOf = null; }
            if (_cur == s) { _cur = null; SendImage(null); }
            foreach (Bitmap b in new Bitmap[] { s.Shot, s.Render, s.Thumb }) if (b != null) b.Dispose();
        }

        // ---------- Render ----------

        private void Go(ViewShot s)
        {
            if (_busy) return;
            if (ViewShotStore.MemInt("ENGINE", 0, 1) == 1) { RevitRender(s); return; }
            if (s.Cam == null) { Tell(s.Why, true); return; }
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
            if (err != null || sc == null) { End(); _ren = _cur != null && _cur.Render != null; SendShots("Chưa render được: " + err, true); SendImage(Seen()); return; }
            _scene = sc; _sceneOf = s; Run(s, sc);
        }

        private void Run(ViewShot s, RtScene sc)
        {
            RtRender rt = new RtRender(sc, s.Cam, s.Shot.Width, s.Shot.Height, Spp[ViewShotStore.MemInt("QUALITY", 1, 2)], ViewShotStore.MemInt("LIGHT", 0, 2));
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
                        Bitmap r0 = s.Render, t0 = s.Thumb; s.Render = b; s.Thumb = ViewShotThumb.Make(b); if (r0 != null) r0.Dispose(); if (t0 != null) t0.Dispose();
                        if (_cur == s) _ren = true;
                        SendShots((full ? "Render xong sau " : "Đã dừng sau ") + sec.ToString("0") + " giây. Bấm Lưu ảnh hoặc Chép ảnh.", false);
                        if (_cur == s) SendImage(Seen());
                    }
                    else { if (_cur == s) _ren = s.Render != null; SendShots(ex != null ? "Render lỗi: " + ex.Message : "Đã dừng render.", ex != null); if (_cur == s) SendImage(Seen()); }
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
            _gone = true; if (_rt != null) _rt.Cancel(); _tick.Stop(); _tick.Dispose(); _scene = null;
            base.OnFormClosed(e);
        }
    }
}
