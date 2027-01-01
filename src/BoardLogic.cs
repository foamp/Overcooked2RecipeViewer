using System;
using System.Collections.Generic;

namespace RecipeViewerNext {
 // The original grid is the hit map for the entire gesture. Animated neighbours
 // never become moving targets. Row and slot refer to gaps BEFORE removal.
 public struct DropSite {
  public int Row, Slot;
  public DropSite(int row,int slot) { Row=row; Slot=slot; }
  public bool InsertRow { get { return Slot<0; } }
 }
 public static class BoardLogic {
  public static List<int> Wrap(int count,int capacity) {
   if(capacity<1)throw new ArgumentOutOfRangeException("capacity");
   var result=new List<int>();
   while(count>0){int n=Math.Min(count,capacity);result.Add(n);count-=n;}
   return result;
  }
  public static List<List<string>> Split(IList<Recipe> pool,IList<int> sizes) {
   int pos=0;
   var result=new List<List<string>>();
   foreach(int size in sizes){
    if(size<1||size>pool.Count-pos)throw new ArgumentException("Invalid row size");
    var row=new List<string>();
    for(int i=0;i<size;i++)row.Add(pool[pos++].Key);
    result.Add(row);
   }
   if(pos!=pool.Count)throw new ArgumentException("Incomplete layout");
   return result;
  }
  public static float SlotX(GridPlan grid,int start,int count,int slot){
   if(slot<count)return grid.Items[start+slot].Bounds.X;
   return grid.Items[start+count-1].Bounds.Right+Design.Gap;
  }
  // Remove the held card's space from its source, then open the same space
  // at the destination. A natural-width row may mix one- and five-item cards.
  public static float PreviewX(GridPlan grid,int index,int col,int row,int source,int sourceCol,float heldWidth,DropSite target){
   float x=grid.Items[index].Bounds.X;
   float delta=(grid.NaturalWidths?heldWidth:grid.RowWidths[row])+Design.Gap;
   if(row==source&&col>sourceCol)x-=delta;
   if(!target.InsertRow&&row==target.Row&&col>=target.Slot)x+=delta;
   return x;
  }
  public static DropSite Target(GridPlan grid,IList<int> sizes,float x,float y,bool whole) {
   for(int i=0;i<sizes.Count;i++){
    float top=grid.RowBands[i].Y, next=grid.RowBands[i+1].Y;
    if(whole){
     if(y<(top+next)/2)return new DropSite(i,-1);
    }else{
     if(y<grid.RowBands[i].Bottom+2)return new DropSite(i,-1);
     if(y<next-Design.Gap/2){
      int start=0;for(int j=0;j<i;j++)start+=sizes[j];
      int slot=0;
      while(slot<sizes[i]){var b=grid.Items[start+slot].Bounds;if(x<b.X+b.W*.5f)break;slot++;}
      return new DropSite(i,Math.Max(0,Math.Min(sizes[i],slot)));
     }
    }
   }
   return new DropSite(sizes.Count,-1);
  }
  public static bool Move(List<List<string>> rows,int source,int col,DropSite target) {
   int dest=target.Row, slot=target.Slot;
   if(source<0||source>=rows.Count||dest<0||dest>rows.Count)return false;
   var origin=rows[source];
   if(col<0){
    if(!target.InsertRow||dest==source||dest==source+1)return false;
    rows.RemoveAt(source);
    rows.Insert(dest>source?dest-1:dest,origin);
    return true;
   }
   if(col>=origin.Count)return false;
   if(target.InsertRow){
    if(origin.Count==1&&(dest==source||dest==source+1))return false;
    rows.Insert(dest,new List<string>{origin[col]});
   }else{
    if(dest==rows.Count||slot>rows[dest].Count)return false;
    if(source==dest){
     if(slot==col||slot==col+1)return false;
     var key=origin[col];origin.RemoveAt(col);
     origin.Insert(slot>col?slot-1:slot,key);return true;
    }
    rows[dest].Insert(slot,origin[col]);
   }
   origin.RemoveAt(col);
   if(origin.Count==0)rows.Remove(origin);
   return true;
  }
  // Resize only this row. Keep order when splitting its tail or borrowing
  // from following rows. Unaffected boundaries survive the edit.
  public static bool Resize(List<List<string>> rows,int row,int count){
   if(row<0||row>=rows.Count||count<1)return false;
   var current=rows[row];
   if(count==current.Count)return false;
   int limit=0;
   for(int i=row;i<rows.Count;i++)limit+=rows[i].Count;
   if(count>limit)return false;
   if(count<current.Count){
    rows.Insert(row+1,current.GetRange(count,current.Count-count));
    current.RemoveRange(count,current.Count-count);
   }
   while(count>current.Count){
    var next=rows[row+1];
    int n=Math.Min(next.Count,count-current.Count);
    current.AddRange(next.GetRange(0,n));next.RemoveRange(0,n);
    if(next.Count==0)rows.RemoveAt(row+1);
   }
   return true;
  }
  public static float Edge(float p,float extent) {
   const float zone=44;
   if(p<0||p>extent)return 0;
   float f=Math.Max(0,1-Math.Min(p,extent-p)/zone);
   return (p<extent/2?-1:1)*f*f*950;
  }
  // Exact critically damped spring for a constant target, in real seconds.
  public static float Spring(float x,ref float v,float target,float dt) {
   const float speed=29;
   float delta=x-target, step=(v+speed*delta)*dt, decay=(float)Math.Exp(-speed*dt);
   v=(v-speed*step)*decay;
   if(Math.Abs(delta)<.04f&&Math.Abs(v)<.5f){v=0;return target;}
   return target+(delta+step)*decay;
  }
 }
 public sealed class PointerGate {
  bool waiting;
  int last=-1;
  public bool Block(bool open,bool held,int frame) {
   if(open){waiting=true;last=frame;return true;}
   if(waiting){last=frame;waiting=held;}
   return frame==last;
  }
  public void Reset(){waiting=false;last=-1;}
 }
 public static class HistoryLayout {
  public const float Pitch=86, Height=78, GridStart=130;
  public static Box Title(float width){return new Box(12,4,width-82,26);}
  public static Box Count(float width){return new Box(width-68,4,58,26);}
  public static Box Time(float width){return new Box(12,31,width-24,20);}
  public static Box Status(float width){return new Box(12,52,width-24,21);}
 }
}
