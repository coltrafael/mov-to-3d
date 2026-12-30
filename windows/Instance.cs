using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using Microsoft.Win32.SafeHandles;
// One window per user: a second start hands its file to the first one, through a named pipe, and leaves.
static class Instance {
 [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int how);
 [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out int id);
 static SecurityIdentifier User{get{using(var id=WindowsIdentity.GetCurrent())return id.User;}}
 static string Name{get{
  var name="MOV3D-"+User.Value+"-"+Process.GetCurrentProcess().SessionId;
#if TEST
  name+="-test-"+((uint)Recents.Folder.ToLowerInvariant().GetHashCode()).ToString("x");
#endif
  return name;
 }}

 // The mutex when this process is to open the window; null when another one took the file.
 public static Mutex Claim(string path){
  var mutex=new Mutex(false,@"Local\"+Name);
  var clock=Stopwatch.StartNew();
  for(;;){
   try{if(mutex.WaitOne(0))return mutex;}catch(AbandonedMutexException){return mutex;}
   // The other one may be starting (no pipe yet) or closing (says "wait"): try again until one of us stays.
   var answer=Send(path);
   if(answer=="wait")clock.Restart();
   else if(answer!=null)return null;
   if(clock.Elapsed.TotalSeconds>30){MessageBox.Show(T.AlreadyOpen,T.App);return null;}
   Thread.Sleep(100);
  }
 }
 static string Send(string path){
  try{
   using(var pipe=new NamedPipeClientStream(".",Name,PipeDirection.InOut,PipeOptions.Asynchronous)){
    pipe.Connect(300);
    // Nothing is handed to a pipe somebody else made.
    if(!User.Equals(pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))return null;
    int id;
    if(GetNamedPipeServerProcessId(pipe.SafePipeHandle,out id))AllowSetForegroundWindow(id);
    Write(pipe,path??"");
    return Read(pipe);
   }
  }catch(Exception){return null;}
 }
 static void Write(PipeStream pipe,string line){
  var bytes=Encoding.UTF8.GetBytes(line+"\n");
  pipe.Write(bytes,0,bytes.Length);pipe.Flush();
 }
 // One line, short and in time.
 static string Read(PipeStream pipe){
  var all=new MemoryStream();var one=new byte[1];
  while(all.Length<100000){
   var next=pipe.ReadAsync(one,0,1);
   if(!next.Wait(3000)||next.Result==0)return null;
   if(one[0]=='\n')return Encoding.UTF8.GetString(all.ToArray());
   all.WriteByte(one[0]);
  }
  return null;
 }
 // Nothing, or the full path of a file that exists.
 public static bool Valid(string path){
  if(path==null||path.Length>32000)return false;
  if(path.Length==0)return true;
  return path.IndexOfAny(Path.GetInvalidPathChars())<0&&Regex.IsMatch(path,@"^([A-Za-z]:\\|\\\\[^\\.?])")&&File.Exists(path);
 }
 public static void Listen(Func<string,string> handle){
  var user=User;var name=Name;
  new Thread(()=>{
   for(;;)try{
    var security=new PipeSecurity();
    security.SetOwner(user);
    security.AddAccessRule(new PipeAccessRule(user,PipeAccessRights.FullControl,AccessControlType.Allow));
    using(var pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,security)){
     pipe.WaitForConnection();
     var path=Read(pipe);
     Write(pipe,Valid(path)?handle(path):"no");
     pipe.WaitForPipeDrain();
    }
   }catch(Exception){Thread.Sleep(100);}
  }){IsBackground=true}.Start();
 }
 // Brings the window, or the dialog open over it, to the front.
 public static void Front(IntPtr window){
  if(IsIconic(window))ShowWindow(window,9);
  SetForegroundWindow(GetLastActivePopup(window));
 }
}
