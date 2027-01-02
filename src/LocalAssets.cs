using System;
using System.IO;
using System.Collections.Generic;
namespace RecipeViewerNext {
 // Game-owned artwork and catalogue stay on each player's device.
 public sealed class LocalAssets {
  public const string FolderName="Overcooked2RecipeViewer-assets";
  readonly string root;
  static readonly uint[] CrcTable=MakeCrcTable();
  public LocalAssets(string folder){root=Path.GetFullPath(folder);}
  string FilePath(string name){
   if(name=="rv.catalog.json")return Path.Combine(root,"catalog.json");
   if(name=="rv.index.json")return Path.Combine(Path.Combine(root,"cards"),"index.json");
   if(string.IsNullOrEmpty(name)||!name.StartsWith("rv.",StringComparison.Ordinal))return null;
   var file=name.Substring(3);
   if(!file.EndsWith(".png",StringComparison.Ordinal)||file.IndexOfAny(Path.GetInvalidFileNameChars())>=0||file.IndexOf('/')>=0||file.IndexOf('\\')>=0||file.Contains("..")||file.Contains(":")||Path.GetFileName(file)!=file)return null;
   return Path.Combine(Path.Combine(root,"cards"),file);
  }
  public byte[] Read(string name){var p=FilePath(name);if(p==null||!File.Exists(p))return null;if(new FileInfo(p).Length>96L*1024*1024)throw new IOException("Local recipe asset too large.");return File.ReadAllBytes(p);}
  public string Text(string name){var p=FilePath(name);if(p==null||!File.Exists(p))throw new IOException("Missing local recipe resource: "+name);if(new FileInfo(p).Length>16L*1024*1024)throw new IOException("Local recipe metadata too large.");return File.ReadAllText(p);}
  static uint[] MakeCrcTable(){var t=new uint[256];for(uint i=0;i<256;i++){uint c=i;for(int j=0;j<8;j++)c=(c&1)!=0?0xedb88320u^(c>>1):c>>1;t[i]=c;}return t;}
  static uint BE(byte[] b,int i){return ((uint)b[i]<<24)|((uint)b[i+1]<<16)|((uint)b[i+2]<<8)|b[i+3];}
  static bool Chunk(byte[] data,int at,string kind){return data[at]==kind[0]&&data[at+1]==kind[1]&&data[at+2]==kind[2]&&data[at+3]==kind[3];}
  static void Png(byte[] data,int w,int h,string name){
   if(data==null||data.Length<45||BE(data,0)!=0x89504e47||BE(data,4)!=0x0d0a1a0a)throw new IOException("Missing or invalid local recipe PNG: "+name);
   int at=8;bool header=false,image=false,done=false;
   while(at<=data.Length-12){
    uint size=BE(data,at);if(size>int.MaxValue||size>(uint)(data.Length-at-12))throw new IOException("Truncated recipe PNG: "+name);
    int n=(int)size,kind=at+4,body=at+8,tail=body+n;
    uint crc=0xffffffff;for(int i=kind;i<tail;i++)crc=CrcTable[(crc^data[i])&255]^(crc>>8);
    if((crc^0xffffffff)!=BE(data,tail))throw new IOException("Damaged recipe PNG checksum: "+name);
    if(!header){if(!Chunk(data,kind,"IHDR")||n!=13)throw new IOException("Invalid recipe PNG header: "+name);uint ww=BE(data,body),hh=BE(data,body+4);if(ww==0||hh==0||ww>4096||hh>4096||(w>0&&ww!=w)||(h>0&&hh!=h))throw new IOException("Recipe PNG dimensions differ: "+name);header=true;}
    if(Chunk(data,kind,"IDAT"))image=true;
    at=tail+4;
    if(Chunk(data,kind,"IEND")){done=n==0&&at==data.Length;break;}
   }
   if(!header||!image||!done)throw new IOException("Incomplete recipe PNG: "+name);
  }
  void ValidateIcon(Dictionary<string,object> icon,Dictionary<string,string> checkedFiles){
   string n=Path.GetFileName(J.S(J.G(icon,"src")));int w=J.I(J.G(icon,"width")),h=J.I(J.G(icon,"height"));
   if(w<=0||h<=0)throw new IOException("Missing local recipe icon dimensions.");
   string dims=w+"x"+h,prior;if(checkedFiles.TryGetValue(n,out prior)){if(prior!=dims)throw new IOException("Conflicting recipe sprite dimensions.");return;}
   Png(Read("rv."+n),w,h,n);checkedFiles[n]=dims;
  }
  public void Validate(){
   var c=Catalog.Read(Text("rv.catalog.json"));
   var index=OC2CustomOrderMod.Config.SimpleJson.ParseObject(Text("rv.index.json"));var data=J.D(J.G(index,"cards"));
   if(c.Levels.Count==0||c.Recipes.Count==0)throw new IOException("Incomplete local recipe catalogue.");
   var missing=new HashSet<string>(StringComparer.Ordinal);
   foreach(var value in J.L(J.G(index,"missing"))){
    string key=value as string;
    if(string.IsNullOrEmpty(key)||!c.Recipes.ContainsKey(key)||data.ContainsKey(key)||!missing.Add(key))throw new IOException("Invalid missing recipe entry: "+key);
   }
   if(data.Count==0||data.Count+missing.Count!=c.Recipes.Count)throw new IOException("Incomplete local recipe catalogue.");
   foreach(var key in c.Recipes.Keys)if(!data.ContainsKey(key)&&!missing.Contains(key))throw new IOException("Missing local recipe entry: "+key);
   foreach(var entry in data){
    var card=J.D(entry.Value);var tiles=J.L(J.G(card,"tiles"));
    if(!c.Recipes.ContainsKey(entry.Key)||J.I(J.G(card,"uid"))!=c.Recipes[entry.Key].Uid||J.S(J.G(card,"rawName"))!=c.Recipes[entry.Key].Raw||
       tiles.Count==0||J.L(J.G(J.D(tiles[0]),"main")).Count==0)throw new IOException("Invalid local recipe card: "+entry.Key);
     foreach(var item in tiles){var tile=J.D(item);var main=J.L(J.G(tile,"main"));var marked=J.G(tile,"mainToolIndices");if(J.G(tile,"mainContainsSteps") is bool&&(bool)J.G(tile,"mainContainsSteps")&&marked==null)throw new IOException("Old ambiguous recipe roles: "+entry.Key);
      if(marked!=null){var indices=marked as List<object>;var seen=new HashSet<int>();if(indices==null||indices.Count==0)throw new IOException("Invalid main tool indices: "+entry.Key);foreach(var raw in indices){int i=J.I(raw,-1);if(i<0||i>=main.Count||!seen.Add(i))throw new IOException("Invalid main tool index: "+entry.Key);}}
     }
   }
   var checkedFiles=new Dictionary<string,string>(StringComparer.Ordinal);
   foreach(var card in data.Values)foreach(var tile in J.L(J.G(J.D(card),"tiles")))foreach(var kind in new[]{"main","mod"})foreach(var icon in J.L(J.G(J.D(tile),kind)))ValidateIcon(J.D(icon),checkedFiles);
   var theme=J.D(J.G(index,"theme"));foreach(var key in new[]{"top","lower"}){object v;if(!theme.TryGetValue(key,out v))throw new IOException("Missing recipe card background.");ValidateIcon(J.D(v),checkedFiles);}
   Png(Read("rv.coin.png"),0,0,"coin.png");
  }
 }
}
