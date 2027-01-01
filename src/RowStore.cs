using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using Json=OC2CustomOrderMod.Config.SimpleJson;
namespace RecipeViewerNext{
 public sealed class RowStore{
  sealed class Entry{public List<List<string>> Draft;public Dictionary<string,List<List<string>>> Named=new Dictionary<string,List<List<string>>>(StringComparer.Ordinal);}
  readonly Dictionary<string,Entry> scopes=new Dictionary<string,Entry>();readonly string file,legacy;
  public RowStore(string path,string legacyPath){file=path;legacy=legacyPath;if(File.Exists(file)){var data=Json.ParseObject(File.ReadAllText(file));if(J.I(J.G(data,"version"))!=1)throw new FormatException("row version");foreach(var kv in J.D(J.G(data,"scopes"))){var v=J.D(kv.Value);var e=new Entry{Draft=ReadRows(J.G(v,"draft"))};foreach(var n in J.D(J.G(v,"named")))e.Named[n.Key]=ReadRows(n.Value);scopes.Add(kv.Key,e);}}}
  static List<List<string>> ReadRows(object v){var rows=new List<List<string>>();foreach(var r in J.L(v)){var row=new List<string>();foreach(var item in J.L(r))row.Add(J.S(item));if(row.Count>0)rows.Add(row);}return rows;}
  static List<List<string>> Clone(List<List<string>> rows){var r=new List<List<string>>();foreach(var x in rows)r.Add(new List<string>(x));return r;}
  static object WriteRows(List<List<string>> rows){var a=new List<object>();if(rows!=null)foreach(var row in rows)a.Add(row.ToArray());return a;}
  Entry Scope(Level l,int phase){string key=RecipeSort.Key(l,phase);Entry e;if(!scopes.TryGetValue(key,out e)){e=new Entry();scopes.Add(key,e);}return e;}
  static List<List<string>> Reconcile(List<List<string>> rows,List<Recipe> pool,int columns=0){var valid=new HashSet<string>();foreach(var r in pool)valid.Add(r.Key);var output=new List<List<string>>();var seen=new HashSet<string>();if(rows!=null)foreach(var old in rows){var line=new List<string>();foreach(var id in old)if(valid.Contains(id)&&seen.Add(id))line.Add(id);if(line.Count>0)output.Add(line);}if(seen.Count==valid.Count)return output;List<string> append=null;int category=-1;foreach(var r in columns>0?pool:RecipeCategories.Order(pool,SortMode.Category))if(seen.Add(r.Key)){int next=RecipeCategories.Of(r);if(append==null||(columns>0?append.Count>=columns:next!=category)){category=next;append=new List<string>();output.Add(append);}append.Add(r.Key);}return output;}
  public void Replace(Level l,int phase,List<List<string>> rows){
   var valid=l.All(phase);
   var remaining=new HashSet<string>();foreach(var r in valid)remaining.Add(r.Key);
   foreach(var row in rows){
    if(row.Count==0)throw new ArgumentException("空行");
    foreach(var id in row)if(!remaining.Remove(id))throw new ArgumentException("菜谱重复或已变更");
   }
   if(remaining.Count>0)throw new ArgumentException("菜谱不完整");
   Scope(l,phase).Draft=Clone(rows);
  }
  internal object DraftId(Level l,int phase){return Scope(l,phase).Draft;}
  public bool HasDraft(Level l,int phase){var d=Scope(l,phase).Draft;return d!=null&&d.Count>0;}
  public List<List<string>> Get(Level l,int phase){return Reconcile(Scope(l,phase).Draft,l.All(phase));}
  public List<Recipe> Flatten(Level l,int phase){var map=new Dictionary<string,Recipe>();foreach(var r in l.All(phase))map[r.Key]=r;var outp=new List<Recipe>();foreach(var row in Get(l,phase))foreach(var id in row)outp.Add(map[id]);return outp;}
  public List<int> Sizes(Level l,int phase){var s=new List<int>();foreach(var row in Get(l,phase))s.Add(row.Count);return s;}
  public bool MoveCard(Level l,int phase,string from,string to,bool after,int newRow=-1){var rows=Get(l,phase);int source=-1;for(int i=0;i<rows.Count;i++)if(rows[i].Contains(from)){source=i;break;}if(source<0||from==to&&newRow<0)return false;if(newRow<0&&!rows.Exists(r=>r.Contains(to)))return false;rows[source].Remove(from);if(rows[source].Count==0){rows.RemoveAt(source);if(newRow>source)newRow--;}if(newRow>=0){rows.Insert(Math.Min(newRow,rows.Count),new List<string>{from});}else{var row=rows.Find(x=>x.Contains(to));row.Insert(row.IndexOf(to)+(after?1:0),from);}Scope(l,phase).Draft=rows;return true;}
  public bool MoveRow(Level l,int phase,int from,int before){var rows=Get(l,phase);if(from<0||from>=rows.Count||before<0||before>rows.Count||before==from||before==from+1)return false;var row=rows[from];rows.RemoveAt(from);if(before>from)before--;rows.Insert(before,row);Scope(l,phase).Draft=rows;return true;}
  public void Reset(Level l,int phase){Scope(l,phase).Draft=Reconcile(null,l.All(phase));}
  public void UseOrder(Level l,int phase,List<Recipe> recipes,int width=3){Scope(l,phase).Draft=Reconcile(null,recipes,width);}
  public List<string> Names(Level l,int phase){var list=new List<string>(Scope(l,phase).Named.Keys);list.Sort(StringComparer.Ordinal);return list;}
  public string SaveNamed(Level l,int phase,string name,List<List<string>> snapshot=null){var e=Scope(l,phase);name=(name??"").Trim();if(name.Length==0){int i=1;while(e.Named.ContainsKey("方案 "+i))i++;name="方案 "+i;}if(e.Named.ContainsKey(name))throw new ArgumentException("名称已存在，请填写新名称");e.Named[name]=snapshot==null?Get(l,phase):Clone(snapshot);try{Save();}catch{e.Named.Remove(name);throw;}return name;}
  public bool LoadNamed(Level l,int phase,string name){var e=Scope(l,phase);List<List<string>> r;if(!e.Named.TryGetValue(name,out r))return false;e.Draft=Clone(r);return true;}
  public bool DeleteNamed(Level l,int phase,string name){var e=Scope(l,phase);if(!e.Named.Remove(name))return false;Save();return true;}
  public void Save(){var data=new Dictionary<string,object>();foreach(var kv in scopes){var named=new Dictionary<string,object>();foreach(var n in kv.Value.Named)named[n.Key]=WriteRows(n.Value);data[kv.Key]=J.O("draft",WriteRows(kv.Value.Draft),"named",named);}Directory.CreateDirectory(Path.GetDirectoryName(file));var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,Json.Serialize(J.O("version",1,"scopes",data),false),new UTF8Encoding(false));if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);}finally{if(File.Exists(temp))File.Delete(temp);}}
  static string Decode(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
  public bool ImportLegacy(Level l,int phase,string name){if(string.IsNullOrEmpty(l.LegacyKey)||!File.Exists(legacy))return false;var lines=File.ReadAllLines(legacy,Encoding.UTF8);if(lines.Length==0||lines[0]!="RecipeLayoutV1")throw new FormatException("旧布局文件格式");for(int i=1;i<lines.Length;i++){var parts=lines[i].Split('\t');if(parts.Length<3||Decode(parts[1])!=l.LegacyKey)continue;string n=parts[0]=="D"?"旧草稿":parts.Length==4?Decode(parts[2]):"";if(n!=name)continue;var rows=new List<List<string>>();foreach(var raw in parts[parts.Length-1].Split(';')){var row=new List<string>();foreach(var item in raw.Split(',')){if(item.Length==0)continue;var id=Decode(item);int end=id.LastIndexOf('|');if(end>0)row.Add(id.Substring(0,end));}if(row.Count>0)rows.Add(row);}var valid=l.All(phase);if(!rows.Exists(r=>r.Exists(id=>valid.Exists(x=>x.Key==id))))return false;Scope(l,phase).Draft=Reconcile(rows,valid);return true;}return false;}
 }
}
