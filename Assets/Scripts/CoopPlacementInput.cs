using System.Linq;
using UnityEngine;
namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        Plane placementPlane;
        Vector3 placementAnchor;
        bool gestureSaved;
        float lastWheel = -100;
        float WheelMeters => Rules.wheelHeightStep;
        float WheelUndoGap => Rules.wheelUndoMergeSeconds;

        void EndPlacementGesture()
        {
            dragging = false;
            gestureSaved = false;
            lastWheel = -100;
        }

        void ClearSelection()
        {
            EndPlacementGesture();
            selected.Clear();
            active = -1;
            SyncFields();
            DrawEdges();
            notice = "선택 해제 · 휠 카메라 확대/축소";
        }

        void UpdatePlacementInput()
        {
            if (!Application.isFocused)
            {
                EndPlacementGesture();
                return;
            }
            bool ui = OverUI();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleEscape();
                return;
            }
            bool typing = !string.IsNullOrEmpty(focused) && focused.StartsWith("position-");
            bool shortcut = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            PanHostCamera(new Vector3((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0),
                (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0)),
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), Time.unscaledDeltaTime,
                ui || typing || dragging || HasPreview || shortcut);
            if (!ui && !dragging)
            {
                if (Input.GetMouseButton(1) && !pointerCapture.Blocked(1))
                {
                    yaw += Input.GetAxis("Mouse X") * Rules.hostOrbitSensitivity;
                    pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * Rules.hostOrbitSensitivity, Rules.hostPitchMin, Rules.hostPitchMax);
                }
                if (Input.GetMouseButton(2) && !pointerCapture.Blocked(2))
                    focus += (-cam.transform.right * Input.GetAxis("Mouse X") - cam.transform.up * Input.GetAxis("Mouse Y")) * Rules.hostDragPanScale;
            }
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            cam.transform.position = focus - cam.transform.forward * distance;
            if (HasPreview)
            {
                UpdatePreview(ui);
                return;
            }
            if (typing)
                return;
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.Z))
            {
                Undo();
                return;
            }
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.Y))
            {
                Redo();
                return;
            }
            if (Input.GetMouseButtonDown(0) && !ui && !pointerCapture.Blocked(0))
            {
                var hit = Physics.RaycastAll(cam.ScreenPointToRay(Input.mousePosition), 250, 1 << 8).OrderBy(h => h.distance).FirstOrDefault(h => h.collider.GetComponent<Renderer>().enabled);
                if (hit.collider)
                {
                    int id = hit.collider.GetComponent<CoopPieceOwner>().id;
                    bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    if (shift || !selected.Contains(id))
                        Select(id, shift);
                    else
                    {
                        EndPlacementGesture();
                        active = id;
                        SyncFields();
                    }
                    clearFocus = true;
                    if (CanEdit && selected.Count > 0 && !selected.Any(IsLocked))
                    {
                        placementPlane = new Plane(Vector3.up, hit.point);
                        var ray = cam.ScreenPointToRay(Input.mousePosition);
                        if (placementPlane.Raycast(ray, out float enter))
                        {
                            placementAnchor = ray.GetPoint(enter);
                            dragPositions = (Vector3[])state.positions.Clone();
                            dragging = true;
                            gestureSaved = false;
                        }
                    }
                }
                else
                    ClearSelection();
            }
            // Entering UI cancels the gesture; returning to world cannot cause a delayed jump.
            if (dragging && (ui || pointerCapture.Blocked(0) || !CanEdit || selected.Count == 0 || selected.Any(IsLocked)))
                EndPlacementGesture();
            if (dragging && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)))
            {
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                if (placementPlane.Raycast(ray, out float enter))
                {
                    Vector3 offset = ray.GetPoint(enter) - placementAnchor;
                    offset.y = 0;
                    if (!state.grid.enabled && Input.GetKey(KeyCode.LeftAlt))
                        offset *= Rules.precisionMultiplier;
                    Vector3 delta = dragPositions[active] + offset - state.positions[active];
                    delta.y = 0;
                    if (delta.sqrMagnitude > 1e-8f && (Time.unscaledTime - lastNavigation > .1f || Input.GetMouseButtonUp(0)))
                    {
                        if (!gestureSaved)
                        {
                            Save();
                            gestureSaved = true;
                        }
                        lastNavigation = Time.unscaledTime;
                        MoveGroup(delta, false);
                    }
                }
            }
            if (Input.GetMouseButtonUp(0))
                EndPlacementGesture();
            float wheel = Input.mouseScrollDelta.y;
            if (!ui && !dragging && Mathf.Abs(wheel) > .0001f)
            {
                if (selected.Count == 0)
                    distance = Mathf.Clamp(distance - wheel * Rules.hostZoomStep, Rules.hostDistanceMin, Rules.hostDistanceMax);
                else if (CanEdit && !selected.Any(IsLocked))
                {
                    if (Time.unscaledTime - lastWheel > WheelUndoGap)
                        Save();
                    lastWheel = Time.unscaledTime;
                    MoveGroup(Vector3.up * (wheel * (state.grid.enabled ? state.grid.step : WheelMeters * (Input.GetKey(KeyCode.LeftAlt) ? Rules.precisionMultiplier : 1))), false);
                }
            }
        }

        void PanHostCamera(Vector3 input, bool fast, float dt, bool blocked)
        {
            if (blocked || !host || !started || SceneLoading || dt <= 0)
                return;
            // Y stays world-up regardless of the orbit camera's pitch/yaw.
            var direction = Quaternion.Euler(0, yaw, 0) * input;
            focus += Vector3.ClampMagnitude(direction, 1) * (fast ? Rules.hostFastPanSpeed : Rules.hostPanSpeed) * dt;
        }
    }
}
