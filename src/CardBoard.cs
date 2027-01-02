using System;
using System.Collections.Generic;
using UnityEngine;

namespace RecipeViewerNext {
 public sealed partial class Viewer {
  sealed class Motion {
   public float x,y,vx,vy;
   public Motion(float initialX,float initialY){x=initialX;y=initialY;}
   public void Move(float tx,float ty,float dt){
    x=BoardLogic.Spring(x,ref vx,tx,dt);y=BoardLogic.Spring(y,ref vy,ty,dt);
   }
  }
  Color OrderBackground {get{return Color.Lerp(shell,panel,.34f);}}
  readonly Dictionary<string,Motion> movement=new Dictionary<string,Motion>();
  int grabRow=-1,grabCol=-1,dragControl,ownedControl;
  string grabSignature="",motionScope="";
  Vector2 press,grabOffset;
  bool dragging,resizing;
  int resizeCount,resizeLimit;
  DropSite landing;
  float lastDraw;
  readonly List<string> rowCaptions=new List<string>();
  void CancelDrag(){
   if(ownedControl!=0&&GUIUtility.hotControl==ownedControl)GUIUtility.hotControl=0;
   ownedControl=0;grabRow=grabCol=-1;dragging=resizing=false;grabSignature="";
  }
  void DrawGrid(Rect r,List<Recipe> recipes,List<Order> orders,List<int> rows=null){
   if(r.height<20)return;
   bool editable=rows!=null&&rowStore!=null;
   string context=orders!=null?"history":orderScope+"|"+(int)CurrentDensity+"|"+r.width;
   context+="|zoom"+CardPercent+"|"+packCards+"|"+OrderStyle+"|"+(orders!=null?liveHistory:selected!=null&&selected.Live);
   if(context!=motionScope){movement.Clear();motionScope=context;CancelDrag();}
   var signature=new System.Text.StringBuilder();
   signature.Append(context).Append('/').Append(r.width).Append('/').Append((int)CurrentDensity);
   if(rows!=null)foreach(int count in rows)signature.Append(',').Append(count);
   foreach(var item in recipes)signature.Append('|').Append(item.Key);
   string sk=signature.ToString();
   if(cachedGrid==null||cachedGridKey!=sk){
    cachedGrid=OrderCards.Arrange(OrderPlans(recipes,orders!=null),rows,r.width);
    rowCaptions.Clear();
    if(rows!=null){
     int start=0,row=0;
     foreach(int count in rows){rowCaptions.Add(RowCaption(recipes,start,count,row++));start+=count;}
    }
    cachedGridKey=sk;
   }
   if(grabRow>=0&&(!editable||sk!=grabSignature))CancelDrag();
   var g=cachedGrid;
   var evt=Event.current;
   bool paint=evt.type==EventType.Repaint;
   float now=Time.realtimeSinceStartup,dt=Mathf.Clamp(now-lastDraw,0,.05f);
   if(paint)lastDraw=now;
   var pointer=evt.mousePosition-r.position;
   float vw=r.width-(g.Height>r.height||g.Width>r.width?20:0),vh=r.height-(g.Width>r.width-20?20:0);
   bool inside=pointer.x>=0&&pointer.x<vw&&pointer.y>=0&&pointer.y<vh;
   if(dragging&&!resizing&&paint&&inside){
    if(grabCol>=0)gridScroll.x+=BoardLogic.Edge(pointer.x,vw)*dt;
    gridScroll.y+=BoardLogic.Edge(pointer.y,vh)*dt;
   }
   if(evt.type==EventType.ScrollWheel&&inside&&evt.shift&&g.Width>vw){gridScroll.x+=evt.delta.y*32;evt.Use();}
   gridScroll.x=Mathf.Clamp(gridScroll.x,0,Mathf.Max(0,g.Width-vw));
   gridScroll.y=Mathf.Clamp(gridScroll.y,0,Mathf.Max(0,g.Height-vh));
   if(paint&&g.NaturalWidths&&orders==null&&recipes.Count>0)Fill(new Rect(r.x,r.y,vw,Mathf.Min(vh,g.Height)),OrderBackground);
   gridScroll=GUI.BeginScrollView(r,gridScroll,new Rect(0,0,g.Width,Mathf.Max(1,g.Height)));
   try{
    var pos=evt.mousePosition;
    if(rows!=null&&recipes.Count>0){
     if(editable)HandleGesture(g,recipes,rows,pos,pointer,inside,sk,vw);
     if(paint)PaintRows(g,recipes,rows,pos,inside,dt,vw,vh,editable);
    }
    if(!editable){
     foreach(var it in g.Items){
      if(!InView(it.Bounds,gridScroll,vw,vh))continue;
      int i=it.Index;var recipe=recipes[i];
      if(paint&&rows==null)PaintCard(it,recipe,orders[i],it.Bounds.X,it.Bounds.Y,false);
      if(inside&&evt.type==EventType.MouseDown&&evt.button==0&&Art.R(it.Bounds).Contains(pos)){
       Say(recipe.Name+" · "+recipe.Raw+" · UID "+recipe.Uid);evt.Use();
      }
     }
    }
    if(recipes.Count==0)GUI.Label(new Rect(10,12,r.width-35,35),orders!=null?"暂无匹配订单":"没有匹配菜谱",body);
   }finally{GUI.EndScrollView();}
  }
  static bool InView(Box b,Vector2 scroll,float w,float h){
   return b.Right>=scroll.x&&b.X<=scroll.x+w&&b.Bottom>=scroll.y&&b.Y<=scroll.y+h;
  }
  void HandleGesture(GridPlan g,List<Recipe> pool,List<int> sizes,Vector2 pos,Vector2 pointer,bool inside,string sk,float vw){
   var e=Event.current;
   if(e.type==EventType.MouseDown&&e.button==0&&inside&&GUIUtility.hotControl==0){
    int start=0;
    for(int row=0;row<sizes.Count&&grabRow<0;row++){
     var band=g.RowBands[row];
     if(pos.y>=band.Y&&pos.y<band.Bottom){
      grabRow=row;grabCol=-1;resizing=pointer.x>=vw-155;resizeCount=sizes[row];resizeLimit=pool.Count-start;grabOffset=new Vector2(pos.x,pos.y-band.Y);
     }else for(int col=0;col<sizes[row];col++){
      var b=Art.R(g.Items[start+col].Bounds);
      if(!b.Contains(pos))continue;
      grabRow=row;grabCol=col;grabOffset=pos-b.position;break;
     }
     start+=sizes[row];
    }
    if(grabRow>=0){
     GUIUtility.keyboardControl=0;GUIUtility.hotControl=ownedControl=dragControl;
     press=pointer;grabSignature=sk;e.Use();
    }
   }
   if(grabRow<0)return;
   if(e.type==EventType.Repaint&&!Input.GetMouseButton(0)&&!Input.GetMouseButtonUp(0)){CancelDrag();return;}
   if(GUIUtility.hotControl!=ownedControl||e.type==EventType.Ignore||e.type==EventType.MouseDown&&e.button==1){CancelDrag();return;}
   if(e.type==EventType.MouseDrag&&e.button==0){
    if((pointer-press).sqrMagnitude>=16)dragging=true;
    e.Use();
   }
   if(dragging&&resizing)resizeCount=Mathf.Clamp(sizes[grabRow]+Mathf.RoundToInt((pointer.x-press.x)/26),1,resizeLimit);
   else if(dragging)landing=BoardLogic.Target(g,sizes,pos.x,pos.y,grabCol<0);
   if(e.rawType!=EventType.MouseUp||e.button!=0)return;
   try{
    if(inside&&dragging){
     var result=BoardLogic.Split(pool,sizes);
     if(resizing?BoardLogic.Resize(result,grabRow,resizeCount):BoardLogic.Move(result,grabRow,grabCol,landing))CommitRows(result);
    }else if(inside&&grabCol>=0){
     int i=grabCol;for(int j=0;j<grabRow;j++)i+=sizes[j];
     Say(pool[i].Name+" · UID "+pool[i].Uid);
    }
   }finally{CancelDrag();if(e.type!=EventType.Used)e.Use();}
  }
  string RowCaption(List<Recipe> pool,int start,int count,int row){
   int first=RecipeCategories.Of(pool[start]);
   for(int i=1;i<count;i++)if(RecipeCategories.Of(pool[start+i])!=first)return "第 "+(row+1)+" 行    ·    "+count+" 道";
   return RecipeCategories.Labels[first]+"    ·    "+count+" 道";
  }
  void PaintRows(GridPlan g,List<Recipe> pool,List<int> sizes,Vector2 pos,bool inside,float dt,float vw,float vh,bool editable){
   bool preview=dragging&&inside&&!resizing,whole=dragging&&!resizing&&grabCol<0;

   float span=whole?g.RowBands[grabRow+1].Y-g.RowBands[grabRow].Y:0;
   int start=0,heldStart=-1,heldCount=0;
   float heldWidth=0;
   if(preview&&!whole){
    int source=grabCol;
    for(int i=0;i<grabRow;i++)source+=sizes[i];
    heldWidth=g.Items[source].Bounds.W;
   }
   for(int row=0;row<sizes.Count;row++){
    float shift=0;
    if(preview&&whole){
     if(row>=landing.Row&&row<grabRow)shift=span;
     if(row>grabRow&&row<landing.Row)shift=-span;
    }
    var band=g.RowBands[row];
    string firstKey=pool[start].Key;
    var header=Animate("row:"+firstKey,0,band.Y+shift,dt);
    if(whole&&row==grabRow){heldStart=start;heldCount=sizes[row];header.y=pos.y-grabOffset.y;header.vy=0;}
    else if(header.y+band.H>=gridScroll.y&&header.y<=gridScroll.y+vh){
     PaintBand(header.y,vw,rowCaptions[row],editable,false,resizeCount,dragging&&resizing&&row==grabRow);
    }
    for(int col=0;col<sizes[row];col++){
     int i=start+col;var it=g.Items[i];var b=it.Bounds;
     if(dragging&&row==grabRow&&(whole||col==grabCol)){
      if(!whole){heldStart=i;heldCount=1;}
      continue;
     }
     float target=preview&&!whole?BoardLogic.PreviewX(g,i,col,row,grabRow,grabCol,heldWidth,landing):b.X;
     var motion=Animate(pool[i].Key,target,b.Y+shift,dt);
     b.X=motion.x;b.Y=motion.y;
     if(!InView(b,gridScroll,vw,vh))continue;
     PaintCard(it,pool[i],null,b.X,b.Y,false);
     if(dragging&&resizing&&row==grabRow&&col>=resizeCount)Fill(Art.R(b),new Color(shell.r,shell.g,shell.b,.65f));
     if(editable&&!dragging&&inside&&Art.R(b).Contains(pos))Fill(new Rect(b.X+7,b.Y+1,b.W-14,2),mint);
    }
    start+=sizes[row];
   }
   var end=g.RowBands[sizes.Count];
   if(editable)GUI.Label(new Rect(gridScroll.x+8,end.Y,vw-16,end.H),"＋   拖到这里另起一行",g.NaturalWidths?onAccent:small);
   if(heldStart<0)return;
   if(preview){
    var band=g.RowBands[landing.Row];
    if(landing.InsertRow){
     float marker=band.Y;
     if(whole&&landing.Row>grabRow)marker-=span;
     Fill(new Rect(gridScroll.x,marker,vw,4),mint);

    }else{
     int first=0;for(int i=0;i<landing.Row;i++)first+=sizes[i];
     float gap=BoardLogic.SlotX(g,first,sizes[landing.Row],landing.Slot);
     if(landing.Row==grabRow&&landing.Slot>grabCol)gap-=heldWidth+Design.Gap;
     float left=Mathf.Clamp(gap,gridScroll.x,gridScroll.x+vw-4);
     Fill(new Rect(left,band.Bottom+6,4,g.RowBands[landing.Row+1].Y-band.Bottom-18),mint);
    }
   }
   float y=pos.y-grabOffset.y;
   if(whole)PaintBand(y,vw,rowCaptions[grabRow],true,true);
   for(int j=0;j<heldCount;j++){
    int i=heldStart+j;var it=g.Items[i];
    float tx=whole?it.Bounds.X:pos.x-grabOffset.x;
    float ty=whole?y+it.Bounds.Y-g.RowBands[grabRow].Y:y-4;
    var m=Animate(pool[i].Key,tx,ty,0);
    m.x=tx;m.y=ty;m.vx=m.vy=0;
    if(InView(new Box(tx,ty,it.Bounds.W,it.Bounds.H),gridScroll,vw,vh))PaintCard(it,pool[i],null,tx,ty,true);
   }
  }
  Motion Animate(string key,float x,float y,float dt){
   Motion m;
   if(!movement.TryGetValue(key,out m)){m=new Motion(x,y);movement.Add(key,m);}
   else m.Move(x,y,dt);
   return m;
  }
  void PaintBand(float y,float width,string caption,bool editable,bool held,int size=0,bool resizingThis=false){
   float x=gridScroll.x;
   Fill(new Rect(x,y,width,30),held?lightAccent:panel);
   Fill(new Rect(x,y,2,30),mint);
   GUI.Label(new Rect(x+12,y,width-180,30),(editable?"≡    ":"")+caption,body);
   if(editable){
    if(resizingThis||held)Fill(new Rect(x+width-155,y,155,30),resizingThis?accent:lightAccent);
    GUI.Label(new Rect(x+width-155,y,155,30),held?"正在移动整行":resizingThis?"松开设为 "+size+" 道":dragging&&grabCol>=0?"拖到此处新建一行":"↔  拖动调整张数",resizingThis?onAccent:mini);
   }
  }
  void PaintCard(GridItem it,Recipe recipe,Order order,float x,float y,bool lifted){
   var b=new Rect(x,y,it.Bounds.W,it.Bounds.H);var p=it.Plan;
   if(lifted){
    Fill(new Rect(x+4,y+7,b.width,b.height),new Color(0,0,0,.18f));
    Fill(new Rect(x-2,y-2,b.width+4,b.height+4),p.Strips==null?mint:lightAccent);
   }
   if(p.Strips==null||p.Decorated)cardStyle.Draw(b,GUIContent.none,false,false,false,false);
   if(order!=null){
    int seq=selectedMatch.Orders.IndexOf(order)+1;
    var meta=Art.R(p.Meta,x,y);
    Fill(new Rect(meta.x,meta.y,54,meta.height),lightAccent);
    GUI.Label(new Rect(meta.x,meta.y,54,meta.height),"#"+seq,cardScore);
    var text=p.Reduced?order.Seconds.ToString("0.0")+"s · "+TeamLabel(order.Team)+" · "+(order.Phase<0?"?":"P"+(order.Phase+1)):
     order.Seconds.ToString("0.0")+" 秒   ·   "+TeamLabel(order.Team)+"   ·   "+(order.Phase<0?"阶段未知":"阶段 "+(order.Phase+1));
    GUI.Label(new Rect(meta.x+62,meta.y,meta.width-62,meta.height),FitText(text,small,meta.width-62),small);
   }
   if(p.Strips!=null){
    if(p.Decorated){
      cardTitle.fontSize=p.TitleSize;var label=string.IsNullOrEmpty(recipe.Name)?recipe.Raw:recipe.Name;
      GUI.Label(Art.R(p.Name,x,y),FitText(label,cardTitle,p.Name.W),cardTitle);
      if(art!=null&&recipe.Score>=0)art.DrawCoin(Art.R(p.PriceIcon,x,y));
      GUI.Label(Art.R(p.PriceNumber,x,y),RecipeCategories.PriceText(recipe),cardScore);
     }
     if(art!=null)art.DrawOrder(p,x,y);
    if(!dragging&&b.Contains(Event.current.mousePosition)){
     hoveredCard=(string.IsNullOrEmpty(recipe.Name)?recipe.Raw:recipe.Name)
      +(recipe.Score>=0?"    ·    售价 "+recipe.Score:"");
     if(order!=null)hoveredCard+="    ·    "+order.Seconds.ToString("0.0")+" 秒    ·    "+TeamLabel(order.Team)+"    ·    "+(order.Phase<0?"阶段未知":"阶段 "+(order.Phase+1));
    }
    return;
   }
   cardTitle.fontSize=p.TitleSize;
   string titleText=string.IsNullOrEmpty(recipe.Name)?recipe.Raw:recipe.Name;
   if(p.Name.H>=45){
    float mid=p.Name.H/2;
    string first=FitText(titleText,cardTitle,p.Name.W);
    if(first!=titleText&&first.Length>1){
     int split=first.Length-1;
     GUI.Label(new Rect(x+p.Name.X,y+p.Name.Y,p.Name.W,mid),titleText.Substring(0,split),cardTitle);
     GUI.Label(new Rect(x+p.Name.X,y+p.Name.Y+mid,p.Name.W,mid),FitText(titleText.Substring(split),cardTitle,p.Name.W),cardTitle);
    }else GUI.Label(Art.R(p.Name,x,y),first,cardTitle);
   }else GUI.Label(Art.R(p.Name,x,y),FitText(titleText,cardTitle,p.Name.W),cardTitle);
   var score=Art.R(p.Score,x,y);
   Fill(new Rect(score.x,score.y+(score.height-24)/2,score.width,24),lightAccent);
   if(art!=null&&recipe.Score>=0)art.DrawCoin(Art.R(p.PriceIcon,x,y));
   GUI.Label(Art.R(p.PriceNumber,x,y),RecipeCategories.PriceText(recipe),cardScore);
   Fill(new Rect(x+10,y+p.Name.Bottom+2,b.width-20,1),line);
   if(art!=null)art.Draw(p,x,y,Fill);
   int ing=0,tools=0,dish=0,unknown=0;
   foreach(var icon in p.Icons){
    if(icon.Icon.Role==IconRole.Ingredient)ing++;else if(icon.Icon.Role==IconRole.Tool)tools++;else if(icon.Icon.Role==IconRole.Unknown)unknown++;else dish++;
   }
   if(p.Reduced){
    if(!dragging&&b.Contains(Event.current.mousePosition))
     hoveredCard=titleText+"    ·    "+"食材 "+ing+"    ·    加工 "+tools+(unknown>0?"    ·    未分类 "+unknown:"")+"    ·    左侧成品，右侧食材和工序";
    if(dish==0)GUI.Label(Art.R(p.DishLabel,x,y),"缺图",mini);
    return;
   }
   GUI.Label(Art.R(p.DishLabel,x,y),dish>0?"成品":"图卡暂缺",mini);
   GUI.Label(Art.R(p.IngredientsLabel,x,y),p.HasIngredients?"食材  "+ing:dish==0?"食材暂无法读取":p.HasUnknown?"食材未确认":"食材未列",category);
   if(p.HasTools)GUI.Label(Art.R(p.ToolsLabel,x,y),"加工  "+tools,category);
   if(p.HasUnknown)GUI.Label(Art.R(p.UnknownLabel,x,y),"未分类图标  "+unknown,category);
  }
 }
}
