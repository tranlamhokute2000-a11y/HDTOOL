/* Cập Nhật Danh Mục Từ Excel. C# gửi rows / done {rows:[{n,o,w,r,s,c,note}],msg}; trang gửi apply {ids}. s: 0 có thay đổi, 1 giữ nguyên, 2 không tìm thấy, 3 vừa cập nhật */
{
let R=[],f='0',busy=false,note='';
const SC=['pri','no','er','ok'],SN=['Có thay đổi','Giữ nguyên','Không tìm thấy trong Revit','Đã cập nhật'];
/* Tô phần chữ khác nhau giữa tên cũ và tên mới */
const diff=(a,b)=>{const x=a.split(' '),y=b.split(' ');let i=0,j=0;while(i<x.length&&i<y.length&&x[i]==y[i])i++;while(j<x.length-i&&j<y.length-i&&x[x.length-1-j]==y[y.length-1-j])j++;
 const m=(w,t)=>{const c=w.slice(i,w.length-j).join(' ');return[HD.esc(w.slice(0,i).join(' ')),c?`<${t}>${HD.esc(c)}</${t}>`:'',HD.esc(w.slice(w.length-j).join(' '))].filter(s=>s).join(' ')};return[m(x,'del'),m(y,'ins')]};
const g=HD.grid({scroll:$('sc'),body:$('tb'),head:$('hck'),cols:6,can:r=>r.s==0,cls:r=>r.s==2?'nf':'',
 empty:()=>$('q').value.trim()?'Không có bản vẽ nào khớp từ đang tìm.':'Không có bản vẽ nào ở mục này.',
 row:r=>{const d=r.s==0&&r.w?diff(r.o,r.w):[HD.esc(r.o),r.w?HD.esc(r.w):'(giữ tên cũ)'];return`<td class="no">${HD.esc(r.n)}</td><td>${d[0]}</td><td>${d[1]}</td><td class="nw">${HD.esc(r.r)}</td><td class="nw"><span class="pill ${SC[r.s]}">${HD.esc(r.s==1||r.s==2?SN[r.s]:r.note||SN[r.s])}</span></td>`},
 change:n=>foot(n)});
function foot(n){const c=k=>R.filter(r=>r.s==k).length,k=R.filter(r=>r.c&&r.s==0).length,done=c(3);
 $('ft').innerHTML=[['0','Có thay đổi',c(0)+done],['1','Giữ nguyên',c(1)],['2','Không tìm thấy',c(2)],['all','Tất cả',R.length]].map(t=>`<button data-f="${t[0]}" class="${f==t[0]?'on':''}">${t[1]}<em>${t[2]}</em></button>`).join('');
 $('st').innerHTML=busy?'Đang ghi vào Revit, vui lòng chờ':note?`<b>${HD.esc(note)}</b>`:`Đã tích <b>${k}</b> trên ${c(0)} bản vẽ có thay đổi`+(n>1?`, đang chọn <b>${n}</b> dòng`:'');
 $('go').textContent=k?`Cập nhật ${k} bản vẽ vào Revit`:c(0)?'Tích ít nhất 1 bản vẽ':'Không còn thay đổi';$('go').disabled=!k||busy}
const show=keep=>{const q=HD.flat($('q').value.trim());g.show(R.filter(r=>(f=='all'||r.s==+f||(f=='0'&&r.s==3))&&(!q||HD.flat(r.n+' '+r.o+' '+r.w).includes(q))),keep)};
HD.on('rows',m=>{R=m.rows;f=HD.mem('loc','0');if(f=='0'&&!R.some(r=>r.s==0))f='all';show();$('sc').focus()});
HD.on('done',m=>{R=m.rows;busy=false;document.body.classList.remove('busy');note=m.msg||'';g.lock(false);show()});
const touch=()=>{note=''};
$('tb').addEventListener('mousedown',touch,true);$('sc').addEventListener('keydown',touch,true);
$('ft').onclick=e=>{const b=e.target.closest('button');if(b&&!busy){f=b.dataset.f;HD.remember('loc',f);show();$('sc').focus()}};
$('q').oninput=()=>show();
$('all').onclick=()=>{if(busy)return;touch();R.forEach(r=>{if(r.s==0)r.c=true});g.paint()};
$('none').onclick=()=>{if(busy)return;touch();R.forEach(r=>r.c=false);g.paint()};
$('go').onclick=()=>HD.ask($('go').textContent+'?','Tên và thông tin Sheet trong Revit sẽ đổi theo file Excel. Hoàn tác được bằng Ctrl + Z trong Revit.','Cập nhật',()=>{
 const ids=[];R.forEach((r,i)=>{if(r.c&&r.s==0)ids.push(i)});busy=true;note='';document.body.classList.add('busy');g.lock(true);HD.send('apply',{ids})});
}
