using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly Color trialInk=new Color32(28,47,66,255);
        static readonly Color trialMuted=new Color32(78,100,119,255);
        static readonly Color trialLine=new Color32(206,218,227,255);
        static readonly Color trialTeal=new Color32(11,100,111,255);
        static readonly Color trialMint=new Color32(124,236,220,255);
        static readonly Color trialNavy=new Color32(17,40,60,255);
        static readonly Color trialListPaper=new Color32(247,250,251,255);
        static readonly Rect trialScreen=new(80,29,1120,580);
        [System.NonSerialized] GUIStyle trialText;

        void TrialLabel(Rect rect,string value,int size,Color color,bool bold=false,
            TextAnchor align=TextAnchor.MiddleLeft){
            trialText??=new GUIStyle(style){padding=new RectOffset(),clipping=TextClipping.Clip};
            trialText.font=GameFonts.Current;
            trialText.fontSize=size;
            trialText.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            trialText.alignment=align;
            trialText.wordWrap=align==TextAnchor.UpperLeft;
            HospitalHud.OptionText(rect,value,trialText,color);
        }

        static void TrialBox(Rect r,Color color,float radius=0){
            GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius);
        }

        void DrawTrialComputer(){
            if(recallStage==RecallStage.Wallet){DrawItemView();return;}
            if(recallStage==RecallStage.Journal){DrawOpenSheet();return;}
            if(ShowingTrialReport){DrawTrialReport();return;}
            var mouse=PadPointer();
            SafeRect(uiBounds,new Color(.006f,.012f,.019f,.90f));
            // Physical casing. Keep all geometry in the HUD's logical space at every aspect ratio.
            TrialBox(new Rect(61,10,1158,638),new Color32(76,80,82,255),11);
            TrialBox(new Rect(62,12,1156,635),new Color32(30,33,36,255),10);
            TrialBox(new Rect(65,15,1150,628),new Color32(19,22,25,255),8);
            TrialBox(new Rect(76,25,1128,588),Color.black,3);
            SafeRect(new Rect(79,613,1122,1),new Color(1,1,1,.14f));
            for(int i=0;i<5;i++){
                var key=new Rect(103+i*26,626,18,5);
                TrialBox(new Rect(key.x,key.y+1,18,5),new Color(1,1,1,.15f),2);
                TrialBox(key,new Color(.035f,.04f,.05f),2);
            }
            TrialBox(new Rect(1165,624,14,6),new Color(.14f,.95f,.76f,.13f),3);
            TrialBox(new Rect(1167,626,10,2),trialMint,1);
            if(selectedSubject<0)DrawTrialLogin(mouse);
            else DrawTrialChart(mouse);
            if(ReadingPonyeo&&recallStage==RecallStage.None&&!trialChartTexture&&Event.current.type==EventType.Repaint)
                MirrorTrialChart();
            // Top edge rests on the bezel below the LCD. The note stays put when the app changes pages.
            var memo=WardArt(ref trialMemo,"TrialMemo");
            GUI.color=new Color(0,0,0,.53f);
            GUI.DrawTexture(new Rect(918,613,222,110),memo);
            GUI.color=new Color(.93f,.93f,.93f);
            GUI.DrawTexture(new Rect(912,606,222,110),memo);
            GUI.color=Color.white;
            if(recallStage!=RecallStage.None)DrawTrialRecall();
            else DrawTrialReview();
        }

        const float secondSignalDrop=.46f,interferenceDuration=.87f,nameSettleDuration=.9f;
        Texture2D trialStatic;
        AudioClip trialHiss;

        // The two signal drops share one envelope for the LCD and the speaker.
        static float SignalLoss(float t){
            if(t<.35f)return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.35f,t));
            if(t<secondSignalDrop)return 0;
            return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.71f,interferenceDuration,t));
        }

        void PlayTrialInterference(){
            if(!trialStatic){
                var rng=new System.Random(417);
                trialStatic=sceneAssets.Own(new Texture2D(448,232,TextureFormat.RGBA32,false){
                    filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat
                });
                var grain=new Color32[trialStatic.width*trialStatic.height];
                for(int i=0;i<grain.Length;i++){
                    byte v=(byte)rng.Next(256);
                    grain[i]=new Color32(v,v,v,255);
                }
                trialStatic.SetPixels32(grain);
                trialStatic.Apply(false,true);
                const int rate=24000;
                var wave=new float[(int)(rate*interferenceDuration)];
                float last=0;
                for(int i=0;i<wave.Length;i++){
                    float t=(float)i/rate;
                    float noise=(float)rng.NextDouble()*2-1;
                    wave[i]=(noise-last*.4f)*SignalLoss(t)*(.47f+.18f*Mathf.Sin(301*t));
                    last=noise;
                }
                trialHiss=sceneAssets.Own(AudioClip.Create("LCD interference",wave.Length,1,rate,false));
                trialHiss.SetData(wave,0);
            }
            cues.PlayOneShot(trialHiss,.32f);
        }

        void DrawTrialReview(){
            float t=ReviewElapsed;
            var (line,face)=reviewStage switch{
                ReviewStage.Familiar=>("잠깐, 이 이름이랑 사진... 어디서 봤더라",ArrivalDialogue.Curious),
                ReviewStage.Recognition=>("실종자 전단에서 봤던 그 사람이잖아...",ArrivalDialogue.Worried),
                ReviewStage.SignalReaction=>("컴퓨터가 왜 이래, 갑자기... 어라라?",ArrivalDialogue.Curious),
                ReviewStage.NameFound=>("포녀의 이름이 있어!",ArrivalDialogue.Worried),
                ReviewStage.Antibody=>(antibodyFinding,ArrivalDialogue.Serious),
                ReviewStage.OnlySubject=>(onlySubject,ArrivalDialogue.Worried),
                ReviewStage.Transfer=>(transferOrder,ArrivalDialogue.Angry),
                _=>(null,0)
            };
            if(line!=null){
                ShadeTrialCaption();
                opening.DrawMapCaption(this,line,face,true);
            }else if(reviewStage==ReviewStage.Flyer){
                SafeRect(uiBounds,new Color(.085f,.054f,.032f,.90f));
                float h=656+26*Mathf.SmoothStep(0,1,t);
                GUI.color=new Color(1,.86f,.66f);
                GUI.DrawTexture(new Rect(350,360-h/2,580,h),SheetArt(RecordId.MissingSuhyeon),ScaleMode.ScaleToFit);
                GUI.color=Color.white;
            }else if(reviewStage==ReviewStage.Interference&&t<interferenceDuration){
                float strength=SignalLoss(t);
                int frame=(int)(t*40);
                GUI.color=new Color(.83f,.96f,1,.9f*strength);
                GUI.DrawTextureWithTexCoords(trialScreen,trialStatic,new Rect(frame*.371f,frame*.617f,1,1));
                for(int i=0;i<9;i++){
                    float height=3+(frame*7+i*13)%24;
                    float y=trialScreen.y+(i*137+frame*83)%(trialScreen.height-height);
                    GUI.color=new Color(.71f,.96f,1,strength);
                    GUI.DrawTextureWithTexCoords(new Rect(trialScreen.x,y,trialScreen.width,height),
                        trialStatic,new Rect(frame*.23f,i*.163f,.16f,.012f));
                }
                GUI.color=Color.white;
                for(float y=trialScreen.y;y<trialScreen.yMax;y+=4)
                    SafeRect(new Rect(trialScreen.x,y,trialScreen.width,1),new Color(0,.02f,.08f,.41f*strength));
            }
        }

        // After the second static burst, only the new name drifts out of register.
        void DrawSignalName(Rect rect,string name){
            float t=ReviewElapsed-interferenceDuration;
            float strength=1-Mathf.SmoothStep(0,1,t/nameSettleDuration);
            float phase=t*16;
            void Channel(float angle,Color color){
                var echo=rect;
                echo.x+=strength*8*Mathf.Cos(angle);
                echo.y+=strength*3*Mathf.Sin(angle);
                color.a=.78f*strength;
                TrialLabel(echo,name,21,color,true);
            }
            Channel(phase,new Color(1,.06f,.18f));
            Channel(phase+2.094f,new Color(0,.88f,.52f));
            Channel(phase+4.189f,new Color(.1f,.32f,1));
            rect.x+=2*strength*Mathf.Sin(phase);
            TrialLabel(rect,name,21,trialInk);
        }

        void TrialBrand(float x,float y,Color cross,Color ink){
            TrialBox(new Rect(x,y+10,30,10),cross,2);
            TrialBox(new Rect(x+10,y,10,30),cross,2);
            TrialBox(new Rect(x+10,y+10,10,10),Color.white);
            TrialLabel(new Rect(x+42,y-5,GameText.Language==0?210:320,40),"명숙 종합병원",22,ink,true);
        }

        void DrawTrialLogin(Vector2 mouse){
            GUI.DrawTexture(trialScreen,WardArt(ref trialCampus,"TrialCampus"),ScaleMode.ScaleAndCrop);
            TrialBox(trialCancel,trialCancel.Contains(mouse)?trialTeal:trialNavy,5);
            TrialLabel(trialCancel,"취소",17,Color.white,false,TextAnchor.MiddleCenter);
            TrialBrand(139,91,trialTeal,trialNavy);
            TrialLabel(new Rect(139,133,582,60),"임상시험 대상자 관리 프로그램",35,trialNavy,true);

            // Login controls use the very same rects as mouse input and keyboard feedback.
            TrialBox(new Rect(750,98,388,479),new Color(.003f,.01f,.03f,.30f),12);
            TrialBox(new Rect(752,94,384,478),new Color32(86,122,144,255),11);
            TrialBox(new Rect(753,95,382,476),new Color32(16,35,54,255),10);
            TrialLabel(new Rect(792,113,278,45),"사용자 인증",24,Color.white,true);
            var light=new Color32(190,211,229,255);
            TrialLabel(new Rect(792,166,200,31),"비밀번호",17,light);
            TrialLabel(new Rect(1010,166,84,31),trialDigits.Length+" / 6",16,light,false,TextAnchor.MiddleRight);
            bool rejected=Time.unscaledTime<rejectedUntil;
            var error=new Color32(255,154,143,255);
            for(int i=0;i<ponyeoTrialNumber.Length;i++){
                var cell=new Rect(792+i*52,204,42,49);
                bool active=i==trialDigits.Length;
                TrialBox(cell,rejected?error:active?trialMint:new Color32(63,90,110,255),4);
                TrialBox(new Rect(cell.x+1,205,40,47),new Color32(6,20,34,255),3);
                if(i<trialDigits.Length)
                    TrialLabel(cell,trialDigits[i].ToString(),25,Color.white,true,TextAnchor.MiddleCenter);
                else if(active&&!rejected&&Time.unscaledTime%1<.65f)
                    SafeRect(new Rect(cell.x+20,218,2,21),trialMint);
            }
            for(int i=0;i<padKeys.Length;i++){
                var key=TrialDigit(i);
                char ch=padKeys[i];
                bool down=trialKey==ch&&Time.unscaledTime<trialKeyUntil;
                bool hover=key.Contains(mouse);
                bool number=char.IsDigit(ch);
                Color edge=hover||down?trialMint:new Color32(60,88,111,255);
                Color face=down?trialMint:hover?new Color32(47,84,102,255):
                    number?new Color32(33,57,79,255):new Color32(20,42,62,255);
                TrialBox(key,edge,5);
                TrialBox(new Rect(key.x+1,key.y+1,key.width-2,key.height-2),face,4);
                var label=ch=='C'?"전체 삭제":ch=='←'?"지우기":ch.ToString();
                TrialLabel(key,label,number?24:16,down?trialNavy:number?Color.white:light,false,TextAnchor.MiddleCenter);
            }
            if(rejected)TrialLabel(new Rect(759,528,370,35),"비밀번호가 일치하지 않습니다.",17,error,false,TextAnchor.MiddleCenter);
        }

        void DrawTrialChart(Vector2 mouse){
            SafeRect(trialScreen,Color.white);
            SafeRect(new Rect(80,29,1120,65),trialNavy);
            TrialBrand(105,46,trialMint,Color.white);
            float divider=GameText.Language==0?304:484;
            SafeRect(new Rect(divider,48,1,27),new Color(1,1,1,.3f));
            TrialLabel(new Rect(divider+26,36,1019-divider,50),"임상시험 대상자 관리 프로그램",21,Color.white);
            SafeRect(new Rect(80,94,285,515),trialListPaper);
            SafeRect(new Rect(364,94,1,515),trialLine);
            TrialLabel(new Rect(105,94,168,59),"대상자 명단",20,trialInk,true);
            TrialLabel(new Rect(277,94,63,59),GameText.Format("ward.chart.count",VisibleSubjects),17,trialMuted,false,TextAnchor.MiddleRight);
            TrialLabel(new Rect(398,94,560,59),"대상자 상세 정보",20,trialInk,true);
            SafeRect(new Rect(365,152,835,1),trialLine);
            for(int i=0;i<VisibleSubjects;i++){
                var row=TrialRow(i);
                bool selected=i==selectedSubject;
                var member=trialSubjects[i];
                if(selected){
                    SafeRect(row,trialTeal);
                    SafeRect(new Rect(row.x,row.y,5,row.height),trialMint);
                }else{
                    if(recallStage==RecallStage.None&&reviewStage==ReviewStage.Chart&&row.Contains(mouse))
                        SafeRect(row,new Color32(222,239,242,255));
                    if(!Reviewed(i))TrialBox(new Rect(90,row.center.y-3,6,6),trialTeal,3);
                    SafeRect(new Rect(row.x+19,row.yMax-1,row.width-38,1),trialLine);
                }
                // Stack longer names and statuses without changing the row's hit area.
                bool stack=GameText.Language!=0;
                var nameRect=stack?new Rect(105,row.y+6,235,35):new Rect(105,row.y,115,row.height);
                if(i==PonyeoIndex&&reviewStage==ReviewStage.Interference)DrawSignalName(nameRect,member.name);
                else TrialLabel(nameRect,member.name,21,selected?Color.white:trialInk,selected);
                if(i==PonyeoIndex&&!Reviewed(i)){
                    // Let the last row resolve through the static without disclosing the chart status.
                    if(reviewStage==ReviewStage.Interference&&ReviewElapsed<interferenceDuration){
                        float fade=Mathf.InverseLerp(secondSignalDrop,interferenceDuration,ReviewElapsed);
                        GUI.color=new Color(.76f,.95f,1,1-fade);
                        GUI.DrawTextureWithTexCoords(row,trialStatic,new Rect((int)(ReviewElapsed*30)*.37f,0,.27f,.08f));
                        GUI.color=Color.white;
                    }
                    continue;
                }
                var statusRect=stack?new Rect(105,row.y+39,235,29):new Rect(221,row.y,119,row.height);
                TrialLabel(statusRect,member.status,17,selected?Color.white:trialMuted,false,
                    stack?TextAnchor.MiddleLeft:TextAnchor.MiddleRight);
            }
            var subject=trialSubjects[selectedSubject];
            DrawSubjectPhoto(subject.photo);
            TrialLabel(new Rect(590,168,477,46),subject.name,29,trialInk,true);
            void Field(int y,string caption,string value){
                SafeRect(new Rect(590,y,576,1),trialLine);
                TrialLabel(new Rect(590,y,178,40),caption,17,trialMuted);
                TrialLabel(new Rect(776,y,390,40),value,19,trialInk);
            }
            if(recallStage!=RecallStage.None)SafeRect(new Rect(768,220,126,30),new Color32(255,225,139,255));
            Field(215,"임상시험 식별번호",subject.number);
            Field(255,"성별 / 연령",subject.personal);
            Field(295,"신상 정보",subject.intake);
            Field(335,"관리 상태",subject.status);
            SafeRect(new Rect(398,397,768,1),trialLine);
            void Paragraph(int y,string title,string text){
                TrialLabel(new Rect(398,y,767,31),title,19,trialTeal,true);
                TrialLabel(new Rect(398,y+34,767,59),text,19,trialInk,false,TextAnchor.UpperLeft);
            }
            // The chart and the spoken lines share sources. Translate them before joining.
            string observation=subject.observation,followUp=subject.followUp;
            if(ReadingPonyeo){
                string join=GameText.Tag is "ja" or "zh-Hans" or "zh-Hant"?"":" ";
                observation=(GameText.T(observation)+join+GameText.T(onlySubject)).Replace('\n',' ');
                followUp=GameText.T(followUp).Replace('\n',' ');
            }
            Paragraph(408,GameText.Language==0?"특이사항":GameText.Get("ward.chart.findings"),observation);
            Paragraph(504,"경과 기록",followUp);
        }

        void DrawSubjectPhoto(int photo){
            Texture2D art;
            Rect crop;
            if(photo==walletPhoto){
                if(!trialIdentity)trialIdentity=Resources.Load<Texture2D>("PonyeoWallet/Identity");
                art=trialIdentity;
                crop=new Rect(652f/2048,1-451f/648,322f/2048,409f/648);
            }else if(photo==suhyeonPhoto){
                art=WardArt(ref trialSuhyeon,"TrialSuhyeon");
                crop=new Rect(0,0,1,1);
            }else{
                art=WardArt(ref trialPortraits,"TrialPortraits");
                crop=new Rect(photo%2*.5f+.002f,photo<2?.502f:.002f,.496f,.496f);
            }
            SafeRect(new Rect(398,173,162,202),trialLine);
            if(art)GUI.DrawTextureWithTexCoords(new Rect(399,174,160,200),art,crop);
        }
    }
}
