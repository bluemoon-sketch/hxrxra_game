using UnityEngine;

namespace Ponyeo {
    internal static class WardProp {
        // Rodin models are bottom-centred in metres. Keep the FBX import transform intact.
        public static Transform Place(Transform parent, string name, Vector3 at, float yaw,
                                 float scale, bool solid, Vector3 collisionScale, string finish=null) {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = at;
            pivot.localRotation = Quaternion.Euler(0, yaw, 0);
            pivot.localScale = Vector3.one * scale;
            var art = Object.Instantiate(Resources.Load<GameObject>("WardClutter/Models/" + name), pivot, false);
            var mesh = art.GetComponentInChildren<MeshRenderer>();
            mesh.gameObject.layer = 11;
            mesh.sharedMaterial = Resources.Load<Material>("WardClutter/" + (finish??name));
            if (!solid) return pivot;
            var size = art.transform.localRotation * Vector3.Scale(mesh.localBounds.size, art.transform.localScale);
            var box = pivot.gameObject.AddComponent<BoxCollider>();
            box.size = name == "WiltedPot" ? new Vector3(.24f, .36f, .24f)
                : Vector3.Scale(new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)), collisionScale);
            box.center = Vector3.up * (box.size.y * .5f);
            return pivot;
        }
    }

    public sealed partial class HospitalTour {
        void PrepareWardClutter() {
            void Place(int floor, string model, Vector3 position, float yaw, float scale = 1f, bool onDesk = false) {
                // Desktop props are already covered by the desk's collision volume.
                WardProp.Place(floors[floor].transform, model, position, yaw, scale, !onDesk,
                    new Vector3(.84f, .8f, .83f));
            }

            void OnDesk(string model, float x, float z, float yaw) {
                Place(0, model, new Vector3(x, .792f, z), yaw, onDesk: true);
            }

            foreach (Transform item in floors[0].transform) {
                // Match only the existing desktop fixtures, never the scripted counter phone.
                var p = item.localPosition;
                if (item.name == "DoctorPC" && Vector3.Distance(p, new Vector3(-.283f, .792f, 10.048f)) < .03f)
                    item.gameObject.SetActive(false);
                if (item.name != "Telephone" || Mathf.Abs(p.y - .792f) > .01f || Mathf.Abs(p.z - 10.027f) > .02f)
                    continue;
                if (Mathf.Abs(p.x - .331f) < .02f) {
                    item.localPosition = new Vector3(.592f, .792f, 9.906f);
                    item.localRotation = Quaternion.Euler(0, 160, 0);
                } else if (Mathf.Abs(p.x - 3.36f) < .02f) {
                    item.localPosition = new Vector3(3.671f, .792f, 10.224f);
                    item.localRotation = Quaternion.Euler(0, 169, 0);
                }
            }

            // 01 reception, 02 billing, 03 certificates. Keep the badge accessible.
            OnDesk("TornTeddy", -2.343f, 9.973f, -12f);
            OnDesk("CashLedger", .095f, 10.155f, -7f);
            OnDesk("AddingMachine", -.435f, 10.179f, 11f);
            OnDesk("EnamelCup", -.596f, 9.817f, 47f);
            OnDesk("ChartSorter", 3.503f, 9.852f, -9f);
            OnDesk("StampPad", 3.33f, 10.215f, 21f);

            // The inward-opening east leaf used to seal off the space behind
            // the certificates desk. Move that station as a unit, including both chair boxes.
            var floor = floors[0].transform;
            var shift = Vector3.left * .94f;
            bool Certificates(Vector3 p) => p.x > 2 && p.x < 3.9f && p.z > 9.5f && p.z < 11.1f;
            foreach (Transform item in floor) {
                if (item.name is "DoctorDesk" or "DoctorPC" or "Telephone" or "OfficeSeat" or "ChartSorter" or "StampPad") {
                    if (Certificates(item.localPosition)) item.localPosition += shift;
                }
            }
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>())
                if (Certificates(box.center)) box.center += shift;

            Place(0, "WiltedPot", new Vector3(-4.28f, 0f, 9.91f), 42f, 1.03f);
            Place(0, "WiltedPot", new Vector3(4.28f, 0f, 14.37f), -107f, 0.82f);

            // Keep the corridors clear. Only the waste store has a pair of bags.
            Place(0, "KnottedSack", new Vector3(7.54f, 0f, 8.52f), 82f, 1f);
            Place(0, "BlueSack", new Vector3(-7.5f, 0f, 19.88f), -76f, 1.03f);
            Place(0, "SmallSack", new Vector3(-6.45f, 0f, 34.01f), 7f, 1f);
            Place(1, "SmallSack", new Vector3(-5.06f, 0f, 9.45f), 25f, 1.03f);
            Place(1, "KnottedSack", new Vector3(7.51f, 0f, 30.01f), 81f, 0.89f);
            Place(2, "BlueSack", new Vector3(-7.51f, 0f, 8.53f), -66f, 1.13f);
            Place(3, "KnottedSack", new Vector3(-7.02f, 0f, 34f), 5f, 0.95f);
            Place(3, "SmallSack", new Vector3(-6.6f, 0f, 34.04f), -23f, 0.95f);
        }
    }
}
