using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace HDTool
{
    /// <summary>Gom lỗi Revit khi dựng thang: bỏ cảnh báo, gặp lỗi thì hủy bước đó chứ không bật hộp thoại.</summary>
    internal class StairFailures : IFailuresPreprocessor
    {
        public readonly List<string> Errors = new List<string>();
        public FailureProcessingResult PreprocessFailures(FailuresAccessor a)
        {
            bool bad = false;
            foreach (FailureMessageAccessor m in a.GetFailureMessages())
            {
                if (m.GetSeverity() == FailureSeverity.Warning) { HDToolWeb.Log("Thang, cảnh báo Revit: " + m.GetDescriptionText()); a.DeleteWarning(m); }
                else { Errors.Add(m.GetDescriptionText()); bad = true; }
            }
            return bad ? FailureProcessingResult.ProceedWithRollBack : FailureProcessingResult.Continue;
        }
    }

    /// <summary>Phần đụng Revit của Dựng Cầu Thang Bộ: mỗi tầng một Stairs, đầu vế trùng Level dưới và trên.</summary>
    public class StairBuilder
    {
        private const double MM = 304.8;
        public const string OwnName = "Bê tông liền khối (HDTOOL tự tạo)";
        private readonly Document _doc;
        private readonly StairOpt _o;
        private readonly StairSpot _s;
        /// <summary>Việc phụ chưa làm được (lan can, khoét sàn, mũi tên).</summary>
        public readonly List<string> Notes = new List<string>();
        /// <summary>Thang và lỗ sàn vừa dựng.</summary>
        public readonly List<ElementId> Built = new List<ElementId>();

        public StairBuilder(Document doc, StairOpt o, StairSpot s) { _doc = doc; _o = o; _s = StairPlan.Place(s, o); }

        // ---------- Loại thang ----------
        public static List<StairsType> Types(Document doc)
        {
            return new FilteredElementCollector(doc).OfClass(typeof(StairsType)).Cast<StairsType>().OrderBy(TypeName).ToList();
        }
        public static string TypeName(StairsType t) { return t.FamilyName + ": " + t.Name; }
        public static double[] Thick(Document doc, StairsType t)
        {
            StairsRunType r = doc.GetElement(t.RunType) as StairsRunType; StairsLandingType l = doc.GetElement(t.LandingType) as StairsLandingType;
            return new double[] { r != null && r.IsMonolithic ? r.StructuralDepth * MM : 0, l != null && l.IsMonolithic ? l.Thickness * MM : 0 };
        }
        private bool Mono(StairsType t)
        {
            StairsRunType r = _doc.GetElement(t.RunType) as StairsRunType; StairsLandingType l = _doc.GetElement(t.LandingType) as StairsLandingType;
            return r != null && r.IsMonolithic && l != null && l.IsMonolithic;
        }
        private T Same<T>(string name) where T : ElementType { return new FilteredElementCollector(_doc).OfClass(typeof(T)).Cast<T>().FirstOrDefault(x => x.Name == name); }

        /// <summary>Loại thang bê tông liền khối theo bề dày đã nhập. Có rồi thì dùng lại, không sửa loại của dự án.</summary>
        private ElementId OwnType(double riser)
        {
            string rn = "HDTOOL Bản thang " + Mark(_o.T), ln = "HDTOOL Chiếu nghỉ " + Mark(_o.Tl);
            double mh = Math.Ceiling(Math.Max(_o.Mh, riser) - 0.05), mb = Math.Min(_o.Mb, _o.B);
            string name = "HDTOOL Thang BT " + Mark(_o.T) + "-" + Mark(_o.Tl) + ", bậc " + Mark(mb) + "x" + Mark(mh);
            StairsType have = Same<StairsType>(name); if (have != null) return have.Id;
            StairsType src = Types(_doc).Where(Mono).OrderBy(t => t.ConstructionMethod == StairsConstructionMethod.CastInPlace ? 0 : 1).FirstOrDefault();
            if (src == null) throw new InvalidOperationException("Dự án chưa có loại thang bê tông liền khối (Cast-In-Place, Monolithic) để nhân bản. Chép loại này từ template của Revit rồi bấm lại.");
            ElementId id = ElementId.InvalidElementId;
            Work("HDTOOL - Loại thang", delegate
            {
                StairsRunType r = Same<StairsRunType>(rn);
                if (r == null) { r = (StairsRunType)((ElementType)_doc.GetElement(src.RunType)).Duplicate(rn); r.StructuralDepth = _o.T / MM; r.UndersideSurfaceStyle = StairsUndersideSurfaceStyle.Smooth; }
                StairsLandingType l = Same<StairsLandingType>(ln);
                if (l == null) { l = (StairsLandingType)((ElementType)_doc.GetElement(src.LandingType)).Duplicate(ln); l.Thickness = _o.Tl / MM; }
                StairsType t = (StairsType)src.Duplicate(name);
                t.RunType = r.Id; t.LandingType = l.Id; t.MaxRiserHeight = mh / MM; t.MinTreadDepth = mb / MM; t.MinRunWidth = Math.Min(_o.W, 900) / MM;
                id = t.Id;
            });
            return id;
        }
        private static string Mark(double v) { return Math.Round(v, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); }

        // ---------- Dựng ----------

        /// <summary>Dựng mọi tầng rồi mới xóa thang cũ. Một tầng lỗi thì bỏ hết phần vừa dựng, giữ nguyên bản cũ.</summary>
        public void Create(List<StairFloor> floors, List<Level> lows, List<Level> highs, List<ElementId> old, View view)
        {
            ElementId type;
            if (_o.Own)
            {
                double max = 0; for (int i = 0; i < floors.Count; i++) max = Math.Max(max, (highs[i].ProjectElevation - lows[i].ProjectElevation) * MM / floors[i].N);
                type = OwnType(max);
            }
            else
            {
                StairsType t = Types(_doc).FirstOrDefault(x => TypeName(x) == _o.Type);
                if (t == null) throw new InvalidOperationException("Không còn loại thang \"" + _o.Type + "\" trong dự án.");
                type = t.Id;
            }
            List<ElementId> stairs = new List<ElementId>();
            for (int i = 0; i < floors.Count; i++)
            {
                try { stairs.Add(Floor(floors[i], lows[i], highs[i], type, stairs)); }
                catch (Exception ex)
                {
                    HDToolWeb.Log("Dựng thang " + floors[i].Name + " lỗi: " + ex);
                    string left = Remove(stairs) ? "Đã bỏ phần vừa dựng" : "Chưa xóa được phần vừa dựng, cần xóa tay";
                    throw new InvalidOperationException(floors[i].Name + ": " + ex.Message.TrimEnd('.') + ". " + left + ".");
                }
            }
            Built.AddRange(stairs);
            if (old.Count > 0 && !Remove(old)) Notes.Add("chưa xóa được thang cũ");
            Try("lan can", delegate { foreach (ElementId id in stairs) Rail(id); });
            if (_o.Hole) Try("khoét sàn", delegate { Holes(floors, lows, highs[highs.Count - 1]); });
            if (!_o.Arrow) Try("bỏ mũi tên", delegate { List<ElementId> p = Paths().Where(x => stairs.Contains(x.StairsId.HostElementId)).Select(x => x.Id).ToList(); if (p.Count > 0) _doc.Delete(p); });
            else for (int i = 0; i < stairs.Count; i++) { ElementId id = stairs[i]; Level lv = lows[i]; Try("mũi tên " + lv.Name, delegate { Arrow(id, lv, view); }); }
        }

        private bool Remove(List<ElementId> ids)
        {
            List<ElementId> l = ids.Where(x => _doc.GetElement(x) != null).ToList(); if (l.Count == 0) return true;
            try { Work("HDTOOL - Bỏ thang", delegate { _doc.Delete(l); }); return true; } catch (Exception ex) { HDToolWeb.Log("Xóa thang lỗi: " + ex); return false; }
        }

        private void Try(string what, Action a)
        {
            try { Work("HDTOOL - Cầu thang, " + what, a); } catch (Exception ex) { HDToolWeb.Log("Thang, " + what + " lỗi: " + ex); Notes.Add("chưa làm được " + what + " (" + ex.Message.TrimEnd('.') + ")"); }
        }

        private void Work(string name, Action a)
        {
            StairFailures f = new StairFailures();
            using (Transaction t = new Transaction(_doc, name))
            {
                t.Start(); FailureHandlingOptions h = t.GetFailureHandlingOptions(); h.SetFailuresPreprocessor(f); h.SetClearAfterRollback(true); t.SetFailureHandlingOptions(h);
                a();
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException(f.Errors.Count > 0 ? f.Errors[0] : "Revit không nhận thay đổi");
            }
        }

        private XYZ At(double x, double y, double zFeet) { double[] p = StairPlan.Map(_s, x, y); return new XYZ(p[0] / MM, p[1] / MM, zFeet); }

        private ElementId Floor(StairFloor f, Level low, Level high, ElementId type, List<ElementId> done)
        {
            double off = _o.Off / MM, ground = low.ProjectElevation + off, one = (high.ProjectElevation - low.ProjectElevation) / f.N;
            ElementId id; StairFailures fail = new StairFailures();
            // Không bọc TransactionGroup: StairsEditScope không đóng được khi còn nhóm giao dịch mở
            using (StairsEditScope scope = new StairsEditScope(_doc, "HDTOOL - Cầu thang " + f.Name))
            {
                if (!scope.IsPermitted) throw new InvalidOperationException("Revit đang ở chế độ chỉnh sửa khác hoặc file chỉ đọc. Thoát chế độ đó rồi bấm lại");
                id = scope.Start(low.Id, high.Id);
                try
                {
                    Work("HDTOOL - Vế thang", delegate
                    {
                        Stairs st = (Stairs)_doc.GetElement(id);
                        if (!st.GetTypeId().Equals(type)) st.ChangeTypeId(type);
                        st.get_Parameter(BuiltInParameter.STAIRS_BASE_OFFSET).Set(off); st.get_Parameter(BuiltInParameter.STAIRS_TOP_OFFSET).Set(off);
                        st.DesiredRisersNumber = f.N; st.ActualTreadDepth = _o.B / MM; _doc.Regenerate();
                        int n = 0;
                        for (int i = 0; i < f.Runs.Count; i++)
                        {
                            StairRunData r = f.Runs[i]; double y = _o.Lane0(r.Lane) + _o.W / 2, z = ground + n * one;
                            StairsRun run = StairsRun.CreateStraightRun(_doc, id, Line.CreateBound(At(r.X, y, z), At(r.E, y, z)), StairsRunJustification.Center);
                            run.ActualRunWidth = _o.W / MM; _doc.Regenerate(); n += r.N;
                            if (run.ActualRisersNumber != r.N || Math.Abs(run.TopElevation - n * one) > 1 / MM)
                                throw new InvalidOperationException("Revit chia vế " + (i + 1) + " thành " + run.ActualRisersNumber + " bậc, cần " + r.N + " bậc");
                            if (i == f.Runs.Count - 1) break;
                            CurveLoop c = new CurveLoop(); List<XYZ> p = f.Lands[i].P.Select(q => At(q[0], q[1], 0)).ToList();
                            for (int k = 0; k < p.Count; k++) c.Append(Line.CreateBound(p[k], p[(k + 1) % p.Count]));
                            StairsLanding.CreateSketchedLanding(_doc, id, c, n * one);
                        }
                        _doc.Regenerate();
                        if (st.ActualRisersNumber != f.N) throw new InvalidOperationException("Revit dựng " + st.ActualRisersNumber + " bậc, cần " + f.N + " bậc");
                    });
                    scope.Commit(fail);
                }
                catch { if (scope.IsActive) scope.Cancel(); throw; }
            }
            if (!(_doc.GetElement(id) is Stairs)) throw new InvalidOperationException(fail.Errors.Count > 0 ? fail.Errors[0] : "Revit không nhận thang này");
            return id;
        }

        /// <summary>Lan can cho một thang; chỉ lấy cạnh trong thì xóa lan can còn lại. Revit tự thêm lan can mặc định khi dựng thang: phải bỏ trước, nếu không Railing.Create báo lỗi.</summary>
        private void Rail(ElementId stair)
        {
            List<ElementId> auto = ((Stairs)_doc.GetElement(stair)).GetAssociatedRailings().ToList(); if (auto.Count > 0) { _doc.Delete(auto); _doc.Regenerate(); }
            if (_o.Side == 0) return;
            RailingType t = new FilteredElementCollector(_doc).OfClass(typeof(RailingType)).Cast<RailingType>().FirstOrDefault(x => x.Name == _o.Rail);
            if (t == null) throw new InvalidOperationException("dự án không có loại lan can đã chọn");
            List<ElementId> ids = Railing.Create(_doc, stair, t.Id, RailingPlacementPosition.Treads).ToList();
            if (_o.Side != 1 || ids.Count < 2) return;
            _doc.Regenerate(); List<double> ys = new List<double>();
            foreach (ElementId id in ids)
            {
                double sum = 0, len = 0;
                foreach (Curve c in ((Railing)_doc.GetElement(id)).GetPath()) { XYZ m = c.Evaluate(0.5, true); sum += StairPlan.LocalY(_s, m.X * MM, m.Y * MM) * c.Length; len += c.Length; }
                ys.Add(len > 0 ? sum / len : -1e6);
            }
            int keep = StairPlan.Inner(_o, ys);
            for (int i = 0; i < ids.Count; i++) if (i != keep) _doc.Delete(ids[i]);
        }

        private void Holes(List<StairFloor> fs, List<Level> lows, Level high)
        {
            Hole(lows[0], high, StairPlan.Hole(fs, _o));
            List<double[]> t = StairPlan.HoleTop(fs[fs.Count - 1], _o); if (t != null) Hole(lows[lows.Count - 1], high, t);
        }
        private void Hole(Level low, Level high, List<double[]> r)
        {
            List<XYZ> p = r.Select(q => At(q[0], q[1], 0)).ToList(); CurveArray a = new CurveArray();
            for (int i = 0; i < p.Count; i++) a.Append(Line.CreateBound(p[i], p[(i + 1) % p.Count]));
            Opening op = _doc.Create.NewOpening(low, high, a);
            // Chừa sàn tầng dưới cùng, cắt hết lớp hoàn thiện của sàn trên cùng
            Parameter b = op.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET), t = op.get_Parameter(BuiltInParameter.WALL_TOP_OFFSET);
            if (b != null && !b.IsReadOnly) b.Set(200 / MM); if (t != null && !t.IsReadOnly) t.Set(100 / MM);
            Built.Add(op.Id);
        }

        private List<StairsPath> Paths() { return new FilteredElementCollector(_doc).OfClass(typeof(StairsPath)).Cast<StairsPath>().ToList(); }

        /// <summary>Mũi tên hướng lên trên mặt bằng của tầng chân thang: view đang mở nếu đúng tầng, không thì mặt bằng đầu tiên của tầng đó.</summary>
        private void Arrow(ElementId stair, Level lv, View view)
        {
            StairsPathType t = new FilteredElementCollector(_doc).OfClass(typeof(StairsPathType)).Cast<StairsPathType>().FirstOrDefault();
            if (t == null) throw new InvalidOperationException("dự án không có loại Stair Path");
            ViewPlan v = view as ViewPlan;
            if (v == null || v.IsTemplate || v.GenLevel == null || !v.GenLevel.Id.Equals(lv.Id))
                v = new FilteredElementCollector(_doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>().Where(x => !x.IsTemplate && x.ViewType == ViewType.FloorPlan && x.GenLevel != null && x.GenLevel.Id.Equals(lv.Id)).OrderBy(x => x.Name).FirstOrDefault();
            if (v == null) throw new InvalidOperationException("tầng này chưa có mặt bằng");
            // Revit đã tự thêm mũi tên lúc dựng thang thì giữ cái đó
            List<StairsPath> have = Paths().Where(p => p.StairsId.HostElementId == stair).ToList(); if (have.Any(p => p.OwnerViewId == v.Id)) return;
            try { StairsPath.Create(_doc, new LinkElementId(stair), t.Id, v.Id); } catch (Autodesk.Revit.Exceptions.ArgumentException) { if (have.Count == 0) throw; }
        }
    }
}
