// Depth map without the model, the videos or FFmpeg: a stand-in network reads the depth from the red channel.
const test=require('node:test'),assert=require('node:assert/strict')
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),{spawnSync}=require('node:child_process')
const D=require('./depth.cjs')

// The smallest MOV the reader takes: the atoms of size, frame count and comment, and the frames as raw bytes.
function mov(w,h,frames,comment,body=Buffer.alloc(0)){
 const atom=(type,...parts)=>{const b=Buffer.concat(parts),head=Buffer.alloc(8);head.writeUInt32BE(8+b.length);head.write(type,4,'latin1');return Buffer.concat([head,b])}
 const entry=Buffer.alloc(40),sizes=Buffer.alloc(12),text=Buffer.from(comment),said=Buffer.alloc(4)
 entry.writeUInt16BE(w,24);entry.writeUInt16BE(h,26);sizes.writeUInt32BE(frames,8);said.writeUInt16BE(text.length)
 return Buffer.concat([atom('ftyp',Buffer.from('qt  ')),atom('mdat',body),atom('moov',atom('trak',atom('mdia',atom('minf',atom('stbl',atom('stsd',Buffer.alloc(8),atom('ap4h',entry)),atom('stsz',sizes))))),atom('udta',atom('\u00a9cmt',said,text)))])
}
// Stands in for FFmpeg: keeps the 16 bit frames as they are.
const films={made:[],killed:0}
function encode(file,w,h,fps,comment){
 const frames=[]
 let done=false
 films.made.push(frames)
 return {async write(f){assert.equal(f.length,2*w*h);frames.push(Buffer.from(f))},
  async end(){done=true;fs.writeFileSync(file,mov(w,h,frames.length,comment,Buffer.concat(frames)))},
  async kill(){if(!done)films.killed++},stop(){}}
}
const frame=(k,i)=>{const b=films.made[k][i];return new Uint16Array(b.buffer.slice(b.byteOffset,b.byteOffset+b.length))}
// Frame i is flat with the given red level.
async function* film(levels,[W,H],green=()=>0){
 for(let i=0;i<levels.length;i++){const f=Buffer.alloc(W*H*3);for(let p=0;p<W*H;p++){f[3*p]=levels[i];f[3*p+1]=green(i)}yield f}
}
// Every window answers in a scale and shift of its own, as the real network does; a ramp gives the fit two dimensions.
function network(scale=()=>[1,0]){
 let window=0
 const inputs=[]
 return {inputs,infer:async(data,W,H)=>{
  const n=W*H,[s,t]=scale(window++),out=new Float32Array(32*n)
  inputs.push(Array.from({length:32},(_,i)=>Math.round((data[i*3*n]*.229+.485)*255)))
  for(let i=0;i<32;i++){const d=inputs.at(-1)[i];for(let p=0;p<n;p++)out[i*n+p]=s*(d+p%14)+t}
  return out
 }}
}
const size=[28,14],ramp=n=>Array.from({length:n},(_,i)=>20+i)

test('windows with their own scales are aligned into the first one, one map per frame',async()=>{
 const net=network(k=>[1+k*.5,k*7]),got=[]
 await D.depths(film(ramp(70),size),size,net.infer,async m=>got.push(m[0]))
 assert.equal(got.length,70)
 got.forEach((v,i)=>assert.ok(Math.abs(v-(20+i))<.01,i+': '+v))
 // The second window starts with frames 0 and 12, then repeats the last 8 of the first.
 assert.deepEqual(net.inputs[1].slice(0,11),[20,32,44,45,46,47,48,49,50,51,52])
})

test('a scene cut restarts the windows',async()=>{
 const net=network(),got=[],cuts=[]
 const two=async function*(){yield* film(ramp(30),size);yield* film(ramp(30).map(v=>v+180),size,()=>220)}
 await D.depths(two(),size,net.infer,async(m,cut)=>{if(cut)cuts.push(got.length);got.push(m[0])})
 assert.equal(got.length,60)
 assert.deepEqual(cuts,[30])
 assert.ok(net.inputs.every(w=>w.every(v=>v<100)||w.every(v=>v>=100)))
})

test('limits ignore outliers; the model size keeps the shape, portrait or landscape',()=>{
 const sample=Float32Array.from({length:10000},(_,i)=>i<10?-1000:i>9990?1000:i%100)
 assert.deepEqual(D.limits(sample),{min:0,max:99})
 assert.deepEqual(D.modelSize(1280,720,280),[504,280])
 assert.deepEqual(D.modelSize(720,1280,392),[392,700])
 assert.ok(D.modelSize(2560,1080,280)[1]<280)
 assert.ok(D.plans(1280,720,'alta',true,4000).map(p=>p.quality+p.gpu).join()==='rapidatrue,rapidafalse')
 assert.ok(D.plans(1280,720,'alta',false,null).every(p=>!p.gpu))
})

const info=n=>({w:36,h:64,fps:30000/1001,times:Array(n).fill(0)})
const decoder=levels=>s=>film(levels,s)

test('a chosen stretch: only its frames are read, and the file says where it starts',async()=>{
 const dir=place(),out=path.join(dir,'take.mov'),net=network(),said=[]
 let asked=0
 const decode=s=>(async function*(){for await(const f of film(ramp(60),s)){asked++;yield f}})()
 try{
  films.made=[]
  const d=await D.run('take.mp4',out,'rapida',{info:info(60),decode,encode,open:async()=>net,card:false,range:[10,29],say:m=>said.push(m)})
  assert.deepEqual([d.first,d.frames,films.made[0].length],[10,20,20])
  assert.equal(asked,3*30)
  assert.ok(net.inputs.every(w=>w.every(v=>v>=30&&v<=49)))
  assert.ok(said.filter(m=>m.step).every(m=>m.total===20&&m.frame<=20))
  assert.deepEqual([D.layer(out).from,D.layer(out).frames],[10,20])
  await assert.rejects(D.run('take.mp4',path.join(dir,'b.mov'),'rapida',{info:info(20),decode,encode,open:async()=>net,card:false,range:[10,20]}),/Trecho inválido/)
 }finally{fs.rmSync(dir,{recursive:true})}
})

test('a repeated frame gets the very map of the frame it repeats and the network does not see it',async()=>{
 const dir=place(),out=path.join(dir,'take.mov'),net=network(),levels=ramp(20).flatMap(v=>[v*2,v*2])
 try{
  films.made=[]
  const d=await D.run('take.mp4',out,'rapida',{info:info(40),decode:decoder(levels),encode,open:async()=>net,card:false})
  assert.equal(d.frames,40);assert.equal(d.first,undefined)
  for(let i=0;i<40;i+=2)assert.ok(films.made[0][i].equals(films.made[0][i+1]))
  assert.ok(!films.made[0][1].equals(films.made[0][2]))
  // Twenty distinct pictures in one window of 32: each shown once, the last one filling the rest.
  assert.deepEqual([...new Set(net.inputs[0])],ramp(20).map(v=>v*2))
 }finally{fs.rmSync(dir,{recursive:true})}
})
const place=()=>fs.mkdtempSync(path.join(os.tmpdir(),'depth ção '))

test('a portrait video becomes one video, white near; nothing else is left and nothing is overwritten',async()=>{
 const dir=place(),out=path.join(dir,'take.mov'),net=network(),deps={info:info(34),decode:decoder(ramp(34)),encode,open:async()=>net,card:false}
 try{
  films.made=[]
  const d=await D.run('a/take.mp4',out,'rapida',deps)
  assert.deepEqual(fs.readdirSync(dir),['take.mov'])
  assert.deepEqual([d.frames,d.width,d.height,d.near],[34,36,64,'white'])
  assert.ok(frame(0,33)[0]>frame(0,0)[0]+20000)
  assert.deepEqual(D.layer(out),{file:path.resolve(out).replace(/\\/g,'/'),frames:34,fps:30000/1001,width:36,height:64,duration:34/(30000/1001)})
  const before=fs.readFileSync(out)
  await assert.rejects(D.run('a/take.mp4',out,'rapida',deps),/já existe/)
  assert.ok(fs.readFileSync(out).equals(before))
  fs.writeFileSync(out,before.subarray(0,before.length-10))
  assert.throws(()=>D.layer(out))
 }finally{fs.rmSync(dir,{recursive:true})}
})

test('cancelling stops the encoder, removes the temporary folder and never makes the video',async()=>{
 for(const at of ['depth','write']){
  const dir=place(),out=path.join(dir,'take.mov')
  let stop=false
  try{
   films.killed=0
   await assert.rejects(D.run('take.mp4',out,'rapida',{info:info(34),decode:decoder(ramp(34)),encode,open:async()=>network(),card:false,say:m=>{if(m.step===at)stop=true},stop:()=>stop}),/Cancelado/)
   assert.deepEqual(fs.readdirSync(dir),[])
   assert.equal(films.killed,at==='write'?1:0)
  }finally{fs.rmSync(dir,{recursive:true})}
 }
})

test('a graphics card that answers nonsense is dropped for the processor, with a warning',async()=>{
 const dir=place(),out=path.join(dir,'take.mov'),said=[]
 const open=async plan=>plan.gpu?{infer:async(data,W,H)=>new Float32Array(32*W*H)}:network()
 try{
  const d=await D.run('take.mp4',out,'rapida',{info:info(10),decode:decoder(ramp(10)),encode,open,card:true,free:null,say:m=>said.push(m)})
  assert.equal(d.frames,10)
  assert.ok(said.some(m=>/processador/.test(m.warning||'')&&/errados/.test(m.detail)))
 }finally{fs.rmSync(dir,{recursive:true})}
})

// Only where the FFmpeg of the app is: the real encoder, odd sizes, and the values that come back.
const ffmpeg=path.join(__dirname,'ffmpeg.exe')
const prores=fs.existsSync(ffmpeg)&&/prores_ks/.test(spawnSync(ffmpeg,['-hide_banner','-encoders'],{encoding:'utf8'}).stdout)
test('the FFmpeg of the app writes what the reader reads back',{skip:!prores&&'no FFmpeg with ProRes here'},async()=>{
 const dir=place(),out=path.join(dir,'take.mov'),[w,h]=[37,19]
 try{
  const comment=JSON.stringify({version:1,fps:30000/1001,first:4}),film=D.encoder(out,w,h,30000/1001,comment),values=Uint16Array.from({length:w*h},(_,i)=>i%w*65535/(w-1))
  for(let i=0;i<3;i++)await film.write(Buffer.from(values.buffer))
  await film.end();await film.kill()
  const got=D.layer(out)
  assert.deepEqual([got.width,got.height,got.frames,got.from],[w,h,3,4])
  const back=spawnSync(ffmpeg,['-v','error','-i',out,'-pix_fmt','rgb24','-f','rawvideo','pipe:1'],{maxBuffer:1<<24}).stdout
  assert.equal(back.length,3*3*w*h)
  for(let i=0;i<w;i++)assert.ok(Math.abs(back[3*i]-i*255/(w-1))<=2,i+': '+back[3*i])
  const failed=D.encoder(path.join(dir,'no','x.mov'),w,h,25,comment)
  await assert.rejects(async()=>{for(let i=0;i<100;i++)await failed.write(Buffer.from(values.buffer));await failed.end()},/gravar/)
  await failed.kill()
 }finally{fs.rmSync(dir,{recursive:true})}
})

test('without the model the program ends with code 8',()=>{
 const dir=place()
 try{
  const p=spawnSync(process.execPath,[path.join(__dirname,'depth.cjs'),'take.mp4',path.join(dir,'out.mov')],{encoding:'utf8',env:{...process.env,MOV3D_AI:dir,LOCALAPPDATA:dir},timeout:30000})
  assert.equal(p.status,8)
  assert.match(p.stderr,/depth\.onnx/)
  assert.match(p.stdout,/"finished":8/)
 }finally{fs.rmSync(dir,{recursive:true})}
})
