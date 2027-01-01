using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace RecipeViewerNext {
 public static partial class PngExport {
  [StructLayout(LayoutKind.Sequential)] struct IntRect{public int X,Y,W,H;}
  [StructLayout(LayoutKind.Sequential)] struct BitmapData{public uint Width,Height;public int Stride,Format;public IntPtr Scan0,Reserved;}
  [DllImport(DLL)] static extern int GdipBitmapLockBits(IntPtr bitmap,ref IntRect rect,uint flags,int format,out BitmapData data);
  [DllImport(DLL)] static extern int GdipBitmapUnlockBits(IntPtr bitmap,ref BitmapData data);
  // The encoded output remains the exact pixel source for the in-game preview.
  public static byte[] PreviewBytes(byte[] png,int max){
   int w=ExportDocument.Dimension(png,16),h=ExportDocument.Dimension(png,20);
   float k=Math.Min(1f,Math.Min(max/(float)w,max/(float)h));
   if(k>=1f)return png;
   string tmp=Path.Combine(Path.GetTempPath(),"oc2-preview-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
   try{
    int pw=Math.Max(1,(int)(w*k)),ph=Math.Max(1,(int)(h*k));
    string path=Path.Combine(tmp,"preview.png");
    using(var c=new Canvas(pw,ph,tmp,n=>png,null)){c.Image(new Box(0,0,pw,ph),"source.png",false);c.Save(path);}
    return File.ReadAllBytes(path);
   }finally{foreach(var f in Directory.GetFiles(tmp))File.Delete(f);Directory.Delete(tmp);}
  }
  public static byte[] ClipboardDib(byte[] png){
   int w=ExportDocument.Dimension(png,16),h=ExportDocument.Dimension(png,20);
   if(w<=0||h<=0||(long)w*h>48000000)throw new IOException("图片过大，无法复制");
   string file=Path.Combine(Path.GetTempPath(),"oc2-copy-"+Guid.NewGuid().ToString("N")+".png");
   IntPtr token=IntPtr.Zero,bmp=IntPtr.Zero;var start=new Startup{Version=1};
   try{
    File.WriteAllBytes(file,png);Ok(GdiplusStartup(out token,ref start,IntPtr.Zero));Ok(GdipLoadImageFromFile(file,out bmp));
    var rect=new IntRect{W=w,H=h};BitmapData b;Ok(GdipBitmapLockBits(bmp,ref rect,1,0x26200A,out b));
    try{
     var result=new byte[checked(124+w*h*4)];
     Put(result,0,124);Put(result,4,w);Put(result,8,-h);
     result[12]=1;result[14]=32;Put(result,16,3);Put(result,20,w*h*4);
     Put(result,40,0x00ff0000);Put(result,44,0x0000ff00);Put(result,48,0x000000ff);Put(result,52,unchecked((int)0xff000000));
     Put(result,56,0x73524742);Put(result,108,4);
     if(Math.Abs(b.Stride)<w*4)throw new IOException("无效图像行");
     for(int y=0;y<h;y++)Marshal.Copy(new IntPtr(b.Scan0.ToInt64()+(long)y*b.Stride),result,124+y*w*4,w*4);
     return result;
    }finally{Ok(GdipBitmapUnlockBits(bmp,ref b));}
   }finally{if(bmp!=IntPtr.Zero)GdipDisposeImage(bmp);if(token!=IntPtr.Zero)GdiplusShutdown(token);if(File.Exists(file))File.Delete(file);}
  }
  static void Put(byte[] b,int offset,int value){byte[] bytes=BitConverter.GetBytes(value);Buffer.BlockCopy(bytes,0,b,offset,4);}
 }
}
