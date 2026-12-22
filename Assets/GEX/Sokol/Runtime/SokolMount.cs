using UnityEngine;

namespace Gex
{
    public sealed class SokolMount : MonoBehaviour
    {
        public string standard;
        public SokolModule installed;

        public bool Accepts(SokolModule module) =>
            module && !string.IsNullOrEmpty(standard) && standard == module.standard;

        public bool Install(SokolModule prefab)
        {
            if (!Accepts(prefab)) return false;
            var next = Instantiate(prefab, transform, false);
            next.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            next.transform.localScale = Vector3.one;
            next.gameObject.SetActive(true);
            Remove();
            installed = next;
            return true;
        }

        public void Remove()
        {
            if (!installed) return;
            var old = installed.gameObject;
            installed = null;
            old.SetActive(false);
            if (Application.isPlaying) Destroy(old);
            else DestroyImmediate(old);
        }
    }
}
