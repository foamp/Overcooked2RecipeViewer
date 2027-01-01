using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using Mono.Cecil;
using RecipeViewerNext;

static class InteractionTests {
 public static void Run(Catalog catalog,Level test,string dir,ModuleDefinition game,string gameRoot,ModuleDefinition mod,Action<bool,string> check){
  var file=Path.Combine(dir,"interactions.json");
  var store=new RowStore(file,"");
  foreach(var level in catalog.Levels){
   foreach(int phase in level.Phases.Select(x=>x.Index).Append(-1)){
    var ordered=RecipeCategories.Order(level.All(phase),SortMode.Category);
    if(!store.Sizes(level,phase).SequenceEqual(RecipeCategories.GroupSizes(ordered))||
       !store.Flatten(level,phase).Select(x=>x.Key).SequenceEqual(ordered.Select(x=>x.Key)))
     throw new Exception("Category boundaries: "+level.Key+" "+phase);
   }
  }
  check(true,"all 204 levels and 222 phases default to exactly one row per category");
  var pool=store.Flatten(test,-1);var ids=pool.Select(x=>x.Key).ToArray();
  for(int n=1;n<=pool.Count;n++){
   var sizes=BoardLogic.Wrap(pool.Count,n);
   var rows=BoardLogic.Split(pool,sizes);
   store.Replace(test,-1,rows);store.Save();
   var reloaded=new RowStore(file,"");
   if(!reloaded.Sizes(test,-1).SequenceEqual(sizes)||!reloaded.Flatten(test,-1).Select(x=>x.Key).SequenceEqual(ids)
     ||sizes.Take(sizes.Count-1).Any(x=>x!=n)||sizes.Last()>n)throw new Exception("Wrap "+n);
  }
  check(true,"1 through 34 columns saved and reopened without loss");
  var layout=BoardLogic.Split(pool,new[]{3,5,1,25});
  check(BoardLogic.Resize(layout,1,2)&&layout.Select(r=>r.Count).SequenceEqual(new[]{3,2,3,1,25}),"resize splits tail");
  check(BoardLogic.Resize(layout,1,11)&&layout.Select(r=>r.Count).SequenceEqual(new[]{3,11,20})&&layout.SelectMany(x=>x).SequenceEqual(ids),"resize draws from multiple rows in order");
  check(!BoardLogic.Resize(layout,2,21)&&!BoardLogic.Resize(layout,1,0),"resize rejects underflow and overflow");
  check(BoardLogic.Move(layout,0,0,new DropSite(0,3))&&layout[0].Last()==ids[0],"rightward insert uses pre-drop index");
  check(BoardLogic.Move(layout,0,2,new DropSite(0,0))&&layout[0].First()==ids[0],"leftward insert");
  check(BoardLogic.Move(layout,0,0,new DropSite(1,-1))&&layout[1].Single()==ids[0],"split card on row header");
  check(BoardLogic.Move(layout,1,0,new DropSite(2,11))&&layout[1].Last()==ids[0]&&layout.Count==3,"last card leaves source row, merges at end");
  var picked=layout[0].ToArray();
  check(BoardLogic.Move(layout,0,-1,new DropSite(3,-1))&&layout.Last().SequenceEqual(picked),"entire row to end");
  check(BoardLogic.Move(layout,2,-1,new DropSite(0,-1))&&layout.First().SequenceEqual(picked),"entire row to first");
  check(!BoardLogic.Move(layout,0,-1,new DropSite(1,-1))&&!BoardLogic.Move(layout,0,0,new DropSite(0,1)),"no-op gestures do not save");
  var rng=new Random(129);
  for(int k=0;k<10000;k++){
   int s=rng.Next(layout.Count),d=rng.Next(layout.Count);
   int col=rng.Next(-1,layout[s].Count);
   if(k%5==0)BoardLogic.Resize(layout,s,rng.Next(1,35));
   else BoardLogic.Move(layout,s,col,new DropSite(d,col<0?-1:rng.Next(-1,layout[d].Count+1)));
   if(layout.Exists(r=>r.Count==0)||layout.Sum(r=>r.Count)!=ids.Length||!layout.SelectMany(x=>x).ToHashSet().SetEquals(ids))throw new Exception("Invariant "+k);
  }
  store.Replace(test,-1,layout);store.Save();
  check(new RowStore(file,"").Get(test,-1).Select(r=>string.Join("/",r)).SequenceEqual(layout.Select(r=>string.Join("/",r))),"10,000 interleaved moves and resizes persisted");
  bool rejected=false;
  try{store.Replace(test,-1,new List<List<string>>{new List<string>{ids[0],ids[0]}});}catch(ArgumentException){rejected=true;}
  check(rejected,"invalid draft rejected without touching saved rows");
  var adaptive=GridPlan.BuildRows(pool.Select(x=>new RecipeVisual()).ToList(),new[]{3,7,24},1210,true,Density.Compact);
  check(adaptive.Items[9].Bounds.Right<=1190.01f&&adaptive.Items[0].Bounds.W>adaptive.Items[9].Bounds.W&&adaptive.Items.Last().Bounds.W>=152,"7-card row fits 2048 at 160% while shorter row keeps larger cards");
  check(BoardLogic.Target(adaptive,new[]{3,7,24},adaptive.Items[8].Bounds.X+1,adaptive.Items[8].Bounds.Y+10,false).Slot==5,"mixed-width rows use independent drag hit maps");
  foreach(float w in new[]{152f,159.7f,189.9f,190f,205f,246f,265f,266f}){
   var definitions=OC2CustomOrderMod.Config.SimpleJson.ParseObject(File.ReadAllText(Path.Combine(dir,"../../../src/Assets/cards/index.json")));
   foreach(var kv in J.D(J.G(definitions,"cards"))){
    var plan=CardPlan.Build(RecipeVisual.Read(kv.Value),w,false,Density.Compact);
    if(plan.Icons.Any(icon=>icon.Slot.Right>w+.01f||icon.Slot.Bottom>plan.Bounds.Bottom)||plan.Name.Right>plan.Score.X||plan.DishLabel.Right>plan.IngredientsLabel.X||plan.ToolsLabel.Bottom>plan.Bounds.H&&plan.HasTools)throw new Exception("compact overflow "+w+" "+kv.Key);
   }
   check(true,"all 286 adaptive cards fit width "+w);
  }
  var geometry=GridPlan.BuildRows(pool.Select(x=>new RecipeVisual()).ToList(),new[]{3,31},1100,true,Density.Compact);
  var sizes2=new[]{3,31};float y=geometry.Items[0].Bounds.Y+38;
  check(BoardLogic.Target(geometry,sizes2,1,y,false).Slot==0&&BoardLogic.Target(geometry,sizes2,990,y,false).Slot==3,"drop in trailing blank space appends");
  check(BoardLogic.Target(geometry,sizes2,100,geometry.RowBands[1].Y+5,false).InsertRow&&BoardLogic.Target(geometry,sizes2,300,geometry.Height-1,true).Row==2,"header and bottom drop zones");
  check(BoardLogic.Edge(1,600)<0&&BoardLogic.Edge(598,600)>0&&BoardLogic.Edge(55,600)==0&&BoardLogic.Edge(-1,600)==0,"edge scroll direction and outside cancellation");
  foreach(int fps in new[]{30,60,144,240}){
   float x=0,v=0;
   for(int i=0;i<fps;i++){float next=BoardLogic.Spring(x,ref v,300,1f/fps);if(next<x||next>300)throw new Exception("overshoot");x=next;}
   check(Math.Abs(x-300)<.01,"spring settles at "+fps+" fps");
  }
  var gate=new PointerGate();
  check(!gate.Block(false,false,1)&&gate.Block(true,false,2)&&gate.Block(true,true,3)&&gate.Block(false,true,4)&&gate.Block(false,false,5)&&gate.Block(false,false,5)&&!gate.Block(false,false,6),"modal gate eats button release, restores following frame");
  gate.Block(true,true,7);gate.Reset();check(!gate.Block(false,true,8),"disabled viewer releases input");
  using var ui=ModuleDefinition.ReadModule(Path.Combine(gameRoot,"Overcooked2_Data/Managed/UnityEngine.UI.dll"));
  foreach(string name in new[]{"T17StandaloneInputModule","InControl.InControlInputModule","UnityEngine.EventSystems.StandaloneInputModule","InControl.MouseBindingSource","InControl.UnityMouseButtonSource","InControl.UnityMouseAxisSource"}){
   var t=(name.StartsWith("Unity")?ui:game).GetType(name);
   foreach(var method in name.EndsWith("Module")?new[]{"Process"}:new[]{"GetState","GetValue"}){
    check(t!=null&&t.Methods.Count(m=>m.Name==method&&m.HasBody)==1,"game input target "+name+"."+method);
   }
  }
  var viewer=mod.Types.Single(t=>t.Name=="Viewer");
  bool Calls(string method,string target)=>viewer.Methods.Single(m=>m.Name==method).Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name==target);
  check(Calls("DrawAppearancePage","DrawCardSettings")&&Calls("DrawCardSettings","SetOrderStyle")&&Calls("DrawSample","PaintCard"),"settings preview uses real renderer and independent style switch");
  check(Calls("DrawGrid","Arrange")&&Calls("PaintCard","DrawOrder")&&Calls("OrderCard","Plan"),"screen cards use game layout and grouped renderer");
  check(!Calls("SetOrderStyle","CommitRows")&&!Calls("SetOrderStyle","Save"),"style switching does not write row data");
  check(Calls("DrawHistory","DrawGrid")&&Calls("DrawCatalog","DrawGrid"),"both recipe and historical screens share styles");
  check(Calls("InitializeViewer","InstallInputGate")&&Calls("TryInitializeAssets","InitializeViewer")&&Calls("Awake","TryInitializeAssets")&&Calls("PollAssetPreparation","TryInitializeAssets")&&Calls("AllowGameInput","BlockGameInput")&&Calls("BlockGameInput","Block"),"release DLL activates gate");
  check(Calls("Awake","BeginAssetPreparation")&&Calls("Update","PollAssetPreparation")&&Calls("BeginAssetPreparation","Start")&&Calls("Awake","CurrentAssetCache"),"first-run extraction starts asynchronously and is polled");
  check(Calls("OnGUI","DrawAssetPreparation")&&Calls("DrawAssetPreparation","Label")&&!Calls("DrawAssetPreparation","Use"),"first-run status never captures game input");
  check(Calls("PollAssetPreparation","BeginAssetPreparation")&&Calls("OnDestroy","DisposeAssetPreparation"),"failed preparation can retry and status font is disposed");
  check(viewer.Fields.Any(f=>f.Name=="assetThread"&&f.FieldType.FullName=="System.Threading.Thread")&&!viewer.Fields.Any(f=>f.FieldType.FullName=="System.Diagnostics.Process"),"first-run preparation is managed thread, not external process");
  var extraction=mod.Types.Where(t=>t.Namespace=="RecipeViewerNext.Extraction").SelectMany(t=>t.Methods.Concat(t.NestedTypes.SelectMany(n=>n.Methods))).Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions).Select(i=>i.Operand).OfType<MethodReference>();
  check(!extraction.Any(m=>m.DeclaringType.FullName.StartsWith("System.Net.")||m.DeclaringType.FullName=="System.Diagnostics.Process"),"asset extraction has no network or subprocess calls");

  check(Calls("HandleGesture","Target")&&Calls("HandleGesture","Move")&&Calls("HandleGesture","Resize")&&Calls("HandleGesture","CommitRows"),"release DLL uses tested interaction logic");
  check(Design.DefaultScale==1.5f&&Design.Scale(1920,1080,1.5f)==1.5f,"150 percent default at full HD");
  foreach(var screen in new[]{(1024,768),(1280,720),(1440,900),(1920,1080),(2048,1152),(2560,1440),(3840,2160)}){
   float scale=Design.Scale(screen.Item1,screen.Item2,Design.DefaultScale);
   var window=Design.Window(screen.Item1,screen.Item2,scale);
   var main=Design.MainPane(window,true);var history=Design.MainPane(window,true,true);
   float w=Design.HistorySide-38;
   check(main.W>=735&&window.H>600&&Design.CatalogGrid(main,7,true,true).H>=200&&Design.HistoryGrid(history).H>300&&
    HistoryLayout.Title(w).Right<HistoryLayout.Count(w).X&&HistoryLayout.Title(w).Bottom<HistoryLayout.Time(w).Y&&HistoryLayout.Time(w).Bottom<HistoryLayout.Status(w).Y&&HistoryLayout.Status(w).Bottom<=HistoryLayout.Height&&HistoryLayout.Height<HistoryLayout.Pitch,
    "150% responsive controls and history line separation "+screen);
  }
 }
}
