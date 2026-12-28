/* Căn Chỉnh Khung Nhìn (V193). C# -> trang: ctx, dem, say. Trang -> C#: ref, dem, run, pick {p, pre, ids, o}. Thẻ Mặt cắt: cropsection.js. Mẫu: PreviewStudio/HDTool_CanChinh.html */
const esc=HD.esc,SD={t:'Trên',b:'Dưới',l:'Trái',r:'Phải'},TEN={crop:'Khung Crop',grid:'Lưới trục',level:'Level',section:'Mặt cắt'},DV={crop:'đối tượng',grid:'trục',level:'level'};
let P='grid',ctx={name:'',views:[]},busy=false,msg=null;
const G={v:{t:1500,b:1500,l:1500,r:1500},s:{t:1,b:1,l:1,r:1},eq:1,d2:1},L={v:{l:500,r:1500},s:{l:0,r:1},eq:0,d2:1},C={pad:150,inside:1,link:1,mep:1,vis:1,sec:0};
const SEC=()=>P=='section',S=()=>P=='grid'?G:L,rows=()=>ctx.views.filter(v=>v[P]!=null);
const keep=()=>HD.remember('canchinh',JSON.stringify({P,G,L,C:{...C,sec:0},M:{...MC.M,wide:0}})); // cắt Section Box không nhớ: tránh lần sau lỡ cắt; mở rộng view mặt cắt cũng vậy
const num=(id,v,l)=>`<span class="mm"><input type="number" id="${id}" value="${v}" step="50" aria-label="${l} (mm)">mm</span>`;
const opt=(k,on,t,d)=>`<label><input type="checkbox" data-o="${k}"${on?' checked':''}><span>${t}${d?`<small>${d}</small>`:''}</span></label>`;
const px=v=>Math.max(-26,Math.min(48,v/1500*30)); // chỉ để hình dung, không đúng tỷ lệ bản vẽ

function pic(){
 if(P=='crop'){const p=Math.max(3,Math.min(46,C.pad/600*46)),a=150-p,b=58-p,w=220+2*p,h=104+2*p;
  return `<svg viewBox="0 0 520 220" role="img" aria-label="Khung Crop ôm đối tượng, chừa ${C.pad} mm"><rect class="duct" x="150" y="84" width="190" height="24"/><rect class="duct" x="206" y="58" width="22" height="26"/><rect class="duct" x="278" y="108" width="22" height="54"/><rect class="duct" x="340" y="78" width="30" height="36"/><path class="mod" d="M150 134H278M300 134H370M150 142H278M300 142H370"/><rect class="crop" x="${a}" y="${b}" width="${w}" height="${h}"/><path class="dm" d="M${a} 96H150M${a} 91V101M150 91V101"/><text class="dt" x="${a-8}" y="100" text-anchor="end">${C.pad} mm</text></svg>`}
 const o=S(),z=s=>px(o.v[s]),bub=(s,x,y,t)=>`<g data-b="${s}" class="${o.s[s]?'':'off'}"><circle class="bub" cx="${x}" cy="${y}" r="12"/><text class="bt" x="${x}" y="${y}">${t}</text></g>`;
 const x0=95,x1=325,y0=74,y1=206;let h='';
 if(P=='grid'){const t=y0-z('t'),b=y1+z('b'),l=x0-z('l'),r=x1+z('r');
  ['1','2','3'].forEach((n,i)=>{const x=140+i*70;h+=`<path class="ax" d="M${x} ${t}V${b}"/>`+bub('t',x,t-12,n)+bub('b',x,b+12,n)});
  ['B','A'].forEach((n,i)=>{const y=112+i*56;h+=`<path class="ax" d="M${l} ${y}H${r}"/>`+bub('l',l-12,y,n)+bub('r',r+12,y,n)});
 }else{const l=x0-z('l'),r=x1+z('r'),mk=(s,x,y,d,t,c)=>`<g data-b="${s}" class="${o.s[s]?'':'off'}"><circle class="bub" cx="${x}" cy="${y}" r="7"/><path class="tri" d="M${x} ${y}V${y-7}A7 7 0 0 1 ${x+7} ${y}ZM${x} ${y}V${y+7}A7 7 0 0 1 ${x-7} ${y}Z"/><text class="bt" x="${x+d*11}" y="${y-5}" style="text-anchor:${d>0?'start':'end'};font-size:10px">${t}</text><text class="bt" x="${x+d*11}" y="${y+7}" style="text-anchor:${d>0?'start':'end'};font-size:10px;font-weight:400">${c}</text></g>`;
  [['Tầng 3','+7.200'],['Tầng 2','+3.600'],['Tầng 1','±0.000']].forEach(([n,c],i)=>{const y=100+i*40;h+=`<path class="lv" d="M${l} ${y}H${r}"/>`+mk('l',l-7,y,-1,n,c)+mk('r',r+7,y,1,n,c)})}
 return `<svg viewBox="${P=='grid'?'20 0 380 280':'0 62 420 156'}" role="img" aria-label="Khung Crop và ${DV[P]}"><rect class="crop" x="${x0}" y="${y0}" width="${x1-x0}" height="${y1-y0}"/>${h}<text class="dt" x="${x0+6}" y="${y1-7}">Crop</text></svg>`}

function pane(){const l=rows();$('mca').hidden=!SEC();$('mcp').innerHTML='';$('org').hidden=!SEC();document.querySelector('aside').classList.toggle('mc',SEC());$('hct').textContent=SEC()?'Mặt cắt sẽ căn':'Khung nhìn sẽ căn';$('pane').className='';$('pick').title='';
 if(SEC()&&l.length){MC.open(l,moi);moi=0;return}
 if(!l.length){$('pane').innerHTML=`<div class="nil"><b>${TEN[P]}: không dùng được ở đây</b>${P=='level'?'Mở mặt cắt, mặt đứng hoặc trang in có chứa chúng':SEC()?'Mở mặt bằng hoặc trang in có chứa mặt bằng':P=='grid'?'Mở mặt bằng, mặt cắt, mặt đứng hoặc trang in có chứa chúng':'Mở một khung nhìn có đối tượng hoặc trang in'} rồi bấm Làm mới.</div>`;return}
 if(P=='crop')$('pane').innerHTML=`<div class="dia one"><div class="pr"><b>Chừa quanh đối tượng</b>${num('pad',C.pad,'Khoảng chừa')}${[50,100,150,200,300,500].map(v=>`<button class="btn" data-q="${v}">${v}</button>`).join('')}</div>${pic()}</div>
  <div class="opt">${opt('inside',C.inside,'Chỉ tính đối tượng trong khung Crop hiện tại','Không lấy đối tượng nằm hẳn ngoài khung')}${opt('link',C.link,'Bỏ qua file link kiến trúc, kết cấu')}${opt('mep',C.mep,'Ưu tiên ôm ống và thiết bị MEP','Cắt gọn phần sàn, vách thừa')}${opt('vis',C.vis,'Hiện đường viền khung Crop')}${opt('sec',C.sec,'View 3D: cắt lại cả Section Box','Mặc định giữ nguyên Section Box')}</div>`;
 else{const o=S(),side=s=>`<div class="sd${s=='t'||s=='b'?' h':''}" data-s="${s}"><b>${SD[s]}</b>${num('v'+s,o.v[s],SD[s])}<label><input type="checkbox" data-y="${s}"${o.s[s]?' checked':''}> Ký hiệu</label></div>`;
  $('pane').innerHTML=`<div class="dia">${Object.keys(o.v).map(side).join('')}${pic()}</div><div class="opt">${opt('eq',o.eq,P=='grid'?'Bốn phía bằng nhau':'Hai bên bằng nhau','Sửa một ô, các ô kia đổi theo')}${opt('d2',o.d2,'Chỉ đổi trong các khung nhìn đã tích (2D)','Bỏ tích thì khung nhìn khác có thể đổi theo')}</div>`}
 chips()}
const chips=()=>document.querySelectorAll('[data-q]').forEach(b=>b.classList.toggle('on',+b.dataset.q==C.pad));
const redraw=()=>{const s=document.querySelector('#pane svg');if(s)s.outerHTML=pic();chips()};

function list(){if(SEC()&&rows().length){MC.list();return}const l=rows();$('tb').innerHTML=l.map((v,i)=>`<tr data-i="${i}"><td class="ck"><input type="checkbox"${v.c?' checked':''}${busy?' disabled':''} aria-label="${esc(v.n)}"></td><td>${esc(v.n)}<small>${esc(v.k)}${v.sc?', 1:'+v.sc:''}${v[P]<0?'':', '+v[P]+' '+DV[P]}</small></td></tr>`).join('')||'<tr class="none"><td>Không có khung nhìn phù hợp</td></tr>';foot()}
function foot(){if(SEC()&&rows().length){document.querySelectorAll('#tabs button').forEach(b=>{b.classList.toggle('on',b.dataset.p==P);b.disabled=busy});$('ref').disabled=busy;const t=MC.foot();$('st').innerHTML=msg?`<span class="${msg.k=='bad'?'er':msg.k}">${esc(msg.m)}</span>`:t;return}$('org').disabled=true;const l=rows(),n=l.filter(v=>v.c).length,bad=!!document.querySelector('.mm.bad');
 $('cnt').textContent=l.length?n+' / '+l.length:'';$('hck').checked=n>0&&n==l.length;$('hck').indeterminate=n>0&&n<l.length;$('hck').disabled=!l.length||busy;
 document.querySelectorAll('#tabs button').forEach(b=>{b.classList.toggle('on',b.dataset.p==P);b.disabled=busy});
 $('go').textContent=(SEC()?'Căn mặt cắt ':P=='crop'?'Ôm khít ':P=='grid'?'Căn trục ':'Căn level ')+(n||'')+(n?' khung nhìn':'');$('go').disabled=!n||bad||busy;
 $('pick').textContent=SEC()?'Cập nhật lại':ctx.sheet?'Chọn khung nhìn trên bản vẽ':P=='level'&&ctx.pre?'Căn '+ctx.pre+' level đang chọn':P=='crop'?'Chọn đối tượng trên bản vẽ':P=='grid'?'Chọn trục trên bản vẽ':'Chọn level trên bản vẽ';$('pick').disabled=!l.length||bad||busy;$('ref').disabled=busy;
 $('st').innerHTML=msg?`<span class="${msg.k=='bad'?'er':msg.k}">${esc(msg.m)}</span>`:bad?'<span class="er">Nhập số nguyên hợp lệ</span>':!l.length?'':n?'':'Tích ít nhất một khung nhìn'}
const all=()=>{list();pane();foot();dem()};
/* Số đối tượng cho thẻ Khung Crop đếm sau, chỉ khi mở thẻ đó: -1 chưa đếm, -2 đang đếm hoặc không đếm được */
const dem=()=>{const l=P=='crop'?rows().filter(v=>v.crop==-1):[];if(!l.length)return;l.forEach(v=>v.crop=-2);HD.send('dem',{ids:l.map(v=>v.id),link:C.link,mep:C.mep})};
HD.on('dem',m=>{ctx.views.forEach(v=>{if(v.crop!=null&&v.id in m.n)v.crop=m.n[v.id]});list()});

$('tabs').onclick=e=>{const p=e.target.dataset.p;if(p){P=p;msg=null;keep();all()}};
$('pane').addEventListener('input',e=>{const x=e.target;if(x.type!='number'||SEC())return;const lo=P=='crop'?10:-50000,hi=P=='crop'?5000:100000,v=+x.value,ok=x.value!==''&&Number.isInteger(v)&&v>=lo&&v<=hi;msg=null;
 x.parentElement.classList.toggle('bad',!ok);if(ok){if(P=='crop')C.pad=v;else{const o=S(),s=x.id[1];(o.eq?Object.keys(o.v):[s]).forEach(k=>{o.v[k]=v;if(k!=s){$('v'+k).value=v;$('v'+k).parentElement.classList.remove('bad')}})}redraw();keep()}foot()});
$('pane').addEventListener('change',e=>{if(SEC())return;const d=e.target.dataset,v=+e.target.checked;if(d.y){S().s[d.y]=v;redraw()}else if(d.o){if(P=='crop'){C[d.o]=v;if(d.o=='link'||d.o=='mep'){rows().forEach(r=>r.crop=-1);list();dem()}}else{const o=S();o[d.o]=v;if(d.o=='eq'&&v){const a=Object.values(o.v)[0];for(const k in o.v)o.v[k]=a;pane()}}}else return;msg=null;keep();foot()});
$('pane').addEventListener('click',e=>{if(SEC())return;const q=e.target.closest('[data-q]'),b=e.target.closest('[data-b]');
 if(q){C.pad=+q.dataset.q;$('pad').value=C.pad;$('pad').parentElement.classList.remove('bad')}else if(b){const s=b.dataset.b,o=S();o.s[s]=+!o.s[s];document.querySelector(`[data-y=${s}]`).checked=!!o.s[s]}else return;msg=null;redraw();keep();foot()});
/* Danh sách khung nhìn: bấm dòng = tích / bỏ tích, Shift = cả dải, Ctrl + A = tất cả */
let anc=-1;$('tb').addEventListener('click',e=>{if(SEC()){MC.bam(e);return}const tr=e.target.closest('[data-i]');if(!tr||busy)return;const l=rows(),i=+tr.dataset.i,v=!l[i].c;if(e.shiftKey&&anc>=0)for(let k=Math.min(i,anc);k<=Math.max(i,anc);k++)l[k].c=l[anc].c;else l[i].c=v;anc=e.shiftKey?anc:i;msg=null;setTimeout(list)});
$('sc').onkeydown=e=>{if(e.ctrlKey&&e.key.toLowerCase()=='a'){e.preventDefault();if(SEC()){MC.het(true);return}rows().forEach(v=>v.c=true);list()}};
$('hck').onclick=()=>{if(SEC()){MC.het();return}const l=rows(),v=!l.every(x=>x.c);l.forEach(x=>x.c=v);msg=null;setTimeout(list)};
const run=t=>{busy=true;msg=null;document.body.classList.add('busy');foot();if(SEC()){MC.gui(t=='run'?'go':t=='pick'?'upd':'org');return}HD.send(t,{p:P,pre:+!!(P=='level'&&ctx.pre&&!ctx.sheet),ids:rows().filter(v=>v.c).map(v=>v.id),o:P=='crop'?C:S()})};
$('go').onclick=()=>run('run');$('pick').onclick=()=>run('pick');$('org').onclick=()=>run('org');$('ref').onclick=()=>{msg=null;HD.send('ref')};
HD.on('ctx',m=>{lay();if(m.keep){const o={};ctx.views.forEach(v=>o[v.id]=v.c);m.views.forEach(v=>{if(v.id in o)v.c=o[v.id]})}ctx=m;if(m.p)P=m.p;$('where').textContent=(m.sheet?'Trang in: ':'Đang mở: ')+m.name;$('where').title=m.name;anc=-1;if(!m.keep)msg=null;moi=1;all()});
HD.on('say',m=>{busy=false;document.body.classList.remove('busy');msg=m;list()});
let nho=0,moi=0;const lay=()=>{if(nho)return;nho=1;try{const o=JSON.parse(HD.mem('canchinh',''));P=o.P||P;for(const[a,b]of[[G,o.G],[L,o.L],[C,o.C],[MC.M,o.M]])if(b)Object.assign(a,b)}catch(e){}};
