using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Form = System.Windows.Forms.Form;

namespace HDTool
{
    /// <summary>Cửa sổ Mở Lỗ Tường, Dầm kiểu WebView2 (V198). Tìm chỗ xuyên, tính size, vẽ hình và tạo lỗ vẫn dùng phần cũ.</summary>
    public class OpeningWebForm : HDToolRevitWebForm
    {
        private List<ElementId> _ids = new List<ElementId>();
        protected List<OpeningRun> Runs = new List<OpeningRun>();
        protected List<OpeningHit> Hits = new List<OpeningHit>();
        protected List<OpeningSource> Sources = new List<OpeningSource>();
        protected string Level = "cao độ 0 của dự án";
        private readonly HashSet<string> _off = new HashSet<string>();
        private readonly OpeningConfig _cfg = new OpeningConfig();
        private bool _wall = true, _beam = true, _picked;
        private MepOpeningCanvas _canvas;

        public static void Open(UIDocument uidoc, IntPtr hwnd)
        {
            Func<Form> old = delegate { return new MepOpeningForm(uidoc); };
            OpenOne("opening", hwnd, delegate { return new OpeningWebForm(old); }, old);
        }

        protected OpeningWebForm(Func<Form> old) : base("opening", "HDTOOL - Mở Lỗ Tường, Dầm", new Size(1280, 820), old) { MinimumSize = new Size(960, 620); }

        // ---------- Lựa chọn, nhớ chung với cửa sổ cũ (MepOpening.txt) ----------

        private static string MemPath { get { return Path.Combine(HDToolWeb.MemDir, "MepOpening.txt"); } }

        private static Dictionary<string, string> Mem()
        {
            Dictionary<string, string> m = new Dictionary<string, string>();
            try { if (File.Exists(MemPath)) foreach (string l in File.ReadAllLines(MemPath)) { int i = l.IndexOf('='); if (i > 0) m[l.Substring(0, i)] = l.Substring(i + 1); } } catch { }
            return m;
        }
        private static string Mem(string k, string def) { string v; return Mem().TryGetValue(k, out v) ? v : def; }
        private static void Remember(string k, string v)
        {
            try
            {
                Dictionary<string, string> m = Mem(); m[k] = v ?? "";
                Directory.CreateDirectory(HDToolWeb.MemDir);
                File.WriteAllLines(MemPath, m.Select(x => x.Key + "=" + x.Value).ToArray(), System.Text.Encoding.UTF8);
            }
            catch { }
        }
        private static double Gap(string k, double def) { double v; return Num(Mem(k, ""), out v) && v >= 0 && v <= 2000 ? v : def; }

        protected override void Begin()
        {
            _cfg.Ox = Gap("OX", 50); _cfg.Oy = Gap("OY", 50); _cfg.Or = Gap("OR", 25);
            _cfg.Insulation = Mem("INS", "1") != "0"; _wall = Mem("WALL", "1") != "0"; _beam = Mem("BEAM", "1") != "0"; _cfg.CutLink = Mem("LINK", "0") == "1";
            _off.Clear(); foreach (string s in Mem("SRCOFF", "").Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries)) _off.Add(s);
            Post(O("t", "cfg", "ox", Txt(_cfg.Ox).Replace('.', ','), "oy", Txt(_cfg.Oy).Replace('.', ','), "or", Txt(_cfg.Or).Replace('.', ','), "ins", _cfg.Insulation, "wall", _wall, "beam", _beam, "link", _cfg.CutLink ? 1 : 0));
            Load();
        }
        protected override void Reopen() { Load(); }

        protected override void Command(string type, Dictionary<string, object> m)
        {
            switch (type)
            {
                case "cfg": Set(Str(m, "k"), Str(m, "v")); break;
                case "src":
                    string n = Str(m, "n");
                    if (Yes(m, "on")) _off.Remove(n); else _off.Add(n);
                    Remember("SRCOFF", string.Join("|", _off.ToArray())); SendData(null, false); break;
                case "tick": bool on = Yes(m, "v"); foreach (OpeningHit h in Find(Texts(m, "ids"))) h.Check = on; break;
                case "edit":
                    double v; if (!Num(Str(m, "v"), out v) || v < 0 || v > 2000) break;
                    foreach (OpeningHit h in Find(Texts(m, "ids"))) if (Str(m, "k") == "ox") h.OxOv = v; else if (!h.Run.Round) h.OyOv = v;
                    SendData(null, false); break;
                case "row": Picture(Str(m, "i"), Int(m, "w"), Int(m, "h"), Str(m, "s")); break;
                case "zoom": if (!Busy) { OpeningHit z = Hits.Find(h => h.BoxKey == Str(m, "i")); if (z != null) Zoom(z); } break;
                case "scan": if (!Busy) { Busy = true; Scan(Yes(m, "pick")); } break;
                case "build":
                case "yes":
                    if (Busy) break;
                    List<OpeningHit> l = Shown().Where(h => IsChecked(h, OpeningCalc.Size(h, _cfg))).ToList();
                    if (l.Count == 0) { Say("Chưa tích chỗ nào.", true); break; }
                    Busy = true; Make(l, _cfg, type == "yes"); break;
            }
        }

        private void Set(string k, string v)
        {
            double d;
            if (k == "ox" || k == "oy" || k == "or")
            {
                if (!Num(v, out d) || d < 0 || d > 2000) return;
                if (k == "ox") _cfg.Ox = d; else if (k == "oy") _cfg.Oy = d; else _cfg.Or = d;
                foreach (OpeningHit h in Hits) if (h.Run.Round == (k == "or")) { if (k == "oy") h.OyOv = null; else h.OxOv = null; } // số chung đổi thì bỏ số sửa riêng
                Remember(k.ToUpperInvariant(), v);
            }
            else
            {
                bool b = v == "1";
                if (k == "ins") _cfg.Insulation = b; else if (k == "wall") _wall = b; else if (k == "beam") _beam = b; else if (k == "link") _cfg.CutLink = b; else return;
                Remember(k.ToUpperInvariant(), b ? "1" : "0");
            }
            SendData(null, false);
        }

        // ---------- Bảng ----------

        private List<OpeningHit> Find(List<string> keys) { HashSet<string> s = new HashSet<string>(keys); return Hits.Where(h => h.Block.Length == 0 && s.Contains(h.BoxKey)).ToList(); }
        private List<OpeningHit> Shown() { return Hits.Where(h => (h.Beam ? _beam : _wall) && !_off.Contains(h.Src.Name)).ToList(); }
        private static bool IsChecked(OpeningHit h, OpeningSize s)
        {
            if (h.Block.Length > 0) return false;
            return h.Check ?? (OpeningCalc.Warn(h, s).Length == 0 && !OpeningCalc.SameAsOld(h, s));
        }

        /// <summary>Gửi lại bảng theo lựa chọn hiện tại. free: xong việc, mở khóa trang.</summary>
        protected void SendData(string msg, bool error, bool free = false)
        {
            List<OpeningHit> list = Shown(); OpeningCalc.MarkOverlaps(list, _cfg);
            List<object> rows = new List<object>();
            foreach (OpeningHit h in list)
            {
                OpeningSize s = OpeningCalc.Size(h, _cfg); string w = OpeningCalc.Warn(h, s);
                bool blk = h.Block.Length > 0, bad = h.Result.Length > 0 && !h.ResultOk, good = !bad && OpeningCalc.SameAsOld(h, s);
                string st = bad ? h.Result : good ? (h.Result.Length > 0 ? h.Result : "Đã có lỗ đúng size") : w.Length > 0 ? w : h.HasOld ? "Cập nhật lỗ cũ" : !h.Src.IsLink ? "Cắt trực tiếp" : _cfg.CutLink ? "Sẽ cắt vào file link" : "Đặt khối lỗ chờ";
                rows.Add(O("i", h.BoxKey, "kind", h.Run.Kind, "size", h.Run.SizeText, "host", h.HostName, "tip", h.HostType + ", Id " + h.HostIdText, "at", h.Src.Name, "rd", h.Run.Round, "blk", blk,
                    "ox", blk ? "" : OpeningSize.R(s.Ox), "oy", blk || s.Round ? "" : OpeningSize.R(s.Oy), "w", blk ? "" : s.Text, "bot", blk ? "" : MepOpeningBuilder.Signed(h.C[2] - h.LevelZ - s.H / 2),
                    "st", st, "k", bad ? "bad" : good ? "ok" : w.Length > 0 ? "warn" : "new", "c", IsChecked(h, s)));
            }
            string scan = Runs.Count == 0 ? "Chưa quét ống." : string.Format("Đã lấy {0} ống: {1} ống gió, {2} ống nước, {3} máng cáp.", Runs.Count, Runs.Count(r => r.Kind == "Ống gió"), Runs.Count(r => r.Kind == "Ống nước"), Runs.Count(r => r.Kind == "Máng cáp"));
            if (free) Busy = false;
            Post(O("t", "data", "rows", rows, "src", Sources.Select(s => (object)O("n", s.Name, "link", s.IsLink, "on", !_off.Contains(s.Name))).ToList(), "scan", scan, "lv", Level, "free", free, "msg", msg == null ? null : Clean(msg), "er", error));
        }

        private void Picture(string key, int w, int h, string scale)
        {
            OpeningHit x = Hits.Find(y => y.BoxKey == key); double k;
            if (x == null || w < 120 || h < 110) { Post(O("t", "pic", "i", key, "m", "Quét ống để xem trước lỗ.")); return; }
            if (x.Block.Length > 0) { Post(O("t", "pic", "i", key, "m", x.Block + ", không tạo lỗ.")); return; }
            if (!Num(scale, out k)) k = 1;
            if (_canvas == null) _canvas = new MepOpeningCanvas();
            using (Bitmap b = _canvas.Render(x, _cfg, Math.Min(w, 2400), Math.Min(h, 1400), (float)Math.Max(1, Math.Min(2, k)))) using (MemoryStream s = new MemoryStream())
            {
                b.Save(s, System.Drawing.Imaging.ImageFormat.Png);
                Post(O("t", "pic", "i", key, "img", "data:image/png;base64," + Convert.ToBase64String(s.ToArray())));
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { if (_canvas != null) { _canvas.Dispose(); _canvas = null; } base.OnFormClosed(e); }

        // ---------- Phần chạy trong Revit ----------

        private class RunFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) { return MepOpeningService.IsRun(e); }
            public bool AllowReference(Reference r, XYZ p) { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Load()
        {
            Do(true, delegate(UIApplication app, UIDocument u)
            {
                if (Doc == null || !Doc.IsValidObject || !Doc.Equals(u.Document)) { Doc = u.Document; _ids.Clear(); Runs.Clear(); Hits.Clear(); }
                Sources = MepOpeningService.Sources(Doc);
                SendData(Hits.Count == 0 ? "Bấm Quét chọn ống, hoặc chọn sẵn ống trên Revit rồi bấm." : null, false, true);
            });
        }

        /// <summary>Tìm lại chỗ xuyên với các ống đang chọn. keep: giữ kết quả, số sửa riêng của lần trước.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void FindNow(UIDocument u, List<OpeningHit> keep)
        {
            List<string> log = new List<string>();
            Sources = MepOpeningService.Sources(Doc);
            Runs = MepOpeningService.ReadRuns(Doc, _ids);
            Level l = null; try { l = u.ActiveView != null ? u.ActiveView.GenLevel : null; } catch { }
            Level = l == null ? "cao độ 0 của dự án" : l.Name;
            Hits = MepOpeningService.Find(Doc, Runs, Sources, l == null ? 0 : l.ProjectElevation * MepOpeningService.F, log);
            if (keep != null) foreach (OpeningHit h in Hits)
            {
                OpeningHit o = keep.FirstOrDefault(x => x.BoxKey == h.BoxKey); if (o == null) continue;
                h.OxOv = o.OxOv; h.OyOv = o.OyOv; h.Check = o.Check; h.Result = o.Result; h.ResultOk = o.ResultOk;
            }
            if (log.Count > 0) CadGasBuilder.WriteLog("MepOpening_scan.log", string.Join("\r\n", log.ToArray()));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Scan(bool pick)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                List<ElementId> ids;
                if (pick)
                {
                    ids = u.Selection.GetElementIds().Where(i => MepOpeningService.IsRun(Doc.GetElement(i))).ToList();
                    if (ids.Count == 0 || _picked) // lần sau luôn cho quét lại, không dùng ống tool đang tô sáng
                        Aside(delegate { ids = u.Selection.PickObjects(ObjectType.Element, new RunFilter(), "HDTOOL: quét chọn ống gió, ống nước, máng cáp rồi bấm Finish").Select(r => r.ElementId).ToList(); });
                }
                else ids = new FilteredElementCollector(Doc, u.ActiveView.Id).WhereElementIsNotElementType().WherePasses(new ElementMulticategoryFilter(new List<BuiltInCategory> { BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_CableTray })).ToElementIds().ToList();
                if (ids.Count == 0) { Say("Không có ống gió, ống nước, máng cáp nào được chọn.", true); return; }
                _ids = ids; _picked = true;
                FindNow(u, null);
                SendData(Hits.Count > 0 ? "Tìm thấy " + Hits.Count + " chỗ xuyên. Xem bảng rồi bấm Tạo lỗ." : "Các ống đã quét không xuyên qua tường, dầm nào.", Hits.Count == 0, true);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Zoom(OpeningHit h)
        {
            Do(false, delegate(UIApplication app, UIDocument u)
            {
                Autodesk.Revit.DB.View av = u.ActiveView;
                if (av == null || av is ViewSheet || av is ViewSchedule || av.ViewType == ViewType.Legend) { Say("Mở mặt bằng, mặt cắt hoặc 3D rồi bấm lại dòng để Revit nhảy tới.", true); return; }
                double pad = Math.Max(1500, Math.Max(h.Run.W, h.Run.H) * 2.5) / MepOpeningService.F;
                XYZ c = new XYZ(h.C[0] / MepOpeningService.F, h.C[1] / MepOpeningService.F, h.C[2] / MepOpeningService.F), d = (av.RightDirection + av.UpDirection) * pad;
                foreach (UIView v in u.GetOpenUIViews()) if (v.ViewId == av.Id) { v.ZoomAndCenterRectangle(c - d, c + d); break; }
                if (Doc.GetElement(h.Run.Id) != null) u.Selection.SetElementIds(new List<ElementId> { h.Run.Id });
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        protected virtual void Make(List<OpeningHit> list, OpeningConfig cfg, bool agreed)
        {
            Do(false, delegate(UIApplication uiapp, UIDocument u)
            {
                Autodesk.Revit.ApplicationServices.Application app = uiapp.Application;
                string rft = MepOpeningBuilder.FindTemplate(app, Mem("RFT" + app.VersionNumber, null));
                if (rft == null)
                {
                    using (OpenFileDialog d = new OpenFileDialog())
                    {
                        d.Title = "Chọn mẫu family Metric Generic Model.rft của Revit " + app.VersionNumber; d.Filter = "Revit Family Template (*.rft)|*.rft";
                        if (d.ShowDialog(this) != DialogResult.OK) { Say("Cần mẫu Metric Generic Model.rft để tạo khối lỗ.", true); return; }
                        rft = d.FileName;
                    }
                }
                Remember("RFT" + app.VersionNumber, rft);
                if (cfg.CutLink && !agreed && AskLinks(app, list)) return;
                List<OpeningHit> keep = Hits;
                OpeningBuildResult r = MepOpeningBuilder.Build(app, Doc, rft, list, cfg);
                foreach (OpeningHit h in list) h.Check = null;
                List<string> p = new List<string>();
                if (r.Cut > 0) p.Add("cắt " + r.Cut + " lỗ");
                if (r.LinkCut > 0) p.Add("cắt " + r.LinkCut + " lỗ vào file link");
                if (r.Box > 0) p.Add("đặt " + r.Box + " khối lỗ chờ");
                string msg = (p.Count > 0 ? "Đã " + string.Join(", ", p.ToArray()) : "Chưa tạo được lỗ nào") + (r.Updated > 0 ? " (" + r.Updated + " lỗ cũ được cập nhật)" : "") + "."
                    + (r.Failed > 0 ? " " + r.Failed + " chỗ lỗi, xem cột Tình trạng." : "") + (r.LinkCut > 0 ? " Bản sao lưu: " + r.Backup + "." : "") + (r.Note.Length > 0 ? " " + r.Note : "");
                FindNow(uiapp.ActiveUIDocument ?? u, keep);
                SendData(msg, r.Failed > 0 || p.Count == 0 || r.Note.Length > 0, true);
            });
        }

        /// <summary>Hỏi trước khi sửa file link; nói rõ file nào không cắt được và sẽ đặt khối lỗ chờ thay. true: đang chờ trả lời.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool AskLinks(Autodesk.Revit.ApplicationServices.Application app, List<OpeningHit> list)
        {
            List<string> can = new List<string>(), not = new List<string>();
            foreach (IGrouping<string, OpeningHit> g in list.Where(h => h.Src.IsLink).GroupBy(h => h.Src.LinkTypeId.ToString()))
            {
                string path, why = MepOpeningBuilder.LinkBlock(app, Doc, g.First().Src.LinkTypeId, out path);
                if (why.Length == 0) can.Add(path + ": " + g.Count() + " lỗ"); else not.Add(g.First().Src.Name + ": " + why);
            }
            if (can.Count == 0 && not.Count == 0) return false;
            Ask(can, not);
            return true;
        }

        protected void Ask(List<string> can, List<string> not)
        {
            Busy = false;
            Post(O("t", "ask", "h", can.Count > 0 ? "Cắt lỗ vào file link?" : "Không cắt được vào file link, đặt khối lỗ chờ thay?", "y", can.Count > 0 ? "Cắt lỗ" : "Đặt khối lỗ chờ",
                "p", (can.Count > 0 ? "Các file sau sẽ bị sửa và lưu lại, có sao lưu trước:\n" + string.Join("\n", can.ToArray()) + "\n\nMọi chỗ đặt cùng file link này đều có lỗ. Các lệnh Undo trước đó trong Revit sẽ mất.\n" : "")
                + (not.Count > 0 ? "\nKhông cắt được, sẽ đặt khối lỗ chờ:\n" + string.Join("\n", not.ToArray()) : "")));
        }
    }
}
