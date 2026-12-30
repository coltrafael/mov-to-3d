const {test}=require('node:test')
const assert=require('node:assert/strict')
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const {track,pyramid,homography,put,convex}=require('./surface.cjs')
const {flats,script,product}=require('./after.cjs')
const bundled=fs.existsSync(path.join(__dirname,'cv.js'))

const close=(a,b,e)=>assert.ok(Math.abs(a-b)<e,a+' != '+b)
// A textured rectangle seen as the quadrilateral q over a plain backdrop, 3 x 3 samples per pixel.
const W=400,H=300,SIZE=[240,160]
const texture=(u,v)=>{const n=(i,j)=>{const s=Math.sin(i*127.1+j*311.7)*43758.5453;return s-Math.floor(s)}
 const soft=(x,y)=>{const i=Math.floor(x),j=Math.floor(y),a=x-i,b=y-j;return (n(i,j)*(1-a)+n(i+1,j)*a)*(1-b)+(n(i,j+1)*(1-a)+n(i+1,j+1)*a)*b}
 return 30+130*soft(u/17,v/17)+70*soft(u/5+9,v/5)}
function picture(q,cover){
 const H_=homography(q,[[0,0],[SIZE[0],0],SIZE,[0,SIZE[1]]]),data=new Uint8Array(W*H)
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){
  let sum=0
  for(let j=0;j<3;j++)for(let i=0;i<3;i++){const [u,v]=put(H_,x+(i+.5)/3,y+(j+.5)/3);sum+=u>=0&&v>=0&&u<SIZE[0]&&v<SIZE[1]?texture(u,v):90}
  data[y*W+x]=cover&&cover(x,y)?200:sum/9
 }
 return {data,w:W,h:H}
}
const quad=t=>[[80+9*t,60+3*t],[310+4*t,70-2*t],[300-3*t,225+4*t],[90+6*t,215+2*t]]
const off=(got,want)=>Math.max(...got.map((p,i)=>Math.hypot(p[0]-want[i][0],p[1]-want[i][1])))

test('homography and shapes',()=>{
 const q=quad(0),H_=homography([[0,0],[1,0],[1,1],[0,1]],q)
 q.forEach((p,i)=>put(H_,...[[0,0],[1,0],[1,1],[0,1]][i]).forEach((v,k)=>close(v,p[k],1e-6)))
 assert.ok(convex(q));assert.ok(!convex([q[0],q[1],q[3],q[2]]))
})
test('a surface is followed to a tenth of a pixel, both ways between two marks, and a covered frame is not measured',{skip:!bundled},async()=>{
 const cv=await new Promise(ok=>require('./cv.js').then(c=>{delete c.then;ok(c)}))
 const pictures=Array.from({length:8},(_,i)=>picture(quad(i),i===5?()=>true:null))
 const list=await track(cv,async i=>pictures[i],8,[{at:0,quad:quad(0)},{at:7,quad:quad(7)}],'all')
 list.forEach((e,i)=>{if(i===5)assert.equal(e,null);else{assert.ok(e,'frame '+i);assert.ok(off(e.c,quad(i))<.15,i+': '+off(e.c,quad(i)))}})
 assert.ok(list[0].ref&&list[7].ref)
 assert.equal(pyramid(pictures[0].data,W,H).length,4)
})

// The least of After Effects for what the surfaces build.
function after(code,powerPin){
 const comps=[]
 const property=()=>{const p={keys:[],holds:[],props:{},setValue(v){p.value=v},setValuesAtTimes(t,v){assert.equal(t.length,v.length);p.keys=Array.from(t,(x,i)=>[x,v[i]])},
  setValueAtTime(t,v){p.keys.push([t,v])},setInterpolationTypeAtKey(k){assert.ok(k>=1&&k<=p.keys.length);p.holds.push(k)},
  property(n){return p.props[n]??=property()},addProperty(n){const c=property();c.name=n;(p.added??=[]).push(c);return c}};return p}
 const layer=kind=>{const l=property();l.kind=kind;l.source={name:''};l.property('ADBE Text Properties').property('ADBE Text Document').value={}
  const effects=l.property('ADBE Effect Parade')
  effects.canAddProperty=n=>powerPin||n!=='CC Power Pin'
  effects.addProperty=n=>{
   // A group title, then the four points among other values.
   const list=[{},...[0,1,2,3].map(()=>Object.assign(property(),{propertyValueType:'2d'})),{propertyValueType:'1d'}]
   return l.pin={name:n,numProperties:list.length,property:i=>list[i-1],points:list.slice(1,5)}
  }
  return l}
 const comp=(name,w,h)=>{const c={name,w,h,list:[]},add=(kind,n)=>{const l=layer(kind);l.name=n;c.list.unshift(l);return l}
  c.layers={add:item=>{const l=add('item',item.name);l.item=item;return l},addSolid:(color,n,w,h)=>{const l=add('solid',n);Object.assign(l,{color,w,h,source:{name:n}});return l},
   addShape:()=>add('shape'),addText:t=>{const l=add('text');l.said=t;return l},addNull:()=>add('null'),addCamera:()=>add('camera')}
  c.openInViewer=()=>{};comps.push(c);return c}
 const project={importFile:o=>Object.assign(o,{mainSource:{},name:'video'}),items:{addComp:comp}}
 function File(){this.exists=true}
 vm.runInNewContext(code,{app:{project,beginUndoGroup(){},endUndoGroup(){}},File,ImportOptions:function(){},MarkerValue:function(c){this.comment=c},Shape:function(){},
  AutoOrientType:{},KeyframeInterpolationType:{},PropertyValueType:{TwoD_SPATIAL:'2d',TwoD:'2d*'},ParagraphJustification:{}})
 return comps
}
const times=[0,.04,.08,.12],info={w:1920,h:1080,fps:25,times}
// A 4:3 rectangle turned 30 degrees about its upright axis, through a lens of 1000 pixels.
function seen(f=1000){
 const a=.5,R=[Math.cos(a),0,Math.sin(a),0,1,0,-Math.sin(a),0,Math.cos(a)]
 return [[-2,-1.5],[2,-1.5],[2,1.5],[-2,1.5]].map(([x,y])=>{const p=[0,1,2].map(k=>product(R,[x,0,0,y,0,0,0,0,0])[3*k]+(k===2?10:0));return [960+f*p[0]/p[2],540+f*p[1]/p[2]]})
}
test('the export: a pre-composition of the real proportion pinned by its corners, hidden where not measured, and a null',()=>{
 const q=seen(),file={width:1920,height:1080,surfaces:[{name:'Tela "1"',color:'#ff0000',frames:[{c:q},{c:q},null,{c:q}]}]}
 const d={f:250,width:480},[s]=flats(file,d,info)
 close(s.w/s.h,4/3,.01);assert.equal(s.w,640);assert.ok(s.h%2===0)
 assert.deepEqual(s.holds,[2]);assert.deepEqual(s.show,{times:[0,.08,.12],values:[100,0,100]})
 assert.deepEqual(s.pins[2],[q[3],q[3],q[3]])
 for(const powerPin of [true,false]){
  const data={w:1920,h:1080,fps:25,duration:.16,video:'v.mp4',zoom:1000,gaps:[],times:[0],pos:[[960,540,-1000]],rot:[[0,0,0]],points:[],surfaces:[s],lost:'sem medida',flat:true}
  const code=script(data)
  assert.match(code,/^[\x00-\x7f]*$/)
  const [main,pre]=after(code,powerPin)
  assert.equal(pre.name,'Superfície: Tela "1" (troque aqui)');assert.deepEqual([pre.w,pre.h],[s.w,s.h])
  assert.deepEqual(pre.list.map(l=>l.kind),['text','shape','solid']);assert.deepEqual(Array.from(pre.list[2].color),[1,0,0])
  // Above the video, the null above the surface, and no camera for surfaces alone.
  assert.deepEqual(main.list.map(l=>l.kind),['null','item','item'])
  const layer=main.list[1],nul=main.list[0]
  assert.equal(layer.pin.name,powerPin?'CC Power Pin':'ADBE Corner Pin')
  layer.pin.points.forEach((p,i)=>assert.equal(p.keys.length,3,'corner '+i))
  assert.deepEqual(Array.from(layer.pin.points[2].keys[0][1]),q[3])
  assert.deepEqual(Array.from(layer.property('ADBE Transform Group').property('ADBE Position').value),[0,0])
  assert.equal(layer.property('ADBE Transform Group').property('ADBE Opacity').keys.length,3)
  assert.equal(nul.name,'Tela "1" nulo');close(nul.property('ADBE Transform Group').property('ADBE Position').keys[0][1][0],960,1e-6)
 }
 assert.throws(()=>flats({...file,width:1280},d,info),/outro vídeo/)
 assert.throws(()=>flats({width:1920,height:1080,surfaces:[{name:'x',frames:[null,null,null,null]}]},d,info),/Nenhuma/)
})
