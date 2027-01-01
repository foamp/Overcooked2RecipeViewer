using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Globalization;
using RecipeViewerNext;
public static class LayoutPreview {
 static string F(float n){return n.ToString("0.##",CultureInfo.InvariantCulture);}
 static string E(string s){return PortableExport.Escape(s);}
 static void Rect(StringBuilder s,Box r,string c,float radius=0,string stroke=null){s.Append("<rect x='"+F(r.X)+"' y='"+F(r.Y)+"' width='"+F(r.W)+"' height='"+F(r.H)+"' rx='"+F(radius)+"' fill='"+c+"'"+(stroke==null?"":" stroke='"+stroke+"'")+" />");}
 static void Text(StringBuilder s,Box r,string val,int font,string color,bool bold=false,bool center=false){s.Append("<text x='"+F(center?r.X+r.W/2:r.X+2)+"' y='"+F(r.Y+r.H/2)+"' dominant-baseline='central' "+(center?"text-anchor='middle' ":"")+" font-size='"+font+"' fill='"+color+"' "+(bold?"font-weight='700' ":"")+">"+E(val)+"</text>");}
 static void Btn(StringBuilder s,Box r,string val,bool sel=false){Rect(s,r,sel?Design.Accent:Design.Paper,5,sel?Design.Accent:Design.Line);Text(s,r,val,14,sel?"#FFFFFF":Design.Ink,sel,true);}
 static void Quiet(StringBuilder s,Box r,string val,bool selected=false){if(selected)Rect(s,r,Design.LightAccent,5,Design.Line);Text(s,r,val,14,Design.Ink,selected,true);}
 static void Search(StringBuilder s,Box r,string val){Rect(s,r,Design.Paper,6,Design.Line);Text(s,new Box(r.X+9,r.Y,r.W-18,r.H),val,13,Design.Muted);}
 static void Image(StringBuilder s,Box r,string path,bool fit){if(string.IsNullOrEmpty(path))return;s.Append("<image x='"+F(r.X)+"' y='"+F(r.Y)+"' width='"+F(r.W)+"' height='"+F(r.H)+"' href='../../src/Assets"+E(path)+"' preserveAspectRatio='"+(fit?"xMidYMid meet":"none")+"' />");}
 public static void Write(string path,float sw,float sh,Level level,IList<Recipe> recipes,Dictionary<string,object> cards,Dictionary<string,object> theme,bool history,bool sidebar,string filter,string subtitle,IList<Level> allLevels=null,IList<int> rows=null,Density density=Density.Comfortable,bool grouped=false,bool focus=false,int percent=Design.DefaultCardPercent,bool pack=false,IList<CardPlan> orders=null,bool settings=false,float requestedScale=Design.DefaultScale,bool editTools=false,bool sortTools=false){
  float scale=Design.Scale(sw,sh,requestedScale);Box window=Design.Window(sw,sh,scale);var main=Design.MainPane(window,sidebar,history);
  var visuals=recipes.Select(r=>RecipeVisual.Read(cards[r.Key])).ToList();
  int phases=level.Phases.Count>1?level.Phases.Count(p=>p.Index>=0):0; Box grid=history?Design.HistoryGrid(main):focus?Design.FocusGrid(main):Design.CatalogGrid(main,phases,editTools,sortTools);
  if(!history&&rows==null)rows=grouped?RecipeCategories.GroupSizes(recipes.ToList()):BoardLogic.Wrap(recipes.Count,3);
  if(pack)rows=orders!=null?OrderCards.Wrap(orders,grid.W):BoardLogic.Wrap(recipes.Count,Design.Capacity(grid.W,density,percent));
  var layout=orders!=null?OrderCards.Arrange(orders,rows,grid.W):rows!=null?GridPlan.BuildRows(visuals,rows,grid.W,true,density,percent):grouped?GridPlan.BuildGroups(visuals,RecipeCategories.GroupSizes(recipes.ToList()),grid.W,density):GridPlan.Build(visuals,grid.W,history,density,percent);
  var s=new StringBuilder();s.Append("<!DOCTYPE html><meta charset='utf-8'><title>Overcooked2RecipeViewer 1.5.7 渲染验收</title><style>body,html{margin:0;background:#202A30}svg{display:block;font-family:'Microsoft YaHei UI','Segoe UI',sans-serif}</style><svg xmlns='http://www.w3.org/2000/svg' width='"+F(sw)+"' height='"+F(sh)+"' viewBox='0 0 "+F(sw/scale)+" "+F(sh/scale)+"'>");
  Rect(s,new Box(0,0,sw/scale,sh/scale),"#202A30");s.Append("<g transform='translate("+F(window.X)+" "+F(window.Y)+")'>");
  Rect(s,new Box(0,0,window.W,window.H),Design.Shell,0);Rect(s,new Box(0,0,window.W,4),Design.Accent);
  Text(s,new Box(22,8,148,38),"菜谱查看",24,Design.Ink,true);
  Text(s,new Box(164,10,320,34),"Overcooked! 2",12,Design.Muted);
  Btn(s,new Box(window.W-94,10,74,34),"关闭 ×");Quiet(s,new Box(window.W-231,10,128,34),"记录：开启",true);
  string[] tabs={"当前关卡","全部关卡","对局历史","界面设置"};
  for(int i=0;i<4;i++){bool selected=i==(settings?3:history?2:sidebar?1:0);Text(s,new Box(20+i*128,49,120,33),tabs[i],14,selected?Design.Ink:Design.Muted,selected,true);if(selected)Rect(s,new Box(32+i*128,82,96,2),Design.Accent);}
  if(!settings){
  if(!history)Quiet(s,new Box(window.W-482,49,102,33),pack?"恢复分行":"自动铺满",pack);
  float zx=window.W-364;
  Text(s,new Box(zx,49,106,32),"卡片 "+percent+"%",14,Design.Ink);
  Btn(s,new Box(zx+103,49,33,32),"−");Btn(s,new Box(zx+296,49,33,32),"+");
  Rect(s,new Box(zx+145,63,141,4),Design.Line,2);
  Rect(s,new Box(zx+145,63,(percent-60)*141/40f,4),Design.Accent,2);
  Rect(s,new Box(zx+145+(percent-60)*129/40f,58,12,14),Design.Accent,3);
  }
  Rect(s,new Box(20,86,window.W-40,1),Design.Line);
  if(settings){
   float x=28,y=Design.HeadEnd;
   void Label(float dx,float dy,string title,int font=17)=>Text(s,new Box(x+dx,y+dy,390,30),title,font,Design.Ink,true);
   void Slider(float dx,float dy,float w,float ratio){
    float ax=x+dx,ay=y+dy;
    Rect(s,new Box(ax,ay+9,w,5),Design.Muted,2);
    Rect(s,new Box(ax+(w-12)*ratio,ay+4,12,15),Design.Accent,3);
   }
   Label(0,6,"界面设置",24);Label(0,50,"主题配色（即时生效）");
   string[] themes={"奶油暖色","厨房深色","海洋蓝色","炭灰色"};
   for(int i=0;i<themes.Length;i++)Btn(s,new Box(x+i*142,y+88,134,38),themes[i],i==0);
   Label(0,144,"界面大小：150%");Slider(2,185,400,2f/3);
   Label(0,225,"游戏背景遮罩：70%");Slider(2,266,400,.7f);
   Label(432,144,"图卡密度：紧凑");
   for(int i=0;i<3;i++)Btn(s,new Box(x+432+i*95,y+185,90,32),new[]{"紧凑","舒适","大图"}[i],i==0);
   Text(s,new Box(x+432,y+244,106,32),"卡片 75%",14,Design.Ink);
   Btn(s,new Box(x+535,y+244,33,32),"−");Slider(577,249,141,.375f);Btn(s,new Box(x+728,y+244,33,32),"+");
   Label(0,304,"屏幕卡片");Label(432,304,"PNG 导出");
   Btn(s,new Box(x,y+341,150,36),"新版图卡");Btn(s,new Box(x+158,y+341,150,36),"原版订单",true);
   Btn(s,new Box(x+432,y+341,136,36),"详细图卡");Btn(s,new Box(x+576,y+341,136,36),"原版订单",true);
   Text(s,new Box(x,y+384,740,27),"按食材分组显示厨具，悬停查看菜名和售价。",12,Design.Muted);
   Btn(s,new Box(x,y+428,142,36),"恢复默认");
   Text(s,new Box(x+162,y+428,530,36),"默认界面 150%    ·    卡片 75%    ·    紧凑    ·    遮罩 70%",14,Design.Ink);
   var frame=new Box(814,y+48,Math.Min(352,window.W-842),332);
   Rect(s,frame,Design.Paper,6,Design.Line);Text(s,new Box(frame.X,frame.Y+10,frame.W,30),"原版订单",13,Design.Ink,true,true);
   Rect(s,new Box(frame.X+8,frame.Y+48,frame.W-16,frame.H-94),"#F0E8D9");
   var sample=orders[recipes.ToList().FindIndex(r=>r.Raw=="BeefBurgerMax")];
   float cx=frame.X+(frame.W-sample.Bounds.W)/2,cy=frame.Y+(frame.H-sample.Bounds.H)/2;
   for(int i=sample.Strips.Count-1;i>=0;i--)Image(s,sample.Strips[i].At(cx,cy),J.S(J.G(J.D(J.G(theme,i==0?"top":"lower")),"src")),false);
   foreach(var ic in sample.Icons)Image(s,ic.Image.At(cx,cy),ic.Icon.Path,true);
   Text(s,new Box(frame.X,frame.Bottom-40,frame.W,32),"点击预览切换屏幕样式",12,Design.Muted,false,true);
  }else{
  if(sidebar){
   float side=history?Design.HistorySide:Design.Side;
   Rect(s,new Box(20,Design.HeadEnd,side,window.H-Design.HeadEnd-Design.Foot),Design.Panel);
   if(history){
    Text(s,new Box(32,94,side-24,34),"对局记录",17,Design.Ink,true);
    Text(s,new Box(32,128,side-24,23),"本机保存    ·    最近的在前",12,Design.Muted);
    Btn(s,new Box(29,158,side-18,38),"●   本局进行中      "+recipes.Count+" 单",true);
    for(int i=0;i<3;i++){
     float x=29,y=206+i*HistoryLayout.Pitch,w=side-38;
     Rect(s,new Box(x,y,w,HistoryLayout.Height),Design.Paper,6,Design.Line);
     Text(s,HistoryLayout.Title(w).At(x,y),i==2?"海滩 1-2":"测试 1",14,Design.Ink);
     Text(s,HistoryLayout.Count(w).At(x,y),(4+i)+" 单",12,Design.Accent,true,true);
     Text(s,HistoryLayout.Time(w).At(x,y),"12-31  22:"+(41-i)+"     ·     1 人",12,Design.Muted);
     Text(s,HistoryLayout.Status(w).At(x,y),i==0?"未正常结束 / 快照恢复":"离开 / 切换关卡",12,Design.Muted);
    }
    Btn(s,new Box(29,window.H-79,76,32),"上一页");Text(s,new Box(105,window.H-79,90,32),"1 / 1",12,Design.Muted,false,true);
    Btn(s,new Box(195,window.H-79,76,32),"下一页");
   }else{
    Text(s,new Box(30,98,side-20,26),"选择关卡 · 204",17,Design.Ink,true);
    Search(s,new Box(30,130,side-20,32),"搜索关卡 / 场景");
    Quiet(s,new Box(30,168,(side-27)/2,30),"全部",true);Quiet(s,new Box(37+(side-27)/2,168,(side-27)/2,30),"★ 收藏");
    Text(s,new Box(33,210,side-26,28),level.Group,12,Design.Muted);
    float yy=240;foreach(var l in allLevels.Where(l=>l.Group==level.Group).Take(8)){
     var row=new Box(30,yy,side-20,30);if(l.Key==level.Key)Rect(s,row,Design.LightAccent,5,Design.Line);Text(s,new Box(row.X+9,row.Y,row.W-18,row.H),l.Name+"  ·  "+l.All().Count,14,Design.Ink,l.Key==level.Key);yy+=32;
    }
   }
  }
  float mx=main.X+4,my=main.Y,mw=main.W-8;
  Text(s,history?new Box(mx,my,mw-235,36):focus?new Box(mx,my,mw-352,32):Design.CatalogTitle(main),level.Name,24,Design.Ink,true);
  if(history){
   Text(s,new Box(mx,my+38,mw,24),"12-31  22:41    ·    "+recipes.Count+" 单    ·    1 人    ·    进行中",12,Design.Muted);
   Btn(s,new Box(mx+mw-220,my+3,106,32),"时间列表");Btn(s,new Box(mx+mw-108,my+3,108,32),"复制菜序",true);
   Search(s,new Box(mx,my+66,mw-212,34),"搜索菜名 / 原名");
   Btn(s,new Box(mx+mw-204,my+66,120,34),"全部队伍  ›");Btn(s,new Box(mx+mw-76,my+66,76,34),"清空");
   Text(s,new Box(mx,my+102,mw,26),"按出单时间排列    ·    显示 "+recipes.Count+" / "+recipes.Count+" 单    ·    保留原始序号",12,Design.Muted);
  }else{
   Text(s,Design.CatalogSubtitle(main),level.Group+"  ·  当前实际配置   /   "+recipes.Count+" 道菜",12,Design.Muted);
   if(focus){
    if(!level.Key.StartsWith("live_"))Quiet(s,new Box(main.Right-328,my+4,90,32),"☆ 收藏");
    Quiet(s,Design.CatalogCopyButton(main),"图卡 · "+(density==Density.Compact?"紧凑":"舒适"));
    Quiet(s,Design.CatalogShareButton(main),"恢复工具栏",true);
   }else{
    Quiet(s,Design.CatalogCopyButton(main),"复制菜谱");Btn(s,Design.CatalogShareButton(main),"导出分享",true);
    if(phases>0){Quiet(s,new Box(mx,my+54,80,30),"全部阶段",true);int ix=0;foreach(var ph in level.Phases.Where(p=>p.Index>=0))Quiet(s,Design.CatalogPhaseButton(main,ix++),"阶段 "+(ph.Index+1));}
    float yy=Design.CatalogToolsY(main,phases);Rect(s,new Box(mx,yy-1,mw,1),Design.Line);
    Quiet(s,Design.CatalogTool(main,phases,0,sidebar),"排序 · "+(grouped?"分类":"我的布局")+(sortTools?"  ▴":"  ▾"),sortTools);
    Quiet(s,Design.CatalogTool(main,phases,1,sidebar),"图卡 · "+(density==Density.Compact?"紧凑":"舒适"));
    Quiet(s,Design.CatalogTool(main,phases,2,sidebar),"布局编辑"+(editTools?"  ▴":"  ▾"),editTools);
    Quiet(s,Design.CatalogTool(main,phases,3,sidebar),"☆ 收藏");
    Quiet(s,Design.CatalogTool(main,phases,4,sidebar),"专注视图");
    if(sidebar)Quiet(s,Design.CatalogTool(main,phases,5,true),"收起关卡栏");
    yy+=42;
    if(sortTools){
     Quiet(s,new Box(mx,yy,84,31),"我的布局",!grouped);
     string[] items={"分类","售价↓","名称","原版","旧排序","工序"};
     for(int i=0;i<6;i++)Quiet(s,new Box(mx+90+i*67,yy,62,31),items[i],grouped&&i==0);
     yy+=38;
    }
    if(editTools){
     Text(s,new Box(mx,yy,46,31),"每行",14,Design.Ink);Search(s,new Box(mx+44,yy,58,31),"自由");
     Rect(s,new Box(mx+112,yy+14,118,4),Design.Muted,2);Rect(s,new Box(mx+118,yy+9,12,14),Design.Accent,3);
     Btn(s,new Box(mx+240,yy,68,31),"应用");
     Quiet(s,new Box(main.Right-350,yy,56,31),"撤销");Btn(s,new Box(main.Right-288,yy,88,31),"保存布局");Quiet(s,new Box(main.Right-194,yy,88,31),"恢复分类");Quiet(s,new Box(main.Right-100,yy,96,31),"布局方案");
    }
   }
  }
  s.Append("<defs><clipPath id='panel'><rect x='"+F(grid.X)+"' y='"+F(grid.Y)+"' width='"+F(grid.W)+"' height='"+F(grid.H)+"'/></clipPath></defs><g clip-path='url(#panel)'>");
  string top=J.S(J.G(J.D(J.G(theme,"top")),"src")),lower=J.S(J.G(J.D(J.G(theme,"lower")),"src"));
  if(orders!=null&&!history)Rect(s,new Box(grid.X,grid.Y,grid.W-20,Math.Min(layout.Height,grid.H)),"#F0E8D9");
  if(rows!=null){
   int start=0;
   for(int ri=0;ri<rows.Count;ri++){
    var band=layout.RowBands[ri].At(grid.X,grid.Y);
    Rect(s,band,Design.Panel);Rect(s,new Box(band.X,band.Y,2,30),Design.Accent);
    Text(s,new Box(band.X+12,band.Y,grid.W-200,30),"≡    "+(grouped&&!pack?RecipeCategories.Label(recipes[start]):"第 "+(ri+1)+" 行")+"    ·    "+rows[ri]+" 道",14,Design.Ink);
    var handle=new Box(grid.Right-175,band.Y,155,30);Text(s,handle,"↔  拖动调整张数",12,Design.Muted,false,true);
    start+=rows[ri];
   }
  }
  foreach(var it in layout.Items){if(it.Bounds.Y>=grid.H)break;float x=grid.X+it.Bounds.X,y=grid.Y+it.Bounds.Y;var recipe=recipes[it.Index];var visual=visuals[it.Index];var p=it.Plan;if(p.Strips==null)Rect(s,it.Bounds.At(grid.X,grid.Y),Design.Paper,8,Design.Line);
   if(history){var meta=p.Meta.At(x,y);var tag=new Box(meta.X,meta.Y,54,25);Rect(s,tag,Design.LightAccent);Text(s,tag,"#"+(it.Index+1),12,Design.Accent,true,true);Text(s,new Box(meta.X+62,meta.Y,meta.W-62,25),(4+10*it.Index)+(p.Reduced?".0s · 队 1 · P1":".0 秒   ·   队 1   ·   阶段 1"),12,Design.Muted);}
   if(p.Strips!=null){
    for(int i=p.Strips.Count-1;i>=0;i--)Image(s,p.Strips[i].At(x,y),i==0?top:lower,false);
    foreach(var ic in p.Icons)Image(s,ic.Image.At(x,y),ic.Icon.Path,true);
    continue;
   }
   Text(s,p.Name.At(x,y),string.IsNullOrEmpty(visual.Name)?recipe.Name:visual.Name,p.TitleSize,Design.Ink,true);
   var sc=p.Score.At(x,y);Rect(s,new Box(sc.X,sc.Y+Math.Max(0,(sc.H-22)/2),sc.W,22),Design.LightAccent,5);if(recipe.Score>=0)Image(s,p.PriceIcon.At(x,y),"/cards/coin.png",true);Text(s,p.PriceNumber.At(x,y),RecipeCategories.PriceText(recipe),12,Design.Accent,true,true);
   Rect(s,new Box(x+10,y+p.Name.Bottom+2,it.Bounds.W-20,1),Design.Line);
   if(!p.Reduced){Text(s,p.DishLabel.At(x,y),"成品",12,Design.Muted,false,true);Text(s,p.IngredientsLabel.At(x,y),p.HasIngredients?"食材  "+visual.Ingredients.Count:"食材 · 原版未列",12,Design.Muted,true);if(p.HasTools)Text(s,p.ToolsLabel.At(x,y),"加工  "+visual.Tools.Count,12,Design.Muted,true);}
   foreach(var ic in p.Icons){Image(s,ic.Slot.At(x,y),ic.Icon.Role==IconRole.Dish?top:lower,false);Image(s,ic.Image.At(x,y),ic.Icon.Path,true);if(p.ShowGroups&&ic.Icon.Role!=IconRole.Dish&&ic.Icon.Group>=0){var sr=ic.Slot.At(x,y);Rect(s,new Box(sr.X+4,sr.Bottom-3,sr.W-8,2),Design.GroupColors[ic.Icon.Group%Design.GroupColors.Length]);}}
  }
  s.Append("</g>");if(layout.Height>grid.H){Rect(s,new Box(grid.Right-10,grid.Y,8,grid.H),Design.Panel,4);Rect(s,new Box(grid.Right-10,grid.Y,8,Math.Max(24,grid.H*grid.H/layout.Height)),Design.Muted,4);}
  }
  Rect(s,new Box(20,window.H-35,window.W-40,1),Design.Line);Text(s,new Box(20,window.H-31,window.W-40,26),"Insert / Esc：关闭 · 1.5.7 · 共享 C# 图卡布局渲染验收（非 Unity实机截图）",12,Design.Muted);
  s.Append("</g></svg>");File.WriteAllText(path,s.ToString(),new UTF8Encoding(false));
 }
}
