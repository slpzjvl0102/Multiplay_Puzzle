using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PriorityVolumes;

// Step 2 equivalence: the rule asset must reproduce the old literal constants.
[InitializeOnLoad]
public static partial class CoopRefactorBaselineExtras
{
    static CoopRefactorBaselineExtras()
    {
        Checks.Add(new KeyValuePair<string, Func<bool>>("Rules defaults equal previous hard-coded constants", () => SameAsLegacy(new CoopRuleValues())));
        Checks.Add(new KeyValuePair<string, Func<bool>>("Resources/CoopGameRules asset equals previous constants", () =>
        {
            var asset = Resources.Load<CoopGameRules>(CoopGameRules.ResourceName);
            return asset && SameAsLegacy(asset.values);
        }));
        RegisterViewChecks();
        RegisterCoreChecks();
    }

    static bool SameAsLegacy(CoopRuleValues r) =>
        r.eyeHeight == 1.5f && r.bodyHeight == 1.7f && r.bodyRadius == .27f && r.stepOffset == .3f && r.skinWidth == .025f &&
        r.walkSpeed == 3 && r.sprintSpeed == 5 && r.jumpSpeed == 5 && r.gravity == 16 && r.groundedStickSpeed == 2 &&
        r.airSurface != null && r.airSurface.steering == .35f && r.airSurface.braking == 0 && r.airSurface.acceleration == .3f && r.airSurface.maxSpeed == 1 &&
        r.observerFlySpeed == 3 && r.lockTolerance == .001f && r.explorerLookSensitivity == 2 && r.explorerPitchLimit == 85 &&
        r.hostOrbitSensitivity == 3 && r.hostPitchMin == 12 && r.hostPitchMax == 85 && r.hostDragPanScale == .3f &&
        r.hostPanSpeed == 10 && r.hostFastPanSpeed == 25 && r.hostZoomStep == 1.5f && r.hostDistanceMin == 12 && r.hostDistanceMax == 75 &&
        r.wheelHeightStep == .25f && r.precisionMultiplier == .1f && r.wheelUndoMergeSeconds == .45f &&
        r.poseInterval == .05f && r.photoConfirmTimeout == 8 &&
        r.bodyHeight * .5f == .85f;
}
