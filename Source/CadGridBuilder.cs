using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using RGrid = Autodesk.Revit.DB.Grid;

namespace HDTool
{
    /// <summary>Dựng Grid Revit từ các trục đã nhận diện, dùng chung cho cửa sổ mới (CadGridWebForm) và cửa sổ cũ (CadToGridForm).</summary>
    public static class CadGridBuilder
    {
        /// <summary>Các trục đang có trong Revit: tên, tọa độ mm (2 điểm là thẳng, 3 điểm là cung).</summary>
        public static Dictionary<string, GasP[]> RevitGrids(Document doc)
        {
            Dictionary<string, GasP[]> have = new Dictionary<string, GasP[]>(StringComparer.OrdinalIgnoreCase);
            foreach (RGrid g in new FilteredElementCollector(doc).OfClass(typeof(RGrid)).Cast<RGrid>())
            {
                GasP[] seg = null;
                try
                {
                    const double F = CadGridService.FT;
                    Curve c = g.Curve;
                    XYZ e0 = c.GetEndPoint(0), e1 = c.GetEndPoint(1);
                    if (c is Line) seg = new GasP[] { new GasP(e0.X * F, e0.Y * F), new GasP(e1.X * F, e1.Y * F) };
                    else if (c is Arc) { XYZ m = c.Evaluate(0.5, true); seg = new GasP[] { new GasP(e0.X * F, e0.Y * F), new GasP(m.X * F, m.Y * F), new GasP(e1.X * F, e1.Y * F) }; }
                }
                catch { }
                have[g.Name] = seg;
            }
            return have;
        }

        public static bool SameLine(GasP[] ex, CadGridLine g)
        {
            if ((ex.Length == 3) != g.IsArc) return false;
            if (g.IsArc)
            {
                GasP c; double r;
                return CadGridService.Circle3(ex[0], ex[1], ex[2], out c, out r) && GasP.Dist(c, g.ArcC) < 20 && Math.Abs(r - g.ArcR) < 20;
            }
            GasP u = (ex[1] - ex[0]).Unit, v = (g.P1 - g.P0).Unit;
            if (Math.Abs(GasP.Cross(u, v)) > 0.002) return false;
            return Math.Abs(GasP.Cross(u, g.P0 - ex[0])) < 20;
        }

        // Bật sẵn ký hiệu bubble cho loại Grid: Symbol có family đầu trục, Plan View Symbols End 1 / End 2 = bật
        private static void EnableGridSymbols(Document doc, ElementId typeId)
        {
            try
            {
                ElementId tid = typeId;
                if (tid == ElementId.InvalidElementId) tid = doc.GetDefaultElementTypeId(ElementTypeGroup.GridType);
                Element gt = tid != ElementId.InvalidElementId ? doc.GetElement(tid) : null;
                if (gt == null) return;
                Parameter head = gt.get_Parameter(BuiltInParameter.GRID_HEAD_TAG);
                if (head != null && !head.IsReadOnly && head.AsElementId() == ElementId.InvalidElementId)
                {
                    Element fs = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_GridHeads).WhereElementIsElementType().FirstElement();
                    if (fs != null) head.Set(fs.Id);
                }
                foreach (BuiltInParameter bp in new[] { BuiltInParameter.GRID_BUBBLE_END_1, BuiltInParameter.GRID_BUBBLE_END_2 })
                {
                    Parameter p = gt.get_Parameter(bp);
                    if (p != null && !p.IsReadOnly && p.AsInteger() != 1) p.Set(1);
                }
            }
            catch (Exception ex) { try { CadGasBuilder.WriteLog("CadGrid_build.log", "Bật Symbols loại Grid lỗi: " + ex.Message); } catch { } }
        }

        public static string UniqueName(string name, Dictionary<string, GasP[]> have, HashSet<string> taken)
        {
            if (!have.ContainsKey(name) && (taken == null || !taken.Contains(name))) return name;
            for (int i = 1; i < 100; i++)
            {
                string n = name + "-CAD" + (i > 1 ? i.ToString(CultureInfo.InvariantCulture) : "");
                if (!have.ContainsKey(n) && (taken == null || !taken.Contains(n))) return n;
            }
            return name + "-" + Guid.NewGuid().ToString("N").Substring(0, 4);
        }

        /// <summary>Tạo Grid, đổi loại, đặt tên, bật tắt vòng tròn đầu trục đúng như CAD. made: Id trục sang Grid vừa tạo.</summary>
        public static void Build(Document doc, Autodesk.Revit.DB.View av, List<CadGridLine> list, ElementId typeId, double ext, bool allViews, Dictionary<string, GasP[]> have, Dictionary<int, ElementId> made, List<string> renamed, List<string> errs)
        {
            try
            {
                double z = 0; try { if (av != null && av.GenLevel != null) z = av.GenLevel.Elevation; } catch { }
                List<Autodesk.Revit.DB.View> views = new List<Autodesk.Revit.DB.View>();
                if (allViews)
                    views.AddRange(new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>().Where(v => !v.IsTemplate).Cast<Autodesk.Revit.DB.View>());
                if (av != null && !views.Any(v => v.Id == av.Id)) views.Add(av);
                HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (Transaction t = new Transaction(doc, "HDTOOL - Dựng lưới trục từ CAD"))
                {
                    t.Start();
                    EnableGridSymbols(doc, typeId);
                    List<KeyValuePair<RGrid, CadGridLine>> created = new List<KeyValuePair<RGrid, CadGridLine>>();
                    foreach (CadGridLine g in list)
                    {
                        try
                        {
                            const double F = CadGridService.FT;
                            RGrid gr;
                            if (g.IsArc)
                            {
                                // trục cong: kéo dài theo góc, tối đa gần trọn vòng
                                double da = ext / Math.Max(g.ArcR, 1), a0 = g.ArcA0 - da, a1 = g.ArcA1 + da;
                                if (a1 - a0 > 2 * Math.PI - 0.02) { double mid = (g.ArcA0 + g.ArcA1) / 2; a0 = mid - Math.PI + 0.01; a1 = mid + Math.PI - 0.01; }
                                gr = RGrid.Create(doc, Arc.Create(new XYZ(g.ArcC.X / F, g.ArcC.Y / F, z), g.ArcR / F, a0, a1, XYZ.BasisX, XYZ.BasisY));
                            }
                            else
                            {
                                GasP u = (g.P1 - g.P0).Unit;
                                GasP a = g.P0 - u * ext, b = g.P1 + u * ext;
                                gr = RGrid.Create(doc, Line.CreateBound(new XYZ(a.X / F, a.Y / F, z), new XYZ(b.X / F, b.Y / F, z)));
                            }
                            if (typeId != ElementId.InvalidElementId && gr.GetTypeId() != typeId) gr.ChangeTypeId(typeId);
                            string nm = UniqueName(g.Name, have, taken);
                            gr.Name = nm; taken.Add(nm);
                            if (nm != g.Name) renamed.Add(g.Name + " -> " + nm);
                            created.Add(new KeyValuePair<RGrid, CadGridLine>(gr, g));
                            made[g.Id] = gr.Id;
                        }
                        catch (Exception ex) { errs.Add(g.Name + ": " + ex.Message); }
                    }
                    doc.Regenerate();
                    foreach (KeyValuePair<RGrid, CadGridLine> kv in created)
                        foreach (Autodesk.Revit.DB.View v in views)
                        {
                            try
                            {
                                if (kv.Value.Bubble0) kv.Key.ShowBubbleInView(DatumEnds.End0, v); else kv.Key.HideBubbleInView(DatumEnds.End0, v);
                                if (kv.Value.Bubble1) kv.Key.ShowBubbleInView(DatumEnds.End1, v); else kv.Key.HideBubbleInView(DatumEnds.End1, v);
                            }
                            catch { }
                        }
                    t.Commit();
                }
                try { CadGasBuilder.WriteLog("CadGrid_build.log", string.Format("Dựng {0}/{1} trục. Đổi tên: {2}. Lỗi: {3}", made.Count, list.Count, string.Join(", ", renamed.ToArray()), string.Join(" | ", errs.ToArray()))); } catch { }
            }
            catch (Exception ex) { made.Clear(); errs.Add(ex.Message); }
        }
    }
}
