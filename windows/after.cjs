// Export the camera mode JSON as an editable After Effects script. Footage is linked, never embedded.
// Usage: node after.cjs result.json video.mp4 new.jsx
const fs=require('node:fs'),path=require('node:path')
const {spawnSync}=require('node:child_process')
const windows=process.platform==='win32'
const bin=windows?path.join(__dirname,'ffmpeg.exe'):'ffmpeg'
const W=480,H=270,NULLS=30

// The size and rate come from the output stream, so they already include rotation metadata.
function parse(log,stats){
 const line=log.slice(log.indexOf('Output #0')).split(/\r?\n/).find(s=>/Stream #0:0.*Video:/.test(s))||''
 const size=line.match(/, (\d+)x(\d+)/),sar=line.match(/SAR (\d+):(\d+)/),rate=line.match(/, ([\d.]+)(k?) fps/)
 const stamps=stats.trim().split(/\r?\n/).map(s=>{const m=s.match(/^(-?\d+) (\d+)\/(\d+)$/);return m?m[1]*m[2]/m[3]:NaN})
 if(!size||!rate||!stamps.every(Number.isFinite))throw Error('Não foi possível ler a resolução e o fps do vídeo.')
 let fps=rate[1]*(rate[2]?1000:1)
 // FFmpeg prints two decimals: 29.97 stands for 30000/1001.
 const ntsc=Math.round(fps)*1000/1001
 if(Math.abs(fps-ntsc)<.006)fps=ntsc
 let times=stamps.map(t=>t-stamps[0])
 if(times.some((t,i)=>i&&t<=times[i-1]))throw Error('O vídeo tem tempos fora de ordem.')
 // Constant rate with rounded container timestamps: use the exact frame grid.
 if(times.every((t,i)=>Math.abs(t*fps-i)<.25))times=times.map((_,i)=>i/fps)
 return {w:Math.round(size[1]*(sar?sar[1]/sar[2]:1)),h:+size[2],fps,times}
}
function probe(video){
 const p=spawnSync(bin,['-hide_banner','-nostdin','-y','-protocol_whitelist','file','-i',video,'-fps_mode','passthrough','-stats_enc_pre_fmt','{ptsi} {tbi}','-stats_enc_pre','pipe:1','-f','rawvideo',windows?'NUL':'/dev/null'],{windowsHide:true,encoding:'utf8',maxBuffer:2**28})
 if(p.error||p.status!==0)throw Error('Não foi possível ler o vídeo.')
 return parse(p.stderr,p.stdout)
}
const local=({C,R},X)=>[0,1,2].map(r=>[0,1,2].reduce((s,k)=>s+R[3*r+k]*(X[k]-C[k]),0))
// After Effects orientation, Rx*Ry*Rz, of the camera-to-world matrix (transpose of R).
function orientation(R){
 const M=(r,c)=>R[3*c+r],deg=180/Math.PI,s=Math.max(-1,Math.min(1,M(0,2)))
 return (Math.abs(s)>.9999999?[Math.atan2(M(2,1),M(1,1)),Math.asin(s),0]
  :[Math.atan2(-M(1,2),M(2,2)),Math.asin(s),Math.atan2(-M(0,1),M(0,0))]).map(a=>a*deg)
}
// Farthest point sampling in the image, starting near the center.
function select(points,limit){
 const far=points.map(p=>-Math.hypot(p.x,p.y)),chosen=[]
 let gap=far.map(d=>1e9+d)
 while(chosen.length<Math.min(limit,points.length)){
  let j=0
  gap.forEach((g,i)=>{if(g>gap[j])j=i})
  if(gap[j]<=0)break
  chosen.push(points[j])
  gap=gap.map((g,i)=>Math.min(g,Math.hypot(points[i].x-points[j].x,points[i].y-points[j].y)))
 }
 return chosen
}
function scene(d,info,video){
 const vector=(a,n)=>Array.isArray(a)&&a.length===n&&a.every(Number.isFinite)
 if(!d||!Array.isArray(d.cloud)||!Array.isArray(d.frames)||!(d.f>0))throw Error('Este JSON não é do modo câmera 3D.')
 if(!d.cloud.every(p=>vector(p,3))||!d.frames.every(p=>p===null||p&&vector(p.C,3)&&vector(p.R,9)))throw Error('O JSON da câmera está danificado.')
 const {w,h,fps,times}=info
 if(d.frames.length!==times.length)throw Error('O vídeo tem '+times.length+' quadros e o JSON tem '+d.frames.length+'. Escolha o vídeo que foi analisado.')
 if(Math.abs(w*9/(h*16)-1)>.002)throw Error('O vídeo precisa ser 16:9. Este é '+w+' × '+h+'.')
 const duration=times.at(-1)+1/fps
 if(!(fps>=1&&fps<=99&&w<=30000&&duration<=10800))throw Error('O After não aceita este fps, tamanho ou duração.')
 const measured=d.frames.flatMap((p,i)=>p?[i]:[])
 if(!measured.length)throw Error('O JSON não tem nenhum quadro com câmera medida.')
 const first=d.frames[measured[0]]
 const points=d.cloud.filter(X=>measured.every(i=>local(d.frames[i],X)[2]>0)).map(X=>{const [x,y,z]=local(first,X);return {X,x:x/z,y:y/z,z}})
 if(!points.length)throw Error('A nuvem não tem pontos utilizáveis.')
 // The scale is relative. The median point sits at the zoom distance, where layers show at 100%.
 const zoom=d.f*w/W,scale=zoom/points.map(p=>p.z).sort((a,b)=>a-b)[points.length>>1]
 const world=X=>[w/2+scale*X[0],h/2+scale*X[1],scale*X[2]]
 const gaps=[]
 d.frames.forEach((p,i)=>{
  if(p)return
  const end=i+1<times.length?times[i+1]:duration
  if(i&&!d.frames[i-1])gaps.at(-1).end=end
  // key: one-based index of the last measured key before the gap, 0 when there is none.
  else gaps.push({start:times[i],end,key:measured.filter(j=>j<i).length})
 })
 return {w,h,fps,duration,video,zoom,gaps,times:measured.map(i=>times[i]),
  pos:measured.map(i=>world(d.frames[i].C)),rot:measured.map(i=>orientation(d.frames[i].R)),
  points:select(points,NULLS).map(p=>world(p.X))}
}
// ExtendScript is ES3. The payload is ASCII, so the file encoding does not matter.
const JSX=`(function(d){
    var file=new File(d.video);
    if(!file.exists) file=File.openDialog("MOV.3D - Escolha o v\\u00eddeo original");
    if(!file) return;
    app.beginUndoGroup("MOV.3D");
    try {
        var proj=app.project || app.newProject();
        var footage=proj.importFile(new ImportOptions(file));
        var comp=proj.items.addComp("MOV.3D",d.w,d.h,1,d.duration,d.fps);
        comp.layers.add(footage).locked=true;
        for(var i=d.points.length-1;i>=0;i--){
            var layer=comp.layers.addNull(d.duration);
            layer.threeDLayer=true;
            layer.name="Ponto "+(i<9?"0":"")+(i+1);
            layer.property("ADBE Transform Group").property("ADBE Position").setValue(d.points[i]);
        }
        var cam=comp.layers.addCamera("MOV.3D Camera",[d.w/2,d.h/2]);
        cam.autoOrient=AutoOrientType.NO_AUTO_ORIENT;
        var tr=cam.property("ADBE Transform Group");
        var props=[tr.property("ADBE Position"),tr.property("ADBE Orientation")];
        props[0].setValuesAtTimes(d.times,d.pos);
        props[1].setValuesAtTimes(d.times,d.rot);
        cam.property("ADBE Camera Options Group").property("ADBE Camera Zoom").setValue(d.zoom);
        for(var g=0;g<d.gaps.length;g++){
            var gap=d.gaps[g], mark=new MarkerValue("sem medida");
            mark.duration=gap.end-gap.start;
            cam.property("ADBE Marker").setValueAtTime(gap.start,mark);
            for(var k=0;k<props.length && gap.key;k++)
                props[k].setInterpolationTypeAtKey(gap.key,KeyframeInterpolationType.LINEAR,KeyframeInterpolationType.HOLD);
        }
        comp.openInViewer();
    } finally { app.endUndoGroup(); }
})(PAYLOAD);
`
function script(data){
 const payload=JSON.stringify(data).replace(/[^\x20-\x7e]/g,c=>'\\u'+c.charCodeAt(0).toString(16).padStart(4,'0'))
 return JSX.replace('PAYLOAD',()=>payload)
}
// ExtendScript decodes % sequences in paths.
const link=file=>(windows?file.replace(/\\/g,'/'):file).replace(/%/g,'%25')
function run(json,video,out){
 if(!json||!video||!/\.jsx$/i.test(out||''))throw Error('Uso: node after.cjs resultado.json video.mp4 novo.jsx')
 ;[json,video,out]=[json,video,out].map(p=>path.resolve(p))
 if(fs.existsSync(out))throw Error('O arquivo já existe. Escolha outro nome.')
 let d
 try{d=JSON.parse(fs.readFileSync(json,'utf8'))}catch{throw Error('Não foi possível ler o JSON.')}
 const data=scene(d,probe(video),link(video))
 fs.writeFileSync(out,script(data),{flag:'wx'})
 return data
}
module.exports={parse,scene,script,run}
if(require.main===module)try{
 const s=run(...process.argv.slice(2))
 console.log('Saved',s.times.length,s.points.length)
}catch(e){console.error(e.message);process.exitCode=1}
