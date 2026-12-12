using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        void PrepareWardClutter() {
            void Place(int floor, string model, Vector3 position, float yaw, float scale) {
                var parent = floors[floor].transform;
                var pivot = new GameObject(model).transform;
                pivot.SetParent(parent, false);
                pivot.localPosition = position;
                pivot.localRotation = Quaternion.Euler(0, yaw, 0);
                pivot.localScale = Vector3.one * scale;
                var art = Instantiate(Resources.Load<GameObject>("WardClutter/Models/" + model), pivot, false);
                var mesh = art.GetComponentInChildren<MeshRenderer>();
                mesh.gameObject.layer = 11;
                mesh.sharedMaterial = Resources.Load<Material>("WardClutter/" + model);

                // The toy is already covered by the desk's collision volume.
                if (model == "TornTeddy") return;
                var obstacle = pivot.gameObject.AddComponent<BoxCollider>();
                var size = mesh.localBounds.size;
                var extent = art.transform.localRotation * Vector3.Scale(size, art.transform.localScale);
                obstacle.size = model == "WiltedPot" ? new Vector3(.24f, .36f, .24f)
                    : new Vector3(Mathf.Abs(extent.x) * .84f, Mathf.Abs(extent.y) * .8f, Mathf.Abs(extent.z) * .83f);
                obstacle.center = Vector3.up * (obstacle.size.y * .5f);
            }

            // Window 01. Leave the front edge clear for the staff badge.
            Place(0, "TornTeddy", new Vector3(-2.343f, 0.792f, 9.973f), -12f, 1f);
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
