using UnityEngine;

namespace Ponyeo {
    // Pen paths in plan pixels, with rounded joins and a lighter touch at either end.
    // Rasterize once, so the ink stays still as the map repaints at different resolutions.
    static class MapInk {
        public static readonly Texture2D Cross,Padlock,Hatching,Check,Destination,Arrow,ViewCone;
        static readonly Color32 ink=new(171,36,39,255);
        static readonly Color32 paper=new(255,244,213,255);

        static MapInk(){
            // North is up. The two sloping edges meet at a deep notch behind the player.
            var arrow=new Pen(52,64);
            arrow.Fill((x,y)=>{
                float side=Mathf.Abs(x-26);
                float tip=y-2.45f*side,tail=y-.8f*side;
                if(tip<2||tail>41)return default;
                return tip<10||tail>36.6f?new Color32(255,255,255,255):new Color32(184,39,31,255);
            });
            Arrow=arrow.Finish("Map - heading");

            var cone=new Pen(160,120);
            cone.Fill((x,y)=>{
                float side=Mathf.Abs(x-80),ahead=120-y;
                float edge=Mathf.Clamp01((ahead*.67f-side)/3);
                float fade=Mathf.SmoothStep(1,0,Mathf.InverseLerp(24,120,Mathf.Sqrt(side*side+ahead*ahead)));
                return new Color32(184,39,31,(byte)(38*fade*edge));
            });
            ViewCone=cone.Finish("Map - view cone");

            var pin=new Pen(56,72);
            // A solid ink drop with a paper centre, distinct from the player's arrow.
            pin.Line(ink,46, 27,25, 28,25, 29,25);
            for(int y=34;y<=68;y++){
                int span=Mathf.RoundToInt((68-y)*.56f);
                pin.Line(ink,5, 27-span,y, 29+span,y);
            }
            pin.Line(paper,19, 27,25, 28,25, 29,25);
            Destination=pin.Finish("Map - destination");

            var x=new Pen(52,54);
            x.Line(ink,6, 6,7, 14,14, 30,32, 46,46);
            x.Line(ink,2, 6,11, 26,31, 41,47);
            x.Line(ink,6, 45,5, 36,13, 17,32, 5,48);
            x.Line(ink,2, 47,9, 31,22, 9,47);
            Cross=x.Finish("Map - crossed out");

            var check=new Pen(52,48);
            check.Line(ink,5.4f, 4,23, 10,27, 17,39, 24,29, 36,14, 49,4);
            check.Line(ink,2, 6,27, 16,43, 33,19, 44,9);
            Check=check.Finish("Map - cleared");

            var l=new Pen(52,54);
            // A little uninked paper masks the printed door line inside the lock.
            l.Line(paper,21, 18,34, 33,32);
            l.Line(paper,14, 23,14, 24,26);
            l.Line(ink,4.4f, 15,25, 14,18, 15,12, 18,8, 22,6, 27,6, 31,8, 34,12, 36,22);
            l.Line(ink,4.6f, 7,25, 24,23, 42,22, 44,42, 35,44, 12,47, 10,37, 9,23);
            l.Line(ink,1.7f, 7,28, 23,25, 44,24);
            l.Line(ink,6.8f, 25,32, 26,32);
            l.Line(ink,3.8f, 26,33, 27,39);
            l.Line(ink,1.8f, 34,40, 39,34);
            l.Line(ink,1.8f, 38,41, 41,37);
            Padlock=l.Finish("Map - locked");

            var h=new Pen(88,36);
            h.Line(ink,3.6f, 2,10, 21,9, 53,7, 85,8);
            h.Line(ink,3.8f, 3,29, 29,27, 50,28, 86,25);
            h.Line(ink,4, 18,5, 10,19, 5,31);
            h.Line(ink,4, 34,5, 25,17, 19,31);
            h.Line(ink,4, 49,4, 41,18, 33,30);
            h.Line(ink,4, 63,5, 55,20, 48,30);
            h.Line(ink,4, 77,4, 68,17, 63,29);
            h.Line(ink,3, 85,12, 77,28);
            Hatching=h.Finish("Map - impassable");
        }

        sealed class Pen {
            const int resolution=3;
            readonly int width,height;
            readonly Color32[] pixels;
            public Pen(int w,int h){
                width=w*resolution;height=h*resolution;
                pixels=new Color32[width*height];
            }
            public void Fill(System.Func<float,float,Color32> sample){
                for(int y=0;y<height;y++)
                    for(int x=0;x<width;x++)
                        pixels[(height-1-y)*width+x]=sample((x+.5f)/resolution,(y+.5f)/resolution);
            }
            public void Line(Color32 color,float weight,params int[] xy){
                for(int i=2;i<xy.Length;i+=2){
                    var a=new Vector2(xy[i-2],xy[i-1])*resolution;
                    var b=new Vector2(xy[i],xy[i+1])*resolution;
                    int steps=Mathf.CeilToInt(Vector2.Distance(a,b));
                    for(int j=0;j<=steps;j++){
                        float t=(float)j/steps;
                        var p=Vector2.Lerp(a,b,t);
                        float pressure=Mathf.Clamp01(Mathf.Min(i-2+2*t,xy.Length-i-2*t)*2);
                        float radius=weight*resolution*.5f*Mathf.Lerp(.55f,1,pressure);
                        for(int y=Mathf.Max(0,(int)(p.y-radius));y<height&&y<=p.y+radius;y++)
                            for(int x=Mathf.Max(0,(int)(p.x-radius));x<width&&x<=p.x+radius;x++)
                                if((x-p.x)*(x-p.x)+(y-p.y)*(y-p.y)<=radius*radius)
                                    pixels[(height-1-y)*width+x]=color;
                    }
                }
            }
            public Texture2D Finish(string name){
                var texture=new Texture2D(width,height,TextureFormat.RGBA32,true){
                    name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
                };
                texture.SetPixels32(pixels);
                texture.Apply(true,true);
                return texture;
            }
        }
    }
}
