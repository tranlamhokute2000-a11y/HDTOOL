/* Trang Tổng Hợp Family 3D. C# gửi: fam, shape, cats, msg. Bảng chỉ vẽ dòng đang thấy. */
const RH=34,col=new Intl.Collator('vi',{numeric:true,sensitivity:'base'}).compare,nf=v=>Number(v).toLocaleString('vi-VN');
let G=[],F=[],rows=[],cats=null,grp='',sort=null,sel=new Set(),cur=-1,anc=-1,pick={},busy=false,placing=false,shown='',S={},wantSel=null;
const V=view3d($('cv'),()=>document.documentElement.classList.contains('dark')?[[148,163,196],[15,23,42]]:[[176,190,214],[51,65,85]]);
const say=(m,er)=>{$('st').textContent=m||'';$('st').classList.toggle('er',!!er)};
const lock=v=>{busy=v;document.body.classList.toggle('busy',v);info()};
const one=()=>rows[cur],typ=r=>r.t[Math.min(r.t.length-1,pick[r.i]!=null?pick[r.i]:r.hit>=0?r.hit:0)],chosen=()=>rows.filter(r=>sel.has(r));

/* Cột chuyên ngành: nhóm nào có nhiều Category thì mở ra được từng Category */
function side(){const n={},c={};F.forEach(r=>{n[r.g]=(n[r.g]||0)+1;(c[r.g]=c[r.g]||{})[r.c]=(c[r.g][r.c]||0)+1});const g0=grp.split('|')[0];
 let h=`<button data-g=""${grp?'':' class="on"'}><span>Tất cả</span><em>${nf(F.length)}</em></button><hr>`;
 G.forEach((g,i)=>{if(!n[i])return;h+=`<button data-g="${i}"${grp==String(i)?' class="on"':''}><span>${HD.esc(g)}</span><em>${nf(n[i])}</em></button>`;const k=Object.keys(c[i]);if(g0==String(i)&&k.length>1)k.sort(col).forEach(x=>h+=`<button class="sub${grp==i+'|'+x?' on':''}" data-g="${HD.esc(i+'|'+x)}"><span>${HD.esc(x)}</span><em>${nf(c[i][x])}</em></button>`)});
 $('side').innerHTML=h}
$('side').onclick=e=>{const b=e.target.closest('button');if(!b)return;grp=b.dataset.g;HD.remember('fam_nhom',grp);side();filter()};

/* Lọc: từ nào nằm ở tên Type thì chọn sẵn Type đó */
function filter(keep){const q=HD.flat($('q').value).trim().split(/\s+/).filter(Boolean),[g,c]=grp?[grp.split('|')[0],grp.split('|').slice(1).join('|')]:['',''],old=keep||one()&&one().i;
 rows=F.filter(r=>{if(g&&(String(r.g)!=g||c&&r.c!=c))return false;r.hit=-1;if(!q.length)return true;r._f=r._f||HD.flat(r.n+' '+r.c+' '+G[r.g]);const left=q.filter(w=>!r._f.includes(w));if(!left.length)return true;r._t=r._t||r.t.map(t=>HD.flat(t[1]));r.hit=r._t.findIndex(t=>left.every(w=>t.includes(w)));return r.hit>=0});
 if(sort){const f=sort.k=='t'?(a,b)=>a.t.length-b.t.length:(a,b)=>col(a[sort.k],b[sort.k]);rows.sort((a,b)=>f(a,b)*sort.v||col(a.n,b.n))}
 const i=Math.max(0,rows.findIndex(r=>r.i==old));sel.clear();cur=anc=rows.length?i:-1;if(rows.length)sel.add(rows[i]);head();$('sc').scrollTop=0;if(i)seen(i);body(true);open(true)}
const head=()=>$('hd').querySelectorAll('th').forEach(t=>{const k=t.dataset.k,s=sort&&sort.k==k;t.textContent={n:'Tên family',t:'Số type',c:'Category'}[k]+(s?sort.v>0?' ▲':' ▼':'');t.setAttribute('aria-sort',s?sort.v>0?'ascending':'descending':'none')});
$('hd').onclick=e=>{const t=e.target.closest('th');if(!t)return;const k=t.dataset.k;sort=sort&&sort.k==k?sort.v>0?{k,v:-1}:null:{k,v:1};if(!sort)F.sort((a,b)=>a.g-b.g||col(a.n,b.n));filter()};
let a0=-1,b0=-1;
function body(force){const s=$('sc'),a=Math.max(0,Math.floor(s.scrollTop/RH)-8),b=Math.min(rows.length,a+Math.ceil(s.clientHeight/RH)+18);if(!force&&a==a0&&b==b0)return;a0=a;b0=b;const gap=n=>n?`<tr class="sp"><td colspan="3" style="height:${n*RH}px"></td></tr>`:'';
 $('tb').innerHTML=gap(a)+rows.slice(a,b).map((r,i)=>`<tr data-i="${a+i}" class="${sel.has(r)?'sel':''}${a+i==cur?' cur':''}"><td title="${HD.esc(r.n)}">${HD.esc(r.n)}${r.hit>=0?`<small>${HD.esc(r.t[r.hit][1])}</small>`:''}</td><td class="r">${r.t.length}</td><td title="${HD.esc(r.c)}">${HD.esc(r.c)}</td></tr>`).join('')+gap(rows.length-b);
 $('em').hidden=rows.length>0||busy;$('em').textContent=F.length?'Không có family nào khớp phần đang tìm.':'Dự án chưa tải family nào.';$('cnt').textContent=F.length?(rows.length==F.length?nf(F.length)+' family':nf(rows.length)+' / '+nf(F.length)+' family'):''}
$('sc').onscroll=()=>body();new ResizeObserver(()=>body()).observe($('sc'));
const paint=()=>{$('tb').querySelectorAll('tr[data-i]').forEach(t=>{const i=+t.dataset.i;t.classList.toggle('sel',sel.has(rows[i]));t.classList.toggle('cur',i==cur)});open()};
const seen=i=>{const s=$('sc'),y=i*RH;if(y<s.scrollTop)s.scrollTop=y;else if(y+RH+36>s.scrollTop+s.clientHeight)s.scrollTop=y+RH+36-s.clientHeight;body()};
const rng=(a,b)=>{sel.clear();for(let i=Math.min(a,b);i<=Math.max(a,b);i++)sel.add(rows[i])},go=i=>{sel.clear();sel.add(rows[i]);cur=anc=i},all=()=>{sel=new Set(rows);paint()};
const at=e=>{const t=e.target.closest('tr[data-i]');return t?+t.dataset.i:-1};let dr=false;
$('tb').addEventListener('mousedown',e=>{const i=at(e);if(i<0)return;e.preventDefault();$('sc').focus({preventScroll:true});if(e.button==2){if(!sel.has(rows[i])){go(i);paint()}return}if(e.button)return;
 if(e.shiftKey&&anc>=0)rng(anc,i);else if(e.ctrlKey){sel.has(rows[i])?sel.delete(rows[i]):sel.add(rows[i]);anc=i}else{go(i);dr=true}cur=i;paint()});
$('tb').addEventListener('mouseover',e=>{if(!dr)return;if(!(e.buttons&1)){dr=false;return}const i=at(e);if(i>=0&&i!=cur){cur=i;rng(anc,i);paint()}});addEventListener('mouseup',()=>dr=false);
$('tb').addEventListener('dblclick',e=>{if(at(e)>=0&&!e.ctrlKey&&!e.shiftKey)place()});
$('sc').addEventListener('keydown',e=>{const k=e.key.toLowerCase(),pg=Math.floor(($('sc').clientHeight-36)/RH),t={arrowdown:cur+1,arrowup:cur-1,pagedown:cur+pg,pageup:cur-pg,home:0,end:rows.length-1}[k];
 if(e.ctrlKey&&k=='a'){e.preventDefault();all()}else if(e.ctrlKey&&k=='c'){e.preventDefault();copy()}else if(k=='enter'){e.preventDefault();place()}
 else if(t!=null&&rows.length){e.preventDefault();cur=Math.max(0,Math.min(rows.length-1,t));if(e.shiftKey&&anc>=0)rng(anc,cur);else go(cur);seen(cur);paint()}});

/* Khung bên phải */
let ts=0;
function open(force){const r=one(),t=r&&typ(r),k=r?r.i+'|'+t[0]:'';info();if(k==shown&&!force)return;const same=r&&shown.split('|')[0]==r.i;shown=k;
 $('ins').classList.toggle('no',!r);$('fn').textContent=r?r.n:'';$('fc').textContent=r?r.c:'';$('tn').textContent=r?r.t.length+' loại':'';if(!same||force)$('cb').hidden=true;
 $('tl').innerHTML=r?r.t.map((x,i)=>`<button tabindex="-1" data-i="${i}"${x==t?' class="on"':''}>${HD.esc(x[1])}</button>`).join(''):'';const on=$('tl').querySelector('.on');if(on)on.scrollIntoView({block:'nearest'});
 if(!r){V.set(null,null);$('im').hidden=true;$('vm').textContent='';$('pr').innerHTML='';$('chg').disabled=true;return}
 const s=S[t[0]];if(s){draw(s);return}
 V.set(null,null);$('im').hidden=true;$('pr').innerHTML='';$('vm').textContent=placing?'Hình hiện sau khi đặt xong':'Đang dựng hình 3D';$('chg').disabled=true;
 clearTimeout(ts);ts=setTimeout(()=>HD.send('type',{fam:r.i,id:t[0]}),same?0:120)}
function draw(s){V.set(s.T,s.L);$('im').hidden=!s.img;if(s.img)$('im').src=s.img;else $('im').removeAttribute('src');$('vs').hidden=!!s.img;$('vm').textContent=s.img||!V.empty?'':s.er||'Family này không có hình để xem';
 $('pr').innerHTML=s.ps&&s.ps.length?s.ps.map(p=>`<div><span>${HD.esc(p[0])}</span><span>${HD.esc(p[1])}</span></div>`).join(''):'<p>Type này không có thông số nào có giá trị.</p>';$('chg').disabled=!!s.no||busy;$('chg').title=s.no||''}
$('tl').onclick=e=>{const b=e.target.closest('button'),r=one();if(!b||!r)return;pick[r.i]=+b.dataset.i;open();$('tl').focus({preventScroll:true})};
$('tl').addEventListener('keydown',e=>{const r=one();if(!r)return;const i=r.t.indexOf(typ(r)),t=e.key=='ArrowDown'?i+1:e.key=='ArrowUp'?i-1:null;if(e.key=='Enter'){e.preventDefault();place()}if(t==null)return;e.preventDefault();pick[r.i]=Math.max(0,Math.min(r.t.length-1,t));open()});
$('vs').onclick=e=>{if(e.target.dataset.v)V.look(e.target.dataset.v)};
$('split').onmousedown=e=>{e.preventDefault();const w=$('ins').offsetWidth,x=e.clientX,mv=v=>{const n=Math.max(300,Math.min(innerWidth-560,w+x-v.clientX));$('wrap').style.setProperty('--ins',n+'px')},up=()=>{removeEventListener('mousemove',mv);removeEventListener('mouseup',up);HD.remember('fam_rong',$('ins').offsetWidth)};addEventListener('mousemove',mv);addEventListener('mouseup',up)};

/* Đặt, chép, đổi Category */
function info(){const r=one(),n=sel.size;$('tot').textContent=r?(n>1?'Đang chọn '+nf(n)+' family. Sẽ đặt: ':'Sẽ đặt: ')+r.n+' / '+typ(r)[1]:'';$('place').disabled=!r||busy||placing;$('load').disabled=busy||placing}
function place(){const r=one();if(!r||busy||placing)return;placing=true;info();say('Bấm lên bản vẽ Revit để đặt. Ấn ESC trong Revit để thôi.');HD.send('place',{id:typ(r)[0],n:r.n+' / '+typ(r)[1],hide:$('hid').checked})}
const copy=()=>{const l=chosen();if(l.length){HD.send('copy',{s:l.map(r=>r.n+'\t'+r.c+'\t'+r.t.map(t=>t[1]).join(', ')).join('\r\n')});say('Đã chép '+nf(l.length)+' family.')}};
let CF=[];
function change(){const l=chosen();if(!l.length||busy)return;CF=l;if(!cats){HD.send('cats');say('Đang lấy danh sách Category');return}
 $('cl').textContent=l.length>1?'Đổi '+nf(l.length)+' family đang chọn sang':'Đổi '+l[0].n+' sang';$('nc').innerHTML=cats.map(c=>`<option value="${c[0]}">${HD.esc(c[1])}</option>`).join('');const i=cats.findIndex(c=>c[1]==l[0].c);$('nc').selectedIndex=i<0?0:i;$('cb').hidden=false;cw();$('nc').focus();$('cb').scrollIntoView({block:'nearest'})}
const cw=()=>{const t=cats[$('nc').selectedIndex],same=!t||CF.every(r=>r.c==t[1]);$('go').disabled=same||busy;$('cw').textContent=same?'Chọn Category khác Category hiện tại.':'Đối tượng đã vẽ đổi theo, thông số type giữ nguyên.'};
$('nc').onchange=cw;$('chg').onclick=()=>{if(!$('cb').hidden){$('cb').hidden=true;return}if(!sel.has(one())){sel.clear();sel.add(one());paint()}change()};
$('go').onclick=()=>{const t=cats[$('nc').selectedIndex],l=CF.filter(r=>r.c!=t[1]);if(!l.length)return;HD.ask('Đổi Category',(l.length>1?nf(l.length)+' family':l[0].n)+' sẽ chuyển sang '+t[1]+'. Mọi đối tượng đã vẽ của '+(l.length>1?'các family này':'family này')+' đổi theo. Muốn quay lại thì Undo trong Revit.','Đổi',()=>{lock(true);say('Đang đổi Category, Revit có thể đứng vài giây');HD.send('cat',{ids:l.map(r=>r.i),to:+t[0]})})};
$('place').onclick=place;$('load').onclick=()=>{if(!busy&&!placing){lock(true);say('Đang đọc family');HD.send('load')}};$('q').oninput=()=>filter();$('hid').onchange=()=>HD.remember('fam_an',$('hid').checked?1:0);
$('q').onkeydown=e=>{if(e.key=='ArrowDown'){e.preventDefault();$('sc').focus()}if(e.key=='Enter'){e.preventDefault();place()}};
const menu=$('menu'),hide=()=>menu.style.display='none';
$('tb').addEventListener('contextmenu',e=>{e.preventDefault();if(!sel.size)return;menu.style.display='block';menu.style.left=Math.min(e.clientX,innerWidth-menu.offsetWidth-8)+'px';menu.style.top=Math.min(e.clientY,innerHeight-menu.offsetHeight-8)+'px'});
document.addEventListener('mousedown',e=>{if(!menu.contains(e.target))hide()});
menu.onclick=e=>{const m=e.target.dataset.m;if(!m)return;hide();if(m=='place')place();if(m=='cat')change();if(m=='copy')copy();if(m=='all')all()};
addEventListener('keydown',e=>{if(e.key=='F5'){e.preventDefault();$('load').click()}if(e.ctrlKey&&e.key.toLowerCase()=='f'){e.preventDefault();$('q').focus();$('q').select()}});

/* C# gửi xuống */
let first=true;
HD.on('fam',m=>{const old=one()&&one().n;G=m.groups;F=m.rows;if(m.fresh){S={};cats=null}const have=new Set(F.map(r=>r.i));for(const k in pick)if(!have.has(k))delete pick[k];
 if(first){first=false;grp=HD.mem('fam_nhom','');$('hid').checked=HD.mem('fam_an','0')=='1';const w=+HD.mem('fam_rong',0);if(w)$('wrap').style.setProperty('--ins',Math.max(300,w)+'px')}
 if(grp&&!F.some(r=>String(r.g)==grp.split('|')[0]&&(!grp.includes('|')||r.c==grp.split('|').slice(1).join('|'))))grp='';placing=false;lock(false);let want=m.sel||old,k=F.find(r=>r.n==want);side();filter(k&&k.i);
 if(m.sel&&k&&!rows.includes(k)){grp='';$('q').value='';side();filter(k.i)}say(m.msg||'',m.er)});
HD.on('shape',m=>{if(m.id==null)return;S[m.id]={T:V.f32(m.tri),L:V.f32(m.seg),img:m.img,ps:m.ps,no:m.no,er:m.er};const r=one();if(r&&typ(r)[0]==m.id)draw(S[m.id])});
HD.on('cats',m=>{cats=m.l;say('');change()});
HD.on('msg',m=>{const p=placing;placing=false;lock(false);say(m.m,m.er);if(p){const r=one();if(r&&!S[typ(r)[0]])open(true)}});
lock(true);say('Đang đọc family trong dự án');$('q').focus();
