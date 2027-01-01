using System;
using System.IO;
using System.Diagnostics;
using UnityEngine;
using BepInEx;
namespace RecipeViewerNext {
 public sealed partial class Viewer {
  private Process assetProcess;
  private string assetMessage="正在准备本机菜谱资源，请稍候…";
  private bool assetFailed;
  private Font assetFont;
  private static string Arg(string value){return "\""+value.TrimEnd('\\','/')+"\"";}
  private void BeginAssetPreparation(){
   if(assetProcess!=null)return;
   assetFailed=false;assetMessage="首次准备菜谱资源，游戏可继续游玩…";
   try{
    var runtime=Path.Combine(Paths.BepInExRootPath,"RecipeViewer-runtime");
    var python=Path.Combine(runtime,"python.exe");
    var script=Path.Combine(Path.Combine(runtime,"tools"),"prepare_local.py");
    if(!File.Exists(python)||!File.Exists(script))throw new IOException("缺少完整安装包，请重新安装管理器版 ZIP。");
    var arg=Arg(script)+" --game "+Arg(Paths.GameRootPath)+" --output "+Arg(Path.Combine(Paths.ConfigPath,LocalAssets.FolderName));
    assetProcess=Process.Start(new ProcessStartInfo{FileName=python,Arguments=arg,WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true});
    if(assetProcess==null)throw new IOException("无法启动本地素材准备程序");
    Logger.LogInfo("RecipeViewer preparing local assets, no network access.");
   }catch(Exception e){assetFailed=true;assetMessage="菜谱资源准备失败。请检查完整安装包，按 Insert 重试。";Logger.LogWarning(e.Message);}
  }
  private void PollAssetPreparation(){
   if(assetProcess!=null){
    try{
     if(!assetProcess.HasExited)return;
     int result=assetProcess.ExitCode;assetProcess.Dispose();assetProcess=null;
     if(result==0&&TryInitializeAssets())return;
     assetFailed=true;assetMessage="菜谱资源准备失败，按 Insert 重试；详情见本地日志。";
     Logger.LogWarning("RecipeViewer asset preparation exit "+result+". See Overcooked2RecipeViewer-assets.log in config.");
    }catch(Exception e){assetProcess=null;assetFailed=true;assetMessage="菜谱资源准备失败，按 Insert 重试。";Logger.LogWarning(e.Message);}
   }
   if(assetFailed&&Input.GetKeyDown(KeyCode.Insert)){if(!TryInitializeAssets())BeginAssetPreparation();}
  }
  private void DrawAssetPreparation(){
   // Non-interactive status, never capture or block game input.
   if(Event.current.type!=EventType.Repaint)return;
   if(assetFont==null)assetFont=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",16);
   var style=new GUIStyle(GUI.skin.label){font=assetFont,fontSize=16,alignment=TextAnchor.MiddleCenter};
   style.normal.textColor=Color.white;
   float width=Math.Min(Screen.width-20,580);if(width<=0)return;
   var box=new Rect((Screen.width-width)/2,12,width,44);
   GUI.Box(box,"");GUI.Label(box,assetMessage,style);
  }
  private void DisposeAssetPreparation(){
   // Let an already-started, read-only local extraction finish; the worker lock
   // serializes another launch and protects cache replacement across restarts.
   if(assetProcess!=null){assetProcess.Dispose();assetProcess=null;}
   if(assetFont!=null){UnityEngine.Object.Destroy(assetFont);assetFont=null;}
  }
 }
}
