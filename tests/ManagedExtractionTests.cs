using System;
using System.IO;
using System.IO.Compression;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using RecipeViewerNext;
using RecipeViewerNext.Extraction;
using Json=OC2CustomOrderMod.Config.SimpleJson;
internal static class ManagedExtractionTests {
 static int checks;
 static void Check(bool b,string s){if(!b)throw new Exception("FAIL "+s);checks++;Console.WriteLine("PASS "+s);}
 static Dictionary<string,object> Read(string path)=>Json.ParseObject(File.ReadAllText(path));
 static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
 static bool Equal(object a,object b){
  if(a==null||b==null)return a==b;
  if(a is Dictionary<string,object> x&&b is Dictionary<string,object> y)return x.Count==y.Count&&x.All(k=>y.ContainsKey(k.Key)&&Equal(k.Value,y[k.Key]));
  if(a is IList l&&b is IList r)return l.Count==r.Count&&Enumerable.Range(0,l.Count).All(i=>Equal(l[i],r[i]));
  if(a is double||b is double)return Math.Abs(Convert.ToDouble(a)-Convert.ToDouble(b))<0.00011;
  return Equals(a,b);
 }
 static int BE(byte[] b,int p)=>System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(p,4));
 static byte Paeth(byte a,byte b,byte c){int p=a+b-c,pa=Math.Abs(p-a),pb=Math.Abs(p-b),pc=Math.Abs(p-c);return pa<=pb&&pa<=pc?a:pb<=pc?b:c;}
 internal static (int,int,byte[]) DecodePng(string path){
  byte[] data=File.ReadAllBytes(path);int w=BE(data,16),h=BE(data,20);
  if(data[24]!=8||data[25]!=6||data[28]!=0)throw new Exception("Reference PNG not noninterlaced RGBA8: "+path);
  using var compressed=new MemoryStream();
  for(int p=8;p+12<=data.Length;){int len=BE(data,p);string tag=System.Text.Encoding.ASCII.GetString(data,p+4,4);if(tag=="IDAT")compressed.Write(data,p+8,len);p+=len+12;}
  compressed.Position=0;using var z=new ZLibStream(compressed,CompressionMode.Decompress);using var raw=new MemoryStream();z.CopyTo(raw);var bytes=raw.ToArray();int stride=w*4;var pixels=new byte[stride*h];if(bytes.Length!=(stride+1)*h)throw new Exception("PNG row size");
  for(int y=0;y<h;y++){int type=bytes[y*(stride+1)],src=y*(stride+1)+1;for(int x=0;x<stride;x++){int i=y*stride+x;byte a=x>=4?pixels[i-4]:(byte)0,b=y>0?pixels[i-stride]:(byte)0,c=x>=4&&y>0?pixels[i-stride-4]:(byte)0;int predict=type==0?0:type==1?a:type==2?b:type==3?(a+b)/2:type==4?Paeth(a,b,c):throw new Exception("PNG filter");pixels[i]=unchecked((byte)(bytes[src+x]+predict));}}
  return(w,h,pixels);
 }
 static void Compare(string old,string current){
  var a=Read(Path.Combine(old,"catalog.json"));var b=Read(Path.Combine(current,"catalog.json"));var previous=J.L(a["catalog"]);var oldKeys=previous.Select(v=>J.S(J.G(J.D(v),"levelKey"))).ToHashSet();
  var actual=J.L(b["catalog"]);Check(Equal(previous,actual.Where(v=>oldKeys.Contains(J.S(J.G(J.D(v),"levelKey")))).ToList()),"all previous catalogue fields, scene order, phase and recipe identities match reference");
  var horde=actual.Where(v=>J.S(J.G(J.D(v),"roundType"))=="Horde").ToList();
  Check(horde.Count==12&&horde.Select(v=>J.S(J.G(J.D(v),"sceneName"))).Distinct().Count()==10&&horde.Sum(v=>J.L(J.G(J.D(v),"phases")).Count)==54,"12 catalogue entries, 10 real distinct Horde scenes and 54 waves");
  Check(actual.Count==previous.Count+horde.Count,"all newly listed levels are Horde");
  Check(J.L(J.G(a,"skipped")).Count==J.L(J.G(b,"skipped")).Count,"same intentionally skipped local levels");
  var oldDir=Path.Combine(old,"cards");var newDir=Path.Combine(current,"cards");var ai=Read(Path.Combine(oldDir,"index.json"));var bi=Read(Path.Combine(newDir,"index.json"));var ac=J.D(ai["cards"]);var bc=J.D(bi["cards"]);
  Check(ac.Count==286&&bc.Count==290&&ac.Keys.All(bc.ContainsKey),"all previous 286 and four newly required Horde card identities");
  var pairs=new HashSet<string>();
  void Icon(object oldIcon,object newIcon){var l=J.D(oldIcon);var r=J.D(newIcon);foreach(var k in l.Keys.Where(k=>k!="src"))if(!r.ContainsKey(k)||!Equal(l[k],r[k]))throw new Exception("Sprite metadata mismatch "+k+" "+J.S(J.G(l,"name")));pairs.Add(Path.GetFileName(J.S(l["src"]))+"|"+Path.GetFileName(J.S(r["src"])));}
  foreach(var key in ac.Keys){var l=J.D(ac[key]);var r=J.D(bc[key]);foreach(var f in l.Keys.Where(k=>k!="tiles"))if(!r.ContainsKey(f)||!Equal(l[f],r[f]))throw new Exception("Recipe metadata mismatch "+key+" "+f);
   var lt=J.L(l["tiles"]);var rt=J.L(r["tiles"]);
   // Three original type=Null recipes without a cooking step become Composite
   // in DIYLevel RecipeHelper.FixOldCustomRecipeSO; compare all real icons while
   // explicitly asserting the corrected game grouping for these known fixtures.
   var legacyGroups=new Dictionary<string,int>{{"9990006|Salad_Carrot",2},{"9990100|Burger_Lettuce",3},{"9990201|Fry_Fish_And_Chips",2}};
   if(legacyGroups.TryGetValue(key,out int groups)&&lt.Count==2&&rt.Count==groups+1){
    Check(J.L(J.G(J.D(rt[0]),"children")).Select(v=>J.I(v)).SequenceEqual(Enumerable.Range(1,groups)),"legacy recipe child groups "+key);
    foreach(var field in new[]{"main","mod"}){
     var oldIcons=lt.Skip(1).SelectMany(t=>J.L(J.G(J.D(t),field))).ToList();
     var actualIcons=rt.Skip(1).SelectMany(t=>J.L(J.G(J.D(t),field))).ToList();
     Check(oldIcons.Count==actualIcons.Count,"legacy group preserves all "+field+" icons "+key);
     for(int i=0;i<oldIcons.Count;i++)Icon(oldIcons[i],actualIcons[i]);
     var originalRoot=J.L(J.G(J.D(lt[0]),field));var actualRoot=J.L(J.G(J.D(rt[0]),field));
     Check(originalRoot.Count==actualRoot.Count,"legacy dish unchanged "+key);
     for(int i=0;i<originalRoot.Count;i++)Icon(originalRoot[i],actualRoot[i]);
    }
    var expected=key=="9990100|Burger_Lettuce"?new[]{0,0,1}:key=="9990201|Fry_Fish_And_Chips"?new[]{1,1}:new[]{0,0};
    Check(rt.Skip(1).All(t=>J.L(J.G(J.D(t),"main")).Count==1)&&rt.Skip(1).Select(t=>J.L(J.G(J.D(t),"mod")).Count).SequenceEqual(expected),"legacy processing attaches to the correct ingredient "+key);
    continue;
   }
   if(lt.Count!=rt.Count)throw new Exception("Recipe row mismatch "+key);
   for(int i=0;i<lt.Count;i++){var x=J.D(lt[i]);var y=J.D(rt[i]);if(!Equal(x["children"],y["children"]))throw new Exception("Recipe child mismatch "+key);foreach(var field in new[]{"main","mod"}){var u=J.L(x[field]);var v=J.L(y[field]);if(u.Count!=v.Count)throw new Exception("Recipe icon count mismatch "+key);for(int j=0;j<u.Count;j++)Icon(u[j],v[j]);}}
  }
  Check(true,"all other card tiles exactly match; three legacy compositions match game grouping");
  foreach(var key in J.D(ai["theme"]).Keys)Icon(J.D(ai["theme"])[key],J.D(bi["theme"])[key]);pairs.Add("coin.png|coin.png");
  foreach(var pair in pairs){var names=pair.Split('|');var x=DecodePng(Path.Combine(oldDir,names[0]));var y=DecodePng(Path.Combine(newDir,names[1]));if(x.Item1!=y.Item1||x.Item2!=y.Item2||!x.Item3.SequenceEqual(y.Item3))throw new Exception("PNG pixel mismatch "+pair);}
  Check(pairs.Count==273&&Directory.GetFiles(newDir,"*.png").Length==273,"272 recipe images and native coin exactly match all RGBA pixels");
 }
 internal static void EnsureFixture(string p,string g){
  var fixture=Path.Combine(p,"src","Assets");if(Directory.Exists(fixture)){new LocalAssets(fixture).Validate();return;}
  var generated=Path.Combine(p,"dist","fixture","config",LocalAssets.FolderName);ManagedAssetCache.Prepare(g,generated,Console.WriteLine);
  Directory.CreateDirectory(fixture);Directory.CreateDirectory(Path.Combine(fixture,"cards"));
  File.Copy(Path.Combine(generated,"catalog.json"),Path.Combine(fixture,"catalog.json"));
  foreach(var file in Directory.GetFiles(Path.Combine(generated,"cards")))File.Copy(file,Path.Combine(fixture,"cards",Path.GetFileName(file)));
 }
 internal static void MissingCardRegression(string p,string game){
  // Reproduce the real report at the extraction boundary, without fabricating game assets.
  // This installation does not contain the two reported recipe definitions; use its authentic
  // mounted bundles but append synthetic catalogue identities from the report.
  var test=Path.Combine(p,"dist","missing-card-regression",Guid.NewGuid().ToString("N"));
  var root=Path.Combine(test,LocalAssets.FolderName);
  var cardsDir=Path.Combine(root,"cards");Directory.CreateDirectory(cardsDir);
  var db=new AssetDatabase();var extractor=new CatalogExtractor(game,db);
  var metadata=extractor.Read(Console.WriteLine);
  var levels=X.L(metadata,"catalog");var baseline=Catalog.Read(Json.Serialize(metadata,false));
  string corn="1000054|FriedMixedCornCake",potato="1000048|FriedMixedPotatoCake";
  var missingRecipes=new List<object>{
   X.O("uid",1000054,"rawName","FriedMixedCornCake","displayName","FriedMixedCornCake","baseScore",100),
   X.O("uid",1000048,"rawName","FriedMixedPotatoCake","displayName","FriedMixedPotatoCake","baseScore",100)};
  Check(!baseline.Recipes.ContainsKey(corn)&&!baseline.Recipes.ContainsKey(potato),"simulation only: reported identities not present in local real game");
  levels.Add(X.O("levelKey","simulated_missing","sceneName","simulated_missing","scenes",new List<object>{"simulated_missing"},"displayName","Simulated missing cards","groupName","test","phases",new List<object>{X.O("phaseIndex",0,"title","main","recipes",missingRecipes)}));
  metadata["catalog"]=levels;X.Save(Path.Combine(root,"catalog.json"),metadata);
  var logs=new List<string>();new CardExtractor(game,cardsDir,extractor,metadata).Write(s=>{logs.Add(s);Console.WriteLine(s);});
  var local=new LocalAssets(root);local.Validate();var catalogue=Catalog.Read(local.Text("rv.catalog.json"));
  var indexPath=Path.Combine(cardsDir,"index.json");var index=Read(indexPath);
  var cards=J.D(index["cards"]);var missing=J.L(index["missing"]);
  Check(catalogue.Recipes.Count==baseline.Recipes.Count+2&&catalogue.Recipes.ContainsKey(corn)&&catalogue.Recipes.ContainsKey(potato),"simulated known identities retained with actual catalogue");
  Check(missing.Count==2&&missing.Contains(corn)&&missing.Contains(potato)&&!cards.ContainsKey(corn)&&!cards.ContainsKey(potato),"missing list exact, no fabricated cards");
  Check(cards.Count==baseline.Recipes.Count&&baseline.Recipes.Keys.All(cards.ContainsKey),"all other genuine card identities preserved");
  Check(logs.Any(l=>l.Contains("WARNING: Missing recipe cards")&&l.Contains(corn)&&l.Contains(potato)),"generation logs precise missing keys and continues");
  var recipes=new List<Recipe>{catalogue.Recipes[corn],catalogue.Recipes[potato],catalogue.Recipes[cards.Keys.First()]};
  var json=local.Text("rv.index.json");Func<string,byte[]> get=n=>local.Read("rv."+n);
  var png=Path.Combine(test,"missing.png");PngExport.Build(png,"Missing card regression",recipes,json,get,new List<int>{3});
  Check(File.Exists(png)&&ExportDocument.Dimension(File.ReadAllBytes(png),16)>0,"detail PNG includes missing and genuine cards");
  var html=System.Text.Encoding.UTF8.GetString(ExportDocument.Html("Missing card regression",recipes,new List<int>{3},json,File.ReadAllBytes(png),new ExportAppearance()));
  Check(html.Contains("FriedMixedCornCake")&&html.Contains("FriedMixedPotatoCake")&&html.Contains("图卡暂缺")&&html.Contains("data:image/png;base64,"),"shared offline HTML retains names and explicit missing warning");
  var controller=(RecipeWidgetUIController)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(RecipeWidgetUIController));
  var native=new NativeTicketLayout(controller,json,null);var good=native.Plan(recipes[2],null,true);
  string modern=Path.Combine(test,"missing-native-shell.png");var modernStyle=new ExportAppearance{Original=false,Title=true};
  PngExport.BuildDecoratedTickets(modern,native,new List<NativeTicketLayout.Ticket>{null,null,good},recipes,new List<int>{3},get,modernStyle,"Missing card regression");
  Check(ExportDocument.Dimension(File.ReadAllBytes(modern),16)>0&&good.Bands.Count>1,"actual modern export preserves intact native recipe despite two missing recipes");
  var portable=PortableExport.Build("Missing card regression",recipes,null,json,get);
  Check(portable.Contains("FriedMixedCornCake")&&portable.Contains("FriedMixedPotatoCake")&&portable.Contains("食材 · 暂无法读取"),"portable HTML retains names and no fabricated ingredient data");
  void Reject(Action<Dictionary<string,object>> mutate,string reason){
   var invalid=Json.ParseObject(json);mutate(invalid);X.Save(indexPath,invalid);
   bool failed=false;try{local.Validate();}catch(IOException){failed=true;}
   Check(failed,reason);File.WriteAllText(indexPath,json);
  }
  Reject(i=>J.L(i["missing"]).Add(corn),"duplicate missing identity rejected");
  Reject(i=>J.L(i["missing"]).Add(cards.Keys.First()),"overlapping missing and recovered identity rejected");
  Reject(i=>J.L(i["missing"]).Add("999999|NotInCatalogue"),"unknown missing identity rejected");
  Reject(i=>J.L(i["missing"]).Remove(corn),"undeclared missing identity rejected");
  Reject(i=>J.D(J.D(i["cards"])[cards.Keys.First()])["tiles"]=new List<object>(),"empty claimed real card rejected");
  Reject(i=>J.D(J.D(i["cards"])[cards.Keys.First()])["uid"]=123,"mismatched real identity rejected");
  var coin=Path.Combine(cardsDir,"coin.png");byte[] bytes=File.ReadAllBytes(coin);bytes[bytes.Length/2]^=128;File.WriteAllBytes(coin,bytes);
  bool corrupt=false;try{local.Validate();}catch(IOException){corrupt=true;}Check(corrupt,"missing-card tolerance does not excuse corrupt real PNG");
  bytes[bytes.Length/2]^=128;File.WriteAllBytes(coin,bytes);local.Validate();
  Console.WriteLine("MISSING CARD REGRESSION "+checks+" checks passed. Evidence: "+test);
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 internal static void LegacyLayoutProof(string p,string cache){
  string old=Path.Combine(p,"src","Assets"), dest=Path.Combine(p,"dist","legacy-layout-proof");
  Directory.CreateDirectory(dest);
  var keys=new[]{"9990006|Salad_Carrot","9990100|Burger_Lettuce","9990201|Fry_Fish_And_Chips"};
  foreach(var spec in new[]{(old,"old"),(cache,"new")}){
   var local=new LocalAssets(spec.Item1);local.Validate();var json=local.Text("rv.index.json");
   var catalog=Catalog.Read(local.Text("rv.catalog.json"));var recipes=keys.Select(k=>catalog.Recipes[k]).ToList();
   var controller=(RecipeWidgetUIController)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(RecipeWidgetUIController));
   var layout=new NativeTicketLayout(controller,json,null);
   var tickets=recipes.Select(r=>layout.Plan(r,null)).ToList();
   PngExport.BuildTickets(Path.Combine(dest,spec.Item2+"-native.png"),layout,tickets,new List<int>{3},n=>local.Read("rv."+n));
   PngExport.Build(Path.Combine(dest,spec.Item2+"-detail.png"),spec.Item2+" · Real legacy recipes",recipes,json,n=>local.Read("rv."+n),new List<int>{3});
  }
  Console.WriteLine("Legacy actual PNG pairs: "+dest);
 }
 internal static void Run(string p,string g){
  var test=Path.Combine(p,"dist","managed-proof 中文 空格");var config=Path.Combine(test,"config");var root=Path.Combine(config,LocalAssets.FolderName);Directory.CreateDirectory(config);
  string sentinel=Path.Combine(config,"preserve-proof.txt");File.WriteAllText(sentinel,"keep unchanged");
  ManagedAssetCache.Prepare(g,root,Console.WriteLine);new LocalAssets(root).Validate();Compare(Path.Combine(p,"src","Assets"),root);
  var catalogue=Path.Combine(root,"catalog.json");string hash=Hash(catalogue);var stamp=Path.Combine(root,"recipe-cache-v2.txt");var timestamp=File.GetLastWriteTimeUtc(stamp);
  ManagedAssetCache.Prepare(g,root,Console.WriteLine);Check(Hash(catalogue)==hash&&File.GetLastWriteTimeUtc(stamp)==timestamp,"cache reused without regeneration");
  var coin=Path.Combine(root,"cards","coin.png");string coinHash=Hash(coin);byte[] corrupt=File.ReadAllBytes(coin);corrupt[corrupt.Length/2]^=0x80;File.WriteAllBytes(coin,corrupt);
  bool caught=false;try{new LocalAssets(root).Validate();}catch(IOException){caught=true;}Check(caught,"damaged PNG checksum rejected");
  ManagedAssetCache.Prepare(g,root,Console.WriteLine);new LocalAssets(root).Validate();Check(Hash(coin)==coinHash&&Hash(catalogue)==hash,"corrupt cache regenerated exactly");
  var fake=Path.Combine(test,"invalid-game");Directory.CreateDirectory(Path.Combine(fake,"Overcooked2_Data","Managed"));File.WriteAllText(Path.Combine(fake,"Overcooked2_Data","Managed","Assembly-CSharp.dll"),"not a game assembly");
  Directory.CreateDirectory(Path.Combine(fake,"Overcooked2_Data","StreamingAssets","Windows"));File.WriteAllText(Path.Combine(fake,"Overcooked2_Data","StreamingAssets","Windows","bundle0"),"invalid bundle");
  caught=false;try{ManagedAssetCache.Prepare(fake,root,Console.WriteLine);}catch(IOException){caught=true;}Check(caught,"invalid game asset extraction fails without committing");
  Check(Hash(coin)==coinHash&&Hash(catalogue)==hash&&File.ReadAllText(sentinel)=="keep unchanged","failed upgrade preserves previous complete cache and unrelated config");
  ManagedAssetCache.Prepare(g,root,Console.WriteLine);new LocalAssets(root).Validate();Check(Hash(catalogue)==hash,"retry after failed extraction retains working cache");
  Console.WriteLine("MANAGED EXTRACTION "+checks+" checks passed.");
 }
}
