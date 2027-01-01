using System;
using System.Collections.Generic;
using UnityEngine;

namespace RecipeViewerNext {
 public sealed partial class Viewer {
  bool historyList;
  static string TeamLabel(int t){return t<0?"未知队 "+(-t):"队 "+t;}
  static string LocalTime(string s){
   DateTime date;
   return DateTime.TryParse(s,null,System.Globalization.DateTimeStyles.RoundtripKind,out date)?date.ToLocalTime().ToString("MM-dd  HH:mm"):s;
  }
  void DrawHistory(Rect a){
   if(!historyLoaded)LoadHistory();
   if(liveHistory){selectedMatch=current;if(current==null)liveHistory=false;}
   if(selectedMatch==null){
    if(historyPage==0&&current!=null&&current.Orders.Count>0)OpenHistory(current,true);
    else if(historyPageItems.Count>0)OpenHistory(historyPageItems[0],false);
   }
   float sw=Design.HistorySide;
   Fill(new Rect(a.x,a.y,sw,a.height),panel);
   GUI.Label(new Rect(a.x+12,a.y+4,sw-24,34),"对局记录",sub);
   GUI.Label(new Rect(a.x+12,a.y+38,sw-24,23),"本机保存    ·    最近的在前",small);
   if(current!=null&&GUI.Button(new Rect(a.x+9,a.y+68,sw-18,38),"●   本局进行中      "+current.Orders.Count+" 单",liveHistory?active:button))OpenHistory(current,true);
   float sy=a.y+(current==null?68:116);
   var sv=new Rect(a.x+6,sy,sw-12,a.yMax-sy-47);
   sideScroll=GUI.BeginScrollView(sv,sideScroll,new Rect(0,0,sv.width-20,Mathf.Max(sv.height,historyPageItems.Count*HistoryLayout.Pitch)));
   try{
    for(int i=0;i<historyPageItems.Count;i++){
     var m=historyPageItems[i];var b=new Rect(3,i*HistoryLayout.Pitch,sv.width-26,HistoryLayout.Height);
     if(b.yMax<sideScroll.y||b.y>sideScroll.y+sv.height)continue;
     if(GUI.Button(b,GUIContent.none,button))OpenHistory(m,false);
     if(m==selectedMatch){
      Fill(new Rect(b.x+3,b.y+3,b.width-6,b.height-6),lightAccent);
      Fill(new Rect(b.x+1,b.y+6,4,b.height-12),mint);
     }
     var name=HistoryLayout.Title(b.width);var status=HistoryLayout.Status(b.width);
     GUI.Label(Art.R(name,b.x,b.y),FitText(m.Name,body,name.W),body);
     GUI.Label(Art.R(HistoryLayout.Count(b.width),b.x,b.y),m.Orders.Count+" 单",cardScore);
     GUI.Label(Art.R(HistoryLayout.Time(b.width),b.x,b.y),LocalTime(m.Started)+(m.Players>0?"     ·     "+m.Players+" 人":""),small);
     GUI.Label(Art.R(status,b.x,b.y),FitText(m.Reason,small,status.W),small);
    }
   }finally{GUI.EndScrollView();}
   int pages=Math.Max(1,(historyFiles.Count+29)/30);
   if(GUI.Button(new Rect(a.x+9,a.yMax-39,76,32),"上一页",button)&&historyPage>0)FlipHistory(-1);
   if(GUI.Button(new Rect(a.x+sw-85,a.yMax-39,76,32),"下一页",button)&&historyPage+1<pages)FlipHistory(1);
   GUI.Label(new Rect(a.x+85,a.yMax-39,sw-170,32),(historyPage+1)+" / "+pages,mini);
   var main=new Rect(a.x+sw+14,a.y,a.width-sw-14,a.height);
   if(selectedMatch==null){
    GUI.Label(new Rect(main.x+15,main.y+30,main.width-30,38),"还没有对局记录",title);
    GUI.Label(new Rect(main.x+15,main.y+78,main.width-30,32),"开启记录后，从下一局开始按出单顺序保存。",body);return;
   }
   var match=selectedMatch;
   float x=main.x+4,y=main.y,w=main.width-8;
   GUI.Label(new Rect(x,y,w-236,37),FitText(match.Name,title,w-236),title);
   if(GUI.Button(new Rect(x+w-220,y+3,106,32),historyList?"图卡视图":"时间列表",button)){historyList=!historyList;gridScroll=Vector2.zero;}
   if(GUI.Button(new Rect(x+w-108,y+3,108,32),"复制菜序",active)&&store!=null)Copy(store.Export(match));
   string summary=LocalTime(match.Started)+"    ·    "+match.Orders.Count+" 单    ·    "+(match.Players<1?"人数未知":match.Players+" 人")+"    ·    "+match.Reason;
   GUI.Label(new Rect(x,y+38,w,24),FitText(summary,small,w),small);
   var teams=new List<int>();
   foreach(var order in match.Orders)if(!teams.Contains(order.Team))teams.Add(order.Team);
   float searchW=w-212;
   GUI.SetNextControlName("historySearch");
   string query=GUI.TextField(new Rect(x,y+66,searchW,34),historyQuery,100,input);
   if(query!=historyQuery){historyQuery=query;gridScroll=Vector2.zero;}
   if(query.Length==0&&GUI.GetNameOfFocusedControl()!="historySearch")GUI.Label(new Rect(x+10,y+66,searchW-20,34),"搜索菜名 / 原名",small);
   if(GUI.Button(new Rect(x+searchW+8,y+66,120,34),historyTeam==int.MinValue?"全部队伍  ›":TeamLabel(historyTeam)+"  ›",button)){
    int index=teams.IndexOf(historyTeam)+1;
    historyTeam=index>=teams.Count?int.MinValue:teams[index];gridScroll=Vector2.zero;
   }
   if(GUI.Button(new Rect(x+w-76,y+66,76,34),"清空",button)){historyTeam=int.MinValue;historyQuery="";gridScroll=Vector2.zero;GUI.FocusControl(null);}
   var orders=new List<Order>();var recipes=new List<Recipe>();
   foreach(var order in match.Orders){
    if(historyTeam!=int.MinValue&&historyTeam!=order.Team||!Has(order.Recipe.Name+" "+order.Recipe.Raw,historyQuery.Trim()))continue;
    orders.Add(order);recipes.Add(order.Recipe);
   }
   GUI.Label(new Rect(x,y+102,w,26),"按出单时间排列    ·    显示 "+orders.Count+" / "+match.Orders.Count+" 单    ·    保留原始序号",small);
   var grid=Art.R(Design.HistoryGrid(new Box(main.x,main.y,main.width,main.height)));
   if(historyList)DrawOrderList(grid,orders);else DrawGrid(grid,recipes,orders);
  }
  void FlipHistory(int delta){historyPage+=delta;historyLoaded=false;selectedMatch=null;liveHistory=false;sideScroll=gridScroll=Vector2.zero;}
  void DrawOrderList(Rect grid,List<Order> orders){
   float w=grid.width-20;
   float[] left={12,76,180,w-268,w-164,w-68,w};
   string[] headings={"序号","出单时间","菜名","队伍","阶段","售价"};
   Fill(new Rect(grid.x,grid.y,w,32),lightAccent);
   for(int i=0;i<6;i++)GUI.Label(new Rect(grid.x+left[i],grid.y,left[i+1]-left[i]-6,32),headings[i],category);
   grid.yMin+=36;
   if(orders.Count==0){GUI.Label(new Rect(grid.x+12,grid.y+12,w-24,34),"暂无匹配订单",body);return;}
   gridScroll=GUI.BeginScrollView(grid,gridScroll,new Rect(0,0,w,orders.Count*42));
   try{
    for(int i=Math.Max(0,(int)(gridScroll.y/42));i<orders.Count&&i*42<gridScroll.y+grid.height;i++){
     var o=orders[i];var recipe=o.Recipe;
     string[] values={"#"+(selectedMatch.Orders.IndexOf(o)+1),o.Seconds.ToString("0.0")+" 秒",recipe.Name,TeamLabel(o.Team),o.Phase<0?"未知":(o.Phase+1).ToString(),RecipeCategories.PriceText(recipe)};
     Fill(new Rect(0,i*42,w,40),i%2==0?paper:panel);
     for(int j=0;j<6;j++){
      var b=new Rect(left[j],i*42,left[j+1]-left[j]-6,40);
      GUI.Label(b,FitText(values[j],body,b.width),body);
     }
    }
   }finally{GUI.EndScrollView();}
  }
 }
}
