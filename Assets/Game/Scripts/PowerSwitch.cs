using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Transform powerLever;

        void PreparePowerSwitch(){
            var floor=floors[0].transform;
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
    }
}
