using System;
using System.Linq;
using System.Collections.Generic;

readonly record struct Pt(double X,double Y){
    public double Distance(Pt p){double a=X-p.X,b=Y-p.Y;return Math.Sqrt(a*a+b*b);}
    public bool Valid=>X>=0 && X<=1 && Y>=0 && Y<=1;
}
readonly record struct Match(string Name,double Score,double Margin){
    public bool Known=>Name!="Unknown";
}
static class Shapes {
    public const int N=64,Limit=2048;
    public static readonly Match Unknown=new("Unknown",double.PositiveInfinity,0);
    static readonly Dictionary<string,Pt[][]> templates=Build();
    static Dictionary<string,Pt[][]> Build(){
        Pt[] Shape(params Pt[] points)=>Normalize(points,1);
        Pt[] Circle(double w,double h)=>Shape(Enumerable.Range(0,97).Select(i=>{
            double a=i*Math.PI/48;
            return new Pt(.5+w*Math.Sin(a),.5-h*Math.Cos(a));
        }).ToArray());
        return new(){
            ["Circle"]=new[]{Circle(.4,.4),Circle(.36,.43),Circle(.43,.36)},
            ["Tick"]=new[]{
                Shape(new(.1,.5),new(.35,.85),new(.9,.1)),
                Shape(new(.1,.53),new(.42,.8),new(.95,.18)),
                Shape(new(.08,.4),new(.32,.9),new(.9,.12))},
            ["Z"]=new[]{
                Shape(new(.1,.1),new(.9,.1),new(.1,.9),new(.9,.9)),
                Shape(new(.1,.2),new(.9,.2),new(.12,.8),new(.88,.8)),
                Shape(new(.15,.16),new(.83,.12),new(.18,.86),new(.9,.84))}
        };
    }
    public static Pt[] Normalize(IReadOnlyList<Pt> path,double aspect){
        if(path==null || path.Count<2 || path.Count>Limit || !(aspect>=.75 && aspect<=3))return null;
        var p=new Pt[path.Count];var distances=new double[path.Count];
        for(int i=0;i<p.Length;i++){
            if(!path[i].Valid)return null;
            p[i]=new(path[i].X,path[i].Y/aspect);
            if(i>0)distances[i]=distances[i-1]+p[i].Distance(p[i-1]);
        }
        double length=distances[^1];
        if(length<.15)return null;
        var result=new Pt[N];int j=1;
        for(int i=0;i<N;i++){
            double d=length*(i/(N-1d));
            while(j<p.Length-1 && (distances[j]<d || distances[j]==distances[j-1]))j++;
            double span=distances[j]-distances[j-1], t=span>0?(d-distances[j-1])/span:1;
            var a=p[j-1];var b=p[j];
            result[i]=new(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
        }
        double size=Math.Max(result.Max(a=>a.X)-result.Min(a=>a.X),result.Max(a=>a.Y)-result.Min(a=>a.Y));
        if(size<.05 || length>size*5)return null;
        double x=result.Average(a=>a.X),y=result.Average(a=>a.Y);
        for(int i=0;i<N;i++)result[i]=new((result[i].X-x)/size,(result[i].Y-y)/size);
        return result;
    }
    static double Score(Pt[] a,Pt[] b,bool cyclic){
        double best=double.PositiveInfinity;
        for(int k=0;k<(cyclic?N-1:1);k++){
            double total=0;
            for(int i=0;i<N;i++)total+=a[i].Distance(b[cyclic?(i+k)%(N-1):i]);
            best=Math.Min(best,total/N);
        }
        return best;
    }
    static bool Geometry(string name,Pt[] p){
        double w=p.Max(a=>a.X)-p.Min(a=>a.X),h=p.Max(a=>a.Y)-p.Min(a=>a.Y);
        if(Math.Min(w,h)<.25)return false;
        if(name=="Circle")return p[0].Distance(p[^1])<=.32 && Math.Min(w,h)>.48;
        if(name=="Tick"){
            var bottom=p.MaxBy(a=>a.Y);
            return bottom.Y-p[0].Y>.13 && bottom.Y-p[^1].Y>.30 && bottom.X-p[0].X>.08 && p[^1].X-bottom.X>.18;
        }
        return p[15].X>p[0].X+.3 && p[47].X<p[^1].X-.3 && p[^1].Y>p[0].Y+.25;
    }
    public static bool Accept(double score,double runnerUp)=>score<=.20 && runnerUp-score>=.03-1e-12;
    public static Pt[] Example(string name)=>templates[name][0];
    public static Match Identify(IReadOnlyList<Pt> path,double aspect,Profile profile=null){
        var p=Normalize(path,aspect);
        if(p==null)return Unknown;
        var all=new Dictionary<string,Pt[][]>(templates);
        if(profile!=null)foreach(var g in profile.Gestures.Skip(3).Where(g=>g.Examples.Count>=3))all[g.Name]=g.Examples.ToArray();
        var ranks=all.Select(pair=>(Name:pair.Key,Value:pair.Value.Min(t=>Score(p,t,pair.Key=="Circle")))).OrderBy(a=>a.Value).ToArray();
        var best=ranks[0];double other=ranks[1].Value;
        bool ok=Accept(best.Value,other) && (!templates.ContainsKey(best.Name) || Geometry(best.Name,p));
        return new(ok?best.Name:"Unknown",best.Value,other-best.Value);
    }
}
