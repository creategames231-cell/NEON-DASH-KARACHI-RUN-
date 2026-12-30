using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Colours the hero's shalwar kameez with the chosen outfit.</summary>
    public sealed class OutfitView : MonoBehaviour
    {
        [SerializeField] ShopCatalog catalog;
        [SerializeField, Tooltip("In the order of the Coat enum, without None.")] GameObject[] coats;
        [SerializeField] SkinnedMeshRenderer clothes;
        [SerializeField, Tooltip("The clothes without what each coat hides, in the same order.")] Mesh[] under;
        Mesh full;
        readonly List<Material> cloth = new List<Material>(), trim = new List<Material>();
        int shown = -1;

        void Awake()
        {
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var m in r.materials)      // this hero's own copies
                    if (m.name.StartsWith("Hero_Cloth")) cloth.Add(m); else if (m.name.StartsWith("Hero_Trim")) trim.Add(m);
        }

        void OnEnable() { Save.Changed += Refresh; Refresh(); }
        void OnDisable() => Save.Changed -= Refresh;
        void Refresh() { Show(Save.Data.outfit); Show((Coat)Save.Data.coat); }

        /// <summary>Also used by the shop to try a coat on before buying.</summary>
        public void Show(Coat coat)
        {
            if (full == null) full = clothes.sharedMesh;      // here and not in Awake: the menu may ask first
            for (int i = 0; i < coats.Length; i++) if (coats[i].activeSelf != (i + 1 == (int)coat)) coats[i].SetActive(i + 1 == (int)coat);
            var wanted = coat == Coat.None ? full : under[(int)coat - 1]; if (clothes.sharedMesh == wanted) return;
            var bounds = clothes.localBounds; clothes.sharedMesh = wanted; clothes.localBounds = bounds;
        }

        /// <summary>Also used by the shop to try something on before buying.</summary>
        public void Show(int item)
        {
            if (item == shown || item < 0 || item >= catalog.outfits.Length) return;
            shown = item;
            foreach (var m in cloth) m.SetColor("_BaseColor", catalog.outfits[item].cloth);
            foreach (var m in trim) m.SetColor("_BaseColor", catalog.outfits[item].trim);
        }

        void OnDestroy() { foreach (var m in cloth) Destroy(m); foreach (var m in trim) Destroy(m); }
    }
}
