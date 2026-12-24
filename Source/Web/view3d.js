/* Khung xem 3D dùng chung: vẽ tam giác bằng phần mềm có bộ đệm chiều sâu, không cần card đồ họa (máy ảo, máy từ xa vẫn chạy).
   V=view3d(canvas,()=>màu [r,g,b] khối, màu cạnh); V.set(tri Float32 9 số/tam giác, seg Float32 6 số/đoạn, màu theo tam giác?); V.look('iso|top|front|right'); */
const view3d=(cv,colors)=>{
 let T=null,E=null,K=null,C=[0,0,0],R=1,yaw=0,pit=0,zoom=1,px=0,py=0,req=0;const ctx=cv.getContext('2d');let W=0,H=0,ss=2,img=null,buf=null,zb=null;
 const LOOK={iso:[.72,.55],top:[0,1.5707],front:[0,0],right:[1.5708,0]};
 /* Cạnh nhìn thấy: mép hở hoặc chỗ hai mặt gãy hơn 25 độ */
 const edges=t=>{const m=new Map(),out=[],key=(a)=>Math.round(t[a]*2e3)+','+Math.round(t[a+1]*2e3)+','+Math.round(t[a+2]*2e3);
  for(let i=0;i<t.length;i+=9){const ux=t[i+3]-t[i],uy=t[i+4]-t[i+1],uz=t[i+5]-t[i+2],vx=t[i+6]-t[i],vy=t[i+7]-t[i+1],vz=t[i+8]-t[i+2];let nx=uy*vz-uz*vy,ny=uz*vx-ux*vz,nz=ux*vy-uy*vx;const l=Math.hypot(nx,ny,nz);if(!l)continue;nx/=l;ny/=l;nz/=l;const k=[key(i),key(i+3),key(i+6)];
   for(let j=0;j<3;j++){const a=i+j*3,b=i+(j+1)%3*3,s=k[j]<k[(j+1)%3]?k[j]+'|'+k[(j+1)%3]:k[(j+1)%3]+'|'+k[j],o=m.get(s);if(!o)m.set(s,[a,b,nx,ny,nz,0]);else{o[5]=Math.abs(o[2]*nx+o[3]*ny+o[4]*nz)>.906?1:2}}}
  for(const o of m.values())if(o[5]!=1)out.push(t[o[0]],t[o[0]+1],t[o[0]+2],t[o[1]],t[o[1]+1],t[o[1]+2]);return Float32Array.from(out)};
 const set=(t,s,k)=>{T=t&&t.length?t:null;K=k||null;const e=T?edges(T):null;E=s&&s.length?(e?(()=>{const x=new Float32Array(e.length+s.length);x.set(e);x.set(s,e.length);return x})():s):e;
  const lo=[1e30,1e30,1e30],hi=[-1e30,-1e30,-1e30];for(const a of[T,E])if(a)for(let i=0;i<a.length;i++){const j=i%3;if(a[i]<lo[j])lo[j]=a[i];if(a[i]>hi[j])hi[j]=a[i]}
  C=[0,1,2].map(i=>(lo[i]+hi[i])/2);R=Math.max(1e-6,Math.hypot(hi[0]-lo[0],hi[1]-lo[1],hi[2]-lo[2])/2);if(!T&&!E)R=1;look('iso')};
 const look=v=>{[yaw,pit]=LOOK[v]||LOOK.iso;zoom=1;px=py=0;draw()};
 const draw=()=>{if(!req)req=requestAnimationFrame(()=>{req=0;paint()})};
 const paint=()=>{const w0=cv.clientWidth,h0=cv.clientHeight;if(!w0||!h0)return;ss=w0*h0>5e5?1:Math.min(2,Math.max(1.5,devicePixelRatio||1));const w=Math.round(w0*ss),h=Math.round(h0*ss);
  if(w!=W||h!=H||!img){W=cv.width=w;H=cv.height=h;img=ctx.createImageData(w,h);buf=new Uint32Array(img.data.buffer);zb=new Float32Array(w*h)}
  buf.fill(0);zb.fill(1e30);const[col,ec]=colors(),ca=Math.cos(yaw),sa=Math.sin(yaw),cp=Math.cos(pit),sp=Math.sin(pit),S=Math.min(w,h)*.44/R*zoom,ox=w/2+px*ss,oy=h/2+py*ss;
  const pr=(a,i,o,j)=>{const x=a[i]-C[0],y=a[i+1]-C[1],z=a[i+2]-C[2],g=y*ca-x*sa;o[j]=ox+(x*ca+y*sa)*S;o[j+1]=oy-(z*cp+g*sp)*S;o[j+2]=(g*cp-z*sp)*S};const q=new Float64Array(9);
  if(T)for(let i=0;i<T.length;i+=9){pr(T,i,q,0);pr(T,i+3,q,3);pr(T,i+6,q,6);const ux=q[3]-q[0],uy=q[4]-q[1],uz=q[5]-q[2],vx=q[6]-q[0],vy=q[7]-q[1],vz=q[8]-q[2];let nx=uy*vz-uz*vy,ny=uz*vx-ux*vz,nz=ux*vy-uy*vx;const l=Math.hypot(nx,ny,nz);if(!l||Math.abs(nz)<1e-9)continue;if(nz>0){nx=-nx;ny=-ny;nz=-nz}nx/=l;ny/=l;nz/=l;
   const f=.52+.5*Math.max(0,-nx*.38-ny*.66-nz*.65),k=K?K[i/9]:null,c=k||col,rgb=(255<<24|Math.min(255,c[2]*f)<<16|Math.min(255,c[1]*f)<<8|Math.min(255,c[0]*f))>>>0;
   const dzx=-(uy*vz-uz*vy)/(ux*vy-uy*vx),dzy=-(uz*vx-ux*vz)/(ux*vy-uy*vx),y0=Math.max(0,Math.ceil(Math.min(q[1],q[4],q[7])-.5)),y1=Math.min(h-1,Math.floor(Math.max(q[1],q[4],q[7])-.5));
   for(let y=y0;y<=y1;y++){const cy=y+.5;let a=1e30,b=-1e30;for(let e=0;e<9;e+=3){const n=(e+3)%9,ya=q[e+1],yb=q[n+1];if(ya<=cy==yb<=cy)continue;const x=q[e]+(cy-ya)*(q[n]-q[e])/(yb-ya);if(x<a)a=x;if(x>b)b=x}
    const xa=Math.max(0,Math.ceil(a-.5)),xb=Math.min(w-1,Math.floor(b-.5));let z=q[2]+(xa+.5-q[0])*dzx+(cy-q[1])*dzy,p=y*w+xa;for(let x=xa;x<=xb;x++,p++,z+=dzx)if(z<zb[p]){zb[p]=z;buf[p]=rgb}}}
  if(E){const c=(255<<24|ec[2]<<16|ec[1]<<8|ec[0])>>>0,bias=R*S*.012+1,o=new Float64Array(6);for(let i=0;i<E.length;i+=6){pr(E,i,o,0);pr(E,i+3,o,3);const n=Math.min(6e3,Math.ceil(Math.max(Math.abs(o[3]-o[0]),Math.abs(o[4]-o[1]))))||1,dx=(o[3]-o[0])/n,dy=(o[4]-o[1])/n,dz=(o[5]-o[2])/n;let x=o[0],y=o[1],z=o[2]-bias;for(let k=0;k<=n;k++,x+=dx,y+=dy,z+=dz){const X=x|0,Y=y|0;if(X<0||Y<0||X>=w||Y>=h)continue;const p=Y*w+X;if(z<=zb[p])buf[p]=c}}}
  ctx.putImageData(img,0,0)};
 let d=null;cv.addEventListener('mousedown',e=>{e.preventDefault();d=[e.clientX,e.clientY,yaw,pit,px,py,e.button?(e.button==1&&e.shiftKey?0:1):0]});
 addEventListener('mousemove',e=>{if(!d)return;const x=e.clientX-d[0],y=e.clientY-d[1];if(d[6]){px=d[4]+x;py=d[5]+y}else{yaw=d[2]-x*.01;pit=Math.max(-1.5707,Math.min(1.5707,d[3]+y*.01))}draw()});addEventListener('mouseup',()=>d=null);
 cv.addEventListener('contextmenu',e=>e.preventDefault());cv.addEventListener('dblclick',()=>look('iso'));
 cv.addEventListener('wheel',e=>{e.preventDefault();const k=Math.exp(-e.deltaY*.0012),z=Math.max(.2,Math.min(30,zoom*k)),r=z/zoom,b=cv.getBoundingClientRect(),mx=e.clientX-b.left-b.width/2,my=e.clientY-b.top-b.height/2;px=mx-(mx-px)*r;py=my-(my-py)*r;zoom=z;draw()},{passive:false});
 new ResizeObserver(draw).observe(cv);new MutationObserver(draw).observe(document.documentElement,{attributes:true,attributeFilter:['class']});
 const f32=s=>{if(!s)return null;const b=atob(s),u=new Uint8Array(b.length);for(let i=0;i<b.length;i++)u[i]=b.charCodeAt(i);return new Float32Array(u.buffer)};
 return{set,look,draw,f32,get empty(){return!T&&!E},stat:()=>({t:T?T.length/9:0,e:E?E.length/6:0,px:buf?buf.reduce((n,v)=>n+(v?1:0),0):0,yaw,pit,zoom})}};
