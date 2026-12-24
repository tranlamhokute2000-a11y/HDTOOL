/* Menu HDTOOL. C# gửi menu {groups:[{n,i,tools:[{k,n,d,w}]}],recent:[k],ver,view}; trang gửi open {k}. */
{
let M=null,g=-1,all=[],shown=[],opening=false;
const open=k=>{if(opening)return;opening=true;setTimeout(()=>opening=false,1500);HD.send('open',{k})}; // chặn bấm đúp mở 2 lần
const e=HD.esc;
function draw(){const q=HD.flat($('q').value.trim());if(q)g=-1;
 const rec=M.recent.map(k=>all.find(t=>t.k==k)).filter(t=>t).slice(0,3);
 $('nav').innerHTML=`<button data-g="-1" class="${g<0?'on':''}">${HD.icon('menu','s20')}<span>Tất cả công cụ</span><em>${all.length}</em></button>`
  +M.groups.map((x,i)=>`<button data-g="${i}" class="${g==i?'on':''}">${HD.icon(x.i,'s20')}<span>${e(x.n)}</span><em>${x.tools.length}</em></button>`).join('')
  +(rec.length?'<h4>Gần đây</h4>'+rec.map(t=>`<button data-k="${e(t.k)}">${HD.icon(t.k,'s20')}<span>${e(t.n)}</span></button>`).join(''):'')
  +`<div class="ver">${M.ver?`<b>Version ${e(M.ver)}</b><br>`:''}Cửa sổ mở không khóa Revit</div>`;
 shown=[];let h='';
 M.groups.forEach((x,i)=>{if(g>=0&&g!=i)return;const l=x.tools.filter(t=>!q||HD.flat(t.n+' '+t.d+' '+t.w).includes(q));if(!l.length)return;shown.push(...l);
  h+=(g<0?`<h3>${e(x.n)}</h3>`:'<div style="height:12px"></div>')+'<div class="grid">'+l.map(t=>{const n=all.indexOf(t)+1;return`<button class="tool" data-k="${e(t.k)}">${HD.icon(t.k)}<b>${e(t.n)}</b>${n<10&&!q?`<kbd title="Phím ${n} mở nhanh">${n}</kbd>`:'<span></span>'}<small>${e(t.d)}</small></button>`}).join('')+'</div>'});
 $('pm').innerHTML=shown.length?`<h2>${q?'Kết quả tìm kiếm':g<0?'Tất cả công cụ':e(M.groups[g].n)}</h2><p class="sub">${q?`${shown.length} công cụ, ấn Enter để mở công cụ đầu tiên`:M.view?'Mở từ view: '+e(M.view):'Chưa mở view nào'}</p>${h}`:'<div class="empty"><b>Không có công cụ nào khớp.</b><br>Thử từ khác, ví dụ "ống" hoặc "danh mục".</div>'}
HD.on('menu',m=>{M=m;all=[].concat(...m.groups.map(x=>x.tools));draw();$('pm').focus()});
$('nav').onclick=x=>{const b=x.target.closest('button');if(!b)return;if(b.dataset.k)return open(b.dataset.k);g=+b.dataset.g;$('q').value='';draw();$('pm').scrollTop=0;$('pm').focus()};
$('pm').onclick=x=>{const b=x.target.closest('.tool');if(b)open(b.dataset.k)};
$('q').oninput=()=>{if(M)draw()};
$('q').onkeydown=x=>{if(x.key=='Enter'&&!x.isComposing&&shown.length&&$('q').value.trim()){x.preventDefault();open(shown[0].k)}};
/* Phím 1-9 mở nhanh khi ô tìm trống, Ctrl+F vào ô tìm, gõ chữ ở đâu cũng nhảy vào ô tìm */
document.addEventListener('keydown',x=>{if(!M)return;const q=$('q');
 if(x.ctrlKey&&x.key.toLowerCase()=='f'){x.preventDefault();q.focus();q.select();return}
 if(x.ctrlKey||x.altKey||x.metaKey)return;
 if(!q.value&&/^[1-9]$/.test(x.key)){const t=all[+x.key-1];if(t){x.preventDefault();open(t.k)}return}
 if(document.activeElement!=q&&x.key.length==1&&/\p{L}/u.test(x.key))q.focus()});
}
