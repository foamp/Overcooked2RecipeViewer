using System;
using System.Threading;
namespace RecipeViewerNext {
 // Unity 2017's embedded Mono can throw when managed apartment APIs are used.
 // GDI+ rendering and native clipboard formats do not require an STA. Only
 // the Windows save dialog initializes COM natively on its own worker.
 internal static class ExportWorker {
  static void Launch(ThreadStart run){var thread=new Thread(run);thread.IsBackground=true;thread.Start();}
  internal static void Start(Action work,Action<Exception> failed,Action<ThreadStart> launcher=null){
   try{(launcher??Launch)(()=>{try{work();}catch(Exception ex){failed(ex);}});}
   catch(Exception ex){failed(ex);}
  }
 }
}
