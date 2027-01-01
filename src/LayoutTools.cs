using System;
using System.Collections.Generic;
using UnityEngine;

namespace RecipeViewerNext {
 public sealed partial class Viewer {
  bool showPlans,packCards,showSort,showLayout;
  void CloseToolbarTools(){showSort=showLayout=showPlans=false;legacyOptions=null;}
  bool ToolbarToolsOpen{get{return showSort||showLayout;}}
  List<string> legacyOptions;
  string countText="";
  List<List<string>> undoRows;
  static readonly string[] Presets={"分类","售价↓","名称","原版","旧排序","工序"};
  static string FitText(string s,GUIStyle style,float width){
   s=(s??"").Replace('\n',' ').Replace('\r',' ');
   var text=new GUIContent(s);
   if(style.CalcSize(text).x<=width)return s;
   int low=0,high=s.Length;
   while(low<high){
    int n=(low+high+1)/2;text.text=s.Substring(0,n)+"…";
    if(style.CalcSize(text).x<=width)low=n;else high=n-1;
   }
   if(low>0&&char.IsHighSurrogate(s[low-1]))low--;
   return s.Substring(0,low)+"…";
  }
  void ChangePhase(int index){CancelDrag();selectedPhase=index;orderScope="";gridScroll=Vector2.zero;}
  void CycleDensity(){densitySetting.Value=((int)CurrentDensity+1)%3;gridScroll=Vector2.zero;}
  List<int> VisibleRows(List<Recipe> pool,float width){
   if(OrderStyle&&(packCards||!rowMode&&sortMode!=SortMode.Category))return OrderCards.Wrap(OrderPlans(pool,false),width);
   if(packCards)return BoardLogic.Wrap(pool.Count,Design.Capacity(width,CurrentDensity,CardPercent));
   if(rowMode)return projectedSizes;
   if(sortMode==SortMode.Category)return RecipeCategories.GroupSizes(pool);
   int fit=Design.Capacity(width,CurrentDensity,CardPercent);
   return BoardLogic.Wrap(pool.Count,fit);
  }
  void CommitRows(List<List<string>> rows,bool resetScroll=false){
   try{
    var previous=rowStore.Get(selected,selectedPhase);
    rowStore.Replace(selected,selectedPhase,rows);
    undoRows=previous;packCards=false;rowMode=true;countText="";
    if(resetScroll)gridScroll=Vector2.zero;
    rowStore.Save();Say("布局已保存  ·  布局编辑中可撤销");
   }catch(Exception e){Say("保存失败："+e.Message);}
  }
  void DrawSortTools(Rect main,ref float y){
   float x=main.x+4;
   bool hasDraft=rowStore!=null&&rowStore.HasDraft(selected,selectedPhase);
   if(GUI.Button(new Rect(x,y,84,31),"我的布局",rowMode&&hasDraft?quietSelected:quiet)){
    if(rowStore!=null){packCards=false;rowMode=true;gridScroll=Vector2.zero;countText="";showSort=false;}
   }
   for(int i=0;i<Presets.Length;i++){
    bool chosen=rowMode?!hasDraft&&i==0:(int)sortMode==i;
    if(GUI.Button(new Rect(x+90+i*67,y,62,31),Presets[i],chosen?quietSelected:quiet)){
     if(i==4&&(sorter==null||!sorter.HasOrder(selected,selectedPhase)))Say("这关没有旧版排序");
     else{packCards=false;rowMode=false;sortMode=(SortMode)i;gridScroll=Vector2.zero;countText="";showSort=false;}
    }
   }
   y+=38;
  }
  void DrawLayoutTools(Rect main,ref float y){
   float x=main.x+4;
   if(rowStore==null){GUI.Label(new Rect(x,y,main.width-10,30),"分行文件不可用，已保留原文件。",small);y+=38;return;}
   var pool=Ordered(selected,selectedPhase);
   var sizes=VisibleRows(pool,main.width-8);
   GUI.Label(new Rect(x,y,46,31),"每行",body);
   GUI.SetNextControlName("capacity");
   countText=GUI.TextField(new Rect(x+44,y,58,31),countText,5,input);
   if(countText.Length==0&&GUI.GetNameOfFocusedControl()!="capacity")GUI.Label(new Rect(x+44,y,58,31),"自由",mini);
   int n;bool valid=int.TryParse(countText,out n)&&n>=1&&n<=pool.Count;
   float slider=GUI.HorizontalSlider(new Rect(x+112,y+9,118,20),valid?n:(sizes.Count==0?1:sizes[0]),1,Math.Max(2,pool.Count));
   int newCount=Math.Min(pool.Count,Mathf.RoundToInt(slider));
   if(newCount!=(valid?n:(sizes.Count==0?1:sizes[0]))&&pool.Count>0)countText=newCount.ToString();
   if(GUI.Button(new Rect(x+240,y,68,31),"应用",button)){
    if(countText.Length==0&&sizes.Count>0)countText=sizes[0].ToString();
    if(int.TryParse(countText,out n)&&n>=1&&n<=pool.Count)CommitRows(BoardLogic.Split(pool,BoardLogic.Wrap(pool.Count,n)),true);
    else Say("请输入 1 到 "+pool.Count+" 之间的整数");
   }
   if(GUI.Button(new Rect(main.xMax-350,y,56,31),"撤销",quiet)){
    if(undoRows!=null)CommitRows(undoRows,true);else Say("本关暂无可撤销的操作");
   }
   if(GUI.Button(new Rect(main.xMax-288,y,88,31),"保存布局",button))CommitRows(BoardLogic.Split(pool,sizes));
   if(GUI.Button(new Rect(main.xMax-194,y,88,31),"恢复分类",quiet)){
    var sorted=RecipeCategories.Order(selected.All(selectedPhase),SortMode.Category);
    CommitRows(BoardLogic.Split(sorted,RecipeCategories.GroupSizes(sorted)),true);
   }
   if(GUI.Button(new Rect(main.xMax-100,y,96,31),showPlans?"收起方案":"布局方案",showPlans?quietSelected:quiet)){showPlans=!showPlans;legacyOptions=null;}
   y+=38;
   if(!showPlans)return;
   try{
    var names=rowStore.Names(selected,selectedPhase);
    if(rowNameIndex>=names.Count)rowNameIndex=0;
    string name=names.Count==0?"暂无方案":names[rowNameIndex];
    float tw=main.width-464;
    GUI.SetNextControlName("planName");
    rowName=GUI.TextField(new Rect(x,y,tw,32),rowName,40,input);
    if(rowName.Length==0&&GUI.GetNameOfFocusedControl()!="planName")GUI.Label(new Rect(x+10,y,tw-18,32),"方案名（可空）",small);
    x+=tw+6;
    if(GUI.Button(new Rect(x,y,92,32),"另存方案",button)){
     string saved=rowStore.SaveNamed(selected,selectedPhase,rowName,BoardLogic.Split(pool,sizes));
     rowNameIndex=rowStore.Names(selected,selectedPhase).IndexOf(saved);rowName="";Say("已保存 "+saved);
    }
    if(GUI.Button(new Rect(x+98,y,160,32),FitText(name,button,130)+" ›",button)&&names.Count>0)rowNameIndex=(rowNameIndex+1)%names.Count;
    if(GUI.Button(new Rect(x+264,y,76,32),"载入",button)&&names.Count>0){
     var old=rowStore.Get(selected,selectedPhase);
     if(rowStore.LoadNamed(selected,selectedPhase,name)){undoRows=old;packCards=false;rowMode=true;gridScroll=Vector2.zero;countText="";Say("已载入 "+name+"，点击保存布局确认");}
    }
    if(GUI.Button(new Rect(x+346,y,96,32),"删除方案",button)&&names.Count>0){rowStore.DeleteNamed(selected,selectedPhase,name);Say("已删除 "+name);}
    y+=38;
    if(sorter==null||string.IsNullOrEmpty(selected.LegacyKey))return;
    var legacy=legacyOptions??(legacyOptions=sorter.LegacyNames(selected.LegacyKey));
    if(legacy.Count==0)return;
    if(oldLayoutIndex>=legacy.Count)oldLayoutIndex=0;
    if(GUI.Button(new Rect(main.x+4,y,220,31),"旧布局 · "+FitText(legacy[oldLayoutIndex],button,135)+" ›",button))oldLayoutIndex=(oldLayoutIndex+1)%legacy.Count;
    if(GUI.Button(new Rect(main.x+230,y,110,31),"导入旧布局",button)){
     var old=rowStore.Get(selected,selectedPhase);
     if(rowStore.ImportLegacy(selected,selectedPhase,legacy[oldLayoutIndex])){undoRows=old;packCards=false;rowMode=true;gridScroll=Vector2.zero;Say("已导入旧布局，点击保存布局确认");}
     else Say("未找到匹配菜谱");
    }
    y+=38;
   }catch(Exception ex){Say("方案操作失败："+ex.Message);}
  }
 }
}
