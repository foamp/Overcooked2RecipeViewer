using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Json=OC2CustomOrderMod.Config.SimpleJson;
namespace RecipeViewerNext {
 public sealed class RecipeSort {
  readonly string path,legacy; readonly Dictionary<string,List<string>> saved=new Dictionary<string,List<string>>(),draft=new Dictionary<string,List<string>>();
  public RecipeSort(string path,string legacy){this.path=path;this.legacy=legacy;if(File.Exists(path)){var d=Json.ParseObject(File.ReadAllText(path));if(J.I(J.G(d,"version"))!=1)throw new FormatException("sort version");foreach(var pair in J.D(J.G(d,"sort"))){var l=new List<string>();foreach(var x in J.L(pair.Value))l.Add(J.S(x));saved[pair.Key]=l;}}}
  public static string Key(Level l,int phase){return l.Key+"|phase:"+phase;}
  public List<Recipe> Apply(Level l,int phase){var key=Key(l,phase);var all=l.All(phase);List<string> ids;if(!draft.TryGetValue(key,out ids)&&!saved.TryGetValue(key,out ids))return all;return Ordered(all,ids);}
  static List<Recipe> Ordered(List<Recipe> all,List<string> ids){var outp=new List<Recipe>();var seen=new HashSet<string>();foreach(string id in ids)foreach(var r in all)if(r.Key==id&&seen.Add(id)){outp.Add(r);break;}foreach(var r in all)if(seen.Add(r.Key))outp.Add(r);return outp;}
  public bool HasOrder(Level l,int phase){var k=Key(l,phase);return saved.ContainsKey(k)||draft.ContainsKey(k);} public void SetOrder(Level l,int phase,List<Recipe> list){Set(l,phase,list);} public bool Dirty(Level l,int phase){return draft.ContainsKey(Key(l,phase));}
  public bool Move(Level l,int phase,string from,string to,bool after){var list=Apply(l,phase);int i=list.FindIndex(r=>r.Key==from),j=list.FindIndex(r=>r.Key==to);if(i<0||j<0||i==j)return false;var r0=list[i];list.RemoveAt(i);j=list.FindIndex(r=>r.Key==to);list.Insert(j+(after?1:0),r0);Set(l,phase,list);return true;}
  void Set(Level l,int phase,List<Recipe> list){var ids=new List<string>();foreach(var r in list)ids.Add(r.Key);draft[Key(l,phase)]=ids;}
  public void Reset(Level l,int phase){Set(l,phase,l.All(phase));}
  public void Save(Level l,int phase){string k=Key(l,phase);List<string> d;if(!draft.TryGetValue(k,out d))return;var next=new Dictionary<string,object>();foreach(var pair in saved)next[pair.Key]=pair.Value.ToArray();next[k]=d.ToArray();Directory.CreateDirectory(Path.GetDirectoryName(path));string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,Json.Serialize(J.O("version",1,"sort",next),false),new UTF8Encoding(false));if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);saved[k]=new List<string>(d);draft.Remove(k);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
  static string Decode(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
  public List<string> LegacyNames(string key){var names=new List<string>();foreach(var e in Legacy(key))names.Add(e.Key);return names;}
  IEnumerable<KeyValuePair<string,List<string>>> Legacy(string key){if(string.IsNullOrEmpty(key)||!File.Exists(legacy))yield break;var lines=File.ReadAllLines(legacy,Encoding.UTF8);if(lines.Length==0||lines[0]!="RecipeLayoutV1")throw new FormatException("旧布局文件格式不符");for(int i=1;i<lines.Length;i++){var f=lines[i].Split('\t');if(f.Length<3||Decode(f[1])!=key)continue;string name,rows;if(f[0]=="D"&&f.Length==3){name="旧草稿";rows=f[2];}else if(f[0]=="S"&&f.Length==4){name=Decode(f[2]);rows=f[3];}else continue;var ids=new List<string>();foreach(string row in rows.Split(';'))foreach(string id in row.Split(',')){if(id.Length==0)continue;string t=Decode(id);int at=t.LastIndexOf('|');if(at>0)ids.Add(t.Substring(0,at));}yield return new KeyValuePair<string,List<string>>(name,ids);}}
  public bool Import(Level l,int phase,string name){foreach(var row in Legacy(l.LegacyKey))if(row.Key==name){var all=l.All(phase);if(!all.Exists(r=>row.Value.Contains(r.Key)))return false;Set(l,phase,Ordered(all,row.Value));return true;}return false;}
 }
}
