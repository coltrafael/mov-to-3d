// Normal map of a video, to relight it: Metric3D v2 Small gives the surface of every frame, the depth of Video Depth
// Anything (depth.cjs) gives the steady large shapes, and optical flow holds it still between frames. One ProRes 4444
// video, camera space, OpenGL: red = X to the right, green = Y UP, blue = Z towards the camera, colour = normal*.5+.5.
// Usage: node normals.cjs video new.mov [focal]. focal (or MOV3D_FOCAL): focal length / long side of the picture, from
// the tracked camera. Prints one JSON line per step, {"finished":code} at the end. MOV3D_RANGE as in depth.cjs.
// Inside, vectors are x right, y down, z away (planar: all x, all y, all z); only the output flips y and z.
const fs=require('node:fs'),path=require('node:path')
const D=require('./depth.cjs'),stretch=require('./range.cjs'),L=require('./lang.cjs')
const home=process.env.MOV3D_AI||__dirname
// Picture given to the normal network (multiples of 28, about this many pixels) and focal length when none is known.
const AREA=616*1092,FOCAL=.9
// Frames of each shot that fit the depth to the network, smoothing of the depth and of the blend, flow grid divisor.
const FIT=16,SMOOTH=1.2,LOW=14,SHRINK=4,FLOW=2
// Graphics card against processor on the first frame, mean angle in degrees (about 2 when it works).
const SAME=8
// The network was made for wide pictures: on a tall one (9:16) it loses the walls, more so on the graphics card. So a
// tall picture is squeezed to this height over width first. Measured on a made scene with a known wall: 22 degrees off
// against 38 (processor) and 65 (card) as it was, and card and processor agree again. Overlapping crops were worse (75).
const TALL=1.35,SQUEEZE=1.3
const TAGS=['-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709','-color_range','tv']
const fail=(message,code=1)=>Object.assign(Error(message),{code})
const canceled=()=>L('Cancelado.','Canceled.')
const wrong=()=>L('A placa de vídeo devolveu valores errados.','The graphics card returned wrong values.')

function gridSize(w,h){
 const s=Math.sqrt(AREA/(w*h)),fit=v=>Math.max(28,Math.round(v*s/28)*28)
 return [fit(w),fit(h)]
}
function unit(n){
 const P=n.length/3
 for(let i=0;i<P;i++){
  const a=n[i],b=n[i+P],c=n[i+2*P],l=Math.sqrt(a*a+b*b+c*c)
  if(l>0){n[i]=a/l;n[i+P]=b/l;n[i+2*P]=c/l}else{n[i]=0;n[i+P]=0;n[i+2*P]=-1}
 }
 return n
}
// The size the network sees for a grid.
function netSize([W,H]){return H>W*TALL?[W,Math.round(W*SQUEEZE/28)*28]:[W,H]}
// Height H to height h, keeping the width: mean of the rows covered when shrinking, linear when growing.
function rows(a,W,H,h){
 const o=new a.constructor(W*h),step=H/h,line=new Float64Array(W)
 for(let y=0;y<h;y++){
  line.fill(0)
  const add=(j,q)=>{for(let x=0,i=j*W;x<W;x++,i++)line[x]+=a[i]*q}
  if(step>1){
   const from=y*step,to=from+step
   for(let j=Math.floor(from);j<to&&j<H;j++)add(j,(Math.min(to,j+1)-Math.max(from,j))/step)
  }else{
   const u=Math.max(0,Math.min(H-1,(y+.5)*step-.5)),j=u|0
   add(j,1-(u-j));add(Math.min(H-1,j+1),u-j)
  }
  o.set(line,y*W)
 }
 return o
}
// Robust 1/Z = a*d + b of the depth d of the video against the depth of the network. weight: how much the depth of the
// video can be trusted here, 0 to 1 (0 when the fit goes backwards or says little). floor: smallest 1/Z accepted.
function fit(X,Y){
 const none={a:0,b:0,floor:1e-4,weight:0},n=X.length
 if(n<16)return none
 let a=1,b=0,r=0
 const res=new Float64Array(n)
 for(let k=0;k<8;k++){
  let med=0
  if(k){for(let i=0;i<n;i++)res[i]=Math.abs(Y[i]-a*X[i]-b);med=Float64Array.from(res).sort()[n>>1]||1e-6}
  let sw=0,sx=0,sy=0,xx=0,xy=0,yy=0
  for(let i=0;i<n;i++){const q=k?1/(1+(res[i]/(2*med))**2):1,x=X[i],y=Y[i];sw+=q;sx+=q*x;sy+=q*y;xx+=q*x*x;xy+=q*x*y;yy+=q*y*y}
  const vx=sw*xx-sx*sx,vy=sw*yy-sy*sy,cov=sw*xy-sx*sy
  if(!(vx>1e-9*sw*xx&&vy>0))return none
  a=cov/vx;b=(sy-a*sx)/sw;r=cov/Math.sqrt(vx*vy)
 }
 if(!(a>0&&Number.isFinite(b)))return none
 const near=Float64Array.from(Y).sort()[n/20|0]
 return {a,b,floor:Math.max(b,near,1e-4)*.25,weight:Math.max(0,Math.min(1,(r-.5)/.35))}
}
// Normals of the surface Z = 1/(a*d+b) seen with focal length f in pixels of the grid.
function fromDepth(d,[W,H],f,{a,b,floor}){
 const P=W*H,o=new Float32Array(3*P),Z=new Float32Array(P)
 for(let i=0;i<P;i++)Z[i]=1/Math.max(a*d[i]+b,floor)
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){
  const i=y*W+x,l=x?i-1:i,r=x<W-1?i+1:i,u=y?i-W:i,v=y<H-1?i+W:i
  const zx=(Z[r]-Z[l])/(r-l||1),zy=(Z[v]-Z[u])/((v-u)/W||1)
  o[i]=zx*f;o[i+P]=zy*f;o[i+2*P]=-(Z[i]+(x-W/2)*zx+(y-H/2)*zy)
 }
 return unit(o)
}
// Large shapes from the depth, detail from the network: n + weight * low(depth - n). low() smooths one plane.
function blend(net,depth,weight,low){
 const P=net.length/3,o=Float32Array.from(net),d=new Float32Array(P)
 for(let c=0;c<3;c++){
  for(let i=0;i<P;i++)d[i]=depth[c*P+i]-net[c*P+i]
  const s=low(d)
  for(let i=0;i<P;i++)o[c*P+i]+=weight*s[i]
 }
 return unit(o)
}
// For each pixel, where it was in the previous frame, or -1. back and forth: the two flows on the grid divided by q,
// gray and before: the two small pictures. A motion that does not come back, or changes the brightness, is refused.
function warp(back,forth,gray,before,[W,H],q=FLOW){
 const w=Math.floor(W/q),h=Math.floor(H/q),m=new Int32Array(W*H).fill(-1)
 for(let y=0;y<H;y++){
  const row=Math.min(h-1,y/q|0)*w
  for(let x=0;x<W;x++){
   const j=row+Math.min(w-1,x/q|0),u=back[2*j],v=back[2*j+1],X=Math.round(x+u*q),Y=Math.round(y+v*q)
   if(!(X>=0&&Y>=0&&X<W&&Y<H))continue
   const k=Math.min(h-1,Y/q|0)*w+Math.min(w-1,X/q|0),a=forth[2*k]+u,b=forth[2*k+1]+v
   if(a*a+b*b>1||Math.abs(gray[j]-before[k])>18)continue
   m[y*W+x]=Y*W+X
  }
 }
 return m
}
// Up to 80% of the previous result where it agrees with this frame.
function steady(n,prev,map){
 const P=n.length/3,o=Float32Array.from(n)
 for(let i=0;i<P;i++){
  const j=map[i]
  if(j<0)continue
  const dot=n[i]*prev[j]+n[i+P]*prev[j+P]+n[i+2*P]*prev[j+2*P],k=.8*Math.max(0,Math.min(1,(dot-.85)/.12))
  if(k)for(let c=0;c<3;c++)o[i+c*P]=n[i+c*P]*(1-k)+prev[j+c*P]*k
 }
 return unit(o)
}
// Where each full size pixel falls in the small picture.
function spots(full,small){
 return Array.from({length:full},(_,i)=>{const u=Math.max(0,Math.min(small-1,(i+.5)*small/full-.5)),a=Math.min(u|0,Math.max(0,small-2));return [a,Math.min(a+1,small-1),u-a]})
}
// Grid normals to the video size as yuv444p10le (BT.709, video range), renormalized. Of the four neighbours, those of a
// different colour in the picture weigh little, so outlines stay sharp. guide: grid RGB, rgb: full RGB.
function picture(n,guide,[W,H],rgb,[w,h]){
 const P=W*H,full=w*h,out=new Uint16Array(3*full),xs=spots(w,W),ys=spots(h,H)
 for(let y=0,i=0;y<h;y++){
  const [y0,y1,t]=ys[y]
  for(let x=0;x<w;x++,i++){
   const [x0,x1,s]=xs[x],r=rgb[3*i],g=rgb[3*i+1],b=rgb[3*i+2]
   let X=0,Y=0,Z=0
   for(let c=0;c<4;c++){
    const k=(c&2?y1:y0)*W+(c&1?x1:x0),dr=r-guide[3*k],dg=g-guide[3*k+1],db=b-guide[3*k+2],near=1/(1+(dr*dr+dg*dg+db*db)/600)
    const q=(c&1?s:1-s)*(c&2?t:1-t)*(near*near+1e-4)
    X+=q*n[k];Y+=q*n[k+P];Z+=q*n[k+2*P]
   }
   const l=Math.sqrt(X*X+Y*Y+Z*Z)||1
   const R=.5+.5*X/l,G=.5-.5*Y/l,B=.5-.5*Z/l,luma=.2126*R+.7152*G+.0722*B
   out[i]=64.5+876*luma;out[full+i]=512.5+896*(B-luma)/1.8556;out[2*full+i]=512.5+896*(R-luma)/1.5748
  }
 }
 return out
}
// The way back, as an editor reads the file: 0..1 RGB of pixel i.
function colour(yuv,i){
 const full=yuv.length/3,Y=(yuv[i]-64)/876,u=(yuv[full+i]-512)/896,v=(yuv[2*full+i]-512)/896
 const R=Y+1.5748*v,B=Y+1.8556*u
 return [R,(Y-.2126*R-.0722*B)/.7152,B]
}

// Smoothing with OpenCV. A wide blur is done on a smaller picture: same result, much faster.
function filters(cv,[W,H]){
 const run=(plane,steps)=>{
  let m=cv.matFromArray(H,W,cv.CV_32F,plane)
  for(const step of steps){const o=new cv.Mat();step(m,o);m.delete();m=o}
  const r=Float32Array.from(m.data32F);m.delete()
  return r
 }
 const gauss=s=>(a,b)=>cv.GaussianBlur(a,b,new cv.Size(0,0),s,s),size=(w,h,how)=>(a,b)=>cv.resize(a,b,new cv.Size(w,h),0,0,how)
 return {
  smooth:plane=>run(plane,[gauss(SMOOTH)]),
  low:plane=>run(plane,[size(W/SHRINK,H/SHRINK,cv.INTER_AREA),gauss(LOW/SHRINK),size(W,H,cv.INTER_LINEAR)]),
  gray(rgb){
   const m=cv.matFromArray(H,W,cv.CV_8UC3,rgb),g=new cv.Mat(),s=new cv.Mat()
   cv.cvtColor(m,g,cv.COLOR_RGB2GRAY);cv.resize(g,s,new cv.Size(W/FLOW,H/FLOW),0,0,cv.INTER_AREA);m.delete();g.delete()
   return s
  },
  flow(a,b){const o=new cv.Mat();cv.calcOpticalFlowFarneback(a,b,o,.5,4,21,3,7,1.5,0);const r=Float32Array.from(o.data32F);o.delete();return r}
 }
}

// The normal network: grid RGB in; unit normals and depth out. half: the 16 bit floats the model takes and gives.
let binding,half
class Tensor{constructor(type,data,dims){this.type=type;this.data=data;this.dims=dims;this.size=data.length;this.location='cpu'}}
function halves(){
 if(half)return half
 const to=new Float32Array(1),bits=new Uint32Array(to.buffer),from=new Float32Array(65536)
 for(let i=0;i<65536;i++){const s=i&0x8000?-1:1,e=i>>10&31,m=i&1023;from[i]=s*(e===0?m*2**-24:e===31?(m?NaN:Infinity):(1+m/1024)*2**(e-15))}
 const M=[123.675,116.28,103.53],S=[58.395,57.12,57.375]
 const input=M.map((mean,c)=>Uint16Array.from({length:256},(_,v)=>{to[0]=(v-mean)/S[c];const x=bits[0],s=x>>>16&0x8000,e=(x>>>23&255)-112,m=x&0x7fffff;return e<=0?s:e>30?s|0x7c00:s|e<<10|m>>13}))
 return half={from,input}
}
async function network(file,gpu){
 if(!binding){binding=require(path.join(home,'onnxruntime_binding.node'));binding.initOrtOnce(3,Tensor,true)}
 const s=new binding.InferenceSession(),{from,input}=halves()
 await s.loadModel(file,{executionProviders:(gpu?['dml','cpu']:['cpu']).map(name=>({name})),logSeverityLevel:3})
 const floats=t=>{const u=new Uint16Array(t.data.buffer,t.data.byteOffset,t.data.length),r=new Float32Array(u.length);for(let i=0;i<u.length;i++)r[i]=from[u[i]];return r}
 const one=async(rgb,[W,H])=>{
  const P=W*H,x=new Uint16Array(3*P)
  for(let c=0;c<3;c++)for(let i=0;i<P;i++)x[c*P+i]=input[c][rgb[3*i+c]]
  const o=await s.run({pixel_values:new Tensor('float16',x,[1,3,H,W])},{predicted_depth:null,predicted_normal:null},{})
  const n=floats(o.predicted_normal)
  // A card short of memory can answer black or rubbish without any error.
  let length=0,count=0
  for(let i=0;i<P;i+=997){length+=Math.hypot(n[i],n[i+P],n[i+2*P]);count++}
  if(!(length/count>.5&&length/count<2))throw Error(wrong())
  return {n:unit(n),z:floats(o.predicted_depth)}
 }
 return {
  close:()=>s.dispose?.(),
  async infer(rgb,size){
   const [W,H]=size,seen=netSize(size),h=seen[1]
   if(h===H)return one(rgb,size)
   const got=await one(rows(Uint8ClampedArray.from(rgb),3*W,H,h),seen),n=new Float32Array(3*W*H)
   for(let c=0;c<3;c++)n.set(rows(got.n.subarray(c*W*h,(c+1)*W*h),W,h,H),c*W*H)
   return {n:unit(n),z:rows(got.z,W,h,H)}
  }
 }
}
// Mean angle between two sets of normals, degrees.
function angle(a,b,step=7){
 const P=a.length/3
 let sum=0,n=0
 for(let i=0;i<P;i+=step){sum+=Math.acos(Math.max(-1,Math.min(1,a[i]*b[i]+a[i+P]*b[i+P]+a[i+2*P]*b[i+2*P])));n++}
 return sum/n*180/Math.PI
}

// deps: {info, decode(size), openDepth(plan), openNormal(gpu), encode(file,w,h,fps,comment), cv, card, free, say, stop,
// range, focal}. clock(phase,ms) and probe({frame,net,out,map,fit}) are for measurements.
async function run(video,out,deps){
 const {info,openDepth,openNormal,cv,say=()=>{},stop=()=>false,range=null,focal=FOCAL,clock=()=>{}}=deps
 const {w,h,fps,times}=info
 const [first,end]=range||[0,times.length-1],total=end-first+1
 if(range&&!(end<times.length))throw fail(L('Trecho inválido: o vídeo tem '+times.length+' quadros.','Invalid range: the video has '+times.length+' frames.'))
 const decode=D.ranged(deps.decode,range)
 out=path.resolve(out)
 const taken=()=>{if(fs.existsSync(out))throw fail(L('O arquivo de saída já existe: ','The output file already exists: ')+out)}
 taken()
 fs.mkdirSync(path.dirname(out),{recursive:true})
 D.leftovers(out)
 const list=D.plans(w,h,'rapida',deps.card,deps.free??null),size=gridSize(w,h),[W,H]=size,P=W*H
 // ProRes 4444 of normals: under 1.2 bytes per pixel. In between only the depth maps, at model size.
 const need=total*(w*h*1.2+list[0].size[0]*list[0].size[1]*4)+200e6
 const disk=fs.statfsSync(path.dirname(out))
 if(disk.bavail*disk.bsize<need)throw fail(L('Falta espaço em disco: são precisos cerca de '+Math.ceil(need/1e9)+' GB.','Not enough disk space: about '+Math.ceil(need/1e9)+' GB are needed.'))
 const temp=out+'.parcial-'+process.pid,part=path.join(temp,'normals.mov'),low=path.join(temp,'low.bin')
 const remove=()=>fs.rmSync(temp,{recursive:true,force:true})
 const check=()=>{if(stop())throw fail(canceled())}
 const timed=async(phase,work)=>{const t=process.hrtime.bigint(),r=await work();clock(phase,Number(process.hrtime.bigint()-t)/1e6);return r}
 let film,net,file
 const quit=()=>{try{film?.stop();remove()}catch{}process.exit(1)}
 const signals=['SIGINT','SIGTERM','SIGHUP']
 signals.forEach(s=>process.once(s,quit))
 try{
  fs.mkdirSync(temp,{recursive:true})
  if(!list[0].gpu)say({warning:D.WARN.cpu})
  // First: the depth of the whole video to disk. Its network is closed before the other one opens.
  const {plan,count,cuts,same}=await timed('depth',()=>D.measure({open:openDepth,say,decode,low,list,check,first,total}))
  const [mw,mh]=plan.size,map=new Float32Array(mw*mh),bytes=Buffer.from(map.buffer),frames=same.length
  file=fs.openSync(low,'r')
  const read=k=>fs.readSync(file,bytes,0,bytes.length,k*bytes.length)
  let min=Infinity,max=-Infinity
  for(let k=0;k<count;k++){read(k);for(const v of map){if(v<min)min=v;if(v>max)max=v}}
  const span=max-min||1
  // shots: the distinct frames of each one, by their place in the depth file.
  const shots=[],starts=new Set(cuts)
  same.forEach((j,i)=>{if(j!==i)return;if(!shots.length||starts.has(first+i))shots.push([]);shots.at(-1).push(i)})

  // The network: on the card while it answers what the processor does.
  let gpu=plan.gpu,checked=false
  const drop=async(e)=>{say({warning:D.WARN.cpu,detail:e.message});await net?.close?.();net=null;gpu=false}
  const infer=async rgb=>{
   for(;;){
    try{
     net??=await openNormal(gpu)
     const got=await net.infer(rgb,size)
     if(gpu&&!checked){
      const cpu=await openNormal(false)
      try{if(!(angle(got.n,(await cpu.infer(rgb,size)).n)<SAME))throw Error(wrong())}finally{await cpu.close?.()}
      checked=true
     }
     return got
    }catch(e){if(!gpu)throw e;await drop(e)}
   }
  }
  const {smooth,low:lowpass,gray,flow}=filters(cv,size)
  // Depth of distinct frame k at the grid, sharpened with its picture.
  const depthAt=(k,small,rgb)=>{
   read(k)
   for(let p=0;p<map.length;p++)map[p]=(map[p]-min)/span
   return D.upsample(map,small,plan.size,size,rgb,undefined,undefined,true)
  }
  // Both small pictures of the video, side by side with the frame number.
  async function* pictures(){
   const small=decode(plan.size)[Symbol.asyncIterator]()
   let i=0
   try{
    for await(const rgb of decode(size)){
     if(i>=frames)break
     check()
     yield {i:i++,rgb,small:(await small.next()).value}
    }
   }finally{await small.return?.()}
  }

  // Second: fit the depth to the network on a few frames of each shot.
  const picked=new Map(),fits=[]
  shots.forEach((shot,s)=>{const n=Math.min(FIT,shot.length);for(let j=0;j<n;j++)picked.set(shot[Math.floor((j+.5)*shot.length/n)],{s,X:[],Y:[]})})
  const place=new Map(shots.flat().map((i,k)=>[i,k]))
  await timed('fit',async()=>{
   const samples=shots.map(()=>({X:[],Y:[]}))
   let done=0
   for await(const {i,rgb,small} of pictures()){
    const at=picked.get(i)
    if(!at)continue
    const {z}=await infer(rgb),d=depthAt(place.get(i),small,rgb),{X,Y}=samples[at.s]
    for(let p=7;p<P;p+=997)if(z[p]>0&&Number.isFinite(z[p])){X.push(d[p]);Y.push(1/z[p])}
    say({step:'fit',frame:++done,total:picked.size})
   }
   samples.forEach(({X,Y})=>fits.push(fit(X,Y)))
  })

  // Third: every frame, in one stream.
  const data={version:1,type:'normal',width:w,height:h,fps,frames,space:'camera',convention:'opengl',focal,grid:size,cuts,fit:fits.map(f=>+f.weight.toFixed(2)),...range&&{first}}
  film=(deps.encode||encoder)(part,w,h,fps,JSON.stringify(data))
  const full=decode([w,h])[Symbol.asyncIterator]()
  let prev=null,before=null,sharp,k=0,s=-1
  try{
   for await(const {i,rgb,small} of pictures()){
    const big=(await full.next()).value
    if(!big)break
    // A repeated frame gets the very picture of the frame it repeats, which is the last one made.
    if(same[i]===i){
     if(i===shots[s+1]?.[0]){s++;prev=null;before?.delete();before=null}
     const f=fits[s],{n}=await timed('net',()=>infer(rgb))
     const joined=await timed('join',()=>f.weight?blend(n,fromDepth(smooth(depthAt(k,small,rgb)),size,focal*Math.max(W,H),f),f.weight,lowpass):n)
     let done=joined,moved=null
     const now=gray(rgb)
     if(before){
      moved=await timed('flow',()=>warp(flow(now,before),flow(before,now),now.data,before.data,size))
      done=await timed('steady',()=>steady(joined,prev,moved))
     }
     before?.delete();before=now;prev=done;k++
     deps.probe?.({frame:i,net:n,out:done,map:moved,fit:f})
     const v=await timed('upsample',()=>picture(done,rgb,size,big,[w,h]))
     sharp=Buffer.from(v.buffer,v.byteOffset,v.byteLength)
    }
    await timed('write',()=>film.write(sharp))
    say({step:'normals',frame:i+1,total:frames})
   }
   if(k!==count)throw fail(L('O vídeo mudou durante a leitura.','The video changed while it was being read.'))
   await timed('write',()=>film.end())
  }finally{before?.delete();await full.return?.();await film.kill()}
  check();taken()
  fs.renameSync(part,out)
  return data
 }finally{
  if(file!==undefined)fs.closeSync(file)
  await net?.close?.()
  signals.forEach(s=>process.off(s,quit));remove()
 }
}
const encoder=(file,w,h,fps,comment)=>D.encoder(file,w,h,fps,comment,{pix:'yuv444p10le',tags:TAGS,name:L('das normais','the normals')})

function files(){
 const find=(name,pt,en)=>{const f=D.modelFile(name);if(!f)throw fail(L(pt,en),D.NO_MODEL);return f}
 return {
  normal:find('normal.onnx','Falta o modelo de normais (normal.onnx). Baixe o complemento de relight.','The normals model (normal.onnx) is missing. Download the relight add-on.'),
  depth:find('depth.onnx','Falta o modelo de profundidade (depth.onnx). Baixe o complemento de profundidade.','The depth model (depth.onnx) is missing. Download the depth add-on.')
 }
}
function focalFrom(text){
 if(!text)return FOCAL
 const f=Number(text)
 if(!(f>=.2&&f<=20))throw fail(L('Distância focal inválida: ','Invalid focal length: ')+text)
 return f
}
// The app's tools, for main() and for measurements that call run().
async function setup(video){
 const model=files(),input=path.resolve(video),decoder=require('./decoder.cjs'),{probe}=require('./after.cjs'),info=probe(input)
 const card=require('./ai.cjs').card(),cv=await new Promise(ok=>require('./cv.js').then(c=>{delete c.then;ok(c)}))
 return {
  info,cv,card,free:card?D.freeMemory():null,range:stretch(),
  decode:size=>decoder(input,'rgb24',size),
  openDepth:plan=>D.network(model.depth,plan.gpu),
  openNormal:gpu=>network(model.normal,gpu)
 }
}
async function main(){
 const [,,video,out,asked]=process.argv
 if(!out)throw fail(L('Uso: normals.cjs <video> <saida.mov> [focal]','Usage: normals.cjs <video> <output.mov> [focal]'))
 const focal=focalFrom(asked||process.env.MOV3D_FOCAL),deps=await setup(video)
 let last=0
 await run(path.resolve(video),out,{
  ...deps,focal,
  // One line per step, at most ten a second.
  say:m=>{const now=Date.now();if(m.step&&deps.range)m.first=deps.range[0];if(m.step&&m.frame<m.total&&now-last<100)return;last=now;process.stdout.write(JSON.stringify(m)+'\n')}
 })
}
if(require.main===module)main().catch(e=>{console.error(e.message||String(e));process.exitCode=typeof e.code==='number'?e.code:1})
 .then(()=>process.stdout.write(JSON.stringify({finished:process.exitCode||0})+'\n'))
module.exports={run,setup,gridSize,netSize,rows,unit,fit,fromDepth,blend,warp,steady,picture,colour,filters,angle,encoder,network,focalFrom}
