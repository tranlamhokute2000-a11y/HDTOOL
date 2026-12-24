/* Xuất Danh Mục Bản Vẽ. C# gửi rows {rows:[{k,c,g,num,on,name,oo,rev,date,od,by,ob,err}],groups,custom,m}, auto {map}, say {m,bad}.
   Trang gửi state (bản nháp, C# lưu theo dự án) rồi mới gửi lệnh: save auto copy xls file clip, xport {k,one,name,dir,xref,over} (C# hỏi lại bằng xask {m,job} khi file đã có), xdir. */
{
const e=HD.esc;let D=[],POS=new Map(),order=[],custom=false,busy=false,extra=[],g='*',V=[],pv=null;
const mod=r=>r.num!=r.on||r.name!=r.oo||r.date!=r.od||r.by!=r.ob,gs=()=>{const h=new Set([...D.map(r=>r.g).filter(x=>x),...extra]);h.forEach(x=>{if(!order.includes(x))order.push(x)});return order.filter(x=>h.has(x))};
const shown=r=>pv&&pv.has(r)?pv.get(r):r.num;
const dup=()=>{const m=new Map();D.forEach(r=>{const k=shown(r).trim();m.set(k,(m.get(k)||0)+1)});return r=>!shown(r).trim()||m.get(shown(r).trim())>1};
let isDup=dup();
const T=HD.grid({head:$('hck'),body:$('tb'),scroll:$('sc'),cols:8,can:()=>true,change:n=>foot(n),empty:()=>!D.length?'Dự án chưa có bản vẽ (Sheet) nào.':$('q').value?'Không có bản vẽ nào khớp ô tìm.':'Nhóm này chưa có bản vẽ. Kéo bản vẽ từ cột STT thả vào đây.',
 row:r=>{const n=shown(r),d=isDup(r);return`<td class="grip">${POS.get(r)+1}</td><td class="no ${n!=r.on?'chg':''} ${d?'dup':''}" data-f="num">${e(n)||'(trống)'}${d?'<small>Trùng hoặc trống</small>':n!=r.on?`<small>${e(r.on)}</small>`:''}</td><td data-f="name" class="${r.name!=r.oo?'chg':''}">${e(r.name)}${r.name!=r.oo?`<small>${e(r.oo)}</small>`:''}${r.err?`<span class="er"><small class="x" style="text-decoration:none">${e(r.err)}</small></span>`:''}</td><td data-f="g" class="gr">${e(r.g)||'<span style="color:var(--text3)">Chưa có nhóm</span>'}</td><td data-f="rev">${e(r.rev)}</td><td data-f="date" class="nw ${r.date!=r.od?'chg':''}">${e(r.date)}</td><td data-f="by" class="nw ${r.by!=r.ob?'chg':''}">${e(r.by)}</td>`}});
const sel=()=>[...$('tb').children].map((t,i)=>t.classList.contains('sel')?V[i]:null).filter(x=>x);
function foot(n){side();dirty();const c=D.filter(r=>r.c).length,m=D.filter(mod).length,b=D.filter(r=>mod(r)&&isDup(r)).length;
 $('st').innerHTML=`Đã tích <b>${c}</b> / ${D.length} bản vẽ${n>1?`, đang chọn ${n} dòng`:''}`+(m?`. <b>${m}</b> bản vẽ đã sửa, chưa lưu`:'')+(b?` <span class="pill er">${b} số hiệu trùng hoặc trống</span>`:'');
 for(const i of['copy','xls'])$(i).disabled=!c||busy;$('pdf').disabled=$('cad').disabled=!D.length||busy;if($('xgo'))xfoot();$('undo').hidden=!m||busy;$('save').disabled=!m||b>0||!!pv||busy;$('save').textContent=m?`Lưu ${m} thay đổi vào Revit`:'Lưu vào Revit'}
/* Cột nhóm, chỉ vẽ lại khi số đếm đổi */
let sig='';function side(){const li=(k,t,l)=>`<button data-g="${e(k)}" class="${g==k?'on':''}"><span>${e(t)}</span><em title="Đã tích / tổng">${l.filter(r=>r.c).length} / ${l.length}</em></button>`,no=D.filter(r=>!r.g);
 const h=li('*','Tất cả bản vẽ',D)+'<h4>Nhóm hồ sơ</h4>'+gs().map(x=>li(x,x,D.filter(r=>r.g==x))).join('')+(no.length?li('','Chưa có nhóm',no):'');if(h!=sig)$('gl').innerHTML=sig=h}
function draw(){POS=new Map(D.map((r,i)=>[r,i]));if(g!='*'&&(g?!gs().includes(g):!D.some(r=>!r.g)))g='*';document.querySelector('.mid').classList.toggle('pvon',!!pv||!!$('xgo'));isDup=dup();const q=HD.flat($('q').value.trim());V=D.filter(r=>(g=='*'||r.g==g)&&(!q||HD.flat(r.num+' '+r.name).includes(q)));
T.show(V,true)}
let tt;const toast=(s,bad)=>{const t=$('toast');t.textContent=s;t.className=bad?'toast bad':'toast';t.style.display='block';clearTimeout(tt);tt=setTimeout(()=>t.style.display='none',bad?9000:3500)};
/* Bản nháp: gửi C# 0,35 giây sau khi đổi, và gửi ngay trước mọi lệnh / trước khi đóng */
let ts=0,last='';const flush=()=>{clearTimeout(ts);if(!D.length)return;const rows=D.map(r=>[r.k,!!r.c,r.g,r.num,r.name,r.rev,r.date,r.by]),s=JSON.stringify([rows,gs(),custom]);if(s==last)return;last=s;HD.send('state',{rows,groups:gs(),custom})};
const dirty=()=>{clearTimeout(ts);ts=setTimeout(flush,350)};HD.on('close',flush);
const work=v=>{busy=v;document.body.classList.toggle('busy',v);T.lock(v)};
const act=t=>{if(busy)return;flush();work(true);HD.send(t)};
/* Menu nhỏ */
function pop(x,y,l){const p=$('pop');p.innerHTML=l.map((i,k)=>i?`<button data-i="${k}">${e(i[0])}</button>`:'<hr>').join('');p.style.display='block';p.style.left=Math.max(8,Math.min(x,innerWidth-p.offsetWidth-8))+'px';p.style.top=Math.max(8,Math.min(y,innerHeight-p.offsetHeight-8))+'px';p.onclick=v=>{const b=v.target.closest('button');if(!b)return;p.style.display='none';l[b.dataset.i][1]()}}
document.addEventListener('mousedown',v=>{if(!$('pop').contains(v.target))$('pop').style.display='none'},true);
const under=(b,l)=>{const r=b.getBoundingClientRect();pop(r.left,r.bottom+4,l)};
/* Sửa thẳng trên ô: bấm đúp hoặc F2; Enter lưu và xuống dòng dưới */
function edit(i,f){const td=$('tb').children[i]&&$('tb').children[i].querySelector(`[data-f=${f}]`);if(!td||pv||busy)return;const r=V[i],o=r[f];td.innerHTML=`<input class="ed" spellcheck="false" ${f=='g'?'list="gd"':''}><datalist id="gd">${gs().map(x=>`<option value="${e(x)}">`).join('')}</datalist>`;const x=td.firstChild;x.value=o;x.focus();x.select();$('save').disabled=false; /* đang gõ mà bấm Lưu: ô được ghi trước, foot() tính lại, rồi mới tới nút */let done=false;
 const end=(ok,nx)=>{if(done)return;done=true;if(ok&&x.value!=o){const n=x.value.trim().replace(/\s+/g,' ');if(n||f!='num'&&f!='name')r[f]=n;if(mod(r))r.err=null}draw();$('sc').focus();if(nx)edit(i+1,f)};
 x.onmousedown=x.ondblclick=v=>v.stopPropagation();x.onblur=()=>end(true);x.onkeydown=v=>{v.stopPropagation();if(v.key=='Enter')end(true,true)}}
$('tb').addEventListener('dblclick',v=>{const td=v.target.closest('td[data-f]');if(td)edit([...$('tb').children].indexOf(td.parentNode),td.dataset.f)});
let clip='';
$('sc').addEventListener('keydown',v=>{if(v.target!=$('sc')||busy)return;const s=sel(),k=v.key.toLowerCase();
 if(v.key=='F2'&&s.length){v.preventDefault();edit(V.indexOf(s[0]),'num')}
 if(!v.ctrlKey||!s.length)return;if(k=='c'){clip=s[0].g;toast(clip?'Đã chép tên nhóm: '+clip:'Bản vẽ này chưa có nhóm')}if(k=='v'&&clip)put(s,clip);if(k=='d'){v.preventDefault();put(s,s[0].g)}});
const put=(l,x)=>{l.forEach(r=>r.g=x);draw();toast(x?`Đã đưa ${l.length} bản vẽ vào ${x}`:`Đã bỏ nhóm ${l.length} bản vẽ`)};
/* Kéo từ cột STT: thả vào nhóm = đổi nhóm, thả giữa bảng = đổi thứ tự */
let mv=null;
$('tb').addEventListener('mousedown',v=>{const t=v.target.closest('.grip');if(!t||v.button||v.shiftKey||v.ctrlKey||!v.isTrusted||!V.length||busy)return;const tr=t.parentNode;if(!tr.classList.contains('sel')){t.dispatchEvent(new MouseEvent('mousedown',{bubbles:true,cancelable:true}));window.dispatchEvent(new MouseEvent('mouseup'))}v.preventDefault();v.stopPropagation();$('sc').focus({preventScroll:true});mv={l:sel(),x:v.clientX,y:v.clientY,on:false}},true);
const clr=()=>document.querySelectorAll('.drop,.before').forEach(x=>x.classList.remove('drop','before'));
addEventListener('mousemove',v=>{if(!mv)return;if(Math.abs(v.clientX-mv.x)+Math.abs(v.clientY-mv.y)>5)mv.on=true;if(!mv.on)return;document.body.style.cursor='grabbing';clr();const t=v.target.closest&&(v.target.closest('#gl [data-g]:not([data-g="*"])')||v.target.closest('#tb tr'));if(t)t.classList.add(t.tagName=='TR'?'before':'drop')});
addEventListener('mouseup',v=>{if(!mv||!v.isTrusted)return;const m=mv;mv=null;document.body.style.cursor='';clr();if(!m.on)return;if(!v.target.closest)return;const b=v.target.closest('#gl [data-g]'),tr=v.target.closest('#tb tr');
 if(b&&b.dataset.g!='*')put(m.l,b.dataset.g);else if(tr){const to=V[[...$('tb').children].indexOf(tr)];if(!to||m.l.includes(to))return;D=D.filter(r=>!m.l.includes(r));D.splice(D.indexOf(to),0,...m.l);custom=true;draw()}});
const step=d=>{const s=new Set(sel());if(busy)return;if(!s.size)return toast('Chọn dòng cần chuyển trước.');custom=true;const l=d<0?V:[...V].reverse();l.forEach((r,i)=>{if(i&&s.has(r)&&!s.has(l[i-1])){const a=D.indexOf(r),b=D.indexOf(l[i-1]);[D[a],D[b]]=[D[b],D[a]];[l[i-1],l[i]]=[l[i],l[i-1]]}});draw()};
$('up').onclick=()=>step(-1);$('dn').onclick=()=>step(1);$('q').oninput=draw;
$('srt').onclick=()=>{if(busy)return;D.sort((a,b)=>a.num.localeCompare(b.num,'vi',{numeric:true}));custom=false;draw();toast('Đã xếp lại theo số hiệu')};
$('undo').onclick=()=>HD.ask('Bỏ phần sửa chưa lưu?',`${D.filter(mod).length} bản vẽ trở về đúng như trong Revit. Nhóm và thứ tự giữ nguyên.`,'Bỏ phần sửa',()=>{D.forEach(r=>{r.num=r.on;r.name=r.oo;r.date=r.od;r.by=r.ob;r.err=null});unpv()});
/* Nhóm */
$('gl').onclick=v=>{const b=v.target.closest('[data-g]');if(b){g=b.dataset.g;draw()}};
$('gl').oncontextmenu=v=>{const b=v.target.closest('[data-g]');v.preventDefault();if(!b)return;const k=b.dataset.g,l=D.filter(r=>k=='*'||r.g==k);pop(v.clientX,v.clientY,[['Tích cả nhóm',()=>{l.forEach(r=>r.c=true);draw()}],['Bỏ tích cả nhóm',()=>{l.forEach(r=>r.c=false);draw()}],...(k&&k!='*'?[null,['Đổi tên nhóm',()=>name('Đổi tên nhóm',k,x=>{l.forEach(r=>r.g=x);extra=extra.map(y=>y==k?x:y);const oi=order.indexOf(k);if(oi>=0&&!order.includes(x))order[oi]=x;if(g==k)g=x;draw()})],['Bỏ nhóm (giữ bản vẽ)',()=>{l.forEach(r=>r.g='');extra=extra.filter(y=>y!=k);if(g==k)g='*';draw()}]]:[])])};
function name(t,o,f){$('dr').className='draw on';$('dr').innerHTML=`<h3>${t}</h3><label class="f">Tên nhóm<input id="gn" spellcheck="false"></label><div class="r"><button class="btn" id="gx">Thôi</button><button class="btn pri" id="go">Xong</button></div>`;const x=$('gn');x.value=o;x.focus();x.select();const c=()=>{$('dr').className='draw';$('dr').innerHTML=''},ok=()=>{const n=x.value.trim();if(!n)return x.focus();c();f(n)};$('gx').onclick=c;$('go').onclick=ok;x.onkeydown=v=>{if(v.key=='Enter')ok()}}
const fresh=l=>name('Nhóm mới','',x=>{if(!gs().includes(x))extra.push(x);if(l.length)put(l,x);else draw()});
$('gnew').onclick=()=>{unpv();fresh(sel())};
$('setg').onclick=()=>{const l=sel().length?sel():D.filter(r=>r.c);if(!l.length)return toast('Chọn hoặc tích bản vẽ trước.');under($('setg'),[...gs().map(x=>[x,()=>put(l,x)]),null,['Nhóm mới...',()=>{unpv();fresh(l)}],['Bỏ nhóm',()=>put(l,'')]])};
$('gauto').onclick=()=>act('auto');
HD.on('auto',m=>{let n=0;D.forEach(r=>{if(!r.g&&m.map[r.k]){r.g=m.map[r.k];n++}});work(false);draw();toast(n?`Đã phân nhóm ${n} bản vẽ theo bộ môn`:'Không có bản vẽ nào phân nhóm thêm được')});
/* Đổi số hiệu hàng loạt: xem trước ngay trong bảng */
let md=0;/* 0 thay thế, 1 thêm, 2 đánh số */const unpv=()=>{pv=null;$('dr').className='draw';$('dr').innerHTML='';draw()};
function batch(){const s=sel(),L=s.length>1?s:D.some(r=>r.c)?D.filter(r=>r.c):V;const pre=(L[0]?L[0].num:'').replace(/\d+$/,'');
 const ui=()=>{$('dr').className='draw on';$('dr').innerHTML=`<h3>Đổi số hiệu hàng loạt</h3><p>Áp cho <b>${L.length}</b> bản vẽ ${s.length>1?'đang chọn':D.some(r=>r.c)?'đã tích':'đang hiện'}. Số mới hiện ngay trong bảng.</p><div class="seg">${['Thay thế','Thêm','Đánh số'].map((x,i)=>`<button data-m="${i}" class="${md==i?'on':''}">${x}</button>`).join('')}</div>`
  +[`<label class="f">Tìm<input id="b1" value="${e(pre)}"></label><label class="f">Thay bằng<input id="b2" value="${e(pre)}"></label><label class="c"><input type="checkbox" id="b3" checked> Chỉ thay ở đầu số hiệu</label>`,`<label class="f">Thêm vào trước<input id="b1"></label><label class="f">Thêm vào sau<input id="b2"></label>`,`<label class="f">Phần đầu<input id="b1" value="${e(pre)}"></label><div class="two"><label class="f">Bắt đầu từ<input id="b2" value="1" inputmode="numeric"></label><label class="f">Bước nhảy<input id="b3" value="1" inputmode="numeric"></label><label class="f">Số chữ số<input id="b4" value="2" inputmode="numeric"></label><label class="f">Phần cuối<input id="b5"></label></div>`][md]
  +`<div id="bs"></div><div class="r"><button class="btn" id="bx">Thôi</button><button class="btn pri" id="bo">Áp dụng</button></div>`;
  $('dr').querySelectorAll('[data-m]').forEach(b=>b.onclick=()=>{md=+b.dataset.m;HD.remember('kieu',md);ui()});$('dr').querySelectorAll('input').forEach(x=>x.oninput=calc);$('bx').onclick=unpv;$('bo').onclick=()=>{const n=[...pv].filter(([r,x])=>r.num!=x).length;pv.forEach((x,r)=>{if(r.num!=x){r.num=x;r.err=null}});unpv();toast(`Đã đổi ${n} số hiệu trong bảng. Bấm Lưu để ghi vào Revit.`)};$('b1').focus();calc()};
 const calc=()=>{const v=i=>$(i)?$(i).value:'';pv=new Map(L.map((r,i)=>{let n=r.num;if(md==0){const a=v('b1'),b=v('b2');if(a)n=$('b3').checked?(n.startsWith(a)?b+n.slice(a.length):n):n.split(a).join(b)}else if(md==1)n=v('b1')+n+v('b2');else n=v('b1')+String((parseInt(v('b2'))||0)+i*(parseInt(v('b3'))||1)).padStart(Math.min(6,parseInt(v('b4'))||1),'0')+v('b5');return[r,n]}));draw();const d=L.filter(isDup).length,c=L.filter(r=>pv.get(r)!=r.num).length;$('bs').innerHTML=d?`<span class="pill er">${d} số hiệu trùng hoặc trống</span>`:`<span class="pill ${c?'ok':'no'}">${c?`${c} số hiệu sẽ đổi`:'Chưa có gì đổi'}</span>`;$('bo').disabled=d>0||!c};ui()}
$('batch').onclick=()=>{if(!busy&&D.length){md=+HD.mem('kieu',0)||0;batch()}};
$('imp').onclick=()=>under($('imp'),[['Chọn file Excel hoặc CSV',()=>act('file')],['Dán bảng vừa chép trong Excel',()=>act('clip')]]);
const n=()=>D.filter(r=>r.c).length;
for(const i of['copy','xls','save'])$(i).onclick=()=>act(i);
/* Xuất PDF / CAD: ngăn bên phải, bảng vẫn tích thêm bớt được trong lúc mở */
let xk='';function xport(k){if(busy)return;if(pv)unpv();const K=k=='pdf'?'PDF':'CAD',g1=()=>HD.mem(k+'1','1')=='1';
 const ui=()=>{const a=g1(),nm=$('xn')?$('xn').value:null;xk=k;$('dr').className='draw on';$('dr').innerHTML=`<h3>Xuất ${K}</h3><p id="xs"></p><div class="seg"><button data-x="1" class="${a?'on':''}">Gộp 1 file</button><button data-x="0" class="${a?'':'on'}">Mỗi bản vẽ 1 file</button></div>`
  +(a?`<label class="f">Tên file<input id="xn" spellcheck="false"></label>`:'')+`<label class="f">Thư mục lưu<span class="xd"><input id="xd" spellcheck="false"><button class="btn" id="xb">Chọn</button></span></label>`
  +(k=='cad'&&!a?`<label class="c"><input type="checkbox" id="xr"> Gộp Xref vào bản vẽ</label>`:'')+`<div id="xw"></div><div class="r"><button class="btn" id="xx">Thôi</button><button class="btn pri" id="xgo"></button></div>`;
  if(a)$('xn').value=nm||xname();$('xd').value=HD.mem('xdir',xdir);$('xd').onchange=()=>HD.remember('xdir',$('xd').value.trim());if($('xr')){$('xr').checked=HD.mem('xref','1')=='1';$('xr').onchange=()=>HD.remember('xref',$('xr').checked?1:0)}
  $('dr').querySelectorAll('[data-x]').forEach(b=>b.onclick=()=>{HD.remember(k+'1',b.dataset.x);ui()});$('xx').onclick=unpv;$('xb').onclick=()=>HD.send('xdir',{v:$('xd').value});
  $('xgo').onclick=()=>{const d=$('xd').value.trim(),n=$('xn')?$('xn').value.trim():'';if(!d){$('xd').focus();return toast('Chọn thư mục lưu trước.',true)}if($('xn')&&!n){$('xn').focus();return toast('Nhập tên file trước.',true)}flush();work(true);foot(0);HD.send('xport',{k,one:g1(),name:n,dir:d,xref:$('xr')?$('xr').checked:true})};draw()};ui()}
/* Tên gợi ý: các bản vẽ đã tích cùng một nhóm thì lấy tên nhóm */
let xdir='',xproj='';const xname=()=>{const s=new Set(D.filter(r=>r.c).map(r=>r.g));return(s.size==1&&[...s][0]||xproj||'HoSoBanVe').replace(/[<>:"\/\\|?*]/g,'_')};
const xfoot=()=>{const c=D.filter(r=>r.c),m=c.filter(mod).length;$('xs').innerHTML=c.length?`<b>${c.length}</b> bản vẽ đã tích trong bảng.`:'Tích bản vẽ cần xuất trong bảng.';$('xw').innerHTML=m?`<p class="xn"><b>${m}</b> bản vẽ có phần sửa chưa lưu. File xuất ra vẫn theo nội dung đang có trong Revit, muốn đổi thì bấm Lưu vào Revit trước.</p>`:'';$('xgo').disabled=!c.length||busy;$('xgo').textContent=busy?'Đang xuất...':!c.length?'Xuất':$('xn')?'Xuất 1 file':`Xuất ${c.length} file`};
HD.on('xask',m=>{work(false);foot(0);HD.ask('Ghi đè file đã có?',m.m,'Ghi đè',()=>{work(true);foot(0);HD.send('xport',Object.assign({},m.job,{over:true}))})});
$('pdf').onclick=()=>xport('pdf');$('cad').onclick=()=>xport('cad');HD.on('xdir',m=>{HD.remember('xdir',m.v);if($('xd'))$('xd').value=m.v});
$('oa').onchange=()=>HD.remember('mo',$('oa').checked?1:0);
HD.on('rows',m=>{D=m.rows;xdir=m.xdir||'';xproj=m.proj||'';extra=m.groups||[];order=[...extra];custom=!!m.custom;pv=null;last='';$('dr').className='draw';$('dr').innerHTML='';$('oa').checked=HD.mem('mo','1')=='1';work(false);draw();$('sc').focus();if(m.m)toast(m.m)});
HD.on('say',m=>{work(false);foot(0);if(m.m)toast(m.m,m.bad)});
}
