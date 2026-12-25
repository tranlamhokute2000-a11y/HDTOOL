// Đổi màu theo cả hệ thống: phụ kiện (block, kể cả lồng nhau và dùng chung 2 hệ), van, ký hiệu ống đứng, đường tim nhận theo ID đối tượng Revit ghi trong XDATA.
// Chạy với 1 tham số = kiểm tra trên file mẫu tự tạo. Chạy với "that file.dwg" = soi file Revit xuất thật: mỗi nhóm đối tượng đang hiện màu của layer nào.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Diagnostics; using System.Text; using HDTool; using Autodesk.Revit.DB;
class P {
 static CadLayerMappingItem M(MepCategoryGroup g,string s,string l,int c,bool on,string cat){var m=new CadLayerMappingItem(g,cat,BuiltInCategory.INVALID,s,l,c,"Continuous",35,"");m.IsEnabled=on;return m;}
 static void Core(string dwg,string scr){var p=new ProcessStartInfo(SheetExportCadPdfService.FindAutoCadCoreConsole(),"/i \""+dwg+"\" /s \""+scr+"\" /l en-US");p.UseShellExecute=false;p.CreateNoWindow=true;p.RedirectStandardOutput=true;using(var q=Process.Start(p)){q.StandardOutput.ReadToEnd();q.WaitForExit();}}
 static void Main(string[] a){ AppDomain.CurrentDomain.AssemblyResolve+=delegate(object s,ResolveEventArgs e){string f=@"C:\Program Files\Autodesk\Revit 2024\"+new System.Reflection.AssemblyName(e.Name).Name+".dll";return File.Exists(f)?System.Reflection.Assembly.LoadFrom(f):null;}; Console.OutputEncoding=Encoding.UTF8; if(a[0]=="that")That(a[1]);else Mau(a[0]);}
 static void Ok(string t,bool ok,string s){Console.WriteLine((ok?"dung  ":"SAI   ")+t+(ok||s==null?"":"  ["+s+"]"));}
 /// <summary>Từng nét nhìn thấy được: "ID|nhóm|layer cho màu|màu hiện ra|kiểu nét riêng". Nét trên layer 0 trong block lấy theo layer của block.</summary>
 static List<string> Soi(string dwg){
  string d=Path.GetDirectoryName(dwg),k=Path.GetFileNameWithoutExtension(dwg),t=Path.Combine(d,k+"_soi.dwg"),scr=Path.Combine(d,k+"_soi.scr"),o=Path.Combine(d,k+"_soi.txt"); File.Copy(dwg,t,true); if(File.Exists(o))File.Delete(o);
  File.WriteAllText(scr,@"FILEDIA 0
CMDECHO 0
(setq f (open """+o.Replace('\\','/')+@""" ""w""))
(defun xi (d / x i c) (setq x (cdadr (assoc -3 d))) (while x (cond ((equal (car x) '(1070 . 1)) (setq i (cdr (cadr x)))) ((equal (car x) '(1070 . 2)) (setq c (cdr (cadr x))))) (setq x (cdr x))) (if (and i c) (strcat i ""|"" c)))
(defun leaf (e la id / d l c b) (setq d (entget e) l (cdr (assoc 8 d))) (if (and la (= l ""0"")) (setq l la))
 (if (= ""INSERT"" (cdr (assoc 0 d))) (progn (setq b (cdr (assoc -2 (tblsearch ""BLOCK"" (cdr (assoc 2 d)))))) (while b (leaf b l id) (setq b (entnext b))))
  (progn (setq c (cond ((cdr (assoc 62 d))) (256))) (write-line (strcat id ""|"" l ""|"" (itoa (if (= c 256) (cdr (assoc 62 (tblsearch ""LAYER"" l))) c)) ""|"" (cond ((cdr (assoc 6 d))) (""-""))) f))))
(setq e (entnext)) (while e (if (setq i (xi (entget e '(""REVIT"")))) (leaf e nil i)) (setq e (entnext e)))
(close f)
_.QUIT
_Y
",Encoding.ASCII); Core(t,scr); return File.Exists(o)?new List<string>(File.ReadAllLines(o,Encoding.GetEncoding(28591))):new List<string>(); }

 static void Mau(string d){
  string dwg0=Path.Combine(d,"pk0.dwg"),dwg=Path.Combine(d,"pk.dwg"),mk=Path.Combine(d,"pk_mk.scr"); const string O="DSC_M-HVAC-DUCT-OTLN";
  var sb=new StringBuilder("FILEDIA 0\nCMDECHO 0\n(regapp \"REVIT\")\n(command \"_.-LINETYPE\" \"_Load\" \"CENTER\" \"acadiso.lin\" \"\")\n");
  Action<string,int,string> la=(n,c,lt)=>sb.Append("(entmake (list (cons 0 \"LAYER\") (cons 100 \"AcDbSymbolTableRecord\") (cons 100 \"AcDbLayerTableRecord\") (cons 2 \""+n+"\") (cons 70 0) (cons 62 "+c+") (cons 6 \""+lt+"\")))\n");
  Func<int,int,string> x=(i,c)=>i==0?"":" (list -3 (list \"REVIT\" (cons 1002 \"{\") (cons 1070 1) (cons 1000 \""+i+"\") (cons 1002 \"}\") (cons 1002 \"{\") (cons 1070 2) (cons 1000 \""+c+"\") (cons 1002 \"}\")))";
  int y=0; Action<string,string,int,int> li=(l,cl,i,c)=>{y++;sb.Append("(entmake (list (cons 0 \"LINE\") (cons 8 \""+l+"\") "+cl+" (list 10 0.0 "+y+".0 0.0) (list 11 9.0 "+y+".0 0.0)"+x(i,c)+"))\n");};
  Action<string,string,int,int> ins=(b,l,i,c)=>{y++;sb.Append("(entmake (list (cons 0 \"INSERT\") (cons 8 \""+l+"\") (cons 2 \""+b+"\") (list 10 20.0 "+y+".0 0.0)"+x(i,c)+"))\n");};
  Action<string> bl=n=>sb.Append("(entmake (list (cons 0 \"BLOCK\") (cons 2 \""+n+"\") (cons 70 0) (list 10 0.0 0.0 0.0)))\n"); Action en=()=>sb.Append("(entmake (list (cons 0 \"ENDBLK\")))\n");
  la(O+"DSC_SUPPLY AIR-1",142,"Continuous"); la(O+"DSC_RETURN AIR-1",30,"Continuous"); la(O+"-1",142,"Continuous"); la(O+"-2",30,"Continuous"); la(O+"-3",11,"Continuous"); la("DUCT-CNTR-1",142,"CENTER"); la("M-EQUIP-1",51,"Continuous"); la("M-DUCT-IDEN",43,"Continuous"); la("LINK SUPPLY_dwg",8,"Continuous"); la("KHUNG",3,"Continuous"); la("E-TRAY",7,"Continuous");
  bl("CO"); li(O+"-1","(cons 62 256)",0,0); li(O+"-1","(cons 62 3)",0,0); li("DUCT-CNTR-1","(cons 62 256)",0,0); en();          // co 90
  bl("BICH"); li(O+"-2","(cons 62 256)",0,0); en(); bl("TE"); li(O+"-1","(cons 62 256)",0,0); ins("BICH",O+"-1",0,0); en();             // tê có mặt bích lồng bên trong
  bl("CHUNG"); li(O+"-1","(cons 62 256)",0,0); en(); bl("LINKCAD"); li("KHUNG","(cons 62 256)",0,0); en(); bl("MAY"); li("M-EQUIP-1","(cons 62 256)",0,0); en(); bl("COMANG"); li("E-TRAY","(cons 62 5)",0,0); en();
  const string by="(cons 62 256)"; int F=-2008010,A=-2008016,D=-2008000;
  li(O+"DSC_SUPPLY AIR-1",by,11,D); li(O+"DSC_RETURN AIR-1",by,21,D); ins("CO",O+"DSC_SUPPLY AIR-1",12,F); ins("TE",O+"DSC_RETURN AIR-1",22,F); ins("CHUNG",O+"DSC_SUPPLY AIR-1",13,F); ins("CHUNG",O+"DSC_RETURN AIR-1",23,F);
  ins("CO",O+"-1",14,A);            // van VCD: layer Revit không ghi hệ thống
  li(O+"-3","(cons 62 1)",31,D);    // ống đứng gió thải, chỉ còn ký hiệu
  li("DUCT-CNTR-1",by,15,D);        // đường tim, nét CENTER
  ins("CHUNG",O+"-2",41,F);         // hệ thống bỏ tích
  li("M-DUCT-IDEN",by,51,-2008003); ins("LINKCAD","LINK SUPPLY_dwg",52,2681375); ins("MAY","M-EQUIP-1",61,-2001140); ins("COMANG","E-TRAY",71,-2008126); li("KHUNG",by,12,-2000300); // cùng ID, khác nhóm: nằm trong file link
  sb.Append("_.SAVEAS 2018 \""+dwg0.Replace('\\','/')+"\"\n_.QUIT\n"); File.WriteAllText(mk,sb.ToString(),Encoding.ASCII); if(File.Exists(dwg0))File.Delete(dwg0); File.Copy(Path.Combine(d,"goc.dwg"),Path.Combine(d,"gocpk.dwg"),true); Core(Path.Combine(d,"gocpk.dwg"),mk); if(!File.Exists(dwg0)){Ok("tao file mau",false,null);return;} File.Copy(dwg0,dwg,true);
  var G=MepCategoryGroup.Ducts; var m=new List<CadLayerMappingItem>{M(G,"DSC_SUPPLY AIR","M-DUCT-CAPGIO",4,true,"ống"),M(G,"DSC_RETURN AIR","M-DUCT-HOIGIO",6,true,"ống"),M(G,"DSC_EXHAUST AIR","M-DUCT-THAIGIO",1,true,"ống"),M(G,"DSC_SMOKE","M-DUCT-KHOI",30,false,"ống"),M(MepCategoryGroup.Equipment,"Thiết Bị","M-EQUIP",90,true,"tb"),M(MepCategoryGroup.Electrical,"Máng Cáp","E-MANG",3,true,"máng")};
  var own=new Dictionary<long,CadOwner>(); Action<int,int,int> ow=(i,r,c)=>own[i]=new CadOwner{Key=CadExportMepService.KeyOf(m[r]),Cat=c}; ow(11,0,D);ow(12,0,F);ow(13,0,F);ow(14,0,A);ow(15,0,D);ow(21,1,D);ow(22,1,F);ow(23,1,F);ow(31,2,D);ow(41,3,F);ow(61,4,-2001140);ow(71,5,-2008126);
  var r0=CadLayerRemap.Run(dwg,m,own); Ok("chay xong",r0.Ok&&r0.Message=="",r0.Message); string dem=string.Join(",",r0.Count.Select(v=>v.ToString()).ToArray()); Ok("dem doi tuong tung he","5,3,1,1,1,1"==dem,dem);
  var l0=Soi(dwg); Func<int,string> mau=i=>string.Join(" ",l0.Where(s=>s.StartsWith(i+"|")&&!s.StartsWith(i+"|-2000300")).Select(s=>s.Split('|')).Select(v=>v[3]+(v[4]=="-"?"":v[4])).ToArray()); Action<string,int,string> K=(t,i,can)=>Ok(t,mau(i)==can,mau(i)+" (can "+can+")");
  K("ong gio cap",11,"4"); K("co: moi net trong block theo mau he, giu net CENTER",12,"4 4 4CENTER"); K("te + mat bich long ben trong",22,"6 6"); K("block dung chung 2 he: ben cap",13,"4"); K("block dung chung 2 he: ben hoi",23,"6"); K("van VCD layer khong ghi he thong",14,"4 4 4CENTER"); K("ong dung gio thai chi con ky hieu",31,"1"); K("duong tim theo mau he, giu net CENTER",15,"4CENTER");
  K("he bo tich giu mau cu",41,"30"); K("ghi chu khong doi mau",51,"43"); K("ban CAD link khong bi don ve 1 layer",52,"3"); K("thiet bi to mau rieng trong view",61,"90"); K("phu kien mang cap",71,"3"); Ok("trung ID nhung khac nhom (file link) khong nhan nham",l0.Exists(s=>s.StartsWith("12|-2000300|KHUNG|3")),null);
  m[0].ColorNumber=51; File.Copy(dwg0,dwg,true); CadLayerRemap.Run(dwg,m,own); l0=Soi(dwg); Ok("doi mau he cap sang 51: ong, co, van cung doi",mau(11)=="51"&&mau(12)=="51 51 51CENTER"&&mau(14)=="51 51 51CENTER"&&mau(22)=="6 6",mau(12));
 }

 static void That(string f){ // ID nào ở hệ nào suy từ layer Revit đã ghi trong file đã xuất (thay cho câu trả lời của Revit)
  string dwg=Path.Combine(Path.GetDirectoryName(f),Path.GetFileNameWithoutExtension(f)+"_that.dwg"); File.Copy(f,dwg,true); var D=MepCategoryGroup.Ducts; var W=MepCategoryGroup.Pipes;
  var m=new List<CadLayerMappingItem>{M(D,"EXHAUST AIR","M-DUCT-THAIGIO",1,true,"ống"),M(D,"RETURN AIR","M-DUCT-HOIGIO",30,true,"ống"),M(D,"SUPPLY AIR","M-DUCT-CAPGIO",4,true,"ống"),M(W,"M_DRAIN PIPE","P-PIPE-THOATMUA",3,true,"ống"),M(W,"Undefined","P-PIPE-UNDEFINED",7,true,"ống"),M(MepCategoryGroup.Equipment,"Thiết Bị","M-EQUIP",90,true,"tb")};
  var own=new Dictionary<long,CadOwner>(); foreach(string s in Soi(f)){string[] v=s.Split('|'); int c=int.Parse(v[1]); string l=v[2]; if(own.ContainsKey(long.Parse(v[0])))continue; int r=-1;
   if(c==-2008000||c==-2008010||c==-2008016||c==-2008013) r=l.Contains("CAPGIO")||l.EndsWith("-1")?2:l.Contains("HOIGIO")||l.EndsWith("-2")?1:0; if(c==-2008044||c==-2008049||c==-2008055) r=l.Contains("UNDEF")||l.EndsWith("OTLN")?4:3; if(c==-2001140) r=5; if(r>=0) own[long.Parse(v[0])]=new CadOwner{Key=CadExportMepService.KeyOf(m[r]),Cat=c};}
  Action<string,List<string>> In=(t,l)=>{Console.WriteLine(t);foreach(var g in l.Select(s=>s.Split('|')).Where(v=>v[1].StartsWith("-200")).GroupBy(v=>v[1]+" "+v[2]+" mau "+v[3]).OrderBy(g=>g.Key))Console.WriteLine("  "+g.Key+" : "+g.Count());};
  In("TRUOC",Soi(f)); var w=Stopwatch.StartNew(); var k=CadLayerRemap.Run(dwg,m,own); Console.WriteLine("chay "+w.ElapsedMilliseconds+" ms, "+own.Count+" ID, "+k.Ok+" "+k.Message); In("SAU",Soi(dwg)); }
}
