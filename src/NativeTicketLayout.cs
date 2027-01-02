using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Tile = RecipeWidgetUIController.RecipeTileData;
using Widget = RecipeWidgetUIController;

namespace RecipeViewerNext {
 // Use the game's layout functions on a private, inactive component. SetupFromOrderDefinition
 // would also subscribe to pause events and start a coroutine for a real, timed order.
 internal sealed class NativeTicketLayout {
  internal const int Unit=50;
  const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
  readonly FieldInfo treeField=typeof(Widget).GetField("m_recipeTree",Private);
  readonly MethodInfo sizes=typeof(Widget).GetMethod("BuildTileSizes",Private);
  readonly MethodInfo positions=typeof(Widget).GetMethod("BuildTilePositions",Private);
  readonly MethodInfo heights=typeof(Widget).GetMethod("CalculateSizeY",Private);
  readonly Widget widget;
  readonly Dictionary<string,object> cards;
  internal readonly string Top,Lower;

  internal sealed class Band {
   internal Box Bounds;
   internal bool Head;
   internal readonly List<string> Main=new List<string>(),Mods=new List<string>();
   internal readonly List<Sprite> NativeMain=new List<Sprite>(),NativeMods=new List<Sprite>();
  }
  internal sealed class Ticket {
   internal int Width,Height;
   internal readonly List<Band> Bands=new List<Band>();
  }
  internal NativeTicketLayout(Widget isolated,string json,Func<Sprite,string> nameOf){
   widget=isolated;
   var config=typeof(Widget).GetField("m_displayConfig",Private);
   if(config==null||treeField==null||sizes==null||positions==null||heights==null)
    throw new MissingMemberException("当前游戏缺少原版订单布局方法");
   config.SetValue(widget,new RecipeWidgetTile.DisplayConfiguration{m_levelInset=2,m_tileSpacing=3,m_yExtension=0});
   var root=OC2CustomOrderMod.Config.SimpleJson.ParseObject(json);
   cards=J.D(J.G(root,"cards"));
   var theme=J.D(J.G(root,"theme"));
   Top=J.S(J.G(J.D(J.G(theme,"top")),"src"));
   Lower=J.S(J.G(J.D(J.G(theme,"lower")),"src"));
  }

  void ReadImages(List<string> output,List<Sprite> natives,List<object> cached,List<Sprite> live,bool useLive){
   int count=useLive?(live==null?0:live.Count):cached.Count;
   for(int i=0;i<count;i++){
    var icon=i<cached.Count?J.D(cached[i]):null;
    string path=icon==null?"":J.S(J.G(icon,"src"));
    if(useLive){
     if(object.ReferenceEquals(live[i],null))throw new IOException("实时订单图标为空");
     // Live art is the exact Sprite object, not a cached image matched by name.
     natives.Add(live[i]);path="";
    } else if(string.IsNullOrEmpty(path))throw new IOException("缺少对应的订单图标");
    output.Add(path);
   }
  }
  internal Ticket Snapshot(Ticket source,Func<Sprite,string> capture){
   var result=new Ticket{Width=source.Width,Height=source.Height};
   foreach(var old in source.Bands){var b=new Band{Bounds=old.Bounds,Head=old.Head};
    for(int i=0;i<old.Main.Count;i++)b.Main.Add(old.NativeMain.Count==0?old.Main[i]:capture(old.NativeMain[i]));
    for(int i=0;i<old.Mods.Count;i++)b.Mods.Add(old.NativeMods.Count==0?old.Mods[i]:capture(old.NativeMods[i]));
    result.Bands.Add(b);
   }return result;
  }
  // The original recursive layout assumes a tree. Validate modded orders before calling it.
  static int Root(Tile[] tree){
   var parents=new int[tree.Length];
   foreach(var tile in tree)foreach(int child in tile.m_children)
    if(child<0||child>=tree.Length||++parents[child]!=1)throw new IOException("订单子项无效");
   int root=Array.IndexOf(parents,0);
   if(root<0)throw new IOException("订单没有根节点");
   var pending=new Queue<int>();pending.Enqueue(root);
   int seen=0;
   while(pending.Count>0){
    seen++;
    foreach(int child in tree[pending.Dequeue()].m_children)pending.Enqueue(child);
   }
   if(seen!=tree.Length)throw new IOException("订单分组不完整");
   return root;
  }
  internal Ticket Plan(Recipe recipe,Tile[] live,bool allowWide=false){
   var cached=J.L(J.G(J.D(J.G(cards,recipe.Key)),"tiles"));
   bool useLive=live!=null&&live.Length>0;
   int count=useLive?live.Length:cached.Count;
   if(count==0||count>128)throw new IOException("订单数据不可用");
   var tree=useLive?live:new Tile[count];
   var plan=new Ticket();int totalIcons=0;
   for(int i=0;i<count;i++){
    var data=J.D(i<cached.Count?cached[i]:null);
    var band=new Band();
    if(!useLive){
     // Unloaded levels only have the saved native description. The game measures
     // the picture lists by count and never dereferences a sprite during layout.
     var def=new RecipeWidgetTile.TileDefinition();
     def.m_mainPictures=new List<Sprite>(new Sprite[J.L(J.G(data,"main")).Count]);
     def.m_modifierPictures=new List<Sprite>(new Sprite[J.L(J.G(data,"mod")).Count]);
     tree[i]=new Tile{m_tileDefinition=def,m_children=new List<int>()};
     foreach(var child in J.L(J.G(data,"children")))tree[i].m_children.Add(J.I(child,-1));
    }
    if(tree[i]==null||tree[i].m_children==null||tree[i].m_tileDefinition==null)
     throw new IOException("订单节点无效");
    var tile=tree[i].m_tileDefinition;
    ReadImages(band.Main,band.NativeMain,J.L(J.G(data,"main")),tile.m_mainPictures,useLive);
    ReadImages(band.Mods,band.NativeMods,J.L(J.G(data,"mod")),tile.m_modifierPictures,useLive);
    totalIcons+=band.Main.Count+band.Mods.Count;int iconLimit=allowWide?512:32;if(totalIcons>8192||band.Main.Count==0||band.Main.Count>iconLimit||band.Mods.Count>iconLimit)throw new IOException("订单图标数量无效");
    plan.Bands.Add(band);
   }

   int root=Root(tree);
   if(tree[root].m_children.Count==0||plan.Bands[root].Mods.Count!=0)throw new IOException("不支持的订单顶栏");
   treeField.SetValue(widget,tree);
   try{
    var width=(Widget.Size?[])sizes.Invoke(widget,null);
    var pos=(Widget.Position?[])positions.Invoke(widget,new object[]{width});
    for(int i=0;i<count;i++){
     var h=(Widget.Size)heights.Invoke(widget,new object[]{i});
     var p=pos[i].Value;
     var band=plan.Bands[i];
     band.Head=i==root;
     // Collapse the upper time/tip row only. Keep the native horizontal grid,
     // ingredient subtrees, shared modifiers and vertical offsets intact.
     float x=p.X.GridTiles*Unit+p.X.PixelOffset;
     float y=(p.Y.GridTiles-pos[root].Value.Y.GridTiles)*Unit+p.Y.PixelOffset;
     if(!band.Head)y-=Unit;
     float w=width[i].Value.GridTiles*Unit+width[i].Value.PixelOffset;
     float height=(h.GridTiles-(band.Head?1:0))*Unit+h.PixelOffset;
     if(x<0||y<0||w<=0||height<=0)throw new IOException("无效订单尺寸");
     band.Bounds=new Box(x,y,w,height);
     plan.Width=Math.Max(plan.Width,(int)Math.Ceiling(x+w));
     plan.Height=Math.Max(plan.Height,(int)Math.Ceiling(y+height));
    }
   }finally{treeField.SetValue(widget,null);}
   return plan;
  }
 }
}
