using UnityEngine;
using UnityEngine.UI;

namespace Hexi
{
    internal sealed class ChargePanorama : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            var r=rectTransform.rect;
            mesh.Clear();
            mesh.AddVert(new Vector2(r.xMin,r.yMin),color,Vector2.zero);
            mesh.AddVert(new Vector2(r.xMin,r.yMax),color,Vector2.up);
            mesh.AddVert(new Vector2(r.xMax,r.yMax),color,Vector2.one);
            mesh.AddVert(new Vector2(r.xMax-r.width*.16f,r.yMin),color,Vector2.right);
            mesh.AddTriangle(0,1,2);mesh.AddTriangle(2,3,0);
        }
    }
}
