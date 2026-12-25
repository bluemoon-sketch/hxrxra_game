using UnityEngine;

namespace Ponyeo {
    // Both panes are in one mesh. The full-height partition colliders also
    // protect the sill, so breaking a pane never removes the wall below it.
    internal sealed class CTGlass : MonoBehaviour {
        internal enum Pane { None, Front, Side }
        const int BreakAt=24;
        Transform partition;
        HospitalSave save;
        Material glass;
        AudioClip shatter;
        float frontTime=-10,sideTime=-10;

        internal static bool InRoom(Vector3 pos)=>pos.x> -16&&pos.x< -8.5f&&pos.z>25.5f&&pos.z<31.65f;

        internal static Pane PaneAt(RaycastHit hit){
            var p=hit.point;
            if(p.y<1.01f||p.y>2.39f)return Pane.None;
            if(Mathf.Abs(hit.normal.z)>.9f&&p.x> -12.456f&&p.x< -10.419f)return Pane.Front;
            if(Mathf.Abs(hit.normal.x)>.9f&&p.z>29.995f&&p.z<31.617f)return Pane.Side;
            return Pane.None;
        }

        internal void Bind(HospitalSave data){
            save=data;
            partition=transform.Find("Observation partition");
            shatter=Resources.Load<AudioClip>("Foley/WindowShatter");
            if(save.ctFrontHits>0||save.ctSideHits>0)Refresh();
        }

        void Refresh(){
            if(!glass){
                var surface=partition.Find("ControlRoom_GlassDoor").GetComponent<MeshRenderer>();
                glass=new Material(Resources.Load<Shader>("CTGlass"));
                glass.SetTexture("_BaseMap",surface.sharedMaterial.GetTexture("_BaseMap"));
                surface.sharedMaterial=glass;
            }
            glass.SetVector("_Front",new Vector4(save.ctFrontHits,save.ctFrontImpact,frontTime,0));
            glass.SetVector("_Side",new Vector4(save.ctSideHits,save.ctSideImpact,sideTime,0));
        }

        // Test the swing once, independent of damage multipliers and overlapping colliders.
        internal bool Strike(Vector3 origin,Vector3 forward,float reach,bool radial,AudioSource cues){
            origin.y=1.63f;
            if(radial){
                var toFront=new Vector3(Mathf.Clamp(origin.x,-12.42f,-10.46f),origin.y,29.74f)-origin;
                var toSide=new Vector3(-12.72f,origin.y,Mathf.Clamp(origin.z,30.04f,31.57f))-origin;
                forward=toFront.sqrMagnitude<toSide.sqrMagnitude?toFront:toSide;
            }
            if(!Physics.Raycast(origin,forward,out var hit,reach,1,QueryTriggerInteraction.Ignore)||hit.transform!=partition)return false;
            // The striking hand is on the right of the character's centreline.
            var impact=hit.point+Vector3.Cross(Vector3.up,forward.normalized)*.30f;
            int count;
            switch(PaneAt(hit)){
                case Pane.Front when save.ctFrontHits<BreakAt:
                    count=++save.ctFrontHits;
                    if(count==1)save.ctFrontImpact=Mathf.Clamp(impact.x,-12.25f,-10.62f);
                    frontTime=Time.time;
                    break;
                case Pane.Side when save.ctSideHits<BreakAt:
                    count=++save.ctSideHits;
                    if(count==1)save.ctSideImpact=Mathf.Clamp(impact.z,30.2f,31.41f);
                    sideTime=Time.time;
                    break;
                default:return false;
            }
            Refresh();
            if(count==BreakAt)cues.PlayOneShot(shatter,.86f);
            return true;
        }

        internal bool CanReachThrough(Vector3 pos,out Bounds opening){
            opening=default;
            if(save.ctFrontHits>=BreakAt&&pos.x> -12.45f&&pos.x< -10.42f&&pos.z>28.4f&&pos.z<29.84f)
                opening=new Bounds(new Vector3(-11.44f,1.58f,29.74f),new Vector3(1.98f,1.09f,.08f));
            else if(save.ctSideHits>=BreakAt&&pos.z>30&&pos.z<31.61f&&pos.x> -14.06f&&pos.x< -12.62f)
                opening=new Bounds(new Vector3(-12.72f,1.58f,30.8f),new Vector3(.08f,1.09f,1.55f));
            else return false;
            return true;
        }
        void OnDestroy(){if(glass)Destroy(glass);}
    }

    public sealed partial class HospitalTour {
        CTGlass boothGlass;
        internal void StrikeBoothGlass(Vector3 origin,Vector3 forward,float reach,bool radial){
            if(level==1&&boothGlass&&CTGlass.InRoom(origin)&&boothGlass.Strike(origin,forward,reach,radial,cues))
                MarkProgressChanged();
        }

        void FindDressingKey(){
            if(level!=1||!boothGlass||!dressingDrop.gameObject.activeInHierarchy)return;
            if(boothGlass.CanReachThrough(player.transform.position,out var opening))
                Offer(FocusKind.CrawlerReward,dressingDrop,(int)ItemView.DressingKey,opening);
        }
    }
}
