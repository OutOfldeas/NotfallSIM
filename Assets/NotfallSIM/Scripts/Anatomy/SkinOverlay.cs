using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Netz, das der Haut folgt (Haar, Unterhose, Wimpern, Tücher): Ecken hängen an Hautecken, übernehmen deren Knochengewichte und
    /// Blendshapes (Atmung, Schwellungen, Lidschluss) und werden jedes Bild mit denselben Gewichten verformt.
    /// </summary>
    public class SkinOverlay : MonoBehaviour
    {
        SkinnedMeshRenderer _skin, _own;
        readonly List<(int skin, int own)> _map = new List<(int, int)>();
        int _count = -1;

        /// <param name="src">Hautecke je Ecke</param>
        /// <param name="pos">Lage in Netzeinheiten der Haut (Bindelage, ohne Blendshapes)</param>
        public static SkinOverlay Create(SkinnedMeshRenderer skin, string name, int[] src, Vector3[] pos, int[] tris, Material material, System.Action<Mesh> fill = null, bool shadows = true)
        {
            var sm = skin.sharedMesh; int n = pos.Length;
            var mesh = new Mesh { name = name }; if (n > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = pos;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            fill?.Invoke(mesh);
            var bw = sm.boneWeights; var w = new BoneWeight[n];
            for (int i = 0; i < n; i++) w[i] = bw[src[i]];
            mesh.boneWeights = w; mesh.bindposes = sm.bindposes;
            var full = new Vector3[sm.vertexCount];
            for (int s = 0; s < sm.blendShapeCount; s++)
            {
                if (mesh.GetBlendShapeIndex(sm.GetBlendShapeName(s)) >= 0) continue;    // von fill selbst angelegt
                sm.GetBlendShapeFrameVertices(s, sm.GetBlendShapeFrameCount(s) - 1, full, null, null);
                var d = new Vector3[n]; bool any = false;
                for (int i = 0; i < n; i++) { d[i] = full[src[i]]; any |= d[i].sqrMagnitude > 1e-12f; }
                if (any) mesh.AddBlendShapeFrame(sm.GetBlendShapeName(s), sm.GetBlendShapeFrameWeight(s, sm.GetBlendShapeFrameCount(s) - 1), d, null, null);
            }
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(skin.transform.parent, false);
            go.transform.localPosition = skin.transform.localPosition; go.transform.localRotation = skin.transform.localRotation; go.transform.localScale = skin.transform.localScale;
            go.layer = skin.gameObject.layer;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh; r.bones = skin.bones; r.rootBone = skin.rootBone; r.quality = skin.quality;
            r.sharedMaterial = material; r.updateWhenOffscreen = true;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var o = go.AddComponent<SkinOverlay>(); o._skin = skin; o._own = r;
            o.LateUpdate();
            return o;
        }

        public Renderer Renderer => _own;

        void LateUpdate()
        {
            if (_skin == null || _own == null) return;
            var sm = _skin.sharedMesh; var om = _own.sharedMesh;
            if (sm == null) return;
            if (_count != sm.blendShapeCount)        // Haut neu vernetzt oder neue Formen (Schwellung, Wundverschluss)
            {
                _map.Clear(); _count = sm.blendShapeCount;
                for (int s = 0; s < _count; s++) { int k = om.GetBlendShapeIndex(sm.GetBlendShapeName(s)); if (k >= 0) _map.Add((s, k)); }
            }
            foreach (var m in _map) _own.SetBlendShapeWeight(m.own, _skin.GetBlendShapeWeight(m.skin));
        }
    }
}
