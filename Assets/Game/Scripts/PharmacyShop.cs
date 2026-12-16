using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // A-J are the ten boxes on display. Lowercase stock is background merchandise.
        static readonly string[] displayPacks = {
            "RxDencol", "RxBear", "Rx12", "Rx17", "RxGalaxy", "RxGold", "RxMaid", "RxTeeth", "RxPremium", "RxVita"
        };
        static readonly string[] shopStock = {
            "Rx03", "Rx04", "Rx05", "Rx06", "Rx07", "Rx08", "Rx09", "Rx10",
            "Rx11", "Rx13", "Rx14", "Rx15", "Rx16", "Rx18", "Rx19", "Rx20"
        };
        readonly MeshRenderer[] samples = new MeshRenderer[displayPacks.Length];
        readonly GameObject[] medicineSparkles = new GameObject[displayPacks.Length];
        MeshFilter selectedMedicine;

        void ShowMedicineSparkles(bool visible) {
            foreach(var sparkle in medicineSparkles)sparkle.SetActive(visible);
        }

        void PreparePharmacy() {
            var floor = floors[0].transform;
            bool Old(Vector3 p) => (p - new Vector3(11.307f,p.y,2.674f)).sqrMagnitude < .001f
                || (Mathf.Abs(p.z-6.82f)<.01f && (Mathf.Abs(p.x-9.856f)<.01f || Mathf.Abs(p.x-11.975f)<.01f))
                || (Mathf.Abs(p.z-.455f)<.02f && (Mathf.Abs(p.x-9.482f)<.01f || Mathf.Abs(p.x-14.394f)<.01f))
                || (Mathf.Abs(p.z-5.024f)<.01f && Mathf.Abs(p.x-13.877f)<.01f);
            foreach (Transform prop in floor)
                if (Old(prop.localPosition)) prop.gameObject.SetActive(false);
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>())
                if (Old(box.center)) box.enabled=false;

            var shop = new GameObject("Pharmacy stock").transform;
            shop.SetParent(floor,false);
            Transform Fixture(string name,float x,float z,float yaw) =>
                WardProp.Place(shop,"Rx"+name,new Vector3(x,0,z),yaw,1,true,new Vector3(.98f,1,.98f));
            Transform Pack(Transform parent,char id,Vector3 position,float yaw) {
                string model=char.IsUpper(id)?displayPacks[id-'A']:shopStock[id-'a'];
                return WardProp.Place(parent,model,position,yaw,1,false,Vector3.one);
            }
            // Row heights were measured on the imported shelves. Leave irregular gaps and
            // a second row of matching bottles behind the half-empty front row.
            void Stock(Transform shelf,float[] heights,float span,string[] rows) {
                for(int r=0;r<rows.Length;r++) {
                    string row=rows[r];
                    float Width(char id) => id switch {
                        'D' or 'F'=>.213f, 'H' or 'C'=>.19f, 'E'=>.18f,
                        >= 'A' and <= 'J'=>.164f, ' '=>.085f, _=>.101f
                    };
                    float space=span;
                    foreach(char id in row)space-=Width(id);
                    float gap=space/row.Length, cursor=-span*.5f;
                    for(int i=0;i<row.Length;i++) {
                        char id=row[i];
                        float pitch=Width(id)+gap, x=cursor+pitch*.5f;
                        cursor+=pitch;
                        if(id==' ')continue;
                        float yaw=((r*13+i*7)%9)-4;
                        Pack(shelf,id,new Vector3(x,heights[r],-.087f+.008f*yaw),yaw);
                        if(char.IsLower(id)&&(r+i)%3!=0)
                            Pack(shelf,id,new Vector3(x,heights[r],.075f),-yaw);
                    }
                }
            }
            float[] tall={.127f,.609f,.970f,1.323f,1.673f};
            float[] casework={.418f,.793f,1.146f,1.539f};
            Stock(Fixture("Shelves",15.53f,1.47f,90),tall,1.57f,
                new[]{"oooodd  bbcc","AAA ggC","kkkl  effmmm","DD  Faa","cc b  oojjnn"});
            Stock(Fixture("Shelves",15.53f,5.33f,90),tall,1.57f,
                new[]{"hh   pppiiih","bbCC GG","aaaff  jjjll","IJ  hhE"," oobb  aaakk"});
            Stock(Fixture("Glass",10.49f,.47f,180),casework,.87f,
                new[]{"ggg mm","dd ooo","bb aah"," fffkk"});
            Stock(Fixture("Glass",9.24f,.47f,180),casework,.87f,
                new[]{"aa ddd","kkcc e","HHbb","ooo jj"});
            Stock(Fixture("Shelves",11.68f,7.02f,0),tall,1.57f,
                new[]{" lll  ecckkk","GGB  Aa","ooo mm  hhhf","ii C HH","jnnn  ppfffg"});

            var counter=Fixture("Counter",11.38f,2.77f,90);
            Pack(counter,'d',new Vector3(-1.10f,1.034f,.05f),-8);
            Pack(counter,'g',new Vector3(-.94f,1.034f,-.07f),7);
            Pack(counter,'b',new Vector3(-1.20f,1.034f,-.09f),22);
            WardProp.Place(counter,"AddingMachine",new Vector3(.66f,1.035f,.10f),-8,1,false,Vector3.one);
            WardProp.Place(counter,"CashLedger",new Vector3(-.34f,1.035f,.036f),-14,.83f,false,Vector3.one);
            WardProp.Place(counter,"StampPad",new Vector3(-.67f,1.035f,-.125f),18,.95f,false,Vector3.one);
            // Keep the doorway, the cupboard and the centre of the counter clear.
            void Display(float x,float z,float angle,int first) {
                var stand=Fixture("Display",x,z,angle);
                Stock(stand,new[]{.104f,.556f,.831f},1.48f,
                    first==0?new[]{"ee   nnnnbb","BB  ccA","aa hiikkkkk"}:
                    first==3?new[]{"ooo  eeee  ","ffD  FF","bb  fffjjaa"}:
                             new[]{" mmkk  llll","G  o HH","jjaaa   ooo"});
                int count=first==6?4:3;
                for(int i=0;i<count;i++) {
                    var sample=Pack(stand,(char)('A'+first+i),new Vector3((i-(count-1)*.5f)*(count==4?.39f:.51f),1.071f,.005f),5-i*6);
                    var mesh=samples[first+i]=sample.GetComponentInChildren<MeshRenderer>();
                    var sparkle=PickupSparkle(sample,mesh.bounds.center-sample.forward*.052f,false);
                    medicineSparkles[first+i]=sparkle;
                    sparkle.transform.localScale*=.42f;
                }
            }
            Display(9.73f,6.94f,0,0);
            Display(15.38f,3.42f,90,3);
            Display(13.42f,.54f,180,6);
        }

        bool TryMedicine(bool use) {
            if(!Entered||level!=0||BlockInput||player.Busy)return false;
            var p=player.transform.position;
            if(p.x<8||p.x>16||p.z<0||p.z>7.5f)return false;
            var from=p+Vector3.up*1.23f;
            var aim=Vector3.ProjectOnPlane(player.view.transform.forward,Vector3.up).normalized;
            MeshRenderer best=null;
            float score=float.PositiveInfinity;
            foreach(var sample in samples) {
                var delta=sample.bounds.center-from;
                if(delta.sqrMagnitude>1.45f*1.45f || Vector3.Dot(delta.normalized,aim)<.55f ||
                   Vector3.Dot(delta,sample.transform.parent.forward)<.25f)continue;
                float miss=Vector3.Cross(delta,aim).sqrMagnitude+.12f*delta.sqrMagnitude;
                if(miss>=score||Physics.Linecast(from,sample.bounds.center+Vector3.up*.18f,1,QueryTriggerInteraction.Ignore))continue;
                score=miss;
                best=sample;
            }
            if(!best)return false;
            selectedMedicine=use?null:best.GetComponent<MeshFilter>();
            if(use){
                Resume(true);
                BeginItemView(ItemView.Medicine,best);
            }
            return true;
        }
    }
}
