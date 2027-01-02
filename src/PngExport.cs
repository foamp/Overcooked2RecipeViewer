using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace RecipeViewerNext {
 public static partial class PngExport {
  [StructLayout(LayoutKind.Sequential)] struct Startup{public uint Version;public IntPtr Callback;public int NoThread,NoCodecs;}
  [StructLayout(LayoutKind.Sequential)] struct R{public float X,Y,W,H;public R(Box b){X=b.X;Y=b.Y;W=b.W;H=b.H;}}
  const string DLL="gdiplus.dll";
  [DllImport(DLL)] static extern int GdiplusStartup(out IntPtr token,ref Startup input,IntPtr output);
  [DllImport(DLL)] static extern void GdiplusShutdown(IntPtr token);
  [DllImport(DLL)] static extern int GdipCreateBitmapFromScan0(int w,int h,int stride,int fmt,IntPtr scan,out IntPtr bitmap);
  [DllImport(DLL)] static extern int GdipGetImageGraphicsContext(IntPtr bitmap,out IntPtr g);
  [DllImport(DLL)] static extern int GdipDeleteGraphics(IntPtr g);
  [DllImport(DLL)] static extern int GdipDisposeImage(IntPtr img);
  [DllImport(DLL)] static extern int GdipGraphicsClear(IntPtr g,uint color);
  [DllImport(DLL)] static extern int GdipScaleWorldTransform(IntPtr g,float sx,float sy,int order);
  [DllImport(DLL)] static extern int GdipSetInterpolationMode(IntPtr g,int mode);
  [DllImport(DLL)] static extern int GdipSetTextRenderingHint(IntPtr g,int mode);
  [DllImport(DLL)] static extern int GdipCreateSolidFill(uint color,out IntPtr brush);
  [DllImport(DLL)] static extern int GdipDeleteBrush(IntPtr brush);
  [DllImport(DLL)] static extern int GdipFillRectangle(IntPtr g,IntPtr brush,float x,float y,float w,float h);
  [DllImport(DLL,CharSet=CharSet.Unicode)] static extern int GdipCreateFontFamilyFromName(string name,IntPtr fonts,out IntPtr family);
  [DllImport(DLL)] static extern int GdipDeleteFontFamily(IntPtr family);
  [DllImport(DLL)] static extern int GdipCreateFont(IntPtr family,float size,int style,int unit,out IntPtr font);
  [DllImport(DLL)] static extern int GdipDeleteFont(IntPtr font);
  [DllImport(DLL,CharSet=CharSet.Unicode)] static extern int GdipDrawString(IntPtr g,string s,int length,IntPtr font,ref R rect,IntPtr format,IntPtr brush);
  [DllImport(DLL,CharSet=CharSet.Unicode)] static extern int GdipLoadImageFromFile(string path,out IntPtr img);
  [DllImport(DLL)] static extern int GdipGetImageWidth(IntPtr img,out uint w);
  [DllImport(DLL)] static extern int GdipGetImageHeight(IntPtr img,out uint h);
  [DllImport(DLL)] static extern int GdipDrawImageRectRect(IntPtr g,IntPtr img,float x,float y,float w,float h,float sx,float sy,float sw,float sh,int unit,IntPtr attributes,IntPtr callback,IntPtr state);
  [DllImport(DLL)] static extern int GdipDrawImageRect(IntPtr g,IntPtr img,float x,float y,float w,float h);
  [DllImport(DLL,CharSet=CharSet.Unicode)] static extern int GdipSaveImageToFile(IntPtr img,string path,ref Guid encoder,IntPtr args);
  static void Ok(int n){if(n!=0)throw new IOException("PNG rendering error "+n);}
  static uint Color(string c){return string.IsNullOrEmpty(c)?0u:0xff000000u|Convert.ToUInt32(c.Substring(1),16);}
  sealed class Canvas:IDisposable{
   IntPtr token,bmp,g,family;readonly Dictionary<string,IntPtr> images=new Dictionary<string,IntPtr>();readonly string tmp; readonly Func<string,byte[]> get;
   public Canvas(int w,int h,string tmp,Func<string,byte[]> get,string background=Design.Shell,float scale=1){this.tmp=tmp;this.get=get;try{var start=new Startup{Version=1};Ok(GdiplusStartup(out token,ref start,IntPtr.Zero));int px=(int)Math.Ceiling(w*scale),py=(int)Math.Ceiling(h*scale);if(px<=0||py<=0||px>30000||py>30000||(long)px*py>48000000)throw new IOException("图片过大，请减少每行张数或降低输出分辨率");Ok(GdipCreateBitmapFromScan0(px,py,0,0x26200A,IntPtr.Zero,out bmp));Ok(GdipGetImageGraphicsContext(bmp,out g));Ok(GdipGraphicsClear(g,Color(background)));Ok(GdipScaleWorldTransform(g,scale,scale,0));Ok(GdipSetInterpolationMode(g,7));Ok(GdipSetTextRenderingHint(g,4));if(GdipCreateFontFamilyFromName("Microsoft YaHei UI",IntPtr.Zero,out family)!=0)Ok(GdipCreateFontFamilyFromName("Microsoft YaHei",IntPtr.Zero,out family));}catch{Dispose();throw;}}
   public void Fill(Box b,string color){IntPtr brush;Ok(GdipCreateSolidFill(Color(color),out brush));try{Ok(GdipFillRectangle(g,brush,b.X,b.Y,b.W,b.H));}finally{GdipDeleteBrush(brush);}}
   public void Text(Box b,string s,float size,string color,bool bold=false){IntPtr f=IntPtr.Zero,brush=IntPtr.Zero;try{Ok(GdipCreateFont(family,size,bold?1:0,2,out f));Ok(GdipCreateSolidFill(Color(color),out brush));var r=new R(b);Ok(GdipDrawString(g,s??"",-1,f,ref r,IntPtr.Zero,brush));}finally{if(f!=IntPtr.Zero)GdipDeleteFont(f);if(brush!=IntPtr.Zero)GdipDeleteBrush(brush);}}
   IntPtr Load(string src){string name=Path.GetFileName(src);IntPtr img;if(!images.TryGetValue(name,out img)){var bytes=get(name);if(bytes==null)throw new IOException("missing icon "+name);string file=Path.Combine(tmp,images.Count+".png");File.WriteAllBytes(file,bytes);Ok(GdipLoadImageFromFile(file,out img));images.Add(name,img);}return img;}
   // Preserve the notch and side borders when a ticket spans several ingredients.
   public void Strip(Box b,string src,bool top){
    var img=Load(src);
    int sw=top?256:128,sh=top?256:125,cut=top?123:62;
    float cap=Math.Min((float)Math.Floor(b.W/2)-1,top?29:24);
    Slice(img,b.X,b.Y,cap,b.H,0,cut,sh);
    Slice(img,b.X+cap,b.Y,b.W-2*cap,b.H,cut,sw-2*cut,sh);
    Slice(img,b.Right-cap,b.Y,cap,b.H,sw-cut,cut,sh);
   }
   void Slice(IntPtr img,float x,float y,float w,float h,int sx,int sw,int sh){
    Ok(GdipDrawImageRectRect(g,img,x,y,w,h,sx,0,sw,sh,2,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero));
   }
   public void Image(Box b,string src,bool fit){if(string.IsNullOrEmpty(src))return;var img=Load(src);if(fit){uint w,h;Ok(GdipGetImageWidth(img,out w));Ok(GdipGetImageHeight(img,out h));float scale=Math.Min(b.W/w,b.H/h);float x=w*scale,y=h*scale;b=new Box(b.X+(b.W-x)/2,b.Y+(b.H-y)/2,x,y);}Ok(GdipDrawImageRect(g,img,b.X,b.Y,b.W,b.H));}
   public void Save(string path){var id=new Guid("557cf406-1a04-11d3-9a73-0000f81ef32e");Ok(GdipSaveImageToFile(bmp,path,ref id,IntPtr.Zero));}
   public void Dispose(){foreach(var img in images.Values)GdipDisposeImage(img);images.Clear();if(family!=IntPtr.Zero)GdipDeleteFontFamily(family);if(g!=IntPtr.Zero)GdipDeleteGraphics(g);if(bmp!=IntPtr.Zero)GdipDisposeImage(bmp);if(token!=IntPtr.Zero)GdiplusShutdown(token);family=g=bmp=token=IntPtr.Zero;}
  }
  public static void Build(string file,string title,List<Recipe> recipes,string json,Func<string,byte[]> get,List<int> rows=null,Density density=Density.Comfortable,bool grouped=false,ExportAppearance appearance=null){var data=J.D(OC2CustomOrderMod.Config.SimpleJson.ParseObject(json));var cards=J.D(J.G(data,"cards"));var theme=J.D(J.G(data,"theme"));var visuals=new List<RecipeVisual>();foreach(var recipe in recipes){object spec;visuals.Add(cards.TryGetValue(recipe.Key,out spec)?RecipeVisual.Read(spec):new RecipeVisual{Name=recipe.Name});}var grid=rows!=null?GridPlan.BuildRows(visuals,rows,1240,false,density):grouped?GridPlan.BuildGroups(visuals,RecipeCategories.GroupSizes(recipes),1240,density):GridPlan.Build(visuals,1240,false,density);
   string background=appearance==null?Design.Shell:appearance.Background,ink=appearance==null?Design.Ink:appearance.HeadingInk;float scale=appearance==null?1:appearance.Scale;bool header=appearance==null||appearance.Title;float topMargin=header?96:24;
   string top=J.S(J.G(J.D(J.G(theme,"top")),"src")),lower=J.S(J.G(J.D(J.G(theme,"lower")),"src"));string tmp=Path.Combine(Path.GetTempPath(),"oc2recipe-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);try{using(var c=new Canvas((int)Math.Ceiling(Math.Max(rows==null?1268:620,grid.Width+48)),(int)Math.Ceiling(grid.Height+topMargin+24),tmp,get,background,scale)){if(header){c.Text(new Box(24,18,Math.Max(570,grid.Width),38),title,26,ink,true);c.Text(new Box(24,62,Math.Max(570,grid.Width),24),"菜谱查看 · "+recipes.Count+" 道",15,ink);}
    if(grouped&&rows==null){var labels=RecipeCategories.GroupNames(recipes);var counts=RecipeCategories.GroupSizes(recipes);for(int i=0;i<grid.CategoryBands.Count;i++){var b=grid.CategoryBands[i].At(24,topMargin);c.Fill(b,Design.Panel);c.Text(b,labels[i]+" · "+counts[i]+" 道",16,Design.Ink,true);}}foreach(var item in grid.Items){var p=item.Plan;var r=recipes[item.Index];var v=visuals[item.Index];float x=item.Bounds.X+24,y=item.Bounds.Y+topMargin;c.Fill(item.Bounds.At(24,topMargin),Design.Line);c.Fill(new Box(x+1,y+1,item.Bounds.W-2,item.Bounds.H-2),Design.Paper);c.Text(p.Name.At(x,y+1),r.Name,r.Name.Length>23?12:DensitySpec.Get(density).Text,Design.Ink,true);if(r.Score>=0)c.Image(p.PriceIcon.At(x,y),"coin.png",true);c.Text(p.PriceNumber.At(x,y+4),RecipeCategories.PriceText(r),12,Design.Accent,true);c.Text(p.DishLabel.At(x,y),"成品"+(v.Dish.Count==0?" · 图标暂缺":""),12,Design.Muted);c.Text(p.IngredientsLabel.At(x,y),p.HasIngredients?(v.MainContainsSteps?"配料与前置工序":"食材 "+v.Ingredients.Count):v.Dish.Count==0?"食材 · 暂无法读取":"食材 · 原版未列",12,Design.Muted,true);if(p.HasTools)c.Text(p.ToolsLabel.At(x,y),"加工 "+v.Tools.Count,12,Design.Muted,true);
      foreach(var ic in p.Icons){bool dish=ic.Icon.Role==IconRole.Dish;c.Image(ic.Slot.At(x,y),dish?top:lower,false);c.Image(ic.Image.At(x,y),ic.Icon.Path,true);if(!dish&&p.ShowGroups&&ic.Icon.Group>=0)c.Fill(new Box(x+ic.Slot.X+4,y+ic.Slot.Bottom-3,ic.Slot.W-8,2),Design.GroupColors[ic.Icon.Group%Design.GroupColors.Length]);}
    }c.Save(file);}}finally{foreach(var f in Directory.GetFiles(tmp))File.Delete(f);Directory.Delete(tmp);}
  }
 }
}
