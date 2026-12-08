using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// A city's surrounding territory follows its owner, including after capture.
public sealed class RealmWash : MaskableGraphic
{
    public float Progress;
    public Dictionary<string,Vector2> Sites;
    public WarringStates.CampaignCore.Campaign World;
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        if(Sites==null){
            Vector2 center=rectTransform.rect.center;float radius=105*Progress;
            Color tint=color;tint.a=.65f*(1-Progress);
            for(int i=0;i<=48;i++){
                float angle=i*Mathf.PI/24;var axis=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)*.64f);
                mesh.AddVert(center+axis*radius,tint,Vector2.zero);
                mesh.AddVert(center+axis*(radius+9),Color.clear,Vector2.zero);
                if(i>0){int n=2*i;mesh.AddTriangle(n-2,n-1,n+1);mesh.AddTriangle(n-2,n+1,n);}
            }
            return;
        }
        foreach(var site in Sites){
            var polygon=new List<Vector2>{new Vector2(24,138),new Vector2(944,138),new Vector2(944,708),new Vector2(24,708)};
            foreach(var other in Sites){
                if(site.Key==other.Key)continue;
                var normal=other.Value-site.Value;
                var middle=(other.Value+site.Value)*.5f;
                var clipped=new List<Vector2>();
                for(int i=0;i<polygon.Count;i++){
                    var a=polygon[i];var b=polygon[(i+1)%polygon.Count];
                    float da=Vector2.Dot(a-middle,normal),db=Vector2.Dot(b-middle,normal);
                    if(da<=0)clipped.Add(a);
                    if((da<=0)!=(db<=0))clipped.Add(Vector2.Lerp(a,b,da/(da-db)));
                }
                polygon=clipped;
            }
            string owner=World.Cities[site.Key].Owner;
            Color32 wash=owner=="Han"?new Color32(26,127,102,60):owner=="Wei"?new Color32(156,43,24,57):new Color32(62,64,151,61);
            int first=mesh.currentVertCount;
            foreach(var p in polygon)mesh.AddVert(new Vector3(p.x-24,138-p.y),wash,Vector2.zero);
            for(int i=1;i+1<polygon.Count;i++)mesh.AddTriangle(first,first+i,first+i+1);
        }
    }
}
