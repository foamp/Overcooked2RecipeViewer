using System;
using System.IO;
using System.Threading;
using UnityEngine;
using BepInEx;
using RecipeViewerNext.Extraction;
namespace RecipeViewerNext {
 public sealed partial class Viewer {
  private Thread assetThread;
  private volatile string assetMessage="正在准备本机菜谱资源，请稍候…";
  private volatile bool assetDone,assetFailed;
  private volatile string assetError;
  private Font assetFont;
  private bool CurrentAssetCache(){return ManagedAssetCache.Current(Paths.GameRootPath,Path.Combine(Paths.ConfigPath,LocalAssets.FolderName));}
  private void BeginAssetPreparation(){
   if(assetThread!=null)return;
   assetFailed=false;assetDone=false;assetError=null;assetMessage="首次准备菜谱资源，游戏可继续游玩…";
   string game=Paths.GameRootPath, output=Path.Combine(Paths.ConfigPath,LocalAssets.FolderName);
   try{
    assetThread=new Thread(delegate(){try{ManagedAssetCache.Prepare(game,output,delegate(string step){assetMessage="正在准备本机菜谱资源，游戏可继续游玩…";});}catch(Exception e){assetError=e.Message;}finally{assetDone=true;}});
    assetThread.IsBackground=true;assetThread.Name="RecipeViewer local asset extraction";assetThread.Start();Logger.LogInfo("RecipeViewer extracting local assets in a managed background thread.");
   }catch(Exception e){assetThread=null;assetFailed=true;assetMessage="菜谱资源准备失败，按 Insert 重试。";Logger.LogWarning(e.Message);}
  }
  private void PollAssetPreparation(){
   if(assetThread!=null&&assetDone){
    assetThread=null;
    if(assetError==null&&TryInitializeAssets())return;
    Logger.LogWarning("RecipeViewer asset preparation failed: "+assetError+". See Overcooked2RecipeViewer-assets.log in config.");
    // A failed upgrade never discards an intact previous cache.
    if(TryInitializeAssets()){Logger.LogWarning("Using the previous intact recipe cache; restart to retry regeneration.");return;}
    assetFailed=true;assetMessage="菜谱资源准备失败，按 Insert 重试；详情见本地日志。";
   }
   if(assetFailed&&Input.GetKeyDown(KeyCode.Insert))BeginAssetPreparation();
  }
  private void DrawAssetPreparation(){
   if(Event.current.type!=EventType.Repaint)return;
   if(assetFont==null)assetFont=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",16);
   var style=new GUIStyle(GUI.skin.label){font=assetFont,fontSize=16,alignment=TextAnchor.MiddleCenter};style.normal.textColor=Color.white;
   float width=Math.Min(Screen.width-20,580);if(width<=0)return;var box=new Rect((Screen.width-width)/2,12,width,44);GUI.Box(box,"");GUI.Label(box,assetMessage,style);
  }
  private void DisposeAssetPreparation(){
   // Background thread may finish naturally; no external process, no game writes.
   if(assetFont!=null){UnityEngine.Object.Destroy(assetFont);assetFont=null;}
  }
 }
}
