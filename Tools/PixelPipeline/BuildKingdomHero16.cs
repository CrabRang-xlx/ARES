using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;


// All geometry in native cell pixels. Right-facing, +Y down, inclusive sole.
public static class BuildKingdomHero16
{
    const int W=144,H=96,PivotX=56,Ground=88;
    const double PI=Math.PI,D=PI/180;
    const int Slate=0x231D2B, Gold=0xF2CA6B;
    static readonly string[] Names={"Idle","Run","Slash","Jump","DashAttack","JumpAttack","CallVolley"};
    static int R(double n){return (int)Math.Floor(n+.5);}
    static double Sin(double t){return Math.Sin(t);}
    static double Cos(double t){return Math.Cos(t);}
    static double Abs(double n){return Math.Abs(n);}
    static double Sq(double n){return n*n;}
    static double Clamp(double n,double a,double b){return Math.Max(a,Math.Min(b,n));}
    static int Mix(int a,int b,double u){
        return (R((a>>16)*(1-u)+(b>>16)*u)<<16) |
            (R((a>>8&255)*(1-u)+(b>>8&255)*u)<<8) | R((a&255)*(1-u)+(b&255)*u);
    }
    static void Check(bool ok,string what){if(!ok)throw new Exception(what);}

    // Per-material relief is kept separately from albedo, including unlit FX.
    const string Keys="0123456789abcdefghiJKLMNopqrs";
    static readonly int[] Paint={
        0x231824,0x241E2B,0x3B3445,0x5A5164,0x857689,
        0x4A2E17,0x5C3818,0x9E6928,0xD49C3D,Gold,
        0x3D231B,0x663B28,0x965E3C,0xA67538,0x8F622C,0xC99342,
        0xFFF0B5,0xAD7660,0xD69A72,
        0x3D111C,0x4F0A17,0x8E1522,0xC4222D,0xE33E3B,
        0x5C687A,0x9BAAB8,0xDCE8F2,0xFFFFFF,0x302635
    };
    const string Shadow="0012355678aabbeefchJJKLLopqrs";
    internal class Canvas {
        public int w,h;
        public int[] data;
        public Canvas(int width,int height,int color=0){
            w=width;h=height;data=new int[w*h];if(color!=0)Rect(0,0,w,h,color);
        }
        public void Dot(int x,int y,int color){
            if((uint)x<w&&(uint)y<h)data[y*w+x]=color;
        }
        public void Rect(int x,int y,int width,int height,int color){
            int l=Math.Max(0,x),r=Math.Min(w,x+width);
            for(int j=Math.Max(0,y);j<Math.Min(h,y+height);j++)
                for(int i=l;i<r;i++)data[j*w+i]=color;
        }
        public void Blit(Canvas src,int ox,int oy,int zoom=1){
            for(int y=0;y<src.h;y++)for(int x=0;x<src.w;x++){
                int c=src.data[y*src.w+x];if(c!=0)Rect(ox+x*zoom,oy+y*zoom,zoom,zoom,c);
            }
        }
        public Canvas Normal(double[] z){
            Canvas n=new Canvas(w,h);
            for(int i=w+1;i<z.Length-w-1;i++)if(data[i]!=0){
                double dx=0,dy=0;
                if(z[i]>0){
                    dx=(z[i-1]-z[i+1])*.85+(z[i-w-1]+z[i+w-1]-z[i-w+1]-z[i+w+1])*.24;
                    dy=(z[i+w]-z[i-w])*.85+(z[i+w-1]+z[i+w+1]-z[i-w-1]-z[i-w+1])*.24;
                }
                double k=127/Math.Sqrt(1+dx*dx+dy*dy);
                n.data[i]=((128+R(dx*k))<<16)|((128+R(dy*k))<<8)|(128+R(k));
            }
            return n;
        }
        public void Save(string path){
            int[] pixels=new int[w*h];
            for(int i=0;i<pixels.Length;i++)if(data[i]!=0)pixels[i]=data[i]|(-1<<24);
            // Preserve approved files and their timestamps if already exact.
            if(File.Exists(path)&&Matches(path,pixels))return;
            using(Bitmap b=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
                var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,b.PixelFormat);
                Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);b.UnlockBits(bits);
                b.Save(path,ImageFormat.Png);
            }
            Check(Matches(path,pixels),"PNG round trip "+path);
        }
        bool Matches(string path,int[] expected){
            using(Bitmap b=new Bitmap(path)){
                if(b.Width!=w||b.Height!=h||b.RawFormat.Guid!=ImageFormat.Png.Guid)return false;
                var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                int[] read=new int[w*h];
                Marshal.Copy(bits.Scan0,read,0,read.Length);b.UnlockBits(bits);
                for(int i=0;i<read.Length;i++){
                    if(read[i]!=expected[i])return false;
                    Check(read[i]==0||((read[i]>>24)==-1&&(read[i]&0xFFFFFF)!=0),"Alpha or black pixel "+path);
                }
                return true;
            }
        }
    }
    class Cell : Canvas {
        public Cell():base(W,H){}
        public double[] z=new double[W*H];
        public int sole=-1,crest=H,shoulder,headX,fxCount;
        public void Pixel(int x,int y,int c,double depth){
            if(x<1||x>=W-1||y<1||y>=H-1)throw new Exception("Cell overflow "+x+","+y);
            data[y*W+x]=c;z[y*W+x]=depth;
        }
        public void FX(int x,int y,int c){
            Pixel(x,y,c,0);fxCount++;
        }
        public void Mark(int x,int y,char k,bool far=false){
            if(k=='.')return;
            int i=Keys.IndexOf(k);
            if(far)i=Keys.IndexOf(Shadow[i]);
            Pixel(x,y,Paint[i],(far?.38:.68)+.085*(i<10?i%5:i%4));
        }
        public Canvas Normal(){return Normal(z);}
    }

    // Hand-clustered plates, from back to lit side. No perimeter stroke.
    static readonly string[] Crest={
        "......7889987","....6789gg998","...678987667.","..67876...5..",
        "..5765.......",".675.........",".65..........","55..........."
    };
    static readonly string[] Helm={
        "...678887..","..67899g98.",".5678899987","56777888887",
        "55667778999","56655565556",".656780090.",".557890080.",
        "..5678007..","...678007..","....6700..."
    };
    static readonly string[] Chest={
        "..11122223d..",".11222334332.","1123332223332",
        "11222211s2223","1s11111222112",".11122233332.",".1s11112222d.",
        ".1112222112..","..1s1111223..","..11222212...","..1s111123...",
        "..11122222...","..01111111..."
    };
    static readonly string[] Mantlet={
        ".LMNNMMMMLL..","LLMMMLLLKLLL.","KKLLKKKJKKLLM","JKJJJ....JKK."
    };
    static readonly string[] Pauldron={
        "..23332..",".2334432.","123322223","122211123","11222223d",".1s22dd1.","..1111..."
    };
    static readonly string[] Thigh={"01122s","011223","011122","011123","01122s","01122.","01122."};
    static readonly string[] Shin={".1ee2.","1bbcc1","1aeff7","1aeeff",".1aef7",".1be7.",".1bf7.",".1ab1.",".0bb1."};
    static readonly string[] Knee={".12d.","12233","11222",".011."};
    static readonly string[] Boot={"..ab1....",".abbc1...",".1abbcc..","0aaabbcca","000aaabbb"};
    static readonly string[] Arm={"11223","11223","1122d","1aabc",".abhc",".abbc",".1bb1"};
    static readonly string[] Guard={"1bbcc","1aefd","1b22d",".1223",".1bed",".1abc"};
    static readonly string[] Fist={".bcc.","bbhcc","aabcb",".0aa."};
    static readonly string[] Tab={"aab","abc","abb","abb","abc","abe",".a."};
    static readonly string[] Belt={"11222211111","aaabbccccdb","bbabbabefeb","0aaaaaabbba"};
    static void Stamp(Cell b,string[] map,int cx,int cy,bool far=false){
        for(int j=0;j<map.Length;j++){
            string row=map[j];
            for(int i=0;i<row.Length;i++)b.Mark(cx+i-row.Length/2,cy+j-map.Length/2,row[i],far);
        }
    }
    static void Bone(Cell b,string[] map,double x0,double y0,double x1,double y1,bool far=false){
        double dx=x1-x0,dy=y1-y0,len=Math.Sqrt(dx*dx+dy*dy);
        if(len<.1)return;
        int pad=map[0].Length/2+1;
        for(int y=R(Math.Min(y0,y1))-pad;y<=R(Math.Max(y0,y1))+pad;y++)
        for(int x=R(Math.Min(x0,x1))-pad;x<=R(Math.Max(x0,x1))+pad;x++){
            double u=((x-x0)*dx+(y-y0)*dy)/len;
            if(u<-.49||u>len+.49)continue;
            string row=map[R(Clamp(u/len,0,1)*(map.Length-1))];
            int k=R(((x-x0)*dy-(y-y0)*dx)/len+(row.Length-1)*.5);
            if(k>=0&&k<row.Length)b.Mark(x,y,row[k],far);
        }
    }
    // Foot targets specify the lowest visible pixel, even on a rolled toe.
    struct Foot {
        public int x,y,angle;
        public Foot(int x,int y,int angle){this.x=x;this.y=y;this.angle=angle;}
    }
    static readonly int[] RunX={10,6,2,-2,-6,-10,-14,-17,-18,-16,-11,-5,2,8,13,14};
    static readonly int[] RunBottom={88,88,88,88,88,88,87,86,82,78,76,76,77,79,82,86};
    static readonly int[] Roll={-10,-4,0,4,13,29,47,59,70,75,67,51,31,8,-13,-16};
    static readonly int[] HipY={66,67,68,68,67,66,65,65};
    static Foot Stride(int f){f&=15;return new Foot(PivotX+RunX[f],RunBottom[f],Roll[f]);}

    // Each row is one exposure. Hip offset, height, lean in degrees, sword
    // hand relative to shoulder, blade rotation, near and far boot targets,
    // cape reach and trailing lift. The root never scales.
    static readonly int[,] Combo={
        {-2,68, 12,  6,13,  10, -10,88, 6,  9,88, 0, 38,  7},
        {-5,70, 17, -4,13, -20, -11,88, 8,  9,88,-5, 33,  4},
        {-6,72, 22,-11, 9,-134, -12,88,15,  9,88, 0, 30, -1},
        {-1,69, 25,  8,10, -25, -14,88,26, 12,88, 0, 41, -4},
        { 6,67, 25, 15, 3,   0, -10,88,40, 16,88, 0, 51, -6},
        { 7,69, 21, 14, 6,  22,  -9,88,47, 16,88, 0, 50, -9},
        { 5,64, 15, 11, 9,  37,  -7,87,48, 14,88,13, 48, -5},
        { 3,56, 10,  1,10,  11, -10,79,53, 10,73,31, 46,  1},
        { 1,50,  6, -8,-4,-121, -12,71,51,  8,64,35, 44,  3},
        { 0,48,  8, 15,-5, -60, -14,69,47,  6,62,39, 46, -1},
        { 2,48, 18, 13,11,  33, -13,70,48,  6,65,46, 49,-11},
        { 4,55, 26,  6,14,  57, -10,78,51,  9,71,20, 51,-13},
        { 7,70, 31,  8,13,  28,  -9,88,41, 16,88, 0, 48,-15},
        { 6,72, 24, 12, 9,  22,  -9,88,34, 15,88, 0, 44, -7},
        { 3,69, 16, 12, 7,  20,  -9,88,15, 11,88, 0, 41,  3},
        { 0,66,  8, 10,10,  26,  -9,88, 6,  9,88, 0, 39,  9}
    };
    // Same exposure columns as Combo, plus free hand relative to shoulder.
    static readonly int[,] Jump={
        { 0,67,10, 10,10, 24, -9,88, 6, 9,88, 0, 39, 9, 10, 6},
        {-2,71,21,  6,12, 11,-10,88,10, 9,88, 0, 36, 4, 12, 3},
        {-3,74,30, -2,13, -8,-10,88,22, 9,88, 0, 35,-3, 14, 0},
        { 0,66,23,  9,11,  4,-10,87,44,10,83,20, 40, 5,  9,-4},
        { 1,57,17, 14, 6, -9,-11,80,60, 9,70,43, 39,14,  1, 8},
        { 2,50,12, 15, 2,-19,-12,72,67, 9,61,51, 36,22, -6,10},
        { 2,44, 8, 14, 0,-24,-12,65,63, 9,54,50, 34,27, -8,10},
        { 1,40, 5, 13, 1,-20,-13,60,59, 8,50,52, 35,26,-10, 9},
        { 0,38, 5, 13, 4, -7,-13,57,52, 8,49,49, 38,21,-11, 8},
        { 0,37, 7, 12, 7, 10,-12,56,49, 7,49,44, 41,13,-10, 9},
        { 0,38,11, 10, 9, 26,-11,57,45, 7,51,40, 44, 4, -7,11},
        { 1,40,14,  9,11, 36,-10,60,43, 8,55,34, 46,-2, -4,12},
        { 1,44,17,  8,12, 43,-10,65,40, 9,61,28, 47,-7,  1,11},
        { 2,49,20,  7,13, 46,-10,71,34,10,68,19, 47,-11, 6,10},
        { 2,56,21,  8,13, 39,-10,79,30,11,77,10, 46,-13,10, 7},
        { 2,64,20, 10,12, 29, -9,86,21,11,86, 4, 44,-10,12, 5}
    };
    static readonly int[,] Dash={
        {-2,68,14,  6,12, 12,-10,88, 8,10,88, 0,40, 6, 11, 4},
        {-5,72,23, -2,12, -4,-12,88,12,10,88, 0,36, 1, 13, 2},
        {-7,74,30, -8,10, -9,-13,88,17,10,88, 0,33,-4, 14, 0},
        { 1,71,40, 10, 6, -5,-16,88,46,13,88, 5,51,-6,  2,10},
        { 6,68,47, 16, 2, -2,-14,87,58,17,85,15,61,-5, -9, 6},
        { 9,66,50, 17, 1,  0,-12,83,65,19,81,25,66,-4,-12, 4},
        {10,65,51, 17, 1,  0,-12,80,70,20,80,23,68,-3,-13, 3},
        {10,65,49, 17, 1,  0,-12,80,68,21,81,17,69,-4,-13, 4},
        {10,66,46, 17, 1,  0,-12,82,61,23,84, 4,68,-5,-12, 5},
        { 9,68,42, 16, 2,  1,-11,85,53,25,87,-9,65,-6,-11, 6},
        { 8,71,35, 15, 4,  6,-10,88,42,25,88,-7,61,-8, -8, 8},
        { 7,73,28, 13, 8, 11, -9,88,32,23,88, 0,56,-9, -3,10},
        { 5,72,21, 11,10, 15, -9,88,21,19,88, 0,51,-6,  3,10},
        { 3,70,15,  9,12, 18, -9,88,14,15,88, 0,46, 0,  7, 8},
        { 1,68,10,  9,11, 23, -9,88, 8,11,88, 0,41, 6,  9, 7},
        { 0,66, 8, 10,10, 26, -9,88, 6, 9,88, 0,39, 9, 10, 6}
    };
    static readonly int[,] Plunge={
        { 1,50,12, 11, 7, -30,-12,71,54, 8,64,38,44, 5,  1,12},
        { 0,48, 4, 12,-5, -68,-13,67,59, 9,60,46,42, 7,  7,11},
        {-1,47,-6, -6,-7,-112,-13,65,58, 9,57,51,38,10, 13, 6},
        {-2,47,-9,-11,-7,-144,-14,65,57, 8,57,54,36,10, 15, 1},
        {-1,48,-5,-10,-9,-124,-14,66,56, 8,59,50,39, 4, 14, 0},
        { 0,49, 5, -6,-9, -98,-14,68,53, 8,61,47,44,-1, 13, 4},
        { 2,51,16, 13,-7, -51,-14,71,57, 9,65,39,48,-6,  4,12},
        { 4,55,27, 16, 1,   7,-13,76,55,11,71,29,51,-13,-6,10},
        { 6,61,36, 10,12,  54,-11,83,47,15,79,15,51,-19,-9, 8},
        { 7,72,41,  6,14,  24, -9,88,42,18,88, 0,49,-21,-9, 7},
        { 7,75,38,  5,13,  18, -9,88,37,18,88, 0,47,-12,-7, 9},
        { 6,74,32,  6,13,  19, -9,88,31,18,88, 0,44, -3,-4,11},
        { 5,72,25,  7,12,  22, -9,88,23,17,88, 0,41,  6, 0,12},
        { 3,70,18,  8,12,  23, -9,88,14,15,88, 0,39, 12, 4,11},
        { 1,68,12,  9,11,  24, -9,88, 8,12,88, 0,38, 11, 8, 8},
        { 0,66, 8, 10,10,  26, -9,88, 6, 9,88, 0,39,  9,10, 6}
    };
    static readonly int[,] Signal={
        { 0,66, 8, 10,10, 26, -9,88, 6, 9,88, 0,39, 9,10, 6},
        {-1,68,11,  9,11, 19,-10,88, 4,11,88, 0,40, 6,10, 7},
        {-2,70,14,  8,12,  5,-11,88, 0,12,88, 0,39, 3, 9, 9},
        {-2,69, 8, 12, 8,-13,-11,88, 0,12,88, 0,37, 4, 8,10},
        {-2,67, 3, 15, 2,-39,-11,88, 0,12,88, 0,38, 6, 6,11},
        {-2,66,-2, 14,-5,-65,-11,88, 0,12,88, 0,41, 3, 4,12},
        {-2,65,-5, 15,-9,-80,-11,88, 0,12,88, 0,44,-2, 3,13},
        {-2,65,-5, 15,-11,-86,-11,88,0,12,88, 0,45,-7, 3,13},
        {-2,65,-5, 15,-11,-88,-11,88,0,12,88, 0,46,-9, 3,13},
        {-2,65,-5, 15,-11,-88,-11,88,0,12,88, 0,47,-8, 3,13},
        {-2,66,-4, 15,-10,-84,-11,88,0,12,88, 0,48,-6, 4,12},
        { 1,67, 9, 15,-5,-34,-11,88, 6,12,88, 0,49,-5, 0,12},
        { 4,68,21, 17, 0, -8,-11,88,19,12,88, 0,51,-6,-5,10},
        { 3,68,19, 16, 1, -4,-11,88,15,12,88, 0,49,-4,-4,11},
        { 1,67,12, 13, 5,  9,-10,88, 8,11,88, 0,44, 2, 5, 9},
        { 0,66, 8, 10,10, 26, -9,88, 6, 9,88, 0,39, 9,10, 6}
    };
    static readonly int[][,] Actions={Combo,Jump,Dash,Plunge,Signal};
    class Pose {
        public int x=PivotX,y=66,sx,sy,gx,gy,bx,by,reach=39;
        public Foot near=new Foot(PivotX-9,88,6),far=new Foot(PivotX+9,88,0);
        public double t,lean=8,angle=26,lift=9;
        public Pose(int clip,int f){
            t=2*PI*f/16;
            int dx=10,dy=10;
            double swing=Cos(t-.32);
            if(clip==1){
                y=HipY[f%8];lean=26;
                near=Stride(f);far=Stride(f+8);
                dx=R(-6-5*swing);dy=R(10-3*swing);angle=159+5*swing+3*Sin(2*t);
                reach=51;lift=-6;
            }
            if(clip>=2){
                int[,] key=Actions[clip-2];
                x+=key[f,0];y=key[f,1];lean=key[f,2];
                dx=key[f,3];dy=key[f,4];angle=key[f,5];
                near=new Foot(PivotX+key[f,6],key[f,7],key[f,8]);
                far=new Foot(PivotX+key[f,9],key[f,10],key[f,11]);
                reach=key[f,12];lift=key[f,13];
            }
            sx=x+R(12*Sin(lean*D));sy=y-R(12*Cos(lean*D));
            if(clip==0&&Cos(t)<-.15)sy++;
            gx=sx-2+dx;gy=sy+dy;
            bx=sx+10;by=sy+6;
            if(clip>2){bx=sx+Actions[clip-2][f,14];by=sy+Actions[clip-2][f,15];}
            if(clip==1){bx=sx+R(7+7*swing);by=sy+R(7-4*swing);}
            if(clip==2){
                bx=sx+new[]{11,12,13,9,1,-4,-3,6,15,12,6,1,-3,0,6,10}[f];
                by=sy+new[]{6,5,4,8,12,10,11,9,4,7,11,12,10,12,9,6}[f];
            }
        }
    }
    // Two-link joint intersection in screen space. Limbs can foreshorten
    // under the body. Only the joint coordinates change, never plate width.
    static void Joint(double hx,double hy,double x,double y,double radius,int side,out double jx,out double jy){
        double dx=x-hx,dy=y-hy,r2=dx*dx+dy*dy;
        double f=side*Math.Sqrt(Math.Max(0,radius*radius/r2-.25));
        jx=(hx+x)*.5+dy*f;jy=(hy+y)*.5-dx*f;
    }
    static void Leg(Cell b,Pose p,Foot foot,bool far){
        double co=Cos(foot.angle*D),si=Sin(foot.angle*D);
        int bottom=-9;
        var points=new List<int>();
        for(int j=-7;j<=7;j++)for(int i=-7;i<=7;i++){
            int u=R(2+i*co+j*si),v=R(1+j*co-i*si);
            if(v<0||v>=Boot.Length||u<0||u>=Boot[v].Length||Boot[v][u]=='.')continue;
            points.Add(i);points.Add(j);points.Add(Boot[v][u]);bottom=Math.Max(bottom,j);
        }
        int x=foot.x,y=foot.y-bottom;
        double kx,ky,hx=p.x+(far?1:-1);
        Joint(hx,p.y,x,y,11.25,1,out kx,out ky);
        Bone(b,Thigh,hx,p.y,kx,ky,far);Bone(b,Shin,kx,ky,x,y,far);
        Stamp(b,Knee,R(kx),R(ky),far);
        for(int k=0;k<points.Count;k+=3){
            int py=y+points[k+1];
            b.Mark(x+points[k],py,(char)points[k+2],far);
            b.sole=Math.Max(b.sole,py);
        }
    }
    static void Sleeve(Cell b,int sx,int sy,int x,int y,bool far){
        double ex,ey;
        Joint(sx,sy,x,y,8, y<sy&&x<sx?1:-1,out ex,out ey);
        Bone(b,Arm,sx,sy,ex,ey,far);Bone(b,Guard,ex,ey,x,y,far);
        Stamp(b,new[]{".bc.","abbc","1aa1"},R(ex),R(ey),far);
    }
    static void Skirt(Cell b,Pose p){
        for(int i=2;i>=-2;i--){
            double a=(i*16-6+Clamp((p.near.x-p.far.x)*.39,-11,11))*D;
            double x=p.x+i*2,dy=7.8-.6*Abs(i);
            Bone(b,Tab,x,p.y-1,x+dy*Sin(a),p.y-1+dy*Cos(a),i==-2||i==1);
        }
        Stamp(b,Belt,p.x,p.y-1);
    }
    static void Head(Cell b,Pose p){
        int x=p.sx+2+R(3*Sin(p.lean*D)),y=p.sy-15;
        b.crest=y;b.shoulder=p.sy;
        for(int j=0;j<Crest.Length;j++){
            int shift=R(Sq(j/7.0)*(1.25*Sin(p.t-j*.32)+.67*Sin(2*p.t-j*.54)));
            for(int i=0;i<Crest[j].Length;i++)b.Mark(x+i-7+shift,y+j,Crest[j][i]);
        }
        Stamp(b,Helm,x,y+9);
        b.headX=x;
    }
    // One orthonormal basis for the whole straight blade, taper and guard.
    static void Blade(Cell b,Pose p){
        double co=Cos(p.angle*D),si=Sin(p.angle*D);
        for(int j=-28;j<=28;j++)for(int i=-28;i<=28;i++){
            double u=i*co+j*si,v=j*co-i*si;
            char c='.';
            if(u>=-5&&u<3&&Abs(v)<1)c=u<-3?(v<0?'9':'7'):'b';
            if(u>=2&&u<4&&Abs(v)<=3.6)c=u<3?'7':(Abs(v)>2?'8':'9');
            if(u>=4&&u<=27.5&&Abs(v)<=Math.Min(1.55,(28-u)*.36)){
                c=v<-.64?(u<9||u>20?'r':'q'):(v<.28?'p':'o');
                if(u>24)c=v<.3?'r':'p';
            }
            b.Mark(p.gx+i,p.gy+j,c);
        }
    }
    // Continuous, connected scanlines in cloth space. The two phases
    // propagate out from the clasp. The return fold narrows into the hem.
    static void Cape(Cell b,Pose p,int clip){
        int sx=p.sx,sy=p.sy-3;
        int len=p.reach+R(1.2*Sin(p.t+.6));
        for(int i=0;i<=len;i++){
            double u=i/(double)len,a=2*p.t-6.6*u+.65,d=p.t-4.35*u;
            double wave=3.25*Sin(a)+2*Sin(d);
            double hump=Math.Exp(-Sq((u-.765)/.263));
            double top=sy+p.lift*u+u*wave-7*hump+2.6*Sin(PI*u)+7*Sq(Math.Max(0,(u-.87)/.13));
            double depth=(5+14*Sin(2.15*u)+2*Cos(a-1.7)*u+1.3*u*Sin(d-.8));
            if(clip==0)depth+=4*Sin(PI*u);
            if(clip==4){
                double speed=Clamp((len-39)/22.0,0,1);
                top+=speed*(5*hump-u*wave*.68-4*Sq(Math.Max(0,(u-.87)/.13))-2*Sin(PI*u));
                depth*=1-.43*speed;
            }
            if(clip==6){
                double gust=Clamp((9-p.lift)/14,0,1);
                top-=gust*(5+3*Sin(d))*Sin(PI*u);
                depth+=gust*6*Sin(PI*u);
            }
            double fold=.28+.11*Sin(a-.4)+.07*Sin(d+1),lip=.57+.11*Sin(a-1.2);
            double end=Clamp((u-.73)/.27,0,1);
            double low=top+depth*(1-.69*end*end)-4.3*Math.Exp(-Sq((u-.928)/.062));
            for(int y=R(top);y<=R(low);y++){
                double v=(y-top)/depth,flow=Sin(a-.55)+.44*Sin(d);
                char c='K';
                if(v<fold){
                    c='M';
                    if(v<.057+.057*flow&&u>.08)c='N';
                    if(v>fold-.07&&flow<.7)c='L';
                }else if(v<lip){
                    c=v>lip-.11-.075*flow?'L':'K';
                    if(v<fold+.09&&u>.36&&u<.83)c='L';
                    if(u>.62&&v>fold+.12)c='M';
                }else{
                    c=v<lip+.08||v>.94?'J':'K';
                    if(v>lip+.12&&v<.88&&flow<-.4)c='L';
                }
                if(u<.35&&v>.14+1.4*u)c='K';
                if(u>.89&&v>.115+.055*Sin(a))c='K';
                if(u>.54&&v>.65&&v<.94)c='K';
                if(y==R(low)&&u>.88)c='J';
                b.Pixel(sx-i,y,Paint[Keys.IndexOf(c)],.25+.16*Cos(v*9-a*.48)+.1*Sin(a));
            }
        }
    }
    static void Streak(Cell b,double x,double y,double dx,double dy,int c){
        int n=Math.Max(1,R(Math.Max(Abs(dx),Abs(dy))));
        for(int k=0;k<=n;k++)b.FX(R(x+k*dx/n),R(y+k*dy/n),c);
    }
    // Polar sectors: independent red slipstream, hot cutting edge and
    // knife-point tips. Evaluate the ellipse directly at pixel centres.
    static void Arc(Cell b,Pose p,int f){
        bool air=f>=9;
        int beat=air?f-9:f-3;
        double cx=p.x+(air?11:7),cy=p.y-4;
        double rx=air?new[]{38,42,44}[beat]:new[]{47,56,57}[beat];
        double ry=air?new[]{38,41,38}[beat]:new[]{12,15,14}[beat];
        double from=(air?new[]{-109,-105,-57}:new[]{-82,-81,-52})[beat]*D;
        double to=(air?new[]{-6,105,114}:new[]{-4,104,112})[beat]*D;
        double tilt=air?0:.094;
        for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){
            double dx=(x-cx)/rx,dy=(y-cy-(x-cx)*tilt)/ry;
            double a=Math.Atan2(dy,dx);
            if(!air&&dy<0&&x<p.sx+10)continue;
            if(a<from||a>to)continue;
            double u=(a-from)/(to-from),v=(1-Math.Sqrt(dx*dx+dy*dy))*ry;
            double bell=Math.Pow(Sin(PI*u),.84);
            double thick=(air?11.7:6.8)*bell*(beat==1?1:.72);
            double offset=.65*Sin(5*u+f);
            if(v<0||v>thick){
                if(bell>.42&&v>thick+1.3+offset&&v<thick+2.3+offset&&u<.71)
                    b.FX(x,y,0xB81824);
                if(u>.32&&u<.74&&v<-1.2&&v>-2.2&&beat==1)b.FX(x,y,0xFF9933);
                continue;
            }
            double k=v/Math.Max(.1,thick);
            int c=k<.087?0xFF8A2B:k<.17?0xFFF4C8:k<.39?0xFFFFFF:k<.51?0xFFF5CC:
                k<.59?0xFF9933:k<.68?0xF0362B:k<.79?0xE82D2A:k<.94?0xC41B26:0xB81824;
            if(bell<.33)c=k<.4&&u<.1?0xF0362B:0xC41B26;
            b.FX(x,y,c);
        }
        double ox=cx+rx-(beat==0?6:3),oy=cy+(air?new[]{-7,10,17}:new[]{2,6,11})[beat];
        var random=new Random(79);
        for(int i=0;i<(beat==0?9:25);i++){
            double dir=-1.36+random.NextDouble()*2.61;
            double radius=1+random.NextDouble()*(air?21:13)+beat*2;
            double l=1+random.NextDouble()*4;
            double x=ox+radius*Cos(dir),y=oy+radius*Sin(dir);
            if(i%6==2){x=ox-radius*.52;y=oy+radius*Sin(dir)*.49;}
            if(x+l>=W-1||y+l>=H-1||y-l<=1)continue;
            Streak(b,x,y,l*Cos(dir),l*Sin(dir),i%2==0?0xFF8A2B:0xFF9933);
            b.FX(R(x),R(y),i%3==1?0xFFFFFF:0xFFF4C8);
        }
    }
    static void Dust(Cell b,int f,bool run){
        var rng=new Random(431);
        for(int i=0;i<(run?6:30);i++){
            int side=run?-1:(i%2==0?1:-1);
            double u=rng.NextDouble(),v=rng.NextDouble();
            int x=run?PivotX+8-4*f-R(u*(6+2*f)):PivotX+4+side*(12+R(u*(10+4*f)+f*3));
            int y=Ground-R(v*(run?1+f:3+2*f));
            if(v+f*.14>1.12)continue;
            int c=i%3==0?0xD1AB84:i%3==1?0x96736A:0x71555A;
            b.FX(x,y,c);
            if(!run&&i%3==0)b.FX(x+1,y,c);
        }
    }
    const int Crimson=0xC41B26,Flare=0xFF8A2B,Heat=0xFFF4C8;
    // The hot core travels ahead of the steel. Shear tears the two edges
    // into separate streamers as the point accelerates.
    static void Surge(Cell b,Pose p,int age){
        int tip=p.gx+new[]{34,44,49,51,50,47,39}[age];
        int length=new[]{37,61,72,77,74,67,52}[age];
        double spread=new[]{6,9,12,13,11,9,6}[age];
        for(int i=0;i<length;i++){
            double t=i/(double)length;
            double width=spread*Math.Pow(t,.72);
            for(int side=-1;side<=1;side+=2){
                double fringe=t*(1.6*Sin(15*t+age*1.7+side)+.9*Cos(29*t+side-age));
                double edge=width+fringe;
                for(int j=side<0?0:1;j<=edge+3;j++){
                    double q=j/Math.Max(1,edge);
                    if(j>edge){
                        if(j-R(edge)==3&&t>.22&&t<.72&&fringe>-.35)b.FX(tip-i,p.gy+side*j,Flare);
                        continue;
                    }
                    if(t>.36+.61*q+.045*Sin(17*q+age))continue;
                    int c=q>.86||t>.73?Crimson:q>.71?0xF0362B:q>.55?Flare:q>.43?Heat:0xFFFFFF;
                    if(t<.13)c=Heat;
                    b.FX(tip-i,p.gy+side*j,c);
                }
            }
        }
        for(int k=0;k<25;k++){
            int x=tip-5-(17*k+age*9)%98;
            int y=p.gy+(k%2==0?1:-1)*(4+(11*k+age)%15);
            int n=1+(k*7+age)%10;
            if(x-n<2)continue;
            Streak(b,x,y,-n,0,k%3==0?Crimson:Flare);
            b.FX(x,y,k%4==0?0xFFFFFF:Heat);
        }
    }
    static void Skid(Cell b,int age){
        for(int i=0;i<28;i++){
            double speed=2+Hash(i,7)*4;
            int x=R((i%3==0?79:49)-speed*age-Hash(i,3)*12);
            int h=R((.6+age)*Hash(i,5)*3.2-.19*age*age);
            if(x<5||h<0||Hash(i,1)<age*.16)continue;
            int c=i%4==0?0xD1AB84:i%2==0?0x96736A:0x71555A;
            Streak(b,x,Ground-h,-Math.Max(0,4-age-i%3),0,c);
            if(age<3&&i%4==0)b.FX(x,Ground-h-1,Flare);
        }
    }
    static void DiveArc(Cell b,Pose p,int age){
        double cx=p.sx-1,cy=p.sy+1;
        double start=new[]{-139,-136,-127,-112,-83}[age];
        double stop=new[]{-115,-82,-29,23,69}[age];
        double ry=Math.Min(cy-3,Ground-cy);
        double rx=new[]{37,42,46,49,48}[age];
        for(int y=1;y<=Ground;y++)for(int x=1;x<W-1;x++){
            double dx=(x-cx)/rx,dy=(y-cy)/ry;
            double a=Math.Atan2(dy,dx)/D,t=(a-start)/(stop-start);
            if(t<=0||t>=1)continue;
            double bell=Math.Pow(Sin(t*PI),.72);
            double w=(4+2.2*age)*bell;
            double v=(1-Math.Sqrt(dx*dx+dy*dy))*ry;
            if(v>=0&&v<w){
                double q=v/w;
                b.FX(x,y,t<.09||q>.77?Crimson:q>.62?0xF0362B:q>.49||q<.07?Flare:q>.33?Heat:0xFFFFFF);
            }else if(t>.18&&t<.81){
                if(Abs(v-w-2-Sin(t*8+age))<.6)b.FX(x,y,Crimson);
                if(v<-1&&v>-2&&age>=2)b.FX(x,y,Flare);
            }
        }
        for(int i=0;i<4+age*4;i++){
            double a=(stop-Hash(i,3)*(stop-start)*.58)*D;
            double r=2+Hash(i,9)*12;
            int x=R(cx+(rx+r)*Cos(a)),y=R(cy+(ry+r)*Sin(a));
            if(y<4||y>Ground-4)continue;
            Streak(b,x,y,3*Cos(a),3*Sin(a),Flare);b.FX(x,y,Heat);
        }
    }
    static void Impact(Cell b,int age){
        const int strike=102;
        // Ground-hugging wave, then separated flecks on ballistic paths.
        if(age<5)for(int side=-1;side<=1;side+=2){
            int reach=side<0?19+age*17:14+age*6;
            for(int i=0;i<=reach;i++){
                double t=i/(double)reach;
                if(t<age*.21)continue;
                int x=strike+side*i;
                double hot=1-age*.18;
                double curl=Sq(t)*Sq(t);
                int baseY=Ground-R((5+age)*curl);
                int height=R(hot*(1-t)*(4+10*Sq(1-t)+12*Sq(t)+2*Sin(i*.62)));
                for(int j=0;j<=height;j++)
                    b.FX(x,baseY-j,j==height?Crimson:j>=height*.6?Flare:j==0?0xFFFFFF:Heat);
                if(t>.48&&t<.92&&age<4)b.FX(x,Ground-R(curl*2),age<2?Heat:Flare);
            }
        }
        for(int i=0;i<50;i++){
            double t=age+.45,dx=(Hash(i,4)-.63)*16,dy=4+Hash(i,6)*8;
            int x=R(strike+dx*t),y=R(Ground-t*(dy-1.45*t));
            if(x<6||x>137||y>Ground||Hash(i,2)<age*.085)continue;
            if(i%3==0){
                b.FX(x,y,0xB88C6B);b.FX(x-1,y,0x71555A);
                if(age<4&&y<Ground)b.FX(x,y+1,0x4E3C46);
            }else{
                Streak(b,x,y,dx*.39,Math.Max(-5,Math.Min(Ground-y,(2.9*t-dy)*.46)),age<3?Flare:Crimson);
                b.FX(x,y,age<4?Heat:Flare);
            }
        }
    }
    static void Command(Cell b,Pose p,int age){
        int x=p.gx+R(27*Cos(p.angle*D)),y=p.gy+R(27*Sin(p.angle*D));
        int r=new[]{2,3,6,9,7,10,5,3,2}[age];
        if(age>=2&&age<=6){
            // Ares sign: a split gold ring and a crimson spearhead.
            int radius=r+1;
            for(int j=-radius;j<=radius;j++)for(int i=-radius;i<=radius;i++){
                double d=Math.Sqrt(i*i+j*j);
                if(Abs(d-radius)>.62||Abs(i)<2||Abs(j)<2)continue;
                b.FX(x+i,y+j,i+j<0?Gold:Crimson);
            }
            int n=R(radius*.91);
            Streak(b,x,y,n,-n,Gold);
            Streak(b,x+n,y-n,-4,0,Flare);Streak(b,x+n,y-n,0,4,Flare);
            b.FX(x+n,y-n,Heat);
            for(int i=0;i<10;i++){
                int px=x+(i%2==0?1:-1)*(6+(i*7+age)%11);
                int py=y+23-(i*13+3*age)%32;
                b.FX(px,py,i%3==0?Crimson:Gold);
            }
        }
        for(int i=-r;i<=r;i++){
            int c=Abs(i)>.7*r?Flare:Abs(i)>.4*r?Gold:Heat;
            b.FX(x+i,y,c);b.FX(x,y+i,c);
            if(Abs(i)<r*.28){b.FX(x+i,y+i,Heat);b.FX(x-i,y+i,Heat);}
        }
        b.FX(x,y,0xFFFFFF);
    }
    static Cell Render(int clip,int f){
        Pose p=new Pose(clip,f);Cell b=new Cell();
        if(clip==4&&f>=3&&f<=9)Surge(b,p,f-3);
        if(clip==5&&f>=4&&f<=8)DiveArc(b,p,f-4);
        Cape(b,p,clip);
        Sleeve(b,p.sx+3,p.sy,p.bx,p.by,true);Stamp(b,Fist,p.bx,p.by,true);
        Leg(b,p,p.far,true);Leg(b,p,p.near,false);
        // Constant 14 px cuirass. Its lower edge slips behind the belt.
        Bone(b,Chest,p.sx,p.sy-2,p.sx-14*Sin(p.lean*D),p.sy-2+14*Cos(p.lean*D),false);
        Skirt(b,p);
        Stamp(b,Mantlet,p.sx-1,p.sy-1);
        bool armBehindVisor=clip==6&&f>=5&&f<=11;
        if(!armBehindVisor)Head(b,p);
        Sleeve(b,p.sx-2,p.sy+1,p.gx,p.gy,false);
        if(armBehindVisor)Head(b,p);
        Stamp(b,Pauldron,p.sx-3,p.sy+1);
        Blade(b,p);Stamp(b,Fist,p.gx,p.gy);
        if(clip==1&&f%8<4)Dust(b,f%8,true);
        if(clip==2){
            if((f>=3&&f<=5)||(f>=9&&f<=11))Arc(b,p,f);
            if(f>=12)Dust(b,f-12,false);
        }
        if(clip==4&&f>=10)Skid(b,f-10);
        if(clip==5&&f>=9)Impact(b,f-9);
        if(clip==6&&f>=4&&f<=12)Command(b,p,f-4);
        return b;
    }
    static Cell[,] frames=new Cell[Names.Length,16];
    // Inspect the rendered plate pixels in the final composite. Measure
    // the gold helmet shell separately from the wind-driven crest.
    static int ShellWidth(Cell b){
        int left=W,right=0;
        for(int j=0;j<Helm.Length;j++)for(int i=0;i<Helm[j].Length;i++){
            char ch=Helm[j][i];
            if(ch=='.')continue;
            int x=b.headX+i-5,y=b.crest+4+j;
            if(b.data[y*W+x]!=Paint[Keys.IndexOf(ch)])continue;
            left=Math.Min(left,x);right=Math.Max(right,x);
        }
        return right-left+1;
    }
    static void Export(string dir){
        for(int c=0;c<Names.Length;c++){
            string tag=Names[c]+"_16f";
            string dest=Path.Combine(dir,tag);
            Directory.CreateDirectory(dest);
            string path=Path.Combine(dir,"CHAR_Hero_E1_Kingdom_"+tag+"_Sheet");
            Canvas sheet=new Canvas(W*4,H*4),map=new Canvas(W*4,H*4);
            int top=H,low=0;
            var hashes=new HashSet<long>();
            for(int f=0;f<16;f++){
                Cell cell=frames[c,f]=Render(c,f);
                int x=f%4*W,y=f/4*H;
                sheet.Blit(cell,x,y);map.Blit(cell.Normal(),x,y);
                cell.Save(Path.Combine(dest,"F"+(f+1).ToString("00")+".png"));
                top=Math.Min(top,cell.crest);low=Math.Max(low,cell.crest);
                int sole=c==0?Ground:c==1?new[]{88,88,88,88,88,88,87,86}[f%8]:
                    Math.Max(Actions[c-2][f,7],Actions[c-2][f,10]);
                Check(cell.sole==sole,"Boot contact");
                if(c>=3)Check(Array.FindLastIndex(cell.data,px=>px!=0)/W<=Ground,"Below ground "+tag+" F"+(f+1));
                Check(ShellWidth(cell)==11,"Helmet width "+tag+" F"+(f+1));
                Check(cell.shoulder-cell.crest==15,"Crest to shoulder");
                if(c==0){
                    int minY=Array.FindIndex(cell.data,px=>px!=0)/W;
                    int maxY=Array.FindLastIndex(cell.data,px=>px!=0)/W;
                    Check(minY==cell.crest&&maxY==Ground&&minY>=39&&minY<=40,"Idle bounds");
                }
                if(c==2&&((f>=3&&f<=5)||(f>=9&&f<=11)))Check(cell.fxCount>40,"Missing arc");
                long hash=17;
                foreach(int px in cell.data)hash=unchecked(hash*31+px);
                Check(hashes.Add(hash),"Duplicate "+tag+" "+f);
            }
            Console.WriteLine("{0} | 16 unique | crest y {1}..{2} | soles {3}",tag,top,low,
                string.Join(",",Array.ConvertAll(GetClip(c),v=>v.sole.ToString())));
            if(c==0)Console.WriteLine("Standing alpha bounds {0}-{1}px inclusive",Ground-low+1,Ground-top+1);
            sheet.Save(path+".png");map.Save(path+"_NormalMap.png");
        }
    }
    static Cell[] GetClip(int c){
        Cell[] clip=new Cell[16];
        for(int i=0;i<16;i++)clip[i]=frames[c,i];
        return clip;
    }
    public static void Main(string[] args){
        var timer=System.Diagnostics.Stopwatch.StartNew();
        string dir=Path.Combine(args[0],@"Assets\Art\Era1\Hero\Kingdom16");
        Export(dir);
        Check(frames[0,0].crest-frames[2,9].crest==18,"Leap height");
        Console.WriteLine("{0} poses | helmet width 11px | crest to shoulder 15px",Names.Length*16);
        if(args.Length>1&&args[1]=="preview-original"){Audit(dir);Previews(dir);}
        Console.WriteLine("Generation {0:F2}s",timer.Elapsed.TotalSeconds);
    }
    // Tiny 3x5 capitals keep preview type on the same pixel grid.
    const string Alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-./%+";
    static readonly int[] Letters={
        0x25755,0x65656,0x34443,0x65556,0x74647,0x74644,0x34553,0x55755,0x72227,
        0x11152,0x55655,0x44447,0x57755,0x57555,0x25552,0x65644,0x25573,0x65655,
        0x34216,0x72222,0x55557,0x55552,0x55775,0x55255,0x55222,0x71247,
        0x75557,0x26227,0x71247,0x71217,0x55711,0x74617,0x34757,0x71122,0x75757,0x75716,
        0x00700,0x00002,0x11244,0x51245,0x02720
    };
    static void Text(Canvas b,int x,int y,int size,string s,int color){
        foreach(char ch in s){
            int k=Alphabet.IndexOf(ch);
            if(k>=0)for(int j=0;j<5;j++)for(int i=0;i<3;i++)
                if((Letters[k]&(1<<(18-4*j-i)))!=0)b.Rect(x+i*size,y+j*size,size,size,color);
            x+=4*size;
        }
    }
    static readonly string[] Labels={"IDLE","RUN","SLASH COMBO"};
    static void Audit(string docs){
        const int width=1304,panel=898;
        Canvas b=new Canvas(width,panel*3+102,0x161320);
        Text(b,24,23,5,"EPOCH OF WAR / KINGDOM",0xFFF0B5);
        Text(b,24,61,3,"ERA 1    HERO    /    144 X 96    /    PIVOT X 56    /    SOLE Y 88",0xAE9BA9);
        Text(b,904,26,3,"49-50 PX STANDING",Gold);
        Text(b,904,58,3,"0% SCALE DRIFT   /   60 MS",0xD5C3C2);
        for(int c=0;c<3;c++){
            int y0=96+panel*c;
            b.Rect(24,y0,width-48,2,0x503647);
            b.Rect(24,y0,92,2,0xE33E3B);
            Text(b,24,y0+16,4,"0"+(c+1)+"   "+Labels[c],0xF8DBA9);
            Text(b,1032,y0+19,3,"16 FRAMES   /   2X",0xAE9BA9);
            for(int i=0;i<16;i++){
                Cell cell=frames[c,i];
                int x=24+316*(i%4),y=y0+50+208*(i/4);
                b.Rect(x,y,308,200,0x302738);
                b.Rect(x+20,y+178,288,2,0x655062);
                for(int k=0;k<=50;k+=5)b.Rect(x+14-(k%10==0?6:0),y+176-2*k,k%10==0?10:4,2,0x9F8692);
                b.Rect(x+20,y+cell.crest*2,20,2,Gold);
                b.Rect(x+132,y+180,2,8,Gold);
                Text(b,x+10,y+9,2,"F"+(i+1).ToString("00"),0xDAC5B3);
                Text(b,x+8,y+184,2,"88",0xC6AB99);
                Text(b,x+8,y+60,2,"38",0xC6AB99);
                Text(b,x+211,y+184,2,"Y"+cell.crest+" / "+cell.sole,0xCEADB2);
                b.Blit(cell,x+20,y,2);
            }
        }
        b.Save(Path.Combine(docs,"kingdom_hero16_sheet_audit_v1.png"));
    }
    static Canvas Studio(int n){
        Canvas b=new Canvas(W,H,Slate);
        b.Rect(0,0,W,9,0x191621);
        b.Rect(0,89,W,1,0x594253);
        b.Rect(PivotX,89,1,2,Gold);
        b.Rect(3,2,1,5,0xE33E3B);
        Text(b,7,2,1,Labels[n/16],0xFFF0B5);
        Text(b,112,2,1,(n%16+1).ToString("00")+" / 16",0xCFB5B3);
        for(int i=0;i<16;i++)b.Rect(9+8*i,93,6,1,i<=n%16?0xD49C3D:0x503647);
        b.Blit(frames[n/16,n%16],0,0);
        return b;
    }
    // Native-scale stage. Layered value noise cuts the cloud banks and
    // distant ridges. The mirror samples the completed scene each exposure.
    const int Sea=192,Deck=242,Water=254;
    static double Hash(int x,int y){
        unchecked {
            uint n=(uint)(x*374761393+y*668265263);
            n=(n^(n>>13))*1274126177;
            return ((n^(n>>16))&65535)/65535.0;
        }
    }
    static double Noise(double x,double y){
        int i=(int)Math.Floor(x),j=(int)Math.Floor(y);
        double u=x-i,v=y-j;
        u=u*u*(3-2*u);v=v*v*(3-2*v);
        return (Hash(i,j)*(1-u)+Hash(i+1,j)*u)*(1-v)+(Hash(i,j+1)*(1-u)+Hash(i+1,j+1)*u)*v;
    }
    static void Line(Canvas b,int x,int y,int u,int v,int c){
        int steps=Math.Max(1,Math.Max(Math.Abs(u-x),Math.Abs(v-y)));
        for(int i=0;i<=steps;i++)b.Dot(R(x+(u-x)*i/(double)steps),R(y+(v-y)*i/(double)steps),c);
    }
    static void Oval(Canvas b,int x,int y,int rx,int ry,int c){
        for(int j=-ry;j<=ry;j++){
            int span=R(rx*Math.Sqrt(1-Sq(j/(double)ry)));
            b.Rect(x-span,y+j,2*span+1,1,c);
        }
    }
    static void Sky(Canvas b){
        int[] colors={0x49457B,0x795783,0xAD657D,0xDF7D73,0xFFB57B};
        for(int y=0;y<Sea;y++)for(int x=0;x<640;x++){
            double t=4.0*y/Sea;
            int c=Mix(colors[(int)t],colors[(int)t+1],R((t-(int)t)*9)/9.0);
            double r=Sq((x-210)/113.0)+Sq((y-134)/63.0);
            double cloud=Noise(x*.007,y*.02)*.43+Noise(x*.022,y*.055)*.3+
                Noise(x*.056,y*.13)*.17+Noise(x*.17,y*.29)*.075+Hash(x,y)*.025;
            double k=cloud-.14*Sq((y-84)/50.0)+.045*Sin(.011*x);
            if(k>.435){
                int shadow=y<86?0x805A78:0xAF6174;
                int rim=y<86?0xD69898:0xFA9A7E;
                c=Mix(shadow,rim,k<.458?.53:k<.51?.32:k<.57?.21:.11);
                if(y>124)c=Mix(c,0xF68B78,.38);
            }
            if(r<2.8)c=Mix(c,0xFFCC85,R(14*Math.Exp(-2.05*r))/17.0);
            b.Dot(x,y,c);
        }
        Oval(b,210,134,17,17,0xFFE2A5);
        Oval(b,210,134,15,15,0xFFF1BF);
        var rng=new Random(647);
        for(int i=0;i<91;i++){
            int x=rng.Next(640),y=rng.Next(48);
            b.Dot(x,y,0xFFE3C2);
            if(i%14==0){b.Rect(x-1,y,3,1,0xCCB1C6);b.Rect(x,y-1,1,3,0xFFE3C2);}
        }
        int[] ridges={0xAC6E79,0x895E72,0x624C65,0x443950};
        for(int layer=0;layer<4;layer++)for(int x=0;x<640;x++){
            double h=44*Noise(x*.013,11+layer)+21*Noise(x*.033,33+layer)+7*Noise(x*.11,42+layer)+Hash(x,layer)*3;
            int top=R(174+layer*9-h*(.55+.79*Abs(x-289)/340)+6*Math.Exp(-Sq((x-210)/23.0)));
            if(layer==3)top+=R(32*Sin(PI*x/640));
            for(int y=top;y<Sea;y++){
                double shade=Noise((x+y*.78)/13,layer*8.45+y*.037)+.19*Noise(x*.22,y*.16);
                int c=ridges[layer];
                if(shade>.71&&y-top<19)c=Mix(c,0xEDA088,.13);
                if(y>183)c=Mix(c,0xD7857D,.17);
                b.Dot(x,y,c);
            }
        }
        for(int i=0;i<7;i++){
            int x=332+i*13,y=116+R(7*Sin(i*1.7))-i*3;
            int w=i%3==0?4:2;
            Line(b,x-w,y-2,x,y,0x684761);Line(b,x,y,x+w,y-2,0x684761);
        }
        for(int y=Sea;y<Deck;y++){
            b.Rect(0,y,640,1,Mix(0xAF6C78,0x594460,((y-Sea)/5)/10.0));
            for(int i=0;i<40;i++){
                int x=rng.Next(640);
                bool bright=Abs(x-210)<rng.Next(9,45);
                b.Rect(x,y,rng.Next(1,11),1,bright?0xF8AB80:rng.Next(2)==0?0xA86C79:0x80586E);
            }
        }
        for(int ship=0;ship<3;ship++){
            int x=new[]{144,427,475}[ship],y=new[]{211,203,217}[ship],s=ship==1?1:2;
            int c=ship==1?0x755069:0x553E58;
            b.Rect(x,y-12*s,1,12*s,c);
            for(int j=0;j<8*s;j++)b.Rect(x-5*s+R(2*Sin(j*.43)),y-10*s+j,9*s,1,c);
            for(int j=0;j<3*s;j++)b.Rect(x-9*s+2*j,y+j,19*s-4*j,1,c);
            Line(b,x-9*s,y,x-11*s,y-2*s,c);Line(b,x+10*s,y,x+12*s,y-2*s,c);
            for(int j=0;j<4;j++)b.Rect(x-5*s+rng.Next(8),y+4*s+j*2,7*s,1,0x865B70);
        }
    }
    static void Block(Canvas b,int x,int y,int w,int h,int seed){
        int[] stones={0x493949,0x52404C,0x604951,0x715458,0x82605B};
        int i=(int)(Hash(seed,y)*4);
        b.Rect(x,y,w,h,0x2B2534);
        b.Rect(x+1,y+1,w-2,h-2,stones[i]);
        b.Rect(x+2,y,w-4,1,stones[i+1]);
        b.Rect(x+1,y+2,1,h-4,stones[i+1]);
        b.Rect(x+2,y+h-2,w-3,1,0x3F3240);
        if(i>1)b.Rect(x+3,y+1,w/2,1,stones[i+1]);
        if(w>11)b.Rect(x+w-6,y+3,3,1,stones[Math.Max(0,i-1)]);
    }
    static void Ruin(Canvas b,int x,int y){
        // Worn voussoirs and keystone above paired masonry piers.
        for(int j=-53;j<=0;j++)for(int i=-52;i<=52;i++){
            double r=Math.Sqrt(i*i+j*j),a=Math.Atan2(-j,i)*13/PI;
            if(r<35||r>51)continue;
            int c=(a%1<.09||r<36||r>50)?0x362836:
                r>48?0x9F7464:r<40?0x493644:new[]{0x785758,0x5D4550,0x6D5051}[(int)a%3];
            b.Dot(x+i,y+j,c);
        }
        Block(b,x-6,y-54,13,19,5);
        for(int side=-1;side<=1;side+=2){
            int u=x+43*side;
            for(int j=0;j<Deck-y;j+=8)Block(b,u-9,y+j,19,8,u+j);
            Block(b,u-13,y-4,27,7,u);Block(b,u-12,y+3,25,4,u);
            Block(b,u-11,Deck-18,23,8,u);Block(b,u-15,Deck-10,31,10,u);
        }
        for(int i=-35;i<=35;i+=12)Block(b,x+i-4,y-51+R(i*i*.01),12,7,i);
        for(int j=0;j<51;j++){
            int w=13+(j%8<2?1:0);
            b.Rect(x-w/2,y-32+j,w,1,j%8<2?0x742039:0x982536);
        }
        for(int i=-6;i<=6;i++)b.Rect(x+i,y+19,1,8-Math.Abs(i),0x742039);
        for(int i=0;i<4;i++){Line(b,x-i,y-15+i,x,y-12+i,0xDE9752);Line(b,x+i,y-15+i,x,y-12+i,0xDE9752);}
        b.Rect(x-28,y-33,57,2,0x392938);
    }
    static void Stage(Canvas b){
        Sky(b);
        var rng=new Random(391);
        for(int i=0;i<28;i++){
            int x=i%2==0?rng.Next(132):640-rng.Next(122),h=rng.Next(24,112);
            for(int j=0;j<h;j++){
                int r=R(1+j*.079+2*Hash(j,x));
                b.Rect(x-r,Deck-h+j,2*r,1,0x392E42);
                b.Rect(x-r,Deck-h+j,r/2,1,0x514050);
            }
        }
        Ruin(b,67,154);Ruin(b,577,136);
        for(int i=0;i<78;i++){
            int x=i%2==0?rng.Next(157):640-rng.Next(157),y=225+rng.Next(17);
            Oval(b,x,y,rng.Next(4,16),rng.Next(3,14),0x302939);
            for(int j=0;j<12;j++)b.Rect(x+rng.Next(-10,10),y-rng.Next(5,14),rng.Next(1,5),2,j%3==1?0x746044:0x50433C);
        }
        for(int side=0;side<2;side++){
            int x=side==0?175:460;
            Block(b,x-15,235,30,8,x);Block(b,x-9,223,18,12,x);
            for(int j=0;j<8;j++)b.Rect(x-12+j,216+j,25-j*2,1,j<2?0x9E6943:0x382A39);
            b.Rect(x-10,219,21,1,0x835037);
        }
        for(int x=-11;x<640;){
            int w=rng.Next(15,33);
            Block(b,x,Deck+1,w,11,x);
            b.Rect(x+1,Deck+1,w-2,1,0xB1836A);
            b.Rect(x+3,Deck+2,w/2,1,0x886359);
            x+=w;
        }
        for(int i=0;i<210;i++){
            int x=i%2==0?rng.Next(159):640-rng.Next(155);
            Line(b,x,243,x+rng.Next(-4,4),rng.Next(235,243),i%3==0?0x8D713E:0x473A35);
        }
    }
    static Canvas Game(Canvas stage,int n){
        Canvas b=new Canvas(640,360);
        Array.Copy(stage.data,b.data,stage.data.Length);
        double t=2*PI*n/48;
        foreach(int x in new[]{175,460}){
            for(int j=0;j<18;j++){
                int k=x+R((1+.22*j)*Sin(4*t+j*.4+x)+.13*j);
                int r=R((18-j)*(.35+.12*Sin(9*t+j*.7+x)));
                b.Rect(k-r,215-j,2*r+1,1,0xEB572E);
                if(r>0)b.Rect(k-r+1,215-j,r*2-1,1,0xFF9933);
                if(j<10)b.Rect(k-r/2,215-j,r+1,1,0xFFF4C8);
            }
            for(int i=0;i<6;i++)b.Dot(x+R(5*Sin(i+5*t)),207-(i*7+n)%24,0xFF9933);
        }
        int heroX=260+4*Math.Min(16,Math.Max(0,n-15));
        b.Rect(heroX-14,Deck+1,33,1,0x452F3E);
        b.Blit(frames[n/16,n%16],heroX-PivotX,Deck-Ground);
        for(int j=0;j<360-Water;j++){
            double depth=j/106.0;
            int dx=R((.75+depth*3.5)*Sin(j*.47+3*t)+1.4*Sin(j*1.4-2*t));
            int row=Water-1-j+R(depth*1.8*Sin(j*.7-3*t));
            for(int x=0;x<640;x++){
                int sx=(x+dx+640)%640;
                int c=b.data[row*640+sx];
                b.Dot(x,Water+j,Mix(c,0x32273D,.4+.11*(j/33)));
            }
            if(j%2==0){
                for(int i=0;i<9;i++){
                    int x=(int)(Hash(j,i)*640)+R(4*Sin(t*2+i));
                    b.Rect(x,Water+j,1+R(7*Hash(i,j+77)),1,i%5==0?0xB18C90:0x68516A);
                }
            }
        }
        return b;
    }

    // GIF89a. Reserve exact character and type colours before quantizing
    // scenery. Delta pixels reuse the previous frame (disposal method 1).
    class Palette {
        public List<int> colors=new List<int>{0};
        Dictionary<int,byte> index=new Dictionary<int,byte>();
        public byte Id(int c){
            byte id;
            if(index.TryGetValue(c,out id))return id;
            if(colors.Count<256){id=(byte)colors.Count;colors.Add(c);}
            else{
                int best=int.MaxValue;
                for(int i=1;i<256;i++){
                    int a=colors[i],r=(c>>16)-(a>>16),g=(c>>8&255)-(a>>8&255),b=(c&255)-(a&255);
                    int dist=r*r+2*g*g+b*b;
                    if(dist<best){best=dist;id=(byte)i;}
                }
            }
            index[c]=id;return id;
        }
        public Palette(Canvas first,bool game){
            foreach(Cell frame in frames)foreach(int c in frame.data)if(c!=0)Id(c);
            if(game){
                foreach(int c in new[]{0xEB572E,0xFFE2A5,0xFFF1BF,0xFF9933,0xFFF4C8})Id(c);
                foreach(Cell frame in frames)foreach(int c in frame.data)
                    if(c!=0&&((c>>16)>178))Id(Mix(c,0x32273D,.51));
            }
            var hist=new Dictionary<int,int>();
            foreach(int c in first.data){int count;hist.TryGetValue(c,out count);hist[c]=count+1;}
            var keys=new List<int>(hist.Keys);
            keys.Sort(delegate(int a,int b){int d=hist[b]-hist[a];return d!=0?d:a.CompareTo(b);});
            foreach(int c in keys)Id(c);
            while(colors.Count<256)colors.Add(Slate);
        }
    }
    // Open-addressed prefix + symbol table, reset on the GIF 12-bit limit.
    sealed class Encoder {
        readonly int[] keys=new int[8192],codes=new int[8192];
        int bits,buffer,count;
        List<byte> bytes=new List<byte>();
        void Put(int value){
            buffer|=value<<count;count+=bits;
            while(count>=8){bytes.Add((byte)buffer);buffer>>=8;count-=8;}
        }
        void Clear(){
            Put(256);bits=9;Array.Clear(keys,0,keys.Length);
        }
        public void Write(BinaryWriter g,byte[] data){
            bytes.Clear();bits=9;buffer=count=0;Clear();
            int prefix=data[0],next=258;
            for(int i=1;i<data.Length;i++){
                int c=data[i],key=(prefix<<8)+c+1;
                int j=unchecked((int)(((uint)key*2654435761u)>>19));
                while(keys[j]!=0&&keys[j]!=key)j=(j+1)&8191;
                if(keys[j]!=0){prefix=codes[j];continue;}
                Put(prefix);
                if(next==(1<<bits)&&bits<12)bits++;
                if(next<4096){keys[j]=key;codes[j]=next++;}
                else{Clear();next=258;}
                prefix=c;
            }
            Put(prefix);
            if(next==(1<<bits)&&bits<12)bits++;
            Put(257);
            if(count>0)bytes.Add((byte)buffer);
            byte[] a=bytes.ToArray();
            for(int i=0;i<a.Length;i+=255){
                int k=Math.Min(255,a.Length-i);g.Write((byte)k);g.Write(a,i,k);
            }
            g.Write((byte)0);
        }
    }
    static void Gif(string path,int zoom,Func<int,Canvas> draw){
        Canvas first=draw(0);
        int w=first.w*zoom,h=first.h*zoom;
        Palette pal=new Palette(first,zoom==2);
        Encoder encoder=new Encoder();
        byte[] pixels=new byte[w*h],prev=new byte[first.data.Length];
        using(var g=new BinaryWriter(File.Create(path))){
            g.Write(Encoding.ASCII.GetBytes("GIF89a"));g.Write((ushort)w);g.Write((ushort)h);
            g.Write(new byte[]{247,0,0});
            foreach(int c in pal.colors){g.Write((byte)(c>>16));g.Write((byte)(c>>8));g.Write((byte)c);}
            g.Write(new byte[]{33,255,11});g.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            g.Write(new byte[]{3,1,0,0,0});
            for(int i=0;i<48;i++){
                Canvas b=i==0?first:draw(i);
                for(int y=0;y<b.h;y++){
                    int start=y*w*zoom;
                    for(int x=0;x<b.w;x++){
                        int k=y*b.w+x;
                        byte c=pal.Id(b.data[k]),v=prev[k]==c?(byte)0:c;
                        prev[k]=c;
                        for(int r=0;r<zoom;r++)pixels[start+x*zoom+r]=v;
                    }
                    for(int j=1;j<zoom;j++)Array.Copy(pixels,start,pixels,start+j*w,w);
                }
                g.Write(new byte[]{33,249,4,5,6,0,0,0,44,0,0,0,0});
                g.Write((ushort)w);g.Write((ushort)h);g.Write(new byte[]{0,8});
                encoder.Write(g,pixels);
            }
            g.Write((byte)59);
        }
        using(Image im=Image.FromFile(path)){
            Check(im.Width==w&&im.Height==h&&im.GetFrameCount(FrameDimension.Time)==48,"GIF dimensions/count");
            byte[] delays=im.GetPropertyItem(0x5100).Value;
            for(int i=0;i<48;i++)Check(BitConverter.ToInt32(delays,i*4)==6,"GIF timing");
            Console.WriteLine("{0} | {1}x{2} | 48 x 60ms",Path.GetFileName(path),w,h);
        }
    }
    static void Previews(string docs){
        Gif(Path.Combine(docs,"kingdom_hero16_studio_v1.gif"),4,Studio);
        Canvas stage=new Canvas(640,360);Stage(stage);
        Gif(Path.Combine(docs,"kingdom_hero16_ingame_v1.gif"),2,delegate(int n){return Game(stage,n);});
    }
}
