using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Diagnostics;
namespace RecipeViewerNext {
 internal static class ExportWindows {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct OpenFileName {
   public int Size;public IntPtr Owner,Instance,Filter,CustomFilter;
   public int MaxCustomFilter,FilterIndex;public IntPtr File;public int MaxFile;public IntPtr FileTitle;
   public int MaxFileTitle;public string InitialDir,Title;public int Flags;public short FileOffset,FileExtension;
   public string DefExt;public IntPtr CustData,Hook,Template,Reserved;public int Reserved2,FlagsEx;
  }
  [DllImport("comdlg32.dll",CharSet=CharSet.Unicode,EntryPoint="GetSaveFileNameW",SetLastError=true)]
  static extern bool GetSaveFileName(ref OpenFileName ofn);
  [DllImport("comdlg32.dll")] static extern uint CommDlgExtendedError();
  [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved,uint flags);
  [DllImport("ole32.dll")] static extern void CoUninitialize();
  [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
  [DllImport("user32.dll",SetLastError=true)] static extern bool OpenClipboard(IntPtr owner);
  [DllImport("user32.dll",SetLastError=true)] static extern bool EmptyClipboard();
  [DllImport("user32.dll",SetLastError=true)] static extern bool CloseClipboard();
  [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetClipboardData(uint format,IntPtr mem);
  [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint RegisterClipboardFormat(string name);
  [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
  [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr GlobalLock(IntPtr memory);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalUnlock(IntPtr memory);
  [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr GlobalFree(IntPtr memory);
  internal static IntPtr Owner(){var h=GetActiveWindow();if(h==IntPtr.Zero){using(var p=Process.GetCurrentProcess())h=p.MainWindowHandle;}return h;}
  // Initialize COM on the raw native worker only for the Windows dialog.
  // Avoid Thread.SetApartmentState entirely: it is not supported by game Mono.
  internal static T WithDialogApartment<T>(Func<bool,T> action){
   int result=CoInitializeEx(IntPtr.Zero,2);
   // A runtime may have preinitialized the worker as MTA. The legacy
   // Win32 dialog can be attempted without changing that apartment.
   if(result<0)return action(false);
   try{return action(true);}finally{CoUninitialize();}
  }
  internal static string ChooseSave(IntPtr owner,string directory,string suggested,bool html){
   return WithDialogApartment(sta=>ChooseSaveCore(owner,directory,suggested,html,sta));
  }
  static string ChooseSaveCore(IntPtr owner,string directory,string suggested,bool html,bool sta){
   const int capacity=32768;
   IntPtr buffer=IntPtr.Zero,filter=IntPtr.Zero;
   try{
    buffer=Marshal.AllocHGlobal(capacity*2);
    var zero=new byte[capacity*2];byte[] name=Encoding.Unicode.GetBytes(suggested);
    Array.Copy(name,zero,Math.Min(name.Length,zero.Length-2));Marshal.Copy(zero,0,buffer,zero.Length);
    filter=Marshal.StringToHGlobalUni(html?"HTML 网页 (*.html)\0*.html\0\0":"PNG 图片 (*.png)\0*.png\0\0");
    var data=new OpenFileName{Size=Marshal.SizeOf(typeof(OpenFileName)),Owner=owner,Filter=filter,FilterIndex=1,
      File=buffer,MaxFile=capacity,InitialDir=Directory.Exists(directory)?directory:null,
      Title=html?"导出菜谱 HTML":"导出菜谱 PNG",DefExt=html?"html":"png",
      Flags=(sta?(0x00080000|0x00800000):0)|0x00000800|0x00000002|0x00000008|0x00000004};
    if(!GetSaveFileName(ref data)){
     uint code=CommDlgExtendedError();if(code!=0)throw new IOException("保存对话框错误 0x"+code.ToString("X"));return null;
    }
    string path=Marshal.PtrToStringUni(buffer);
    if(!path.EndsWith(html?".html":".png",StringComparison.OrdinalIgnoreCase)&&!(html&&path.EndsWith(".htm",StringComparison.OrdinalIgnoreCase)))throw new IOException("文件后缀与导出格式不符");
    return path;
   }finally{if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);if(filter!=IntPtr.Zero)Marshal.FreeHGlobal(filter);}
  }
  static IntPtr Allocate(byte[] bytes){
   var mem=GlobalAlloc(2,new UIntPtr((uint)bytes.Length));if(mem==IntPtr.Zero)throw new Win32Exception();
   var ptr=GlobalLock(mem);if(ptr==IntPtr.Zero){GlobalFree(mem);throw new Win32Exception();}
   try{Marshal.Copy(bytes,0,ptr,bytes.Length);}finally{GlobalUnlock(mem);}return mem;
  }
  // Supply both a PNG format (preserves transparency) and an ordinary DIB
  // for programs that don't recognize PNG. Never send a filesystem path as image.
  internal static void CopyImage(IntPtr owner,byte[] png,byte[] dib){
   if(owner==IntPtr.Zero)throw new IOException("找不到游戏窗口，无法打开系统剪贴板");
   uint pngFormat=RegisterClipboardFormat("PNG");
   if(pngFormat==0)throw new Win32Exception();
   IntPtr p=IntPtr.Zero,d=IntPtr.Zero;bool opened=false;
   try{
    p=Allocate(png);d=Allocate(dib);
    if(!OpenClipboard(owner))throw new IOException("剪贴板正被其他程序占用，请重试");
    opened=true;
    if(!EmptyClipboard())throw new Win32Exception();
    if(SetClipboardData(pngFormat,p)==IntPtr.Zero)throw new Win32Exception();p=IntPtr.Zero;
    if(SetClipboardData(17,d)!=IntPtr.Zero)d=IntPtr.Zero;
    // PNG successfully set even if a legacy format is unavailable.
   }finally{if(opened)CloseClipboard();if(p!=IntPtr.Zero)GlobalFree(p);if(d!=IntPtr.Zero)GlobalFree(d);}
  }
  internal static void Open(string path){
   if(!File.Exists(path)&&!Directory.Exists(path))throw new IOException("文件或文件夹已不存在："+path);
   var info=new ProcessStartInfo(path);info.UseShellExecute=true;using(var p=Process.Start(info)){}
  }
 }
}
