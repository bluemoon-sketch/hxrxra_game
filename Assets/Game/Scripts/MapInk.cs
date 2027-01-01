using UnityEngine;

namespace Ponyeo {
    // Pen paths in plan pixels, with rounded joins and a lighter touch at either end.
    // Rasterize once, so the ink stays still as the map repaints at different resolutions.
    static class MapInk {
        // With domain reload disabled, cached textures can outlive their native objects.
        static Texture2D arrowIcon,viewConeIcon,destinationIcon,crossIcon,checkIcon,padlockIcon,hatchingIcon;
        static readonly Color32 ink=new(171,36,39,255);
        static readonly Color32 paper=new(255,244,213,255);

        public static Texture2D Arrow=>arrowIcon?arrowIcon:arrowIcon=MakeArrow();
        static Texture2D MakeArrow(){
            // North is up. The two sloping edges meet at a deep notch behind the player.
            var arrow=new Pen(52,64);
            arrow.Fill((x,y)=>{
                float side=Mathf.Abs(x-26);
                float tip=y-2.45f*side,tail=y-.8f*side;
                if(tip<2||tail>41)return default;
                return tip<10||tail>36.6f?new Color32(255,255,255,255):new Color32(184,39,31,255);
            });
            return arrow.Finish("Map - heading");
        }

        public static Texture2D ViewCone=>viewConeIcon?viewConeIcon:viewConeIcon=MakeViewCone();
        static Texture2D MakeViewCone(){

            var cone=new Pen(160,120);
            cone.Fill((x,y)=>{
                float side=Mathf.Abs(x-80),ahead=120-y;
                float edge=Mathf.Clamp01((ahead*.67f-side)/3);
                float fade=Mathf.SmoothStep(1,0,Mathf.InverseLerp(24,120,Mathf.Sqrt(side*side+ahead*ahead)));
                return new Color32(184,39,31,(byte)(38*fade*edge));
            });
            return cone.Finish("Map - view cone");
        }

        public static Texture2D Destination=>destinationIcon?destinationIcon:destinationIcon=MakeDestination();
        static Texture2D MakeDestination(){

            var pin=new Pen(56,72);
            // A solid ink drop with a paper centre, distinct from the player's arrow.
            pin.Line(ink,46, 27,25, 28,25, 29,25);
            for(int y=34;y<=68;y++){
                int span=Mathf.RoundToInt((68-y)*.56f);
                pin.Line(ink,5, 27-span,y, 29+span,y);
            }
            pin.Line(paper,19, 27,25, 28,25, 29,25);
            return pin.Finish("Map - destination");
        }

        public static Texture2D Cross=>crossIcon?crossIcon:crossIcon=MakeCross();
        static Texture2D MakeCross(){

            var x=new Pen(52,54);
            x.Line(ink,6, 6,7, 14,14, 30,32, 46,46);
            x.Line(ink,2, 6,11, 26,31, 41,47);
            x.Line(ink,6, 45,5, 36,13, 17,32, 5,48);
            x.Line(ink,2, 47,9, 31,22, 9,47);
            return x.Finish("Map - crossed out");
        }

        public static Texture2D Check=>checkIcon?checkIcon:checkIcon=MakeCheck();
        static Texture2D MakeCheck(){

            var check=new Pen(52,48);
            check.Line(ink,5.4f, 4,23, 10,27, 17,39, 24,29, 36,14, 49,4);
            check.Line(ink,2, 6,27, 16,43, 33,19, 44,9);
            return check.Finish("Map - cleared");
        }

        public static Texture2D Padlock=>padlockIcon?padlockIcon:padlockIcon=MakePadlock();
        static Texture2D MakePadlock(){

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
            return l.Finish("Map - locked");
        }

        public static Texture2D Hatching=>hatchingIcon?hatchingIcon:hatchingIcon=MakeHatching();
        static Texture2D MakeHatching(){

            var h=new Pen(88,36);
            h.Line(ink,3.6f, 2,10, 21,9, 53,7, 85,8);
            h.Line(ink,3.8f, 3,29, 29,27, 50,28, 86,25);
            h.Line(ink,4, 18,5, 10,19, 5,31);
            h.Line(ink,4, 34,5, 25,17, 19,31);
            h.Line(ink,4, 49,4, 41,18, 33,30);
            h.Line(ink,4, 63,5, 55,20, 48,30);
            h.Line(ink,4, 77,4, 68,17, 63,29);
            h.Line(ink,3, 85,12, 77,28);
            return h.Finish("Map - impassable");
        }

        // Horora copies the shape in the same pen as the blocked passages.
        // Keep the glyph IDs shared with the doors, but not their blood textures.
        static readonly Texture2D[] sketches=new Texture2D[10];
        public static Texture2D RoomMark(int glyph){
            if(sketches[glyph])return sketches[glyph];
            var p=new Pen(52,54);
            Trace(p,glyph);
            return sketches[glyph]=p.Finish("Map - room sketch "+glyph);
        }

        static readonly Texture2D[] numbers=new Texture2D[10];
        public static Texture2D Number(int digit){
            if(numbers[digit])return numbers[digit];
            var pen=new Pen(32,44);
            TraceNumber(pen,digit);
            return numbers[digit]=pen.Finish("Map - number "+digit);
        }
        static void TraceNumber(Pen p,int digit){
            switch(digit){
                case 1:
                    p.Line(ink,4, 6,14, 12,10, 19,5, 17,22, 16,39);
                    break;
                case 2:
                    p.Line(ink,4, 5,13, 8,8, 14,5, 21,5, 26,10, 25,17, 20,24, 5,38, 17,36, 28,36);
                    break;
                case 4:
                    p.Line(ink,4, 18,4, 11,14, 4,25, 15,24, 29,23);
                    p.Line(ink,4, 23,11, 22,24, 21,40);
                    break;
                case 7:
                    p.Line(ink,4, 4,8, 15,6, 28,5, 19,18, 13,29, 9,40);
                    p.Line(ink,3, 10,23, 23,21);
                    break;
                case 8:
                    p.Line(ink,4, 17,20, 9,15, 8,10, 13,5, 20,4, 25,8, 24,14, 17,20,
                        8,26, 5,32, 8,37, 15,39, 23,37, 26,32, 24,26, 16,20);
                    break;
                case 9:
                    p.Line(ink,4, 25,13, 21,6, 16,5, 9,7, 5,14, 6,20, 11,24, 18,23, 24,16, 25,11, 23,22, 17,33, 10,40);
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(digit));
            }
        }

        // Replay the actual stroke order. Only the active drawing needs a writable texture.
        public sealed class Sketch {
            public readonly int glyph;
            public readonly Texture2D texture;
            readonly System.Collections.Generic.List<int> trail=new();
            readonly Color32[] pixels;
            int drawn;
            public Sketch(int glyph,bool number=false){
                this.glyph=glyph;
                var pen=number?new Pen(32,44,trail):new Pen(52,54,trail);
                texture=pen.Finish("Map - drawing",true);
                pixels=new Color32[texture.width*texture.height];
                if(number)TraceNumber(pen,glyph);
                else Trace(pen,glyph);
            }
            public void Advance(float progress){
                int end=Mathf.RoundToInt(Mathf.Clamp01(progress)*trail.Count);
                if(end<=drawn)return;
                while(drawn<end)pixels[trail[drawn++]]=ink;
                texture.SetPixels32(pixels);
                texture.Apply();
            }
        }
        static void Trace(Pen p,int glyph){
            switch(glyph){
                case 1: // Six-pointed star
                    p.Line(ink,4, 27,4, 20,14, 5,39, 24,38, 46,37, 36,20, 27,6);
                    p.Line(ink,4, 5,17, 22,16, 47,14, 34,35, 26,49, 16,34, 4,16);
                    break;
                case 2: // Omega
                    p.Line(ink,4.5f, 5,45, 12,44, 20,44, 13,37, 9,30, 8,22, 10,15,
                        15,10, 22,7, 29,7, 36,9, 41,14, 44,21, 43,29, 39,36, 32,43, 46,42);
                    p.Line(ink,2, 13,16, 17,12, 24,9);
                    break;
                case 4: // Cross
                    p.Line(ink,5, 28,5, 26,18, 25,34, 25,49);
                    p.Line(ink,4.6f, 9,21, 18,20, 34,19, 44,19);
                    p.Line(ink,2, 29,10, 28,28, 26,41);
                    break;
                case 7: // Crescent
                    p.Line(ink,4, 36,7, 28,6, 20,8, 13,13, 9,20, 8,28, 10,36,
                        15,42, 22,46, 30,47, 37,45, 43,40);
                    p.Line(ink,3.9f, 37,7, 29,11, 24,17, 22,24, 23,30, 27,36, 34,40, 42,40);
                    p.Line(ink,1.9f, 12,21, 11,28, 13,35);
                    break;
                case 8: // Hourglass
                    p.Line(ink,4.4f, 7,9, 22,8, 43,7, 34,18, 17,37, 10,46, 25,45, 44,44);
                    p.Line(ink,4, 10,8, 17,18, 29,30, 41,45);
                    p.Line(ink,2, 14,43, 26,43, 38,42);
                    break;
                case 9: // Eye
                    p.Line(ink,3.9f, 3,28, 10,22, 18,18, 26,16, 34,17, 42,21, 49,26,
                        40,33, 32,36, 24,37, 15,35, 7,31, 3,28);
                    p.Line(ink,3.4f, 24,17, 19,21, 17,27, 19,33, 24,37, 30,35, 34,30, 34,24, 31,19, 26,16);
                    p.Line(ink,6, 26,25, 26,28);
                    p.Line(ink,3.6f, 14,20, 9,12);
                    p.Line(ink,3.6f, 26,16, 25,6);
                    p.Line(ink,3.6f, 38,19, 44,10);
                    p.Line(ink,3.6f, 14,35, 9,43);
                    p.Line(ink,3.6f, 26,37, 27,47);
                    p.Line(ink,3.6f, 38,34, 44,42);
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(glyph));
            }
        }

        sealed class Pen {
            const int resolution=3;
            readonly int width,height;
            readonly Color32[] pixels;
            readonly System.Collections.Generic.List<int> trail;
            public Pen(int w,int h,System.Collections.Generic.List<int> trail=null){
                this.trail=trail;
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
                                if((x-p.x)*(x-p.x)+(y-p.y)*(y-p.y)<=radius*radius){
                                    int at=(height-1-y)*width+x;
                                    if(trail!=null&&pixels[at].a==0)trail.Add(at);
                                    pixels[at]=color;
                                }
                    }
                }
            }
            public Texture2D Finish(string name,bool writable=false){
                var texture=new Texture2D(width,height,TextureFormat.RGBA32,true){
                    name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
                };
                texture.SetPixels32(pixels);
                texture.Apply(true,!writable);
                return texture;
            }
        }
    }
}
