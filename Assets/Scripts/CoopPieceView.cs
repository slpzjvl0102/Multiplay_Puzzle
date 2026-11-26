using System.Collections.Generic;
using UnityEngine;
namespace PriorityVolumes
{
    // How one clipped piece looks. The default reproduces the original output:
    // a primitive cube scaled to the piece box, the owner block material, and
    // the authored solid colour as a _BaseColor override.
    // Replace this to give pieces real assets (meshes, world-space or triplanar
    // materials) without touching clipping, physics or networking.
    public interface ICoopPieceAppearance
    {
        GameObject Create(Transform parent);
        void Apply(GameObject target, Piece piece, Material ownerMaterial, bool visible);
    }

    public sealed class PrimitiveCubeAppearance : ICoopPieceAppearance
    {
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

        public GameObject Create(Transform parent)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.layer = CoopPieceView.PieceLayer;
            o.transform.SetParent(parent);
            o.AddComponent<CoopPieceOwner>();
            return o;
        }

        public void Apply(GameObject o, Piece p, Material ownerMaterial, bool visible)
        {
            o.transform.position = p.box.Center;
            o.transform.localScale = p.box.Size;
            var renderer = o.GetComponent<Renderer>();
            renderer.sharedMaterial = ownerMaterial;
            if (p.authored)
            {
                properties.Clear();
                properties.SetColor("_BaseColor", p.color);
                renderer.SetPropertyBlock(properties);
            }
            else
                renderer.SetPropertyBlock(null);
            renderer.enabled = visible;
        }
    }

    // Owns the runtime objects that represent clipped pieces (collision +
    // rendering). Objects are reused between rebuilds; surplus ones are
    // deactivated so they have no active Collider or Renderer.
    public sealed class CoopPieceView
    {
        public const int PieceLayer = 8;
        public const string RootName = "Authoritative clipped solids";
        readonly List<GameObject> pool = new List<GameObject>();
        public ICoopPieceAppearance Appearance = new PrimitiveCubeAppearance();
        public GameObject Root { get; private set; }

        // Placer (host) sees only shell pieces; explorer sees every piece.
        public static bool Visible(Piece p, bool host) => !host || p.shell;

        public GameObject Build(Transform parent, List<Piece> pieces, Material[] materials, bool host)
        {
            if (!Root)
            {
                Root = new GameObject(RootName);
                Root.transform.SetParent(parent);
                pool.Clear();
            }
            pool.RemoveAll(o => !o);
            while (pool.Count < pieces.Count)
                pool.Add(Appearance.Create(Root.transform));
            for (int i = 0; i < pool.Count; i++)
            {
                var o = pool[i];
                if (i >= pieces.Count)
                {
                    if (o.activeSelf)
                        o.SetActive(false);
                    continue;
                }
                var p = pieces[i];
                o.name = $"Owner {p.owner} / {(p.shell ? "shell" : "interior")}";
                Appearance.Apply(o, p, materials[p.owner], Visible(p, host));
                var owner = o.GetComponent<CoopPieceOwner>();
                owner.id = p.owner;
                owner.solidId = p.solidId;
                owner.surface = p.surface;
                owner.hazard = p.hazard;
                owner.shell = p.shell;
                if (!o.activeSelf)
                    o.SetActive(true);
            }
            return Root;
        }

        // Reads the active piece objects back into the same text form as
        // CoopRegressionSignature.ExpectedView, in hierarchy order.
        public static string Describe(GameObject root)
        {
            var lines = new List<string>();
            var properties = new MaterialPropertyBlock();
            foreach (Transform child in root.transform)
            {
                if (!child.gameObject.activeSelf)
                    continue;
                var owner = child.GetComponent<CoopPieceOwner>();
                var renderer = child.GetComponent<Renderer>();
                bool hasOverride = renderer.HasPropertyBlock();
                Color color = default;
                if (hasOverride)
                {
                    renderer.GetPropertyBlock(properties);
                    color = properties.GetColor("_BaseColor");
                }
                lines.Add(CoopRegressionSignature.ViewLine(owner.id, owner.shell, owner.solidId, owner.hazard, owner.surface, child.position, child.localScale, child.gameObject.layer, renderer.enabled, hasOverride, color, child.GetComponent<BoxCollider>()));
            }
            return string.Join("\n", lines);
        }
    }
}
