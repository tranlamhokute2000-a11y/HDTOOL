using System; using HDTool;
// Canh mau (phong may co ong gio, ong nuoc, mang cap) de thu bo render ngoai Revit
public static class CanhMau {
  static int Col(int c, bool s, double a) { return RtScene.PackColor(c >> 16 & 255, c >> 8 & 255, c & 255, a, s); }
  public static void Box(RtScene s, double x, double y, double z, double X, double Y, double Z, int c, bool sh = false, double a = 1) {
    int k = Col(c, sh, a), n = int.MinValue; double[][] p = new double[8][]; for (int i = 0; i < 8; i++) p[i] = new[] { (i & 1) > 0 ? X : x, (i & 2) > 0 ? Y : y, (i & 4) > 0 ? Z : z };
    foreach (var f in new[] { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } }) { T(s, p[f[0]], p[f[1]], p[f[2]], n, n, n, k); T(s, p[f[0]], p[f[2]], p[f[3]], n, n, n, k); } }
  static void T(RtScene s, double[] a, double[] b, double[] c, int n0, int n1, int n2, int k) { s.Add(a[0], a[1], a[2], b[0], b[1], b[2], c[0], c[1], c[2], n0, n1, n2, k); }
  public static void Pipe(RtScene s, int axis, double a, double b, double u, double v, double r, int c, int seg = 24) {
    int k = Col(c, true, 1); Func<double, double, double, double[]> P = (t, p, q) => axis == 0 ? new[] { t, p, q } : axis == 1 ? new[] { p, t, q } : new[] { p, q, t };
    for (int i = 0; i < seg; i++) { double x = 2 * Math.PI * i / seg, y = 2 * Math.PI * (i + 1) / seg, cx = Math.Cos(x), sx = Math.Sin(x), cy = Math.Cos(y), sy = Math.Sin(y);
      double[] A = P(a, u + r * cx, v + r * sx), B = P(a, u + r * cy, v + r * sy), C = P(b, u + r * cy, v + r * sy), D = P(b, u + r * cx, v + r * sx), n0 = P(0, cx, sx), n1 = P(0, cy, sy); int N0 = RtScene.PackNormal(n0[0], n0[1], n0[2]), N1 = RtScene.PackNormal(n1[0], n1[1], n1[2]);
      T(s, A, B, C, N0, N1, N1, k); T(s, A, C, D, N0, N1, N0, k); } }
  /// <summary>Don vi feet, goc dat rat xa de thu sai so toa do.</summary>
  public static RtScene Tao(double ox, double oy) { RtScene s = new RtScene(); Func<double, double> X = v => v + ox, Y = v => v + oy;
    Box(s, X(0), Y(0), -.6, X(28), Y(20), 0, 0xB8B8B4); Box(s, X(0), Y(20), 0, X(28), Y(20.6), 10.500, 0xDDD9D0); Box(s, X(-.6), Y(0), 0, X(0), Y(20.6), 10.500, 0xDDD9D0);
    foreach (double c in new[] { 3.0, 24.0 }) Box(s, X(c), Y(17.600), 0, X(c + 1.600), Y(19.200), 10.200, 0xA9A9A6); Box(s, X(0), Y(17.8), 8.6, X(28), Y(18.900), 10.200, 0xA9A9A6);
    Box(s, X(1), Y(11), 6.6, X(27), Y(13.600), 7.9, 0x8FB8DE, true); for (double t = 1; t <= 27; t += 4) Box(s, X(t - .06), Y(10.880), 6.48, X(t + .06), Y(13.720), 8.02, 0xB4C4D2, true);
    Box(s, X(17), Y(5), 6.8, X(18.600), Y(11), 7.7, 0x8FB8DE, true); Box(s, X(16.7), Y(5), 5.5, X(18.900), Y(7.200), 5.7, 0xF2F2F2); Box(s, X(17.1), Y(5.4), 5.7, X(18.500), Y(6.800), 6.8, 0x8FB8DE, true);
    Pipe(s, 0, X(1), X(27), Y(3.6), 8, .27, 0x1B6FD8); Pipe(s, 0, X(1), X(27), Y(2.7), 8, .19, 0x1FA35B); Pipe(s, 1, Y(1), Y(17), X(9), 7.3, .23, 0xD4231C); Pipe(s, 2, 0, 7.3, X(9), Y(1), .23, 0xD4231C);
    Box(s, X(1), Y(.2), 8.4, X(27), Y(1.700), 8.44, 0xC79A3E, true); Box(s, X(1), Y(.2), 8.4, X(27), Y(.25), 8.8, 0xC79A3E, true); Box(s, X(1), Y(1.650), 8.4, X(27), Y(1.700), 8.8, 0xC79A3E, true); for (int i = 0; i < 5; i++) Pipe(s, 0, X(1), X(27), Y(.45 + i * .25), 8.53, .09, 0x2A2A2A, 10);
    Box(s, X(21), Y(8), 0, X(26), Y(8.1), 6, 0x9FD3E8, true, .35); Box(s, X(22), Y(14), 0, X(25.500), Y(16.500), 4, 0x3F7F5F, true); return s; }
  public static RtCamera May(double ox, double oy, bool persp, int w, int h) { RtCamera c = new RtCamera(); double a = -.62, e = .42; c.F = new[] { -Math.Sin(a) * Math.Cos(e) * -1 * -1, Math.Cos(a) * Math.Cos(e), -Math.Sin(e) }; double l = Math.Sqrt(c.F[0] * c.F[0] + c.F[1] * c.F[1]); c.R = new[] { c.F[1] / l, -c.F[0] / l, 0 };
    c.U = new[] { c.R[1] * c.F[2] - 0, -c.R[0] * c.F[2], c.R[0] * c.F[1] - c.R[1] * c.F[0] }; double d = persp ? 34 : 0; c.Eye = new[] { ox + 14 - c.F[0] * d, oy + 9 - c.F[1] * d, 5 - c.F[2] * d }; c.Persp = persp; c.Dist = 34; c.HalfH = 10; c.HalfW = 10.0 * w / h; return c; }
}
