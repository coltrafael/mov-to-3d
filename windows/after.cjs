// Export the camera mode JSON as an editable After Effects script. Footage is linked, never embedded.
// Usage: node after.cjs result.json video.mp4 new.jsx [objects.json|- [depth.mov|- [surfaces.json]]]
// With "-" as result.json the camera stands still and only the objects are exported.
const fs=require('node:fs'),path=require('node:path')
const {inspect}=require('./decoder.cjs'),wire=require('./wire.cjs'),L=require('./lang.cjs')
const windows=process.platform==='win32'
const NULLS=30

function timing({w,h,line,stdout}){
 const rate=line.match(/, ([\d.]+)(k?) fps/)
 const stamps=stdout.trim().split(/\r?\n/).map(s=>{const m=s.match(/^(-?\d+) (\d+)\/(\d+)$/);return m?m[1]*m[2]/m[3]:NaN})
 if(!rate||!stamps.every(Number.isFinite))throw Error(L('Não foi possível ler o fps do vídeo.','Could not read the video fps.'))
 let fps=rate[1]*(rate[2]?1000:1)
 // FFmpeg prints two decimals: 29.97 stands for 30000/1001.
 const ntsc=Math.round(fps)*1000/1001
 if(Math.abs(fps-ntsc)<.006)fps=ntsc
 let times=stamps.map(t=>t-stamps[0])
 if(times.some((t,i)=>i&&t<=times[i-1]))throw Error(L('O vídeo tem tempos fora de ordem.','The video has out of order timestamps.'))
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
const vector=(a,n)=>Array.isArray(a)&&a.length===n&&a.every(Number.isFinite)
const transpose=A=>[0,1,2].flatMap(r=>[0,1,2].map(c=>A[3*c+r]))
const product=(A,B)=>[0,1,2].flatMap(r=>[0,1,2].map(c=>[0,1,2].reduce((s,k)=>s+A[3*r+k]*B[3*k+c],0)))
// The JSON of follow.cjs has to belong to the same video and the same camera scene.
function checked(o,d,info){
 const frame=f=>f===null||f&&vector(f.t,3)&&(f.R===null||f.R===undefined||vector(f.R,9))&&vector(f.box,4)
 if(!o||!(o.f>0)||!Array.isArray(o.objects)||!o.objects.every(j=>j&&typeof j.name==='string'&&Array.isArray(j.frames)&&j.frames.every(frame)))throw Error(L('O JSON dos objetos está danificado.','The objects JSON is damaged.'))
 if(o.objects.some(j=>j.frames.length!==info.times.length))throw Error(L('Os objetos são de outro vídeo.','The objects belong to another video.'))
 if(o.camera!==(d?'tracked':'still')||d&&(Math.abs(o.f-d.f)>1e-6||o.width!==(d.width||480)||o.height!==(d.height||270)))throw Error(L('Os objetos são de outro rastreio da câmera. Rastreie os objetos de novo.','The objects belong to another camera track. Track the objects again.'))
 return o.objects
}
// What every exporter needs: checked inputs, the same chosen points, the scale and the camera that sets the frame.
// d is null for a camera that stands still: it is then the frame of reference of the objects.
function prepare(d,info,o,limit){
 const objects=o===undefined?[]:checked(o,d,info),still=!d
 if(still){
  if(!o.empty&&!objects.some(j=>j.frames.some(Boolean)))throw Error(L('Nenhum objeto foi medido.','No object was measured.'))
  d={f:o.f,width:o.width,height:o.height,cloud:[],frames:info.times.map(()=>({C:[0,0,0],R:[1,0,0,0,1,0,0,0,1]}))}
 }
 if(!d||!Array.isArray(d.cloud)||!Array.isArray(d.frames)||!(d.f>0))throw Error(L('Este JSON não é do modo câmera 3D.','This JSON is not from the 3D camera mode.'))
 if(!d.cloud.every(p=>vector(p,3))||!d.frames.every(p=>p===null||p&&vector(p.C,3)&&vector(p.R,9)))throw Error(L('O JSON da câmera está danificado.','The camera JSON is damaged.'))
 const {w,fps,h,times}=info
 if(d.frames.length!==times.length)throw Error(L('O vídeo tem '+times.length+' quadros e o JSON tem '+d.frames.length+'. Escolha o vídeo que foi analisado.','The video has '+times.length+' frames and the JSON has '+d.frames.length+'. Choose the video that was analyzed.'))
 // Files from Build 5 have no size: they were always squeezed into 480 x 270.
 const {width:W=480,height:H=270}=d
 if(!(W>0&&H>0)||Math.abs(w*H/(h*W)-1)>.004)throw Error(L('A análise foi feita em outro formato de imagem. Analise o vídeo de novo.','The analysis was made with another picture shape. Analyze the video again.'))
 const duration=times.at(-1)+1/fps
 limit?.(duration)
 const measured=d.frames.flatMap((p,i)=>p?[i]:[])
 if(!measured.length)throw Error(L('O JSON não tem nenhum quadro com câmera medida.','The JSON has no frame with a measured camera.'))
 // seen: first and last frame of each point in long shots. Otherwise every point is always visible.
 const {seen}=d
 if(seen!==undefined&&!(Array.isArray(seen)&&seen.length===d.cloud.length&&seen.every(s=>vector(s,2))))throw Error(L('O JSON da câmera está danificado.','The camera JSON is damaged.'))
 const spot=(p,i)=>{const [x,y,z]=local(d.frames[i],p.X);return {...p,x:x/z,y:y/z,z}}
 const points=d.cloud.flatMap((X,j)=>{
  const at=seen?measured.filter(i=>i>=seen[j][0]&&i<=seen[j][1]):measured
  return at.length&&at.every(i=>local(d.frames[i],X)[2]>0)?[{...spot({X},at[0]),at}]:[]
 })
 if(!points.length&&!still)throw Error(L('A nuvem não tem pontos utilizáveis.','The cloud has no usable points.'))
 // The scale is relative. The first measured camera takes the default After Effects position and the median
 // point it sees lands on the comp center, so new 3D layers appear inside the scene at 100%.
 // Deep scenes shrink further: the far end (95%) stays within 1.25 times the zoom distance.
 const start=d.frames[measured[0]],near=points.filter(p=>p.at[0]===measured[0])
 const depth=(o?.empty?[1]:still?objects.flatMap(j=>j.frames.flatMap(f=>f?[f.t[2]]:[])):(near.length?near:points).map(p=>p.z)).sort((a,b)=>a-b),zoom=d.f*w/W,scale=zoom*Math.min(1/depth[depth.length>>1],1.25/depth[Math.floor(.95*(depth.length-1))])
 // Long shots: walk through the video and keep some nulls in view at all times. When the same points stay
 // visible, few are picked: walk again asking for more in each view.
 let chosen=seen?[]:select(points,NULLS)
 if(seen)for(let target=10;target<=NULLS&&chosen.length<NULLS;target+=5){
  chosen=[]
  for(let k=0;k<=12;k++){
   const i=measured[Math.round(k*(measured.length-1)/12)],visible=points.filter(p=>p.at.includes(i)).map(p=>({...spot(p,i),p}))
   const old=visible.filter(v=>chosen.includes(v.p))
   chosen=chosen.concat(select(visible.filter(v=>!chosen.includes(v.p)),Math.max(0,target-old.length),old).map(v=>v.p))
  }
 }
 // One entry per object that has a frame with both camera and object measured.
 const layers=objects.flatMap(j=>{
  const seen=measured.filter(i=>j.frames[i])
  if(!seen.length)return []
  const size=apparent(j,W,H)
  const posed=seen.filter(i=>j.frames[i].R)
  // A frame measured as an outline alone has no turn: it keeps the last one in the scene (the first, before any).
  let k=posed[0]
  const turns=j.rotation!=='none'&&posed.length?seen.map(i=>{if(j.frames[i].R)k=i;return k}):null
  // Without a solid in any frame the apparent size is all there is to follow.
  // A point (a landmark of a hand, face or body) has no size to follow.
  const scales=(j.shape==='other'||!posed.length&&j.shape!=='ball'&&j.shape!=='point')&&size(seen[0])>0?seen.map(i=>size(i)/size(seen[0])):null
  return [{j,seen,posed,turns,scales}]
 })
 // With a chosen stretch of the video, frames outside it are not missing: they were not asked for.
 const within=(range,i)=>!Array.isArray(range)||i>=range[0]&&i<=range[1]
 return {d,objects,layers,still,W,H,duration,measured,start,zoom,scale,chosen,within}
}
// The size of what is seen of an object, freed of its distance. A box cut by the border of the picture is smaller
// than the object: such a frame has the size of the nearest whole one, when there is any.
function apparent(j,W,H){
 const whole=j.frames.flatMap((f,i)=>f&&!f.cut&&!(f.box[0]<=.004||f.box[1]<=.004||f.box[2]>=.996||f.box[3]>=.996)?[i]:[])
 return i=>{
  const from=!whole.length?i:whole.reduce((a,b)=>Math.abs(b-i)<Math.abs(a-i)?b:a),{box:b,t}=j.frames[from]
  return Math.sqrt(Math.max(0,(b[2]-b[0])*W*(b[3]-b[1])*H))*t[2]
 }
}
// The object origin in the world of the camera JSON.
const origin=({C,R},t)=>[0,1,2].map(k=>C[k]+R[k]*t[0]+R[3+k]*t[1]+R[6+k]*t[2])
// wireframe: also the mesh of each solid, as shape layers on its null.
function scene(d,info,video,o,wireframe){
 const {w,h,fps,times}=info
 const P=prepare(d,info,o,duration=>{if(!(fps>=1&&fps<=99&&w<=30000&&duration<=10800))throw Error(L('O After não aceita este fps, tamanho ou duração.','After Effects does not accept this fps, size or duration.'))})
 const {still,duration,measured,start,zoom,scale,chosen,within}=P
 d=P.d
 const world=X=>{const [x,y,z]=local(start,X);return [w/2+scale*x,h/2+scale*y,scale*z-zoom]}
 const turned=R=>[0,1,2].flatMap(r=>[0,1,2].map(c=>[0,1,2].reduce((s,k)=>s+R[3*r+k]*start.R[3*c+k],0)))
 const gaps=[]
 d.frames.forEach((p,i)=>{
  if(p||!within(d.range,i))return
  const end=i+1<times.length?times[i+1]:duration
  if(i&&!d.frames[i-1]&&within(d.range,i-1))gaps.at(-1).end=end
  // key: one-based index of the last measured key before the gap, 0 when there is none.
  else gaps.push({start:times[i],end,key:measured.filter(j=>j<i).length})
 })
 // A still camera needs a single key.
 const keyed=still?[0]:measured
 const data={w,h,fps,duration,video,zoom,gaps,times:keyed.map(i=>times[i]),
  pos:keyed.map(i=>world(d.frames[i].C)),rot:keyed.map(i=>orientation(turned(d.frames[i].R))),
  points:chosen.map(p=>world(p.X))}
 // One null per object, posed through the camera of each frame and scaled like the points.
 const parts=[]
 const layers=P.layers.map(({j,seen,turns,scales})=>{
  const away=[],range=j.range||o.range||d.range
  for(let i=0;i<times.length;i++){
   if(d.frames[i]&&j.frames[i]||!within(range,i))continue
   const end=i+1<times.length?times[i+1]:duration
   if(away.length&&away.at(-1).last===i-1)Object.assign(away.at(-1),{end,last:i})
   else away.push({start:times[i],end,last:i})
  }
  // holds: the one-based keys that stay put until the gap after them ends.
  const track=(at,value)=>({times:at.map(i=>times[i]),values:at.map(value),holds:away.map(g=>at.filter(i=>times[i]<g.start).length).filter((k,n,all)=>k&&all.indexOf(k)===n)})
  const layer={name:j.name,gaps:away.map(({start,end})=>({start,end})),pos:track(seen,i=>world(origin(d.frames[i],j.frames[i].t)))}
  // Object to composition: object to camera, camera to world, world to the first camera.
  if(turns)layer.rot=track(seen,(i,n)=>{const k=turns[n];return orientation(transpose(product(start.R,product(transpose(d.frames[k].R),j.frames[k].R))))})
  if(scales)layer.scale=track(seen,(i,n)=>Array(3).fill(100*scales[n]))
  // Frames where the position was predicted, not measured (entering or leaving the picture): one marker per stretch.
  const guessed=runs(seen.filter(i=>j.frames[i].guess===true))
  if(guessed.length)layer.guesses=guessed.map(([a,b])=>({start:times[a],end:b+1<times.length?times[b+1]:duration}))
  if(wireframe){
   const turn=new Map(seen.map((i,n)=>[i,layer.rot?matrix(layer.rot.values[n]):IDENTITY]))
   const layers=wire({j,seen,parent:i=>turn.get(i),first:start.R,camera:i=>d.frames[i].R,orientation,rigid,scale,zoom,long:Math.max(w,h),times})
   if(layers)layer.wire=layers
  }
  // Points of one part ("Mão direita: pulso") get one label colour: After has no layer groups.
  if(j.shape==='point'){
   const part=j.name.split(':')[0]
   if(!parts.includes(part))parts.push(part)
   layer.label=[9,11,14,2,10,13,5,8][parts.indexOf(part)%8]
  }
  return layer
 })
 if(layers.length)data.objects=layers
 return data
}
const IDENTITY=[1,0,0,0,1,0,0,0,1]
// The rotation After builds from these orientation angles: Rx*Ry*Rz.
function matrix(v){
 const [a,b,c]=v.map(x=>x*Math.PI/180)
 return product([1,0,0,0,Math.cos(a),-Math.sin(a),0,Math.sin(a),Math.cos(a)],
  product([Math.cos(b),0,Math.sin(b),0,1,0,-Math.sin(b),0,Math.cos(b)],[Math.cos(c),-Math.sin(c),0,Math.sin(c),Math.cos(c),0,0,0,1]))
}
// Added to the script only when there are objects.
const OBJECTS=()=>`        for(var j=d.objects.length-1;j>=0;j--){
            var obj=d.objects[j], item=comp.layers.addNull(d.duration);
            item.threeDLayer=true;
            item.name=obj.name;
            var group=item.property("ADBE Transform Group");
            var keys=[["ADBE Position",obj.pos],["ADBE Orientation",obj.rot],["ADBE Scale",obj.scale]];
            for(var p=0;p<keys.length;p++){
                var set=keys[p][1];
                if(!set || !set.times.length) continue;
                var prop=group.property(keys[p][0]);
                prop.setValuesAtTimes(set.times,set.values);
                for(var h=0;h<set.holds.length;h++)
                    prop.setInterpolationTypeAtKey(set.holds[h],KeyframeInterpolationType.LINEAR,KeyframeInterpolationType.HOLD);
            }
            for(var m=0;m<obj.gaps.length;m++){
                var lost=new MarkerValue("${L('sem medida','not measured')}");
                lost.duration=obj.gaps[m].end-obj.gaps[m].start;
                item.property("ADBE Marker").setValueAtTime(obj.gaps[m].start,lost);
            }
        }
`

// Added only when there is a depth map or a normal map: its video right above the video, switched off. Preserve RGB is
// asked for; where the script cannot set it and colour management is on, the user is told to.
const MAP=(key,{name,choose,raw,failed},late)=>`        var ${key}File=new File(d.${key}.file);
        if(!${key}File.exists) ${key}File=File.openDialog("${choose}");
        if(${key}File) try {
            var maps=proj.importFile(new ImportOptions(${key}File));
            maps.mainSource.conformFrameRate=d.${key}.fps;
            try { maps.mainSource.preserveRGB=true; } catch(raw) {}
            maps.name="${name}";
            var mapLayer=comp.layers.add(maps);
            mapLayer.startTime=${late?'d.'+key+'.start':0};
            mapLayer.name="${name}";
            mapLayer.enabled=false;
            if(proj.bitsPerChannel<16) proj.bitsPerChannel=16;
            if((proj.workingSpace && proj.workingSpace!=="") || proj.linearizeWorkingSpace)
                alert("${raw}");
        } catch(e) { alert("${failed}"); }
`
const MAPS={
 depth:()=>({name:L('MOV3D Profundidade','MOV3D Depth'),
  choose:L('MOV.3D - Escolha o v\\u00eddeo da profundidade (cancele para seguir sem ele)','MOV.3D - Choose the depth video (cancel to go on without it)'),
  raw:L('MOV.3D: em Interpretar material > Cor, marque Preservar RGB no v\\u00eddeo de profundidade.','MOV.3D: in Interpret Footage > Color, turn on Preserve RGB for the depth video.'),
  failed:L('MOV.3D: n\\u00e3o foi poss\\u00edvel importar a profundidade. O resto foi criado.','MOV.3D: could not import the depth map. Everything else was created.')}),
 normals:()=>({name:L('MOV3D Normais','MOV3D Normals'),
  choose:L('MOV.3D - Escolha o v\\u00eddeo das normais (cancele para seguir sem ele)','MOV.3D - Choose the normals video (cancel to go on without it)'),
  raw:L('MOV.3D: em Interpretar material > Cor, marque Preservar RGB no v\\u00eddeo das normais.','MOV.3D: in Interpret Footage > Color, turn on Preserve RGB for the normals video.'),
  failed:L('MOV.3D: n\\u00e3o foi poss\\u00edvel importar as normais. O resto foi criado.','MOV.3D: could not import the normal map. Everything else was created.')})
}

// ---- flat surfaces (surface.cjs): a pre-composition pinned by its corners and a null on each ----
const median=v=>[...v].sort((a,b)=>a-b)[v.length>>1]
// Width over height of the real rectangle that shows as this quadrilateral through a lens of f pixels.
function proportion(q,f,w,h){
 const p=q.map(([x,y])=>[x-w/2,y-h/2]),[a,b,c,d]=p
 // Unit square to the picture (Heckbert).
 const sx=a[0]-b[0]+c[0]-d[0],sy=a[1]-b[1]+c[1]-d[1],x1=b[0]-c[0],x2=d[0]-c[0],y1=b[1]-c[1],y2=d[1]-c[1],det=x1*y2-x2*y1
 const g=(sx*y2-x2*sy)/det,k=(x1*sy-sx*y1)/det
 return Math.hypot((b[0]-a[0]+g*b[0])/f,(b[1]-a[1]+g*b[1])/f,g)/Math.hypot((d[0]-a[0]+k*d[0])/f,(d[1]-a[1]+k*d[1])/f,k)
}
// Where the diagonals cross: the middle of the real rectangle.
function middle([a,b,c,d]){
 const x=c[0]-a[0],y=c[1]-a[1],u=d[0]-b[0],v=d[1]-b[1],t=((b[0]-a[0])*v-(b[1]-a[1])*u)/(x*v-y*u)
 return [a[0]+t*x,a[1]+t*y]
}
const covered=q=>.5*Math.abs((q[0][0]-q[2][0])*(q[1][1]-q[3][1])-(q[1][0]-q[3][0])*(q[0][1]-q[2][1]))
function flats(file,d,info){
 const {w,h,fps,times}=info,duration=times.at(-1)+1/fps
 const bad=()=>{throw Error(L('O JSON das superfícies está danificado ou é de outro vídeo.','The surfaces JSON is damaged or belongs to another video.'))}
 if(!file||!Array.isArray(file.surfaces)||file.width!==w||file.height!==h)bad()
 const f=d&&d.f>0?d.f*w/(d.width||480):.9*Math.max(w,h),range=file.range||[0,times.length-1]
 const list=file.surfaces.flatMap(s=>{
  if(!s||typeof s.name!=='string'||!Array.isArray(s.frames)||s.frames.length!==times.length||!s.frames.every(e=>e===null||e&&Array.isArray(e.c)&&e.c.length===4&&e.c.every(p=>vector(p,2))))bad()
  const seen=s.frames.flatMap((e,i)=>e?[i]:[])
  if(!seen.length)return []
  // The size of the pre-composition: the proportion of the real surface, the long side near its pixels.
  const shape=Math.max(.05,Math.min(20,median(seen.map(i=>proportion(s.frames[i].c,f,w,h)).filter(Number.isFinite))||1))
  const sides=seen.map(i=>Math.max(...s.frames[i].c.map((p,k,q)=>Math.hypot(p[0]-q[(k+1)%4][0],p[1]-q[(k+1)%4][1])))).sort((a,b)=>a-b)
  const even=v=>Math.max(4,2*Math.round(v/2)),long=Math.min(4096,even(Math.max(640,sides[Math.floor(.9*(sides.length-1))])))
  const gaps=runs(times.flatMap((t,i)=>s.frames[i]||i<range[0]||i>range[1]?[]:[i])).map(([a,b])=>({start:times[a],end:b+1<times.length?times[b+1]:duration}))
  // Switched off wherever there is no measure.
  const changes=times.flatMap((t,i)=>!i||!s.frames[i]!==!s.frames[i-1]?[i]:[])
  const at=seen.map(i=>s.frames[i].c),first=covered(at[0])
  // The turn of the middle line of the surface, without jumps of 360 degrees.
  let turn=0
  const rot=at.map((q,n)=>{
   const m=middle(q),x=(q[1][0]+q[2][0]-q[0][0]-q[3][0])/2,y=(q[1][1]+q[2][1]-q[0][1]-q[3][1])/2
   let a=Math.atan2(y,x)*180/Math.PI
   if(n)a+=360*Math.round((turn-a)/360)
   return turn=a
  })
  const hex=/^#[0-9a-f]{6}$/i.test(s.color)?s.color:'#7ff0d8'
  return [{name:s.name,comp:L('Superfície: ','Surface: ')+s.name+L(' (troque aqui)',' (replace here)'),solid:s.name+L(' (troque este sólido)',' (replace this solid)'),
   nul:s.name+L(' nulo',' null'),guide:L('Guia (some ao trocar o sólido)','Guide (hides once the solid is replaced)'),text:s.name+'\r'+L('este lado para cima','this side up'),
   color:[1,3,5].map(k=>parseInt(hex.slice(k,k+2),16)/255),w:shape>=1?long:even(long*shape),h:shape>=1?even(long/shape):long,
   times:seen.map(i=>times[i]),
   // Upper left, upper right, lower left, lower right, as both pin effects list them.
   pins:[0,1,3,2].map(k=>at.map(q=>q[k])),pos:at.map(middle),rot,scale:at.map(q=>{const v=100*Math.sqrt(covered(q)/first);return [v,v]}),
   holds:gaps.map(g=>seen.filter(i=>times[i]<g.start).length).filter((k,n,all)=>k&&all.indexOf(k)===n),
   show:changes.length>1||!s.frames[0]?{times:changes.map(i=>times[i]),values:changes.map(i=>s.frames[i]?100:0)}:null,gaps}]
 })
 if(!list.length)throw Error(L('Nenhuma superfície foi medida.','No surface was measured.'))
 return list
}
// Added only when there are surfaces. Effects and their points are found by match name and by type: After may
// speak another language.
const SURFACES=()=>`function surface(proj,comp,d,s){
    var pre=proj.items.addComp(s.comp,s.w,s.h,1,d.duration,d.fps);
    var solid=pre.layers.addSolid(s.color,s.solid,s.w,s.h,1,d.duration);
    var shown='thisComp.layer(thisComp.numLayers).source.name=="'+solid.source.name.replace(/["\\\\]/g,"\\\\$&")+'" ? 50 : 0';
    var grid=pre.layers.addShape();
    grid.name=s.guide;
    var group=grid.property("ADBE Root Vectors Group").addProperty("ADBE Vector Group");
    var content=group.property("ADBE Vectors Group");
    var x=s.w/2, y=s.h/2, inset=Math.max(2,s.w/300)/2;
    var lines=[];
    for(var i=0;i<=4;i++){
        var u=Math.max(inset-x,Math.min(x-inset,s.w*i/4-x)), v=Math.max(inset-y,Math.min(y-inset,s.h*i/4-y));
        lines.push([[u,-y],[u,y]],[[-x,v],[x,v]]);
    }
    for(var j=0;j<lines.length;j++){
        var path=content.addProperty("ADBE Vector Shape - Group");
        var line=new Shape();
        line.vertices=lines[j];
        line.closed=false;
        path.property("ADBE Vector Shape").setValue(line);
    }
    var stroke=content.addProperty("ADBE Vector Graphic - Stroke");
    stroke.property("ADBE Vector Stroke Color").setValue([1,1,1]);
    stroke.property("ADBE Vector Stroke Width").setValue(inset*2);
    var text=pre.layers.addText(s.text);
    text.name=s.guide;
    var source=text.property("ADBE Text Properties").property("ADBE Text Document"), doc=source.value;
    doc.fontSize=Math.round(Math.min(s.h/9,s.w/14));
    doc.fillColor=[1,1,1];
    doc.applyFill=true;
    doc.justification=ParagraphJustification.CENTER_JUSTIFY;
    source.setValue(doc);
    try { grid.property("ADBE Transform Group").property("ADBE Opacity").expression=shown; text.property("ADBE Transform Group").property("ADBE Opacity").expression=shown; } catch(e) {}
    var layer=comp.layers.add(pre);
    layer.name=s.name;
    var tr=layer.property("ADBE Transform Group");
    // The layer sits on the corner of the composition: the pins are then composition pixels.
    tr.property("ADBE Anchor Point").setValue([0,0]);
    tr.property("ADBE Position").setValue([0,0]);
    var effects=layer.property("ADBE Effect Parade");
    var pin=effects.addProperty(effects.canAddProperty("CC Power Pin")?"CC Power Pin":"ADBE Corner Pin");
    var points=[];
    for(var p=1;p<=pin.numProperties && points.length<4;p++){
        var q=pin.property(p);
        if(q.propertyValueType===PropertyValueType.TwoD_SPATIAL || q.propertyValueType===PropertyValueType.TwoD) points.push(p);
    }
    for(var c=0;c<4;c++){
        var corner=pin.property(points[c]);
        corner.setValuesAtTimes(s.times,s.pins[c]);
        for(var h=0;h<s.holds.length;h++) corner.setInterpolationTypeAtKey(s.holds[h],KeyframeInterpolationType.LINEAR,KeyframeInterpolationType.HOLD);
    }
    if(s.show){
        var opacity=tr.property("ADBE Opacity");
        opacity.setValuesAtTimes(s.show.times,s.show.values);
        for(var k=1;k<=s.show.times.length;k++) opacity.setInterpolationTypeAtKey(k,KeyframeInterpolationType.HOLD,KeyframeInterpolationType.HOLD);
    }
    for(var g=0;g<s.gaps.length;g++){
        var lost=new MarkerValue(d.lost);
        lost.duration=s.gaps[g].end-s.gaps[g].start;
        layer.property("ADBE Marker").setValueAtTime(s.gaps[g].start,lost);
    }
    var nul=comp.layers.addNull(d.duration);
    nul.name=s.nul;
    var group2=nul.property("ADBE Transform Group");
    var keys=[["ADBE Position",s.pos],["ADBE Rotate Z",s.rot],["ADBE Scale",s.scale]];
    for(var n=0;n<keys.length;n++){
        var prop=group2.property(keys[n][0]);
        prop.setValuesAtTimes(s.times,keys[n][1]);
        for(var m=0;m<s.holds.length;m++) prop.setInterpolationTypeAtKey(s.holds[m],KeyframeInterpolationType.LINEAR,KeyframeInterpolationType.HOLD);
    }
}
`

// ExtendScript is ES3. The payload is ASCII, so the file encoding does not matter.
const JSX=()=>`(function(d){
    var file=new File(d.video);
    if(!file.exists) file=File.openDialog("${L('MOV.3D - Escolha o v\\u00eddeo original','MOV.3D - Choose the original video')}");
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
            layer.name="${L('Ponto','Point')} "+(i<9?"0":"")+(i+1);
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
            var gap=d.gaps[g], mark=new MarkerValue("${L('sem medida','not measured')}");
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
 // The label line only for points, so scripts of plain objects stay as they were.
 const objects=OBJECTS(),block=data.objects?.some(o=>o.label)?objects.replace('item.name=obj.name;\n',m=>m+'            if(obj.label) item.label=obj.label;\n'):objects
 // Predicted positions and wireframes: added only when present, so other scripts stay as they were.
 let body=block
 const extra=text=>body=body.replace('            for(var m=0;m<obj.gaps.length;m++){',m=>text+m)
 if(data.objects?.some(o=>o.guesses))extra(`            for(var q=0;obj.guesses && q<obj.guesses.length;q++){
                var guess=new MarkerValue("${L('posi\\u00e7\\u00e3o estimada','estimated position')}");
                guess.duration=obj.guesses[q].end-obj.guesses[q].start;
                item.property("ADBE Marker").setValueAtTime(obj.guesses[q].start,guess);
            }
`)
 const wired=data.objects?.some(o=>o.wire)
 if(wired)extra('            for(var w=0;obj.wire && w<obj.wire.length;w++) wireframe(comp,item,obj.name,obj.wire[w]);\n')
 const jsx=JSX()
 let code=data.objects?jsx.replace('        var cam=',()=>body+'        var cam='):jsx
 if(wired)code=code.replace('(function(d){\n',m=>m+wire.jsx)
 // Surfaces go right above the video. Alone, they need no camera.
 if(data.surfaces){
  code=code.replace('comp.layers.add(footage).locked=true;\n',m=>m+'        for(var s=d.surfaces.length-1;s>=0;s--) surface(proj,comp,d,d.surfaces[s]);\n').replace('(function(d){\n',m=>m+SURFACES())
  if(data.flat)code=code.replace(/        var cam=[\s\S]*?(?=        comp\.openInViewer)/,'')
 }
 for(const key in MAPS)if(data[key])code=code.replace('comp.layers.add(footage).locked=true;\n',m=>m+MAP(key,MAPS[key](),data[key].start))
 return code.replace('PAYLOAD',()=>payload)
}
// ExtendScript decodes % sequences in paths.
const link=file=>(windows?file.replace(/\\/g,'/'):file).replace(/%/g,'%25')
// Some measured turns come sheared. A 3D program needs a rotation: take the nearest one (polar decomposition).
function rigid(R){
 for(let n=0;n<30;n++){
  const C=[0,1,2].flatMap(r=>[0,1,2].map(c=>R[3*((r+1)%3)+(c+1)%3]*R[3*((r+2)%3)+(c+2)%3]-R[3*((r+1)%3)+(c+2)%3]*R[3*((r+2)%3)+(c+1)%3]))
  const det=R[0]*C[0]+R[1]*C[1]+R[2]*C[2]
  R=R.map((v,i)=>(v+C[i]/det)/2)
 }
 return R
}
// The same scene for the 3D programs, in the axes of the first measured camera (x right, y down, z forward),
// sized so the median point stands 10 units away. A = object or camera to these axes, row by row.
function model(d,info,o){
 const P=prepare(d,info,o),{start,W,H,measured,still,within}=P,{fps,times}=info
 d=P.d
 const unit=10*P.scale/P.zoom,place=X=>local(start,X).map(v=>unit*v)
 // Frame number of each video frame, 0 for the first. In variable rate videos it follows the real time.
 const at=times.map(t=>{const n=t*fps;return Math.abs(n-Math.round(n))<1e-6?Math.round(n):n})
 const objects=(o?.objects||[]).flatMap(j=>{
  const shown=j.frames.flatMap((f,i)=>f?[i]:[])
  if(!shown.length)return []
  const layer=P.layers.find(l=>l.j===j)
  const keys=(layer?.seen||[]).map((i,n)=>{
   const k=layer.turns?.[n]
   return {i,P:place(origin(d.frames[i],j.frames[i].t)),A:layer.turns?product(start.R,product(transpose(d.frames[k].R),rigid(j.frames[k].R))):null,
    k:layer.scales?layer.scales[n]:null,solid:!!j.frames[i].R}
  })
  // Where the object is on screen, 0..1, measured with or without a camera pose.
  const size=apparent(j,1,1),area=i=>size(i)/j.frames[i].t[2]
  const flat=(j.shape==='other'||!shown.some(i=>j.frames[i].R)&&j.shape!=='ball'&&j.shape!=='point')&&area(shown[0])>0
  const screen=shown.map(i=>{const [x,y,z]=j.frames[i].t;return {i,x:.5+d.f*x/z/W,y:.5+d.f*y/z/H,k:flat?area(i)/area(shown[0]):null}})
  const sizes=Array.isArray(j.size)&&j.size.every(v=>v>0)?j.size.map(v=>unit*v):null
  const profile=Array.isArray(j.profile)&&j.profile.length>1&&j.profile.every(v=>vector(v,2))?j.profile:null
  return [{name:j.name,shape:j.shape,size:sizes,profile,keys,screen,range:j.range||o.range||d.range}]
 })
 return {at,W,H,f:d.f,still,
  camera:(still?[0]:measured).map(i=>({i,P:place(d.frames[i].C),A:product(start.R,transpose(d.frames[i].R))})),
  points:P.chosen.map(p=>place(p.X)),objects,missing:times.flatMap((t,i)=>d.frames[i]||!within(d.range,i)?[]:[i])}
}
// Runs of consecutive frames, as [first, last].
const runs=list=>list.reduce((r,i)=>{if(r.length&&r.at(-1)[1]===i-1)r.at(-1)[1]=i;else r.push([i,i]);return r},[])
// The command line shared by the exporters: node X.cjs result.json|- video new.ext [objects.json]
function command(tool,ext,build,[json,video,out,objects,depth,surfaces,normals]){
 const still=json==='-'
 if(objects==='-')objects=undefined
 if(depth==='-')depth=undefined
 if(surfaces==='-')surfaces=undefined
 if(normals==='-')normals=undefined
 if(!json||!video||!out?.toLowerCase().endsWith(ext)||still&&!objects&&!((depth||surfaces||normals)&&ext==='.jsx'))throw Error(L('Uso: node '+tool+'.cjs resultado.json video.mp4 novo'+ext+' [objetos.json]','Usage: node '+tool+'.cjs result.json video.mp4 new'+ext+' [objects.json]'))
 ;[video,out]=[video,out].map(p=>path.resolve(p))
 if(fs.existsSync(out))throw Error(L('O arquivo já existe. Escolha outro nome.','The file already exists. Choose another name.'))
 const read=file=>{try{return JSON.parse(fs.readFileSync(path.resolve(file),'utf8'))}catch{throw Error(L('Não foi possível ler o JSON.','Could not read the JSON.'))}}
 const d=still?null:read(json),o=objects?read(objects):undefined
 const {text,data}=build(d,probe(video),video,o,depth,surfaces&&read(surfaces),normals)
 fs.writeFileSync(out,text,{flag:'wx'})
 return data
}
// The video of depth.cjs or normals.cjs. One that is gone, damaged or of another video is left out, with a warning.
function mapsOf(file,info,lost){
 try{
  const got=require('./depth.cjs').layer(path.resolve(file))
  const from=got.from||0
  // A map of a stretch of the video starts at the time of its first frame.
  if((got.from===undefined?got.frames!==info.times.length:from+got.frames>info.times.length)||got.width!==info.w||got.height!==info.h)throw Error()
  return {file:link(got.file),fps:info.fps,...from&&{start:info.times[from]}}
 }catch{console.error(lost())}
}
const LOST={
 depth:()=>L('A profundidade ficou de fora: o vídeo dela não foi encontrado ou é de outro vídeo.','Depth was left out: its video was not found or belongs to another video.'),
 normals:()=>L('As normais ficaram de fora: o vídeo delas não foi encontrado ou é de outro vídeo.','Normals were left out: their video was not found or belongs to another video.')
}
// MOV3D_WIREFRAME=1, set by the app: the objects also take their wireframe to After.
const run=(...args)=>command('after','.jsx',(d,info,video,o,depth,file,normals)=>{
 const maps={depth:depth&&mapsOf(depth,info,LOST.depth),normals:normals&&mapsOf(normals,info,LOST.normals)},some=maps.depth||maps.normals
 const surfaces=file&&flats(file,d,info),flat=surfaces&&!d&&!o&&!some
 // A map or surfaces alone: the video and a camera that stands still.
 if(!d&&!o){
  if(!some&&!surfaces)throw Error(L('Não há nada para exportar.','There is nothing to export.'))
  o={empty:true,camera:'still',f:.9*Math.max(info.w,info.h),width:info.w,height:info.h,objects:[]}
 }
 const data=scene(d,info,link(video),o,process.env.MOV3D_WIREFRAME==='1')
 for(const key in maps)if(maps[key])data[key]=maps[key]
 if(surfaces)Object.assign(data,{surfaces,lost:L('sem medida','not measured')},flat&&{flat:true})
 return {data,text:script(data)}
},args)
module.exports={flats,timing,probe,scene,script,run,prepare,command,model,runs,product}
if(require.main===module)try{
 const s=run(...process.argv.slice(2))
 console.log('Saved',s.times.length,s.points.length)
}catch(e){console.error(e.message);process.exitCode=1}
