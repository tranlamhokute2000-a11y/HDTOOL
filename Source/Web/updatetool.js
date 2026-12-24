/* Cập Nhật Tool. C# gửi st {run:{v,b,at}, file:{p,ok,v,b,kb,same,older,m}, wins:[{id,n,v,old}]}, say {m,bad}.
   Trang gửi: path {v}, pick, load, shut {ids}. */
'use strict';
let X=null,busy=false,tp;
const ver=v=>v?'Version '+v:'bản chưa rõ số';
function draw(){
 const r=X.run,f=X.file,o=X.wins.filter(w=>w.old),newer=f.ok&&!f.same&&!f.older;
 $('v').textContent=r.v?'Version '+r.v:'HDTOOL';$('vi').textContent='Bản đang chạy, build '+r.b+(r.at?', nạp vào Revit lúc '+r.at:', nạp khi mở Revit');
 $('vp').innerHTML=newer?'<span class="pill pri">Có bản mới hơn</span>':f.ok&&f.same?'<span class="pill ok">Mới nhất</span>':'';
 if(document.activeElement!=$('p')){$('p').value=f.p;$('p').scrollLeft=9999}$('p').title=f.p;
 $('fi').className=f.ok?'':'er';$('fi').textContent=f.ok?ver(f.v)+', build '+f.b+', '+f.kb+(f.same?'. Trùng với bản đang chạy.':f.older?'. Cũ hơn bản đang chạy.':''):f.m;
 $('wh').textContent=X.wins.length?'Cửa sổ HDTOOL đang mở':'Không có cửa sổ HDTOOL nào khác đang mở';
 $('all').hidden=o.length<2;$('all').textContent='Đóng '+o.length+' cửa sổ bản cũ';
 $('ws').innerHTML=X.wins.map(w=>`<li><span>${HD.esc(w.n)}${w.old?'<small>Vẫn chạy bản cũ. Đóng rồi mở lại từ Ribbon để dùng bản mới.</small>':''}</span><span class="pill ${w.old?'er':'no'}">${w.v?'Version '+HD.esc(w.v):w.old?'Bản cũ':'Bản mới'}</span>${w.old?`<button class="btn sm" data-id="${HD.esc(w.id)}">Đóng</button>`:''}</li>`).join('');
 $('go').textContent=busy?'Đang nạp...':!f.ok?'Cập nhật':f.same?'Nạp lại':f.older?'Quay về '+ver(f.v):'Cập nhật lên '+ver(f.v);
 $('go').classList.toggle('pri',!f.same||busy);$('go').disabled=!f.ok||busy;$('pick').disabled=$('p').disabled=busy;document.body.classList.toggle('busy',busy)}
const note=(m,bad)=>{$('st').innerHTML=(bad?'<span class="pill er">Có lỗi</span> ':'')+HD.esc(m)};
$('p').oninput=()=>{clearTimeout(tp);tp=setTimeout(()=>HD.send('path',{v:$('p').value.trim()}),300)};
$('pick').onclick=()=>HD.send('pick');
const load=()=>{busy=true;note('');draw();HD.send('load')};
$('go').onclick=()=>X.file.older?HD.ask('Quay về bản cũ hơn?','Tool sẽ chạy '+ver(X.file.v)+' thay cho '+ver(X.run.v)+'.','Quay về',load):load();
$('all').onclick=()=>HD.send('shut',{ids:X.wins.filter(w=>w.old).map(w=>w.id)});
$('ws').onclick=e=>{const b=e.target.closest('[data-id]');if(b)HD.send('shut',{ids:[b.dataset.id]})};
HD.on('st',m=>{X=m;draw()});
HD.on('say',m=>{busy=false;note(m.m,m.bad);draw()});
