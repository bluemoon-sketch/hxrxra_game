using UnityEngine;

namespace Ponyeo {
    // Clip only the part of a skinned surface separated from its root by a partition.
    // Each door leaf supplies its own finite segment, including while it swings or slides.
    [DisallowMultipleComponent]
    internal sealed class WardPartitions : MonoBehaviour {
        const int Limit = 12;
        static readonly int Origin = Shader.PropertyToID("_WardOrigin");
        static readonly int Planes = Shader.PropertyToID("_WardPlanes");
        static readonly int Extents = Shader.PropertyToID("_WardExtents");
        readonly Vector4[] planes = new Vector4[Limit], extents = new Vector4[Limit];
        readonly Collider[] nearby = new Collider[96];
        MaterialPropertyBlock props;
        Material bodyMaterial;
        Material cinders;
        GraphicsBuffer seeds;
        const int Flakes=1024;
        static readonly int BurnAge=Shader.PropertyToID("_BurnAge");
        SkinnedMeshRenderer skin;

        void Awake() {
            skin = GetComponent<SkinnedMeshRenderer>();
            props = new MaterialPropertyBlock();
            var source = skin.sharedMaterial;
            bodyMaterial = new Material(source) { shader = Resources.Load<Shader>("WardSkin") };
            if (source.IsKeywordEnabled("_DETAIL_MULX2") && source.GetTexture("_DetailAlbedoMap") is Texture detail) {
                bodyMaterial.SetTexture("_DetailAlbedoMap",detail);
                bodyMaterial.EnableKeyword("_DETAIL_MULX2");
            }
            if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap") is Texture normal) {
                bodyMaterial.SetTexture("_BumpMap",normal);
                bodyMaterial.EnableKeyword("_NORMALMAP");
            }
            skin.sharedMaterial = bodyMaterial;
            if (TryGetComponent<WardMonster>(out var actor) && actor.voice == WardVoice.Crawler && !GetComponent<CrawlerSaliva>())
                gameObject.AddComponent<CrawlerSaliva>();
        }

        internal void SetFade(float amount) => bodyMaterial.SetFloat("_WardFade",amount);
        internal void SurgeonEyeGain(float gain) => bodyMaterial.SetFloat("_SurgeonEyeGain",gain);
        internal void DrainPulse(Vector3 point,float strength) =>
            bodyMaterial.SetVector("_DrainPulse",new Vector4(point.x,point.y,point.z,strength));

        internal void FlashAt(Vector3 contact, bool heavy) {
            // Store the end time so an untouched skin (all zeroes) stays dark.
            bodyMaterial.SetVector("_WardHit", new Vector4(contact.x, contact.y, contact.z,
                Time.time + (heavy ? .19f : .135f)));
        }

        void LateUpdate() {
            var root = transform.position;
            var center = root + Vector3.up * 1.48f;
            int found = Physics.OverlapBoxNonAlloc(center, new Vector3(2.3f, 1.45f, 2.3f), nearby,
                Quaternion.identity, 1, QueryTriggerInteraction.Ignore);
            int count = 0;
            for (int i = 0; i < found && count < Limit; i++) {
                if (nearby[i] is not BoxCollider box) continue;
                var size = box.size;
                if (size.y < 1.15f || Mathf.Min(size.x, size.z) > .28f) continue;
                var frame = box.transform;
                bool leaf = frame.parent && frame.parent.TryGetComponent<HospitalDoor>(out _);
                if (!leaf && frame.name != "Collision") continue;

                var middle = frame.TransformPoint(box.center);
                bool across = leaf || size.x >= size.z;
                var normal = across ? frame.forward : frame.right;
                float side = Vector3.Dot(root - middle, normal);
                if (side < 0) normal = -normal;
                float thick = (across ? size.z : size.x) * .5f;
                // Cut inside the panel, so contact on the attacker's side stays visible.
                float offset = Vector3.Dot(middle, normal) + Mathf.Min(thick * .45f, Mathf.Abs(side) * .5f);
                planes[count] = new Vector4(normal.x, normal.z, offset, (across ? size.x : size.z) * .5f + .012f);
                extents[count] = new Vector4(middle.x, middle.z, middle.y - size.y * .5f, middle.y + size.y * .5f);
                count++;
            }
            skin.GetPropertyBlock(props);
            props.SetVector(Origin, new Vector4(root.x, root.y + 1, root.z, count));
            props.SetVectorArray(Planes, planes);
            props.SetVectorArray(Extents, extents);
            skin.SetPropertyBlock(props);
        }

        // Bake once, after the fall. The skin and the drifting fragments read
        // the same burn field so sparks lift off the edge that just burnt away.
        internal void Burn(float age) {
            if(!cinders){
                var pose=new Mesh();
                skin.BakeMesh(pose);
                var vertices=pose.vertices;
                Destroy(pose);
                var points=new Vector3[Flakes];
                var random=new System.Random(4721);
                for(int i=0;i<points.Length;i++)points[i]=vertices[random.Next(vertices.Length)];
                seeds=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Flakes,12);
                seeds.SetData(points);
                cinders=new Material(Resources.Load<Shader>("OxygenAsh"));
                cinders.SetBuffer("_Seeds",seeds);
                cinders.SetMatrix("_Body",transform.localToWorldMatrix);
            }
            bodyMaterial.SetFloat(BurnAge,age);
            cinders.SetFloat(BurnAge,age);
            var draw=new RenderParams(cinders) {
                worldBounds=new Bounds(transform.position+Vector3.up,Vector3.one*6),
                matProps=props,layer=gameObject.layer
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6*Flakes);
        }

        void OnDisable() {
            if(bodyMaterial)bodyMaterial.SetFloat(BurnAge,0);
            seeds?.Dispose();
            seeds=null;
            if(cinders)Destroy(cinders);
            cinders=null;
        }

        void OnDestroy() {
            if (bodyMaterial) Destroy(bodyMaterial);
        }
    }
}
