/* HDTOOL - mã dùng chung của mọi trang WebView2 (V190). Trang dùng: HD.on, HD.send, HD.ask, HD.grid, HD.flat, HD.esc. */
'use strict';
const $=i=>document.getElementById(i);
const HD=(()=>{
 const host=window.chrome&&chrome.webview,fn={};
 const send=(t,o)=>{if(t=='close'&&fn.close)fn.close(); /* trang kịp gửi phần đang sửa */if(host)host.postMessage(Object.assign({t},o))};
 const on=(t,f)=>{fn[t]=f};
 const esc=s=>String(s==null?'':s).replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
 const flat=s=>String(s||'').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'').replace(/đ/g,'d');
 window.onerror=(m,u,l,c)=>send('error',{m:m+' ('+l+':'+c+')'});
 window.onunhandledrejection=e=>send('error',{m:String(e.reason)});

 /* Khung: thanh tiêu đề lấy từ <header data-nhom data-ten>, mép kéo, Sáng / Tối */
 const h=document.querySelector('header');h.className='topbar';
 h.innerHTML=`<div class="logo">HD</div><div class="crumb"><b>HDTOOL</b> / ${h.dataset.nhom?esc(h.dataset.nhom)+' / ':''}<b>${esc(h.dataset.ten)}</b></div>${h.innerHTML}<div class="seg" id="hdTheme"><button data-d="0">Sáng</button><button data-d="1">Tối</button></div><span class="esc">ESC để đóng</span><div class="wc"><button data-w="min" aria-label="Thu nhỏ"><svg viewBox="0 0 12 12"><path d="M1 6h10"/></svg></button><button data-w="max" aria-label="Phóng to"><svg viewBox="0 0 12 12"><rect x="1.5" y="1.5" width="9" height="9"/></svg></button><button class="x" data-w="close" aria-label="Đóng"><svg viewBox="0 0 12 12"><path d="M1 1l10 10M11 1L1 11"/></svg></button></div>`;
 h.addEventListener('mousedown',e=>{if(e.button==0&&!e.target.closest('button,input,select,label'))send('drag')});
 for(const[c,v]of Object.entries({t:12,b:15,l:10,r:11,tl:13,tr:14,bl:16,br:17})){const d=document.createElement('div');d.className='eg '+c;d.onmousedown=e=>{if(e.button==0){e.preventDefault();send('size',{h:v})}};document.body.append(d)}
 const theme=d=>{document.documentElement.classList.toggle('dark',d);h.querySelectorAll('#hdTheme button').forEach(b=>b.classList.toggle('on',(b.dataset.d=='1')==d))};
 document.addEventListener('click',e=>{const b=e.target.closest('button');if(!b)return;if(b.dataset.w)send(b.dataset.w);if(b.dataset.d){theme(b.dataset.d=='1');send('dark',{v:+b.dataset.d})}});

 /* Hộp hỏi: HD.ask(tiêu đề, nội dung, nút đồng ý, hàm) */
 const box=document.createElement('div');box.className='ask';box.setAttribute('role','dialog');box.setAttribute('aria-modal','true');
 box.innerHTML='<div><h3></h3><p></p><div class="r"><button class="btn">Để sau</button><button class="btn pri"></button></div></div>';document.body.append(box);
 let back=null;const[no,yes]=box.querySelectorAll('button');
 const shut=()=>{box.classList.remove('on');if(back)back.focus()};
 no.onclick=shut;
 box.addEventListener('keydown',e=>{if(e.key=='Tab'){e.preventDefault();(document.activeElement==yes?no:yes).focus()}});
 const ask=(t,p,y,f)=>{back=document.activeElement;box.querySelector('h3').textContent=t;box.querySelector('p').textContent=p;yes.textContent=y;yes.onclick=()=>{shut();f()};box.classList.add('on');yes.focus()};

 /* ESC đóng ngay cửa sổ; đang mở hộp hỏi thì chỉ đóng hộp hỏi (như MessageBox) */
 document.addEventListener('keydown',e=>{if(e.key!='Escape')return;e.preventDefault();e.stopPropagation();if(box.classList.contains('on'))shut();else send('close')},true);
 /* Lăn chuột không đổi giá trị ô chọn / ô số */
 addEventListener('wheel',()=>{const a=document.activeElement;if(a&&(a.type=='number'||a.tagName=='SELECT'))a.blur()},{passive:true});
 for(const t of['dragover','drop'])addEventListener(t,e=>e.preventDefault());

 let mem={};
 const remember=(k,v)=>{mem[k]=String(v);send('mem',{k,v:String(v)})};
 on('theme',m=>theme(m.dark));
 on('frame',m=>{mem=m.mem||{};theme(m.dark);document.body.classList.toggle('bd',m.border)});
 if(host)host.addEventListener('message',e=>{const f=fn[e.data.t];if(f)f(e.data)});
 addEventListener('DOMContentLoaded',()=>send('ready'));

 /* Bảng chọn nhiều ô kiểu Excel: Shift, Ctrl, kéo chuột, Ctrl+A, tích cả vùng, phím cách, chuột phải.
    o = {scroll, body, head, cols, row(r)->html các ô sau ô tích, can(r)->tích được?, empty(), change()}; ô tích của dòng r là r.c */
 const grid=o=>{
  let rows=[],sel=new Set(),cur=-1,anc=-1,drag=false,lock=false;
  const m=document.createElement('div');m.className='ctx';m.innerHTML='<button data-a="1">Tích các dòng đang chọn</button><button data-a="0">Bỏ tích các dòng đang chọn</button><button data-a="i">Đảo tích các dòng đang chọn</button><button data-a="all">Chọn tất cả dòng (Ctrl + A)</button>';document.body.append(m);
  const hide=()=>m.style.display='none';
  const paint=()=>{if(rows.length)[...o.body.children].forEach((tr,i)=>{tr.classList.toggle('sel',sel.has(i));tr.classList.toggle('cur',i==cur);tr.querySelector('input').checked=!!rows[i].c});
   const can=rows.filter(o.can),on=can.filter(r=>r.c).length;o.head.checked=can.length>0&&on==can.length;o.head.indeterminate=on>0&&on<can.length;o.head.disabled=!can.length||lock;o.change(sel.size)};
  const rng=(a,b)=>{sel.clear();for(let i=Math.min(a,b);i<=Math.max(a,b);i++)sel.add(i)};
  const one=i=>{sel.clear();sel.add(i);cur=anc=i};
  const all=()=>{rows.forEach((r,i)=>sel.add(i));paint()};
  const tick=(l,v)=>{l.forEach(i=>{const r=rows[i];if(r&&o.can(r))r.c=v=='i'?!r.c:v});paint()};
  const flip=l=>{l=l.filter(i=>o.can(rows[i]));if(l.length)tick(l,!l.every(i=>rows[i].c))};
  const at=e=>{const tr=e.target.closest('tr');return tr&&rows.length?[...o.body.children].indexOf(tr):-1};
  o.body.addEventListener('mousedown',e=>{const i=at(e);if(i<0||lock)return;e.preventDefault();o.scroll.focus({preventScroll:true});
   if(e.button==2){if(!sel.has(i)){one(i);paint()}return}
   if(e.button)return;
   if(e.target.closest('.ck')&&!e.shiftKey&&!e.ctrlKey){if(!o.can(rows[i]))return;if(!sel.has(i))one(i);cur=i;tick([...sel],!rows[i].c);return}
   if(e.shiftKey&&anc>=0)rng(anc,i);else if(e.ctrlKey){sel.has(i)?sel.delete(i):sel.add(i);anc=i}else{one(i);drag=true}cur=i;paint()});
  o.body.addEventListener('mouseover',e=>{if(!drag)return;if(!(e.buttons&1)){drag=false;return}const i=at(e);if(i>=0){cur=i;rng(anc,i);paint()}});
  addEventListener('mouseup',()=>drag=false);
  o.body.addEventListener('click',e=>{if(e.target.type=='checkbox'){e.preventDefault();setTimeout(paint)}}); // trình duyệt tự đổi dấu tích, vẽ lại theo dữ liệu
  o.scroll.addEventListener('keydown',e=>{if(lock||e.target!=o.scroll)return;
   if(e.ctrlKey&&e.key.toLowerCase()=='a'){e.preventDefault();all()}
   else if(e.key==' '){e.preventDefault();flip([...sel])}
   else if(e.key=='ArrowDown'||e.key=='ArrowUp'){e.preventDefault();if(!rows.length)return;cur=Math.max(0,Math.min(rows.length-1,cur+(e.key=='ArrowDown'?1:-1)));if(e.shiftKey&&anc>=0)rng(anc,cur);else one(cur);paint();o.body.children[cur].scrollIntoView({block:'nearest'})}});
  o.body.addEventListener('contextmenu',e=>{e.preventDefault();if(lock||!sel.size)return;m.style.display='block';m.style.left=Math.min(e.clientX,innerWidth-m.offsetWidth-8)+'px';m.style.top=Math.min(e.clientY,innerHeight-m.offsetHeight-8)+'px'});
  document.addEventListener('mousedown',e=>{if(!m.contains(e.target))hide()});
  m.onclick=e=>{const a=e.target.dataset.a;if(!a)return;hide();if(a=='all')all();else tick([...sel],a=='i'?'i':a=='1');o.scroll.focus()};
  o.head.onclick=()=>{flip(rows.map((r,i)=>i));setTimeout(paint)};
  /* keep: giữ vùng chọn theo dòng dữ liệu khi vẽ lại */
  const show=(l,keep)=>{const old=keep?new Set([...sel].map(i=>rows[i])):null;rows=l;sel.clear();cur=anc=-1;if(old)rows.forEach((r,i)=>{if(old.has(r))sel.add(i)});
   o.body.innerHTML=rows.map(r=>`<tr class="${o.cls?o.cls(r):''}"><td class="ck"><input type="checkbox" tabindex="-1"${o.can(r)?'':' disabled'} aria-label="Tích dòng"></td>${o.row(r)}</tr>`).join('')||`<tr class="none"><td colspan="${o.cols}">${esc(o.empty())}</td></tr>`;paint()};
  return{show,paint,lock(v){lock=v;paint()}}};
 return{send,on,esc,flat,ask,grid,remember,mem:(k,d)=>k in mem?mem[k]:d}
})();
