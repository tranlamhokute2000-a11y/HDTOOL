/* Trang Dựng Cầu Thang Bộ. Chia bậc, chia vế, chiếu nghỉ tính trên trang; C# đọc Level + loại thang, lấy vị trí, kiểm lại (StairPlan) rồi dựng (StairBuilder). C# gửi: data, pos, land, built, msg.
   Tọa độ riêng của thang: x dọc lồng thang tính từ mép bậc đầu tiên (mép sàn), y ngang lồng tính từ cạnh vế đầu, z cao độ, mm. Vị trí P = giữa bậc đầu tiên + hướng lên; vế 2 nằm bên trái hoặc phải (fy). */
let D={levels:[],types:[],rails:[]},P=null,rows=[],ST=[],cur=null,kind=0,fy=0,view=0,busy=true,last=false,newpos=false,sig='';
const TXT=['b','h','d','w','gap','t','tl','off','mh','mb','mn'],CHK=['eq','hole','arrow'],SEL=['type','rail','rs'];
const num=s=>{s=String(s).trim().replace(',','.');return s&&isFinite(s)?+s:NaN},R=Math.round,f1=v=>String(R(v*10)/10).replace('.',','),sum=a=>a.reduce((x,y)=>x+y,0),max=a=>Math.max(...a),lev=z=>(z<0?'-':z>0?'+':'±')+(Math.abs(z)/1000).toFixed(3).replace('.',','),E=HD.esc;
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)};
const LIM={b:[150,600],h:[80,300],d:[300,20000],w:[300,10000],gap:[0,5000],t:[60,600],tl:[60,600],off:[-5000,5000],mh:[80,300],mb:[150,600],mn:[3,60]};

/* ---- Chia bậc một tầng ---- */
const split=(N,f)=>Array.from({length:f},(_,i)=>Math.floor(N/f)+(i<N%f?1:0));
const count=(H,f,o)=>{const n=Math.max(f*2,Math.ceil(H/o.h-1e-6));return o.eq?Math.ceil(n/f)*f:n};
const need=(ns,o)=>o.kind?sum(ns.map(n=>(n-1)*o.b))+(ns.length-1)*o.d:(max(ns)-1)*o.b+o.d; // chiều dài lồng tối thiểu
const clear=(ns,H,o)=>{const h=H/sum(ns);return h*(ns[0]+ns[1])-h-o.t*Math.hypot(1,h/o.b)}; // thông thủy giữa vế dưới và vế ngay trên khi 1 tầng có 4 vế
function form(r,H,o){const at=f=>split(r.n||count(H,f,o),f),fit=()=>true;
 if(r.f)return at(r.f);
 if(o.kind){for(let f=1;f<9;f++){const a=at(f);if(max(a)<=o.mn)return a}return at(9)}
 const a=at(2);if(max(a)<=o.mn&&fit(a))return a;const c=at(4);return fit(c)&&max(c)<=o.mn&&clear(c,H,o)>=2000?c:a}
/* Vế cuối đi thẳng: vế 1, vế 2 dài như tầng dưới, qua chiếu nghỉ giữa rồi đi tiếp cùng chiều */
function through(r,H,o,typ){const N=r.n||Math.ceil(H/o.h-1e-6);let n=typ;n=Math.max(2,Math.min(n,typ||n,o.mn,Math.floor((N-2)/2)));return[n,n,N-2*n]}

/* ---- Line mép ngoài chiếu nghỉ: Sếp vẽ hoặc pick, thang tự kéo chiếu nghỉ tới line. K theo tọa độ bản vẽ, LN theo tọa độ riêng: x = c + m.y ---- */
let K=null,LN=null;
function lineAt(o){if(!K||!P||o.kind)return null;const sd=fy?-1:1,q=(x,y)=>{x-=P.x;y-=P.y;return[x*P.dx+y*P.dy,(-x*P.dy+y*P.dx)*sd+o.w/2]},a=q(K[0],K[1]),b=q(K[2],K[3]),m=(b[0]-a[0])/(b[1]-a[1]);return Math.abs(b[1]-a[1])<1||Math.abs(m)>.577?{er:1}:{c:a[0]-m*a[1],m:Math.abs(m)<1e-4?0:m}}
/* ---- Hình của một tầng: vế, chiếu nghỉ ---- */
function shape(s,L,o){const{ns,H}=s,h=H/sum(ns),W=o.kind?o.w:2*o.w+o.gap,m=o.w+o.gap/2,run=[],land=[];let z=0,x=0;
 ns.forEach((n,i)=>{const more=i<ns.length-1;
  if(o.kind){run.push({x,s:1,lane:0,n,z});z+=n*h;x+=(n-1)*o.b;if(more){land.push({z,p:[[x,0],[x+o.d,0],[x+o.d,W],[x,W]],dep:o.d});x+=o.d}return}
  const up=i%2==0;if(s.thru&&i==2)x=-o.d;else x=up?0:(n-1)*o.b;
  run.push({x,s:up&&!(s.thru&&i==2)?1:-1,lane:s.thru&&i==2?1:up?0:1,n,z});z+=n*h;if(!more)return;
  if(s.thru&&i==1)land.push({z,p:[[-o.d,o.w+o.gap],[0,o.w+o.gap],[0,W],[-o.d,W]],dep:o.d,near:1});
  else if(up&&LN&&!LN.er){const a=(n-1)*o.b,c=(ns[i+1]-1)*o.b,e=y=>LN.c+LN.m*y,q=o.w+o.gap,dep=Math.min(e(0)-a,e(o.w)-a,e(q)-c,e(W)-c);land.push({z,p:a==c?[[a,0],[e(0),0],[e(W),W],[a,W]]:[[a,0],[e(0),0],[e(W),W],[c,W],[c,m],[a,m]],dep,end:Math.min(e(0),e(W)),ln:1})}
  else if(up){const a=(n-1)*o.b,c=(ns[i+1]-1)*o.b,e=Math.max(a,c)+o.d;land.push({z,p:a==c?[[a,0],[e,0],[e,W],[a,W]]:[[a,0],[e,0],[e,W],[c,W],[c,m],[a,m]],dep:e-Math.max(a,c),end:e})}
  else land.push({z,p:[[-o.d,0],[0,0],[0,W],[-o.d,W]],dep:o.d,near:1})});
 for(const r of run)r.e=r.x+r.s*(r.n-1)*o.b;run[run.length-1].last=1; // vế cuối tựa vào dầm mép sàn
return{h,run,land,W}}
function notes(s,o,L){const v=[],a=(er,t)=>v.push({er,t}),n=max(s.ns);
 if(Math.min(...s.ns)<2)a(1,'Không đủ bậc cho cách chia này');
 if(LN&&LN.er)a(1,'Line chiếu nghỉ phải nằm ngang hướng lên');const lk=s.g.land.filter(l=>l.ln).map(l=>l.dep);if(lk.length&&Math.min(...lk)<300){const q=Math.floor(((max(s.ns.slice(0,2))-1)*o.b+Math.min(...lk)-o.w)/(max(s.ns.slice(0,2))-1)/5)*5;a(1,(Math.min(...lk)<0?`Line chiếu nghỉ cắt vào phần bậc ${R(-Math.min(...lk))} mm`:`Tới line chiếu nghỉ chỉ còn ${R(Math.min(...lk))} mm`)+(q>=o.mb?`, mặt bậc ${q} thì vừa`:''))}
 if(s.g.h>o.mh+.05)a(0,`Bậc cao ${f1(s.g.h)}, quá ${o.mh}`);if(o.b<o.mb)a(0,`Mặt bậc hẹp hơn ${o.mb}`);if(n>o.mn)a(0,`Vế ${n} bậc, quá ${o.mn}`);if(Math.min(...s.ns)==2)a(0,'Có vế chỉ 2 bậc');
 if(!o.kind&&s.ns.length>2&&!s.thru&&clear(s.ns,s.H,o)<2000)a(0,`Thông thủy giữa các vế ${R(clear(s.ns,s.H,o))}, dưới 2000`);
 if(!o.kind&&!(lk.length&&Math.min(...lk)<300)&&Math.min(1e9,...s.g.land.map(l=>l.dep))<o.w-.5)a(0,'Chiếu nghỉ hẹp hơn vế');return v}
function opts(){const o={kind};let ok=true;for(const k of TXT){const v=num($(k).value),bad=!(v>=LIM[k][0]&&v<=LIM[k][1]);$(k).classList.toggle('er',bad);if(bad)ok=false;o[k]=v}for(const k of CHK)o[k]=$(k).checked;o.ok=ok;return o}

let O=null,Ls=0,PU={};
function calc(){const old=O,o=O=opts();if(old)for(const k of TXT)if(old[k]!=o[k])PU={k,t:Date.now()};$('gapO').hidden=$('sideO').hidden=!!kind;$('eq').parentNode.hidden=false;
 {const v=o.b+2*o.h,b=$('bh'),k=v<600?'bước ngắn':v>650?'bước dài':'dễ đi';b.hidden=!(v>0);b.className=k=='dễ đi'?'':'x';b.querySelector('b').style.left=Math.max(0,Math.min(100,(v-500)/2.4))+'%';b.querySelector('em').textContent=v>0?R(v)+' '+k:''}
 const lv=rows.filter(r=>r.c).sort((a,b)=>a.z-b.z);for(const r of rows)r.s=null;ST=[];
 if(o.ok){ST=lv.slice(0,-1).map((r,i)=>({r,to:lv[i+1],H:lv[i+1].z-r.z,top:i==lv.length-2}));
  for(const s of ST){s.thru=!kind&&s.r.f==5&&s.top;if(!s.thru)s.ns=form(s.r.f==5?Object.assign({},s.r,{f:0}):s.r,s.H,o)}
  const typ=max([0,...ST.filter(s=>s.ns).map(s=>max(s.ns))])||o.mn;for(const s of ST)if(s.thru)s.ns=through(s.r,s.H,o,typ);
  Ls=max([0,...ST.map(s=>need(s.thru?s.ns.slice(0,2):s.ns,o))]);LN=lineAt(o);for(const s of ST){s.g=shape(s,Ls,o);s.v=notes(s,o,Ls);s.r.s=s}
  if(LN&&!LN.er&&ST.length)Ls=max(ST.flatMap(s=>s.g.land.flatMap(l=>l.p.map(q=>q[0]))))}
 if(!ST.some(s=>s.r==cur))cur=ST.length?ST.reduce((a,b)=>b.H>a.H?b:a).r:null;
 table();draw();info();ghost()}
/* Gửi khung thang của tầng đang chọn sang C# để vẽ nổi trên mặt bằng Revit, tọa độ bản vẽ, mm */
let gh='',GT=0;
function ghost(){clearTimeout(GT);GT=setTimeout(()=>{const s=cur&&cur.s,o=O,l=[];if(P&&s&&o.ok){const sd=!o.kind&&fy?-1:1,q=(x,y)=>{y=(y-o.w/2)*sd;return[R(P.x+x*P.dx-y*P.dy),R(P.y+x*P.dy+y*P.dx)]},ln=(a,b)=>l.push([...q(...a),...q(...b)]),pg=p=>p.forEach((a,i)=>ln(a,p[(i+1)%p.length]));
  for(const r of s.g.run){const y=y0(r,o);for(let i=0;i<r.n;i++){const x=r.x+r.s*i*o.b;ln([x,y],[x,y+o.w])}ln([r.x,y],[r.e,y]);ln([r.x,y+o.w],[r.e,y+o.w])}for(const a of s.g.land)if(a.near||a.dep>0)pg(a.p)}
  const t=l.map(v=>v.join(' ')).join('|'),k=+(!!P&&!!K&&!kind),i=[+!!P,k,t].join('/');if(i!=gh){gh=i;HD.send('ghost',{l:t,p:+!!P,k})}},120)}
function info(){const o=O;if(!o)return;const bad=ST.filter(s=>s.v.some(x=>x.er)),wn=ST.filter(s=>s.v.length),hs=ST.map(s=>s.g.h);let t;
 if(!o.ok)t='Có ô nhập chưa đúng, xem ô viền đỏ.';else if(!ST.length)t='Tích ít nhất 2 Level để thang đi qua.';
 else{t=`${ST.length} tầng, ${sum(ST.map(s=>sum(s.ns)))} bậc, ${sum(ST.map(s=>s.ns.length))} vế. Cao bậc ${f1(Math.min(...hs))}${f1(max(hs))==f1(Math.min(...hs))?'':' đến '+f1(max(hs))} mm.`+(bad.length?` ${bad.length} tầng chưa dựng được, xem cột Ghi chú.`:wn.length?` ${wn.length} tầng có cảnh báo.`:' Đầu vế trùng cao độ sàn ở mọi tầng.')}
 $('tot').textContent=t;$('tot').className=!o.ok||bad.length?'er':wn.length?'wn':'';
 const W=ST.length?ST[0].g.W:0;const kv=a=>a.map(([k,v])=>v?`<span>${E(k)}</span><b>${E(v)}</b>`:k).join('');$('pos').innerHTML=(P?kv([['Góc đặt',f1(P.a)+' độ'+(P.nan?', đã nắn':'')]]):'<p>Bấm giữa bậc đầu tiên, rồi bấm theo chiều mũi tên.</p>')+(ST.length?kv([['Cả thang chiếm',R(Ls)+' x '+R(W)]]):'');$('pick').textContent=P?'Vẽ lại đường hướng lên':'Vẽ 1 đường theo hướng lên';
 $('lnO').hidden=!!kind;$('lbo').hidden=!K;$('lve').disabled=$('lpick').disabled=busy||!P;$('lpick').title=$('lve').title=P?'Line là mép ngoài chiếu nghỉ. Chưa có line thì dùng chiều sâu':'Cần vẽ hướng lên trước';
 const dl=ST.flatMap(s=>s.g.land.filter(l=>l.ln).map(l=>l.dep)),nr=ST.some(s=>s.g.land.some(l=>l.near)),dr=dl.length?[R(Math.min(...dl)),R(max(dl))]:0;
 $('lnt').innerHTML=!P?'<p>Vẽ hướng lên trước.</p>':!K?'':LN&&LN.er?'<p class="er">Line không nằm ngang hướng lên. Chọn line khác.</p>':dr&&dr[0]<300?'<p class="er">Line quá gần bậc thang.</p>':dr?kv([['Sâu tới line',dr[0]+(dr[1]!=dr[0]?' đến '+dr[1]:'')]]):'';
 $('dO').hidden=!kind&&!!K&&!nr;$('dt').textContent=!kind&&K?'Chiều sâu phía sàn':'Chiều sâu';
 $('go').disabled=busy||!o.ok||!ST.length||bad.length>0||!P;$('go').title=P?'':'Cần bấm vị trí đặt trước';$('selb').disabled=busy||!last;$('pick').disabled=busy}

/* ---- Bảng tầng ---- */
let vis=[],mark=[];const FN=ns=>ns.length==1?`1 vế: ${ns[0]}`:`${ns.length} vế: ${ns.join(' + ')}`;
const g=HD.grid({scroll:$('sc'),body:$('tb'),head:$('ha'),cols:8,can:()=>true,empty:()=>'Dự án chưa có Level.',cls:r=>r.c?'':'off',
 row:r=>{const s=r.s,top=r.c&&!s,n=s&&s.v;return`<td>${E(r.n0)} (${lev(r.z)})</td>`+(s?`<td class="n">${R(s.H)}</td><td class="n">${sum(s.ns)}</td><td class="n">${f1(s.g.h)}</td><td class="${s.ns.length<4?'nw':''}">${FN(s.ns)}</td><td class="n">${s.g.land.length?R(Math.min(...s.g.land.map(l=>l.dep))):''}</td><td class="${n.some(x=>x.er)?'er':n.length?'warn':''}">${E(n.map(x=>x.t).join('. '))||'Đạt'}</td>`:`<td></td><td></td><td></td><td></td><td></td><td>${top?'Trên cùng':'Không dừng'}</td>`)},
 change:()=>{const t=vis.map(r=>+!!r.c).join('');mark=vis.filter((r,i)=>$('tb').children[i]&&$('tb').children[i].classList.contains('sel'));if(t!=sig){sig=t;ticks();setTimeout(calc);return}
  const m=mark.find(r=>r.s);if(m&&m!=cur){cur=m;draw();ghost()}bar()}});
function table(){vis=rows.slice().sort((a,b)=>b.z-a.z);sig=vis.map(r=>+!!r.c).join('');g.show(vis,true);bar()}
const FORM=[[[0,'Tự chọn số vế'],[2,'2 vế'],[4,'4 vế'],[5,'Vế cuối đi thẳng']],[[0,'Tự chọn số vế'],[1,'1 vế, không chiếu nghỉ'],[2,'2 vế'],[3,'3 vế']]];
function bar(){const m=mark.filter(r=>r.s),one=(k,d)=>m.length&&m.every(r=>(r[k]||0)==(m[0][k]||0))?m[0][k]||d:d;$('dc').textContent=m.length?m.length>1?`Đang chọn ${m.length} tầng, sửa riêng:`:`Sửa riêng ${m[0].n0}, lên ${m[0].s.to.n0}:`:'Chọn tầng để sửa riêng';
 if($('ff').dataset.k!=kind){$('ff').innerHTML=FORM[kind].map(([v,t])=>`<option value="${v}">${t}</option>`).join('');$('ff').dataset.k=kind}
 const top=m.length==1&&m[0].s.top;for(const p of $('ff').options)if(p.value=='5')p.hidden=!top;for(const k of['fn','ff','auto'])$(k).disabled=!m.length||busy;$('ff').value=one('f',0);if(document.activeElement!=$('fn'))$('fn').value=one('n','')}
const each=f=>{const m=mark.filter(r=>r.s);if(!m.length)return;m.forEach(f);save();calc()};
$('fn').onchange=()=>{const v=num($('fn').value);if($('fn').value.trim()&&!(v>=2&&v<=400)){say('Số bậc phải từ 2 đến 400.',true);bar();return}say('');each(r=>r.n=v?R(v):0)};$('ff').onchange=()=>each(r=>r.f=+$('ff').value);$('auto').onclick=()=>{$('fn').value='';each(r=>r.n=r.f=0)};

/* ---- Hình vẽ: bản vẽ kiến trúc, luôn vuông góc với khung. Khối bị cắt nét đậm có gạch; khối phía sau nét mảnh; sàn, dầm, tường xung quanh màu xám là minh họa ---- */
const N=v=>v.toFixed(1),path=(p,z)=>'M'+p.map(q=>N(q[0])+' '+N(q[1])).join('L')+(z?'Z':'');
const txt=(x,y,t,o={})=>`<text x="${N(x)}" y="${N(y)}" class="${o.c||''}" font-size="${o.s||12}" text-anchor="${o.a||'middle'}"${o.b?' font-weight="600"':''}${o.r?` transform="rotate(${N(o.r)} ${N(x)} ${N(y)})"`:''}>${E(t)}</text>`;
const hatch=(a,b)=>`<defs><pattern id="${a}" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><rect width="6" height="6" class="cf"/><path d="M0 0V6" class="ch"/></pattern><pattern id="${b}" width="9" height="9" patternUnits="userSpaceOnUse" patternTransform="rotate(-45)"><rect width="9" height="9" class="xf"/><path d="M0 0V9" class="xh"/></pattern></defs>`;
const rc=(p,a,b,c)=>`<path class="${c}" d="${path([p(a[0],a[1]),p(b[0],a[1]),p(b[0],b[1]),p(a[0],b[1])],1)}"/>`;
/* Đường kích thước ngang / đứng theo điểm ảnh; chỗ hẹp thì chữ đưa ra ngoài, không bỏ */
const dimH=(a,b,y,t)=>{if(a>b)[a,b]=[b,a];let w=t.length*6.3+4;if(b-a<=w&&t.includes(' = ')){t=t.split(' = ')[1];w=t.length*6.3+4}return`<path class="dm" d="M${N(a-4)} ${N(y)}H${N(b+4)}M${N(a-4)} ${N(y+4)}l8 -8M${N(b-4)} ${N(y+4)}l8 -8"/>`+txt((a+b)/2,b-a>w?y-5:y+15,t,{c:'dt',s:11.5})};
const dimV=(a,b,x,t,out)=>{if(a>b)[a,b]=[b,a];const w=t.length*6.3+4;return`<path class="dm" d="M${N(x)} ${N(a-4)}V${N(b+4)}M${N(x-4)} ${N(a+4)}l8 -8M${N(x-4)} ${N(b+4)}l8 -8"/>`+(b-a>w?txt(x-5,(a+b)/2,t,{c:'dt',s:11.5,r:-90}):out?txt(x+8,(a+b)/2+4,t,{c:'dt',s:11.5,a:'start'}):'')};
function draw(){$('wp').hidden=view>1;$('rgt').hidden=view!=0&&view!=2;$('v3').hidden=view!=3;$('mid').className='mid m'+view;$('tlb').hidden=$('sc').hidden=!!view;if(view==3)return solid();if(view<2)plan();if(view!=1){section();morph()}}
const khung=(w,h)=>`<rect class="fr" x="12" y="52" width="${w-24}" height="${Math.max(1,h-64)}" rx="10"/>`;
const y0=(r,o)=>r.lane?o.w+o.gap:0;

/* Ghi chú thông số: đặt ngay cạnh chỗ đo, mỗi thông số một mũi tên hai đầu + một dòng chữ. Đang gõ ô nào thì ghi chú và vùng đo của ô đó sáng lên; bấm ghi chú là nhảy tới ô nhập */
const isOn=id=>document.activeElement&&document.activeElement.id==id,stt=id=>(isOn(id)?' on':'')+(PU.k==id&&Date.now()-PU.t<500?' pu':''),nw=(k,v)=>k.length*6.05+v.length*7+21;
const zone=(id,d)=>isOn(id)?`<path class="zn${stt(id)}" d="${d}"/>`:'';
function note(id,k,v,A,B,x,y,eb){const W=nw(k,v),len=Math.hypot(B[0]-A[0],B[1]-A[1])||1,u=[(B[0]-A[0])/len,(B[1]-A[1])/len],out=len<20,at=(p,g)=>[p[0]+u[0]*g,p[1]+u[1]*g],hd=(p,g)=>{const b=at(p,8*g);return'M'+p.map(N)+'L'+N(b[0]-u[1]*3.6)+' '+N(b[1]+u[0]*3.6)+'L'+N(b[0]+u[1]*3.6)+' '+N(b[1]-u[0]*3.6)+'z'}; // chỗ hẹp: hai mũi tên quay từ ngoài vào
 const M=[(A[0]+B[0])/2,(A[1]+B[1])/2],bar=out?'M'+at(A,-15).map(N)+'L'+A.map(N)+'M'+B.map(N)+'L'+at(B,15).map(N):'M'+A.map(N)+'L'+B.map(N),side=M[1]>y-11&&M[1]<y+11,e=side?[M[0]<x?x:x+W,M[1]]:[Math.max(x+8,Math.min(x+W-8,M[0])),M[1]<y?y-11:y+11],d=bar+'M'+M.map(N)+(eb?'H'+N(M[0]+eb)+'V'+N(y-11):'L'+e.map(N)); // eb: đường dẫn bẻ góc, khỏi trùng mũi tên đứng
 return`<g class="ca${stt(id)}" data-f="${id}"><path class="h0" d="${d}"/><path class="h1" d="${d}"/><path class="h2" d="${hd(A,out?-1:1)+hd(B,out?1:-1)}"/><rect class="lb" x="${N(x)}" y="${N(y-11)}" width="${N(W)}" height="22" rx="6"/><text x="${N(x+W/2)}" y="${N(y+4.2)}" text-anchor="middle" font-size="12"><tspan class="k">${E(k)} </tspan><tspan class="v">${E(v)}</tspan></text></g>`}
for(const k of['pl','ct'])$(k).addEventListener('click',e=>{const g=e.target.closest('[data-f]');if(!g)return;const i=$(g.dataset.f),d=i.closest('details');if(d)d.open=true;i.focus();i.select()});
for(const k of TXT)for(const v of['focus','blur'])$(k).addEventListener(v,()=>setTimeout(()=>{if(O&&view<3)draw()}));
/* Mặt bằng tầng đang chọn. Góc xiên thật chỉ ghi bằng chữ */
function plan(){const sv=$('pl'),w=sv.clientWidth,h=sv.clientHeight,s=cur&&cur.s;if(!w||!h)return;if(!s){sv.innerHTML=txt(w/2,h/2,'Chưa có tầng để vẽ');return}
 const o=O,G=s.g,xs=[...G.run.flatMap(r=>[r.x,r.e]),...G.land.flatMap(l=>l.p.map(q=>q[0]))],LL=max(xs),WW=G.W,mn=Math.min(0,...xs),lo=mn-(o.kind?700:Math.min(1500,LL*.22)),wl=200,r1=G.run[0],l1=G.land.find(l=>!l.near),k1=G.run[o.kind?0:1]||r1,bad=l1&&l1.dep<=0;
 /* Thang dài so với khung: cắt ngắn đoạn bậc lặp lại (hai nét ziczac) để hình to lên; kích thước vẫn ghi số thật */
 const mL=o.kind?28:54,mR=o.kind?52:156,mB=o.kind?96:72,sh=(h-104-mB)/(WW+2*wl),gp=.6*o.b,cutAt=n=>(o.kind?G.run:[Object.assign({},r1,{x:0,s:1,n:Math.min(r1.n,k1.n)})]).filter(r=>r.n-1>n).map(r=>[r.x+Math.ceil(n/2)*o.b,r.x+(r.n-1-Math.floor(n/2))*o.b]);
 let cs=[],sw=0;for(let n=max(G.run.map(r=>r.n));n>=4;n--){cs=cutAt(n);sw=(w-mL-mR)/(LL-lo+wl-sum(cs.map(c=>c[1]-c[0]-gp)));if(sw>=sh)break}
 const cx=x=>x-sum(cs.map(([a,b])=>x<=a?0:x>=b?b-a-gp:(x-a)*(1-gp/(b-a)))),gone=x=>cs.some(([a,b])=>x>a+1&&x<b-1),sc=Math.min(sw,sh),wT=(cx(LL)-lo+wl)*sc,ox=mL+(w-mL-mR-wT)/2-lo*sc,oy=104+(h-104-mB-(WW+2*wl)*sc)/2+wl*sc;
 const fX=x=>ox+cx(x)*sc,fY=y=>oy+(fy&&!o.kind?y:WW-y)*sc,p=(x,y)=>[fX(x),fY(y)],ln=(l,c)=>`<path class="${c}" d="${path(l.map(q=>p(...q)))}"/>`;
 let q=hatch('hp','xp');
 /* tường ba phía, sàn tầng */
 q+=rc(p,[lo,-wl],[LL+wl,0],'ex')+rc(p,[lo,WW],[LL+wl,WW+wl],'ex')+rc(p,[LL,0],[LL+wl,WW],'ex')+rc(p,[lo,0],[s.thru?0:mn,WW],'fl');
 for(const l of G.land)if(l.near||l.dep>0)q+=`<path class="${l.near?'nr':'ld'}" d="${path(l.p.map(v=>p(...v)),1)}"/>`;
 const seen={};for(const r of G.run){const k=r.lane+'|'+r.x+'|'+r.n;if(seen[k])continue;seen[k]=1;const y=y0(r,o),b=y+o.w;q+=rc(p,[r.x,y],[r.e,b],'st');for(let i=1;i<r.n-1;i++)if(!gone(r.x+r.s*i*o.b))q+=ln([[r.x+r.s*i*o.b,y],[r.x+r.s*i*o.b,b]],'tr')}
 const rs=+$('rs').value;if(rs)for(const r of G.run){const y=y0(r,o),a=y+(r.lane?0:o.w-60),c=y+(r.lane?o.w-60:0);q+=rc(p,[r.x,a],[r.e,a+40],'rl');if(rs==2)q+=rc(p,[r.x,c],[r.e,c+40],'rl')}
 /* đường đi lên */
 const tr=[];G.run.forEach((r,i)=>{const y=y0(r,o)+o.w/2,l=G.land[i],n=G.run[i+1];tr.push([r.x,y],[r.e,y]);if(l&&!o.kind&&n.s!=r.s){const x=l.near?-o.d/2:(l.end+Math.max(r.e,n.x))/2;tr.push([x,y],[x,y0(n,o)+o.w/2])}});
 const f0=p(...tr[0]),en=p(...tr[tr.length-1]),be=p(...tr[tr.length-2]),d=en[0]>be[0]?-1:1;q+=ln(tr,'way')+`<circle class="dot" cx="${N(f0[0])}" cy="${N(f0[1])}" r="4"/><path class="arr" d="M${N(en[0])} ${N(en[1])}l${11*d} -5v10z"/>`;
 /* nét cắt trên vế đầu */
 const r0=G.run[0],xm=(r0.n-1)*o.b*.5,z=o.b*.45,yc=o.w/2,bk=[[xm-z,-70],[xm-z*.25,yc-o.w*.12],[xm+z*.9,yc-o.w*.04],[xm-z*.9,yc+o.w*.04],[xm+z*.25,yc+o.w*.12],[xm+z,o.w+70]];if(!cs.length)q+=ln(bk,'bk0')+ln(bk,'bk');
 for(const[a,b]of cs){const L=fX(a),R0=fX(b),g=(R0-L)/2,t=oy-wl*sc-7,u=oy+(WW+wl)*sc+3,m=(t+u)/2,zz=x=>[[x,t],[x,m-9],[x-5,m-4],[x+5,m+4],[x,m+9],[x,u]],A=zz(L+g*.45),B=zz(R0-g*.45);q+=`<path class="pp" d="${path([...A,...B.slice().reverse()],1)}"/><path class="bk" d="${path(A)}"/><path class="bk" d="${path(B)}"/>`}
 let c0=0;const dn={};if(o.b*sc>13)G.run.forEach(r=>{const k=r.lane+'|'+r.x,y=y0(r,o)+o.w*(r.lane?.8:.2);if(!dn[k]){dn[k]=1;const a=p(r.x+r.s*o.b/2,y),b=p(r.e-r.s*o.b/2,y);q+=txt(a[0],a[1]+4,String(c0+1),{s:11,c:'no'})+(r.n>2?txt(b[0],b[1]+4,String(c0+r.n-1),{s:11,c:'no'}):'')}c0+=r.n});
 /* kích thước: dưới là dọc lồng, phải là ngang lồng */
 const by=oy+(WW+wl)*sc+20,rx=fX(LL+wl)+16,ds=[[0,r0.e,`${r0.n-1} x ${f1(o.b)} = ${f1((r0.n-1)*o.b)}`]],l0=G.land.find(l=>!l.near);
 if(o.kind)G.land.forEach((l,i)=>{const n=G.run[i+1];ds.push([l.p[0][0],l.p[1][0],f1(o.d)],[n.x,n.e,`${n.n-1} x ${f1(o.b)} = ${f1((n.n-1)*o.b)}`])});else if(l0&&!bad)ds.push([r0.e,l0.end,f1(l0.end-r0.e)]);
 if(s.thru){const r=G.run[2];ds.push([-o.d,0,f1(o.d)],[r.e,r.x,`${r.n-1} x ${f1(o.b)} = ${f1((r.n-1)*o.b)}`])}
 for(const[a,b,t]of ds)q+=dimH(fX(a),fX(b),by,t);const tot=ds.flatMap(v=>[v[0],v[1]]);if(ds.length>1)q+=dimH(fX(Math.min(...tot)),fX(max(tot)),by+(ds.some(v=>Math.abs(fX(v[1])-fX(v[0]))<=v[2].split(' = ').pop().length*6.3+4)?36:24),f1(max(tot)-Math.min(...tot)));
 if(!o.kind)q+=dimV(fY(0),fY(G.W),fX(lo)-14,f1(G.W));
 const fm=p((lo+(s.thru?0:mn))/2,s.thru?o.w/2:o.kind?WW*.8:WW/2);if(o.kind)fm[1]=Math.min(fm[1],fY(o.w/2)-20);q+=txt(fm[0],fm[1]+4,'SÀN',{b:1,s:12,c:'sn'});
 /* line chiếu nghỉ: nét xanh nổi; cắt vào bậc thì đỏ */
 if(LN&&!LN.er&&l1){const a=p(LN.c,0),b=p(LN.c+LN.m*G.W,G.W);q+=`<path class="lk${bad?' er':''}" d="${path([a,b])}"/>`}
 const st0=p(0,o.w/2);q+=`<circle class="s1" cx="${N(st0[0])}" cy="${N(st0[1])}" r="6"/>`+txt(st0[0]-10,st0[1]+4,'LÊN',{a:'end',b:1,s:12,c:'up'});
 /* ghi chú: mặt bậc, chiếu nghỉ ở trên; bề rộng, khe ở bên phải */
 const ty=oy-wl*sc-10,py=ty-22,xe=o.kind?r1.e:Math.min(r1.e,k1.x),j=cs.length?1:Math.max(1,Math.round(r1.n*.2)),yk=o.kind?0:o.w+o.gap,yT=fy&&!o.kind?0:WW,xt=(x,y)=>`<path class="xt" d="M${N(x)} ${N(ty-5)}V${N(fY(y))}"/>`;let nb='',lx=1e9;
 q+=zone('w',path([p(0,0),p(r1.e,0),p(r1.e,o.w),p(0,o.w)],1))+zone('gap',path([p(0,o.w),p(xe,o.w),p(xe,yk),p(0,yk)],1))+zone('b',path([p(j*o.b,yk),p((j+1)*o.b,yk),p((j+1)*o.b,yk+o.w),p(j*o.b,yk+o.w)],1))+(l1&&!bad?zone('d',path(l1.p.map(v=>p(...v)),1)):'');
 if(l1&&!bad){const a=o.kind?r1.e:fy?r1.e:k1.x,b=l1.ln?LN.c+LN.m*yT:o.kind?a+o.d:l1.end,k=l1.ln?'Chiếu nghỉ theo line':'Chiếu nghỉ',v=f1(R(b-a)),W=nw(k,v);lx=Math.min(w-20-W,Math.max(30+nw('Mặt bậc',f1(o.b)),(fX(a)+fX(b))/2-W/2));nb+=xt(fX(a),yT)+xt(fX(b),yT)+note('d',k,v,[fX(a),ty],[fX(b),ty],lx,py)}
 {const a=j*o.b,b=a+o.b,W=nw('Mặt bậc',f1(o.b));nb+=xt(fX(a),yT)+xt(fX(b),yT)+note('b','Mặt bậc',f1(o.b),[fX(a),ty],[fX(b),ty],Math.max(20,Math.min(lx-10-W,(fX(a)+fX(b))/2-W/2)),py)}
 {const c=(fY(0)+fY(o.w))/2,g=(fY(o.w)+fY(yk))/2;nb+=o.kind?note('w','Bề rộng vế',f1(o.w),[rx,fY(o.w)],[rx,fY(0)],Math.min(w-20,rx+20)-nw('Bề rộng vế',f1(o.w)),by+46,10):note('w','Bề rộng vế',f1(o.w),[rx,fY(o.w)],[rx,fY(0)],rx+16,c);if(!o.kind&&o.gap)nb+=note('gap','Khe giữa',f1(o.gap),[rx,Math.min(fY(o.w),fY(yk))],[rx,Math.max(fY(o.w),fY(yk))],rx+16,c>g?Math.min(g,c-26):Math.max(g,c+26))}
 q+=nb;
 sv.innerHTML=q+khung(w,h)+txt(16,24,`Mặt bằng ${cur.n0}`,{a:'start',s:14,b:1})+txt(16,42,`Lên ${s.to.n0}: ${sum(s.ns)} bậc, cao ${f1(G.h)} mm`+(P&&Math.abs(P.a)>.05?`. Trong Revit đặt xiên ${f1(P.a)} độ`:''),{a:'start',c:'dt'})}

/* Biên dạng một vế: mặt trên là bậc, mặt dưới là bản thang dày đều t */
function prof(r,h,o){const n=r.n,tv=o.t*Math.hypot(1,h/o.b),k=h/o.b,p=[[0,0]];for(let i=0;i<n;i++){p.push([i*o.b,(i+1)*h]);if(i<n-1)p.push([(i+1)*o.b,(i+1)*h])}
 const top=n*h,xe=(n-1)*o.b,xt=Math.max(xe,(top-o.tl+tv)/k),xb=Math.max(0,(tv-o.tl)/k);if(r.last)p.push([xe,xe*k-tv]);else{if(xt>xe)p.push([xt,top]);p.push([xt,top-o.tl])}p.push([xb,-o.tl]);if(xb>0)p.push([0,-o.tl]);return p.map(q=>[r.x+r.s*q[0],r.z+q[1]])}
/* Mặt cắt dọc lồng thang qua mọi tầng */
let band=[],zm={k:1,x:0,y:0};
function section(){const sv=$('se'),w=sv.clientWidth,h=sv.clientHeight;if(!w||!h)return;if(!ST.length){sv.innerHTML=txt(w/2,h/2,'Tích ít nhất 2 Level để thang đi qua');return}
 const o=O,z0=ST[0].r.z,z1=ST[ST.length-1].to.z,X=ST.flatMap(s=>[...s.g.run.flatMap(r=>[r.x,r.e]),...s.g.land.flatMap(l=>l.p.map(q=>q[0]))]),L=max(X),mn=Math.min(0,...X),fl=1500,wl=200,bh=400,xl=mn-fl,xr=L+wl+(o.kind?900:0),one=view==2&&cur.s,up=1250,dn=650,za=one?cur.z:z0,zb=one?cur.s.to.z:z1,ss=cur.s,pad=[76,106,view==2?56:44,78];
 const s1=Math.min((w-pad[0]-pad[1])/(xr-xl),(h-pad[2]-pad[3])/(zb-za+up+dn)),sc=s1*zm.k,ox=(pad[0]+((w-pad[0]-pad[1])-(xr-xl)*s1)/2)*zm.k+zm.x,oy=(pad[2]+((h-pad[2]-pad[3])-(zb-za+up+dn)*s1)/2+(zb-z0+up)*s1)*zm.k+zm.y;
 const fX=x=>ox+(x-xl)*sc,fZ=z=>oy-(z-z0)*sc,p=(x,z)=>[fX(x),fZ(z)],lvz=[...ST.map(s=>s.r),ST[ST.length-1].to],rs=+$('rs').value,cut=o.kind?0:1;let bk='',md='',fr='',ct='',lb='',q=hatch('hs','xs');band=[];
 for(const s of ST){const a=fZ(s.to.z),b=fZ(s.r.z);band.push([a,b,s.r]);if(s.r==cur&&!one)q+=`<rect class="hi" x="0" y="${N(a)}" width="${w}" height="${N(b-a)}"/>`}
 /* tường lồng thang phía sau và tường bị cắt ở cuối lồng */
 q+=rc(p,[mn-(o.kind?0:0),z0],[L,z1+up-300],'wb');if(!o.kind)ct+=rc(p,[L,z0-o.tl],[L+wl,z1+up-300],'ex');
 const rail=r=>{let t='',a='';for(let i=0;i<r.n;i++){const x=r.x+r.s*Math.min(i+.5,r.n-1)*o.b,z=r.zz+(i+1)*r.h;t+=`M${N(fX(x))} ${N(fZ(z))}V${N(fZ(z+900-(i<r.n-1?0:r.h/2)))}`}const A=r.x+r.s*.5*o.b,za=r.zz+r.h,k=r.h/o.b,zb=za+(r.n-1.5)*r.h,hh=e=>path([p(A,za+e),p(r.e,zb+e)]);return`<path class="bl" d="${t}"/><path class="hr" d="${hh(900)}"/><path class="bl" d="${hh(450)}"/>`};
 for(const s of ST){for(const r0 of s.g.run){const r=Object.assign({},r0,{zz:s.r.z+r0.z,h:s.g.h}),d=path(prof(r0,s.g.h,o).map(v=>p(v[0],v[1]+s.r.z)),1),c=r.lane==cut,g=`<path class="${c?'cut':'bh'}" d="${d}"/>`+(rs?`<g class="${c?'':'far'}">${rail(r)}</g>`:'');if(c)fr+=g;else bk+=g;
   if(o.b*(r.n-1)*sc>74&&s.g.h*sc>3){const m=p((r.x+r.e)/2,r.zz+r.n*r.h/2);lb+=txt(m[0]+r.s*(o.t*sc*.6+30),m[1]+o.t*sc*.7+22,r.n+' bậc',{s:11.5,c:'tg'})}}
  for(const l of s.g.land){if(!l.near&&l.dep<=0)continue;const x=l.p.map(v=>v[0]),a=Math.min(...x),b=max(x);md+=rc(p,[a,s.r.z+l.z],[b,s.r.z+l.z-o.tl],'cut')}}
 /* sàn và dầm từng tầng; tầng dưới cùng sàn chạy hết lồng */
 lvz.forEach((l,i)=>{const u=ST.find(s=>s.to==l),e=u?u.g.run[u.g.run.length-1].e:0,sl=(a,b,c)=>ct+=`<path class="ex" d="${path([[a,l.z],[b,l.z],...(c>0?[[b,l.z-bh],[b-200,l.z-bh],[b-200,l.z-o.tl]]:[[b,l.z-o.tl]]),...(c<0?[[a+200,l.z-o.tl],[a+200,l.z-bh],[a,l.z-bh]]:[[a,l.z-o.tl]])].map(v=>p(...v)),1)}"/>`;
  if(!i)sl(xl,o.kind?xr:L+wl,0);else if(o.kind){sl(xl,0,1);sl(e,Math.max(e+900,xr),-1)}else sl(xl,Math.min(0,e),1)});
 /* cao độ */
 const gp=Math.min(...ST.map(s=>s.H))*sc,rx=w-pad[1]+8;let ly=1e9;for(const l of lvz){const y=fZ(l.z);q+=`<path class="lv" d="M${pad[0]-8} ${N(y)}H${rx}"/>`;if(ly-y<15)continue;ly=y;lb+=`<path class="tri" d="M${rx-6} ${N(y)}l-5 -8h10z"/>`+txt(rx+4,gp<34?y+4:y-4,l.n0.length>15?l.n0.slice(0,14)+'…':l.n0,{a:'start',b:1})+(gp<34?'':txt(rx+4,y+12,lev(l.z),{a:'start',s:11,c:'dt'}))}
 /* kích thước đứng: ngoài là cao tầng, trong là cao từng vế */
 for(const s of ST){lb+=dimV(fZ(s.r.z),fZ(s.to.z),28,String(R(s.H)));const zs=[s.r.z,...s.g.run.map(r=>s.r.z+r.z+r.n*s.g.h)];if(s.ns.length>1&&gp>70)for(let i=1;i<zs.length;i++)lb+=dimV(fZ(zs[i-1]),fZ(zs[i]),56,f1(zs[i]-zs[i-1]))}
 /* kích thước ngang của tầng đang chọn, đặt dưới cùng */
 const s=cur.s,dy=h-46,r0=s.g.run[0],hs=[[r0.x,r0.e,`${r0.n-1} x ${f1(o.b)}`]];if(o.kind)s.g.land.forEach((l,i)=>{const n=s.g.run[i+1];hs.push([l.p[0][0],l.p[1][0],f1(o.d)],[n.x,n.e,`${n.n-1} x ${f1(o.b)}`])});else{const l=s.g.land.find(l=>!l.near);if(l)hs.push([r0.e,l.end,f1(l.end-r0.e)])}if(s.thru){const r=s.g.run[2];hs.push([-o.d,0,f1(o.d)],[r.e,r.x,`${r.n-1} x ${f1(o.b)}`])}
 {const r=ss.g.run[1]||ss.g.run[0],c=p(r.x+r.s*.6*o.b,ss.r.z+r.z+ss.g.h*.8),k=Math.max(15,1.9*o.b*sc),d=k*.72;lb+=`<circle class="ga" cx="${N(c[0])}" cy="${N(c[1])}" r="${N(k)}"/><circle class="gb" cx="${N(c[0]-r.s*d)}" cy="${N(c[1]+d)}" r="9"/>`+txt(c[0]-r.s*d,c[1]+d+4,'A',{s:11.5,b:1,c:'gt'})}
 let bt='';if(hs.every(([a,b,t])=>Math.abs(b-a)*sc>t.length*6.3+4))for(const[a,b,t]of hs)bt+=dimH(fX(a),fX(b),dy,t);
 sv.innerHTML=q+bk+md+fr+ct+`<rect class="pp" x="${rx-1}" width="${w}" height="${h}"/><rect class="pp" width="${pad[0]-12}" height="${h}"/>`+lb+`<rect class="pp" y="${h-68}" width="${w+3}" height="72"/><rect class="pp" x="-3" y="-3" width="${w+6}" height="${one?51:37}"/>`+bt
  +band.map(([a,b],i)=>`<rect class="bd" data-i="${i}" x="0" y="${N(a)}" width="${w}" height="${N(b-a)}"/>`).join('')+txt(16,24,one?`Mặt cắt ${cur.n0} lên ${cur.s.to.n0}`:'Mặt cắt dọc lồng thang',{a:'start',s:14,b:1})+(one?txt(16,42,'Bấm vào tầng trên hoặc dưới để chuyển. Lăn chuột để phóng, kéo để dời.',{a:'start',c:'dt'}):'')
  +(w<430?'':`<rect class="cut" x="16" y="${h-20}" width="16" height="11"/>`+txt(38,h-10,o.kind?'Thang':'Vế bị cắt',{a:'start',s:11.5,c:'dt'})+(o.kind?'':`<rect class="bh" x="104" y="${h-20}" width="16" height="11"/>`+txt(126,h-10,'Vế phía sau',{a:'start',s:11.5,c:'dt'}))+`<rect class="ex" x="206" y="${h-20}" width="16" height="11"/>`+txt(228,h-10,'Sàn, dầm, tường có sẵn (minh họa)',{a:'start',s:11.5,c:'dt'}))}
/* Chi tiết A: phóng to chỗ chiếu nghỉ gặp vế trên của tầng đang chọn. Hình chuyển dần theo số đang gõ, tỷ lệ giữ nguyên nên thấy rõ to nhỏ; chiếc giày 270 mm để so mặt bậc */
let DT=null,TW=0;
function morph(){clearTimeout(TW);if(!ST.length||!cur){DT=null;return detail()}const o=O,to={b:o.b,h:cur.s.g.h,t:o.t,tl:o.tl},a=DT,t0=Date.now();if(!a||document.hidden||matchMedia('(prefers-reduced-motion:reduce)').matches||Object.keys(to).every(k=>Math.abs(a[k]-to[k])<.01)){DT=to;return detail()}
 const st=()=>{const k=Math.min(1,(Date.now()-t0)/280),e=1-Math.pow(1-k,3);DT={};for(const i in to)DT[i]=a[i]+(to[i]-a[i])*e;detail();if(k<1)TW=setTimeout(st,16)};st()}
function detail(){const sv=$('ct'),w=sv.clientWidth,h=sv.clientHeight;if(!w||!h)return;if(!DT||!cur){sv.innerHTML='';return}
 const o=O,s=cur.s,G=s.g,r=G.run[1]||G.run[0],ld=G.run.length>1,l=ld&&G.land[0],dep=ld?Math.max(300,l.ln?l.dep:o.d):3000,{b,h:H,t,tl}=DT,oo=Object.assign({},o,{b,t,tl}),e=r.s,sc=Math.min((h-148)/(3.3*Math.max(170,H)+Math.max(150,tl)),(w-60)/(560+3.2*Math.max(300,b))),X0=w/2-e*(3.2*b-560)*sc/2,Y0=h-20-(Math.max(150,tl)*sc+40)-Math.max(0,(h-148-(3.3*H+Math.max(150,tl))*sc)/2);
 const p=(x,z)=>[X0+e*x*sc,Y0-z*sc],pg=a=>path(a.map(q=>p(...q)),1),k=H/b,n=Math.hypot(1,k),tv=t*n;let q=hatch('hd','xd')+`<defs><clipPath id="cd"><rect x="12" y="52" width="${w-24}" height="${Math.max(1,h-64)}" rx="10"/></clipPath></defs><g clip-path="url(#cd)">`;
 q+=`<path class="${ld?'cut':'ex'}" d="${pg([[-dep,0],[0,0],[0,-tl],[-dep,-tl]])}"/>`+(ld&&!o.kind?`<path class="ex" d="${pg([[-dep-200,5e3],[-dep,5e3],[-dep,-5e3],[-dep-200,-5e3]])}"/>`:'')+`<path class="cut" d="${pg(prof({x:0,s:1,z:0,n:r.n,last:r.last},H,oo))}"/>`;
 q+=zone('tl',pg([[-dep,0],[0,0],[0,-tl],[-dep,-tl]]))+zone('t',pg([[0,0],[9*b,9*H],[9*b,9*H-tv],[0,-tv]]))+zone('h',pg([[-90,0],[0,0],[0,H],[-90,H]]))+zone('b',pg([[b,2*H],[2*b,2*H],[2*b,2*H+60],[b,2*H+60]]));
 if(r.n>4){const g=3*b-275;const u=(x,z)=>p(g+x,3*H+z).map(N).join(" ");q+=`<path class="sh" d="M${u(4,16)}C${u(-6,60)} ${u(2,95)} ${u(8,128)}L${u(84,128)}C${u(88,98)} ${u(108,84)} ${u(150,72)}C${u(200,62)} ${u(262,58)} ${u(268,16)}Z"/><path class="so" d="M${u(0,0)}L${u(0,18)}L${u(270,18)}L${u(270,0)}Z"/>`}q+='</g>';
 {const v=f1(o.b),W=nw('Mặt bậc',v),y=p(0,2*H)[1]-13,a=p(b,0)[0],c=p(2*b,0)[0],m=(a+c)/2;q+=note('b','Mặt bậc',v,[a,y],[c,y],e>0?m+6-W:m-6,y-26)}
 {const v=f1(G.h),x=X0-e*18,W=nw('Cao bậc',v);q+=note('h','Cao bậc',v,[x,p(0,H)[1]],[x,Y0],e>0?x-16-W:x+16,(p(0,H)[1]+Y0)/2)}
 {const v=f1(o.tl),x=X0-e*Math.min(dep*.6,330)*sc,W=nw(ld?'Dày chiếu nghỉ':'Dày sàn',v);q+=note('tl',ld?'Dày chiếu nghỉ':'Dày sàn',v,[x,Y0],[x,p(0,-tl)[1]],Math.max(16,Math.min(w-16-W,x-W/2)),p(0,-tl)[1]+27)}
 {const v=f1(o.t),A=p(2*b,2*H),B=p(2*b+t*k/n,2*H-t/n),W=nw('Dày bản thang',v),x=e>0?B[0]+4:B[0]-4-W;q+=note('t','Dày bản thang',v,A,B,Math.max(16,Math.min(w-16-W,x)),B[1]+34)}
 sv.innerHTML=q+khung(w,h)+`<circle class="gb" cx="25" cy="20" r="9"/>`+txt(25,24,'A',{s:11.5,b:1,c:'gt'})+txt(42,24.5,'Chi tiết bậc thang',{a:'start',s:14,b:1})+txt(16,43,'Phóng to từ mặt cắt, giày dài 270 mm để so mặt bậc',{a:'start',c:'dt'})}

/* Lăn để phóng, kéo để dời, nhấp đúp về ban đầu */
let pan=null,moved=false;$('se').addEventListener('wheel',e=>{e.preventDefault();const b=$('se').getBoundingClientRect(),k=Math.max(1,Math.min(14,zm.k*Math.exp(-e.deltaY*.0015))),r=k/zm.k,x=e.clientX-b.left,y=e.clientY-b.top;zm=k==1?{k:1,x:0,y:0}:{k,x:x-(x-zm.x)*r,y:y-(y-zm.y)*r};section()},{passive:false});
$('se').addEventListener('mousedown',e=>{if(e.button<2){e.preventDefault();pan=[e.clientX-zm.x,e.clientY-zm.y,e.clientX,e.clientY];moved=false}});addEventListener('mousemove',e=>{if(!pan)return;if(!(e.buttons&5)){pan=null;return}if(!moved&&Math.hypot(e.clientX-pan[2],e.clientY-pan[3])<4)return;moved=true;zm.x=e.clientX-pan[0];zm.y=e.clientY-pan[1];section()});addEventListener('mouseup',()=>pan=null);$('se').addEventListener('dblclick',()=>{zm={k:1,x:0,y:0};section()});
$('se').addEventListener('click',e=>{const i=e.target.dataset.i;if(i==null||moved)return;zm={k:1,x:0,y:0};const r=band[i][2],tr=$('tb').children[vis.indexOf(r)];if(tr){tr.lastChild.dispatchEvent(new MouseEvent('mousedown',{bubbles:true}));dispatchEvent(new MouseEvent('mouseup'));if(!view)tr.scrollIntoView({block:'nearest'});draw()}});
/* Khối 3D */
let V3=null;
function ears(p){let A=0;p.forEach((a,i)=>{const b=p[(i+1)%p.length];A+=a[0]*b[1]-b[0]*a[1]});const v=p.map((_,i)=>i);if(A<0)v.reverse();const cr=(a,b,c)=>(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]),out=[];let g=0;
 while(v.length>2&&g++<5e3){let ok=false;for(let i=0;i<v.length;i++){const a=v[(i+v.length-1)%v.length],b=v[i],c=v[(i+1)%v.length],k=cr(p[a],p[b],p[c]);if(k<-1e-6)continue;if(k>1e-6&&v.some(j=>j!=a&&j!=b&&j!=c&&cr(p[a],p[b],p[j])>=-1e-6&&cr(p[b],p[c],p[j])>=-1e-6&&cr(p[c],p[a],p[j])>=-1e-6))continue;if(k>1e-6)out.push([a,b,c]);v.splice(i,1);ok=true;break}if(!ok)break}return out}
function solid(){if(!V3)V3=view3d($('cv'),()=>[[196,203,214],document.documentElement.classList.contains('dark')?[15,23,42]:[51,65,85]]);const o=O,t=[],k=[],sg=[],ad=(a,b,c,col)=>{t.push(...a,...b,...c);k.push(col)};
 const ex=(p,f,a,b,col)=>{for(const[i,j,l]of ears(p)){ad(f(p[i],a),f(p[j],a),f(p[l],a),col);ad(f(p[i],b),f(p[j],b),f(p[l],b),col)}p.forEach((u,i)=>{const v=p[(i+1)%p.length];ad(f(u,a),f(v,a),f(v,b),col);ad(f(u,a),f(v,b),f(u,b),col)})};
 const m=(x,y,z)=>[x/1e3,(fy?-y:y)/1e3,z/1e3],xz=(q,y)=>m(q[0],y,q[1]),xy=(q,z)=>m(q[0],q[1],z),C1=[205,211,221],C2=[176,186,200],C3=[214,196,150];
 for(const s of ST){for(const r of s.g.run){const y=r.lane?o.w+o.gap:0;ex(prof(r,s.g.h,o).map(q=>[q[0],q[1]+s.r.z]),xz,y,y+o.w,C1);
   if($('rs').value!='0')for(const yy of $('rs').value=='2'?[y+60,y+o.w-60]:[r.lane?y+60:y+o.w-60])for(let i=0;i<r.n;i++){const x=r.x+r.s*i*o.b,z=s.r.z+r.z+(i+1)*s.g.h;sg.push(...m(x,yy,z),...m(x,yy,z+900));if(i<r.n-1)for(const u of[900,870,450])sg.push(...m(x,yy,z+u),...m(x+r.s*o.b,yy,z+s.g.h+u))}}
  for(const l of s.g.land)ex(l.p,xy,s.r.z+l.z,s.r.z+l.z-o.tl,C2)}
 const W=ST.length?ST[0].g.W:0;for(const l of ST.length?[...ST.map(s=>s.r),ST[ST.length-1].to]:[]){const up=ST.find(s=>s.to==l),e=up?up.g.run[up.g.run.length-1].e:0,bx=(a,b)=>ex([[a,-300],[b,-300],[b,W+300],[a,W+300]],xy,l.z,l.z-o.tl,C3);const bm=(a,b)=>ex([[a,0],[b,0],[b,W],[a,W]],xy,l.z-o.tl,l.z-400,C3);if(!up)bx(-1500,o.kind?Ls:Ls+200);else if(o.kind){bx(-1500,0);bx(e,e+1300);bm(-200,0);bm(e,e+200)}else{const q=Math.min(0,e);bx(q-1500,q);bm(q-200,q)}}
 V3.set(Float32Array.from(t),Float32Array.from(sg),k)}

/* ---- Ô nhập, nút ---- */
const seg=(id,f)=>$(id).addEventListener('click',e=>{const b=e.target.closest('button');if(b&&!busy){f(+b.dataset.v);segs();save();calc()}}),segs=()=>{for(const[i,v]of[['kind',kind],['dim',view],['side',fy]])for(const b of $(i).children){const on=+b.dataset.v==v;b.classList.toggle('on',on);b.setAttribute('aria-pressed',on)}};
seg('kind',v=>{kind=v;zm={k:1,x:0,y:0};for(const r of rows)r.f=0});seg('dim',v=>view=v);
const keep=(k,v)=>{k="st_"+k;if(HD.mem(k,null)!=String(v))HD.remember(k,v)}; // st_: khung đã dùng w, h để nhớ kích thước cửa sổ
function save(){for(const k of[...TXT,...SEL])keep(k,$(k).value);for(const k of CHK)keep(k,+$(k).checked);keep('kind',kind);keep('side',fy);keep('view',view);keep('more',+$('more').open)}
const ticks=()=>keep('lv',D.doc+'|'+rows.filter(r=>r.c).map(r=>r.id).join('|')); // Level đã tích, nhớ theo dự án
const lock=v=>{busy=v;document.body.classList.toggle('busy',v);g.lock(v);bar();info()};
/* Loại có sẵn trong dự án thì bề dày lấy theo loại */
const thick=()=>{const t=D.types[$('type').selectedIndex],own=!t||t.own;for(const k of['t','tl']){$(k).disabled=!own;if(!own&&t[k]>=60)$(k).value=String(R(t[k]*10)/10)}}
for(const k of TXT)$(k).oninput=calc,$(k).onchange=save;for(const k of[...CHK,...SEL])$(k).onchange=()=>{if(k=='type')thick();save();calc()};$('more').ontoggle=save;
seg('side',v=>fy=v);
$('pick').onclick=()=>{if(busy)return;lock(true);say('Vẽ 1 đường trên mặt bằng, ESC để thôi.');HD.send('pick')};const line=k=>{if(busy||!P)return;lock(true);say(k?'Bấm vào một line có sẵn, ESC để thôi.':'Vẽ line mép ngoài chiếu nghỉ, ESC để thôi.');HD.send('land',{pick:k})};$('lve').onclick=()=>line(0);$('lpick').onclick=()=>line(1);$('lbo').onclick=()=>{if(busy)return;K=null;say('');calc()};$('selb').onclick=()=>{if(busy)return;lock(true);HD.send('sel')};
const build=redo=>{lock(true);say('Đang dựng '+ST.length+' tầng...');HD.send('build',{o:{kind,fy,b:O.b,w:O.w,gap:O.gap,t:O.t,tl:O.tl,off:O.off,mh:O.mh,mb:O.mb,hole:+O.hole,arrow:+O.arrow,rs:+$('rs').value,own:+!!(D.types[$('type').selectedIndex]||{}).own,type:$('type').value,rail:$('rail').value,redo:+redo},s:ST.map(s=>({a:s.r.id,b:s.to.id,n:s.r.n0,run:s.g.run.map(r=>({x:r.x,e:r.e,s:r.s,lane:r.lane,n:r.n,z:r.z})),land:s.g.land.map(l=>({z:l.z,p:l.p}))}))})};
$('go').onclick=()=>{if(busy||$('go').disabled)return;if(last&&!newpos)HD.ask('Dựng lại cầu thang','Thang vừa dựng ở vị trí này sẽ được thay bằng bản mới.','Thay và dựng',()=>build(true));else build(false)};
{const ro=new ResizeObserver(()=>{if(O)draw()});for(const k of['wp','ws','wc','v3'])ro.observe($(k))}
HD.on('data',m=>{const same=D.doc===m.doc&&rows.length,old=rows;D=m;const M=(k,d)=>HD.mem("st_"+k,d),DF={b:300,h:165,d:1300,w:1250,gap:200,t:150,tl:150,off:0,mh:180,mb:250,mn:18,eq:1,hole:0,arrow:1,rs:1},was=[$('type').value,$('rail').value];
 $('type').innerHTML=m.types.map(x=>`<option>${E(x.n)}</option>`).join('');$('rail').innerHTML=m.rails.map(x=>`<option>${E(x)}</option>`).join('');
 if(!same){P=K=null;last=false;for(const k of TXT)$(k).value=M(k,DF[k]);for(const k of CHK)$(k).checked=M(k,DF[k])=='1';$('rs').value=M('rs',DF.rs);kind=+M('kind',0);fy=+M('side',0);view=+M('view',0);$('more').open=M('more',0)=='1'}
 ['type','rail'].forEach((k,i)=>{const v=same?was[i]:M(k,'');if([...$(k).options].some(p=>p.value==v))$(k).value=v});thick();
 const tk=M('lv','').split('|'),mine=tk.length>2&&tk[0]==m.doc&&tk.slice(1).filter(x=>m.levels.some(l=>l.id==x)).length>1;
 rows=m.levels.map(l=>{const q=same&&old.find(x=>x.id==l.id);return{id:l.id,n0:l.n,z:l.z,c:q?q.c:mine?tk.includes(l.id):!!l.c,n:q?q.n:0,f:q?q.f:0}});if(cur)cur=rows.find(r=>r.id==cur.id)||null;
 zm={k:1,x:0,y:0};segs();lock(false);calc();if(m.m)say(m.m,m.er)});
HD.on('pos',m=>{P={a:m.a,nan:m.nan,x:m.x,y:m.y,dx:m.dx,dy:m.dy};newpos=true;save();lock(false);say(m.m);calc()});HD.on('land',m=>{K=m.p;lock(false);say(m.m);calc()});
HD.on('msg',m=>{lock(false);say(m.m,m.er)});HD.on('built',m=>{if(m.ok){last=true;newpos=false;gh=''}lock(false);say(m.m,m.er)});
