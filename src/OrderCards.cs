using System;
using System.Collections.Generic;

namespace RecipeViewerNext {
 // Keep the game's ingredient groups. The in-game viewer reserves a taller
 // upper panel for the plate than the compact PNG does.
 internal static class OrderCards {
  static void Pictures(CardPlan p,List<string> paths,List<UnityEngine.Sprite> natives,IconRole role,Box strip,float y,float step,float edge){
   float x=strip.X+(strip.W-(paths.Count-1)*step-edge)*.5f;
   for(int i=0;i<paths.Count;i++){
    var box=new Box(x+i*step,y,edge,edge);
    p.Icons.Add(new IconPlacement{Icon=new IconSpec{Role=role,Path=paths[i],Native=natives.Count==0?null:natives[i]},Slot=box,Image=box});
   }
  }
  internal static CardPlan Create(NativeTicketLayout.Ticket ticket,Density density,int percent,bool history){
   float cell=(density==Density.Compact?36:density==Density.Comfortable?43:51)*Design.CardPercent(percent)/100f;
   float sx=cell/NativeTicketLayout.Unit, pitch=.87f*cell,sy=pitch/NativeTicketLayout.Unit;
   float top=2.42f*cell,plate=2.38f*cell;
   float bodyWidth=ticket.Width*sx, width=(float)Math.Ceiling(Math.Max(bodyWidth,plate)+6);
   if(history)width=Math.Max(width,156);
   float y=history?30:2;
   var p=new CardPlan{Density=density,Strips=new List<Box>(),Reduced=true,
    Meta=history?new Box(1,1,width-2,24):new Box()};
   var head=new Box((width-bodyWidth)/2,y,bodyWidth,top+3);
   p.Strips.Add(head);
   foreach(var band in ticket.Bands){
    if(band.Head){
     Pictures(p,band.Main,band.NativeMain,IconRole.Dish,head,y,cell,plate);
     continue;
    }
    var b=band.Bounds;
    float left=head.X+b.X*sx, w=b.W*sx;
    if(ticket.Bands.Count==2)left=(width-w)/2;
    float line=y+top+(b.Y-NativeTicketLayout.Unit)*sy;
    var strip=new Box(left,line-3,w,b.H*sy+3);
    p.Strips.Add(strip);
    Pictures(p,band.Main,band.NativeMain,IconRole.Ingredient,strip,line+.035f*cell,cell,.79f*cell);
    Pictures(p,band.Mods,band.NativeMods,IconRole.Tool,strip,strip.Bottom-.79f*cell,cell,.64f*cell);
   }
   p.Bounds=new Box(0,0,width,(float)Math.Ceiling(y+top+(ticket.Height-NativeTicketLayout.Unit)*sy+3));
   return p;
  }
  // A new-style card is only a title/price shell around the measured native geometry.
  internal static CardPlan CreateDecorated(NativeTicketLayout.Ticket ticket,Density density,int percent,bool history){
   var p=Create(ticket,density,percent,false);float width=Math.Max(p.Bounds.W+16,Math.Max(175,230*Design.CardPercent(percent)/100f));float dx=(width-p.Bounds.W)/2,header=history?58:34;
   for(int i=0;i<p.Strips.Count;i++)p.Strips[i]=p.Strips[i].At(dx,header);
   foreach(var icon in p.Icons){icon.Slot=icon.Slot.At(dx,header);icon.Image=icon.Image.At(dx,header);}
   p.Decorated=true;p.TitleSize=Math.Max(12,DensitySpec.Get(density).Text>0?(int)(DensitySpec.Get(density).Text*Design.CardPercent(percent)/100f):12);
   p.Bounds=new Box(0,0,width,p.Bounds.H+header+8);float y=history?28:4;
   p.Name=new Box(8,y,width-66,28);p.Score=new Box(width-54,y,48,28);
   p.PriceIcon=new Box(width-52,y+5,17,17);p.PriceNumber=new Box(width-33,y,31,28);
   p.Meta=history?new Box(8,2,width-16,24):new Box();return p;
  }
  internal static List<int> Wrap(IList<CardPlan> cards,float width){
   var rows=new List<int>();
   int count=0;
   float x=0;
   foreach(var card in cards){
    if(count>0&&x+card.Bounds.W>width-20){
     rows.Add(count);count=0;x=0;
    }
    x+=card.Bounds.W+Design.Gap;
    count++;
   }
   if(count>0)rows.Add(count);
   return rows;
  }
  internal static GridPlan Arrange(IList<CardPlan> cards,IList<int> rows,float width){
   bool handles=rows!=null;
   if(!handles)rows=Wrap(cards,width);
   var grid=new GridPlan{Width=Math.Max(1,width-20),NaturalWidths=true};
   float y=0;
   int index=0;
   foreach(int count in rows){
    if(count<1||count>cards.Count-index)throw new ArgumentException("Invalid ticket row");
    if(handles){grid.RowBands.Add(new Box(0,y,width-20,30));y+=36;}
    float x=0,h=0;
    for(int col=0;col<count;col++,index++){
     var card=cards[index];
     grid.Items.Add(new GridItem{Index=index,Plan=card,Bounds=card.Bounds.At(x,y)});
     x+=card.Bounds.W+Design.Gap;
     h=Math.Max(h,card.Bounds.H);
    }
    grid.Columns=Math.Max(grid.Columns,count);
    grid.Width=Math.Max(grid.Width,x-Design.Gap);
    y+=h+Design.Gap;
   }
   if(index!=cards.Count)throw new ArgumentException("Incomplete ticket rows");
   if(handles){grid.RowBands.Add(new Box(0,y,grid.Width,30));y+=34;}
   grid.Height=y;
   return grid;
  }
 }
}
