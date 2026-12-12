using UnityEngine;

namespace Ponyeo {
    public static class ClinicalRooms {
        // Rodin models are bottom-centred in metres. Keep the FBX import transform intact.
        internal static Transform Prop(Transform parent, string name, Vector3 at, float yaw = 0,
                                      float scale = 1, bool solid = true) {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = at;
            pivot.localRotation = Quaternion.Euler(0, yaw, 0);
            pivot.localScale = Vector3.one * scale;
            var art = Object.Instantiate(Resources.Load<GameObject>("WardClutter/Models/" + name), pivot, false);
            var mesh = art.GetComponentInChildren<MeshRenderer>();
            mesh.gameObject.layer = 11;
            mesh.sharedMaterial = Resources.Load<Material>("WardClutter/" + name);
            if (solid) {
                var size = art.transform.localRotation * Vector3.Scale(mesh.localBounds.size, art.transform.localScale);
                var box = pivot.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(Mathf.Abs(size.x) * .92f, Mathf.Abs(size.y), Mathf.Abs(size.z) * .92f);
                box.center = Vector3.up * (box.size.y * .5f);
            }
            return pivot;
        }

        static bool At(Vector3 p, float x, float z) =>
            Mathf.Abs(p.x - x) < .015f && Mathf.Abs(p.z - z) < .015f;

        static void ClearOldFurniture(Transform floor) {
            // These fixtures have their collision baked separately into Ward1.
            foreach (Transform item in floor) {
                var p = item.localPosition;
                if (p.x > 8 && p.z > 18.5f && p.z < 24.45f &&
                    item.name is "DoctorDesk" or "DoctorPC" or "Telephone" or "OfficeSeat" or "WardBed" or "Drape" or "IVStand")
                    item.gameObject.SetActive(false);
                if (item.name == "WardBed" && (At(p, 10.45f, 27.77f) || At(p, 13.35f, 27.77f)))
                    item.gameObject.SetActive(false);
                if (item.name == "DrugShelf" && At(p, 2.2f, 20.69f))
                    item.localRotation = Quaternion.Euler(0, 180, 0);
            }
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>()) {
                var p = box.center;
                if (At(p, 12.31f, 22.27f) || At(p, 12.38f, 23.13f) || At(p, 12.38f, 23.319f)
                    || At(p, 10.16f, 20.95f) || At(p, 9.06f, 20.95f)
                    || At(p, 10.45f, 27.77f) || At(p, 13.35f, 27.77f))
                    box.enabled = false;
            }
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
            var group = new GameObject("Clinical furnishings").transform;
            group.SetParent(floor, false);

            // Exam 2. Leave the east window clear except for the puzzle cart.
            Prop(group, "ExamCouch", new Vector3(12.08f, 0, 23.09f));
            Prop(group, "ExamCouch", new Vector3(13.97f, 0, 23.09f));
            Prop(group, "ExamLamp", new Vector3(13.02f, 0, 23.45f), -32);
            Prop(group, "MedicineCart", new Vector3(15.35f, 0, 21.46f));
            Prop(group, "EyeChart", new Vector3(10.4f, 1.15f, 18.654f), 180, solid: false);
            Prop(group, "WeighScale", new Vector3(11.52f, 0, 19.08f), 180);

            // Injection bays retain their original privacy curtains and IV poles.
            Prop(group, "InfusionChair", new Vector3(10.45f, 0, 27.77f));
            Prop(group, "InfusionChair", new Vector3(13.35f, 0, 27.77f));
            Prop(group, "SupplyTrolley", new Vector3(14.67f, 0, 25.16f), 164);

            // Treatment work surface and wash station.
            var table = Object.Instantiate(floor.Find("BreakTable"), group, false);
            table.name = "Sterilization table";
            table.localPosition = new Vector3(.1f, .002f, 24.44f);
            var counter = table.gameObject.AddComponent<BoxCollider>();
            counter.size = new Vector3(1.66f, .82f, .78f);
            counter.center = Vector3.up * .41f;
            Prop(group, "Sterilizer", new Vector3(.37f, .825f, 24.44f), solid: false);
            Prop(group, "SharpsBin", new Vector3(-.38f, .825f, 24.44f), 16, solid: false);
            Prop(group, "UtilitySink", new Vector3(-1.65f, 0, 24.49f));
            Prop(group, "DressingCart", new Vector3(1.44f, 0, 21.95f), -8);

            foreach (Transform worktop in floor) {
                if (worktop.name != "Compound") continue;
                Prop(worktop, "PanScale", new Vector3(-.59f, 1.017f, .005f), -12, solid: false);
                Prop(worktop, "AmberJar", new Vector3(-.318f, 1.017f, .128f), 21, .85f, false);
                Prop(worktop, "AmberJar", new Vector3(-.186f, 1.017f, .08f), -7, 1.03f, false);
            }
        }
    }
}
