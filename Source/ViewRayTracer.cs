using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace HDTool
{
    // Bộ render dò tia của Chụp Ảnh Khung Nhìn. Không dùng Revit API, chạy trên luồng nền.

    /// <summary>Máy ảnh lấy lúc chụp. x, y trong ảnh chạy từ -1 đến 1.</summary>
    public class RtCamera
    {
        public bool Persp;
        public double[] Eye = new double[3], R = { 1, 0, 0 }, U = { 0, 0, 1 }, F = { 0, 1, 0 };
        /// <summary>Nửa bề ngang / cao khung ảnh (feet), phối cảnh thì đo tại khoảng cách Dist.</summary>
        public double HalfW = 10, HalfH = 5.625, Dist = 1, OffX, OffY;
    }

    /// <summary>Hộp cắt (Section Box): chỉ thấy phần nằm trong hộp.</summary>
    public class RtClip { public double[] O = new double[3], X = { 1, 0, 0 }, Y = { 0, 1, 0 }, Z = { 0, 0, 1 }, Min = new double[3], Max = new double[3]; }

    public class RtScene
    {
        private struct Node { public float X0, Y0, Z0, X1, Y1, Z1; public int Left, Count; }

        public double[] Origin; public int Count; public RtClip[] Clips; public bool Full;
        public int MaxTris = 8000000;
        private float[] _v = new float[9 * 4096]; private int[] _n = new int[3 * 4096]; private int[] _c = new int[4096];
        private float[] _t; private int[] _tn, _tc; private Node[] _nodes; private int _used;
        private float[] _cx, _cy, _cz;
        public float[] Lo = new float[3], Hi = new float[3];

        public static int PackColor(int r, int g, int b, double alpha, bool shiny)
        {
            int a = Math.Max(1, Math.Min(127, (int)Math.Round(alpha * 127)));
            return ((shiny ? 128 : 0) | a) << 24 | (r & 255) << 16 | (g & 255) << 8 | (b & 255);
        }
        public static int PackNormal(double x, double y, double z)
        {
            double s = Math.Abs(x) + Math.Abs(y) + Math.Abs(z); if (s < 1e-12) return int.MinValue;
            double u = x / s, v = y / s;
            if (z < 0) { double a = (1 - Math.Abs(v)) * (u >= 0 ? 1 : -1), b = (1 - Math.Abs(u)) * (v >= 0 ? 1 : -1); u = a; v = b; }
            int i = (int)Math.Round(u * 32767), j = (int)Math.Round(v * 32767);
            return i << 16 | (j & 0xFFFF);
        }
        private static void Unpack(int p, out float x, out float y, out float z)
        {
            x = (p >> 16) / 32767f; y = (short)(p & 0xFFFF) / 32767f; z = 1 - Math.Abs(x) - Math.Abs(y);
            if (z < 0) { float a = (1 - Math.Abs(y)) * (x >= 0 ? 1 : -1), b = (1 - Math.Abs(x)) * (y >= 0 ? 1 : -1); x = a; y = b; }
            float l = (float)Math.Sqrt(x * x + y * y + z * z); x /= l; y /= l; z /= l;
        }

        /// <summary>Thêm 1 tam giác (tọa độ thật, feet). n0..n2 = pháp tuyến đỉnh, int.MinValue = lấy theo mặt.</summary>
        public void Add(double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz, int n0, int n1, int n2, int color)
        {
            if (Count >= MaxTris) { Full = true; return; }
            if (Origin == null) Origin = new double[] { ax, ay, az };
            if (Count == _c.Length) { int m = Math.Min(MaxTris, Count + Count / 2); Array.Resize(ref _v, m * 9); Array.Resize(ref _n, m * 3); Array.Resize(ref _c, m); }
            int k = Count * 9; double x = Origin[0], y = Origin[1], z = Origin[2];
            _v[k] = (float)(ax - x); _v[k + 1] = (float)(ay - y); _v[k + 2] = (float)(az - z); _v[k + 3] = (float)(bx - x); _v[k + 4] = (float)(by - y); _v[k + 5] = (float)(bz - z); _v[k + 6] = (float)(cx - x); _v[k + 7] = (float)(cy - y); _v[k + 8] = (float)(cz - z);
            k = Count * 3; _n[k] = n0; _n[k + 1] = n1; _n[k + 2] = n2; _c[Count++] = color;
        }

        // =============================== CÂY PHÂN VÙNG ===============================
        private int[] _idx;
        public void Build()
        {
            if (_nodes != null || Count == 0) return;
            int n = Count; _idx = new int[n]; _cx = new float[n]; _cy = new float[n]; _cz = new float[n];
            Parallel.For(0, n, i => { int k = i * 9; _idx[i] = i; _cx[i] = (_v[k] + _v[k + 3] + _v[k + 6]) / 3; _cy[i] = (_v[k + 1] + _v[k + 4] + _v[k + 7]) / 3; _cz[i] = (_v[k + 2] + _v[k + 5] + _v[k + 8]) / 3; });
            _nodes = new Node[2 * n + 2]; _used = 1;
            Split(0, 0, n, 0);
            Lo = new float[] { _nodes[0].X0, _nodes[0].Y0, _nodes[0].Z0 }; Hi = new float[] { _nodes[0].X1, _nodes[0].Y1, _nodes[0].Z1 };
            _t = new float[n * 9]; _tn = new int[n * 3]; _tc = new int[n];
            Parallel.For(0, n, i =>
            {
                int s = _idx[i] * 9, d = i * 9; float x = _v[s], y = _v[s + 1], z = _v[s + 2];
                _t[d] = x; _t[d + 1] = y; _t[d + 2] = z; _t[d + 3] = _v[s + 3] - x; _t[d + 4] = _v[s + 4] - y; _t[d + 5] = _v[s + 5] - z; _t[d + 6] = _v[s + 6] - x; _t[d + 7] = _v[s + 7] - y; _t[d + 8] = _v[s + 8] - z;
                s = _idx[i]; _tn[i * 3] = _n[s * 3]; _tn[i * 3 + 1] = _n[s * 3 + 1]; _tn[i * 3 + 2] = _n[s * 3 + 2]; _tc[i] = _c[s];
            });
            _v = null; _n = null; _c = null; _cx = _cy = _cz = null; _idx = null;
        }

        private void Split(int node, int a, int b, int depth)
        {
            float x0 = 1e30f, y0 = 1e30f, z0 = 1e30f, x1 = -1e30f, y1 = -1e30f, z1 = -1e30f, p0 = 1e30f, q0 = 1e30f, r0 = 1e30f, p1 = -1e30f, q1 = -1e30f, r1 = -1e30f;
            for (int i = a; i < b; i++)
            {
                int t = _idx[i], k = t * 9;
                for (int j = 0; j < 9; j += 3)
                {
                    float x = _v[k + j], y = _v[k + j + 1], z = _v[k + j + 2];
                    if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; if (z < z0) z0 = z; if (z > z1) z1 = z;
                }
                float c = _cx[t]; if (c < p0) p0 = c; if (c > p1) p1 = c; c = _cy[t]; if (c < q0) q0 = c; if (c > q1) q1 = c; c = _cz[t]; if (c < r0) r0 = c; if (c > r1) r1 = c;
            }
            Node nd = new Node { X0 = x0, Y0 = y0, Z0 = z0, X1 = x1, Y1 = y1, Z1 = z1, Left = a, Count = b - a };
            int n = b - a; float ex = p1 - p0, ey = q1 - q0, ez = r1 - r0, e = Math.Max(ex, Math.Max(ey, ez));
            if (n <= 3 || depth > 56 || e <= 1e-7f) { _nodes[node] = nd; return; }
            float[] cc = ex >= ey && ex >= ez ? _cx : ey >= ez ? _cy : _cz; float lo = cc == _cx ? p0 : cc == _cy ? q0 : r0;
            const int B = 16; float k1 = B * 0.9999f / e;
            int[] cnt = new int[B]; float[] bb = new float[B * 6];
            for (int i = 0; i < B; i++) { bb[i * 6] = bb[i * 6 + 1] = bb[i * 6 + 2] = 1e30f; bb[i * 6 + 3] = bb[i * 6 + 4] = bb[i * 6 + 5] = -1e30f; }
            for (int i = a; i < b; i++)
            {
                int t = _idx[i], q = (int)((cc[t] - lo) * k1); if (q < 0) q = 0; if (q >= B) q = B - 1; cnt[q]++; int k = t * 9; q *= 6;
                for (int j = 0; j < 9; j++) { float x = _v[k + j]; int d = j % 3; if (x < bb[q + d]) bb[q + d] = x; if (x > bb[q + d + 3]) bb[q + d + 3] = x; }
            }
            float[] ra = new float[B]; float[] w = { 1e30f, 1e30f, 1e30f, -1e30f, -1e30f, -1e30f }; int m = 0;
            for (int i = B - 1; i > 0; i--) { Grow(w, bb, i); m += cnt[i]; ra[i] = m * Area(w); }
            w = new float[] { 1e30f, 1e30f, 1e30f, -1e30f, -1e30f, -1e30f }; m = 0; float best = 1e38f; int cut = -1;
            for (int i = 0; i < B - 1; i++) { Grow(w, bb, i); m += cnt[i]; if (m == 0 || m == n) continue; float c = m * Area(w) + ra[i + 1]; if (c < best) { best = c; cut = i; } }
            float whole = 2 * ((x1 - x0) * (y1 - y0) + (y1 - y0) * (z1 - z0) + (z1 - z0) * (x1 - x0));
            if (n <= 8 && best >= whole * (n - 1)) { _nodes[node] = nd; return; }
            int l = a, r = b - 1;
            while (l <= r) { int t = _idx[l], q = (int)((cc[t] - lo) * k1); if (q < 0) q = 0; if (q >= B) q = B - 1; if (q <= cut) l++; else { _idx[l] = _idx[r]; _idx[r--] = t; } }
            if (cut < 0 || l == a || l == b) l = (a + b) / 2;
            int ch = Interlocked.Add(ref _used, 2) - 2; nd.Left = ch; nd.Count = 0; _nodes[node] = nd;
            if (n > 20000) Parallel.Invoke(() => Split(ch, a, l, depth + 1), () => Split(ch + 1, l, b, depth + 1));
            else { Split(ch, a, l, depth + 1); Split(ch + 1, l, b, depth + 1); }
        }
        private static void Grow(float[] w, float[] bb, int i) { for (int d = 0; d < 3; d++) { if (bb[i * 6 + d] < w[d]) w[d] = bb[i * 6 + d]; if (bb[i * 6 + 3 + d] > w[3 + d]) w[3 + d] = bb[i * 6 + 3 + d]; } }
        private static float Area(float[] w) { float x = w[3] - w[0], y = w[4] - w[1], z = w[5] - w[2]; return x < 0 ? 0 : 2 * (x * y + y * z + z * x); }

        // =============================== DÒ TIA ===============================
        private bool ClipRay(float ox, float oy, float oz, float dx, float dy, float dz, ref float t0, ref float t1)
        {
            if (Clips != null) foreach (RtClip c in Clips) if (!ClipOne(c, ox, oy, oz, dx, dy, dz, ref t0, ref t1)) return false;
            return true;
        }
        private bool ClipOne(RtClip Clip, float ox, float oy, float oz, float dx, float dy, float dz, ref float t0, ref float t1)
        {
            double px = ox + Origin[0] - Clip.O[0], py = oy + Origin[1] - Clip.O[1], pz = oz + Origin[2] - Clip.O[2];
            for (int i = 0; i < 3; i++)
            {
                double[] a = i == 0 ? Clip.X : i == 1 ? Clip.Y : Clip.Z;
                double o = px * a[0] + py * a[1] + pz * a[2], d = dx * a[0] + dy * a[1] + dz * a[2];
                if (Math.Abs(d) < 1e-9) { if (o < Clip.Min[i] || o > Clip.Max[i]) return false; continue; }
                double u = (Clip.Min[i] - o) / d, v = (Clip.Max[i] - o) / d; if (u > v) { double s = u; u = v; v = s; }
                if (u > t0) t0 = (float)u; if (v < t1) t1 = (float)v; if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>Tìm mặt gần nhất (any = chỉ cần biết có vật chắn). Vật trong suốt cho tia lọt qua theo tỷ lệ.</summary>
        internal bool Hit(int[] stack, ref uint rng, bool any, float ox, float oy, float oz, float dx, float dy, float dz, float tmin, float tmax, out int tri, out float tu, out float tv, out float th)
        {
            tri = -1; tu = tv = 0; th = tmax;
            if (_nodes == null || !ClipRay(ox, oy, oz, dx, dy, dz, ref tmin, ref tmax)) return false;
            th = tmax; float ix = 1 / (Math.Abs(dx) < 1e-12f ? 1e-12f : dx), iy = 1 / (Math.Abs(dy) < 1e-12f ? 1e-12f : dy), iz = 1 / (Math.Abs(dz) < 1e-12f ? 1e-12f : dz);
            Node[] nodes = _nodes; float[] T = _t; int sp = 0, cur = 0;
            if (Box(ref nodes[0], ox, oy, oz, ix, iy, iz, tmin, th) == float.MaxValue) return false;
            while (true)
            {
                int cnt = nodes[cur].Count, left = nodes[cur].Left;
                if (cnt > 0)
                {
                    for (int i = left; i < left + cnt; i++)
                    {
                        int k = i * 9; float ax = T[k + 3], ay = T[k + 4], az = T[k + 5], bx = T[k + 6], by = T[k + 7], bz = T[k + 8];
                        float px = dy * bz - dz * by, py = dz * bx - dx * bz, pz = dx * by - dy * bx, det = ax * px + ay * py + az * pz;
                        if (det > -1e-14f && det < 1e-14f) continue;
                        float inv = 1 / det, sx = ox - T[k], sy = oy - T[k + 1], sz = oz - T[k + 2], u = (sx * px + sy * py + sz * pz) * inv;
                        if (u < 0 || u > 1) continue;
                        float qx = sy * az - sz * ay, qy = sz * ax - sx * az, qz = sx * ay - sy * ax, v = (dx * qx + dy * qy + dz * qz) * inv;
                        if (v < 0 || u + v > 1) continue;
                        float t = (bx * qx + by * qy + bz * qz) * inv;
                        if (t <= tmin || t >= th) continue;
                        int al = (_tc[i] >> 24) & 127; if (al < 127 && Rnd(ref rng) * 127 > al) continue;
                        th = t; tri = i; tu = u; tv = v; if (any) return true;
                    }
                }
                else
                {
                    float d0 = Box(ref nodes[left], ox, oy, oz, ix, iy, iz, tmin, th), d1 = Box(ref nodes[left + 1], ox, oy, oz, ix, iy, iz, tmin, th);
                    if (d0 != float.MaxValue || d1 != float.MaxValue)
                    {
                        if (d0 <= d1) { cur = left; if (d1 != float.MaxValue) stack[sp++] = left + 1; }
                        else { cur = left + 1; if (d0 != float.MaxValue) stack[sp++] = left; }
                        continue;
                    }
                }
                if (sp == 0) break; cur = stack[--sp];
            }
            return tri >= 0;
        }
        private static float Box(ref Node n, float ox, float oy, float oz, float ix, float iy, float iz, float t0, float t1)
        {
            float a = (n.X0 - ox) * ix, b = (n.X1 - ox) * ix; if (a > b) { float s = a; a = b; b = s; } if (a > t0) t0 = a; if (b < t1) t1 = b;
            a = (n.Y0 - oy) * iy; b = (n.Y1 - oy) * iy; if (a > b) { float s = a; a = b; b = s; } if (a > t0) t0 = a; if (b < t1) t1 = b;
            a = (n.Z0 - oz) * iz; b = (n.Z1 - oz) * iz; if (a > b) { float s = a; a = b; b = s; } if (a > t0) t0 = a; if (b < t1) t1 = b;
            return t0 <= t1 * 1.00001f ? t0 : float.MaxValue;
        }
        internal static float Rnd(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s >> 8) * (1f / 16777216f); }
        internal int ColorOf(int tri) { return _tc[tri]; }
        /// <summary>Pháp tuyến mặt (g) và pháp tuyến mịn (n), cả hai quay về phía tia.</summary>
        internal void Normal(int tri, float u, float v, float dx, float dy, float dz, out float gx, out float gy, out float gz, out float nx, out float ny, out float nz)
        {
            int k = tri * 9; float ax = _t[k + 3], ay = _t[k + 4], az = _t[k + 5], bx = _t[k + 6], by = _t[k + 7], bz = _t[k + 8];
            gx = ay * bz - az * by; gy = az * bx - ax * bz; gz = ax * by - ay * bx; float l = (float)Math.Sqrt(gx * gx + gy * gy + gz * gz); if (l < 1e-20f) l = 1; gx /= l; gy /= l; gz /= l;
            if (gx * dx + gy * dy + gz * dz > 0) { gx = -gx; gy = -gy; gz = -gz; }
            nx = gx; ny = gy; nz = gz; k = tri * 3; if (_tn[k] == int.MinValue || _tn[k + 1] == int.MinValue || _tn[k + 2] == int.MinValue) return;
            float x0, y0, z0, x1, y1, z1, x2, y2, z2, w = 1 - u - v; Unpack(_tn[k], out x0, out y0, out z0); Unpack(_tn[k + 1], out x1, out y1, out z1); Unpack(_tn[k + 2], out x2, out y2, out z2);
            nx = x0 * w + x1 * u + x2 * v; ny = y0 * w + y1 * u + y2 * v; nz = z0 * w + z1 * u + z2 * v; l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (l < 1e-6f) { nx = gx; ny = gy; nz = gz; return; }
            nx /= l; ny /= l; nz /= l; float s = nx * gx + ny * gy + nz * gz; if (s < 0) { nx = -nx; ny = -ny; nz = -nz; s = -s; }
            if (s < .3f || nx * dx + ny * dy + nz * dz > 0) { nx = gx; ny = gy; nz = gz; }
        }
    }

    /// <summary>1 lần render: nắng có bóng mềm + ánh sáng trời + phản xạ nhẹ, tăng dần độ mịn. Start() rồi đọc Progress, Snapshot().</summary>
    public class RtRender
    {
        public readonly int W, H, Spp, Light; private readonly RtScene _s; private readonly RtCamera _c;
        private float[] _acc; private int[] _rows; private int _next, _alive; private volatile bool _stop; private const int K = 11;   // màu 3, vật liệu 3, pháp tuyến 3, sâu, số tia trúng
        public Exception Error; public Action Done;
        public RtRender(RtScene s, RtCamera c, int w, int h, int spp, int light) { _s = s; _c = c; W = w; H = h; Spp = Math.Max(1, spp); Light = light; }
        public double Progress { get { return Math.Min(1, (double)Math.Min(_next, (long)Spp * H) / ((long)Spp * H)); } }
        public bool Stopped { get { return _stop; } }
        public void Cancel() { _stop = true; }

        public void Start()
        {
            Thread t0 = new Thread(() =>
            {
                try
                {
                    _s.Build(); _acc = new float[(long)W * H * K]; _rows = new int[H]; Setup();
                    int n = Math.Max(1, Environment.ProcessorCount - 1); _alive = n;
                    for (int i = 0; i < n; i++) { Thread t = new Thread(Work); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); }
                }
                catch (Exception ex) { Error = ex; if (Done != null) Done(); }
            });
            t0.IsBackground = true; t0.Priority = ThreadPriority.BelowNormal; t0.Start();
        }

        // =============================== ÁNH SÁNG ===============================
        private float[] _o = new float[3], _r, _u, _f, _sun, _sunC, _skyLo, _skyHi, _sx, _sy; private float _far, _soft, _back;
        private static float[] Unit(double x, double y, double z) { double l = Math.Sqrt(x * x + y * y + z * z); if (l < 1e-12) l = 1; return new float[] { (float)(x / l), (float)(y / l), (float)(z / l) }; }
        private void Setup()
        {
            double[] og = _s.Origin ?? new double[3]; for (int i = 0; i < 3; i++) _o[i] = (float)(_c.Eye[i] - og[i]);
            _r = Unit(_c.R[0], _c.R[1], _c.R[2]); _u = Unit(_c.U[0], _c.U[1], _c.U[2]); _f = Unit(_c.F[0], _c.F[1], _c.F[2]);
            double far = 0; for (int i = 0; i < 3; i++) { double a = Math.Max(Math.Abs(_s.Lo[i] - _o[i]), Math.Abs(_s.Hi[i] - _o[i])); far += a * a; }
            _back = _c.Persp ? 0 : (float)Math.Sqrt(far) + 1; _far = (float)Math.Sqrt(far) * 2 + 10;
            // Nắng chiếu từ sau lưng, lệch trái máy ảnh nên mặt đang nhìn luôn sáng và có bóng đổ
            double hx = -_f[0], hy = -_f[1]; if (Math.Sqrt(hx * hx + hy * hy) < .2) { hx = -_u[0]; hy = -_u[1]; }
            float[] h = Unit(hx, hy, 0); double an = (Light == 1 ? 62 : 38) * Math.PI / 180, el = (Light == 1 ? 26 : Light == 2 ? 62 : 50) * Math.PI / 180;
            double x = h[0] * Math.Cos(an) + h[1] * Math.Sin(an), y = -h[0] * Math.Sin(an) + h[1] * Math.Cos(an);
            _sun = Unit(x * Math.Cos(el), y * Math.Cos(el), Math.Sin(el)); _soft = Light == 2 ? .30f : Light == 1 ? .045f : .035f;
            _sunC = Light == 2 ? new float[] { 1.25f, 1.25f, 1.25f } : Light == 1 ? new float[] { 3.0f, 1.95f, 1.05f } : new float[] { 2.5f, 2.35f, 2.1f };
            _skyLo = Light == 2 ? new float[] { .75f, .75f, .76f } : Light == 1 ? new float[] { .62f, .46f, .38f } : new float[] { .55f, .56f, .58f };
            _skyHi = Light == 2 ? new float[] { 1.15f, 1.15f, 1.17f } : Light == 1 ? new float[] { .50f, .58f, .85f } : new float[] { .62f, .78f, 1.02f };
            float[] a0 = Math.Abs(_sun[2]) < .9f ? new float[] { 0, 0, 1 } : new float[] { 1, 0, 0 };
            _sx = Unit(_sun[1] * a0[2] - _sun[2] * a0[1], _sun[2] * a0[0] - _sun[0] * a0[2], _sun[0] * a0[1] - _sun[1] * a0[0]);
            _sy = new float[] { _sun[1] * _sx[2] - _sun[2] * _sx[1], _sun[2] * _sx[0] - _sun[0] * _sx[2], _sun[0] * _sx[1] - _sun[1] * _sx[0] };
        }

        private static readonly float[] Lin = MakeLin();
        private static float[] MakeLin() { float[] l = new float[256]; for (int i = 0; i < 256; i++) l[i] = (float)Math.Min(.88, Math.Max(.012, Math.Pow(i / 255.0, 2.2))); return l; }
        private static uint Hash(uint a) { a = (a ^ 61) ^ (a >> 16); a *= 9; a ^= a >> 4; a *= 0x27d4eb2d; a ^= a >> 15; return a == 0 ? 1u : a; }
        private static float Fr(float x) { return x - (float)Math.Floor(x); }

        private void Ray(float px, float py, out float ox, out float oy, out float oz, out float dx, out float dy, out float dz)
        {
            float x = (float)(_c.OffX + (px / W * 2 - 1) * _c.HalfW), y = (float)(_c.OffY + (1 - py / H * 2) * _c.HalfH);
            if (_c.Persp)
            {
                ox = _o[0]; oy = _o[1]; oz = _o[2]; float d = (float)_c.Dist;
                dx = _f[0] * d + _r[0] * x + _u[0] * y; dy = _f[1] * d + _r[1] * x + _u[1] * y; dz = _f[2] * d + _r[2] * x + _u[2] * y;
                float l = 1 / (float)Math.Sqrt(dx * dx + dy * dy + dz * dz); dx *= l; dy *= l; dz *= l;
            }
            else
            {
                ox = _o[0] + _r[0] * x + _u[0] * y - _f[0] * _back; oy = _o[1] + _r[1] * x + _u[1] * y - _f[1] * _back; oz = _o[2] + _r[2] * x + _u[2] * y - _f[2] * _back;
                dx = _f[0]; dy = _f[1]; dz = _f[2];
            }
        }

        private void Work()
        {
            try
            {
                int[] st = new int[128]; long total = (long)Spp * H;
                while (!_stop) { int k = Interlocked.Increment(ref _next) - 1; if (k >= total) break; Row(st, k / H, k % H); Interlocked.Increment(ref _rows[k % H]); }
            }
            catch (Exception ex) { Error = ex; _stop = true; }
            if (Interlocked.Decrement(ref _alive) == 0 && Done != null) Done();
        }

        private void Row(int[] st, int pass, int y)
        {
            float g1 = pass * .7548776662f, g2 = pass * .5698402910f, eps = Math.Max(.003f, _far * 2e-6f);
            for (int x = 0; x < W; x++)
            {
                uint pix = Hash((uint)(y * W + x) * 2 + 1), rng = Hash(pix + (uint)pass * 7919u);
                float h1 = (pix & 0xFFFF) / 65536f, h2 = (pix >> 16) / 65536f, a = Fr(h1 + g1), b = Fr(h2 + g2), c = Fr(h2 + g1 + .37f), e = Fr(h1 + g2 + .71f);
                float ox, oy, oz, dx, dy, dz, u, v, t; int tri;
                Ray(x + a, y + b, out ox, out oy, out oz, out dx, out dy, out dz);
                if (!_s.Hit(st, ref rng, false, ox, oy, oz, dx, dy, dz, 0, _far, out tri, out u, out v, out t)) continue;
                float gx, gy, gz, nx, ny, nz; _s.Normal(tri, u, v, dx, dy, dz, out gx, out gy, out gz, out nx, out ny, out nz);
                int col = _s.ColorOf(tri); float ar = Lin[(col >> 16) & 255], ag = Lin[(col >> 8) & 255], ab = Lin[col & 255]; bool shiny = col < 0;
                float px = ox + dx * t + gx * eps, py = oy + dy * t + gy * eps, pz = oz + dz * t + gz * eps, lr = 0, lg = 0, lb = 0, sr = 0, sg = 0, sb = 0;
                // Nắng
                float ra = (float)Math.Sqrt(c) * _soft, ph = 6.2831853f * e, ca = (float)Math.Cos(ph), sa = (float)Math.Sin(ph);
                float lx = _sun[0] + (_sx[0] * ca + _sy[0] * sa) * ra, ly = _sun[1] + (_sx[1] * ca + _sy[1] * sa) * ra, lz = _sun[2] + (_sx[2] * ca + _sy[2] * sa) * ra, l = 1 / (float)Math.Sqrt(lx * lx + ly * ly + lz * lz); lx *= l; ly *= l; lz *= l;
                float nl = nx * lx + ny * ly + nz * lz, u2, v2, t2; int tr2;
                if (nl > 0 && gx * lx + gy * ly + gz * lz > 0 && !_s.Hit(st, ref rng, true, px, py, pz, lx, ly, lz, 0, _far, out tr2, out u2, out v2, out t2))
                {
                    lr += _sunC[0] * nl; lg += _sunC[1] * nl; lb += _sunC[2] * nl;
                    if (shiny) { float hx = lx - dx, hy = ly - dy, hz = lz - dz, hl = 1 / (float)Math.Sqrt(hx * hx + hy * hy + hz * hz), nh = Math.Max(0, (nx * hx + ny * hy + nz * hz) * hl); float s = (float)Math.Pow(nh, 48) * .32f * nl; sr += _sunC[0] * s; sg += _sunC[1] * s; sb += _sunC[2] * s; }
                }
                // Ánh sáng trời, vật ở gần che bớt và hắt màu lại
                float z = 2 * a - 1, rr = (float)Math.Sqrt(Math.Max(0, 1 - z * z)), p2 = 6.2831853f * b, wx = nx * 1.001f + rr * (float)Math.Cos(p2), wy = ny * 1.001f + rr * (float)Math.Sin(p2), wz = nz * 1.001f + z; l = (float)Math.Sqrt(wx * wx + wy * wy + wz * wz); wx /= l; wy /= l; wz /= l;
                float sk = wz * .5f + .5f, kr = _skyLo[0] + (_skyHi[0] - _skyLo[0]) * sk, kg = _skyLo[1] + (_skyHi[1] - _skyLo[1]) * sk, kb = _skyLo[2] + (_skyHi[2] - _skyLo[2]) * sk;
                const float reach = 16f;
                if (_s.Hit(st, ref rng, false, px, py, pz, wx, wy, wz, 0, reach, out tr2, out u2, out v2, out t2))
                {
                    int c2 = _s.ColorOf(tr2); float far = t2 / reach, near = (1 - far) * .42f; far *= far;
                    kr *= far + near * Lin[(c2 >> 16) & 255]; kg *= far + near * Lin[(c2 >> 8) & 255]; kb *= far + near * Lin[c2 & 255];
                }
                lr += kr; lg += kg; lb += kb;
                float hd = Math.Max(0, -(nx * dx + ny * dy + nz * dz)); lr += .16f * hd; lg += .16f * hd; lb += .16f * hd;   // đèn phụ theo máy ảnh, để trong nhà không tối đen
                if (shiny)
                {
                    float q = 2 * (nx * dx + ny * dy + nz * dz), qx = dx - q * nx, qy = dy - q * ny, qz = dz - q * nz, m = 1 - hd, fr = .05f + .45f * m * m * m * m;
                    if (!_s.Hit(st, ref rng, true, px, py, pz, qx, qy, qz, 0, reach, out tr2, out u2, out v2, out t2)) { sk = qz * .5f + .5f; sr += (_skyLo[0] + (_skyHi[0] - _skyLo[0]) * sk) * fr; sg += (_skyLo[1] + (_skyHi[1] - _skyLo[1]) * sk) * fr; sb += (_skyLo[2] + (_skyHi[2] - _skyLo[2]) * sk) * fr; }
                }
                long i = ((long)y * W + x) * K;
                _acc[i] += ar * lr + sr; _acc[i + 1] += ag * lg + sg; _acc[i + 2] += ab * lb + sb; _acc[i + 3] += ar; _acc[i + 4] += ag; _acc[i + 5] += ab;
                _acc[i + 6] += nx; _acc[i + 7] += ny; _acc[i + 8] += nz; _acc[i + 9] += t; _acc[i + 10] += 1;
            }
        }

        // =============================== RA ẢNH ===============================
        /// <summary>Lấy ảnh tới thời điểm này. smooth = khử hạt (dùng cho ảnh cuối).</summary>
        public Bitmap Snapshot(bool smooth)
        {
            if (_acc == null) return null;
            int n = W * H; float[] c = new float[n * 3]; int[] rows = (int[])_rows.Clone();
            Parallel.For(0, n, i => { long k = (long)i * K; float w = _acc[k + 10]; if (w <= 0) return; for (int j = 0; j < 3; j++) c[i * 3 + j] = _acc[k + j] / Math.Max(_acc[k + 3 + j], 1e-4f); });
            if (smooth) for (int s = 1; s <= 4; s *= 2) c = Filter(c, s);
            // Độ sáng tự chỉnh theo phần có vật
            double sum = 0; long cn = 0; float ex = 1;
            for (int i = 0; i < n; i += 7) { long k = (long)i * K; float w = _acc[k + 10]; if (w <= 0) continue; sum += Math.Log(1e-3 + (.3 * c[i * 3] * _acc[k + 3] + .59 * c[i * 3 + 1] * _acc[k + 4] + .11 * c[i * 3 + 2] * _acc[k + 5]) / w); cn++; }
            if (cn > 0) ex = (float)Math.Max(.45, Math.Min(5, (Light == 1 ? .27 : .31) / Math.Exp(sum / cn)));
            byte[] o = new byte[n * 4];
            Parallel.For(0, H, y =>
            {
                float f = 1 - (float)y / H; float[] bg = Light == 2 ? new float[] { .965f, .97f, .975f } : Light == 1 ? new float[] { .95f + f * .03f, .90f - f * .05f, .84f - f * .10f } : new float[] { .95f - f * .17f, .96f - f * .08f, .97f + f * .01f };
                int pass = Math.Max(1, rows[y]);
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; long k = (long)i * K; float w = _acc[k + 10], cv = Math.Min(1, w / pass);
                    for (int j = 0; j < 3; j++)
                    {
                        float q = 0; if (w > 0) { q = c[i * 3 + j] * _acc[k + 3 + j] / w * ex; q = q * (2.51f * q + .03f) / (q * (2.43f * q + .59f) + .14f); q = (float)Math.Pow(Math.Max(0, Math.Min(1, q)), 1 / 2.2); }
                        o[i * 4 + 2 - j] = (byte)Math.Max(0, Math.Min(255, (q * cv + bg[j] * (1 - cv)) * 255 + .5f));
                    }
                    o[i * 4 + 3] = 255;
                }
            });
            Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppRgb); BitmapData d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try { Marshal.Copy(o, 0, d.Scan0, o.Length); } finally { b.UnlockBits(d); }
            return b;
        }

        /// <summary>Khử hạt giữ cạnh: chỉ trộn với điểm cùng mặt phẳng, cùng hướng, độ sáng gần nhau.</summary>
        private float[] Filter(float[] c, int step)
        {
            float[] o = new float[c.Length]; float[] kw = { 1f, .667f, .1667f }; float sl = Math.Min(.9f, 1.9f / (float)Math.Sqrt(Spp)) / step + .02f, foot = (float)(_c.HalfW * 2 / W);
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; long k = (long)i * K; float w = _acc[k + 10]; if (w <= 0) continue;
                    float nx = _acc[k + 6], ny = _acc[k + 7], nz = _acc[k + 8], l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz) + 1e-9f, z = _acc[k + 9] / w; nx /= l; ny /= l; nz /= l;
                    float ox, oy, oz, dx, dy, dz; Ray(x + .5f, y + .5f, out ox, out oy, out oz, out dx, out dy, out dz); float px = ox + dx * z, py = oy + dy * z, pz = oz + dz * z, fp = foot * (_c.Persp ? z / (float)_c.Dist : 1) * (step * 1.5f + 1) + .004f;
                    float li = c[i * 3] + c[i * 3 + 1] + c[i * 3 + 2], s0 = 0, s1 = 0, s2 = 0, sw = 0;
                    for (int v = -2; v <= 2; v++)
                    {
                        int yy = y + v * step; if (yy < 0 || yy >= H) continue;
                        for (int u = -2; u <= 2; u++)
                        {
                            int xx = x + u * step; if (xx < 0 || xx >= W) continue; int q = yy * W + xx; long m = (long)q * K; float w2 = _acc[m + 10]; if (w2 <= 0) continue;
                            float r = kw[Math.Abs(u)] * kw[Math.Abs(v)];
                            if (q != i)
                            {
                                float ax = _acc[m + 6], ay = _acc[m + 7], az = _acc[m + 8], al = (float)Math.Sqrt(ax * ax + ay * ay + az * az) + 1e-9f, dn = (ax * nx + ay * ny + az * nz) / al; if (dn < .8f) continue;
                                dn *= dn; dn *= dn; dn *= dn; dn *= dn;
                                Ray(xx + .5f, yy + .5f, out ox, out oy, out oz, out dx, out dy, out dz); float z2 = _acc[m + 9] / w2, pd = Math.Abs((ox + dx * z2 - px) * nx + (oy + dy * z2 - py) * ny + (oz + dz * z2 - pz) * nz); if (pd > fp) continue;
                                float lq = c[q * 3] + c[q * 3 + 1] + c[q * 3 + 2], dl = Math.Abs(lq - li) / (.5f * (lq + li) + .1f) / sl; r *= dn * (float)Math.Exp(-dl * dl * .5f);
                            }
                            s0 += c[q * 3] * r; s1 += c[q * 3 + 1] * r; s2 += c[q * 3 + 2] * r; sw += r;
                        }
                    }
                    o[i * 3] = s0 / sw; o[i * 3 + 1] = s1 / sw; o[i * 3 + 2] = s2 / sw;
                }
            });
            return o;
        }
    }
}
