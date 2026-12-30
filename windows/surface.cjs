// node surface.cjs <video> <request.json> <result.json>   Tracks flat surfaces given by their four corners.
// Each frame is aligned straight against the frame where the corners were marked, so nothing drifts: points followed
// from the last frame only say where to start. A frame without enough evidence is null, never interpolated.
const fs=require('node:fs'),path=require('node:path')
const open=require('./frames.cjs'),decode=require('./decoder.cjs'),range=require('./range.cjs'),L=require('./lang.cjs')
const LEVELS=4,GRID=8,MOST=4000
// What a frame needs to count: agreement of the picture, spread of the cells that agree, and how sure the corners are.
const NCC=.7,CELL=.6,SPAN=3,SURE=.35

// ---- pictures ----
// Grey levels, each half the size of the one before, smoothed a little so that gradients are steady.
function pyramid(gray,w,h){
 const out=[]
 let raw=Float32Array.from(gray)
 for(let l=0;l<LEVELS&&w>7&&h>7;l++){
  const tmp=new Float32Array(w*h),soft=new Float32Array(w*h)
  for(let y=0;y<h;y++){const o=y*w;for(let x=0;x<w;x++)tmp[o+x]=(raw[o+Math.max(0,x-1)]+2*raw[o+x]+raw[o+Math.min(w-1,x+1)])/4}
  for(let y=0;y<h;y++){const o=y*w,a=Math.max(0,y-1)*w,b=Math.min(h-1,y+1)*w;for(let x=0;x<w;x++)soft[o+x]=(tmp[a+x]+2*tmp[o+x]+tmp[b+x])/4}
  out.push({data:soft,w,h})
  const W=w>>1,H=h>>1,half=new Float32Array(W*H)
  for(let y=0;y<H;y++)for(let x=0;x<W;x++){const o=2*y*w+2*x;half[y*W+x]=(raw[o]+raw[o+1]+raw[o+w]+raw[o+w+1])/4}
  raw=half;w=W;h=H
 }
 return out
}
function at(im,x,y){
 const i=x|0,j=y|0,a=x-i,b=y-j,o=j*im.w+i,d=im.data
 return (d[o]*(1-a)+d[o+1]*a)*(1-b)+(d[o+im.w]*(1-a)+d[o+im.w+1]*a)*b
}

// ---- geometry ----
// H = [a b c d e f g h]: (u,v) goes to ((au+bv+c)/(gu+hv+1), (du+ev+f)/(gu+hv+1)).
const put=(H,u,v)=>{const d=H[6]*u+H[7]*v+1;return [(H[0]*u+H[1]*v+H[2])/d,(H[3]*u+H[4]*v+H[5])/d]}
// Cholesky solve of a symmetric positive system, n x n in one array. null when it is not positive.
function factor(A,n){
 const L_=Float64Array.from(A)
 for(let j=0;j<n;j++){
  let s=L_[j*n+j];for(let k=0;k<j;k++)s-=L_[j*n+k]**2
  if(!(s>1e-12))return null
  const d=L_[j*n+j]=Math.sqrt(s)
  for(let i=j+1;i<n;i++){let t=L_[i*n+j];for(let k=0;k<j;k++)t-=L_[i*n+k]*L_[j*n+k];L_[i*n+j]=t/d}
 }
 return b=>{
  const x=Float64Array.from(b)
  for(let i=0;i<n;i++){for(let k=0;k<i;k++)x[i]-=L_[i*n+k]*x[k];x[i]/=L_[i*n+i]}
  for(let i=n-1;i>=0;i--){for(let k=i+1;k<n;k++)x[i]-=L_[k*n+i]*x[k];x[i]/=L_[i*n+i]}
  return x
 }
}
// The homography that takes four points to four points.
function homography(from,to){
 const A=new Float64Array(64),b=new Float64Array(8)
 from.forEach(([u,v],i)=>{
  const [x,y]=to[i]
  for(const [row,value] of [[[u,v,1,0,0,0,-u*x,-v*x],x],[[0,0,0,u,v,1,-u*y,-v*y],y]])for(let p=0;p<8;p++){b[p]+=row[p]*value;for(let q=0;q<8;q++)A[8*p+q]+=row[p]*row[q]}
 })
 const solve=factor(A,8)
 return solve&&Array.from(solve(b))
}
const cross=(a,b,c)=>(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
// Four corners going round one way, without a fold or a dent.
function convex(q){
 const s=q.map((p,i)=>cross(p,q[(i+1)%4],q[(i+2)%4]))
 return s.every(v=>v>1e-6)||s.every(v=>v<-1e-6)
}
const area=q=>.5*((q[0][0]-q[2][0])*(q[1][1]-q[3][1])-(q[1][0]-q[3][0])*(q[0][1]-q[2][1]))
// Distance to the outline, negative inside.
function outside(q,x,y){
 let inside=false,near=Infinity
 for(let i=0,j=3;i<4;j=i++){
  const [ax,ay]=q[j],[bx,by]=q[i],dx=bx-ax,dy=by-ay
  if((ay>y)!==(by>y)&&x<ax+dx*(y-ay)/dy)inside=!inside
  const t=Math.max(0,Math.min(1,((x-ax)*dx+(y-ay)*dy)/(dx*dx+dy*dy)))
  near=Math.min(near,(x-ax-t*dx)**2+(y-ay-t*dy)**2)
 }
 return inside?-Math.sqrt(near):Math.sqrt(near)
}
// The part of the picture that is compared, as distances to the outline: the whole surface, or a band along its edge.
function reach(mode,size){
 return mode==='edge'?[-Math.max(3,Math.min(10,.02*size)),Math.max(8,Math.min(28,.05*size))]:[-Infinity,1.5]
}

// ---- the reference ----
// Pixels with detail of the marked frame, in surface coordinates: u,v from the middle, in units of its side.
function template(pyr,quad,mode){
 const c=[0,1].map(k=>quad.reduce((s,p)=>s+p[k],0)/4),S=Math.sqrt(Math.abs(area(quad)))
 const [from,to]=reach(mode,S),corners=quad.map(p=>[(p[0]-c[0])/S,(p[1]-c[1])/S])
 const pad=to+2,box=[0,1].flatMap(k=>[Math.min(...quad.map(p=>p[k]))-pad,Math.max(...quad.map(p=>p[k]))+pad])
 const slot=(v,a,b)=>Math.max(0,Math.min(GRID-1,Math.floor((v-a)/(b-a)*GRID))),cellOf=(x,y)=>slot(y,box[2],box[3])*GRID+slot(x,box[0],box[1])
 const levels=pyr.map((im,l)=>{
  const k=2**l,cells=Array.from({length:GRID*GRID},()=>[])
  for(let j=Math.max(1,Math.floor(box[2]/k));j<Math.min(im.h-1,Math.ceil(box[3]/k));j++)for(let i=Math.max(1,Math.floor(box[0]/k));i<Math.min(im.w-1,Math.ceil(box[1]/k));i++){
   const o=j*im.w+i,d=im.data,g=Math.hypot(d[o+1]-d[o-1],d[o+im.w]-d[o-im.w])/2
   if(g<2)continue
   const x=(i+.5)*k,y=(j+.5)*k,e=outside(quad,x,y)
   if(e<from-(k-1)||e>to+(k-1))continue
   cells[cellOf(x,y)].push([g,(x-c[0])/S,(y-c[1])/S,d[o]])
  }
  const used=cells.filter(v=>v.length>=6).length,each=Math.max(12,Math.floor(MOST/Math.max(1,used))),points=[]
  cells.forEach((v,cell)=>{
   if(v.length<6)return
   // The stronger half, every other one: detail all over the cell and not one edge alone.
   v.sort((a,b)=>b[0]-a[0])
   const n=Math.min(each,Math.ceil(v.length/2)),step=Math.min(v.length/n,2)
   for(let i=0;i<n;i++){const [,u,w,T]=v[Math.floor(i*step)];points.push(u,w,T,cell)}
  })
  return Float32Array.from(points)
 })
 return {levels,c,S,corners,mode,rims:mode==='edge'?rims(pyr[0],quad,c,S):null,H:[S,0,c[0],0,S,c[1],0,0]}
}

// The outline itself, side by side: points u,v,grey for each of the four.
function rims(im,quad,c,S){
 return quad.map((p,n)=>{
  const q=quad[(n+1)%4],long=Math.hypot(q[0]-p[0],q[1]-p[1]),nx=(q[1]-p[1])/long,ny=(p[0]-q[0])/long,out=[]
  for(let t=4;t<long-4;t+=2)for(let e=-3;e<=3;e+=1.5){
   const x=p[0]+(q[0]-p[0])*t/long+nx*e,y=p[1]+(q[1]-p[1])*t/long+ny*e
   if(x>=1&&y>=1&&x<im.w-2&&y<im.h-2)out.push((x-c[0])/S,(y-c[1])/S,at(im,x-.5,y-.5),0)
  }
  return Float32Array.from(out)
 })
}
// Sides of the outline that show in the picture as they did: in edge mode three of the four have to.
function sides(tmpl,im,k,H){
 return tmpl.rims.filter(points=>{const c=cells(points,im,k,H)[0];return c.n>=40&&c.std>=4&&c.ncc>=CELL}).length
}

// ---- alignment ----
// How well each cell of the reference matches the picture under H: {n, ncc, std}.
function cells(points,im,k,H){
 const s=Array.from({length:GRID*GRID},()=>[0,0,0,0,0,0])
 for(let i=0;i<points.length;i+=4){
  const u=points[i],v=points[i+1],d=H[6]*u+H[7]*v+1,x=(H[0]*u+H[1]*v+H[2])/d/k-.5,y=(H[3]*u+H[4]*v+H[5])/d/k-.5
  if(!(x>=0&&y>=0&&x<im.w-1&&y<im.h-1))continue
  const I=at(im,x,y),T=points[i+2],c=s[points[i+3]]
  c[0]++;c[1]+=I;c[2]+=T;c[3]+=I*I;c[4]+=T*T;c[5]+=I*T
 }
 return s.map(([n,a,b,aa,bb,ab])=>{
  if(n<8)return {n,ncc:0,std:0}
  const va=aa/n-a*a/n/n,vb=bb/n-b*b/n/n
  return {n,a:a/n,b:b/n,va,vb,cov:ab/n-a*b/n/n,std:Math.sqrt(Math.max(0,vb)),ncc:va>1&&vb>1?(ab/n-a*b/n/n)/Math.sqrt(va*vb):0}
 })
}
// One number over the whole reference: agreement cell by cell, so that light and shade weigh nothing.
function score(points,im,k,H){
 let sum=0,n=0
 for(const c of cells(points,im,k,H))if(c.std>=4){sum+=Math.max(0,c.ncc)*c.n;n+=c.n}
 return n?sum/n:0
}
// Gauss-Newton on the eight numbers of H plus the light (gain, level and its slope), with pixels that disagree
// weighted out. off: cells left out (covered). Returns {H, sigma, normal matrix} or null.
function refine(points,im,k,H,off,iterations,hard,corners){
 H=H.slice()
 const n=points.length/4,rows=new Float64Array(n*13),N=12
 // Light as it stands, to start from.
 let a=0,b=0,aa=0,bb=0,m=0
 for(const c of cells(points,im,k,H))if(c.n>=8){a+=c.a*c.n;b+=c.b*c.n;aa+=c.va*c.n;bb+=c.vb*c.n;m+=c.n}
 let gain=m&&bb>1?Math.sqrt(Math.max(0,aa)/bb):1
 gain=Math.max(.3,Math.min(3,gain))
 const light=[gain,m?a/m-gain*b/m:0,0,0]
 let normal,sigma=0,used=0
 for(let it=0;it<iterations;it++){
  let count=0
  for(let i=0;i<points.length;i+=4){
   if(off&&off[points[i+3]])continue
   const u=points[i],v=points[i+1],T=points[i+2],d=H[6]*u+H[7]*v+1,px=(H[0]*u+H[1]*v+H[2])/d,py=(H[3]*u+H[4]*v+H[5])/d,x=px/k-.5,y=py/k-.5
   if(!(x>=1&&y>=1&&x<im.w-2&&y<im.h-2))continue
   const Ix=(at(im,x+1,y)-at(im,x-1,y))/(2*k),Iy=(at(im,x,y+1)-at(im,x,y-1))/(2*k),o=count*13
   rows[o]=Ix*u/d;rows[o+1]=Ix*v/d;rows[o+2]=Ix/d;rows[o+3]=Iy*u/d;rows[o+4]=Iy*v/d;rows[o+5]=Iy/d
   rows[o+6]=-(Ix*px+Iy*py)*u/d;rows[o+7]=-(Ix*px+Iy*py)*v/d
   rows[o+8]=-T;rows[o+9]=-1;rows[o+10]=-u;rows[o+11]=-v
   rows[o+12]=at(im,x,y)-(light[0]*T+light[1]+light[2]*u+light[3]*v)
   count++
  }
  if(count<40)return null
  const errors=new Float32Array(count)
  for(let i=0;i<count;i++)errors[i]=Math.abs(rows[i*13+12])
  errors.sort()
  sigma=Math.max(1.5,1.4826*errors[count>>1])
  const A=new Float64Array(N*N),g=new Float64Array(N),cut=(hard?4.685:1.345)*sigma
  used=0
  for(let i=0;i<count;i++){
   const o=i*13,r=rows[o+12],t=Math.abs(r)/cut,w=hard?(t<1?(1-t*t)**2:0):(t<1?1:1/t)
   if(!w)continue
   used++
   for(let p=0;p<N;p++){const jp=w*rows[o+p];g[p]-=jp*r;for(let q=p;q<N;q++)A[p*N+q]+=jp*rows[o+q]}
  }
  for(let p=0;p<N;p++){for(let q=0;q<p;q++)A[p*N+q]=A[q*N+p];A[p*N+p]*=1.0001;A[p*N+p]+=1e-6}
  const solve=factor(A,N)
  if(!solve)return null
  const step=solve(g),before=corners.map(c=>put(H,...c))
  for(let p=0;p<8;p++)H[p]+=step[p]
  for(let p=0;p<4;p++)light[p]+=step[8+p]
  normal=A
  const moved=Math.max(...corners.map((c,i)=>{const q=put(H,...c);return Math.hypot(q[0]-before[i][0],q[1]-before[i][1])}))
  if(!(moved<1e5))return null
  if(moved<.005*k)break
 }
 return {H,sigma,normal,used}
}
// Standard deviation of the worst corner, in pixels. Neighbouring pixels err together: counted as four in one.
function doubt({H,sigma,normal},corners){
 const solve=factor(normal,12)
 if(!solve)return Infinity
 const cov=[]
 for(let p=0;p<8;p++){const e=new Float64Array(12);e[p]=1;cov.push(solve(e))}
 return Math.max(...corners.map(([u,v])=>{
  const d=H[6]*u+H[7]*v+1,[x,y]=put(H,u,v)
  const J=[[u/d,v/d,1/d,0,0,0,-u*x/d,-v*x/d],[0,0,0,u/d,v/d,1/d,-u*y/d,-v*y/d]]
  let sum=0
  for(const j of J)for(let p=0;p<8;p++)for(let q=0;q<8;q++)sum+=j[p]*cov[p][q]*j[q]
  return 2*sigma*Math.sqrt(Math.max(0,sum))
 }))
}
const masked=list=>list.map(c=>c.std>=5&&c.n>=8&&c.ncc<.45)
// Aligns the reference to the picture, starting at H. null without enough evidence.
function align(tmpl,pyr,start){
 const quadOf=H=>tmpl.corners.map(c=>put(H,...c)),first=quadOf(start)
 if(!convex(first))return null
 // A surface seen larger or smaller than in the reference is compared at matching levels of the two.
 const k=Math.round(Math.log2(Math.max(.1,Math.sqrt(Math.abs(area(first)))/tmpl.S))),top=pyr.length-1
 const pair=s=>{const t=Math.min(top,s+Math.max(0,-k)),c=Math.min(top,s+Math.max(0,k));return [tmpl.levels[t],pyr[c],2**c]}
 let H=start,off=null,fit
 for(let s=2;s>=0;s--){
  const [points,im,scale]=pair(s)
  if(points.length<160)continue
  if(s<2)off=masked(cells(points,im,scale,H))
  fit=refine(points,im,scale,H,off,s?12:10,!s,tmpl.corners)
  if(fit)H=fit.H
  else if(!s)return null
 }
 const [points,im,scale]=pair(0)
 if(!fit)return null
 // What is covered is judged again where the surface now is.
 const again=masked(cells(points,im,scale,H))
 if(again.some((v,i)=>v!==off?.[i])){off=again;fit=refine(points,im,scale,H,off,10,true,tmpl.corners);if(!fit)return null;H=fit.H}
 const list=cells(points,im,scale,H),good=[]
 let textured=0,sum=0,n=0
 list.forEach((c,i)=>{
  if(c.std<5)return
  textured++
  if(c.ncc>=CELL){good.push(i);sum+=c.ncc*c.n;n+=c.n}
 })
 const span=f=>good.length?Math.max(...good.map(f))-Math.min(...good.map(f))+1:0
 if(good.length<Math.max(5,.2*textured)||span(i=>i%GRID)<SPAN||span(i=>i/GRID|0)<SPAN||sum/n<NCC)return null
 if(tmpl.rims&&sides(tmpl,im,scale,H)<3)return null
 const quad=quadOf(H)
 if(!convex(quad)||area(quad)*area(first)<=0||Math.abs(area(quad))<64)return null
 const unsure=doubt(fit,tmpl.corners)
 if(!(unsure<=SURE))return null
 return {H,quad,q:sum/n,unsure}
}

// ---- motion blur ----
// The reference smeared as the present picture is: along the path each point takes from one H to the other, for the
// share of that time the shutter was open. Sharp against smeared would agree too little to prove anything.
function smeared(tmpl,ref,H,before,shutter){
 const levels=tmpl.levels.map((points,l)=>{
  const im=ref[l],k=2**l,out=Float32Array.from(points)
  for(let i=0;i<out.length;i+=4){
   const u=out[i],v=out[i+1],d=H[6]*u+H[7]*v+1,[x,y]=put(H,u,v),[x0,y0]=put(before,u,v)
   const a=(H[0]-H[6]*x)/d,b=(H[1]-H[7]*x)/d,c=(H[3]-H[6]*y)/d,e=(H[4]-H[7]*y)/d,det=a*e-b*c
   const du=shutter*(e*(x-x0)-b*(y-y0))/det,dv=shutter*(a*(y-y0)-c*(x-x0))/det
   let sum=0,n=0
   for(let s=-3;s<=3;s++){
    const px=(tmpl.c[0]+tmpl.S*(u+du*s/6))/k-.5,py=(tmpl.c[1]+tmpl.S*(v+dv*s/6))/k-.5
    if(px>=0&&py>=0&&px<im.w-1&&py<im.h-1){sum+=at(im,px,py);n++}
   }
   if(n===7)out[i+2]=sum/n
  }
  return out
 })
 return {...tmpl,levels}
}
// The alignment, and when the surface is moving fast and the sharp reference does not explain the picture well,
// again with the reference smeared by that motion.
function measure(tmpl,ref,pyr,start,last){
 let got=align(tmpl,pyr,start)
 if(!last||got&&got.q>.93)return got
 const H=got?got.H:start,motion=Math.max(...tmpl.corners.map(c=>{const a=put(H,...c),b=put(last,...c);return Math.hypot(a[0]-b[0],a[1]-b[1])}))
 if(!(motion>4))return got
 const l=Math.min(pyr.length-1,1)
 let best=null,most=score(tmpl.levels[l],pyr[l],2**l,H)
 for(const shutter of [.3,.55,.8]){
  const t=smeared(tmpl,ref,H,last,shutter),s=score(t.levels[l],pyr[l],2**l,H)
  if(s>most){most=s;best={t,shutter}}
 }
 if(!best)return got
 let again=align(best.t,pyr,H)
 // Once more with the path of the place just found.
 if(again)again=align(smeared(tmpl,ref,again.H,last,best.shutter),pyr,again.H)||again
 return again&&(!got||again.q>got.q)?again:got
}

// ---- where to start ----
// Corners of detail in the compared region, strongest of each cell of a fine grid.
function detail(im,quad,mode){
 const S=Math.sqrt(Math.abs(area(quad))),[from,to]=reach(mode,S),out=[]
 const x0=Math.max(4,Math.floor(Math.min(...quad.map(p=>p[0]))-to)),x1=Math.min(im.w-5,Math.ceil(Math.max(...quad.map(p=>p[0]))+to))
 const y0=Math.max(4,Math.floor(Math.min(...quad.map(p=>p[1]))-to)),y1=Math.min(im.h-5,Math.ceil(Math.max(...quad.map(p=>p[1]))+to))
 const g=Math.max(8,Math.round(S/18)),w=im.w,d=im.data
 for(let cy=y0;cy<y1;cy+=g)for(let cx=x0;cx<x1;cx+=g){
  let best=30,spot
  for(let y=cy;y<Math.min(cy+g,y1);y+=2)for(let x=cx;x<Math.min(cx+g,x1);x+=2){
   let a=0,b=0,c=0
   for(let j=-2;j<=2;j++)for(let k=-2;k<=2;k++){const o=(y+j)*w+x+k,dx=d[o+1]-d[o-1],dy=d[o+w]-d[o-w];a+=dx*dx;b+=dx*dy;c+=dy*dy}
   const value=((a+c)-Math.hypot(a-c,2*b))/100
   if(value>best){const e=outside(quad,x+.5,y+.5);if(e>=from&&e<=to){best=value;spot=[x+.5,y+.5]}}
  }
  if(spot)out.push(spot)
 }
 return out
}
// Points followed from a picture where the surface is known (last) to the present one, and the homography they say.
function followed(cv,last,pyr,tmpl){
 const im=last.pyr[0],now=pyr[0],spots=detail(im,last.quad,tmpl.mode)
 if(spots.length<8)return null
 // The same rectangle of both pictures, with room for the motion.
 const span=k=>{const v=last.quad.map(p=>p[k]),room=.6*(Math.max(...v)-Math.min(...v))+40,size=k?im.h:im.w;return [Math.max(0,Math.floor(Math.min(...v)-room)),Math.min(size,Math.ceil(Math.max(...v)+room))]}
 const [x0,x1]=span(0),[y0,y1]=span(1),w=x1-x0,h=y1-y0
 if(w<24||h<24)return null
 const mats=[],keep=m=>(mats.push(m),m)
 try{
  const crop=source=>{const m=keep(new cv.Mat(h,w,cv.CV_8U)),to=m.data;for(let y=0;y<h;y++)for(let x=0;x<w;x++)to[y*w+x]=source.data[(y+y0)*source.w+x+x0];return m}
  const A=crop(im),B=crop(now),from=spots.flatMap(([x,y])=>[x-x0-.5,y-y0-.5])
  const src=keep(cv.matFromArray(spots.length,1,cv.CV_32FC2,from)),dst=keep(new cv.Mat()),back=keep(new cv.Mat()),ok=keep(new cv.Mat()),rev=keep(new cv.Mat()),err=keep(new cv.Mat())
  const how=[new cv.Size(21,21),4,new cv.TermCriteria(3,30,.01)]
  cv.calcOpticalFlowPyrLK(A,B,src,dst,ok,err,...how)
  cv.calcOpticalFlowPyrLK(B,A,dst,back,rev,err,...how)
  const inverse=homography(last.quad,tmpl.corners),first=[],second=[]
  if(!inverse)return null
  spots.forEach((p,i)=>{
   if(!ok.data[i]||!rev.data[i]||Math.hypot(back.data32F[2*i]-from[2*i],back.data32F[2*i+1]-from[2*i+1])>1)return
   const [u,v]=put(inverse,...p)
   first.push(u*tmpl.S,v*tmpl.S);second.push(dst.data32F[2*i]+x0+.5,dst.data32F[2*i+1]+y0+.5)
  })
  if(first.length<16)return null
  const P=keep(cv.matFromArray(first.length/2,1,cv.CV_32FC2,first)),Q=keep(cv.matFromArray(second.length/2,1,cv.CV_32FC2,second))
  const found=keep(cv.findHomography(P,Q,cv.RANSAC,2.5))
  if(found.rows!==3)return null
  const m=found.data64F,s=m[8]
  return [m[0]*tmpl.S/s,m[1]*tmpl.S/s,m[2]/s,m[3]*tmpl.S/s,m[4]*tmpl.S/s,m[5]/s,m[6]*tmpl.S/s,m[7]*tmpl.S/s]
 }finally{for(const m of mats)m.delete()}
}
// After a loss: the best plain shift of the last known place, searched on the smallest pictures.
function shifted(tmpl,pyr,H){
 const l=Math.min(pyr.length-1,3),im=pyr[l],k=2**l,points=tmpl.levels[l]
 if(points.length<80)return null
 const R=Math.min(24,Math.max(4,Math.round(.6*tmpl.S/k)))
 let best=.35,found=null
 for(let dy=-R;dy<=R;dy+=1)for(let dx=-R;dx<=R;dx+=1){
  const x=dx*k,y=dy*k,moved=[H[0]+x*H[6],H[1]+x*H[7],H[2]+x,H[3]+y*H[6],H[4]+y*H[7],H[5]+y,H[6],H[7]]
  const s=score(points,im,k,moved)
  if(s>best){best=s;found=moved}
 }
 return found
}
// One frame: the starts are tried from the most promising until one is proven.
function locate(cv,tmpl,ref,pyr,state){
 const starts=[],{last,previous,lost}=state
 if(last){
  const flow=followed(cv,last,pyr,tmpl)
  if(flow)starts.push(flow)
  // The same motion again.
  if(previous&&!lost){
   const next=last.quad.map((p,i)=>p.map((v,k)=>2*v-previous[i][k])),H=homography(tmpl.corners,next)
   if(H)starts.push(H)
  }
  starts.push(last.H)
  if(lost){const found=shifted(tmpl,pyr,last.H);if(found)starts.push(found)}
 }
 const l=Math.min(pyr.length-1,2),ranked=starts.map(H=>({H,s:score(tmpl.levels[l],pyr[l],2**l,H)})).sort((a,b)=>b.s-a.s)
 for(let i=0;i<Math.min(lost?4:2,ranked.length);i++){
  const got=measure(tmpl,ref,pyr,ranked[i].H,!lost&&last&&last.H)
  if(got)return got
 }
 return null
}
// From the marked picture one way (dir), up to and not including end.
async function walk(cv,get,ref,dir,end,out,report){
 const tmpl=ref.tmpl,state={last:{pyr:ref.pyr,quad:ref.quad,H:tmpl.H},previous:null,lost:false}
 for(let i=ref.at+dir;i!==end;i+=dir){
  const pyr=await get(i),got=pyr&&locate(cv,tmpl,ref.pyr,pyr,state)
  if(got){
   state.previous=state.lost?null:state.last.quad;state.last={pyr,quad:got.quad,H:got.H};state.lost=false
   out.set(i,got)
  }else state.lost=true
  report(i)
 }
}
// pictures: get(i) gives {data,w,h} grey or null. refs: [{at, quad}] in pixels of the pictures.
// Returns one entry per picture: {c: 4 corners, q, ref} or null.
async function track(cv,get,count,refs,mode,report=()=>{}){
 const held=new Map()
 // The pyramids of the last pictures, shared by the two sides between two marks.
 const pyr=async i=>{
  if(held.has(i))return held.get(i)
  const g=await get(i),p=g&&pyramid(g.data,g.w,g.h)
  held.set(i,p)
  if(held.size>3)held.delete(held.keys().next().value)
  return p
 }
 const list=[...new Map(refs.map(r=>[r.at,r])).values()].sort((a,b)=>a.at-b.at),out=Array(count).fill(null)
 for(const r of list){r.pyr=await pyr(r.at);if(r.pyr)r.tmpl=template(r.pyr,r.quad,mode)}
 const usable=list.filter(r=>r.tmpl)
 if(!usable.length)return out
 // Before the first mark, between each two from both sides, after the last.
 const spans=[{from:usable[0],dir:-1,end:-1},...usable.slice(1).flatMap((b,i)=>[{from:usable[i],dir:1,end:b.at},{from:b,dir:-1,end:usable[i].at}]),{from:usable.at(-1),dir:1,end:count}]
 const sides=spans.map(()=>new Map()),total=spans.reduce((s,p)=>s+Math.max(0,(p.end-p.from.at)*p.dir-1),0)
 let done=0
 for(const [n,p] of spans.entries())await walk(cv,pyr,p.from,p.dir,p.end,sides[n],()=>report(++done,total))
 for(const r of usable)out[r.at]={c:r.quad,q:1,ref:true}
 spans.forEach((p,n)=>{
  for(const [i,got] of sides[n]){
   const have=out[i]
   if(!have){out[i]={c:got.quad,q:got.q,from:p.from.at};continue}
   // Both sides measured it: the nearer mark weighs more.
   const a=have.from,w=(i-Math.min(a,p.from.at))/Math.abs(p.from.at-a),late=p.from.at>a?w:1-w
   out[i]={c:have.c.map((v,j)=>v.map((x,k)=>x+(got.quad[j][k]-x)*late)),q:Math.min(have.q,got.q)}
  }
 })
 return out.map(e=>e&&{c:e.c,q:e.q,...e.ref&&{ref:true}})
}

const round=v=>Math.round(v*1000)/1000
async function main(){
 const [,,video,requestFile,out]=process.argv
 if(!out)throw Error(L('Uso: surface.cjs <video> <pedido.json> <saida.json>','Usage: surface.cjs <video> <request.json> <output.json>'))
 if(fs.existsSync(out))throw Error('Output exists: '+out)
 const input=path.resolve(video),request=JSON.parse(fs.readFileSync(requestFile,'utf8').replace(/^\uFEFF/,''))
 if(!request.surfaces?.length)throw Error(L('Nenhuma superfície no pedido.','No surface in the request.'))
 const stretch=range(),info=decode.inspect(input,['-frames:v','1']),full=open(input),[W,H]=full.size,sx=W/info.w,sy=H/info.h
 const total=open.count(input)
 const [from,to]=stretch?[stretch[0],Math.min(stretch[1],total-1)]:[0,total-1]
 if(from>to)throw Error(L('Trecho fora do vídeo.','The range is outside the video.'))
 for(const s of request.surfaces){
  if(!s.refs?.length||!s.refs.every(r=>r.corners?.length===4&&convex(r.corners)))throw Error(L('Os cantos de "'+s.name+'" não formam um quadrilátero.','The corners of "'+s.name+'" do not make a quadrilateral.'))
  if(!s.refs.some(r=>r.frame>=from&&r.frame<=to))throw Error(L('A superfície "'+s.name+'" foi marcada fora do trecho.','The surface "'+s.name+'" was marked outside the range.'))
 }
 const cv=await new Promise(ok=>require('./cv.js').then(c=>{delete c.then;ok(c)}))
 const surfaces=[]
 try{
  const src=await open.distinct(full,total,[from,to]),count=src.real.length
  const get=async k=>{const rgb=await src.get(k);return rgb&&{data:decode.luma(rgb),w:W,h:H}}
  for(const [n,s] of request.surfaces.entries()){
   const refs=s.refs.filter(r=>r.frame>=from&&r.frame<=to).map(r=>({at:src.of[r.frame],quad:r.corners.map(([x,y])=>[x*sx,y*sy])}))
   const list=await track(cv,get,count,refs,s.mode==='edge'?'edge':'all',(done,all)=>process.stdout.write(JSON.stringify({surface:n+1,of:request.surfaces.length,frame:done,total:Math.max(1,all)})+'\n'))
   // Back to the pixels of the video and to its frames; a repeated picture holds the very same entry.
   const entries=list.map(e=>e&&{c:e.c.map(([x,y])=>[round(x/sx),round(y/sy)]),q:round(e.q),...e.ref&&{ref:true}})
   surfaces.push({id:s.id,name:s.name,mode:s.mode==='edge'?'edge':'all',refs:s.refs,frames:open.spread(entries,src.of)})
  }
 }finally{await full.close()}
 fs.writeFileSync(out,JSON.stringify({version:1,width:info.w,height:info.h,...stretch&&{range:[from,to]},surfaces}),{flag:'wx'})
}
module.exports={track,pyramid,template,align,homography,put,convex}
if(require.main===module)main().catch(e=>{console.error(e.message||String(e));process.exitCode=1})
 .then(()=>process.stdout.write(JSON.stringify({finished:process.exitCode||0})+'\n'))
