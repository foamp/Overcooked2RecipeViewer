using System;
using System.Collections.Generic;
using UnityEngine;
using Json=OC2CustomOrderMod.Config.SimpleJson;
namespace RecipeViewerNext {
 internal sealed class Art{
  private readonly Dictionary<string,RecipeVisual> entries=new Dictionary<string,RecipeVisual>(StringComparer.Ordinal);
  private readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
  private readonly Dictionary<string,object> theme;
  internal readonly int MissingCount;
  public Art(string json){var d=Json.ParseObject(json);theme=J.D(J.G(d,"theme"));MissingCount=J.L(J.G(d,"missing")).Count;foreach(var kv in J.D(J.G(d,"cards")))entries[kv.Key]=RecipeVisual.Read(kv.Value);}
  public string Name(Recipe r){RecipeVisual v;if(entries.TryGetValue(r.Key,out v)&&!string.IsNullOrEmpty(v.Name))return v.Name;return r.Name;}
  public RecipeVisual Visual(Recipe r,OrderDefinitionNode fallback){RecipeVisual v;if(entries.TryGetValue(r.Key,out v))return v;v=new RecipeVisual{Name=r.Name};if(fallback==null||fallback.m_orderGuiDescription==null)return v;var tiles=fallback.m_orderGuiDescription;
   // Only explicit game data can identify a fallback main-lane icon as food or
   // processing. A mixed DIY main lane may contain operations, so unknown roles
   // are never counted as ingredients by guesswork.
   var food=new HashSet<Sprite>();var operations=new HashSet<Sprite>();var stack=new Stack<OrderDefinitionNode>();var seen=new HashSet<int>();stack.Push(fallback);
   while(stack.Count>0&&seen.Count<4096){var n=stack.Pop();if(n==null||!seen.Add(n.GetInstanceID()))continue;
    var ingredient=n as IngredientOrderNode;if(ingredient!=null&&ingredient.m_iconSprite!=null)food.Add(ingredient.m_iconSprite);
    var item=n as ItemOrderNode;if(item!=null&&item.m_iconSprite!=null)food.Add(item.m_iconSprite);
    var cooking=n as CookedCompositeOrderNode;if(cooking!=null&&cooking.m_cookingStep!=null&&cooking.m_cookingStep.m_iconSprite!=null)operations.Add(cooking.m_cookingStep.m_iconSprite);
    var composite=n as CompositeOrderNode;if(composite!=null&&composite.m_composition!=null)foreach(var child in composite.m_composition)if(child!=null)stack.Push(child);
   }
   for(int i=0;i<tiles.Length;i++){var d=tiles[i];if(d==null||d.m_tileDefinition==null)continue;var main=d.m_tileDefinition.m_mainPictures;var mods=d.m_tileDefinition.m_modifierPictures;int position=0;
    if(main!=null)foreach(var sprite in main){if(sprite==null)continue;var role=i==0?IconRole.Dish:food.Contains(sprite)==operations.Contains(sprite)?IconRole.Unknown:operations.Contains(sprite)?IconRole.Tool:IconRole.Ingredient;
     var icon=new IconSpec{Native=sprite,Name=sprite.name,Role=role,Group=i-1,Order=position++};(role==IconRole.Dish?v.Dish:role==IconRole.Tool?v.Tools:role==IconRole.Ingredient?v.Ingredients:v.Unknown).Add(icon);}
    if(mods!=null)foreach(var sprite in mods)if(sprite!=null)v.Tools.Add(new IconSpec{Native=sprite,Name=sprite.name,Role=IconRole.Tool,Group=i-1,Order=position++});
   }return v;}
  private Texture2D Texture(string path){
   if(string.IsNullOrEmpty(path))return null;string n=System.IO.Path.GetFileName(path);Texture2D t;if(textures.TryGetValue(n,out t))return t;
   try{byte[] data=Viewer.ResourceBytes("rv."+n);if(data==null){textures[n]=null;return null;}t=new Texture2D(2,2,TextureFormat.RGBA32,false);if(!ImageConversion.LoadImage(t,data,true)){UnityEngine.Object.Destroy(t);t=null;}else{t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;}textures[n]=t;return t;}catch{textures[n]=null;return null;}
  }
  internal static Rect R(Box b,float x=0,float y=0){return new Rect(b.X+x,b.Y+y,b.W,b.H);}
  private void Back(Rect r,bool root){var t=Texture(J.S(J.G(J.D(J.G(theme,root?"top":"lower")),"src")));if(t!=null)GUI.DrawTexture(r,t,ScaleMode.StretchToFill,true);}
  private static bool Sprite(Rect r,Sprite sprite){if(sprite==null||sprite.texture==null)return false;try{if(sprite.packed&&sprite.packingRotation!=SpritePackingRotation.None)return false;Rect sr=sprite.textureRect;Texture tex=sprite.texture;float f=Mathf.Min(r.width/sr.width,r.height/sr.height);float w=sr.width*f,h=sr.height*f;GUI.DrawTextureWithTexCoords(new Rect(r.x+(r.width-w)/2,r.y+(r.height-h)/2,w,h),tex,new Rect(sr.x/tex.width,sr.y/tex.height,sr.width/tex.width,sr.height/tex.height),true);return true;}catch{return false;}}
  public bool MatchesIngredients(Recipe r,string query){RecipeVisual v;if(!entries.TryGetValue(r.Key,out v))return false;foreach(var item in v.Ingredients){if((item.Name+" "+OC2CustomOrderMod.Discovery.RecipeNameFormatter.FormatDisplayName(item.Name)).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)return true;}foreach(var item in v.Tools){if((item.Name+" "+OC2CustomOrderMod.Discovery.RecipeNameFormatter.FormatDisplayName(item.Name)).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)return true;}return false;} public int Complexity(Recipe r){RecipeVisual v;return entries.TryGetValue(r.Key,out v)?v.Ingredients.Count+2*v.Tools.Count:int.MaxValue;} public void DrawCoin(Rect r){var t=Texture("coin.png");if(t!=null)GUI.DrawTexture(r,t,ScaleMode.ScaleToFit,true);} public bool Draw(CardPlan plan,float x,float y,Action<Rect,Color> fill){
   foreach(var icon in plan.Icons){bool dish=icon.Icon.Role==IconRole.Dish;var sr=R(icon.Slot,x,y);var ir=R(icon.Image,x,y);Back(sr,dish);var sprite=icon.Icon.Native as Sprite;if(sprite!=null)Sprite(ir,sprite);else{var t=Texture(icon.Icon.Path);if(t!=null)GUI.DrawTexture(ir,t,ScaleMode.ScaleToFit,true);}
    if(!dish&&plan.ShowGroups&&icon.Icon.Group>=0){var col=Viewer.Hex(Design.GroupColors[icon.Icon.Group%Design.GroupColors.Length]);fill(new Rect(sr.x+4,sr.yMax-3,sr.width-8,2),col);}
   }
   return plan.Icons.Count>0;
  }
  internal void DrawOrder(CardPlan p,float x,float y){
   // Draw the lower panels first so the plate lip covers their top edges.
   for(int i=p.Strips.Count-1;i>=0;i--)Back(R(p.Strips[i],x,y),i==0);
   foreach(var icon in p.Icons){
    var live=icon.Icon.Native as Sprite;if(live!=null){if(!Sprite(R(icon.Image,x,y),live))GUI.Label(R(icon.Slot,x,y),"缺图");continue;}
    var t=Texture(icon.Icon.Path);
    if(t!=null)GUI.DrawTexture(R(icon.Image,x,y),t,ScaleMode.ScaleToFit,true);
   }
  }
  public void Dispose(){foreach(var t in textures.Values)if(t!=null)UnityEngine.Object.Destroy(t);textures.Clear();}
 }
}
