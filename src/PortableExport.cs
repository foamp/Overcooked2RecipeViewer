using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Globalization;
namespace RecipeViewerNext {
 public static class PortableExport {
  public static string Escape(string s){return (s??"").Replace("&","&amp;").Replace("<","&lt;").Replace(">","&gt;").Replace("\"","&quot;").Replace("'","&#39;");}
  private static string F(float n){return n.ToString("0.##",CultureInfo.InvariantCulture);}
  private static string Px(Box r){return "left:"+F(r.X)+"px;top:"+F(r.Y)+"px;width:"+F(r.W)+"px;height:"+F(r.H)+"px;";}
  public static string Build(string title,List<Recipe> recipes,List<Order> orders,string json,Func<string,byte[]> get,Density density=Density.Comfortable,bool grouped=false,List<int> rows=null){
   var root=J.D(OC2CustomOrderMod.Config.SimpleJson.ParseObject(json));var cards=J.D(J.G(root,"cards"));var theme=J.D(J.G(root,"theme"));var b=new StringBuilder();
   b.Append("<!doctype html><html lang='zh-CN'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>"+Escape(title)+"</title><style>*{box-sizing:border-box}body{background:"+Design.Shell+";color:"+Design.Ink+";font:15px 'Microsoft YaHei UI',sans-serif;padding:24px;max-width:1320px;margin:auto}h1{font-size:26px}main{display:flex;gap:12px;flex-wrap:wrap}.group{flex-basis:100%;margin:6px 0 0;font-size:17px;padding:6px 8px;background:"+Design.Panel+"}.custom-row{display:flex;gap:12px;width:100%;overflow-x:auto;padding-bottom:2px}.custom-row .card{flex-shrink:0}.card{background:"+Design.Paper+";border:1px solid "+Design.Line+";border-radius:8px;position:relative;overflow:hidden}.item{position:absolute;display:flex;align-items:center;justify-content:center;line-height:1.2}.name{font-size:"+DensitySpec.Get(density).Text+"px;font-weight:bold;justify-content:flex-start}.small{font-size:12px;color:"+Design.Muted+";justify-content:flex-start}.score{font-size:12px;font-weight:bold;color:"+Design.Accent+"}.icon{position:absolute;object-fit:contain}.bar{position:absolute;height:2px}</style><h1>"+Escape(title)+"</h1><p>Overcooked2RecipeViewer  ·  "+recipes.Count+" 道  ·  离线图鉴</p><main>");
   var imgs=new Dictionary<string,string>();string top=Uri(J.S(J.G(J.D(J.G(theme,"top")),"src")),imgs,get),lower=Uri(J.S(J.G(J.D(J.G(theme,"lower")),"src")),imgs,get);
   if(rows!=null&&rows.Count>0)b.Append("<div class=custom-row>");int category=-1,rowIndex=0,rowEnd=rows!=null&&rows.Count>0?rows[0]:int.MaxValue;for(int i=0;i<recipes.Count;i++){var r=recipes[i];if(rows!=null&&i==rowEnd){b.Append("</div><div class=custom-row>");rowEnd+=rows[++rowIndex];}if(grouped&&RecipeCategories.Of(r)!=category){category=RecipeCategories.Of(r);b.Append("<h2 class=group>"+Escape(RecipeCategories.Label(r))+"</h2>");} object spec;var visual=cards.TryGetValue(r.Key,out spec)?RecipeVisual.Read(spec):new RecipeVisual();var p=CardPlan.Build(visual,DensitySpec.Get(density).Min+60,orders!=null,density);
    b.Append("<article class='card' style='width:"+F(p.Bounds.W)+"px;height:"+F(p.Bounds.H)+"px'>");
    Label(b,p.Name,string.IsNullOrEmpty(visual.Name)?r.Name:visual.Name,"name");if(r.Score>=0)b.Append("<img class=icon style="+Quote(Px(p.PriceIcon))+" src="+Quote(Uri("coin.png",imgs,get))+" alt=金币>");Label(b,p.PriceNumber,RecipeCategories.PriceText(r),"score");if(orders!=null)Label(b,p.Meta,"#"+(i+1)+" • "+orders[i].Seconds.ToString("0.0",CultureInfo.InvariantCulture)+"s","small");
    Label(b,p.DishLabel,"成品"+(visual.Dish.Count==0?" · 暂缺":""),"small");Label(b,p.IngredientsLabel,p.HasIngredients?(visual.MainContainsSteps?"配料与前置工序":"食材 "+visual.Ingredients.Count):visual.Dish.Count==0?"食材 · 暂无法读取":"食材 · 原版未列","small");if(p.HasTools)Label(b,p.ToolsLabel,"加工 "+visual.Tools.Count,"small");
    foreach(var ic in p.Icons){string bg=ic.Icon.Role==IconRole.Dish?top:lower;var src=Uri(ic.Icon.Path,imgs,get);if(!string.IsNullOrEmpty(bg))b.Append("<img class='icon' style='"+Px(ic.Slot)+"object-fit:fill' src='"+bg+"'>");if(!string.IsNullOrEmpty(src))b.Append("<img class='icon' style='"+Px(ic.Image)+"' src='"+src+"' title='"+Escape(ic.Icon.Name)+"'>");if(p.ShowGroups&&ic.Icon.Role!=IconRole.Dish&&ic.Icon.Group>=0)b.Append("<span class='bar' style='left:"+F(ic.Slot.X+4)+"px;top:"+F(ic.Slot.Bottom-3)+"px;width:"+F(ic.Slot.W-8)+"px;background:"+Design.GroupColors[ic.Icon.Group%Design.GroupColors.Length]+"'></span>");}
    b.Append("</article>");
   }
   if(rows!=null&&rows.Count>0)b.Append("</div>");return b.Append("</main></html>").ToString();
  }
  private static string Quote(string v){return "\u0027"+Escape(v)+"\u0027";}private static void Label(StringBuilder b,Box r,string text,string cls){b.Append("<span class='item "+cls+"' style='"+Px(r)+"'>"+Escape(text)+"</span>");}
  private static string Uri(string path,Dictionary<string,string> imgs,Func<string,byte[]> get){string n=Path.GetFileName(path);if(string.IsNullOrEmpty(n))return "";string u;if(imgs.TryGetValue(n,out u))return u;var data=get(n);u=data==null?"":"data:image/png;base64,"+Convert.ToBase64String(data);imgs[n]=u;return u;}
 }
}
