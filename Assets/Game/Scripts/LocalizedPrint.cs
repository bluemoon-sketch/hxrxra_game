using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    // Render each localized print once. The same texture is used by world meshes,
    // inventory and overlays. Never change an imported texture or a shared material.
    internal sealed class LocalizedPrint {
        readonly Dictionary<Texture2D,Texture2D> cache=new();
        Material ink;
        Texture2D redMemo;
        float width,height;
        const string balloons="HororaArarak";
        static readonly Color navy=new Color32(18,26,80,255),paper=new Color32(253,248,237,255);
        static readonly Color chalk=new Color32(245,241,222,255),gold=new Color32(255,215,103,255);
        static readonly Color teal=new Color32(9,54,55,255);

        internal void Clear(){
            foreach(var print in cache.Values)if(print)UnityEngine.Object.Destroy(print);
            cache.Clear();
            if(redMemo)UnityEngine.Object.Destroy(redMemo);
            if(ink)UnityEngine.Object.Destroy(ink);
        }
        internal Texture2D OriginalMemo(Texture2D original){
            if(!redMemo&&original)redMemo=Render(original,true);
            return redMemo;
        }
        internal Texture2D Read(Texture2D original){
            if(!original)return original;
            if(GameText.Tag=="ko")return original.name=="MedicineMemo"?OriginalMemo(original):original;
            if(cache.TryGetValue(original,out var print)&&print)return print;
            return Render(original,false);
        }
        Texture2D Render(Texture2D original,bool originalMemo){
            if(!ink){
                var shader=Resources.Load<Shader>("LocalizedInk");
                if(!shader||!shader.isSupported){Debug.LogError("Missing LocalizedInk shader");return original;}
                ink=new Material(shader);
            }
            string name=original.name;
            string bubble=name switch{
                "HororaYelp"=>"bubble.yelp","HororaKyararak"=>"bubble.long",
                "HororaArarak"=>"bubble.ararak","HororaLetGo"=>"bubble.letGo","HororaNani"=>"bubble.what",_=>null
            };
            bool pack=name.StartsWith("RxPrint",StringComparison.Ordinal);
            if(!pack&&bubble==null&&name is not ("HospitalPlan2" or "MedicineMemo" or "GuardSchedule" or "Artwork" or "Park" or "Identity" or "ScopeReader" or "Someone"))return original;
            var source=bubble==null?original:Resources.Load<Texture2D>(balloons);
            int w=source.width,h=source.height;
            width=w;height=h;
            if(name is "Artwork" or "Park"){width=510;height=382;}
            if(name=="ScopeReader"){width=320;height=320;}
            if(name=="Identity"){width=285;height=90;}
            if(pack){width=530;height=name is "RxPrintAB" or "RxPrintIJ"?530:353;}
            if(bubble!=null){width=320;height=186;}
            if(name=="Someone"){width=320;height=106;}
            if(name=="GuardSchedule"){width=1536;height=1024;}
            if(name=="MedicineMemo"){width=1024;height=1536;}
            if(name=="HospitalPlan2"){width=1127;height=1396;}
            var previous=RenderTexture.active;
            bool srgb=GL.sRGBWrite;
            var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            GL.PushMatrix();
            try{
                RenderTexture.active=rt;
                GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                GL.Clear(false,true,Color.clear);
                GL.LoadPixelMatrix(0,width,height,0);
                int mode=name=="MedicineMemo"?(originalMemo?6:3):name=="GuardSchedule"?4:bubble!=null?5:0;
                Set(source,mode,paper);
                Quad(new Rect(0,0,width,height),new Rect(0,0,1,1));
                if(pack)Pack(name);
                else if(bubble!=null)Balloon(GameText.Get(bubble));
                else if(name=="Someone"){
                    // Sample blank paper above the handwriting, preserving the outline and tail.
                    Quad(new Rect(54,28,218,45),new Rect(.24f,.75f,.52f,.10f));
                    Line(GameText.Get("bubble.whisper"),new Rect(40,30,240,38),Color.black);
                }
                else if(name=="HospitalPlan2")Plan(source);
                else if(name=="MedicineMemo"){if(mode==3)Memo();}
                else if(name=="ScopeReader"){
                    Fill(new Rect(186,119,98,21),new Color32(8,22,22,255));
                    Line(GameText.T("사원증을 태그하세요"),new Rect(188,125,94,9),new Color32(141,246,217,255));
                }
                else if(name=="Identity")Identity();
                else if(name is "Artwork" or "Park")Badge(name=="Park");
                else Roster();
                var print=new Texture2D(w,h,TextureFormat.RGBA32,true,false){
                    name=name+"."+GameText.Tag,wrapMode=source.wrapMode,filterMode=FilterMode.Trilinear
                };
                print.ReadPixels(new Rect(0,0,w,h),0,0,false);
                print.Apply(true,true);
                if(!originalMemo)cache[original]=print;
                return print;
            }finally{
                GL.PopMatrix();
                RenderTexture.active=previous;
                GL.sRGBWrite=srgb;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
        void Set(Texture texture,int mode,Color color){
            ink.mainTexture=texture;
            ink.SetInt("_Mode",mode);
            ink.SetVector("_Ink",QualitySettings.activeColorSpace==ColorSpace.Linear?color.linear:color);
            ink.SetPass(0);
        }
        static void Point(float x,float y,Vector2 uv){
            GL.TexCoord2(uv.x,uv.y);
            GL.Vertex3(x,y,0);
        }
        static void Quad(Rect r,Rect uv){
            GL.Begin(GL.QUADS);
            Point(r.x,r.yMax,uv.min);
            Point(r.xMax,r.yMax,new Vector2(uv.xMax,uv.y));
            Point(r.xMax,r.y,uv.max);
            Point(r.x,r.y,new Vector2(uv.x,uv.yMax));
            GL.End();
        }
        void Fill(Rect r,Color color){
            Set(Texture2D.whiteTexture,2,color);
            Quad(r,new Rect(0,0,1,1));
        }
        // Request the whole line before reading any UVs. A later request can repack the atlas.
        void Line(string value,Rect box,Color color,bool left=false,bool italic=false,int redIndex=-1){
            var font=GameFonts.Current;
            const int size=72;
            font.RequestCharactersInTexture(value,size,FontStyle.Bold);
            int advance=0,top=int.MinValue,bottom=int.MaxValue;
            int mark=value.IndexOf("<b>",StringComparison.Ordinal);
            int finish=value.IndexOf("</b>",StringComparison.Ordinal)-3;
            if(mark>=0)value=value.Replace("<b>","").Replace("</b>","");
            float underline=-1,end=-1;
            for(int i=0;i<value.Length;i++){
                if(i==mark)underline=advance;
                if(i==finish)end=advance;
                if(!font.GetCharacterInfo(value[i],out var c,size,FontStyle.Bold))continue;
                top=Mathf.Max(top,c.maxY);bottom=Mathf.Min(bottom,c.minY);
                advance+=c.advance;
            }
            if(finish==value.Length)end=advance;
            if(advance<=0||top<=bottom)return;
            float s=Mathf.Min(box.width/advance,box.height/(top-bottom));
            float origin=left?box.x:box.center.x-advance*s*.5f;
            float x=origin,baseline=box.center.y+(top+bottom)*s*.5f;
            Set(font.material.mainTexture,1,color);
            GL.Begin(GL.QUADS);
            for(int i=0;i<value.Length;i++){
                if(!font.GetCharacterInfo(value[i],out var c,size,FontStyle.Bold))continue;
                if(i==redIndex||redIndex>=0&&i==redIndex+1){
                    GL.End();
                    Set(font.material.mainTexture,1,i==redIndex?new Color32(201,27,36,255):color);
                    GL.Begin(GL.QUADS);
                }
                float l=x+c.minX*s,r=x+c.maxX*s,t=baseline-c.maxY*s,b=baseline-c.minY*s;
                float skew=italic?(b-t)*.09f:0;
                Point(l-skew,b,c.uvBottomLeft);Point(r-skew,b,c.uvBottomRight);
                Point(r+skew,t,c.uvTopRight);Point(l+skew,t,c.uvTopLeft);
                x+=c.advance*s;
            }
            GL.End();
            if(end>underline&&underline>=0)
                Fill(new Rect(origin+underline*s,box.yMax+9,(end-underline)*s,7),gold);
        }
        void Balloon(string text){
            Line(text,new Rect(49,59,226,70),new Color32(255,107,134,255),false,true);
            Line(text,new Rect(46,54,226,70),new Color32(63,0,34,255),false,true);
        }
        // Badge atlas: front on the left, barcode on the right. Preserve both portraits,
        // stains, dates and employee numbers. Never put front-face details on the back.
        void Badge(bool park){
            Color black=new Color32(47,37,31,255),beige=new Color32(230,214,188,255);
            string hospital=GameText.T("명숙 종합병원");
            Fill(new Rect(82,6,162,34),new Color32(29,58,58,255));
            Line(hospital,new Rect(85,11,156,22),beige);
            Fill(new Rect(59,268,139,34),beige);
            Line(GameText.T(park?"박정호":"김수진"),new Rect(60,272,137,25),black);
            Fill(new Rect(45,305,165,20),beige);
            Line(GameText.T(park?"흉부외과 과장":"간호사"),new Rect(46,307,163,15),black);
            for(int i=0;i<2;i++){
                Fill(new Rect(38,328+21*i,85,18),beige);
                Line(GameText.T(i==0?"생년월일":"사원번호"),new Rect(39,332+21*i,83,12),black);
            }
            Fill(new Rect(310,351,145,14),beige);
            Line(hospital,new Rect(312,353,141,10),black);
        }
        void Identity(){
            Color blue=new Color32(16,50,73,255);
            Fill(new Rect(4,4,80,36),new Color32(226,234,220,255));
            Line(GameText.Get("wallet.id"),new Rect(7,7,75,12),blue,true);
            Line(GameText.Get("actor.ponyeo"),new Rect(7,26,75,12),blue,true);
            Fill(new Rect(4,54,82,12),new Color32(226,234,220,255));
            Line(GameText.Get("wallet.city"),new Rect(7,56,77,8),blue,true);
        }

        void Roster(){
            string T(string key)=>GameText.Get("record.guard."+key);
            Line(T("title"),new Rect(210,40,1116,112),chalk);
            void Row(int y,string date,string day,string night){
                Line(T(date),new Rect(62,y,380,58),chalk);
                Line(T("day")+" : "+T(day),new Rect(489,y,480,57),chalk);
                Line(T("night")+" : "+T(night),new Rect(1022,y,450,57),chalk);
            }
            Row(262,"today","park","choi");
            Row(380,"tomorrow","lee","kim");
            Line(T("notes"),new Rect(70,511,860,60),gold,true);
            Fill(new Rect(70,588,272,6),gold);
            Line(T("outages"),new Rect(70,630,1395,60),chalk,true);
            Line(T("fuses"),new Rect(70,741,1395,60),chalk,true);
            Line(T("storage"),new Rect(70,852,1395,60),chalk,true);
        }
        // Indices follow the printed sheet A..J. Only the memo masks the marked slot.
        static readonly (string id,string letter)[] products={
            ("RxDencol","A"),("RxBear",""),("Rx12","T"),("Rx17","I"),("RxGalaxy","M"),
            ("RxGold",""),("RxMaid",""),("RxTeeth",""),("RxPremium","R"),("RxVita","L")
        };
        internal static readonly int[] MemoRows={4,2,8,3,0,9};
        internal static string Product(int index,bool masked){
            var product=products[index];
            return GameText.Format("rx."+product.id,masked?"X":product.letter);
        }
        void Memo(){
            for(int i=0;i<MemoRows.Length;i++){
                int index=MemoRows[i];
                int slot=GameText.Get("rx."+products[index].id).IndexOf("{0}",StringComparison.Ordinal);
                Line(Product(index,true),new Rect(73,191+i*228,878,101),navy,true,true,slot);
            }
            Fill(new Rect(68,350,495,9),navy);
        }
        void Pack(string name){
            // Normalized atlas coordinates. Ink is part of the inspected mesh, so
            // flipping the box never shows lettering from an occluded face.
            void Label(int i,Rect front,Rect back,Color bg,Color fg){
                void Face(Rect rect){
                    Fill(rect,bg);
                    var inset=new Rect(rect.x+4,rect.y+rect.height*.21f,rect.width-8,rect.height*.58f);
                    string label=Product(i,false);
                    int space=label.IndexOf(' ');
                    if(rect.height>95&&space>0){
                        Line(label[..space],new Rect(inset.x,inset.y,inset.width,inset.height*.43f),fg);
                        Line(label[(space+1)..],new Rect(inset.x,inset.center.y,inset.width,inset.height*.45f),fg);
                    }else Line(label,inset,fg);
                }
                Face(front);Face(back);
            }
            var green=new Color32(13,82,52,255);
            var red=new Color32(175,12,36,255);
            var brown=new Color32(98,33,16,255);
            var amber=new Color32(248,188,66,255);
            switch(name){
                case "RxPrintAB":
                    Label(0,new Rect(6,44,254,82),new Rect(345,5,177,51),amber,Color.black);
                    Label(1,new Rect(6,302,254,77),new Rect(332,272,151,48),green,paper);
                    break;
                case "RxPrintCD":
                    Label(2,new Rect(6,34,254,95),new Rect(345,8,159,31),red,paper);
                    Label(3,new Rect(8,209,249,79),new Rect(350,184,143,31),navy,paper);
                    break;
                case "RxPrintEF":
                    Label(4,new Rect(8,28,240,67),new Rect(359,4,128,36),new Color32(171,9,76,255),paper);
                    Label(5,new Rect(11,208,207,80),new Rect(362,182,144,33),amber,brown);
                    break;
                case "RxPrintGH":
                    Label(6,new Rect(104,28,156,111),new Rect(330,5,195,36),green,paper);
                    Label(7,new Rect(8,216,210,97),new Rect(389,184,130,33),navy,paper);
                    break;
                case "RxPrintIJ":
                    Label(8,new Rect(19,71,221,115),new Rect(275,15,244,51),navy,amber);
                    Label(9,new Rect(15,303,230,135),new Rect(275,279,244,51),paper,brown);
                    break;
            }
        }
        void Plan(Texture2D source){
            // Sample clean paper inside each room. Keep door gaps, ink marks and
            // the elevator symbol aligned with the original 1127 x 1396 map.
            void Room(string key,float x,float y,float w,float h=76,float size=25,float inset=3,float down=0){
                var box=new Rect(x-w/2,y-h/2,w,h);
                Set(source,0,Color.white);
                float cleanY=key=="title"?119:key=="stairs"?158:box.y-4;
                Quad(box,new Rect(box.x/width,1-cleanY/height,w/width,9/height));
                var lines=GameText.Get("map.ward."+key).Split('\n');
                // Erase the entire Korean label, then leave room for symbols and numbers.
                if(lines.Length>1)y+=down;
                for(int i=0;i<lines.Length;i++)
                    Line(lines[i],new Rect(box.x+inset,y+(i-lines.Length*.5f)*(size+6)+3,w-2*inset,size),teal);
            }
            Room("title",484,77,695,59,36);
            Room("pediatrics",231,229,167);
            Room("internal",410,229,152);
            Room("neuro",763,229,141);
            Room("thoracic",916,229,127,size:22,down:9);
            Room("stairs",590,187,151,48);
            Room("ct",238,491,177);
            Room("ultrasound",238,622,177,57,inset:35);
            Room("film",238,748,177,size:22,down:11);
            Room("scopeOne",497,509,120,92);
            Room("scopeTwo",629,509,120,92);
            Room("recovery",563,687,242);
            Room("ortho",889,591,180);
            Room("lung",245,909,187);
            Room("women",245,1061,187);
            Room("men",245,1195,187);
            Room("dressing",530,928,148);
            Room("blood",530,1061,148);
            Room("treatment",530,1195,148);
            Room("surgery",802,1061,317,114,36);
            Set(source,0,Color.white);
            Quad(new Rect(524,212,131,70),new Rect(.46f,.752f,.11f,.023f));
            Line("↓ 1F",new Rect(537,215,106,22),teal);
            Line("↑ 3F",new Rect(537,253,106,22),teal);
        }
    }
}
