using System.Collections.Generic;
using UnityEngine;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    // Detached from the formation so the ranks can advance past the wounded and fallen.
    internal sealed class FieldCasualties
    {
        sealed class Figure
        {
            public SpriteRenderer Body, Shadow;
            public Sprite Rest;
            public Vector2 Start, Travel;
            public float Age, Height, Turn, Scale;
            public ImpactKind Kind;
            public bool IsStone=>Kind==ImpactKind.Stone;
        }

        const float FallDuration=.48f;
        public const float Lifetime=7;
        readonly Transform field;
        readonly Sprite blur;
        readonly Sprite[,] resting=new Sprite[2,2];
        readonly List<Figure> onGround=new List<Figure>();
        readonly Stack<Figure> pool=new Stack<Figure>();
        public bool HasStone=>onGround.Exists(f=>f.IsStone && f.Age<Lifetime-1);
        public bool HasArrow=>onGround.Exists(f=>f.Kind==ImpactKind.Arrow && f.Age<Lifetime-1);

        public FieldCasualties(Transform field,Sprite blur){
            this.field=field;this.blur=blur;
            for(int side=0;side<2;side++)for(int wound=0;wound<2;wound++)
                resting[side,wound]=Cutout.Casualty(side==1,wound==1);
        }
        Figure Create(){
            var root=new GameObject("伤亡士卒");root.transform.SetParent(field,false);
            var body=root.AddComponent<SpriteRenderer>();
            var ground=new GameObject("落地投影");ground.transform.SetParent(field,false);
            var shadow=ground.AddComponent<SpriteRenderer>();shadow.sprite=blur;shadow.sortingOrder=-3000;
            return new Figure{Body=body,Shadow=shadow};
        }
        public void Fall(SpriteRenderer rank,Vector2 foot,Vector2 away,ImpactKind kind,bool red,int slot){
            var f=pool.Count>0?pool.Pop():Create();
            f.Age=0;f.Start=foot;f.Kind=kind;
            float lateral=(slot%7-3)*.12f;
            if(away.sqrMagnitude<.01f)away=new Vector2(red?1:-1,lateral);
            f.Travel=away.normalized*(f.IsStone?1.8f+Mathf.Abs(lateral):.55f)+new Vector2(lateral,-.18f);
            f.Turn=(f.Travel.x>=0?-1:1)*(f.IsStone?113:76);
            f.Height=f.IsStone?1.15f:.24f;
            f.Body.sprite=rank.sprite;f.Body.flipX=rank.flipX;
            f.Body.gameObject.SetActive(true);f.Shadow.gameObject.SetActive(true);
            f.Scale=rank.transform.localScale.x;f.Rest=resting[red?1:0,slot%2];
            f.Shadow.transform.localScale=new Vector3(1.12f,.28f,1);
            onGround.Add(f);Draw(f);
        }
        void Draw(Figure f){
            float t=Mathf.Clamp01(f.Age/FallDuration);
            float alpha=Mathf.Clamp01((Lifetime-f.Age)/1.4f);
            var ground=f.Start+f.Travel*(1-(1-t)*(1-t));
            var body=f.Body;body.transform.position=ground+Vector2.up*(4*t*(1-t)*f.Height);
            body.transform.rotation=Quaternion.Euler(0,0,t<1?f.Turn*t:0);
            body.transform.localScale=Vector3.one*(t<1?f.Scale:1f);
            if(t>=1)body.sprite=f.Rest;
            body.color=t<.12f?new Color(1,.64f,.46f,alpha):new Color(.88f,.84f,.77f,alpha);
            body.sortingOrder=t<1?2900:998-Mathf.RoundToInt(ground.y*70);
            f.Shadow.transform.position=ground;f.Shadow.color=new Color(.35f,.17f,.12f,.65f*alpha);
        }
        void Recycle(int i){
            var f=onGround[i];f.Body.gameObject.SetActive(false);f.Shadow.gameObject.SetActive(false);
            onGround.RemoveAt(i);pool.Push(f);
        }
        public void Clear(){for(int i=onGround.Count-1;i>=0;i--)Recycle(i);}
        public void Advance(float dt){
            for(int i=onGround.Count-1;i>=0;i--){
                var f=onGround[i];f.Age+=dt;
                if(f.Age>=Lifetime){Recycle(i);continue;}
                Draw(f);
            }
        }
    }
}
