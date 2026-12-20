using UnityEngine;
using UnityEngine.UI;
namespace Nobet.UnityAdapter.UI
{
    // Vector uGUI geometry remains sharp at any canvas resolution.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StatRadar : Image
    {
        private readonly float[] values = new float[5];
        private float[] requirements;
        public void SetRequirements(float[] data) { requirements = new float[5]; for(int i=0;i<5;i++)requirements[i]=Mathf.Clamp01(data[i]/10f);SetVerticesDirty(); }
        public void SetValues(float[] data) { for(int i=0;i<5;i++)values[i]=Mathf.Clamp01(data[i]/10f); raycastTarget=false; color=Color.white; canvasRenderer.cullTransparentMesh=false; SetAllDirty(); }
        public static Vector2 Axis(int i) { float a=(90-i*72)*Mathf.Deg2Rad;return new Vector2(Mathf.Cos(a),Mathf.Sin(a)); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var rect=rectTransform.rect;Vector2 center=rect.center;
            float radius=Mathf.Min(rect.width,rect.height)*.32f;
            Color grid=new Color(.70f,.72f,.68f,.55f);
            for(int ring=1;ring<=5;ring++)for(int i=0;i<5;i++)
                Line(vh,center+Axis(i)*radius*ring/5f,center+Axis((i+1)%5)*radius*ring/5f,ring==5?2f:1.2f,grid);
            for(int i=0;i<5;i++)Line(vh,center,center+Axis(i)*radius,1.2f,grid);
            if(requirements!=null)for(int i=0;i<5;i++){
                Vector2 a=center+Axis(i)*radius*requirements[i],b=center+Axis((i+1)%5)*radius*requirements[(i+1)%5];
                Color requirementFill=new Color(.52f,.73f,.80f,.16f);int k=vh.currentVertCount;
                vh.AddVert(center,requirementFill,Vector2.zero);vh.AddVert(a,requirementFill,Vector2.zero);vh.AddVert(b,requirementFill,Vector2.zero);vh.AddTriangle(k,k+1,k+2);
                Line(vh,a,b,2f,Palette.Info);
            }
            Color fill=new Color(.77f,.67f,.45f,.55f);Color edge=Palette.Warn;
            for(int i=0;i<5;i++){
                Vector2 a=center+Axis(i)*radius*values[i],b=center+Axis((i+1)%5)*radius*values[(i+1)%5];
                int k=vh.currentVertCount;vh.AddVert(center,fill,Vector2.zero);vh.AddVert(a,fill,Vector2.zero);vh.AddVert(b,fill,Vector2.zero);vh.AddTriangle(k,k+1,k+2);
                Line(vh,a,b,2f,edge);Line(vh,a-new Vector2(2,0),a+new Vector2(2,0),4,edge);
            }
        }
        private static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color c){
            Vector2 delta=b-a;if(delta.sqrMagnitude<.0001f)return;
            Vector2 n=new Vector2(-delta.y,delta.x).normalized*width*.5f;int k=vh.currentVertCount;
            vh.AddVert(a-n,c,Vector2.zero);vh.AddVert(a+n,c,Vector2.zero);vh.AddVert(b+n,c,Vector2.zero);vh.AddVert(b-n,c,Vector2.zero);
            vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
        }
    }
}
