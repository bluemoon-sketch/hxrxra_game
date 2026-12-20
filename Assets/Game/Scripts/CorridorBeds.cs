using UnityEngine;

namespace Ponyeo {
    internal static class CorridorBeds {
        const string GroupName = "2F - Stair landing beds";
        const float Mattress = .695f;

        // Seen from the ward facing the stairs. Pillows point into the aisle.
        static readonly (float x, float z, float yaw)[] Layout = {
            (3.19f, 34.68f, -90f), // Front right, reaches south across the exit
            (-1.15f, 39.38f, 90f), // Oxygen
            (3.19f, 39.38f, -90f),
            (3.19f, 37.03f, -90f),
            (-1.15f, 37.03f, 90f),
            (-1.15f, 34.68f, 90f)  // Empty
        };

        internal static Transform[] Place(Transform floor) {
            var anchors = new Transform[Layout.Length];
            var group = floor.Find(GroupName);
            if (group) {
                for (int i = 0; i < anchors.Length; ++i)
                    anchors[i] = group.GetChild(i);
                return anchors;
            }

            var tour = Object.FindAnyObjectByType<HospitalTour>(FindObjectsInactive.Include);
            var source = tour.floors[0].transform.Find("WardBed");
            group = new GameObject(GroupName).transform;
            group.SetParent(floor, false);
            for (int i = 0; i < anchors.Length; ++i) {
                var (x, z, yaw) = Layout[i];
                var anchor = anchors[i] = new GameObject("Mattress " + i).transform;
                anchor.SetParent(group, false);
                anchor.SetLocalPositionAndRotation(new Vector3(x, Mattress, z), Quaternion.Euler(0, yaw, 0));
                var bed = Object.Instantiate(source, anchor, false);
                bed.localPosition = Vector3.down * Mattress;
                bed.localRotation = Quaternion.identity;
                bed.localScale = Vector3.one;
                bed.gameObject.SetActive(true);
                // The original collision lives on the floor, separate from the artwork.
                var box = bed.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0, .555f, 0);
                box.size = new Vector3(1.069f, 1.11f, 2.167f);
            }
            // Close the west side against the records shelves, leaving the
            // central aisle and the turn around the front-right bed clear.
            void Block(string model, float x, float z, float yaw, Vector3 size) {
                var prop = Object.Instantiate(tour.floors[0].transform.Find(model), group, false);
                prop.SetLocalPositionAndRotation(new Vector3(x, .002f, z), Quaternion.Euler(0, yaw, 0));
                prop.localScale = Vector3.one;
                prop.gameObject.SetActive(true);
                var box = prop.gameObject.AddComponent<BoxCollider>();
                box.center = Vector3.up * (size.y * .5f);
                box.size = size;
            }
            Block("SupplyRack", -1.98f, 33.02f, 90, new Vector3(2.081f, 2.227f, .766f));
            // Keep the far wall within a single step of the grabbing arm.
            Block("SupplyRack", 3.33f, 32.32f, 0, new Vector3(2.081f, 2.227f, .766f));
            Block("Files", -.65f, 32.23f, 0, new Vector3(1.67f, 2.11f, .54f));
            Block("LinenCart", -.25f, 33.57f, 79, new Vector3(.708f, 1.725f, .697f));
            return anchors;
        }
    }
}
