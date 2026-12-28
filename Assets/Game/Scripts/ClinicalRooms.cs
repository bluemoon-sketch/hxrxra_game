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
            // Older Ward1 scenes have a curtain directly behind the west injection door.
            static bool EntryDrape(Vector3 p) => At(p, 9.35f, 27.77f);
            // Move the baked boxes with their meshes. Leave a walkable WardPath
            // cell between each fixture and the wall, even with the door swung in.
            static Vector3 AisleOffset(Vector3 p) {
                // Keep the urinals and their divider together against the opposite
                // partition, clear of the first men's stall door when it swings out.
                if (At(p, -15.554f, 1.43f) || At(p, -15.554f, 2.27f))
                    return Vector3.right * 5.14f;
                if (At(p, -15.509f, 1.851f)) return Vector3.right * 5.05f;
                if (At(p, -9.45f, 29.483f)) return Vector3.left * .22f; // Guard lockers
                if (At(p, -9.78f, 41.483f)) return Vector3.right * .24f; // Generator locker
                if (At(p, 10.087f, 8.057f)) return Vector3.right * .16f; // Dispensary shelf
                if (At(p, -14.94f, 12.95f)) return Vector3.right * .24f; // Exam 1 curtain
                if (At(p, 12.25f, 27.77f)) return Vector3.left * .30f; // Injection divider
                if (At(p, 14.89f, 35.63f)) return Vector3.forward * .92f; // Storage crate
                if (At(p, -14.2f, 24.55f)) return new Vector3(.22f, 0, -.08f); // Guard rack
                // Treatment bed, IV pole, drug shelf and curtain.
                if (At(p, .07f, 22.37f) || At(p, .94f, 22.98f)) return Vector3.back * 1.12f;
                if (At(p, 2.2f, 20.69f)) return Vector3.right * .44f;
                if (At(p, -1.03f, 22.37f)) return new Vector3(-.67f, 0, -.20f);
                return Vector3.zero;
            }
            static Vector3 AisleScale(Vector3 p) {
                if (At(p, -14.2f, 24.55f)) return new Vector3(.78f, 1, .8f);
                if (At(p, 2.2f, 20.69f)) return new Vector3(.91f, 1, 1);
                return Vector3.one;
            }
            foreach (Transform item in floor) {
                var p = item.localPosition;
                if (p.x > 8 && p.z > 18.5f && p.z < 24.45f &&
                    item.name is "DoctorDesk" or "DoctorPC" or "Telephone" or "OfficeSeat" or "WardBed" or "Drape" or "IVStand")
                    item.gameObject.SetActive(false);
                if (item.name == "Drape" && EntryDrape(p)) item.gameObject.SetActive(false);
                if (item.name == "WardBed" && (At(p, 10.45f, 27.77f) || At(p, 13.35f, 27.77f)))
                    item.gameObject.SetActive(false);
                if (item.name is "WardBed" or "IVStand" or "DrugShelf" or "Drape" or "SupplyCrate" or "SupplyRack"
                    or "TallUrinal" or "Privacy" or "HideLocker") {
                    item.localPosition = p + AisleOffset(p);
                    item.localScale = Vector3.Scale(item.localScale, AisleScale(p));
                }
                if (item.name == "TallUrinal" && p.x < -15 && p.z < 3)
                    item.localRotation = Quaternion.Euler(0, 90, 0);
                if (item.name == "Washbasin" && (At(p, -14.95f, 5.499f) || At(p, -13.61f, 5.499f)))
                    item.localPosition = p + Vector3.back * .065f;
                if (item.name == "DrugShelf" && At(p, 2.2f, 20.69f))
                    item.localRotation = Quaternion.Euler(0, 180, 0);
            }
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>()) {
                var p = box.center;
                var offset = AisleOffset(p);
                if (At(p, -14.95f, 5.399f) || At(p, -13.61f, 5.399f)) offset = Vector3.back * .065f;
                if (offset != Vector3.zero) {
                    box.center = p + offset;
                    box.size = Vector3.Scale(box.size, AisleScale(p));
                }
                if (At(p, 12.31f, 22.27f) || At(p, 12.38f, 23.13f) || At(p, 12.38f, 23.319f)
                    || At(p, 10.16f, 20.95f) || At(p, 9.06f, 20.95f)
                    || EntryDrape(p) || At(p, 10.45f, 27.77f) || At(p, 13.35f, 27.77f))
                    box.enabled = false;
            }
        }

        // The old 1.996 m lintel blocked the 2.05 m patient even when the door was open.
        // Raise the bottom of the header, keeping the top and the door pivot fixed.
        static void RaiseStallHeaders(Transform floor) {
            const float lift = .18f;
            foreach (Transform item in floor) {
                var p = item.localPosition;
                if (p.x >= -8 || p.z <= 0 || p.z >= 10) continue;
                if (item.name == "WashPanel" && p.y > 1.9f) {
                    item.localPosition += Vector3.up * lift;
                    item.localScale = Vector3.Scale(item.localScale, new Vector3(1, 1 - lift / (2.7f - p.y), 1));
                }
                if (item.TryGetComponent<HospitalDoor>(out var door) && door.stall)
                    item.localScale = Vector3.Scale(item.localScale, new Vector3(1, 1 + lift / 1.84f, 1));
            }
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>()) {
                if (!At(box.center, -14.49f, 2.643f) && !At(box.center, -13.815f, 7.643f)) continue;
                box.center += Vector3.up * (lift * .5f);
                box.size -= Vector3.up * lift;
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

        static void FurnishLinen(Transform floor) {
            // Original archive racks and cart have separate collision in Ward1.
            bool Replaced(Vector3 p) => At(p, -6.27f, 41.49f) || At(p, -4.07f, 41.49f)
                || At(p, -7.681f, 36.59f) || At(p, -6.97f, 35.43f);
            foreach (Transform item in floor)
                if ((item.name is "SupplyRack" or "LinenCart") && Replaced(item.localPosition))
                    item.gameObject.SetActive(false);
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>())
                if (Replaced(box.center)) box.enabled = false;

            var room = new GameObject("Linen room").transform;
            room.SetParent(floor, false);
            // Keep a clear route between the double doors and the hiding locker.
            Prop(room, "LinenShelves", new Vector3(-6.91f, 0, 41.49f));
            Prop(room, "LinenQuilts", new Vector3(-7.64f, 0, 40.19f), -90);
            Prop(room, "LinenShelves", new Vector3(-7.68f, 0, 38.55f), -90);
            Prop(room, "LinenHanger", new Vector3(-7.51f, 0, 36.22f), -82);
            Prop(room, "LinenQuilts", new Vector3(-2.08f, 0, 36.64f), 90);
            Prop(room, "LinenHanger", new Vector3(-2.20f, 0, 38.60f), 97);
            Prop(room, "LinenTable", new Vector3(-4.89f, 0, 41.39f));
            Prop(room, "LinenTowels", new Vector3(-5.35f, .85f, 41.42f), -7, solid: false);
            Prop(room, "LinenRolls", new Vector3(-4.43f, .85f, 41.43f), 72, solid: false);

            Prop(room, "LinenRolls", new Vector3(-7.64f, 1.94f, 39.86f), -17, 1.27f, false);
            Prop(room, "LinenTowels", new Vector3(-7.62f, 1.94f, 40.49f), -89, .97f, false);
            Prop(room, "LinenTowels", new Vector3(-2.10f, 1.94f, 36.93f), 84, 1.06f, false);

            // Each load retains its own stable name, pivot and collider for later searches.
            var loads = new GameObject("Laundry loads").transform;
            loads.SetParent(room, false);
            Prop(loads, "LinenHamper", new Vector3(-3.79f, 0, 38.53f), -39);
            Prop(loads, "LinenBasket", new Vector3(-5.94f, 0, 37.03f), 27);
            Prop(loads, "LinenBundle", new Vector3(-6.39f, 0, 39.39f), -12, .85f);
            Prop(loads, "LinenSack", new Vector3(-2.48f, 0, 35.18f), 37);
        }

        public static void Furnish(HospitalTour tour) {
            var floors = tour.floors;
            var floor = floors[0].transform;
            if (floor.Find("Clinical furnishings")) return;
            foreach (var ward in floors) {
                foreach (Transform item in ward.transform) {
                    if (item.name != "Waste") continue;
                    var p = item.localPosition;
                    if (p.x < -11 && Mathf.Abs(p.z - 9.299f) < .02f)
                        item.localScale = new Vector3(.76f, .96f, .76f);
                    if (At(p, 3.978f, 10.067f))
                        item.localPosition = new Vector3(ward == floor.gameObject ? 1.04f : 4.18f, p.y, p.z);
                }
            }
            ClearOldFurniture(floor);
            RaiseStallHeaders(floor);
            StackRecords(floor);
            FurnishLinen(floor);
            var group = new GameObject("Clinical furnishings").transform;
            group.SetParent(floor, false);

            // Exam 2. Leave the east window clear except for the puzzle cart.
            Prop(group, "ExamCouch", new Vector3(12.08f, 0, 23.09f));
            Prop(group, "ExamCouch", new Vector3(13.97f, 0, 23.09f));
            Prop(group, "ExamLamp", new Vector3(13.02f, 0, 23.45f), -32);
            Prop(group, "MedicineCart", new Vector3(15.5f, 0, 21.46f));
            Prop(group, "EyeChart", new Vector3(10.4f, 1.15f, 18.654f), solid: false);
            Prop(group, "WeighScale", new Vector3(11.52f, 0, 19.08f), 180);

            // Keep the divider between chairs and both IV poles.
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
            Prop(group, "DressingCart", new Vector3(2.51f, 0, 21.74f), -8);

            foreach (Transform worktop in floor) {
                if (worktop.name != "Compound") continue;
                Prop(worktop, "PanScale", new Vector3(-.59f, 1.017f, .005f), 168, solid: false);
            }
        }
    }
}
