using System;
using System.Collections.Generic;
using System.Linq;
using RecipeViewerNext;

static class ZoomTests {
 static void Verify(CardPlan p,RecipeVisual art){
  if(p.Name.Right>p.Score.X||p.Meta.Bottom>p.Name.Y||p.Score.Right>p.Bounds.Right||
     p.PriceIcon.Right>p.PriceNumber.X||p.PriceNumber.Right>p.Bounds.Right||
     p.Icons.Count!=art.Dish.Count+art.Ingredients.Count+art.Tools.Count)
   throw new Exception("Card header or count: "+art.Name);
  for(int i=0;i<p.Icons.Count;i++){
   var a=p.Icons[i].Slot;
   if(a.X<0||a.Y<p.Name.Bottom||a.Right>p.Bounds.Right+.01f||a.Bottom>p.Bounds.Bottom+.01f)
    throw new Exception("Clipped icon: "+art.Name);
   for(int j=0;j<i;j++){
    var b=p.Icons[j].Slot;
    if(Math.Min(a.Right,b.Right)-Math.Max(a.X,b.X)>.01f&&Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Y,b.Y)>.01f)
     throw new Exception("Overlap: "+art.Name);
   }
  }
 }
 public static void Run(Dictionary<string,RecipeVisual> models,List<Recipe> ordered,Action<bool,string> check){
  check(Design.CardPercent(0)==60&&Design.CardPercent(200)==100&&Design.DefaultCardPercent==75,"independent zoom default and bounds");
  var sizes=RecipeCategories.GroupSizes(ordered);
  var cards=ordered.Select(x=>models[x.Key]).ToList();
  foreach(Density density in Enum.GetValues(typeof(Density))){
   for(int percent=60;percent<=100;percent++){
    float min=DensitySpec.Get(density).Min*percent/100f;
    foreach(var art in models.Values){
     Verify(CardPlan.Build(art,min,false,density,percent),art);
     Verify(CardPlan.Build(art,min,true,density,percent),art);
     if(density==Density.Compact)Verify(CardPlan.Build(art,percent==100?152:138,false,density,percent),art);
    }
   }
   check(true,"286 recipes x 41 zoom steps, catalog and history: "+density);
  }
  foreach(var res in new[]{(1280,720),(1920,1080),(2048,1152),(2560,1440)}){
   var win=Design.Window(res.Item1,res.Item2,Design.Scale(res.Item1,res.Item2,Design.DefaultScale));
   var view=Design.CatalogGrid(Design.MainPane(win,false),0,true,false);
   var history=Design.HistoryGrid(Design.MainPane(win,true,true));
   int previous=-1,previousHistory=-1;
   foreach(int percent in new[]{100,80,75,60}){
    var grid=GridPlan.BuildRows(cards,sizes,view.W,true,Density.Compact,percent);
    float vh=view.H-(grid.Width>view.W-20+.01f?20:0);
    int visible=grid.Items.Count(x=>x.Bounds.Bottom<=vh&&x.Bounds.Right<=view.W-20+.01f);
    var h=GridPlan.Build(cards,history.W,true,Density.Compact,percent);
    var fit=Design.Capacity(view.W,Density.Compact,percent);
    var packed=GridPlan.BuildRows(cards,BoardLogic.Wrap(cards.Count,fit),view.W,true,Density.Compact,percent);
    int full=packed.Items.Count(x=>x.Bounds.Bottom<=view.H&&x.Bounds.Right<=view.W-20+.01f);
    if(packed.Items.Count!=cards.Count||packed.Width>view.W-20+.01f||packed.Columns!=fit)throw new Exception("Auto fill");
    Console.WriteLine("PACKED "+res+" "+percent+"% visible="+full);
    Console.WriteLine("ZOOM "+res+" "+percent+"% visible="+visible+" auto="+fit+" history="+h.Columns);
    int start=0;
    for(int ri=0;ri<sizes.Count;ri++){
     for(int col=0;col<sizes[ri];col++){
      var item=grid.Items[start++];var b=item.Bounds;
      var hit=BoardLogic.Target(grid,sizes,b.X+1,b.Y+10,false);
      if(hit.Row!=ri||hit.Slot!=col)throw new Exception("scaled drag hit");
      Verify(item.Plan,cards[item.Index]);
     }
    }
    check(visible>=(percent==80?10:1)&&visible>=previous&&h.Columns>=previousHistory&&start==ordered.Count,
     "whole card visibility, column capacity and drag targets "+res+" "+percent+"%");
    previous=visible;previousHistory=h.Columns;
   }
  }
 }
}
