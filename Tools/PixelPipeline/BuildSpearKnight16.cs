using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Text;
using Canvas = BuildKingdomHero16.Canvas;

public static class BuildSpearKnight16 {
    const int W=144,H=96,PivotX=56,Ground=88,PPU=16;
    const double D=Math.PI/180,Tau=2*Math.PI;
    const int Ink=0x1E1524,Gold=0xD9B472,White=0xFFFCE0;
    static readonly string[] Names={"Idle","Run","Slash","Jump","DashAttack","JumpAttack","CallVolley"};
    static readonly Cell[,] frames=new Cell[7,16];
    static int R(double d){return (int)Math.Floor(.5+d);}
    static double S(double a){return Math.Sin(a);}
    static double C(double a){return Math.Cos(a);}
    static double Sq(double x){return x*x;}
    static double Clamp(double x,double a,double b){return Math.Max(a,Math.Min(b,x));}
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    const string Keys="01234567abcdeABCDE";
    const string Recess="00122345aabbbAAABC";
    static readonly int[] Colors={
        Ink,0x281B2C,0x353245,0x525168,0x7F8299,0xB6B8C9,0xE5E2EA,0xF8F3EE,
        0x41252A,0x735133,0xA87E49,Gold,0x925048,
        0x39172A,0x64172D,0x961E34,0xC42B3E,0xDF474D};
    static readonly int[] Fire={0x6B1220,0xC92822,0xF57B24,0xFF8A2B,0xFFD54F,White};
    sealed class Cell:Canvas {
        public double[] z=new double[W*H];
        public int sole=-1,crest=H;
        public Cell():base(W,H){}
        public void Put(int x,int y,int c,double depth=0){
            if(x<=0||x>=W-1||y<=0||y>=H-1)throw new Exception("Overflow "+x+","+y);
            data[y*W+x]=c;z[y*W+x]=depth;
        }
        public void P(int x,int y,char k,bool far=false){
            if(k=='.')return;
            int i=Keys.IndexOf(k);
            if(far)i=Keys.IndexOf(Recess[i]);
            Put(x,y,Colors[i],(far?.29:.56)+.055*(i<8?i:i%5));
        }
        public void Line(int x,int y,int u,int v,int c,double depth=0){
            int n=Math.Max(1,Math.Max(Math.Abs(u-x),Math.Abs(v-y)));
            for(int j=0;j<=n;j++)Put(x+R(j*(u-x)/(double)n),y+R(j*(v-y)/(double)n),c,depth);
        }
        public void Stamp(string[] plate,int cx,int y,bool far=false){
            for(int j=0;j<plate.Length;j++)
            for(int i=0;i<plate[j].Length;i++)P(cx+i-plate[j].Length/2,y+j,plate[j][i],far);
        }
        // Sample each plate in its own joint basis, preserving its transverse width.
        public void Bone(string[] plate,int ax,int ay,int bx,int by,bool far=false){
            double dx=bx-ax,dy=by-ay,len=Math.Sqrt(dx*dx+dy*dy);
            if(len<1)return;
            for(int y=Math.Min(ay,by)-4;y<=Math.Max(ay,by)+4;y++)
            for(int x=Math.Min(ax,bx)-4;x<=Math.Max(ax,bx)+4;x++){
                double u=((x-ax)*dx+(y-ay)*dy)/(len*len);
                if(u<0||u>1)continue;
                string row=plate[R(u*(plate.Length-1))];
                int i=R(((x-ax)*dy-(y-ay)*dx)/len+(row.Length-1)*.5);
                if(i>=0&&i<row.Length)P(x,y,row[i],far);
            }
        }
    }
    // Lit rim on the brow, recessed eye and nose guard, flared cheekpiece.
    static readonly string[] Helm={
        "..3564.",".246765","1344567","1245006",".234015",".1351.3","..121.."};
    static readonly string[] Plume={
        "....CDEDDC.","..CDEDDCCBC",".CDCBBA....","CCBA.......","BBA........"};
    static readonly string[] Chest={
        ".BCDEDCCB.", "ABCBB45641","1234565562","1234334531",".1b2332321",
        ".123454541",".123223321",".123445541",".1abccdcba",".10aabba11",".11223221."};
    static readonly string[] Shoulder={".3564","24675","13443",".bcb1"};
    static readonly string[] Arm={"02451","13461","12341","0bca1","12451"};
    static readonly string[] Bracer={"0bc1","1356","1345","1234","0ac1"};
    static readonly string[] Fist={"341","564","132"};
    static readonly string[] Thigh={"012341","012341","0abca1","012341",".12431",
        ".12531",".1abc1",".12431",".0231.",".0121."};
    static readonly string[] Knee={"2451","1356","1241"};
    static readonly string[] Shin={"1231","0ab1","1356","1357","1356","1345","1243","1234","12b1","0121"};
    static readonly string[] Boot={"1241..","1ab453","001111"};
    struct Foot {
        public int x,y,roll;
        public Foot(int x,int y,int roll=0){this.x=x;this.y=y;this.roll=roll;}
    }
    // A full stride, half a period apart. Contact -> load -> pass -> roll ->
    // extension -> folded return -> knee drive -> reach. Y denotes lowest toe.
    static readonly int[] StrideX={10,6,2,-2,-6,-10,-14,-16,-17,-15,-11,-5,1,7,12,14};
    static readonly int[] StrideY={88,88,88,88,88,88,88,87,84,81,78,77,78,80,83,86};
    static readonly int[] Roll={-10,-4,0,0,11,26,39,51,62,66,63,55,41,21,1,-12};
    static readonly int[] KneeX={8,8,6,3,0,-3,-6,-7,-7,-5,0,5,9,12,13,11};
    static readonly int[] KneeY={10,10,11,12,12,12,12,11,11,12,12,11,9,6,6,8};
    static Foot Step(int f){return new Foot(PivotX+StrideX[f],StrideY[f],Roll[f]);}
    class Pose {
        public int x=PivotX,y=61,lean,sx,sy,gx,gy,back=33;
        public Foot front=new Foot(60,Ground),rear=new Foot(49,Ground);
        public double angle=-90,wind,t;
    }
    static void Leg(Cell b,Pose p,Foot foot,bool far,int stride){
        double a=foot.roll*D;
        var pixels=new List<int[]>();int bottom=-10;
        for(int j=-6;j<=7;j++)for(int i=-7;i<=7;i++){
            int u=R(1+i*C(a)+j*S(a)),v=R(1+j*C(a)-i*S(a));
            if(v<0||v>=Boot.Length||u<0||u>=Boot[v].Length||Boot[v][u]=='.')continue;
            pixels.Add(new[]{i,j,(int)Boot[v][u]});bottom=Math.Max(bottom,j);
        }
        int ax=foot.x,ay=foot.y-bottom,hx=p.x+(far?-2:2);
        double dx=ax-hx,dy=ay-p.y,length=Math.Sqrt(dx*dx+dy*dy);
        double bend=Math.Sqrt(Math.Max(0,100-Sq(length*.5)));
        int kx=R(hx+dx*.5+bend*dy/length),ky=R(p.y+dy*.5-bend*dx/length);
        if(stride>=0){kx=p.x+Scale(KneeX[stride]);ky=p.y+Scale(KneeY[stride]);}
        b.Bone(Thigh,hx,p.y,kx,ky,far);b.Bone(Shin,kx,ky,ax,ay,far);
        b.Stamp(Knee,kx,ky-1,far);
        foreach(int[] q in pixels){
            int y=ay+q[1];b.P(ax+q[0],y,(char)q[2],far);b.sole=Math.Max(b.sole,y);
        }
    }
    static void Body(Cell b,Pose p){
        for(int i=2;i>=-1;i--){
            int x=p.x+2*i-1;
            int fan=R(i*.85+(i>0?p.front.x-p.x:p.rear.x-p.x)*.18);
            for(int j=0;j<5;j++){
                int u=x+R(j*fan/5.0),v=p.y+j-R(Math.Abs(fan)*.26);
                b.P(u-1,v,'1');b.P(u,v,"abbca"[j]);b.P(u+1,v,"aeabc"[j]);
            }
        }
        for(int j=0;j<Chest.Length;j++){
            int x=p.x+R(p.lean*(10-j)/10.0);
            for(int i=0;i<Chest[j].Length;i++)b.P(x+i-5,p.y-10+j,Chest[j][i]);
        }
        int cx=p.sx+1+R(p.lean*.28),top=p.y-20;
        b.Stamp(Helm,cx,top+2);
        for(int j=0;j<Plume.Length;j++)for(int i=0;i<Plume[j].Length;i++){
            char k=Plume[j][i];if(k=='.')continue;
            int dx=R((j/4.0)*(1.2*S(p.t-j*.46)-2*p.wind));
            int dy=i<3?R((3-i)*(.21*C(p.t-.47*j)-.34*p.wind)):0;
            b.P(cx+i-6+dx,top+j+dy,k);b.crest=Math.Min(b.crest,top+j+dy);
        }
    }
    // A rotating cloth basis keeps the mantle attached as it lifts into the wind.
    // The hem, main pleats and small reflected folds have different phase speeds.
    static void Cape(Cell b,Pose p){
        double a=p.wind*.94,t=p.t;
        for(int y=1;y<=Ground;y++)for(int x=1;x<=p.sx+1;x++){
            double dx=x-p.sx,dy=y-p.sy+2;
            double v=(-dx*S(a)+dy*C(a))/28;
            if(v<0||v>1.14)continue;
            double wave=S(t-5.7*v),gust=S(2*t-8*v+.8);
            double u0=dx*C(a)+dy*S(a)-v*(2.3*wave+.9*gust);
            double left=-5.5-(24-3.2*p.wind)*Math.Pow(v,1.06)-1.2*S(7*v-.6)*v;
            double right=-1-2*v+1.4*v*S(t-4*v);
            double u=(u0-left)/(right-left);
            if(u<0||u>1)continue;
            double fold=S(13*u+1.14*wave-3*v)+.39*S(25*u+1.8*gust-3*v);
            double end=.79+.18*S(u*2.6)+.035*fold+.036*S(2*t-6*u)+.045*S(u*8.3);
            if(v>end)continue;
            double light=fold+.21*gust+.25-.72*u-.47*v;
            int k=light<-.83?0:light<-.31?1:light<.32?2:light<1.01?3:4;
            if(u<.045||v>end-.035)k=Math.Max(0,k-2);
            if(u>.91)k=0;
            b.Put(x,y,Colors[13+k],.28+.09*fold+.03*gust);
        }
    }
    static void Sleeve(Cell b,Pose p,int x,int y,bool far){
        int sx=p.sx+(far?3:-1),sy=p.sy+1;
        double dx=x-sx,dy=y-sy,len=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
        double bend=Math.Sqrt(Math.Max(0,42.25-Sq(len*.5)));
        int ex=R(sx+.5*dx-bend*dy/len),ey=R(sy+.5*dy+bend*dx/len);
        if(!far&&dx<5&&dy<5){ex=sx-3;ey=sy+5;}
        b.Bone(Arm,sx,sy,ex,ey,far);b.Stamp(Knee,ex,ey-1,far);
        b.Bone(Bracer,ex,ey,x,y,far);b.Stamp(Shoulder,sx,sy-2,far);
    }
    // Inclusive vertical span is 56 pixels, from the ferrule to the tip.
    const int Length=55;
    static void Lance(Cell b,Pose p){
        double a=p.angle*D,c=C(a),s=S(a);
        int tx=p.gx+R((Length-p.back)*c),ty=p.gy+R((Length-p.back)*s);
        int rx=tx-R(7*c),ry=ty-R(7*s);
        int prevY=ry;
        for(int j=1;j<9;j++){
            int x=rx-j,y=ry+R(j*(.32+.23*S(p.t-.55*j)-.31*p.wind));
            if(j>1)b.Line(x+1,prevY,x,y,0x961E34,.36);
            prevY=y;
            b.P(x,y,j>6?'B':'C');
            if(j<6)b.P(x,y-1,j<4?'E':'D');
            if(j<5)b.P(x,y+1,'A');
        }
        for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){
            double u=(x-p.gx)*c+(y-p.gy)*s+p.back;
            double v=-(x-p.gx)*s+(y-p.gy)*c;
            int i=R(u);
            if(i<0||i>Length)continue;
            if(i<49){
                if(v< -1.45||v>=.55)continue;
                int k=v<-.45?(i%16<11?0x7C5243:0x54362E):0x2A1B1E;
                if(i<2)k=v<-.45?0x9EA5B8:Ink;
                if(i==45||i==48)k=v<-.45?Gold:0x735133;
                if(i==46||i==47)k=v<-.45?0xDF474D:0x961E34;
                b.Put(x,y,k,v<-.45?.6:.43);
            }else{
                double radius=i==55?.61:i>=53?.91:i>=50?1.7:1.15;
                if(Math.Abs(v)>radius)continue;
                int k=v< -1?0x525168:v<-.3?0x9EA5B8:v<.55?0xF7F4F0:0xD6DAE4;
                if(i==49)k=v<0?0x353245:0x9EA5B8;
                b.Put(x,y,k,.88-.19*Math.Abs(v));
            }
        }
        b.Put(tx,ty,0xF7F4F0,.65);
    }

    // Pelvis offset, hip height, lean, grip offset from shoulder, angle,
    // butt distance, wind %, front X / sole / roll, rear X / sole / roll.
    static readonly int[,] Slash={
        {0,61,0,12,6,-90,33,0,4,88,0,-7,88,0},
        {-2,63,-1,10,6,-58,34,12,5,88,0,-8,88,0},
        {-4,65,-1,4,5,-14,32,22,8,87,-9,-9,88,0},
        {1,65,4,9,3,0,26,49,14,86,-13,-10,88,10},
        {7,66,6,14,1,-2,22,80,19,88,0,-11,88,31},
        {8,66,6,14,1,-2,22,87,19,88,0,-11,88,34},
        {6,65,4,10,2,-7,25,74,18,88,0,-10,88,24},
        {2,64,1,7,0,-36,32,52,14,88,0,-10,88,0},
        {-1,63,-1,7,-6,-74,34,34,12,88,0,-10,88,0},
        {-2,62,-1,8,-8,-102,36,19,12,88,0,-10,88,0},
        {0,63,1,11,-7,-75,34,25,13,88,0,-10,88,0},
        {4,65,4,13,-4,-32,30,50,15,88,0,-10,88,15},
        {6,67,5,13,4,9,28,67,16,88,0,-10,88,26},
        {6,67,5,10,9,27,28,74,16,88,0,-10,88,22},
        {3,65,3,11,8,12,29,54,12,88,0,-9,88,6},
        {0,62,1,11,6,-35,32,26,7,88,0,-8,88,0}
    };
    static readonly int[,] Dash={
        {-2,63,2,9,5,-52,32,12,5,88,0,-8,88,0},
        {-5,66,3,4,7,-24,35,27,6,88,0,-10,88,0},
        {-6,69,5,0,6,-7,35,45,7,88,0,-12,88,0},
        {-1,68,7,6,2,0,30,73,11,86,-6,-15,88,16},
        {6,66,9,12,1,0,24,93,15,84,-9,-16,88,38},
        {10,65,9,14,1,0,22,100,20,85,-14,-13,87,43},
        {11,65,9,14,1,0,22,100,24,86,-16,-12,86,47},
        {11,65,9,14,1,0,22,100,26,87,-9,-11,86,51},
        {11,66,8,13,1,0,23,98,26,88,0,-9,87,46},
        {10,68,7,12,2,1,24,95,24,88,0,-8,88,34},
        {8,69,6,9,3,3,25,89,20,88,0,-9,88,25},
        {6,68,5,8,5,5,27,78,17,88,0,-10,88,17},
        {4,66,4,8,6,0,29,65,14,88,0,-10,88,8},
        {2,64,2,10,6,-16,31,42,10,88,0,-9,88,0},
        {1,62,1,11,6,-45,32,23,7,88,0,-8,88,0},
        {0,61,0,12,6,-77,33,9,4,88,0,-7,88,0}
    };
    static readonly int[,] Jump={
        {0,62,1,12,6,-79,33,4,4,88,0,-7,88,0},
        {-1,65,3,11,6,-60,33,8,4,88,0,-7,88,0},
        {-2,69,5,9,6,-32,33,13,4,88,0,-7,88,0},
        {0,59,5,10,2,-31,34,15,5,85,15,-8,87,39},
        {1,51,4,12,0,-36,34,19,6,74,25,-10,80,50},
        {1,44,4,11,-1,-39,34,23,7,64,28,-12,72,53},
        {1,39,3,11,-1,-38,35,28,7,56,30,-13,65,55},
        {1,35,3,12,0,-32,36,34,6,51,29,-14,59,57},
        {1,33,3,12,1,-28,37,41,6,48,27,-14,54,59},
        {1,32,3,12,2,-24,37,48,7,47,22,-14,51,57},
        {1,33,3,11,3,-19,37,53,8,50,14,-13,51,52},
        {1,36,4,10,4,-14,36,61,9,56,6,-12,54,48},
        {1,41,4,10,5,-11,35,67,10,64,-2,-11,61,44},
        {1,47,3,11,6,-16,34,73,9,73,-4,-9,70,36},
        {0,55,2,12,6,-29,33,70,7,82,-3,-8,80,26},
        {0,64,2,12,6,-56,33,48,5,88,0,-7,88,0}
    };
    static readonly int[,] Dive={
        {0,35,2,11,0,-26,35,54,7,51,24,-14,55,50},
        {0,33,3,12,2,-12,35,58,8,48,19,-14,52,54},
        {0,32,4,12,4,6,35,65,9,48,16,-14,51,58},
        {0,33,5,11,7,27,34,72,9,51,21,-14,52,58},
        {0,35,6,9,8,51,32,78,8,55,28,-15,54,57},
        {0,38,6,7,7,72,30,85,7,61,38,-15,56,57},
        {0,42,6,6,6,85,27,91,6,67,40,-14,61,53},
        {0,48,6,6,5,90,28,98,5,74,29,-12,69,45},
        {0,55,6,6,5,90,35,100,5,81,15,-10,77,35},
        {0,65,5,7,4,90,42,98,7,88,0,-10,88,12},
        {0,70,6,6,3,90,46,86,7,88,0,-10,88,0},
        {0,69,6,6,4,90,46,68,7,88,0,-10,88,0},
        {0,67,5,7,5,90,45,49,7,88,0,-10,88,0},
        {0,65,4,8,6,84,44,31,7,88,0,-10,88,0},
        {0,63,2,10,6,53,38,19,6,88,0,-9,88,0},
        {0,62,1,11,6,12,34,9,5,88,0,-8,88,0}
    };
    // Retain the original timing and arcs in their authored coordinates.
    // Transform joints once, then rasterize native plates and cloth at 1:1.
    static int Scale(int v){return R(v*.79);}
    static Foot Fit(Foot f){
        return new Foot(PivotX+Scale(f.x-PivotX),Ground-Scale(Ground-f.y),f.roll);
    }
    static Pose Sample(int clip,int f){
        var p=new Pose();p.t=f*Tau/16;
        if(clip==0){
            if(f>=4&&f<=9)p.y--;
            p.gx=70;p.gy=55;p.back=Ground-p.gy;
        }else if(clip==1){
            p.front=Step(f);p.rear=Step((f+8)%16);
            p.y=Math.Max(p.front.y,p.rear.y)-27-(C(2*p.t)>.6?1:0);
            p.lean=5;p.wind=.83+.04*S(2*p.t);p.angle=-7+2*S(2*p.t);
            p.gx=p.x+15+R(2*C(p.t));p.gy=p.y-6+R(S(2*p.t));p.back=32;
        }else if(clip==6){
            int[] lift={0,0,1,4,8,11,13,14,14,14,13,10,6,4,3,3};
            int[] angle={-90,-90,-89,-88,-87,-87,-88,-89,-90,-90,-89,-70,-39,-14,-5,-5};
            int[] reach={14,14,13,12,11,10,10,10,10,10,10,11,12,13,14,14};
            p.lean=f<11?0:f<13?1:2;
            if(f>3&&f<11)p.y--;
            p.gx=p.x+reach[f]+p.lean;p.gy=55-lift[f];p.angle=angle[f];
            p.back=33+R(lift[f]*.7);p.wind=.1+.16*S(p.t)*S(p.t)+(f>11?.19:0);
        }else{
            int[,] k=clip==2?Slash:clip==3?Jump:clip==4?Dash:Dive;
            p.x+=k[f,0];p.y=k[f,1];p.lean=k[f,2];p.gx=p.x+p.lean+k[f,3];
            p.gy=p.y-12+k[f,4];p.angle=k[f,5];p.back=k[f,6];p.wind=k[f,7]*.01;
            p.front=new Foot(PivotX+k[f,8],k[f,9],k[f,10]);
            p.rear=new Foot(PivotX+k[f,11],k[f,12],k[f,13]);
        }
        p.front=Fit(p.front);p.rear=Fit(p.rear);
        p.x=PivotX+Scale(p.x-PivotX);p.y=Ground-Scale(Ground-p.y);
        p.lean=Scale(p.lean);p.sx=p.x+p.lean;p.sy=p.y-10;
        p.gx=PivotX+Scale(p.gx-PivotX);p.gy=Ground-Scale(Ground-p.gy);
        p.back=Scale(p.back);
        // Account for the projecting corner of the two-pixel shaft.
        if(p.angle<0&&p.angle!=-90)
            p.back=Math.Min(p.back,(int)((Ground-p.gy-Math.Abs(C(p.angle*D)))/-S(p.angle*D)));
        if(clip==5&&f>=9&&f<=12)p.back=Length-(Ground-p.gy);
        return p;
    }
    static void Effects(Cell b,Pose p,int clip,int f){
        double angle=p.angle*D;
        int tx=p.gx+R((Length-p.back)*C(angle)),ty=p.gy+R((Length-p.back)*S(angle));
        bool dash=clip==4;
        if((clip==2&&f>=3&&f<=6)||(dash&&f>=3&&f<=10)){
            double strength=dash?Math.Min(1,Math.Min((f-2)*.5,(11-f)*.4)):f==3||f==6?.55:1;
            int length=R((dash?46:33)*strength);
            for(int j=0;j<length;j++){
                double u=j/(double)length;
                int x=tx+Math.Min(142-tx,R(6*strength))-j;
                double w=Math.Min(.49*j+.5,(1-u)*(dash?8:6));
                for(int k=-10;k<=10;k++){
                    double r=Math.Abs(k)+.8*S(.55*j+f+k*.6)+.6*C(.32*j-f);
                    if(r>w)continue;
                    int shade=R(Clamp(5.8-4.9*r/(w+.1)-u*3,0,5));
                    b.Put(x,ty+k,Fire[shade]);
                }
            }
            for(int i=0;i<13;i++){
                int j=(i*17+f*7)%41;
                int x=tx-5-j,y=ty+(i%2==0?1:-1)*(3+(i*7)%7);
                b.Line(x,y,x-1-i%6,y,Fire[1+i%4]);
            }
        }
        if(clip==2&&f>=10&&f<=14){
            // Layered crescents with a broken ember edge and a hot leading seam.
            int age=f-10;
            double end=new[]{-64,-23,18,36,39}[age]*D;
            double span=new[]{27,68,99,84,43}[age]*D;
            int ox=63,oy=62;
            for(int y=2;y<=Ground;y++)for(int x=48;x<139;x++){
                double a=Math.Atan2(y-oy,x-ox),u=(end-a)/span;
                if(u<0||u>1)continue;
                double r=Math.Sqrt(Sq(x-ox)+Sq(y-oy));
                double radius=36+8*C(a)-5*u;
                double width=(age==4?4:9)*Math.Pow(1-u,.68);
                double d=r-radius;
                double rag=1.4*S(a*29+age)+.83*C(46*a-age);
                if(d<=2&&d>=-width+rag){
                    int k=d>1?1:d>0?3:d> -2?5:d> -3.5?4:d> -width*.68?3:1;
                    b.Put(x,y,Fire[k]);
                }else if((d>4&&d<5.4&&S(11*a+age)>.05)||(d< -12&&d> -14&&rag>0))
                    b.Put(x,y,Fire[d>0?4:1]);
            }
        }
        if(clip==5&&f>=5&&f<9){
            for(int j=0;j<25;j++){
                int w=R(4*S(j*Math.PI/25));int y=ty-j;
                int axis=tx-R(j*C(angle));
                for(int i=-w;i<=w;i++)b.Put(axis+i,y,Fire[Math.Max(1,5-Math.Abs(i))]);
            }
        }
        if(clip==5&&f>=9){
            int age=f-9;
            tx=PivotX+9; // The ring stays at the impact point during recovery.
            for(int side=-1;side<=1;side+=2)for(int j=0;j<53;j++){
                int r=7+6*age-j;if(r<0)continue;
                int x=tx+side*r;
                double fall=1-age/7.0;
                int h=R(fall*(2+11*Math.Exp(-j*.16)+5*Sq(S(.46*j+age))));
                for(int i=0;i<h;i++)b.Put(x,Ground-i,Fire[R(Clamp(5-i*5.0/h-age*.24,0,5))]);
            }
            for(int i=0;i<27;i++){
                double u=age+i%3*.45;
                int x=tx+(i%2==0?1:-1)*R((1+(i*5)%7)*u);
                int y=86-R((2.2+((i*13)%17)*.39)*u-.63*u*u);
                if(y<87)b.Line(x,y,x+(i%2==0?1:-1),y-2,Fire[2+i%4]);
            }
        }
        if(dash&&f>=4&&f<=14){
            for(int i=0;i<23;i++){
                int age=(f*2+i*5)%13,x=p.x-7-Scale(age*3)-i%7;
                int y=88-R((1+i%4)*S(age*.24));
                b.Line(x,y,x+1+i%5,y,i%3==0?0xC6977C:i%3==1?0x91636A:0x674857);
            }
        }
        if(clip==6&&f>=4&&f<=10){
            int radius=3+Math.Min(f-4,10-f)*2;
            for(int j=-radius;j<=radius;j++){
                int k=Math.Abs(j);
                b.Put(tx+j,ty,Fire[k<4?5:k<7?4:1]);
                b.Put(tx,ty+j,Fire[k<5?5:4]);
                if(k<radius*.48){
                    b.Put(tx+j,ty+j,Fire[4]);b.Put(tx+j,ty-j,Fire[4]);
                }
            }
            for(int j=0;j<9;j++){
                int x=tx+R((8+j%5)*C(j*2.4+p.t)),y=ty+R((6+j%4)*S(j*2.4+p.t));
                b.Put(x,y,Fire[2+j%4]);
            }
        }
    }
    static Cell Render(int clip,int f){
        Pose p=Sample(clip,f);
        var b=new Cell();
        Effects(b,p,clip,f);
        Leg(b,p,p.rear,true,clip==1?(f+8)%16:-1);
        Cape(b,p);
        Leg(b,p,p.front,false,clip==1?f:-1);
        b.Stamp(new[]{"12341","1ABA1","BCDCA"},p.sx,p.sy-3);
        bool two=clip==1||clip==4||(clip==2&&f>=2&&f<=7)||clip==5;
        double a=p.angle*D;
        int space=clip==5?9:clip==1?8:6;
        int hx=p.gx-R(space*C(a)),hy=p.gy-R(space*S(a));
        if(two)Sleeve(b,p,p.gx,p.gy,true);
        Body(b,p);
        b.Stamp(new[]{"..ACCB","ABCDDC","BCBBA.","BAA..."},p.sx-3,p.sy-2);
        Sleeve(b,p,two?hx:p.gx,two?hy:p.gy,false);
        Lance(b,p);
        if(two)b.Stamp(Fist,hx,hy-1);
        b.Stamp(Fist,p.gx,p.gy-1);
        return b;
    }
    static void Export(string dir){
        int min=H,max=0;
        for(int c=0;c<7;c++){
            string tag=Names[c]+"_16f",dest=Path.Combine(dir,tag);
            Directory.CreateDirectory(dest);
            var sheet=new Canvas(W*4,H*4);var map=new Canvas(W*4,H*4);
            var hashes=new HashSet<long>();
            for(int f=0;f<16;f++){
                string label=tag+" F"+(f+1);
                Cell b;
                try{b=frames[c,f]=Render(c,f);}catch(Exception e){throw new Exception(label+" "+e.Message);}
                var normal=b.Normal(b.z);
                long hash=17;
                for(int j=0;j<W*H;j++){
                    Check((b.data[j]==0)==(normal.data[j]==0),label+" mask");
                    hash=unchecked(hash*31+b.data[j]);
                }
                Check(hashes.Add(hash),label+" duplicate");
                int last=Array.FindLastIndex(b.data,k=>k!=0)/W;
                Check(last<=Ground,label+" below ground "+last);
                if(c==0||c==1||c==6){
                    int height=b.sole-b.crest+1;
                    min=Math.Min(min,height);max=Math.Max(max,height);
                    Check(height>=42&&height<=43&&max-min<=1,label+" height "+height);
                    int plume=b.data[b.crest*W+Sample(c,f).sx+1];
                    Check(plume==Colors[15]||plume==Colors[16]||plume==Colors[17],label+" crest");
                    Check(last==b.sole,label+" sole");
                }
                if(c==0||c==6||(c==5&&f>=9))Check(b.sole==Ground,label+" contact");
                if(c==0){
                    int x=Sample(c,f).gx;
                    for(int y=Ground-Length;y<=Ground;y++)Check(b.data[y*W+x]!=0,label+" shaft gap");
                    Check(b.data[(Ground-Length-1)*W+x]==0&&Length+1==56,label+" vertical span");
                }
                sheet.Blit(b,W*(f%4),H*(f/4));map.Blit(normal,W*(f%4),H*(f/4));
                b.Save(Path.Combine(dest,"F"+(f+1).ToString("00")+".png"));
            }
            string path=Path.Combine(dir,"CHAR_Hero_E1_SpearKnight_"+tag+"_Sheet");
            sheet.Save(path+".png");map.Save(path+"_NormalMap.png");
            Console.WriteLine("{0} | 16 unique | sheet, frames, normal verified",tag);
        }
        Console.WriteLine("Idle / Run / CallVolley sole to crest: {0}..{1} px inclusive, PPU {2}",min,max,PPU);
    }
    public static void Main(string[] args){
        string root=args[0];
        Export(Path.Combine(root,@"Assets\Art\Era1\Hero\SpearKnight16"));
        Previews(root,args[1]);
    }
    // Review sheet. Both generations are shown at their actual native pixels x4.
    static Canvas Load(string path,int w,int h){
        using(var src=new Bitmap(path)){
            var b=new Canvas(w,h);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                Color k=src.GetPixel((2*x+1)*src.Width/(2*w),(2*y+1)*src.Height/(2*h));
                if(k.A>=128)b.Dot(x,y,Math.Max(1,k.ToArgb()&0xffffff));
            }
            return b;
        }
    }
    static void Label(Graphics g,string s,int x,int y,int size,int rgb,bool mono=false){
        using(var font=new Font(mono?"Consolas":"Georgia",size,mono?FontStyle.Regular:FontStyle.Bold,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(Color.FromArgb(rgb|(-1<<24))))
            g.DrawString(s,font,brush,x,y,StringFormat.GenericTypographic);
    }
    static void Compare(string docs){
        const int paper=0x181925,linen=0xF5E5CC,muted=0xBDB3BF;
        var card=new Canvas(2528,1536,paper);
        // The checked-in review preserves the exact previous idle, even
        // after rebuilding the sheets in place. Read its 4x block centres.
        var old=new Canvas(113,100);
        using(var source=new Bitmap(Path.Combine(docs,"spear_knight16_compare_v1.png"))){
            for(int y=0;y<old.h;y++)for(int x=0;x<old.w;x++){
                int k=source.GetPixel(514+x*4,268+y*4).ToArgb()&0xffffff;
                if(k!=0x443B50)old.Dot(x,y,k);
            }
        }
        int[] breaks={40,512,970,1430,2010,2488};
        int[] centers={274,740,1200,1720,2248};
        int[] poses={0,0,1,2,6},samples={0,0,7,4,7};
        for(int j=0;j<5;j++){
            int l=breaks[j],w=breaks[j+1]-l-4;
            card.Rect(l,133,w,465,j==0?0x383244:0x443B50);
            card.Rect(l,586,w,2,0x977975);card.Rect(l,598,w,65,0x272635);
            Canvas frame=j==0?old:frames[poses[j],samples[j]];
            int left=frame.w,right=0;
            for(int k=0;k<frame.data.Length;k++)if(frame.data[k]!=0){
                left=Math.Min(left,k%frame.w);right=Math.Max(right,k%frame.w);
            }
            card.Blit(frame,centers[j]-2*(left+right+1),586-4*(j==0?old.h:Ground+1),4);
        }
        int[][] ramps={new[]{Ink,0x281B2C,0x353245,0x525168,0x7F8299,0xB6B8C9,0xE5E2EA,0xF8F3EE},
            new[]{0x39172A,0x64172D,0x961E34,0xC42B3E,0xDF474D},new[]{0x735133,0xA87E49,Gold},Fire};
        int[] starts={548,1050,1632,2071};
        for(int i=0;i<4;i++)for(int j=0;j<ramps[i].Length;j++)
            card.Rect(starts[i]+j*48,211,46,29,ramps[i][j]);
        for(int j=0;j<2;j++){
            int x=breaks[j]+48,y=586-4*(j==0?53:42);
            card.Rect(x,y,1,586-y,0x977975);
            card.Rect(x-4,y,18,2,Gold);card.Rect(x-4,584,18,2,Gold);
        }
        for(int c=0;c<7;c++){
            int y=780+c*103;
            card.Rect(40,y,2448,101,c%2==0?0x393448:0x322F42);
            for(int f=0;f<16;f++){
                int x=184+144*f;
                card.Rect(x,y+91,142,1,0x685567);
                card.Blit(frames[c,f],x,y+2);
            }
        }
        card.Rect(40,116,2448,2,Gold);
        using(var image=new Bitmap(card.w,card.h)){
            var bits=image.LockBits(new Rectangle(0,0,card.w,card.h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            for(int i=0;i<card.data.Length;i++)card.data[i]|=-1<<24;
            System.Runtime.InteropServices.Marshal.Copy(card.data,0,bits.Scan0,card.data.Length);
            image.UnlockBits(bits);
            using(var g=Graphics.FromImage(image)){
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                Label(g,"EPOCH OF WAR    /    ERA I     +     THERMOPYLAE",42,22,18,Gold,true);
                Label(g,"The Spear Knight",40,48,47,linen);
                Label(g,"42-43px   /   SOLE TO PLUME",548,66,24,Gold,true);
                Label(g,"DIRECTOR REVIEW    /    02",2090,25,22,Gold,true);
                Label(g,"640 x 360    /    16 PPU    /    4x DETAIL",1874,66,23,linen,true);
                Label(g,"PREVIOUS SCALE",76,169,21,muted,true);
                Label(g,"53px   /   IDLE F01",76,210,22,linen,true);
                string[] groups={"MOONLIT STEEL","CRIMSON","BRONZE","SPEAR FIRE"};
                for(int j=0;j<4;j++)Label(g,groups[j],starts[j],169,21,linen,true);
                string[] captions={"V1 IDLE   /   53-54px","V2 IDLE   /   42-43px","RUN   /   F08","THRUST   /   F05","CALL VOLLEY   /   F08"};
                for(int j=0;j<5;j++)Label(g,captions[j],breaks[j]+26,617,21,linen,true);
                Label(g,"Motion study",40,695,32,linen);
                Label(g,"112 FRAMES     /     144 x 96 CELLS     /     PIVOT X 56     /     SOLE Y 88     /     1x NATIVE",1138,703,23,muted,true);
                for(int f=0;f<16;f++)Label(g,(f+1).ToString("00"),229+144*f,751,19,Gold,true);
                for(int c=0;c<7;c++)Label(g,Names[c],56,819+c*103,18,linen,true);
            }
            image.Save(Path.Combine(docs,"spear_knight16_compare_v2.png"),ImageFormat.Png);
        }
    }
    static Canvas Studio(int n){
        var b=new Canvas(160,104,0x423B51);
        b.Rect(0,94,160,10,0x332D41);b.Rect(0,94,160,1,0x816374);
        b.Rect(46,94,32,1,0x241C31);
        int c=new[]{0,1,2,6}[n/16];
        b.Blit(frames[c,n%16],6,5);
        return b;
    }
    static void Previews(string root,string bg){
        string docs=Path.Combine(root,"Docs");
        Compare(docs);
        Gif(Path.Combine(docs,"spear_knight16_studio_v2.gif"),4,Studio);
        Canvas stage=Load(bg,640,360);
        string props=Path.Combine(root,@"Assets\Art\Era1\Thermopylae");
        const int road=302,start=310,timber=340;
        Canvas arch=Load(Path.Combine(props,"PROP_Doric_Arch.png"),77,124);
        Canvas scaffold=Load(Path.Combine(props,"PROP_Timber_Scaffold_2Tier.png"),113,124);
        stage.Blit(arch,202,road+1-arch.h);
        stage.Blit(scaffold,timber,road+1-scaffold.h);
        // Show the standing comparison, lower the spear, then pass through
        // the first bay and turn back. Keep both props registered 1:1.
        Gif(Path.Combine(docs,"spear_knight16_ingame_v2.gif"),2,delegate(int n){
            var b=new Canvas(640,360);b.Blit(stage,0,0);
            int c=n<16?0:n<32?6:1;
            int x=start+R(3.2*Math.Max(0,16-Math.Abs(n-48)));
            var frame=frames[c,n%16];
            b.Rect(x-9,road+1,19,1,0x251C2C);
            if(n<48)b.Blit(frame,x-PivotX,road-Ground);
            else for(int j=0;j<frame.data.Length;j++)
                if(frame.data[j]!=0)b.Dot(x+PivotX-j%W,road-Ground+j/W,frame.data[j]);
            return b;
        });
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
        public Palette(Canvas first){
            foreach(Cell frame in frames)foreach(int c in frame.data)if(c!=0)Id(c);
            // Keep exact steel and cloth ramps. Median-cut the landscape
            // separately so a large sky never replaces a sprite highlight.
            var freq=new Dictionary<int,int>();
            foreach(int c in first.data){
                if(index.ContainsKey(c))continue;
                int n;freq.TryGetValue(c,out n);freq[c]=n+1;
            }
            var boxes=new List<List<int>>{new List<int>(freq.Keys)};
            while(boxes.Count<256-colors.Count){
                double best=0;int box=-1,channel=0;
                for(int i=0;i<boxes.Count;i++){
                    if(boxes[i].Count<2)continue;
                    for(int shift=0;shift<=16;shift+=8){
                        int lo=256,hi=0,count=0;
                        foreach(int rgb in boxes[i]){
                            int v=(rgb>>shift)&255;
                            lo=Math.Min(v,lo);hi=Math.Max(v,hi);count+=freq[rgb];
                        }
                        double score=(hi-lo)*Math.Pow(count,.37)*(shift==8?1.2:1);
                        if(score>best){best=score;box=i;channel=shift;}
                    }
                }
                if(box<0)break;
                var group=boxes[box];
                group.Sort(delegate(int a,int b){
                    int d=((a>>channel)&255)-((b>>channel)&255);return d==0?a-b:d;
                });
                int total=0,part=0,cut=0;
                foreach(int rgb in group)total+=freq[rgb];
                while(cut<group.Count-1&&part*2<total)part+=freq[group[cut++]];
                boxes.Add(group.GetRange(cut,group.Count-cut));group.RemoveRange(cut,group.Count-cut);
            }
            foreach(var group in boxes){
                int r=0,g=0,b=0,count=0;
                foreach(int rgb in group){
                    int n=freq[rgb];count+=n;r+=n*(rgb>>16);g+=n*(rgb>>8&255);b+=n*(rgb&255);
                }
                if(count>0)Id(((r/count)<<16)|((g/count)<<8)|(b/count));
            }
            while(colors.Count<256)colors.Add(Ink);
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
        Palette pal=new Palette(first);
        Encoder encoder=new Encoder();
        byte[] pixels=new byte[w*h],prev=new byte[first.data.Length];
        using(var g=new BinaryWriter(File.Create(path))){
            g.Write(Encoding.ASCII.GetBytes("GIF89a"));g.Write((ushort)w);g.Write((ushort)h);
            g.Write(new byte[]{247,0,0});
            foreach(int c in pal.colors){g.Write((byte)(c>>16));g.Write((byte)(c>>8));g.Write((byte)c);}
            g.Write(new byte[]{33,255,11});g.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            g.Write(new byte[]{3,1,0,0,0});
            for(int i=0;i<64;i++){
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
            Check(im.Width==w&&im.Height==h&&im.GetFrameCount(FrameDimension.Time)==64,"GIF dimensions/count");
            byte[] delays=im.GetPropertyItem(0x5100).Value;
            for(int i=0;i<64;i++)Check(BitConverter.ToInt32(delays,i*4)==6,"GIF timing");
            Console.WriteLine("{0} | {1}x{2} | 64 x 60ms",Path.GetFileName(path),w,h);
        }
    }
}
