// Export the camera mode JSON as an editable After Effects script. Footage is linked, never embedded.
// Usage: node after.cjs result.json video.mp4 new.jsx
const fs=require('node:fs'),path=require('node:path')
const {inspect}=require('./decoder.cjs')
const windows=process.platform==='win32'
const NULLS=30

function timing({w,h,line,stdout}){
 const rate=line.match(/, ([\d.]+)(k?) fps/)
 const stamps=stdout.trim().split(/\r?\n/).map(s=>{const m=s.match(/^(-?\d+) (\d+)\/(\d+)$/);return m?m[1]*m[2]/m[3]:NaN})
 if(!rate||!stamps.every(Number.isFinite))throw Error('Não foi possível ler o fps do vídeo.')
 let fps=rate[1]*(rate[2]?1000:1)
 // FFmpeg prints two decimals: 29.97 stands for 30000/1001.
 const ntsc=Math.round(fps)*1000/1001
 if(Math.abs(fps-ntsc)<.006)fps=ntsc
 let times=stamps.map(t=>t-stamps[0])
 if(times.some((t,i)=>i&&t<=times[i-1]))throw Error('O vídeo tem tempos fora de ordem.')
 // Constant rate with rounded container timestamps: use the exact frame grid.
 if(times.every((t,i)=>Math.abs(t*fps-i)<.25))times=times.map((_,i)=>i/fps)
 return {w,h,fps,times}
}
const probe=video=>timing(inspect(video,['-stats_enc_pre_fmt','{ptsi} {tbi}','-stats_enc_pre','pipe:1']))
const local=({C,R},X)=>[0,1,2].map(r=>[0,1,2].reduce((s,k)=>s+R[3*r+k]*(X[k]-C[k]),0))
// After Effects orientation, Rx*Ry*Rz, of the camera-to-world matrix (transpose of R).
function orientation(R){
 const M=(r,c)=>R[3*c+r],deg=180/Math.PI,s=Math.max(-1,Math.min(1,M(0,2)))
 return (Math.abs(s)>.9999999?[Math.atan2(M(2,1),M(1,1)),Math.asin(s),0]
  :[Math.atan2(-M(1,2),M(2,2)),Math.asin(s),Math.atan2(-M(0,1),M(0,0))]).map(a=>a*deg)
}
// Farthest point sampling in the image, starting near the center.
function select(points,limit,near=[]){
 const chosen=[]
 let gap=points.map(p=>near.length?Math.min(...near.map(q=>Math.hypot(p.x-q.x,p.y-q.y))):1e9-Math.hypot(p.x,p.y))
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
 // Files from Build 5 have no size: they were always squeezed into 480 x 270.
 const {width:W=480,height:H=270}=d
 if(!(W>0&&H>0)||Math.abs(w*H/(h*W)-1)>.004)throw Error('A análise foi feita em outro formato de imagem. Analise o vídeo de novo.')
 const duration=times.at(-1)+1/fps
 if(!(fps>=1&&fps<=99&&w<=30000&&duration<=10800))throw Error('O After não aceita este fps, tamanho ou duração.')
 const measured=d.frames.flatMap((p,i)=>p?[i]:[])
 if(!measured.length)throw Error('O JSON não tem nenhum quadro com câmera medida.')
 // seen: first and last frame of each point in long shots. Otherwise every point is always visible.
 const {seen}=d
 if(seen!==undefined&&!(Array.isArray(seen)&&seen.length===d.cloud.length&&seen.every(s=>vector(s,2))))throw Error('O JSON da câmera está danificado.')
 const spot=(p,i)=>{const [x,y,z]=local(d.frames[i],p.X);return {...p,x:x/z,y:y/z,z}}
 const points=d.cloud.flatMap((X,j)=>{
  const at=seen?measured.filter(i=>i>=seen[j][0]&&i<=seen[j][1]):measured
  return at.length&&at.every(i=>local(d.frames[i],X)[2]>0)?[{...spot({X},at[0]),at}]:[]
 })
 if(!points.length)throw Error('A nuvem não tem pontos utilizáveis.')
 // The scale is relative. The first measured camera takes the default After Effects position and the median
 // point it sees lands on the comp center, so new 3D layers appear inside the scene at 100%.
 // Deep scenes shrink further: the far end (95%) stays within 1.25 times the zoom distance.
 const start=d.frames[measured[0]],near=points.filter(p=>p.at[0]===measured[0])
 const depth=(near.length?near:points).map(p=>p.z).sort((a,b)=>a-b),zoom=d.f*w/W,scale=zoom*Math.min(1/depth[depth.length>>1],1.25/depth[Math.floor(.95*(depth.length-1))])
 // Long shots: walk through the video and keep some nulls in view at all times.
 let chosen=seen?[]:select(points,NULLS)
 if(seen)for(let k=0;k<=12;k++){
  const i=measured[Math.round(k*(measured.length-1)/12)],visible=points.filter(p=>p.at.includes(i)).map(p=>({...spot(p,i),p}))
  const old=visible.filter(v=>chosen.includes(v.p))
  chosen=chosen.concat(select(visible.filter(v=>!chosen.includes(v.p)),Math.max(0,10-old.length),old).map(v=>v.p))
 }
 const world=X=>{const [x,y,z]=local(start,X);return [w/2+scale*x,h/2+scale*y,scale*z-zoom]}
 const turned=R=>[0,1,2].flatMap(r=>[0,1,2].map(c=>[0,1,2].reduce((s,k)=>s+R[3*r+k]*start.R[3*c+k],0)))
 const gaps=[]
 d.frames.forEach((p,i)=>{
  if(p)return
  const end=i+1<times.length?times[i+1]:duration
  if(i&&!d.frames[i-1])gaps.at(-1).end=end
  // key: one-based index of the last measured key before the gap, 0 when there is none.
  else gaps.push({start:times[i],end,key:measured.filter(j=>j<i).length})
 })
 return {w,h,fps,duration,video,zoom,gaps,times:measured.map(i=>times[i]),
  pos:measured.map(i=>world(d.frames[i].C)),rot:measured.map(i=>orientation(turned(d.frames[i].R))),
  points:chosen.map(p=>world(p.X))}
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
module.exports={timing,scene,script,run}
if(require.main===module)try{
 const s=run(...process.argv.slice(2))
 console.log('Saved',s.times.length,s.points.length)
}catch(e){console.error(e.message);process.exitCode=1}
