/* Trang Ảnh Đã Chụp + kho ảnh theo dự án. C# gửi: cfg, kho (danh sách dự án), shots (ảnh của dự án đang chọn), th (ảnh nhỏ), thx (ảnh nhỏ đã đổi), img, prog, msg. */
let S=[],cur=null,ren=false,C={},run=null,src='',Z=1,X=0,Y=0,P={l:[],p:null},kho=false,sel=new Set,an=null,kf='';
const TH={};
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)},one=()=>S.find(s=>s.i==cur);
function state(){const s=one(),own=C.ENGINE!='1';$('ti').textContent=s?s.n:'Chưa có ảnh';document.querySelectorAll('#tab button').forEach(b=>b.classList.toggle('on',(b.dataset.v=='1')==ren));
 $('go').disabled=!s||run!=null||!s.d3||!s.op||own&&!s.can;$('go').title=s&&(!s.op||!s.can)?s.why||'':'';$('go').textContent=!own?'Mở Render Revit':s&&s.r?'Render lại':'Render ảnh';for(const b of['copy','save'])$(b).disabled=!s;$('name').disabled=!s;$('ro').hidden=!own;
 $('en').textContent=own?'Tool tự tính nắng, bóng đổ và phản xạ. Chạy nền, Revit vẫn dùng được. Vật liệu lấy theo màu, chưa có vân ảnh.':'Có vân vật liệu thật. Tự bấm Render trong hộp của Revit, Revit bận tới khi xong.';
 const w=[1920,2560,3840][+C.RES||0];$('rn').textContent=`Ảnh ra đúng ${w} x ${w*9/16} điểm ảnh.`;$('hide').checked=C.HIDE!='0';$('dir').value=C.dir||'';$('dir').title=C.dir||'';
 document.querySelectorAll('.ins .seg').forEach(g=>g.querySelectorAll('button').forEach(b=>b.classList.toggle('on',b.dataset.v==(C[g.dataset.k]||'0'))));
 for(const[n,k]of[['eng','ENGINE'],['sty','STYLE']])document.querySelector(`[name=${n}][value="${C[k]||0}"]`).checked=true}
function strip(){$('strip').innerHTML=S.map(s=>`<div class="th${s.i==cur?' on':''}" data-i="${s.i}" role="button" title="${HD.esc(s.n+' ('+s.v+')')}"><img alt="" draggable="false" data-th="${s.i}">${s.r?'<em>Render</em>':''}<span>${HD.esc(s.n)}</span>${run==s.i?'':'<button class="x" tabindex="-1" aria-label="Xóa ảnh này" title="Xóa ảnh này">×</button>'}</div>`).join('');const o=$('strip').querySelector('.on');if(o)o.scrollIntoView({inline:'nearest',block:'nearest'});thumbs($('strip'))}
const view=()=>{$('im').style.transform=Z==1?'':`translate(${X}px,${Y}px) scale(${Z})`;$('im').classList.toggle('z',Z>1)};
const pick=(i,r)=>{cur=i;const s=one();ren=r!=null?r:!!(s&&s.r);Z=1;X=Y=0;view();$('name').value=s?s.n:'';state();strip();if(!kho)say(s&&(!s.op||!s.can)?s.why:'');HD.send('pick',{i:cur||0,r:ren})};
$('strip').onclick=e=>{const t=e.target.closest('.th');if(!t)return;const i=+t.dataset.i;if(e.target.closest('.x')){drop([i]);return}pick(i)};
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
addEventListener('keydown',e=>{if(e.target.tagName=='INPUT'||!e.ctrlKey)return;const k=e.key.toLowerCase();if(kho)return;if(k=='c'){e.preventDefault();$('copy').click()}if(k=='s'){e.preventDefault();$('save').click()}});

/* Kho ảnh theo dự án */
const io=new IntersectionObserver(l=>{const q=[];for(const e of l)if(e.isIntersecting){io.unobserve(e.target);q.push(+e.target.dataset.th)}if(q.length)HD.send('th',{l:q})},{rootMargin:'300px'});
function thumbs(b){b.querySelectorAll('[data-th]').forEach(m=>{const t=TH[m.dataset.th];if(t){m.src=t;m.removeAttribute('data-th')}else io.observe(m)})}
const drop=l=>{l=l.filter(i=>i!=run);if(!l.length)return;const a=S.find(s=>s.i==l[0]);HD.ask(l.length>1?'Xóa '+l.length+' ảnh?':'Xóa ảnh này?',(l.length>1?'Các ảnh đang chọn':'"'+a.n+'"')+' cùng bản render sẽ bị xóa khỏi kho và chuyển vào Thùng rác Windows.','Xóa',()=>{const k=S.findIndex(s=>s.i==l[0]);HD.send('drops',{l});S=S.filter(s=>!l.includes(s.i));sel.clear();count();if(l.includes(cur)){const n=S[k]||S[S.length-1];pick(n?n.i:null)}else strip();grid();say(S.length?'Đã xóa '+l.length+' ảnh, lấy lại được trong Thùng rác.':'Dự án này chưa có ảnh. Bấm Chụp tiếp để chụp.')})};
const now=()=>P.l.find(p=>p.k==P.p),count=()=>{const p=now();if(p)p.c=S.length;prjs()};
function prjs(){$('prj').innerHTML=P.l.map(p=>`<option value="${HD.esc(p.k)}">${HD.esc(p.n)}${p.open?' (đang mở)':''}</option>`).join('');$('prj').value=P.p||'';$('prj').disabled=P.l.length<2;$('pn').textContent=S.length+' ảnh';
 $('kp').innerHTML=P.l.map(p=>`<button data-k="${HD.esc(p.k)}" class="${p.k==P.p?'on':''}"><span>${HD.esc(p.n)}</span>${p.open?'<em class="pill ok" style="font-style:normal">Đang mở</em>':''}<i>${p.c}</i></button>`).join('');$('ks').textContent=P.size?'Kho đang dùng '+P.size+'. '+P.dir:''}
const shown=()=>{const q=HD.flat($('kq').value).trim();return S.filter(s=>(kf==''||(kf=='1')==s.r)&&(!q||HD.flat(s.n+' '+s.v).includes(q)))};
const day=d=>{const t=new Date,f=x=>[x.getFullYear(),x.getMonth()+1,x.getDate()].map(n=>String(n).padStart(2,'0')).join('-'),y=new Date(t-864e5),k=d.slice(0,10),v=k.split('-').reverse().join('/');return k==f(t)?'Hôm nay, '+v:k==f(y)?'Hôm qua, '+v:v};
function grid(){if(!kho)return;const l=shown(),p=now();let g=null,o='';for(const s of l){const k=s.d.slice(0,10);if(k!=g){o+=(g?'</div>':'')+'<h4>'+day(s.d)+'</h4><div class="gr">';g=k}o+=`<div class="ph${sel.has(s.i)?' on':''}" data-i="${s.i}" title="${HD.esc(s.n)}"><img alt="" draggable="false" data-th="${s.i}">${s.r?'<em>Render</em>':''}<b>${HD.esc(s.n)}</b><small>${s.d.slice(11,16)}, ${HD.esc(s.v)}</small></div>`}
 $('kg').innerHTML=l.length?o+'</div>':`<div class="emp">${S.length?'Không có ảnh nào khớp bộ lọc.':'Dự án này chưa có ảnh.'}</div>`;$('kt').textContent=p?p.n:'Kho ảnh';document.querySelectorAll('#kf button').forEach(b=>b.classList.toggle('on',b.dataset.v==kf));thumbs($('kg'));mark()}
function mark(){$('kg').querySelectorAll('.ph').forEach(e=>e.classList.toggle('on',sel.has(+e.dataset.i)));$('kopen').disabled=sel.size!=1;for(const b of['kdel','kout'])$(b).disabled=!sel.size;if(kho)say(sel.size?'Đang chọn '+sel.size+' trong '+S.length+' ảnh.':S.length?S.length+' ảnh. Bấm đúp để mở, Shift hoặc Ctrl để chọn nhiều.':'Dự án này chưa có ảnh.')}
function mode(k){kho=k;$('xem').hidden=k;$('kho').hidden=!k;document.querySelectorAll('.k0').forEach(b=>b.hidden=k);document.querySelectorAll('.k1').forEach(b=>b.hidden=!k);document.querySelectorAll('#vs button').forEach(b=>b.classList.toggle('on',(b.dataset.s=='1')==k));if(k){sel=new Set(cur!=null&&S.some(s=>s.i==cur)?[cur]:[]);an=cur;grid();const o=$('kg').querySelector('.on');if(o)o.scrollIntoView({block:'nearest'});$('kg').focus()}else say(cur==null?'Dự án này chưa có ảnh. Bấm Chụp tiếp để chụp.':'')}
$('vs').onclick=e=>{const s=e.target.dataset.s;if(s!=null)mode(s=='1')};
const prj=k=>{if(k&&k!=P.p){sel.clear();$('kq').value='';kf='';HD.send('prj',{k})}};
$('prj').onchange=()=>prj($('prj').value);$('kp').onclick=e=>{const b=e.target.closest('button');if(b)prj(b.dataset.k)};
$('kf').onclick=e=>{const v=e.target.dataset.v;if(v!=null){kf=v;sel.clear();grid()}};$('kq').oninput=()=>{sel.clear();grid()};
const open1=i=>{mode(false);pick(i)};
function choose(i,e){const l=shown().map(s=>s.i);if(e.shiftKey&&an!=null&&l.includes(an)){const a=l.indexOf(an),b=l.indexOf(i);if(!e.ctrlKey)sel.clear();l.slice(Math.min(a,b),Math.max(a,b)+1).forEach(x=>sel.add(x))}else if(e.ctrlKey){sel.has(i)?sel.delete(i):sel.add(i);an=i}else{sel=new Set([i]);an=i}mark()}
$('kg').onmousedown=e=>{if(e.button)return;const t=e.target.closest('.ph');if(t)choose(+t.dataset.i,e);else if(e.target==$('kg')&&e.offsetX>$('kg').clientWidth)return;else{sel.clear();mark()}};
$('kg').ondblclick=e=>{const t=e.target.closest('.ph');if(t)open1(+t.dataset.i)};
$('kg').onkeydown=e=>{const l=shown().map(s=>s.i),c=$('kg').querySelector('.gr'),n=c?getComputedStyle(c).gridTemplateColumns.split(' ').length:1,m={ArrowRight:1,ArrowLeft:-1,ArrowDown:n,ArrowUp:-n}[e.key];
 if(e.ctrlKey&&e.key.toLowerCase()=='a'){e.preventDefault();sel=new Set(l);mark()}else if(e.key=='Delete'){drop([...sel])}else if(e.key=='Enter'&&sel.size==1){open1([...sel][0])}else if(m&&l.length){e.preventDefault();const k=Math.max(0,Math.min(l.length-1,(an==null?-1:l.indexOf(an))+m));sel=new Set([l[k]]);an=l[k];mark();$('kg').querySelector('[data-i="'+an+'"]').scrollIntoView({block:'nearest'})}};
$('kg').oncontextmenu=e=>{e.preventDefault();const t=e.target.closest('.ph');if(!t)return;const i=+t.dataset.i;if(!sel.has(i)){sel=new Set([i]);an=i;mark()}const c=$('ctx'),A=[...sel].length>1?[['kout','Lưu '+sel.size+' ảnh ra thư mục'],['kdel','Xóa '+sel.size+' ảnh']]:[['kopen','Mở ảnh'],['kcopy','Chép ảnh'],['kout','Lưu ra thư mục'],['kdel','Xóa ảnh']];c.innerHTML=A.map(a=>`<button data-a="${a[0]}">${a[1]}</button>`).join('');c.style.display='block';c.style.left=Math.min(e.clientX,innerWidth-c.offsetWidth-6)+'px';c.style.top=Math.min(e.clientY,innerHeight-c.offsetHeight-6)+'px'};
addEventListener('mousedown',e=>{if(!e.target.closest('#ctx'))$('ctx').style.display='none'});
$('ctx').onclick=e=>{const a=e.target.dataset.a;$('ctx').style.display='none';if(a=='kcopy'){const i=[...sel][0];HD.send('copy',{i,r:S.find(s=>s.i==i).r})}else if(a)$(a).click()};
$('kopen').onclick=()=>open1([...sel][0]);$('kdel').onclick=()=>drop([...sel]);$('kout').onclick=()=>HD.send('out',{l:[...sel]});$('kdir').onclick=()=>HD.send('khodir');
HD.on('thx',m=>{delete TH[m.i]});
HD.on('kho',m=>{P=m;prjs()});
HD.on('th',m=>{TH[m.i]=m.src;document.querySelectorAll('[data-th="'+m.i+'"]').forEach(x=>{x.src=m.src;x.removeAttribute('data-th')})});
mode(false);

HD.on('cfg',m=>{C=m.c;state()});
HD.on('shots',m=>{S=m.l;run=m.run;if(run==null){$('pg').hidden=true;$('stop').disabled=false}cur=m.cur;ren=m.r;const s=one();if(document.activeElement!=$('name')||!s)$('name').value=s?s.n:'';state();strip();prjs();grid();if(m.m!=null&&!kho)say(m.m,m.er)});
HD.on('img',m=>{if((m.i||null)!=cur||!!m.r!=ren)return;$('im').hidden=!m.src;if(m.src)$('im').src=m.src;$('pm').hidden=!!m.src;$('pm').textContent=cur==null?'Chưa có ảnh. Bấm Chụp tiếp để chụp.':run==cur?'Đang lấy mô hình':'Ảnh này chưa render.';$('sz').textContent=m.src?m.w+' x '+m.h:''});
HD.on('prog',m=>{$('pg').hidden=false;$('pt').textContent=m.m;$('pi').style.width=m.p*100+'%'});
HD.on('msg',m=>say(m.m,m.er));
