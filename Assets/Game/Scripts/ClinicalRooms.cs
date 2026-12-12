using UnityEngine;

namespace Ponyeo {
    internal static class ClinicalRooms {
        static void Prop(Transform parent, string name, Vector3 at, float yaw = 0,
                         float scale = 1, bool solid = true) =>
            WardProp.Place(parent, name, at, yaw, scale, solid, new Vector3(.92f, 1, .92f));

        static bool At(Vector3 p, float x, float z) =>
            Mathf.Abs(p.x - x) < .015f && Mathf.Abs(p.z - z) < .015f;

        static void ClearOldFurniture(Transform floor) {
            // These fixtures have their collision baked separately into Ward1.
            // Keep the foot of the treatment bed just clear of the south wall trim.
            const float treatmentShift = 21.25f - 22.37f;
            foreach (Transform item in floor) {
                var p = item.localPosition;
                if (p.x > 8 && p.z > 18.5f && p.z < 24.45f &&
                    item.name is "DoctorDesk" or "DoctorPC" or "Telephone" or "OfficeSeat" or "WardBed" or "Drape" or "IVStand")
                    item.gameObject.SetActive(false);
                if (item.name == "WardBed" && (At(p, 10.45f, 27.77f) || At(p, 13.35f, 27.77f)))
                    item.gameObject.SetActive(false);
                if ((item.name == "WardBed" && At(p, .07f, 22.37f)) ||
                    (item.name == "IVStand" && At(p, .94f, 22.98f)))
                    item.localPosition = p + Vector3.forward * treatmentShift;
                if (item.name == "DrugShelf" && At(p, 2.2f, 20.69f))
                    item.localRotation = Quaternion.Euler(0, 180, 0);
            }
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>()) {
                var p = box.center;
                if (At(p, .07f, 22.37f)) box.center = p + Vector3.forward * treatmentShift;
                if (At(p, 12.31f, 22.27f) || At(p, 12.38f, 23.13f) || At(p, 12.38f, 23.319f)
                    || At(p, 10.16f, 20.95f) || At(p, 9.06f, 20.95f)
                    || At(p, 10.45f, 27.77f) || At(p, 13.35f, 27.77f))
                    box.enabled = false;
            }
        }

        static void StackRecords(Transform floor) {
            // The Rodin pivot includes the scattered papers. Mirror around the
            // carcass, resting the second cupboard on the .973 m top panel.
            var lower = floor.Find("FallenRecords");
            lower.localPosition = new Vector3(-6.77f, .002f, 24.56f);
            lower.localRotation = Quaternion.identity;
            lower.localScale = new Vector3(1.246f, 1.29f, 1);
            var upper = Object.Instantiate(lower, floor, false);
            upper.name = "Upper records";
            // The lower model includes loose documents resting on the floor.
            var stacked = Resources.Load<GameObject>("WardClutter/Models/UpperRecords");
            upper.GetComponentInChildren<MeshFilter>(true).sharedMesh =
                stacked.GetComponentInChildren<MeshFilter>().sharedMesh;
            upper.localPosition = new Vector3(-6.602f, 1.246f, 24.56f);
            upper.localScale = new Vector3(-1.246f, 1.29f, 1);
        }

        public static void Furnish(GameObject[] floors) {
            var floor = floors[0].transform;
            if (floor.Find("Clinical furnishings")) return;
            foreach (var ward in floors) {
                foreach (Transform item in ward.transform) {
                    if (item.name != "Waste") continue;
                    var p = item.localPosition;
                    if (p.x < -11 && Mathf.Abs(p.z - 9.299f) < .02f)
                        item.localScale = new Vector3(.76f, .96f, .76f);
                    if (At(p, 3.978f, 10.067f)) item.localPosition = new Vector3(4.18f, p.y, p.z);
                }
            }
            ClearOldFurniture(floor);
            StackRecords(floor);
            var group = new GameObject("Clinical furnishings").transform;
            group.SetParent(floor, false);

            // Exam 2. Leave the east window clear except for the puzzle cart.
            Prop(group, "ExamCouch", new Vector3(12.08f, 0, 23.09f));
            Prop(group, "ExamCouch", new Vector3(13.97f, 0, 23.09f));
            Prop(group, "ExamLamp", new Vector3(13.02f, 0, 23.45f), -32);
            Prop(group, "MedicineCart", new Vector3(15.35f, 0, 21.46f));
            Prop(group, "EyeChart", new Vector3(10.4f, 1.15f, 18.654f), solid: false);
            Prop(group, "WeighScale", new Vector3(11.52f, 0, 19.08f), 180);

            // Injection bays retain their original privacy curtains and IV poles.
            Prop(group, "InfusionChair", new Vector3(10.45f, 0, 27.77f), 180);
            Prop(group, "InfusionChair", new Vector3(13.35f, 0, 27.77f), 180);
            Prop(group, "SupplyTrolley", new Vector3(14.67f, 0, 25.16f), -16);

            // Treatment work surface and wash station.
            var table = Object.Instantiate(floor.Find("BreakTable"), group, false);
            table.name = "Sterilization table";
            table.localPosition = new Vector3(.1f, .002f, 24.44f);
            var counter = table.gameObject.AddComponent<BoxCollider>();
            counter.size = new Vector3(1.66f, .712f, .78f);
            counter.center = Vector3.up * .356f;
            Prop(group, "Sterilizer", new Vector3(.061f, .713f, 24.44f), 180);
            Prop(group, "SharpsBin", new Vector3(-.553f, .713f, 24.226f), 172, solid: false);
            Prop(group, "UtilitySink", new Vector3(-1.65f, 0, 24.49f), 180);
            Prop(group, "DressingCart", new Vector3(2.76f, 0, 21.74f), -8);

            foreach (Transform worktop in floor) {
                if (worktop.name != "Compound") continue;
                Prop(worktop, "PanScale", new Vector3(-.59f, 1.017f, .005f), 168, solid: false);
            }
        }
    }
}
