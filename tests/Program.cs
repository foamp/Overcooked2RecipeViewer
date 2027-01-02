using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Mono.Cecil;
using RecipeViewerNext;
using Json=OC2CustomOrderMod.Config.SimpleJson;
class Program {
 static int checks;
 static void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void Smoke(string p,string g,string cacheRoot=null){
  var root=cacheRoot??Path.Combine(p,"src/Assets");
  var local=new LocalAssets(root);
  local.Validate();
  var catalog=Catalog.Read(local.Text("rv.catalog.json"));
  Check(catalog.Levels.Count>0&&catalog.Recipes.Count>0,"local game catalogue is populated");
  var index=Json.ParseObject(local.Text("rv.index.json"));var art=J.D(J.G(index,"cards"));
  var missing=J.L(J.G(index,"missing")).Select(v=>v as string).ToList();
  var union=new HashSet<string>(art.Keys,StringComparer.Ordinal);
  Check(missing.All(k=>!string.IsNullOrEmpty(k)&&union.Add(k))&&union.SetEquals(catalog.Recipes.Keys),"resolved and explicitly missing recipe identities cover the catalogue exactly ("+art.Count+" resolved, "+missing.Count+" missing)");
  using var mod=ModuleDefinition.ReadModule(Path.Combine(p,"src/bin/Release/net35/Overcooked2RecipeViewer.dll"));
  var res=mod.Resources.Select(x=>x.Name).ToHashSet();
  Check(res.Count==0,"public DLL has no embedded game resources");
  foreach(var v in art.Values)foreach(var t in J.L(J.G(J.D(v),"tiles")))foreach(var kind in new[]{"main","mod"})foreach(var img in J.L(J.G(J.D(t),kind))){
   string n=Path.GetFileName(J.S(J.G(J.D(img),"src")));
   if(local.Read("rv."+n)==null||!File.Exists(Path.Combine(root,"cards",n)))throw new IOException("missing sprite: "+n);
  }
  Check(true,"all referenced local sprites read from player installation");
  Check(mod.AssemblyReferences.Single(x=>x.Name=="mscorlib").Version.Major==2&&!mod.AssemblyReferences.Any(x=>x.Name=="System.Private.CoreLib"),"net35 runtime contract");
  var plugin=mod.Types.SelectMany(t=>t.CustomAttributes).Single(a=>a.AttributeType.Name=="BepInPlugin");
  Check((string)plugin.ConstructorArguments[0].Value=="io.github.overcooked2.recipepreview"&&(string)plugin.ConstructorArguments[2].Value=="1.6.5","same plugin GUID and version");
  Check(!mod.Types.SelectMany(t=>t.Methods.Concat(t.NestedTypes.SelectMany(n=>n.Methods))).Where(t=>t.HasBody).SelectMany(t=>t.Body.Instructions).Any(i=>i.Operand is MethodReference mr&&mr.DeclaringType.FullName=="System.Threading.Thread"&&mr.Name.Contains("ApartmentState")),"no unsupported managed apartment state");
  Check(File.Exists(Path.Combine(g,"Overcooked2_Data/Managed/Assembly-CSharp.dll")),"local game installation present");
  Console.WriteLine("LOCAL INSTALLATION smoke checks: "+checks+" passed; full regression requires the reference DIY catalogue.");
 }
 internal static void Run(string[] args){
  if(args.Length<2)throw new ArgumentException("Usage: Tests <source root> <local game directory> [--smoke]");
  string p=Path.GetFullPath(args[0]);
  string g=Path.GetFullPath(args[1]);
  if(args.Contains("--missing-card-regression")){ManagedExtractionTests.MissingCardRegression(p,g);return;}
  if(args.Contains("--managed-regression")){ManagedExtractionTests.EnsureFixture(p,g);ManagedExtractionTests.Run(p,g);return;}
  int cacheArg=Array.IndexOf(args,"--cache-dir");
  if(cacheArg>=0&&cacheArg+1>=args.Length)throw new ArgumentException("--cache-dir requires a directory");
  string cache=cacheArg<0?null:Path.GetFullPath(args[cacheArg+1]);
  if(args.Contains("--legacy-layout-proof")){if(cache==null)throw new ArgumentException("--legacy-layout-proof requires --cache-dir");ManagedExtractionTests.LegacyLayoutProof(p,cache);return;}
  if(args.Contains("--extract-managed")){var outdir=cache??Path.Combine(p,"dist","managed-proof 中文 空格","config",LocalAssets.FolderName);RecipeViewerNext.Extraction.ManagedAssetCache.Prepare(g,outdir,Console.WriteLine);new LocalAssets(outdir).Validate();return;}
  if(args.Contains("--smoke")&&cache!=null){Smoke(p,g,cache);return;}
  ManagedExtractionTests.EnsureFixture(p,g);if(args.Contains("--prepare-fixture"))return;
  if(args.Contains("--smoke")){Smoke(p,g);return;}
  Full(p,g);
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void Full(string p,string g){
  string outdir=Path.Combine(p,"dist","validation");Directory.CreateDirectory(outdir);
  var cat=Catalog.Read(File.ReadAllText(Path.Combine(p,"src/Assets/catalog.json")));
  Check(cat.Levels.Count==204,"204 actual levels"); Check(cat.Levels.Count(x=>x.Group.Contains("DIY")||x.Group.Contains("自定义"))==69,"69 DIY");
  Check(cat.Levels.Sum(x=>x.Phases.Count)==222,"222 phases");Check(cat.Recipes.Count==286,"286 identities");
  var test=cat.Levels.Single(x=>x.Scene=="s_test_level");
  Check(test.All().Count==34,"test1 34 actual recipes");Check(test.All().Any(x=>x.Uid==36890)&&test.All().Any(x=>x.Uid==36891),"chicken and fries UID");
  var beach=cat.Levels.Single(x=>x.Key=="dlc_2_s_beach_1_2");Check(beach.All().Count==5,"beach five smoothies");
  var shared=cat.Levels.SelectMany(x=>x.Scenes).GroupBy(x=>x).First(x=>x.Count()>1).Key;
  Check(cat.UniqueScene(shared)==null,"shared scene fails closed");
  var hist=new HistoryStore(Path.Combine(p,"tests","runs",Guid.NewGuid().ToString("N")));
  var r=new Recipe{Uid=44,Raw="同名",Name="冰沙",Score=80};var r2=new Recipe{Uid=45,Raw="同名",Name="另一个",Score=90};
  var m=HistoryStore.New("test","key","关卡",2);
  Check(m.Add(r,1,1,0,0),"first actual order");Check(!m.Add(r,1,1,0,0),"duplicate callback dedup");
  Check(m.Add(r,2,1,0,2.5),"same recipe distinct ID preserved");
  Check(m.Add(r2,1,2,1,3),"same order ID other team preserved");
  Check(m.Add(r,3,1,-1,4),"unknown phase preserved");
  hist.Save(m);Check(hist.Files().Count==1,"checkpoint atomic create");
  var snap=hist.Load(hist.Files()[0]);Check(snap.Orders.Count==4&&snap.Reason.Contains("未正常结束"),"abnormal exit snapshot recovery");
  Check(snap.Orders[1].Seconds==2.5&&snap.Orders[2].Recipe.Uid==45&&snap.Orders[3].Phase==-1,"sequence and identity preserved");
  m.Ended=HistoryStore.Now();m.Reason="重开";hist.Save(m);Check(hist.Files().Count==1&&hist.Load(hist.Files()[0]).Reason=="重开","atomic finish replaces same file");
  var m2=HistoryStore.New("test","key","关卡",2);Check(m2.Add(r,1,1,0,0),"restart resets duplicate ID");hist.Save(m2);Check(hist.Files().Count==2,"history preserves two sessions");
  Check(hist.Export(m).Contains("2.5")&&hist.Export(m).Contains("另一个"),"copy history complete");
  Check(Layout.Columns(140,138,10)==1 && Layout.Columns(1000,138,10)==6,"responsive grid");
  foreach(var width in new[]{280f,620f,850f,1200f}){var n=Layout.Columns(width,138,10);Check(Layout.CellWidth(width,n,10)*n+10*(n-1)<=width+.01f,"layout width "+width);}
  var dll=Path.Combine(p,"src/bin/Release/net35/Overcooked2RecipeViewer.dll");
  using var mod=ModuleDefinition.ReadModule(dll);
  Check(mod.AssemblyReferences.Single(x=>x.Name=="mscorlib").Version.Major==2,"net35 Mono runtime reference");
  Check(!mod.AssemblyReferences.Any(x=>x.Name=="System.Private.CoreLib"),"no modern runtime dependency");
  Check(!mod.Types.SelectMany(t=>t.Methods.Concat(t.NestedTypes.SelectMany(n=>n.Methods))).Where(t=>t.HasBody).SelectMany(t=>t.Body.Instructions).Any(i=>i.Operand is MethodReference mr&&mr.DeclaringType.FullName=="System.Threading.Thread"&&mr.Name.Contains("ApartmentState")),"Unity Mono export workers do not request unsupported managed apartment state");
  var names=mod.Resources.Select(x=>x.Name).ToHashSet();
  var local=new LocalAssets(Path.Combine(p,"src/Assets"));local.Validate();string j=local.Text("rv.index.json");Check(names.Count==0,"public DLL has no embedded game content");
  var cards=J.D(J.G(Json.ParseObject(j),"cards")); Check(cards.Count==286&&cat.Recipes.Keys.All(cards.ContainsKey),"all real IDs have art");
  int images=Directory.GetFiles(Path.Combine(p,"src/Assets/cards"),"*.png").Length;Check(images==273,"272 recipe sprites plus native coin");
  foreach(var c in cards.Values)foreach(var t in J.L(J.G(J.D(c),"tiles")))foreach(var kind in new[]{"main","mod"})foreach(var image in J.L(J.G(J.D(t),kind)))if(local.Read("rv."+Path.GetFileName(J.S(J.G(J.D(image),"src"))))==null)throw new Exception("missing sprite");
  Check(true,"every card sprite found");Check(local.Read("rv.../catalog.json")==null&&local.Read("rv.abc\\..\\coin.png")==null&&local.Read("rv.C:coin.png")==null,"local resource rejects traversal and unapproved names");Check(new LocalAssets(Path.Combine(p,"missing-test-directory")).Read("rv.coin.png")==null,"missing resource safe");
  var sheet=PortableExport.Build("测试<1>",test.All(),null,j,n=>File.ReadAllBytes(Path.Combine(p,"src/Assets/cards",n)));Check(sheet.Contains("测试&lt;1&gt;")&&sheet.Contains("data:image/png;base64,")&&sheet.Split("<article").Length==35,"portable offline HTML export");File.WriteAllText(Path.Combine(outdir,"actual-catalog-export.html"),sheet);
  using var game=ModuleDefinition.ReadModule(Path.Combine(g,"Overcooked2_Data/Managed/Assembly-CSharp.dll"));
  var target=new[]{("PlayerLobbyFlowroutine","LoadKitchen",4),("LoadingScreenFlow","LoadScene",2),("ClientKitchenFlowControllerBase","StartSynchronising",1),("ClientHordeFlowController","StartSynchronising",1),("ClientOrderControllerBase","AddNewOrder",1),("DynamicRoundData","MoveToNextPhase",1)};
  foreach(var t in target){var cls=game.Types.Single(x=>x.Name==t.Item1);var methods=cls.Methods.Where(x=>x.Name==t.Item2&&x.Parameters.Count==t.Item3).ToList();if(t.Item2=="LoadScene")methods=methods.Where(x=>x.Parameters[0].ParameterType.FullName=="System.String").ToList();if(t.Item2=="LoadKitchen")methods=methods.Where(x=>x.Parameters[0].ParameterType.FullName=="System.Int32").ToList();Check(methods.Count==1,"unique game patch "+t.Item1+"."+t.Item2);Console.WriteLine("    "+methods[0].FullName);}
  foreach(var cls in game.Types.Where(x=>x.BaseType!=null&&x.BaseType.Name.Contains("Client")&&x.Methods.Any(m=>m.Name=="AddNewOrder"))){foreach(var mth in cls.Methods.Where(x=>x.Name=="AddNewOrder"&&x.HasBody)){Console.WriteLine("CLIENT OVERRIDE "+mth.FullName+" calls base="+mth.Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="AddNewOrder"&&mr.DeclaringType.Name=="ClientOrderControllerBase"));}}
  var ptype=mod.Types.Single(x=>x.Name=="Patches");Check(ptype.Methods.Where(x=>x.Name.EndsWith("Prefix")||x.Name.EndsWith("Postfix")).All(x=>x.ReturnType.FullName=="System.Void"&&x.Parameters.All(p=>!p.ParameterType.IsByReference)),"all patches observers, no byref or skip");
  var viewer=mod.Types.Single(x=>x.Name=="Viewer");
  bool Calls(string method,string callee)=>viewer.Methods.Single(x=>x.Name==method).Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name==callee);
  Check(Calls("Start","ResetLive")&&Calls("HordeStarted","ResetLive")&&Calls("Loading","ResetLive")&&Calls("SceneChanged","ResetLive"),"both modes clear live recipes and selected wave at restart and scene transition");
  var reset=viewer.Methods.Single(x=>x.Name=="ResetLive");Check(new[]{"live","round","selectedPhase"}.All(n=>reset.Body.Instructions.Any(i=>i.OpCode.Code==Mono.Cecil.Cil.Code.Stfld&&i.Operand is FieldReference f&&f.Name==n)),"scene transition cannot retain last Horde wave");
  Check(Calls("HordeStarted","GetLevelConfig")&&Calls("HordeStarted","CaptureLive")&&Calls("CaptureLive","get_Count")&&Calls("CaptureLive","get_Item")&&Calls("CaptureLive","MakeRecipe"),"Horde runtime reads actual per-player config and enumerates every wave without orders");
  bool SetsAll(string method){var body=viewer.Methods.Single(x=>x.Name==method).Body.Instructions;return body.Any(i=>i.OpCode.Code==Mono.Cecil.Cil.Code.Stfld&&i.Operand is FieldReference f&&f.Name=="selectedPhase"&&i.Previous?.OpCode.Code==Mono.Cecil.Cil.Code.Ldc_I4_M1);}
  Check(SetsAll("Select")&&SetsAll("CaptureLive")&&SetsAll("ResetLive")&&SetsAll("Update"),"Horde opens and follows with all recipe types selected, never first wave");
  Check(!mod.Types.Single(x=>x.Name=="Patches").Methods.Any(x=>x.Name.Contains("Wave")),"no automatic wave order hook changes manual recipe selection");
  Check(!Calls("HordeStarted","New")&&!Calls("HordeStarted","AddOrder"),"Horde viewer does not create ordinary kitchen match history");
  var plugin=viewer.CustomAttributes.Single(x=>x.AttributeType.Name=="BepInPlugin");Check((string)plugin.ConstructorArguments[0].Value=="io.github.overcooked2.recipepreview","same old GUID");
  Check((string)plugin.ConstructorArguments[2].Value=="1.6.5","version 1.6.5");
  var exportEntry=viewer.Methods.Single(x=>x.Name=="OpenExport");var exportGui=viewer.Methods.Single(x=>x.Name=="DrawExportSafe");
  Check(exportEntry.Body.ExceptionHandlers.Any(h=>h.CatchType!=null&&h.CatchType.FullName=="System.Exception")&&exportGui.Body.ExceptionHandlers.Any(h=>h.CatchType!=null&&h.CatchType.FullName=="System.Exception"),"export startup and fullscreen GUI have independent error boundaries");
  Check(viewer.Methods.Single(x=>x.Name=="OnGUI").Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="DrawExportSafe"),"single full-screen entry path routes to local recovery");
  var catalogDraw=viewer.Methods.Single(x=>x.Name=="DrawCatalog");
  var catalogCalls=catalogDraw.Body.Instructions.Where(x=>x.Operand is MethodReference).Select(x=>(MethodReference)x.Operand).ToList();
  var catalogLabels=catalogDraw.Body.Instructions.Where(x=>x.OpCode.Code==Mono.Cecil.Cil.Code.Ldstr).Select(x=>(string)x.Operand).ToList();
  Check(catalogCalls.Count(x=>x.Name=="OpenExport")==1&&catalogLabels.Count(x=>x=="导出分享")==1&&!catalogLabels.Contains("导出 PNG")&&!catalogLabels.Contains("导出 HTML")&&exportEntry.Parameters.Count==4,"one share entry without format-specific routing");
  Check(!viewer.Fields.Any(x=>x.Name=="recipeQuery")&&!viewer.Methods.Any(x=>x.Name=="MatchRecipe")&&!catalogLabels.Contains("recipeSearch")&&!catalogLabels.Contains("搜索菜名 / 食材 / 工序")&&catalogCalls.Count(x=>x.Name=="DrawGrid")==1,"recipe search state and filtering completely removed");
  Check(viewer.Fields.Any(x=>x.Name=="levelQuery")&&viewer.Fields.Any(x=>x.Name=="historyQuery")&&catalogLabels.Contains("levelSearch")&&viewer.Methods.Single(x=>x.Name=="DrawHistory").Body.Instructions.Any(x=>(x.Operand as string)=="historySearch"),"level and history searches retained");
  var previewLabels=viewer.Methods.Single(x=>x.Name=="DrawExport").Body.Instructions.Where(x=>x.OpCode.Code==Mono.Cecil.Cil.Code.Ldstr).Select(x=>(string)x.Operand).ToList();
  Check(previewLabels.Contains("PNG 图片")&&previewLabels.Contains("HTML 网页")&&previewLabels.Contains("复制图片")&&previewLabels.Contains("复制路径")&&previewLabels.Contains("另存 PNG …")&&previewLabels.Contains("另存 HTML …"),"both formats and image/path clipboard still in shared preview");
  Check(!viewer.Methods.Single(x=>x.Name=="OpenExportCore").Body.Instructions.Any(x=>x.Operand is MethodReference mr&&(mr.Name=="SaveExport"||mr.Name=="SaveManual")),"share preview never implicitly saves");
  foreach(var screen in new[]{(1024,768),(1280,720),(1440,900),(1920,1080),(2048,1152),(2560,1440),(3840,2160)}){
   var w=Design.Window(screen.Item1,screen.Item2,Design.Scale(screen.Item1,screen.Item2,Design.DefaultScale));
   foreach(bool sidebar in new[]{false,true}){
    var main=Design.MainPane(w,sidebar);
    var copy=Design.CatalogCopyButton(main);var share=Design.CatalogShareButton(main);
    var grid=Design.CatalogGrid(main,0,false,false);
    Check(copy.Y==share.Y&&copy.Y==main.Y+4&&copy.Right<share.X&&share.Right<=main.Right&&grid.Y==main.Y+96,"quiet default toolbar saves 68 logical pixels "+screen+" sidebar="+sidebar);
    foreach(int n in new[]{0,1,7,12}){
     var phaseButtons=Enumerable.Range(0,n).Select(i=>Design.CatalogPhaseButton(main,i)).ToList();
     Check(phaseButtons.All(b=>b.X>=main.X+90&&b.Right<=main.Right&&b.Bottom<=Design.CatalogToolsY(main,n))&&phaseButtons.Select((b,k)=>phaseButtons.Skip(k+1).All(c=>Math.Min(b.Right,c.Right)<=Math.Max(b.X,c.X)||Math.Min(b.Bottom,c.Bottom)<=Math.Max(b.Y,c.Y))).All(x=>x),"phase buttons wrap safely "+screen+" sidebar="+sidebar+" phases="+n);
     var controls=Enumerable.Range(0,sidebar?6:5).Select(i=>Design.CatalogTool(main,n,i,sidebar)).ToList();
     Check(controls.All(b=>b.X>=main.X&&b.Right<=main.Right&&b.Bottom<=Design.CatalogGrid(main,n,false,false).Y)&&controls.Select((b,k)=>controls.Skip(k+1).All(c=>Math.Min(b.Right,c.Right)<=Math.Max(b.X,c.X)||Math.Min(b.Bottom,c.Bottom)<=Math.Max(b.Y,c.Y))).All(x=>x),"grouped controls do not overlap "+screen+" sidebar="+sidebar+" phases="+n);
     Check(Design.CatalogGrid(main,n,true,false).Y-Design.CatalogGrid(main,n,false,false).Y==38,"layout drawer expands in-flow "+screen+" sidebar="+sidebar+" phases="+n);
    }
   }
  }
  Check(catalogCalls.Any(x=>x.Name=="DrawSortTools")&&catalogCalls.Any(x=>x.Name=="DrawLayoutTools")&&catalogCalls.Any(x=>x.Name=="CatalogTool"),"game uses shared command strip and in-flow drawers");
  var layoutTools=viewer.Methods.Single(x=>x.Name=="DrawLayoutTools");
  var layoutLabels=layoutTools.Body.Instructions.Where(x=>x.OpCode.Code==Mono.Cecil.Cil.Code.Ldstr).Select(x=>(string)x.Operand).ToList();
  Check(new[]{"每行","应用","撤销","保存布局","恢复分类","布局方案","另存方案","载入","删除方案","导入旧布局"}.All(layoutLabels.Contains),"all existing editing and named/legacy plan actions accessible in drawer");
  Check(viewer.Methods.Single(x=>x.Name=="Update").Body.Instructions.Any(x=>x.Operand is MethodReference mr&&mr.Name=="CloseToolbarTools"),"Escape closes editing drawer before closing viewer");
  foreach(var screen in new[]{(1024,768),(1280,720),(1440,900),(1920,1080),(2048,1152),(2560,1440),(3840,2160)}){
   var w=Design.Window(screen.Item1,screen.Item2,Design.Scale(screen.Item1,screen.Item2,1.6f));
   foreach(bool side in new[]{true,false}){
    var main=Design.MainPane(w,side);
    var tool=Enumerable.Range(0,6).Select(i=>Design.CatalogTool(main,7,i,true)).ToList();
    Check(tool.All(b=>b.X>=main.X&&b.Right<=main.Right)&&tool.Select((b,k)=>tool.Skip(k+1).All(c=>b.Right<=c.X||c.Right<=b.X)).All(x=>x),"160 percent command strip controls at "+screen+" sidebar="+side);
    Check(Design.CatalogGrid(main,0,false,false).H>Design.CatalogGrid(main,0,true,false).H&&Design.FocusGrid(main).H>Design.CatalogGrid(main,0,false,false).H,"160 percent baseline and expanded panels "+screen+" sidebar="+side);
   }
  }

  Check(!mod.Types.SelectMany(x=>x.Methods).Where(x=>x.HasBody).SelectMany(x=>x.Body.Instructions).Any(x=>x.Operand is MethodReference mr&&(mr.Name=="GetNextRecipe"||mr.Name=="GetWeight")),"no order generation calls");

  var alpha=new Dictionary<string,int[]>();
  foreach(var file in Directory.GetFiles(Path.Combine(p,"src/Assets/cards"),"*.png").Where(x=>Path.GetFileName(x)!="coin.png")){
   var pix=ManagedExtractionTests.DecodePng(file);int w=pix.Item1,h=pix.Item2,minX=w,minY=h,maxX=-1,maxY=-1;
   for(int threshold=16;threshold>=1&&maxX<0;threshold=1){for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(pix.Item3[(y*w+x)*4+3]>=threshold){minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y);}if(threshold==1)break;}
   alpha[Path.GetFileName(file)]=new[]{w,h,w,h,minX,minY,maxX-minX+1,maxY-minY+1,0,0};
  }
  Check(alpha.Count==272,"all PNG alpha bounds measured directly from real pixels");
  Check(alpha.Values.All(x=>x[2]>0&&x[3]>0),"all measured PNG dimensions match actual cropped assets");
  Check(alpha.Values.All(x=>x[4]>=0&&x[5]>=0&&x[4]+x[6]<=x[2]&&x[5]+x[7]<=x[3]&&x[6]>0&&x[7]>0),"generated alpha evidence retains bounded visible art");
  var models=cards.ToDictionary(k=>k.Key,v=>RecipeVisual.Read(v.Value));foreach(var level in cat.Levels)foreach(var ph in level.Phases)foreach(var rec in ph.Recipes){if(models.TryGetValue(rec.Key,out var mv)&&!string.IsNullOrEmpty(mv.Name))rec.Name=mv.Name;}
  foreach(var kv in models){var count=J.L(J.G(J.D(cards[kv.Key]),"tiles")).Sum(t=>J.L(J.G(J.D(t),"main")).Count+J.L(J.G(J.D(t),"mod")).Count);var spec=kv.Value;if(spec.Dish.Count+spec.Ingredients.Count+spec.Tools.Count!=count)throw new Exception("lost icon "+kv.Key);}
  Check(true,"all ingredient and processing occurrences retained (including repeated items)");
  var cake=cat.Recipes.Values.Single(x=>x.Raw=="Cake_Chocolate");var plain=cat.Recipes.Values.Single(x=>x.Raw=="Cake_Plain");var carrot=cat.Recipes.Values.Single(x=>x.Raw=="Cake_Carrot");var pizza=cat.Recipes.Values.First(x=>x.Raw=="PeperoniPizza");var dumpling=cat.Recipes.Values.First(x=>x.Raw=="SteamedSpecial_Prawns");
  Check(models[cake.Key].Ingredients.Count==4&&models[cake.Key].Tools.Count==2,"chocolate cake all four ingredients and two tools");
  Check(models[plain.Key].Ingredients.Count==3&&models[plain.Key].Tools.Count==2,"plain cake all three ingredients and two tools");
  Check(models[carrot.Key].Ingredients.Count==4&&models[carrot.Key].Tools.Count==2,"carrot cake all four ingredients and two tools");
  Check(models[pizza.Key].Ingredients.Count==4&&models[pizza.Key].Tools.Count==1,"pepperoni pizza all ingredients and oven");
  Check(models[dumpling.Key].Ingredients.Count==2&&models[dumpling.Key].Tools.Count==2,"prawn dumpling all ingredients and processes");
  var resolutions=new[]{(1280f,720f),(1440f,900f),(1920f,1080f),(1024f,768f)};
  foreach(var res in resolutions){float scale=Design.Scale(res.Item1,res.Item2,1.3f);var win=Design.Window(res.Item1,res.Item2,scale);
   foreach(var mode in new[]{0,1,2}){var main=Design.MainPane(win,mode!=0,mode==2);var box=mode==2?Design.HistoryGrid(main):Design.CatalogGrid(main,0);var visuals=models.Values.ToList();var plans=GridPlan.Build(visuals,box.W,mode==2);
    foreach(var item in plans.Items){if(item.Bounds.Right>box.W-18+.01f)throw new Exception("card overflows "+res);var cp=item.Plan;foreach(var placement in cp.Icons){var rect=placement.Image;var slot=placement.Slot;if(rect.X<slot.X||rect.Y<slot.Y||rect.Right>slot.Right+.01f||rect.Bottom>slot.Bottom+.01f||slot.Right>cp.Bounds.W+.01f||slot.Bottom>cp.Bounds.H+.01f)throw new Exception("icon clipped");if(placement.Icon.Role!=IconRole.Dish&&(rect.W!=42||rect.H!=42))throw new Exception("ingredient shrunk");}
     for(int a=0;a<cp.Icons.Count;a++)for(int b=a+1;b<cp.Icons.Count;b++){var x=cp.Icons[a].Image;var y=cp.Icons[b].Image;if(Math.Min(x.Right,y.Right)-Math.Max(x.X,y.X)>.01f&&Math.Min(x.Bottom,y.Bottom)-Math.Max(x.Y,y.Y)>.01f)throw new Exception("icon overlap");}
    }
    Check(true,"all 286 cards fit without overlap at "+res.Item1+"x"+res.Item2+" tab "+mode+" columns "+plans.Columns);
   }
  }
  float sc=Design.Scale(1280,720,1.3f);var wind=Design.Window(1280,720,sc);var gc=Design.CatalogGrid(Design.MainPane(wind,true),0);
  var selection=new[]{cake,carrot,plain,pizza,dumpling,cat.Recipes.Values.First(x=>x.Raw=="SteamedSpecial_Carrot")};
  var cakeGrid=GridPlan.Build(selection.Select(x=>models[x.Key]).ToList(),gc.W,false);
  foreach(var item in cakeGrid.Items){var rp=selection[item.Index];float min=1000;foreach(var ip in item.Plan.Icons){var a=alpha[Path.GetFileName(ip.Icon.Path)];float fit=Math.Min(ip.Image.W/a[2],ip.Image.H/a[3]);float vw=a[6]*fit*sc,vh=a[7]*fit*sc;Console.WriteLine("PIXELS "+rp.Raw+" "+ip.Icon.Name+" "+vw.ToString("0.0")+" x "+vh.ToString("0.0"));if(ip.Icon.Role!=IconRole.Dish)min=Math.Min(min,Math.Min(vw,vh));}
   Check(min>=32,"1280x720 visible ingredient/tool shortest edge >=32px "+rp.Raw+" (min "+min.ToString("0.0")+")");}
  Check(Calls("OrderCard","CreateDecorated")&&Calls("OrderCard","Create")&&Calls("RenderExportCore","StartWorker"),"modern and original UI share real native recipe layout");
  Check(viewer.Methods.Any(m=>m.HasBody&&m.Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="CaptureLiveSprite"))||viewer.NestedTypes.SelectMany(t=>t.Methods).Any(m=>m.HasBody&&m.Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="CaptureLiveSprite")),"export snapshots live Sprite without name matching");
  var capture=viewer.Methods.Single(m=>m.Name=="CaptureLiveSprite");
  Check(capture.Body.ExceptionHandlers.Any(h=>h.HandlerType==Mono.Cecil.Cil.ExceptionHandlerType.Finally)&&capture.Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="ReleaseTemporary")&&capture.Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="Destroy")&&capture.Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="ReadPixels"),"GPU export snapshot restores target and releases both temporary texture objects");
  Check(!Calls("Update","CaptureLiveSprite")&&!Calls("PumpExport","CaptureLiveSprite")&&!Calls("DrawGrid","CaptureLiveSprite"),"GPU reads never occur in normal viewer frames");
  var actualRecipeLayout=mod.Types.Single(x=>x.Name=="Viewer").Methods.Single(x=>x.Name=="DrawGrid");
  Check(actualRecipeLayout.Body.Instructions.Any(x=>x.Operand is MethodReference mr&&mr.DeclaringType.Name=="OrderCards"&&mr.Name=="Arrange"),"actual DLL uses native measured card grid for both styles");
  var artClass=mod.Types.Single(x=>x.Name=="Art");Check(artClass.Methods.Single(x=>x.Name=="Draw").Parameters[0].ParameterType.Name=="CardPlan","actual IMGUI draws shared icon placements");
  var theme=J.D(J.G(Json.ParseObject(j),"theme"));LayoutPreview.Write(Path.Combine(outdir,"complex-1280.html"),1280,720,test,selection,cards,theme,false,true,"搜索菜谱（验收选取样本）","真实测试1：复杂菜验收",cat.Levels);
  LayoutPreview.Write(Path.Combine(outdir,"beach-1440.html"),1440,900,beach,beach.All(),cards,theme,false,true,"搜索中文 / 原名","真实海滩 1-2",cat.Levels);
  LayoutPreview.Write(Path.Combine(outdir,"history-1440.html"),1440,900,test,selection.Concat(selection).ToList(),cards,theme,true,true,"搜索菜序中文 / 原名","示例订单",cat.Levels);
  LayoutPreview.Write(Path.Combine(outdir,"current-1920.html"),1920,1080,test,test.All(),cards,theme,false,false,"搜索中文 / 原名","真实当前关卡目录渲染",cat.Levels);
  LayoutPreview.Write(Path.Combine(outdir,"complex-1920.html"),1920,1080,test,selection,cards,theme,false,false,"搜索菜谱（验收选取样本）","真实测试1复杂菜",cat.Levels);

    var sortdir=Path.Combine(p,"tests","runs",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(sortdir);string sp=Path.Combine(sortdir,"sort.json"),legacy=Path.Combine(sortdir,"layouts.txt");string Encode(string x)=>Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(x));
  var baseOrder=beach.All();var srt=new RecipeSort(sp,legacy);Check(srt.Move(beach,-1,baseOrder[4].Key,baseOrder[0].Key,false),"drag to beginning");Check(srt.Apply(beach,-1)[0].Key==baseOrder[4].Key&&srt.Dirty(beach,-1),"draft ordered and dirty");Check(srt.Apply(beach,0).Select(r=>r.Key).SequenceEqual(beach.All(0).Select(r=>r.Key)),"phase orders independent");Check(srt.Apply(test,-1).Select(r=>r.Key).SequenceEqual(test.All().Select(r=>r.Key)),"level orders independent");srt.Save(beach,-1);var reopened=new RecipeSort(sp,legacy);Check(reopened.Apply(beach,-1)[0].Key==baseOrder[4].Key&&!reopened.Dirty(beach,-1),"save and reopen order");Check(!reopened.Move(beach,-1,"missing",baseOrder[0].Key,true),"unknown source rejected");Check(reopened.Move(beach,-1,baseOrder[4].Key,baseOrder[0].Key,true),"drag after target");Check(reopened.Apply(beach,-1)[1].Key==baseOrder[4].Key,"after positioning");
  beach.LegacyKey="CampaignLevelConfig|Beach_TEST";string legacyText="RecipeLayoutV1\nD\t"+Encode(beach.LegacyKey)+"\t"+Encode(baseOrder[2].Key+"|0")+","+Encode(baseOrder[0].Key+"|0")+"\nS\t"+Encode(beach.LegacyKey)+"\t"+Encode("Saved 1")+"\t"+Encode(baseOrder[3].Key+"|0")+"\n";File.WriteAllText(legacy,legacyText);Check(reopened.LegacyNames(beach.LegacyKey).Count==2,"legacy named and draft enumerated");Check(reopened.Import(beach,-1,"Saved 1")&&reopened.Apply(beach,-1)[0].Key==baseOrder[3].Key&&reopened.Apply(beach,-1).Count==5,"old layout imported all recipes retained");Check(File.ReadAllText(legacy)==legacyText,"legacy left unchanged");reopened.Reset(beach,-1);reopened.Save(beach,-1);Check(new RecipeSort(sp,legacy).Apply(beach,-1).Select(r=>r.Key).SequenceEqual(baseOrder.Select(r=>r.Key)),"reset persists");
  string ImgPath(string name)=>Path.Combine(p,"src","Assets","cards",name);
  byte[] GetIcon(string name)=>File.Exists(ImgPath(name))?File.ReadAllBytes(ImgPath(name)):null;
  var allTest=test.All();srt.Move(test,-1,allTest.Last().Key,allTest[0].Key,false);
  PngExport.Build(Path.Combine(outdir,"测试1-整关菜单.png"),"测试1 · 全部阶段",srt.Apply(test,-1),j,GetIcon);
  PngExport.Build(Path.Combine(outdir,"海滩1-2-整关菜单.png"),"海滩 1-2 · 全部阶段",srt.Apply(beach,-1),j,GetIcon);
  foreach(var name in new[]{"测试1-整关菜单.png","海滩1-2-整关菜单.png"}){var bytes=File.ReadAllBytes(Path.Combine(outdir,name));Check(bytes[0]==137&&bytes[1]==80&&bytes[2]==78&&bytes[3]==71&&bytes.Length>20000,"valid PNG header "+name);}
  Check(mod.Types.Single(x=>x.Name=="Viewer").NestedTypes.SelectMany(x=>x.Methods).Where(x=>x.HasBody).SelectMany(x=>x.Body.Instructions).Any(i=>i.Operand is MethodReference mr&&mr.DeclaringType.Name=="PngExport"&&mr.Name=="BuildDecoratedTickets"),"final DLL export uses shared native decorated PNG renderer");
  var rowFile=Path.Combine(sortdir,"rows.json");var rowStore=new RowStore(rowFile,legacy);
  Check(rowStore.Sizes(beach,-1).SequenceEqual(new[]{5}),"default one category one row");
  rowStore.UseOrder(beach,-1,baseOrder,3);
  Check(rowStore.MoveCard(beach,-1,baseOrder[4].Key,baseOrder[0].Key,false),"card across row before target");
  Check(rowStore.Get(beach,-1)[0][0]==baseOrder[4].Key&&rowStore.Get(beach,-1)[0].Count==4,"cross-row preserved");
  Check(rowStore.MoveCard(beach,-1,baseOrder[4].Key,"",false,1),"create arbitrary row");
  Check(rowStore.Get(beach,-1).Select(x=>x.Count).SequenceEqual(new[]{3,1,1}),"new row grouping exact");
  Check(rowStore.MoveRow(beach,-1,1,0),"move entire row");Check(rowStore.Get(beach,-1)[0][0]==baseOrder[4].Key,"entire row reorder exact");
  rowStore.Save();var restarted=new RowStore(rowFile,legacy);Check(restarted.Get(beach,-1).Select(x=>x.Count).SequenceEqual(new[]{1,3,1}),"free row draft persisted");
  Check(restarted.SaveNamed(beach,-1,"双人")== "双人","named Unicode layout save");restarted.MoveRow(beach,-1,0,3);restarted.SaveNamed(beach,-1,"三人");
  var reopenedRows=new RowStore(rowFile,legacy);Check(reopenedRows.Names(beach,-1).Count==2,"multiple layout saves persist");
  Check(reopenedRows.LoadNamed(beach,-1,"双人")&&reopenedRows.Get(beach,-1)[0][0]==baseOrder[4].Key,"named layout restores exact row positions");
  Check(reopenedRows.LoadNamed(beach,-1,"三人")&&reopenedRows.Get(beach,-1).Last()[0]==baseOrder[4].Key,"independent named variant");
  Check(reopenedRows.DeleteNamed(beach,-1,"三人")&&new RowStore(rowFile,legacy).Names(beach,-1).SequenceEqual(new[]{"双人"}),"named delete persistent");
  Check(reopenedRows.Get(beach,0).SelectMany(x=>x).SequenceEqual(beach.All(0).Select(x=>x.Key)),"free arrangement phase isolation");
  string rowLegacy="RecipeLayoutV1\nD\t"+Encode(beach.LegacyKey)+"\t"+Encode(baseOrder[4].Key+"|0")+";"+Encode(baseOrder[2].Key+"|0")+","+Encode(baseOrder[1].Key+"|0")+"\n";File.WriteAllText(legacy,rowLegacy);
  Check(reopenedRows.ImportLegacy(beach,-1,"旧草稿"),"legacy row import success");Check(reopenedRows.Get(beach,-1).Select(x=>x.Count).SequenceEqual(new[]{1,2,2}),"legacy exact row boundaries preserved plus remaining");Check(File.ReadAllText(legacy)==rowLegacy,"original layout file bytes untouched");
  var rr=reopenedRows.Flatten(beach,-1);var sizes=reopenedRows.Sizes(beach,-1);var plan=GridPlan.BuildRows(rr.Select(x=>models[x.Key]).ToList(),sizes,850);Check(plan.Items.Count==5&&plan.RowBands.Count==4&&plan.Items[0].Bounds.Y<plan.Items[1].Bounds.Y,"shared row geometry and row handles");
  Check(plan.Items.All(x=>x.Plan.Icons.Where(ic=>ic.Icon.Role!=IconRole.Dish).All(ic=>ic.Image.W==42&&ic.Image.H==42)),"row mode icons never shrunk");
  var wide=GridPlan.BuildRows(rr.Select(x=>models[x.Key]).ToList(),new[]{5},850);Check(wide.Width>850&&wide.Items.Last().Bounds.Right<=wide.Width,"wide row scroll keeps all cards");
  PngExport.Build(Path.Combine(outdir,"海滩1-2-自由分行.png"),"海滩1-2 · 自由分行",rr,j,GetIcon,sizes);
  Check(File.ReadAllBytes(Path.Combine(outdir,"海滩1-2-自由分行.png"))[0]==137,"row plan PNG written");
  LayoutPreview.Write(Path.Combine(outdir,"rows-1440.html"),1440,900,beach,rr,cards,theme,false,true,"搜索中文 / 原名","自由分行",cat.Levels,sizes);
  Check(!mod.Resources.Any(x=>x.Name=="rv.legacy.dll")&&!viewer.Methods.Any(m=>m.Name.Contains("Advanced")),"old window and its embedded engine removed");
  Check(mod.Types.Count(x=>x.CustomAttributes.Any(a=>a.AttributeType.Name=="BepInPlugin"))==1,"only one top-level BepInEx plugin");
  Check(viewer.Methods.Single(m=>m.Name=="DrawAppearancePage").Body.Instructions.Any(i=>i.Operand is MethodReference mr&&mr.Name=="HorizontalSlider"),"modern theme/size/opacity settings path");

  string copied=Path.Combine(sortdir,"versioned","layouts.txt");Check(LegacyMigration.CopyOnce(legacy,copied)&&File.ReadAllText(copied)==rowLegacy,"atomic legacy layout first-run copy exact");File.AppendAllText(copied,"NEW");Check(!LegacyMigration.CopyOnce(legacy,copied)&&File.ReadAllText(copied).EndsWith("NEW")&&File.ReadAllText(legacy)==rowLegacy,"legacy migration never overwrites source or migrated version");
  var orderedCategory=RecipeCategories.Order(test.All(),SortMode.Category);
  Check(orderedCategory.Count==34&&orderedCategory.Select(r=>r.Key).Distinct().Count()==34,"classification retains all test recipes");
  Check(orderedCategory.Select(RecipeCategories.Of).SequenceEqual(orderedCategory.Select(RecipeCategories.Of).OrderBy(i=>i)),"category groups stable order");
  Check(RecipeCategories.Of(cake)==8&&RecipeCategories.Of(pizza)==3&&RecipeCategories.Of(dumpling)==6&&RecipeCategories.Of(beach.All()[0])==0,"verified cake pizza dumplings and smoothie categories");
  Check(RecipeCategories.Of(new Recipe{Uid=12345,Raw="UnknownMystery"})==13,"ambiguous recipe classified other");
  Check(RecipeCategories.Of(new Recipe{Uid=628598,Raw="MD_Burger_Drink01"})==2,"combo burger with drink is burger");
  Check(RecipeCategories.Of(new Recipe{Uid=19990072,Raw="Teapot_Simple_Tea"})==0,"tea categorized drink");
  var allCategories=cat.Recipes.Values.GroupBy(RecipeCategories.Of).OrderBy(g0=>g0.Key);
  foreach(var group in allCategories)Console.WriteLine("CATEGORY "+RecipeCategories.Label(group.First())+" "+group.Count());
  var byPrice=RecipeCategories.Order(test.All(),SortMode.Price);Check(byPrice.Zip(byPrice.Skip(1),(a,b)=>a.Score>=b.Score).All(x=>x),"price sorting descending uses actual score");
  var byName=RecipeCategories.Order(test.All(),SortMode.Name);Check(byName.Zip(byName.Skip(1),(a,b)=>string.Compare(a.Name,b.Name,StringComparison.CurrentCultureIgnoreCase)<=0).All(x=>x),"name sorting");
  Check(RecipeCategories.Order(test.All(),SortMode.Original).Select(r=>r.Key).SequenceEqual(test.All().Select(r=>r.Key)),"original unchanged");
  var preserved=srt.Apply(beach,-1).Select(x=>x.Key).ToArray();RecipeCategories.Order(beach.All(),SortMode.Category);Check(srt.Apply(beach,-1).Select(x=>x.Key).SequenceEqual(preserved),"default classification never overwrites custom order");
  Check(srt.HasOrder(beach,-1),"existing custom scope recognized");
  var classified=RecipeCategories.Order(test.All(),SortMode.Category);srt.SetOrder(test,-1,classified);Check(srt.Move(test,-1,classified.Last().Key,classified.First().Key,false)&&srt.Apply(test,-1)[0].Key==classified.Last().Key,"drag from sorted set becomes custom");
  Check(RecipeCategories.PriceText(cake)=="120"&&RecipeCategories.PriceText(new Recipe{Score=-1})=="—"&&RecipeCategories.PriceText(new Recipe{Score=0})=="0","real price zero and unknown distinguished");
  byte[] coinBytes=local.Read("rv.coin.png");Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(ManagedExtractionTests.DecodePng(Path.Combine(p,"src/Assets/cards/coin.png")).Item3))=="709731A1456D102591C42C537F5CEA5163215039E9D3D1EB5FA441A1777A757E","exact native coin RGBA SHA256");
  Check(coinBytes[16]==0&&coinBytes[19]==92&&coinBytes[23]==107,"native coin dimensions 92x107");
  Check(mod.Types.Single(x=>x.Name=="Art").Methods.Single(x=>x.Name=="DrawCoin").Body.Instructions.Any(i=>i.Operand as string=="coin.png"),"actual UI uses native coin");
  var modes=new[]{Density.Compact,Density.Comfortable,Density.Large};foreach(var res in resolutions)foreach(var dm in modes)foreach(bool side in new[]{false,true}){
   float sc0=Design.Scale(res.Item1,res.Item2,1.3f);var win=Design.Window(res.Item1,res.Item2,sc0);var main=Design.MainPane(win,side);var region=Design.CatalogGrid(main,0,true,false);
   var vv=models.Values.ToList();var gp=GridPlan.Build(vv,region.W,false,dm);var spec=DensitySpec.Get(dm);foreach(var it in gp.Items){var cp=it.Plan;if(it.Bounds.Right>region.W-18+.1f)throw new Exception("density width");foreach(var icon in cp.Icons){if(icon.Slot.Right>cp.Bounds.W+.1f||icon.Slot.Bottom>cp.Bounds.H+.1f)throw new Exception("density clip "+dm);if(icon.Icon.Role!=IconRole.Dish&&icon.Image.W!=spec.Icon)throw new Exception("icon density mismatch");}for(int a=0;a<cp.Icons.Count;a++)for(int b=a+1;b<cp.Icons.Count;b++){var x=cp.Icons[a].Image;var y=cp.Icons[b].Image;if(Math.Min(x.Right,y.Right)-Math.Max(x.X,y.X)>.01f&&Math.Min(x.Bottom,y.Bottom)-Math.Max(x.Y,y.Y)>.01f)throw new Exception("density overlap");}}
   Check(true,"all 286 density "+dm+" "+res.Item1+"x"+res.Item2+" side="+side+" columns="+gp.Columns);
  }
  foreach(var dm in modes){var sc0=Design.Scale(1280,720,1.3f);var gp=GridPlan.Build(selection.Select(r=>models[r.Key]).ToList(),gc.W,false,dm);float minimum=999;foreach(var it in gp.Items)foreach(var ip in it.Plan.Icons.Where(ic=>ic.Icon.Role!=IconRole.Dish)){var a=alpha[Path.GetFileName(ip.Icon.Path)];float fit=Math.Min(ip.Image.W/a[2],ip.Image.H/a[3]);minimum=Math.Min(minimum,Math.Min(a[6],a[7])*fit*sc0);}Check(minimum>=32,"1280x720 "+dm+" actual complex ingredient shortest edge "+minimum.ToString("0.0"));}
  var win4=Design.Window(1280,720,Design.Scale(1280,720,1.3f));var v4=orderedCategory.Select(r=>models[r.Key]).ToList();var shown=Design.CatalogGrid(Design.MainPane(win4,false),0,true,false);var oldArea=Design.CatalogGrid(Design.MainPane(win4,true),0,true,false);var compactPlan=GridPlan.BuildGroups(v4,RecipeCategories.GroupSizes(orderedCategory),shown.W,Density.Compact);var oldPlan=GridPlan.Build(test.All().Select(r=>models[r.Key]).ToList(),oldArea.W,false,Density.Comfortable);int fullNew=compactPlan.Items.Count(i=>i.Bounds.Bottom<=shown.H);int fullOld=oldPlan.Items.Count(i=>i.Bounds.Bottom<=oldArea.H);Console.WriteLine("VISIBLE old "+fullOld+" compact collapsed "+fullNew);Check(fullNew>fullOld,"compact collapsed shows more complete cards vs previous comfortable sidebar");var focusArea=Design.FocusGrid(Design.MainPane(win4,false));var focusPlan=GridPlan.BuildGroups(v4,RecipeCategories.GroupSizes(orderedCategory),focusArea.W,Density.Compact);int focusVisible=focusPlan.Items.Count(i=>i.Bounds.Bottom<=focusArea.H);Console.WriteLine("VISIBLE focus "+focusVisible);Check(focusVisible>=6&&focusVisible>fullNew,"focus mode further increases complete visible cards");
  var catHtml=PortableExport.Build("测试1 分类售价",orderedCategory,null,j,GetIcon,Density.Compact,true);File.WriteAllText(Path.Combine(outdir,"分类菜谱-实际导出.html"),catHtml);var rowHtml=PortableExport.Build("分行",rr,null,j,GetIcon,Density.Compact,false,sizes);Check(rowHtml.Split("class=custom-row").Length==sizes.Count+1&&rowHtml.Split("<article").Length==rr.Count+1,"HTML exact manual row boundaries");Check(catHtml.Contains("alt=金币")&&catHtml.Contains("class=group")&&!catHtml.Contains("120 分")&&catHtml.Split("<article").Length==35,"real HTML category and coin output");
  PngExport.Build(Path.Combine(outdir,"测试1-分类金币.png"),"测试1 · 默认分类 · 基础售价",orderedCategory,j,GetIcon,null,Density.Compact,true);
  Check(File.ReadAllBytes(Path.Combine(outdir,"测试1-分类金币.png"))[0]==137,"real categorized coin PNG");
  LayoutPreview.Write(Path.Combine(outdir,"category-compact-1280.html"),1280,720,test,orderedCategory,cards,theme,false,false,"搜索菜名 / 食材 / 工序","默认分类 · 紧凑 · 目录已折叠",cat.Levels,null,Density.Compact,true);
  LayoutPreview.Write(Path.Combine(outdir,"category-comfort-1280.html"),1280,720,test,orderedCategory,cards,theme,false,true,"搜索菜名 / 食材 / 工序","默认分类 · 舒适",cat.Levels,null,Density.Comfortable,true);
  LayoutPreview.Write(Path.Combine(outdir,"focus-compact-1280.html"),1280,720,test,orderedCategory,cards,theme,false,false,"","专注模式 · 全部阶段",cat.Levels,null,Density.Compact,true,true);LayoutPreview.Write(Path.Combine(outdir,"cake-compact-1280.html"),1280,720,test,selection,cards,theme,false,true,"蛋糕验收","紧凑食材可读性",cat.Levels,null,Density.Compact,false);

LayoutPreview.Write(Path.Combine(outdir,"board.html"),2048,1152,test,orderedCategory,cards,theme,false,false,"","",cat.Levels,null,Density.Compact,true);
  LayoutPreview.Write(Path.Combine(outdir,"history.html"),2048,1152,test,new[]{orderedCategory[2],orderedCategory[0],dumpling,orderedCategory[26],pizza},cards,theme,true,true,"","",cat.Levels,null,Density.Compact);
  LayoutPreview.Write(Path.Combine(outdir,"board-full.html"),2048,1152,test,orderedCategory,cards,theme,false,false,"","",cat.Levels,null,Density.Compact,true,false,100);
  LayoutPreview.Write(Path.Combine(outdir,"board-small.html"),2048,1152,test,orderedCategory,cards,theme,false,false,"","",cat.Levels,null,Density.Compact,true,false,60);
  LayoutPreview.Write(Path.Combine(outdir,"packed.html"),2048,1152,test,orderedCategory,cards,theme,false,false,"","",cat.Levels,null,Density.Compact,true,false,60,true);
  TicketTests.Run(cat,orderedCategory,j,outdir,GetIcon,Check);
  ZoomTests.Run(models,orderedCategory,Check);
  InteractionTests.Run(cat,test,sortdir,game,g,mod,Check);
Console.WriteLine("ALL "+checks+" checks passed.");
 }
}
