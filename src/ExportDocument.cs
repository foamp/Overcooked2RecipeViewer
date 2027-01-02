using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
namespace RecipeViewerNext {
 // Immutable per-render copy; no changes to the saved board layout.
 public sealed class ExportAppearance {
  public static readonly string[] Names={"奶油米白","柔和白","原版蓝灰","墨灰","透明"};
  public static readonly string[] Colors={"#F4ECDD","#FFFDF7","#324A54","#252B30",null};
  public int Palette=0, Columns=0, Resolution=1;
  public bool Original=true, Title=false;
  public Density Density=Density.Compact;
  public string Background{get{return Colors[Math.Max(0,Math.Min(Colors.Length-1,Palette))];}}
  public string HeadingInk{get{return Palette==2||Palette==3?"#FFFDF7":Design.Ink;}}
  public float Scale{get{return Resolution==2?2f:1f;}}
  public ExportAppearance Copy(){return (ExportAppearance)MemberwiseClone();}
  public List<int> Rows(int count,List<int> original){
   if(count<=0)throw new IOException("没有可导出的菜谱");
   if(Columns>0)return BoardLogic.Wrap(count,Math.Min(count,Columns));
   if(original==null||original.Count==0)throw new IOException("没有分行布局");
   int n=0;foreach(int c in original){if(c<1||c>count-n)throw new IOException("分行与菜谱数不一致");n+=c;}
   if(n!=count)throw new IOException("分行与菜谱数不一致");return new List<int>(original);
  }
 }
 public static class ExportDocument {
  public static int Dimension(byte[] png,int offset){
   if(png==null||png.Length<24||png[0]!=137||png[1]!=80||png[2]!=78||png[3]!=71)throw new IOException("预览 PNG 无效");
   return png[offset]<<24|png[offset+1]<<16|png[offset+2]<<8|png[offset+3];
  }
  public static string SafeName(string title){
   var b=new StringBuilder();
   foreach(char c in title??"菜单")b.Append(Array.IndexOf(Path.GetInvalidFileNameChars(),c)>=0||char.IsControl(c)?'-':c);
   string name=b.ToString().Trim(' ','.');if(name.Length>90)name=name.Substring(0,90);
   return "菜单-"+(name.Length==0?"菜谱":name)+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
  }
  public static byte[] Html(string title,List<Recipe> recipes,List<int> rows,string json,byte[] png,ExportAppearance style,bool includeCachedDetails=true){
   var e=new Func<string,string>(PortableExport.Escape);
   var data=J.D(J.G(J.D(OC2CustomOrderMod.Config.SimpleJson.ParseObject(json)),"cards"));
   var s=new StringBuilder("<!doctype html><html lang='zh-CN'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>");
   s.Append(e(title)).Append("</title><style>html{color-scheme:light}body{margin:0;font:15px 'Microsoft YaHei UI',sans-serif;background:#F4ECDD;color:#253C40}.sheet{overflow:auto;padding:20px;text-align:center;min-height:60vh;background:")
    .Append(style.Background??"#FFFDF7").Append("}.sheet img{display:block;max-width:100%;height:auto;margin:auto;object-fit:contain}.sheet img:active{max-width:none}details{margin:10px 20px 20px;padding:14px;background:#FFFDF7;border:1px solid #D8CCBB;border-radius:8px}summary{cursor:pointer;font-weight:bold}ol{padding-left:32px}li{margin:6px 0}small{color:#627473}</style><main class='sheet'><img alt='")
    .Append(e(title+" · "+recipes.Count+" 道菜谱")).Append("' width='").Append(Dimension(png,16)).Append("' height='").Append(Dimension(png,20))
    .Append("' src='data:image/png;base64,").Append(Convert.ToBase64String(png)).Append("'></main><details><summary>菜谱详情（").Append(recipes.Count).Append(" 道，按导出顺序）</summary><ol>");
   int index=0,row=0;
   foreach(int count in rows){row++;for(int i=0;i<count;i++){
    var recipe=recipes[index++];object spec;var visual=data.TryGetValue(recipe.Key,out spec)?RecipeVisual.Read(spec):new RecipeVisual();
    s.Append("<li><strong>").Append(e(recipe.Name)).Append("</strong> <small>第 ").Append(row).Append(" 行 · ").Append(e(RecipeCategories.PriceText(recipe))).Append("</small>");
    if(!includeCachedDetails)s.Append("<br><small>以实际原版菜卡图为准。</small>");
    else{
     if(visual.Dish.Count==0)s.Append("<br><small>图卡暂缺，食材暂无法读取</small>");
     var groups=new SortedDictionary<int,List<IconSpec>>();
     foreach(var icons in new[]{visual.Ingredients,visual.Tools})foreach(var icon in icons){List<IconSpec> group;if(!groups.TryGetValue(icon.Group,out group))groups[icon.Group]=group=new List<IconSpec>();group.Add(icon);}
     int no=0;foreach(var g in groups.Values){g.Sort((x,y)=>x.Order.CompareTo(y.Order));s.Append("<br><small>第 ").Append(++no).Append(" 组</small>：");
      for(int k=0;k<g.Count;k++){if(k>0)s.Append(" → ");s.Append(g[k].Role==IconRole.Tool?"加工：":"食材：").Append(e(g[k].Name));}
     }
    }
    s.Append("</li>");
   }}
   return new UTF8Encoding(false).GetBytes(s.Append("</ol></details></html>").ToString());
  }
  static void Names(StringBuilder s,List<IconSpec> icons,Func<string,string> escape){for(int i=0;i<icons.Count;i++){if(i>0)s.Append("、");s.Append(escape(icons[i].Name));}}
  public static void Save(string path,byte[] bytes,bool allowOverwrite=true){
   if(path==null)return; // canceled dialog never creates files
   if(bytes==null||bytes.Length==0)throw new IOException("导出内容为空");
   path=Path.GetFullPath(path);
   string dir=Path.GetDirectoryName(path);
   if(!Directory.Exists(dir))throw new DirectoryNotFoundException(dir);
   string stage=Path.Combine(dir,".oc2-export-"+Guid.NewGuid().ToString("N")+".tmp");
   try{using(var f=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush();}
    if(File.Exists(path)){if(!allowOverwrite)throw new IOException("文件已存在，未覆盖");File.Replace(stage,path,null);}else File.Move(stage,path);
   }finally{if(File.Exists(stage))File.Delete(stage);}
  }
 }
}
