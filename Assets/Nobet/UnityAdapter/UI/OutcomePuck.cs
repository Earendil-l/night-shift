using System;
using Nobet.Core.Dispatching;
using UnityEngine;
using UnityEngine.UI;

namespace Nobet.UnityAdapter.UI
{
    // Task requirements (blue) and frozen, event-adjusted team stats (gold).
    // The existing core roll determines the landing; presentation never rolls again.
    public sealed class OutcomePuck : Image
    {
        private float elapsed;
        private readonly float[] team=new float[5], requirements=new float[5];
        public void SetStats(float[] values,float[] needs){for(int i=0;i<5;i++){team[i]=Mathf.Clamp01(values[i]/10f);requirements[i]=Mathf.Clamp01(needs[i]/10f);}SetVerticesDirty();}
        private Vector2 landing, position;
        private double landingPhase, landingRadial;
        private readonly double[] blue=new double[5], gold=new double[5];
        private bool running;
        private Action completed;
        public void Begin(int percent,int roll,bool success,bool animate,Action onComplete)
        {
            for(int i=0;i<5;i++){blue[i]=requirements[i];gold[i]=team[i];}
            RadarGeometry.Landing(blue,gold,success,roll,out landingPhase,out landingRadial);
            landing=BluePoint(landingPhase,landingRadial);
            elapsed=0;position=Vector2.zero;completed=onComplete;running=animate;
            raycastTarget=false;color=Color.white;canvasRenderer.cullTransparentMesh=false;
            if(!animate){position=landing;Complete();}
            SetAllDirty();
        }
        private void Update()
        {
            if(!running)return;
            elapsed+=Time.unscaledDeltaTime;
            // Interpolate in blue's radial coordinates, never across concave notches.
            double phase=elapsed*3.9;
            double bounce=.18+.65*Math.Abs(Math.Sin(elapsed*7.3));
            float settle=Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-1.8f)/.85f));
            double wrapped=phase-Math.Floor(phase/5)*5;
            position=BluePoint(wrapped+(landingPhase-wrapped)*settle,bounce+(landingRadial-bounce)*settle);
            if(elapsed>=2.65f){position=landing;running=false;Complete();}
            SetVerticesDirty();
        }
        private Vector2 BluePoint(double phase,double radial){
            double x,y;RadarGeometry.Point(blue,phase,radial,out x,out y);return new Vector2((float)x,(float)y);
        }
        // Keep the whole token (not only its center) inside blue even in narrow wedges.
        private float TokenRadius(float radius){
            float distance=float.MaxValue;
            for(int i=0;i<5;i++){
                var a=StatRadar.Axis(i)*requirements[i]*radius;
                var b=StatRadar.Axis((i+1)%5)*requirements[(i+1)%5]*radius;
                var ab=b-a;float t=ab.sqrMagnitude>0?Mathf.Clamp01(Vector2.Dot(position*radius-a,ab)/ab.sqrMagnitude):0;
                distance=Mathf.Min(distance,Vector2.Distance(position*radius,a+ab*t));
            }
            return Mathf.Min(7,Mathf.Max(0,distance*.75f));
        }
        private void Complete(){var callback=completed;completed=null;callback?.Invoke();}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var rect=rectTransform.rect;Vector2 c=rect.center;
            float radius=Mathf.Min(rect.width,rect.height)*.32f;
            Polygon(vh,c,radius,requirements,new Color(.52f,.73f,.80f,.16f),Palette.Info);
            Polygon(vh,c,radius,team,new Color(.77f,.67f,.45f,.55f),Palette.Warn);
            for(int ring=1;ring<=5;ring++)for(int i=0;i<5;i++)
                Line(vh,c+StatRadar.Axis(i)*radius*ring/5,c+StatRadar.Axis((i+1)%5)*radius*ring/5,1,new Color(.65f,.67f,.64f,.4f));
            for(int i=0;i<5;i++){
                Line(vh,c,c+StatRadar.Axis(i)*radius,1,new Color(.65f,.67f,.64f,.3f));

            }
            Vector2 puck=c+position*radius;
            float token=TokenRadius(radius);
            Disc(vh,puck,token,Palette.TextDim);
            Disc(vh,puck,token*.78f,Palette.Text);
        }
        private static void Polygon(VertexHelper vh,Vector2 c,float radius,float[] values,Color fill,Color edge){
            for(int i=0;i<5;i++){
                var a=c+StatRadar.Axis(i)*radius*values[i];var b=c+StatRadar.Axis((i+1)%5)*radius*values[(i+1)%5];
                Triangle(vh,c,a,b,fill);Line(vh,a,b,2,edge);
            }
        }
        private static void Triangle(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Color color){
            int k=vh.currentVertCount;vh.AddVert(a,color,Vector2.zero);vh.AddVert(b,color,Vector2.zero);vh.AddVert(c,color,Vector2.zero);vh.AddTriangle(k,k+1,k+2);
        }
        private static void Disc(VertexHelper vh,Vector2 c,float r,Color color){
            for(int i=0;i<40;i++){float a=i*Mathf.PI*2/40,b=(i+1)*Mathf.PI*2/40;
                Triangle(vh,c,c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,c+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*r,color);}
        }
        private static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color color){
            if((b-a).sqrMagnitude<.0001f)return;
            var n=new Vector2(a.y-b.y,b.x-a.x).normalized*width*.5f;
            Triangle(vh,a-n,a+n,b+n,color);Triangle(vh,a-n,b+n,b-n,color);
        }
    }
}
