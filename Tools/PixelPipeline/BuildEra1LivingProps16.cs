using System;
using System.Collections.Generic;
using System.IO;
using Canvas = BuildKingdomHero16.Canvas;

// All motion is sampled directly on the target grid. A one-pixel transparent
// gutter keeps every cell independent, including the relief gradients.
public static class BuildEra1LivingProps16
{
    const double Tau=2*Math.PI;
    const int Deck=43, Orange=0xFF9933, Light=0xFFF5CC;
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
    const int Cinder=0x6E3D42,Ember=0x965548,Plum=0x2B2336,
              Slate=0x473C56,Mauve=0x796682,Sunset=0xA68B9E;

    // Intersect round volumes on one depth buffer. Each cap has its own
    // lit upper-left shoulder and a dark overhang on the lee side.
    static void Lobe(Tile b,double cx,double cy,double r,double front,double t){
        if(r<.7)return;
        for(int y=Math.Max(4,R(cy-r));y<=Math.Min(66,R(cy+r));y++)
        for(int x=R(cx-r);x<=R(cx+r);x++){
            double u=(x-cx)/r,v=(y-cy)/r,d=1-u*u-v*v;
            if(d<=0)continue;
            double nz=Math.Sqrt(d),z=.08+.075*(front+r*nz);
            if(z<=b.z[y*b.w+x])continue;
            // Offset circles carve curved rims, including at internal folds.
            double rim=Sq(u-.22)+Sq(v-.35);
            double shade=Sq(u+.21)+Sq(v+.34);
            int c=rim>1.48?Sunset:rim>.94?Mauve:shade>.88?Plum:Slate;
            double heat=y+.95*S(.65*x-t);
            if(heat>55)c=shade>1.08||heat>61&&rim<.84?Ember:Cinder;
            else if(heat>49&&shade>1.08)c=Cinder;
            b.Put(x,y,c,z);
        }
    }
    static void Smoke(Tile b,int f){
        double phase=f/16.0,t=Tau*phase;
        Lobe(b,8,65,2.7,0,t);
        // One new billow per turn. Both ends shrink to zero before the
        // emitter index wraps. A travelling bend follows the rising mass.
        for(int i=0;i<7;i++){
            double u=(i+Frac(phase))/7.0;
            double curl=12*u-t;
            double x=9+19*Math.Pow(u,1.65)+(1.4+1.8*u)*S(curl);
            double y=68-49*u;
            double r=(4.2+3.8*S(Math.PI*u)-2.1*Math.Pow(1-u,4))*Math.Min(1,Math.Min(10*u,10*(1-u)));
            Lobe(b,x,y,r,0,t);
            for(int j=0;j<5;j++){
                double a=j*Tau/5+5*u+.26*S(t+j);
                double size=r*(.51+.115*C(3*a+u*8));
                double offset=r*(.79+.12*S(3*a+2*u));
                Lobe(b,x+offset*C(a),y+offset*S(a),size,.49*r,t);
            }
            Lobe(b,x+.32*r*C(curl),y+.37*r*S(curl),.59*r,.7*r,t);
        }
        // Break the crown into progressively smaller tufts. The upward
        // pulse reaches each successive tuft later in the same wind cycle.
        for(int j=0;j<2;j++){
            double wave=t-1.9*j;
            double x=33+9*j+1.4*S(wave);
            double y=13.2-8.4*j-.75*S(wave);
            double r=3.2-1.4*j+.33*C(wave);
            Lobe(b,x,y,r,0,t);
            Lobe(b,x-.88*r,y+.28*r,.68*r,.2*r,t);
            Lobe(b,x+.73*r,y-.42*r,.63*r,.16*r,t);
        }
    }

    // Count filled pixels between each scanline's first and last ink.
    // A checkerboard has ~50% coverage and diagonal-only 2x2 blocks.
    static void AuditSmoke(Tile b,int f){
        int ink=0,span=0,alternating=0;
        for(int y=1;y<b.h;y++){
            int lo=b.w,hi=-1;
            for(int x=1;x<b.w;x++){
                int i=y*b.w+x;
                bool a=b.data[i]!=0,l=b.data[i-1]!=0;
                if(a){lo=Math.Min(lo,x);hi=x;ink++;}
                if(a!=l&&a==(b.data[i-b.w-1]!=0)&&l==(b.data[i-b.w]!=0))alternating++;
            }
            if(hi>=lo)span+=hi-lo+1;
        }
        // The transparent gutter must reach every background pixel.
        // Four-connected islands are one column and two or three wisps.
        bool[] seen=new bool[b.data.Length];
        int clouds=0,voids=0;
        var queue=new Queue<int>();
        int[] step={-1,1,-b.w,b.w};
        for(int k=0;k<seen.Length;k++){
            if(seen[k])continue;
            bool solid=b.data[k]!=0;
            if(solid)clouds++;else voids++;
            seen[k]=true;queue.Enqueue(k);
            while(queue.Count>0){
                int i=queue.Dequeue();
                foreach(int delta in step){
                    int j=i+delta;
                    if(j<0||j>=seen.Length||Math.Abs(i%b.w-j%b.w)>1)continue;
                    if(seen[j]||(b.data[j]!=0)!=solid)continue;
                    seen[j]=true;queue.Enqueue(j);
                }
            }
        }
        Console.WriteLine("Smoke F{0:00} | {1} opaque | {2:P1} row fill | {3} alternating | {4} holes | {5} wisps",
                          f+1,ink,ink/(double)span,alternating,voids-1,clouds-1);
        Check(ink>400&&ink>=span*.94&&alternating==0&&voids==1&&clouds>=3&&clouds<=4,
              "Smoke coverage F"+(f+1));
    }

    static void Beacon(Tile b,int f){
        double t=Tau*f/16;
        for(int h=0;h<20;h++)for(int x=-9;x<=9;x++){
            double heat=0;
            for(int k=-1;k<=1;k++){
                double phase=t*2+2.6*k;
                double u=h/(16-5*Math.Abs(k)+2.2*S(phase)+1.35*C(3*t+k));
                if(u>=1)continue;
                double axis=3.55*k+u*(1.5+1.9*S(phase-h*.59)+S(t-h*.34));
                double r=(4.45-.9*Math.Abs(k))*Math.Pow(1-u,.72);
                heat=Math.Max(heat,(1-.66*u)*(1-Math.Abs(x-axis)/(r+.3)));
            }
            if(heat<.06)continue;
            b.Put(12+x,22-h,h==0?Coal:heat<.2?Red:heat<.42?Amber:heat<.68?Gold:White,.15+.3*heat);
        }
        for(int j=0;j<3;j++){
            double u=Frac(f/16.0+j/3.0);
            b.Put(12+(j==1?-6:j==2?2:6)+R(1.5*S(t+j)+u),2+R(11*(1-u)),u<.5?Gold:Amber);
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
        for(int j=0;j<13;j++){
            double u=j/12.0;
            int mid=R(6+u*(1.25*S(2*t-j*.72)-1.7));
            int w=R((1-u)*(2.45+.65*S(3*t-j*.71)));
            for(int y=-w;y<=w;y++)
                b.Put(20-j,mid+y,y==w&&w>0?0x7A141E:Math.Abs(y)==w?0xFF7722:0xFFD859);
        }
        b.Line(17,7,21,7,0x7A141E);
        b.Line(15,6,22,6,0xFFFCE0);b.Line(17,5,21,5,0xFFFCE0);
        b.Line(19,6,21,6,0xFFFFFF);b.Put(20,5,0xFFFFFF);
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
        "..bcg.",".abcdg","aabcdd","ssbcgg",".abnkg",".acnkb","..akt."
    };
    static readonly string[] Pilot={
        "..aa..",".abbc.","saaabc","rrrff.",".wkkt.",".aakk.","..ak.."
    };
    static readonly string[] Tunic={
        ".rrff.","wrmmmb","samssa","samsas",".saaa.",".bbbc.",".wrwr.","wrwrfr","wsrsrw"
    };
    const string Code="nsambcdgkwrft";
    static readonly int[] Ink={Navy,Shade,0x543638,Mail,Bronze,Brass,0xF3D58A,0xFFF2C1,Skin,Wine,Cloth,Fold,0xE6A779};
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
                b.Line(x+i,y+6,knee+i,36,i==0?Navy:leather,.41);
                b.Line(knee+i,36,ankle+i,42,i==0?Navy:leather,.47);
            }
            b.Line(ankle,Deck,ankle+2,Deck,Navy,.35);
            b.Line(knee+1,36,ankle+1,40,side<0?Mail:Steel,.52);
            b.Put(ankle+2,42,Wood,.49);
            b.Put(knee+1,37,side<0?Wood:Bronze,.52);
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
        if(pilot){
            b.Line(x-2,y-6,x-5,y-4,Fold,.34);
        }else{
            int tip=x-3-index%3;
            b.Line(tip,y-7,x,y-8,Cloth,.42);
            b.Line(x-2,y-9,x+2-index%2,y-9,0xDA4244,.58);
            b.Line(x-1,y-8,x+2,y-8,Fold,.57);
            b.Put(x+1,y-9,0xFF8761,.7);
            b.Put(x,y+4,Rim,.72);
            if(index==0||index==3)b.Line(x-3,y-8,x-4,y-5,Fold,.49);
            if(index==2)b.Line(x-2,y-7,x-4,y-7,Brass,.6);
            if(index==4)b.Put(x-2,y-8,Gold,.65);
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
        int gx=x+(lift>=2?7:8),gy=y+lift;
        int hx=gx-R(draw*C(a)),hy=gy-R(draw*S(a));
        int length=draw>7?7:8;
        int bend=draw>7?5:4;
        b.Line(x+2,y+1,gx,gy,Shade,.46);
        b.Line(x+2,y,gx,gy-1,Wood,.49);
        for(int s=-1;s<=1;s+=2){
            int ex=gx-R(bend*C(a)+s*length*S(a)),ey=gy+R(-bend*S(a)+s*length*C(a));
            b.Line(ex,ey,hx,hy,0xAF8581,.22);
            int px=gx,py=gy;
            for(int j=1;j<=length;j++){
                double u=j/(double)length;
                int bx=gx-R(bend*u*u*C(a)+s*j*S(a)),by=gy+R(-bend*u*u*S(a)+s*j*C(a));
                b.Line(px,py,bx,by,j==1?0x6B382C:j==length?Rim:s<0?0xF0AA58:0xCD7540,.47);
                px=bx;py=by;
            }
        }
        bool loaded=!volley||f<8||f>=13;
        if(loaded){
            int shaft=lift>=2?10:draw>=7?16:14;
            int tx=hx+R(shaft*C(a)),ty=hy+R(shaft*S(a));
            b.Line(hx,hy,tx,ty,0xE0AB65,.37);
            b.Put(tx,ty,0xE1C39A,.42);
            if(volley&&f>=2&&f<=7){
                b.Put(tx,ty-1,Orange);
                b.Put(tx+1,ty,Orange);
                b.Put(tx,ty+1,Red);b.Put(tx-1,ty-1,Gold);
                b.Put(tx-1+(f+index)%2,ty-2,Gold);
                b.Put(tx-1,ty,0xFFFCE0);b.Put(tx,ty,0xFFFFFF);
                b.Put(tx-2,ty-2-(f+index)%2,Amber);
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
        int pilot=8+R(.69*S(t)),py=23+R(.66*C(t));
        Sailor(b,8,pilot,py,t,true,0);
        int handle=14+R(S(t));
        b.Line(1,41,handle,21,Wood,.43);
        b.Line(2,41,handle+1,21,Bronze,.48);
        b.Line(pilot,py,handle-2,23,Skin,.71);
        b.Line(pilot,py+1,handle-3,25,Wood,.69);
        b.Put(handle-2,23,Brass,.74);
        for(int i=0;i<5;i++){
            double wave=t+i*.66;
            int anchor=23+i*21;
            int x=anchor+R(.68*S(wave));
            int y=25+R(.61*C(wave)+.18*S(2*t+i*1.53));
            if(volley&&f>=3&&f<=10){y=24+(i%3==1?1:0);x=anchor+(f==8?-1:0);}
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
            if(name=="VFX_WatchtowerSmoke")AuditSmoke(tile,f);
            if(w==24&&h==12){
                for(int u=18;u<=21;u++)for(int v=5;v<=6;v++){
                    int core=tile.data[v*w+u];
                    Check(core==0xFFFCE0||core==0xFFFFFF,name+" core");
                }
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
            if(w==128)Check(last/w==Deck,name+" contact");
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
        Export(dir,"VFX_WatchtowerFlame",24,24,Beacon);
        Export(dir,"VFX_WatchtowerSmoke",48,72,Smoke);
        Export(dir,"PROP_ShipArcherCrew_Idle",128,48,(b,f)=>Crew(b,f,false));
        Export(dir,"PROP_ShipArcherCrew_Volley",128,48,(b,f)=>Crew(b,f,true),false);
        Export(dir,"VFX_FireArrow",24,12,Arrow);
    }
}
