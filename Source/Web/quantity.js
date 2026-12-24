/* Trang Khối Lượng dùng chung cho ống nước và ống gió. C# gửi: cfg, data, say, busy, params. Bảng chỉ vẽ dòng đang thấy nên dự án nhiều nghìn đoạn vẫn cuộn mượt. */
const RH=32,nf=(v,d)=>Number(v||0).toLocaleString('vi-VN',{minimumFractionDigits:d,maximumFractionDigits:d}),col=new Intl.Collator('vi',{numeric:true,sensitivity:'base'}).compare,none=v=>!v||v=='-'?'Chưa ghi':v;
let C,all=[],rows=[],cols=[],off=new Set(),pickN=new Set(),open=new Set(),by,sel=new Set(),cur=-1,anc=-1,sort=null,scope=0,sum=1,n1=0,busy=false,panel='',P={all:[],sch:null},pl={},drag=null;
const ids=l=>l.map(r=>r.id),vis=()=>cols.filter(c=>c.on),chosen=()=>rows.filter(r=>sel.has(r)),val=(r,c)=>c.cust?(r.p||{})[c.k]:r[c.k];
const show=(r,c)=>{const v=val(r,c);if(c.k=='q')return nf(v)+(r.u?' '+r.u:'');if(c.d!=null)return v>0?nf(v,c.d):'';return v==null||v=='-'?'':String(v)};
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)};
const keep=()=>HD.remember('kl_cot_'+C.id,JSON.stringify(cols.map(c=>[c.k,c.on?1:0,c.w0||0,c.cust?1:0])));
const inKind=r=>!off.has(r.k),path=(r,n)=>dims().slice(0,n).map(d=>none(r[d])).join('\u0001');
const dims=()=>[by,...C.dims.map(d=>d.k).filter(k=>k!=by)];

/* Cây nhóm bên trái: bấm = lọc, Ctrl + bấm = thêm nhóm */
const amount=l=>{const s=l.reduce((a,r)=>a+(r[C.tot.k]||0),0);return s>0?nf(s,1)+' '+C.tot.u:nf(l.reduce((a,r)=>a+r.q,0))+' cái'};
function tree(){
 const base=all.filter(inKind),D=dims();let h=`<div class="nd${pickN.size?'':' on'}"><span class="tg"></span><button class="g" data-n=""><span>Tất cả</span><em>${amount(base)}</em></button></div>`;
 const go=(l,n)=>{const m=new Map();l.forEach(r=>{const p=path(r,n+1);(m.get(p)||m.set(p,[]).get(p)).push(r)});
  [...m].sort((a,b)=>col(a[0],b[0])).forEach(([p,g])=>{const more=n+1<D.length,o=open.has(p);
   h+=`<div class="nd${pickN.has(p)?' on':''}" style="padding-left:${n*14}px">${more?`<button class="tg${o?' o':''}" data-o="${HD.esc(p)}" aria-label="${o?'Thu gọn':'Mở'}" aria-expanded="${o}"><svg viewBox="0 0 10 10"><path d="M3 1l4 4-4 4"/></svg></button>`:'<span class="tg"></span>'}<button class="g" data-n="${HD.esc(p)}"><span>${HD.esc(p.split('\u0001').pop())}</span><em>${amount(g)}</em></button></div>`;
   if(more&&o)go(g,n+1)})};
 go(base,0);$('tree').innerHTML=h;
 $('by').querySelectorAll('button').forEach(b=>b.classList.toggle('on',b.dataset.v==by))}
$('tree').onclick=e=>{const b=e.target.closest('button');if(!b)return;
 if(b.dataset.o!=null){const p=b.dataset.o;open.has(p)?open.delete(p):open.add(p);tree();return}
 const p=b.dataset.n;if(!p)pickN.clear();else if(e.ctrlKey)pickN.has(p)?pickN.delete(p):pickN.add(p);else{const only=pickN.size==1&&pickN.has(p);pickN.clear();if(!only)pickN.add(p)}tree();filter()};
$('by').onclick=e=>{const v=e.target.dataset.v;if(!v||v==by)return;by=v;pickN.clear();open.clear();HD.remember('kl_nhom_'+C.id,by);tree();filter()};

/* Lọc, sắp xếp */
function filter(keepSel){
 const q=HD.flat($('q').value).trim().split(/\s+/).filter(Boolean),N=[...pickN].map(p=>[p,p.split('\u0001').length]);
 rows=all.filter(r=>inKind(r)&&(!N.length||N.some(([p,n])=>path(r,n)==p))&&(!q.length||q.every(w=>(r._f=r._f||HD.flat([r.n,r.s,r.sy,r.lv,r.ar,r.t,r.pn].join(' '))).includes(w))));
 if(sort){const c=cols.find(x=>x.k==sort.k);if(c)rows=rows.map((r,i)=>[r,i]).sort((a,b)=>{const x=val(a[0],c),y=val(b[0],c);return((c.d!=null||c.k=='q')?(x||0)-(y||0):col(x||'',y||''))*sort.v||a[1]-b[1]}).map(x=>x[0])}
 if(keepSel)sel=new Set(rows.filter(r=>sel.has(r)));else sel.clear();cur=anc=-1;if(!keepSel)$('sc').scrollTop=0;head();body(true);info()}
const mc=document.createElement('canvas').getContext('2d');
function fit(c){if(c.w0)return c.w0;if(c.w)return c.w;mc.font='600 13px "Segoe UI"';let w=mc.measureText(c.h).width+30;mc.font='13px "Segoe UI"';const step=Math.max(1,Math.floor(all.length/400));for(let i=0;i<all.length;i+=step)w=Math.max(w,mc.measureText(show(all[i],c)).width+24);return c.w=Math.ceil(Math.min(420,Math.max(c.cust||c.ed?96:54,w)))}
function head(){const v=vis();$('cg').innerHTML='<col style="width:52px">'+v.map(c=>`<col${c.k=='n'&&!c.w0?'':` style="width:${fit(c)}px"`}>`).join('');$('tbl').style.minWidth=52+v.reduce((a,c)=>a+fit(c),0)+'px';
 $('hd').innerHTML='<th class="r">STT</th>'+v.map(c=>`<th data-k="${HD.esc(c.k)}" class="${c.d!=null||c.k=='q'?'r':''}" title="Bấm để sắp xếp, kéo để đổi chỗ" aria-sort="${sort&&sort.k==c.k?(sort.v>0?'ascending':'descending'):'none'}">${HD.esc(c.h)}${sort&&sort.k==c.k?(sort.v>0?' ▲':' ▼'):''}<i title="Kéo để đổi độ rộng, bấm đúp để vừa chữ"></i></th>`).join('')}
let a0=-1,b0=-1;
function body(force){const s=$('sc'),a=Math.max(0,Math.floor(s.scrollTop/RH)-8),b=Math.min(rows.length,a+Math.ceil(s.clientHeight/RH)+18);if(!force&&a==a0&&b==b0)return;a0=a;b0=b;const v=vis();
 $('tb').innerHTML=(a?`<tr class="sp"><td colspan="${v.length+1}" style="height:${a*RH}px"></td></tr>`:'')+rows.slice(a,b).map((r,i)=>`<tr data-i="${a+i}" class="${sel.has(r)?'sel':''}${a+i==cur?' cur':''}"><td class="r">${a+i+1}</td>${v.map(c=>{const mx=(r.mx||[]).includes(c.k),t=mx?'Nhiều giá trị':show(r,c);return`<td data-k="${HD.esc(c.k)}" class="${c.d!=null||c.k=='q'?'r':''}${c.ed?' e':''}${mx?' mix':''}" title="${HD.esc(t)}">${HD.esc(t)}</td>`}).join('')}</tr>`).join('')+(b<rows.length?`<tr class="sp"><td colspan="${v.length+1}" style="height:${(rows.length-b)*RH}px"></td></tr>`:'');
 const em=$('em');em.hidden=rows.length>0||busy;if(!em.hidden){em.innerHTML=all.length?'<p>Không có dòng nào khớp phần đang lọc.</p><button class="btn" data-x="clear">Bỏ lọc</button>':`<p>${scope==1?'Chưa quét vùng nào.':'Phạm vi này chưa có '+C.what+'.'} Bấm Quét vùng rồi kéo khung trên bản vẽ. Đang mở Sheet thì bấm vào khung nhìn cần bóc.</p><button class="btn pri" data-x="pick">Quét vùng</button>`}}
const paint=()=>{$('tb').querySelectorAll('tr[data-i]').forEach(t=>{const i=+t.dataset.i;t.classList.toggle('sel',sel.has(rows[i]));t.classList.toggle('cur',i==cur)});info()};
$('sc').onscroll=()=>{if(!document.querySelector('.ed'))body()};new ResizeObserver(()=>body()).observe($('sc'));
$('em').onclick=e=>{const x=e.target.dataset.x;if(x=='pick')$('pick').click();if(x=='clear'){$('q').value='';pickN.clear();off.clear();kinds();tree();filter()}};
function info(){const l=sel.size>1?chosen():rows;$('tot').innerHTML=(sel.size>1?'<span>Đang chọn</span> ':'')+C.sums.map(s=>{const g=l.filter(r=>!s.of||s.of.includes(r.k));return`<span><b>${nf(g.reduce((a,r)=>a+(r[s.k]||0),0),s.d)}</b> ${s.u}</span>`}).join(' ')+` <span>${nf(l.length)} dòng</span>`;
 const z=!sel.size;for(const b of['zoom','iso'])$(b).disabled=z||busy;for(const b of['lit','copy','xls','place'])$(b).disabled=!rows.length||busy;
 for(const b of['pick','pick2','scan'])$(b).disabled=busy;if(panel=='place')plNote()}
let ts=0;const picked=()=>{paint();clearTimeout(ts);ts=setTimeout(()=>{if($('auto').checked)HD.send('sel',{ids:ids(chosen())})},140)};
const rng=(a,b)=>{sel.clear();for(let i=Math.min(a,b);i<=Math.max(a,b);i++)sel.add(rows[i])},one=i=>{sel.clear();sel.add(rows[i]);cur=anc=i};
const seen=i=>{const s=$('sc'),y=i*RH;if(y<s.scrollTop)s.scrollTop=y;else if(y+RH+34>s.scrollTop+s.clientHeight)s.scrollTop=y+RH+34-s.clientHeight;body()};
const at=e=>{const t=e.target.closest('tr[data-i]');return t?+t.dataset.i:-1};
let dr=false,kc=null;
$('tb').addEventListener('mousedown',e=>{if(e.target.className=='ed')return;const i=at(e);if(i<0)return;e.preventDefault();$('sc').focus({preventScroll:true});kc=(e.target.closest('td')||{dataset:{}}).dataset.k;
 if(e.button==2){if(!sel.has(rows[i])){one(i);picked()}return}if(e.button)return;
 if(e.shiftKey&&anc>=0)rng(anc,i);else if(e.ctrlKey){sel.has(rows[i])?sel.delete(rows[i]):sel.add(rows[i]);anc=i}else{one(i);dr=true}cur=i;picked()});
$('tb').addEventListener('mouseover',e=>{if(!dr)return;if(!(e.buttons&1)){dr=false;return}const i=at(e);if(i>=0&&i!=cur){cur=i;rng(anc,i);picked()}});
addEventListener('mouseup',()=>dr=false);
$('tb').addEventListener('dblclick',e=>{const td=e.target.closest('td.e');if(td)edit(td);else if(at(e)>=0)$('zoom').click()});
$('sc').addEventListener('keydown',e=>{if(e.target!=$('sc'))return;const k=e.key.toLowerCase(),pg=Math.floor(($('sc').clientHeight-34)/RH);let t={arrowdown:cur+1,arrowup:cur-1,pagedown:cur+pg,pageup:cur-pg,home:0,end:rows.length-1}[k];
 if(e.ctrlKey&&k=='a'){e.preventDefault();sel=new Set(rows);picked()}
 else if(e.ctrlKey&&k=='c'){e.preventDefault();if(sel.size)out('copy',chosen())}
 else if(k=='f2'){e.preventDefault();const c=vis().find(c=>c.ed&&c.k==kc)||vis().find(c=>c.ed);if(cur>=0&&c){seen(cur);edit($('tb').querySelector(`tr[data-i="${cur}"] td[data-k="${CSS.escape(c.k)}"]`))}}
 else if(t!=null){e.preventDefault();if(!rows.length)return;t=Math.max(0,Math.min(rows.length-1,t));if(e.shiftKey&&anc>=0)rng(anc,t);else one(t);cur=t;seen(t);picked()}});

/* Sửa ô: ghi thẳng vào Revit cho mọi đối tượng của dòng. Gán cả vùng dùng menu chuột phải. */
function edit(td){if(!td)return;const r=rows[+td.parentNode.dataset.i],c=cols.find(c=>c.k==td.dataset.k),mx=(r.mx||[]).includes(c.k),o=mx?'':show(r,c);td.innerHTML='<input class="ed" spellcheck="false">';const x=td.firstChild;x.value=o;x.setAttribute('aria-label',c.h);if(mx)x.placeholder='Nhiều giá trị';x.focus();x.select();let done=false;
 const end=ok=>{if(done)return;done=true;const v=x.value.trim();if(ok&&v!=o)put([r],c,v);else body(true)};
 x.onblur=()=>end(true);x.onkeydown=e=>{e.stopPropagation();if(e.key=='Enter'){end(true);$('sc').focus()}}}
function put(l,c,v){l.forEach(r=>{if(c.cust)(r.p=r.p||{})[c.k]=v;else r[c.k]=v;r.mx=(r.mx||[]).filter(k=>k!=c.k);r._f=null});c.w=0;HD.send('edit',{ids:ids(l),k:c.k,v});if(C.dims.some(d=>d.k==c.k))tree();head();body(true)}
const out=(t,l)=>HD.send(t,{ids:ids(l||rows),cols:vis().map(c=>c.k)});

/* Tiêu đề cột: bấm = sắp xếp, kéo = đổi chỗ, kéo mép = đổi độ rộng */
$('hd').addEventListener('mousedown',e=>{const th=e.target.closest('th[data-k]');if(!th||e.button)return;e.preventDefault();const c=cols.find(c=>c.k==th.dataset.k),x0=e.clientX,w=th.offsetWidth,rs=e.target.tagName=='I';let mv=false,to=null;
 const m=v=>{if(rs){c.w0=Math.max(48,w+v.clientX-x0);head();return}if(!mv&&Math.abs(v.clientX-x0)<6)return;mv=true;$('hd').querySelectorAll('th').forEach(t=>t.classList.remove('to'));th.classList.add('mv');to=(document.elementFromPoint(v.clientX,th.getBoundingClientRect().top+9)||th).closest('th[data-k]');if(to)to.classList.add('to')};
 const u=()=>{removeEventListener('mousemove',m);removeEventListener('mouseup',u);if(rs){body(true);keep();return}
  if(mv){if(to&&to!=th)move(c.k,to.dataset.k);head();return}
  sort=!sort||sort.k!=c.k?{k:c.k,v:1}:sort.v>0?{k:c.k,v:-1}:null;filter(true)};
 addEventListener('mousemove',m);addEventListener('mouseup',u)});
$('hd').addEventListener('dblclick',e=>{if(e.target.tagName!='I')return;const c=cols.find(c=>c.k==e.target.parentNode.dataset.k);c.w0=c.w=0;c.w0=fit(c);head();keep()});
function move(k,to){const i=cols.findIndex(c=>c.k==k),c=cols[i],j=cols.findIndex(c=>c.k==to);cols.splice(i,1);cols.splice(j,0,c);keep();head();body(true);if(panel=='col')colList()}

/* Menu chuột phải */
const M=$('menu'),shut=()=>M.style.display='none';
const pop=(e,h)=>{e.preventDefault();M.innerHTML=h;M.style.display='block';M.style.left=Math.min(e.clientX,innerWidth-M.offsetWidth-8)+'px';M.style.top=Math.min(e.clientY,innerHeight-M.offsetHeight-8)+'px'};
$('tb').addEventListener('contextmenu',e=>{if(at(e)<0){e.preventDefault();return}const n=sel.size,E=vis().some(c=>c.ed);pop(e,`<button data-a="zoom">Phóng tới</button><button data-a="iso">Cách ly</button><hr>${E?`<button data-a="set">Gán giá trị cho ${n} dòng</button>`:''}<button data-a="copy">Chép ${n} dòng đang chọn (Ctrl + C)</button><button data-a="all">Chọn tất cả dòng (Ctrl + A)</button>`)});
$('hd').addEventListener('contextmenu',e=>{const th=e.target.closest('th[data-k]');if(!th){e.preventDefault();return}const c=cols.find(c=>c.k==th.dataset.k);pop(e,`${c.k=='n'?'':`<button data-a="hide" data-k="${HD.esc(c.k)}">Ẩn cột ${HD.esc(c.h)}</button>`}${c.cust?`<button data-a="del" data-k="${HD.esc(c.k)}">Bỏ cột ${HD.esc(c.h)} khỏi bảng</button>`:''}<button data-a="col">Quản lý cột</button>`)});
document.addEventListener('mousedown',e=>{if(!M.contains(e.target))shut()});addEventListener('blur',shut);
M.onclick=e=>{const b=e.target.closest('button');if(!b)return;const a=b.dataset.a;shut();if(a=='zoom'||a=='iso')$(a).click();if(a=='copy')out('copy',chosen());if(a=='all'){sel=new Set(rows);picked()}if(a=='hide'){cols.find(c=>c.k==b.dataset.k).on=false;after()}if(a=='del')drop(b.dataset.k);if(a=='col')draw('col');if(a=='set')draw('set')};
const after=()=>{keep();head();body(true);if(panel=='col')colList()},drop=k=>{cols=cols.filter(c=>c.k!=k);HD.send('delcol',{k});after()};

/* Ngăn bên phải: cột, đặt vào Sheet, gán giá trị */
function draw(p){panel=panel==p&&p!='set'?'':p;const d=$('dr');d.classList.toggle('on',!!panel);$('bcol').classList.toggle('act1',panel=='col');if(panel=='col')drCol(d);if(panel=='place')drPlace(d);if(panel=='set')drSet(d)}
const grip='<svg viewBox="0 0 10 14"><circle cx="2.5" cy="2.5" r="1.3"/><circle cx="7.5" cy="2.5" r="1.3"/><circle cx="2.5" cy="7" r="1.3"/><circle cx="7.5" cy="7" r="1.3"/><circle cx="2.5" cy="11.5" r="1.3"/><circle cx="7.5" cy="11.5" r="1.3"/></svg>';
let src='sch';
function drCol(d){d.innerHTML=`<div class="in"><h3>Cột của bảng</h3><ul class="cl" id="cl"></ul><h4>Thêm cột từ tham số Revit</h4>${C.sch?'<div class="seg" id="src" style="margin-bottom:6px"><button data-v="sch" style="flex:1">Có trong Schedule</button><button data-v="all" style="flex:1">Tất cả</button></div>':''}<input type="text" id="pq" placeholder="Tìm tham số" aria-label="Tìm tham số" spellcheck="false"><div class="ls" id="pl"></div>${C.sch?'<h4>Theo bảng Schedule có sẵn</h4><p id="schn"></p><button class="btn sm" id="msch">Lấy cột giống Schedule</button><h4>Tên phụ kiện gộp</h4><p>Ghi tên đã gộp vào tham số HD_Tên Phụ Kiện để Schedule của Revit dùng chung tên.</p><button class="btn sm" id="uni">Ghi tên gộp vào Revit</button>':''}</div><div class="r"><button class="btn" id="dx">Xong</button></div>`;
 $('dx').onclick=()=>draw('col');colList();$('pq').oninput=parList;
 if(C.sch){$('src').onclick=e=>{if(e.target.dataset.v){src=e.target.dataset.v;parList()}};$('schn').textContent=P.sch?'Đang có: '+P.sch.n:'Dự án chưa có Schedule ống nước.';$('msch').disabled=!P.sch;$('msch').onclick=()=>HD.send('msch');$('uni').onclick=()=>HD.ask('Ghi tên gộp vào Revit?',`Tham số HD_Tên Phụ Kiện của ${nf(all.reduce((a,r)=>a+r.e,0))} đối tượng trong phạm vi đang bóc sẽ được ghi lại.`,'Ghi vào Revit',()=>HD.send('uni'))}
 parList();HD.send('params')}
function colList(){$('cl').innerHTML=cols.map(c=>`<li data-k="${HD.esc(c.k)}"><button class="gp" aria-label="Kéo để đổi chỗ cột ${HD.esc(c.h)}" title="Kéo để đổi chỗ">${grip}</button><label><input type="checkbox"${c.on?' checked':''}${c.k=='n'?' disabled':''}>${HD.esc(c.h)}</label>${c.cust?'<button class="lk d">Bỏ</button>':''}</li>`).join('')}
$('dr').addEventListener('change',e=>{const li=e.target.closest('.cl li');if(li){cols.find(c=>c.k==li.dataset.k).on=e.target.checked;after()}});
$('dr').addEventListener('click',e=>{if(e.target.matches('.cl .d'))drop(e.target.closest('li').dataset.k)});
$('dr').addEventListener('mousedown',e=>{const g=e.target.closest('.gp');if(!g)return;e.preventDefault();g.focus();const li=g.closest('li'),ul=li.parentNode;li.classList.add('mv');
 const m=v=>{const t=[...ul.children].find(x=>x!=li&&v.clientY<x.getBoundingClientRect().top+x.offsetHeight/2);ul.insertBefore(li,t||null)},u=()=>{removeEventListener('mousemove',m);removeEventListener('mouseup',u);li.classList.remove('mv');const o=[...ul.children].map(x=>x.dataset.k);cols.sort((a,b)=>o.indexOf(a.k)-o.indexOf(b.k));keep();head();body(true)};addEventListener('mousemove',m);addEventListener('mouseup',u)});
$('dr').addEventListener('keydown',e=>{const g=e.target.closest('.gp');if(!g||!/^Arrow(Up|Down)$/.test(e.key))return;e.preventDefault();const k=g.closest('li').dataset.k,i=cols.findIndex(c=>c.k==k),j=i+(e.key=='ArrowUp'?-1:1);if(j<0||j>=cols.length)return;[cols[i],cols[j]]=[cols[j],cols[i]];after();[...$('cl').children][j].querySelector('.gp').focus()});
function parList(){if(C.sch)$('src').querySelectorAll('button').forEach(b=>b.classList.toggle('on',b.dataset.v==src));const q=HD.flat($('pq').value),l=(C.sch&&src=='sch'?(P.sch?P.sch.f:[]):P.all).filter(x=>!cols.some(c=>c.h==x||c.k==x)&&HD.flat(x).includes(q));
 $('pl').innerHTML=l.map(x=>`<button data-p="${HD.esc(x)}">${HD.esc(x)}</button>`).join('')||'<p>Không còn tham số nào để thêm.</p>';$('pl').onclick=e=>{const k=e.target.dataset.p;if(k)HD.send('addcol',{k})}}
function drPlace(d){const n=pl.n=pl.n||C.name,sh=pl.sh;pl.w=pl.w||'corner';pl.f=pl.f||'grid';
 d.innerHTML=`<div class="in"><h3>Đặt vào Sheet</h3><h4 style="margin-top:0">Tên bảng</h4><textarea id="pn" rows="3" aria-label="Tên bảng" spellcheck="false"></textarea>${C.sch?`<h4>Kiểu bảng</h4><label class="o"><input type="radio" name="f" value="grid"><span>Bảng kẻ khung<small>Đúng các cột và dòng đang xem</small></span></label><label class="o"><input type="radio" name="f" value="sch"><span>Schedule của Revit<small>Chỉ chứa được một loại: ống, phụ kiện hoặc van</small></span></label>`:''}
<h4>Vị trí</h4><label class="o"><input type="radio" name="w" value="corner"><span>Tự đặt ở góc trên bên phải</span></label><label class="o" id="wp"><input type="radio" name="w" value="point"><span>Bấm điểm trên Sheet</span></label><label class="o"><input type="radio" name="w" value="none"><span>Chỉ tạo bảng<small>Tự kéo từ Project Browser vào Sheet</small></span></label>
<div id="ps"><h4>Sheet</h4><input type="text" id="sq" placeholder="Tìm số hiệu, tên Sheet" aria-label="Tìm Sheet" spellcheck="false"><div class="ls" id="sl"></div></div><p id="pp" style="margin-top:12px"></p></div><div class="r"><button class="btn" id="dx">Đóng</button><button class="btn pri" id="pgo"></button></div>`;
 $('pn').value=n;$('pn').onkeydown=e=>{if(e.key=='Enter')e.preventDefault()};$('pn').oninput=()=>{pl.n=$('pn').value.replace(/\s*\n\s*/g,' ');plNote()};$('sq').oninput=shList;$('dx').onclick=()=>draw('place');
 d.querySelectorAll('input[type=radio]').forEach(x=>{x.checked=pl[x.name]==x.value;x.onchange=()=>{pl[x.name]=x.value;plNote()}});
 $('sl').onclick=e=>{const b=e.target.closest('button');if(b){pl.sh=b.dataset.s;shList();plNote()}};
 $('pgo').onclick=()=>{HD.remember('kl_dat_'+C.id,JSON.stringify({w:pl.w,f:pl.f,sh:pl.sh}));HD.send('place',{n:pl.n.trim(),w:pl.w,f:C.sch?pl.f:'grid',sh:pl.sh,ids:ids(rows),cols:vis().map(c=>c.k)})};shList();plNote()}
function shList(){const q=HD.flat($('sq').value);$('sl').innerHTML=(C.sheets||[]).filter(s=>HD.flat(s.no+' '+s.n).includes(q)).map(s=>`<button data-s="${HD.esc(s.id)}" class="${s.id==pl.sh?'on':''}">${HD.esc(s.no)} - ${HD.esc(s.n)}</button>`).join('')||'<p>Không có Sheet nào khớp.</p>';const o=$('sl').querySelector('.on');if(o)o.scrollIntoView({block:'nearest'})}
function plNote(){const sch=C.sch&&pl.f=='sch',K=new Set(rows.map(r=>r.k)),dai=rows.length*7/1000;if(sch&&pl.w=='point'){pl.w='corner';$('dr').querySelector('[value=corner]').checked=true}$('wp').hidden=sch;$('ps').hidden=pl.w=='none';
 const er=!(pl.n||'').trim()?'Bảng chưa có tên.':sch&&K.size>1?'Bảng đang có nhiều loại. Bấm đúp vào Ống, Phụ kiện hoặc Van ở hàng trên bảng để chỉ hiện một loại rồi đặt.':'';
 $('pp').className=er?'er':'';$('pp').textContent=er||`${nf(rows.length)} dòng, ${vis().length+1} cột. Trùng tên với bảng đã có thì bảng đó được cập nhật.${!sch&&dai>1?` Bảng cao khoảng ${nf(dai,1)} m trên giấy, nên lọc bớt.`:''}`;$('pgo').textContent=pl.w=='none'?'Tạo bảng':'Đặt bảng';$('pgo').disabled=!!er||busy||!rows.length||(pl.w!='none'&&!pl.sh)}
function drSet(d){const E=cols.filter(c=>c.ed);d.innerHTML=`<div class="in"><h3>Gán giá trị</h3><p id="sn"></p><h4>Cột</h4><select id="sk" aria-label="Cột cần gán">${E.map(c=>`<option value="${HD.esc(c.k)}">${HD.esc(c.h)}</option>`).join('')}</select><h4>Giá trị mới</h4><input type="text" id="sv" aria-label="Giá trị mới" spellcheck="false"></div><div class="r"><button class="btn" id="dx">Đóng</button><button class="btn pri" id="sgo">Gán</button></div>`;
 if(E.some(c=>c.k==kc))$('sk').value=kc;$('sn').textContent='Ghi vào Revit cho các dòng đang chọn trong bảng.';$('dx').onclick=()=>{panel='set';draw('');};$('sv').onkeydown=e=>{if(e.key=='Enter')$('sgo').click()};
 $('sgo').onclick=()=>{const l=chosen();if(!l.length){say('Chọn dòng cần gán trước.',1);return}put(l,cols.find(c=>c.k==$('sk').value),$('sv').value.trim())};$('sv').focus()}

/* Thanh lệnh */
function kinds(){$('kinds').innerHTML=C.kinds.map(k=>{const n=all.filter(r=>r.k==k.k).reduce((a,r)=>a+r.q,0);return`<button data-k="${HD.esc(k.k)}" class="${off.has(k.k)?'':'on'}" aria-pressed="${!off.has(k.k)}" title="Bấm để ẩn / hiện, bấm đúp để chỉ xem loại này">${HD.esc(k.h)}<em>${nf(n)}</em></button>`}).join('')}
const kindDone=()=>{HD.remember('kl_loai_'+C.id,[...off].join('|'));kinds();tree();filter()};
$('kinds').onclick=e=>{const b=e.target.closest('button');if(!b||e.detail>1)return;const k=b.dataset.k;off.has(k)?off.delete(k):off.add(k);kindDone()};
$('kinds').ondblclick=e=>{const b=e.target.closest('button');if(!b)return;off=new Set(C.kinds.map(k=>k.k).filter(k=>k!=b.dataset.k));kindDone()};
const segs=()=>{$('scope').querySelectorAll('button').forEach(b=>b.classList.toggle('on',+b.dataset.v==scope));$('scope').children[1].textContent=n1?`Vùng đã quét (${nf(n1)})`:'Vùng đã quét';$('sum').querySelectorAll('button').forEach(b=>b.classList.toggle('on',+b.dataset.v==sum))};
$('scope').onclick=e=>{const v=e.target.dataset.v;if(v==null||busy||+v==scope)return;HD.send('scan',{scope:+v})};
$('sum').onclick=e=>{const v=e.target.dataset.v;if(v==null||busy||+v==sum)return;HD.send('scan',{sum:+v})};
$('scan').onclick=()=>HD.send('scan',{});$('pick').onclick=()=>HD.send('pick',{add:0});$('pick2').onclick=()=>HD.send('pick',{add:1});
addEventListener('keydown',e=>{if(e.key=='F5'){e.preventDefault();if(!busy)$('scan').click()}});
let tq=0;$('q').oninput=()=>{clearTimeout(tq);tq=setTimeout(()=>filter(),120)};
$('bcol').onclick=()=>draw('col');$('place').onclick=()=>draw('place');$('copy').onclick=()=>out('copy');$('xls').onclick=()=>out('xls');
for(const b of['zoom','iso'])$(b).onclick=()=>HD.send(b,{ids:ids(chosen())});$('uniso').onclick=()=>HD.send('uniso');$('unlit').onclick=()=>HD.send('unlit');$('lit').onclick=()=>HD.send('lit',{ids:ids(rows)});$('soi').onclick=()=>HD.send('soi');
for(const b of['auto','live'])$(b).onchange=()=>{HD.remember('kl_'+b+'_'+C.id,$(b).checked?1:0);HD.send(b,{v:$(b).checked?1:0})};

HD.on('cfg',m=>{C=m;document.querySelector('.crumb b:last-child').textContent=C.ten;document.title=C.ten;const old=JSON.parse(HD.mem('kl_cot_'+C.id,'[]')),by0=HD.mem('kl_nhom_'+C.id,C.dims[0].k);
 cols=C.cols.map(c=>Object.assign({on:true},c));old.forEach(o=>{if(o[3]&&!cols.some(c=>c.k==o[0]))cols.push({k:o[0],h:o[0],cust:1,ed:1,on:true})});
 old.forEach(o=>{const c=cols.find(c=>c.k==o[0]);if(c){c.on=!!o[1]||c.k=='n';c.w0=o[2]}});if(old.length){const o=old.map(x=>x[0]);cols.sort((a,b)=>(o.indexOf(a.k)+1||99)-(o.indexOf(b.k)+1||99))}
 by=C.dims.some(d=>d.k==by0)?by0:C.dims[0].k;off=new Set(HD.mem('kl_loai_'+C.id,'').split('|').filter(k=>C.kinds.some(x=>x.k==k)));if(off.size>=C.kinds.length)off.clear();pl=JSON.parse(HD.mem('kl_dat_'+C.id,'{}'));if(!C.sheets.some(s=>s.id==pl.sh))pl.sh=null;if(C.sheet)pl.sh=C.sheet;
 $('auto').checked=HD.mem('kl_auto_'+C.id,'1')=='1';$('live').checked=HD.mem('kl_live_'+C.id,'0')=='1';$('sum').hidden=!C.sum;$('by').innerHTML=C.dims.map(d=>`<button data-v="${d.k}">${d.h}</button>`).join('');
 pickN.clear();open.clear();sel.clear();sort=null;$('q').value='';all=[];if(panel){panel='';$('dr').classList.remove('on');$('bcol').classList.remove('act1')}});
HD.on('data',m=>{const x=document.querySelector('.ed');if(x)x.onblur=null;if(m.name){if(pl.n==C.name)pl.n=m.name;C.name=m.name}if(m.sheets)C.sheets=m.sheets;if(m.sheet)pl.sh=m.sheet;const o=new Map([...sel].map(r=>[r.id,1]));busy=false;document.body.classList.remove('busy');all=m.rows;scope=m.scope;sum=m.sum;n1=m.n1;cols.forEach(c=>c.w=0);all.forEach(r=>{if(o.has(r.id))sel.add(r)});
 const P0=new Set();for(let n=1;n<=C.dims.length;n++)all.forEach(r=>P0.add(path(r,n)));pickN=new Set([...pickN].filter(p=>P0.has(p)));segs();kinds();tree();filter(true);say(m.m)});
HD.on('busy',m=>{busy=!!m.v;document.body.classList.toggle('busy',busy);say(m.m);body(true);info()});
HD.on('say',m=>say(m.m,m.er));
HD.on('params',m=>{P=m;if(panel=='col')drCol0()});
const drCol0=()=>{if(C.sch){$('schn').textContent=P.sch?'Đang có: '+P.sch.n:'Dự án chưa có Schedule ống nước.';$('msch').disabled=!P.sch}parList()};
HD.on('col',m=>{(m.add||[]).forEach(a=>{let c=cols.find(c=>c.k==a.k);if(!c)cols.push(c={k:a.k,h:a.k,cust:1,ed:1,on:true});c.on=true;c.w=0;all.forEach(r=>{const v=a.v[r.id];if(v!=null)(r.p=r.p||{})[a.k]=v;r.mx=(r.mx||[]).filter(k=>k!=a.k);if((a.mx||[]).includes(r.id))r.mx.push(a.k)})});(m.off||[]).forEach(k=>{const c=cols.find(c=>c.k==k);if(c&&c.cust)cols=cols.filter(x=>x!=c);else if(c)c.on=false});after();if(panel=='col')parList();say(m.m)});
