/* Trang Cỡ Đầu Trục. C# gửi: views, msg. */
let A=[],vis=[],nat={d:0,t:0,f:'Arial'},names={x:[],y:[]},tab='all',busy=false,cur=null,first=true;
const mm=v=>String(Math.round(v*100)/100).replace('.',','),num=s=>{s=String(s).trim().replace(',','.');return s&&isFinite(s)?+s:NaN},PRE=[5,6,7,8,10,12];
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)};
const size=()=>{const d=num($('dia').value),h=num($('th').value),a=d>=3&&d<=30,b=h>=1&&h<=20;return{d,h,okD:a,ok:a&&b&&h<d}};
const auto=d=>Math.round(d*(nat.d>0&&nat.t>0?Math.max(.25,Math.min(.6,nat.t/nat.d)):.45)*10)/10;
$('pre').innerHTML=PRE.map(v=>`<button data-v="${v}">D${v}</button>`).join('');
const TB={all:['Tất cả',()=>true],sheet:['Trên sheet',r=>r.s],own:['Có cỡ riêng',r=>r.d>0],tick:['Đang tích',r=>r.c]};
const g=HD.grid({scroll:$('sc'),body:$('tb'),head:$('ha'),cols:7,can:()=>true,empty:()=>A.length?'Không có view nào khớp phần đang lọc.':busy?'Đang đọc danh sách view':'Dự án không có mặt bằng, mặt cắt nào.',
 row:r=>`<td>${r.s?HD.esc(r.s):'<span style="color:var(--text3)">Chưa lên</span>'}</td><td>${HD.esc(r.n)}</td><td class="m">1:${r.k}</td><td class="${r.d>0?'k':'m'}">${r.d>0?'D'+mm(r.d)+' mm':nat.d>0?'Gốc (D'+mm(nat.d)+')':'Gốc'}</td><td class="nw"></td><td class="${r.res&&!r.ok?'x':'m'}">${HD.esc(r.res||(r.d>0?'Cỡ riêng':'Theo gốc'))}</td>`,
 change:()=>{const i=[...$('tb').children].findIndex(t=>t.classList.contains('cur'));if(i>=0&&vis[i])cur=vis[i];info()}});
function info(){const s=size(),n=A.filter(r=>r.c),own=A.filter(r=>r.d>0),t=s.ok?'D'+mm(s.d)+' mm':'';
 $('tb').querySelectorAll('td.nw').forEach((e,i)=>{const v=vis[i]&&vis[i].c?t:'';if(e.textContent!=v)e.textContent=v});
 $('tot').textContent=A.length?`${A.length} view, đang tích ${n.length}, có cỡ riêng ${own.length}`:'';$('go').textContent=n.length?`Áp dụng cho ${n.length} view`:'Áp dụng';$('go').disabled=busy||!s.ok||!n.length;$('org').disabled=busy||!n.some(r=>r.d>0);$('upd').disabled=busy||!own.length;for(const b of['act','pick','load'])$(b).disabled=busy;
 $('tabs').innerHTML=Object.entries(TB).map(([k,v])=>`<button data-v="${k}"${k==tab?' class="on"':''}>${v[0]}<em>${A.filter(v[1]).length}</em></button>`).join('');draw()}
const show=keep=>{const q=HD.flat($('q').value).trim().split(/\s+/).filter(Boolean);vis=A.filter(r=>TB[tab][1](r)&&q.every(w=>HD.flat(r.s+' '+r.n).includes(w)));g.show(vis,keep)};
const lock=v=>{busy=v;document.body.classList.toggle('busy',v);g.lock(v)};

/* Hình xem trước: vẽ theo mm giấy in, tên trục thật của dự án; chữ dài tự thu hẹp như khi vẽ vào Revit */
const mc=document.createElement('canvas').getContext('2d');
const wide=(s,d,h)=>{mc.font='100px "'+nat.f+'"';const w=mc.measureText(s).width/100*h/.716,r=d/2,y=Math.min(h/2,r*.9),k=Math.floor(2*Math.sqrt(r*r-y*y)*.94/w/.05+1e-6)*.05;return Math.max(.4,Math.min(1,k))};
function draw(){const s=size();$('pn').textContent=cur?(cur.s?cur.s+' ':'')+cur.n:'';if(!s.ok){$('pv').innerHTML='';return}
 const W=100,p=s.d/2+3,X=names.x.length?names.x:['1','2','3'],Y=names.y.length?names.y:['A','B'],nx=Math.max(2,Math.min(4,X.length)),ny=Math.min(3,Math.max(1,Y.length)),x0=s.d+10,y0=s.d+8,dx=Math.max(s.d+3,(W-x0-6)/nx),dy=Math.max(s.d+3,16),H=y0+dy*(ny-1)+14;let o='';
 const b=(x,y,t)=>{o+=`<circle cx="${x}" cy="${y}" r="${s.d/2}" fill="#fff" stroke="#111" stroke-width=".25"/><text transform="translate(${x} ${y+s.h/2}) scale(${wide(t,s.d,s.h)} 1)" text-anchor="middle" font-family="${HD.esc(nat.f)}" font-size="${s.h/.716}" fill="#111">${HD.esc(t)}</text>`};
 for(let i=0;i<nx;i++){const x=x0+4+i*dx;o+=`<path d="M${x} ${2+s.d}V${H}" stroke="#111" stroke-width=".18" stroke-dasharray="5 1 1 1"/>`;b(x,2+s.d/2,X[i]||'')}for(let i=0;i<ny;i++){const y=y0+6+i*dy;o+=`<path d="M${2+s.d} ${y}H${W}" stroke="#111" stroke-width=".18" stroke-dasharray="5 1 1 1"/>`;b(2+s.d/2,y,Y[i]||'')}
 $('pv').innerHTML=`<svg viewBox="0 0 ${W} ${H}" role="img" aria-label="Đầu trục D${mm(s.d)} mm">${o}</svg>`}
function sized(from){let s=size();if($('auto').checked&&s.okD)$('th').value=mm(auto(s.d));$('th').disabled=$('auto').checked;s=size();if(s.okD&&from!='bar')$('bar').value=s.d*2;$('pre').querySelectorAll('button').forEach(b=>b.classList.toggle('on',+b.dataset.v==s.d));
 $('dia').classList.toggle('er',!s.okD);$('th').classList.toggle('er',s.okD&&!s.ok);$('bad').textContent=!s.okD?'Đường kính phải từ 3 đến 30 mm.':!s.ok?'Chữ phải từ 1 mm và nhỏ hơn vòng tròn.':'';
 if(s.ok&&!first){HD.remember('dia',$('dia').value.trim());HD.remember('th',$('th').value.trim());HD.remember('auto',$('auto').checked?1:0)}info()}
$('dia').oninput=()=>sized();$('th').oninput=()=>sized();$('auto').onchange=()=>sized();$('bar').oninput=()=>{$('dia').value=mm($('bar').value/2);sized('bar')};$('pre').onclick=e=>{if(e.target.dataset.v){$('dia').value=e.target.dataset.v;sized()}};
$('q').oninput=()=>show(true);$('tabs').onclick=e=>{const b=e.target.closest('button');if(b){tab=b.dataset.v;show(true)}};
const run=(t,m,o)=>{if(busy)return;lock(true);say(m);info();HD.send(t,o)};
$('act').onclick=()=>run('act','Đang lấy view');$('pick').onclick=()=>run('pick','Bấm vào khung view trên sheet trong Revit. ESC để thôi.');$('load').onclick=()=>run('load','Đang đọc danh sách view');
const go=(mode,l)=>{const s=size();if(l.length)run('apply',(mode=='org'?'Đang trả đầu trục gốc cho ':'Đang vẽ đầu trục cho ')+l.length+' view',{ids:l.map(r=>r.i),d:s.d||0,h:s.h||0,mode})};
$('go').onclick=()=>go('new',A.filter(r=>r.c));$('upd').onclick=()=>go('upd',A.filter(r=>r.d>0));$('org').onclick=()=>go('org',A.filter(r=>r.c&&r.d>0));
addEventListener('keydown',e=>{if(e.key=='F5'){e.preventDefault();$('load').click()}if(e.ctrlKey&&e.key.toLowerCase()=='f'){e.preventDefault();$('q').focus();$('q').select()}});
HD.on('views',m=>{const old=new Map(A.map(r=>[r.i,r])),c=cur&&cur.i;if(m.nat)nat=m.nat;if(m.names)names=m.names;const tk=m.tick&&new Set(m.tick);A=m.rows.map(r=>{const o=old.get(r.i);r.c=tk?tk.has(r.i):!!(o&&o.c);if(!m.res&&o){r.res=o.res;r.ok=o.ok}return r});cur=(tk&&A.find(r=>r.c))||A.find(r=>r.i==c)||A[0]||null;
 if(m.nat)$('nat').textContent=nat.d>0?`Đầu trục gốc: vòng D${mm(nat.d)} mm${nat.t>0?', chữ '+mm(nat.t)+' mm':''}.`:'Không đo được đầu trục gốc. Cỡ mới vẫn áp dụng bình thường.';
 if(tk&&tk.size){$('q').value='';if(tab!='tick')tab='all'}lock(false);
 if(first){$('dia').value=HD.mem('dia',m.old?m.old[0]:'7');$('th').value=HD.mem('th',m.old?m.old[1]:'3,1');$('auto').checked=HD.mem('auto',m.old?m.old[2]:'1')!='0';sized();first=false}else sized();show(true);
 const i=vis.indexOf(cur);if(tk&&i>=0&&$('tb').children[i])$('tb').children[i].scrollIntoView({block:'center'});say(m.msg,m.er)});
HD.on('msg',m=>{lock(false);info();say(m.m,m.er)});
busy=true;document.body.classList.add('busy');g.show([]);g.lock(true);say('Đang đọc danh sách view');
