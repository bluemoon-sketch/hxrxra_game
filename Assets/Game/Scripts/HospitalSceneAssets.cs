using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    // Register only runtime objects created for this scene. Imported assets and
    // temporary render textures keep their own lifetimes.
    internal sealed class HospitalSceneAssets {
        readonly List<Object> owned=new();

        internal T Own<T>(T asset) where T:Object {
            owned.Add(asset);
            return asset;
        }

        internal void Release(){
            foreach(var asset in owned)
                if(asset)Object.Destroy(asset);
            owned.Clear();
        }
    }
}
