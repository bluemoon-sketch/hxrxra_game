using UnityEngine;

namespace Ponyeo {
    internal static class CorridorBeds {
        const string GroupName = "2F - Stair landing beds";
        const float Mattress = .695f;

        // Anchor forward points towards the pillow. The two east beds leave
        // a 1.13 m aisle on the patient's right, centred on z = 33.66.
        static readonly (float x, float z, float yaw)[] Layout = {
            (4.63f, 34.76f, -90f), // Grab
            (-1.61f, 38.87f, 0f),  // Oxygen
            (3.64f, 39.36f, 180f),
            (3.42f, 36.78f, 0f),
            (-1.52f, 35.82f, 180f),
            (3.69f, 32.56f, 90f)   // Empty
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
            return anchors;
        }
    }
}
