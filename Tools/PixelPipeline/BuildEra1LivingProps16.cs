using System;
using System.Collections.Generic;
using System.IO;
using Canvas = BuildKingdomHero16.Canvas;

// All motion is sampled directly on the target grid. A one-pixel transparent
// gutter keeps every cell independent, including the relief gradients.
public static class BuildEra1LivingProps16
{
    const double Tau=2*Math.PI;
    const int Deck=36, Orange=0xFF9933, Light=0xFFF5CC;
    static int R(double n){return (int)Math.Floor(.5+n);}
    static double S(double t){return Math.Sin(t);}
    static double C(double t){return Math.Cos(t);}
    static double Sq(double x){return x*x;}
    static double Frac(double u){return u-Math.Floor(u);}
    static void Check(bool ok,string error){if(!ok)throw new Exception(error);}

    sealed class Tile:Canvas {
        public readonly double[] z;
        public Tile(int width,int height):base(width,height){z=new double[w*h];}
        public void Put(int x,int y,int rgb,double depth=0){
            if(x<=0||x>=w-1||y<=0||y>=h-1)throw new Exception("Tile overflow "+x+","+y);
            data[y*w+x]=rgb;z[y*w+x]=depth;
        }
        public void Line(int x,int y,int u,int v,int c,double depth=0){
            int n=Math.Max(1,Math.Max(Math.Abs(u-x),Math.Abs(v-y)));
            for(int j=0;j<=n;j++)Put(x+R((u-x)*j/(double)n),y+R((v-y)*j/(double)n),c,depth);
        }
    }

    const int Coal=0x8A1718,Red=0xD93E1E,Amber=0xF58426,Gold=0xFFD452,White=0xFFF9D6;
    // Five tapered plumes share a bed of coals. Sinuous displacement travels
    // up the flame while the tips split and trade places in height.
    static void Fire(Tile b,int f){
        double t=Tau*f/16;
        for(int h=0;h<=32;h++){
            double bed=Math.Sqrt(Math.Max(0,1-Sq((h-4)/6.0)));
            double drift=S(2*t-h*.35)+.65*S(3*t-h*.71);
            for(int i=-14;i<=14;i++){
                double heat=bed-Math.Abs(i-.65*drift)/10.6;
                for(int k=-2;k<=2;k++){
                    double phase=t+2.37*k;
                    double height=26-5.4*Math.Abs(k)+3.7*S(phase)+2.4*C(3*t+k*1.3);
                    double u=h/height;
                    if(u>=1)continue;
                    double mid=3.76*k*(1+.06*u)+u*(2.1*S(phase-h*.38)+1.2*drift+1.1);
                    double width=(5.7-.95*Math.Abs(k))*Math.Pow(1-u,.74)*(1+.19*C(phase*2-h*.65));
                    double density=(1-Math.Abs(i-mid)/(width+.32))*(1-.64*u);
                    heat=Math.Max(heat,density+.16*(1-u)-.085*Math.Abs(k));
                }
                if(heat<.035)continue;
                int c=heat<.11?Coal:heat<.27?Red:heat<.49?Amber:heat<.78?Gold:White;
                if(h==0)c=Math.Abs(i)>5?Coal:Red;
                if(h==1&&Math.Abs(i)>3)c=Amber;
                b.Put(16+i,38-h,c,.09+heat*.36);
            }
        }
        for(int i=0;i<3;i++){
            double u=Frac(f/16.0+i*.333);
            int x=16+R((i==1?-10:i==0?9:-3)+2.1*S(t+i)+2*u);
            int y=R((i==2?13:21)*(1-u)+2*u);
            while(y>1&&b.data[y*32+x]!=0)y--;
            b.Put(x,y,u<.32?White:u<.7?Gold:Amber);
        }
    }
    // Advect overlapping lobes through a continuous wind field. Shade the
    // combined surface so the grid of emitters never prints through.
    static void Smoke(Tile b,int f){
        double t=Tau*f/16;
        double[] field=new double[b.w*b.h];
        for(int n=0;n<10;n++){
            double u=(n+Frac(f/8.0))/10.0;
            // Two puffs enter per cycle. Only their parity can distinguish
            // neighbours without changing identity at the loop seam.
            int id=(n-f/8+10)%2;
            double curl=14*u-t;
            double x0=7.8+29*Math.Pow(u,1.52)+(1+3.6*u)*S(curl);
            double y0=69-65*u;
            double size=(3+6*S(u*Math.PI))*(.91+.11*C(id*2.5+u*6-t));
            size*=1-.86*Math.Max(0,(u-.76)/.24);
            for(int l=0;l<7;l++){
                double a=2.1*id+l*1.07+u*9;
                double offset=l==0?0:size*(.7+.27*S(3*a+id));
                double cx=x0+offset*C(a),cy=y0+offset*S(a);
                double r=size*(l==0?.89:.43+.15*C(2*a));
                for(int y=Math.Max(1,R(cy-r));y<=Math.Min(70,R(cy+r));y++)
                for(int x=Math.Max(1,R(cx-r));x<=Math.Min(46,R(cx+r));x++){
                    double d=1-(Sq(x-cx)+Sq(y-cy))/(r*r);
                    if(d<=0)continue;
                    int k=y*b.w+x;
                    field[k]=Math.Max(field[k],Math.Sqrt(d)*r);
                }
            }
        }
        for(int y=1;y<=70;y++)for(int x=1;x<=46;x++){
            int i=y*b.w+x;
            double u=(69-y)/65.0;
            double dx=x-7.8-29*Math.Pow(Math.Max(0,u),1.52)-(1+3.6*u)*S(14*u-t);
            double rough=.38*S(.97*x+.63*y+2*t)+.24*C(1.53*y-.71*x+3*t);
            double h=field[i]+rough;
            if(h<.8)continue;
            double light=.23*(field[i-b.w]-field[i+b.w]+field[i+1]-field[i-1]);
            double shade=.082*dx+.23*C(.37*y+t)+.15*S(.48*x+.21*y+t)-light*.45+.45*rough;
            int c=shade>.36?0x615269:shade>-.41?0x44394E:0x2C2536;
            if(y>57&&shade>.71-(y-57)*.09+.16*S(t+x*.65))c=0x8C4B42;
            b.Put(x,y,c,.08+.075*h);
        }
        for(int y=64;y<=70;y++){
            int x=8+R(S(t*2+y*.45));
            b.Line(x-2,y,x+1,y,0x44394E,.24);
            b.Put(x+2,y,0x8C4B42,.26);
        }
    }

    static void Arrow(Tile b,int f){
        double t=f*Tau/16;
        b.Line(4,6,22,6,0xA06A3F,.48);
        b.Line(7,6,16,6,0xEDBB72,.54);
        for(int s=-1;s<=1;s+=2){
            b.Line(3,6+s,6,6+s,s<0?0xC84A33:0x762431,.34);
            b.Put(7,6+s,0xE08A48,.42);
            b.Put(20,6+s,0xF2C984,.6);
        }
        for(int j=0;j<10;j++){
            double u=j/9.0;
            int mid=R(6+u*(1.35*S(2*t-j*.8)-1.3));
            int w=R((1-u)*(2.4+.72*S(3*t-j*.91)));
            for(int y=-w;y<=w;y++)
                b.Put(20-j,mid+y,Math.Abs(y)==w?Red:u>.52?Amber:Orange);
        }
        for(int j=0;j<3;j++)b.Put(18-j,4+R(S(t-j*.7)),Orange);
        b.Line(17,6,21,6,Light);b.Put(19,5,Gold);b.Put(22,6,0xFFF9D6);
        for(int i=0;i<3;i++){
            double u=Frac(f/16.0+i/3.0);
            b.Put(14-R(13*u),R((i==1?8:3)+S(2*t+i)),u<.5?Gold:Amber);
        }
    }

    // Five archers and a distinct, bare-armed helmsman at the stern.
    const int Navy=0x231D2B,Shade=0x352C3C,Mail=0x504354,Steel=0x726172;
    const int Wood=0x764338,Bronze=0x9E692F,Brass=0xD09A4D,Rim=0xF2CA6B;
    const int Wine=0x531729,Cloth=0x892433,Fold=0xB3393B,Skin=0xB87555;
    static readonly string[] Helmet={
        "..bc..",".abcd.","aabbcc","ssabbg",".snks.",".sann.","..ak.."
    };
    static readonly string[] Pilot={
        "..aa..",".abbc.","saaabc","rrrff.",".wkkt.",".aakk.","..ak.."
    };
    static readonly string[] Tunic={
        ".rrff.","wrmmmb","samssa","samsas",".saaa.",".bbbc.",".wrwr.","wrwrfr","wsrsrw"
    };
    const string Code="nsambcdgkwrft";
    static readonly int[] Ink={Navy,Shade,0x543638,Mail,Bronze,Brass,0xE4B764,Rim,Skin,Wine,Cloth,Fold,0xE6A779};
    static void Plate(Tile b,string[] sprite,int x,int y){
        for(int j=0;j<sprite.Length;j++)for(int i=0;i<sprite[j].Length;i++){
            int key=Code.IndexOf(sprite[j][i]);
            if(key>=0)b.Put(x+i-2,y+j,Ink[key],.53+.07*(key%4));
        }
    }
    static void Sailor(Tile b,int baseX,int x,int y,double t,bool pilot,int index){
        for(int side=-1;side<=1;side+=2){
            int ankle=baseX+side*3,knee=ankle+1;
            int leather=side<0?Shade:0x664034;
            for(int i=0;i<2;i++){
                b.Line(x+i,y+6,knee+i,31,i==0?Navy:leather,.41);
                b.Line(knee+i,31,ankle+i,35,i==0?Navy:leather,.47);
            }
            b.Line(ankle,Deck,ankle+2,Deck,Navy,.35);
            b.Put(knee+1,32,side<0?Wood:Bronze,.52);
        }
        // A staggered hem breaks up the repeated deck silhouettes.
        for(int j=0;j<=10;j++){
            int k=x-2-R((pilot ? .14 : .31)*j+.13*j*S(t-j*.51));
            b.Line(k,y-1+j,x,y-1+j,Wine,.22);
            if(j<9)b.Put(k,y-1+j,j<3?Fold:Cloth,.33);
            if(j<6)b.Put(k+1,y-1+j,Cloth,.3);
        }
        Plate(b,Tunic,x,y-1);
        Plate(b,pilot?Pilot:Helmet,x,y-7);
        if(!pilot){
            b.Put(x-2,y-6,index%2==0?Wine:Wood,.49);
            b.Put(x-1,y-7,index%2==0?Cloth:Wood,.52);
            b.Put(x+2,y-5,index%2==0?Brass:Bronze,.66);
        }
    }
    static void Bow(Tile b,int x,int y,int f,bool volley,int index){
        // Angle, extension, draw and recoil share a rotating local basis.
        int[] angle={30,6,-21,-45,-45,-45,-45,-45,-48,-43,-45,-34,-16,4,22,30};
        double a=(volley?angle[f]:30)*Tau/360;
        int draw=volley?new[]{4,4,4,4,5,7,9,10,2,5,3,4,4,4,4,4}[f]:4;
        int lift=volley?new[]{3,2,0,-3,-4,-4,-4,-4,-5,-4,-4,-2,0,2,3,3}[f]:3;
        int gx=x+(lift>=2?6:7),gy=y+lift;
        int hx=gx-R(draw*C(a)),hy=gy-R(draw*S(a));
        int length=draw>7?6:7;
        int bend=draw>7?4:3;
        b.Line(x+2,y+1,gx,gy,Shade,.46);
        b.Line(x+2,y,gx,gy-1,Wood,.49);
        for(int s=-1;s<=1;s+=2){
            int ex=gx-R(bend*C(a)+s*length*S(a)),ey=gy+R(-bend*S(a)+s*length*C(a));
            b.Line(ex,ey,hx,hy,0xC29978,.22);
            int px=gx,py=gy;
            for(int j=1;j<=length;j++){
                double u=j/(double)length;
                int bx=gx-R(bend*u*u*C(a)+s*j*S(a)),by=gy+R(-bend*u*u*S(a)+s*j*C(a));
                b.Line(px,py,bx,by,j<=2?0x5D3530:j==length?Brass:s<0?0x9C5D35:Wood,.47);
                px=bx;py=by;
            }
        }
        bool loaded=!volley||f<8||f>=13;
        if(loaded){
            int shaft=lift>=2?9:12;
            int tx=hx+R(shaft*C(a)),ty=hy+R(shaft*S(a));
            b.Line(hx,hy,tx,ty,0xE0AB65,.37);
            b.Put(tx,ty,0xE1C39A,.42);
            if(volley&&f>=4&&f<=7){
                b.Put(tx,ty-1,Orange);b.Put(tx-1,ty,Red);
                b.Put(tx+1,ty,Orange);b.Put(tx,ty,Light);
                b.Put(tx-1+(f+index)%2,ty-2,Gold);
            }
        }else if(f<=10){
            int age=f-8;
            for(int j=0;j<3;j++){
                int dx=1+age*2+j;
                b.Put(gx+dx,gy-2-age*2-((j*3+index)%5),j==1?Light:Orange);
            }
        }
        int elbow=volley&&f>=4&&f<=10?x-4:x+1;
        int eyArm=elbow<x?y+4:y+5;
        b.Line(x-1,y+1,elbow,eyArm,Navy,.59);
        b.Line(x,y+1,elbow+1,eyArm,Mail,.62);
        if(volley&&f>=8&&f<=12){hx=x-2+(f-8);hy=y+(f-8);}
        b.Line(elbow,eyArm,hx,hy,Wood,.56);
        b.Line(elbow,eyArm-1,hx,hy-1,Skin,.62);
        b.Put(hx,hy,0xDC9972,.71);b.Put(gx,gy,Skin,.58);
        b.Put(x-1,y,Steel,.72);b.Put(x,y,Mail,.71);
    }
    static void Crew(Tile b,int f,bool volley){
        double t=f*Tau/16;
        int pilot=6+R(.69*S(t)),py=20+R(.66*C(t));
        Sailor(b,6,pilot,py,t,true,0);
        int handle=11+R(S(t));
        b.Line(1,35,handle,19,Wood,.43);
        b.Line(2,35,handle+1,19,Bronze,.48);
        b.Line(pilot,py,handle-2,23,Skin,.71);
        b.Line(pilot,py+1,handle-3,25,Wood,.69);
        b.Put(handle-2,23,Brass,.74);
        for(int i=0;i<5;i++){
            double wave=t+i*.66;
            int anchor=18+i*15;
            int x=anchor+R(.68*S(wave));
            int y=21+R(.61*C(wave)+.18*S(2*t+i*1.53));
            if(volley&&f>=3&&f<=10){y=20+(i%2);x=anchor+(f==8?-1:0);}
            Sailor(b,anchor,x,y,2*t+i*1.7,false,i);
            Bow(b,x,y,f,volley,i);
        }
    }

    static void Export(string dir,string name,int w,int h,Action<Tile,int> draw,bool loop=true){
        Canvas sheet=new Canvas(4*w,4*h),normals=new Canvas(4*w,4*h);
        var hashes=new HashSet<long>();
        for(int f=0;f<16;f++){
            var tile=new Tile(w,h);
            draw(tile,f);
            if(loop&&f==0){
                var wrap=new Tile(w,h);
                draw(wrap,16);
                for(int j=0;j<w*h;j++)
                    Check(tile.data[j]==wrap.data[j]&&Math.Abs(tile.z[j]-wrap.z[j])<1e-8,name+" loop seam");
            }
            int x=w*(f%4),y=h*(f/4);
            Canvas normal=tile.Normal(tile.z);
            long hash=17;
            for(int j=0;j<w*h;j++){
                Check((tile.data[j]==0)==(normal.data[j]==0),name+" normal mask");
                hash=unchecked(hash*31+tile.data[j]);
            }
            Check(hashes.Add(hash),name+" duplicate F"+(f+1));
            int last=Array.FindLastIndex(tile.data,c=>c!=0);
            Check(last>=0,name+" empty");
            if(w==96)Check(last/w==Deck,name+" contact");
            sheet.Blit(tile,x,y);normals.Blit(normal,x,y);
        }
        string path=Path.Combine(dir,name+"_16f_Sheet");
        sheet.Save(path+".png");normals.Save(path+"_NormalMap.png");
        Console.WriteLine("{0} | {1}x{2} | 16 unique | PNG and normal verified",name,4*w,4*h);
    }
    public static void Main(string[] args){
        string dir=Path.Combine(args[0],@"Assets\Art\Era1\PropsAnim");
        Directory.CreateDirectory(dir);
        Export(dir,"VFX_BrazierFire",32,40,Fire);
        Export(dir,"VFX_WatchtowerSmoke",48,72,Smoke);
        Export(dir,"PROP_ShipArcherCrew_Idle",96,40,(b,f)=>Crew(b,f,false));
        Export(dir,"PROP_ShipArcherCrew_Volley",96,40,(b,f)=>Crew(b,f,true),false);
        Export(dir,"VFX_FireArrow",24,12,Arrow);
    }
}
