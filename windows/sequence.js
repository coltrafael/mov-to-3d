async function sequence(cv,solve,N,read,obs,[W,H]=[480,270],f=.9*Math.max(W,H)){
 const cx=W/2,cy=H/2, owned=new Set()
 function mat(...args){let m=args.length?cv.matFromArray(...args):new cv.Mat();owned.add(m);return m}
 function drop(...ms){for(const m of ms){m.delete();owned.delete(m)}}
 let live=[],prev
 const all=[]
 // One strong corner per free cell: dense at the start, sparser for the later additions.
 function plant(data,i,g){
  const busy=new Set(live.map(t=>{const [x,y]=t.p.at(-1);return Math.round(y/g)*W+Math.round(x/g)}))
  for(let y=g;y<H-10;y+=g)for(let x=g;x<W-10;x+=g){
   if(busy.has(y/g*W+x/g))continue
   let best=0,p
   for(let v=y-4;v<=y+4;v+=2)for(let u=x-4;u<=x+4;u+=2){
    let a=0,b=0,c=0
    for(let j=-2;j<=2;j++)for(let k=-2;k<=2;k++){
     const l=(v+j)*W+u+k,dx=data[l+1]-data[l-1],dy=data[l+W]-data[l-W]
     a+=dx*dx;b+=dx*dy;c+=dy*dy
    }
    const score=(a*c-b*b)/(a+c+1)
    if(score>best){best=score;p=[u,v]}
   }
   if(best>400){const t={s:i,p:[p]};live.push(t);all.push(t)}
  }
 }
 try{
 for(let i=0;i<N;i++){
  const data=await read(i)
  if(data===undefined && N===Infinity){N=i;break}
  if(data.length!==W*H)throw Error('frame size')
  const img=mat(H,W,cv.CV_8UC1,data)
  if(i&&live.length){
   const src=mat(live.length,1,cv.CV_32FC2,live.flatMap(t=>t.p.at(-1))),dst=mat(),back=mat(),ok=mat(),rev=mat(),err=mat()
   cv.calcOpticalFlowPyrLK(prev,img,src,dst,ok,err)
   cv.calcOpticalFlowPyrLK(img,prev,dst,back,rev,err)
   live=live.filter((t,j)=>{
    const x=dst.data32F[2*j],y=dst.data32F[2*j+1],p=t.p.at(-1)
    if(!ok.data[j]||!rev.data[j]||x<6||y<6||x>=W-6||y>=H-6||Math.hypot(back.data32F[2*j]-p[0],back.data32F[2*j+1]-p[1])>.65)return false
    t.p.push([x,y]);return true
   })
   drop(src,dst,back,ok,rev,err)
  }
  if(i)drop(prev)
  if(i%4===0)plant(data,i,i?18:12)
  prev=img
 }
 if(!all.length)throw fail('texture')
 // Points visible in the whole shot give the direct solution. Otherwise build the scene step by step.
 let direct,problem
 try{direct=whole(live.filter(t=>t.s===0).map(t=>t.p))}catch(e){problem=e}
 const count=d=>d.frames.filter(Boolean).length
 if(direct&&count(direct)>=.95*N&&direct.cloud.length>=40&&direct.cloud.length>=.2*direct.persistent)return direct
 const steps=(typeof module==='undefined'?long:require('./long.js').long)(cv,solve,N,all,f,cx,cy)
 const none=()=>obs.map(()=>null)
 if(steps&&(!direct||count(steps)>=count(direct)))return {observed:obs,raw:none(),object:none(),width:W,height:H,scale:'relative',persistent:direct?.persistent??0,...steps}
 if(direct)return direct
 throw fail(all.some(t=>t.p.length>=12)&&still()?'still':'lost',problem)
 }finally{for(const m of owned)m.delete()}
 function fail(reason,cause){return Object.assign(Error(reason,{cause}),{reason})}
 // Little image motion overall: there is no parallax to measure.
 function still(){
  const far=all.filter(t=>t.p.length>=12).map(t=>Math.hypot(t.p.at(-1)[0]-t.p[0][0],t.p.at(-1)[1]-t.p[0][1])).sort((a,b)=>a-b)
  return far[far.length>>1]<6
 }
 function whole(tracks){
 const pairs=tracks.map(t=>[...t[0],...t.at(-1)])
 if(pairs.length<12)throw Error('not enough persistent features')
 let seed=22,keep=[],pose
 // Keep sampling while fewer than 60% of the tracks agree. Twelve picks are rarely all good.
 for(let i=0;i<150||i<3000&&keep.length<.6*pairs.length;i++){
  const pick=new Set()
  while(pick.size<12)pick.add(Math.floor(((seed=(1664525*seed+1013904223)>>>0)/4294967296)*pairs.length))
  let fit
  try{fit=solve([...pick].map(j=>pairs[j]),f,cx,cy)}catch{continue}
  const [a,b,c]=fit.t
  const inliers=pairs.map(([x,y,u,v],j)=>{
   const [p,q,r]=fit.R.map(row=>row[0]*(x-cx)/f+row[1]*(y-cy)/f+row[2])
   const l=b*r-c*q,m=c*p-a*r,n=a*q-b*p
   return Math.abs(l*(u-cx)+m*(v-cy)+n*f)<1.2*Math.hypot(l,m)?j:-1
  }).filter(j=>j>=0)
  if(inliers.length>keep.length){keep=inliers;pose=fit}
 }
 if(!pose)throw Error("no consensus")
 const fit=solve(keep.map(j=>pairs[j]),f,cx,cy,pose)
 const ids=keep.filter((_,j)=>fit.points[j]),cloud=fit.points.filter(Boolean).map(p=>p.X)
 const world=mat(ids.length,1,cv.CV_32FC3,cloud.flat()),K=mat(3,3,cv.CV_64F,[f,0,cx,0,f,cy,0,0,1])
 const dist=mat(),r=mat(),t=mat(),R=mat(),inside=mat(),frames=[]
 for(let i=0;i<N;i++){
  const xy=mat(ids.length,1,cv.CV_32FC2,ids.flatMap(j=>tracks[j][i]))
  if(!cv.solvePnPRansac(world,xy,K,dist,r,t,false,150,2,.999,inside)||inside.rows<8)frames.push(null)
  else{
   cv.Rodrigues(r,R)
   const A=Array.from(R.data64F),B=Array.from(t.data64F)
   const C=[0,1,2].map(k=>-B.reduce((s,x,j)=>s+x*A[j*3+k],0))
   frames.push({C,R:A,inliers:inside.rows})
  }
  drop(xy)
 }
 const model=typeof module==='undefined'?rigidObject:require('./object.js').rigidObject
 const raw=model(obs,tracks,cloud,frames,f,false,cx,cy)
 const corrected=model(obs,tracks,cloud,frames,f,true,cx,cy)
 const object=raw.map((p,i)=>p&&!p.axis&&corrected[i]?.axis?corrected[i]:p)
 return {observed:obs,raw,object,f,width:W,height:H,scale:'relative',persistent:pairs.length,cloud,frames}
 }
}
if(typeof module!=='undefined')module.exports=sequence
