using System;
using System.IO;
using System.IO.Compression;

namespace RecipeViewerNext.Extraction
{
    public sealed class PixelImage
    {
        public int Width, Height;
        public byte[] Rgba;
        public PixelImage() { }
        public PixelImage(int width, int height, byte[] rgba) { Width=width; Height=height; Rgba=rgba; }
    }

    public static class TexturePixels
    {
        private static int Size(int w,int h)
        {
            if(w<1 || h<1 || w>4096 || h>4096) throw new IOException("Invalid texture dimensions.");
            return checked(w*h*4);
        }
        private static void Validate(PixelImage image)
        {
            if(image==null || image.Rgba==null || image.Rgba.Length!=Size(image.Width,image.Height)) throw new IOException("Invalid RGBA buffer.");
        }
        private static int U16(byte[] b,int i) { return b[i] | b[i+1]<<8; }
        public static PixelImage Decode(int width,int height,int format,byte[] data)
        {
            int size=Size(width,height);
            if(data==null) throw new ArgumentNullException("data");
            byte[] result=new byte[size];
            if(format==10 || format==12 || format==25)
            {
                int blockSize=format==10?8:16, bw=(width+3)/4,bh=(height+3)/4;
                if(data.Length<checked(bw*bh*blockSize)) throw new IOException("Truncated compressed image.");
                byte[] colors=new byte[64];
                int[] pal=new int[12], alpha=new int[8], endpoints=new int[24], indices=new int[16];
                for(int by=0;by<bh;by++) for(int bx=0;bx<bw;bx++)
                {
                    int offset=(by*bw+bx)*blockSize;
                    if(format==25) Bc7(data,offset,colors,endpoints,indices);
                    else
                    {
                        ulong ai=0;
                        if(format==12)
                        {
                            alpha[0]=data[offset]; alpha[1]=data[offset+1];
                            for(int i=0;i<6;i++) ai|=(ulong)data[offset+2+i]<<(i*8);
                            if(alpha[0]>alpha[1])
                                for(int i=1;i<=6;i++) alpha[i+1]=(alpha[0]*(7-i)+alpha[1]*i)/7;
                            else
                            {
                                for(int i=1;i<=4;i++) alpha[i+1]=(alpha[0]*(5-i)+alpha[1]*i)/5;
                                alpha[6]=0;alpha[7]=255;
                            }
                            offset+=8;
                        }
                        int c0=U16(data,offset),c1=U16(data,offset+2);
                        uint ci=(uint)data[offset+4] | (uint)data[offset+5]<<8 | (uint)data[offset+6]<<16 | (uint)data[offset+7]<<24;
                        pal[0]=(c0>>11)*255/31;pal[1]=((c0>>5)&63)*255/63;pal[2]=(c0&31)*255/31;
                        pal[3]=(c1>>11)*255/31;pal[4]=((c1>>5)&63)*255/63;pal[5]=(c1&31)*255/31;
                        bool four=format==12 || c0>c1;
                        for(int k=0;k<3;k++) { pal[6+k]=four?(pal[k]*2+pal[3+k])/3:(pal[k]+pal[3+k])/2;pal[9+k]=four?(pal[k]+pal[3+k]*2)/3:0; }
                        for(int j=0;j<16;j++)
                        {
                            int ix=(int)((ci>>(2*j))&3);
                            colors[j*4]=(byte)pal[ix*3];colors[j*4+1]=(byte)pal[ix*3+1];colors[j*4+2]=(byte)pal[ix*3+2];
                            colors[j*4+3]=(byte)(format==12?alpha[(int)((ai>>(3*j))&7)]:(four || ix!=3?255:0));
                        }
                    }
                    for(int j=0;j<16;j++)
                    {
                        int x=bx*4+j%4,y=by*4+j/4;
                        if(x>=width || y>=height) continue;
                        Buffer.BlockCopy(colors,j*4,result,((height-1-y)*width+x)*4,4);
                    }
                }
            }
            else
            {
                int stride;
                switch(format){case 1:stride=1;break;case 3:stride=3;break;case 4:case 5:case 14:stride=4;break;default:throw new IOException("Unsupported texture format "+format);}
                if(data.Length<checked(width*height*stride)) throw new IOException("Truncated uncompressed image.");
                for(int y=0;y<height;y++) for(int x=0;x<width;x++)
                {
                    int from=(y*width+x)*stride,to=((height-1-y)*width+x)*4;
                    if(format==1) { result[to]=result[to+1]=result[to+2]=255;result[to+3]=data[from]; }
                    else if(format==3) { Buffer.BlockCopy(data,from,result,to,3);result[to+3]=255; }
                    else if(format==4) Buffer.BlockCopy(data,from,result,to,4);
                    else if(format==5) { result[to]=data[from+1];result[to+1]=data[from+2];result[to+2]=data[from+3];result[to+3]=data[from]; }
                    else { result[to]=data[from+2];result[to+1]=data[from+1];result[to+2]=data[from];result[to+3]=data[from+3]; }
                }
            }
            return new PixelImage(width,height,result);
        }
        // Coordinates are top-left RGBA coordinates, matching the PixelImage storage.
        public static PixelImage Crop(PixelImage input,int x,int y,int width,int height)
        {
            Validate(input);
            if(x<0 || y<0 || width<1 || height<1 || x>input.Width-width || y>input.Height-height) throw new IOException("Invalid crop bounds.");
            byte[] p=new byte[Size(width,height)];
            for(int row=0;row<height;row++) Buffer.BlockCopy(input.Rgba,((row+y)*input.Width+x)*4,p,row*width*4,width*4);
            return new PixelImage(width,height,p);
        }
        public static PixelImage Normalize(PixelImage input,bool background,int targetWidth=0,int targetHeight=0)
        {
            Validate(input);
            int w=input.Width,h=input.Height,x0=w,y0=h,x1=0,y1=0;
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) if(input.Rgba[(y*w+x)*4+3]!=0)
            { x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x+1);y1=Math.Max(y1,y+1); }
            if(x0>=x1 || y0>=y1) throw new IOException("Fully transparent recipe sprite.");
            if(background) return input;
            int cx=Math.Max(0,x0-2),cy=Math.Max(0,y0-2),ex=Math.Min(w,x1+2),ey=Math.Min(h,y1+2);
            PixelImage crop=(cx==0 && cy==0 && ex==w && ey==h)?input:Crop(input,cx,cy,ex-cx,ey-cy);
            if(targetWidth==0 && targetHeight==0) return crop;
            Size(targetWidth,targetHeight);
            if(targetWidth==w && targetHeight==h) return input;
            if(crop.Width==targetWidth && crop.Height==targetHeight) return crop;
            PixelImage inner=Crop(input,x0,y0,x1-x0,y1-y0);
            int maxW=Math.Max(1,targetWidth-4),maxH=Math.Max(1,targetHeight-4);
            if(inner.Width>maxW || inner.Height>maxH)
            {
                // Fit to the target rectangle without changing aspect ratio; Pillow
                // chooses the nearest integer size by minimum aspect-ratio error.
                double aspect=(double)inner.Width/inner.Height;
                int nw=inner.Width,nh=inner.Height;
                if((double)maxW/maxH>=aspect)
                {
                    nh=maxH; double s=nh*aspect;
                    nw=NearestAspectWidth(s,nh,aspect);
                }
                else
                {
                    nw=maxW; double s=nw/aspect;
                    nh=NearestAspectHeight(s,nw,aspect);
                }
                inner=ResizeLanczos(inner,Math.Max(1,nw),Math.Max(1,nh));
            }
            byte[] dest=new byte[Size(targetWidth,targetHeight)];
            int dx=(targetWidth-inner.Width)/2,dy=(targetHeight-inner.Height)/2;
            for(int row=0;row<inner.Height;row++) Buffer.BlockCopy(inner.Rgba,row*inner.Width*4,dest,((dy+row)*targetWidth+dx)*4,inner.Width*4);
            return new PixelImage(targetWidth,targetHeight,dest);
        }
        private static int NearestAspectWidth(double s,int h,double aspect)
        { int f=Math.Max(1,(int)Math.Floor(s)),c=Math.Max(1,(int)Math.Ceiling(s)); return Math.Abs((double)f/h-aspect)<=Math.Abs((double)c/h-aspect)?f:c; }
        private static int NearestAspectHeight(double s,int w,double aspect)
        { int f=Math.Max(1,(int)Math.Floor(s)),c=Math.Max(1,(int)Math.Ceiling(s)); return Math.Abs((double)w/f-aspect)<=Math.Abs((double)w/c-aspect)?f:c; }
        private static double Lanczos(double x)
        {
            if(x==0) return 1;
            if(x<=-3 || x>=3) return 0;
            double a=Math.PI*x,b=a/3;
            return Math.Sin(a)/a*Math.Sin(b)/b;
        }
        private const int Precision=22;
        private static int Clamp(int v) { return v<0?0:(v>255?255:v); }
        private sealed class Kernel
        {
            public int Start;
            public int[] Weights;
        }
        private static Kernel[] Kernels(int from,int to)
        {
            var all=new Kernel[to];
            double scale=(double)from/to,fs=Math.Max(1,scale),support=3*fs;
            for(int k=0;k<to;k++)
            {
                double center=(k+0.5)*scale;
                int a=Math.Max(0,(int)(center-support+0.5)),b=Math.Min(from,(int)(center+support+0.5));
                if(b<=a) throw new IOException("Empty resize filter.");
                double[] values=new double[b-a];double sum=0;
                for(int i=0;i<values.Length;i++){values[i]=Lanczos((i+a-center+0.5)/fs);sum+=values[i];}
                int[] weights=new int[values.Length];
                for(int i=0;i<values.Length;i++){double n=sum!=0?values[i]/sum*(1<<Precision):0;weights[i]=(int)(n<0?n-0.5:n+0.5);}
                all[k]=new Kernel{Start=a,Weights=weights};
            }
            return all;
        }
        private static PixelImage ResizeLanczos(PixelImage input,int width,int height)
        {
            if(width==input.Width && height==input.Height) return input;
            // Pre-multiplied alpha prevents hidden transparent colors contaminating visible edges.
            int iw=input.Width,ih=input.Height;
            byte[] src=(byte[])input.Rgba.Clone();
            for(int i=0;i<src.Length;i+=4) for(int c=0;c<3;c++) src[i+c]=(byte)((src[i+c]*src[i+3]+127)/255);
            byte[] mid=src;
            if(iw!=width)
            {
                var kernel=Kernels(iw,width);mid=new byte[Size(width,ih)];
                for(int y=0;y<ih;y++) for(int x=0;x<width;x++) for(int c=0;c<4;c++)
                {
                    Kernel k=kernel[x];int sum=1<<(Precision-1);
                    for(int j=0;j<k.Weights.Length;j++) sum+=src[(y*iw+k.Start+j)*4+c]*k.Weights[j];
                    mid[(y*width+x)*4+c]=(byte)Clamp(sum>>Precision);
                }
            }
            byte[] dst=mid;
            if(ih!=height)
            {
                var kernel=Kernels(ih,height);dst=new byte[Size(width,height)];
                for(int y=0;y<height;y++) for(int x=0;x<width;x++) for(int c=0;c<4;c++)
                {
                    Kernel k=kernel[y];int sum=1<<(Precision-1);
                    for(int j=0;j<k.Weights.Length;j++) sum+=mid[((k.Start+j)*width+x)*4+c]*k.Weights[j];
                    dst[(y*width+x)*4+c]=(byte)Clamp(sum>>Precision);
                }
            }
            for(int i=0;i<dst.Length;i+=4) if(dst[i+3]!=0 && dst[i+3]!=255)
                for(int c=0;c<3;c++) dst[i+c]=(byte)Clamp(dst[i+c]*255/dst[i+3]);
            return new PixelImage(width,height,dst);
        }

        private static uint[] MakeCrc()
        {
            var a=new uint[256];for(uint i=0;i<256;i++){uint c=i;for(int j=0;j<8;j++) c=(c&1)!=0?0xedb88320U^(c>>1):c>>1;a[i]=c;}return a;
        }
        private static readonly uint[] CrcTable=MakeCrc();
        private static void Be32(Stream s,uint n) { s.WriteByte((byte)(n>>24));s.WriteByte((byte)(n>>16));s.WriteByte((byte)(n>>8));s.WriteByte((byte)n); }
        private static void Chunk(Stream s,string tag,byte[] data)
        {
            Be32(s,(uint)data.Length);uint crc=0xffffffff;
            for(int i=0;i<4;i++){byte v=(byte)tag[i];s.WriteByte(v);crc=CrcTable[(crc^v)&255]^(crc>>8);}
            s.Write(data,0,data.Length);for(int i=0;i<data.Length;i++) crc=CrcTable[(crc^data[i])&255]^(crc>>8);
            Be32(s,crc^0xffffffff);
        }
        public static byte[] Png(PixelImage image)
        {
            Validate(image);byte[] rows=new byte[checked((image.Width*4+1)*image.Height)];
            for(int y=0;y<image.Height;y++) Buffer.BlockCopy(image.Rgba,y*image.Width*4,rows,y*(image.Width*4+1)+1,image.Width*4);
            using(var z=new MemoryStream())
            using(var output=new MemoryStream())
            using(var ihdr=new MemoryStream())
            {
                z.WriteByte(0x78);z.WriteByte(0x9c);
                using(var d=new DeflateStream(z,CompressionMode.Compress,true)) d.Write(rows,0,rows.Length);
                uint a=1,b=0;for(int i=0;i<rows.Length;i++){a=(a+rows[i])%65521;b=(b+a)%65521;}
                Be32(z,(b<<16)|a);
                byte[] signature={137,80,78,71,13,10,26,10};output.Write(signature,0,signature.Length);
                Be32(ihdr,(uint)image.Width);Be32(ihdr,(uint)image.Height);
                byte[] options={8,6,0,0,0};ihdr.Write(options,0,options.Length);
                Chunk(output,"IHDR",ihdr.ToArray());Chunk(output,"IDAT",z.ToArray());Chunk(output,"IEND",new byte[0]);
                return output.ToArray();
            }
        }

        // BC7 implementation adapted from bcdec v0.985 by Sergii Kudlai (MIT).
        // The partition table and decoding logic are covered by the MIT notice
        // retained in this source file. See https://github.com/iOrange/bcdec.
        private static readonly int[] ColorBits={4,6,5,7,5,7,7,5};
        private static readonly int[] AlphaBits={0,0,0,0,6,8,7,5};
        private static readonly int[] W2={0,21,43,64};
        private static readonly int[] W3={0,9,18,27,37,46,55,64};
        private static readonly int[] W4={0,4,9,13,17,21,26,30,34,38,43,47,51,55,60,64};
        private static int[] Weights(int bits) { return bits==2?W2:bits==3?W3:W4; }
        private static int ReadBits(byte[] b,int offset,ref int pos,int count)
        {
            if(count<0 || pos+count>128) throw new IOException("Invalid BC7 bitstream.");
            int value=0;for(int i=0;i<count;i++,pos++) value|=((b[offset+(pos>>3)]>>(pos&7))&1)<<i;
            return value;
        }
        private static int Partition(int subsets,int part,int texel)
        { return subsets==1?(texel==0?128:0):Bc7Partitions[((subsets-2)*64+part)*16+texel]; }
        private static int Interp(int a,int b,int weight) { return (a*(64-weight)+b*weight+32)>>6; }
        private static void Bc7(byte[] data,int offset,byte[] output,int[] endpoints,int[] indices)
        {
            int pos=0,mode=0;
            while(mode<8 && ReadBits(data,offset,ref pos,1)==0) mode++;
            if(mode>=8) { Array.Clear(output,0,64);return; }
            int part=0,subsets=1,rotation=0,indexSelection=0;
            if(mode==0 || mode==1 || mode==2 || mode==3 || mode==7)
            { subsets=(mode==0 || mode==2)?3:2;part=ReadBits(data,offset,ref pos,mode==0?4:6); }
            if(mode==4 || mode==5)
            { rotation=ReadBits(data,offset,ref pos,2);if(mode==4) indexSelection=ReadBits(data,offset,ref pos,1); }
            int n=subsets*2,cb=ColorBits[mode],ab=AlphaBits[mode];
            for(int c=0;c<3;c++) for(int e=0;e<n;e++) endpoints[e*4+c]=ReadBits(data,offset,ref pos,cb);
            for(int e=0;e<n;e++) endpoints[e*4+3]=ab==0?255:ReadBits(data,offset,ref pos,ab);
            bool pbits=((203>>mode)&1)!=0;
            if(pbits)
            {
                if(mode==1)
                {
                    for(int s=0;s<subsets;s++)
                    {
                        int p=ReadBits(data,offset,ref pos,1);
                        for(int e=s*2;e<s*2+2;e++) for(int c=0;c<3;c++) endpoints[e*4+c]=(endpoints[e*4+c]<<1)|p;
                    }
                }
                else for(int e=0;e<n;e++)
                {
                    int p=ReadBits(data,offset,ref pos,1);
                    for(int c=0;c<(ab==0?3:4);c++) endpoints[e*4+c]=(endpoints[e*4+c]<<1)|p;
                }
            }
            for(int e=0;e<n;e++) for(int c=0;c<4;c++)
            {
                if(c==3 && ab==0) continue;
                int bits=(c==3?ab:cb)+(pbits?1:0);
                int value=endpoints[e*4+c]<<(8-bits);endpoints[e*4+c]=value|(value>>bits);
            }
            int bits1=(mode==0 || mode==1)?3:mode==6?4:2,bits2=mode==4?3:mode==5?2:0;
            int[] weights1=Weights(bits1),weights2=bits2==0?weights1:Weights(bits2);
            for(int t=0;t<16;t++) indices[t]=ReadBits(data,offset,ref pos,bits1-((Partition(subsets,part,t)&128)!=0?1:0));
            for(int t=0;t<16;t++)
            {
                int subset=Partition(subsets,part,t)&3, w1=weights1[indices[t]],w2=w1;
                if(bits2!=0) w2=weights2[ReadBits(data,offset,ref pos,bits2-(t==0?1:0))];
                for(int c=0;c<4;c++)
                {
                    bool secondary=bits2!=0 && ((c==3)==(indexSelection==0));
                    output[t*4+c]=(byte)Interp(endpoints[subset*8+c],endpoints[subset*8+4+c],secondary?w2:w1);
                }
                if(rotation!=0)
                {
                    int a=t*4+3,b=t*4+rotation-1;byte tmp=output[a];output[a]=output[b];output[b]=tmp;
                }
            }
        }
        // Sequential subset, partition, row, column. High bit denotes fixup anchor.
        private static readonly byte[] Bc7Partitions = {
        128,0,1,1,0,0,1,1,0,0,1,1,0,0,1,129,
        128,0,0,1,0,0,0,1,0,0,0,1,0,0,0,129,
        128,1,1,1,0,1,1,1,0,1,1,1,0,1,1,129,
        128,0,0,1,0,0,1,1,0,0,1,1,0,1,1,129,
        128,0,0,0,0,0,0,1,0,0,0,1,0,0,1,129,
        128,0,1,1,0,1,1,1,0,1,1,1,1,1,1,129,
        128,0,0,1,0,0,1,1,0,1,1,1,1,1,1,129,
        128,0,0,0,0,0,0,1,0,0,1,1,0,1,1,129,
        128,0,0,0,0,0,0,0,0,0,0,1,0,0,1,129,
        128,0,1,1,0,1,1,1,1,1,1,1,1,1,1,129,
        128,0,0,0,0,0,0,1,0,1,1,1,1,1,1,129,
        128,0,0,0,0,0,0,0,0,0,0,1,0,1,1,129,
        128,0,0,1,0,1,1,1,1,1,1,1,1,1,1,129,
        128,0,0,0,0,0,0,0,1,1,1,1,1,1,1,129,
        128,0,0,0,1,1,1,1,1,1,1,1,1,1,1,129,
        128,0,0,0,0,0,0,0,0,0,0,0,1,1,1,129,
        128,0,0,0,1,0,0,0,1,1,1,0,1,1,1,129,
        128,1,129,1,0,0,0,1,0,0,0,0,0,0,0,0,
        128,0,0,0,0,0,0,0,129,0,0,0,1,1,1,0,
        128,1,129,1,0,0,1,1,0,0,0,1,0,0,0,0,
        128,0,129,1,0,0,0,1,0,0,0,0,0,0,0,0,
        128,0,0,0,1,0,0,0,129,1,0,0,1,1,1,0,
        128,0,0,0,0,0,0,0,129,0,0,0,1,1,0,0,
        128,1,1,1,0,0,1,1,0,0,1,1,0,0,0,129,
        128,0,129,1,0,0,0,1,0,0,0,1,0,0,0,0,
        128,0,0,0,1,0,0,0,129,0,0,0,1,1,0,0,
        128,1,129,0,0,1,1,0,0,1,1,0,0,1,1,0,
        128,0,129,1,0,1,1,0,0,1,1,0,1,1,0,0,
        128,0,0,1,0,1,1,1,129,1,1,0,1,0,0,0,
        128,0,0,0,1,1,1,1,129,1,1,1,0,0,0,0,
        128,1,129,1,0,0,0,1,1,0,0,0,1,1,1,0,
        128,0,129,1,1,0,0,1,1,0,0,1,1,1,0,0,
        128,1,0,1,0,1,0,1,0,1,0,1,0,1,0,129,
        128,0,0,0,1,1,1,1,0,0,0,0,1,1,1,129,
        128,1,0,1,1,0,129,0,0,1,0,1,1,0,1,0,
        128,0,1,1,0,0,1,1,129,1,0,0,1,1,0,0,
        128,0,129,1,1,1,0,0,0,0,1,1,1,1,0,0,
        128,1,0,1,0,1,0,1,129,0,1,0,1,0,1,0,
        128,1,1,0,1,0,0,1,0,1,1,0,1,0,0,129,
        128,1,0,1,1,0,1,0,1,0,1,0,0,1,0,129,
        128,1,129,1,0,0,1,1,1,1,0,0,1,1,1,0,
        128,0,0,1,0,0,1,1,129,1,0,0,1,0,0,0,
        128,0,129,1,0,0,1,0,0,1,0,0,1,1,0,0,
        128,0,129,1,1,0,1,1,1,1,0,1,1,1,0,0,
        128,1,129,0,1,0,0,1,1,0,0,1,0,1,1,0,
        128,0,1,1,1,1,0,0,1,1,0,0,0,0,1,129,
        128,1,1,0,0,1,1,0,1,0,0,1,1,0,0,129,
        128,0,0,0,0,1,129,0,0,1,1,0,0,0,0,0,
        128,1,0,0,1,1,129,0,0,1,0,0,0,0,0,0,
        128,0,129,0,0,1,1,1,0,0,1,0,0,0,0,0,
        128,0,0,0,0,0,129,0,0,1,1,1,0,0,1,0,
        128,0,0,0,0,1,0,0,129,1,1,0,0,1,0,0,
        128,1,1,0,1,1,0,0,1,0,0,1,0,0,1,129,
        128,0,1,1,0,1,1,0,1,1,0,0,1,0,0,129,
        128,1,129,0,0,0,1,1,1,0,0,1,1,1,0,0,
        128,0,129,1,1,0,0,1,1,1,0,0,0,1,1,0,
        128,1,1,0,1,1,0,0,1,1,0,0,1,0,0,129,
        128,1,1,0,0,0,1,1,0,0,1,1,1,0,0,129,
        128,1,1,1,1,1,1,0,1,0,0,0,0,0,0,129,
        128,0,0,1,1,0,0,0,1,1,1,0,0,1,1,129,
        128,0,0,0,1,1,1,1,0,0,1,1,0,0,1,129,
        128,0,129,1,0,0,1,1,1,1,1,1,0,0,0,0,
        128,0,129,0,0,0,1,0,1,1,1,0,1,1,1,0,
        128,1,0,0,0,1,0,0,0,1,1,1,0,1,1,129,
        128,0,1,129,0,0,1,1,0,2,2,1,2,2,2,130,
        128,0,0,129,0,0,1,1,130,2,1,1,2,2,2,1,
        128,0,0,0,2,0,0,1,130,2,1,1,2,2,1,129,
        128,2,2,130,0,0,2,2,0,0,1,1,0,1,1,129,
        128,0,0,0,0,0,0,0,129,1,2,2,1,1,2,130,
        128,0,1,129,0,0,1,1,0,0,2,2,0,0,2,130,
        128,0,2,130,0,0,2,2,1,1,1,1,1,1,1,129,
        128,0,1,1,0,0,1,1,130,2,1,1,2,2,1,129,
        128,0,0,0,0,0,0,0,129,1,1,1,2,2,2,130,
        128,0,0,0,1,1,1,1,129,1,1,1,2,2,2,130,
        128,0,0,0,1,1,129,1,2,2,2,2,2,2,2,130,
        128,0,1,2,0,0,129,2,0,0,1,2,0,0,1,130,
        128,1,1,2,0,1,129,2,0,1,1,2,0,1,1,130,
        128,1,2,2,0,129,2,2,0,1,2,2,0,1,2,130,
        128,0,1,129,0,1,1,2,1,1,2,2,1,2,2,130,
        128,0,1,129,2,0,0,1,130,2,0,0,2,2,2,0,
        128,0,0,129,0,0,1,1,0,1,1,2,1,1,2,130,
        128,1,1,129,0,0,1,1,130,0,0,1,2,2,0,0,
        128,0,0,0,1,1,2,2,129,1,2,2,1,1,2,130,
        128,0,2,130,0,0,2,2,0,0,2,2,1,1,1,129,
        128,1,1,129,0,1,1,1,0,2,2,2,0,2,2,130,
        128,0,0,129,0,0,0,1,130,2,2,1,2,2,2,1,
        128,0,0,0,0,0,129,1,0,1,2,2,0,1,2,130,
        128,0,0,0,1,1,0,0,130,2,129,0,2,2,1,0,
        128,1,2,130,0,129,2,2,0,0,1,1,0,0,0,0,
        128,0,1,2,0,0,1,2,129,1,2,2,2,2,2,130,
        128,1,1,0,1,2,130,1,129,2,2,1,0,1,1,0,
        128,0,0,0,0,1,129,0,1,2,130,1,1,2,2,1,
        128,0,2,2,1,1,0,2,129,1,0,2,0,0,2,130,
        128,1,1,0,0,129,1,0,2,0,0,2,2,2,2,130,
        128,0,1,1,0,1,2,2,0,1,130,2,0,0,1,129,
        128,0,0,0,2,0,0,0,130,2,1,1,2,2,2,129,
        128,0,0,0,0,0,0,2,129,1,2,2,1,2,2,130,
        128,2,2,130,0,0,2,2,0,0,1,2,0,0,1,129,
        128,0,1,129,0,0,1,2,0,0,2,2,0,2,2,130,
        128,1,2,0,0,129,2,0,0,1,130,0,0,1,2,0,
        128,0,0,0,1,1,129,1,2,2,130,2,0,0,0,0,
        128,1,2,0,1,2,0,1,130,0,129,2,0,1,2,0,
        128,1,2,0,2,0,1,2,129,130,0,1,0,1,2,0,
        128,0,1,1,2,2,0,0,1,1,130,2,0,0,1,129,
        128,0,1,1,1,1,130,2,2,2,0,0,0,0,1,129,
        128,1,0,129,0,1,0,1,2,2,2,2,2,2,2,130,
        128,0,0,0,0,0,0,0,130,1,2,1,2,1,2,129,
        128,0,2,2,1,129,2,2,0,0,2,2,1,1,2,130,
        128,0,2,130,0,0,1,1,0,0,2,2,0,0,1,129,
        128,2,2,0,1,2,130,1,0,2,2,0,1,2,2,129,
        128,1,0,1,2,2,130,2,2,2,2,2,0,1,0,129,
        128,0,0,0,2,1,2,1,130,1,2,1,2,1,2,129,
        128,1,0,129,0,1,0,1,0,1,0,1,2,2,2,130,
        128,2,2,130,0,1,1,1,0,2,2,2,0,1,1,129,
        128,0,0,2,1,129,1,2,0,0,0,2,1,1,1,130,
        128,0,0,0,2,129,1,2,2,1,1,2,2,1,1,130,
        128,2,2,2,0,129,1,1,0,1,1,1,0,2,2,130,
        128,0,0,2,1,1,1,2,129,1,1,2,0,0,0,130,
        128,1,1,0,0,129,1,0,0,1,1,0,2,2,2,130,
        128,0,0,0,0,0,0,0,2,1,129,2,2,1,1,130,
        128,1,1,0,0,129,1,0,2,2,2,2,2,2,2,130,
        128,0,2,2,0,0,1,1,0,0,129,1,0,0,2,130,
        128,0,2,2,1,1,2,2,129,1,2,2,0,0,2,130,
        128,0,0,0,0,0,0,0,0,0,0,0,2,129,1,130,
        128,0,0,130,0,0,0,1,0,0,0,2,0,0,0,129,
        128,2,2,2,1,2,2,2,0,2,2,2,129,2,2,130,
        128,1,0,129,2,2,2,2,2,2,2,2,2,2,2,130,
        128,1,1,129,2,0,1,1,130,2,0,1,2,2,2,0,
        };
    }
}

/*
ALTERNATIVE A - MIT License

Copyright (c) 2022 Sergii Kudlai

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
of the Software, and to permit persons to whom the Software is furnished to do
so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

------------------------------------------------------------------------------
*/
