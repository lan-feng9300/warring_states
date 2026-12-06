using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// One mesh for the political borders and roads, including all dashed segments.
public sealed class MapStrokes : MaskableGraphic
{
    readonly List<(Vector2 a,Vector2 b,float width,Color color)> segments=new List<(Vector2,Vector2,float,Color)>();
    public void Add(Vector2 a,Vector2 b,float width,Color color)=>segments.Add((a,b,width,color));
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        foreach(var s in segments){
            var a=new Vector2(s.a.x,-s.a.y);var b=new Vector2(s.b.x,-s.b.y);
            var n=Vector2.Perpendicular(b-a).normalized*(s.width*.5f);
            int index=mesh.currentVertCount;
            mesh.AddVert(a+n,s.color,Vector2.zero);mesh.AddVert(b+n,s.color,Vector2.zero);
            mesh.AddVert(b-n,s.color,Vector2.zero);mesh.AddVert(a-n,s.color,Vector2.zero);
            mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);
        }
    }
}
