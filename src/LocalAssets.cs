using System;
using System.IO;
namespace RecipeViewerNext {
 // Game-owned artwork and catalogue stay on each player's device.
 public sealed class LocalAssets {
  public const string FolderName="Overcooked2RecipeViewer-assets";
  readonly string root;
  public LocalAssets(string folder){root=Path.GetFullPath(folder);}
  string FilePath(string name){
   if(name=="rv.catalog.json")return Path.Combine(root,"catalog.json");
   if(name=="rv.index.json")return Path.Combine(Path.Combine(root,"cards"),"index.json");
   if(string.IsNullOrEmpty(name)||!name.StartsWith("rv.",StringComparison.Ordinal))return null;
   var file=name.Substring(3);
   if(!file.EndsWith(".png",StringComparison.Ordinal)||file.IndexOfAny(Path.GetInvalidFileNameChars())>=0||file.IndexOf('/')>=0||file.IndexOf('\\')>=0||file.Contains("..")||file.Contains(":")||Path.GetFileName(file)!=file)return null;
   return Path.Combine(Path.Combine(root,"cards"),file);
  }
  public byte[] Read(string name){var p=FilePath(name);return p==null||!File.Exists(p)?null:File.ReadAllBytes(p);}
  public string Text(string name){var p=FilePath(name);if(p==null||!File.Exists(p))throw new IOException("Missing local recipe resource: "+name+". Run the release installer.");return File.ReadAllText(p);}
  public void Validate(){
   var c=Catalog.Read(Text("rv.catalog.json"));
   var data=J.D(J.G(OC2CustomOrderMod.Config.SimpleJson.ParseObject(Text("rv.index.json")),"cards"));
   if(c.Levels.Count==0||c.Recipes.Count==0||data.Count!=c.Recipes.Count)throw new IOException("Incomplete local recipe catalogue.");
   foreach(var key in c.Recipes.Keys)if(!data.ContainsKey(key))throw new IOException("Missing local recipe entry.");
   foreach(var card in data.Values)foreach(var tile in J.L(J.G(J.D(card),"tiles")))foreach(var kind in new[]{"main","mod"})foreach(var icon in J.L(J.G(J.D(tile),kind))){
    var path=J.S(J.G(J.D(icon),"src"));var file=Path.GetFileName(path);if(Read("rv."+file)==null)throw new IOException("Missing local recipe sprite: "+file);
   }
   if(Read("rv.coin.png")==null)throw new IOException("Missing local coin icon.");
  }
 }
}
