using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Transform powerLever;
        MeshFilter fusePanel,switchPlate;
        readonly Transform[] replacements=new Transform[2];
        const string fuseKey=checkpoint+".fuses",installedKey=checkpoint+".installedFuses",mainKey=checkpoint+".main";
        int fuseCount,installedFuses;
        bool aimingFuses,mainOn;
        bool FusesFull=>installedFuses==replacements.Length;

        void PreparePowerSwitch(){
            var floor=floors[0].transform;
            fusePanel=floor.Find("FusePanel").GetComponentInChildren<MeshFilter>();
            var cartridge=floor.Find("Cartridge");
            for(int i=0;i<replacements.Length;i++){
                var part=replacements[i]=Instantiate(cartridge,floor,false);
                part.name=i==0?"F2":"F5";
                part.localPosition=new Vector3(7.09f+(i==0?-.201f:.201f),1.406f,41.594f);
                part.gameObject.SetActive(false);
            }
            var assembly=new GameObject("Main disconnect").transform;
            assembly.SetParent(floor,false);
            assembly.localPosition=new Vector3(7.09f,.891f,41.648f);

            // Seat the Rodin terminal housing backwards against the wall, beneath F3 and F4.
            var housing=WardProp.Place(assembly,"PowerPad",new Vector3(0,-.186f,.16f),0,1,false,Vector3.one);
            housing.localScale=new Vector3(4.12f,1,3.86f);
            var legend=PlaceSheet(assembly,"Switch legend",Resources.Load<Texture2D>("WardClutter/PowerLegend"),0);
            legend.localPosition=new Vector3(0,0,.052f);
            legend.localRotation=Quaternion.identity;
            legend.localScale=new Vector3(.676f/.084f,.338f/.126f,2);
            switchPlate=legend.GetComponentInChildren<MeshFilter>();

            // The same ceramic frame as the fuse bank, with the grip's foot recessed behind it.
            var socket=Instantiate(floor.Find("FuseBase"),assembly,false);
            socket.name="Disconnect socket";
            socket.localPosition=new Vector3(0,-.14f,.016f);
            socket.localScale=new Vector3(1.54f,1.07f,.94f);
            powerLever=new GameObject("Switch pivot").transform;
            powerLever.SetParent(assembly,false);
            var grip=WardProp.Place(powerLever,"StampPad",Vector3.down*.185f,0,1,false,Vector3.one);
            grip.localScale=new Vector3(1.92f,2.7f,1.06f);
            SetPowerLever(0);
        }

        void SetPowerLever(float fraction){
            powerLever.localRotation=Quaternion.Euler(Mathf.Lerp(-137,-43,fraction),0,0);
        }

        void SaveFuses(){
            PlayerPrefs.SetInt(fuseKey,fuseCount);
            PlayerPrefs.SetInt(installedKey,installedFuses);
            PlayerPrefs.SetInt(mainKey,mainOn?1:0);
        }

        void RestoreFuses(bool load){
            installedFuses=load?Mathf.Clamp(PlayerPrefs.GetInt(installedKey),0,replacements.Length):0;
            // Older saves only recorded whether the safe was looted.
            fuseCount=load?Mathf.Max(0,PlayerPrefs.GetInt(fuseKey,TrialFuseTaken&&installedFuses==0?1:0)):0;
            for(int i=0;i<replacements.Length;i++)replacements[i].gameObject.SetActive(i<installedFuses);
            mainOn=load&&FusesFull&&PlayerPrefs.GetInt(mainKey)==1;
            SetPowerLever(mainOn?1:0);
        }

        IEnumerator InsertFuses(){
            yield return new WaitForSeconds(.15f);
            while(fuseCount>0&&!FusesFull){
                var part=replacements[installedFuses];
                var seat=part.localPosition;
                part.gameObject.SetActive(true);
                for(float t=0;t<.32f;t+=Time.deltaTime){
                    part.localPosition=seat+new Vector3(0,-.08f,-.23f)*Mathf.SmoothStep(1,0,t/.32f);
                    yield return null;
                }
                part.localPosition=seat;
                cues.PlayOneShot(padClick,.42f);
                installedFuses++;
                fuseCount--;
                if(ReadControls){SaveFuses();PlayerPrefs.Save();}
                yield return new WaitForSeconds(.23f);
            }
        }
    }
}
