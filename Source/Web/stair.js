/* Trang Dựng Cầu Thang Bộ. Chia bậc, chia vế, chiếu nghỉ tính trên trang; C# đọc Level + loại thang, lấy vị trí, kiểm lại (StairPlan) rồi dựng (StairBuilder). C# gửi: data, pos, built, msg.
   Tọa độ riêng của thang: x dọc lồng thang tính từ mép bậc đầu tiên (mép sàn), y ngang lồng tính từ cạnh vế đầu, z cao độ, mm. */
let D={levels:[],types:[],rails:[]},P=null,rows=[],ST=[],cur=null,kind=0,fx=0,fy=0,view=0,busy=true,last=false,newpos=false,sig='';
const TXT=['b','h','d','w','gap','t','tl','off','mh','mb','mn'],CHK=['full','eq','hole','arrow'],SEL=['type','rail','rs'];
const num=s=>{s=String(s).trim().replace(',','.');return s&&isFinite(s)?+s:NaN},R=Math.round,f1=v=>String(R(v*10)/10).replace('.',','),sum=a=>a.reduce((x,y)=>x+y,0),max=a=>Math.max(...a),lev=z=>(z<0?'-':z>0?'+':'±')+(Math.abs(z)/1000).toFixed(3).replace('.',','),E=HD.esc;
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)};
const LIM={b:[150,600],h:[80,300],d:[300,20000],w:[300,10000],gap:[0,5000],t:[60,600],tl:[60,600],off:[-5000,5000],mh:[80,300],mb:[150,600],mn:[3,60]};

/* ---- Chia bậc một tầng ---- */
const split=(N,f)=>Array.from({length:f},(_,i)=>Math.floor(N/f)+(i<N%f?1:0));
const count=(H,f,o)=>{const n=Math.max(f*2,Math.ceil(H/o.h-1e-6));return o.eq?Math.ceil(n/f)*f:n};
const need=(ns,o)=>o.kind?sum(ns.map(n=>(n-1)*o.b))+(ns.length-1)*o.d:(max(ns)-1)*o.b+o.d; // chiều dài lồng tối thiểu
const clear=(ns,H,o)=>{const h=H/sum(ns);return h*(ns[0]+ns[1])-h-o.t*Math.hypot(1,h/o.b)}; // thông thủy giữa vế dưới và vế ngay trên khi 1 tầng có 4 vế
function form(r,H,o){const at=f=>split(r.n||count(H,f,o),f),fit=ns=>!P||need(ns,o)<=P.L+.5;
 if(r.f)return at(r.f);
 if(o.kind){for(let f=1;f<9;f++){const a=at(f);if(max(a)<=o.mn)return a}return at(9)}
 const a=at(2);if(max(a)<=o.mn&&fit(a))return a;const c=at(4);return fit(c)&&max(c)<=o.mn&&clear(c,H,o)>=2000?c:a}
/* Vế cuối đi thẳng: vế 1, vế 2 dài như tầng dưới, qua chiếu nghỉ giữa rồi đi tiếp cùng chiều */
function through(r,H,o,typ){const N=r.n||Math.ceil(H/o.h-1e-6);let n=P?Math.floor((P.L-o.d)/o.b+1e-6)+1:typ;n=Math.max(2,Math.min(n,typ||n,o.mn,Math.floor((N-2)/2)));return[n,n,N-2*n]}

/* ---- Hình của một tầng: vế, chiếu nghỉ ---- */
function shape(s,L,o){const{ns,H}=s,h=H/sum(ns),W=o.kind?o.w:2*o.w+o.gap,m=o.w+o.gap/2,run=[],land=[];let z=0,x=0;
 ns.forEach((n,i)=>{const more=i<ns.length-1;
  if(o.kind){run.push({x,s:1,lane:0,n,z});z+=n*h;x+=(n-1)*o.b;if(more){land.push({z,p:[[x,0],[x+o.d,0],[x+o.d,W],[x,W]],dep:o.d});x+=o.d}return}
  const up=i%2==0;if(s.thru&&i==2)x=-o.d;else x=up?0:(n-1)*o.b;
  run.push({x,s:up&&!(s.thru&&i==2)?1:-1,lane:s.thru&&i==2?1:up?0:1,n,z});z+=n*h;if(!more)return;
  if(s.thru&&i==1)land.push({z,p:[[-o.d,o.w+o.gap],[0,o.w+o.gap],[0,W],[-o.d,W]],dep:o.d,near:1});
  else if(up){const a=(n-1)*o.b,c=(ns[i+1]-1)*o.b,e=o.full?Math.max(L,Math.max(a,c)+1):Math.max(a,c)+o.d;land.push({z,p:a==c?[[a,0],[e,0],[e,W],[a,W]]:[[a,0],[e,0],[e,W],[c,W],[c,m],[a,m]],dep:e-Math.max(a,c),end:e})}
  else land.push({z,p:[[-o.d,0],[0,0],[0,W],[-o.d,W]],dep:o.d,near:1})});
 for(const r of run)r.e=r.x+r.s*(r.n-1)*o.b;run[run.length-1].last=1; // vế cuối tựa vào dầm mép sàn
return{h,run,land,W}}
function notes(s,o,L){const v=[],a=(er,t)=>v.push({er,t}),n=max(s.ns),ln=need(s.thru?s.ns.slice(0,2):s.ns,o);
 if(Math.min(...s.ns)<2)a(1,'Không đủ bậc cho cách chia này');
 if(P&&ln>P.L+.5){const k=o.kind?sum(s.ns.map(x=>x-1)):n-1,q=Math.floor((P.L-(o.kind?s.ns.length-1:1)*o.d)/k/5)*5,c=split(s.r.n||count(s.H,4,o),4);a(1,`Lồng thang thiếu ${R(ln-P.L)} mm, `+(q>=o.mb?`mặt bậc ${q} thì vừa`:!o.kind&&s.ns.length==2&&need(c,o)<=P.L?'chia 4 vế thì vừa':'cần kéo dài lồng'))}
 if(P&&s.g.W>P.W+1)a(1,`Các vế rộng hơn lồng ${R(s.g.W-P.W)} mm`);
 if(s.g.h>o.mh+.05)a(0,`Bậc cao ${f1(s.g.h)}, quá ${o.mh}`);if(o.b<o.mb)a(0,`Mặt bậc hẹp hơn ${o.mb}`);if(n>o.mn)a(0,`Vế ${n} bậc, quá ${o.mn}`);if(Math.min(...s.ns)==2)a(0,'Có vế chỉ 2 bậc');
 if(!o.kind&&s.ns.length>2&&!s.thru&&clear(s.ns,s.H,o)<2000)a(0,`Thông thủy giữa các vế ${R(clear(s.ns,s.H,o))}, dưới 2000`);
 if(!o.kind&&Math.min(1e9,...s.g.land.map(l=>l.dep))<o.w-.5)a(0,'Chiếu nghỉ hẹp hơn vế');return v}
function opts(){const o={kind};let ok=true;for(const k of TXT){const v=num($(k).value),bad=!(v>=LIM[k][0]&&v<=LIM[k][1]);$(k).classList.toggle('er',bad);if(bad)ok=false;o[k]=v}for(const k of CHK)o[k]=$(k).checked;o.ok=ok;return o}

let O=null,Ls=0;
function calc(){const o=O=opts();$('gapO').hidden=$('fullO').hidden=$('fy').hidden=!!kind;$('eq').parentNode.hidden=false;
 $('bh').textContent=o.b&&o.h?`Mặt + 2 lần cao = ${R(o.b+2*o.h)} mm (dễ đi: 600 đến 650).\nSố bậc tự chia theo cao tầng, cao bậc thật không vượt số nhập.`:'';
 const lv=rows.filter(r=>r.c).sort((a,b)=>a.z-b.z);for(const r of rows)r.s=null;ST=[];
 if(o.ok){ST=lv.slice(0,-1).map((r,i)=>({r,to:lv[i+1],H:lv[i+1].z-r.z,top:i==lv.length-2}));
  for(const s of ST){s.thru=!kind&&s.r.f==5&&s.top;if(!s.thru)s.ns=form(s.r.f==5?Object.assign({},s.r,{f:0}):s.r,s.H,o)}
  const typ=max([0,...ST.filter(s=>s.ns).map(s=>max(s.ns))])||o.mn;for(const s of ST)if(s.thru)s.ns=through(s.r,s.H,o,typ);
  Ls=P?P.L:max([0,...ST.map(s=>need(s.thru?s.ns.slice(0,2):s.ns,o))]);for(const s of ST){s.g=shape(s,Ls,o);s.v=notes(s,o,Ls);s.r.s=s}}
 if(!ST.some(s=>s.r==cur))cur=ST.length?ST.reduce((a,b)=>b.H>a.H?b:a).r:null;
 table();draw();info()}
function info(){const o=O;if(!o)return;const bad=ST.filter(s=>s.v.some(x=>x.er)),wn=ST.filter(s=>s.v.length),hs=ST.map(s=>s.g.h);let t;
 if(!o.ok)t='Có ô nhập chưa đúng, xem ô viền đỏ.';else if(!ST.length)t='Tích ít nhất 2 Level để thang đi qua.';
 else{t=`${ST.length} tầng, ${sum(ST.map(s=>sum(s.ns)))} bậc, ${sum(ST.map(s=>s.ns.length))} vế. Cao bậc ${f1(Math.min(...hs))}${f1(max(hs))==f1(Math.min(...hs))?'':' đến '+f1(max(hs))} mm.`+(bad.length?` ${bad.length} tầng chưa dựng được, xem cột Ghi chú.`:wn.length?` ${wn.length} tầng có cảnh báo.`:' Đầu vế trùng cao độ sàn ở mọi tầng.')}
 $('tot').textContent=t;$('tot').className=!o.ok||bad.length?'er':wn.length?'wn':'';
 const W=ST.length?ST[0].g.W:0;$('pos').textContent=P?`Lồng thang ${R(P.L)} x ${R(P.W)} mm${Math.abs(P.a)>.05?`, xiên ${f1(P.a)} độ`:''}. Bề rộng vế ${f1(o.w)} mm.`:`1. Mép sàn, chỗ bậc đầu tiên\n2. Cuối lồng thang, theo hướng đi lên\n3. Cạnh bên kia lồng thang\n`+(ST.length?`Lồng thang cần ít nhất ${R(Ls)} x ${R(W)} mm.`:'');$('pick').textContent=P?'Bấm lại 3 điểm':'Bấm 3 điểm trên mặt bằng';
 $('go').disabled=busy||!o.ok||!ST.length||bad.length>0||!P;$('go').title=P?'':'Cần bấm vị trí đặt trước';$('selb').disabled=busy||!last;$('pick').disabled=busy}

/* ---- Bảng tầng ---- */
let vis=[],mark=[];const FN=ns=>ns.length==1?`1 vế: ${ns[0]}`:`${ns.length} vế: ${ns.join(' + ')}`;
const g=HD.grid({scroll:$('sc'),body:$('tb'),head:$('ha'),cols:8,can:()=>true,empty:()=>'Dự án chưa có Level.',cls:r=>r.c?'':'off',
 row:r=>{const s=r.s,top=r.c&&!s,n=s&&s.v;return`<td>${E(r.n0)} (${lev(r.z)})</td>`+(s?`<td class="n">${R(s.H)}</td><td class="n">${sum(s.ns)}</td><td class="n">${f1(s.g.h)}</td><td class="${s.ns.length<4?'nw':''}">${FN(s.ns)}</td><td class="n">${s.g.land.length?R(Math.min(...s.g.land.map(l=>l.dep))):''}</td><td class="${n.some(x=>x.er)?'er':n.length?'warn':''}">${E(n.map(x=>x.t).join('. '))||'Đạt'}</td>`:`<td></td><td></td><td></td><td></td><td></td><td>${top?'Trên cùng':'Không dừng'}</td>`)},
 change:()=>{const t=vis.map(r=>+!!r.c).join('');mark=vis.filter((r,i)=>$('tb').children[i]&&$('tb').children[i].classList.contains('sel'));if(t!=sig){sig=t;ticks();setTimeout(calc);return}
  const m=mark.find(r=>r.s);if(m&&m!=cur){cur=m;draw()}bar()}});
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
function draw(){$('wp').hidden=view>1;$('ws').hidden=view!=0&&view!=2;$('v3').hidden=view!=3;$('mid').className='mid m'+view;$('tlb').hidden=$('sc').hidden=!!view;if(view==3)return solid();if(view<2)plan();if(view!=1)section()}
const y0=(r,o)=>r.lane?o.w+o.gap:0;

/* Mặt bằng tầng đang chọn. Góc xiên thật chỉ ghi bằng chữ */
function plan(){const sv=$('pl'),w=sv.clientWidth,h=sv.clientHeight,s=cur&&cur.s;if(!w||!h)return;if(!s){sv.innerHTML=txt(w/2,h/2,'Chưa có tầng để vẽ');return}
 const o=O,G=s.g,xs=[...G.run.flatMap(r=>[r.x,r.e]),...G.land.flatMap(l=>l.p.map(q=>q[0]))],LL=Math.max(P?P.L:0,...xs),WW=Math.max(P?P.W:0,G.W),mn=Math.min(0,...xs),lo=mn-Math.min(1500,LL*.22),wl=200;
 const sc=Math.min((w-128)/(LL-lo+wl),(h-128)/(WW+2*wl)),ox=(w-48-(LL-lo+wl)*sc)/2-lo*sc,oy=58+(h-128-(WW+2*wl)*sc)/2+wl*sc;
 const fX=x=>ox+(fx?LL+lo-x:x)*sc,fY=y=>oy+(fy&&!o.kind?y:WW-y)*sc,p=(x,y)=>[fX(x),fY(y)],ln=(l,c)=>`<path class="${c}" d="${path(l.map(q=>p(...q)))}"/>`;
 let q=hatch('hp','xp');
 /* tường ba phía, sàn tầng */
 q+=rc(p,[lo,-wl],[LL+wl,0],'ex')+rc(p,[lo,WW],[LL+wl,WW+wl],'ex')+rc(p,[LL,0],[LL+wl,WW],'ex')+rc(p,[lo,0],[s.thru?0:mn,WW],'fl');
 for(const l of G.land)q+=`<path class="${l.near?'nr':'ld'}" d="${path(l.p.map(v=>p(...v)),1)}"/>`;
 const seen={};for(const r of G.run){const k=r.lane+'|'+r.x+'|'+r.n;if(seen[k])continue;seen[k]=1;const y=y0(r,o),b=y+o.w;q+=rc(p,[r.x,y],[r.e,b],'st');for(let i=1;i<r.n-1;i++)q+=ln([[r.x+r.s*i*o.b,y],[r.x+r.s*i*o.b,b]],'tr')}
 const rs=+$('rs').value;if(rs)for(const r of G.run){const y=y0(r,o),a=y+(r.lane?0:o.w-60),c=y+(r.lane?o.w-60:0);q+=rc(p,[r.x,a],[r.e,a+40],'rl');if(rs==2)q+=rc(p,[r.x,c],[r.e,c+40],'rl')}
 /* đường đi lên */
 const tr=[];G.run.forEach((r,i)=>{const y=y0(r,o)+o.w/2,l=G.land[i],n=G.run[i+1];tr.push([r.x,y],[r.e,y]);if(l&&!o.kind&&n.s!=r.s){const x=l.near?-o.d/2:(l.end+Math.max(r.e,n.x))/2;tr.push([x,y],[x,y0(n,o)+o.w/2])}});
 const f0=p(...tr[0]),en=p(...tr[tr.length-1]),be=p(...tr[tr.length-2]),d=en[0]>be[0]?-1:1;q+=ln(tr,'way')+`<circle class="dot" cx="${N(f0[0])}" cy="${N(f0[1])}" r="4"/><path class="arr" d="M${N(en[0])} ${N(en[1])}l${11*d} -5v10z"/>`;
 /* nét cắt trên vế đầu */
 const r0=G.run[0],xm=(r0.n-1)*o.b*.5,z=o.b*.45,yc=o.w/2,bk=[[xm-z,-70],[xm-z*.25,yc-o.w*.12],[xm+z*.9,yc-o.w*.04],[xm-z*.9,yc+o.w*.04],[xm+z*.25,yc+o.w*.12],[xm+z,o.w+70]];q+=ln(bk,'bk0')+ln(bk,'bk');
 let c0=0;const dn={};if(o.b*sc>13)G.run.forEach(r=>{const k=r.lane+'|'+r.x,y=y0(r,o)+o.w*(r.lane?.8:.2);if(!dn[k]){dn[k]=1;const a=p(r.x+r.s*o.b/2,y),b=p(r.e-r.s*o.b/2,y);q+=txt(a[0],a[1]+4,String(c0+1),{s:11,c:'no'})+(r.n>2?txt(b[0],b[1]+4,String(c0+r.n-1),{s:11,c:'no'}):'')}c0+=r.n});
 /* kích thước: dưới là dọc lồng, phải là ngang lồng */
 const by=oy+(WW+wl)*sc+22,rx=fX(fx?lo:LL+wl)+20,ds=[[0,r0.e,`${r0.n-1} x ${f1(o.b)} = ${f1((r0.n-1)*o.b)}`]],l0=G.land.find(l=>!l.near);
 if(o.kind)G.land.forEach((l,i)=>{const n=G.run[i+1];ds.push([l.p[0][0],l.p[1][0],f1(o.d)],[n.x,n.e,`${n.n-1} x ${f1(o.b)} = ${f1((n.n-1)*o.b)}`])});else if(l0)ds.push([r0.e,l0.end,f1(l0.end-r0.e)]);
 if(s.thru){const r=G.run[2];ds.push([-o.d,0,f1(o.d)],[r.e,r.x,`${r.n-1} x ${f1(o.b)} = ${f1((r.n-1)*o.b)}`])}
 for(const[a,b,t]of ds)q+=dimH(fX(a),fX(b),by,t);const tot=ds.flatMap(v=>[v[0],v[1]]);if(ds.length>1)q+=dimH(fX(Math.min(...tot)),fX(max(tot)),by+24,f1(max(tot)-Math.min(...tot)));
 q+=dimV(fY(0),fY(o.w),rx,f1(o.w),1);if(!o.kind){q+=dimV(fY(o.w+o.gap),fY(G.W),rx,f1(o.w),1);if(o.gap)q+=dimV(fY(o.w),fY(o.w+o.gap),rx,f1(o.gap),1);q+=dimV(fY(0),fY(G.W),rx+(o.gap?46:26),f1(G.W))}
 const fm=p((lo+(s.thru?0:mn))/2,s.thru?o.w/2:WW/2);q+=txt(fm[0],fm[1]+4,'SÀN',{b:1,s:12,c:'sn'});
 sv.innerHTML=q+txt(16,24,`Mặt bằng ${cur.n0}`,{a:'start',s:14,b:1})+txt(16,42,`Lên ${s.to.n0}: ${sum(s.ns)} bậc, cao ${f1(G.h)} mm`+(P&&Math.abs(P.a)>.05?`. Trong Revit đặt xiên ${f1(P.a)} độ`:''),{a:'start',c:'dt'})}

/* Biên dạng một vế: mặt trên là bậc, mặt dưới là bản thang dày đều t */
function prof(r,h,o){const n=r.n,tv=o.t*Math.hypot(1,h/o.b),k=h/o.b,p=[[0,0]];for(let i=0;i<n;i++){p.push([i*o.b,(i+1)*h]);if(i<n-1)p.push([(i+1)*o.b,(i+1)*h])}
 const top=n*h,xe=(n-1)*o.b,xt=Math.max(xe,(top-o.tl+tv)/k),xb=Math.max(0,(tv-o.tl)/k);if(r.last)p.push([xe,xe*k-tv]);else{if(xt>xe)p.push([xt,top]);p.push([xt,top-o.tl])}p.push([xb,-o.tl]);if(xb>0)p.push([0,-o.tl]);return p.map(q=>[r.x+r.s*q[0],r.z+q[1]])}
/* Mặt cắt dọc lồng thang qua mọi tầng */
let band=[],zm={k:1,x:0,y:0};
function section(){const sv=$('se'),w=sv.clientWidth,h=sv.clientHeight;if(!w||!h)return;if(!ST.length){sv.innerHTML=txt(w/2,h/2,'Tích ít nhất 2 Level để thang đi qua');return}
 const o=O,z0=ST[0].r.z,z1=ST[ST.length-1].to.z,X=ST.flatMap(s=>[...s.g.run.flatMap(r=>[r.x,r.e]),...s.g.land.flatMap(l=>l.p.map(q=>q[0]))]),L=Math.max(P?P.L:0,...X),mn=Math.min(0,...X),fl=1500,wl=200,bh=400,xl=mn-fl,xr=L+wl+(o.kind?900:0),one=view==2&&cur.s,up=1250,dn=650,za=one?cur.z:z0,zb=one?cur.s.to.z:z1,pad=[76,106,view==2?56:44,78];
 const s1=Math.min((w-pad[0]-pad[1])/(xr-xl),(h-pad[2]-pad[3])/(zb-za+up+dn)),sc=s1*zm.k,ox=(pad[0]+((w-pad[0]-pad[1])-(xr-xl)*s1)/2)*zm.k+zm.x,oy=(pad[2]+((h-pad[2]-pad[3])-(zb-za+up+dn)*s1)/2+(zb-z0+up)*s1)*zm.k+zm.y;
 const fX=x=>ox+(fx?xr-x:x-xl)*sc,fZ=z=>oy-(z-z0)*sc,p=(x,z)=>[fX(x),fZ(z)],lvz=[...ST.map(s=>s.r),ST[ST.length-1].to],rs=+$('rs').value,cut=o.kind?0:1;let bk='',md='',fr='',ct='',lb='',q=hatch('hs','xs');band=[];
 for(const s of ST){const a=fZ(s.to.z),b=fZ(s.r.z);band.push([a,b,s.r]);if(s.r==cur&&!one)q+=`<rect class="hi" x="0" y="${N(a)}" width="${w}" height="${N(b-a)}"/>`}
 /* tường lồng thang phía sau và tường bị cắt ở cuối lồng */
 q+=rc(p,[mn-(o.kind?0:0),z0],[L,z1+up-300],'wb');if(!o.kind)ct+=rc(p,[L,z0-o.tl],[L+wl,z1+up-300],'ex');
 const rail=r=>{let t='',a='';for(let i=0;i<r.n;i++){const x=r.x+r.s*Math.min(i+.5,r.n-1)*o.b,z=r.zz+(i+1)*r.h;t+=`M${N(fX(x))} ${N(fZ(z))}V${N(fZ(z+900-(i<r.n-1?0:r.h/2)))}`}const A=r.x+r.s*.5*o.b,za=r.zz+r.h,k=r.h/o.b,zb=za+(r.n-1.5)*r.h,hh=e=>path([p(A,za+e),p(r.e,zb+e)]);return`<path class="bl" d="${t}"/><path class="hr" d="${hh(900)}"/><path class="bl" d="${hh(450)}"/>`};
 for(const s of ST){for(const r0 of s.g.run){const r=Object.assign({},r0,{zz:s.r.z+r0.z,h:s.g.h}),d=path(prof(r0,s.g.h,o).map(v=>p(v[0],v[1]+s.r.z)),1),c=r.lane==cut,g=`<path class="${c?'cut':'bh'}" d="${d}"/>`+(rs?`<g class="${c?'':'far'}">${rail(r)}</g>`:'');if(c)fr+=g;else bk+=g;
   if(o.b*(r.n-1)*sc>74&&s.g.h*sc>3){const m=p((r.x+r.e)/2,r.zz+r.n*r.h/2);lb+=txt(m[0]+(fx?-1:1)*r.s*(o.t*sc*.6+30),m[1]+o.t*sc*.7+22,r.n+' bậc',{s:11.5,c:'tg'})}}
  for(const l of s.g.land){const x=l.p.map(v=>v[0]),a=Math.min(...x),b=max(x);md+=rc(p,[a,s.r.z+l.z],[b,s.r.z+l.z-o.tl],'cut')}}
 /* sàn và dầm từng tầng; tầng dưới cùng sàn chạy hết lồng */
 lvz.forEach((l,i)=>{const u=ST.find(s=>s.to==l),e=u?u.g.run[u.g.run.length-1].e:0,sl=(a,b,c)=>ct+=`<path class="ex" d="${path([[a,l.z],[b,l.z],...(c>0?[[b,l.z-bh],[b-200,l.z-bh],[b-200,l.z-o.tl]]:[[b,l.z-o.tl]]),...(c<0?[[a+200,l.z-o.tl],[a+200,l.z-bh],[a,l.z-bh]]:[[a,l.z-o.tl]])].map(v=>p(...v)),1)}"/>`;
  if(!i)sl(xl,o.kind?xr:L+wl,0);else if(o.kind){sl(xl,0,1);sl(e,Math.max(e+900,xr),-1)}else sl(xl,Math.min(0,e),1)});
 /* cao độ */
 const gp=Math.min(...ST.map(s=>s.H))*sc,rx=w-pad[1]+8;let ly=1e9;for(const l of lvz){const y=fZ(l.z);q+=`<path class="lv" d="M${pad[0]-8} ${N(y)}H${rx}"/>`;if(ly-y<15)continue;ly=y;lb+=`<path class="tri" d="M${rx-6} ${N(y)}l-5 -8h10z"/>`+txt(rx+4,gp<34?y+4:y-4,l.n0.length>15?l.n0.slice(0,14)+'…':l.n0,{a:'start',b:1})+(gp<34?'':txt(rx+4,y+12,lev(l.z),{a:'start',s:11,c:'dt'}))}
 /* kích thước đứng: ngoài là cao tầng, trong là cao từng vế */
 for(const s of ST){lb+=dimV(fZ(s.r.z),fZ(s.to.z),28,String(R(s.H)));const zs=[s.r.z,...s.g.run.map(r=>s.r.z+r.z+r.n*s.g.h)];if(s.ns.length>1&&gp>70)for(let i=1;i<zs.length;i++)lb+=dimV(fZ(zs[i-1]),fZ(zs[i]),56,f1(zs[i]-zs[i-1]))}
 /* kích thước ngang của tầng đang chọn, đặt dưới cùng */
 const s=cur.s,dy=h-46,r0=s.g.run[0],hs=[[r0.x,r0.e,`${r0.n-1} x ${f1(o.b)}`]];if(o.kind)s.g.land.forEach((l,i)=>{const n=s.g.run[i+1];hs.push([l.p[0][0],l.p[1][0],f1(o.d)],[n.x,n.e,`${n.n-1} x ${f1(o.b)}`])});else{const l=s.g.land.find(l=>!l.near);if(l)hs.push([r0.e,l.end,f1(l.end-r0.e)])}if(s.thru){const r=s.g.run[2];hs.push([-o.d,0,f1(o.d)],[r.e,r.x,`${r.n-1} x ${f1(o.b)}`])}
 let bt='';if(hs.every(([a,b,t])=>Math.abs(b-a)*sc>t.length*6.3+4))for(const[a,b,t]of hs)bt+=dimH(fX(a),fX(b),dy,t);
 sv.innerHTML=q+bk+md+fr+ct+`<rect class="pp" x="${rx-1}" width="${w}" height="${h}"/><rect class="pp" width="${pad[0]-12}" height="${h}"/>`+lb+`<rect class="pp" y="${h-68}" width="${w+3}" height="72"/><rect class="pp" x="-3" y="-3" width="${w+6}" height="${one?51:37}"/>`+bt
  +band.map(([a,b],i)=>`<rect class="bd" data-i="${i}" x="0" y="${N(a)}" width="${w}" height="${N(b-a)}"/>`).join('')+txt(16,24,one?`Mặt cắt ${cur.n0} lên ${cur.s.to.n0}`:'Mặt cắt dọc lồng thang',{a:'start',s:14,b:1})+(one?txt(16,42,'Bấm vào tầng trên hoặc dưới để chuyển. Lăn chuột để phóng, kéo để dời.',{a:'start',c:'dt'}):'')
  +(w<430?'':`<rect class="cut" x="16" y="${h-20}" width="16" height="11"/>`+txt(38,h-10,o.kind?'Thang':'Vế bị cắt',{a:'start',s:11.5,c:'dt'})+(o.kind?'':`<rect class="bh" x="104" y="${h-20}" width="16" height="11"/>`+txt(126,h-10,'Vế phía sau',{a:'start',s:11.5,c:'dt'}))+`<rect class="ex" x="206" y="${h-20}" width="16" height="11"/>`+txt(228,h-10,'Sàn, dầm, tường có sẵn (minh họa)',{a:'start',s:11.5,c:'dt'}))}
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
 const m=(x,y,z)=>[(fx?-x:x)/1e3,(fy?-y:y)/1e3,z/1e3],xz=(q,y)=>m(q[0],y,q[1]),xy=(q,z)=>m(q[0],q[1],z),C1=[205,211,221],C2=[176,186,200],C3=[214,196,150];
 for(const s of ST){for(const r of s.g.run){const y=r.lane?o.w+o.gap:0;ex(prof(r,s.g.h,o).map(q=>[q[0],q[1]+s.r.z]),xz,y,y+o.w,C1);
   if($('rs').value!='0')for(const yy of $('rs').value=='2'?[y+60,y+o.w-60]:[r.lane?y+60:y+o.w-60])for(let i=0;i<r.n;i++){const x=r.x+r.s*i*o.b,z=s.r.z+r.z+(i+1)*s.g.h;sg.push(...m(x,yy,z),...m(x,yy,z+900));if(i<r.n-1)for(const u of[900,870,450])sg.push(...m(x,yy,z+u),...m(x+r.s*o.b,yy,z+s.g.h+u))}}
  for(const l of s.g.land)ex(l.p,xy,s.r.z+l.z,s.r.z+l.z-o.tl,C2)}
 const W=ST.length?ST[0].g.W:0;for(const l of ST.length?[...ST.map(s=>s.r),ST[ST.length-1].to]:[]){const up=ST.find(s=>s.to==l),e=up?up.g.run[up.g.run.length-1].e:0,bx=(a,b)=>ex([[a,-300],[b,-300],[b,W+300],[a,W+300]],xy,l.z,l.z-o.tl,C3);const bm=(a,b)=>ex([[a,0],[b,0],[b,W],[a,W]],xy,l.z-o.tl,l.z-400,C3);if(!up)bx(-1500,o.kind?Ls:Ls+200);else if(o.kind){bx(-1500,0);bx(e,e+1300);bm(-200,0);bm(e,e+200)}else{const q=Math.min(0,e);bx(q-1500,q);bm(q-200,q)}}
 V3.set(Float32Array.from(t),Float32Array.from(sg),k)}

/* ---- Ô nhập, nút ---- */
const seg=(id,f)=>$(id).addEventListener('click',e=>{const b=e.target.closest('button');if(b&&!busy){f(+b.dataset.v);segs();save();calc()}}),segs=()=>{for(const[i,v]of[['kind',kind],['dim',view]])for(const b of $(i).children){const on=+b.dataset.v==v;b.classList.toggle('on',on);b.setAttribute('aria-pressed',on)}};
seg('kind',v=>{kind=v;zm={k:1,x:0,y:0};for(const r of rows)r.f=0;if(P)fitW()});seg('dim',v=>view=v);
const fitW=()=>{const g=num($('gap').value)||0,v=kind?P.W:(P.W-g)/2;if(v>=300)$('w').value=String(R(v*10)/10)};
const keep=(k,v)=>{k="st_"+k;if(HD.mem(k,null)!=String(v))HD.remember(k,v)}; // st_: khung đã dùng w, h để nhớ kích thước cửa sổ
function save(){for(const k of[...TXT,...SEL])keep(k,$(k).value);for(const k of CHK)keep(k,+$(k).checked);keep('kind',kind);keep('fx',fx);keep('fy',fy);keep('view',view);keep('more',+$('more').open)}
const ticks=()=>keep('lv',D.doc+'|'+rows.filter(r=>r.c).map(r=>r.id).join('|')); // Level đã tích, nhớ theo dự án
const lock=v=>{busy=v;document.body.classList.toggle('busy',v);g.lock(v);bar();info();for(const b of['fx','fy'])$(b).disabled=v};
/* Loại có sẵn trong dự án thì bề dày lấy theo loại */
const thick=()=>{const t=D.types[$('type').selectedIndex],own=!t||t.own;for(const k of['t','tl']){$(k).disabled=!own;if(!own&&t[k]>=60)$(k).value=String(R(t[k]*10)/10)}}
for(const k of TXT)$(k).oninput=()=>{if(k=='gap'&&P&&!kind)fitW();calc()},$(k).onchange=save;for(const k of[...CHK,...SEL])$(k).onchange=()=>{if(k=='type')thick();save();calc()};$('more').ontoggle=save;
$('fy').onclick=()=>{fy=+!fy;save();draw()};$('fx').onclick=()=>{fx=+!fx;save();draw()};
$('pick').onclick=()=>{if(busy)return;lock(true);say('Bấm 3 điểm trên mặt bằng, ESC để thôi.');HD.send('pick')};$('selb').onclick=()=>{if(busy)return;lock(true);HD.send('sel')};
const build=redo=>{lock(true);say('Đang dựng '+ST.length+' tầng...');HD.send('build',{o:{kind,fx,fy,b:O.b,w:O.w,gap:O.gap,t:O.t,tl:O.tl,off:O.off,mh:O.mh,mb:O.mb,hole:+O.hole,arrow:+O.arrow,rs:+$('rs').value,own:+!!(D.types[$('type').selectedIndex]||{}).own,type:$('type').value,rail:$('rail').value,redo:+redo},s:ST.map(s=>({a:s.r.id,b:s.to.id,n:s.r.n0,run:s.g.run.map(r=>({x:r.x,e:r.e,s:r.s,lane:r.lane,n:r.n,z:r.z})),land:s.g.land.map(l=>({z:l.z,p:l.p}))}))})};
$('go').onclick=()=>{if(busy||$('go').disabled)return;if(last&&!newpos)HD.ask('Dựng lại cầu thang','Thang vừa dựng ở vị trí này sẽ được thay bằng bản mới.','Thay và dựng',()=>build(true));else build(false)};
{const ro=new ResizeObserver(()=>{if(O)draw()});for(const k of['wp','ws','v3'])ro.observe($(k))}
HD.on('data',m=>{const same=D.doc===m.doc&&rows.length,old=rows;D=m;const M=(k,d)=>HD.mem("st_"+k,d),DF={b:300,h:165,d:1300,w:1250,gap:200,t:150,tl:150,off:0,mh:180,mb:250,mn:18,full:1,eq:1,hole:0,arrow:1,rs:1},was=[$('type').value,$('rail').value];
 $('type').innerHTML=m.types.map(x=>`<option>${E(x.n)}</option>`).join('');$('rail').innerHTML=m.rails.map(x=>`<option>${E(x)}</option>`).join('');
 if(!same){P=null;last=false;for(const k of TXT)$(k).value=M(k,DF[k]);for(const k of CHK)$(k).checked=M(k,DF[k])=='1';$('rs').value=M('rs',DF.rs);kind=+M('kind',0);fx=+M('fx',0);fy=+M('fy',0);view=+M('view',0);$('more').open=M('more',0)=='1'}
 ['type','rail'].forEach((k,i)=>{const v=same?was[i]:M(k,'');if([...$(k).options].some(p=>p.value==v))$(k).value=v});thick();
 const tk=M('lv','').split('|'),mine=tk.length>2&&tk[0]==m.doc&&tk.slice(1).filter(x=>m.levels.some(l=>l.id==x)).length>1;
 rows=m.levels.map(l=>{const q=same&&old.find(x=>x.id==l.id);return{id:l.id,n0:l.n,z:l.z,c:q?q.c:mine?tk.includes(l.id):!!l.c,n:q?q.n:0,f:q?q.f:0}});if(cur)cur=rows.find(r=>r.id==cur.id)||null;
 zm={k:1,x:0,y:0};segs();lock(false);calc();if(m.m)say(m.m,m.er)});
HD.on('pos',m=>{P={L:m.L,W:m.W,a:m.a};newpos=true;fitW();save();lock(false);say(m.m);calc()});
HD.on('msg',m=>{lock(false);say(m.m,m.er)});HD.on('built',m=>{if(m.ok){last=true;newpos=false}lock(false);say(m.m,m.er)});
