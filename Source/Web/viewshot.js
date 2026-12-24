/* Trang Ảnh Đã Chụp. C# gửi: cfg, shots, img, prog, msg. */
let S=[],cur=null,ren=false,C={},run=null,src='',Z=1,X=0,Y=0;
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)},one=()=>S.find(s=>s.i==cur);
function state(){const s=one(),own=C.ENGINE!='1';$('ti').textContent=s?s.n:'Chưa có ảnh';document.querySelectorAll('#tab button').forEach(b=>b.classList.toggle('on',(b.dataset.v=='1')==ren));
 $('go').disabled=!s||run!=null||!s.d3||own&&!s.can;$('go').textContent=!own?'Mở Render Revit':s&&s.r?'Render lại':'Render ảnh';for(const b of['copy','save'])$(b).disabled=!s;$('name').disabled=!s;$('ro').hidden=!own;
 $('en').textContent=own?'Tool tự tính nắng, bóng đổ và phản xạ. Chạy nền, Revit vẫn dùng được. Vật liệu lấy theo màu, chưa có vân ảnh.':'Có vân vật liệu thật. Tự bấm Render trong hộp của Revit, Revit bận tới khi xong.';
 const w=[1920,2560,3840][+C.RES||0];$('rn').textContent=`Ảnh ra đúng ${w} x ${w*9/16} điểm ảnh.`;$('hide').checked=C.HIDE!='0';$('dir').value=C.dir||'';$('dir').title=C.dir||'';
 document.querySelectorAll('.ins .seg').forEach(g=>g.querySelectorAll('button').forEach(b=>b.classList.toggle('on',b.dataset.v==(C[g.dataset.k]||'0'))));
 for(const[n,k]of[['eng','ENGINE'],['sty','STYLE']])document.querySelector(`[name=${n}][value="${C[k]||0}"]`).checked=true}
function strip(){$('strip').innerHTML=S.map(s=>`<div class="th${s.i==cur?' on':''}" data-i="${s.i}" role="button" title="${HD.esc(s.n+' ('+s.v+')')}"><img alt="" draggable="false" src="${s.t}">${s.r?'<em>Render</em>':''}<span>${HD.esc(s.n)}</span>${run==s.i?'':'<button class="x" tabindex="-1" aria-label="Bỏ ảnh này" title="Bỏ ảnh này">×</button>'}</div>`).join('');const o=$('strip').querySelector('.on');if(o)o.scrollIntoView({inline:'nearest',block:'nearest'})}
const view=()=>{$('im').style.transform=Z==1?'':`translate(${X}px,${Y}px) scale(${Z})`;$('im').classList.toggle('z',Z>1)};
const pick=(i,r)=>{cur=i;const s=one();ren=r!=null?r:!!(s&&s.r);Z=1;X=Y=0;view();$('name').value=s?s.n:'';state();strip();HD.send('pick',{i:cur||0,r:ren})};
$('strip').onclick=e=>{const t=e.target.closest('.th');if(!t)return;const i=+t.dataset.i;if(e.target.closest('.x')){const k=S.findIndex(s=>s.i==i),n=S[k+1]||S[k-1];HD.send('drop',{i});S.splice(k,1);if(cur==i)pick(n?n.i:null);else strip();if(!S.length)say('Chưa có ảnh. Bấm Chụp tiếp để chụp.');return}pick(i)};
$('strip').onkeydown=e=>{const k=S.findIndex(s=>s.i==cur),n=S[k+(e.key=='ArrowRight'?1:e.key=='ArrowLeft'?-1:0)];if(n&&n.i!=cur){e.preventDefault();pick(n.i)}};
$('tab').onclick=e=>{const v=e.target.dataset.v;if(v==null)return;const s=one();if(v=='1'&&s&&!s.r&&run!=cur)say('Ảnh này chưa render. Bấm Render ảnh.');pick(cur,v=='1')};
$('name').oninput=()=>{const s=one();if(!s)return;s.n=$('name').value.trim();$('ti').textContent=s.n;const t=$('strip').querySelector('.on span');if(t)t.textContent=s.n;HD.send('name',{i:cur,n:s.n})};
document.querySelectorAll('.ins .seg').forEach(g=>g.onclick=e=>{if(e.target.dataset.v){C[g.dataset.k]=e.target.dataset.v;HD.send('cfg',{k:g.dataset.k,v:e.target.dataset.v});state()}});
for(const[n,k]of[['eng','ENGINE'],['sty','STYLE']])document.querySelectorAll(`[name=${n}]`).forEach(r=>r.onchange=()=>{C[k]=r.value;HD.send('cfg',{k,v:r.value});state()});
$('hide').onchange=()=>{C.HIDE=$('hide').checked?'1':'0';HD.send('cfg',{k:'HIDE',v:C.HIDE})};
for(const[b,t]of[['bdir','dir'],['odir','opendir'],['next','next'],['copy','copy'],['save','save'],['stop','stop']])$(b).onclick=()=>{if(t=='stop')$('stop').disabled=true;HD.send(t,{i:cur||0,r:ren})};
$('go').onclick=()=>{if(run==null&&one())HD.send('go',{i:cur})};
/* Lăn chuột phóng ảnh, kéo để dời, bấm đúp về vừa khung */
$('pic').addEventListener('wheel',e=>{e.preventDefault();if($('im').hidden)return;const b=$('pic').getBoundingClientRect(),z=Math.max(1,Math.min(12,Z*Math.exp(-e.deltaY*.0014))),r=z/Z,mx=e.clientX-b.left-b.width/2,my=e.clientY-b.top-b.height/2;X=z==1?0:mx-(mx-X)*r;Y=z==1?0:my-(my-Y)*r;Z=z;view()},{passive:false});
let d=null;$('pic').addEventListener('mousedown',e=>{if(Z>1){d=[e.clientX-X,e.clientY-Y];e.preventDefault()}});addEventListener('mousemove',e=>{if(d){X=e.clientX-d[0];Y=e.clientY-d[1];view()}});addEventListener('mouseup',()=>d=null);$('pic').ondblclick=()=>{Z=1;X=Y=0;view()};
addEventListener('keydown',e=>{if(e.target.tagName=='INPUT'||!e.ctrlKey)return;const k=e.key.toLowerCase();if(k=='c'){e.preventDefault();$('copy').click()}if(k=='s'){e.preventDefault();$('save').click()}});

HD.on('cfg',m=>{C=m.c;state()});
HD.on('shots',m=>{S=m.l;run=m.run;if(run==null){$('pg').hidden=true;$('stop').disabled=false}cur=m.cur;ren=m.r;const s=one();if(document.activeElement!=$('name')||!s)$('name').value=s?s.n:'';state();strip();if(m.m!=null)say(m.m,m.er)});
HD.on('img',m=>{if((m.i||null)!=cur||!!m.r!=ren)return;$('im').hidden=!m.src;if(m.src)$('im').src=m.src;$('pm').hidden=!!m.src;$('pm').textContent=cur==null?'Chưa có ảnh. Bấm Chụp tiếp để chụp.':run==cur?'Đang lấy mô hình':'Ảnh này chưa render.';$('sz').textContent=m.src?m.w+' x '+m.h:''});
HD.on('prog',m=>{$('pg').hidden=false;$('pt').textContent=m.m;$('pi').style.width=m.p*100+'%'});
HD.on('msg',m=>say(m.m,m.er));
