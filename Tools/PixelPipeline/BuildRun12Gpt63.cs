using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

// Native-pixel animation. Compile with Windows PowerShell and System.Drawing.
// All positions are in the 216 x 144 cell, including the inclusive sole line.
public static class BuildRun12Gpt63
{
    const int W=216,H=144, Ground=136;
    const double D=Math.PI/180;
    const int Ink=0x080811;
    static readonly int[] Steel={
        Ink,0x10111c,0x1b1c29,0x2a2e3c,0x41495a,0x566477,
        0x728393,0x92a4b1,0xb1c2ce,0xd4e2e9,0xf6fbff
    };
    static readonly int[] Leather={0x0f090f,0x211419,0x331d1c,0x492a24,0x663b2e,0x966047,0xd39362};
    static readonly int[] Wine={
        0x1d0613,0x330817,0x4b0a1c,0x650d21,0x811125,0x9c182b,0xb72032,0xd13741
    };
    const byte Cape=1, Torso=2, Crest=3, Foot=4, Rod=5;
    static int R(double n){return (int)Math.Floor(n+.5);}
    static int Clamp(int i,int lo,int hi){return i<lo?lo:i>hi?hi:i;}
    static double Sq(double n){return n*n;}
    static readonly int[] dim={0,1,1,2,2,3,3,4,5,6,7};
    static int SteelIndex(int n,bool far){
        return Steel[far ? dim[n] : n];
    }
    sealed class Cell {
        public int[,] rgb=new int[W,H];
        public int handX,handY,pelvisX,pelvisY;
        public byte[,] part=new byte[W,H];
        public void P(int x,int y,int c,byte k=0){
            if(x<0||x>=W||y<0||y>=H)throw new Exception("Outside canvas "+x+" "+y);
            rgb[x,y]=c; part[x,y]=k;
        }
        public void Outline(byte k,int c){
            for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){
                if(part[x,y]==k)continue;
                if(part[x-1,y]==k||part[x+1,y]==k||part[x,y-1]==k||part[x,y+1]==k)P(x,y,c);
            }
        }
        // Close only completely enclosed small gaps at plate joins.
        public void Seal(){
            bool[,] done=new bool[W,H];
            int[] offsets={-1,1,W,-W};
            for(int i=0;i<W*H;i++){
                if(rgb[i%W,i/W]!=0||done[i%W,i/W])continue;
                var area=new List<int>();area.Add(i);done[i%W,i/W]=true;
                for(int j=0;j<area.Count;j++){
                    int u=area[j];
                    foreach(int step in offsets){
                        int v=u+step;
                        if(v<0||v>=W*H||Math.Abs(v%W-u%W)>1||done[v%W,v/W]||rgb[v%W,v/W]!=0)continue;
                        area.Add(v);done[v%W,v/W]=true;
                    }
                }
                if(area.Count<=5)foreach(int v in area)P(v%W,v/W,v%W>135?Wine[1]:Ink);
            }
        }
        public void CopyTo(Bitmap b,int ox,int oy){
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)
                if(rgb[x,y]!=0)b.SetPixel(ox+x,oy+y,Color.FromArgb(rgb[x,y]|unchecked((int)0xff000000)));
        }
    }
    // Hand-pixelled plates. Each scanline runs from the shadow side to the lit edge.
    // A dot leaves the backing layer untouched. Lowercase letters are leather.
    static readonly string[] thigh={
        ".011111110.","01122223310","01232234420","0bccbcbba10","01222233410",
        "01122344520","01122345530","01122345530",".0123456640",".0bccdccc0.",
        ".012223431.",".012345671.",".012457871.","..03467750.","..02345420.",
        "..01122310.","..0bcccba..","..0111220..","...01110..."
    };
    static readonly string[] shin={
        "..011110.",".01222210",".0bbccc10","012344560","012456870","013568980",
        "013678A90","013578980","013467870",".02356870",".02357860",".02457860",
        ".02457850",".01347850",".01236840",".0bcdcca.",".01467630",".01245420","..011110."
    };
    static readonly string[] knee={
        "...0000..","..0357710",".01578A80","012679A70","012457860","001234530",
        ".0134650.","..01220..","...000..."
    };
    static readonly string[] boot={
        "..00000........","..023430.......","0bccdc310......","0bdcb26850.....",
        "0bcc0149A720...","0bcb0236898640.","0abb01245788760","000000111222300"
    };
    static readonly string[] bicep={
        ".01112210.","0124567510","0136789840","0123344530","0111112330",
        "0135578740","0246889640","0133465420",".01111220.",".0bcccb10.",".01234210."
    };
    static readonly string[] vambrace={
        ".0112220.", "014567640","013455650","012246870","012458A90",
        "012458A90","012457980",".02467850",".01357640","..012220.","..0bcba.."
    };
    static readonly string[] glove={
        "..00000..",".0258850.","01489A860","024778950","012553430","001231210",".0110200.","..0000..."
    };
    static readonly string[] frontGrip={
        "..00000..",".0467570.","022218540","025871430","057686310","035654210",".0123310.","..00000.."
    };
    static int Paint(char ch,bool far){
        if(ch>='a')return Leather[ch-'a'];
        return SteelIndex(ch=='A'?10:ch-'0',far);
    }
    static void Stamp(Cell b,string[] map,int cx,int cy,bool far,byte k=0){
        for(int j=0;j<map.Length;j++)for(int i=0;i<map[j].Length;i++)
            if(map[j][i]!='.')b.P(cx+i-map[j].Length/2,cy+j-map.Length/2,Paint(map[j][i],far),k);
    }
    // Inverse sample in local limb coordinates. No resampling of a rendered frame.
    static void Segment(Cell b,string[] map,int x0,int y0,int x1,int y1,bool far){
        double dx=x1-x0,dy=y1-y0,len=Math.Sqrt(dx*dx+dy*dy);
        for(int y=Math.Min(y0,y1)-6;y<=Math.Max(y0,y1)+6;y++)
        for(int x=Math.Min(x0,x1)-6;x<=Math.Max(x0,x1)+6;x++){
            double u=((x-x0)*dx+(y-y0)*dy)/(len*len);
            if(u<0||u>1)continue;
            string row=map[R(u*(map.Length-1))];
            int i=R(((x-x0)*dy-(y-y0)*dx)/len+(row.Length-1)*.5);
            if(i>=0&&i<row.Length&&row[i]!='.')b.P(x,y,Paint(row[i],far));
        }
    }

    // Heel strike, load, pass, heel lift, toe off, low flight, fold, drive, reach.
    // Coordinates of knee and ankle are relative to the pelvis in X. The first
    // five ankle heights are solved against the actual rotated boot silhouette.
    static readonly int[] bob={40,42,42,40,38,38};
    static readonly int[] kx={14,14,8,0,-8,-13,-13,-4,9,17,21,20};
    static readonly int[] ky={17,17,20,21,20,18,18,20,18,12,10,13};
    static readonly int[] ax={19,9,-1,-12,-23,-30,-33,-25,-12,2,16,25};
    static readonly int[] ay={0,0,0,0,0,0,115,110,110,117,121,126};
    static readonly int[] roll={-9,0,0,16,37,52,62,65,56,33,3,-15};
    static void Leg(Cell b,int f,int hx,int hy,bool far){
        int x=hx+ax[f],nx=hx+kx[f],ny=hy+ky[f];
        double co=Math.Cos(roll[f]*D),si=Math.Sin(roll[f]*D);
        int bottom=-20;
        List<int[]> pixels=new List<int[]>();
        for(int j=-12;j<=13;j++)for(int i=-12;i<=13;i++){
            int col=R(3+i*co+j*si),row=R(2+j*co-i*si);
            if(row<0||row>=boot.Length||col<0||col>=boot[row].Length)continue;
            char ch=boot[row][col];if(ch=='.')continue;
            pixels.Add(new[]{i,j,Paint(ch,far)});bottom=Math.Max(bottom,j);
        }
        int y=f<6?Ground-(f==5?2:0)-bottom:ay[f];
        Segment(b,thigh,hx,hy,nx,ny,far);
        Segment(b,shin,nx,ny,x,y,far);
        Stamp(b,knee,nx,ny,far);
        foreach(int[] p in pixels)b.P(x+p[0],y+p[1],p[2],Foot);
    }

    // The two sides of the skirt follow the two thighs with one frame of drag.
    static void Skirt(Cell b,int px,int py,int f){
        string[] tab={"011110","0cddc0","0dedc0","0dedc0","0cddc0","0cddc0",
                      "0cddc0","0cdec0","0cded0","0cfec0",".0cb0.",".0000."};
        double swing=Math.Cos((f-1)*30*D);
        for(int i=3;i>=-2;i--){
            int x=px+i*4-2, y=py+1;
            double fan=(i-.35)*2.6-2.4;
            int dx=R(fan+2.8*swing*(i<=0?1:-1));
            int lift=R(.038*dx*dx+.6*Math.Abs(i-0.5));
            Segment(b,tab,x,y-1,x+dx,y+15-lift,false);
        }
        Stamp(b,new[]{"..0000000000000000000..",".012223334434434455510.","01345677786554445564210",
            "00112221222212334432100","0bcccddddddedddedddcba0","0bcbccbbcbbdfedbcbcbba0",
            ".0000000000bbcb0000000."},px+1,py,false);
        Stamp(b,new[]{"..0011122220",".01346786520","013568A9750.","0012344420..","..0000000..."},px-5,py+3,false);
    }

    // The fold travels down the cloth in material space. The lower hem follows
    // later and turns back on itself at the trailing edge.
    static void Mantle(Cell b,double t,int sy,int sx){
        for(int x=2;x<=sx;x++){
            double u=(sx-x)/(double)(sx-5);
            double w=2*t-6.0*u+.42, drift=t-4*u-.7;
            double a=Math.Sin(w),d=Math.Sin(drift);
            double top=sy+1+14*(1-Math.Exp(-3.9*u))+u*(7.8*a+4.0*d)+1.1*Math.Sin(w-1)*u;
            double depth=14+15*Math.Sin(2.21*u)+2*u*Math.Cos(w-.6)+2*d*u
                +3.7*u*Math.Sin(w-1.45);
            double fold=.21+.102*Math.Sin(5.3*u-2*t+.3)+.055*d;
            double lip=fold+.24+.052*Math.Sin(w+1);
            double ridge=lip+.18+.082*Math.Sin(w-2.2);
            for(int y=R(top);y<=R(top+depth);y++){
                double v=(y-top)/depth;
                double wind=Math.Cos(2*t-5.9)+.5*Math.Sin(t+.8);
                double end=4.7+1.1*Math.Sin(t+.5)+17*v-1.8*Math.Sin(v*6.1+.1)
                    +wind*(1+4*v)+2.35*Math.Sin(v*11.5-1)*Math.Sin(Math.PI*v);
                if(x<Math.Max(2,R(end)))continue;
                int c=2;
                double shade=Math.Sin(w+.4)+.45*d;
                if(v<fold){
                    c=v>fold*(.75+.34*shade)?4:5;
                    if(v<fold*(.34+.42*shade))c=6;
                    if(y==R(top)&&shade>.88)c=7;
                    if(v<fold*.23&&u<.36)c=6;
                }else if(v<lip){
                    c=(v<fold+.065||u<.18)?1:2;
                    if(v>lip-.052&&shade<-.2)c=3;
                }else if(v<ridge){
                    c=v<lip+(ridge-lip)*(.42-.53*shade)?4:3;
                    if(v<lip-.022-.059*shade)c=5;
                }else{
                    c=v<ridge+.08?2:1;
                    if(v>ridge+.115&&v<.95+.035*d)c=3;
                    if(v>ridge+.082&&v<ridge+.128-.048*shade)c=4;
                    if(v>.945)c=2;
                }
                if(u<.36&&v>.04+u*1.05&&v<.18+u*.66)c=1;
                if(u>.13&&u<.55&&v>lip-.07*Math.Sin((u-.13)*7.48)&&v<lip)c=4;
                if(u<.22&&v>.21+u*1.2)c=Math.Max(1,c-1);
                if(u>.76&&x<=R(end)+1&&v>.26)c=Math.Max(1,c-1);
                b.P(x,y,Wine[c],Cape);
            }
        }
        b.Outline(Cape,0x1c0815);
    }
    static int Sample(Color p){
        if(p.R>165&&p.G>90&&p.B<110)return p.G>=150?0xfab968:0xcc7637;
        if(p.R>p.B*1.25&&p.R>28)return Wine[Clamp(R((p.R-27)/26.0),0,7)];
        return Steel[Clamp(R((p.B-10)/24.0),0,10)];
    }
    // Masks are in the coordinate system of the original 232px F01. Preserve
    // the helmet at 1:1. The collar and segmented cuirass turn under the head.
    static void Body(Cell b,Bitmap src,int dx,int dy,int twist){
        int[] right={96,96,96,96,96,96,96,96,95,95,94,93,92,91,91,90,90,89,89,88,88,88,89,89};
        for(int j=0;j<=24;j++){
            int y=65+j, left=77-j/3;
            int edge=j==24?88:right[j];
            int offset=dx+R(twist*(1-j/24.0)+1.5*j/24.0);
            for(int x=left;x<=edge;x++){
                int c=Steel[1];
                if(x>=(j<10?85:81)&&y<88){
                    Color p=src.GetPixel(x,y);
                    if(p.A>0)c=Sample(p);
                    if(y<72&&p.R>165&&p.G>90&&p.B<110)c=Wine[3];
                }else if(j>=11&&x>left+1){
                    c=Steel[new int[]{2,3,4,5}[(y-76+(82-x)/4)%4]];
                }
                if(x==left||x==edge)c=Ink;
                b.P(x+offset,y+dy,c,Torso);
            }
        }
        for(int y=41;y<=66;y++)for(int x=77;x<=105;x++){
            Color p=src.GetPixel(x,y);
            if(p.A<128||y>=61&&x<79)continue;
            int col=Sample(p);
            if(y>=56&&y<=61&&x>=96&&x<=98)col=0x04040a;
            b.P(x+dx,y+dy,col,y<50?Crest:Torso);
        }
        // Independent pauldrons obscure the upper arm socket and collar seam.
    }
    static void Shoulder(Cell b,Bitmap src,int dx,int dy){
        int[] left={81,79,78,77,77,77,76,76,76,76,78,81,83,84};
        int[] right={87,88,89,90,91,91,92,92,92,92,92,91,89,87};
        for(int j=0;j<left.Length;j++)for(int x=left[j];x<=right[j];x++){
            int y=61+j;Color p=src.GetPixel(x,y);
            if(p.A>0)b.P(x+dx,y+dy,Sample(p),Torso);
        }
    }
    static readonly string[] spearhead={
        "...................0000",
        ".............0000009A60",
        ".......00000089AAAA730.",
        "....000689AAAAA97630...",
        ".00056999876544420.....",
        "0243233456666530.......",
        ".0001111222200.........",
        "....00000000..........."
    };
    static void Staff(Cell b,int grip,int level,double slope,int f,int fx){
        int tip=grip+119,tail=grip-62;
        for(int x=tail;x<=tip-16;x++){
            int y=level-R((x-grip)*slope);
            int tone=x<tail+7?1:x<grip-6?2:3;
            b.P(x,y-2,Ink,Rod);b.P(x,y-1,Leather[tone+1],Rod);
            b.P(x,y,Leather[tone],Rod);b.P(x,y+1,0x190f15,Rod);b.P(x,y+2,Ink,Rod);
        }
        Stamp(b,new[]{".....0000","...005870",".0069A530","036654310","00111100.","..0000..."},tail+2,level-R((tail+2-grip)*slope),false);
        int bx=tip-21,by=level-R((bx-grip)*slope);
        Stamp(b,spearhead,tip-11,by-1,false);
        for(int j=-3;j<=0;j++){
            int y=level-R((bx+j-grip)*slope);
            for(int i=-1;i<=1;i++)b.P(bx+j,y+i,Steel[j==-2?2:5-i]);
        }
        int tx=bx-5,ty=level-R((tx-grip)*slope);
        double flutter=Math.Sin(f*60*D-.8);
        int prev=tx;
        for(int j=0;j<12;j++){
            int x=tx-R(j*(.53+.22*flutter)+1.25*Math.Sin(j*.45+f*60*D)*j/11.0);
            int y=ty+1+j;
            for(int n=Math.Min(x,prev);n<=Math.Max(x,prev);n++)
                b.P(n,y,Wine[j<6?4:2]);
            if(j<9){b.P(x-1,y,Wine[0]);b.P(x+1,y,Wine[2]);}
            prev=x;
            if(j<8){
                int lx=tx-1-j,ly=ty+1+R(j*(.75+.19*flutter));
                b.P(lx,ly+1,Wine[1]);b.P(lx,ly,Wine[j<4?5:3]);
            }
        }
        for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++)
            b.P(tx+i,ty+j-R(i*slope),Wine[j==-2?2:j==-1?5:j<1?3:1]);
        Stamp(b,frontGrip,fx,level-R((fx-grip)*slope),false);
        Stamp(b,glove,grip,level,false);
    }
    static double Angle(int f){return 13.4+1.68*Math.Sin(f*30*D-.4)+.71*Math.Sin(f*60*D-1.2);}
    static Cell Draw(Bitmap src,int f){
        Cell b=new Cell();
        double t=f*30*D, swing=-Math.Cos(t-.20);
        int dy=bob[f%6]-41,dx=-11+R(.65*Math.Sin(t*2+.2));
        int hx=70,hy=93+dy;
        int twist=R(1.4*swing);
        int sx=84+dx+twist,sy=68+dy+R(.65*Math.Sin(t));
        int hand=73+R(4.8*swing),hY=89+dy+R(1.2*Math.Sin(t-.7)-.8*Math.Cos(2*t));
        int fx=hand+34, fy=hY-R(34*Math.Tan(Angle(f)*D));
        int ex=sx-10+R(2*swing),ey=78+dy+R(.9*Math.Sin(t));
        b.handX=hand;b.handY=hY;b.pelvisX=hx;b.pelvisY=hy;
        Mantle(b,t,sy-6,sx);
        Leg(b,(f+6)%12,hx,hy,true);
        Leg(b,f,hx,hy,false);
        Segment(b,bicep,81+twist,70+dy,93+twist,82+dy,true);
        Stamp(b,new[]{"..01123310.",".0145665410","01235454310","01234333110",".011222110."},84,72+dy,true);
        Segment(b,vambrace,93+twist,82+dy,fx,fy,true);
        Stamp(b,new[]{"..00000.",".0135650","01246740","00123420",".011110.","..0000.."},93+twist,82+dy,true);
        Body(b,src,dx,dy,-twist);
        Skirt(b,hx,hy,f);
        Segment(b,bicep,sx,sy,ex,ey,false);
        Shoulder(b,src,sx-84,sy-68);
        int brooch=sx+8;
        for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
            b.P(brooch+i,sy+1+j,Math.Abs(i)+Math.Abs(j)==2?0x783420:j==1?0xb6552c:i==0?0xffc16a:0xdb803e,Torso);
        Segment(b,vambrace,ex,ey,hand,hY,false);
        Stamp(b,new[]{"..0000..",".0367620","02587530","03663210","0254210.",".01110.."},ex,ey,false);
        Staff(b,hand,hY,Math.Tan(Angle(f)*D),f,fx);
        b.Seal();
        return b;
    }

    static Bitmap Strip(Cell[] frames){
        Bitmap b=new Bitmap(W*24,H*2);
        for(int i=0;i<12;i++)for(int x=0;x<W;x++)for(int y=0;y<H;y++){
            int c=frames[i].rgb[x,y];
            if(c==0)c=x==0||y==0||y==H-1?0x465164:y==Ground?0x3abc67:(Ground-y)%20==0?0x827644:0x222737;
            for(int a=0;a<2;a++)for(int z=0;z<2;z++)
                b.SetPixel((i*W+x)*2+a,y*2+z,Color.FromArgb(c|unchecked((int)0xff000000)));
        }
        return b;
    }
    // Both 2x panels share the same exact palette. The lower flagstone pattern
    // repeats every 60 source pixels so the 5 px/frame translation also loops.
    static int Backdrop(int x,int y,int shift){
        if(y<137)return y==136?0x455061:0x272d40;
        int u=(x+shift)%60;
        if(y==137)return (u==3||u==28||u==45)?0x1b1c29:0x717987;
        if(y==138)return (u==3||u==28||u==45)?0x1b1c29:0x40485b;
        if(y==139&&u%15<5)return 0x343d50;
        if(y==141&&(u==6||u==7||u==17||u==49))return 0x394056;
        return 0x1e2230;
    }
    static void Gif(Cell[] frames,string path){
        int w=W*2,h=H*4+4;
        Dictionary<int,byte> index=new Dictionary<int,byte>();
        List<int> colors=new List<int>();
        List<byte[]> rasters=new List<byte[]>();
        for(int f=0;f<12;f++){
            byte[] data=new byte[w*h];
            for(int y=0;y<h/2;y++)for(int x=0;x<W;x++){
                int py=y<H?y:y-H-2;
                int c=py<0?Ink:frames[f].rgb[x,py];
                if(c==0)c=Backdrop(x,py,y<H?0:5*f);
                if(!index.ContainsKey(c)){index.Add(c,checked((byte)colors.Count));colors.Add(c);}
                int n=2*(y*w+x);
                data[n]=data[n+1]=data[n+w]=data[n+w+1]=index[c];
            }
            rasters.Add(data);
        }
        using(BinaryWriter g=new BinaryWriter(File.Create(path))){
            g.Write(System.Text.Encoding.ASCII.GetBytes("GIF89a"));g.Write((ushort)w);g.Write((ushort)h);
            g.Write(new byte[]{247,0,0});
            for(int i=0;i<256;i++){
                int c=i<colors.Count?colors[i]:0;
                g.Write((byte)(c>>16));g.Write((byte)(c>>8));g.Write((byte)c);
            }
            g.Write(new byte[]{33,255,11});
            g.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));g.Write(new byte[]{3,1,0,0,0});
            foreach(byte[] data in rasters){
                g.Write(new byte[]{33,249,4,4,6,0,0,0,44,0,0,0,0});
                g.Write((ushort)w);g.Write((ushort)h);g.Write(new byte[]{0,8});
                // Reset before the dictionary would require 10-bit codes.
                List<byte> bytes=new List<byte>();int bits=0,buffer=0;
                Action<int> put=delegate(int code){
                    buffer|=code<<bits;bits+=9;
                    while(bits>=8){bytes.Add((byte)buffer);buffer>>=8;bits-=8;}
                };
                var dict=new Dictionary<int,int>();int start=data[0];put(256);
                for(int i=1;i<data.Length;i++){
                    int k=(start<<8)+data[i],v;
                    if(dict.TryGetValue(k,out v)){start=v;continue;}
                    put(start);dict.Add(k,258+dict.Count);start=data[i];
                    if(dict.Count==250){put(256);dict.Clear();}
                }
                put(start);put(257);if(bits>0)bytes.Add((byte)buffer);
                byte[] a=bytes.ToArray();
                for(int i=0;i<a.Length;i+=255){
                    int count=Math.Min(255,a.Length-i);g.Write((byte)count);g.Write(a,i,count);
                }
                g.Write((byte)0);
            }
            g.Write((byte)59);
        }
    }
    static void Require(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
    static void Audit(Cell[] frames,string dir,string sheet,string gif){
        int lo=H,hi=0;
        var unique=new HashSet<string>();
        using(Bitmap ruler=new Bitmap(Path.Combine(dir,"preview_run12_gpt63_strip.png"))){
            Require(ruler.Width==5184&&ruler.Height==288,"Ruler format");
            for(int x=1;x<W*12;x++){
                if(x%W==0)continue;
                for(int y=Ground;y>0;y-=20){
                    int c=frames[x/W].rgb[x%W,y];
                    if(c==0)c=y==Ground?0x3abc67:0x827644;
                    Require((ruler.GetPixel(2*x,2*y).ToArgb()&0xffffff)==c,"Ruler");
                }
            }
        }
        using(Bitmap atlas=new Bitmap(sheet)){
            Require(atlas.Width==864&&atlas.Height==432,"Sheet");
            Console.WriteLine("Frame    size    crestTopY bootBotY torsoXY    tailY  helmetX  shaft  lean");
            for(int i=0;i<12;i++)using(Bitmap b=new Bitmap(Path.Combine(dir,"F"+(i+1).ToString("D2")+".png"))){
                Require(b.Width==W&&b.Height==H&&b.PixelFormat==PixelFormat.Format32bppArgb,"Format");
                int top=H,sole=0,tx=0,ty=0,n=0,tail=H,hl=W,hr=0;
                Cell m=frames[i];
                string file=Path.Combine(dir,"F"+(i+1).ToString("D2")+".png");
                Require(unique.Add(Convert.ToBase64String(File.ReadAllBytes(file))),"Repeated frame");
                // Single straight centreline, including both occluded grips.
                for(int x=m.handX-62;x<=m.handX+103;x++){
                    int y=m.handY-R((x-m.handX)*Math.Tan(Angle(i)*D));
                    for(int z=-2;z<=2;z++)Require(b.GetPixel(x,y+z).A==255,"Gap in staff");
                }
                for(int x=0;x<W;x++)for(int y=0;y<H;y++){
                    Color p=b.GetPixel(x,y);
                    Require(p.ToArgb()==atlas.GetPixel((i%4)*W+x,(i/4)*H+y).ToArgb(),"Sheet mismatch");
                    if(p.A==0)continue;
                    Require(p.A==255&&y<=Ground,"Alpha or floor");
                    if(x>=62&&x<=100&&p.R>p.B*1.3)top=Math.Min(top,y);
                    if(m.part[x,y]==Foot)sole=Math.Max(sole,y);
                    if(m.part[x,y]==Torso&&y>=bob[i%6]+24&&y<=bob[i%6]+47){tx+=x;ty+=y;n++;}
                    if(m.part[x,y]==Crest){hl=Math.Min(hl,x);hr=Math.Max(hr,x);}
                    if(m.part[x,y]==Cape&&x==9)tail=Math.Min(y,tail);
                }
                lo=Math.Min(lo,tail);hi=Math.Max(hi,tail);
                double head=.5*(hl+hr);
                // Side-view lean between the pelvis and the centre of the helmet.
                double lean=Math.Atan((head-m.pelvisX)/(m.pelvisY-top-13))/D;
                Require(lean>=15&&lean<=18&&head>=76&&head<=84&&tail<H,"Anchor");
                Require(Angle(i)>=11&&Angle(i)<=16,"Pitch");
                Console.WriteLine("F{0:D2}   {1}x{2}    {3}      {4}    {5:F1},{6:F1}    {7}     {8:F1}   {9:F1}   {10:F1}",
                    i+1,b.Width,b.Height,top,sole,(double)tx/n,(double)ty/n,tail,head,Angle(i),lean);
                Require(top==bob[i%6]&&sole==(i%6==5?134:136),"Pose "+i);
            }
        }
        Console.WriteLine("12 unique RGBA frames, 864x432 sheet, 5184x288 strip, straight shafts: OK");
        Console.WriteLine("Tail Y min={0} max={1} range={2}",lo,hi,hi-lo);
        bool loop=Encoding.ASCII.GetString(File.ReadAllBytes(gif)).Contains("NETSCAPE2.0\u0003\u0001\0\0");
        using(Image im=Image.FromFile(gif)){
            int count=im.GetFrameCount(FrameDimension.Time);
            byte[] delays=im.GetPropertyItem(0x5100).Value;
            Require(count==12&&loop,"GIF frame/loop");
            for(int i=0;i<count;i++){
                Require(BitConverter.ToInt32(delays,i*4)==6,"GIF delay");
                im.SelectActiveFrame(FrameDimension.Time,i);
                Bitmap b=(Bitmap)im;
                for(int x=0;x<W;x++)for(int y=0;y<H;y++){
                    int c=frames[i].rgb[x,y];
                    int a=c==0?Backdrop(x,y,0):c,scroll=c==0?Backdrop(x,y,5*i):c;
                    Require((b.GetPixel(x*2,y*2).ToArgb()&0xffffff)==a&&
                        (b.GetPixel(x*2,y*2+H*2+4).ToArgb()&0xffffff)==scroll,"GIF color");
                }
            }
            Console.WriteLine("GIF {0}x{1} frames={2}, 60ms each, NETSCAPE2.0 infinite={3}",im.Width,im.Height,count,loop);
        }
    }
    public static void Run(string anim){
        string dir=Path.Combine(anim,"Polearm_Run_12f_Gpt63");
        Directory.CreateDirectory(dir);
        string sheet=Path.Combine(dir,"CHAR_Hero_E1_Polearm_Run_12f_Gpt63_Sheet.png");
        string gif=Path.Combine(dir,"preview_run12_gpt63.gif");
        Cell[] frames=new Cell[12];
        using(Bitmap src=new Bitmap(Path.Combine(anim,"Polearm_Run_12f","F01.png")))
        using(Bitmap atlas=new Bitmap(W*4,H*3)){
            for(int i=0;i<12;i++){
                frames[i]=Draw(src,i);
                using(Bitmap b=new Bitmap(W,H)){
                    frames[i].CopyTo(b,0,0);
                    b.Save(Path.Combine(dir,"F"+(i+1).ToString("D2")+".png"),ImageFormat.Png);
                }
                frames[i].CopyTo(atlas,(i%4)*W,(i/4)*H);
            }
            atlas.Save(sheet,ImageFormat.Png);
        }
        using(Bitmap strip=Strip(frames))strip.Save(Path.Combine(dir,"preview_run12_gpt63_strip.png"),ImageFormat.Png);
        Gif(frames,gif);
        Audit(frames,dir,sheet,gif);
    }
}
