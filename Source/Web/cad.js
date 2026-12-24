/* HDTOOL - trang chung của nhóm Dựng Từ CAD: ống gió, ống gas, cấp nước, thoát nước, lưới trục. C# gửi cfg (ô thiết lập, chế độ) và data (hình, bảng, việc còn thiếu). */
let C={secs:[],modes:[],colors:[]},D=null,tab='',sel=new Set(),cur=null,anc=null,view=[],busy=false,mode='',subv={},col='',d3=0,fields={},ask1=null,last=[0,0];
const esc=HD.esc,cv=$('cv'),g=cv.getContext('2d'),V={x:0,y:0,z:0,ox:0,oy:0,s:.05,yaw:-.6,pit:.65},RH=32,css=k=>getComputedStyle(document.documentElement).getPropertyValue(k).trim();
const seg=(e,l,v,f)=>{e.innerHTML=l.map(x=>`<button data-v="${esc(x[0])}" class="${x[0]==v?'on':''}" title="${esc(x[2]||'')}">${esc(x[1])}</button>`).join('');e.hidden=l.length<2;e.onclick=x=>{const b=x.target.closest('button');if(b)f(b.dataset.v)}};
const ten=()=>{for(const x of document.querySelectorAll('select.in'))x.title=x.selectedOptions[0]?x.selectedOptions[0].text:''};
const lock=v=>{busy=v;document.body.classList.toggle('busy',v);foot();for(const b of document.querySelectorAll('#top button,#acts button'))b.disabled=v||(b.dataset.s=='1'&&!sel.size)};
const say=(m,er)=>{const s=$('st');s.className=er?'er':'';s.textContent=m||''};
const cmd=(t,o,wait)=>{if(busy&&t!='cell'&&t!='set')return;if(wait){lock(true);say(wait)}HD.send(t,o)};

/* ---------- Ô thiết lập ---------- */
const opt=(l,v)=>l.map(o=>{const a=Array.isArray(o)?o:[o,o];return`<option value="${esc(a[0])}"${String(a[0])==String(v)?' selected':''}>${esc(a[1])}</option>`}).join('');
function field(f){if(f.k)fields[f.k]=f;const k=`data-f="${esc(f.k)}"`;
 if(f.t=='note')return`<p>${esc(f.n)}</p>`;
 if(f.t=='chk')return`<label class="o"><input type="checkbox" ${k}${f.v?' checked':''}><span>${esc(f.n)}</span></label>`;
 if(f.t=='layers')return`<div id="layers">${f.v.map((l,i)=>`<div class="ly${l.on?'':' off'}"><label class="o"><input type="checkbox" data-l="${i}"${l.on?' checked':''}><span><b>${esc(l.n)}</b><small>${esc(l.i)}</small></span></label>${l.on?`<select class="in" data-ls="${i}" aria-label="Hệ thống của layer ${esc(l.n)}">${opt(f.o,l.s)}</select>`:''}</div>`).join('')||'<p>Bấm Quét toàn bộ, tool tự tìm layer có ghi chú size ống.</p>'}${f.add&&f.add.length?`<label class="f" style="margin:8px 0 0"><select class="in" data-la="1" aria-label="Thêm layer">${opt([['','Thêm layer khác']].concat(f.add),'')}</select></label>`:''}</div>`;
 const c=f.t=='num'?`<input class="in" inputmode="decimal" ${k} value="${esc(f.v)}" placeholder="${esc(f.p||'')}" spellcheck="false">`:`<select class="in" ${k}>${opt(f.o,f.v)}</select>`;
 return`<label class="f${f.req&&f.v===''?' need':''}"><span>${esc(f.n)}</span><div class="r">${c}${f.u?`<em>${esc(f.u)}</em>`:''}${f.b?`<button class="btn sm" data-b="${esc(f.b[0])}">${esc(f.b[1])}</button>`:''}</div></label>`}
function side(){const t=$('side').scrollTop;fields={};$('side').innerHTML=C.secs.map((s,i)=>`<details data-i="${i}"${HD.mem('mo_'+C.tool+i,s.shut?'0':'1')=='1'?' open':''}><summary>${esc(s.h)}</summary>${s.f.map(field).join('')}</details>`).join('');$('side').scrollTop=t;ten()}
$('side').addEventListener('toggle',e=>{const d=e.target;if(d.dataset.i)HD.remember('mo_'+C.tool+d.dataset.i,d.open?1:0)},true);
$('side').addEventListener('change',e=>{const x=e.target,f=fields[x.dataset.f];
 if(f){let v=x.type=='checkbox'?x.checked:x.value.trim();if(f.t=='num'){v=v.replace(/\s/g,'').replace(',','.');if(v!==''&&!/^-?\d+(\.\d+)?$/.test(v)){say(f.n+': chỉ nhập số.',1);x.value=f.v;return}x.value=v;x.closest('.f').classList.toggle('need',!!f.req&&v==='')}f.v=v;ten();cmd('set',{k:f.k,v});return}
 if(x.dataset.l)cmd('layer',{i:+x.dataset.l,on:x.checked});else if(x.dataset.ls)cmd('layer',{i:+x.dataset.ls,s:x.value});else if(x.dataset.la&&x.value)cmd('layeradd',{n:x.value})});
$('side').addEventListener('keydown',e=>{if(e.key=='Enter'&&e.target.tagName=='INPUT')e.target.blur()});
$('side').addEventListener('click',e=>{const b=e.target.closest('[data-b]');if(b){e.preventDefault();cmd('do',{a:b.dataset.b})}});
function goField(k){const x=document.querySelector(`[data-f="${k}"]`);if(!x)return;const d=x.closest('details');if(d)d.open=true;x.scrollIntoView({block:'center'});x.focus();const f=x.closest('.f');if(f){f.classList.add('fl');setTimeout(()=>f.classList.remove('fl'),1200)}}

/* ---------- Mặt bằng ---------- */
const P=p=>{const dx=p[0]-V.x,dy=p[1]-V.y,W=cv.clientWidth/2+V.ox,H=cv.clientHeight/2+V.oy;if(!d3)return[W+dx*V.s,H-dy*V.s,0];
 const c=Math.cos(V.yaw),s=Math.sin(V.yaw),X=dx*c-dy*s,Y=dx*s+dy*c,z=((p[2]||0)-V.z)*(D.zx||1);return[W+X*V.s,H-(Y*Math.sin(V.pit)+z*Math.cos(V.pit))*V.s,Y*Math.cos(V.pit)-z*Math.sin(V.pit)]};
const all=()=>{const f=pts0(x=>!x.off);return f.length?f:pts0(()=>true)},pts0=k=>D?[].concat(...(D.g||[]).filter(k).map(x=>x.p.map(p=>[p[0],p[1],x.z||0])),...(D.l||[]).filter(k).map(x=>x.p),(D.p||[]).filter(k).map(x=>x.p)):[];
function fit(pts){pts=pts||all();if(!pts.length)return;const b=(i,f)=>f(...pts.map(p=>p[i]||0));V.x=(b(0,Math.min)+b(0,Math.max))/2;V.y=(b(1,Math.min)+b(1,Math.max))/2;V.z=(b(2,Math.min)+b(2,Math.max))/2;V.ox=V.oy=0;V.s=1;
 const q=pts.map(P),x0=Math.min(...q.map(p=>p[0])),x1=Math.max(...q.map(p=>p[0])),y0=Math.min(...q.map(p=>p[1])),y1=Math.max(...q.map(p=>p[1])),W=cv.clientWidth,H=cv.clientHeight;
 V.s=Math.min((W-90)/Math.max(x1-x0,900),(H-104)/Math.max(y1-y0,900));V.ox=-((x0+x1)/2-W/2)*V.s;V.oy=-((y0+y1)/2-H/2)*V.s+8;draw()}
const colOf=x=>typeof x.c=='object'?x.c[col]:x.c;
const mix=(h,k)=>{const n=parseInt(h.slice(1),16),f=v=>Math.max(0,Math.min(255,Math.round(k<0?v*(1+k):v+(255-v)*k)));return`rgb(${f(n>>16)},${f(n>>8&255)},${f(n&255)})`};
let box=null,hov=null,raf=0;const draw=()=>{if(!raf)raf=requestAnimationFrame(()=>{raf=0;paint()})};
function paint(){const W=cv.clientWidth,H=cv.clientHeight,r=devicePixelRatio||1;if(cv.width!=Math.round(W*r)||cv.height!=Math.round(H*r)){cv.width=Math.round(W*r);cv.height=Math.round(H*r)}
 g.setTransform(r,0,0,r,0,0);g.clearRect(0,0,W,H);if(!D)return;const T={t:css('--text'),t2:css('--text2'),t3:css('--text3'),bg:css('--surface2'),line:css('--line'),pri:css('--pri'),err:css('--err'),ok:css('--ok')},used=[];
 const path=(q,cl)=>{g.beginPath();q.forEach((p,i)=>i?g.lineTo(p[0],p[1]):g.moveTo(p[0],p[1]));if(cl)g.closePath()};
 const label=(t,x,y,c,force)=>{g.font='600 11px "Segoe UI"';const w=g.measureText(t).width/2+3;if(!force&&used.some(u=>Math.abs(u[0]-x)<u[2]+w&&Math.abs(u[1]-y)<13))return;used.push([x,y,w]);g.textAlign='center';g.textBaseline='middle';g.lineWidth=4;g.lineJoin='round';g.strokeStyle=T.bg;g.strokeText(t,x,y);g.fillStyle=c||T.t;g.fillText(t,x,y)};
 g.lineCap='round';g.lineJoin='round';g.strokeStyle=T.line;g.lineWidth=1;for(const b of D.bg||[]){path([P([b[0],b[1]]),P([b[2],b[3]])]);g.stroke()}
 /* ống gió: mặt bằng tô đặc, 3D dựng khối hộp */
 const F=[];for(const x of D.g||[]){const s=sel.has(x.i),c=s?'#F59E0B':colOf(x);if(!d3)F.push([0,x.p.map(P),c,x,.32]);else{const z=x.z||0,h=(x.h||100)/2,n=x.p.length;const lo=x.p.map(p=>P([p[0],p[1],z-h])),hi=x.p.map(p=>P([p[0],p[1],z+h]));F.push([Math.min(...hi.map(p=>p[2]))-1,hi,mix(c,.35),x,1]);for(let i=0;i<n;i++){const j=(i+1)%n,q=[lo[i],lo[j],hi[j],hi[i]];F.push([(q[0][2]+q[1][2]+q[2][2]+q[3][2])/4,q,mix(c,q[0][0]<q[1][0]?0:-.28),x,1])}}}
 F.sort((a,b)=>b[0]-a[0]);for(const[,q,c,x,a]of F){path(q,1);g.globalAlpha=x.off?.18:a;g.fillStyle=c;g.fill();g.globalAlpha=x.off?.5:1;g.strokeStyle=d3?mix('#334155',0):c;g.lineWidth=sel.has(x.i)&&!d3?2.4:d3?.6:1.3;g.setLineDash(x.st=='wa'&&!d3?[5,4]:[]);g.stroke();g.setLineDash([]);g.globalAlpha=1}
 for(const x of D.g||[])if(x.t){const q=x.p.map(p=>P([p[0],p[1],x.z||0])),m=q.reduce((a,p)=>[a[0]+p[0]/q.length,a[1]+p[1]/q.length],[0,0]),sz=Math.max(...q.map(p=>p[0]))-Math.min(...q.map(p=>p[0]))+Math.max(...q.map(p=>p[1]))-Math.min(...q.map(p=>p[1]));if(sz>54||sel.has(x.i))label(x.t,m[0],m[1],x.st=='er'?T.err:T.t,sel.has(x.i))}
 for(const x of D.l||[]){const q=x.p.map(P),s=sel.has(x.i);if(s||x.i&&x.i==hov){path(q);g.strokeStyle=s?'#F59E0B':T.pri;g.globalAlpha=s?.55:.25;g.lineWidth=10;g.stroke();g.globalAlpha=1}
  path(q);g.strokeStyle=x.st=='er'?T.err:x.off?T.t3:colOf(x)||T.t2;g.globalAlpha=x.off?.45:1;g.lineWidth=x.w||(d3?4:2.6);g.setLineDash(x.d?[7,5]:[]);g.stroke();g.setLineDash([]);g.globalAlpha=1;
  let L=0,bi=1,b=0;for(let i=1;i<q.length;i++){const d=Math.hypot(q[i][0]-q[i-1][0],q[i][1]-q[i-1][1]);L+=d;if(d>b){b=d;bi=i}}const A=q[bi-1],B=q[bi],mx=(A[0]+B[0])/2,my=(A[1]+B[1])/2;
  if(x.a&&b>22){const a=Math.atan2(B[1]-A[1],B[0]-A[0])+(x.a<0?Math.PI:0),k=x.fl?'#EA580C':colOf(x);g.save();g.translate(mx,my);g.rotate(a);g.beginPath();g.moveTo(7,0);g.lineTo(-5,-5.5);g.lineTo(-5,5.5);g.closePath();g.fillStyle=k;g.fill();g.strokeStyle=T.bg;g.lineWidth=1;g.stroke();g.restore()}
  if(x.t&&(b>58||s)){const v=Math.abs(B[1]-A[1])>Math.abs(B[0]-A[0]);label(x.t,mx+(v?g.measureText(x.t).width/2+14:0),my-(v?0:12),x.st=='er'?T.err:T.t2,s)}}
 for(const x of D.p||[]){const q=P(x.p),X=q[0],Y=q[1],s=sel.has(x.i)||x.i&&x.i==hov;g.lineWidth=1.8;const c=x.c||T.t3;
  if(s&&x.k!='bub'){g.beginPath();g.arc(X,Y,12,0,7);g.fillStyle=sel.has(x.i)?'#F59E0B':T.pri;g.globalAlpha=.35;g.fill();g.globalAlpha=1}
  g.beginPath();g.strokeStyle=c;g.fillStyle=T.bg;
  if(x.k=='bub'){const R=Math.max(7,x.r*V.s);g.arc(X,Y,R,0,7);g.fill();g.strokeStyle=sel.has(x.i)?'#F59E0B':c;g.stroke();g.font=`600 ${Math.max(8,Math.min(R,22))}px "Segoe UI"`;g.textAlign='center';g.textBaseline='middle';g.fillStyle=T.t;g.fillText(x.t,X,Y);continue}
  if(x.k=='up'||x.k=='down'){const d=x.k=='up'?-1:1;g.moveTo(X,Y+8*d);g.lineTo(X-7,Y-5*d);g.lineTo(X+7,Y-5*d);g.closePath();g.fillStyle=c;g.fill();g.strokeStyle=T.bg;g.lineWidth=1;g.stroke()}
  else if(x.k=='van'){g.moveTo(X-7,Y-5);g.lineTo(X+7,Y+5);g.lineTo(X+7,Y-5);g.lineTo(X-7,Y+5);g.closePath();g.fillStyle=c;g.fill()}
  else if(x.k=='ref'){g.moveTo(X,Y-6);g.lineTo(X+6,Y);g.lineTo(X,Y+6);g.lineTo(X-6,Y);g.closePath();g.fillStyle=c;g.fill()}
  else if(x.k=='q'){g.arc(X,Y,9,0,7);g.fillStyle=c;g.fill();g.fillStyle='#fff';g.font='700 13px "Segoe UI"';g.textAlign='center';g.textBaseline='middle';g.fillText(x.q||'?',X,Y+.5)}
  else{g.arc(X,Y,x.k=='dot'?3:4,0,7);if(x.k=='dot'){g.fillStyle=c;g.fill()}else{g.fill();g.stroke()}}
  if(x.t)label(x.t,X+(x.k=='q'?0:0),Y+(x.k=='down'?19:-17),c,s||x.f)}
 if(box){g.strokeStyle=T.pri;g.fillStyle=T.pri;g.globalAlpha=.12;g.fillRect(box[0],box[1],box[2]-box[0],box[3]-box[1]);g.globalAlpha=1;g.setLineDash([5,4]);g.lineWidth=1.3;g.strokeRect(box[0],box[1],box[2]-box[0],box[3]-box[1]);g.setLineDash([])}}
const segD=(x,y,a,b)=>{const dx=b[0]-a[0],dy=b[1]-a[1],l=dx*dx+dy*dy,t=l?Math.max(0,Math.min(1,((x-a[0])*dx+(y-a[1])*dy)/l)):0;return Math.hypot(x-a[0]-t*dx,y-a[1]-t*dy)};
function hit(x,y){if(!D)return null;let b=null,m=13;const M=C.modes.find(k=>k.k==mode)||{};for(const p of D.p||[]){if(!p.i)continue;const q=P(p.p),d=Math.hypot(q[0]-x,q[1]-y)-(p.k=='bub'?Math.max(7,p.r*V.s):0)-(p.k=='q'?3:0);if(d<m){m=d;b=p}}if(b||M.on=='p')return b;
 m=8;for(const l of D.l||[]){if(!l.i)continue;const q=l.p.map(P);for(let i=1;i<q.length;i++){const d=segD(x,y,q[i-1],q[i]);if(d<m){m=d;b=l}}}if(b)return b;
 for(let i=(D.g||[]).length-1;i>=0;i--){const G=D.g[i];if(!G.i)continue;const q=G.p.map(p=>P([p[0],p[1],G.z||0]));let c=false;for(let a=0,j=q.length-1;a<q.length;j=a++)if((q[a][1]>y)!=(q[j][1]>y)&&x<(q[j][0]-q[a][0])*(y-q[a][1])/(q[j][1]-q[a][1])+q[a][0])c=!c;if(c)return G}return null}
const at=e=>{const r=cv.getBoundingClientRect();return[e.clientX-r.left,e.clientY-r.top]};
let dr=null;cv.onmousedown=e=>{if(!D)return;e.preventDefault();$('sc').focus({preventScroll:true});hide();const p=at(e),M=C.modes.find(k=>k.k==mode)||{};dr={b:e.button,p,o:[V.ox,V.oy],a:[V.yaw,V.pit],m:false,sh:e.shiftKey,ct:e.ctrlKey,k:e.button==1?(e.shiftKey&&d3?'rot':'pan'):e.button==2?'pan':M.box?'box':d3?'rot':'pan'}};
addEventListener('mousemove',e=>{const p=at(e);if(dr){const dx=p[0]-dr.p[0],dy=p[1]-dr.p[1];if(!dr.m&&Math.hypot(dx,dy)<4)return;dr.m=true;$('tip').hidden=true;if(dr.k=='pan'){V.ox=dr.o[0]+dx;V.oy=dr.o[1]+dy}else if(dr.k=='rot'){V.yaw=dr.a[0]+dx*.008;V.pit=Math.max(.12,Math.min(1.5,dr.a[1]+dy*.006))}else box=[dr.p[0],dr.p[1],p[0],p[1]];draw();return}
 if(e.target!=cv){if(hov){hov=null;$('tip').hidden=true;draw()}return}const h=hit(...p),i=h&&h.i;if(i!=hov){hov=i;draw()}cv.style.cursor=h?'pointer':mode!=(C.modes[0]||{}).k?'crosshair':'default';const t=$('tip');const tx=h&&(h.tp||(D.g||[]).includes(h)?h.tp:h.h||'');t.hidden=!tx;if(tx){t.textContent=tx;t.style.left=Math.min(p[0]+14,cv.clientWidth-t.offsetWidth-8)+'px';t.style.top=Math.min(p[1]+16,cv.clientHeight-t.offsetHeight-8)+'px'}});
addEventListener('mouseup',e=>{if(!dr)return;const d=dr,p=at(e);dr=null;last=[e.clientX,e.clientY];if(d.m){if(d.k=='box'){const[x0,x1]=[box[0],box[2]].sort((a,b)=>a-b),[y0,y1]=[box[1],box[3]].sort((a,b)=>a-b);box=null;const l=(D.p||[]).filter(x=>x.i&&x.pk).filter(x=>{const q=P(x.p);return q[0]>=x0&&q[0]<=x1&&q[1]>=y0&&q[1]<=y1}).map(x=>x.i);draw();if(l.length)cmd('pt',{m:mode,ids:l,box:true,v:subv[mode]})}return}
 const h=hit(...p);if(d.b==2){if(h)ctx(h.i);return}if(d.b)return;if(!h){if(!d.sh&&!d.ct&&mode==(C.modes[0]||{}).k){sel.clear();cur=null;rows()}return}
 if(h.k=='q'){cmd('ctx',{i:h.i});return}if(mode!=(C.modes[0]||{}).k)cmd('pt',{m:mode,ids:[h.i],v:subv[mode]});if(h.i!=null)pickId(h.i,d.ct||d.sh)});
cv.ondblclick=e=>{if(!hit(...at(e)))fit()};cv.oncontextmenu=e=>e.preventDefault();
cv.addEventListener('wheel',e=>{e.preventDefault();const p=at(e),k=Math.exp(-e.deltaY*.0014),mx=p[0]-cv.clientWidth/2,my=p[1]-cv.clientHeight/2;V.ox=mx-(mx-V.ox)*k;V.oy=my-(my-V.oy)*k;V.s*=k;draw()},{passive:false});
new ResizeObserver(draw).observe(cv);new MutationObserver(draw).observe(document.documentElement,{attributes:true,attributeFilter:['class']});
function modeTo(m){mode=m;const M=C.modes.find(k=>k.k==m)||{};if(m!=(C.modes[0]||{}).k&&d3){d3=0;fit()}bars();if(M.tab&&D&&D.tabs.some(t=>t.k==M.tab)&&tab!=M.tab){tab=M.tab;sel.clear();rows(true)}}
function bars(){seg($('modes'),C.modes.map(m=>[m.k,m.t,m.h]),mode,modeTo);seg($('cols'),C.colors||[],col,v=>{col=v;HD.remember('mau_'+C.tool,v);bars();draw()});for(const b of $('dim').children)b.classList.toggle('on',+b.dataset.v==d3);$('dim').hidden=!C.d3;
 const M=C.modes.find(k=>k.k==mode)||{},s=$('sub');s.hidden=!M.sub||!D;if(M.sub){if(!(mode in subv))subv[mode]=M.sub.v;s.innerHTML=`<span>${esc(M.sub.n)}</span>`+(M.sub.o?`<div class="chips">${M.sub.o.map(o=>`<button data-c="${esc(o[0])}" class="${o[0]==subv[mode]?'on':''}">${esc(o[1])}</button>`).join('')}</div>`:`<input class="in" inputmode="decimal" value="${esc(subv[mode])}" aria-label="${esc(M.sub.n)}"><span>${esc(M.sub.u||'')}</span>`)}
 $('hint').textContent=D?d3?'Lăn chuột để phóng, kéo để xoay, giữ chuột giữa để dời.':M.h||'':'';$('lg').innerHTML=D?(typeof D.lg=='object'&&!Array.isArray(D.lg)?D.lg[col]||[]:D.lg||[]).map(l=>`<span><i style="background:${esc(l[0])}"></i>${esc(l[1])}</span>`).join(''):''}
$('sub').onclick=e=>{const b=e.target.closest('[data-c]');if(b){subv[mode]=b.dataset.c;bars()}};$('sub').onchange=e=>{const v=e.target.value.replace(',','.').trim();if(/^-?\d+(\.\d+)?$/.test(v))subv[mode]=v;else e.target.value=subv[mode]};
$('dim').onclick=e=>{const b=e.target.closest('button');if(!b)return;d3=+b.dataset.v;if(d3)mode=(C.modes[0]||{}).k;HD.remember('d3_'+C.tool,d3);bars();fit()};$('fit').onclick=()=>fit();

/* ---------- Bảng ---------- */
const TB=()=>{const t=D&&D.tabs.find(x=>x.k==tab);return t&&t.of?Object.assign({},D.tabs.find(x=>x.k==t.of),{k:t.k,acts:t.acts,none:t.none,f:t.f}):t},cnt=t=>t.of?D.tabs.find(x=>x.k==t.of).rows.filter(r=>r.f==t.f).length:t.rows.length;
const tabOf=i=>D.tabs.find(t=>!t.of&&!t.list&&t.rows.some(r=>r.i==i));
function rows(full){const t=TB();if(!t){$('tabs').innerHTML=$('hd').innerHTML=$('tb').innerHTML=$('acts').innerHTML='';view=[];return}
 view=t.of||t.f?t.rows.filter(r=>r.f==t.f):t.rows;const has=new Set(view.map(r=>r.i));for(const i of[...sel])if(!has.has(i))sel.delete(i);
 $('tabs').innerHTML=D.tabs.map(x=>`<button data-k="${esc(x.k)}" class="${x.k==tab?'on':''} ${x.w&&cnt(x)?'w':''}">${esc(x.t)}<em>${cnt(x)}</em></button>`).join('');
 $('acts').innerHTML=(t.acts||[]).map(a=>`<button class="btn sm" data-a="${esc(a[0])}" data-s="${a[3]?0:1}" title="${esc(a[2]||'')}"${busy||(!a[3]&&!sel.size)?' disabled':''}>${esc(a[1])}</button>`).join('');
 $('tbl').hidden=!!t.list||!view.length;$('ls').hidden=!t.list&&!!view.length;
 if(t.list||!view.length){$('ls').innerHTML=view.map((r,i)=>`<button class="wn" data-n="${i}"><span class="pill ${r.lv=='er'?'er':r.lv=='ok'?'ok':r.lv=='wa'?'pri':'no'}">${esc(r.lt)}</span><span>${esc(r.t)}</span></button>`).join('')||`<div class="none">${esc(t.none||'Chưa có dữ liệu.')}</div>`;draw();return}
 if(full||$('hd').dataset.k!=C.tool+tab){$('hd').dataset.k=C.tool+tab;$('cg').innerHTML=t.cols.map(c=>`<col style="${c.g?'':`width:${c.w}px`}">`).join('');$('hd').innerHTML=t.cols.map(c=>`<th class="${c.t=='ck'?'c':c.r?'r':''}" title="${esc(c.tip||c.h)}">${c.t=='ck'&&c.all?`<input type="checkbox" data-all="${c.k}" aria-label="Tích tất cả"> `:''}${esc(c.h)}</th>`).join('');$('tbl').style.minWidth=t.cols.reduce((a,c)=>a+c.w,0)+'px';if(full)$('sc').scrollTop=0}
 body()}
const ro=(r,c)=>!c.e&&c.t!='ck'||r.ro&&(r.ro=='*'||r.ro.split(' ').includes(c.k));
function body(){const t=TB();if(!t||t.list||!view.length)return;const n=view.length,a=Math.max(0,Math.floor($('sc').scrollTop/RH)-8),b=Math.min(n,a+Math.ceil($('sc').clientHeight/RH)+18),nc=t.cols.length;
 const cell=(r,c)=>{const v=r.c[c.k];if(c.t=='ck')return`<td class="c" data-c="${c.k}"><input type="checkbox" tabindex="-1"${v?' checked':''}${ro(r,c)?' disabled':''} aria-label="${esc(c.h)}"></td>`;
  const o=c.o&&(typeof c.o=='string'?D[c.o]:c.o),x=o?(o.find(y=>String(y[0])==String(v))||[v,v])[1]:v,ph=v===''||v==null;return`<td data-c="${c.k}" class="${c.r?'r':''}${ro(r,c)?'':' e'+(o?' d':'')}${ph&&c.need?' ph':ph&&c.p?' gh':''}${(r.bad||'').split(' ').includes(c.k)?' bad':''}" title="${esc(ph?'':x)}">${esc(ph?(c.need||c.p||''):x)}</td>`};
 $('tb').innerHTML=(a?`<tr class="sp"><td colspan="${nc}" style="height:${a*RH}px"></td></tr>`:'')+view.slice(a,b).map((r,i)=>`<tr data-i="${a+i}" class="${r.st||''}${sel.has(r.i)?' sel':''}${r.i==cur?' cur':''}">${t.cols.map(c=>cell(r,c)).join('')}</tr>`).join('')+(b<n?`<tr class="sp"><td colspan="${nc}" style="height:${(n-b)*RH}px"></td></tr>`:'');
 for(const x of $('hd').querySelectorAll('[data-all]')){const l=view.filter(r=>!ro(r,t.cols.find(c=>c.k==x.dataset.all))),k=l.filter(r=>r.c[x.dataset.all]).length;x.checked=l.length>0&&k==l.length;x.indeterminate=k>0&&k<l.length}
 for(const b of $('acts').children)b.disabled=busy||(b.dataset.s=='1'&&!sel.size);draw()}
$('sc').addEventListener('scroll',()=>{if(!$('tb').querySelector('.ed'))body()});new ResizeObserver(()=>{if(!$('tb').querySelector('.ed'))body()}).observe($('sc'));
$('tabs').onclick=e=>{const b=e.target.closest('button');if(!b)return;tab=b.dataset.k;sel.clear();cur=anc=null;rows(true)};
$('ls').onclick=e=>{const b=e.target.closest('[data-n]');if(!b)return;const r=view[+b.dataset.n];if(r.go)go(r.go)};
function go(x){if(x.f){goField(x.f);return}if(x.tab){tab=x.tab;sel.clear();rows(true)}if(x.i)pickId(x.i,false,true)}
const shape=i=>[].concat((D.g||[]).filter(x=>x.i==i).map(x=>x.p.map(p=>[p[0],p[1],x.z||0])),(D.l||[]).filter(x=>x.i==i).map(x=>x.p),(D.p||[]).filter(x=>x.i==i).map(x=>[x.p])).flat();
let tm=0;const follow=z=>{const l=[...sel];if(z&&l.length){const p=[].concat(...l.map(shape));if(p.length){const W=cv.clientWidth,H=cv.clientHeight,q=p.map(P),cx=(Math.min(...q.map(a=>a[0]))+Math.max(...q.map(a=>a[0])))/2,cy=(Math.min(...q.map(a=>a[1]))+Math.max(...q.map(a=>a[1])))/2;if(cx<30||cy<30||cx>W-30||cy>H-30){V.ox+=W/2-cx;V.oy+=H/2-cy}}}clearTimeout(tm);if($('follow').checked&&l.length)tm=setTimeout(()=>HD.send('zoom',{ids:l}),220)};
function pickId(i,add,z){const t=tabOf(i);if(!t){draw();return}const same=TB()&&(TB().k==t.k||TB().of==t.k)&&view.some(r=>r.i==i);if(!same){tab=t.k;sel.clear();rows(true)}if(add&&sel.has(i))sel.delete(i);else{if(!add)sel.clear();sel.add(i)}cur=anc=i;const n=view.findIndex(r=>r.i==i),s=$('sc');if(n*RH<s.scrollTop||(n+1)*RH+34>s.scrollTop+s.clientHeight)s.scrollTop=Math.max(0,n*RH-s.clientHeight/2+30);body();follow(z)}
const idx=i=>view.findIndex(r=>r.i==i),range=(a,b)=>{sel.clear();for(let k=Math.min(a,b);k<=Math.max(a,b);k++)sel.add(view[k].i)};let drag=false;
const setCell=(r,k,v)=>{const c=TB().cols.find(x=>x.k==k),l=view.filter(x=>(sel.has(r.i)?sel.has(x.i):x==r)&&!ro(x,c));if(!l.length)return;for(const x of l)x.c[k]=v;body();cmd('cell',{tab:TB().of||tab,ids:l.map(x=>x.i),k,v})};
$('tb').addEventListener('mousedown',e=>{const tr=e.target.closest('tr[data-i]');if(!tr||e.target.closest('.ed'))return;const ed=$('tb').querySelector('.ed');if(ed)ed.blur();const n=+tr.dataset.i,r=view[n],td=e.target.closest('td'),c=TB().cols.find(x=>x.k==td.dataset.c);e.preventDefault();$('sc').focus({preventScroll:true});hide();
 if(e.button==2){if(!sel.has(r.i)){sel.clear();sel.add(r.i);cur=anc=r.i;body()}last=[e.clientX,e.clientY];ctx(r.i,true);return}if(e.button)return;
 if(c.t=='ck'&&!e.shiftKey&&!e.ctrlKey){if(!ro(r,c)){if(!sel.has(r.i)){sel.clear();sel.add(r.i)}cur=r.i;setCell(r,c.k,!r.c[c.k])}return}
 const was=sel.has(r.i);if(e.shiftKey&&anc!=null&&idx(anc)>=0)range(idx(anc),n);else if(e.ctrlKey){was?sel.delete(r.i):sel.add(r.i);anc=r.i}else if(!(was&&c.e&&!ro(r,c))){sel.clear();sel.add(r.i);anc=r.i;drag=true}cur=r.i;body();follow(true);
 if(!e.shiftKey&&!e.ctrlKey&&c.e&&!ro(r,c)&&(c.o||e.detail==2)){drag=false;setTimeout(()=>edit(n,c.k))}});
$('tb').addEventListener('mouseover',e=>{if(!drag)return;if(!(e.buttons&1)){drag=false;return}const tr=e.target.closest('tr[data-i]');if(tr){range(idx(anc),+tr.dataset.i);cur=view[+tr.dataset.i].i;body()}});addEventListener('mouseup',()=>drag=false);
$('tb').addEventListener('click',e=>{if(e.target.type=='checkbox'){e.preventDefault();setTimeout(body)}});$('tb').addEventListener('contextmenu',e=>e.preventDefault());
$('hd').onclick=e=>{const k=e.target.dataset.all;if(!k)return;const c=TB().cols.find(x=>x.k==k),l=view.filter(r=>!ro(r,c)),v=!l.every(r=>r.c[k]);for(const r of l)r.c[k]=v;if(l.length)cmd('cell',{tab:TB().of||tab,ids:l.map(r=>r.i),k,v});setTimeout(body)};
function edit(n,k){const t=TB(),c=t.cols.find(x=>x.k==k),r=view[n],td=$('tb').querySelector(`tr[data-i="${n}"] td[data-c="${k}"]`);if(!td||ro(r,c))return;const o=c.o&&(typeof c.o=='string'?D[c.o]:c.o);let done=false;
 td.innerHTML=o?`<select class="ed">${opt(r.c[k]===''||r.c[k]==null?[['','Chọn']].concat(o):o,r.c[k])}</select>`:`<input class="ed" value="${esc(r.c[k])}" spellcheck="false">`;const x=td.firstChild;x.focus();if(o){try{x.showPicker()}catch(q){}}else x.select();
 const end=(save,nx)=>{if(done)return;done=true;let v=x.value.trim();if(save&&c.t=='num'){v=v.replace(',','.');if(v!==''&&!/^-?\d+(\.\d+)?$/.test(v)){say(c.h+': chỉ nhập số.',1);save=false}}if(save&&v!==String(r.c[k]??''))setCell(r,k,v);else body();if(nx){$('sc').focus();const m=n+1;if(m<view.length&&sel.size<2){sel.clear();sel.add(view[m].i);cur=anc=view[m].i;body()}}};
 x.onblur=()=>end(!0);if(o)x.onchange=()=>{end(!0);$('sc').focus()};x.onkeydown=e=>{e.stopPropagation();if(e.key=='Enter'){e.preventDefault();end(!0,1)}}}
$('sc').addEventListener('keydown',e=>{if(e.target!=$('sc')||!view.length||TB().list)return;const k=e.key,n=idx(cur);if(e.ctrlKey&&k.toLowerCase()=='a'){e.preventDefault();view.forEach(r=>sel.add(r.i));body()}
 else if(k==' '){e.preventDefault();const c=TB().cols.find(x=>x.t=='ck'),l=view.filter(r=>sel.has(r.i)&&c&&!ro(r,c));if(l.length)setCell(l[0],c.k,!l.every(r=>r.c[c.k]))}
 else if(k=='F2'||k=='Enter'){const c=TB().cols.find(x=>x.e&&n>=0&&!ro(view[n],x));if(c){e.preventDefault();edit(n,c.k)}}
 else if(k=='ArrowDown'||k=='ArrowUp'){e.preventDefault();const m=Math.max(0,Math.min(view.length-1,n+(k=='ArrowDown'?1:-1)));if(e.shiftKey&&anc!=null)range(idx(anc),m);else{sel.clear();sel.add(view[m].i);anc=view[m].i}cur=view[m].i;const s=$('sc');if((m+1)*RH+30>s.scrollTop+s.clientHeight)s.scrollTop=(m+1)*RH+32-s.clientHeight;if(m*RH<s.scrollTop)s.scrollTop=m*RH;body();follow(true)}});
$('acts').onclick=e=>{const b=e.target.closest('[data-a]');if(b)cmd('act',{a:b.dataset.a,tab,ids:view.filter(r=>sel.has(r.i)).map(r=>r.i)})};

/* ---------- Menu chuột phải, ô nhập nhanh ---------- */
const mn=$('menu'),hide=()=>{mn.style.display='none';ask1=null};
const place=()=>{mn.style.display='block';mn.style.left=Math.max(6,Math.min(last[0],innerWidth-mn.offsetWidth-8))+'px';mn.style.top=Math.max(6,Math.min(last[1],innerHeight-mn.offsetHeight-8))+'px'};
function ctx(i,row){if(!row)pickId(i,sel.has(i)&&sel.size>1);menu({i,h:'',m:[]});if(C.menu)HD.send('ctx',{i})}
function menu(m){const t=TB(),ck=t&&!t.list&&t.cols.find(c=>c.t=='ck'),own=sel.has(m.i)&&ck&&view.some(r=>r.i==m.i);mn.innerHTML=(m.h?`<div class="h">${esc(m.h)}</div>`:'')+m.m.map(x=>x=='-'?'<hr>':`<button data-m="${esc(x[0])}" class="${x[2]?'on':''}">${esc(x[1])}${x[2]?' (đang chọn)':''}</button>`).join('')+(own?(m.m.length?'<hr>':'')+`<button data-t="1">Tích ${sel.size} dòng đang chọn</button><button data-t="0">Bỏ tích ${sel.size} dòng đang chọn</button><button data-t="a">Chọn tất cả dòng (Ctrl + A)</button>`:'');ask1=m.i;if(mn.innerHTML)place();else hide()}
mn.onclick=e=>{const b=e.target.closest('button');if(!b||b.type=='submit'&&b.form)return;const i=ask1;if(b.dataset.m!=null){hide();cmd('menu',{i,a:b.dataset.m,ids:[...sel]});return}hide();if(b.dataset.t=='a'){view.forEach(r=>sel.add(r.i));body();return}const c=TB().cols.find(x=>x.t=='ck'),r=view.find(x=>sel.has(x.i)&&!ro(x,c));if(r)setCell(r,c.k,b.dataset.t=='1')};
document.addEventListener('mousedown',e=>{if(!mn.contains(e.target))hide()},true);
HD.on('menu',menu);HD.on('input',m=>{mn.innerHTML=`<div class="h">${esc(m.h)}</div><form><input class="in" inputmode="decimal" value="${esc(m.v)}"><span>${esc(m.u)}</span><button class="btn pri" type="submit">Đặt</button></form>`;place();const f=mn.querySelector('form'),x=f.querySelector('input');x.focus();x.select();f.onsubmit=e=>{e.preventDefault();const v=x.value.replace(/\s/g,'').replace(',','.');if(!/^-?\d+(\.\d+)?$/.test(v)){x.select();return}hide();cmd('ans',{a:m.a,v})}});

/* ---------- Đầu, chân cửa sổ ---------- */
function foot(){const n=D&&D.need||[],s=$('st');$('tot').innerHTML=D?(D.sum||[]).map(x=>`<span><b>${esc(x[0])}</b> ${esc(x[1])}</span>`).join(''):'';$('build').textContent=busy&&C.now?C.now:C.build||'';$('build').disabled=busy||!D||n.length>0;$('build').title=n.length?n[0].t:'';if(!busy&&n.length){s.className='er';s.innerHTML=`<button data-go="1">${esc(n[0].t)}</button>${n.length>1?` <span style="color:var(--text2)">rồi còn ${n.length-1} việc nữa</span>`:''}`}}
$('st').onclick=e=>{if(e.target.dataset.go)go(D.need[0].go||{})};
$('build').onclick=()=>{C.now='Đang dựng';cmd('build',{},'Đang dựng trong Revit')};
$('scans').onclick=e=>{const b=e.target.closest('[data-q]');if(b)cmd('scan',{how:b.dataset.q},b.dataset.w)};$('em').onclick=e=>{const b=e.target.closest('[data-q]');if(b)cmd('scan',{how:b.dataset.q},b.dataset.w)};
$('extra').onclick=e=>{const b=e.target.closest('[data-x]');if(b)cmd('do',{a:b.dataset.x})};
$('cad').onchange=()=>cmd('cad',{v:$('cad').value});$('pickcad').onclick=()=>cmd('pickcad',{},'Bấm vào bản vẽ CAD Link trên màn hình Revit');
$('follow').onchange=()=>HD.remember('theo',$('follow').checked?1:0);
const ben=()=>$('duo').classList.contains('h'),xep=h=>{$('duo').classList.toggle('h',h);$('side2').textContent=h?'Bảng xuống dưới':'Bảng sang phải';$('low').style.height=(+HD.mem('cao_'+C.tool,0)||270)+'px';$('low').style.width=Math.min(+HD.mem('rong_'+C.tool,0)||Math.round($('duo').clientWidth*.54),$('duo').clientWidth-240)+'px'};
{let s=null;const L=$('low');$('split').onmousedown=e=>{e.preventDefault();s=[e.clientX,e.clientY,L.offsetWidth,L.offsetHeight]};addEventListener('mousemove',e=>{if(!s)return;if(ben())L.style.width=Math.max(300,Math.min($('duo').clientWidth-240,s[2]+s[0]-e.clientX))+'px';else L.style.height=Math.max(100,Math.min($('duo').clientHeight-150,s[3]+s[1]-e.clientY))+'px'});addEventListener('mouseup',()=>{if(s){s=null;HD.remember((ben()?'rong_':'cao_')+C.tool,ben()?L.offsetWidth:L.offsetHeight);fit()}})}
$('side2').onclick=()=>{const h=!ben();HD.remember('ben_'+C.tool,h?1:0);xep(h);requestAnimationFrame(()=>fit())};
const WAIT={all:'Đang đọc bản vẽ CAD',box:'Kéo khung trên View Revit',pick:'Bấm vào một nét ống trên View Revit',re:'Đang đọc lại file DWG'};
function head(){const s=C.scans||[];$('scans').innerHTML=s.map((x,i)=>`<button class="btn${!D&&!i?' pri':''}" data-q="${x[0]}" data-w="${WAIT[x[0]]}" title="${esc(x[2]||'')}">${esc(x[1])}</button>`).join('');$('extra').innerHTML=(C.extra||[]).map(x=>`<button class="btn" data-x="${x[0]}" title="${esc(x[2]||'')}">${esc(x[1])}</button>`).join('');
 $('em').hidden=!!D;$('em').innerHTML=D?'':`<p>${esc(C.none||'')}</p>`+(C.cads.length&&s.length?`<button class="btn pri" data-q="${s[0][0]}" data-w="${WAIT.all}">${esc(s[0][1])}</button>`:'')}
HD.on('cfg',m=>{const nt=C.tool!=m.tool;C=m;if(nt){D=null;tab='';sel.clear();mode=(m.modes[0]||{}).k;subv={};col=HD.mem('mau_'+m.tool,(m.colors&&m.colors[0]||[''])[0]);d3=m.d3?+HD.mem('d3_'+m.tool,0):0;xep(HD.mem('ben_'+m.tool,m.ben?'1':'0')=='1')}
 const c=document.querySelector('.crumb');c.innerHTML=`<b>HDTOOL</b> / ${esc(m.nhom)} / <b>${esc(m.ten)}</b>`;document.title=m.ten;$('cad').innerHTML=opt(m.cads.length?m.cads:[['','Chưa có CAD Link trong View']],m.cad);$('cad').disabled=!m.cads.length;$('follow').checked=HD.mem('theo','1')=='1';side();head();bars();rows();foot();if(m.msg!=null&&!(D&&D.need.length))say(m.msg,m.er);draw()});
HD.on('data',m=>{const first=!D||m.fit;{const o=D;D=m.none?null:m;if(D&&!D.bg&&o)D.bg=o.bg}if(D&&!D.tabs.some(t=>t.k==tab)){tab=D.tabs[0].k;first&&($('sc').scrollTop=0)}if(D&&m.tab){tab=m.tab;sel.clear()}lock(false);C.now='';say(m.msg||'',m.er);head();bars();rows(first);foot();if(first)requestAnimationFrame(()=>fit());draw()});
HD.on('msg',m=>{lock(false);C.now='';foot();if(m.er||!(D&&D.need.length))say(m.m,m.er)});HD.on('sel',m=>{const add=m.ids.slice(1);pickId(m.ids[0]);add.forEach(i=>sel.add(i));body();follow(true)});HD.on('confirm',m=>{lock(false);C.now='';say('');foot();HD.ask(m.h,m.p,m.y,()=>cmd('build',{again:1},'Đang dựng trong Revit'))});HD.on('field',m=>{const f=fields[m.k];if(f){Object.assign(f,m);side()}});
HD.on('busy',m=>{lock(true);say(m.m)});
