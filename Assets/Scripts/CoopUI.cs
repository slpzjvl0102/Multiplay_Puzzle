using System;
using System.Linq;
using UnityEngine;
namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        Vector2 blockScroll, priorityScroll, inventoryScroll;

        void Styles()
        {
            if (styles)
                return;
            styles = true;
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 18);
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 27, fontStyle = FontStyle.Bold };
            heading = new GUIStyle(title) { fontSize = 20 };
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, wordWrap = true };
            small = new GUIStyle(label) { fontSize = 15 };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 17, fontStyle = FontStyle.Bold };
            input = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 18, padding = new RectOffset(6, 6, 5, 5) };
            foreach (var st in new[] { title, heading, label, small })
                st.normal.textColor = Color.white;
            foreach (var st in new[] { button.normal, button.hover, button.active, button.focused })
            {
                st.background = null;
                st.textColor = Color.white;
            }
        }

        void Panel(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Text(float x, float y, float w, string s, GUIStyle st = null, float h = 35) => GUI.Label(new Rect(x, y, w, h), s, st ?? label);

        bool Button(float x, float y, float w, string text, float h = 38, bool enabled = true)
        {
            var r = new Rect(x, y, w, h);
            Panel(r, enabled ? new Color(.16f, .25f, .33f, .96f) : new Color(.12f, .15f, .18f, .8f));
            bool prev = GUI.enabled;
            GUI.enabled = prev && enabled;
            bool clicked = GUI.Button(r, text, button);
            GUI.enabled = prev;
            return clicked;
        }

        void OnGUI()
        {
            if (state == null || SceneLoading)
                return;
            Styles();
            var oldMatrix = GUI.matrix;
            if (clearFocus)
            {
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                GUIUtility.hotControl = 0;
                clearFocus = false;
                focused = "";
            }
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1920f, Screen.height / 1080f, 1));
            if (Event.current.type == EventType.MouseDown && Layout.Blocks(Event.current.mousePosition))
                pointerCapture.CaptureUIEvent(Event.current.button);
            try
            {
                var layout = Layout;
                if (!started)
                {
                    DrawLogin(layout);
                    return;
                }
                if (host)
                {
                    DrawHostToolbar(layout);
                    if (popover != CoopPopover.None)
                        DrawPopover(layout);
                    DrawInventory(layout);
                    DrawWorldMarker(state.body, bodyBlocked ? Color.red : new Color(.65f, 1, .08f), "몸 / BODY");
                    if (state.control)
                        DrawWorldMarker(state.observer, new Color(.3f, .85f, 1), "관찰 / GHOST");
                }
                else
                    DrawExplorer(layout);
                Panel(layout.status, new Color(.035f, .055f, .08f, .88f));
                Text(layout.status.x + 12, layout.status.y + 10, layout.status.width - 24, state.stagePhase + " · " + (host ? EditReason : "탐색자") + "  |  " + (BodyPenetrates() ? "몸 관통 · OFF 불가" : "몸 관통 없음") + "  |  " + notice, small);
                Panel(layout.footer, new Color(.035f, .055f, .08f, .8f));
                Text(layout.footer.x + 12, layout.footer.y + 10, layout.footer.width - 24, host ? "카메라 WASD · Q 하강 / E 상승 · Shift 빠르게 · 우드래그 회전 / 블럭 좌드래그 XZ · 휠 Y / Esc 취소" : "Esc 커서 해제 · WASD 이동 · G Ping · F 사진 공유 · 사진에는 게임 화면만 포함됩니다", small);
                DrawPing();
                DrawPhoto(layout.photo);
                focused = GUI.GetNameOfFocusedControl();
            }
            finally
            {
                GUI.matrix = oldMatrix;
            }
        }

        void DrawLogin(CoopUILayout l)
        {
            Panel(l.login, new Color(.035f, .055f, .08f, .96f));
            Text(530, 330, 820, "PRIORITY / VOLUMES CO-OP", title);
            Text(530, 390, 820, "Host는 배치자, Join은 탐색자입니다. 같은 PC는 127.0.0.1, LAN에서는 Host PC의 IPv4 주소를 사용하세요.", label, 80);
            address = GUI.TextField(new Rect(530, 495, 500, 40), address, input);
            portText = GUI.TextField(new Rect(1050, 495, 160, 40), portText, input);
            if (Button(530, 560, 355, "Host 시작 / 배치자"))
                StartHost();
            if (Button(915, 560, 355, "Join / 탐색자"))
                StartJoin();
            Text(530, 620, 820, notice, label, 80);
        }

        void DrawHostToolbar(CoopUILayout l)
        {
            Panel(l.toolbar, new Color(.025f, .045f, .065f, .94f));
            float x = l.toolbar.x + 10, y = l.toolbar.y + 10;
            if (Button(x, y, 148, state.control ? "Control OFF" : "Control ON", 38, link.Connected))
                ToggleControl();
            x += 156;
            if (Button(x, y, 166, "배치된 블럭 " + blocks.Count))
                TogglePopover(CoopPopover.Blocks);
            x += 174;
            if (Button(x, y, 90, "XYZ"))
                TogglePopover(CoopPopover.Position);
            x += 98;
            if (Button(x, y, 115, "Priority"))
                TogglePopover(CoopPopover.Priority);
            x += 123;
            if (Button(x, y, 105, "선택 해제"))
            {
                ClearSelection();
                clearFocus = true;
            }
            x += 113;
            if (Button(x, y, 75, "Undo", 38, CanEdit && undo.Count > 0))
                Undo();
            x += 83;
            if (Button(x, y, 75, "Redo", 38, CanEdit && redo.Count > 0))
                Redo();
            x += 83;
            if (Button(x, y, 80, state.stagePhase == "Completed" ? "Next" : "Reset", 38, link.Connected))
            {
                if (state.stagePhase == "Completed")
                    NextStage();
                else
                    ResetWorld();
            }
            x += 92;
            Text(x, y + 2, 430, state.stageName + " · " + link.status + " · 선택 " + selected.Count, small);
        }

        void DrawPopover(CoopUILayout l)
        {
            Rect r = l.popover;
            Panel(r, new Color(.035f, .055f, .08f, .97f));
            GUI.BeginGroup(r);
            try
            {
                Text(14, 12, 340, popover == CoopPopover.Blocks ? "배치된 블럭 · Shift 다중 선택" : popover == CoopPopover.Position ? "선택 위치 / meters" : "Priority · 위쪽이 우선", heading);
                if (Button(r.width - 48, 8, 36, "×", 32))
                {
                    popover = CoopPopover.None;
                    clearFocus = true;
                    return;
                }
                if (popover == CoopPopover.Blocks)
                {
                    blockScroll = GUI.BeginScrollView(new Rect(10, 52, r.width - 20, r.height - 62), blockScroll, new Rect(0, 0, r.width - 44, blocks.Count * 48));
                    for (int i = 0; i < blocks.Count; i++)
                    {
                        Panel(new Rect(0, i * 48 + 3, 7, 37), colors[i]);
                        if (Button(14, i * 48, r.width - 63, $"{(selected.Contains(i) ? "✓ " : "")}#{i} {state.definitions[i].name}  {(IsLocked(i) ? "잠금" : "")}", 42))
                            Select(i, Event.current.shift);
                    }
                    GUI.EndScrollView();
                }
                else if (popover == CoopPopover.Position)
                {
                    Text(14, 58, 390, active >= 0 ? $"기준 #{active} · {selected.Count}개 선택" : "World 또는 블럭 목록에서 선택하세요", small);
                    for (int a = 0; a < 3; a++)
                    {
                        float y = 103 + a * 52;
                        Text(14, y + 6, 25, "XYZ"[a].ToString());
                        GUI.SetNextControlName("position-" + a);
                        bool prev = GUI.enabled;
                        GUI.enabled = SelectionMovable;
                        xyz[a] = GUI.TextField(new Rect(50, y, 220, 40), xyz[a], input);
                        GUI.enabled = prev;
                        Vector3 delta = Vector3.zero;
                        delta[a] = state.grid.enabled ? state.grid.step : .1f;
                        if (Button(282, y, 55, "−", 40, SelectionMovable))
                            MoveGroup(-delta);
                        if (Button(347, y, 55, "+", 40, SelectionMovable))
                            MoveGroup(delta);
                    }
                    if (Button(14, 270, 388, "Apply XYZ", 42, SelectionMovable))
                        ApplyCoordinates();
                    Text(14, 330, 390, EditReason, small, 70);
                }
                else
                {
                    priorityScroll = GUI.BeginScrollView(new Rect(10, 52, r.width - 20, r.height - 90), priorityScroll, new Rect(0, 0, r.width - 44, state.order.Length * 54));
                    for (int rank = 0; rank < state.order.Length; rank++)
                    {
                        int id = state.order[rank];
                        float y = rank * 54;
                        Panel(new Rect(0, y, 7, 44), colors[id]);
                        Text(14, y + 8, 240, $"{rank + 1}. #{id} {state.definitions[id].name}", small);
                        if (Button(274, y, 45, "↑", 42, CanEdit && rank > 0))
                        {
                            var next = (int[])state.order.Clone();
                            (next[rank], next[rank - 1]) = (next[rank - 1], next[rank]);
                            SetOrder(next);
                        }
                        if (Button(328, y, 45, "↓", 42, CanEdit && rank < state.order.Length - 1))
                        {
                            var next = (int[])state.order.Clone();
                            (next[rank], next[rank + 1]) = (next[rank + 1], next[rank]);
                            SetOrder(next);
                        }
                    }
                    GUI.EndScrollView();
                    Text(14, r.height - 30, 390, "신규 배치는 목록 끝 / 최저 Priority", small);
                }
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        void ApplyCoordinates()
        {
            Vector3 target = Vector3.zero;
            for (int a = 0; a < 3; a++)
            {
                if (!float.TryParse(xyz[a], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value) || !CoopInventoryRules.Finite(value))
                {
                    notice = "유한한 Stage 좌표를 입력하세요";
                    return;
                }
                target[a] = value;
            }
            MoveGroup(target - state.positions[active]);
        }

        void DrawInventory(CoopUILayout l)
        {
            var settings = authoring.uiLayout;
            float pad = Mathf.Clamp(settings.padding, 4, 32);
            Rect r = l.inventory;
            Panel(r, new Color(.025f, .045f, .065f, Mathf.Clamp01(settings.backgroundAlpha)));
            Text(r.x + pad, r.y + 8, r.width - 300, "보유 블럭 / INVENTORY  ·  " + (HasPreview ? "배치 위치 선택 중" : "항목 선택 → World 클릭 확정"), heading);
            if (HasPreview && Button(r.xMax - 150, r.y + 6, 138, "배치 취소", 32))
                CancelPreview();
            var viewport = new Rect(r.x + pad, r.y + 44, r.width - pad * 2, r.height - 44 - pad);
            const float itemWidth = 220;
            float rowHeight = Mathf.Max(54, viewport.height - 20);
            if (Event.current.type == EventType.ScrollWheel && r.Contains(Event.current.mousePosition))
            {
                inventoryScroll.x = Mathf.Clamp(inventoryScroll.x + (Event.current.delta.y + Event.current.delta.x) * 32, 0, Mathf.Max(0, state.catalog.Length * (itemWidth + 12) - viewport.width));
                Event.current.Use();
            }
            inventoryScroll = GUI.BeginScrollView(viewport, inventoryScroll, new Rect(0, 0, Mathf.Max(viewport.width - 1, state.catalog.Length * (itemWidth + 12)), rowHeight), false, false);
            for (int i = 0; i < state.catalog.Length; i++)
            {
                var item = state.catalog[i];
                Rect cell = new Rect(i * (itemWidth + 12), 0, itemWidth, rowHeight - 2);
                Panel(cell, previewType == i ? new Color(.15f, .5f, .75f, .4f) : new Color(.1f, .16f, .22f, .14f));
                Panel(new Rect(cell.x + 10, cell.y + 13, 38, 38), item.color);
                Text(cell.x + 58, cell.y + 8, itemWidth - 66, item.name, heading, 30);
                Text(cell.x + 58, cell.y + 40, itemWidth - 66, "보유 " + state.inventory[i] + (state.inventory[i] == 0 ? " · 소진" : ""), small);
                bool prev = GUI.enabled;
                GUI.enabled = CanEdit && state.inventory[i] > 0 && state.positions.Length < CoopInventoryRules.MaxBlocks;
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                    BeginPreview(i);
                GUI.enabled = prev;
            }
            if (state.catalog.Length == 0)
                Text(10, 10, 900, "Coop Map의 Catalog에 BlockAuthoring Prefab을 등록하세요.", label);
            GUI.EndScrollView();
        }

        void DrawExplorer(CoopUILayout l)
        {
            Panel(l.toolbar, new Color(.025f, .045f, .065f, .94f));
            Text(30, 30, 1400, "EXPLORER · " + link.status + " · TCP " + port, heading);
            Panel(l.explorer, new Color(.035f, .055f, .08f, .85f));
            float x = l.explorer.x + 14, y = l.explorer.y + 12;
            Text(x, y, 360, state.control ? "관찰 비행 / 몸은 고정" : "몸 시점 / 보행", heading);
            Text(x, y + 45, 360, state.control ? "WASD 비행 · E 상승 / Q 하강\n벽 관통·기믹 작동 불가" : "WASD 이동 · Space 점프 · Shift 달리기\nE 상호작용", small, 60);
            if (Button(x, y + 112, 170, "마우스 잠금", 38, link.Connected))
                CaptureMouse();
            if (Button(x + 182, y + 112, 170, "사진 공유 [F]", 38, link.Connected && !photoPending && !photoCapture))
                StartCoroutine(TakePhoto());
            Text(x, y + 168, 360, state.won ? "협동 완료!" : state.signal ? "신호 ON · 출구를 찾으세요" : "신호기를 찾아 E로 조사하세요", label, 50);
            if (!link.Connected && Button(x, y + 224, 352, "같은 Host에 재접속", 38))
                StartJoin();
            Text(951, 530, 30, "+", heading);
        }

        void DrawWorldMarker(Vector3 position, Color c, string text)
        {
            var screen = cam.WorldToScreenPoint(position);
            if (screen.z <= 0)
                return;
            var p = CoopUILayout.FromScreen(screen, Screen.width, Screen.height);
            Rect area = new Rect(p.x - 11, p.y - 12, 154, 28);
            if (p.x < 12 || p.x > 1908 || p.y < 12 || p.y > 1068 || Layout.Occludes(area))
                return;
            if (!dot)
            {
                dot = new Texture2D(24, 24);
                for (int a = 0; a < 24; a++)
                    for (int b = 0; b < 24; b++)
                    {
                        float d = Vector2.Distance(new Vector2(a + .5f, b + .5f), new Vector2(12, 12));
                        dot.SetPixel(a, b, new Color(1, 1, 1, Mathf.Clamp01(11.5f - d)));
                    }
                dot.Apply();
            }
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(p.x - 10, p.y - 10, 20, 20), dot);
            GUI.color = prev;
            Panel(new Rect(p.x + 14, p.y - 12, 128, 28), new Color(.025f, .045f, .065f, .9f));
            Text(p.x + 18, p.y - 10, 120, text, small);
        }

        void DrawPhoto(Rect r)
        {
            Panel(r, new Color(.035f, .055f, .08f, .94f));
            Rect content = new Rect(r.x + 8, r.y + 8, r.width - 16, (r.width - 16) * 9 / 16);
            if (photo)
                GUI.DrawTexture(content, photo, ScaleMode.StretchToFill);
            else
                GUI.Label(new Rect(content.x + 12, content.y + 75, content.width - 24, 65), "탐색자의 최신 공유 사진\n아직 사진이 없습니다", small);
            Text(r.x + 10, r.yMax - 30, r.width - 20, photoStatus + (photo && photoRevision != state.placementRevision ? " · 촬영 이후 배치 변경" : ""), small);
        }
    }
}
