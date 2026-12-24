// Kiểm tra Dựng Cầu Thang Bộ ngoài Revit: trang thật + cửa sổ thật + phần tính StairPlan thật; phần đụng Revit (StairBuilder) thay bằng ghi lại dữ liệu nhận được.
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Threading.Tasks; using System.Windows.Forms;
using HDTool; using Form = System.Windows.Forms.Form;

class ThangThu : StairWebForm
{
    public List<string> Viec = new List<string>(); public bool Im, Rong, CaoDoi; public string DuAn = "D:\\Du an\\A.rvt", Loi; public StairOpt O_; public List<StairFloor> Fs;
    public object[] Lv = Tang(0, 3600, 6900, 10200); public double[] Bam = new double[] { 0, 0, 4900, 0, 100, 2700 };
    public ThangThu() : base(null) { }
    public static object[] Tang(params double[] z) { return z.Select((v, i) => (object)O("id", (i + 1).ToString(), "n", i == 1 ? "Tầng <b>2</b>" : "Tầng " + (i + 1), "z", v, "c", true)).ToArray(); }
    public double Z(string id) { return (double)((Dictionary<string, object>)Lv[int.Parse(id) - 1])["z"]; }
    public StairSpot Cho { get { return Spot; } }
    protected override void Load()
    {
        Viec.Add("load");
        SendData(DuAn, Rong ? new object[0] : Lv, new object[] { O("n", StairBuilder.OwnName, "own", true, "t", 0, "tl", 0), O("n", "Cast-In-Place Stair: <i>Mono</i>", "own", false, "t", 200, "tl", 180), O("n", "Assembled Stair: 190", "own", false, "t", 0, "tl", 0) }, new List<string> { "900mm Pipe", "Kính <b>" }, Rong ? "Dự án cần ít nhất 2 Level." : null, Rong);
    }
    protected override void Pick() { Viec.Add("pick"); if (Im) return; string e; StairSpot s = StairPlan.Spot(new double[] { Bam[0], Bam[1] }, new double[] { Bam[2], Bam[3] }, new double[] { Bam[4], Bam[5] }, out e); if (s == null) Say(e, true); else SendPos(s, "Đã lấy vị trí đặt."); }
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

        /// <summary>Soi hình thang C# nhận được trong tọa độ bản vẽ: các tầng nối nhau, đúng sàn, không ra ngoài lồng.</summary>
        static string Soi(ThangThu w, bool thang)
        {
            if (w.Loi != null) return w.Loi; StairSpot s = w.Cho; StairOpt o = w.O_; double[] goc = null;
            for (int i = 0; i < w.Fs.Count; i++)
            {
                StairFloor f = w.Fs[i]; double h = w.Z(f.B) - w.Z(f.A); if (i > 0 && f.A != w.Fs[i - 1].B) return "tầng " + i + " không nối tầng dưới";
                StairRunData a = f.Runs[0], z = f.Runs[f.Runs.Count - 1]; double[] p = StairPlan.Map(s, o, a.X, 0);
                if (goc == null) goc = p; if (!Gan(goc, p[0], p[1])) return "bậc đầu tầng " + i + " lệch tầng dưới";
                if (Math.Abs(z.Z + z.N * h / f.N - h) > .01) return "đầu vế cuối không tới sàn trên"; if (h / f.N > w.O_.Mh + 200) return "bậc cao";
                foreach (StairRunData r in f.Runs) foreach (double x in new double[] { r.X, r.E }) foreach (double y in new double[] { o.Lane0(r.Lane), o.Lane0(r.Lane) + o.W })
                { double[] q = StairPlan.Map(s, o, x, y); double lx = (q[0] - s.X) * s.Dx + (q[1] - s.Y) * s.Dy, ly = (q[0] - s.X) * s.Ux + (q[1] - s.Y) * s.Uy; if (lx < -1 || lx > s.L + 1 || ly < -1 || ly > s.W + 1) return "vế ra ngoài lồng"; if (Math.Abs(StairPlan.LocalY(s, o, q[0], q[1]) - y) > .01) return "đổi tọa độ sai"; }
            }
            return "";
        }

        /// <summary>Biên dịch hết mã dựng thang với DLL Revit của lượt này: thiếu hàm API nào thì lộ ra ngay, không đợi tới lúc bấm trong Revit.</summary>
        static void ThuApi()
        {
            System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
            int n = 0; string hong = ""; List<Type> ts = new List<Type> { typeof(StairBuilder), typeof(StairBuilder).Assembly.GetType("HDTool.StairFailures") }; ts.AddRange(typeof(StairBuilder).GetNestedTypes(bf));
            foreach (Type t in ts) { if (t.ContainsGenericParameters) continue; foreach (System.Reflection.MethodInfo m in t.GetMethods(bf)) { if (m.IsAbstract || m.ContainsGenericParameters) continue; try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); n++; } catch (Exception ex) { hong += m.Name + ": " + ex.Message.Split('\n')[0] + " "; } } }
            Ok("Ma dung thang khop DLL Revit cua luot nay", hong == "" && n > 20, n + " ham. " + hong);
        }
        static void ThuTinh()
        {
            ThuApi();
            string e; StairSpot s = StairPlan.Spot(new double[] { 1000, 2000 }, new double[] { 1000 + 5000 * Math.Cos(.5), 2000 + 5000 * Math.Sin(.5) }, new double[] { 1000 + 3000 * Math.Sin(.5), 2000 - 3000 * Math.Cos(.5) }, out e);
            Ok("3 diem, thang xien, canh kia nam ben phai", s != null && Math.Abs(s.L - 5000) < .01 && Math.Abs(s.W - 3000) < .01 && Math.Abs(StairPlan.Skew(s) - 28.648) < .01, e);
            double[] m = StairPlan.Map(s, new StairOpt { W = 1400, Gap = 200 }, 0, 3000); Ok("Diem 3 nam dung canh y = W", Gan(m, 1000 + 3000 * Math.Sin(.5), 2000 - 3000 * Math.Cos(.5)), null);
            s = StairPlan.Spot(new double[] { 0, 0 }, new double[] { 0, -5000 }, new double[] { 2700, 10 }, out e); Ok("Thang doc theo truc: goc xien 0", Math.Abs(StairPlan.Skew(s)) < 1e-9, null);
            StairPlan.Spot(new double[] { 0, 0 }, new double[] { 100, 0 }, new double[] { 0, 2700 }, out e); Ok("2 diem qua gan: bao loi", e != null, null); StairPlan.Spot(new double[] { 0, 0 }, new double[] { 5000, 0 }, new double[] { 3000, 20 }, out e); Ok("Diem 3 thang hang: bao loi", e != null, null);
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
                    double L = kind == 1 ? 14000 : 6300, W = kind == 1 ? 1500 : 3000, c = Math.Cos(goc), si = Math.Sin(goc), ben = lat % 2 == 0 ? 1 : -1;
                    w.Lv = ThangThu.Tang(z); w.DuAn = "D:\\" + n; w.Bam = new double[] { 500, 700, 500 + L * c, 700 + L * si, 500 - ben * W * si + 900 * c, 700 + ben * W * c + 900 * si }; w.O_ = null; w.Loi = "chưa dựng";
                    typeof(HDToolRevitWebForm).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, null);
                    await JS(w, T0 + "document.querySelector('#kind [data-v=\"" + kind + "\"]').click();if(fx!=" + lat / 2 + ")bam('fx');if(!kind&&fy!=" + lat % 2 + ")bam('fy');bam('pick')"); await Task.Delay(25); string khoa = await JS(w, "const d=$('go').disabled;if(!d)$('go').click();return d?ST.flatMap(s=>s.v.map(x=>x.t)).join('; ')||'khoa':''"); await Task.Delay(25);
                    n++; string r = khoa != "\"\"" ? khoa : w.O_ == null ? "không gửi" : Soi(w, kind == 1); if (r == "") qua++; else if (hong == "") hong = "tầng " + string.Join(",", z) + " kiểu " + kind + " góc " + goc + " lật " + lat + ": " + r;
                }
                Ok("Nhieu tang, xien goc, doi dau, doi ben: noi dung san het", qua == n && n == 96, qua + "/" + n + " " + hong);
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
                await Tl(w, "bam('pick')"); await Tk(w, "Bam vi tri: tu tinh be rong ve, mo nut Dung", "return [P.L,P.W,$('w').value,$('go').disabled,$('pos').textContent.includes('xiên')].join('|')", "4900|2700|1250|false|false");
                await Tl(w, "bam('go')"); Ok("Dung: 3 tang noi nhau dung san", Soi(w, false) == "" && w.Fs.Count == 3 && w.Fs.Sum(f => f.N) == 62, Soi(w, false));
                Ok("Dung: gui dung lua chon", w.O_.Own && w.O_.B == 300 && w.O_.W == 1250 && w.O_.Gap == 200 && w.O_.Side == 1 && w.O_.Rail == "900mm Pipe" && w.O_.Mh == 180 && w.O_.Mb == 250 && w.O_.Arrow && !w.O_.Hole, null);
                await Tk(w, "Dung xong: mo nut chon thang", "return [$('selb').disabled,$('st').className.includes('er')].join('|')", "false|false"); await Tl(w, "bam('selb')"); Ok("Chon thang vua dung", w.Viec.Contains("sel"), null);
                w.Viec.Clear(); await Tl(w, "bam('go')"); Ok("Dung lai: hoi truoc khi thay", w.Viec.Count == 0, Vc(w.Viec)); await Tl(w, "[...document.querySelectorAll('button')].find(b=>b.textContent=='Thay và dựng').click()"); Ok("Dong y: thay ban cu", w.Viec.Count == 1 && w.Viec[0] == "dung True", Vc(w.Viec));
                await Tl(w, "bam('pick')"); w.Viec.Clear(); await Tl(w, "bam('go')"); Ok("Vi tri moi: dung them, giu thang cu", w.Viec.Contains("dung False"), Vc(w.Viec));
                w.CaoDoi = true; await Tl(w, "bam('pick')"); await Tl(w, "bam('go')"); Ok("Cao do Level da doi: tu choi", w.Loi != null && w.Loi.Contains("Level"), w.Loi); await Tk(w, "Bao do, khong ket", "return [$('st').className.includes('er'),busy].join('|')", "true|false"); w.CaoDoi = false;
                // Ép số bậc riêng một tầng, số bậc lẻ
                await Tl(w, "bam('pick')"); await Tl(w, "cur=rows[0];rows[0].n=21;calc()"); await Tk(w, "Ep 21 bac: 11 + 10", "return tt()", "11+10 10+10 10+10"); await Tl(w, "bam('go')"); Ok("21 bac van noi dung san", Soi(w, false) == "" && w.Fs[0].N == 21, Soi(w, false)); await Tl(w, "rows[0].n=0;calc()");
                // Nhập sai
                await Tl(w, "go('b','abc')"); await Tk(w, "Mat bac sai: vien do, khoa Dung", "return [$('b').classList.contains('er'),$('go').disabled].join('|')", "true|true"); await Tl(w, "go('b','300')");
                await Tl(w, "go('h','190')"); await Tk(w, "Bac qua cao: canh bao, van cho dung", "return [ST.some(s=>s.v.some(x=>x.t.includes('Bậc cao'))),$('go').disabled].join('|')", "true|false"); await Tl(w, "go('h','165');go('b','240')"); await Tk(w, "Bac hep: canh bao", "return String(ST.every(s=>s.v.some(x=>x.t.includes('hẹp hơn 250'))))", "true"); await Tl(w, "go('b','300')");
                await Tl(w, "$('type').selectedIndex=1;$('type').onchange()"); await Tk(w, "Loai co san: lay be day cua loai, khoa o", "return [$('t').value,$('tl').value,$('t').disabled].join('|')", "200|180|true"); await Tl(w, "$('type').selectedIndex=0;$('type').onchange()");
                // Vế cuối đi thẳng ở tầng trên cùng
                w.Lv = ThangThu.Tang(4500, 7800, 12600); w.DuAn = "D:\\thru"; w.Bam = new double[] { 0, 0, 4300, 0, 0, 2700 }; typeof(HDToolRevitWebForm).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, null);
                await Tl(w, "document.querySelector('#kind [data-v=\"0\"]').click();bam('pick')"); await Tl(w, "rows[1].f=5;calc();if(fx)bam('fx');bam('go')"); StairFloor tr = w.Fs[w.Fs.Count - 1]; double[] lo = StairPlan.HoleTop(tr, w.O_);
                Ok("Ve cuoi di thang: dung, khoet them san tren cung", w.Loi == null && tr.Runs.Count == 3 && lo != null && lo[0] < -1000 && StairPlan.HoleTop(w.Fs[0], w.O_) == null, w.Loi); Ok("Ve di thang o tang giua: tu choi", StairPlan.Check(tr, w.O_, w.Cho, 4800, false) != null, null);
                w.Bam = new double[] { 0, 0, 3000, 0, 0, 2700 }; await Tl(w, "bam('pick')"); await Tk(w, "Long qua ngan: khoa Dung, noi ro thieu", "return [$('go').disabled,ST[0].v[0].t.includes('thiếu')].join('|')", "true|true"); w.Bam = new double[] { 0, 0, 100, 0, 0, 2700 }; await Tl(w, "bam('pick')"); await Tk(w, "Bam sai: bao do", "return [$('st').className.includes('er'),busy].join('|')", "true|false");
                // Khóa khi đang làm
                w.Im = true; w.Bam = new double[] { 0, 0, 6300, 0, 0, 3000 }; w.Viec.Clear(); await Tl(w, "bam('pick');bam('pick');bam('go')"); Ok("Dang lam thi khong nhan lenh chong", w.Viec.Count == 1, Vc(w.Viec)); w.Close(); await Task.Delay(200);
                // Nhớ lựa chọn
                w = await Len(run, new ThangThu()); await Tl(w, "go('h','170');go('gap','150');tich('hole',1);$('rail').selectedIndex=1;$('rail').onchange();rows[3].c=0;ticks()"); w.Close(); await Task.Delay(200);
                w = await Len(run, new ThangThu()); await Tk(w, "Mo lai: nho o nhap, lan can, Level da tich", "return [$('h').value,$('gap').value,$('hole').checked,$('rail').value,rows.map(r=>+!!r.c).join('')].join('|')", "170|150|true|Kính \\u003Cb>|1110".Replace("\\u003C", "<")); w.Close(); await Task.Delay(200);
                w = await Len(run, new ThangThu { DuAn = "D:\\khac.rvt" }); await Tk(w, "Du an khac: khong lay Level cu", "return rows.map(r=>+!!r.c).join('')", "1111"); await Tl(w, "bam('pick')");
                await CatChu(w, new Size(1400, 900), new Size(1000, 700)); w.ClientSize = new Size(1400, 900); await Task.Delay(300); await Anh(w, "thang.png"); await JS(w, "document.querySelector('[data-d=\"1\"]').click()"); await Task.Delay(250); await Anh(w, "thang_toi.png"); await JS(w, "document.querySelector('[data-d=\"0\"]').click()");
                await Esc(w); Ok("ESC dong ngay", w.IsDisposed, null);
                w = await Len(run, new ThangThu { Rong = true }); await Tk(w, "Du an khong co Level: bao ro, khong ket", "return [$('st').textContent,$('go').disabled,busy].join('|')", "Dự án cần ít nhất 2 Level.|true|false"); await Esc(w); HDToolWeb.Shutdown();
            }
            catch (Exception ex) { Ok("ngoai le", false, ex.ToString()); }
            run.Close();
        }
    }
}
