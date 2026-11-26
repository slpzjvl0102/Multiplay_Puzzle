using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
namespace PriorityVolumes
{
    public partial class CoopPrototype : MonoBehaviour
    {
        CoopRuleValues rules;
        // Loaded lazily so Editor tests that add the component without Start still work.
        CoopRuleValues Rules => rules ?? (rules = CoopGameRules.LoadValues());
        float Eye => Rules.eyeHeight;
        CoopLink link = new CoopLink();
        CoopWorld state;
        List<Block> blocks = new List<Block>();
        List<Piece> pieces = new List<Piece>();
        Camera cam;
        CharacterController controller;
        GameObject root, edges, clues;
        Material[] mats;
        Material lineMat;
        bool host, started, clearFocus, dragging, photoPending, verification, probe, photoCapture;
        string address = "127.0.0.1", portText = "27841", notice = "Host: 배치자 / Join: 탐색자", photoStatus = "아직 공유된 사진이 없습니다", focused = "";
        int port = 27841, active, dragAxis, photoId, requestId, lastAck = -1;
        string photoHash = "", lastAckHash = "";
        int peerStructures, peerClues;
        Texture2D photo, dot;
        byte[] photoBytes;
        float photoSentAt, lastPose, lastProbe, vy, yaw = 135, pitch = 38, distance = 34, lookYaw = 45, lookPitch;
        Vector3 focus = new Vector3(10, 2, 4), observer, dragMouse;
        Vector3[] dragPositions;
        Vector2 dragDirection;
        float dragPixels;
        HashSet<int> selected = new HashSet<int> { 0 };
        string[] xyz = { "0", "0", "0" };
        Stack<CoopWorld> undo = new Stack<CoopWorld>(), redo = new Stack<CoopWorld>();
        Color[] colors = { new Color(.16f, .78f, .98f), new Color(1, .55f, .23f), new Color(.72f, .45f, 1) };
        GUIStyle title, heading, label, small, button, input;
        bool styles;
        bool bodyBlocked;
        string reportDir;
        float lastNavigation;
        string photoCanonical = "";
        List<string> tests = new List<string>();
        CoopMapAuthoring authoring;
        CoopWorld initialWorld;

        public void Initialize(CoopMapAuthoring source, CoopWorld snapshot)
        {
            authoring = source;
            initialWorld = snapshot.Copy();
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Application.runInBackground = true;
            var args = Environment.GetCommandLineArgs();
            bootstrapVerification = args.Contains("--verify-bootstrap");
            prototype2Verification = args.Contains("--verify-prototype2");
            inventoryVerification = args.Contains("--verify-inventory");
            verification = args.Contains("--verify-coop") || inventoryVerification || prototype2Verification || bootstrapVerification;
            probe = args.Contains("--probe") || verification;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--port")
                    int.TryParse(args[i + 1], out port);
                if (args[i] == "--join")
                    address = args[i + 1];
            }
            portText = port.ToString();
            reportDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Verification"));
            Directory.CreateDirectory(reportDir);
            if (!authoring || initialWorld == null)
            {
                Debug.LogError("Coop runtime requires a CoopMapAuthoring scene.");
                enabled = false;
                return;
            }
            HideSources();
            cam = authoring.roleCamera;
            colors = initialWorld.definitions.Select(d => d.color).ToArray();
            lookYaw = initialWorld.yaw;
            lookPitch = initialWorld.pitch;
            mats = colors.Select(c =>
            {
                var m = new Material(CoopRenderAssets.Solid);
                m.color = c;
                m.SetFloat("_Smoothness", .1f);
                return m;
            }).ToArray();
            lineMat = new Material(Resources.Load<Material>("Line"));
            controller = new GameObject("Explorer body").AddComponent<CharacterController>();
            controller.transform.SetParent(transform);
            controller.height = Rules.bodyHeight;
            controller.radius = Rules.bodyRadius;
            controller.center = Vector3.up * (Rules.bodyHeight * .5f);
            controller.stepOffset = Rules.stepOffset;
            controller.skinWidth = Rules.skinWidth;
            ResetWorld(false);
            if (args.Contains("--host"))
                StartHost();
            else if (args.Contains("--join"))
                StartJoin();
        }

        void StartHost()
        {
            host = true;
            started = true;
            try
            {
                port = int.Parse(portText);
                link.Host(port);
                notice = "배치자 Host 대기 · 탐색자가 Join하면 시작합니다";
            }
            catch (Exception e)
            {
                started = false;
                notice = e.Message;
            }
            Rebuild(false);
            if (bootstrapVerification)
                StartCoroutine(VerifyBootstrapHost());
            else if (prototype2Verification)
                StartCoroutine(VerifyPrototype2Host());
            else if (inventoryVerification)
                StartCoroutine(VerifyInventoryHost());
            else if (verification)
                StartCoroutine(VerifyHost());
        }

        void StartJoin()
        {
            joiningFresh = true;
            host = false;
            started = true;
            try
            {
                port = int.Parse(portText);
                link.Join(address, port);
                notice = "탐색자 연결 중";
            }
            catch (Exception e)
            {
                notice = e.Message;
            }
            ReleaseMouse();
            Rebuild(false);
        }

        void ResetWorld(bool publish = true)
        {
            RefreshInitialStage();
            ClearStageCommunication();
            CancelPreview();
            EndPlacementGesture();
            int revision = state == null ? 1 : state.revision + 1;
            state = initialWorld.Copy();
            state.stageRunId = Guid.NewGuid().ToString("N");
            state.poseEpoch++;
            state.revision = revision;
            observer = state.observer;
            lookYaw = state.yaw;
            lookPitch = state.pitch;
            Teleport(state.body);
            undo.Clear();
            redo.Clear();
            selected = new HashSet<int> { 0 };
            active = 0;
            Rebuild(false);
            SyncFields();
            if (publish)
                Publish();
        }

        void Teleport(Vector3 p)
        {
            controller.enabled = false;
            controller.transform.position = p;
            controller.enabled = true;
            vy = 0;
            horizontalVelocity = Vector3.zero;
        }

        Vector3 BodyEye => state.body + Vector3.up * Eye;

        bool CanEdit => !SceneLoading && host && link.Connected && state.control && state.stagePhase == "Playing";

        bool IsLocked(int id) => state.locked.Contains(id);

        bool BodyPenetrates() => Physics.CheckCapsule(state.body + Vector3.up * .29f, state.body + Vector3.up * 1.41f, .26f, 1 << 8);

        bool Supported() => Physics.Raycast(state.body + Vector3.up * .08f, Vector3.down, .35f, 1 << 8);

        void Rebuild(bool checkObserver = true)
        {
            UpdatePalette();
            CoopRenderPriority.Apply(mats, state.order);
            NormalizeSelection();
            blocks = state.positions.Select((p, i) => state.definitions[i].CreateBlock(i, p)).ToList();
            pieces = Geometry.Build(blocks, state.order.ToList());
            if (root)
            {
                root.SetActive(false);
                Destroy(root);
            }
            root = new GameObject("Authoritative clipped solids");
            root.transform.SetParent(transform);
            foreach (var p in pieces)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
                o.name = $"Owner {p.owner} / {(p.shell ? "shell" : "interior")}";
                o.layer = 8;
                o.transform.SetParent(root.transform);
                o.transform.position = p.box.Center;
                o.transform.localScale = p.box.Size;
                var renderer = o.GetComponent<Renderer>();
                renderer.sharedMaterial = mats[p.owner];
                if (p.authored)
                {
                    var properties = new MaterialPropertyBlock();
                    properties.SetColor("_BaseColor", p.color);
                    renderer.SetPropertyBlock(properties);
                }
                renderer.enabled = !host || p.shell;
                var owner = o.AddComponent<CoopPieceOwner>();
                owner.id = p.owner;
                owner.solidId = p.solidId;
                owner.surface = p.surface;
                owner.hazard = p.hazard;
            }
            Physics.SyncTransforms();
            bodyBlocked = BodyPenetrates();
            DrawEdges();
            BuildClues();
            if (host && state.control && checkObserver && !InteriorNavigation.Connected(BodyEye, state.observer, blocks, pieces))
            {
                state.observer = BodyEye;
                notice = "연결된 내부 통로가 끊겨 관찰 시점을 몸으로 복귀시켰습니다";
            }
        }

        void DrawEdges()
        {
            if (edges)
            {
                edges.SetActive(false);
                Destroy(edges);
            }
            edges = new GameObject("External edges");
            edges.transform.SetParent(transform);
            if (!host)
            {
                edges.SetActive(false);
                return;
            }
            foreach (var edge in CoopRenderPriority.Edges(blocks, state.order))
            {
                int id = edge.owner;
                Color c = IsLocked(id) ? new Color(1, .04f, .04f) : (selected.Contains(id) ? Color.white : colors[id]);
                Line(edge.start, edge.end, c, IsLocked(id) ? .075f : .035f);
            }

        }

        void Line(Vector3 p, Vector3 q, Color c, float w)
        {
            var o = new GameObject("Edge");
            o.transform.SetParent(edges.transform);
            var l = o.AddComponent<LineRenderer>();
            l.sharedMaterial = lineMat;
            l.positionCount = 2;
            l.SetPositions(new[] { p, q });
            l.startWidth = l.endWidth = w;
            l.startColor = l.endColor = c;
        }

        void BuildClues()
        {
            if (clues)
            {
                clues.SetActive(false);
                Destroy(clues);
            }
            clues = new GameObject("Explorer-only clues");
            clues.transform.SetParent(transform);
            BuildAttachments();
            if (host)
                return;
            for (int i = 0; i < state.definitions.Length; i++)
                foreach (var g in state.definitions[i].gimmicks)
                {
                    var p = state.positions[i] + g.position;
                    if (!g.ignoreOverlap && Geometry.Owner(p, blocks, state.order.ToList()) != i)
                        continue;
                    AddClue(p, i, state.signal ? Color.green : g.kind == GimmickKind.Signal ? Color.yellow : new Color(.9f, .2f, .6f), g.name, g.ignoreOverlap);
                    clues.transform.GetChild(clues.transform.childCount - 1).localScale = g.scale;
                }
        }

        void Interact()
        {
            if (TryAttachedInteraction() || state.requireKey || state.stagePhase != "Playing")
                return;
            foreach (var kind in new[] { GimmickKind.Signal, GimmickKind.Exit })
                for (int i = 0; i < state.definitions.Length; i++)
                    foreach (var g in state.definitions[i].gimmicks)
                    {
                        var p = state.positions[i] + g.position;
                        if (g.kind != kind || Vector3.Distance(state.body, p) >= g.radius || (!g.ignoreOverlap && Geometry.Owner(p, blocks, state.order.ToList()) != i) || Physics.Raycast(BodyEye, (p - BodyEye).normalized, Vector3.Distance(p, BodyEye), 1 << 8, QueryTriggerInteraction.Ignore))
                            continue;
                        if (kind == GimmickKind.Signal)
                            state.signal = true;
                        else if (state.signal)
                        {
                            state.won = true;
                            if (sessionManager)
                            {
                                state.stagePhase = "Completed";
                                state.control = false;
                            }
                        }
                    }
            state.revision++;
            BuildClues();
            Publish();
        }

        void AddClue(Vector3 p, int owner, Color color, string text, bool ignoreOverlap = false)
        {
            if (!ignoreOverlap && Geometry.Owner(p, blocks, state.order.ToList()) != owner)
                return;
            var o = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            o.name = text;
            o.transform.SetParent(clues.transform);
            o.transform.position = p;
            o.transform.localScale = Vector3.one * .55f;
            Destroy(o.GetComponent<Collider>());
            var renderer = o.GetComponent<Renderer>();
            renderer.sharedMaterial = mats[owner];
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(properties);
        }

        void Save()
        {
            lastWheel = -100;
            undo.Push(state.Copy());
            redo.Clear();
        }

        bool Restore(CoopWorld old)
        {
            if (!CoopInventoryRules.TryRestore(state, old, out var restored))
            {
                notice = "현재 잠금 상태에서 복원할 수 없습니다";
                return false;
            }
            CancelPreview();
            EndPlacementGesture();
            state = restored;
            Rebuild();
            Publish();
            SyncFields();
            return true;
        }

        void Undo()
        {
            if (!CanEdit || undo.Count == 0)
                return;
            var current = state.Copy();
            if (Restore(undo.Peek()))
            {
                undo.Pop();
                redo.Push(current);
                notice = "배치 Undo · 몸과 잠금 집합은 고정";
            }
        }

        void Redo()
        {
            if (!CanEdit || redo.Count == 0)
                return;
            var current = state.Copy();
            if (Restore(redo.Peek()))
            {
                redo.Pop();
                undo.Push(current);
            }
        }

        bool MoveGroup(Vector3 delta, bool save = true) => MoveSelection(delta, save);

        void SetOrder(int[] order)
        {
            if (!CanEdit)
                return;
            Save();
            state.order = order;
            state.revision++;
            state.placementRevision++;
            Rebuild();
            Publish();
            notice = bodyBlocked ? "몸 관통! 배치를 수정하거나 Undo하세요. OFF 불가" : "Priority 적용 · 몸의 world 위치 유지";
        }

        void ToggleControl()
        {
            CancelPreview();
            EndPlacementGesture();
            if (SceneLoading || !host || !link.Connected || state.stagePhase != "Playing")
            {
                notice = "탐색자 연결이 필요합니다";
                return;
            }
            if (!state.control)
            {
                state.control = true;
                state.session++;
                var locked = new List<int>();
                Vector3 eye = BodyEye;
                float lockTolerance = Rules.lockTolerance;
                foreach (var b in blocks)
                    if (eye.x >= b.Bounds.min.x - lockTolerance && eye.x <= b.Bounds.max.x + lockTolerance && eye.y >= b.Bounds.min.y - lockTolerance && eye.y <= b.Bounds.max.y + lockTolerance && eye.z >= b.Bounds.min.z - lockTolerance && eye.z <= b.Bounds.max.z + lockTolerance)
                        locked.Add(b.id);
                if (locked.Count == 0 && state.lastSupport >= 0 && state.lastSupport < blocks.Count)
                    locked.Add(state.lastSupport);
                state.locked = locked.ToArray();
                state.observer = eye;
                undo.Clear();
                redo.Clear();
                notice = "컨트롤 ON · 몸 고정 / 탐색자 관찰 비행 / 빨강 모서리 이동 잠금";
            }
            else
            {
                bodyBlocked = BodyPenetrates();
                if (bodyBlocked)
                {
                    notice = "몸이 벽/기둥에 관통했습니다. 컨트롤 OFF를 거부합니다. 배치 수정 또는 Undo하세요";
                    return;
                }
                state.control = false;
                state.locked = new int[0];
                state.observer = BodyEye;
                notice = Supported() ? "컨트롤 OFF · 몸으로 보행 재개" : "컨트롤 OFF · 바닥 없음: 탐색자가 중력으로 낙하합니다";
            }
            state.revision++;
            DrawEdges();
            Publish();
        }

        void Publish()
        {
            if (link.Connected)
                Send(new CoopWire { type = "world", world = state });
        }

        string GeometryHash()
        {
            using (var sha = SHA256.Create())
            {
                string s = string.Join(";", pieces.Select(p => $"{p.owner},{p.face},{p.box.min.ToString("F4")},{p.box.max.ToString("F4")}"));
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s))).Replace("-", "");
            }
        }

        void Receive()
        {
            link.PollAccept();
            while (link.received.TryDequeue(out var json))
            {
                CoopWire m;
                try
                {
                    m = JsonUtility.FromJson<CoopWire>(json);
                }
                catch
                {
                    continue;
                }
                if (m == null)
                    continue;
                if (sessionManager && sessionManager.Handle(m))
                    continue;
                if (m.type != "connected" && m.type != "disconnected" && m.protocol != 2)
                    continue;
                if (m.type != "world" && m.type != "hello" && m.type != "connected" && m.type != "disconnected" && !CurrentPacket(m))
                    continue;
                if (m.type == "connected")
                {
                    notice = "두 역할 연결됨";
                    photoStatus = photo ? "최신 공유 사진 #" + photoId : "아직 공유된 사진이 없습니다";
                    if (host)
                    {
                        lastPoseSequence = lastInteractionRequest = lastPhotoRequest = pingRequestId = 0;
                        if (!sessionManager)
                            RestoreCommunication();
                    }
                    else if (!sessionManager)
                        Send(new CoopWire { type = "hello" });
                    continue;
                }
                if (m.type == "disconnected")
                {
                    CancelPreview();
                    EndPlacementGesture();
                    ReleaseMouse();
                    photoPending = false;
                    photoStatus = "연결 끊김 · 마지막 사진 유지";
                    notice = "연결 끊김 · 몸/배치 상태 보존. Join 재접속 가능";
                    continue;
                }
                if (host)
                {
                    if (m.type == "hello")
                        RestoreCommunication();
                    if (m.type == "ack")
                    {
                        lastAck = m.revision;
                        lastAckHash = m.hash;
                        peerStructures = m.visibleStructures;
                        peerClues = m.visibleClues;
                    }
                    if (m.type == "pose" && state.stagePhase == "Playing" && m.revision == state.revision && m.sequence > lastPoseSequence && CoopInventoryRules.Finite(m.body) && CoopInventoryRules.Finite(m.observer) && CoopInventoryRules.Finite(m.horizontalVelocity) && CoopInventoryRules.Finite(m.verticalVelocity))
                    {
                        lastPoseSequence = m.sequence;
                        state.horizontalVelocity = m.horizontalVelocity;
                        state.verticalVelocity = m.verticalVelocity;
                        if (state.control)
                        {
                            if (InteriorNavigation.Clear(m.observer, blocks, pieces))
                                state.observer = m.observer;
                        }
                        else
                        {
                            state.body = m.body;
                            state.observer = state.body + Vector3.up * Eye;
                            state.yaw = m.yaw;
                            state.pitch = m.pitch;
                            if (Physics.Raycast(state.body + Vector3.up * .1f, Vector3.down, out var hit, .5f, 1 << 8))
                            {
                                var o = hit.collider.GetComponent<CoopPieceOwner>();
                                if (o)
                                    state.lastSupport = o.id;
                            }
                            bodyBlocked = BodyPenetrates();
                        }
                    }
                    if (m.type == "pingRequest")
                        AcceptPing(m);
                    if (m.type == "photoRequest" && m.captureRevision >= 0 && m.captureRevision <= state.placementRevision && m.request > lastPhotoRequest)
                    {
                        lastPhotoRequest = m.request;
                        if (string.IsNullOrEmpty(m.image) || m.image.Length > 3 * 1024 * 1024)
                            continue;
                        try
                        {
                            var bytes = Convert.FromBase64String(m.image);
                            SetPhoto(bytes, ++photoId);
                            photoRevision = m.captureRevision;
                            photoCanonical = m.image;
                            Send(new CoopWire { type = "photo", image = photoCanonical, hash = photoHash, photoId = photoId, request = m.request, captureRevision = photoRevision });
                        }
                        catch (Exception e)
                        {
                            notice = "사진 수신 실패: " + e.Message;
                        }
                    }
                    if (m.type == "interact" && !state.control && m.revision == state.revision && m.request > lastInteractionRequest)
                    {
                        lastInteractionRequest = m.request;
                        Interact();
                    }
                    if (m.type == "testResult" && verification)
                        tests.Add(m.text);
                }
                else
                {
                    if (m.type == "world" && m.world != null)
                    {
                        if (sessionManager && (m.world.stageIndex != sessionManager.CurrentIndex || m.world.stageId != state.stageId))
                            continue;
                        if (!ValidSnapshot(m.world))
                        {
                            notice = "Host map data is incompatible or invalid";
                            continue;
                        }
                        ReceiveWorld(m.world);
                    }

                    if (m.type == "photoClear")
                    {
                        if (photo)
                            Destroy(photo);
                        photo = null;
                        photoBytes = null;
                        photoHash = "";
                        photoId = 0;
                        photoPending = false;
                        photoStatus = "아직 공유된 사진이 없습니다";
                    }
                    if (m.type == "photo")
                    {
                        try
                        {
                            SetPhoto(Convert.FromBase64String(m.image), m.photoId);
                            photoRevision = m.captureRevision;
                            photoPending = false;
                        }
                        catch
                        {
                            photoPending = false;
                            photoStatus = "사진 처리 실패 · 이전 사진 유지";
                        }
                    }
                    if (m.type == "ping")
                        ReceivePing(m);
                    if (m.type == "test" && verification)
                        StartCoroutine(ClientTest(m.text));
                }
            }
        }

        void CaptureMouse()
        {
            clearFocus = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void ReleaseMouse()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                ReleaseMouse();
                EndPlacementGesture();
                pointerCapture.Clear();
            }
        }

        void OnApplicationQuit()
        {
            if (!sessionManager)
                link.Dispose();
        }

        void OnDestroy()
        {
            if (!sessionManager)
                link.Dispose();
            ReleaseMouse();
            RestoreSources();
            if (mats != null)
                foreach (var m in mats)
                    if (m)
                        Destroy(m);
            if (lineMat)
                Destroy(lineMat);
            if (photo)
                Destroy(photo);
            if (dot)
                Destroy(dot);
        }

        void UpdatePalette()
        {
            var next = state.definitions.Select(d => d.color).ToArray();
            if (mats != null && colors.SequenceEqual(next))
                return;
            if (mats != null)
                foreach (var m in mats)
                    Destroy(m);
            colors = next;
            mats = colors.Select(c =>
            {
                var m = new Material(CoopRenderAssets.Solid);
                m.color = c;
                return m;
            }).ToArray();
        }

        static bool ValidSnapshot(CoopWorld w)
        {
            if (!CoopInventoryRules.Valid(w) || string.IsNullOrWhiteSpace(w.stageRunId) || w.blockIds.Length != w.positions.Length || !CoopInventoryRules.FitsWire(w))
                return false;
            try
            {
                foreach (var a in w.definitions.Concat(w.catalog.Select(c => c.block)).SelectMany(d => d.attachments))
                    AttachedPrefabRegistry.Default.Resolve(a.prefabId);
            }
            catch
            {
                return false;
            }
            return true;
        }

        void SetPhoto(byte[] bytes, int id)
        {
            var t = new Texture2D(2, 2);
            if (!t.LoadImage(bytes))
            {
                Destroy(t);
                throw new IOException("Invalid PNG");
            }
            if (photo)
                Destroy(photo);
            photo = t;
            photoBytes = bytes;
            photoId = id;
            using (var sha = SHA256.Create())
                photoHash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            photoStatus = "최신 공유 사진 #" + id;
            if (probe)
                File.WriteAllBytes(Path.Combine(reportDir, (host ? "host" : "explorer") + "-latest-photo.png"), bytes);
        }

        IEnumerator TakePhoto()
        {
            string captureRun = state.stageRunId;
            int capturePlacement = state.placementRevision;
            if (SceneLoading || host || photoCapture || photoPending)
                yield break;
            if (!link.Connected)
            {
                photoStatus = "전송 실패: 연결 없음 · 이전 사진 유지";
                yield break;
            }
            photoCapture = true;
            photoStatus = "촬영 중";
            yield return new WaitForEndOfFrame();
            if (SceneLoading || captureRun != state.stageRunId)
            {
                photoCapture = false;
                yield break;
            }
            var target = new RenderTexture(960, 540, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            Texture2D shot = null;
            try
            {
                cam.targetTexture = target;
                cam.Render();
                RenderTexture.active = target;
                shot = new Texture2D(960, 540, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                shot.Apply();
                byte[] bytes = shot.EncodeToPNG();
                photoPending = true;
                photoSentAt = Time.unscaledTime;
                photoStatus = "사진 전송 중";
                Send(new CoopWire { type = "photoRequest", request = ++requestId, captureRevision = capturePlacement, image = Convert.ToBase64String(bytes) });
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (shot)
                    Destroy(shot);
                target.Release();
                Destroy(target);
                photoCapture = false;
            }
        }

        bool OverUI() => Layout.Blocks(CoopUILayout.FromScreen(Input.mousePosition, Screen.width, Screen.height));

        void Update()
        {
            Receive();
            if (SceneLoading)
                return;
            UpdatePing();
            if (host && started && state.stagePhase == "Playing" && !state.control && BodyTouchesHazard())
            {
                ResetWorld();
                notice = "Hazard · Stage Reset";
            }
            if (HasPreview && !CanEdit)
                CancelPreview();
            if (!started)
                return;
            bool overUI = OverUI();
            for (int b = 0; b < 3; b++)
                pointerCapture.Observe(b, Input.GetMouseButtonDown(b), Input.GetMouseButton(b), Input.GetMouseButtonUp(b), overUI);
            pointerCapture.BeginFrame(overUI);
            if (Input.GetKeyDown(KeyCode.Escape))
                ReleaseMouse();
            if (probe && Input.GetKeyDown(KeyCode.F8))
                ScreenCapture.CaptureScreenshot(Path.Combine(reportDir, (host ? "host" : "explorer") + "-screen.png"));
            if (!host)
            {
                if (Input.GetMouseButtonDown(0) && !OverUI() && !pointerCapture.Blocked(0) && link.Connected)
                    CaptureMouse();
                if (link.Connected && Cursor.lockState == CursorLockMode.Locked && Application.isFocused)
                {
                    lookYaw += Input.GetAxis("Mouse X") * Rules.explorerLookSensitivity;
                    lookPitch = Mathf.Clamp(lookPitch - Input.GetAxis("Mouse Y") * Rules.explorerLookSensitivity, -Rules.explorerPitchLimit, Rules.explorerPitchLimit);
                    if (state.control)
                    {
                        Vector3 move = Quaternion.Euler(lookPitch, lookYaw, 0) * new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
                        if (Input.GetKey(KeyCode.E))
                            move += Vector3.up;
                        if (Input.GetKey(KeyCode.Q))
                            move -= Vector3.up;
                        observer = InteriorNavigation.Fly(observer, Vector3.ClampMagnitude(move, 1) * Rules.observerFlySpeed * Time.deltaTime, blocks, pieces);
                    }
                    else
                    {
                        Vector3 input = Quaternion.Euler(0, lookYaw, 0) * new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
                        StepExplorer(input, Input.GetKeyDown(KeyCode.Space), Input.GetKey(KeyCode.LeftShift));
                        if (Input.GetKeyDown(KeyCode.E))
                            Send(new CoopWire { type = "interact", request = ++requestId });
                    }
                    if (Input.GetKeyDown(KeyCode.G))
                        RequestPing();
                }
                if (link.Connected && !state.control && !(Cursor.lockState == CursorLockMode.Locked && Application.isFocused))
                    StepExplorer(Vector3.zero, false, false);

                cam.transform.SetPositionAndRotation(state.control ? observer : controller.transform.position + Vector3.up * Eye, Quaternion.Euler(lookPitch, lookYaw, 0));
                if (Input.GetKeyDown(KeyCode.F))
                    StartCoroutine(TakePhoto());
                if (link.Connected && Time.unscaledTime - lastPose > Rules.poseInterval)
                {
                    lastPose = Time.unscaledTime;
                    Send(new CoopWire { type = "pose", sequence = ++poseSequence, horizontalVelocity = horizontalVelocity, verticalVelocity = vy, revision = state.revision, body = controller.transform.position, observer = observer, yaw = lookYaw, pitch = lookPitch });
                }
            }
            else
            {
                UpdatePlacementInput();
            }
            if (photoPending && Time.unscaledTime - photoSentAt > Rules.photoConfirmTimeout)
            {
                photoPending = false;
                photoStatus = "전송 확인 실패 · 다시 촬영 가능 / 기존 사진 유지";
            }
        }

        void Select(int id, bool multi)
        {
            EndPlacementGesture();
            if (!multi)
                selected.Clear();
            if (multi && selected.Contains(id) && selected.Count > 1)
                selected.Remove(id);
            else
                selected.Add(id);
            active = selected.Contains(id) ? id : selected.First();
            SyncFields();
            DrawEdges();
        }

        void SyncFields()
        {
            NormalizeSelection();
            for (int i = 0; i < 3; i++)
                xyz[i] = active >= 0 ? state.positions[active][i].ToString("F3", System.Globalization.CultureInfo.InvariantCulture) : "";
        }

        [Serializable]
        class Probe
        {
            public bool host, connected, control, blocked, supported, signal, won, lockedCursor;
            public int revision, session, photoId, lastAck, structures, clueCount, active;
            public int[] locks, order, selection;
            public float cameraDistance;
            public int undoCount, redoCount;
            public Vector3[] blockScreen;
            public Vector3 body, observer;
            public Vector3[] positions;
            public string hash, geometry, notice, photoStatus, field;
        }

        void LateUpdate()
        {
            if (!probe || Time.unscaledTime - lastProbe < .15f)
                return;
            lastProbe = Time.unscaledTime;
            var p = new Probe { host = host, connected = link.Connected, control = state.control, blocked = BodyPenetrates(), supported = Supported(), signal = state.signal, won = state.won, lockedCursor = Cursor.lockState == CursorLockMode.Locked, revision = state.revision, session = state.session, photoId = photoId, lastAck = lastAck, structures = host ? 0 : pieces.Count(x => !x.shell), clueCount = clues ? clues.transform.childCount : 0, active = active, locks = state.locked, order = state.order, body = state.body, observer = host ? state.observer : observer, positions = state.positions, hash = photoHash, geometry = GeometryHash(), notice = notice, photoStatus = photoStatus, field = focused, selection = selected.OrderBy(i => i).ToArray(), cameraDistance = distance, undoCount = undo.Count, redoCount = redo.Count, blockScreen = blocks.Select(b => cam.WorldToScreenPoint(b.Bounds.Center)).ToArray() };
            File.WriteAllText(Path.Combine(reportDir, (host ? "host" : "explorer") + "-state.json"), JsonUtility.ToJson(p));
        }
    }

    public class CoopPieceOwner : MonoBehaviour
    {
        public int id;
        public string solidId;
        public bool hazard;
        public SurfaceData surface;
    }
}
