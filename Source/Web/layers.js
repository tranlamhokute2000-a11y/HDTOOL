/* Xuất CAD Quy Đổi Layer. C# gửi ctx {doc,act:{id,num,n,k},sheets,views,dir,acad}, map / set {rows:[{g,s,l,col,t,c,x,...}],m}, dir {v}, step {m}, say {m,bad,done}.
   Trang gửi: scan {ids}, rows {rows} (tự nhớ), set {k,rows}, load, store, dir, open, export {ids,...}. */
{
const e=HD.esc,GR={1:'Ống gió',2:'Ống nước',3:'Thiết bị',4:'Điện'},LT={Continuous:'',CENTER:'14 3 4 3',DASHED:'7 4',HIDDEN:'3 3',PHANTOM:'14 3 4 3 4 3',DOT:'1.5 4'};
const line=t=>`<svg viewBox="0 0 60 6"><path d="M0 3h60" stroke-dasharray="${LT[t]||''}"/></svg>`;
/* Màu ACI: đúng công thức của CadColorPickerDialog.GetAciRgb */
const H=[[255,0,0],[255,63,0],[255,127,0],[255,191,0],[255,255,0],[191,255,0],[127,255,0],[63,255,0],[0,255,0],[0,255,63],[0,255,127],[0,255,191],[0,255,255],[0,191,255],[0,127,255],[0,63,255],[0,0,255],[63,0,255],[127,0,255],[191,0,255],[255,0,255],[255,0,191],[255,0,127],[255,0,63]],
 F={1:'255,0,0',2:'255,255,0',3:'0,255,0',4:'0,255,255',5:'0,0,255',6:'255,0,255',7:'255,255,255',8:'128,128,128',9:'192,192,192',250:'51,51,51',251:'91,91,91',252:'132,132,132',253:'173,173,173',254:'214,214,214',255:'255,255,255'},D={0:1,2:.8,4:.5,6:.35,8:.25},P={1:.8,3:.65,5:.5,7:.35,9:.2};
const rgb=a=>{if(F[a])return`rgb(${F[a]})`;const h=H[Math.floor((a-10)/10)],o=a%10;return`rgb(${h.map(x=>Math.floor(o in D?x*D[o]:x*P[o]+255*(1-P[o])))})`};
let S={act:null,sheets:[],views:[]},R=[],V=[],L=[],p='act',f=0,busy=false,scan=false,undo=null,acad=true;
const list=()=>p=='sheet'?S.sheets:p=='view'?S.views:S.act?[S.act]:[],ids=()=>p=='act'?list().map(r=>r.id):list().filter(r=>r.c).map(r=>r.id);
let tt;const toast=(s,bad,u)=>{const t=$('toast');t.firstChild.textContent=s;undo=u||null;$('und').hidden=!u;t.className=bad?'toast bad':'toast';t.style.display='flex';clearTimeout(tt);tt=setTimeout(()=>t.style.display='none',bad||u?8000:3500)};
$('und').onclick=()=>{if(undo){R=undo;$('toast').style.display='none';draw();save()}};
/* Nguồn xuất */
const A=HD.grid({head:$('hs'),body:$('ts'),scroll:$('ss'),cols:2,can:()=>true,change:()=>{foot();ask()},empty:()=>$('q').value?'Không có tên nào khớp ô tìm.':p=='sheet'?'Dự án chưa có bản vẽ (Sheet) nào.':'Dự án chưa có khung nhìn nào.',
 row:r=>`<td>${r.num?`<b>${e(r.num)}</b> `:''}${e(r.n)}${r.k&&!r.num?`<small>${e(r.k)}</small>`:''}</td>`});
function src(){document.querySelectorAll('#tabs button').forEach(b=>b.classList.toggle('on',b.dataset.p==p));$('n1').textContent=S.sheets.length;$('n2').textContent=S.views.length;$('one').hidden=p!='act';$('many').hidden=p=='act';
 $('one').innerHTML=S.act?`${e(S.act.num?'Bản vẽ':S.act.k)}<b>${e((S.act.num?S.act.num+' ':'')+S.act.n)}</b><p>Đổi sang khung nhìn khác trong Revit thì mục này tự đổi theo.</p>`:'<b>Khung nhìn đang mở không xuất được</b><p>Mở một mặt bằng, mặt cắt, 3D hoặc bản vẽ trong Revit.</p>';
 const q=HD.flat($('q').value.trim());L=list().filter(r=>!q||HD.flat((r.num||'')+' '+r.n+' '+(r.k||'')).includes(q));if(p!='act')A.show(L,true);else{foot();ask()}}
$('tabs').onclick=v=>{const b=v.target.closest('button');if(b&&!busy){p=b.dataset.p;HD.remember('nguon',p);$('q').value='';src()}};$('q').oninput=src;
/* Đổi nguồn thì dò lại hệ thống đang hiện, chờ 0,35 giây cho xong đợt tích */
let last=null,ts;function ask(){const k=ids().join();if(k==last)return;last=k;clearTimeout(ts);save();scan=true;if(!k)R=R.filter(r=>r.x);draw();ts=setTimeout(()=>HD.send('scan',{ids:ids()}),k?350:0)}
/* Bảng layer */
const T=HD.grid({head:$('hck'),body:$('tb'),scroll:$('sc'),cols:6,can:()=>true,change:n=>{foot(n);[...$('tb').children].forEach((t,i)=>V[i]&&t.classList.toggle('off',!V[i].c));keep()},
 empty:()=>scan&&ids().length?'Đang dò hệ thống trên bản vẽ...':!ids().length?'Chọn bản vẽ hoặc khung nhìn ở cột trái để xem các hệ thống có trên đó.':f?'Không có hệ thống loại này trên bản vẽ đã chọn.':'Bản vẽ đã chọn không có hệ thống ống gió, ống nước, thiết bị hay điện. Vẫn xuất được, layer giữ như Revit.',
 row:r=>`<td class="sys" data-f="s">${e(r.s)}${r.x?'<small>Dòng tự thêm</small>':''}</td><td class="g">${r.x?`<button class="lt gx" tabindex="-1" title="Đổi loại">${GR[r.g]}</button>`:GR[r.g]||''}</td><td class="ly" data-f="l">${e(r.l)}</td><td><button class="cl" tabindex="-1" title="Đổi màu"><i style="background:${rgb(r.col)}"></i>${r.col}</button></td><td><button class="lt" tabindex="-1" title="Đổi kiểu nét">${line(r.t)}${e(r.t)}</button></td>`});
const sel=()=>[...$('tb').children].map((t,i)=>t.classList.contains('sel')?V[i]:null).filter(x=>x);
function draw(){const c=[0,1,2,3,4].map(g=>R.filter(r=>!g||r.g==g).length);if(f&&!c[f])f=0;$('flt').innerHTML=c.map((n,g)=>g&&!n?'':`<button data-g="${g}" class="${g==f?'on':''}">${g?GR[g]:'Tất cả'}<em>${n}</em></button>`).join('');V=R.filter(r=>!f||r.g==f);T.show(V,true)}
$('flt').onclick=v=>{const b=v.target.closest('button');if(b){f=+b.dataset.g;draw()}};
function foot(n){const k=ids().length,o=R.filter(r=>r.c).length;$('cnt').textContent=`${list().filter(r=>r.c).length} / ${list().length}`;$('del').hidden=!R.some(r=>r.x);$('del').disabled=busy||!sel().some(r=>r.x);$('add').disabled=$('set').disabled=busy||scan;
 if(!busy)$('st').innerHTML=!acad?'<span class="pill er">Không thấy AutoCAD trên máy</span> File vẫn xuất được, layer giữ như Revit.':!k?'Chưa chọn gì để xuất.':scan?'Đang dò hệ thống trên bản vẽ...':`<b>${o}</b> / ${R.length} hệ thống được quy đổi${o<R.length?', còn lại giữ layer của Revit':''}${n>1?`. Đang chọn ${n} dòng`:''}`;
 $('go').disabled=busy||!k||scan;$('go').textContent=k>1?`Xuất ${k} file CAD`:'Xuất CAD'}
/* sv null: chưa nhận bảng lần nào thì không gửi gì về (khỏi xóa bộ đã nhớ) */
let sv=null,kt;const keep=()=>{clearTimeout(kt);kt=setTimeout(save,400)},save=()=>{clearTimeout(kt);if(scan||sv===null)return;const j=JSON.stringify(R);if(j==sv)return;sv=j;HD.send('rows',{rows:R})};HD.on('close',save);
const copy=()=>R.map(r=>({...r}));
/* Một layer CAD chỉ có một màu, một kiểu nét: sửa một dòng thì các dòng cùng layer đổi theo */
const put=(l,o)=>{const nm=new Set(l.map(r=>r.l.toUpperCase()));let n=0;l.forEach(r=>Object.assign(r,o));R.forEach(r=>{if(!l.includes(r)&&nm.has(r.l.toUpperCase())){Object.assign(r,o);n++}});draw();save();if(n)toast(`${n} dòng khác cùng layer cũng đổi theo`)};
/* Bấm màu / kiểu nét trên dòng đang nằm trong vùng chọn thì giữ nguyên vùng chọn */
$('tb').addEventListener('mousedown',v=>{const b=v.target.closest('.cl,.lt');if(b&&!v.button&&!v.shiftKey&&!v.ctrlKey&&b.closest('tr').classList.contains('sel')){v.preventDefault();v.stopPropagation()}},true);
$('tb').addEventListener('click',v=>{const b=v.target.closest('.cl,.lt');if(!b||busy)return;const l=sel();if(!l.length)return;b.classList.contains('cl')?aci(b,l):b.classList.contains('gx')?menu(b,[1,2,3,4].map(g=>[GR[g],()=>{l.forEach(r=>{if(r.x)r.g=g});draw();save()}])):menu(b,Object.keys(LT).map(t=>[t,()=>put(l,{t}),line(t)]))});
$('tb').addEventListener('dblclick',v=>{const d=v.target.closest('td[data-f]');if(d)edit(V[[...$('tb').children].indexOf(d.parentNode)],d.dataset.f)});
$('sc').addEventListener('keydown',v=>{if(v.target!=$('sc')||busy)return;const s=sel();if(v.key=='F2'&&s.length){v.preventDefault();edit(s[0],'l')}if(v.key=='Delete'&&s.length)$('del').click()});
/* Sửa tên layer: đang chọn nhiều dòng thì cả vùng nhận cùng tên */
function edit(r,k){if(!r||busy||k=='s'&&!r.x)return;const i=V.indexOf(r),d=$('tb').children[i].querySelector(`[data-f=${k}]`),all=k=='l'&&sel().includes(r)?sel():[r];d.innerHTML='<input class="ed" spellcheck="false">';const x=d.firstChild;x.value=r[k];x.focus();x.select();let z=false;
 const end=(ok,nx)=>{if(z)return;z=true;const n=x.value.trim();if(ok&&n&&n!=r[k]){if(k=='l'&&/[<>\/\\":;?*|=,`]/.test(n))toast('Tên layer không được có các ký tự < > / \\ " : ; ? * | = , `',true);else{const same=k=='l'&&R.find(y=>!all.includes(y)&&y.l.toUpperCase()==n.toUpperCase());all.forEach(y=>{y[k]=n;if(same){y.col=same.col;y.t=same.t}});if(same)toast(`Layer ${same.l} đã có trong bảng, lấy luôn màu và kiểu nét của nó`);save()}}draw();$('sc').focus();if(nx&&V[i+1]&&all.length<2)edit(V[i+1],k)};
 x.onmousedown=x.ondblclick=v=>v.stopPropagation();x.onblur=()=>end(true);x.onkeydown=v=>{v.stopPropagation();if(v.key=='Enter')end(true,true)}}
/* Menu nhỏ và bảng màu ACI */
const place=b=>{const q=$('pop'),r=b.getBoundingClientRect();q.style.display='block';q.style.left=Math.max(8,Math.min(r.left,innerWidth-q.offsetWidth-8))+'px';q.style.top=(r.bottom+4+q.offsetHeight<innerHeight-8?r.bottom+4:Math.max(8,r.top-q.offsetHeight-4))+'px'},shut=()=>$('pop').style.display='none';
document.addEventListener('mousedown',v=>{if(!$('pop').contains(v.target))shut()},true);$('sc').addEventListener('scroll',shut);
function menu(b,l){const q=$('pop');q.innerHTML=l.map((i,k)=>i?`<button data-i="${k}">${i[2]||''}${e(i[0])}</button>`:'<hr>').join('');place(b);q.onclick=v=>{const x=v.target.closest('button');if(x){shut();l[x.dataset.i][1]()}}}
function aci(b,l){const q=$('pop'),c=l[0].col,bt=a=>`<button data-a="${a}" class="${a==c?'on':''}" style="background:${rgb(a)}" title="${a}" aria-label="Màu ${a}"></button>`;let m='';for(const o of[8,6,4,2,0,1,3,5,7,9])for(let h=1;h<=24;h++)m+=bt(h*10+o);
 q.innerHTML=`<div class="aci"><div class="m">${m}</div><div class="s">${[1,2,3,4,5,6,7,8,9,250,251,252,253,254,255].map(bt).join('')}</div><div class="b"><label>Số màu <input id="an" inputmode="numeric"></label><span>${l.length>1?`Áp cho ${l.length} dòng đang chọn`:e(l[0].l)}</span></div></div>`;place(b);const x=$('an');x.value=c;x.focus();x.select();
 q.onclick=v=>{const a=v.target.closest('[data-a]');if(a){shut();put(l,{col:+a.dataset.a});$('sc').focus()}};q.onmouseover=v=>{const a=v.target.closest('[data-a]');if(a)x.value=a.dataset.a};
 x.onkeydown=v=>{if(v.key!='Enter')return;const n=+x.value;if(Number.isInteger(n)&&n>0&&n<256){shut();put(l,{col:n});$('sc').focus()}else toast('Số màu AutoCAD từ 1 đến 255',true)}}
/* Bộ quy đổi */
$('set').onclick=()=>menu($('set'),[['Áp mẫu TCVN MEP',()=>HD.send('set',{k:'TCVN',rows:R})],['Áp mẫu AIA NCS',()=>HD.send('set',{k:'AIA',rows:R})],null,['Mở bộ quy đổi từ file...',()=>HD.send('load',{rows:R})],['Lưu bộ quy đổi ra file...',()=>HD.send('store',{rows:R})]]);
HD.on('set',m=>{const o=copy();R=m.rows;draw();save();toast(m.m,false,o)});
$('add').onclick=()=>{const r={g:f||1,s:'Hệ thống mới',l:'M-CUSTOM-LAYER',col:7,t:'Continuous',c:true,x:true};R.push(r);draw();$('sc').scrollTop=1e6;edit(r,'s')};
$('del').onclick=()=>{const s=sel().filter(r=>r.x);if(!s.length||busy)return;const o=copy();R=R.filter(r=>!s.includes(r));draw();save();toast(`Đã xóa ${s.length} dòng tự thêm`,false,o)};
/* Tùy chọn xuất, tự nhớ */
for(const i of['nm','ver'])$(i).onchange=()=>HD.remember(i,$(i).value);for(const i of['xr','op'])$(i).onchange=()=>HD.remember(i,$(i).checked?1:0);
$('dir').onchange=()=>HD.remember('dir',$('dir').value.trim());$('br').onclick=()=>HD.send('dir',{v:$('dir').value});HD.on('dir',m=>{$('dir').value=m.v;HD.remember('dir',m.v)});$('od').onclick=()=>HD.send('open',{v:$('dir').value.trim()});
$('go').onclick=()=>{const d=$('dir').value.trim();if(!d){toast('Chọn thư mục lưu trước.',true);return $('dir').focus()}save();work(true);const k=ids().length;$('st').textContent=`Đang xuất ${k} file. Revit bận trong lúc này.`;HD.send('export',{ids:ids(),rows:R,dir:d,nm:+$('nm').value,ver:$('ver').value,xref:$('xr').checked,open:$('op').checked})};
const work=v=>{busy=v;document.body.classList.toggle('busy',v);T.lock(v);A.lock(v);foot()};
HD.on('say',m=>{work(false);if(m.done){$('st').innerHTML=`<span class="pill ${m.bad?'er':'ok'}">${m.bad?'Có lỗi':'Đã xuất'}</span> ${e(m.m)}`;$('od').hidden=false}else toast(m.m,m.bad)});
HD.on('map',m=>{if(document.querySelector('.ed'))document.querySelector('.ed').blur();shut();R=m.rows;sv=JSON.stringify(R);scan=false;draw();if(m.m)toast(m.m,m.bad)});
HD.on('step',m=>{if(busy)$('st').textContent=m.m});
HD.on('ctx',m=>{const old=new Set(m.doc!=S.doc?[]:[...S.sheets,...S.views].filter(r=>r.c).map(r=>r.id));S=m;acad=m.acad!==false;[...S.sheets,...S.views].forEach(r=>r.c=old.has(r.id));p=HD.mem('nguon','act');$('dir').value=HD.mem('dir',m.dir);$('nm').value=HD.mem('nm','0');$('ver').value=HD.mem('ver','2018');$('xr').checked=HD.mem('xr','1')=='1';$('op').checked=HD.mem('op','1')=='1';last=null;src();$('sc').focus()});
}
