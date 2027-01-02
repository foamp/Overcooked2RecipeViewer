using System;
using System.Collections.Generic;
using UnityEngine;

namespace RecipeViewerNext {
 public sealed partial class Viewer {
  GameObject measureHost;
  NativeTicketLayout measureLayout;
  bool layoutUnavailable;
  readonly Dictionary<string,NativeTicketLayout.Ticket> measured=new Dictionary<string,NativeTicketLayout.Ticket>();
  // Ordered() returns a stable immutable projection until a layout edit.
  List<Recipe> measuredPool;
  List<CardPlan> measuredCards;
  int measuredZoom;
  Density measuredDensity;
  bool measuredLive,measuredOriginal;
  bool OrderStyle { get {return orderCards!=null&&orderCards.Value;} }

  void ClearOrderCache(){
   measured.Clear();measuredPool=null;measuredCards=null;cachedGrid=null;
  }
  void DisposeOrderLayout(){
   ClearOrderCache();
   if(measureHost!=null)UnityEngine.Object.Destroy(measureHost);
   measureLayout=null;measureHost=null;
  }
  NativeTicketLayout OrderLayout(){
   if(measureLayout!=null&&measureHost!=null)return measureLayout;
   if(layoutUnavailable)return null;
   try{
    measureHost=new GameObject("RecipeViewer layout",typeof(RectTransform));
    measureHost.SetActive(false);
    measureHost.hideFlags=HideFlags.HideAndDontSave;
    measureHost.transform.SetParent(transform,false);
    measureLayout=new NativeTicketLayout(measureHost.AddComponent<RecipeWidgetUIController>(),ResourceText("rv.index.json"),s=>s==null?"":s.name);
    return measureLayout;
   }catch(Exception ex){
    DisposeOrderLayout();layoutUnavailable=true;
    Logger.LogWarning("Order card layout unavailable: "+ex);
    Say("原版布局不可用，已显示新版图卡");
    return null;
   }
  }
  CardPlan OrderCard(Recipe recipe,bool fromLive,bool history){
   OrderDefinitionNode node=null;
   if(fromLive)Nodes.TryGetValue(recipe.Key,out node);
   string key=(node!=null?"live:":"catalog:")+recipe.Key;
   NativeTicketLayout.Ticket ticket;
   if(!measured.TryGetValue(key,out ticket)){
    var layout=OrderLayout();
    if(layout!=null){
     try{ticket=layout.Plan(recipe,node==null?null:node.m_orderGuiDescription,true);}
     catch(Exception ex){Logger.LogWarning("Using detail card for "+key+": "+ex.Message);}
    }
    measured[key]=ticket;
   }
   if(ticket!=null)return OrderStyle?OrderCards.Create(ticket,CurrentDensity,CardPercent,history):OrderCards.CreateDecorated(ticket,CurrentDensity,CardPercent,history);
   return CardPlan.Build(new RecipeVisual{Name=recipe.Name},
    Math.Max(200,DensitySpec.Get(CurrentDensity).Min*CardPercent/100f),history,CurrentDensity,CardPercent);
  }
  List<CardPlan> OrderPlans(List<Recipe> recipes,bool history){
   bool fromLive=history?liveHistory:selected!=null&&selected.Live;
   if(!history&&measuredPool==recipes&&measuredZoom==CardPercent&&measuredDensity==CurrentDensity&&measuredLive==fromLive&&measuredOriginal==OrderStyle)
    return measuredCards;
   var cards=new List<CardPlan>(recipes.Count);
   foreach(var recipe in recipes)cards.Add(OrderCard(recipe,fromLive,history));
   if(!history){
    measuredPool=recipes;measuredCards=cards;measuredLive=fromLive;measuredOriginal=OrderStyle;
    measuredZoom=CardPercent;measuredDensity=CurrentDensity;
   }
   return cards;
  }
  void SetOrderStyle(bool original){
   if(OrderStyle==original)return;
   CancelDrag();movement.Clear();cachedGrid=null;gridScroll=Vector2.zero;
   orderCards.Value=original;
  }
  GridItem sampleCard;
  int samplePercent;
  bool sampleOriginal;
  Density sampleDensity;
  void DrawSample(Rect r){
   Recipe sample;
   if(art==null||!catalog.Recipes.TryGetValue("9513|BeefBurgerMax",out sample))return;
   var frame=new Rect(r.x+794,r.y+48,Mathf.Min(352,r.width-802),332);
   if(frame.width<182)return;
   if(GUI.Button(frame,GUIContent.none,cardStyle))SetOrderStyle(!OrderStyle);
   if(Event.current.type!=EventType.Repaint)return;
   if(sampleCard==null||samplePercent!=CardPercent||sampleOriginal!=OrderStyle||sampleDensity!=CurrentDensity){
    sampleOriginal=OrderStyle;samplePercent=CardPercent;sampleDensity=CurrentDensity;
    var p=OrderCard(sample,false,false);
    sampleCard=new GridItem{Plan=p,Bounds=p.Bounds};
   }
   var plan=sampleCard.Plan;
   GUI.Label(new Rect(frame.x+10,frame.y+10,frame.width-20,30),plan.Strips!=null&&!plan.Decorated?"原版订单":"新版图卡",center);
   var area=new Rect(frame.x+8,frame.y+48,frame.width-16,frame.height-94);
   Fill(area,plan.Strips!=null&&!plan.Decorated?OrderBackground:shell);
   float scale=Mathf.Min(1,Mathf.Min((area.width-14)/plan.Bounds.W,(area.height-14)/plan.Bounds.H));
   var matrix=GUI.matrix;
   try{
    GUIUtility.ScaleAroundPivot(new Vector2(scale,scale),area.center);
    PaintCard(sampleCard,sample,null,area.center.x-plan.Bounds.W/2,area.center.y-plan.Bounds.H/2,false);
   }finally{GUI.matrix=matrix;}
   GUI.Label(new Rect(frame.x+5,area.yMax+6,frame.width-10,32),"点击预览切换屏幕样式",mini);
  }
  void DrawCardSettings(Rect r){
   float left=r.x+8,right=r.x+440,y=r.y+304;
   GUI.Label(new Rect(left,y,392,30),"屏幕卡片",sub);
   GUI.Label(new Rect(right,y,342,30),"PNG 导出",sub);
   if(GUI.Button(new Rect(left,y+37,150,36),"新版图卡",OrderStyle?button:active))SetOrderStyle(false);
   if(GUI.Button(new Rect(left+158,y+37,150,36),"原版订单",OrderStyle?active:button))SetOrderStyle(true);
   if(GUI.Button(new Rect(right,y+37,136,36),"详细图卡",ticketPng.Value?button:active))ticketPng.Value=false;
   if(GUI.Button(new Rect(right+144,y+37,136,36),"原版订单",ticketPng.Value?active:button))ticketPng.Value=true;
   DrawSample(r);
   GUI.Label(new Rect(left,y+80,r.width-16,27),OrderStyle?"按食材分组显示厨具，悬停查看菜名和售价。":"显示菜名、售价和食材。卡片调至 100% 可显示完整说明。",small);
   if(GUI.Button(new Rect(left,y+124,142,36),"恢复默认",button)){
    modernTheme.Value="Cream";uiScale.Value=Design.DefaultScale;modernOpacity.Value=.7f;densitySetting.Value=0;
    cardPercent.Value=Design.DefaultCardPercent;hideCatalog.Value=false;ticketPng.Value=true;
    SetOrderStyle(false);gridScroll=Vector2.zero;
   }
   GUI.Label(new Rect(left+162,y+124,r.width-180,36),"默认界面 150%    ·    卡片 75%    ·    紧凑    ·    遮罩 70%",body);
  }
 }
}
