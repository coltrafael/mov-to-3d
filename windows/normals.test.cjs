// Normal maps without the models, the videos or any binary: shapes whose normals are known.
const test=require('node:test'),assert=require('node:assert/strict')
const {spawnSync}=require('node:child_process'),fs=require('node:fs'),path=require('node:path'),os=require('node:os')
const N=require('./normals.cjs'),D=require('./depth.cjs')
const W=112,H=56,P=W*H,f=100,same={a:1,b:0,floor:1e-4}
const at=(n,x,y)=>[n[y*W+x],n[y*W+x+P],n[y*W+x+2*P]]
const near=(a,b,e,note='')=>a.forEach((v,i)=>assert.ok(Math.abs(v-b[i])<e,note+' '+a.map(q=>q.toFixed(3))+' / '+b.map(q=>q.toFixed(3))))
const ray=(x,y)=>[(x-W/2)/f,(y-H/2)/f,1]
// 1/Z of the plane with normal n through the point at distance 4 on the axis.
const plane=n=>Float32Array.from({length:P},(_,i)=>{const r=ray(i%W,i/W|0);return (r[0]*n[0]+r[1]*n[1]+r[2]*n[2])/(n[2]*4)})
const unitOf=v=>v.map(q=>q/Math.hypot(...v))

test('a tilted plane gives its own normal, x right, y down, z towards the camera negative',()=>{
 for(const want of [[0,0,-1],unitOf([.5,0,-1]),unitOf([0,-.5,-1]),unitOf([-.3,.4,-1])]){
  const n=N.fromDepth(plane(want),[W,H],f,same)
  for(const [x,y] of [[20,10],[56,28],[90,45]])near(at(n,x,y),want,.02,want.join())
 }
})

test('a sphere gives normals pointing away from its centre',()=>{
 const centre=[0,0,5],radius=1,d=new Float32Array(P).fill(.1),hit=[]
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){
  const r=ray(x,y),rr=r[0]**2+r[1]**2+1,b=r[2]*centre[2],q=b*b-rr*(centre[2]**2-radius**2)
  if(q<0)continue
  const t=(b-Math.sqrt(q))/rr
  d[y*W+x]=1/t;hit[y*W+x]=unitOf([r[0]*t,r[1]*t,t-centre[2]])
 }
 const n=N.fromDepth(d,[W,H],f,same)
 for(const [x,y] of [[56,28],[68,28],[44,28],[56,40],[56,16]])near(at(n,x,y),hit[y*W+x],.06,x+','+y)
})

test('the output is OpenGL: red to the right, green up, blue to the camera',()=>{
 for(const [inside,rgb] of [[[1,0,0],[1,.5,.5]],[[0,-1,0],[.5,1,.5]],[[0,0,-1],[.5,.5,1]],[[0,1,0],[.5,0,.5]]]){
  const n=new Float32Array(3*P)
  for(let c=0;c<3;c++)n.fill(inside[c],c*P,(c+1)*P)
  const grid=Buffer.alloc(3*P,90),out=N.picture(n,grid,[W,H],Buffer.alloc(3*37*19,90),[37,19])
  assert.equal(out.length,3*37*19)
  for(const i of [0,351,37*19-1])near(N.colour(out,i),rgb,.003)
 }
})

test('upscaling renormalizes and does not mix across an outline of the picture',()=>{
 const size=[8,4],n=new Float32Array(96),guide=Buffer.alloc(96),rgb=Buffer.alloc(3*32*16)
 for(let i=0;i<32;i++){const left=i%8<4;n[i]=left?-.6:.6;n[64+i]=-.8;guide.fill(left?20:230,3*i,3*i+3)}
 for(let i=0;i<512;i++)rgb.fill(i%32<16?20:230,3*i,3*i+3)
 const out=N.picture(n,guide,size,rgb,[32,16])
 near(N.colour(out,5*32+15),[.2,.5,.9],.003);near(N.colour(out,5*32+16),[.8,.5,.9],.003)
 for(let i=0;i<512;i+=7){const v=N.colour(out,i).map(c=>2*c-1);assert.ok(Math.abs(Math.hypot(...v)-1)<.01)}
})

test('the fit finds scale and shift past outliers, and drops a depth that goes backwards or says nothing',()=>{
 const X=Array.from({length:400},(_,i)=>i/400),Y=X.map((x,i)=>i%10?.3*x+.2:2)
 const good=N.fit(X,Y)
 near([good.a,good.b],[.3,.2],.01);assert.ok(good.weight>.95)
 assert.equal(N.fit(X,X.map(x=>1-x)).weight,0)
 assert.equal(N.fit(X,X.map((_,i)=>.5+.1*((i*7919)%13))).weight,0)
 assert.equal(N.fit(X.map(()=>.5),Y).weight,0)
 assert.equal(N.fit([],[]).weight,0)
})

test('the blend takes large shapes from the depth and detail from the network, by its weight',()=>{
 // A smoothing that keeps only the mean.
 const flat=p=>{const m=p.reduce((a,b)=>a+b)/p.length;return Float32Array.from(p,()=>m)}
 const net=new Float32Array(6),depth=new Float32Array(6)
 net.set([.1,-.1,0,0,-1,-1]);depth.set([.6,.6,0,0,-.8,-.8])
 const o=N.blend(net,depth,1,flat)
 assert.ok(o[0]>o[1]&&o[1]>.3)
 near(Array.from(N.blend(net,depth,0,flat)),Array.from(N.unit(Float32Array.from(net))),1e-6)
 near(Array.from(N.unit(new Float32Array([0,3,0,0,0,4]))),[0,.6,0,0,-1,.8],1e-6)
})

test('a shot change stops the blend in time: no flow is carried over, and depth.cjs marks the cut',async()=>{
 const n=N.unit(Float32Array.from({length:3*P},(_,i)=>i<P?.1:i<2*P?0:-1)),prev=N.unit(Float32Array.from({length:3*P},(_,i)=>i<P?.2:i<2*P?0:-1))
 const still=new Float32Array(2*(W/2)*(H/2)),gray=new Uint8Array(P/4).fill(50),other=new Uint8Array(P/4).fill(200)
 const map=N.warp(still,still,gray,gray,[W,H])
 assert.ok(map.every((j,i)=>j===i))
 assert.ok(N.steady(n,prev,map)[0]>n[0]+.05)
 // Another picture: nothing matches, the frame stays as it is.
 near(Array.from(N.steady(n,prev,N.warp(still,still,gray,other,[W,H])).subarray(0,9)),Array.from(n.subarray(0,9)),1e-6)
 // A motion that does not come back is refused.
 assert.equal(N.warp(still.map(()=>3),still,gray,gray,[W,H])[1000],-1)
})

test('a tall picture is squeezed for the network and stretched back; wide ones go as they are',()=>{
 assert.deepEqual(N.netSize([1092,616]),[1092,616]);assert.deepEqual(N.netSize([700,924]),[700,924])
 assert.deepEqual(N.netSize([616,1092]),[616,812])
 const ramp=Float32Array.from({length:2*80},(_,i)=>i>>1),small=N.rows(ramp,2,80,40),back=N.rows(small,2,40,80)
 assert.equal(small.length,80)
 for(let y=2;y<78;y++)assert.ok(Math.abs(back[2*y]-y)<1e-4,y+': '+back[2*y])
 assert.ok(N.rows(new Float32Array(30).fill(7),3,10,7).every(v=>Math.abs(v-7)<1e-5))
})

test('grid and focal length',()=>{
 assert.deepEqual(N.gridSize(1280,720),[1092,616]);assert.deepEqual(N.gridSize(720,1280),[616,1092])
 assert.ok(N.gridSize(1,900).every(v=>v%28===0&&v>=28))
 assert.equal(N.focalFrom(),.9);assert.equal(N.focalFrom('1.4'),1.4);assert.throws(()=>N.focalFrom('x'),/focal/)
})

test('without the models the program ends with code 8',()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'normals ção '))
 try{
  const p=spawnSync(process.execPath,[path.join(__dirname,'normals.cjs'),'take.mp4',path.join(dir,'out.mov')],{encoding:'utf8',env:{...process.env,MOV3D_AI:dir,LOCALAPPDATA:dir},timeout:30000})
  assert.equal(p.status,D.NO_MODEL)
  assert.match(p.stderr,/normal\.onnx/)
  assert.match(p.stdout,/"finished":8/)
 }finally{fs.rmSync(dir,{recursive:true})}
})

// Only where the FFmpeg of the app is: the colours come back from the file as they went in.
const ffmpeg=path.join(__dirname,'ffmpeg.exe')
const prores=fs.existsSync(ffmpeg)&&/prores_ks/.test(spawnSync(ffmpeg,['-hide_banner','-encoders'],{encoding:'utf8'}).stdout)
test('the file gives back the colours written',{skip:!prores&&'no FFmpeg with ProRes here'},async()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'normals ')),out=path.join(dir,'n.mov'),n=64*64
 try{
  const yuv=new Uint16Array(3*n),want=[300,800,400]
  want.forEach((v,c)=>yuv.fill(v,c*n,(c+1)*n))
  const film=N.encoder(out,64,64,25,JSON.stringify({version:1,fps:25,type:'normal'}))
  await film.write(Buffer.from(yuv.buffer));await film.end();await film.kill()
  const back=spawnSync(ffmpeg,['-v','error','-i',out,'-pix_fmt','yuv444p10le','-f','rawvideo','pipe:1']).stdout
  want.forEach((v,c)=>assert.ok(Math.abs(back.readUInt16LE(2*c*n)-v)<=2,c+': '+back.readUInt16LE(2*c*n)))
  assert.equal(D.layer(out).frames,1)
 }finally{fs.rmSync(dir,{recursive:true})}
})
