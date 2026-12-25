// Kiểm tra Dựng Cầu Thang Bộ ngoài Revit: trang thật + cửa sổ thật + phần tính StairPlan thật; phần đụng Revit (StairBuilder) thay bằng ghi lại dữ liệu nhận được.
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool; using Form = System.Windows.Forms.Form;

class ThangThu : StairWebForm
{
    public List<string> Viec = new List<string>(); public bool Im, Rong, CaoDoi; public string DuAn = "D:\\Du an\\A.rvt", Loi; public StairOpt O_; public List<StairFloor> Fs;
    public object[] Lv = Tang(0, 3600, 6900, 10200); public double[] Bam = new double[] { 0, 0, 1500, 0 }, Net;
    public ThangThu() : base(null) { }
    public static object[] Tang(params double[] z) { return z.Select((v, i) => (object)O("id", (i + 1).ToString(), "n", i == 1 ? "Tầng <b>2</b>" : "Tầng " + (i + 1), "z", v, "c", true)).ToArray(); }
    public double Z(string id) { return (double)((Dictionary<string, object>)Lv[int.Parse(id) - 1])["z"]; }
    public StairSpot Cho { get { return Spot; } } public StairGuideModel G { get { return Guide; } }
    protected override void Load()
    {
        Viec.Add("load");
        SendData(DuAn, Rong ? new object[0] : Lv, new object[] { O("n", StairBuilder.OwnName, "own", true, "t", 0, "tl", 0), O("n", "Cast-In-Place Stair: <i>Mono</i>", "own", false, "t", 200, "tl", 180), O("n", "Assembled Stair: 190", "own", false, "t", 0, "tl", 0) }, new List<string> { "900mm Pipe", "Kính <b>" }, Rong ? "Dự án cần ít nhất 2 Level." : null, Rong);
    }
    protected override void Pick() { Viec.Add("pick"); if (Im) return; string e; StairSpot s = StairPlan.Foot(new double[] { Bam[0], Bam[1] }, new double[] { Bam[2], Bam[3] }, new double[0], out e); if (s == null) Say(e, true); else SendPos(s, "Đã lấy hướng lên."); }
    protected override void Land(bool pick) { Viec.Add("land " + pick); if (Im) return; string e = null; double[] p = pick ? Net : StairPlan.LandLine(new double[] { Net[0], Net[1] }, new double[] { Net[2], Net[3] }, new double[] { Math.Atan2(Spot.Dy, Spot.Dx) }, out e); if (p == null) Say(e, true); else SendLand(p, "Đã lấy line chiếu nghỉ."); }
    protected override void SelectBuilt() { Viec.Add("sel"); Say("Đã chọn 3 thang trên Revit.", false); }
    protected override void Make(StairOpt o, List<StairFloor> fs, bool redo) { Viec.Add("dung " + redo); O_ = o; Fs = fs; Loi = CheckAll(o, fs, f => Z(f.B) - Z(f.A) + (CaoDoi ? 30 : 0)); if (Im) return; if (Loi != null) Say(Loi, true); else Done("Đã dựng " + fs.Count + " thang.", true, false); }
}

partial class KiemTraWeb
{
    static partial class Web
    {
        const string T0 = "const go=(k,v)=>{$(k).value=v;$(k).oninput?$(k).oninput():0;$(k).onchange&&$(k).onchange()},bam=k=>$(k).click(),tich=(k,v)=>{if($(k).checked!=!!v)$(k).click()},tt=()=>ST.map(s=>s.ns.join('+')).join(' '),cao=()=>ST.map(s=>f1(s.g.h)).join(' ');";
        static async Task Tk(Form w, string ten, string js, string can) { string r = (await JS(w, T0 + js)).Replace("\\u003C", "<"); can = "\"" + can + "\""; Ok(ten, r == can, r == can ? null : r + " (can " + can + ")"); }
        static async Task Tl(Form w, string js) { string r = await JS(w, T0 + "try{" + js + "}catch(e){return String(e)}"); if (r != "null") Ok("JS " + js, false, r); await Task.Delay(220); }
        static bool Gan(double[] a, double x, double y) { return Math.Abs(a[0] - x) < .7 && Math.Abs(a[1] - y) < .7; }

        /// <summary>Soi hình thang C# nhận được trong tọa độ bản vẽ: chân thang đúng điểm bấm, đúng hướng, đúng bên rẽ, các tầng nối nhau đúng sàn, chiếu nghỉ tới đúng line.</summary>
        static string Soi(ThangThu w, bool phai, double[] net)
        {
            if (w.Loi != null) return w.Loi; StairOpt o = w.O_; StairSpot s = StairPlan.Place(w.Cho, o);
            double ax = w.Bam[0], ay = w.Bam[1], dx = w.Bam[2] - ax, dy = w.Bam[3] - ay, dl = Math.Sqrt(dx * dx + dy * dy); dx /= dl; dy /= dl; if (o.Right != phai) return "sai bên rẽ";
            for (int i = 0; i < w.Fs.Count; i++)
            {
                StairFloor f = w.Fs[i]; double h = w.Z(f.B) - w.Z(f.A); if (i > 0 && f.A != w.Fs[i - 1].B) return "tầng " + i + " không nối tầng dưới";
                StairRunData a = f.Runs[0], z = f.Runs[f.Runs.Count - 1]; double[] p = StairPlan.Map(s, a.X, o.W / 2), q = StairPlan.Map(s, a.E, o.W / 2);
                if (!Gan(p, ax, ay)) return "chân thang tầng " + i + " lệch điểm bấm"; double ln = (a.N - 1) * o.B; if (!Gan(q, ax + dx * ln, ay + dy * ln)) return "vế đầu sai hướng";
                if (Math.Abs(z.Z + z.N * h / f.N - h) > .01) return "đầu vế cuối không tới sàn trên";
                if (o.Kind == 0) { double[] v = StairPlan.Map(s, f.Runs[1].E, o.W + o.Gap + o.W / 2); double c = dx * (v[1] - ay) - dy * (v[0] - ax); if (Math.Abs(c - (phai ? -1 : 1) * (o.W + o.Gap)) > .7) return "vế 2 sai bên"; if (Math.Abs(StairPlan.LocalY(s, v[0], v[1]) - (o.W + o.Gap + o.W / 2)) > .01) return "đổi tọa độ sai"; }
                if (net != null) { StairLandData l = f.Lands[0]; double nx = net[2] - net[0], ny = net[3] - net[1], nl = Math.Sqrt(nx * nx + ny * ny); foreach (int k in new int[] { 1, 2 }) { double[] v = StairPlan.Map(s, l.P[k][0], l.P[k][1]); if (Math.Abs(nx * (v[1] - net[1]) - ny * (v[0] - net[0])) / nl > .7) return "chiếu nghỉ tầng " + i + " không tới line"; } }
            }
            return "";
        }

        /// <summary>Biên dịch hết mã dựng thang với DLL Revit của lượt này: thiếu hàm API nào thì lộ ra ngay, không đợi tới lúc bấm trong Revit.</summary>
        static void ThuApi()
        {
            System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
            int n = 0; string hong = ""; List<Type> ts = new List<Type> { typeof(StairBuilder), typeof(StairBuilder).Assembly.GetType("HDTool.StairFailures"), typeof(StairBuilder).Assembly.GetType("HDTool.StairPick") }; ts.AddRange(typeof(StairBuilder).GetNestedTypes(bf));
            foreach (Type t in ts) { if (t.ContainsGenericParameters) continue; foreach (System.Reflection.MethodInfo m in t.GetMethods(bf)) { if (m.IsAbstract || m.ContainsGenericParameters) continue; try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); n++; } catch (Exception ex) { hong += m.Name + ": " + ex.Message.Split('\n')[0] + " "; } } }
            Ok("Ma dung thang khop DLL Revit cua luot nay", hong == "" && n > 20, n + " ham. " + hong);
        }
        /// <summary>Nét nổi trên mặt bằng: đổi tọa độ, vẽ thử ra ảnh, lớp phủ bấm xuyên và không giành bàn phím.</summary>
        static void ThuNet()
        {
            double g = 20 * Math.PI / 180; StairGuideMap m = new StairGuideMap { Win = new Rectangle(300, 200, 1000, 600), X0 = 0, X1 = 10000, Y0 = -2000, Y1 = 4000, Rx = Math.Cos(g), Ry = Math.Sin(g), Ux = -Math.Sin(g), Uy = Math.Cos(g) };
            double[] p = m.Mm(new Point(700, 350)); PointF q = m.Px(p[0], p[1]); Ok("Net noi: doi toa do qua lai, view xoay 20 do", Math.Abs(q.X - 400) < .01 && Math.Abs(q.Y - 150) < .01, q.ToString());
            StairGuideModel d = new StairGuideModel { Mode = 1, First = new double[] { 1000, 0 }, Refs = new double[] { 0 } }; m = new StairGuideMap { Win = new Rectangle(0, 0, 1000, 600), X0 = 0, X1 = 10000, Y0 = -3000, Y1 = 3000 };
            List<StairGuideLine> l = d.Lines(new double[] { 5000, 100 }); Ok("Net noi: huong len chay theo chuot, nan thang, ghi goc", l.Count == 1 && l[0].Arrow && Math.Abs(l[0].P[3]) < 1e-6 && l[0].Text == "Hướng lên, 0 độ, đã nắn thẳng", l[0].Text); Ok("Net noi: 2 diem trung nhau khong loi", d.Lines(new double[] { 1000, 0 }).Count == 1 && d.Lines(null).Count == 1, null);
            Func<List<StairGuideLine>, StairGuideMap, Bitmap> ve = (a, b) => { Bitmap t = new Bitmap(1000, 600); using (Graphics x = Graphics.FromImage(t)) { x.Clear(StairGuideModel.Key); StairGuideModel.Draw(x, b, a, 1); } return t; };
            using (Bitmap b = ve(l, m)) { Func<int, int, Color, bool> la = (x, y, c) => b.GetPixel(x, y).ToArgb() == c.ToArgb(); Ok("Net noi: net cam day 5, vien toi, xung quanh trong suot", la(250, 300, StairGuideModel.Up) && la(250, 298, StairGuideModel.Up) && la(250, 304, StairGuideModel.Dark) | la(250, 303, StairGuideModel.Dark) && la(250, 312, StairGuideModel.Key) && la(485, 300, StairGuideModel.Up), b.GetPixel(250, 303).ToString()); }
            d.Mode = 2; l = d.Lines(new double[] { 1050, 2000 }); Ok("Net noi: line chieu nghi mau xanh, ghi chieu dai", l.Count == 1 && l[0].C == StairGuideModel.Edge && l[0].Text == "2001 mm, đã nắn thẳng", l[0].Text);
            d.Mode = 0; d.First = null; d.Shown = true; d.Spot = new StairSpot { X = 1000, Dx = 1 }; d.Land = new double[] { 5000, -1000, 5000, 1000 }; d.Ghost.Add(new double[] { 1000, -600, 1000, 600 }); l = d.Lines(null); Ok("Net noi: ve xong van giu huong len, mep chieu nghi, khung thang", l.Count == 3 && l.Count(x => x.Thin) == 1 && l.Any(x => x.Text == "Mép chiếu nghỉ"), l.Count.ToString());
            using (ve(l, new StairGuideMap { Win = m.Win, X0 = 2999.9999, X1 = 3000.0001, Y0 = -.0001, Y1 = .0001 })) Ok("Net noi: phong cuc sat khong loi", true, null); d.Shown = false; Ok("Net noi: dung xong thi tat", !d.Any && d.Lines(null).Count == 0, null);
            IntPtr truoc = GetForegroundWindow(); using (StairGuideForm f = new StairGuideForm()) { f.Put(m, l); f.Show(); Application.DoEvents(); int s = GetWindowLong(f.Handle, -20); Ok("Lop phu: bam xuyen, khong gianh focus, dung cho view", (s & 0x20) != 0 && (s & 0x08000000) != 0 && (s & 0x80) != 0 && f.Bounds == m.Win && !f.ContainsFocus && GetForegroundWindow() == truoc, s.ToString("x") + " " + f.Bounds); }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        static void ThuTinh()
        {
            ThuApi(); ThuNet();
            string e; Func<double, double> rad = x => x * Math.PI / 180; Func<double, double[], StairSpot> huong = (g, refs) => StairPlan.Foot(new double[] { 1000, 2000 }, new double[] { 1000 + 900 * Math.Cos(rad(g)), 2000 + 900 * Math.Sin(rad(g)) }, refs.Select(rad).ToArray(), out e);
            StairSpot s = huong(70.6, new double[0]); Ok("1 duong xien: giu dung huong", s != null && !s.Straight && Math.Abs(StairPlan.Skew(s) + 19.4) < .001, null);
            s = huong(72, new double[] { 70.6, 0 }); Ok("Lech 1,4 do so voi tuong: nan theo tuong", s.Straight && Math.Abs(StairPlan.Skew(s) + 19.4) < .001, null); s = huong(-108.2, new double[] { 160.6 }); Ok("Ve nguoc, tuong vuong goc: van nan, giu chieu di xuong", s.Straight && s.Dy < 0 && Math.Abs(StairPlan.Skew(s) + 19.4) < .001, null);
            s = huong(75, new double[] { 70.6 }); Ok("Lech hon 3 do: khong nan", !s.Straight && Math.Abs(StairPlan.Skew(s) + 15) < .001, null); s = huong(89, new double[0]); Ok("Khong co tuong: nan theo truc doc", s.Straight && Math.Abs(StairPlan.Skew(s)) < 1e-6, null);
            StairPlan.Foot(new double[] { 0, 0 }, new double[] { 100, 0 }, new double[0], out e); Ok("2 diem qua gan: bao loi", e != null, null); StairPlan.LandLine(new double[] { 0, 0 }, new double[] { 0, 100 }, new double[0], out e); Ok("Line chieu nghi qua ngan: bao loi", e != null, null);
            double[] g1 = StairPlan.Nearest(new double[][] { new double[] { 0, 0, 1000, 0 }, new double[] { 0, 30, 1000, 30 }, new double[] { 500, 18, 500, 19 } }, 500, 18, 20); Ok("Pick line: lay net gan nhat, bo net dung", g1 != null && g1[1] == 30 && StairPlan.Nearest(new double[][] { new double[] { 0, 0, 1000, 0 } }, 500, 40, 20) == null, null);
            StairSpot ph = StairPlan.Place(huong(0, new double[0]), new StairOpt { W = 1400, Gap = 200, Right = true }); double[] m = StairPlan.Map(ph, 0, 3000); Ok("Re phai: khung thang nam ben phai", Gan(m, 1000, 2000 + 700 - 3000), null);
            Func<double[], bool[], double, string> t = (z, b, f) => string.Join("", StairPlan.Ticks(z, b, f).Select(x => x ? "1" : "0").ToArray()); bool[] all = new bool[] { true, true, true, true, true };
            Ok("Tich san: bo Level sat nhau, tu tang dang mo", t(new double[] { -3300, -50, 0, 3600, 7200 }, all, -50) == "01011", t(new double[] { -3300, -50, 0, 3600, 7200 }, all, -50));
            Ok("Tich san: mo tang tren cung thi noi dieu kien", t(new double[] { -3300, -50, 0, 3600, 7200 }, all, 7200) == "11011", null); Ok("Tich san: khong co Building Story", t(new double[] { 0, 3000 }, new bool[] { false, false }, 0) == "11", null);
            StairOpt o = new StairOpt { W = 1250, Gap = 200, B = 300 }; Ok("Lan can canh trong", StairPlan.Inner(o, new double[] { 60, 1350, 2600 }) == 1 && StairPlan.Inner(new StairOpt { Kind = 1, W = 1200 }, new double[] { 50, 1150 }) == 1, null);
        }

        public static async void ChayThangHinh(Form run)
        {
            try
            {
                ThangThu w = await Len(run, new ThangThu());
                // Nhiều trường hợp hình học
                int n = 0, qua = 0; string hong = "";
                double[][] cao = new double[][] { new double[] { 0, 3600, 6900 }, new double[] { -3300, 0, 4500, 7800, 11100, 14700 }, new double[] { 0, 6000, 9300 }, new double[] { 150.5, 3333.3, 7012.7 } };
                foreach (double[] z in cao) foreach (int kind in new int[] { 0, 1 }) foreach (double goc in new double[] { 0, .4, 2.5 }) foreach (int lat in new int[] { 0, 1, 2, 3 })
                {
                    double c = Math.Cos(goc), si = Math.Sin(goc), ben = lat % 2 == 0 ? 1 : -1; bool line = kind == 0 && lat > 1; Func<double, double, double[]> tu = (x, y) => new double[] { 500 + x * c - ben * y * si, 700 + x * si + ben * y * c }; double[] n1 = tu(6300, -900), n2 = tu(6700, 2500);
                    w.Lv = ThangThu.Tang(z); w.DuAn = "D:\\" + n; w.Bam = new double[] { 500, 700, 500 + 1200 * c, 700 + 1200 * si }; w.Net = new double[] { n1[0], n1[1], n2[0], n2[1] }; w.O_ = null; w.Loi = "chưa dựng";
                    typeof(HDToolRevitWebForm).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, null);
                    await JS(w, T0 + "document.querySelector('#kind [data-v=\"" + kind + "\"]').click();document.querySelector('#side [data-v=\"" + lat % 2 + "\"]').click();bam('pick')"); await Task.Delay(25); if (line) { await JS(w, T0 + "bam('lpick')"); await Task.Delay(25); } string khoa = await JS(w, "const d=$('go').disabled;if(!d)$('go').click();return d?ST.flatMap(s=>s.v.map(x=>x.t)).join('; ')||'khoa':''"); await Task.Delay(25);
                    n++; string r = khoa != "\"\"" ? khoa : w.O_ == null ? "không gửi" : Soi(w, lat % 2 == 1, line ? w.Net : null); if (r == "") qua++; else if (hong == "") hong = "tầng " + string.Join(",", z) + " kiểu " + kind + " góc " + goc + " lật " + lat + ": " + r;
                }
                Ok("Nhieu tang, xien goc, re trai / phai, line chieu nghi xien: dung het", qua == n && n == 96, qua + "/" + n + " " + hong);
                await Esc(w); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }

        public static async void ChayThang(Form run)
        {
            try
            {
                ThuTinh();
                ThangThu w = await Len(run, new ThangThu());
                await Tk(w, "Len trang: 3 tang, chua co vi tri thi khoa Dung", "return [tt(),cao(),$('go').disabled,$('selb').disabled,N('#tb tr'),N('#tb b'),busy].join('|')", "11+11 10+10 10+10|163,6 165 165|true|true|4|0|false");
                await Tl(w, "bam('pick')"); await Tk(w, "Ve huong len: mo nut Dung va nut line", "return [Ls,$('w').value,$('go').disabled,$('pos').textContent.includes('Góc đặt'),$('lve').disabled].join('|')", "4300|1250|false|true|false");
                double[] g0 = w.G.Ghost.Count > 0 ? w.G.Ghost[0] : new double[4]; Ok("Khung thang gui sang ban ve dung cho", w.G.Shown && w.G.Spot != null && w.G.Ghost.Count == 30 && Math.Abs(g0[1] + 625) < 1.1 && Math.Abs(g0[3] - 625) < 1.1 && g0[0] == 0, w.G.Ghost.Count + " " + string.Join(" ", g0));
                // Ghi chú ngay tại chỗ đo, khung chi tiết đổi theo số
                await Tk(w, "Ghi chu tren mat bang va chi tiet", "return ['pl','ct'].map(i=>[...document.querySelectorAll('#'+i+' [data-f]')].map(x=>x.dataset.f).sort().join(' ')).join('|')", "b d gap w|b h t tl"); await Tk(w, "Mat cat co vong tron A", "return N('#se .ga')+'|'+$('ct').textContent.includes('Chi tiết')", "1|true");
                await Tl(w, "document.querySelector('#ct [data-f=t]').dispatchEvent(new MouseEvent('click',{bubbles:true}))"); await Tk(w, "Bam ghi chu: mo Tuy chon them, nhay toi o nhap", "return [document.activeElement.id,$('more').open,N('#ct .ca.on')].join('|')", "t|true|1");
                await Tl(w, "$('b').focus();go('b','260')"); await Task.Delay(300); await Tk(w, "Go so: chi tiet doi theo, ghi chu sang len", "return [Math.round(DT.b),N('#pl .ca.on'),N('#ct .ca.on'),$('bh').textContent].join('|')", "260|1|1|Độ dễ đi590 bước ngắn"); await Tl(w, "go('b','300');$('b').blur();$('more').open=false"); await Task.Delay(300);
                await Tl(w, "bam('go')"); Ok("Dung: 3 tang noi nhau dung san", Soi(w, false, null) == "" && w.Fs.Count == 3 && w.Fs.Sum(f => f.N) == 62, Soi(w, false, null));
                Ok("Dung xong: tat net tren ban ve", !w.G.Shown, null); Ok("Dung: gui dung lua chon", w.O_.Own && w.O_.B == 300 && w.O_.W == 1250 && w.O_.Gap == 200 && w.O_.Side == 1 && w.O_.Rail == "900mm Pipe" && w.O_.Mh == 180 && w.O_.Mb == 250 && w.O_.Arrow && !w.O_.Hole, null);
                await Tk(w, "Dung xong: mo nut chon thang", "return [$('selb').disabled,$('st').className.includes('er')].join('|')", "false|false"); await Tl(w, "bam('selb')"); Ok("Chon thang vua dung", w.Viec.Contains("sel"), null);
                w.Viec.Clear(); await Tl(w, "bam('go')"); Ok("Dung lai: hoi truoc khi thay", w.Viec.Count == 0, Vc(w.Viec)); await Tl(w, "[...document.querySelectorAll('button')].find(b=>b.textContent=='Thay và dựng').click()"); Ok("Dong y: thay ban cu", w.Viec.Count == 1 && w.Viec[0] == "dung True", Vc(w.Viec));
                await Tl(w, "bam('pick')"); w.Viec.Clear(); await Tl(w, "bam('go')"); Ok("Vi tri moi: dung them, giu thang cu", w.Viec.Contains("dung False"), Vc(w.Viec));
                w.CaoDoi = true; await Tl(w, "bam('pick')"); await Tl(w, "bam('go')"); Ok("Cao do Level da doi: tu choi", w.Loi != null && w.Loi.Contains("Level"), w.Loi); await Tk(w, "Bao do, khong ket", "return [$('st').className.includes('er'),busy].join('|')", "true|false"); w.CaoDoi = false;
                // Ép số bậc riêng một tầng, số bậc lẻ
                await Tl(w, "bam('pick')"); await Tl(w, "cur=rows[0];rows[0].n=21;calc()"); await Tk(w, "Ep 21 bac: 11 + 10", "return tt()", "11+10 10+10 10+10"); await Tl(w, "bam('go')"); Ok("21 bac van noi dung san", Soi(w, false, null) == "" && w.Fs[0].N == 21, Soi(w, false, null)); await Tl(w, "rows[0].n=0;calc()");
                // Nhập sai
                await Tl(w, "go('b','abc')"); await Tk(w, "Mat bac sai: vien do, khoa Dung", "return [$('b').classList.contains('er'),$('go').disabled].join('|')", "true|true"); await Tl(w, "go('b','300')");
                await Tl(w, "go('h','190')"); await Tk(w, "Bac qua cao: canh bao, van cho dung", "return [ST.some(s=>s.v.some(x=>x.t.includes('Bậc cao'))),$('go').disabled].join('|')", "true|false"); await Tl(w, "go('h','165');go('b','240')"); await Tk(w, "Bac hep: canh bao", "return String(ST.every(s=>s.v.some(x=>x.t.includes('hẹp hơn 250'))))", "true"); await Tl(w, "go('b','300')");
                await Tl(w, "$('type').selectedIndex=1;$('type').onchange()"); await Tk(w, "Loai co san: lay be day cua loai, khoa o", "return [$('t').value,$('tl').value,$('t').disabled].join('|')", "200|180|true"); await Tl(w, "$('type').selectedIndex=0;$('type').onchange()");
                // Vế cuối đi thẳng ở tầng trên cùng
                w.Lv = ThangThu.Tang(4500, 7800, 12600); w.DuAn = "D:\\thru";  typeof(HDToolRevitWebForm).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, null);
                await Tl(w, "document.querySelector('#kind [data-v=\"0\"]').click();bam('pick')"); await Tl(w, "rows[1].f=5;calc();bam('go')"); StairFloor tr = w.Fs[w.Fs.Count - 1]; List<double[]> lo = StairPlan.HoleTop(tr, w.O_);
                Ok("Ve cuoi di thang: dung, khoet them san tren cung", w.Loi == null && tr.Runs.Count == 3 && lo != null && lo[0][0] < -1000 && StairPlan.HoleTop(w.Fs[0], w.O_) == null, w.Loi); Ok("Ve di thang o tang giua: tu choi", StairPlan.Check(tr, w.O_, 4800, false) != null, null);
                // Khoét sàn theo khung thang và line xiên
                List<double[]> kh = StairPlan.Hole(w.Fs, w.O_); Ok("Khoet san: het chieu nghi", kh.Count == 4 && Math.Abs(kh[1][0] - kh[2][0]) < .01 && kh[1][0] == w.Fs.SelectMany(f => f.Lands).SelectMany(l => l.P).Max(p => p[0]) && kh[2][1] == w.O_.Wide, null);
                // Line chiếu nghỉ
                w.Lv = ThangThu.Tang(0, 3600, 6900, 10200); w.DuAn = "D:\\line"; typeof(HDToolRevitWebForm).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, null);
                await Tk(w, "Chua co huong: khoa nut line", "return [$('lve').disabled,$('lpick').disabled,$('lbo').hidden].join('|')", "true|true|true"); w.Net = new double[] { 4500, -700, 4500, 2100 }; await Tl(w, "bam('pick')"); await Tl(w, "bam('lpick')");
                await Tk(w, "Pick line: chieu nghi keo toi line, doc lap voi so bac tung tang", "return [ST.map(s=>Math.round(s.g.land[0].dep)).join(' '),$('dO').hidden,$('lbo').hidden,Ls].join('|')", "1500 1800 1800|true|false|4500"); await Tl(w, "bam('go')"); Ok("Dung toi dung line", Soi(w, false, w.Net) == "", Soi(w, false, w.Net));
                w.Net = new double[] { 4400, -700, 4430, 2100 }; await Tl(w, "bam('lve')"); await Tk(w, "Ve line lech 0,6 do: nan vuong goc", "return [LN.m,Math.round(LN.c)].join('|')", "0|4400"); w.Net = new double[] { 4300, -700, 4700, 2100 }; await Tl(w, "bam('lpick')"); await Tl(w, "if(last&&!newpos)newpos=true;bam('go')"); Ok("Line xien: chieu nghi xien theo", Soi(w, false, w.Net) == "", Soi(w, false, w.Net)); kh = StairPlan.Hole(w.Fs, w.O_); Ok("Khoet san xien theo line", kh[2][0] - kh[1][0] > 300, null);
                w.Net = new double[] { 3100, -700, 3100, 2100 }; await Tl(w, "bam('lpick')"); await Tk(w, "Line qua gan: khong co kich thuoc am", "return String([...document.querySelectorAll('#pl text')].some(x=>/^-\\d/.test(x.textContent)))", "false"); await Tk(w, "Line qua gan bac: khoa Dung, noi ro", "return [$('go').disabled,ST[0].v[0].t].join('|')", "true|Tới line chiếu nghỉ chỉ còn 100 mm"); w.Net = new double[] { 0, 700, 4000, 700 }; await Tl(w, "bam('lpick')"); await Tk(w, "Line doc theo thang: tu choi", "return [$('go').disabled,LN.er].join('|')", "true|1");
                await Tl(w, "bam('lbo')"); Ok("Bo line: net tren ban ve cung bo", w.G.Land == null && w.G.Spot != null, null); await Tk(w, "Bo line: ve chieu sau nhap", "return [$('go').disabled,ST[0].g.land[0].dep,$('dO').hidden].join('|')", "false|1300|false"); w.Bam = new double[] { 0, 0, 100, 0 }; await Tl(w, "bam('pick')"); await Tk(w, "Ve qua ngan: bao do", "return [$('st').className.includes('er'),busy].join('|')", "true|false"); w.Bam = new double[] { 0, 0, 1500, 0 };
                // Khóa khi đang làm
                w.Im = true; w.Viec.Clear(); await Tl(w, "bam('pick');bam('lpick');bam('go')"); Ok("Dang lam thi khong nhan lenh chong", w.Viec.Count == 1, Vc(w.Viec)); w.Close(); await Task.Delay(200);
                // Nhớ lựa chọn
                w = await Len(run, new ThangThu()); await Tl(w, "go('h','170');go('gap','150');tich('hole',1);$('rail').selectedIndex=1;$('rail').onchange();rows[3].c=0;ticks()"); w.Close(); await Task.Delay(200);
                w = await Len(run, new ThangThu()); await Tk(w, "Mo lai: nho o nhap, lan can, Level da tich", "return [$('h').value,$('gap').value,$('hole').checked,$('rail').value,rows.map(r=>+!!r.c).join('')].join('|')", "170|150|true|Kính \\u003Cb>|1110".Replace("\\u003C", "<")); w.Close(); await Task.Delay(200);
                w = await Len(run, new ThangThu { DuAn = "D:\\khac.rvt" }); await Tk(w, "Du an khac: khong lay Level cu", "return rows.map(r=>+!!r.c).join('')", "1111"); await Tl(w, "bam('pick')");
                await CatChu(w, new Size(1400, 900), new Size(1000, 700)); w.ClientSize = new Size(1400, 900); await Task.Delay(300); await Anh(w, "thang.png"); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(250); await Anh(w, "thang_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()"); await JS(w, "document.querySelector('#kind [data-v=\"1\"]').click()"); await Task.Delay(250); await Tk(w, "Thang thang: cat ngan doan bac lap lai, so ghi van that", "return [N('#pl .bk')>=4,$('pl').textContent.includes('3000')].join('|')", "true|true"); await Anh(w, "thang_thang.png");
                await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null);
                w = await Len(run, new ThangThu { Rong = true }); await Tk(w, "Du an khong co Level: bao ro, khong ket", "return [$('st').textContent,$('go').disabled,busy].join('|')", "Dự án cần ít nhất 2 Level.|true|false"); await Esc(w); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
