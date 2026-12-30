using System;
using System.Windows;
// A long job other than the camera and the objects (people, depth map, download), with progress and cancel.
public partial class Studio {
 // jobStop ends the work, jobClean waits for it and removes what it left behind. Null while nothing runs.
 Action jobStop,jobClean;
 State jobFrom;
 string jobTitle,jobNote,jobWarning,jobOf,jobCancel,jobQuestion;
 // Share of the current step, or negative where nothing is counted.
 double jobPercent;
 // key: the layer the job is about, "people", "surfaces", "depth" or "normals".
 void StartJob(string key,string title,string note,string cancel,string question,Action stop,Action clean){
  jobFrom=state;jobTitle=title;jobNote=note;jobCancel=cancel;jobQuestion=question;jobStop=stop;jobClean=clean;
  jobWarning=jobOf=null;jobPercent=-1;selected=key;exportTab=false;placing=false;
  Go(State.Job);
 }
 // The panel goes back to where it was; the caller may then go elsewhere.
 void EndJob(){jobStop=jobClean=null;}
 void ShowJob(){
  if(bar==null||state!=State.Job)return;
  bool counted=jobPercent>=0;
  bar.IsIndeterminate=!counted;
  if(counted)bar.Value=Math.Min(100,jobPercent);
  percent.Text=counted?(int)bar.Value+"%":T.Preparing;
  jobSteps.Children.Clear();
  if(counted&&jobOf!=null)Say(jobSteps,jobOf,Theme.White,10);
  Say(jobSteps,jobNote,null,counted&&jobOf!=null?4:10);
  if(jobWarning!=null)Say(jobSteps,jobWarning,Theme.Warn,10);
 }
}
