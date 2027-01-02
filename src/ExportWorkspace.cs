using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using BepInEx.Configuration;

namespace RecipeViewerNext {
 public sealed partial class Viewer {
  bool exportOpen,exportBusy,exportDialog;
  bool exportHtml,exportFault,exportManual;string exportManualPath="",overwritePath="";
  string exportTitle="",exportJson,exportStatus="",lastExportPath="";
  ExportAppearance exportStyle;
  List<Recipe> exportRecipes;
  List<int> exportRows;
  NativeTicketLayout exportNative;
  List<NativeTicketLayout.Ticket> exportTickets;
  Dictionary<string,byte[]> exportLiveBytes;
  bool exportIncomplete,exportIsLive;
  Texture2D exportTexture;
  byte[] exportPng;
  List<int> renderedRows;
  ExportAppearance renderedAppearance;
  int exportW,exportH,exportGeneration;
  int exportZoom;Vector2 exportScroll;
  ConfigEntry<string> exportDirectory;
  readonly object exportSync=new object();
  readonly Queue<Action> exportCompletions=new Queue<Action>();
  static readonly string[] ExportZoomNames={"适合屏幕","50%","100%","200%"};
  void InitExport(){exportDirectory=Config.Bind("导出","上次保存目录",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"PNG/HTML 保存对话框默认目录");}
  void CompleteExport(Action done){lock(exportSync)exportCompletions.Enqueue(done);}
  void PumpExport(){
   for(;;){Action action;lock(exportSync){if(exportCompletions.Count==0)return;action=exportCompletions.Dequeue();}
    try{action();}catch(Exception ex){exportBusy=exportDialog=false;exportStatus="导出失败："+ex.Message;Logger.LogWarning(ex);}
   }
  }
  void StartWorker(Action work){
   int gen=exportGeneration;
   ExportWorker.Start(work,ex=>CompleteExport(()=>{if(gen!=exportGeneration)return;exportBusy=exportDialog=false;exportStatus="操作失败："+ex.Message;Logger.LogWarning(ex);}));
  }
  void ClearExportTexture(){if(exportTexture!=null)UnityEngine.Object.Destroy(exportTexture);exportTexture=null;}
  void CloseExport(bool force=false){
   if(exportDialog&&!force)return;exportOpen=false;exportGeneration++;exportBusy=exportDialog=exportFault=exportManual=false;overwritePath="";ClearExportTexture();
   exportPng=null;exportRecipes=null;exportTickets=null;exportLiveBytes=null;exportIncomplete=false;exportIsLive=false;renderedRows=null;exportNative=null;exportStatus="";
  }
  void OpenExport(Level l,int phase,List<Recipe> recipes,float width){
   try{OpenExportCore(l,phase,recipes,width);}
   catch(ExitGUIException){throw;}
   catch(Exception ex){CloseExport(true);Say("无法打开导出："+ex.Message);Logger.LogError("Open export: "+ex);}
  }
  void OpenExportCore(Level l,int phase,List<Recipe> recipes,float width){
   if(recipes==null||recipes.Count==0){Say("暂无可导出的菜谱");return;}
   CancelDrag();GUI.FocusControl(null);CloseExport();
   exportTitle=l.Group+" / "+l.Name+(l.IsHorde?(phase>=0?" · 第 "+(phase+1)+" 波":" · 全部波次"):(phase>=0?" · 阶段 "+(phase+1):" · 全部阶段"));
   exportIsLive=l.Live;exportRecipes=new List<Recipe>();foreach(var r in recipes)exportRecipes.Add(new Recipe{Uid=r.Uid,Name=r.Name,Raw=r.Raw,Score=r.Score});
   exportRows=new List<int>(VisibleRows(recipes,width));exportJson=ResourceText("rv.index.json");
   exportStyle=new ExportAppearance{Original=ticketPng.Value,Title=!ticketPng.Value,Density=CurrentDensity};
   exportHtml=false;exportOpen=true;exportZoom=0;exportScroll=Vector2.zero;lastExportPath="";
   exportNative=OrderLayout();exportTickets=new List<NativeTicketLayout.Ticket>();exportLiveBytes=new Dictionary<string,byte[]>(StringComparer.Ordinal);
   var spritePaths=new Dictionary<int,string>();int captured=0;
   foreach(var r in exportRecipes){
    try{
     if(exportNative==null)throw new IOException("原版布局不可用");
     OrderDefinitionNode node;var tree=l.Live&&Nodes.TryGetValue(r.Key,out node)&&node!=null?node.m_orderGuiDescription:null;
     var ticket=exportNative.Plan(r,tree,true);
     exportTickets.Add(exportNative.Snapshot(ticket,sprite=>{
      string path;int id=sprite.GetInstanceID();if(spritePaths.TryGetValue(id,out path))return path;
      var bytes=CaptureLiveSprite(sprite);captured+=bytes.Length;if(captured>64*1024*1024)throw new IOException("实时图标过多");
      path="live-"+spritePaths.Count+".png";spritePaths[id]=path;exportLiveBytes[path]=bytes;return path;
     }));
    }catch(Exception ex){exportTickets.Add(null);exportIncomplete=true;Logger.LogWarning("原版导出图卡不可用 "+r.Key+": "+ex.Message);}
   }
   if(exportIncomplete)exportStyle.Original=false;
   RenderExport();
  }
  // Snapshot the exact live sprite on Unity's main thread; background PNG rendering
  // only sees immutable managed bytes, never Unity objects or names guessed from cache.
  static byte[] CaptureLiveSprite(Sprite sprite){
   if(sprite==null||sprite.texture==null)throw new IOException("实时图标无纹理");
   if(sprite.packed&&sprite.packingRotation!=SpritePackingRotation.None)throw new IOException("暂不支持旋转打包的实时图标");
   var src=sprite.texture;var rect=sprite.textureRect;
   int x=Mathf.RoundToInt(rect.x),y=Mathf.RoundToInt(rect.y),w=Mathf.RoundToInt(rect.width),h=Mathf.RoundToInt(rect.height);
   if(w<=0||h<=0||x<0||y<0||x+w>src.width||y+h>src.height||(long)w*h>16000000L)throw new IOException("实时图标尺寸不可读取");
   var prior=RenderTexture.active;RenderTexture rt=null;Texture2D outTex=null;
   try{
    rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
    Graphics.Blit(src,rt,new Vector2((float)w/src.width,(float)h/src.height),new Vector2((float)x/src.width,(float)y/src.height));RenderTexture.active=rt;
    outTex=new Texture2D(w,h,TextureFormat.RGBA32,false);outTex.ReadPixels(new Rect(0,0,w,h),0,0,false);outTex.Apply(false,false);
    var bytes=ImageConversion.EncodeToPNG(outTex);if(bytes==null||bytes.Length==0)throw new IOException("实时图标编码失败");return bytes;
   }finally{RenderTexture.active=prior;if(rt!=null)RenderTexture.ReleaseTemporary(rt);if(outTex!=null)UnityEngine.Object.Destroy(outTex);}
  }
  void RenderExport(){
   try{RenderExportCore();}
   catch(ExitGUIException){throw;}
   catch(Exception ex){exportBusy=exportDialog=false;exportPng=null;ClearExportTexture();exportStatus="生成失败："+ex.Message;Logger.LogWarning(ex);}
  }
  void RenderExportCore(){
   if(exportBusy||!exportOpen)return;
   exportBusy=true;exportStatus="正在生成实际导出图片…";exportPng=null;renderedRows=null;
   var style=exportStyle.Copy();var recipes=exportRecipes;var rows=style.Rows(recipes.Count,exportRows);var json=exportJson;
   var native=exportNative;var tickets=exportTickets;var liveBytes=exportLiveBytes;bool incomplete=exportIncomplete;var caption=exportTitle;var gen=++exportGeneration;int max=Math.Min(4096,SystemInfo.maxTextureSize);
   StartWorker(()=>{
    string path=Path.Combine(Path.GetTempPath(),"oc2-export-"+System.Guid.NewGuid().ToString("N")+".png");
    try{
     Func<string,byte[]> bytes=n=>{byte[] b;return liveBytes!=null&&liveBytes.TryGetValue(System.IO.Path.GetFileName(n),out b)?b:ResourceBytes("rv."+n);};
     // Tickets contain only measured bounds and asset names by this point.
     if(style.Original&&!incomplete)PngExport.BuildTickets(path,native,tickets,rows,bytes,style,caption);
     else PngExport.BuildDecoratedTickets(path,native,tickets,recipes,rows,bytes,style,caption);
     var png=File.ReadAllBytes(path);
     var preview=PngExport.PreviewBytes(png,max);
     int w=ExportDocument.Dimension(png,16),h=ExportDocument.Dimension(png,20);
     CompleteExport(()=>{
      if(!exportOpen||gen!=exportGeneration)return;
      ClearExportTexture();var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
      try{
       if(!ImageConversion.LoadImage(tex,preview,true)){exportBusy=false;exportStatus="图片预览加载失败";return;}
       tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;exportTexture=tex;tex=null;
      }finally{if(tex!=null)UnityEngine.Object.Destroy(tex);}
      exportPng=png;exportW=w;exportH=h;renderedRows=rows;renderedAppearance=style;
      exportBusy=false;exportStatus=incomplete?"部分原版图卡暂无法读取，已明确标注":"预览与保存使用同一张图片";
      exportScroll=Vector2.zero;
     });
    }catch(Exception ex){CompleteExport(()=>{if(!exportOpen||gen!=exportGeneration)return;exportBusy=false;ClearExportTexture();exportStatus="生成失败："+ex.Message;Logger.LogWarning(ex);});}
    finally{if(File.Exists(path))try{File.Delete(path);}catch{}}
   });
  }
  void EnableManualSave(){
   exportManual=true;overwritePath="";
   string folder=exportDirectory.Value;
   if(!Directory.Exists(folder))folder=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
   exportManualPath=Path.Combine(folder,ExportDocument.SafeName(exportTitle)+(exportHtml?".html":".png"));
  }
  void SaveManual(){
   if(exportBusy||exportPng==null)return;
   try{
    string path=exportManualPath.Trim();
    if(!Path.IsPathRooted(path))throw new IOException("请输入含盘符的完整保存路径");
    path=Path.GetFullPath(path);
    if(!path.EndsWith(exportHtml?".html":".png",StringComparison.OrdinalIgnoreCase)&&!(exportHtml&&path.EndsWith(".htm",StringComparison.OrdinalIgnoreCase)))throw new IOException("保存路径的文件后缀与格式不一致");
    if(!Directory.Exists(Path.GetDirectoryName(path)))throw new IOException("该目录不存在，请选择已有目录");
    bool existed=File.Exists(path);if(existed&&overwritePath!=path){overwritePath=path;exportStatus="文件已存在；确认覆盖请再次点击保存";return;}
    exportBusy=true;exportStatus="正在保存…";
    var png=exportPng;var recipes=exportRecipes;var rows=renderedRows;var appearance=renderedAppearance;
    string json=exportJson,name=exportTitle;bool details=!exportIsLive&&!exportIncomplete;bool html=exportHtml;int gen=exportGeneration;
    StartWorker(()=>{
     ExportDocument.Save(path,html?ExportDocument.Html(name,recipes,rows,json,png,appearance,details):png,existed);
     CompleteExport(()=>{if(!exportOpen||gen!=exportGeneration)return;exportBusy=false;exportManual=false;overwritePath="";
      lastExportPath=path;exportStatus="保存成功："+Path.GetFileName(path);exportDirectory.Value=Path.GetDirectoryName(path);});
    });
   }catch(Exception ex){exportBusy=false;exportStatus="保存失败："+ex.Message;Logger.LogWarning(ex);}
  }
  void SaveExport(){
   if(exportBusy||exportPng==null)return;
   if(exportManual){SaveManual();return;}
   exportBusy=exportDialog=true;exportStatus="请选择保存位置…";
   var png=exportPng;var recipes=exportRecipes;var rows=renderedRows;var appearance=renderedAppearance;
   string json=exportJson,name=exportTitle,folder=exportDirectory.Value;bool details=!exportIsLive&&!exportIncomplete;
   bool html=exportHtml;IntPtr owner=ExportWindows.Owner();int gen=exportGeneration;
   StartWorker(()=>{
    string path;
    try{path=ExportWindows.ChooseSave(owner,folder,ExportDocument.SafeName(name)+(html?".html":".png"),html);}
    catch(Exception ex){CompleteExport(()=>{if(!exportOpen||gen!=exportGeneration)return;exportBusy=exportDialog=false;EnableManualSave();exportStatus="系统保存窗口不可用，请直接输入路径："+ex.Message;Logger.LogWarning(ex);});return;}
    if(path!=null){
     byte[] content=html?ExportDocument.Html(name,recipes,rows,json,png,appearance,details):png;
     ExportDocument.Save(path,content);
    }
    CompleteExport(()=>{
     exportBusy=exportDialog=false;
     if(!exportOpen||gen!=exportGeneration)return;
     if(path==null){exportStatus="已取消，未写入文件";return;}
     lastExportPath=path;exportStatus="保存成功："+Path.GetFileName(path);exportDirectory.Value=Path.GetDirectoryName(path);
    });
   });
  }
  void CopyExport(){
   if(exportBusy||exportPng==null)return;
   exportBusy=true;exportStatus="正在复制图片…";int gen=exportGeneration;
   var png=exportPng;var owner=ExportWindows.Owner();
   StartWorker(()=>{
    var dib=PngExport.ClipboardDib(png);ExportWindows.CopyImage(owner,png,dib);
    CompleteExport(()=>{if(exportOpen&&gen==exportGeneration){exportBusy=false;exportStatus="图片已复制，可直接粘贴到聊天或图像软件";}});
   });
  }
  void OpenExportPath(bool folder){
   try{ExportWindows.Open(folder?Path.GetDirectoryName(lastExportPath):lastExportPath);}
   catch(Exception ex){exportStatus="打开失败："+ex.Message;}
  }
  void DrawExportSafe(float w,float h){
   bool enabled=GUI.enabled;
   try{
    if(!exportFault)DrawExport(w,h);
    else{
     Fill(new Rect(0,0,w,h),shell);
     GUI.Label(new Rect(24,20,w-160,40),"导出预览",title);
     GUI.Label(new Rect(24,80,w-48,35),FitText(exportStatus,body,w-48),body);
     GUI.Label(new Rect(24,120,w-48,35),"菜谱与布局已保留，可返回查看器重试。",small);
     GUI.enabled=enabled&&!exportDialog;
     if(GUI.Button(new Rect(w-132,20,108,34),"返回 ‹",button))CloseExport();
    }
   }catch(ExitGUIException){throw;}
   catch(Exception ex){
    // Never route an exporter-specific GUI failure to the main board close guard.
    exportFault=true;exportStatus="导出界面错误："+ex.Message;Logger.LogError("Export GUI: "+ex);
    if(!exportDialog){exportGeneration++;exportBusy=false;exportPng=null;ClearExportTexture();}
   }finally{GUI.enabled=enabled;}
  }
  void DrawExport(float w,float h){
   Fill(new Rect(0,0,w,h),shell);Fill(new Rect(0,0,w,4),accent);
   GUI.Label(new Rect(24,12,w-180,35),"导出预览",title);
   GUI.Label(new Rect(24,50,w-150,30),FitText(exportTitle+"  ·  "+exportRecipes.Count+" 道  ·  当前完整菜谱及分行",body,w-150),body);
   bool old=GUI.enabled;
   GUI.enabled=old&&!exportDialog;
   if(GUI.Button(new Rect(w-132,15,108,34),"返回 ‹",button))CloseExport();
   GUI.enabled=old;if(!exportOpen)return;
   Fill(new Rect(24,85,w-48,1),line);
   float sidebar=254;var controls=new Rect(24,96,sidebar,h-116);
   Fill(controls,panel);
   float x=controls.x+14,y=controls.y+10,cw=sidebar-28;
   GUI.Label(new Rect(x,y,cw,25),"导出格式",sub);y+=31;
   GUI.enabled=old&&!exportBusy;
   if(GUI.Button(new Rect(x,y,107,32),"PNG 图片",!exportHtml?active:button)){exportHtml=false;if(exportManual)EnableManualSave();}
   if(GUI.Button(new Rect(x+115,y,109,32),"HTML 网页",exportHtml?active:button)){exportHtml=true;if(exportManual)EnableManualSave();}
   y+=43;GUI.Label(new Rect(x,y,cw,24),"菜单样式",sub);y+=28;
   GUI.enabled=old&&!exportBusy&&exportTickets!=null&&!exportIncomplete;
   if(GUI.Button(new Rect(x,y,107,32),"原版订单",exportStyle.Original?active:button)&&!exportStyle.Original&&!exportIncomplete){exportStyle.Original=true;exportStyle.Title=false;RenderExport();}
   GUI.enabled=old&&!exportBusy;
   if(GUI.Button(new Rect(x+115,y,109,32),"详细图卡",!exportStyle.Original?active:button)&&exportStyle.Original){exportStyle.Original=false;exportStyle.Title=true;RenderExport();}
   y+=43;GUI.Label(new Rect(x,y,cw,24),"图片背景",sub);y+=28;
   for(int i=0;i<ExportAppearance.Names.Length;i++){
    Rect r=new Rect(x+(i%2)*114,y+(i/2)*34,108,30);
    if(GUI.Button(r,ExportAppearance.Names[i],i==exportStyle.Palette?active:button)&&i!=exportStyle.Palette){exportStyle.Palette=i;RenderExport();}
   }
   y+=108;
   GUI.Label(new Rect(x,y,cw,24),"分行与清晰度",sub);y+=28;
   if(GUI.Button(new Rect(x,y,cw,31),exportStyle.Columns==0?"使用当前分行  ›":"每行 "+exportStyle.Columns+" 张  ›",button)){
    exportStyle.Columns=exportStyle.Columns==0?Math.Min(4,exportRecipes.Count):0;RenderExport();
   }
   y+=36;
   GUI.enabled=old&&!exportBusy;
   if(GUI.Button(new Rect(x,y,33,30),"−",button)){exportStyle.Columns=Math.Max(1,(exportStyle.Columns==0?exportRows[0]:exportStyle.Columns)-1);RenderExport();}
   GUI.Label(new Rect(x+36,y,cw-72,30),exportStyle.Columns==0?"当前布局":exportStyle.Columns+" 张 / 行",center);
   if(GUI.Button(new Rect(x+cw-33,y,33,30),"+",button)){exportStyle.Columns=Math.Min(exportRecipes.Count,(exportStyle.Columns==0?exportRows[0]:exportStyle.Columns)+1);RenderExport();}
   y+=35;
   if(GUI.Button(new Rect(x,y,107,30),exportStyle.Title?"标题：开启":"标题：隐藏",button)){exportStyle.Title=!exportStyle.Title;RenderExport();}
   if(GUI.Button(new Rect(x+115,y,109,30),exportStyle.Resolution==2?"高清 2×":"标准 1×",button)){exportStyle.Resolution=exportStyle.Resolution==2?1:2;RenderExport();}
   y+=35;
   if(!exportStyle.Original&&GUI.Button(new Rect(x,y,cw,30),"密度 · "+DensityNames[(int)exportStyle.Density],button)){exportStyle.Density=(Density)(((int)exportStyle.Density+1)%3);RenderExport();}
   GUI.enabled=old&&!exportDialog;
   if(GUI.Button(new Rect(x,controls.yMax-42,cw,30),"打开旧版导出目录",button)){
    try{ExportWindows.Open(Path.Combine(BepInEx.Paths.ConfigPath,"Overcooked2RecipeViewer-exports"));}
    catch(Exception ex){exportStatus="旧版导出目录不可用："+ex.Message;}
   }
   GUI.enabled=old;
   // All primary actions live in the right-pane header/footer, keeping the
   // sidebar usable at 1280×720 and below.
   float rx=controls.xMax+20,rw=w-rx-24;
   GUI.Label(new Rect(rx,97,rw-190,30),exportPng!=null?exportW+" × "+exportH+" px   ·   "+(exportPng.Length/1024)+" KB":exportBusy?"正在生成…":"等待预览",body);
   if(GUI.Button(new Rect(rx+rw-155,97,155,31),ExportZoomNames[exportZoom]+"  ›",button)){exportZoom=(exportZoom+1)%ExportZoomNames.Length;exportScroll=Vector2.zero;}
   float bottom=h-116;
   var view=new Rect(rx,136,rw,Math.Max(40,bottom-136));
   Fill(view,Color.Lerp(shell,panel,.55f));
   if(exportTexture!=null){
    float scale=exportZoom==0?Mathf.Min((view.width-36)/exportW,(view.height-36)/exportH):exportZoom==1?.5f:exportZoom==2?1f:2f;
    scale=Math.Max(.005f,scale);
    float iw=exportW*scale,ih=exportH*scale;
    float sw=Math.Max(view.width-20,iw+28),sh=Math.Max(view.height-20,ih+28);
    exportScroll=GUI.BeginScrollView(view,exportScroll,new Rect(0,0,sw,sh));
    try{
     Rect imageRect=new Rect((sw-iw)/2,(sh-ih)/2,iw,ih);
     // Checkerboard only represents transparency; it is not exported.
     if(renderedAppearance!=null&&renderedAppearance.Background==null){
      const float tile=14;Fill(imageRect,Hex("#F8F7F4"));
      int minX=Math.Max(0,(int)((exportScroll.x-imageRect.x)/tile)),maxX=Math.Min((int)Math.Ceiling(iw/tile),(int)((exportScroll.x+view.width-imageRect.x)/tile)+2);
      int minY=Math.Max(0,(int)((exportScroll.y-imageRect.y)/tile)),maxY=Math.Min((int)Math.Ceiling(ih/tile),(int)((exportScroll.y+view.height-imageRect.y)/tile)+2);
      for(int cy=minY;cy<maxY;cy++)for(int cx=minX;cx<maxX;cx++)if((cx+cy)%2==0)Fill(new Rect(imageRect.x+cx*tile,imageRect.y+cy*tile,Math.Min(tile,iw-cx*tile),Math.Min(tile,ih-cy*tile)),Hex("#DCE0DF"));
     }
     GUI.DrawTexture(imageRect,exportTexture,ScaleMode.StretchToFill,true);
    }finally{GUI.EndScrollView();}
   }else GUI.Label(new Rect(view.x+10,view.y+view.height/2-20,view.width-20,40),exportBusy?"正在渲染预览…":exportStatus,center);
   Fill(new Rect(rx,bottom+8,rw,1),line);
   GUI.Label(new Rect(rx,bottom+12,rw,24),FitText(exportStatus,small,rw),small);
   if(exportManual){
    GUI.enabled=old&&!exportBusy;
    string path=GUI.TextField(new Rect(rx,bottom+37,rw-90,28),exportManualPath,input);
    if(path!=exportManualPath){exportManualPath=path;overwritePath="";}
    if(GUI.Button(new Rect(rx+rw-84,bottom+37,84,28),"取消输入",button)){exportManual=false;overwritePath="";}
    GUI.enabled=old;
   }else if(!string.IsNullOrEmpty(lastExportPath)){
    GUI.SetNextControlName("exportPath");GUI.TextField(new Rect(rx,bottom+37,rw-240,28),lastExportPath,input);
    if(GUI.Button(new Rect(rx+rw-234,bottom+37,76,28),"复制路径",button)){GUIUtility.systemCopyBuffer=lastExportPath;exportStatus="路径已复制";}
    if(GUI.Button(new Rect(rx+rw-154,bottom+37,76,28),"打开文件",button))OpenExportPath(false);
    if(GUI.Button(new Rect(rx+rw-74,bottom+37,74,28),"打开目录",button))OpenExportPath(true);
   }else GUI.Label(new Rect(rx,bottom+37,rw,28),exportHtml?"离线 HTML 以当前预览图片展示，展开可查看菜谱详情":"请选择保存位置；图片可直接复制到剪贴板",small);
   GUI.enabled=old&&!exportBusy&&exportPng!=null;
   if(GUI.Button(new Rect(rx,bottom+71,150,34),"复制图片",button))CopyExport();
   if(GUI.Button(new Rect(rx+158,bottom+71,116,34),exportManual?"系统对话框":"手动路径",button)){if(exportManual){exportManual=false;overwritePath="";}else EnableManualSave();}
   if(GUI.Button(new Rect(rx+rw-186,bottom+71,186,34),exportManual?"保存到输入路径":exportHtml?"另存 HTML …":"另存 PNG …",active))SaveExport();
   GUI.enabled=old;
  }
 }
}
