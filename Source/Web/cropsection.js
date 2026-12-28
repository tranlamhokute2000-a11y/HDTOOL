/* Thẻ Mặt cắt của Căn Chỉnh Khung Nhìn. Mẫu: PreviewStudio/HDTool_MatCat.html. Mọi số đo là mm thật, gốc ở góc dưới trái khung Crop.
   Trang -> C#: mc {id}; sec {m: go | upd | org, v, ids, o, far, ext}. C# -> trang: mc. Phép tính make / label giống hệt SectionMarkCalc.cs. */
const MC=(()=>{
const M={D:10,e:{l:1500,r:1500,t:1500,b:1500},eq:1,len:'sec',all:0,z:'to',c:'#4F46E5',lab:1,txt:'ten',wide:0},CO=[['#4F46E5','Chàm'],['#0E7490','Xanh'],['#C2410C','Cam'],['#64748B','Xám']];
let d=null,vid='',cur=0,far={},ext={},wait=false,keo=null,nen='',K=.03,gid=0;const TICH={};
const F=(v,n=1)=>+v.toFixed(n),so=v=>String(F(v)).replace('.',','),q=s=>document.querySelector(s),esc=HD.esc;

/* ---- Phép tính, bản JS của SectionMarkCalc ---- */
const cross=(w,h,px,py,ux,uy,t0,t1)=>{const p=[-ux,ux,-uy,uy],k=[px,w-px,py,h-py];let s0=' ',s1=' ';for(let i=0;i<4;i++){if(Math.abs(p[i])<1e-9){if(k[i]<0)return null;continue}const r=k[i]/p[i];if(p[i]<0){if(r>t0){t0=r;s0='lrbt'[i]}}else if(r<t1){t1=r;s1='lrbt'[i]}}return t1-t0<1e-6?null:[t0,t1,s0,s1]};
const seg=(w,h,px,py,ux,uy,a,b)=>{const t=cross(w,h,px,py,ux,uy,a,b);return t&&[px+ux*t[0],py+uy*t[0],px+ux*t[1],py+uy*t[1]]};
const same=(a,b)=>Math.abs(a[0]-b[0])+Math.abs(a[1]-b[1])<1;
const half=(z,k,m,s)=>{const o=[],add=p=>{if(!o.length||!same(o[o.length-1],p))o.push(p)};z.forEach((a,i)=>{const b=z[(i+1)%z.length],x=s*(a[k]-m),y=s*(b[k]-m);if(x>=0)add(a);if(x>0&&y<0||x<0&&y>0){const t=x/(x-y);add([a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t])}});if(o.length>1&&same(o[0],o[o.length-1]))o.pop();return o};
const make=(w,h,s,f,e,r,wide,x)=>{const{px,py,ux,uy,vx,vy}=s,o={},c=cross(w,h,px,py,ux,uy,-1e9,1e9);if(!c)return{err:'Nằm ngoài khung Crop'};
 let ta,tb;const out=k=>e[k]/Math.max(Math.abs(k=='l'||k=='r'?ux:uy),1/3),P=t=>[px+ux*t,py+uy*t];if(x){const b0=Math.max(c[0],Math.min(s.a0,s.a1)),b1=Math.min(c[1],Math.max(s.a0,s.a1));if(b1-b0<1e-6)return{err:'Vùng nhìn nằm ngoài khung Crop'};ta=b0-x[0];tb=b1+x[1]}else{ta=c[0]-out(c[2]);tb=c[1]+out(c[3])}
 if(tb-ta<(x?r:2*r))return{err:'Đầu cắt lùi quá sâu, hai ký hiệu chạm nhau'};
 o.A=P(ta);o.B=P(tb);o.CA=P(ta-r);o.CB=P(tb+r);o.sa=Math.max(0,c[0]-ta);o.sb=Math.max(0,tb-c[1]);o.z0=wide?ta:Math.min(s.a0,s.a1);o.z1=wide?tb:Math.max(s.a0,s.a1);if(f<=0)return o;
 const fx=px+vx*f,fy=py+vy*f;o.far=seg(w,h,fx,fy,ux,uy,o.z0,o.z1);o.s0=seg(w,h,px+ux*o.z0,py+uy*o.z0,vx,vy,0,f);o.s1=seg(w,h,px+ux*o.z1,py+uy*o.z1,vx,vy,0,f);
 let z=[P(o.z0),P(o.z1),[fx+ux*o.z1,fy+uy*o.z1],[fx+ux*o.z0,fy+uy*o.z0]];z=half(half(half(half(z,0,0,1),0,w,-1),1,0,1),1,h,-1);if(z.length>2)o.zone=z;return o};
const label=(w,h,s,o,f,tw,th,g)=>{const{px,py,ux,uy,vx,vy}=s,ng=Math.abs(ux)>=Math.abs(uy),c=cross(w,h,px,py,ux,uy,o.z0,o.z1)||[o.z0,o.z1],last=ng?ux>0:uy<0,i=last?-1:1;let t=last?c[1]:c[0],k;
 if(ng){t+=i*(tw/2+g);k=f>th+2*g?f-th/2-g:f+th/2+g}else{t+=i*(th/2+g);k=f>tw+2*g?f/2:f+tw/2+g}return[Math.max(tw/2+g,Math.min(w-tw/2-g,px+ux*t+vx*k)),Math.max(th/2+g,Math.min(h-th/2-g,py+uy*t+vy*k))]};

/* ---- Hình ---- */
const S=()=>d&&d.s?d.s:[],fa=s=>s.id in far?far[s.id]:s.f,ke=s=>ext[s.id]||s.my&&s.my.x||[0,0],keD=s=>M.len=='sec'?ke(s):null,ng=s=>Math.abs(s.ux)>=Math.abs(s.uy),dau=s=>ng(s)?s.ux>0?0:1:s.uy>0?1:0/* đầu nào của s nằm bên trái, hoặc bên trên */,ok=s=>!s.no,X=x=>x*K,Y=y=>(d.h-y)*K,pt=l=>'M'+l.map(p=>F(X(p[0]))+' '+F(Y(p[1]))).join('L'),ln=(l,c,m)=>l?`<path class="${c}" ${m||''} d="${pt([[l[0],l[1]],[l[2],l[3]]])}"/>`:'';
const T=(x,y,s,t,w=700,m='')=>`<text x="${F(x)}" y="${F(y)}" font-size="${F(s)}" font-weight="${w}" text-anchor="middle" dominant-baseline="central" ${m}>${esc(t)}</text>`;
/* Chữ trong vòng, bản JS của SectionMarkCalc.Lines / Fit. Số đo là phần của đường kính vòng */
const cv=document.createElement('canvas').getContext('2d'),rong=(t,s)=>{cv.font='100px "'+(s.fn||'Arial')+'"';return cv.measureText(t).width/100/.716*(s.fb?1.1:1)};
const fit=(t,s,cap,y)=>{const R=t=>{const e=Math.min(.475,Math.abs(y)+cap/2),w=rong(t,s)*cap;return w<=0?1:2*Math.sqrt(.25-e*e)*.92/w};let u=t,k=R(t);while(k<.6&&cap>.13){cap=Math.max(.13,cap*.92);k=R(t)}for(let n=t.length-1;k<.4&&n>0;n--){u=t.slice(0,n).trimEnd()+'…';k=R(u)}return{t:u,cap,y,k:Math.max(.4,Math.min(1,Math.floor(k/.05+1e-6)*.05))}};
const chu=(s,x)=>x=='so'?[fit(s.dn||'-',s,.275,.235),fit(s.sh||'-',s,.2,-.215)]:[x=='mot'?fit(s.n.trim(),s,.32,0):fit(s.n.trim(),s,.275,-.235)];
/* Vòng tròn, tam giác đen theo chiều nhìn (vx, vy tính theo màn hình). c = tâm, r = bán kính, đơn vị px */
const ky=(c,vx,vy,r,s,tx)=>{const[x,y]=c,a=r*1.4336,p=(i,j)=>F(x-vy*i+vx*j)+' '+F(y+vx*i+vy*j);return`<path class="fil" d="M${p(-a,0)}L${p(0,a)}L${p(a,0)}Z"/><circle class="pap" cx="${F(x)}" cy="${F(y)}" r="${F(r)}"/>`+(tx=='mot'?'':`<path class="ink" d="M${F(x-r)} ${F(y)}H${F(x+r)}"/>`)
 +chu(s,tx).map(l=>`<text class="ch" x="${F(x)}" y="${F(y-l.y*2*r+l.cap*r,2)}" font-size="${F(l.cap*2*r/.716,2)}" text-anchor="middle" textLength="${F(rong(l.t,s)*l.cap*2*r*l.k,2)}" lengthAdjust="spacingAndGlyphs" style="font-family:'${esc(s.fn||'Arial')}',Arial${s.fb?';font-weight:700':''}${s.fi?';font-style:italic':''}${s.fc?';fill:'+s.fc:''}">${esc(l.t)}</text>`).join('')};
function ve1(s,o,st,mo){let h='';const f=fa(s),r=st.D/2*d.scale,c=st.c;
 if(o.zone){if(st.z=='to'||st.z=='gach'){const id='mg'+gid++,g=st.z=='to'?3.2:9;h+=`<defs><pattern id="${id}" width="${g}" height="${g}" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><path d="M0 0V${g}" stroke="${c}" stroke-width="${st.z=='to'?1:1.2}" opacity="${st.z=='to'?.32:.6}"/></pattern></defs><path d="${pt(o.zone)}Z" fill="url(#${id})"/>`}
  h+=ln(o.s0,'',`stroke="${c}" stroke-width="1.1" stroke-dasharray="4 3"`)+ln(o.s1,'',`stroke="${c}" stroke-width="1.1" stroke-dasharray="4 3"`)+ln(o.far,'',`stroke="${c}" stroke-width="2.2" stroke-dasharray="9 4"`)}
 h+=ln([...o.A,...o.B],'ink cat')+ky([X(o.CA[0]),Y(o.CA[1])],s.vx,-s.vy,r*K,s,st.txt)+ky([X(o.CB[0]),Y(o.CB[1])],s.vx,-s.vy,r*K,s,st.txt);
 if(st.lab&&o.zone){const t='Nhìn sâu '+so(f),w=t.length*6.3+10,p=label(d.w,d.h,s,o,f,w/K,17/K,5/K);h+=`<g class="nh"><rect x="${F(X(p[0])-w/2)}" y="${F(Y(p[1])-8.5)}" width="${F(w)}" height="17"/>${T(X(p[0]),Y(p[1]),11.5,t,600,`style="fill:${c}"`)}</g>`}
 return`<g data-s="${s.i}"${mo?' class="old"':''}>${h}</g>`}
const goc=()=>{const g=(d.g||[]).map(g=>{const a=[g.l[0],g.l[1]],dx=g.l[2]-a[0],dy=g.l[3]-a[1],n=Math.hypot(dx,dy);const c=n&&cross(d.w,d.h,a[0],a[1],dx/n,dy/n,-1e9,1e9);if(!c)return'';const o=14/K,p=t=>[a[0]+dx/n*t,a[1]+dy/n*t],b=p(Math.abs(dy)>Math.abs(dx)==dy>0?c[1]+2*o:c[0]-2*o);return ln([...p(c[0]-o),...p(c[1]+o)],'ax')+`<circle class="bub" cx="${F(X(b[0]))}" cy="${F(Y(b[1]))}" r="11"/>`+T(X(b[0]),Y(b[1]),g.n.length>3?7:9.5,g.n,600)}).join('');
 return`<g clip-path="url(#mcc)">${(d.o||[]).map(o=>`<path class="o-${o.k}" d="${pt([0,2,4,6].map(i=>[o.q[i],o.q[i+1]]))}Z"/>`).join('')}</g>${g}<rect class="cr" width="${F(d.w*K)}" height="${F(d.h*K)}"/>`};
const sty=s=>s.my&&!s.c?s.my:M;
function bang(){const v=$('mcv');if(!v||!d||!d.w)return;gid=0;let h='',g='';
 S().forEach((s,i)=>{s.i=i;s.err='';if(!ok(s)){return}const st=sty(s),o=make(d.w,d.h,s,st.z=='tat'?0:fa(s),st.e,st.D/2*d.scale,st.wide,st==M?keD(s):st.x||null);if(o.err){if(s.c)s.err=o.err;return}
  if(!s.c&&!s.my){h+=ve1(s,{...o,zone:null},{...M,D:8},1);return}h+=ve1(s,o,st);
  if(i==cur&&s.c){const e=16/K,ab=[o.z0+(o.z1-o.z0)*.62,fa(s)],w=(t,k)=>[s.px+s.ux*t+s.vx*k,s.py+s.uy*t+s.vy*k],dot=(k,p,r)=>`<circle class="grip" data-g="${k}" cx="${F(X(p[0]))}" cy="${F(Y(p[1]))}" r="${r}"/>`;
   if(o.zone&&!s.lk&&o.far)g+=dot('far',[o.far[0]+(o.far[2]-o.far[0])*.62,o.far[1]+(o.far[3]-o.far[1])*.62],7);g+=dot('0',[o.A[0]+s.ux*e,o.A[1]+s.uy*e],6)+dot('1',[o.B[0]-s.ux*e,o.B[1]-s.uy*e],6)}});
 v.innerHTML=nen+h+g;if(keo)return;const b=v.getBBox(),m=8;v.setAttribute('viewBox',[b.x-m,b.y-m,b.width+2*m,b.height+2*m].map(x=>F(x)).join(' '))}
/* Mặt cắt sẽ thấy gì: chiếu vật nền lên đường cắt, vật nằm sau vạch Far Clip vẽ nét đứt */
function cat(){const v=$('mcs'),s=S()[cur];if(!v)return;if(!s||!ok(s)||!d.w){v.innerHTML='';$('mctt').textContent='';return}
 const f=fa(s),o=make(d.w,d.h,s,Math.max(f,1),M.e,M.D/2*d.scale,M.wide,keD(s)),lo=o.err?Math.min(s.a0,s.a1):o.z0,hi=o.err?Math.max(s.a0,s.a1):o.z1,l=[];let z1=d.lv+3000,co=0,an=0;
 for(const b of d.o||[]){const q=[0,2,4,6].map(i=>{const x=b.q[i]-s.px,y=b.q[i+1]-s.py;return[x*s.ux+y*s.uy,x*s.vx+y*s.vy]}),z=half(half(half(q,1,0,1),0,lo,1),0,hi,-1);if(z.length<3)continue;const vat=b.k!='wa'&&b.k!='cl';if(vat)z1=Math.max(z1,Math.min(b.z[1]+300,d.lv+12000));const near=f>0?half(z,1,f,-1):z,out=near.length<3,p=out?z:near,it=o=>[Math.min(...o.map(x=>x[0])),Math.max(...o.map(x=>x[0]))],k0=Math.min(...p.map(x=>x[1])),e=p.filter(x=>x[1]<1),[a0,a1]=it(p);l.push({b,vat,a0,a1,k0,out,cut:0});if(e.length>1&&q.some(x=>x[1]<-1)){const[c0,c1]=it(e);l.push({b,vat:0,a0:c0,a1:c1,k0:-1,out:0,cut:1})}}
 l.sort((a,b)=>b.k0-a.k0);const W=420,k=(W-4)/(hi-lo),z0=d.lv-200,H=Math.max(60,Math.min(230,(z1-z0)*k)),kz=H/(z1-z0),y=z=>H-(Math.max(z0,Math.min(z1,z))-z0)*kz;let h='',gh='';
 for(const i of l){if(i.vat)i.out?an++:co++;if(i.out&&!i.vat||i.cut&&i.a1-i.a0<1)continue;const w=Math.max(1,(i.a1-i.a0)*k),r=c=>`<rect class="${c}" x="${F(2+(i.a0-lo)*k)}" y="${F(y(i.b.z[1]))}" width="${F(w)}" height="${F(Math.max(1,y(i.b.z[0])-y(i.b.z[1])))}"${c=='c-see'?` opacity="${F(1-.45*Math.min(1,Math.max(0,i.k0/(f>0?f:15000))),2)}"`:''}/>`;if(i.out)gh+=r('c-out');else h+=r(i.cut?'c-cut':'c-see')}
 v.setAttribute('viewBox',`0 0 ${W} ${F(H+4)}`);v.innerHTML=h+gh+`<path class="c-lv" d="M0 ${F(y(d.lv))}H${W}"/>`;
 $('mctt').innerHTML=`${esc(s.n)} sẽ thấy<small>${f>0?'Nhìn sâu '+so(f)+' mm':'Nhìn không giới hạn'}${co+an?`: thấy ${co} ống / thiết bị, ${an} cái ngoài tầm nhìn`:': không có ống, thiết bị phía trước'}</small>`}
function to(){const v=$('mck');if(!v)return;const k=7.2,r=M.D*k/2,x=128,y=94,s=S()[cur]||{n:'A-A',dn:'1',sh:'KT-05'};v.innerHTML=`<path class="ink cat" d="M6 ${y}H${F(x-r)}"/>`+ky([x,y],0,-1,r,s,M.txt)+`<path class="dk" d="M${F(x-r)} ${F(y+r+5)}v10M${F(x+r)} ${F(y+r+5)}v10M${F(x-r)} ${F(y+r+10)}H${F(x+r)}"/>`+T(x,y+r+25,12,so(M.D)+' mm',600)+`<path class="ax" d="M300 ${y+4*k}V186"/><circle class="bub" cx="300" cy="${y}" r="${4*k}"/>`+T(300,y,20,'X8',600)+T(300,y-4*k-12,12,'Đầu trục 8 mm',400,'style="fill:var(--text3)"')}

/* ---- Cột trái, khung giữa ---- */
const huong=s=>Math.abs(s.vx)>Math.abs(s.vy)?'nhìn sang '+(s.vx>0?'phải':'trái'):'nhìn '+(s.vy>0?'lên':'xuống');
const mm=(id,v,l,x='')=>`<span class="mm"><input type="number" id="${id}" value="${v}" step="50" aria-label="${l} (mm)"${x}>mm</span>`;
const tick=(k,t,x='')=>`<label class="mk"><input type="checkbox" data-m="${k}"${M[k]?' checked':''}><span>${t}${x?`<small>${x}</small>`:''}</span></label>`;
const nut=(k,v,t)=>`<button class="btn${M[k]==v?' on':''}" data-k="${k}" data-v="${v}">${t}</button>`;
function pane(vs){
 $('mcp').innerHTML=vs.length>1?`<div class="mg"><b>Mặt bằng</b><select id="mcw">${vs.map(v=>`<option value="${v.id}"${v.id==vid?' selected':''}>${esc(v.n)}</option>`).join('')}</select></div>`:'';
 $('mca').innerHTML=`<div class="mg"><b>Cỡ ký hiệu trên giấy in</b><div class="hg"><span class="mm"><input id="mcd" inputmode="decimal" value="${so(M.D)}" aria-label="Đường kính ký hiệu (mm)">mm</span>${[8,10,12].map(v=>nut('D',v,v)).join('')}</div><input type="range" id="mcrg" min="6" max="18" step="0.5" value="${M.D}" aria-label="Kéo to nhỏ ký hiệu"></div>
 <div class="mg"><b>Chữ trong vòng tròn</b><div class="hg">${nut('txt','ten','Tên view')}${nut('txt','mot','Tên ở giữa')}${nut('txt','so','Số / trang in')}</div><small id="mcft"></small></div>
 <div class="mg"><b id="mcf0"></b>${mm('mcf','','Nhìn sâu, Far Clip Offset')}<small id="mcf1"></small></div>
 <div class="mg"><b>Đường cắt dài tới</b><div class="hg">${nut('len','sec','Vùng Far Clip')}${nut('len','crop','Khung Crop')}</div>
 <div id="mcls"><b id="mcxt"></b><div class="h2"><label><span id="mcxa"></span>${mm('mcx0',0,'Kéo dài thêm, đầu trái hoặc trên')}</label><label><span id="mcxb"></span>${mm('mcx1',0,'Kéo dài thêm, đầu phải hoặc dưới')}</label></div>${tick('all','Áp cho mọi mặt cắt đang tích')}</div>
 <div id="mclc"><b>Nhô khỏi khung Crop</b><div class="h2">${[['l','Trái'],['r','Phải'],['t','Trên'],['b','Dưới']].map(([k,t])=>`<label>${t}${mm('mc'+k,M.e[k],t)}</label>`).join('')}</div>${tick('eq','Bốn phía bằng nhau')}</div>${tick('wide','Mở rộng khung nhìn mặt cắt theo','View mặt cắt rộng bằng đường cắt')}</div>`;
 $('pane').className='mc';$('pane').innerHTML=`<div class="mz"><b>Vùng nhìn (Far Clip)</b>${nut('z','to','Tô nhạt')}${nut('z','gach','Gạch chéo')}${nut('z','net','Chỉ khung')}${nut('z','tat','Tắt')}<span class="mo">${CO.map(([c,t])=>`<button data-k="c" data-v="${c}" class="${M.c==c?'on':''}" style="background:${c}" aria-label="${t}" title="${t}"></button>`).join('')}</span>${tick('lab','Ghi số nhìn sâu')}</div>
 <div class="mv"><div class="mb"><div class="tt">Trên mặt bằng<small>Kéo chấm tròn để co dãn đầu cắt hoặc đổi độ nhìn sâu</small></div><div class="nil" id="mcn"></div><svg id="mcv" role="img" aria-label="Mặt cắt trên mặt bằng"></svg></div>
 <div class="mr"><div class="tt" id="mctt"></div><svg id="mcs" role="img" aria-label="Mặt cắt sẽ thấy"></svg><div class="lg"><span><i class="a"></i>Bị cắt qua</span><span><i></i>Nhìn thấy</span><span><i class="c"></i>Ngoài tầm nhìn</span></div><div class="tt k">Ký hiệu đúng tỷ lệ</div><svg id="mck" viewBox="0 0 380 196" role="img" aria-label="Ký hiệu phóng to"></svg></div></div>`;
 $('mcv').onpointerdown=e=>{const g=e.target.dataset.g,s=e.target.closest('[data-s]');if(busy)return;if(g){keo=g;$('mcv').setPointerCapture(e.pointerId)}else if(s){cur=+s.dataset.s;ve()}};
 $('mcv').onpointermove=e=>{if(!keo)return;const p=new DOMPoint(e.clientX,e.clientY).matrixTransform($('mcv').getScreenCTM().inverse()),x=p.x/K,y=d.h-p.y/K,s=S()[cur];
  if(keo=='far')far[s.id]=Math.max(100,Math.round(((x-s.px)*s.vx+(y-s.py)*s.vy)/50)*50);
  else if(M.len=='sec'){const c=cross(d.w,d.h,s.px,s.py,s.ux,s.uy,-1e9,1e9),t=(x-s.px)*s.ux+(y-s.py)*s.uy,a=keo=='0',v=a?Math.max(c[0],Math.min(s.a0,s.a1))-t:t-Math.min(c[1],Math.max(s.a0,s.a1));dai(s,+keo==dau(s)?0:1,Math.round((v+16/K)/50)*50)}
  else{const c=cross(d.w,d.h,s.px,s.py,s.ux,s.uy,-1e9,1e9),t=(x-s.px)*s.ux+(y-s.py)*s.uy,a=keo=='0',k=c[a?2:3],n=Math.max(Math.abs(k=='l'||k=='r'?s.ux:s.uy),1/3);nho(k,Math.round(((a?c[0]-t:t-c[1])+16/K)*n/50)*50)}doi()};
 $('mcv').onpointerup=$('mcv').onpointercancel=()=>{if(keo){keo=null;keep();ve()}};
 vao()}
const nho=(k,v)=>{v=Math.max(-50000,Math.min(100000,v));for(const j of M.eq?'lrtb':k)M.e[j]=v};
/* Kéo dài thêm một đầu. i: 0 = đầu trái / trên, 1 = đầu phải / dưới */
const dai=(s,i,v)=>{v=Math.max(-50000,Math.min(100000,v));for(const t of M.all?S().filter(t=>t==s||t.c&&ok(t)):[s]){const x=[...ke(t)];x[i?1-dau(t):dau(t)]=v;ext[t.id]=x}};
/* Chép số đang có vào các ô, trừ ô đang gõ */
function vao(){const a=document.activeElement,s=S()[cur],put=(i,v)=>{const x=$(i);if(x&&x!=a){x.value=v;x.parentElement.classList.remove('bad')}};if(!$('mcd'))return;put('mcd',so(M.D));$('mcrg').value=M.D;for(const k in M.e)put('mc'+k,M.e[k]);
 const sec=M.len=='sec',xe=s?ke(s):[0,0],i0=s?dau(s):0;$('mcft').textContent=s?'Kiểu chữ '+(s.fn||'Arial')+', lấy theo ký hiệu Section của Revit':'';$('mcls').hidden=!sec;$('mclc').hidden=sec;put('mcx0',xe[i0]);put('mcx1',xe[1-i0]);$('mcx0').disabled=$('mcx1').disabled=!s||!ok(s);$('mcxt').textContent=s?'Kéo dài thêm của '+s.n:'Kéo dài thêm';$('mcxa').textContent=!s||ng(s)?'Đầu trái':'Đầu trên';$('mcxb').textContent=!s||ng(s)?'Đầu phải':'Đầu dưới';
 const x=$('mcf'),f=s?fa(s):0;put('mcf',s&&f>0?so(f).replace(',','.'):'');x.placeholder=s&&f<=0?'không giới hạn':'';x.disabled=!s||!ok(s)||s.lk;$('mcf0').textContent=s?'Nhìn sâu của '+s.n:'Nhìn sâu';$('mcf1').textContent=s&&s.lk?'Đang bị View Template khóa':'Far Clip Offset trong Revit';
 document.querySelectorAll('[data-k]').forEach(b=>b.classList.toggle('on',String(M[b.dataset.k])==b.dataset.v))}
const ve=()=>{bang();cat();to();vao();list()};
let hen=0;const doi=()=>{if(!hen)hen=setTimeout(()=>{hen=0;ve()},16)};
function list(){const l=S(),n=l.filter(s=>s.c).length;
 $('tb').innerHTML=l.map((s,i)=>`<tr data-i="${i}" class="${i==cur?'cur':''}"><td class="ck"><input type="checkbox"${s.c?' checked':''}${busy||!ok(s)?' disabled':''} aria-label="${esc(s.n)}"></td><td>${esc(s.n)}<small${s.err||s.no?' class="er"':''}>${esc(s.err||s.no||(Math.abs(s.ux)>=Math.abs(s.uy)?'Ngang, ':'Dọc, ')+huong(s)+(fa(s)>0?'':', không giới hạn')+(s.my?', đang vẽ '+so(s.my.D)+' mm':''))}</small></td><td class="sf">${fa(s)>0?so(fa(s)):'-'}</td></tr>`).join('')||`<tr class="none"><td>${wait?'Đang đọc mặt cắt...':'Không có mặt cắt'}</td></tr>`;window.foot()}
function foot(){const l=S().filter(ok),n=l.filter(s=>s.c).length,bad=!!document.querySelector('.mm.bad'),my=S().filter(s=>s.my);
 $('cnt').textContent=S().length?n+' / '+S().length:'';$('hck').checked=n>0&&n==l.length;$('hck').indeterminate=n>0&&n<l.length;$('hck').disabled=!l.length||busy;
 $('go').textContent=n?`Căn ${n} mặt cắt`:'Căn mặt cắt';$('go').disabled=!n||bad||busy||wait;$('pick').textContent='Cập nhật lại';$('pick').disabled=!my.length||busy;$('pick').title='Vẽ lại mọi ký hiệu tool đã vẽ theo vị trí, tên, số trang hiện tại';$('org').disabled=!my.some(s=>s.c)||busy;
 return bad?'<span class="er">Nhập số hợp lệ</span>':!S().length?'':n?`Ký hiệu <b>${so(M.D)} mm</b> trên giấy in, chỉ đổi ở mặt bằng này`:'Tích ít nhất một mặt cắt'}
/* ---- Dữ liệu ---- */
function open(vs,moi){if(moi){d=null;far={};ext={};wait=false}if(!vs.some(v=>v.id==vid)){vid=vs.length?vs[0].id:'';d=null;far={};ext={};wait=false}if(!vs.length){$('mca').innerHTML=$('mcp').innerHTML='';$('pane').className='';return}pane(vs);if(!d&&!wait)hoi();else hien()}
const hoi=()=>{wait=true;d=null;nen='';hien();HD.send('mc',{id:vid})};
function hien(){const l=S(),n=$('mcn');if(!n)return;const t=wait?['Đang đọc mặt cắt trên mặt bằng','']:!d?['Chưa đọc được mặt bằng','Bấm Làm mới.']:d.err?['Chưa dùng được ở mặt bằng này',d.err]:!l.length?['Mặt bằng này không có mặt cắt','Vẽ Section trên mặt bằng hoặc bật lại Sections trong Visibility / Graphics rồi bấm Làm mới.']:null;
 $('pane').classList.toggle('trong',!!t);n.innerHTML=t?`<b>${esc(t[0])}</b>${esc(t[1])}`:'';if(!t){K=Math.min(640/d.w,470/d.h);nen=`<defs><clipPath id="mcc"><rect width="${F(d.w*K)}" height="${F(d.h*K)}"/></clipPath></defs>`+goc()}ve()}
function data(m){if(m.id!=vid)return;wait=false;d=m;far={};ext={};(m.s||[]).forEach(s=>{if(!s.no&&!cross(m.w,m.h,s.px,s.py,s.ux,s.uy,-1e9,1e9))s.no='Nằm ngoài khung Crop';const k=vid+'|'+s.id;s.c=!s.no&&(k in TICH?TICH[k]:true)});if(cur>=S().length)cur=0;if(S()[cur]&&!ok(S()[cur]))cur=Math.max(0,S().findIndex(ok));hien()}
const nhoTich=()=>S().forEach(s=>TICH[vid+'|'+s.id]=s.c);
const gui=m=>{const l=S().filter(s=>s.c&&(m!='org'||s.my)),f={},x={};l.forEach(s=>{if(s.id in far&&far[s.id]!=s.f)f[s.id]=far[s.id];const[a,b]=ke(s);x[s.id]={a,b}});HD.send('sec',{m,v:vid,ids:l.map(s=>s.id),o:M,far:f,ext:x})};
/* ---- Thao tác ---- */
document.addEventListener('input',e=>{const x=e.target,i=x.id;if(!/^mc([dflrtb]|x[01])$/.test(i)&&i!='mcrg')return;let v=parseFloat(String(x.value).replace(',','.')),good;
 if(i=='mcrg'){M.D=+x.value;x.blur();good=true}else if(i=='mcd'){good=v>=6&&v<=18;if(good)M.D=Math.round(v*2)/2}else if(i=='mcf'){good=v>=10&&v<=500000;if(good)far[S()[cur].id]=v}else{good=Number.isInteger(v)&&v>=-50000&&v<=100000;if(good)i[2]=='x'?dai(S()[cur],+i[3],v):nho(i[2],v)}
 if(x.type!='range')x.parentElement.classList.toggle('bad',!good);msg=null;if(good){keep();doi()}window.foot()});
document.addEventListener('change',e=>{const x=e.target;if(x.id=='mcw'){vid=x.value;far={};ext={};cur=0;x.blur();hoi();return}const k=x.dataset.m;if(!k)return;M[k]=+x.checked;if(k=='eq'&&M.eq)nho('l',M.e.l);msg=null;keep();ve()});
document.addEventListener('click',e=>{const b=e.target.closest('[data-k]');if(!b||busy)return;M[b.dataset.k]=b.dataset.k=='D'?+b.dataset.v:b.dataset.v;msg=null;keep();ve()});
let anc=-1;const bam=e=>{const tr=e.target.closest('[data-i]');if(!tr||busy)return;const l=S(),i=+tr.dataset.i,o=e.target.type=='checkbox';if(!l[i])return;cur=i;if(e.shiftKey&&anc>=0){for(let k=Math.min(i,anc);k<=Math.max(i,anc);k++)if(ok(l[k]))l[k].c=l[anc].c}else{if((o||e.ctrlKey)&&ok(l[i]))l[i].c=!l[i].c;anc=i}nhoTich();msg=null;setTimeout(ve)};
const het=v=>{const l=S().filter(ok);if(v===undefined)v=!l.every(s=>s.c);l.forEach(s=>s.c=v);nhoTich();msg=null;setTimeout(ve)};
HD.on('mc',data);
return{M,make,label,chu,open,list,foot,gui,bam,het,state:()=>({d,far,ext,cur,vid,wait})}})();
