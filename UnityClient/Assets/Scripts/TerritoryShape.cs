using UnityEngine;
using UnityEngine.UI;

public sealed class TerritoryShape : MaskableGraphic, ICanvasRaycastFilter
{
    public Vector2[] Vertices;
    public Vector2 Center;
    public int[] Triangles;
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        foreach(var p in Vertices)mesh.AddVert(new Vector3(p.x,-p.y),color,Vector2.zero);
        for(int i=0;i<Triangles.Length;i+=3)mesh.AddTriangle(Triangles[i],Triangles[i+1],Triangles[i+2]);
    }
    public bool IsRaycastLocationValid(Vector2 screen,Camera camera){
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screen,camera,out var p))return false;
        return Contains(new Vector2(p.x,-p.y));
    }
    public bool Contains(Vector2 p){
        bool inside=false;
        for(int i=0;i<Vertices.Length;i++){
            var a=Vertices[i];var b=Vertices[(i+1)%Vertices.Length];
            if((a.y>p.y)!=(b.y>p.y) && p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
        }
        return inside;
    }
}
