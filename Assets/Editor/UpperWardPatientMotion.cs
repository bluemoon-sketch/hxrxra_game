using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig
{
    // The pose at 2.0, 2.3 and 2.6 seconds is identical so a shorter charge can
    // start at a later stride without jumping into the middle of a foot plant.
    void CastDrive(float t)
    {
        float brace=Beat(t,.03f,1.19f,2.63f,2.91f);
        float run=Beat(t,1.65f,2,2.6f,2.78f);
        float beat=2*PI*(Clamp(t,2,2.75f)-2)/.30f;
        float step=Sin(beat)*run;
        float whip=Beat(t,2.60f,2.90f,3.02f,3.6f);
        float reach=Beat(t,.05f,1.04f,3.02f,3.6f);
        float sink=Beat(t,1.21f,1.7f,1.73f,2);
        bone["Hip"].position+=V(-.033f*brace+.034f*step,-.23f*brace-.073f*sink+.123f*run
            -.032f*Cos(2*beat)*run-.045f*whip,.06f*run+.12f*whip-.06f*sink);
        Rotate("Hip",7*brace,6*step);
        Rotate("Chest",19*brace+9*run-24*whip,-22*brace+38*whip-6*step,10*brace-14*whip);
        Rotate("Head",-17*brace+17*whip,14*brace-19*whip,-10*brace);
        Rotate("ArmR",-38*brace+42*step+61*whip,0,25*brace+17*whip);
        Rotate("ArmRMid",-39*brace-15*step);
        float arc=Rise(t,2.60f,2.905f);
        // Drag the knuckles behind the lead leg, then cut up across the centre line.
        float rake=Rise(t,.22f,1.73f);
        var fist=V(-.54f-.06f*run+.66f*arc,.15f+1.72f*arc*arc+.012f*Sin(PI*arc),
                   .19f-.58f*rake+1.21f*arc+.82f*Sin(PI*arc));
        Contact("ArmL",fist,reach);
    }

    void DriveFeet(float t)
    {
        float spread=Beat(t,.28f,1.45f,3.04f,3.6f);
        float run=Beat(t,1.7f,2,2.60f,2.8f);
        foreach(int s in Sides)
        {
            var leg="Leg"+Side(s)+"0";
            var foot=bind[leg+"Tip"];
            var plant=V(s*.215f,.11f,s*.27f-.05f);
            foot=Vector3.Lerp(foot,plant,spread);
            float phase=Repeat((Clamp(t,2,2.75f)-2)/.3f+(s>0?0:.5f),1);
            float swing=Clamp01((phase-.30f)/.7f);
            float flight=Sin(PI*swing);
            float z=phase<.30f?.36f-2.4f*phase:-.36f*Cos(PI*swing)-.13f*Sin(2*PI*swing);
            var stride=V(s*.17f,.111f+flight*(.175f+.047f*Cos(PI*swing)),z);
            var pole=Vector3.ProjectOnPlane(bind[leg+"Mid"]-bind[leg],bind[leg+"Tip"]-bind[leg]);
            Reach(leg,Vector3.Lerp(foot,stride,run),Vector3.Lerp(pole.normalized,V(s*.26f,0,1),spread),true);
            Rotate(leg+"Tip",run*flight*(21+12*Cos(PI*swing)),0,0);
        }
    }
}
