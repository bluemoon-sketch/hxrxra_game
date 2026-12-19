using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string chipKey=checkpoint+".bloodChip";
        enum ChipState { Missing, Collected, Identified }
        ChipState chipState;
        string ChipName=>chipState==ChipState.Identified?"룩 문양 칩":"피가 묻은 칩";
        static bool IsChip(ItemView kind)=>kind is ItemView.Chip or ItemView.Pawn or ItemView.Knight;
        bool ShowChipSymbol(ItemView kind)=>kind is ItemView.Pawn or ItemView.Knight||(kind==ItemView.Chip&&chipState==ChipState.Identified);
        Rect ChipFace(ItemView kind)=>new(ShowChipSymbol(kind)?.5f:0,0,.5f,1);
        GameObject floatingChip;
        static readonly Vector3 chipRest=new(.034f,.554f,-.085f);
        Mesh chipMesh;
        Texture2D chipArt;
        Material chipPrint;
        bool nearChip,sawRookOnPickup;
        float chipNoticeUntil;

        // The two prints share a single atlas. Carry the edge inserts around the bevel.
        static Mesh MakeChip(){
            const int sides=96;
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new List<int>();
            void Ring(float radius,float z,bool back=false,bool rim=false){
                int row=points.Count;
                for(int j=0;j<sides;j++){
                    float angle=j*(Mathf.PI*2/sides);
                    var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    points.Add(new Vector3(dir.x*radius,dir.y*radius,z)*.034f);
                    float r=rim?.933f:radius*.994f;
                    uv.Add(new Vector2((back?.75f:.25f)+dir.x*(back?-.25f:.25f)*r,.5f+dir.y*.5f*r));
                    if(row==0)continue;
                    int a=row+j,b=row+(j+1)%sides;
                    if(radius>0){triangles.Add(a-sides);triangles.Add(b);triangles.Add(a);}
                    if(row>sides){triangles.Add(a-sides);triangles.Add(b-sides);triangles.Add(b);}
                }
            }
            Ring(0,-.079f);Ring(.605f,-.079f);Ring(.62f,-.088f);
            Ring(.964f,-.088f);Ring(.993f,-.073f);Ring(1,-.048f,false,true);
            Ring(1,.048f,false,true);Ring(.993f,.073f,false,true);
            // Split the UV seam behind the rim, keeping the rear crest upright when flipped.
            int seam=triangles.Count;
            Ring(.993f,.073f,true);
            triangles.RemoveRange(seam,triangles.Count-seam);
            Ring(.964f,.088f,true);Ring(.62f,.088f,true);Ring(.605f,.079f,true);Ring(0,.079f,true);
            var mesh=new Mesh{name="Casino chip"};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        GameObject PlaceChip(Transform parent,Vector3 position,ItemView kind,Texture2D art,out Material print){
            if(!chipMesh)chipMesh=MakeChip();
            print=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            print.SetTexture("_BaseMap",art);
            print.SetFloat("_Smoothness",.43f);
            var chip=new GameObject(kind==ItemView.Chip?"Bloodstained chip":kind+" chip"){layer=11};
            chip.transform.SetParent(parent,false);
            chip.transform.localPosition=position;
            chip.transform.localRotation=kind!=ItemView.Chip?Quaternion.Euler(-90,108,0):Quaternion.Euler(90,-15,0);
            chip.AddComponent<MeshFilter>().sharedMesh=chipMesh;
            chip.AddComponent<MeshRenderer>().sharedMaterial=print;
            var glow=PickupSparkle(chip.transform,chip.transform.position);
            if(kind==ItemView.Pawn)pawnGlow=glow;
            if(kind==ItemView.Knight)knightGlow=glow;
            return chip;
        }
        void PrepareChip(){
            chipArt=Resources.Load<Texture2D>("BloodChip");
            floatingChip=PlaceChip(pool.transform,chipRest,ItemView.Chip,chipArt,out chipPrint);
        }
        void SaveChip(ChipState state){
            chipState=state;
            if(ReadControls){PlayerPrefs.SetInt(chipKey,(int)state);PlayerPrefs.Save();}
        }
        bool TryBloodChip(bool use){
            nearChip=false;
            if(!Entered||level!=0||chipState!=ChipState.Missing||!BowlFilled||
               !floatingChip.activeInHierarchy||player.Busy||BlockInput)return false;
            var pos=player.transform.position;
            var local=secondStall.transform.InverseTransformPoint(pos);
            if(Mathf.Abs(local.x)>secondStall.span*.5f||(!secondStall.Open&&local.z<.08f))return false;
            var delta=floatingChip.transform.position-(pos+Vector3.up*1.18f);
            if(delta.sqrMagnitude>1.63f*1.63f||Vector3.Dot(player.view.transform.forward,delta.normalized)<.32f)return false;
            nearChip=!use;
            if(use){
                floatingChip.SetActive(false);
                sawRookOnPickup=false;
                Resume(true);
                BeginItemView(ItemView.Chip);
            }
            return true;
        }
        void FinishBloodChipPickup(){
            if(chipState!=ChipState.Missing)return;
            SaveChip(sawRookOnPickup?ChipState.Identified:ChipState.Collected);
            PlayItemPickup();
            chipNotice=ChipName;
            chipNoticeUntil=Time.time+2.2f;
        }
        void IdentifyChip(){
            // During pickup the chip has no inventory slot yet. Commit both states on ESC.
            if(!InventoryOpen){sawRookOnPickup=true;return;}
            if(chipState!=ChipState.Collected)return;
            SaveChip(ChipState.Identified);
            var item=inventory[selectedItem];
            item.name=ChipName;
            item.uv=ChipFace(item.view);
            inventory[selectedItem]=item;
        }

        // 0 is unseen, 1..4 retain the floor where Sujin vanished, -1 is collected.
        const string sujinKey=checkpoint+".sujin",pawnName="폰 문양의 칩";
        const int pawnInBag=-1;
        int pawnLocation;
        bool nearPawn;
        string chipNotice;
        GameObject pawnDrop,pawnGlow;
        Material pawnPrint;
        Texture2D pawnArt;
        void RestorePawn(int location){
            pawnLocation=location>=pawnInBag&&location<=floors.Length?location:0;
            nearPawn=false;
            if(pawnDrop)pawnDrop.SetActive(false);
            if(pawnLocation==0)return;
            if(!pawnArt)pawnArt=Resources.Load<Texture2D>("PawnChip");
            if(!chipMesh)chipMesh=MakeChip();
            if(pawnLocation==pawnInBag)return;
            var floor=floors[pawnLocation-1].transform;
            if(!pawnDrop)pawnDrop=PlaceChip(floor,new Vector3(-11.98f,.012f,7.05f),ItemView.Pawn,pawnArt,out pawnPrint);
            pawnDrop.transform.SetParent(floor,false);
            pawnGlow.SetActive(true);
            pawnDrop.SetActive(true);
        }
        void TakePawn(){
            if(pawnLocation!=level+1)return;
            RestorePawn(pawnInBag);
            if(ReadControls){
                PlayerPrefs.SetInt(sujinKey,pawnLocation);
                PlayerPrefs.SetInt(badgeFirstKey,badgeBeforeSujin?1:0);
                PlayerPrefs.Save();
            }
            PlayItemPickup();
            chipNotice=pawnName;
            chipNoticeUntil=Time.time+2.2f;
            opening.Begin(player,badgeBeforeSujin?ArrivalDialogue.Scene.PawnAfterBadge:ArrivalDialogue.Scene.PawnPickup);
        }
        bool TryPawn(Vector3 pos,bool use){
            if(pawnLocation!=level+1||player.Busy||pos.z>=7.56f&&pos.x< -11.74f)return false;
            var delta=pawnDrop.transform.localPosition-pos;
            delta.y=0;
            if(delta.sqrMagnitude>1.43f*1.43f)return false;
            if(!use){nearPawn=true;return true;}
            InspectPawnPickup();
            return true;
        }
        void InspectPawnPickup(){
            nearPawn=false;
            pawnDrop.SetActive(false);
            Resume(true);
            BeginItemView(ItemView.Pawn);
        }
    }
}
