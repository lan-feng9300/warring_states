using UnityEngine;
using UnityEngine.UI;
using WarringStates.CampaignCore;

// Each row depicts the same city from the same camera. Neighbouring wards overlap at their edges.
public sealed class CapitalPanorama : MaskableGraphic
{
    public static readonly Landmark[] Wards={Landmark.Academy,Landmark.Palace,Landmark.ImperialRoad,Landmark.DrillGround};
    public static readonly float[] Limits={0,.24f,.525f,.765f,1};
    public Nation Nation;
    public Texture Atlas;
    public override Texture mainTexture=>Atlas;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var size=rectTransform.rect.size;
        for(int i=0;i<Wards.Length;i++){
            int level=Nation.CapitalLandmarks[Wards[i]];
            float boundary=Limits[i], left=i==0?0:boundary-.024f;
            float right=i==Wards.Length-1?1:Limits[i+1]+.024f;
            int first=mesh.currentVertCount;
            void Column(float u,byte opacity){
                var tint=new Color32(255,255,255,opacity);
                float top=1-(level-1)/3f-.001f,bottom=1-level/3f+.001f;
                mesh.AddVert(new Vector3(size.x*u,0),tint,new Vector2(u,top));
                mesh.AddVert(new Vector3(size.x*u,-size.y),tint,new Vector2(u,bottom));
            }
            Column(left,i==0?(byte)255:(byte)0);
            Column(boundary+.024f,255);
            Column(right,255);
            for(int k=first;k<first+4;k+=2){
                mesh.AddTriangle(k,k+2,k+1);mesh.AddTriangle(k+1,k+2,k+3);
            }
        }
    }
}
