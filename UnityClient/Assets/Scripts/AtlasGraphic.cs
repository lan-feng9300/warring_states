using UnityEngine;
using UnityEngine.UI;

// Stylised elevation bands in map space. Roads, armies and ownership are drawn from campaign state.
public sealed class AtlasGraphic : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        const int cols=88, rows=54;
        float w=rectTransform.rect.width, h=rectTransform.rect.height;
        var low=new Color32(28,55,53,255); var high=new Color32(80,99,77,255);
        float Height(float x,float y) => Mathf.PerlinNoise(1.9f+x*2.5f,.76f+y*2.7f)*.72f+
            Mathf.PerlinNoise(x*6.8f,y*6.2f)*.28f;
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
            float u=(float)x/cols,v=(float)y/rows;
            float t=Height(u,v); var shade=Color.Lerp(low,high,Mathf.Floor(t*12)/12);
            int start=mesh.currentVertCount;
            mesh.AddVert(new Vector3(u*w,-v*h),shade,Vector2.zero);
            mesh.AddVert(new Vector3((x+1f)/cols*w,-v*h),shade,Vector2.zero);
            mesh.AddVert(new Vector3((x+1f)/cols*w,-(y+1f)/rows*h),shade,Vector2.zero);
            mesh.AddVert(new Vector3(u*w,-(y+1f)/rows*h),shade,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
        }
        // Marching squares produces continuous contour lines without decorative scene assets.
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
            var point=new Vector2(x*w/cols,-y*h/rows);
            var step=new Vector2(w/cols,-h/rows);
            float u=(float)x/cols,v=(float)y/rows;
            float a=Height(u,v),b=Height(u+1f/cols,v),c=Height(u+1f/cols,v+1f/rows),d=Height(u,v+1f/rows);
            float min=Mathf.Min(Mathf.Min(a,b),Mathf.Min(c,d)),max=Mathf.Max(Mathf.Max(a,b),Mathf.Max(c,d));
            for(int k=Mathf.CeilToInt(min*19);k<=max*19;k++){
                float level=k/19f; Vector2 first=default;bool pending=false;
                void Edge(float from,float to,Vector2 p,Vector2 q){
                    if((from<level)==(to<level))return;
                    var hit=Vector2.Lerp(p,q,(level-from)/(to-from));
                    if(!pending){first=hit;pending=true;return;}
                    var normal=Vector2.Perpendicular(hit-first).normalized*.58f;
                    int n=mesh.currentVertCount; var line=new Color32(130,151,120,85);
                    mesh.AddVert(first+normal,line,Vector2.zero);mesh.AddVert(hit+normal,line,Vector2.zero);
                    mesh.AddVert(hit-normal,line,Vector2.zero);mesh.AddVert(first-normal,line,Vector2.zero);
                    mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);pending=false;
                }
                var right=point+new Vector2(step.x,0);var down=point+new Vector2(0,step.y);
                Edge(a,b,point,right);Edge(b,c,right,point+step);Edge(c,d,point+step,down);Edge(d,a,down,point);
            }
        }
    }
}
