using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Globalization;
using Json = OC2CustomOrderMod.Config.SimpleJson;
namespace RecipeViewerNext {
 public static class J {
  public static Dictionary<string,object> D(object v){return v as Dictionary<string,object> ?? new Dictionary<string,object>();}
  public static List<object> L(object v){return v as List<object> ?? new List<object>();}
  public static object G(Dictionary<string,object> d,string k){object v;return d.TryGetValue(k,out v)?v:null;}
  public static string S(object v){return v==null?"":Convert.ToString(v,CultureInfo.InvariantCulture);}
  public static int I(object v,int def=0){int i;return int.TryParse(S(v),out i)?i:def;}
  public static Dictionary<string,object> O(params object[] pairs){var d=new Dictionary<string,object>();for(int i=0;i+1<pairs.Length;i+=2)d[(string)pairs[i]]=pairs[i+1];return d;}
 }
 public sealed class Recipe {
  public int Uid, Score=-1; public string Raw="", Name="";
  public string Key { get {return Uid.ToString(CultureInfo.InvariantCulture)+"|"+Raw;} }
  public static Recipe Read(object value){var d=J.D(value);return new Recipe{Uid=J.I(J.G(d,"uid")),Raw=J.S(J.G(d,"rawName")),Name=J.S(J.G(d,"displayName")),Score=J.I(J.G(d,"baseScore"),-1)};}
  public object Write(){return J.O("uid",Uid,"rawName",Raw,"displayName",Name,"baseScore",Score);}
 }
 public sealed class Phase { public int Index; public string Name; public List<Recipe> Recipes=new List<Recipe>(); }
 public sealed class Level {
  public string Key, Name, Group, Scene, LegacyKey; public List<string> Scenes=new List<string>(); public List<Phase> Phases=new List<Phase>();
  public bool Live, IsHorde;
  public List<Recipe> All(int phase=-1){var list=new List<Recipe>(); var keys=new HashSet<string>(StringComparer.Ordinal);foreach(var p in Phases){if(phase>=0&&p.Index!=phase)continue;foreach(var r in p.Recipes)if(keys.Add(r.Key))list.Add(r);}return list;}
 }
 public sealed class Catalog {
  public List<Level> Levels=new List<Level>(); public Dictionary<string,Recipe> Recipes=new Dictionary<string,Recipe>(StringComparer.Ordinal);
  public int Skipped;
  public static Catalog Read(string json){var c=new Catalog();var root=Json.ParseObject(json); c.Skipped=J.L(J.G(root,"skipped")).Count;foreach(var item in J.L(J.G(root,"catalog"))){var d=J.D(item); var l=new Level{Key=J.S(J.G(d,"levelKey")),Name=J.S(J.G(d,"displayName")),Group=J.S(J.G(d,"groupName")),Scene=J.S(J.G(d,"sceneName")),IsHorde=J.S(J.G(d,"roundType"))=="Horde"};foreach(var s in J.L(J.G(d,"scenes")))l.Scenes.Add(J.S(s)); foreach(var ph in J.L(J.G(d,"phases"))){var pd=J.D(ph);var p=new Phase{Index=J.I(J.G(pd,"phaseIndex")),Name=J.S(J.G(pd,"title"))};var seen=new HashSet<string>();foreach(var rr in J.L(J.G(pd,"recipes"))){var r=Recipe.Read(rr);if(seen.Add(r.Key)){p.Recipes.Add(r);c.Recipes[r.Key]=r;}}l.Phases.Add(p);}if(l.Phases.Count>0)c.Levels.Add(l);}return c;}
  public Level UniqueScene(string scene){Level result=null;foreach(var l in Levels){if(l.Scene!=scene&&!l.Scenes.Contains(scene))continue;if(result!=null)return null;result=l;}return result;}
  public string Display(string key){return Recipes.ContainsKey(key)?Recipes[key].Name:key;}
 }
 public sealed class Order {public Recipe Recipe; public uint Id; public int Team,Phase; public double Seconds;
  public object Write(){return J.O("recipe",Recipe.Write(),"id",Id,"team",Team,"phase",Phase,"seconds",Seconds);}
  public static Order Read(object v){var d=J.D(v);double s;double.TryParse(J.S(J.G(d,"seconds")),NumberStyles.Float,CultureInfo.InvariantCulture,out s);uint id;uint.TryParse(J.S(J.G(d,"id")),out id);return new Order{Recipe=Recipe.Read(J.G(d,"recipe")),Id=id,Team=J.I(J.G(d,"team"),-1),Phase=J.I(J.G(d,"phase"),-1),Seconds=s};}
 }
 public sealed class Match {
  public string Id="", LevelKey="", Name="", Scene="", Started="", Ended="", Reason="进行中"; public int Players=-1;
  public List<Order> Orders=new List<Order>();
  private readonly HashSet<string> seen=new HashSet<string>(StringComparer.Ordinal);
  public bool Add(Recipe r,uint id,int team,int phase,double seconds){if(r==null||!seen.Add(team.ToString(CultureInfo.InvariantCulture)+":"+id.ToString(CultureInfo.InvariantCulture)))return false;Orders.Add(new Order{Recipe=r,Id=id,Team=team,Phase=phase,Seconds=Math.Max(0,seconds)});return true;}
  public object Write(){var list=new List<object>();foreach(var o in Orders)list.Add(o.Write());return J.O("version",1,"id",Id,"levelKey",LevelKey,"name",Name,"scene",Scene,"started",Started,"ended",Ended,"reason",Reason,"players",Players,"orders",list);}
  public static Match Read(string json){var d=Json.ParseObject(json);if(J.I(J.G(d,"version"))!=1)throw new FormatException("history version");var m=new Match{Id=J.S(J.G(d,"id")),LevelKey=J.S(J.G(d,"levelKey")),Name=J.S(J.G(d,"name")),Scene=J.S(J.G(d,"scene")),Started=J.S(J.G(d,"started")),Ended=J.S(J.G(d,"ended")),Reason=J.S(J.G(d,"reason")),Players=J.I(J.G(d,"players"),-1)};foreach(var x in J.L(J.G(d,"orders"))){var o=Order.Read(x);m.Add(o.Recipe,o.Id,o.Team,o.Phase,o.Seconds);}return m;}
 }
 public sealed class HistoryStore {
  public readonly string DirectoryPath;
  public HistoryStore(string path){DirectoryPath=path;Directory.CreateDirectory(path);}
  public static string Now(){return DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);}
  public static Match New(string scene,string key,string name,int players){return new Match{Id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N").Substring(0,8),Scene=scene,LevelKey=key,Name=name,Players=players,Started=Now()};}
  private string PathFor(string id){if(string.IsNullOrEmpty(id)||id.IndexOfAny(Path.GetInvalidFileNameChars())>=0||id.Contains("..")||id.Contains("/")||id.Contains("\\"))throw new ArgumentException("invalid history id");return Path.Combine(DirectoryPath,id+".json");}
  public void Save(Match m){if(m==null||m.Orders.Count==0)return;var path=PathFor(m.Id);var tmp=path+".tmp";File.WriteAllText(tmp,Json.Serialize(m.Write(),false),new UTF8Encoding(false));if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}
  public List<string> Files(){var f=Directory.GetFiles(DirectoryPath,"*.json");Array.Sort(f,StringComparer.Ordinal);Array.Reverse(f);return new List<string>(f);}
  public Match Load(string path){var m=Match.Read(File.ReadAllText(path,Encoding.UTF8));if(m.Ended.Length==0)m.Reason="未正常结束 / 历史快照";return m;}
  public string Export(Match m){var s=new StringBuilder();s.AppendLine(m.Name+" | "+m.Started+" | "+m.Reason);s.AppendLine("序号\t时间(秒)\t队伍\t阶段\t菜谱\tUID\t原名");for(int i=0;i<m.Orders.Count;i++){var o=m.Orders[i];s.AppendLine((i+1)+"\t"+o.Seconds.ToString("0.0",CultureInfo.InvariantCulture)+"\t"+o.Team+"\t"+(o.Phase<0?"未知":(o.Phase+1).ToString())+"\t"+o.Recipe.Name+"\t"+o.Recipe.Uid+"\t"+o.Recipe.Raw);}return s.ToString();}
 }
 public static class Layout {
  public static int Columns(float width,float minimum,float gap){return Math.Max(1,(int)Math.Floor((width+gap)/(minimum+gap)));}
  public static float CellWidth(float width,int cols,float gap){return (width-(cols-1)*gap)/Math.Max(1,cols);}
 }
}
