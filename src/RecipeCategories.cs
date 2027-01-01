using System;
using System.Collections.Generic;
using System.Globalization;
namespace RecipeViewerNext {
 public enum SortMode{Category,Price,Name,Original,Custom,Complexity}
 public enum Density{Compact,Comfortable,Large}
 public static class RecipeCategories{
  public static readonly string[] Labels={"饮料 / 冰沙","沙拉 / 水果","汉堡 / 卷饼 / 热狗","披萨","意面 / 面条","寿司","蒸菜 / 饺子","炸物","甜点 / 蛋糕","汤 / 火锅","烤肉 / 串烧","早餐","米饭 / 炒饭","其他"};
  static bool Has(string n,params string[] words){foreach(var w in words)if(n.IndexOf(w,StringComparison.Ordinal)>=0)return true;return false;}
  public static int Of(Recipe r){string n=(r.Raw??"").ToLowerInvariant();
   if(Has(n,"burger","burrito","hotdog","汉堡","卷饼","热狗"))return 2;
   if(Has(n,"pizza","披萨"))return 3;
   if(Has(n,"pasta","noodle","意面","面条"))return 4;
   if(Has(n,"sushi","寿司"))return 5;
   if(Has(n,"steamedspecial","dumpling","蒸饺","饺子"))return 6;
   if(Has(n,"cake","pancake","smores","donut","fruitpie","moonpie","pudding","eggtart","蛋糕","煎饼","月饼","布丁","甜甜圈"))return 8;
   if(Has(n,"smoothie","hotchocolate","coldchocolate","sodafloat","beerfloat","juice","teapot","冰沙","果汁","热可可"))return 0;
   if(Has(n,"salad","fruitplatter","platter","沙拉","果盘"))return 1;
   if(Has(n,"kebob","kebab","barbecue","roast","串烧","烤肉"))return 10;
   if(Has(n,"soup","hotpot","borscht","porridge","火锅","汤","粥"))return 9;
   if(Has(n,"breakfast","早餐"))return 11;
   if(Has(n,"fried_rice","friedrice","gyuudon","tamagoyaki_and_rice","炒饭"))return 12;
   if(Has(n,"nuggets","fry_","fishandchip","chickenandchip","tonkatsu","tenpura","tempura","炸鸡","炸鱼","薯条"))return 7;
   // Same actual custom package assigns UIDs to the named group of milk/ice/fruit drinks.
   // Prefer known identity, not a numeric range alone; fruit-only ambiguous recipes remain Other.
   if(r.Uid>=19991000&&r.Uid<=19991030&&Has(n,"milk","ice","hotapple","hotstrawberry"))return 0;
   if(n.EndsWith("_rice",StringComparison.Ordinal))return 12;
   return 13;
  }
  public static string Label(Recipe r){return Labels[Of(r)];}
  public static string PriceText(Recipe r){return r.Score<0?"—":r.Score.ToString(CultureInfo.InvariantCulture);}
  public static List<Recipe> Order(List<Recipe> source,SortMode mode,Func<Recipe,int> complexity=null){var result=new List<Recipe>(source);if(mode==SortMode.Original||mode==SortMode.Custom)return result;var orig=new Dictionary<string,int>();for(int i=0;i<source.Count;i++)orig[source[i].Key]=i;result.Sort((a,b)=>{int c=0;if(mode==SortMode.Category)c=Of(a).CompareTo(Of(b));else if(mode==SortMode.Price)c=(b.Score<0?-1:b.Score).CompareTo(a.Score<0?-1:a.Score);else if(mode==SortMode.Name)c=string.Compare(a.Name,b.Name,StringComparison.CurrentCultureIgnoreCase);else if(mode==SortMode.Complexity&&complexity!=null)c=complexity(a).CompareTo(complexity(b));return c!=0?c:orig[a.Key].CompareTo(orig[b.Key]);});return result;}
  public static List<int> GroupSizes(List<Recipe> ordered){var sizes=new List<int>();int last=-1;foreach(var r in ordered){int c=Of(r);if(c!=last){sizes.Add(1);last=c;}else sizes[sizes.Count-1]++;}return sizes;}
  public static List<string> GroupNames(List<Recipe> ordered){var names=new List<string>();int last=-1;foreach(var r in ordered){int c=Of(r);if(c!=last){names.Add(Labels[c]);last=c;}}return names;}
 }
 public sealed class DensitySpec{
  public float Min,Slot,Icon,Gap,Dish,Header,Text;
  public static DensitySpec Get(Density density){if(density==Density.Compact)return new DensitySpec{Min=266,Slot=42,Icon=40,Gap=2,Dish=66,Header=37,Text=15};if(density==Density.Large)return new DensitySpec{Min=390,Slot=56,Icon=52,Gap=4,Dish=112,Header=46,Text=18};return new DensitySpec{Min=340,Slot=46,Icon=42,Gap=4,Dish=94,Header=42,Text=17};}
 }
}
