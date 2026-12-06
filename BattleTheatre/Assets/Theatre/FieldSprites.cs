using System.Collections.Generic;
using UnityEngine;
using WarringStates.BattleCore;

namespace Hexi
{
    // Small cut-paper silhouettes. Coordinates are in a 96 x 88 design space, facing right.
    internal sealed class Cutout
    {
        const int W=96,H=88;
        readonly Color32[] pixels=new Color32[W*H];
        public static Color Ink(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        void Poly(Color c, params int[] xy)
        {
            int minX=W,maxX=0,minY=H,maxY=0;
            for(int i=0;i<xy.Length;i+=2){minX=Mathf.Min(minX,xy[i]);maxX=Mathf.Max(maxX,xy[i]);minY=Mathf.Min(minY,xy[i+1]);maxY=Mathf.Max(maxY,xy[i+1]);}
            for(int y=Mathf.Max(0,minY);y<=Mathf.Min(H-1,maxY);y++)
            for(int x=Mathf.Max(0,minX);x<=Mathf.Min(W-1,maxX);x++){
                bool inside=false;int j=xy.Length-2;
                for(int i=0;i<xy.Length;j=i,i+=2){
                    int a=xy[i],b=xy[i+1],d=xy[j],e=xy[j+1];
                    if((b>y)!=(e>y) && x<a+(y-b)*(d-a)/(float)(e-b))inside=!inside;
                }
                if(inside)pixels[y*W+x]=c;
            }
        }
        void Stroke(Color c,int x,int y,int u,int v,float r)
        {
            var a=new Vector2(x,y);var b=new Vector2(u,v);var delta=b-a;
            for(int j=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(y,v)-r));j<=Mathf.Min(H-1,Mathf.CeilToInt(Mathf.Max(y,v)+r));j++)
            for(int i=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(x,u)-r));i<=Mathf.Min(W-1,Mathf.CeilToInt(Mathf.Max(x,u)+r));i++){
                var p=new Vector2(i,j);var t=Mathf.Clamp01(Vector2.Dot(p-a,delta)/Mathf.Max(1,delta.sqrMagnitude));
                if((p-a-delta*t).sqrMagnitude<=r*r)pixels[j*W+i]=c;
            }
        }
        Sprite Bake(string name,float ppu,Vector2 pivot){
            var t=new Texture2D(W,H,TextureFormat.RGBA32,false){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            t.SetPixels32(pixels);t.Apply(false,true);
            var s=Sprite.Create(t,new Rect(0,0,W,H),pivot,ppu,0,SpriteMeshType.FullRect);s.name=name;return s;
        }
        public static Sprite Catapult(){
            var d=new Cutout();var wood=Ink("805a36");var iron=Ink("373b32");var rope=Ink("d3b37d");
            d.Stroke(iron,14,17,79,17,4);d.Stroke(wood,21,19,39,50,3);d.Stroke(wood,64,19,39,50,3);
            d.Stroke(rope,16,16,69,16,1);d.Stroke(iron,21,39,81,69,3);d.Stroke(wood,22,40,82,70,1.5f);
            d.Stroke(rope,81,69,86,48,1);d.Poly(iron,77,49,92,50,87,43,81,43);
            d.Poly(wood,14,40,27,42,26,28,16,27);
            foreach(int x in new[]{22,66}){d.Stroke(iron,x,13,x,13,8);d.Stroke(wood,x,13,x,13,5);d.Stroke(rope,x,13,x,13,2);}
            return d.Bake("投石车",26,new Vector2(.5f,.06f));
        }
        public static Sprite Soldier(UnitType type,bool red,int pose){
            var d=new Cutout();var dark=Ink("242a29");var iron=Ink("58605b");var glint=Ink("b5baa0");var skin=Ink("c6a17b");
            var cloth=Ink(red?"953e30":"255d5d");var light=Ink(red?"c76947":"54928a");var gold=Ink("d6ad67");
            bool horse=type==UnitType.Cavalry;int h=horse?16:0;
            if(horse){
                var hide=Ink(pose==0?"6c4b38":"765840");var mane=Ink("38332c");
                d.Poly(mane,24,28,15,25,5,15,2,18,11,33,24,37);
                for(int k=0;k<4;k++){int x=k<2?28+k*6:60+(k-2)*6;int step=(k+pose)%2==0?7:-6;
                    d.Stroke(k%2==0?dark:hide,x,27,x+step,14,2.5f);d.Stroke(dark,x+step,14,x+step+3,4,1.8f);}
                d.Poly(hide,17,32,25,44,54,42,64,49,70,57,79,57,86,48,91,42,86,38,76,43,70,39,65,29,60,22,37,20,23,24);
                d.Poly(mane,54,42,64,52,68,61,77,62,72,56,65,45,61,39);
                d.Poly(gold,70,47,74,48,88,41,86,39);d.Poly(cloth,33,41,60,42,56,24,36,25);
            } else {
                int stride=pose==0?4:-4;d.Stroke(dark,36,23,36-stride,5,3.5f);d.Stroke(iron,45,23,46+stride,6,3.6f);
                d.Stroke(dark,36-stride,4,40-stride,4,2.5f);d.Stroke(dark,46+stride,4,51+stride,4,2.5f);
            }
            d.Poly(cloth,30,24+h,32,44+h,39,51+h,47,51+h,51,44+h,53,24+h,49,19+h,30,21+h);
            d.Poly(iron,34,43+h,38,50+h,47,50+h,49,35+h,34,34+h);d.Stroke(gold,33,31+h,49,32+h,1.3f);
            d.Poly(skin,39,50+h,39,59+h,49,59+h,51,55+h,48,50+h);
            d.Poly(dark,33,56+h,35,62+h,40,66+h,46,65+h,49,61+h,52,57+h,45,58+h,37,55+h);
            d.Stroke(glint,36,61+h,43,64+h,1);d.Poly(light,38,65+h,39,70+h,33,74+h,46,71+h,44,65+h);
            if(type==UnitType.Shield){
                d.Poly(dark,36,20,47,13,61,19,64,45,56,52,40,48);
                d.Poly(light,39,22,48,16,59,21,61,44,54,49,42,46);d.Poly(cloth,50,17,59,21,61,44,54,49,51,46);
                d.Stroke(gold,42,45,55,48,1.5f);d.Stroke(gold,49,20,52,44,1.1f);
                d.Poly(glint,47,34,51,38,55,34,51,30);
                d.Stroke(dark,52,42,65,59,1.3f);
            } else if(type==UnitType.Archer){
                d.Stroke(dark,51,44,64,54,1.6f);d.Stroke(gold,60,61,67,50,1.5f);d.Stroke(gold,67,50,67,39,1.5f);d.Stroke(gold,67,39,61,28,1.5f);
                d.Stroke(glint,60,61,55,43,.6f);d.Stroke(glint,55,43,61,28,.6f);
                d.Stroke(dark,49,43,78,44,1);d.Stroke(iron,30,35,25,57,2.6f);
            } else {
                int tip=type==UnitType.Spear?(pose==2?44:65):69;
                d.Stroke(dark,18,30+h,84,tip+h,1.5f);d.Poly(glint,79,tip-4+h,94,tip+4+h,82,tip+1+h);
                d.Stroke(skin,48,39+h,55,43+h,1.8f);
            }
            return d.Bake(type.ToString(),horse?37:38,new Vector2(.46f,.045f));
        }
        public static Sprite Casualty(bool red,bool wounded){
            var d=new Cutout();var iron=Ink("333b36");var cloth=Ink(red?"994536":"2f6767");
            var trim=Ink(red?"d38260":"83aca0");var skin=Ink("d1aa82");var leather=Ink("715541");
            if(wounded){
                // A slumped soldier supporting his weight with one hand, knee drawn up.
                d.Stroke(iron,30,13,49,14,4);d.Stroke(iron,49,14,56,26,4);d.Stroke(leather,56,25,65,8,3);
                d.Poly(cloth,29,16,37,37,47,39,55,30,46,19,40,12);
                d.Stroke(trim,38,32,49,25,2);d.Stroke(skin,49,26,57,17,2);
                d.Stroke(leather,34,28,24,12,3);d.Stroke(skin,24,12,19,9,2);
                d.Poly(skin,40,36,44,46,54,44,54,38,50,32);
                d.Poly(iron,40,43,44,50,51,52,57,46,57,42);
                d.Stroke(trim,44,48,51,49,1.4f);
            }else{
                // Prone, with a fallen helmet and a bent leg visible in silhouette.
                d.Stroke(iron,44,15,27,22,4);d.Stroke(leather,27,22,12,13,3);
                d.Stroke(iron,44,13,29,11,4);d.Stroke(leather,29,11,14,8,3);
                d.Poly(cloth,36,11,39,21,57,23,65,17,59,11,48,8);
                d.Stroke(trim,45,12,48,21,2);d.Stroke(skin,56,17,68,8,2);
                d.Poly(skin,59,19,65,25,73,23,75,16,68,13);
                d.Poly(iron,66,24,72,28,78,25,79,19,74,17);
                d.Stroke(trim,71,26,76,24,1);
            }
            return d.Bake(wounded?"负伤支膝":"倒地士卒",32,new Vector2(.48f,.1f));
        }
        public static Sprite Flag(bool red){
            var d=new Cutout();var baseC=Ink(red?"8a3329":"195354");var trim=Ink("dfbc76");
            d.Stroke(Ink("44392b"),24,2,24,82,1.55f);d.Poly(trim,21,78,24,87,27,78);
            d.Poly(baseC,25,76,77,69,66,61,82,50,66,51,73,41,25,49);d.Stroke(trim,27,74,74,68,1);d.Stroke(trim,27,50,66,44,1);
            d.Poly(trim,39,61,48,68,56,61,47,54);d.Poly(baseC,43,61,48,65,52,61,47,58);
            return d.Bake("军旗",27,new Vector2(.25f,0));
        }
        public static Sprite Haze(){
            var d=new Cutout();
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){float xx=(x-48)/47f, yy=(y-43)/42f;
                float k=Mathf.Clamp01(1-xx*xx-yy*yy);d.pixels[y*W+x]=new Color(1,1,1,k*k);}
            return d.Bake("浮尘",50,new Vector2(.5f,.5f));
        }
    }
}
