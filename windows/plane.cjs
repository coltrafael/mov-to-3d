const fs=require('node:fs'),path=require('node:path')
const input=path.resolve(process.argv[2]||''),out=process.env.MOV3D_OUTPUT
const roi=process.argv.slice(3).map(Number)
if(fs.existsSync(out))throw Error('Output exists')
require('./cv.js').then(async cv=>{
 const decode=require('./decoder.cjs'),size=decode.gridOf(input)
 if(!(roi[0]+roi[2]<=size[0]&&roi[1]+roi[3]<=size[1])){console.error('Selection outside '+size);process.exitCode=3;return}
 const stream=decode(input,'rgb24',size)
 try{
 const result=await require('./planar.js')(cv,Infinity,async()=>{const {value:rgb,done}=await stream.next();if(!done)return decode.luma(rgb)},roi,size)
 if(!result.frames.some(p=>p.corners))throw Error("No plane")
 fs.writeFileSync(out,JSON.stringify(result),{flag:'wx'})
 console.log('Frames',result.frames.length,result.frames.filter(p=>p.corners).length)
 }catch(e){console.error(String(e),e.stack);process.exitCode=1}finally{await stream.return()}
})
