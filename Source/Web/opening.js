/* Trang Mở Lỗ Tường, Dầm. C# tính size lỗ và vẽ hình; trang gửi cfg, src, tick, edit, row, scan, build. C# gửi: cfg, data, pic, ask, msg. */
let A=[],vis=[],busy=false,cur='',ready=false,lv='',ed=null;
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)},num=s=>{s=String(s).trim().replace(',','.');return s&&isFinite(s)?+s:NaN},good=v=>v>=0&&v<=2000;
const lock=v=>{busy=v;document.body.classList.toggle('busy',v);g.lock(v);info()};
const g=HD.grid({scroll:$('sc'),body:$('tb'),head:$('ha'),cols:8,can:r=>!r.blk,cls:r=>r.blk?'blk':r.k=='warn'?'warn':'',empty:()=>A.length?'Không có dòng nào khớp phần đang tìm.':'Chưa có chỗ xuyên nào. Quét ống trước.',
 row:r=>`<td>${HD.esc(r.kind)}<small>${HD.esc(r.size)}</small></td><td title="${HD.esc(r.tip)}">${HD.esc(r.host)}<small>${HD.esc(r.at)}</small></td><td class="r${r.blk?'':' e'}" data-k="ox">${r.ox}</td><td class="r${r.blk||r.rd?'':' e'}" data-k="oy">${r.oy}</td><td class="r"><b>${r.w}</b></td><td class="r">${r.bot}</td><td class="${r.k}">${HD.esc(r.st)}</td>`,
 change:()=>{const d=A.filter(r=>r.c!=r.c0);if(d.length&&ready){for(const v of[true,false]){const l=d.filter(r=>r.c==v);if(l.length)HD.send('tick',{ids:l.map(r=>r.i),v})}d.forEach(r=>r.c0=r.c)}
  const i=[...$('tb').children].findIndex(t=>t.classList.contains('cur'));if(vis[i]&&vis[i].i!=cur){cur=vis[i].i;pic()}info()}});
let tp=0;const pic=()=>{clearTimeout(tp);tp=setTimeout(()=>{const p=$('pic');if(ready)HD.send('row',{i:cur,w:p.clientWidth,h:p.clientHeight,s:devicePixelRatio||1})},60)};
const cfgOk=()=>['ox','oy','or'].every(k=>good(num($(k).value)));
function info(){const n=A.filter(r=>r.c).length,w=A.filter(r=>r.k=='warn'&&!r.blk).length;$('tot').textContent=A.length?`${A.length} chỗ xuyên, đang tích ${n}${w?', '+w+' chỗ cần xem lại (dòng cam, tích để vẫn tạo)':''}. Đáy lỗ tính theo ${lv}, mm.`:'';$('go').textContent=n?`Tạo ${n} lỗ`:'Tạo lỗ';$('go').disabled=busy||!n||!cfgOk();$('pick').disabled=$('view').disabled=busy}
const show=keep=>{const q=HD.flat($('q').value).trim().split(/\s+/).filter(Boolean);vis=A.filter(r=>q.every(w=>HD.flat([r.kind,r.size,r.host,r.at,r.w,r.st].join(' ')).includes(w)));g.show(vis,keep);const i=vis.findIndex(r=>r.i==cur);if(i>=0)$('tb').children[i].classList.add('cur')};

/* Độ hở, phạm vi */
let tc=0;
function note(){const v=['ox','oy','or'].map(k=>num($(k).value)),ok=v.map(good);['ox','oy','or'].forEach((k,i)=>$(k).classList.toggle('er',!ok[i]));const a=ok.every(Boolean),R=Math.round;$('ex').className=a?'':'er';$('ex').textContent=a?`Chưa tính bảo ôn: ống 500x300 ra lỗ ${R(500+2*v[0])}x${R(300+2*v[1])}, ống D114 ra lỗ D${R(114+2*v[2])}.`:'Độ hở phải là số từ 0 đến 2000 mm.';
 const cut=document.querySelector('[name=lk][value="1"]').checked;$('lt').className=cut?'wn':'';$('lt').textContent=cut?'File link sẽ bị sửa: tool sao lưu, mở file link, cắt lỗ, lưu rồi nạp lại. File workshared, cloud hoặc khác đời Revit tự chuyển sang khối lỗ chờ.':'Khối lỗ nằm trong file đang vẽ, ghi size, cao độ đáy, tên file link ở Comments để gửi bên kiến trúc, kết cấu.';info()}
for(const k of['ox','oy','or'])$(k).oninput=()=>{note();clearTimeout(tc);if(good(num($(k).value)))tc=setTimeout(()=>HD.send('cfg',{k,v:$(k).value.trim()}),180)};
for(const k of['ins','wall','beam'])$(k).onchange=()=>HD.send('cfg',{k,v:$(k).checked?'1':'0'});
document.querySelectorAll('[name=lk]').forEach(r=>r.onchange=()=>{note();HD.send('cfg',{k:'link',v:r.value})});
$('src').onchange=e=>HD.send('src',{n:e.target.dataset.n,on:e.target.checked});
$('q').oninput=()=>show(true);

/* Bấm dòng: Revit nhảy tới; bấm đúp số độ hở hoặc F2 để sửa, đang chọn nhiều dòng thì áp cả vùng */
const rowOf=t=>vis[[...$('tb').children].indexOf(t.closest('tr'))];
$('tb').addEventListener('mousedown',e=>{if(e.button||e.shiftKey||e.ctrlKey||e.target.closest('.ck,.ed')||busy)return;const r=rowOf(e.target);if(r)HD.send('zoom',{i:r.i})});
function edit(td){const r=rowOf(td);if(!r||ed||busy)return;const k=td.dataset.k,old=td.textContent;td.innerHTML='<input class="ed" inputmode="decimal" aria-label="Độ hở, mm">';ed=td.firstChild;ed.value=old;ed.select();
 const done=ok=>{if(!ed)return;const v=ed.value.trim();ed=null;td.textContent=old;if(ok&&v!=old){if(!good(num(v))){say('Độ hở phải là số từ 0 đến 2000 mm.',true);return}const s=[...$('tb').children].map((t,i)=>t.classList.contains('sel')?vis[i]:null).filter(x=>x&&!x.blk&&x.rd==r.rd),l=s.includes(r)?s:[r];HD.send('edit',{ids:l.map(x=>x.i),k,v})}$('sc').focus({preventScroll:true})};
 ed.onmousedown=e=>e.stopPropagation();ed.onblur=()=>done(true);ed.onkeydown=e=>{e.stopPropagation();if(e.key=='Enter'){e.preventDefault();done(true)}}}
$('tb').addEventListener('dblclick',e=>{const td=e.target.closest('td.e');if(td)edit(td)});
$('sc').addEventListener('keydown',e=>{if(e.key=='F2'&&e.target==$('sc')){const td=$('tb').querySelector('tr.cur td.e');if(td){e.preventDefault();edit(td)}}});

$('pick').onclick=()=>{lock(true);say('Quét khung hoặc bấm chọn ống trên Revit, xong bấm Finish. ESC để thôi.');HD.send('scan',{pick:true})};$('view').onclick=()=>{lock(true);say('Đang tìm ống trong view');HD.send('scan',{pick:false})};
$('go').onclick=()=>{if(busy)return;lock(true);say('Đang tạo '+A.filter(r=>r.c).length+' lỗ');HD.send('build')};
addEventListener('keydown',e=>{if(e.ctrlKey&&e.key.toLowerCase()=='f'){e.preventDefault();$('q').focus();$('q').select()}});
new ResizeObserver(()=>{if(cur)pic()}).observe($('pic'));

HD.on('cfg',m=>{for(const k of['ox','oy','or'])$(k).value=m[k];for(const k of['ins','wall','beam'])$(k).checked=m[k];document.querySelector(`[name=lk][value="${m.link}"]`).checked=true;ready=true;note()});
HD.on('data',m=>{const old=new Map(A.map(r=>[r.i,r]));A=m.rows.map(r=>{r.c0=r.c;const o=old.get(r.i);return o?Object.assign(o,r):r});lv=m.lv;if(m.src)$('src').innerHTML=m.src.map(s=>`<label class="o"><input type="checkbox" data-n="${HD.esc(s.n)}"${s.on?' checked':''}> ${HD.esc((s.link?'Link: ':'')+s.n)}</label>`).join('');$('scan').textContent=m.scan;
 if(!A.some(r=>r.i==cur))cur=(A.find(r=>!r.blk)||A[0]||{i:''}).i;if(m.free)lock(false);show(true);pic();if(m.msg!=null)say(m.msg,m.er)});
HD.on('pic',m=>{if(m.i!=cur)return;$('im').hidden=!m.img;if(m.img)$('im').src=m.img;$('pm').hidden=!!m.img;$('pm').textContent=m.m||''});
HD.on('ask',m=>{lock(false);say('');HD.ask(m.h,m.p,m.y,()=>{lock(true);say('Đang tạo lỗ');HD.send('yes')})});
HD.on('msg',m=>{lock(false);say(m.m,m.er)});
g.show([]);info();
