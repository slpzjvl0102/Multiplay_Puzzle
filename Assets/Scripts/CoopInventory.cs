using System;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        int previewType = -1;
        Vector3 previewPosition;
        bool previewPointValid;
        GameObject placementPreview;
        LineRenderer[] previewLines;
        CoopPopover popover;
        readonly CoopPointerCapture pointerCapture = new CoopPointerCapture();

        CoopUILayout Layout => new CoopUILayout(authoring ? authoring.uiLayout : null, host, started, popover);

        bool HasPreview => previewType >= 0;

        string EditReason => !link.Connected ? "탐색자 연결 대기" : !state.control ? "Control OFF · 목록 조회만 가능" : selected.Any(IsLocked) ? "선택에 이동 잠금 블럭 포함" : "편집 가능";

        bool SelectionMovable => CanEdit && selected.Count > 0 && !selected.Any(IsLocked);

        void NormalizeSelection()
        {
            selected.RemoveWhere(i => i < 0 || i >= state.positions.Length);
            if (!selected.Contains(active))
                active = selected.Count > 0 ? selected.Min() : -1;
        }

        void CancelPreview()
        {
            previewType = -1;
            previewPointValid = false;
            if (placementPreview)
            {
                placementPreview.SetActive(false);
                Destroy(placementPreview);
            }
            placementPreview = null;
            previewLines = null;
        }

        void BeginPreview(int type)
        {
            if (!CanEdit || type < 0 || type >= state.inventory.Length || state.inventory[type] <= 0)
            {
                notice = "현재 항목을 배치할 수 없습니다";
                return;
            }
            EndPlacementGesture();
            CancelPreview();
            clearFocus = true;
            previewType = type;
            previewPosition = new Vector3(focus.x, active >= 0 ? state.positions[active].y : 0, focus.z);
            placementPreview = new GameObject("Placement Preview (local only)");
            placementPreview.transform.SetParent(transform);
            previewLines = new LineRenderer[12];
            for (int i = 0; i < 12; i++)
            {
                var edge = new GameObject("Preview edge");
                edge.transform.SetParent(placementPreview.transform);
                var l = edge.AddComponent<LineRenderer>();
                l.sharedMaterial = lineMat;
                l.positionCount = 2;
                l.startWidth = l.endWidth = .045f;
                previewLines[i] = l;
            }
            DrawPreview();
            notice = "World 좌클릭 확정 · 휠 높이 · Esc 취소 · 신규 블럭은 최저 Priority";
        }

        void DrawPreview()
        {
            if (!placementPreview || previewType < 0)
                return;
            var box = state.catalog[previewType].block.bounds.Move(state.grid.Snap(previewPosition));
            int index = 0;
            Color c = previewPointValid ? state.catalog[previewType].color : Color.gray;
            for (int a = 0; a < 3; a++)
                for (int j = 0; j < 2; j++)
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 p = box.min;
                        p[(a + 1) % 3] = j == 0 ? box.min[(a + 1) % 3] : box.max[(a + 1) % 3];
                        p[(a + 2) % 3] = k == 0 ? box.min[(a + 2) % 3] : box.max[(a + 2) % 3];
                        Vector3 q = p;
                        q[a] = box.max[a];
                        var l = previewLines[index++];
                        l.SetPosition(0, p);
                        l.SetPosition(1, q);
                        l.startColor = l.endColor = c;
                    }
        }

        bool ConfirmPlacement()
        {
            if (!HasPreview || !previewPointValid)
                return false;
            if (!CoopInventoryRules.TryPlace(state, state.catalog[previewType].id, previewPosition, CanEdit, out var next, out var reason))
            {
                notice = reason;
                return false;
            }
            Save();
            state = next;
            selected.Clear();
            active = state.positions.Length - 1;
            selected.Add(active);
            CancelPreview();
            Rebuild();
            SyncFields();
            Publish();
            notice = bodyBlocked ? "배치 완료 · 몸 관통으로 OFF 불가" : "배치 완료 · 최저 Priority로 추가";
            return true;
        }

        void UpdatePreview(bool ui)
        {
            if (!CanEdit)
            {
                CancelPreview();
                return;
            }
            if (!ui)
            {
                float wheel = Input.mouseScrollDelta.y;
                previewPosition.y += wheel * (state.grid.enabled ? state.grid.step : WheelMeters * (Input.GetKey(KeyCode.LeftAlt) ? Rules.precisionMultiplier : 1));
                var plane = new Plane(Vector3.up, new Vector3(0, previewPosition.y, 0));
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                previewPointValid = plane.Raycast(ray, out float enter) && enter < 1000;
                if (previewPointValid)
                {
                    var point = ray.GetPoint(enter);
                    previewPosition.x = point.x;
                    previewPosition.z = point.z;
                }
            }
            previewPosition = state.grid.Snap(previewPosition);
            previewPointValid &= state.grid.Contains(previewPosition);
            DrawPreview();
            if (!ui && !pointerCapture.Blocked(0) && Input.GetMouseButtonDown(0))
                ConfirmPlacement();
        }

        void HandleEscape()
        {
            if (HasPreview)
            {
                CancelPreview();
                notice = "배치 취소 · 수량 유지";
            }
            else if (popover != CoopPopover.None)
            {
                popover = CoopPopover.None;
                clearFocus = true;
                EndPlacementGesture();
            }
            else
                ClearSelection();
        }

        void TogglePopover(CoopPopover value)
        {
            EndPlacementGesture();
            clearFocus = true;
            popover = popover == value ? CoopPopover.None : value;
        }
    }
}
