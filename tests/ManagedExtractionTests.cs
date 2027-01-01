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
  var a=Read(Path.Combine(old,"catalog.json"));var b=Read(Path.Combine(current,"catalog.json"));Check(Equal(a["catalog"],b["catalog"]),"all catalogue fields, scene order, phase and recipe identities match reference");
  Check(J.L(J.G(a,"skipped")).Count==J.L(J.G(b,"skipped")).Count,"same intentionally skipped local levels");
  var oldDir=Path.Combine(old,"cards");var newDir=Path.Combine(current,"cards");var ai=Read(Path.Combine(oldDir,"index.json"));var bi=Read(Path.Combine(newDir,"index.json"));var ac=J.D(ai["cards"]);var bc=J.D(bi["cards"]);
  Check(ac.Count==286&&bc.Count==ac.Count&&ac.Keys.All(bc.ContainsKey),"same 286 card identities");
  var pairs=new HashSet<string>();
  void Icon(object oldIcon,object newIcon){var l=J.D(oldIcon);var r=J.D(newIcon);foreach(var k in l.Keys.Where(k=>k!="src"))if(!r.ContainsKey(k)||!Equal(l[k],r[k]))throw new Exception("Sprite metadata mismatch "+k+" "+J.S(J.G(l,"name")));pairs.Add(Path.GetFileName(J.S(l["src"]))+"|"+Path.GetFileName(J.S(r["src"])));}
  foreach(var key in ac.Keys){var l=J.D(ac[key]);var r=J.D(bc[key]);foreach(var f in l.Keys.Where(k=>k!="tiles"))if(!r.ContainsKey(f)||!Equal(l[f],r[f]))throw new Exception("Recipe metadata mismatch "+key+" "+f);
   var lt=J.L(l["tiles"]);var rt=J.L(r["tiles"]);if(lt.Count!=rt.Count)throw new Exception("Recipe row mismatch "+key);
   for(int i=0;i<lt.Count;i++){var x=J.D(lt[i]);var y=J.D(rt[i]);if(!Equal(x["children"],y["children"]))throw new Exception("Recipe child mismatch "+key);foreach(var field in new[]{"main","mod"}){var u=J.L(x[field]);var v=J.L(y[field]);if(u.Count!=v.Count)throw new Exception("Recipe icon count mismatch "+key);for(int j=0;j<u.Count;j++)Icon(u[j],v[j]);}}
  }
  Check(true,"all card tiles, ingredient counts, operations and children exactly match");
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
