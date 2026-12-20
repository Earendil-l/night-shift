using System;
namespace Nobet.Core.Dispatching
{
    // Five radial axes ordered Force, Speed, Charisma, Intellect, Grit.
    public static class RadarGeometry
    {
        public static void Point(double[] shape,double phase,double radial,out double x,out double y)
        {
            phase=phase-Math.Floor(phase/5)*5;int i=(int)phase;int j=(i+1)%5;double t=phase-i;
            double a=(90-i*72)*Math.PI/180,b=(90-j*72)*Math.PI/180;
            x=((1-t)*Math.Cos(a)*shape[i]+t*Math.Cos(b)*shape[j])*radial;
            y=((1-t)*Math.Sin(a)*shape[i]+t*Math.Sin(b)*shape[j])*radial;
        }
        // Fraction along the blue radius at which the gold boundary is reached.
        public static double GoldLimit(double[] blue,double[] gold,double phase)
        {
            phase=phase-Math.Floor(phase/5)*5;int i=(int)phase,j=(i+1)%5;
            double x,y;Point(blue,phase,1,out x,out y);
            double a=(90-i*72)*Math.PI/180,b=(90-j*72)*Math.PI/180;
            double ax=Math.Cos(a)*gold[i],ay=Math.Sin(a)*gold[i];
            double dx=Math.Cos(b)*gold[j]-ax,dy=Math.Sin(b)*gold[j]-ay;
            double denominator=x*dy-y*dx;
            if(Math.Abs(denominator)<1e-12)return 0;
            return Math.Max(0,Math.Min(1,(ax*dy-ay*dx)/denominator));
        }
        public static void Landing(double[] blue,double[] gold,bool success,int roll,out double phase,out double radial)
        {
            double seed=(Math.Max(1,roll)*.618033988749895)%1;
            phase=0;radial=0;
            double best=-1;
            for(int n=0;n<512;n++){
                double candidate=((seed+n*.618033988749895)%1)*5;
                double x,y;Point(blue,candidate,1,out x,out y);
                if(x*x+y*y<1e-16)continue;
                double limit=GoldLimit(blue,gold,candidate);
                double room=success?limit:1-limit;
                if(room<=best)continue;
                best=room;phase=candidate;radial=success?limit*.5:limit+(1-limit)*.5;
                if(room>.15)return;
            }
        }
    }
}
