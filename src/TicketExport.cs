using System;
using System.IO;
using System.Collections.Generic;
using Ticket=RecipeViewerNext.NativeTicketLayout.Ticket;

namespace RecipeViewerNext {
 public static partial class PngExport {
  const int TicketGap=10, Margin=12, Lip=8;
  const int Cell=NativeTicketLayout.Unit;

  static void DrawPictures(Canvas c,List<string> row,Box bounds,float y,float edge){
   float x=bounds.X+(bounds.W-(row.Count-1)*Cell-edge)/2f;
   for(int i=0;i<row.Count;i++)c.Image(new Box(x+i*Cell,y,edge,edge),row[i],true);
  }
  static void DrawTicket(Canvas c,NativeTicketLayout layout,Ticket ticket,int x,int y){
   // Lower strips tuck under the plate. A shared tool stays centered on its group.
   foreach(var b in ticket.Bands){
    if(b.Head)continue;
    var r=b.Bounds.At(x,y);
    c.Strip(new Box(r.X,r.Y-5,r.W,r.H+5),layout.Lower,false);
    DrawPictures(c,b.Main,r,r.Y+4,Cell-10);
    DrawPictures(c,b.Mods,r,r.Bottom-Cell+6,Cell-14);
   }
   foreach(var b in ticket.Bands){
    if(!b.Head)continue;
    var r=b.Bounds.At(x,y);
    c.Strip(new Box(r.X,r.Y,r.W,r.H+4),layout.Top,true);
    DrawPictures(c,b.Main,r,r.Y-Lip,Cell+Lip);
   }
  }
  internal static void BuildTickets(string file,NativeTicketLayout layout,List<Ticket> tickets,List<int> rows,Func<string,byte[]> get,ExportAppearance appearance=null,string title=""){
   if(tickets.Count==0)throw new IOException("没有可导出的订单");
   bool header=appearance!=null&&appearance.Title;
   int width=0,height=Margin+(header?48:0),index=0;
   var origins=new List<Box>();
   foreach(int count in rows){
    if(count<=0||count>tickets.Count-index)throw new IOException("分行与菜谱数量不一致");
    int x=Margin,h=0;
    for(int i=0;i<count;i++){
     var t=tickets[index++];
     origins.Add(new Box(x,height+Lip,t.Width,t.Height));
     x+=t.Width+TicketGap;
     h=Math.Max(h,t.Height);
    }
    width=Math.Max(width,x-TicketGap+Margin);
    height+=h+Lip+TicketGap;
   }
   if(index!=tickets.Count)throw new IOException("分行缺少菜谱");
   height+=Margin-TicketGap;if(header)width=Math.Max(420,width);
   if(width>30000||height>30000||(long)width*height>48000000)throw new IOException("图片过大，请调整分行或按阶段导出");
   string tmp=Path.Combine(Path.GetTempPath(),"oc2tickets-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(tmp);
   try{
    using(var c=new Canvas(width,height,tmp,get,appearance==null?Design.Shell:appearance.Background,appearance==null?1:appearance.Scale)){
     if(header)c.Text(new Box(Margin,9,width-Margin*2,38),title+" · "+tickets.Count+" 道",22,appearance.HeadingInk,true);
     for(int i=0;i<tickets.Count;i++)DrawTicket(c,layout,tickets[i],(int)origins[i].X,(int)origins[i].Y);
     c.Save(file);
    }
   }finally{
    foreach(var f in Directory.GetFiles(tmp))File.Delete(f);
    Directory.Delete(tmp);
   }
  }
 }
}
