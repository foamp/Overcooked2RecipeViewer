using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace RecipeViewerNext {
 public sealed partial class Viewer {
  private bool focusMode;private RowStore rowStore;private SortMode sortMode=SortMode.Category;private string orderScope="";private Density CurrentDensity{get{return (Density)Math.Max(0,Math.Min(2,densitySetting==null?0:densitySetting.Value));}}private static readonly string[] DensityNames={"紧凑","舒适","大图"};private bool rowMode;private int rowNameIndex,oldLayoutIndex;private string rowName="";private RecipeSort sorter;private int tab,selectedPhase=-1,historyPage,historyTeam=int.MinValue;
  private Level selected; private Match selectedMatch; private bool liveHistory,historyLoaded,favOnly;
  private string levelQuery="",historyQuery="",notice="";
  private float noticeUntil;
  private Vector2 sideScroll,gridScroll;
  private List<string> historyFiles=new List<string>();private List<Match> historyPageItems=new List<Match>();
  private Font chinese; private Texture2D pixel,normalTex,hoverTex,activeTex,inputTex,cardTex;
  private GUIStyle quiet,quietSelected,nav,navSelected,onAccent,title,sub,body,small,button,active,input,cardStyle,center,mini,levelButton,levelSelected,cardTitle,cardScore,category;
  private Color shell=Hex(Design.Shell),panel=Hex(Design.Panel),line=Hex(Design.Line),mint=Hex(Design.Accent),white=Hex(Design.Ink),muted=Hex(Design.Muted),accent=Hex(Design.Accent),paper=Hex(Design.Paper),lightAccent=Hex(Design.LightAccent);
  internal static Color Hex(string v){int n=Convert.ToInt32(v.Substring(1),16);return new Color(((n>>16)&255)/255f,((n>>8)&255)/255f,(n&255)/255f,1);}
  private void PrepareUi(){if(catalog==null)catalog=new Catalog();if(selected==null&&catalog.Levels.Count>0)selected=catalog.Levels[0];}
  private Texture2D Solid(Color c){var t=new Texture2D(1,1);t.SetPixel(0,0,c);t.Apply();return t;}
  private Texture2D Rounded(Color color,Color border,int radius){const int size=32;var t=new Texture2D(size,size,TextureFormat.RGBA32,false);var pixels=new Color32[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++){float xx=Mathf.Min(x+.5f,size-x-.5f),yy=Mathf.Min(y+.5f,size-y-.5f);float inset=Mathf.Min(xx,yy);if(xx<radius&&yy<radius){float dx=radius-xx,dy=radius-yy;inset=radius-Mathf.Sqrt(dx*dx+dy*dy);}float a=Mathf.Clamp01(inset+.5f);Color c=inset<1.2f?border:color;c.a*=a;pixels[y*size+x]=c;}t.SetPixels32(pixels);t.Apply(false,true);t.wrapMode=TextureWrapMode.Clamp;return t;}
  private GUIStyle Label(int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft){var a=new GUIStyle(GUI.skin.label);a.font=chinese;a.fontSize=size;a.normal.textColor=color;a.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;a.alignment=align;a.clipping=TextClipping.Clip;a.wordWrap=false;a.padding=new RectOffset(0,0,0,0);a.contentOffset=Vector2.zero;return a;}
  private string styledTheme="";
  private void SetColors(string theme){
   shell=Hex(Design.Shell);panel=Hex(Design.Panel);line=Hex(Design.Line);mint=Hex(Design.Accent);white=Hex(Design.Ink);muted=Hex(Design.Muted);accent=Hex(Design.Accent);paper=Hex(Design.Paper);lightAccent=Hex(Design.LightAccent);
   if(theme=="Kitchen"){shell=Hex("#253238");panel=Hex("#33454A");line=Hex("#55696E");mint=Hex("#E5AE69");white=Hex("#FFF1DC");muted=Hex("#C7CFCE");accent=Hex("#9A632D");paper=Hex("#36484E");lightAccent=Hex("#59472E");}
   if(theme=="Ocean"){shell=Hex("#143B4A");panel=Hex("#1F4E60");line=Hex("#4D7482");mint=Hex("#9EDFE8");white=Hex("#F2FCFF");muted=Hex("#B7D7DE");accent=Hex("#276D83");paper=Hex("#225267");lightAccent=Hex("#386C7E");}
   if(theme=="Charcoal"){shell=Hex("#222529");panel=Hex("#30363C");line=Hex("#505963");mint=Hex("#C5DDEE");white=Hex("#F0F5F7");muted=Hex("#C1CBD3");accent=Hex("#435F75");paper=Hex("#353E46");lightAccent=Hex("#4C5D6B");}
  }
  private void Styles(){
   string theme=modernTheme==null?"Cream":modernTheme.Value;if(styledTheme!=theme){DestroyUi();pixel=normalTex=hoverTex=activeTex=inputTex=cardTex=null;chinese=null;styledTheme=theme;SetColors(theme);}
   if(pixel!=null)return;try{chinese=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},18);}catch{}
   pixel=Solid(Color.white);normalTex=Rounded(paper,line,6);hoverTex=Rounded(Color.Lerp(paper,accent,.2f),line,6);activeTex=Rounded(accent,accent,6);inputTex=Rounded(paper,line,6);cardTex=Rounded(paper,line,8);
   onAccent=Label(13,Color.white,true,TextAnchor.MiddleCenter);title=Label(24,white,true);sub=Label(17,white,true);body=Label(14,white);small=Label(12,muted);center=Label(13,white,true,TextAnchor.MiddleCenter);center.wordWrap=true;mini=Label(12,muted,false,TextAnchor.MiddleCenter);cardTitle=Label(17,white,true);cardTitle.wordWrap=false;cardScore=Label(12,mint,true,TextAnchor.MiddleCenter);category=Label(12,muted,true);
   button=new GUIStyle(GUI.skin.button);button.font=chinese;button.wordWrap=false;button.clipping=TextClipping.Clip;button.padding=new RectOffset(4,4,0,0);button.fontSize=14;button.alignment=TextAnchor.MiddleCenter;button.normal.background=normalTex;button.hover.background=hoverTex;button.active.background=activeTex;button.normal.textColor=white;button.hover.textColor=mint;button.active.textColor=Color.white;button.border=new RectOffset(8,8,8,8);
   active=new GUIStyle(button);active.normal.background=activeTex;active.normal.textColor=Color.white;active.hover.textColor=Color.white;active.hover.background=activeTex;active.fontStyle=FontStyle.Bold;
   quiet=new GUIStyle(button);quiet.normal.background=null;quiet.normal.textColor=white;quiet.hover.textColor=white;quiet.active.textColor=Color.white;
   quietSelected=new GUIStyle(quiet);quietSelected.normal.background=hoverTex;quietSelected.normal.textColor=white;quietSelected.fontStyle=FontStyle.Bold;
   nav=new GUIStyle(quiet);nav.normal.textColor=muted;navSelected=new GUIStyle(nav);navSelected.normal.textColor=white;navSelected.fontStyle=FontStyle.Bold;
   cardStyle=new GUIStyle(button);cardStyle.normal.background=cardTex;cardStyle.hover.background=cardTex;cardStyle.active.background=cardTex;cardStyle.border=new RectOffset(10,10,10,10);
   levelButton=new GUIStyle(quiet);levelButton.alignment=TextAnchor.MiddleLeft;levelButton.padding=new RectOffset(9,7,3,3);levelSelected=new GUIStyle(quietSelected);levelSelected.alignment=TextAnchor.MiddleLeft;levelSelected.padding=levelButton.padding;
   input=new GUIStyle(GUI.skin.textField);input.font=chinese;input.alignment=TextAnchor.MiddleLeft;input.fontSize=14;input.normal.background=inputTex;input.focused.background=inputTex;input.normal.textColor=white;input.focused.textColor=white;input.padding=new RectOffset(9,8,1,1);input.border=new RectOffset(8,8,8,8);
  }
  private void DestroyUi(){foreach(var t in new[]{pixel,normalTex,hoverTex,activeTex,inputTex,cardTex})if(t!=null)UnityEngine.Object.Destroy(t);if(chinese!=null)UnityEngine.Object.Destroy(chinese);}
  private void Fill(Rect r,Color c){var prev=GUI.color;GUI.color=c;GUI.DrawTexture(r,pixel);GUI.color=prev;}
  private void Say(string s){notice=s;noticeUntil=Time.realtimeSinceStartup+4;}
  private static bool Has(string s,string q){return string.IsNullOrEmpty(q)||(s??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;}
  private bool Star(Level lev){return lev!=null&&favorites!=null&&Array.IndexOf((favorites.Value??"").Split(';'),lev.Key)>=0;}
  private void ToggleStar(Level lev){if(lev==null||favorites==null||lev.Live&&lev.Key.StartsWith("live_"))return;var s=new List<string>((favorites.Value??"").Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries));if(s.Contains(lev.Key))s.Remove(lev.Key);else s.Add(lev.Key);favorites.Value=string.Join(";",s.ToArray());}
  private void Select(Level l){CancelDrag();selected=l;orderScope="";selectedPhase=-1;gridScroll=Vector2.zero;}
  private void Copy(string s){try{GUIUtility.systemCopyBuffer=s;Say("已复制到剪贴板");}catch{Say("复制失败");}}
  // Captured levels are replaced as a unit. Reuse this immutable projection
  // across Layout, MouseDrag and Repaint, invalidating it on a new draft.
  private Level projectedLevel;
  private int projectedPhase;
  private SortMode projectedSort;
  private object projectedDraft;
  private bool projectedRows;
  private List<Recipe> projection;
  private List<int> projectedSizes;
  private List<Recipe> Ordered(Level l,int phase){
   object draft=rowMode?rowStore.DraftId(l,phase):null;
   if(projectedLevel==l&&projectedPhase==phase&&projectedSort==sortMode&&projectedDraft==draft&&projectedRows==rowMode)return projection;
   if(rowMode){
    projection=rowStore.Flatten(l,phase);
    projectedSizes=rowStore.Sizes(l,phase);
   }else if(sortMode==SortMode.Custom&&sorter!=null)projection=sorter.Apply(l,phase);
   else projection=RecipeCategories.Order(l.All(phase),sortMode,r=>art==null?int.MaxValue:art.Complexity(r));
   projectedLevel=l;projectedPhase=phase;projectedSort=sortMode;projectedDraft=draft;projectedRows=rowMode;
   return projection;
  }
  private void LoadHistory(){historyLoaded=true;historyPageItems.Clear();historyFiles.Clear();if(store==null)return;try{historyFiles=store.Files();if(current!=null)historyFiles.RemoveAll(f=>Path.GetFileNameWithoutExtension(f)==current.Id);historyPage=Math.Min(historyPage,Math.Max(0,(historyFiles.Count-1)/30));int begin=historyPage*30;for(int i=begin;i<Math.Min(begin+30,historyFiles.Count);i++){try{historyPageItems.Add(store.Load(historyFiles[i]));}catch{}}}catch{Say("无法读取历史目录");}}
  private void OpenHistory(Match m,bool isLive){selectedMatch=m;liveHistory=isLive;historyTeam=int.MinValue;historyQuery="";gridScroll=Vector2.zero;}
  private void OnGUI(){
   if(!initialized){DrawAssetPreparation();return;}
   if(!visible)return;
   var matrix=GUI.matrix;int depth=GUI.depth;
   try{
    GUI.depth=-10000;
    Styles();
    float scale=Design.Scale(Screen.width,Screen.height,uiScale==null?Design.DefaultScale:uiScale.Value);
    if(scale<=0)return;
    var window=Design.Window(Screen.width,Screen.height,scale);
    GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(scale,scale,1));
    Fill(new Rect(0,0,Screen.width/scale,Screen.height/scale),new Color(0,0,0,modernOpacity==null?.7f:Mathf.Clamp01(modernOpacity.Value)));
    if(exportOpen)DrawExportSafe(Screen.width/scale,Screen.height/scale);
    else{
    GUI.BeginGroup(Art.R(window));
    try{
     dragControl=GUIUtility.GetControlID(738541,FocusType.Passive);
     DrawWindow(window.W,window.H);
    }finally{GUI.EndGroup();}
    }
    var e=Event.current;
    if(!visible||e.rawType==EventType.MouseUp&&e.button==0)CancelDrag();
    if(e.type!=EventType.Used&&(e.isMouse||e.type==EventType.ScrollWheel))e.Use();
   }catch(ExitGUIException){throw;}
   catch(Exception e){Logger.LogError("viewer GUI: "+e);CancelDrag();if(exportOpen){CloseExport(true);Say("导出异常，已返回菜谱："+e.Message);}else visible=false;}
   finally{GUI.matrix=matrix;GUI.depth=depth;}
  }
  private string hoveredCard;
  private void DrawWindow(float w,float h){
   hoveredCard=null;
   Fill(new Rect(0,0,w,h),shell);Fill(new Rect(0,0,w,4),mint);
   GUI.Label(new Rect(22,8,148,38),"菜谱查看",title);
   GUI.Label(new Rect(164,10,w-410,34),current!=null?"本局  "+current.Orders.Count+" 单    ·    "+(current.Players>0?current.Players+" 人":"人数未知"):"Overcooked! 2",small);
   if(GUI.Button(new Rect(w-94,10,74,34),"关闭 ×",button))visible=false;
   if(GUI.Button(new Rect(w-231,10,128,34),record.Value?"记录：开启":"记录：关闭",record.Value?quietSelected:quiet)){record.Value=!record.Value;Say(record.Value?"下局开始记录":"关闭记录");}
   string[] names={"当前关卡","全部关卡","对局历史","界面设置"};
   for(int i=0;i<names.Length;i++){
    if(GUI.Button(new Rect(20+i*128,49,120,33),names[i],tab==i?navSelected:nav)){
     CancelDrag();CloseToolbarTools();tab=i;sideScroll=gridScroll=Vector2.zero;
     if(i==0)Select(live);
     if(i==1&&(selected==null||selected.Live))Select(catalog.Levels.Count>0?catalog.Levels[0]:null);
     if(i==2){focusMode=false;historyPage=0;historyLoaded=false;selectedMatch=null;liveHistory=false;}
    }
    if(tab==i)Fill(new Rect(20+i*128+12,82,96,2),mint);
   }
   if(tab<2&&GUI.Button(new Rect(w-482,49,102,33),packCards?"恢复分行":"自动铺满",packCards?quietSelected:quiet)){
    packCards=!packCards;gridScroll=Vector2.zero;CancelDrag();
   }
   if(tab<2||tab==2&&!historyList)DrawZoom(w-364,49);
   Fill(new Rect(20,86,w-40,1),line);
   var area=new Rect(20,Design.HeadEnd,w-40,h-Design.Foot-Design.HeadEnd);
   if(tab==3)DrawAppearancePage(area);else if(tab==2)DrawHistory(area);else DrawCatalog(area,tab==1);
   Fill(new Rect(20,h-36,w-40,1),line);
   GUI.Label(new Rect(20,h-34,w-40,30),dragging&&resizing?"左右拖动调整本行张数    ·    向右从下方补入，向左将行尾拆到下一行":dragging?"松开落位    ·    Esc 取消拖动    ·    靠近边缘自动滚动":Time.realtimeSinceStartup<noticeUntil?notice:hoveredCard??"Insert / Esc  关闭    ·    仅调整查看器布局    ·    1.6.5",small);
  }
  int CardPercent {get{return cardPercent==null?Design.DefaultCardPercent:Design.CardPercent(cardPercent.Value);}}
  void DrawZoom(float x,float y){
   int before=CardPercent;
   GUI.Label(new Rect(x,y,106,32),"卡片 "+before+"%",body);
   int value=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x+145,y+9,141,22),before,60,100));
   if(GUI.Button(new Rect(x+103,y,33,32),"−",button))value=before-5;
   if(GUI.Button(new Rect(x+296,y,33,32),"+",button))value=before+5;
   value=Design.CardPercent(value);
   if(value!=before){CancelDrag();cardPercent.Value=value;gridScroll=Vector2.zero;}
  }
  private void DrawAppearancePage(Rect r){
   DrawZoom(r.x+440,r.y+244);
   GUI.Label(new Rect(r.x+8,r.y+4,r.width-16,38),"界面设置",title);GUI.Label(new Rect(r.x+8,r.y+50,r.width-16,30),"主题配色（即时生效）",sub);
   string[] keys={"Cream","Kitchen","Ocean","Charcoal"},names={"奶油暖色","厨房深色","海洋蓝色","炭灰色"};for(int i=0;i<keys.Length;i++){if(GUI.Button(new Rect(r.x+8+i*142,r.y+88,134,38),names[i],modernTheme.Value==keys[i]?active:button))modernTheme.Value=keys[i];}
   GUI.Label(new Rect(r.x+8,r.y+144,r.width-16,30),"界面大小："+Mathf.RoundToInt(uiScale.Value*100)+"%",sub);float scale=GUI.HorizontalSlider(new Rect(r.x+10,r.y+185,400,24),uiScale.Value,.5f,2f);if(Mathf.Abs(scale-uiScale.Value)>.005f)uiScale.Value=Mathf.Round(scale*100f)/100f;
   GUI.Label(new Rect(r.x+8,r.y+225,r.width-16,30),"游戏背景遮罩："+Mathf.RoundToInt(modernOpacity.Value*100)+"%",sub);float alpha=GUI.HorizontalSlider(new Rect(r.x+10,r.y+266,400,24),modernOpacity.Value,0,1);if(Mathf.Abs(alpha-modernOpacity.Value)>.01f)modernOpacity.Value=alpha;
   GUI.Label(new Rect(r.x+440,r.y+144,r.width-456,30),"图卡密度："+DensityNames[(int)CurrentDensity],sub);for(int i=0;i<3;i++){if(GUI.Button(new Rect(r.x+440+i*95,r.y+185,90,32),DensityNames[i],(int)CurrentDensity==i?active:button))densitySetting.Value=i;}
   DrawCardSettings(r);
  }
  private void DrawCatalog(Rect area,bool all){
   bool sidebar=all&&!focusMode&&(hideCatalog==null||!hideCatalog.Value);float sw=sidebar?Design.Side:0;Rect main=new Rect(area.x+(sidebar?sw+14:0),area.y,area.width-(sidebar?sw+14:0),area.height);
   if(sidebar){
    Fill(new Rect(area.x,area.y,sw,area.height),panel);GUI.Label(new Rect(area.x+10,area.y+8,sw-20,26),"选择关卡 · "+catalog.Levels.Count,sub);
    GUI.SetNextControlName("levelSearch");levelQuery=GUI.TextField(new Rect(area.x+10,area.y+40,sw-20,32),levelQuery,100,input);if(levelQuery.Length==0&&GUI.GetNameOfFocusedControl()!="levelSearch")GUI.Label(new Rect(area.x+19,area.y+40,sw-38,32),"搜索关卡 / 场景",small);
    if(GUI.Button(new Rect(area.x+10,area.y+78,(sw-27)/2,30),"全部",favOnly?quiet:quietSelected))favOnly=false;
    if(GUI.Button(new Rect(area.x+17+(sw-27)/2,area.y+78,(sw-27)/2,30),"★ 收藏",favOnly?quietSelected:quiet))favOnly=true;
    var results=new List<Level>();string q=levelQuery.Trim();foreach(var l in catalog.Levels){if(favOnly&&!Star(l))continue;if(!Has(l.Name+" "+l.Group+" "+l.Scene+" "+l.Key,q))continue;results.Add(l);}
    var sv=new Rect(area.x+5,area.y+116,sw-10,area.height-124);float ht=0;string prev="";foreach(var l in results){if(l.Group!=prev){ht+=30;prev=l.Group;}ht+=32;}
    sideScroll=GUI.BeginScrollView(sv,sideScroll,new Rect(0,0,sv.width-20,Mathf.Max(sv.height,ht)));float rowY=0;prev="";
    foreach(var l in results){if(l.Group!=prev){GUI.Label(new Rect(8,rowY,sv.width-28,28),l.Group,small);rowY+=30;prev=l.Group;}if(rowY+32>=sideScroll.y&&rowY<=sideScroll.y+sv.height){var sty=selected==l?levelSelected:levelButton;if(GUI.Button(new Rect(4,rowY,sv.width-25,30),(Star(l)?"★  ":"")+l.Name+"  ·  "+l.All().Count,sty))Select(l);}rowY+=32;}
    GUI.EndScrollView();
   }
   if(!all){selected=live;if(live==null){GUI.Label(new Rect(main.x+20,main.y+35,main.width-40,38),"还没有当前厨房",title);GUI.Label(new Rect(main.x+20,main.y+85,main.width-40,32),"进入关卡后会自动识别实际菜单。现在也可以查看全部关卡。",body);if(GUI.Button(new Rect(main.x+20,main.y+132,230,40),"浏览全部关卡 →",active)){tab=1;Select(catalog.Levels.Count>0?catalog.Levels[0]:null);}return;}}
   if(selected==null){GUI.Label(main,"没有符合条件的关卡",body);return;}
   string os=RecipeSort.Key(selected,selectedPhase);
   if(orderScope!=os){
    CancelDrag();orderScope=os;rowMode=rowStore!=null;sortMode=SortMode.Category;
    packCards=false;rowNameIndex=0;rowName="";legacyOptions=null;undoRows=null;CloseToolbarTools();countText="";
   }
   var toolbar=new Box(main.x,main.y,main.width,main.height);
   var poolForHeader=Ordered(selected,selectedPhase);
   var titleBox=Design.CatalogTitle(toolbar);if(focusMode)titleBox.W-=102;GUI.Label(Art.R(titleBox),FitText(selected.Name,title,titleBox.W),title);
   GUI.Label(Art.R(Design.CatalogSubtitle(toolbar)),FitText(selected.Group+(selected.Live?"  ·  当前实际配置":"  ·  本机关卡")+"   /   "+poolForHeader.Count+" 道菜",small,main.width-8),small);
   if(!focusMode){
    if(GUI.Button(Art.R(Design.CatalogCopyButton(toolbar)),"复制菜谱",quiet)){var b=new System.Text.StringBuilder();b.AppendLine(selected.Group+" / "+selected.Name);foreach(var r in poolForHeader)b.AppendLine(r.Name+" ["+r.Uid+"] "+r.Raw);Copy(b.ToString());}
    if(GUI.Button(Art.R(Design.CatalogShareButton(toolbar)),"导出分享",active))OpenExport(selected,selectedPhase,poolForHeader,main.width-8);
   }else{
    if(!selected.Key.StartsWith("live_")&&GUI.Button(new Rect(main.xMax-328,main.y+4,90,32),Star(selected)?"★ 已收藏":"☆ 收藏",Star(selected)?quietSelected:quiet))ToggleStar(selected);
    if(GUI.Button(Art.R(Design.CatalogCopyButton(toolbar)),"图卡 · "+DensityNames[(int)CurrentDensity],quiet))CycleDensity();
    if(GUI.Button(Art.R(Design.CatalogShareButton(toolbar)),"恢复工具栏",quietSelected)){focusMode=false;gridScroll=Vector2.zero;}
   }
   float y=main.y+64;
   if(!focusMode){
    int pcount=0;
    foreach(var ph in selected.Phases)if(ph.Index>=0&&selected.Phases.Count>1)pcount++;
    if(pcount>0){
     if(GUI.Button(new Rect(main.x+4,main.y+54,80,30),selected.IsHorde?"全部波次":"全部阶段",selectedPhase==-1?quietSelected:quiet)){ChangePhase(-1);return;}
     int n=0;
     foreach(var ph in selected.Phases){
      if(ph.Index<0||selected.Phases.Count<=1)continue;
      if(GUI.Button(Art.R(Design.CatalogPhaseButton(toolbar,n)),selected.IsHorde?"第 "+(ph.Index+1)+" 波":"阶段 "+(ph.Index+1),selectedPhase==ph.Index?quietSelected:quiet)){ChangePhase(ph.Index);return;}
      n++;
     }
    }
    y=Design.CatalogToolsY(toolbar,pcount);
    Fill(new Rect(main.x+4,y-1,main.width-8,1),line);
    string sortLabel=rowMode?(rowStore!=null&&rowStore.HasDraft(selected,selectedPhase)?"我的布局":"分类"):Presets[(int)sortMode];
    if(GUI.Button(Art.R(Design.CatalogTool(toolbar,pcount,0,all)),"排序 · "+sortLabel+(showSort?"  ▴":"  ▾"),showSort?quietSelected:quiet)){showSort=!showSort;showLayout=false;showPlans=false;CancelDrag();}
    if(GUI.Button(Art.R(Design.CatalogTool(toolbar,pcount,1,all)),"图卡 · "+DensityNames[(int)CurrentDensity],quiet))CycleDensity();
    if(GUI.Button(Art.R(Design.CatalogTool(toolbar,pcount,2,all)),"布局编辑"+(showLayout?"  ▴":"  ▾"),showLayout?quietSelected:quiet)){showLayout=!showLayout;showSort=false;showPlans=false;CancelDrag();}
    if(!selected.Key.StartsWith("live_")&&GUI.Button(Art.R(Design.CatalogTool(toolbar,pcount,3,all)),Star(selected)?"★ 已收藏":"☆ 收藏",Star(selected)?quietSelected:quiet))ToggleStar(selected);
    if(GUI.Button(Art.R(Design.CatalogTool(toolbar,pcount,4,all)),"专注视图",quiet)){focusMode=true;CloseToolbarTools();gridScroll=Vector2.zero;}
    if(all&&GUI.Button(Art.R(Design.CatalogTool(toolbar,pcount,5,all)),sidebar?"收起关卡栏":"展开关卡栏",quiet)){hideCatalog.Value=!hideCatalog.Value;gridScroll=Vector2.zero;}
    y+=42;
    if(showSort)DrawSortTools(main,ref y);
    if(showLayout)DrawLayoutTools(main,ref y);
   }
   var pool=Ordered(selected,selectedPhase);
   var sizes=VisibleRows(pool,main.width-8);
   DrawGrid(new Rect(main.x+4,y,main.width-8,main.yMax-y),pool,null,sizes);
  }
  private GridPlan cachedGrid;
  private string cachedGridKey="";
 }
}
