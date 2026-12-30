using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
// Undo and redo: a picture of what the project holds, taken before each change. Tracking results are kept by
// reference, and their files stay in the work folder of the project while it is open.

class Shot {
 public List<Item> Items;
 public List<Surface> Surfaces;
 public Track Track;
 public ObjectFile Objects;
 public PeopleFile People;
 public DepthMaps Depth,Normals;
 public string SurfaceEntry,CameraEntry,ObjectsEntry,PeopleEntry,DepthPath,NormalsPath,ObjectWarning,PeopleWarning;
 public int[] Removed,PartsOff;
 public int First,Last,NextId;
 public Dictionary<string,string> Colors;
 // Two states are the same when Key is. Rest leaves out the shapes and results of the items.
 public string Key,Rest;
}
// What was done, and the state on the other side of it.
class Change {public string Label;public Shot Shot;}
class History {
 public const int Most=100;
 readonly List<Change> done=new List<Change>(),undone=new List<Change>();
 public Change Next(bool redo){var l=redo?undone:done;return l.Count==0?null:l[l.Count-1];}
 public void Add(string label,Shot before){
  done.Add(new Change{Label=label,Shot=before});
  if(done.Count>Most)done.RemoveAt(0);
  undone.Clear();
 }
 // The change goes to the other list, holding the state that is being left.
 public void Move(bool redo,Shot now){
  var from=redo?undone:done;
  (redo?done:undone).Add(new Change{Label=from[from.Count-1].Label,Shot=now});
  from.RemoveAt(from.Count-1);
 }
 public void Clear(){done.Clear();undone.Clear();}
}

public partial class Studio {
 readonly History history=new History();
 // A change still being made: a name being typed, a range being dragged.
 Shot pending;
 string pendingKind;
 Func<string> pendingLabel;

 static int Same_(object o){return o==null?0:RuntimeHelpers.GetHashCode(o);}
 Shot Snap(){
  var s=new Shot{Items=items.Select(i=>i.Copy()).ToList(),Surfaces=surfaces.Select(i=>i.Copy()).ToList(),Track=track,Objects=objects,People=people,Depth=depth,Normals=normals,
   ObjectWarning=objectWarning,PeopleWarning=peopleWarning,Colors=new Dictionary<string,string>(colors),First=rangeA,Last=rangeB,NextId=nextId,Removed=new int[0],PartsOff=new int[0]};
  if(project!=null){
   s.SurfaceEntry=project.Surface;s.CameraEntry=project.Camera;s.ObjectsEntry=project.Objects;s.PeopleEntry=project.People;s.DepthPath=project.Depth;s.NormalsPath=project.Normals;
   s.Removed=project.Removed.OrderBy(i=>i).ToArray();s.PartsOff=project.PartsOff.OrderBy(i=>i).ToArray();
  }
  var rest=new object[]{s.CameraEntry,s.ObjectsEntry,s.PeopleEntry,s.DepthPath,s.Removed,s.PartsOff,s.First,s.Last,Same_(s.Track),Same_(s.Objects),Same_(s.People),Same_(s.Depth),s.NormalsPath,Same_(s.Normals),
   s.Colors.OrderBy(c=>c.Key).Select(c=>c.Key+c.Value).ToArray(),
   s.SurfaceEntry,s.Surfaces.Select(i=>new object[]{i.Id,i.Name,i.Mode,Surface.Marks(i.Refs),Same_(i.Result)}).ToArray()};
  s.Rest=Json.Write(new object[]{rest,s.Items.Select(i=>new object[]{i.Id,i.Name}).ToArray()});
  s.Key=Json.Write(new object[]{rest,s.Items.Select(i=>new object[]{i.Id,i.Name,i.Shape,i.Frame,i.Box,i.Point,i.Stored,Same_(i.Result),i.Reshaped,Same_(i.Kept)}).ToArray()});
  return s;
 }
 void Push(string label,Shot before){if(before.Key!=Snap().Key)history.Add(label,before);}
 void Record(string label,Action change){
  CommitPending();
  var before=Snap();
  change();
  Push(label,before);
 }
 void Begin(string kind,Func<string> label){
  if(pending!=null&&pendingKind==kind)return;
  CommitPending();
  pending=Snap();pendingKind=kind;pendingLabel=label;
 }
 void CommitPending(){
  if(pending==null)return;
  var before=pending;pending=null;
  Push(pendingLabel(),before);
 }
 void ForgetHistory(){history.Clear();pending=null;}

 bool CanUndo{get{return video!=null&&state!=State.Start&&!Busy&&!Working;}}
 void Undo(bool redo){
  if(!CanUndo)return;
  CommitPending();
  var change=history.Next(redo);
  if(change==null)return;
  if(Missing(change.Shot)){problemTitle=redo?T.Redo:T.Undo;problem=T.UndoMissing;DrawPanel();return;}
  history.Move(redo,Snap());
  Apply(change.Shot);
 }
 // A file the earlier state needs, and that is not the one in use now, was deleted meanwhile.
 bool Missing(Shot s){
  if(project!=null&&new[]{s.CameraEntry,s.ObjectsEntry,s.PeopleEntry,s.SurfaceEntry}.Any(e=>e!=null&&!File.Exists(project.At(e))))return true;
  return s.Depth!=null&&s.Depth!=depth&&!File.Exists(s.Depth.File)||s.Normals!=null&&s.Normals!=normals&&!File.Exists(s.Normals.File);
 }
 void Apply(Shot s){
  // A step that only changes a shape does not save by itself.
  bool shapeOnly=Snap().Rest==s.Rest;
  Play(false);picking=false;screen.Cursor=null;
  colors.Clear();foreach(var c in s.Colors)colors[c.Key]=c.Value;
  items.Clear();
  foreach(var i in s.Items){
   var item=i.Copy();
   // The new name goes back into the work copy of the objects when the project is saved.
   item.Renamed=true;
   if(item.Result!=null)item.Result.Name=item.Name;
   items.Add(item);
  }
  surfaces.Clear();surfaces.AddRange(s.Surfaces.Select(i=>i.Copy()));
  placing=false;placed.Clear();surfaceNote=null;
  track=s.Track;objects=s.Objects;people=s.People;depth=s.Depth;normals=s.Normals;
  nextId=s.NextId;objectWarning=s.ObjectWarning;peopleWarning=s.PeopleWarning;
  rangeA=s.First;rangeB=s.Last;
  if(project!=null){
   project.Surface=s.SurfaceEntry;project.Camera=s.CameraEntry;project.Objects=s.ObjectsEntry;project.People=s.PeopleEntry;project.Depth=s.DepthPath;project.Normals=s.NormalsPath;
   project.Removed.Clear();project.Removed.UnionWith(s.Removed);project.PartsOff.Clear();project.PartsOff.UnionWith(s.PartsOff);
  }
  if(people!=null)foreach(var p in people.Parts)p.On=Array.IndexOf(s.PartsOff,p.Id)<0;
  saved=exportError=problem=objectNote=peopleNote=null;
  foreach(var m in Maps)m.Note=m.Warning=null;
  if(viewed!=null&&viewed.Made==null)viewed=null;
  ShowRange();
  if(project==null)Prefs.Stretch(videoPath,video.Count,rangeA,rangeB);
  Go(Measured?State.Result:State.Ready);
  // Saved as any other change.
  if(project!=null&&!shapeOnly){dirty=true;Save();}
  else foreach(var i in items)i.Renamed=false;
 }

 // ---- the Edit menu ----
 void EditItems(ItemsControl to){
  CommitPending();
  foreach(bool redo in new[]{false,true}){
   bool again=redo;
   var change=history.Next(redo);
   var text=change==null?(redo?T.Redo:T.Undo):string.Format(redo?T.RedoStep:T.UndoStep,change.Label);
   Entry(to,text,()=>Undo(again),change!=null&&CanUndo,redo?"Ctrl+Shift+Z":"Ctrl+Z");
  }
 }
}
