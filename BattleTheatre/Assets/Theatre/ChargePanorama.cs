using UnityEngine;
using UnityEngine.UI;
using WarringStates.BattleCore;

namespace Hexi
{
    // Project a staged reenactment into the letterbox. Positions use a 1600 x 620 film gate.
    internal sealed class ChargePanorama : MaskableGraphic
    {
        public float Age;
        public bool Routed;
        public UnitType EnemyUnit;
        VertexHelper mesh;
        Vector2 origin,scale;
        static Color Ink(string hex)=>Cutout.Ink(hex);
        static readonly Color night=Ink("202c33"), mist=Ink("cfaa80"), light=Ink("ffde97"),
            earth=Ink("695c50"), ridge=Ink("777b72"), leather=Ink("312c29"),
            near=Ink("282b2a"), bronze=Ink("ab8652"), cloak=Ink("386060"), scarlet=Ink("793c35");
        static float Wave(float x)=>Mathf.Sin(x);
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void V(float x,float y,Color c)=>mesh.AddVert(origin+Vector2.Scale(new Vector2(x,y),scale),c,Vector2.zero);
        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color lo,Color hi){
            int n=mesh.currentVertCount;V(a.x,a.y,lo);V(b.x,b.y,lo);V(c.x,c.y,hi);V(d.x,d.y,hi);
            mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
        }
        void RectFill(float x,float y,float w,float h,Color lo,Color hi)=>Quad(new Vector2(x,y),new Vector2(x+w,y),new Vector2(x+w,y+h),new Vector2(x,y+h),lo,hi);
        void Disc(float x,float y,float w,float h,Color core,Color edge,int steps=30){
            int n=mesh.currentVertCount;V(x,y,core);
            for(int i=0;i<=steps;i++){
                float a=i*2*Mathf.PI/steps;V(x+Mathf.Cos(a)*w,y+Mathf.Sin(a)*h,edge);
                if(i>0)mesh.AddTriangle(n,n+i,n+i+1);
            }
        }
        static Color Alpha(Color c,float a){c.a=a;return c;}
        void Stroke(Vector2 a,Vector2 b,float w,float tip,Color c){
            var normal=Vector2.Perpendicular((b-a).normalized);
            Quad(a-normal*w,b-normal*tip,b+normal*tip,a+normal*w,c,c);
        }
        void Flag(float x,float y,float size,float phase,Color cloth,float tilt=0){
            var top=new Vector2(x+tilt,y+size);
            Stroke(new Vector2(x,y),top+Vector2.up*size*.10f,size*.011f,size*.006f,leather);
            for(int i=0;i<13;i++){
                float u=i/13f,v=(i+1)/13f;
                Vector2 Hem(float f)=>top+new Vector2(-size*.56f*f,-size*(.045f*f+.068f*Wave(phase-5*f)*f));
                var a=Hem(u);var b=Hem(v);var ac=a-Vector2.up*(size*(.31f-.14f*u));var bc=b-Vector2.up*(size*(.31f-.14f*v));
                var shaded=Color.Lerp(cloth,bronze,.11f+.1f*Wave(phase-6*u));
                Quad(ac,bc,b,a,shaded,shaded);Stroke(a,b,size*.005f,size*.005f,bronze);
            }
        }
        void Landscape(float slide){
            RectFill(-160,0,1920,620,mist,night);
            Disc(1060-slide*.12f,410,370,300,Alpha(light,.35f),Alpha(light,0),56);
            Disc(1060-slide*.12f,410,57,57,light,Ink("ecc693"),48);
            for(int layer=0;layer<3;layer++){
                Color c=Color.Lerp(ridge,earth,.28f*layer);
                float Height(float x){float z=x+slide*(.08f+layer*.14f);return 277-layer*38+40*Wave(z*.004f+layer)+17*Wave(z*.013f+layer*2)+7*Wave(z*.035f);}
                for(int x=-160;x<1760;x+=16)
                    Quad(new Vector2(x,0),new Vector2(x+16,0),new Vector2(x+16,Height(x+16)),new Vector2(x,Height(x)),c,Color.Lerp(c,mist,.52f-layer*.1f));
            }
            RectFill(-160,0,1920,174,near,earth);
            for(int i=0;i<29;i++){
                float x=Mathf.Repeat(i*77-slide*.4f,1930)-160;
                float h=29+10*Wave(i*11.2f);
                Flag(x,168,h,Age*3+i,Color.Lerp(scarlet,earth,.57f));
                for(int j=0;j<5;j++)Stroke(new Vector2(x+j*5,166),new Vector2(x+j*5-3,178+j%3*3),1.7f,.5f,earth);
            }
            for(int i=0;i<19;i++){
                float x=Mathf.Repeat(i*155+Age*(13+i%4*6)-slide*.55f,2010)-205;
                Disc(x,166+Wave(i*3+Age*.5f)*24,120+i%4*13,12+i%5*3,Alpha(mist,.12f),Alpha(mist,0),18);
            }
        }
        void Horse(float x,float y,float k,float phase,bool rear){
            Vector2 P(float a,float b)=>new Vector2(x+a*k,y+b*k);
            void Line(float a,float b,float c,float d,float w,float taper,Color color)=>Stroke(P(a,b),P(c,d),w*k,taper*k,color);
            void Oval(float a,float b,float w,float h,Color color)=>Disc(x+a*k,y+b*k,w*k,h*k,color,color,24);
            float bob=3*Wave(phase);
            if(rear){
                for(int n=-1;n<=1;n+=2){
                    Line(15*n,46,21*n,20,7,3.7f,leather);Line(21*n,20,18*n,1,4,3,leather);
                    Line(9*n,70,12*n,38,6,4,near);Line(12*n,38,10*n,13,3,2,near);
                }
                Oval(0,61,26,30,leather);Oval(4,88,17,22,near);
                Line(-2,60,-6,38,5,4,night);Line(-6,38,-14-4*Wave(phase),23,4,1,night);
                Oval(1,118+bob,12,15,near);Line(9,104,19,89,5,3,leather);
                Line(15,32,36,156,1.6f,.8f,bronze);Line(36,156,39,168,2,.15f,light);
                Quad(P(-12,121+bob),P(9,117+bob),P(-2,76),P(-36-8*Wave(phase),69),cloak,near);
                Oval(0,141+bob,9,10,near);Oval(-1,151+bob,4,3,bronze);return;
            }
            // Two offset pairs of articulated legs; the near hoof lands after the far one.
            for(int i=0;i<4;i++){
                float hip=i%2==0?-29:32;
                float v=phase+(i%2)*2.55f+(i/2)*1.05f;
                float knee=hip+Wave(v)*23,hoof=knee+Wave(v-.9f)*24;
                float ky=28+12*Mathf.Max(0,-Wave(v)),hy=4+21*Mathf.Max(0,-Wave(v-.9f));
                var leg=i<2?night:leather;
                Line(hip,59+bob,knee,ky,7,4,leg);Line(knee,ky,hoof,hy,4.5f,2.8f,leg);
                Line(hoof,hy,hoof+6,hy-1,3,2,near);
            }
            Oval(-22,61+bob,27,20,leather);Oval(9,65+bob,38,18,leather);
            Quad(P(17,62+bob),P(42,60+bob),P(59,93+bob),P(45,104+bob),leather,leather);
            Line(41,86+bob,51,104+bob,7,4,near);
            Line(50,101+bob,73,91+bob,9,4.8f,leather);Line(50,105+bob,49,115+bob,3,1,near);
            Line(55,103+bob,57,113+bob,2.5f,.4f,near);
            Line(70,94+bob,69,88+bob,1.1f,.9f,bronze);Line(69,89+bob,20,87+bob,.8f,.7f,bronze);
            for(int j=0;j<4;j++){
                Line(-43,67+bob,-56,54+j*3,3.5f,3,near);
                Line(-56,54+j*3,-79+j*3,51+Wave(phase+j*.4f)*6,3,.5f,near);
            }
            Quad(P(-21,75+bob),P(19,76+bob),P(11,52+bob),P(-20,57+bob),scarlet,leather);
            Line(-8,85+bob,10,69+bob,6,4,night);Line(10,69+bob,6,49+bob,4.4f,3.7f,near);
            Quad(P(-12,81+bob),P(12,85+bob),P(20,108+bob),P(1,112+bob),near,cloak);
            for(int j=0;j<4;j++)Line(-5+j,86+bob+j*4,13+j,91+bob+j*4,.8f,.6f,bronze);
            Quad(P(3,110+bob),P(-3,93+bob),P(-55,83+bob+7*Wave(phase*.6f)),P(-36,102+bob),cloak,near);
            Oval(14,120+bob,8,9,leather);Line(6,126+bob,20,127+bob,2,1,bronze);
            Oval(11,131+bob,4.5f,3,near);Line(1,107+bob,16,96+bob,4,3,cloak);Line(16,96+bob,28,104+bob,3,2,leather);
            Line(-49,86+bob,107,119+bob,1.65f,.9f,bronze);Line(107,119+bob,123,124+bob,2.5f,0,light);
        }
        void Defender(float x,float y,float k,float lean,bool fallen){
            var down=new Vector2(lean,1).normalized;var cross=new Vector2(down.y,-down.x);
            Vector2 P(float a,float b)=>new Vector2(x,y)+(cross*a+down*b)*k;
            Stroke(P(-7,0),P(0,30),2.7f*k,5*k,near);Stroke(P(9,0),P(0,30),2.8f*k,5*k,near);
            Stroke(P(0,23),P(0,43),8*k,6*k,scarlet);
            var head=P(0,51);Disc(head.x,head.y,5*k,6*k,leather,near,12);
            Stroke(P(-7,55),P(7,54),1.3f*k,1*k,bronze);
            if(EnemyUnit==UnitType.Archer){
                Stroke(P(9,13),P(17,35),1.4f*k,k,bronze);Stroke(P(17,35),P(9,57),k,1.4f*k,bronze);
                Stroke(P(9,13),P(9,57),.4f*k,.4f*k,light);
            }else Stroke(P(6,0),P(fallen?-13:10,83),1.3f*k,.65f*k,bronze);
        }
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();mesh=vh;var r=rectTransform.rect;
            origin=r.min;scale=new Vector2(r.width/1600,r.height/620);
            float t=Age,run=Mathf.Clamp01((t-1.35f)/1.65f);
            float kick=Mathf.Max(0,t-Theatre.HeroContact);
            float shock=t>=Theatre.HeroContact?Mathf.Exp(-11*kick):0;
            origin+=Vector2.Scale(new Vector2(7*shock*Wave(90*t),4*shock*Wave(104*t)),scale);
            float track=t<1.35f?t*9:t<3.68f?180*run:200+16*(t-3.68f);
            Landscape(track);
            if(t<1.35f){
                Flag(1110,138,240,3*t,scarlet,-8);
                for(int i=0;i<13;i++)Defender(925+i*31,142-2*(i%3),.74f,0,false);
            }else if(t<3.68f){
                float progress=Ease(1.35f,3.33f,t);
                float x=160+1070*progress;float y=148-62*progress;
                float phase=(t-1.35f)*14;
                for(int i=0;i<17;i++){
                    float f=Ease(Theatre.HeroContact+i%4*.035f,3.65f,t);
                    float xx=910+i%6*46+(i%2==0?1:-1)*f*(65+i%4*16);
                    float yy=111+i/6*21+108*4*f*(1-f);
                    Defender(xx,yy,1.35f+i%3*.1f,(i%2==0?1:-1)*f*2.9f,f>0);
                }
                Horse(x,y,1.02f+1.9f*progress,phase,false);
                for(int i=0;i<16;i++){
                    float f=Mathf.Repeat(t*1.8f+i*.173f,1);
                    Disc(x-75-330*f,y+16+48*f+18*Wave(i),20+66*f,9+21*f,Alpha(mist,.20f*(1-f)),Alpha(mist,0),16);
                }
                // A near standard crosses the lens during the tracking shot.
                Flag(1530-210*run,0,386,4*t,leather,-56);
            }else{
                float back=Ease(3.68f,5.65f,t);
                Horse(862+42*back,128+16*back,2.32f-.44f*back,t*2.1f,true);
                for(int i=0;i<9;i++){
                    float side=i%2==0?-1:1;float xx=800+side*(280+(i/2)*93);
                    Defender(xx+(Routed?side*back*54:0),88+i%3*20,1.38f,side*(Routed?.6f:.12f),false);
                }
                Flag(259,33,192,3*t,scarlet,-99);
                Flag(1260,115,255,2*t,scarlet,16);
            }
            for(int i=0;i<56;i++){
                float x=Mathf.Repeat(i*137.1f+t*(13+i%7*4),1700)-50;
                float y=Mathf.Repeat(i*67.3f+t*(8+i%5),380);
                Stroke(new Vector2(x,y),new Vector2(x+1.2f+i%3,y+1),.8f,.25f,Alpha(light,.4f));
            }
        }
    }
}
