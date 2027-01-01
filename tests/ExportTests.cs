using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using RecipeViewerNext;
using Ticket=RecipeViewerNext.NativeTicketLayout.Ticket;
static class ExportTests {
 internal static void Run(NativeTicketLayout layout,List<Recipe> recipes,List<Ticket> tickets,string json,string dir,Func<string,byte[]> get,Action<bool,string> check){
  var style=new ExportAppearance();
  var current=RecipeCategories.GroupSizes(recipes);
  check(style.Rows(recipes.Count,current).SequenceEqual(current),"export snapshot preserves current exact grouping");
  style.Columns=7;var packed=style.Rows(recipes.Count,current);
  check(packed.SequenceEqual(new[]{7,7,7,7,6})&&current.Sum()==34,"export-only reflow leaves original grouping intact");
  bool invalid=false;try{new ExportAppearance().Rows(recipes.Count,new List<int>{3});}catch(IOException){invalid=true;}
  check(invalid,"invalid export row snapshot rejected");
  var path=Path.Combine(dir,"export-cream-native.png");
  PngExport.BuildTickets(path,layout,tickets,packed,get,style,"测试 1");
  var png=File.ReadAllBytes(path);
  int w=ExportDocument.Dimension(png,16),h=ExportDocument.Dimension(png,20);
  var dib=PngExport.ClipboardDib(png);
  check(BitConverter.ToInt32(dib,0)==124&&BitConverter.ToInt32(dib,4)==w&&BitConverter.ToInt32(dib,8)==-h&&dib.Length==124+w*h*4,"clipboard DIBV5 contains exact 32-bit image dimensions");
  check(dib[124]==0xdd&&dib[125]==0xec&&dib[126]==0xf4&&dib[127]==255,"cream background exact BGR and opaque alpha");
  var html=ExportDocument.Html("测试 <1>",recipes,packed,json,png,style);
  string htmlText=Encoding.UTF8.GetString(html);
  var base64=htmlText.Split("data:image/png;base64,")[1].Split('\'')[0];
  check(Convert.FromBase64String(base64).SequenceEqual(png)&&htmlText.Contains("测试 &lt;1&gt;"),"HTML embeds the exact preview PNG with escaped title");
  check(htmlText.Split("<li>").Length==35&&htmlText.Contains("第 5 行")&&htmlText.Contains("食材：")&&htmlText.Contains("加工："),"HTML preserves all recipe details and selected order");
  ExportDocument.Save(Path.Combine(dir,"export-native-preview.html"),html);
  style.Palette=4;
  path=Path.Combine(dir,"export-transparent-native.png");
  PngExport.BuildTickets(path,layout,tickets,packed,get,style);
  var transparent=File.ReadAllBytes(path);var alphaDib=PngExport.ClipboardDib(transparent);
  check(alphaDib[127]==0&&alphaDib.Where((v,i)=>i>=124&&(i-124)%4==3).Any(a=>a>0),"transparent background and visible card pixels survive PNG and clipboard conversion");
  check(ExportDocument.Dimension(transparent,16)==w&&ExportDocument.Dimension(transparent,20)==h,"background switch preserves layout dimensions");
  style.Palette=2;style.Resolution=2;
  path=Path.Combine(dir,"export-blue-hd.png");PngExport.BuildTickets(path,layout,tickets,packed,get,style);
  var hd=File.ReadAllBytes(path);
  check(ExportDocument.Dimension(hd,16)==w*2&&ExportDocument.Dimension(hd,20)==h*2,"2x output preserves geometry at double resolution");
  var thumbnail=PngExport.PreviewBytes(hd,900);
  check(Math.Max(ExportDocument.Dimension(thumbnail,16),ExportDocument.Dimension(thumbnail,20))<=900&&thumbnail.Length<hd.Length,"large preview is downsampled from encoded image");
  check(object.ReferenceEquals(PngExport.PreviewBytes(png,4096),png),"ordinary preview displays same encoded bytes as PNG export");
  style.Palette=1;style.Resolution=1;style.Original=false;style.Title=true;style.Columns=4;
  var rows=style.Rows(recipes.Count,current);path=Path.Combine(dir,"export-detail.png");
  PngExport.Build(path,"测试 1 · 详细图卡",recipes,json,get,rows,Density.Compact,false,style);
  var detail=File.ReadAllBytes(path);
  check(detail.Length>20000&&PngExport.ClipboardDib(detail)[127]==255,"detail export is a real opaque PNG");
  ExportDocument.Save(Path.Combine(dir,"export-detail-preview.html"),ExportDocument.Html("测试 1 · 详细图卡",recipes,rows,json,detail,style));
  var save=Path.Combine(dir,"export-save-test.txt");if(File.Exists(save))File.Delete(save);
  ExportDocument.Save(null,png);check(!File.Exists(save),"cancelled dialog is a no-op");
  ExportDocument.Save(save,new byte[]{1,2,3});check(File.ReadAllBytes(save).SequenceEqual(new byte[]{1,2,3}),"save selected custom path");
  bool refused=false;try{ExportDocument.Save(save,new byte[]{9},false);}catch(IOException){refused=true;}
  check(refused&&File.ReadAllBytes(save).SequenceEqual(new byte[]{1,2,3}),"manual path requires explicit overwrite confirmation");
  ExportDocument.Save(save,new byte[]{4,5});check(File.ReadAllBytes(save).SequenceEqual(new byte[]{4,5})&&!Directory.GetFiles(dir,".oc2-export-*.tmp").Any(),"confirmed overwrite atomically replaces file");
  File.Delete(save);
  var dialog=typeof(ExportWindows).GetNestedType("OpenFileName",System.Reflection.BindingFlags.NonPublic);
  check(Marshal.SizeOf(dialog)==(IntPtr.Size==8?152:88),"native Windows save dialog structure matches pointer size");
  // Actual startup regression: the old Unity Mono log was a synchronous
  // failure while setting managed STA, before the rendering thread launched.
  Exception failure=null;bool worked=false;
  ExportWorker.Start(()=>worked=true,e=>failure=e,_=>throw new InvalidOperationException("Failed to set the specified COM apartment state."));
  check(!worked&&failure is InvalidOperationException,"worker launcher failure is delivered to export error state, not thrown into OnGUI");
  using(var settled=new ManualResetEvent(false)){
   failure=null;string actual=Path.Combine(dir,"export-plain-worker.png");
   ExportWorker.Start(()=>{PngExport.BuildTickets(actual,layout,tickets,packed,get,new ExportAppearance());settled.Set();},e=>{failure=e;settled.Set();});
   check(settled.WaitOne(30000)&&failure==null&&File.Exists(actual)&&ExportDocument.Dimension(File.ReadAllBytes(actual),16)==w,"retry renders actual GDI+ PNG on a plain background thread without managed apartment calls");
  }
  using(var settled=new ManualResetEvent(false)){
   failure=null;int answer=0;
   ExportWorker.Start(()=>{answer=ExportWindows.WithDialogApartment(sta=>42);settled.Set();},e=>{failure=e;settled.Set();});
   check(settled.WaitOne(30000)&&failure==null&&answer==42,"native dialog setup accepts existing COM apartment without managed STA");
  }
  using(var settled=new ManualResetEvent(false)){
   failure=null;
   ExportWorker.Start(()=>throw new IOException("render failed"),e=>{failure=e;settled.Set();});
   check(settled.WaitOne(30000)&&failure is IOException,"render worker exceptions return through error callback");
  }
  // Do not alter the user's actual clipboard or open a modal dialog automatically.
 }
}
