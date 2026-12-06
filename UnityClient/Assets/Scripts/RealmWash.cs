using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// A city's surrounding territory follows its owner, including after capture.
public sealed class RealmWash : MaskableGraphic
{
    public Dictionary<string,Vector2> Sites;
    public WarringStates.CampaignCore.Campaign World;
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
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
