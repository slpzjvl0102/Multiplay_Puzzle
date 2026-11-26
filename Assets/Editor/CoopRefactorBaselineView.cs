using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PriorityVolumes;

// Step 3 equivalence: CoopPieceView must create exactly the objects the old
// inline Rebuild code created, for both roles, including after reuse.
public static partial class CoopRefactorBaselineExtras
{
    static void RegisterViewChecks()
    {
        StageChecks.Add(new KeyValuePair<string, Func<CoopWorld, bool>>("CoopPieceView matches previous Rebuild objects (placer, explorer, reuse)", ViewMatches));
    }

    static bool ViewMatches(CoopWorld world)
    {
        // Build inside a temporary empty scene so no user Scene becomes dirty.
        var previousActive = SceneManager.GetActiveScene();
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        var holder = new GameObject("Refactor baseline view (temporary)");
        var materials = world.definitions.Select(d => new Material(CoopRenderAssets.Solid) { color = d.color }).ToArray();
        try
        {
            var blocks = CoopRegressionSignature.Blocks(world);
            var pieces = Geometry.Build(blocks, world.order.ToList());
            bool ok = true;
            foreach (bool host in new[] { true, false })
            {
                var view = new CoopPieceView();
                var root = view.Build(holder.transform, pieces, materials, host);
                ok &= CoopPieceView.Describe(root) == CoopRegressionSignature.ExpectedView(pieces, host);
                // Reuse path: shrink to a subset, then grow back. Leftovers must be inactive.
                var fewer = pieces.Take(Math.Max(1, pieces.Count / 2)).ToList();
                view.Build(holder.transform, fewer, materials, host);
                ok &= CoopPieceView.Describe(root) == CoopRegressionSignature.ExpectedView(fewer, host);
                ok &= root.GetComponentsInChildren<Collider>().Length == fewer.Count;
                view.Build(holder.transform, pieces, materials, host);
                ok &= CoopPieceView.Describe(root) == CoopRegressionSignature.ExpectedView(pieces, host);
                ok &= root.GetComponentsInChildren<Collider>().Length == pieces.Count;
            }
            return ok;
        }
        finally
        {
            foreach (var m in materials)
                UnityEngine.Object.DestroyImmediate(m);
            UnityEngine.Object.DestroyImmediate(holder);
            if (previousActive.IsValid() && previousActive.isLoaded)
                SceneManager.SetActiveScene(previousActive);
            EditorSceneManager.CloseScene(temp, true);
        }
    }
}
