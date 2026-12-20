using UnityEngine;using UnityEngine.UI;
namespace Nobet.UnityAdapter.UI {
public sealed class CoffeeGlyph : Image {
protected override void OnPopulateMesh(VertexHelper vh){vh.Clear();var r=rectTransform.rect;var c=Palette.Warn;
Quad(vh,r,.23f,.25f,.65f,.70f,c);Quad(vh,r,.14f,.18f,.76f,.22f,c);
Quad(vh,r,.65f,.58f,.83f,.64f,c);Quad(vh,r,.78f,.34f,.84f,.64f,c);Quad(vh,r,.65f,.30f,.83f,.36f,c);
c.a=.5f;Quad(vh,r,.32f,.79f,.36f,.92f,c);Quad(vh,r,.49f,.82f,.53f,.96f,c);}
static void Quad(VertexHelper vh,Rect r,float x,float y,float u,float v,Color c){int k=vh.currentVertCount;Vector2 p=r.min+Vector2.Scale(r.size,new Vector2(x,y)),q=r.min+Vector2.Scale(r.size,new Vector2(u,v));vh.AddVert(new Vector2(p.x,p.y),c,Vector2.zero);vh.AddVert(new Vector2(p.x,q.y),c,Vector2.zero);vh.AddVert(new Vector2(q.x,q.y),c,Vector2.zero);vh.AddVert(new Vector2(q.x,p.y),c,Vector2.zero);vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);}
}}
