using UnityEngine;
using UnityEngine.UI;

/// <summary>Cabin-local controls for a cutscene or a Timeline. No input, floor logic or automatic travel.</summary>
public sealed class BedLiftCabin : MonoBehaviour
{
    public Transform leftDoor, rightDoor, hatch;
    public Light frontLight, rearLight, alarm;
    public Text display, thirdFloorButton;
    public Transform reader, actorAnchor, cameraAnchor;

    static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock properties;

    public void SetDoorOpening(float fraction)
    {
        float offset = .453f + .91f * Mathf.Clamp01(fraction);
        leftDoor.localPosition = new Vector3(-offset, leftDoor.localPosition.y, leftDoor.localPosition.z);
        rightDoor.localPosition = new Vector3(offset, rightDoor.localPosition.y, rightDoor.localPosition.z);
    }

    public void SetHatchOpening(float fraction)
    {
        hatch.localRotation = Quaternion.Euler(77f * Mathf.Clamp01(fraction), 0f, 0f);
    }

    public void SetDisplay(string label) => display.text = label;
    public void HighlightThirdFloor(bool on) => thirdFloorButton.color = on ? display.color : Color.white;
    public void SetFrontLight(bool on) => Illuminate(frontLight, on, new Color(.68f, .83f, .78f));
    public void SetRearLight(bool on) => Illuminate(rearLight, on, new Color(.68f, .83f, .78f));
    public void SetAlarm(bool on) => Illuminate(alarm, on, new Color(2.4f, .08f, .04f));

    void Illuminate(Light source, bool on, Color glow)
    {
        source.enabled = on;
        var housing = source.transform.parent.GetComponentInChildren<MeshRenderer>();
        properties ??= new MaterialPropertyBlock();
        housing.GetPropertyBlock(properties);
        properties.SetColor(Emission, on ? glow : Color.black);
        housing.SetPropertyBlock(properties);
    }
}
