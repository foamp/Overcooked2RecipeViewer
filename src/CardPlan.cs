using System;
using System.Collections.Generic;
namespace RecipeViewerNext {
 public struct Box {public float X,Y,W,H;public Box(float x,float y,float w,float h){X=x;Y=y;W=w;H=h;} public float Right{get{return X+W;}}public float Bottom{get{return Y+H;}} public Box At(float x,float y){return new Box(X+x,Y+y,W,H);}}
 public static class Design {
  public const string Shell="#F4ECDD",Panel="#E9E0D1",Paper="#FFFDF7",Line="#D8CCBB",Ink="#253C40",Muted="#627473",Accent="#346D72",LightAccent="#DDEAE5",Hover="#E4EDE8",Marker="#C17B48";
  public static readonly string[] GroupColors={"#B66D42","#5D8D8C","#7A6A9E","#888B54","#B56477","#587CA5"};
  public const float DefaultScale=1.5f,MinCardWidth=340,Gap=12,Outer=20,Side=230,HistorySide=260,HeadEnd=90,Foot=40;
  public const int DefaultCardPercent=75;
  public static int CardPercent(int percent){return Math.Max(60,Math.Min(100,percent));}
  public static int Capacity(float width,Density density,int percent){
   float min=(float)Math.Floor(DensitySpec.Get(density).Min*CardPercent(percent)/100f);
   return Math.Max(1,(int)((width-20+Gap)/(min+Gap)));
  }
  public const float Slot=46,Icon=42,SlotGap=4;
  public static float Scale(float screenW,float screenH,float requested){return Math.Min(Math.Max(.5f,Math.Min(2f,requested)),Math.Min(screenW/1080f,screenH/670f));}
  public static Box Window(float sw,float sh,float scale){float w=Math.Min(1320,sw/scale-24),h=Math.Min(860,sh/scale-24);return new Box((sw/scale-w)/2,(sh/scale-h)/2,w,h);}
  // Editorial header, one quiet command strip, optional in-flow task drawers.
  public static Box CatalogCopyButton(Box main){return new Box(main.Right-232,main.Y+4,102,32);}
  public static Box CatalogShareButton(Box main){return new Box(main.Right-124,main.Y+4,120,32);}
  public static Box CatalogTitle(Box main){return new Box(main.X+4,main.Y,main.W-250,32);}
  public static Box CatalogSubtitle(Box main){return new Box(main.X+4,main.Y+30,main.W-8,22);}
  public static int CatalogPhaseColumns(float width){return Math.Max(1,(int)((width-96)/80));}
  public static float CatalogPhaseHeight(float width,int count){if(count==0)return 0;int cols=CatalogPhaseColumns(width);return Math.Max(1,(count+cols-1)/cols)*34;}
  public static Box CatalogPhaseButton(Box main,int index){int cols=CatalogPhaseColumns(main.W);return new Box(main.X+90+(index%cols)*80,main.Y+54+(index/cols)*34,76,30);}
  public static float CatalogToolsY(Box main,int count){return main.Y+54+CatalogPhaseHeight(main.W,count);}
  public static Box CatalogTool(Box main,int count,int index,bool sidebar){
   float y=CatalogToolsY(main,count);
   switch(index){
    case 0:return new Box(main.X+4,y,134,34);
    case 1:return new Box(main.X+146,y,114,34);
    case 2:return new Box(main.X+268,y,112,34);
    case 3:return new Box(main.Right-(sidebar?312:200),y,96,34);
    case 4:return new Box(main.Right-100,y,96,34);
    default:return new Box(main.Right-208,y,104,34);
   }
  }
  public static Box CatalogGrid(Box main,int phaseButtons,bool rowTools=false,bool legacyTools=true){float y=CatalogToolsY(main,phaseButtons)+42+(legacyTools?38:0)+(rowTools?38:0);return new Box(main.X+4,y,main.W-8,Math.Max(0,main.Bottom-y));}
  public static Box FocusGrid(Box main){return new Box(main.X+4,main.Y+64,main.W-8,Math.Max(0,main.H-64));} public static Box HistoryGrid(Box main){float y=main.Y+HistoryLayout.GridStart;return new Box(main.X+4,y,main.W-8,Math.Max(0,main.Bottom-y));}
  public static Box MainPane(Box window,bool sidebar,bool history=false){float side=sidebar?(history?HistorySide:Side)+14:0;return new Box(Outer+side,HeadEnd,window.W-Outer*2-side,window.H-HeadEnd-Foot);}
 }
 public enum IconRole { Dish,Ingredient,Tool,Unknown }
 public sealed class IconSpec {public string Path="",Name="";public IconRole Role;public int Group,Order; public object Native;}
 public sealed class RecipeVisual {
  public string Name=""; public List<IconSpec> Dish=new List<IconSpec>(),Ingredients=new List<IconSpec>(),Tools=new List<IconSpec>(),Unknown=new List<IconSpec>();
  public static RecipeVisual Read(object v){
   var data=J.D(v);var output=new RecipeVisual{Name=J.S(J.G(data,"displayName"))};var tiles=J.L(J.G(data,"tiles"));if(tiles.Count==0)return output;
   var children=new HashSet<int>();foreach(var t in tiles)foreach(var c in J.L(J.G(J.D(t),"children")))children.Add(J.I(c,-1));
   int root=0;for(int i=0;i<tiles.Count;i++)if(!children.Contains(i)){root=i;break;}
   var order=new List<int>();var seen=new HashSet<int>();Walk(tiles,root,seen,order);for(int i=0;i<tiles.Count;i++)Walk(tiles,i,seen,order);
   int group=0;
   foreach(int i in order){var t=J.D(tiles[i]);bool isRoot=i==root;
    var toolIndices=new HashSet<int>();foreach(var n in J.L(J.G(t,"mainToolIndices")))toolIndices.Add(J.I(n,-1));int position=0;
    foreach(var s in J.L(J.G(t,"main"))){var d=J.D(s);var role=isRoot?IconRole.Dish:toolIndices.Contains(position)?IconRole.Tool:IconRole.Ingredient;position++;
     var icon=new IconSpec{Path=J.S(J.G(d,"src")),Name=J.S(J.G(d,"name")),Role=role,Group=isRoot?-1:group,Order=position-1};(role==IconRole.Dish?output.Dish:role==IconRole.Tool?output.Tools:output.Ingredients).Add(icon);}
    foreach(var s in J.L(J.G(t,"mod"))){var d=J.D(s);output.Tools.Add(new IconSpec{Path=J.S(J.G(d,"src")),Name=J.S(J.G(d,"name")),Role=IconRole.Tool,Group=isRoot?-1:group,Order=position++});}if(!isRoot)group++;
   }
   return output;
  }
  private static void Walk(List<object> tiles,int i,HashSet<int> seen,List<int> order){if(i<0||i>=tiles.Count||!seen.Add(i))return;order.Add(i);foreach(var c in J.L(J.G(J.D(tiles[i]),"children")))Walk(tiles,J.I(c,-1),seen,order);}
 }
 public sealed class IconPlacement {public IconSpec Icon;public Box Slot,Image;}
 public sealed class CardPlan {
  public List<Box> Strips;
  public bool Decorated;public bool Reduced;public int TitleSize;public Box Bounds,Name,Score,PriceIcon,PriceNumber,Meta,DishLabel,IngredientsLabel,ToolsLabel,UnknownLabel;public bool HasIngredients,HasTools,HasUnknown,ShowGroups;public Density Density;public List<IconPlacement> Icons=new List<IconPlacement>();
  public static CardPlan Build(RecipeVisual art,float width,bool history,Density density=Density.Comfortable,int percent=100){
   if(percent<100)return ReducedCard(art,width,history,density,Design.CardPercent(percent));
   var d=DensitySpec.Get(density);
   bool slim=width<d.Min&&density==Density.Compact;
   bool recent=history&&density==Density.Compact;
   if(slim){
    d.Dish=width<190?46:54;d.Text=14;d.Slot=width<190?34:36;d.Icon=d.Slot-2;
    // Long names use a second line when the coin would crowd the title.
    d.Header=width<206?52:37;
   }
   float header=d.Header+(history?29:0)-(recent?4:0);
   float nameY=history?34:5,headH=header-nameY;
   var p=new CardPlan{TitleSize=(int)d.Text,Density=density,Bounds=new Box(0,0,width,0),Meta=history?new Box(10,6,width-20,25):new Box(),Name=new Box(10,nameY,width-78,headH),Score=new Box(width-66,nameY,56,headH),PriceIcon=new Box(width-64,nameY+Math.Max(0,(headH-19)/2),19,19),PriceNumber=new Box(width-43,nameY,32,headH)};
   if(slim){
    p.Name.W=width-67;p.Score.X=width-54;p.Score.W=48;p.PriceIcon.X=width-53;p.PriceIcon.W=p.PriceIcon.H=16;p.PriceNumber.X=width-36;p.PriceNumber.W=30;
   }
   float dx=slim?7:10,dy=header+8,dish=d.Dish;float ix=dish+(slim?13:density==Density.Compact?18:24),available=width-ix-8;int cols=Math.Max(1,(int)Math.Floor((available+d.Gap)/(d.Slot+d.Gap)));
   p.DishLabel=new Box(dx,dy+dish+3,dish,23);
   int dcount=art.Dish.Count;int dc=Math.Max(1,Math.Min(2,dcount)),dr=Math.Max(1,(dcount+dc-1)/dc);float ds=Math.Min(dish/dc,dish/dr);
   for(int i=0;i<dcount;i++){float x=dx+(dish-dc*ds)/2+(i%dc)*ds,y=dy+(dish-dr*ds)/2+(i/dc)*ds;var box=new Box(x,y,ds,ds);p.Icons.Add(new IconPlacement{Icon=art.Dish[i],Slot=box,Image=new Box(x+5,y+5,ds-10,ds-10)});}
   p.HasIngredients=art.Ingredients.Count>0;p.HasTools=art.Tools.Count>0;p.HasUnknown=art.Unknown.Count>0;var groups=new HashSet<int>();foreach(var t in art.Ingredients)groups.Add(t.Group);foreach(var t in art.Tools)groups.Add(t.Group);p.ShowGroups=groups.Count>1;
   float y0=header+(recent?4:6);p.IngredientsLabel=new Box(ix,y0,available,22);float iy=y0+(recent?22:24);
   Add(p,art.Ingredients,ix,iy,cols,d);
   int ingRows=(art.Ingredients.Count+cols-1)/cols;
   float end=iy+Math.Max(1,ingRows)*(d.Slot+d.Gap)-d.Gap;
   p.ToolsLabel=new Box(ix,end+(recent?4:6),available,22);
   if(p.HasTools){float ty=p.ToolsLabel.Y+(recent?22:24);Add(p,art.Tools,ix,ty,cols,d);int tr=(art.Tools.Count+cols-1)/cols;end=ty+tr*(d.Slot+d.Gap)-d.Gap;}
   if(p.HasUnknown){p.UnknownLabel=new Box(ix,end+(recent?4:6),available,22);float uy=p.UnknownLabel.Y+(recent?22:24);Add(p,art.Unknown,ix,uy,cols,d);end=uy+((art.Unknown.Count+cols-1)/cols)*(d.Slot+d.Gap)-d.Gap;}
   p.Bounds=new Box(0,0,width,Math.Max(header+dish+44,end+(recent?9:12)));return p;
  }
  // Reflow the icon lanes without scaling the IMGUI matrix or mouse coordinates.
  static CardPlan ReducedCard(RecipeVisual art,float width,bool history,Density density,int percent){
   var d=DensitySpec.Get(density);
   float k=percent/100f;
   int font=Math.Max(12,(int)Math.Round(d.Text*k));
   float head=font+16,top=history?30:3;
   var p=new CardPlan{
    Reduced=true,Density=density,TitleSize=font,HasIngredients=art.Ingredients.Count>0,HasTools=art.Tools.Count>0,HasUnknown=art.Unknown.Count>0,
    Name=new Box(7,top,width-60,head),Score=new Box(width-51,top,46,head),
    PriceIcon=new Box(width-50,top+(head-16)/2,16,16),PriceNumber=new Box(width-34,top,29,head),
    Meta=history?new Box(7,4,width-14,24):new Box()
   };
   float dish=Math.Min((float)Math.Round(d.Dish*k),width*.28f);
   float x=dish+13,available=width-x-6,y=top+head+7;
   d.Gap=2;
   // Fit common four-ingredient recipes on a single line where icons stay legible.
   int wanted=Math.Min(4,Math.Max(1,Math.Max(art.Unknown.Count,Math.Max(art.Ingredients.Count,art.Tools.Count))));
   float fit=(float)Math.Floor((available+d.Gap)/wanted)-d.Gap;
   d.Slot=Math.Min((float)Math.Round((d.Slot-3)*k),Math.Max(21,fit));
   d.Icon=d.Slot-2;
   int cols=Math.Max(1,(int)((available+d.Gap)/(d.Slot+d.Gap)));
   int ingRows=(art.Ingredients.Count+cols-1)/cols, toolRows=(art.Tools.Count+cols-1)/cols;
   float ingredients=ingRows==0?0:ingRows*(d.Slot+d.Gap)-d.Gap;
   float tools=toolRows==0?0:toolRows*(d.Slot+d.Gap)-d.Gap;
   float unknown=art.Unknown.Count==0?0:((art.Unknown.Count+cols-1)/cols)*(d.Slot+d.Gap)-d.Gap;float between=ingRows>0&&toolRows>0?5:0;float beforeUnknown=unknown>0&&(ingredients+tools)>0?5:0;float total=ingredients+tools+unknown+between+beforeUnknown;
   float height=Math.Max(dish,total),iy=y+(height-total)/2;
   p.Bounds=new Box(0,0,width,y+height+7);
   float dy=y+(height-dish)/2;
   p.DishLabel=new Box(6,dy,dish,dish);
   int count=art.Dish.Count,dc=Math.Min(2,Math.Max(count,1)),dr=Math.Max(1,(count+dc-1)/dc);
   float ds=dish/Math.Max(dc,dr);
   for(int i=0;i<count;i++){
    var b=new Box(6+(dish-dc*ds)/2+(i%dc)*ds,dy+(dish-dr*ds)/2+(i/dc)*ds,ds,ds);
    p.Icons.Add(new IconPlacement{Icon=art.Dish[i],Slot=b,Image=new Box(b.X+ds*.06f,b.Y+ds*.06f,ds*.88f,ds*.88f)});
   }
   Add(p,art.Ingredients,x,iy,cols,d);
   Add(p,art.Tools,x,iy+ingredients+between,cols,d);
   Add(p,art.Unknown,x,iy+total-unknown,cols,d);
   var groups=new HashSet<int>();
   foreach(var icon in p.Icons)if(icon.Icon.Role!=IconRole.Dish)groups.Add(icon.Icon.Group);
   p.ShowGroups=groups.Count>1;
   return p;
  }
  private static void Add(CardPlan p,List<IconSpec> list,float x,float y,int cols,DensitySpec d){for(int i=0;i<list.Count;i++){float xx=x+(i%cols)*(d.Slot+d.Gap),yy=y+(i/cols)*(d.Slot+d.Gap),pad=(d.Slot-d.Icon)/2;p.Icons.Add(new IconPlacement{Icon=list[i],Slot=new Box(xx,yy,d.Slot,d.Slot),Image=new Box(xx+pad,yy+pad,d.Icon,d.Icon)});}}
 }
 public sealed class GridItem{public CardPlan Plan;public Box Bounds;public int Index;}
 public sealed class GridPlan{
  public bool NaturalWidths;
  public List<float> RowWidths=new List<float>();
  public int Columns;public float Height,CardWidth,Width;public List<Box> RowBands=new List<Box>(),CategoryBands=new List<Box>();public List<GridItem> Items=new List<GridItem>();
  public static GridPlan BuildRows(IList<RecipeVisual> visuals,IList<int> sizes,float width,bool handles=true,Density density=Density.Comfortable,int percent=100){
   var g=new GridPlan();var spec=DensitySpec.Get(density);float k=Design.CardPercent(percent)/100f;int fit=Design.Capacity(width,density,percent);g.CardWidth=Math.Max((float)Math.Floor(spec.Min*k),Math.Min((spec.Min+74)*k,(width-20+Design.Gap)/fit-Design.Gap));float y=0;int index=0;
   foreach(int count in sizes){if(count<=0||count>visuals.Count-index)throw new ArgumentException("Invalid row");float card=g.CardWidth;
    if(handles&&density==Density.Compact){
     float fitWidth=(width-20+Design.Gap)/count-Design.Gap;
     card=Math.Max(percent<100?Math.Max(138,152*k):152,Math.Min(card,fitWidth));
    }
    g.RowWidths.Add(card);
    float rowWidth=count*card+(count-1)*Design.Gap;g.Width=Math.Max(g.Width,rowWidth);g.Columns=Math.Max(g.Columns,count);
    if(handles){g.RowBands.Add(new Box(0,y,Math.Max(width-20,rowWidth),30));y+=36;}
    var local=new List<CardPlan>();float max=0;for(int j=0;j<count&&index+j<visuals.Count;j++){var cp=CardPlan.Build(visuals[index+j],card,false,density,percent);local.Add(cp);max=Math.Max(max,cp.Bounds.H);}
    for(int j=0;j<local.Count;j++)g.Items.Add(new GridItem{Index=index+j,Plan=local[j],Bounds=new Box(j*(card+Design.Gap),y,card,max)});
    index+=local.Count;y+=max+Design.Gap;
   }
   if(index!=visuals.Count)throw new ArgumentException("row recipe count mismatch");if(handles){g.RowBands.Add(new Box(0,y,Math.Max(width-20,g.Width),30));y+=34;}
   if(handles)g.Width=Math.Max(g.Width,width-20);g.Height=y;return g;
  }
  public static GridPlan BuildGroups(IList<RecipeVisual> visuals,IList<int> groups,float width,Density density){
   var plan=new GridPlan();int offset=0;float y=0;foreach(int count in groups){if(count<=0)continue;plan.CategoryBands.Add(new Box(0,y,width-20,24));y+=26;var batch=new List<RecipeVisual>();for(int i=0;i<count;i++)batch.Add(visuals[offset+i]);var g=Build(batch,width,false,density);foreach(var item in g.Items){item.Index+=offset;item.Bounds=item.Bounds.At(0,y);plan.Items.Add(item);}plan.Columns=g.Columns;plan.CardWidth=g.CardWidth;offset+=count;y+=g.Height;}
   if(offset!=visuals.Count)throw new ArgumentException("group count mismatch");plan.Height=y;plan.Width=Math.Max(1,width-20);return plan;
  }
  public static GridPlan Build(IList<RecipeVisual> visuals,float width,bool history,Density density=Density.Comfortable,int percent=100){
   var g=new GridPlan();float usable=Math.Max(1,width-20);g.Columns=Design.Capacity(width,density,percent);g.CardWidth=(usable-(g.Columns-1)*Design.Gap)/g.Columns;
   float y=0;for(int start=0;start<visuals.Count;start+=g.Columns){int count=Math.Min(g.Columns,visuals.Count-start);float rowHeight=0;var local=new List<CardPlan>();for(int j=0;j<count;j++){var plan=CardPlan.Build(visuals[start+j],g.CardWidth,history,density,percent);local.Add(plan);rowHeight=Math.Max(rowHeight,plan.Bounds.H);}for(int j=0;j<count;j++){g.Items.Add(new GridItem{Index=start+j,Plan=local[j],Bounds=new Box(j*(g.CardWidth+Design.Gap),y,g.CardWidth,rowHeight)});}y+=rowHeight+Design.Gap;}
   g.Height=y;g.Width=usable;return g;
  }
 }
}
