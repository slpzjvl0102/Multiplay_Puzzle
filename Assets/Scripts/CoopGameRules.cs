using System;
using UnityEngine;
namespace PriorityVolumes
{
    // Gameplay tuning that used to be literal constants in CoopPrototype.
    // Every default equals the previous hard-coded value, so a missing asset or
    // a fresh asset behaves exactly like the old build. All values are
    // 임시 기본값 until the rules are confirmed.
    // Host and Join each read their own copy: both players must use the same build.
    [Serializable]
    public sealed class CoopRuleValues
    {
        [Header("탐색자 몸")]
        [Tooltip("발 위치에서 눈(카메라)까지 높이 (m)")]
        public float eyeHeight = 1.5f;
        public float bodyHeight = 1.7f;
        public float bodyRadius = .27f;
        public float stepOffset = .3f;
        public float skinWidth = .025f;

        [Header("탐색자 이동 (Control OFF)")]
        public float walkSpeed = 3;
        public float sprintSpeed = 5;
        public float jumpSpeed = 5;
        public float gravity = 16;
        [Tooltip("땅에 붙어 있을 때 유지하는 아래 방향 속도 (양수 값, 내부에서 음수로 적용)")]
        public float groundedStickSpeed = 2;
        [Tooltip("공중에서의 방향 전환/감속/가속 계수")]
        public SurfaceData airSurface = new SurfaceData { steering = .35f, braking = 0, acceleration = .3f };

        [Header("관찰 비행 (Control ON)")]
        public float observerFlySpeed = 3;
        [Tooltip("Control ON 때 눈 위치가 블럭 bounds 안에 있는지 판정하는 허용 오차 (m)")]
        public float lockTolerance = .001f;

        [Header("탐색자 시점")]
        public float explorerLookSensitivity = 2;
        public float explorerPitchLimit = 85;

        [Header("배치자 카메라")]
        public float hostOrbitSensitivity = 3;
        public float hostPitchMin = 12;
        public float hostPitchMax = 85;
        public float hostDragPanScale = .3f;
        public float hostPanSpeed = 10;
        public float hostFastPanSpeed = 25;
        public float hostZoomStep = 1.5f;
        public float hostDistanceMin = 12;
        public float hostDistanceMax = 75;

        [Header("배치자 편집")]
        [Tooltip("Grid가 꺼져 있을 때 wheel 한 칸의 높이 이동 (m)")]
        public float wheelHeightStep = .25f;
        [Tooltip("Alt를 누른 정밀 이동 배율 (Grid 꺼짐일 때)")]
        public float precisionMultiplier = .1f;
        [Tooltip("이 시간 안의 연속 wheel 입력은 Undo 한 번으로 묶음 (초)")]
        public float wheelUndoMergeSeconds = .45f;

        [Header("통신")]
        [Tooltip("탐색자 pose 전송 간격 (초)")]
        public float poseInterval = .05f;
        [Tooltip("사진 전송 확인을 기다리는 시간 (초)")]
        public float photoConfirmTimeout = 8;
    }

    [CreateAssetMenu(menuName = "Coop/Game Rules")]
    public sealed class CoopGameRules : ScriptableObject
    {
        public const string ResourceName = "CoopGameRules";
        public CoopRuleValues values = new CoopRuleValues();

        // Resources/CoopGameRules when present, otherwise the built-in defaults.
        public static CoopRuleValues LoadValues()
        {
            var asset = Resources.Load<CoopGameRules>(ResourceName);
            return asset && asset.values != null ? asset.values : new CoopRuleValues();
        }
    }
}
