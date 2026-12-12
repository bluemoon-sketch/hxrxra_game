using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string chipKey=checkpoint+".bloodChip";
        enum ChipState { Missing, Collected, Identified }
        ChipState chipState;
        string ChipName=>chipState==ChipState.Identified?"룩 문양 칩":"피가 묻은 칩";
        GameObject floatingChip;
        static readonly Vector3 chipRest=new(.034f,.554f,-.085f);
        Mesh chipMesh;
        Texture2D chipArt;
        Material chipPrint;
        bool nearChip;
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

        void PrepareChip(){
            chipMesh=MakeChip();
            chipArt=Resources.Load<Texture2D>("BloodChip");
            chipPrint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            chipPrint.SetTexture("_BaseMap",chipArt);
            chipPrint.SetFloat("_Smoothness",.43f);
            floatingChip=new GameObject("Bloodstained chip"){layer=11};
            floatingChip.transform.SetParent(pool.transform,false);
            floatingChip.transform.localPosition=chipRest;
            floatingChip.transform.localRotation=Quaternion.Euler(90,-15,0);
            floatingChip.AddComponent<MeshFilter>().sharedMesh=chipMesh;
            floatingChip.AddComponent<MeshRenderer>().sharedMaterial=chipPrint;
            var glint=Instantiate(mapSparkle,floatingChip.transform,false);
            glint.transform.localPosition=new Vector3(-.009f,.012f,-.03f);
            glint.transform.localScale*=.27f;
            glint.GetComponentInChildren<Light>(true).enabled=false;
            glint.SetActive(true);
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
                SaveChip(ChipState.Collected);
                chipNoticeUntil=Time.time+2.2f;
            }
            return true;
        }
        void IdentifyChip(){
            if(chipState!=ChipState.Collected)return;
            SaveChip(ChipState.Identified);
            var item=inventory[selectedItem];
            item.name=ChipName;
            inventory[selectedItem]=item;
        }
    }
}
