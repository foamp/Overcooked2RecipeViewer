using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using RecipeViewerNext;

static class TicketTests {
 [MethodImpl(MethodImplOptions.NoInlining)]
 internal static void Run(Catalog catalog,System.Collections.Generic.List<Recipe> ordered,string json,string dir,Func<string,byte[]> get,Action<bool,string> check){
  var controller=(RecipeWidgetUIController)RuntimeHelpers.GetUninitializedObject(typeof(RecipeWidgetUIController));
  var layout=new NativeTicketLayout(controller,json,null);
  var plans=catalog.Recipes.Values.ToDictionary(r=>r.Key,r=>layout.Plan(r,null));
  check(plans.Count==286&&plans.Values.All(t=>t.Bands.Count>1&&t.Bands.Count(b=>b.Head)==1),"286 recipes measured by the game widget");
  check(plans.Values.All(t=>t.Bands.All(b=>b.Bounds.Right<=t.Width&&b.Bounds.Bottom<=t.Height&&b.Bounds.W>=b.Main.Count*NativeTicketLayout.Unit)),"native bands contain all ingredients");
  var max=plans["9513|BeefBurgerMax"];
  var simple=plans["22012|BeefBurger"];
  check(max.Width>simple.Width&&max.Bands.Count==5&&simple.Bands.Count==3,"full burger wider than basic burger");
  check(max.Bands.Last().Mods.Count==1&&max.Bands.Take(4).All(b=>b.Mods.Count==0)&&max.Bands.Last().Bounds.H==2*NativeTicketLayout.Unit,"only meat gets the frying pan");
  check(max.Bands.First().Bounds.H==NativeTicketLayout.Unit&&max.Bands.Skip(1).All(b=>b.Bounds.Y==NativeTicketLayout.Unit),"no tip row or reserved gap");
  check(plans.Values.Any(t=>t.Bands.Any(b=>b.Main.Count>=3&&b.Mods.Count==2)),"shared ingredients and two tools stay in one native band");
  // Simulate a loaded level using the game's own tile classes. No scene objects or
  // native Sprite getters are needed. Reorder the first and last ingredient.
  var names=new System.Collections.Generic.Queue<string>();
  var raw=J.D(J.G(J.D(J.G(OC2CustomOrderMod.Config.SimpleJson.ParseObject(json),"cards")),"9513|BeefBurgerMax"));
  var live=J.L(J.G(raw,"tiles")).Select(entry=>{
   var tile=J.D(entry);
   System.Collections.Generic.List<UnityEngine.Sprite> Read(string key){
    var icons=J.L(J.G(tile,key));
    foreach(var icon in icons)names.Enqueue(J.S(J.G(J.D(icon),"name")));
    return icons.Select(_=>(UnityEngine.Sprite)RuntimeHelpers.GetUninitializedObject(typeof(UnityEngine.Sprite))).ToList();
   }
   return new RecipeWidgetUIController.RecipeTileData{
    m_children=J.L(J.G(tile,"children")).Select(v=>J.I(v)).ToList(),
    m_tileDefinition=new RecipeWidgetTile.TileDefinition{m_mainPictures=Read("main"),m_modifierPictures=Read("mod")}
   };
  }).ToArray();
  live[0].m_children.Reverse();
  var loaded=new NativeTicketLayout(controller,json,s=>throw new Exception("live Sprite must not be matched by name"));
  var custom=loaded.Plan(catalog.Recipes["9513|BeefBurgerMax"],live);
  check(custom.Bands[4].Bounds.X==max.Bands[1].Bounds.X&&object.ReferenceEquals(custom.Bands[4].NativeMods.Single(),live[4].m_tileDefinition.m_modifierPictures.Single())&&custom.Bands[4].Mods.Single()=="","live native order moves the pan together with the meat");
  var snapshot=loaded.Snapshot(custom,s=>"exact-sprite.png");
  check(snapshot.Bands[4].Mods.Single()=="exact-sprite.png"&&snapshot.Bands[4].NativeMods.Count==0,"snapshot uses actual Sprite with no cached name lookup and removes Unity references");
  check(live[0].m_children.SequenceEqual(new[]{4,3,2,1})&&!live[0].m_tileDefinition.m_largeIcon,"live order unchanged by PNG layout");
  foreach(var entry in J.L(J.G(raw,"tiles")))foreach(string key in new[]{"main","mod"})
   foreach(var icon in J.L(J.G(J.D(entry),key)))names.Enqueue(J.S(J.G(J.D(icon),"name")));
  live[0].m_children.Add(0);
  bool rejected=false;
  try{loaded.Plan(catalog.Recipes["9513|BeefBurgerMax"],live);}catch(IOException e){rejected=e.Message=="订单没有根节点";}
  check(rejected,"invalid live data cannot recurse into the game layout");
  OrderCardTests.Run(catalog,ordered,plans,json,dir,check);
  var tickets=ordered.Select(r=>plans[r.Key]).ToList();
  var file=Path.Combine(dir,"测试1-原版菜单-1.5.6.png");
  PngExport.BuildTickets(file,layout,tickets,BoardLogic.Wrap(34,7),get);
  PngExport.BuildTickets(Path.Combine(dir,"测试1-分类订单-1.5.6.png"),layout,tickets,RecipeCategories.GroupSizes(ordered),get);
  PngExport.BuildTickets(Path.Combine(dir,"汉堡订单-1.5.6.png"),layout,new System.Collections.Generic.List<NativeTicketLayout.Ticket>{max,simple,max},BoardLogic.Wrap(3,3),get);
  ExportTests.Run(layout,ordered,tickets,json,dir,get,check);
  byte[] png=File.ReadAllBytes(file);
  int W(int offset)=>System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset,4));
  Console.WriteLine("Native PNG "+W(16)+" x "+W(20));
  check(W(16)<2192&&W(20)<1145,"34 recipes with 7 per row use less width and height than detailed export");
 }
}
