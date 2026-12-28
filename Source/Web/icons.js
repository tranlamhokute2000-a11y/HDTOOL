/* Icon 3D kiểu Revit (SVG) dùng chung: HD.icon(khóa, lớp). Khóa trùng HDToolIcons3D.cs. Trang cần icon thì đặt <!--icons--> trong file .html */
HD.icon=(()=>{
const O='#334155', N=v=>(+v).toFixed(2);
const poly=(pts,fill)=>`<polygon points="${pts.map(p=>N(p[0])+','+N(p[1])).join(' ')}" fill="${fill}" stroke="${O}" stroke-width=".6" stroke-linejoin="round"/>`;
// khối hộp: đỉnh đáy trước (cx,cy), a = cạnh sang trái-sau, b = cạnh sang phải-sau, h = cao, c = [nóc, mặt trái, mặt phải]
function box(cx,cy,a,b,h,c){const L=[-.866*a,-.5*a],R=[.866*b,-.5*b],p0=[cx,cy],pL=[cx+L[0],cy+L[1]],pR=[cx+R[0],cy+R[1]],pLR=[pL[0]+R[0],pL[1]+R[1]],u=p=>[p[0],p[1]-h];
  return poly([p0,pL,u(pL),u(p0)],c[1])+poly([p0,pR,u(pR),u(p0)],c[2])+poly([u(p0),u(pL),u(pLR),u(pR)],c[0]);}
// ống tròn theo đường bất kỳ: viền + 3 lớp tối / vừa / sáng
function tube(d,c,w){const sw=(col,k,t)=>`<path d="${d}" fill="none" stroke="${col}" stroke-width="${N(k)}" stroke-linejoin="round"${t?` transform="translate(${N(-w*.1)},${N(-w*.14)})"`:''}/>`;return sw(O,w+1.1)+sw(c[0],w)+sw(c[1],w*.62)+sw(c[2],w*.22,1);}
const WAT=['#1C5D93','#3D97D6','#D4EEFD'], GAS=['#7C2D12','#D9733A','#FDDCC2'], BLU=['#1E40AF','#3B82F6','#DBEAFE'];
const DUCT=['#EEF5F8','#BFD5DE','#86A7B5'], ORG=['#FDE7C7','#F4B860','#C9822A'], PUR=['#EDE4FF','#A78BFA','#6D28D9'];
const paper=(x,y,w,h,inner)=>`<path d="M${x+1.2} ${y+1.2}h${w}v${h}h-${w}z" fill="#94A3B8" opacity=".35"/><path d="M${x} ${y}h${w-3}l3 3v${h-3}h-${w}z" fill="#fff" stroke="#64748B" stroke-width=".7"/><path d="M${x+w-3} ${y}v3h3" fill="#E2E8F0" stroke="#64748B" stroke-width=".6"/>`+(inner||'');
const badge=(x,y,s,col,t,fs)=>`<rect x="${x}" y="${y}" width="${s}" height="${s}" rx="2" fill="${col}" stroke="${O}" stroke-width=".5"/><rect x="${x+.8}" y="${y+.8}" width="${s-1.6}" height="${s/2-.8}" rx="1.4" fill="#fff" opacity=".18"/><text x="${x+s/2}" y="${y+s/2+fs*.36}" text-anchor="middle" font-family="Segoe UI,Arial" font-weight="700" font-size="${fs}" fill="#fff">${t}</text>`;
const arrow=(d,hx,hy,ang)=>`<path d="${d}" fill="none" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/><polygon points="0,-2.6 4.2,0 0,2.6" fill="#2563EB" transform="translate(${hx},${hy}) rotate(${ang})"/>`;
const cadLines=(x,y)=>`<path d="M${x+2} ${y+4}h7M${x+2} ${y+7}h7M${x+2} ${y+10}h4" stroke="#EF4444" stroke-width=".9"/>`;
const wheel=(x,y)=>`<path d="M${x} ${y+5}v-5" stroke="#475569" stroke-width="1.2"/><ellipse cx="${x}" cy="${y}" rx="3.6" ry="1.5" fill="#DC2626" stroke="#7F1D1D" stroke-width=".6"/><ellipse cx="${x}" cy="${y-.4}" rx="2" ry=".6" fill="#FCA5A5"/>`;
const IC={
 grid:`<path d="M9 12.5V30M21 12.5V30" stroke="#1D4ED8" stroke-width="1.2" stroke-dasharray="3 1.6"/><circle cx="9" cy="7" r="5.3" fill="url(#gBub)" stroke="#1D4ED8"/><circle cx="21" cy="7" r="5.3" fill="url(#gBub)" stroke="#1D4ED8"/><text x="9" y="9.6" text-anchor="middle" font-family="Segoe UI,Arial" font-weight="700" font-size="7.5" fill="#1E3A8A">A</text><text x="21" y="9.6" text-anchor="middle" font-family="Segoe UI,Arial" font-weight="700" font-size="7.5" fill="#1E3A8A">1</text><path d="M2 23h22" stroke="#475569" stroke-width="1.4"/>`+poly([[24,23],[30,19.5],[30,26.5]],'#F59E0B'),
 crop:box(16,25.5,7.5,7.5,10,['#E0F2FE','#93C5FD','#3B82F6'])+`<rect x="3" y="3" width="26" height="26" fill="none" stroke="#2563EB" stroke-width="1.3" stroke-dasharray="4 2"/><path d="M2 2h4v1.6H3.6V6H2zM30 2h-4v1.6h2.4V6H30zM2 30h4v-1.6H3.6V26H2zM30 30h-4v-1.6h2.4V26H30z" fill="#2563EB"/>`,
 pipe:tube('M2 9H11Q18 9 18 16V31',WAT,6)+`<rect x="9.5" y="5" width="2.6" height="8" fill="#1C5D93" stroke="${O}" stroke-width=".5"/>`+badge(20,1,11,'#2563EB','Σ',8),
 duct:box(13,30,14,6,8,DUCT)+`<path d="M3 31.5h10" stroke="#475569" stroke-width=".8"/>`+badge(20,1,11,'#2563EB','Σ',8),
 cad2duct:paper(2,2,13,15,cadLines(2,2))+box(23,31,10,6,7,DUCT)+arrow('M9 19Q9 25 13.5 25',15,25,0),
 cad2gas:paper(2,2,13,15,cadLines(2,2))+tube('M9 26H17',GAS,3.6)+tube('M17 26L22 21H31',GAS,3)+tube('M17 26L22 31H31',GAS,3)+`<rect x="15.5" y="23.5" width="4" height="5" rx=".8" fill="#9A3412" stroke="${O}" stroke-width=".5"/>`+arrow('M5 18.5Q5 23 8 24.5',8.5,24.8,25),
 cad2water:paper(2,2,11,13,cadLines(1,1))+tube('M10 19H20Q24 19 24 23V25Q24 29 28 29H31',WAT,4.6)+`<rect x="13.4" y="16" width="5" height="6" rx=".8" fill="#475569" stroke="${O}" stroke-width=".5"/>`+wheel(15.9,11.5)+arrow('M4 16.5Q4 19 6.5 19.5',7.5,19.6,8),
 sheetlist:`<rect x="9" y="1.5" width="18" height="23" fill="#E2E8F0" stroke="#64748B" stroke-width=".7"/>`+paper(4,4,18,25,`<path d="M7 9h10M7 12h10M7 15h7" stroke="#94A3B8" stroke-width="1"/><rect x="4" y="22.5" width="18" height="6.5" fill="#DBEAFE" stroke="#64748B" stroke-width=".6"/><path d="M15 22.5v6.5" stroke="#64748B" stroke-width=".6"/>`)+badge(20,19,11,'#16A34A','X',8),
 sheetsync:badge(2,4,14,'#16A34A','X',10)+paper(15,9,14,19,`<path d="M18 14h8M18 17h8M18 20h5" stroke="#94A3B8" stroke-width="1"/><rect x="15" y="23" width="14" height="5" fill="#DBEAFE" stroke="#64748B" stroke-width=".6"/>`)+arrow('M7 20Q7 28 13 28',14.5,28,0)+arrow('M22 6.5Q22 2.5 17.5 2.5',16.2,2.5,180),
 layers:box(16,31,12,12,2.6,['#FCA5A5','#EF4444','#B91C1C'])+box(16,25,12,12,2.6,['#FDE68A','#F59E0B','#B45309'])+box(16,19,12,12,2.6,['#A5F3FC','#06B6D4','#0E7490']),
 family:box(13,30.5,8.5,8.5,9,ORG)+box(25,24,4.5,4.5,10,PUR),
 update:tube('M22 7.3A10 10 0 1 0 25.9 17.7',BLU,3.4)+poly([[22.3,17.4],[29.6,17.4],[25.9,11.8]],'#1D4ED8')+poly([[14,10],[18,10],[18,15],[21,15],[16,21],[11,15],[14,15]],'#16A34A'),
 menu:[['#3B82F6','#1D4ED8',3,3],['#06B6D4','#0E7490',17,3],['#F59E0B','#B45309',3,17],['#A78BFA','#6D28D9',17,17]].map(c=>`<rect x="${c[2]}" y="${c[3]}" width="12" height="12" rx="2.5" fill="${c[1]}" stroke="${O}" stroke-width=".6"/><rect x="${c[2]}" y="${c[3]}" width="12" height="10" rx="2.5" fill="${c[0]}"/><rect x="${c[2]+1.5}" y="${c[3]+1.2}" width="9" height="3.2" rx="1.5" fill="#fff" opacity=".35"/>`).join(''),
 hash:tube('M2 17H30',WAT,6)+`<rect x="9" y="12.5" width="3" height="9" fill="#1C5D93" stroke="${O}" stroke-width=".5"/><rect x="20" y="12.5" width="3" height="9" fill="#1C5D93" stroke="${O}" stroke-width=".5"/>`,
 ruler:box(19,27,21,5,4,['#FEF3C7','#FBBF24','#B45309'])+`<path d="M4 18.5l1.6.9M7.5 16.5l1.6.9M11 14.5l1.6.9M14.5 12.5l1.6.9" stroke="#78350F" stroke-width=".8"/>`,
 valve:tube('M2 22H30',WAT,5.5)+`<rect x="12.5" y="18" width="7" height="8" rx="1" fill="#475569" stroke="${O}" stroke-width=".5"/>`+wheel(16,12),
 warn:`<path d="M16 3L30 28H2z" fill="url(#gWarn)" stroke="#7F1D1D" stroke-width=".8" stroke-linejoin="round"/><path d="M16 11v8" stroke="#fff" stroke-width="2.6" stroke-linecap="round"/><circle cx="16" cy="23.5" r="1.6" fill="#fff"/>`
};
const ACC={};
document.body.insertAdjacentHTML('afterbegin','<svg width="0" height="0" style="position:absolute"><defs><radialGradient id="gBub" cx=".35" cy=".3" r=".8"><stop offset="0" stop-color="#fff"/><stop offset="1" stop-color="#BFDBFE"/></radialGradient><linearGradient id="gWarn" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#F87171"/><stop offset="1" stop-color="#B91C1C"/></linearGradient></defs></svg>');
const DRN=['#4B5563','#9CA3AF','#E5E7EB'];
const pg=(c,...p)=>{let a=[];for(let i=0;i<p.length;i+=2)a.push([p[i],p[i+1]]);return poly(a,c)};
const bub=(x,y,r,t)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="url(#gBub)" stroke="#1D4ED8"/>`+(t?`<text x="${x}" y="${y+2.4}" text-anchor="middle" font-family="Segoe UI" font-weight="700" font-size="7" fill="#1E3A8A">${t}</text>`:'');
Object.assign(IC,{
 cad2grid:paper(2,2,11,13,cadLines(1,1))+`<path d="M17 21h14M24 14v17" stroke="#1D4ED8" stroke-width="1.2" stroke-dasharray="3 1.6"/>`+bub(24,9,5,'1')+bub(11.5,21.5,5,'A'),
 gridhead:`<path d="M10 17v14M25 12v19M3 25h28" stroke="#1D4ED8" stroke-width="1.2" stroke-dasharray="3 1.6"/>`+bub(10,10,7.4,'1')+bub(25,8.4,3.8),
 section:box(20,30,11,11,11,['#E0F2FE','#93C5FD','#3B82F6'])+pg('#A5B4FC',13,11.5,27,19.5,27,31,13,23)+pg('#0F172A',8.5,.8,16.6,8.8,.4,8.8)+`<circle cx="8.5" cy="9.3" r="5.5" fill="#fff" stroke="#0F172A" stroke-width="1.5"/><path d="M3.4 9.3h10.2" stroke="#0F172A" stroke-width="1.4"/>`,
 cad2drain:paper(2,2,11,13,cadLines(1,1))+tube('M8 18L22 23.5Q26 25 26 29V31',DRN,4.8),
 mepopening:pg('#CBD5E1',5,9,15,3,21,6,11,12)+pg('#94A3B8',5,9,11,12,11,31,5,28)+pg('#E2E8F0',11,12,21,6,21,25,11,31)+pg('#1E293B',13,16.5,19,13,19,21,13,24.5)+tube('M16 18.8L29 26',WAT,5),
 glasswall:pg('#BFE3F5',4,27,4,8,20,3,20,22)+pg('#7FB6D3',20,3,27,7,27,26,20,22)+pg('#64748B',4,27,20,22,27,26,11,31)+`<path d="M9.3 25.4v-19M14.6 23.7v-19M4 17.5l16-5" stroke="#475569" stroke-width="1.5"/>`,
 stair:pg('#94A3B8',8.1,24.8,4.8,22.9,4.8,8.1,8.1,10)+pg('#CBD5E1',8.1,24.8,17.7,19.3,17.7,4.5,8.1,10)+pg('#FDE68A',8.1,10,4.8,8.1,14.4,2.6,17.7,4.5)+pg('#94A3B8',11.4,26.7,8.1,24.8,8.1,13.7,11.4,15.6)+pg('#CBD5E1',11.4,26.7,20.9,21.2,20.9,10.1,11.4,15.6)+pg('#FDE68A',11.4,15.6,8.1,13.7,17.7,8.2,20.9,10.1)+pg('#94A3B8',14.7,28.6,11.4,26.7,11.4,19.3,14.7,21.2)+pg('#CBD5E1',14.7,28.6,24.2,23.1,24.2,15.7,14.7,21.2)+pg('#FDE68A',14.7,21.2,11.4,19.3,20.9,13.8,24.2,15.7)+pg('#94A3B8',18,30.5,14.7,28.6,14.7,24.9,18,26.8)+pg('#CBD5E1',18,30.5,27.5,25,27.5,21.3,18,26.8)+pg('#FDE68A',18,26.8,14.7,24.9,24.2,19.4,27.5,21.3),
 viewshot:pg('#CBD5E1',2,11,16,5,30,11,16,17)+pg('#64748B',2,11,16,17,16,29,2,22)+pg('#475569',30,11,16,17,16,29,30,22)+pg('#FBBF24',10.5,6.5,16,4,21.5,6.5,16,9)+`<ellipse cx="23.2" cy="19.6" rx="4.8" ry="5.8" fill="#1E293B" stroke="#E2E8F0"/><circle cx="23.2" cy="19.6" r="2.6" fill="#818CF8"/>`});
IC.align=IC.grid;IC.level=`<path d="M2 9h20M2 23h20" stroke="#1D4ED8" stroke-width="1.4" stroke-dasharray="4 1.6"/>`+pg('#3B82F6',22,9,30,9,26,15)+pg('#F59E0B',22,23,30,23,26,29);
return(k,c)=>`<span class="ic ${c||''}"><svg viewBox="0 0 32 32" aria-hidden="true">${IC[k]||IC.menu}</svg></span>`;
})();
