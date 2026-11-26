using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PriorityVolumes;

// Refactor safety net for the authored Stage scenes.
// Record once on the code version you trust, then Verify after each refactor
// step. Stage scenes are opened additively and closed without saving.
public static class CoopRefactorBaseline
{
    const string BaselinePath = "VerificationTools/RefactorBaseline/stage-signatures.json";
    const string Report = "Verification/refactor-baseline.txt";

    [Serializable]
    sealed class Baseline
    {
        public string recordedAt;
        public CoopStageSignature[] stages = Array.Empty<CoopStageSignature>();
    }

    [MenuItem("Coop/Verification/Refactor Baseline/Record")]
    public static void Record()
    {
        var stages = CaptureAll().Select(c => c.Value).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(BaselinePath));
        File.WriteAllText(BaselinePath, JsonUtility.ToJson(new Baseline { recordedAt = DateTime.UtcNow.ToString("u"), stages = stages }, true));
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "RECORDED " + stages.Length + " stages to " + BaselinePath + "\n");
        Debug.Log("Refactor baseline recorded: " + stages.Length + " stages → " + BaselinePath);
    }

    [MenuItem("Coop/Verification/Refactor Baseline/Verify")]
    public static void Verify()
    {
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "");
        if (!File.Exists(BaselinePath))
            throw new Exception("No baseline. Run Coop/Verification/Refactor Baseline/Record on the trusted version first.");
        var baseline = JsonUtility.FromJson<Baseline>(File.ReadAllText(BaselinePath));
        var captured = CaptureAll();
        var current = captured.Select(c => c.Value).ToArray();
        int passed = 0, failed = 0;
        void Check(bool ok, string name)
        {
            File.AppendAllText(Report, (ok ? "PASS " : "FAIL ") + name + "\n");
            if (ok)
                passed++;
            else
                failed++;
        }
        Check(current.Select(s => s.stageId).SequenceEqual(baseline.stages.Select(s => s.stageId)), "Same Stage list " + string.Join(",", current.Select(s => s.stageId)));
        foreach (var expected in baseline.stages)
        {
            var actual = current.FirstOrDefault(s => s.stageId == expected.stageId);
            if (actual == null)
            {
                Check(false, expected.stageId + " exists");
                continue;
            }
            Check(actual.blocks == expected.blocks && actual.pieces == expected.pieces && actual.edges == expected.edges, $"{expected.stageId} counts blocks/pieces/edges {actual.blocks}/{actual.pieces}/{actual.edges}");
            Check(actual.pieceHash == expected.pieceHash, expected.stageId + " clipping pieces");
            Check(actual.edgeHash == expected.edgeHash, expected.stageId + " outlines");
            Check(actual.hostViewHash == expected.hostViewHash, expected.stageId + " placer view objects");
            Check(actual.explorerViewHash == expected.explorerViewHash, expected.stageId + " explorer view objects");
            Check(actual.scenarioHash == expected.scenarioHash, expected.stageId + " inventory/undo rule scenario");
        }
        foreach (var stage in captured)
            foreach (var check in CoopRefactorBaselineExtras.StageChecks)
            {
                bool ok;
                try
                {
                    ok = check.Value(stage.Key);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    ok = false;
                }
                Check(ok, stage.Value.stageId + " " + check.Key);
            }
        foreach (var extra in CoopRefactorBaselineExtras.Checks)
        {
            bool ok;
            try
            {
                ok = extra.Value();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ok = false;
            }
            Check(ok, extra.Key);
        }
        File.AppendAllText(Report, "TOTAL: " + passed + " passed, " + failed + " failed\n");
        if (failed > 0)
            Debug.LogError("Refactor baseline: " + failed + " failed. See " + Report);
        else
            Debug.Log("Refactor baseline: " + passed + " passed. See " + Report);
    }

    static IEnumerable<string> StagePaths() => AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(p => Regex.IsMatch(Path.GetFileNameWithoutExtension(p), @"^Stage\d+$") && p.StartsWith("Assets/Stage"))
        .OrderBy(p => p, StringComparer.Ordinal);

    static KeyValuePair<CoopWorld, CoopStageSignature>[] CaptureAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode before running the refactor baseline.");
        var result = new List<KeyValuePair<CoopWorld, CoopStageSignature>>();
        foreach (var path in StagePaths())
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var maps = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CoopMapAuthoring>(true)).ToArray();
                if (maps.Length != 1)
                    throw new InvalidOperationException(path + ": expected exactly one CoopMapAuthoring");
                var world = maps[0].Capture();
                world.stageId = Path.GetFileNameWithoutExtension(path);
                result.Add(new KeyValuePair<CoopWorld, CoopStageSignature>(world, CoopRegressionSignature.Compute(world)));
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
        return result.ToArray();
    }
}

// Later refactor steps register extra equivalence checks here.
public static partial class CoopRefactorBaselineExtras
{
    public static readonly List<KeyValuePair<string, Func<bool>>> Checks = new List<KeyValuePair<string, Func<bool>>>();
    // Run once per captured Stage world.
    public static readonly List<KeyValuePair<string, Func<CoopWorld, bool>>> StageChecks = new List<KeyValuePair<string, Func<CoopWorld, bool>>>();
}
