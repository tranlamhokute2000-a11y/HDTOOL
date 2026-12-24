/* Trang Dựng Cửa Kính. Chia đố, đặt cửa tính ngay trên trang; C# đọc loại trong dự án, lấy vị trí và dựng. C# gửi: data, pos, built, msg. */
let D={},S={},X=[],Z=[],doors={},span={},types=[],place=0,host=0,level=true,busy=true,ready=false,past=[],vis=[],marks=new Set(),last=false;
const R=Math.round,num=s=>{s=String(s).trim().replace(',','.');return s&&isFinite(s)?+s:NaN},say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)},dbl=n=>{n=(n||'').toUpperCase();return['DOUBLE','2 CÁNH','HAI CÁNH','DBL'].some(x=>n.includes(x))};
const F=['L','H','B','UM','UV','VM','VV'],mem=(k,v)=>HD.send('luu',{k,v:String(v)}),sp=k=>doors[k]!=null&&span[k]?2:1,key=(i,j)=>i+','+j,ij=k=>k.split(',').map(Number);

/* Chia đố: 0 khoảng cách cố định, 1 số ô đều, 2 danh sách vị trí. Trả về cả 0 và tổng */
function lines(m,t,T){let v=[];if(m==0){const s=num(t);if(s>=50)for(let x=s;x<T-1&&v.length<500;x+=s)v.push(x)}else if(m==1){const k=R(num(t));if(k>1&&k<=500)for(let i=1;i<k;i++)v.push(T*i/k)}else v=t.split(/[;,\s]+/).map(num).filter(x=>x>1&&x<T-1).sort((a,b)=>a-b);
 const r=[0];for(const x of v)if(x-r[r.length-1]>1)r.push(x);if(T-r[r.length-1]<=1&&r.length>1)r.pop();r.push(T);return r}
const size=()=>{const L=num($('L').value),H=num($('H').value),B=num($('B').value);return{L,H,B,okL:L>=300&&L<=300000,okH:H>=300&&H<=100000,okB:!isNaN(B)}};
const HINT={0:'Khoảng cách giữa các đố, mm. Phần lẻ dồn vào ô cuối.',1:'Số ô, tự chia đều.'};
const snap=()=>JSON.stringify([F.map(k=>$(k).value),doors,span]);let now='';
function keep(){const s=snap();if(s==now)return;if(now)past.push(now);if(past.length>100)past.shift();now=s;for(const k of F)if(S[k]!=$(k).value){S[k]=$(k).value;mem(k,S[k])}mem('DOORS',Object.entries(doors).map(([k,v])=>k+'>'+v).join(';;'));mem('SPANS',Object.keys(span).filter(k=>span[k]&&doors[k]!=null).join(';'))}
function undo(){if(!past.length||busy)return;const[f,d,s]=JSON.parse(past.pop());F.forEach((k,i)=>$(k).value=f[i]);doors=d;span=s;now='';calc();now=snap();say('Đã hoàn tác.')}
function calc(){const s=size();for(const[k,o]of[['L',s.okL],['H',s.okH],['B',s.okB]])$(k).classList.toggle('er',!o);X=s.okL&&s.okH?lines(+$('UM').value,$('UV').value,s.L):[];Z=s.okL&&s.okH?lines(+$('VM').value,$('VV').value,s.H):[];
 $('uh').textContent=HINT[$('UM').value]||'Vị trí đố tính từ đầu vách, cách nhau dấu ; (1200; 2400).';$('vh').textContent=HINT[$('VM').value]||'Cao độ đố tính từ chân vách, cách nhau dấu ; (2400 là đỉnh cửa).';
 if(X.length)for(const k of Object.keys(doors)){const[i,j]=ij(k);if(i+sp(k)>X.length-1||j>=Z.length-1){delete doors[k];delete span[k]}}else return draw(),info();
 for(const k of Object.keys(span))if(doors[k]==null)delete span[k];keep();table();draw();info()}
function info(){const s=size(),nc=X.length-1,nr=Z.length-1,n=Object.keys(doors).length,nar=[];for(let i=0;i<nc;i++)if(X[i+1]-X[i]<300)nar.push('cột '+(i+1));for(let j=0;j<nr;j++)if(Z[j+1]-Z[j]<300)nar.push('hàng '+(j+1));
 const ok=nc>0,long=place==2&&s.L>host+1;let t=!ok?'Chiều dài, chiều cao phải từ 300 mm.':`${nc} cột x ${nr} hàng, ${n} cửa đi.`;if(ok&&long)t+=` Vách dài hơn tường đã chọn (${R(host)} mm).`;else if(ok&&nar.length)t+=' Ô hẹp hơn 300 mm: '+nar.join(', ')+'.';else if(ok&&$('UM').value=='0'&&nc>1&&Math.abs(X[nc]-X[nc-1]-X[1])>1)t+=` Ô lẻ cuối ${R(X[nc]-X[nc-1])} mm.`;if(ok&&!place)t+=' Chưa chọn vị trí đặt.';
 $('tot').textContent=t;$('tot').classList.toggle('wn',!ok||long||nar.length>0);$('go').disabled=busy||!ok||!s.okB||!place||long||!D.cwt||!D.cwt.length||!level;$('undo').disabled=busy||!past.length;$('sel').disabled=busy||!last;for(const b of['p2','pw','rfa'])$(b).disabled=busy;
 $('dc').textContent=n?(marks.size>1?`Đang chọn ${marks.size} trong ${n} cửa. Đổi loại:`:'Đổi loại cho cửa đang chọn:'):'Chưa có cửa. Bấm vào ô trên hình để đặt.';$('chg').disabled=$('del').disabled=!marks.size||busy;const c=[...marks].map(k=>doors[k]);$('chg').value=c.length&&c.every(x=>x==c[0])?c[0]:''}
const lock=v=>{busy=v;document.body.classList.toggle('busy',v);g.lock(v);info()};

/* Bảng cửa */
const g=HD.grid({scroll:$('sc'),body:$('tb'),head:$('ha'),cols:6,can:()=>false,empty:()=>'Chưa đặt cửa nào.',row:r=>`<td>${r.col}</td><td>${r.j+1}</td><td>${r.w} x ${r.h}</td><td>${HD.esc(doors[r.k])}</td><td class="${r.note?'warn':''}">${r.note||'Đạt'}</td>`,
 change:()=>{const m=new Set([...$('tb').children].map((t,i)=>t.classList.contains('sel')&&vis[i]?vis[i].k:null).filter(Boolean));if([...m].join()!=[...marks].join()){marks=m;draw();info()}}});
const RW={}; // giữ đúng đối tượng dòng để vùng chọn không mất khi vẽ lại
function table(){vis=Object.keys(doors).map(k=>{const[i,j]=ij(k),n=sp(k),d=dbl(doors[k]),w=X[i+n]-X[i];return RW[k]=Object.assign(RW[k]||{},{k,i,j,w:R(w),h:R(Z[j+1]-Z[j]),col:n==2?`${i+1} và ${i+2}`:i+1,note:j>0?'Ô không sát sàn':n==2&&!d?'Gộp 2 ô nhưng cửa 1 cánh':d&&w<1200?'Cửa 2 cánh hẹp hơn 1200 mm':!d&&w<700?'Ô hẹp hơn 700 mm':''})}).sort((a,b)=>a.j-b.j||a.i-b.i);g.show(vis,true)}
$('chg').onchange=()=>{const v=$('chg').value;if(v){for(const k of marks)doors[k]=v;calc()}};$('del').onclick=()=>{for(const k of marks){delete doors[k];delete span[k]}calc()};$('sc').addEventListener('keydown',e=>{if(e.key=='Delete'&&marks.size&&!busy){e.preventDefault();$('del').click()}});

/* Mặt đứng */
let sc=1,ox=0,oy=0,hov=null,drag=null,raf=0,mouse=[0,0];
const px=x=>ox+x*sc,pz=z=>oy-z*sc,own=(i,j)=>{const a=key(i,j),b=key(i-1,j);return doors[a]!=null?a:i>0&&doors[b]!=null&&sp(b)==2?b:null};
const pm=()=>+S.PLACE||0;
/* Vùng sẽ đặt hoặc bỏ khi bấm vào ô i, j */
function target(i,j){const o=own(i,j);if(o){const[a]=ij(o);return{i:a,j,n:sp(o),ex:o}}if(pm()==2){const a=i+1>=X.length-1?i-1:i;if(a>=0){if(own(a,j)||own(a+1,j))return{i,j,n:1,no:true};return{i:a,j,n:2}}}return{i,j,n:1}}
function draw(){const w=$('pic').clientWidth,h=$('pic').clientHeight;$('sv').setAttribute('viewBox',`0 0 ${w} ${h}`);if(X.length<2){$('sv').innerHTML=`<text x="${w/2}" y="${h/2}" fill="#CBD5E1" font-size="13" text-anchor="middle">Nhập chiều dài, chiều cao từ 300 mm.</text>`;return}
 const L=X[X.length-1],H=Z[Z.length-1];sc=Math.min(Math.max(50,w-156)/L,Math.max(50,h-122)/H);ox=110+(w-156-L*sc)/2;oy=26+(h-122-H*sc)/2+H*sc;const m=Math.max(3,50*sc),f=v=>v.toFixed(1);let o='<defs><pattern id="hk" width="16" height="16" patternUnits="userSpaceOnUse" patternTransform="rotate(35)"><path d="M0 0V16" stroke="#2F5D74" stroke-width="1.6"/></pattern><pattern id="hd" width="16" height="16" patternUnits="userSpaceOnUse" patternTransform="rotate(35)"><path d="M0 0V16" stroke="#7C5A14" stroke-width="1.6"/></pattern></defs>';
 const box=(a,j,n,s)=>`<rect x="${f(px(X[a]))}" y="${f(pz(Z[j+1]))}" width="${f((X[a+n]-X[a])*sc)}" height="${f((Z[j+1]-Z[j])*sc)}" ${s}/>`;
 o+=`<path d="M${px(0)-28} ${oy}H${px(L)+34}" stroke="#94A3B8" stroke-width="1.5"/><text x="${px(L)+9}" y="${oy-6}" fill="#94A3B8" font-size="11">Level</text>`;
 for(let i=0;i<X.length-1;i++)for(let j=0;j<Z.length-1;j++){const k=key(i,j);if(own(i,j)&&own(i,j)!=k)continue;const d=doors[k],n=sp(k),a=px(X[i]),b=px(X[i+n]),t=pz(Z[j+1]),c=pz(Z[j]),y=(t+c)/2,x=(a+b)/2;o+=box(i,j,n,`fill="${d!=null?'#3B2F12':'#22324A'}"`)+box(i,j,n,`fill="url(#${d!=null?'hd':'hk'})"`);
  if(d!=null){const two=dbl(d),T=two?(n==2&&b-a>150?'Cửa 2 cánh, gộp 2 ô':'Cửa 2 cánh'):'Cửa 1 cánh';o+=`<path d="${two?`M${x} ${t}L${a} ${y}L${x} ${c}M${x} ${t}L${b} ${y}L${x} ${c}`:`M${b} ${t}L${a} ${y}L${b} ${c}`}" fill="none" stroke="#FBBF24" stroke-width="1.4" stroke-dasharray="6 4"/>`;if(b-a>T.length*6.3)o+=`<text x="${x}" y="${t+m/2+16}" fill="#FDE68A" font-size="12" text-anchor="middle" paint-order="stroke" stroke="#3B2F12" stroke-width="4">${T}</text>`}
  if(marks.has(k))o+=box(i,j,n,'fill="none" stroke="#34D399" stroke-width="3" class="mk"')}
 let q='';for(let c=0;c<X.length;c++)for(let j=0;j<Z.length-1;j++)if(!(c>0&&doors[key(c-1,j)]!=null&&sp(key(c-1,j))==2))q+=`M${f(px(X[c])-m/2)} ${f(pz(Z[j+1])-m/2)}h${f(m)}V${f(pz(Z[j])+m/2)}h${f(-m)}z`;for(const z of Z)q+=`M${f(px(0)-m/2)} ${f(pz(z)-m/2)}H${f(px(L)+m/2)}v${f(m)}H${f(px(0)-m/2)}z`;o+=`<path d="${q}" fill="#CBD5E1"/>`;
 const y1=oy+30,y2=oy+62,x1=px(0)-36,x2=px(0)-72,tk=(x,y)=>`M${f(x-4)} ${f(y+4)}l8 -8`;let e=`M${px(0)} ${y1}H${px(L)}M${px(0)} ${y2}H${px(L)}M${x1} ${oy}V${pz(H)}M${x2} ${oy}V${pz(H)}`;for(const x of X)e+=tk(px(x),y1);for(const z of Z)e+=tk(x1,pz(z));e+=tk(px(0),y2)+tk(px(L),y2)+tk(x2,oy)+tk(x2,pz(H));o+=`<path d="${e}" stroke="#94A3B8" fill="none"/>`;
 const dm=(k,i,v,x,y,vert,len)=>{const s=String(R(v)),big=k==1||k==3,fit=len>s.length*7+4;o+=`<g class="dm" data-k="${k}" data-i="${i}" data-v="${R(v)}"><rect x="${f(vert?x-19:x-len/2+2)}" y="${f(vert?y-len/2+2:y-19)}" width="${f(vert?24:Math.max(6,len-4))}" height="${f(vert?Math.max(6,len-4):24)}" rx="4"/>${fit?`<text transform="translate(${f(vert?x-5:x)} ${f(vert?y:y-5)})${vert?' rotate(-90)':''}" text-anchor="middle" font-size="${big?13:12}"${big?' font-weight="600"':''}>${s}</text>`:''}</g>`};
 for(let i=0;i<X.length-1;i++)dm(0,i,X[i+1]-X[i],px((X[i]+X[i+1])/2),y1,false,(X[i+1]-X[i])*sc);dm(1,0,L,px(L/2),y2,false,L*sc);for(let j=0;j<Z.length-1;j++)dm(2,j,Z[j+1]-Z[j],x1,pz((Z[j]+Z[j+1])/2),true,(Z[j+1]-Z[j])*sc);dm(3,0,H,x2,pz(H/2),true,H*sc);
 $('sv').innerHTML='<style>.dm rect{fill:transparent}.dm text{fill:#E2E8F0;pointer-events:none}.dm{cursor:text}.dm:hover rect{fill:#3730A3}</style>'+o+'<g id="ov" pointer-events="none"></g>';over()}

/* Trỏ chuột: đố, ô, kích thước */
const at=e=>{const b=$('pic').getBoundingClientRect();return[e.clientX-b.left,e.clientY-b.top]};
function hit(x,y){const L=X[X.length-1],H=Z[Z.length-1],t=Math.max(5,25*sc+3);if(!(L>0)||x<px(0)-t||x>px(L)+t||y<pz(H)-t||y>oy+t)return null;let b=null,d=t;for(let k=1;k<X.length-1;k++){const v=Math.abs(x-px(X[k]));if(v<=d){d=v;b={u:true,k}}}for(let k=1;k<Z.length-1;k++){const v=Math.abs(y-pz(Z[k]));if(v<d){d=v;b={u:false,k}}}if(b)return b;
 const mx=(x-ox)/sc,mz=(oy-y)/sc,i=X.findIndex((v,n)=>n<X.length-1&&mx>=v&&mx<=X[n+1]),j=Z.findIndex((v,n)=>n<Z.length-1&&mz>=v&&mz<=Z[n+1]);return i>=0&&j>=0?{i,j}:null}
function over(){const o=$('ov'),T=$('tip');if(!o)return;let h='',t='';const v=drag||hov;$('pic').style.cursor=!v?'':v.k!=null?(v.u?'ew-resize':'ns-resize'):'pointer';
 if(v&&v.k!=null){const p=v.u?X:Z,c=v.pos!=null?v.pos:p[v.k],L=X[X.length-1],H=Z[Z.length-1];h=v.u?`<path d="M${px(c)} ${pz(H)-6}V${oy+6}" stroke="#FB923C" stroke-width="${drag?2:Math.max(4,50*sc)}"${drag?' stroke-dasharray="6 4"':''}/>`:`<path d="M${px(0)-6} ${pz(c)}H${px(L)+6}" stroke="#FB923C" stroke-width="${drag?2:Math.max(4,50*sc)}"${drag?' stroke-dasharray="6 4"':''}/>`;t=`<b>${v.u?`Đố đứng ${v.k}, cách đầu vách ${R(c)} mm`:`Đố ngang ${v.k}, cao ${R(c)} mm`}</b><i>Hai bên: ${R(c-p[v.k-1])} và ${R(p[v.k+1]-c)} mm</i>${drag?'Thả chuột để dời, làm tròn 10 mm':'Kéo để dời. Bấm phải để xóa.'}`}
 else if(v){const a=target(v.i,v.j),d=a.ex&&doors[a.ex];h=`<rect x="${px(X[a.i])+1}" y="${pz(Z[a.j+1])+1}" width="${(X[a.i+a.n]-X[a.i])*sc-2}" height="${(Z[a.j+1]-Z[a.j])*sc-2}" fill="${a.no?'rgba(248,113,113,.28)':'rgba(129,140,248,.35)'}" stroke="${a.no?'#F87171':'#A5B4FC'}" stroke-width="2"/>`;
  t=`<b>Cột ${a.n==2?`${a.i+1} và ${a.i+2}`:a.i+1}, hàng ${a.j+1}: ${R(X[a.i+a.n]-X[a.i])} x ${R(Z[a.j+1]-Z[a.j])} mm</b><i>${d?HD.esc(d):a.no?'Không gộp được, ô bên cạnh đã có cửa':'Kính'}</i>${d?'Bấm để bỏ cửa. Bấm phải để đổi loại, tách, thêm đố.':'Bấm để đặt cửa. Bấm phải để thêm đố.'}`}
 o.innerHTML=h;T.hidden=!t||!$('mn').hidden||!$('ed').hidden;if(!T.hidden){if(T.dataset.h!=t){T.innerHTML=t;T.dataset.h=t}const w=$('pic').clientWidth,H=$('pic').clientHeight;let x=mouse[0]+16,y=mouse[1]+16;if(x+T.offsetWidth>w-4)x=Math.max(4,mouse[0]-T.offsetWidth-10);if(y+T.offsetHeight>H-4)y=Math.max(4,mouse[1]-T.offsetHeight-10);T.style.left=x+'px';T.style.top=y+'px'}}
$('pic').addEventListener('mousemove',e=>{if(drag||busy)return;mouse=at(e);hov=e.target.closest('.dm,#ed')?null:hit(...mouse);cancelAnimationFrame(raf);raf=requestAnimationFrame(over)});$('pic').addEventListener('mouseleave',()=>{if(!drag){hov=null;over()}});
$('pic').addEventListener('mousedown',e=>{if(e.target==$('ed'))return;if(!$('ed').hidden)commit(true);if(e.button||busy)return;mouse=at(e);const d=e.target.closest('.dm');e.preventDefault();if(d){dim(d);return}const h=hit(...mouse);if(!h)return;if(h.k!=null){drag=h;over()}else click(h.i,h.j)});
addEventListener('mousemove',e=>{if(!drag)return;mouse=at(e);const p=drag.u?X:Z,v=R((drag.u?(mouse[0]-ox)/sc:(oy-mouse[1])/sc)/10)*10;drag.pos=Math.max(p[drag.k-1]+50,Math.min(p[drag.k+1]-50,v));over()});
addEventListener('mouseup',()=>{if(!drag)return;const d=drag;drag=null;hov=null;const p=[...(d.u?X:Z)];if(d.pos!=null&&Math.abs(d.pos-p[d.k])>=1){p[d.k]=d.pos;setL(d.u,p);say(`Đã dời ${d.u?'đố đứng':'đố ngang'} ${d.k} tới ${R(d.pos)} mm.`)}else over()});

/* Đặt cửa, gộp, đổi loại */
const pick=two=>{const v=S[two?'DOOR2':'DOOR'];return types.includes(v)?v:types.find(t=>dbl(t)==two)||types[0]||null};
const none=()=>say('Dự án chưa có cửa Curtain Wall. Bấm Nạp cửa .rfa.',true);
function click(i,j){const t=target(i,j);if(t.ex){delete doors[t.ex];delete span[t.ex]}else if(t.no)return say('Ô bên cạnh đã có cửa nên không gộp 2 ô được.',true);else{const d=pick(pm()>0);if(!d)return none();const k=key(t.i,j);doors[k]=d;if(t.n==2)span[k]=1;else delete span[k]}say('');calc();over()}
/* Ghi vị trí đố vào ô nhập, chuyển sang kiểu danh sách */
function setL(u,p){$(u?'UM':'VM').value='2';$(u?'UV':'VV').value=p.slice(1,-1).map(R).join('; ');calc()}
const remap=(u,f)=>{const d={},s={};for(const k of Object.keys(doors)){const[i,j]=ij(k),n=sp(k),r=f(u?i:j,u?n:1);if(!r)continue;const q=u?key(r[0],j):key(i,r[0]);d[q]=doors[k];if((u?r[1]:n)>1)s[q]=1}doors=d;span=s};
function addM(u,pos){const p=[...(u?X:Z)],c=p.findIndex((v,n)=>n<p.length-1&&pos>v&&pos<p[n+1]);if(c<0)return say('Vị trí đố nằm ngoài vách.',true);if(pos-p[c]<50||p[c+1]-pos<50)return say('Đố mới phải cách đố cũ từ 50 mm.',true);p.splice(c+1,0,pos);remap(u,(a,s)=>c>=a&&c<a+s?null:[a>c?a+1:a,s]);setL(u,p);say(`Đã thêm ${u?'đố đứng cách đầu vách':'đố ngang cao'} ${R(pos)} mm.`)}
function delM(u,k){const p=[...(u?X:Z)];if(k<=0||k>=p.length-1)return;const v=p[k];p.splice(k,1);remap(u,(a,s)=>s==2&&a==k-1?[k-1,1]:a<=k&&a+s-1>=k-1?null:[a>k?a-1:a,s]);setL(u,p);say(`Đã xóa ${u?'đố đứng tại':'đố ngang cao'} ${R(v)} mm.`)}

/* Bấm kích thước để nhập số */
let de=null;
function dim(d){const b=d.querySelector('rect').getBBox(),w=$('pic').clientWidth,h=$('pic').clientHeight;de={k:+d.dataset.k,i:+d.dataset.i};const e=$('ed');e.hidden=false;e.value=d.dataset.v;e.style.left=Math.max(2,Math.min(w-94,b.x+b.width/2-46))+'px';e.style.top=Math.max(2,Math.min(h-34,b.y+b.height/2-16))+'px';e.focus();e.select();hov=null;over()}
function commit(ok){const e=$('ed');if(e.hidden)return;e.hidden=true;const v=num(e.value),{k,i}=de;if(!ok)return;const u=k<2;if(k%2){if(!(v>=300))return say('Chiều dài, chiều cao phải từ 300 mm.',true);$(u?'L':'H').value=R(v);say('');return calc()}
 const p=[...(u?X:Z)],n=p.length-1;if(!(v>=50))return say('Kích thước ô phải từ 50 mm.',true);if(n==1){if(v<300)return say('Chiều dài, chiều cao phải từ 300 mm.',true);$(u?'L':'H').value=R(v);return calc()}const d=v-(p[i+1]-p[i]);if(Math.abs(d)<.5)return;const far='Ô kế bên còn dưới 50 mm nên không đổi được. Sửa tổng chiều dài, cao trước.';
 if(i<n-1){if(p[i+2]-p[i+1]-d<50)return say(far,true);p[i+1]+=d}else{if(p[i]-d-p[i-1]<50)return say(far,true);p[i]-=d}setL(u,p);say(`${u?'Rộng ô':'Cao hàng'} ${i+1} là ${R(v)} mm, ${i<n-1?'ô kế tiếp':'ô trước'} tự bù.`)}
$('ed').onkeydown=e=>{e.stopPropagation();if(e.key=='Enter'){e.preventDefault();commit(true)}};$('ed').onblur=()=>commit(true);

/* Bảng chọn chuột phải */
const mn=$('mn'),shut=()=>{mn.hidden=true};let acts=[];
$('pic').addEventListener('contextmenu',e=>{e.preventDefault();if(busy||e.target.closest('.dm,#ed'))return;mouse=at(e);const h=hit(...mouse);if(!h)return;acts=[];let o='';const A=(t,f,on)=>{acts.push(f);o+=`<button role="menuitem"${on?' class="on"':''}>${HD.esc(t)}</button>`};
 if(h.k!=null){o+=`<div>${h.u?'Đố đứng':'Đố ngang'} ${h.k}</div>`;A('Xóa đố này',()=>delM(h.u,h.k))}
 else{const{i,j}=h,w=own(i,j),cur=w&&doors[w],nc=X.length-1;o+=`<div>Cột ${i+1}, hàng ${j+1}</div>`;for(const t of types)A(t,()=>{doors[w||key(i,j)]=t;calc()},t==cur);if(!types.length)o+='<div>Dự án chưa có cửa Curtain Wall</div>';if(cur!=null)A('Bỏ cửa, để kính',()=>{delete doors[w];delete span[w];calc()});o+='<hr>';
  const mg=a=>()=>{const d=cur!=null&&dbl(cur)?cur:pick(true);if(!d)return none();if(w){delete doors[w];delete span[w]}const k=key(a,j);doors[k]=d;span[k]=1;calc()};
  if(w&&sp(w)==2)A('Tách cửa về 1 ô',()=>{delete span[w];calc()});else{if(i>0&&!own(i-1,j))A('Cửa 2 cánh gộp với ô bên trái',mg(i-1));if(i+1<nc&&!own(i+1,j))A('Cửa 2 cánh gộp với ô bên phải',mg(i))}
  const mx=R((mouse[0]-ox)/sc/10)*10,mz=R((oy-mouse[1])/sc/10)*10;o+='<hr>';A(`Thêm đố đứng tại đây (${mx} mm)`,()=>addM(true,mx));A(`Thêm đố ngang tại đây (cao ${mz} mm)`,()=>addM(false,mz));A('Chia đôi ô theo chiều rộng',()=>addM(true,R((X[i]+X[i+1])/20)*10));A('Chia đôi ô theo chiều cao',()=>addM(false,R((Z[j]+Z[j+1])/20)*10))}
 mn.innerHTML=o;mn.hidden=false;mn.style.left=Math.max(4,Math.min(e.clientX,innerWidth-mn.offsetWidth-8))+'px';mn.style.top=Math.max(4,Math.min(e.clientY,innerHeight-mn.offsetHeight-8))+'px';over()});
mn.onclick=e=>{const b=e.target.closest('button');if(!b)return;const f=acts[[...mn.querySelectorAll('button')].indexOf(b)];shut();f()};document.addEventListener('mousedown',e=>{if(!mn.contains(e.target))shut()},true);

/* Nhập liệu */
let ti=0;for(const k of['L','H','B','UV','VV'])$(k).oninput=()=>{clearTimeout(ti);ti=setTimeout(calc,120)};
$('UM').onchange=()=>{$('UV').value=['1200','6','1200; 2400; 3600'][$('UM').value];calc()};$('VM').onchange=()=>{$('VV').value=['1100','3','2400'][$('VM').value];calc()};
const DEF=[['cwt','CWT'],['mul','MUL']];for(const[i,k]of DEF)$(i).onchange=()=>{S[k]=$(i).value;mem(k,S[k])};
const mode=()=>{$('pl').querySelectorAll('button').forEach(b=>b.classList.toggle('on',+b.dataset.v==pm()));$('door').value=pick(pm()>0)||'';$('door').disabled=!types.length};
$('pl').onclick=e=>{const v=e.target.dataset.v;if(v==null)return;S.PLACE=v;mem('PLACE',v);mode();if(+v&&ready&&!busy&&!types.some(dbl)){lock(true);say('Đang tìm cửa 2 cánh');HD.send('rfa',{d:'1'})}};
$('door').onchange=()=>{const k=pm()>0?'DOOR2':'DOOR';S[k]=$('door').value;mem(k,S[k])};$('len2').onchange=()=>{S.LEN2=$('len2').checked?'1':'0';mem('LEN2',S.LEN2)};
const run=(t,m,o)=>{if(busy)return;lock(true);say(m);HD.send(t,o)};
$('rfa').onclick=()=>run('rfa','Đang tìm cửa trong thư viện Revit',{d:''});$('p2').onclick=()=>run('pick2','Bấm 2 điểm trên mặt bằng trong Revit. ESC để thôi.');$('pw').onclick=()=>run('wall','Bấm vào tường trong Revit. ESC để thôi.');$('sel').onclick=()=>run('sel','Đang chọn vách');$('undo').onclick=undo;
$('go').onclick=()=>{calc();if($('go').disabled)return;const s=size();run('build','Đang dựng vách kính trong Revit',{L:s.L,H:s.H,B:s.B,xs:X,zs:Z,cwt:$('cwt').value,mul:$('mul').value,doors:Object.keys(doors).map(k=>({k,n:doors[k],s:sp(k)}))})};
addEventListener('keydown',e=>{if(e.ctrlKey&&e.key.toLowerCase()=='z'&&e.target.tagName!='INPUT'){e.preventDefault();undo()}});new ResizeObserver(()=>{if(ready)draw()}).observe($('pic'));

const opts=(id,l,v,e)=>{$(id).innerHTML=(e?`<option value="" hidden>${e}</option>`:'')+l.map(x=>`<option>${HD.esc(x)}</option>`).join('');if(l.includes(v))$(id).value=v;else if(e)$(id).value=''};
HD.on('data',m=>{D=m;types=m.door;if(m.cfg){S=m.cfg;for(const k of F)$(k).value=S[k];$('len2').checked=S.LEN2=='1';doors={};span={};for(const p of(S.DOORS||'').split(';;')){const i=p.indexOf('>');if(i>0&&/^\d+,\d+$/.test(p.slice(0,i)))doors[p.slice(0,i)]=p.slice(i+1)}for(const k of(S.SPANS||'').split(';'))if(doors[k]!=null)span[k]=1;past=[];now='';marks=new Set()}
 for(const k of Object.keys(doors))if(!types.includes(doors[k])){const d=pick(!!span[k]||dbl(doors[k]));if(d)doors[k]=d;else{delete doors[k];delete span[k]}} // loại cửa nhớ lại không còn trong dự án
 if(m.two){const d=types.find(dbl);if(d){S.DOOR2=d;mem('DOOR2',d)}}
 opts('cwt',m.cwt,S.CWT||m.cwt[0]);opts('mul',m.mul,S.MUL||m.mul.find(x=>x.toUpperCase().includes('RECTANGULAR'))||m.mul[0]);opts('door',types,'',types.length?'':'Dự án chưa có cửa');opts('chg',types,'','Chọn loại cửa');mode();ready=true;calc();lock(false);say(m.msg||(m.cwt.length?'':'Dự án chưa có loại Curtain Wall.'),m.er||!m.cwt.length)});
HD.on('pos',m=>{place=m.place;host=m.host||0;level=m.ok;$('pos').textContent=m.txt;if(m.L!=null&&(place==2||$('len2').checked))$('L').value=m.L;if(m.H!=null){$('H').value=m.H;$('B').value=m.B}if(ready)calc();lock(false);if(m.msg!=null)say(m.msg)});
HD.on('built',m=>{last=last||m.ok;lock(false);say(m.m,m.er)});
HD.on('msg',m=>{lock(false);say(m.m,m.er)});
g.show([]);lock(true);say('Đang đọc dự án');
