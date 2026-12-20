using UnityEngine;
using UnityEngine.UI;
namespace Nobet.UnityAdapter.UI
{
    public sealed class GearGlyph : Image
    {
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();var c=rectTransform.rect.center;float radius=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.43f;
            for(int i=0;i<96;i++){
                float a=i*Mathf.PI*2/96,b=(i+1)*Mathf.PI*2/96;
                float ra=radius*((i%8<4)?1:.83f),rb=radius*(((i+1)%8<4)?1:.83f);
                Vector2 outerA=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*ra,outerB=c+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*rb;
                Vector2 innerA=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius*.45f,innerB=c+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius*.45f;
                int k=vh.currentVertCount;vh.AddVert(innerA,color,Vector2.zero);vh.AddVert(outerA,color,Vector2.zero);vh.AddVert(outerB,color,Vector2.zero);vh.AddVert(innerB,color,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
            }
        }
    }
    public sealed class MenuFrame : Image
    {
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();var r=rectTransform.rect;float cut=10;
            var p=new[]{new Vector2(r.xMin+cut,r.yMin),new Vector2(r.xMax-cut,r.yMin),new Vector2(r.xMax,r.yMin+cut),new Vector2(r.xMax,r.yMax-cut),new Vector2(r.xMax-cut,r.yMax),new Vector2(r.xMin+cut,r.yMax),new Vector2(r.xMin,r.yMax-cut),new Vector2(r.xMin,r.yMin+cut)};
            for(int i=0;i<8;i++){
                int k=vh.currentVertCount;var a=p[i];var b=p[(i+1)%8];var n=(r.center-(a+b)*.5f).normalized*1.3f;
                vh.AddVert(a,color,Vector2.zero);vh.AddVert(b,color,Vector2.zero);vh.AddVert(b+n,color,Vector2.zero);vh.AddVert(a+n,color,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
            }
        }
    }
}
