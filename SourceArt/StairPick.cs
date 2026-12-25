using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace HDTool
{
    /// <summary>Đọc hướng tường / lưới trục và line thẳng ở chỗ bấm cho Dựng Cầu Thang Bộ, kể cả trong file link và CAD. Kết quả trên mặt bằng, mm.</summary>
    internal static class StairPick
    {
        private const double MM = 304.8, Around = 7000 / MM;

        /// <summary>Góc của lưới trục và của tường thẳng quanh điểm bấm, để nắn đường vẽ tay.</summary>
        public static List<double> Angles(Document doc, double[] at, double z)
        {
            List<double> r = new List<double>(); XYZ c = new XYZ(at[0] / MM, at[1] / MM, z);
            Read(r, doc, Transform.Identity, c);
            foreach (RevitLinkInstance l in new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>())
                try { Document d = l.GetLinkDocument(); if (d != null) Read(r, d, l.GetTotalTransform(), c); } catch (Exception ex) { HDToolWeb.Log("Thang, đọc tường link lỗi: " + ex.Message); }
            return r;
        }
        private static void Read(List<double> r, Document d, Transform t, XYZ c)
        {
            XYZ p = t.Inverse.OfPoint(c), e = new XYZ(Around, Around, Around);
            foreach (Element w in new FilteredElementCollector(d).OfClass(typeof(Wall)).WherePasses(new BoundingBoxIntersectsFilter(new Outline(p - e, p + e)))) { LocationCurve k = w.Location as LocationCurve; if (k != null) Add(r, k.Curve, t); }
            foreach (Grid g in new FilteredElementCollector(d).OfClass(typeof(Grid)).Cast<Grid>()) Add(r, g.Curve, t);
        }
        private static void Add(List<double> r, Curve c, Transform t) { Line l = c as Line; if (l == null) return; XYZ v = t.OfVector(l.Direction); if (Math.Abs(v.Z) < 0.01) r.Add(Math.Atan2(v.Y, v.X)); }

        /// <summary>Line thẳng ở chỗ bấm: x1, y1, x2, y2. Null nếu bấm vào cung tròn hoặc chỗ không có nét.</summary>
        public static double[] Segment(Document doc, Reference r)
        {
            if (r == null || r.GlobalPoint == null) return null;
            Document d = doc; Transform t = Transform.Identity; Reference k = r; Element e = doc.GetElement(r.ElementId);
            RevitLinkInstance ln = e as RevitLinkInstance;
            if (ln != null)
            {
                d = ln.GetLinkDocument(); if (d == null || r.LinkedElementId == ElementId.InvalidElementId) return null;
                t = ln.GetTotalTransform(); e = d.GetElement(r.LinkedElementId); try { k = r.CreateReferenceInLink(); } catch { k = null; }
            }
            if (e == null) return null;
            // Hình học của family và CAD có khi trả về theo tọa độ riêng: thử cả hai, lấy cái đi qua đúng chỗ bấm
            List<Transform> ts = new List<Transform> { t }; Instance n = e as Instance; if (n != null) ts.Add(t.Multiply(n.GetTotalTransform()));
            XYZ g = r.GlobalPoint; List<double[]> s = new List<double[]>();
            GeometryObject o = null; if (k != null) try { o = e.GetGeometryObjectFromReference(k); } catch (Exception ex) { HDToolWeb.Log("Thang, đọc nét vừa bấm lỗi: " + ex.Message); }
            foreach (Transform q in ts) Take(s, o, q, g);
            double[] hit = StairPlan.Nearest(s, g.X * MM, g.Y * MM, 20); if (hit != null || o is Arc) return hit;
            // Không có nét ngay chỗ bấm (ví dụ bấm vào ruột tường): lấy mặt tường gần nhất, hoặc đường gốc của đối tượng
            LocationCurve lc = e.Location as LocationCurve; Line b = lc != null ? lc.Curve as Line : e is Grid ? ((Grid)e).Curve as Line : null; if (b == null) return null;
            Wall w = e as Wall; XYZ side = b.Direction.CrossProduct(XYZ.BasisZ); double h = w != null ? w.Width / 2 : 0; s.Clear();
            foreach (double m in w != null ? new double[] { h, -h } : new double[] { 0 }) s.Add(Seg(t.OfPoint(b.GetEndPoint(0) + side * m), t.OfPoint(b.GetEndPoint(1) + side * m)));
            return StairPlan.Nearest(s, g.X * MM, g.Y * MM, h * MM + 50);
        }
        private static double[] Seg(XYZ a, XYZ b) { return new double[] { a.X * MM, a.Y * MM, b.X * MM, b.Y * MM }; }
        private static void Take(List<double[]> s, GeometryObject o, Transform t, XYZ g)
        {
            Edge e = o as Edge; Line l = (e != null ? e.AsCurve() : o as Curve) as Line; PolyLine p = o as PolyLine; PlanarFace f = o as PlanarFace;
            if (l != null) { if (l.IsBound) s.Add(Seg(t.OfPoint(l.GetEndPoint(0)), t.OfPoint(l.GetEndPoint(1)))); else s.Add(Seg(t.OfPoint(l.Origin - l.Direction * 100), t.OfPoint(l.Origin + l.Direction * 100))); }
            else if (p != null) { IList<XYZ> c = p.GetCoordinates(); for (int i = 1; i < c.Count; i++) s.Add(Seg(t.OfPoint(c[i - 1]), t.OfPoint(c[i]))); }
            else if (f != null)
            {
                // Mặt đứng nhìn trên mặt bằng là một nét: lấy giao với mặt ngang qua chỗ bấm
                XYZ v = t.OfVector(f.FaceNormal), q = t.OfPoint(f.Origin); if (Math.Abs(v.Z) > 0.01 || Math.Abs(v.DotProduct(g - q)) * MM > 20) return;
                XYZ x = v.CrossProduct(XYZ.BasisZ).Normalize(); s.Add(Seg(g - x * 5, g + x * 5));
            }
        }
    }
}
