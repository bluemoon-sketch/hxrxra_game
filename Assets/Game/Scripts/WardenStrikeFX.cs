using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Pair each wrist with the attack clock. Keep the newest point live even above 90 fps.
        const int TrailSamples=16;
        const float BurstDuration=.85f;
        enum TrailHands { None, Right, Left, Both }
        Vector4[] clawPath;
        int pathCount;
        Material strikeFX;
        Light strikeLight;

        void PrepareStrikeFX(Vector3 floor,bool lane){
            if(clawPath?.Length!=TrailSamples*2)clawPath=new Vector4[TrailSamples*2];
            pathCount=0;
            strikeFX=new Material(Resources.Load<Shader>("WardenStrike"));
            strikeFX.SetTexture("_Clearance",clearance);
            strikeFX.SetVector("_Origin",floor);
            strikeFX.SetVector("_Forward",strikeForward);
            strikeFX.SetFloat("_Lane",lane?1:0);
            strikeFX.SetFloat("_Arc",SweepingArm?1:0);
            if(SweepingArm)return;
            strikeLight=new GameObject("Warden impact").AddComponent<Light>();
            strikeLight.transform.SetParent(transform,false);
            strikeLight.type=LightType.Point;
            strikeLight.color=new Color(1,.36f,.13f);
            strikeLight.range=lane?2.5f:3.7f;
            strikeLight.shadows=LightShadows.None;
            strikeLight.enabled=false;
        }

        void DrawClaws(){
            bool second=pattern==Pattern.Swipe&&attackTime>(FirstSwipe+SecondSwipe)*.5f;
            float t=attackTime-(second?SecondSwipe:FirstSwipe);
            if(t<-.15f||t>.255f)return;
            DrawStrikeFX(t,second?TrailHands.Left:TrailHands.Right,0);
        }

        void DrawHeavyFX(bool tired){
            var move=tired?lastPattern:pattern;
            bool slam=move==Pattern.Circle;
            float t=tired?attackTime:attackTime-(move==Pattern.Feint?FeintEnd:Windup);
            float release=slam?SlamRelease:move==Pattern.Feint?FeintTurn:ChargeLaunch;
            if(!tired&&attackTime<release){
                // Only the full windup draws air into the claws. Keep the swing trail separate.
                if(move!=Pattern.Feint&&attackTime>.31f){
                    strikeFX.SetVector("_PalmR",wrists[0].position-wrists[0].up*.25f);
                    strikeFX.SetVector("_PalmL",wrists[1].position-wrists[1].up*.25f);
                    // Six drifting wisps per hand, each bent over six segments.
                    DrawStrikeFX(attackTime,TrailHands.None,12*6,release-attackTime);
                }
                return;
            }
            if(t>=BurstDuration){
                strikeLight.enabled=false;
                return;
            }
            // Use actual travel so a charge stopped by a wall ends its wake there too.
            float contact=slam?(tired?warning.GetFloat("_Contact"):0):
                Mathf.Clamp(Vector3.Dot(transform.position-strikeOrigin,strikeForward),0,LaneLength);
            if(!slam)warning.SetFloat("_Travel",contact);
            strikeFX.SetFloat("_Contact",contact);
            float flash=tired?Mathf.Pow(1-Mathf.Clamp01(t/.27f),3):0;
            strikeLight.enabled=flash>.002f;
            if(strikeLight.enabled){
                strikeLight.transform.position=strikeOrigin+strikeForward*contact+Vector3.up*(slam?.63f:.95f);
                strikeLight.intensity=flash*(slam?8:5);
            }
            // The shader draws 24 dust plumes and 64 sparks at contact, 10 and 26 in the wake.
            DrawStrikeFX(t,tired?TrailHands.None:TrailHands.Both,tired?88:slam?0:36);
        }

        void DrawStrikeFX(float t,TrailHands hands,int particles,float mistRemaining=0){
            if(hands!=TrailHands.None){
                if(pathCount>0&&t<clawPath[0].w)pathCount=0;
                if(pathCount<2||clawPath[0].w-clawPath[2].w>=1f/90){
                    pathCount=Mathf.Min(TrailSamples,pathCount+1);
                    System.Array.Copy(clawPath,0,clawPath,2,2*(pathCount-1));
                }
                for(int i=0;i<2;i++){
                    var tip=wrists[i].position-wrists[i].up*.37f;
                    clawPath[i]=new Vector4(tip.x,tip.y,tip.z,t);
                }
                strikeFX.SetVectorArray("_Path",clawPath);
            }
            int segments=hands==TrailHands.None?0:pathCount-1;
            int ribbons=segments*(hands==TrailHands.Both?6:3);
            if(ribbons+particles==0)return;
            strikeFX.SetInt("_Segments",segments);
            strikeFX.SetInt("_Ribbons",ribbons);
            strikeFX.SetInt("_Hand",hands==TrailHands.Left?1:0);
            strikeFX.SetFloat("_Clock",t);
            strikeFX.SetFloat("_MistRemaining",mistRemaining);
            var draw=new RenderParams(strikeFX){
                camera=tour.player.view,worldBounds=new Bounds(strikeOrigin,Vector3.one*16),
                receiveShadows=false
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6*(ribbons+particles));
        }

        void StopStrikeFX(){
            if(strikeLight){Destroy(strikeLight.gameObject);strikeLight=null;}
            if(strikeFX){Destroy(strikeFX);strikeFX=null;}
        }
    }
}
