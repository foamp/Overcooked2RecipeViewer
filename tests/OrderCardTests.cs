using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using RecipeViewerNext;
using Ticket=RecipeViewerNext.NativeTicketLayout.Ticket;

static class OrderCardTests {
 static bool Inside(Box b,Box region)=>b.X>=region.X-.01f&&b.Y>=region.Y-.01f&&b.Right<=region.Right+.01f&&b.Bottom<=region.Bottom+.01f;
 static void Verify(CardPlan p,Ticket ticket){
  if(p.Strips.Count!=ticket.Bands.Count||p.Icons.Count!=ticket.Bands.Sum(b=>b.Main.Count+b.Mods.Count))throw new Exception("Lost order icons");
  foreach(var b in p.Strips)if(!Inside(b,p.Bounds)||b.Y<p.Meta.Bottom)throw new Exception("Clipped strip");
  foreach(var i in p.Icons){
   var b=i.Image;
   if(!Inside(b,p.Bounds)||b.Y<p.Meta.Bottom)throw new Exception("Clipped icon "+i.Icon.Path);
   if(i.Icon.Role!=IconRole.Dish&&!p.Strips.Skip(1).Any(strip=>Inside(b,strip)))throw new Exception("Detached ingredient "+i.Icon.Path);
  }
 }
 internal static void Run(Catalog cat,List<Recipe> ordered,Dictionary<string,Ticket> tickets,string json,string dir,Action<bool,string> check){
  foreach(Density density in Enum.GetValues(typeof(Density))){
   foreach(var t in tickets.Values)for(int percent=60;percent<=100;percent++){
    Verify(OrderCards.Create(t,density,percent,false),t);
    Verify(OrderCards.Create(t,density,percent,true),t);
   }
   check(true,"native screen and history bounds for all 286 recipes, zoom 60-100 "+density);
  }
  CardPlan Face(Recipe r)=>OrderCards.Create(tickets[r.Key],Density.Compact,Design.DefaultCardPercent,false);
  var cards=ordered.Select(Face).ToList();
  var sizes=RecipeCategories.GroupSizes(ordered);
  var original=sizes.ToArray();
  var grid=OrderCards.Arrange(cards,sizes,1150);
  check(grid.RowBands.Count==sizes.Count+1&&grid.NaturalWidths&&sizes.SequenceEqual(original),"native cards preserve row boundaries and header handles");
  int start=0;
  for(int row=0;row<sizes.Count;row++){
   int n=sizes[row];
   for(int col=0;col<n;col++){
    var b=grid.Items[start+col].Bounds;
    var before=BoardLogic.Target(grid,sizes,b.X+1,b.Y+4,false);
    var after=BoardLogic.Target(grid,sizes,b.Right-1,b.Y+4,false);
    if(before.Row!=row||before.Slot!=col||after.Slot!=col+1||b.Bottom>grid.RowBands[row+1].Y||
       (col>0&&b.X<grid.Items[start+col-1].Bounds.Right))throw new Exception("Variable hit target");
   }
   check(BoardLogic.Target(grid,sizes,0,grid.RowBands[row].Y+4,true).Row==row,"whole ticket row target "+row);
   start+=n;
  }
  check(start==34,"both edges of each variable-width card resolve the correct gap");
  var mixed=OrderCards.Arrange(cards,new[]{7,27},900);
  var held=mixed.Items[6].Bounds;
  check(held.W>mixed.Items[0].Bounds.W&&BoardLogic.PreviewX(mixed,8,1,1,0,6,held.W,new DropSite(1,1))==
   mixed.Items[8].Bounds.X+held.W+Design.Gap,"moving wide card over narrow card opens space for the held width");
  check(BoardLogic.SlotX(mixed,0,7,7)==held.Right+Design.Gap,"natural row end insertion");
  check(OrderCards.Arrange(cards,new[]{34},940).Width>940,"one long manual row stays horizontally scrollable");
  foreach(float w in new[]{540,760,940,1270}){
   var packed=OrderCards.Wrap(cards,w);
   var auto=OrderCards.Arrange(cards,packed,w);
   check(auto.Width<=w-20+.01f&&auto.Items.Count==34&&packed.Max()>Design.Capacity(w,Density.Compact,75),"original cards auto-pack by actual widths at "+w);
  }
  var history=cards.Select((_,i)=>OrderCards.Create(tickets[ordered[i%5].Key],Density.Compact,75,true)).ToList();
  var hg=OrderCards.Arrange(history,null,740);
  check(hg.Items.Count==34&&hg.Items.All(i=>i.Plan.Meta.W>=154)&&hg.RowBands.Count==0,"history repeated orders keep readable metadata and no edit handles");
  var root=OC2CustomOrderMod.Config.SimpleJson.ParseObject(json);
  var data=J.D(J.G(root,"cards"));var theme=J.D(J.G(root,"theme"));
  var test=cat.Levels.Single(l=>l.Scene=="s_test_level");
  void Preview(string name,bool packed,bool hist){
   var recipes=hist?ordered.Take(12).ToList():ordered;
   var plans=hist?recipes.Select(r=>OrderCards.Create(tickets[r.Key],Density.Compact,75,true)).ToList():cards;
   LayoutPreview.Write(Path.Combine(dir,name+".html"),2048,1152,test,recipes,data,theme,hist,hist,"搜索菜名 / 食材 / 工序","默认分类",cat.Levels,null,Density.Compact,!hist,false,75,packed,plans,name=="settings");
  }
  Preview("settings",false,false);Preview("orders",false,false);Preview("orders-packed",true,false);Preview("orders-history",false,true);
  LayoutPreview.Write(Path.Combine(dir,"v157-wide-160.html"),2048,1152,test,ordered,data,theme,false,false,"","",cat.Levels,null,Density.Compact,true,false,75,false,cards,false,1.6f);
  LayoutPreview.Write(Path.Combine(dir,"v157-small-160.html"),1280,720,test,ordered,data,theme,false,true,"","",cat.Levels,null,Density.Compact,true,false,75,false,cards,false,1.6f);
  LayoutPreview.Write(Path.Combine(dir,"v157-edit.html"),1280,720,test,ordered,data,theme,false,true,"","",cat.Levels,null,Density.Compact,true,false,75,false,cards,false,1.6f,true);
  LayoutPreview.Write(Path.Combine(dir,"v157-sort.html"),2048,1152,test,ordered,data,theme,false,false,"","",cat.Levels,null,Density.Compact,true,false,75,false,cards,false,1.6f,false,true);
  LayoutPreview.Write(Path.Combine(dir,"v157-focus.html"),1280,720,test,ordered,data,theme,false,false,"","",cat.Levels,null,Density.Compact,true,true,75,false,cards,false,1.6f);
  var multi=cat.Levels.Where(l=>l.Phases.Count>1).OrderByDescending(l=>l.Phases.Count).First();
  var multiRecipes=RecipeCategories.Order(multi.All(),SortMode.Category);var multiPlans=multiRecipes.Select(r=>OrderCards.Create(tickets[r.Key],Density.Compact,75,false)).ToList();
  LayoutPreview.Write(Path.Combine(dir,"v157-multiphase.html"),1280,720,multi,multiRecipes,data,theme,false,true,"","",cat.Levels,null,Density.Compact,true,false,75,false,multiPlans,false,1.6f);

 }
}
