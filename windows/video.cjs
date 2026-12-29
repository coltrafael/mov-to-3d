const fs=require('node:fs'),path=require('node:path')
const input=path.resolve(process.argv[2]||''),out=process.env.MOV3D_OUTPUT
if(fs.existsSync(out))throw Error('Output exists: '+out)
require('./cv.js').then(async cv=>{
 const decode=require('./decoder.cjs'),size=decode.gridOf(input)
 const stream=decode(input,'rgb24',size)
 try{
 if(process.argv[3]==='plate'){
  const plate=require('./plate.js')
  const frames=[]
  for await(const rgb of stream)frames.push(plate(cv,rgb,3,size))
  if(!frames.some(p=>p.estimated))throw Error("No plate")
  fs.writeFileSync(out,JSON.stringify({width:size[0],height:size[1],frames}),{flag:'wx'})
  return
 }
 const obs=[]
 const d=await require('./sequence.js')(cv,require('./solve.js'),Infinity,async()=>{
 const {value:rgb,done}=await stream.next();if(done)return
 obs.push(require('./object.js').redBody(rgb,3,size[0]))
 return decode.luma(rgb)
 },obs,size)
 if(!d.frames.some(Boolean))throw Error('No camera pose')
 fs.writeFileSync(out,JSON.stringify(d),{flag:'wx'})
 console.log('Measured',d.frames.filter(Boolean).length,d.frames.length)
 console.log('Saved',out,d.frames.filter(Boolean).length,d.cloud.length)
 }catch(e){console.error(String(e));process.exitCode={texture:4,still:5,lost:6}[e.reason]||1}finally{await stream.return()}
})
