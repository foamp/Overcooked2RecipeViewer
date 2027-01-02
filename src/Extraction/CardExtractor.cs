using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
namespace RecipeViewerNext.Extraction {
 internal sealed partial class CardExtractor {
  readonly AssetDatabase db;readonly string output;readonly List<AssetFile> native,infos;
  readonly HashSet<string> wanted=new HashSet<string>(StringComparer.Ordinal);
  readonly Dictionary<string,Dictionary<string,object>> cards=new Dictionary<string,Dictionary<string,object>>(StringComparer.Ordinal);
  readonly Dictionary<string,object> theme=new Dictionary<string,object>();
  readonly Dictionary<string,Dictionary<string,object>> spriteCache=new Dictionary<string,Dictionary<string,object>>(StringComparer.Ordinal);
  readonly Dictionary<string,RawSprite> rawSprites=new Dictionary<string,RawSprite>(StringComparer.Ordinal);
  readonly Dictionary<string,List<string>> warnings=new Dictionary<string,List<string>>();
  sealed class RawSprite {internal PixelImage Image;internal bool Background;internal string RawHash;internal List<Dictionary<string,object>> References=new List<Dictionary<string,object>>();}
  internal CardExtractor(string game,string dir,CatalogExtractor catalog,Dictionary<string,object> metadata){
   db=catalog.Db;output=dir;infos=catalog.DiyInfos;
   string root=Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(game,"Overcooked2_Data"),"StreamingAssets"),"Windows"));native=db.Files.Where(f=>string.Equals(Path.GetDirectoryName(f.BundlePath),root,StringComparison.OrdinalIgnoreCase)).ToList();
   foreach(var l in X.L(metadata,"catalog"))foreach(var ph in X.L(X.D(l),"phases"))foreach(var rr in X.L(X.D(ph),"recipes"))wanted.Add(X.Key(X.D(rr)));
  }
  void Warn(string category,string message){List<string> ls;if(!warnings.TryGetValue(category,out ls))warnings[category]=ls=new List<string>();if(ls.Count<200)ls.Add(message);}
  static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
  PixelImage Pixels(AssetRef t){
   var v=X.Obj(t);int w=X.I(v,"m_Width"),h=X.I(v,"m_Height"),format=X.I(v,"m_TextureFormat");byte[] data=X.G(v,"image data") as byte[];
   if(data==null||data.Length==0){var st=X.D(X.G(v,"m_StreamData"));string name=Path.GetFileName(X.S(st,"path"));long offset=X.Q(X.G(st,"offset"));int size=X.I(st,"#795");data=t.File.Stream(name,offset,size);}
   return TexturePixels.Decode(w,h,format,data);
  }
  static string AssetKey(AssetRef r){return r.File.BundlePath+"|"+r.File.Name+"|"+r.Id.ToString(CultureInfo.InvariantCulture);}
  Dictionary<string,object> Sprite(AssetRef r,bool background=false,string outputName=null){
   if(!X.Valid(r))throw new IOException("Missing sprite");
   string cache=AssetKey(r)+"|"+background+"|"+outputName;Dictionary<string,object> cached;if(spriteCache.TryGetValue(cache,out cached))return cached;
   int cl=r.File.ClassId(r.Id);var v=X.Obj(r);PixelImage img;var border=X.O("x",0,"y",0,"z",0,"w",0);
   if(cl==213){var rd=X.D(X.G(v,"m_RD"));X.Require(!X.Has(v,"m_SpriteAtlas")&&!X.Has(rd,"alphaTexture"),"Unsupported sprite atlas or alpha texture");X.Require(X.I(rd,"settingsRaw")==64,"Unsupported packed sprite");img=Pixels(db.Resolve(r.File,X.G(rd,"texture")));var rect=X.D(X.G(v,"m_Rect"));
    if((int)Math.Round(X.F(rect,"width"))!=img.Width||(int)Math.Round(X.F(rect,"height"))!=img.Height||X.F(rect,"x")!=0||X.F(rect,"y")!=0){
     var rr=X.D(X.G(rd,"textureRect"));int x=Math.Max(0,(int)Math.Floor(X.F(rr,"x"))),y0=(int)Math.Floor(X.F(rr,"y")),x2=Math.Min(img.Width,(int)Math.Ceiling(X.F(rr,"x")+X.F(rr,"width"))),y1=Math.Max(0,img.Height-(int)Math.Ceiling(X.F(rr,"y")+X.F(rr,"height"))),y2=Math.Min(img.Height,img.Height-y0);
     X.Require(x2>x&&y2>y1,"Bad sprite bounds");img=TexturePixels.Crop(img,x,y1,x2-x,y2-y1);
    }border=X.D(X.G(v,"m_Border"));
   }else if(cl==28)img=Pixels(r);else throw new IOException("Not a texture or sprite");
   bool visible=false;for(int i=3;i<img.Rgba.Length;i+=4)if(img.Rgba[i]!=0){visible=true;break;}X.Require(visible,"Fully transparent icon");
   string hash=Hash(img.Rgba);string name=outputName??"s-"+hash.Substring(0,24)+"-"+img.Width+"x"+img.Height+".png";
   var result=X.O("src","/cards/"+name,"name",X.S(v,"#427"),"width",img.Width,"height",img.Height);if(background)result["border"]=border;
   RawSprite raw;if(!rawSprites.TryGetValue(name,out raw))rawSprites[name]=raw=new RawSprite{Image=img,RawHash=hash,Background=background||outputName=="coin.png"};else{raw.Background|=background;if(raw.Image.Width!=img.Width||raw.Image.Height!=img.Height||raw.RawHash!=hash)throw new IOException("Sprite hash collision");}
   raw.References.Add(result);spriteCache[cache]=result;return result;
  }
  Dictionary<string,object> Icon(AssetFile f,object ptr){return X.Has(ptr)?Sprite(db.Resolve(f,ptr)):null;}
  List<object> RealTiles(AssetFile f,Dictionary<string,object> v){
   var rows=new List<object>();foreach(var t in X.L(v,"m_orderGuiDescription")){var q=X.D(t);var d=X.D(X.G(q,"m_tileDefinition"));rows.Add(X.O("main",X.L(d,"m_mainPictures").Where(X.Has).Select(x=>(object)Icon(f,x)).ToList(),"mod",X.L(d,"m_modifierPictures").Where(X.Has).Select(x=>(object)Icon(f,x)).ToList(),"children",X.L(q,"m_children")));}
   X.Require(rows.Count>0&&X.L(X.D(rows[0]),"main").Count>0,"Missing native root art");return rows;
  }
  AssetRef Wrapper(AssetRef r,bool sprite=false){
   var v=X.Obj(r);string bundle=X.S(v,"bundleName"),path=X.S(v,"assetPath");
   if(X.Has(v,"asset"))try{
    var direct=db.Resolve(r.File,X.G(v,"asset"));
    if(X.Valid(direct)&&(!sprite||direct.File.ClassId(direct.Id)==213||(direct.File.ClassId(direct.Id)==28&&(bundle.Length==0||path.Length==0))))return direct;
   }catch(IOException){if(bundle.Length==0||path.Length==0)throw;}
   return db.ResolveNamedAsset(r.File,bundle,path,sprite);
  }
  AssetRef PrefabIngredient(AssetRef r){
   var visited=new HashSet<string>();
   while(X.Valid(r)&&visited.Add(AssetKey(r))){
    X.Require(visited.Count<=4096,"Ingredient prefab complexity limit");
    var v=X.Obj(r);AssetRef next=null,ingredient=null;
    foreach(var cmp in X.L(v,"m_Component")){var q=db.Resolve(r.File,X.G(X.D(cmp),"component"));if(!X.Valid(q)||q.File.ClassId(q.Id)!=114)continue;var data=X.Obj(q);if(X.Has(data,"m_nextPrefab"))next=db.Resolve(q.File,data["m_nextPrefab"]);foreach(string k in new[]{"m_ingredientOrderNode","m_itemDefinition"})if(X.Has(data,k))ingredient=db.Resolve(q.File,data[k]);}
    if(X.Valid(next)){r=next;continue;}if(X.Valid(ingredient))return ingredient;throw new IOException("Ingredient without native definition "+X.S(v,"#427"));
   }throw new IOException("Cyclic ingredient prefab");
  }
  Dictionary<string,object> CustomIcon(AssetFile f,Dictionary<string,object> v,string field="icon"){
   if(X.Has(v,field))try{return Icon(f,v[field]);}catch(IOException){if(!X.Has(v,field+"SO"))throw;}
   if(X.Has(v,field+"SO"))return Sprite(Wrapper(db.Resolve(f,v[field+"SO"]),true));return null;
  }
  // Preserve the game's ordered sprite sequence and the count of trailing cooking
  // steps. In multi-input cooking, only the final operation is a modifier; earlier
  // operations belong to individual inputs and remain in their original positions.
  sealed class Components {
   internal readonly List<object> Icons=new List<object>();
   internal readonly List<bool> Operation=new List<bool>();
   internal int Steps;
   internal void Push(object icon,bool step){Icons.Add(icon);Operation.Add(step);}
   internal void Add(Components child){Icons.AddRange(child.Icons);Operation.AddRange(child.Operation);Steps=child.Steps;}
   internal Dictionary<string,object> Tile(){
    X.Require(Icons.Count>0&&Icons.Count==Operation.Count&&Steps>=0&&Steps<Icons.Count,"Empty or invalid component card");
    var tile=X.O("main",Icons.Take(Icons.Count-Steps).ToList(),"mod",Icons.Skip(Icons.Count-Steps).ToList(),"children",new List<object>());
    var toolIndices=Enumerable.Range(0,Icons.Count-Steps).Where(i=>Operation[i]).Cast<object>().ToList();
    X.Require(Operation.Skip(Icons.Count-Steps).All(x=>x),"Non-operation icon in trailing modifier lane");
    if(toolIndices.Count>0)tile["mainToolIndices"]=toolIndices;
    return tile;
   }
  }
  sealed class ParseBudget {
   internal readonly HashSet<string> Active=new HashSet<string>(StringComparer.Ordinal);
   internal int Visits;
   internal string Enter(AssetRef r,int depth){
    X.Require(depth<=64&&++Visits<=4096,"Recipe component complexity limit");
    string key=AssetKey(r);X.Require(Active.Add(key),"Cyclic recipe component");return key;
   }
   internal void Check(Components c){X.Require(c.Icons.Count<=8192,"Recipe component icon budget exceeded");}
  }
  static int CustomType(Dictionary<string,object> v){
   int cl=X.I(v,"type");
   // Same compatibility rule as DIYLevel's FixOldCustomRecipeSO.
   return cl==0?(X.Has(v,"cookingStepSO")?2:1):cl;
  }
  Components ComponentArt(AssetRef r,ParseBudget budget,int depth=0){
   X.Require(X.Valid(r),"Missing recipe component");
   string key=budget.Enter(r,depth);
   try{
    var v=X.Obj(r);int cl=r.File.ClassId(r.Id);var result=new Components();
    if(v.ContainsKey("assetPath")&&v.ContainsKey("bundleName"))return ComponentArt(Wrapper(r),budget,depth+1);
    if(cl==1)return ComponentArt(PrefabIngredient(r),budget,depth+1);
    if(X.Has(v,"m_iconSprite")){result.Push(Icon(r.File,v["m_iconSprite"]),false);return result;}
    if(X.L(v,"m_orderGuiDescription").Count>0){
     var tiles=RealTiles(r.File,v);
     foreach(var t in tiles.Skip(1)){foreach(var icon in X.L(X.D(t),"main"))result.Push(icon,false);foreach(var icon in X.L(X.D(t),"mod"))result.Push(icon,true);budget.Check(result);}
     if(tiles.Count==2)result.Steps=X.L(X.D(tiles[1]),"mod").Count;
     X.Require(result.Icons.Count>0,"Native component has no ingredient art");
     return result;
    }
    if(v.ContainsKey("compositionSOs")){
     int kind=CustomType(v);var refs=X.L(v,"compositionSOs");
     if(kind==4||kind==5){
      X.Require(refs.Count>0&&X.Has(refs[0]),"Ingredient or item has no prefab");
      return ComponentArt(db.Resolve(r.File,refs[0]),budget,depth+1);
     }
     X.Require(kind==1||kind==2||kind==3,"Unsupported custom recipe type "+kind);
     X.Require(refs.Count>0,"Custom recipe composition is empty");
     foreach(var rr in refs){
      X.Require(X.Has(rr),"Missing required recipe component");
      result.Add(ComponentArt(db.Resolve(r.File,rr),budget,depth+1));budget.Check(result);
     }
     if(kind==2||kind==3){
      var icon=CustomIcon(r.File,v,kind==2?"cookingStepIcon":"mixingIcon");
      X.Require(icon!=null,"Missing custom cooking or mixing icon");
      result.Push(icon,true);result.Steps=refs.Count>1?1:result.Steps+1;budget.Check(result);
     }
     return result;
    }
    if(X.L(v,"m_composition").Count>0){
     // Native pseudo-recipe mixed nodes without a GUI description use the real
     // base-game mixer/blender artwork, as defined in DIYLevel RecipeHelper.
     var script=db.Resolve(r.File,X.G(v,"#490"));
     X.Require(X.Valid(script)&&X.S(X.Obj(script),"m_ClassName")=="MixedCompositeOrderNode","Native component has no verified GUI description");
     foreach(var rr in X.L(v,"m_composition")){
      result.Add(ComponentArt(db.Resolve(r.File,rr),budget,depth+1));budget.Check(result);
     }
     bool blender=X.Has(v,"m_platingStep")||X.Has(v,"m_platingPrefab");
     result.Push(Sprite(db.ResolveNamedAsset(r.File,blender?"bundle158":"bundle18","Assets/data/recipedata/cookingstepdata/icons/"+(blender?"Blender.png":"Mixer.png"),true)),true);
     result.Steps=1;budget.Check(result);return result;
    }
    throw new IOException("Unresolved component "+X.S(v,"#427"));
   }finally{budget.Active.Remove(key);}
  }
  List<object> CustomTiles(AssetRef r,Dictionary<string,object> v){
   var root=CustomIcon(r.File,v);X.Require(root!=null,"Custom recipe icon missing");
   var children=new List<object>();var rows=new List<object>{X.O("main",new List<object>{root},"mod",new List<object>(),"children",children)};
   int cl=CustomType(v);var refs=X.L(v,"compositionSOs");var budget=new ParseBudget();
   if(cl==1){
    string key=budget.Enter(r,0);
    try{
     int total=0;
     // optionalSOs are alternatives in the game, not extra required ingredients.
     foreach(var rr in refs){
      X.Require(X.Has(rr),"Missing required recipe component");
      var c=ComponentArt(db.Resolve(r.File,rr),budget,1);
      total+=c.Icons.Count;X.Require(total<=8192,"Recipe card icon budget exceeded");
      children.Add(rows.Count);rows.Add(c.Tile());
     }
    }finally{budget.Active.Remove(key);}
   }else if(cl==2||cl==3||cl==4||cl==5){
    var component=ComponentArt(r,budget);children.Add(1);rows.Add(component.Tile());
   }else throw new IOException("Unsupported custom recipe type "+cl);
   return rows;
  }
  Dictionary<string,object> Descriptor(AssetFile f,int uid,string name,string kind,List<object> rows){
   X.Require(rows.Count>0&&X.L(X.D(rows[0]),"main").Count>0,"Empty recipe card");string label;Labels.TryGetValue(name,out label);
   return X.O("uid",uid,"rawName",name,"kind",kind,"tiles",rows,"spriteCount",rows.Sum(t=>X.L(X.D(t),"main").Count+X.L(X.D(t),"mod").Count),"sourceBundle",Path.GetFileName(f.BundlePath),"displayName",label);
  }
  void TryCustomCard(AssetRef r,string category){
   string key="unknown";
   try{
    var q=X.Obj(r);int uid=X.I(q,"uID");string name=X.S(q,"recipeName");key=X.Key(uid,name);
    if(wanted.Contains(key)&&!cards.ContainsKey(key))cards[key]=Descriptor(r.File,uid,name,"diy-descriptor",CustomTiles(r,q));
   }catch(Exception e){Warn(category,key+": "+e.Message);}
  }
  internal void Write(Action<string> report){
   Directory.CreateDirectory(output);bool coin=false;
   foreach(var f in native.OrderBy(f=>Path.GetFileName(f.BundlePath)!="bundle22").ThenBy(f=>f.BundlePath,StringComparer.Ordinal).ThenBy(f=>f.Name,StringComparer.Ordinal)){
    foreach(var id in f.ObjectIds){if(f.ClassId(id)!=213&&f.ClassId(id)!=28)continue;try{if(X.S(f.Object(id),"#427")=="coin_icon"){Sprite(new AssetRef{File=f,Id=id},false,"coin.png");coin=true;break;}}catch(Exception e){Warn("coin",e.Message);}}
    if(coin)break;
   }X.Require(coin,"Native coin_icon not found");report("Native coin resolved");
   foreach(var f in native){
    foreach(var id in f.Typed("m_topDisplayConfig"))try{var v=f.Object(id);foreach(var part in new[]{"top","lower"}){var r=db.Resolve(f,X.G(X.D(X.G(v,part=="top"?"m_topDisplayConfig":"m_displayConfig")),"m_background"));string name=X.S(X.Obj(r),"#427");if(name=="Recipe_Background"||name=="Top_Recipe_Background")theme[part]=Sprite(r,true);}}catch(Exception e){Warn("native background",e.Message);}
    foreach(var id in f.Typed("m_orderGuiDescription"))try{var v=f.Object(id);int uid=X.I(v,"m_uID");string name=X.S(v,"#427"),key=X.Key(uid,name);if(wanted.Contains(key)&&!cards.ContainsKey(key))try{cards[key]=Descriptor(f,uid,name,"native-order-gui",RealTiles(f,v));}catch(Exception e){Warn("native recipe",key+": "+e.Message);}}catch(Exception e){Warn("native recipe",e.Message);}
   }report("Official recipe cards resolved: "+cards.Count);
   foreach(var f in infos)foreach(var id in f.Typed("levelNameZH"))try{var v=f.Object(id);foreach(var rr in X.L(v,"recipes"))try{var r=db.Resolve(f,rr);TryCustomCard(r,"DIY recipe");}catch(Exception e){Warn("DIY recipe",Path.GetFileName(f.BundlePath)+": "+e.Message);}}catch(Exception e){Warn("DIY level",e.Message);}
   // A lost direct icon reference need not mean that the actual recipe is unavailable:
   // common and info bundles can contain another complete definition with the same UID AND name.
   // Never infer a dish image from a similar name or from a different recipe.
   if(wanted.Any(k=>!cards.ContainsKey(k))){
    foreach(var f in db.Files.Concat(infos).Distinct())foreach(var id in f.Typed("recipeName"))
     TryCustomCard(new AssetRef{File=f,Id=id},"DIY recovery");
   }
   var missing=wanted.Where(k=>!cards.ContainsKey(k)).OrderBy(k=>k,StringComparer.Ordinal).ToList();
   X.Require(theme.ContainsKey("top")&&theme.ContainsKey("lower"),"Native backgrounds missing");
   report("Resolved recipe cards: "+cards.Count+" / "+wanted.Count);
   if(missing.Count>0){
    report("WARNING: Missing recipe cards (name and score retained): "+string.Join(",",missing.ToArray()));
    foreach(var category in warnings)foreach(var warning in category.Value)report("WARNING ["+category.Key+"] "+warning);
   }
   // Only write images actually referenced by the final card index or coin.
   var used=new HashSet<string>(StringComparer.Ordinal){"coin.png"};foreach(var v in theme.Values)used.Add(Path.GetFileName(X.S(X.D(v),"src")));foreach(var c in cards.Values)foreach(var tile in X.L(c,"tiles"))foreach(var z in X.L(X.D(tile),"main").Concat(X.L(X.D(tile),"mod")))used.Add(Path.GetFileName(X.S(X.D(z),"src")));
   foreach(var name in used.OrderBy(x=>x,StringComparer.Ordinal)){var raw=rawSprites[name];int[] hint;Hints.TryGetValue(raw.RawHash,out hint);var img=TexturePixels.Normalize(raw.Image,raw.Background,hint==null?0:hint[0],hint==null?0:hint[1]);File.WriteAllBytes(Path.Combine(output,name),TexturePixels.Png(img));foreach(var v in raw.References){v["width"]=img.Width;v["height"]=img.Height;}}
   var result=new Dictionary<string,object>();foreach(var k in cards.Keys.OrderBy(x=>x,StringComparer.Ordinal))result[k]=cards[k];
   var w=new Dictionary<string,object>();foreach(var x in warnings)w[x.Key]=x.Value;
   X.Save(Path.Combine(output,"index.json"),X.O("version",1,"source","Installed Unity recipe sprites and native order-card backgrounds","wanted",wanted.Count,"count",cards.Count,"theme",theme,"cards",result,"missing",missing.Cast<object>().ToList(),"warnings",w));report("Normalized "+used.Count+" local PNGs");
  }
 }
}
