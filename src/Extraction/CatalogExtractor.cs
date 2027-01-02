using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Json=OC2CustomOrderMod.Config.SimpleJson;
namespace RecipeViewerNext.Extraction {
 internal static class X {
  internal static Dictionary<string,object> D(object x){return x as Dictionary<string,object>??new Dictionary<string,object>();}
  internal static Dictionary<string,object> O(params object[] pairs){var d=new Dictionary<string,object>();for(int i=0;i<pairs.Length;i+=2)d[(string)pairs[i]]=pairs[i+1];return d;}
  internal static object G(Dictionary<string,object> d,string k){object o;return d.TryGetValue(k,out o)?o:null;}
  internal static List<object> L(object o){var a=o as List<object>;if(a!=null)return a;var ls=o as System.Collections.IList;return ls==null?new List<object>():ls.Cast<object>().ToList();}
  internal static List<object> L(Dictionary<string,object> d,string k){return L(G(d,k));}
  internal static string S(object o){return o==null?"":Convert.ToString(o,CultureInfo.InvariantCulture);}
  internal static string S(Dictionary<string,object>d,string k){return S(G(d,k));}
  internal static int I(object o,int def=0){return o==null?def:Convert.ToInt32(o,CultureInfo.InvariantCulture);}
  internal static int I(Dictionary<string,object>d,string k,int def=0){return I(G(d,k),def);}
  internal static long Q(object o){return Convert.ToInt64(o,CultureInfo.InvariantCulture);}
  internal static double F(Dictionary<string,object>d,string k){return Convert.ToDouble(G(d,k),CultureInfo.InvariantCulture);}
  internal static bool Has(object ptr){var a=ptr as long[];return a!=null&&a.Length==2&&a[1]!=0;}
  internal static bool Has(Dictionary<string,object>d,string k){return Has(G(d,k));}
  internal static bool Valid(AssetRef r){return r!=null&&r.File!=null&&r.Id!=0;}
  internal static Dictionary<string,object> Obj(AssetRef r){if(!Valid(r))throw new IOException("Null asset reference");return r.File.Object(r.Id);}
  internal static bool Leaf(string n){return !string.IsNullOrEmpty(n)&&Path.GetFileName(n)==n&&!n.Contains("/")&&!n.Contains("\\")&&n!="."&&n!="..";}
  internal static string[] Files(string root,string pattern){return Directory.Exists(root)?Directory.GetFiles(root,pattern).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray():new string[0];}
  internal static IEnumerable<string> Dirs(string root){return Directory.Exists(root)?Directory.GetDirectories(root).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray():new string[0];}
  internal static void Require(bool x,string text){if(!x)throw new IOException(text);}
  internal static string Key(int uid,string name){return uid.ToString(CultureInfo.InvariantCulture)+"|"+name;}
  internal static string Key(Dictionary<string,object>d){return Key(I(d,"uid"),S(d,"rawName"));}
  internal static void Save(string path,object value){File.WriteAllText(path,Json.Serialize(value,false),new UTF8Encoding(false));}
 }
 internal sealed class CatalogExtractor {
  readonly AssetDatabase db;readonly string game,stream,diy;readonly HashSet<string> officialScenes;
  readonly List<string> skipped=new List<string>(); internal readonly List<AssetFile> DiyInfos=new List<AssetFile>();
  internal CatalogExtractor(string gameDir,AssetDatabase database){game=Path.GetFullPath(gameDir);db=database;stream=Path.Combine(Path.Combine(Path.Combine(game,"Overcooked2_Data"),"StreamingAssets"),"Windows");diy=Path.Combine(Path.Combine(Path.Combine(game,"BepInEx"),"plugins"),"OC2DIYLevel");officialScenes=new HashSet<string>(X.Files(stream,"*").Select(Path.GetFileName),StringComparer.OrdinalIgnoreCase);}
  internal AssetDatabase Db{get{return db;}}
  internal Dictionary<string,object> Read(Action<string> report){
   db.Mount(X.Files(stream,"bundle*"));report("Official asset bundles read");
   var native=Official();var extras=DIY();report("Official and installed DIY catalogues read");
   var levels=new Dictionary<string,Dictionary<string,object>>(StringComparer.OrdinalIgnoreCase);var clashes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var v in native.Concat(extras)){string k=X.S(v,"levelKey");Dictionary<string,object> prior;if(levels.TryGetValue(k,out prior)&&Json.Serialize(prior)!=Json.Serialize(v)){clashes.Add(k);continue;}levels[k]=v;}
   foreach(var key in clashes){levels.Remove(key);skipped.Add(key+": conflicting catalog definitions");}
   var cats=levels.Values.OrderBy(v=>X.I(v,"isDiy")).ThenBy(v=>X.I(v,"isCompetitive")).ThenBy(v=>X.I(v,"dlcId",999)).ThenBy(v=>X.I(v,"sortIndex")).ThenBy(v=>X.S(v,"levelKey"),StringComparer.OrdinalIgnoreCase).ToList();
   CompleteMetadata(cats);
   X.Require(cats.Count>0,"No verified levels");
   foreach(var a in cats){var phases=X.L(a,"phases");var scenes=X.L(a,"scenes");X.Require(phases.Count>0&&scenes.Count>0&&X.S(scenes[0])==X.S(a,"sceneName"),"Invalid level");foreach(var ph in phases){var rr=X.L(X.D(ph),"recipes");X.Require(rr.Count>0&&rr.Select(r=>X.I(X.D(r),"uid")).Distinct().Count()==rr.Count,"Invalid recipe list");}}
   return X.O("version",1,"source","本地 Overcooked! 2 UnityFS 2017.4.8f1 资源元数据，只读提取。","catalog",cats,"limitations",new[]{"只收录可解析且实际安装的官方关卡及 DIY 关卡。","官方菜池合并 1–4 人变体，运行时 Mod 可能改变实际出菜。","资源仅在玩家自己的电脑生成。"},"skipped",skipped);
  }
  Dictionary<string,object> Recipe(AssetRef r,int score){var v=X.Obj(r);int uid=X.I(v,"m_uID");string name=X.S(v,"#427");X.Require(uid!=0&&name.Length>0&&score>=-10000&&score<=10000,"Invalid recipe metadata");return X.O("uid",uid,"rawName",name,"displayName",name,"baseScore",score);}
  static Dictionary<string,object> Level(string key,List<string> scenes,string name,string group,bool diy,string typ,List<List<Dictionary<string,object>>> ph){
   var phases=new List<object>();for(int i=0;i<ph.Count;i++)if(ph[i].Count>0)phases.Add(X.O("phaseIndex",i,"title",typ=="Horde"?"第 "+(i+1)+" 波":ph.Count==1?"主阶段":"阶段 "+(i+1),"recipes",ph[i]));
   return X.O("levelKey",key,"sceneName",scenes[0],"scenes",scenes.Cast<object>().ToList(),"displayName",name,"groupName",group,"isDiy",diy,"roundType",typ,"phases",phases);
  }
  static void Add(List<List<Dictionary<string,object>>> ph,int i,Dictionary<string,object> r){while(ph.Count<=i)ph.Add(new List<Dictionary<string,object>>());if(!ph[i].Any(x=>X.I(x,"uid")==X.I(r,"uid")))ph[i].Add(r);}
  AssetRef DirectoryRef(AssetRef root){
   var stack=new Stack<AssetRef>();stack.Push(root);var seen=new HashSet<string>();
   while(stack.Count>0){var a=stack.Pop();if(!X.Valid(a)||!seen.Add(a.File.BundlePath+"|"+a.File.Name+"|"+a.Id))continue;
    foreach(var cmp in X.L(X.Obj(a),"m_Component")){var r=db.Resolve(a.File,X.G(X.D(cmp),"component"));if(!X.Valid(r))continue;
     int cl=r.File.ClassId(r.Id);if(cl==114&&r.File.Typed("m_sceneDirectory").Contains(r.Id)){var v=X.Obj(r);if(v.ContainsKey("m_sceneDirectory"))return db.Resolve(r.File,v["m_sceneDirectory"]);}
     else if(cl==4)foreach(var child in X.L(X.Obj(r),"m_Children")){var c=db.Resolve(r.File,child);if(X.Valid(c))stack.Push(db.Resolve(c.File,X.G(X.Obj(c),"#374")));}
    }
   }return null;
  }
  void AddEntries(int ix,AssetFile f,List<object> entries,List<List<Dictionary<string,object>>> ph){foreach(var e in entries){var v=X.D(e);var dest=db.Resolve(f,X.G(v,"m_order"));if(X.Valid(dest))Add(ph,ix,Recipe(dest,X.I(v,"m_scoreForMeal")));}}
  void AddList(int ix,AssetFile f,object pointer,List<List<Dictionary<string,object>>> ph){if(!X.Has(pointer))return;var dest=db.Resolve(f,pointer);AddEntries(ix,dest.File,X.L(X.Obj(dest),"m_recipes"),ph);}
  int HordeMoney(AssetRef money,AssetRef order,HashSet<string> seen){
   if(!X.Valid(money)||!seen.Add(money.File.BundlePath+"|"+money.File.Name+"|"+money.Id))return -1;
   var v=X.Obj(money);var keys=X.L(v,"m_keys");var values=X.L(v,"m_values");
   for(int i=0;i<keys.Count&&i<values.Count;i++){var key=db.Resolve(money.File,keys[i]);if(X.Valid(key)&&key.File==order.File&&key.Id==order.Id)return X.I(values[i],-1);}
   var parent=db.Resolve(money.File,X.G(v,"m_baseData"));return X.Valid(parent)?HordeMoney(parent,order,seen):X.I(v,"m_defaultValue",-1);
  }
  Dictionary<string,object> OfficialLevel(AssetFile a,Dictionary<string,object> e,int dlc,int vs){
   var ph=new List<List<Dictionary<string,object>>>();var sc=new List<string>();string typ=null;
   foreach(var var0 in X.L(e,"SceneVarients")){
    var v=X.D(var0);var b=db.Resolve(a,X.G(v,"LevelConfig"));if(!X.Valid(b))continue;var cfg=X.Obj(b);string script=X.S(X.Obj(db.Resolve(b.File,X.G(cfg,"#490"))),"m_ClassName");string ru=null;
    switch(script){case "CampaignLevelConfig":ru="Normal";break;case "ScriptedCampaignLevelConfig":ru="Scripted";break;case "DynamicCampaignLevelConfig":ru="Dynamic";break;case "BossCampaignLevelConfig":ru="Boss";break;case "HordeLevelConfig":ru="Horde";break;}
    if(ru==null)continue;string scene=X.S(v,"SceneName");X.Require(X.Leaf(scene)&&officialScenes.Contains(scene),"Missing local scene "+scene);if(!sc.Contains(scene))sc.Add(scene);if(typ==null)typ=ru;
    if(ru=="Horde"){
     var waves=X.L(X.D(X.G(cfg,"m_waves")),"m_waves");var money=db.Resolve(b.File,X.G(cfg,"m_recipeMoney"));
     for(int i=0;i<waves.Count;i++){var rp=db.Resolve(b.File,X.G(X.D(waves[i]),"m_recipes"));if(!X.Valid(rp))continue;
      foreach(var item in X.L(X.Obj(rp),"m_recipes")){var entry=X.D(item);var order=db.Resolve(rp.File,X.G(entry,"m_order"));if(X.Valid(order))Add(ph,i,Recipe(order,HordeMoney(money,order,new HashSet<string>())));}
     }continue;
    }
    Dictionary<string,object> rd;if(cfg.ContainsKey("m_rounds")){var rounds=X.L(cfg,"m_rounds");X.Require(rounds.Count==1,"Multiple round data unsupported");rd=X.D(rounds[0]);}else rd=X.D(X.G(cfg,"m_data"));
    var ps=X.L(rd,"Phases");if(ps.Count>0){for(int i=0;i<ps.Count;i++)AddList(i,b.File,X.G(X.D(ps[i]),"Recipes"),ph);}else{AddList(0,b.File,X.G(rd,"m_recipes"),ph);AddEntries(0,b.File,X.L(rd,"m_manualOrder"),ph);}
   }
   if(sc.Count==0||!ph.Any(x=>x.Count>0))return null;string label=X.S(e,"Label");string group=(vs==1?"对战":"合作")+" · "+(dlc==-1?"本体":"DLC "+dlc);string display=label.Length>0&&!label.Contains(".")&&label!=sc[0]?label+" · "+sc[0]:sc[0];string key=(vs==1?"vs_":"dlc_")+dlc+"_"+Regex.Replace(sc[0],"[^0-9A-Za-z_-]","_");
   var r=Level(key,sc,display,group,false,typ,ph);r["dlcId"]=dlc;r["isCompetitive"]=vs==1;r["sourceLabel"]=label;r["groupId"]=(vs==1?"vs_":"coop_")+dlc;return r;
  }
  List<Dictionary<string,object>> Official(){
   var ret=new List<Dictionary<string,object>>();var seen=new HashSet<string>();
   foreach(var f in db.Files)foreach(var p in f.Typed("m_DLCId")){
    var v=f.Object(p);if(!v.ContainsKey("m_gameTypeSettings")||!v.ContainsKey("MarkedForDeath"))continue;int dlc=X.I(v,"m_DLCId"),vs=X.I(X.D(v["m_gameTypeSettings"]),"Type");if(dlc==0||(vs!=0&&vs!=1))continue;
    var go=db.Resolve(f,X.G(v,"#374"));string prefab=X.S(X.Obj(go),"#427");if(dlc==-1&&prefab!="CooperativeGameSession"&&prefab!="CompetitiveGameSession")continue;if(dlc!=-1&&prefab!="DLC"+dlc.ToString("00",CultureInfo.InvariantCulture)+"_"+(vs==1?"CompetitiveGameSession":"GameSession"))continue;
    var a=DirectoryRef(go);if(!X.Valid(a)||!seen.Add(a.File.BundlePath+"|"+a.File.Name+"|"+a.Id+"|"+dlc+"|"+vs))continue;var scenes=X.L(X.Obj(a),"Scenes");
    for(int i=0;i<scenes.Count;i++){var e=X.D(scenes[i]);var variants=X.L(e,"SceneVarients");if(X.I(e,"ActuallyAllowed")==0||variants.Count==0)continue;try{var entry=OfficialLevel(a.File,e,dlc,vs);if(entry!=null){entry["sortIndex"]=i;ret.Add(entry);}}catch(Exception ex){skipped.Add(X.S(X.D(variants[0]),"SceneName")+": "+ex.Message);}}
   }return ret;
  }
  // Early LevelEditor releases and existing community maps use a bare "info"
  // bundle; newer exports append the level-set name. Both contain real LevelInfoSO.
  static IEnumerable<string> InfoFiles(string folder){
   return X.Files(folder,"info*").Where(path=>{string name=Path.GetFileName(path);return name=="info"||name.StartsWith("info_",StringComparison.Ordinal);});
  }
  List<Dictionary<string,object>> DIY(){
   var ret=new List<Dictionary<string,object>>();if(!Directory.Exists(diy))return ret;db.Mount(X.Files(diy,"common*"));
   var folders=X.Dirs(Path.Combine(diy,"levels")).ToList();
   foreach(var folder in folders)db.RegisterMapDirectory(folder);
   foreach(var folder in folders)foreach(var path in InfoFiles(folder))try{db.ReadBundle(path);}catch(IOException){}catch(UnauthorizedAccessException){}
   foreach(var folder in folders)foreach(var path in InfoFiles(folder)){
    try{var files=db.ReadBundle(path);DiyInfos.AddRange(files);foreach(var f in files)foreach(var id in f.Typed("levelNameZH")){
     var v=f.Object(id);string scene=X.S(v,"sceneName");if(!X.Leaf(scene)||!File.Exists(Path.Combine(folder,scene)))continue;
     try{
      var ph=new List<List<Dictionary<string,object>>>{new List<Dictionary<string,object>>()};
      string type=X.I(v,"levelType")==2?"Horde":"Normal";
      if(type=="Horde"){for(int n=1;n<=4;n++){
       var cfg=db.Resolve(f,X.G(v,"config_"+n+"p"));if(!X.Valid(cfg))continue;
       var horde=db.Resolve(cfg.File,X.G(X.Obj(cfg),"hordeLevelConfig"));if(!X.Valid(horde))continue;
       var waves=X.L(X.Obj(horde),"hordeWaveDataSOs");
       for(int i=0;i<waves.Count;i++){var wave=db.Resolve(horde.File,waves[i]);if(!X.Valid(wave))continue;
        var list=db.Resolve(wave.File,X.G(X.Obj(wave),"recipeListSO"));if(!X.Valid(list))continue;
        foreach(var rr in X.L(X.Obj(list),"recipes"))Add(ph,i,DiyRecipe(list.File,rr));
       }
      }}else foreach(var rr in X.L(v,"recipes")){
       Add(ph,0,DiyRecipe(f,rr));
      }
      if(ph.Any(x=>x.Count>0)){string label=X.S(v,"levelNameZH");if(label.Length==0)label=X.S(v,"levelName");ret.Add(Level("diy_"+scene.ToLowerInvariant(),new List<string>{scene},label,"自定义关卡 (DIY)",true,type,ph));}
     }catch(Exception ex){skipped.Add(scene+": "+ex.Message);}
    }}catch(Exception ex){skipped.Add(Path.GetFileName(folder)+": "+ex.Message);}
   }return ret;
  }
  Dictionary<string,object> DiyRecipe(AssetFile file,object pointer){
   var q=db.Resolve(file,pointer);var u=X.Obj(q);string bn=X.S(u,"bundleName");
   if(u.ContainsKey("recipeName")&&u.ContainsKey("uID")&&u.ContainsKey("score")){int uid=X.I(u,"uID"),score=X.I(u,"score");string name=X.S(u,"recipeName");X.Require(uid!=0&&name.Length>0,"Invalid DIY recipe");return X.O("uid",uid,"rawName",name,"displayName",name,"baseScore",score);}
   return Recipe(db.ResolveNamedAsset(q.File,bn,X.S(u,"assetPath")),X.I(u,"score"));
  }
  static int U32(byte[] b,ref int at){X.Require(at>=0&&at+4<=b.Length,"Invalid text asset");int n=BitConverter.ToInt32(b,at);at+=4;return n;}
  static string TextString(byte[] b,ref int at){int n=U32(b,ref at);X.Require(n>=0&&n<=b.Length-at,"Invalid text length");string s=Encoding.UTF8.GetString(b,at,n);at=(at+n+3)&~3;return s;}
  void CompleteMetadata(List<Dictionary<string,object>> cats){
   var dlcs=new Dictionary<int,string>();var wanted=new HashSet<string>(cats.Select(x=>X.S(x,"sourceLabel")));wanted.Add("Text.Menu.Story");
   foreach(var f in db.Files)foreach(var id in f.Typed("m_NameLocalizationKey")){var v=f.Object(id);int k=X.I(v,"m_DLCID",int.MinValue);if(k!=int.MinValue&&X.S(v,"#427")=="DLC"+k.ToString("00",CultureInfo.InvariantCulture)){var key=X.S(v,"m_NameLocalizationKey");dlcs[k]=key;wanted.Add(key);}}
   var labels=new Dictionary<string,string>();
   foreach(var f in db.Files)foreach(var id in f.ObjectIds){if(f.ClassId(id)!=49)continue;try{var raw=f.Raw(id);if(raw.Length<8||raw.Length>8*1024*1024)continue;int at=0;string name=TextString(raw,ref at);if(!name.StartsWith("Localization",StringComparison.Ordinal)||!(name.EndsWith(" - Shared",StringComparison.Ordinal)||name.EndsWith(" - PC",StringComparison.Ordinal)))continue;int n=U32(raw,ref at);X.Require(n>=0&&n<=raw.Length-at,"Invalid localization");string[] rows=Encoding.UTF8.GetString(raw,at,n).TrimStart('\uFEFF').Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);if(rows.Length==0)continue;int col=Array.IndexOf(rows[0].Split('\t'),"Chinese");if(col<0)continue;foreach(var ln in rows.Skip(1)){var fields=ln.Split('\t');if(fields.Length>col&&wanted.Contains(fields[0])&&fields[col].Trim().Length>0)labels[fields[0]]=fields[col].Trim();}}catch(Exception){}}
   var index=new Dictionary<string,List<Dictionary<string,object>>>(StringComparer.OrdinalIgnoreCase);
   foreach(var v in cats){
    if(X.I(v,"isDiy")==0){string label,key;if(labels.TryGetValue(X.S(v,"sourceLabel"),out label))v["displayName"]=label;if(X.I(v,"isCompetitive")==0&&dlcs.TryGetValue(X.I(v,"dlcId"),out key)&&labels.TryGetValue(key,out label))v["groupName"]="DLC · "+label;}
    foreach(var phase in X.L(v,"phases"))foreach(var rr in X.L(X.D(phase),"recipes")){var rec=X.D(rr);rec["displayName"]=RecipeDisplayName(X.S(rec,"rawName"));}
    foreach(var scene in X.L(v,"scenes")){string s=X.S(scene);List<Dictionary<string,object>> ls;if(!index.TryGetValue(s,out ls))index[s]=ls=new List<Dictionary<string,object>>();ls.Add(v);}
   }
   foreach(var v in cats){var shared=X.L(v,"scenes").Where(s=>index[X.S(s)].Count>1).ToList();if(shared.Count>0)v["sharedScenes"]=shared;var mixed=shared.Where(s=>index[X.S(s)].Any(w=>PhaseSignature(v)!=PhaseSignature(w))).ToList();if(mixed.Count>0)v["ambiguousScenes"]=mixed;}
  }
  static string PhaseSignature(Dictionary<string,object> v){return string.Join(";",X.L(v,"phases").Select(p=>string.Join(",",X.L(X.D(p),"recipes").Select(r=>X.S(X.G(X.D(r),"uid"))).ToArray())).ToArray());}
  static string RecipeDisplayName(string raw){switch(raw){case "ChickenNuggetsAndChips_ChickenOnly":return "炸鸡块";case "ChickenNuggetsAndChips_ChipsOnly":return "炸土豆（薯条）";case "ChickenNuggetsAndChips_All":return "炸鸡薯条";case "BeefBurger":return "原味汉堡";default:return raw;}}
 }
}
