using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string walletName="포녀의 지갑";
        Transform walletDrop;
        Mesh walletMesh;
        Vector3[] walletFlat,walletNormal,walletBent,walletBentNormal;
        Material identityPrint,debitPrint;
        Matrix4x4 walletCover;
        float walletOpen;
        Quaternion walletDrag;

        void LoadWallet(){
            if(walletMesh)return;
            var source=Resources.Load<GameObject>("PonyeoWallet/Bifold").GetComponentInChildren<MeshFilter>().sharedMesh;
            walletMesh=sceneAssets.Own(Instantiate(source));
            walletMesh.MarkDynamic();
            walletFlat=source.vertices;
            walletNormal=source.normals;
            walletBent=new Vector3[source.vertexCount];
            walletBentNormal=new Vector3[source.vertexCount];
        }

        void PlaceWallet(){
            LoadWallet();
            BendWallet(0);
            var bed=endoscopy.transform.Find("Scope Room I - Video endoscopy/ScopeTable");
            walletDrop=new GameObject(walletName).transform;
            walletDrop.SetParent(bed,false);
            walletDrop.localPosition=new Vector3(-.035f,.642f,.63f);
            walletDrop.localRotation=Quaternion.Euler(90,166,0);
            var leather=new GameObject("Leather",typeof(MeshFilter),typeof(MeshRenderer)){layer=11};
            leather.transform.SetParent(walletDrop,false);
            var b=walletMesh.bounds;
            const float scale=.127f;
            leather.transform.localScale=Vector3.one*scale;
            leather.transform.localPosition=-scale*new Vector3(b.center.x,b.center.y,b.max.z);
            leather.GetComponent<MeshFilter>().sharedMesh=walletMesh;
            var skin=sceneAssets.Own(new Material(badgePrint));
            skin.SetTexture("_BaseMap",Resources.Load<Texture2D>("PonyeoWallet/Leather"));
            leather.GetComponent<MeshRenderer>().sharedMaterial=skin;
            PickupSparkle(walletDrop,walletDrop.position+Vector3.up*.035f);
        }

        void FindWallet(){
            if(level!=1||!walletDrop||!walletDrop.gameObject.activeInHierarchy)return;
            var from=player.transform.position+Vector3.up*1.32f;
            var to=walletDrop.position+Vector3.up*.055f;
            // ScopeTable has one tall box around both the backrest and the low foot cushion.
            if((to-from).sqrMagnitude<1.64f*1.64f&&
               (!Physics.Linecast(from,to,out var hit,1,QueryTriggerInteraction.Ignore)||hit.transform==walletDrop.parent))
                Offer(FocusKind.Wallet,walletDrop);
        }

        void PrepareWalletView(){
            LoadWallet();
            Material Print(string key)=>sceneAssets.Own(new Material(badgeViewer.shader){
                mainTexture=localizedPrint.Read(Resources.Load<Texture2D>("PonyeoWallet/"+key))
            });
            if(!identityPrint)identityPrint=Print("Identity");
            if(!debitPrint)debitPrint=Print("Debit");
            inspectionMesh=walletMesh;
            badgeViewer.mainTexture=Resources.Load<Texture2D>("PonyeoWallet/Leather");
            walletOpen=0;
            BendWallet(0);
        }

        void OpenWallet(){
            walletDrag=Quaternion.AngleAxis(badgeAngles.y,Vector3.right)*Quaternion.AngleAxis(-badgeAngles.x,Vector3.up);
            badgeAngles=Vector2.zero;
            walletOpen=.0001f;
            badgeDirty=true;
        }

        void AnimateWallet(){
            walletOpen=Min(1,walletOpen+Time.unscaledDeltaTime/.84f);
            float t=SmoothStep(0,1,walletOpen);
            BendWallet(t);
            inspectionPose=Matrix4x4.Rotate(Quaternion.Slerp(walletDrag,Quaternion.identity,t))*inspectionPose;
            badgeDirty=true;
        }

        // Bend only the subdivided leather spine. Its centreline keeps the same length.
        // The flower sits on the back of the ID pocket. Fold this leaf over the debit card.
        void BendWallet(float open){
            const float half=.072f;
            float angle=PI*(1-open);
            float radius=angle>.0001f?2*half/angle:0;
            Vector3 Arc(float a)=>new(half-radius*Sin(a),0,radius*(Cos(a)-1));
            walletCover=radius==0?Matrix4x4.identity:
                Matrix4x4.TRS(Arc(angle),Quaternion.AngleAxis(-angle*Rad2Deg,Vector3.up),Vector3.one)*
                Matrix4x4.Translate(Vector3.right*half);
            for(int i=0;i<walletFlat.Length;i++){
                var p=walletFlat[i];
                var n=walletNormal[i];
                if(radius==0||p.x>=half){
                    walletBent[i]=p;
                    walletBentNormal[i]=n;
                }else if(p.x<=-half){
                    walletBent[i]=walletCover.MultiplyPoint3x4(p);
                    walletBentNormal[i]=walletCover.MultiplyVector(n);
                }else{
                    float a=(half-p.x)/radius;
                    var rotation=Quaternion.AngleAxis(-a*Rad2Deg,Vector3.up);
                    walletBent[i]=Arc(a)+rotation*new Vector3(0,p.y,p.z);
                    walletBentNormal[i]=rotation*n;
                }
            }
            walletMesh.vertices=walletBent;
            walletMesh.normals=walletBentNormal;
            walletMesh.RecalculateBounds();
            var b=walletMesh.bounds;
            float size=.129f/Max(b.size.x,Max(b.size.y,b.size.z));
            inspectionPose=Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(-10*(1-open),13*(1-open),-6*(1-open)),Vector3.one*size)*
                Matrix4x4.Translate(-b.center);
        }

        Matrix4x4 FitWallet(Matrix4x4 m){
            // Allow a wider view of the prints, but keep the corners in frame during a drag.
            var e=walletMesh.bounds.extents;
            float dx=Abs(m.m00)*e.x+Abs(m.m01)*e.y+Abs(m.m02)*e.z;
            float dy=Abs(m.m10)*e.x+Abs(m.m11)*e.y+Abs(m.m12)*e.z;
            float limit=InventoryOpen?.071f:Min(.071f,40/WalletViewWidth);
            return Matrix4x4.Scale(Vector3.one*Min(1,Min(.071f/dx,limit/dy)))*m;
        }

        void DrawWalletCards(CommandBuffer cmd,Matrix4x4 camera,Matrix4x4 model){
            void Print(Material ink,Matrix4x4 panel,float x){
                var pose=model*panel*Matrix4x4.TRS(new Vector3(x,.121f,-.029f),Quaternion.identity,
                    new Vector3(.714f/.084f,.451f/.126f,1.5f))*badgeModel.transform.localToWorldMatrix;
                ink.SetMatrix("_Orientation",pose);
                ink.SetMatrix("_ObjectToClip",camera*pose);
                cmd.DrawMesh(badgeModel.sharedMesh,Matrix4x4.identity,ink,0,0);
            }
            Print(identityPrint,walletCover,-.503f);
            Print(debitPrint,Matrix4x4.identity,.503f);
        }

        float WalletViewWidth=>Lerp(418,850,SmoothStep(0,1,walletOpen));
        void DrawWalletPreview(){
            float t=SmoothStep(0,1,walletOpen);
            float width=WalletViewWidth;
            GUI.DrawTexture(new Rect(640-width/2,Lerp(221,348,t)-width/2,width,width),badgeImage);
            if(walletOpen==0){
                opening.DrawMapShade(uiBounds);
                opening.DrawMapCaption(this,"이 지갑은... 포녀 지갑이잖아?",ArrivalDialogue.Curious,false);
            }
        }

        IEnumerator RecallWallet(){
            InSequence=true;
            var lamp=player.flashlight;
            float power=lamp.intensity,lens=player.view.fieldOfView;
            bool lit=lamp.enabled;
            var memory=new GameObject("Operating table memory").AddComponent<Volume>();
            memory.transform.SetParent(transform,false);
            memory.isGlobal=true;
            memory.priority=100;
            memory.weight=0;
            var profile=memory.profile;
            var tint=profile.Add<ColorAdjustments>();
            tint.postExposure.Override(.85f);
            var sepia=profile.Add<ChannelMixer>();
            sepia.redOutRedIn.Override(44);
            sepia.redOutGreenIn.Override(77);
            sepia.redOutBlueIn.Override(19);
            sepia.greenOutRedIn.Override(33);
            sepia.greenOutGreenIn.Override(66);
            sepia.greenOutBlueIn.Override(15);
            sepia.blueOutRedIn.Override(20);
            sepia.blueOutGreenIn.Override(42);
            sepia.blueOutBlueIn.Override(14);
            var vignette=profile.Add<Vignette>();
            vignette.intensity.Override(.33f);
            vignette.smoothness.Override(.54f);
            var anchor=walletDrop.parent.position;
            var eye=anchor+new Vector3(-.5f,1.59f,-1.67f);
            void Remember(float u){
                FilmShot(eye+new Vector3(.16f,-.08f,.14f)*u,anchor+new Vector3(.23f,.94f,.1f),48-4*u);
            }
            try{
                lamp.enabled=true;
                lamp.intensity=3;
                player.SetPlayerVisible(false);
                yield return Shot(.32f,u=>{memory.weight=SmoothStep(0,1,u);Remember(.2f*u);});
                opening.Begin(player,ArrivalDialogue.Scene.WalletMemory);
                player.SetPlayerVisible(false);
                float start=Time.time;
                while(opening.BlocksInput){
                    Remember(.2f+.8f*(1-Exp(-(Time.time-start)*.55f)));
                    yield return null;
                }
                yield return Shot(.24f,u=>memory.weight=1-SmoothStep(0,1,u));
            }finally{
                memory.enabled=false;
                Destroy(memory.gameObject);
                foreach(var component in profile.components)Destroy(component);
                Destroy(profile);
                lamp.intensity=power;
                lamp.enabled=lit;
                player.view.fieldOfView=lens;
                player.SetPlayerVisible(true);
                player.PlaceCamera(1);
                InSequence=false;
            }
            opening.Begin(player,ArrivalDialogue.Scene.WalletFound);
            while(opening.BlocksInput)yield return null;
            PlayItemPickup(ItemView.Wallet);
        }
    }
}
