using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PriorityVolumes
{
    [Serializable]
    public sealed class StageSceneEntry
    {
        public string stageId, displayName;
        [Tooltip("Scene asset path included in Build Profiles, e.g. Assets/Stage01.unity")]
        public string scenePath;
    }

    // Lives in Bootstrap, which is never unloaded by the Stage loader.
    // Owns TCP independently of the replaceable authoring Scene.
    [DefaultExecutionOrder(-1000), DisallowMultipleComponent]
    public sealed class GameSessionManager : MonoBehaviour
    {
        public static GameSessionManager Instance
        {
            get; private set;
        }
        public StageSceneEntry[] stages = Array.Empty<StageSceneEntry>();
        public GameObject loadingPresentation;

        public CoopLink Link { get; } = new CoopLink();

        public CoopPrototype Runtime
        {
            get; private set;
        }

        public bool Transitioning { get; private set; } = true;

        public string Status { get; private set; } = "Stage 로딩 중";

        public int CurrentIndex { get; private set; } = -1;

        public Scene CurrentScene
        {
            get; private set;
        }

        public int StageCount => stages.Length;
        bool loading, localReady, peerReady, failed;
        int target, serial, lastRemoteSerial;
        string ticket;
        float deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        IEnumerator Start()
        {
            if (Instance != this)
                yield break;
            if (stages.Length == 0 || stages.Any(s => s == null || string.IsNullOrWhiteSpace(s.stageId) || string.IsNullOrWhiteSpace(s.scenePath)) || stages.Select(s => s.stageId).Distinct().Count() != stages.Length)
            {
                Fail("Stage 목록/고유 ID/Scene Path를 확인하세요");
                yield break;
            }
            target = 0;
            yield return LoadStage(0, true);
            if (localReady)
            {
                Transitioning = false;
                Status = "연결 대기";
            }
        }

        public CoopWorld CaptureCurrent(CoopMapAuthoring map)
        {
            var world = map.Capture();
            world.stageId = stages[CurrentIndex].stageId;
            world.stageName = stages[CurrentIndex].displayName;
            world.stageIndex = CurrentIndex;
            world.stageCount = stages.Length;
            return world;
        }

        public void NextStage()
        {
            if (!Runtime || !Runtime.SessionHost || Transitioning || !Link.Connected || CurrentIndex + 1 >= stages.Length)
                return;
            BeginHostTransition(CurrentIndex + 1);
        }

        void BeginHostTransition(int index)
        {
            target = index;
            ticket = Guid.NewGuid().ToString("N");
            serial++;
            Transitioning = true;
            peerReady = false;
            failed = false;
            localReady = CurrentIndex == index && CurrentScene.isLoaded;
            deadline = Time.unscaledTime + 45;
            Status = "Stage 로딩 및 탐색자 준비 대기";
            Runtime.FreezeForSceneLoad();
            SendLoad();
            if (!localReady)
                StartCoroutine(LoadStage(index, false));
        }

        void SendLoad()
        {
            if (Link.Connected)
                Link.Send(new CoopWire { type = "stageLoad", protocol = 2, sceneIndex = target, transitionId = ticket, transitionSequence = serial, objectId = stages[target].stageId });
        }

        public bool Handle(CoopWire m)
        {
            if (!Runtime)
                return false;
            if (m.type == "connected")
            {
                if (Runtime.SessionHost)
                {
                    if (Transitioning)
                    {
                        peerReady = false;
                        SendLoad();
                    }
                    else
                        BeginHostTransition(CurrentIndex);
                }
                else
                {
                    lastRemoteSerial = 0;
                    Transitioning = true;
                    Status = "Host Stage 정보 대기";
                    deadline = Time.unscaledTime + 45;
                    Runtime.FreezeForSceneLoad();
                }
                return false; // Runtime still resets connection request counters.
            }
            if (m.type == "hello")
            {
                if (Runtime.SessionHost)
                    SendLoad();
                return true;
            }
            if (m.type == "disconnected")
            {
                if (Transitioning)
                    Status = "연결 끊김 · Stage 준비 상태 유지 / 재접속 대기";
                return false;
            }
            if (m.type == "stageLoad")
            {
                if (Runtime.SessionHost || m.protocol != 2)
                    return true;
                if (m.transitionSequence < lastRemoteSerial)
                    return true;
                if (m.transitionSequence == lastRemoteSerial)
                {
                    if (m.transitionId == ticket && localReady)
                        SendReady();
                    return true;
                }
                if (loading)
                {
                    Fail("Stage 로딩 중 다른 전환 요청을 받았습니다. 재접속 후 다시 시도하세요");
                    return true;
                }
                lastRemoteSerial = m.transitionSequence;
                serial = m.transitionSequence;
                ticket = m.transitionId;
                target = m.sceneIndex;
                Transitioning = true;
                failed = false;
                peerReady = false;
                localReady = false;
                deadline = Time.unscaledTime + 45;
                Runtime.FreezeForSceneLoad();
                if (target < 0 || target >= stages.Length || stages[target].stageId != m.objectId)
                {
                    Fail("Host와 Stage 목록이 다릅니다");
                    SendError();
                    return true;
                }
                Status = "Host가 지정한 Stage 로딩 중";
                StartCoroutine(LoadStage(target, false));
                return true;
            }
            if (m.type == "stageReady")
            {
                if (Runtime.SessionHost && Matches(m))
                {
                    peerReady = true;
                    TryStart();
                }
                return true;
            }
            if (m.type == "stageStart")
            {
                if (!Runtime.SessionHost && Transitioning && localReady && Matches(m) && m.world != null && m.world.stageIndex == CurrentIndex && m.world.stageId == stages[CurrentIndex].stageId && Runtime.AcceptSceneWorld(m.world))
                {
                    Transitioning = false;
                    failed = false;
                    Status = "Playing";
                    Runtime.SceneReady();
                }
                return true;
            }
            if (m.type == "stageError")
            {
                if (Runtime.SessionHost && Matches(m))
                    Fail("탐색자 Stage 로딩 실패: " + m.text);
                return true;
            }
            return Transitioning && m.type != "connected" && m.type != "disconnected" && m.type != "testResult";
        }

        bool Matches(CoopWire m) => m.protocol == 2 && m.transitionSequence == serial && m.transitionId == ticket && m.sceneIndex == target;

        void SendReady()
        {
            Link.Send(new CoopWire { type = "stageReady", protocol = 2, transitionId = ticket, transitionSequence = serial, sceneIndex = target });
        }

        void SendError()
        {
            Link.Send(new CoopWire { type = "stageError", protocol = 2, transitionId = ticket, transitionSequence = serial, sceneIndex = target, text = Status });
        }

        void TryStart()
        {
            if (!Runtime || !Runtime.SessionHost || !Transitioning || !localReady || !peerReady || failed)
                return;
            Link.Send(new CoopWire { type = "stageStart", protocol = 2, transitionId = ticket, transitionSequence = serial, sceneIndex = target, world = Runtime.SessionWorld.Copy() });
            Transitioning = false;
            Status = "Playing";
            Runtime.SceneReady();
            Runtime.RestoreSceneCommunication();
        }

        IEnumerator LoadStage(int index, bool initial)
        {
            loading = true;
            localReady = false;
            var path = stages[index].scenePath;
            var previous = CurrentScene;
            var next = SceneManager.GetSceneByPath(path);
            AsyncOperation operation = null;
            string error = null;
            if (!next.isLoaded)
            {
                try
                {
                    if (!Application.CanStreamedLevelBeLoaded(path))
                        throw new InvalidOperationException("Scene is not included in Build: " + path);
                    operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                    if (operation == null)
                        error = "Scene load returned null";
                }
                catch (Exception e)
                {
                    error = e.Message;
                }
                if (error != null)
                {
                    loading = false;
                    Fail(error);
                    SendError();
                    yield break;
                }
                yield return operation;
                next = SceneManager.GetSceneByPath(path);
            }
            CoopMapAuthoring map = null;
            CoopWorld snapshot = null;
            try
            {
                var maps = next.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CoopMapAuthoring>(true)).ToArray();
                if (maps.Length != 1)
                    throw new InvalidOperationException("Stage Scene requires exactly one CoopMapAuthoring");
                map = maps[0];
                snapshot = map.Capture();
                snapshot.stageId = stages[index].stageId;
                snapshot.stageName = stages[index].displayName;
                snapshot.stageIndex = index;
                snapshot.stageCount = stages.Length;
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            if (error != null)
            {
                if (next.IsValid() && next != previous)
                    yield return SceneManager.UnloadSceneAsync(next);
                loading = false;
                Fail(error);
                SendError();
                yield break;
            }
            CurrentScene = next;
            CurrentIndex = index;
            SceneManager.SetActiveScene(next);
            if (initial)
            {
                var g = new GameObject("Session Runtime");
                g.transform.SetParent(transform, false);
                Runtime = g.AddComponent<CoopPrototype>();
                Runtime.InitializeSession(this, map, snapshot);
            }
            else if (next != previous)
                Runtime.BindStage(map, snapshot);
            if (previous.IsValid() && previous.isLoaded && previous != next)
                yield return SceneManager.UnloadSceneAsync(previous);
            if (loadingPresentation)
                loadingPresentation.SetActive(false);
            loading = false;
            localReady = true;
            if (!initial)
            {
                if (Runtime.SessionHost)
                    TryStart();
                else
                    SendReady();
            }
        }

        void Fail(string reason)
        {
            failed = true;
            Transitioning = true;
            Status = reason;
            Debug.LogWarning("Stage transition: " + reason);
        }

        void Update()
        {
            if (Transitioning && !failed && Runtime && Link.Connected && Time.unscaledTime > deadline)
                Fail("Stage 준비 응답 시간 초과 · 재시도 또는 재접속하세요");
        }

        public void Retry()
        {
            if (loading)
                return;
            if (!Runtime)
            {
                failed = false;
                StartCoroutine(Start());
            }
            else if (Runtime.SessionHost)
                BeginHostTransition(target);
            else
            {
                lastRemoteSerial = 0;
                Runtime.ReconnectSession();
            }
        }

        void OnGUI()
        {
            if (!Transitioning)
                return;
            GUI.Box(new Rect(10, 10, 600, 90), "Bootstrap / " + Status);
            if (failed && GUI.Button(new Rect(20, 65, 160, 25), "Retry Stage"))
                Retry();
        }

        void OnApplicationQuit()
        {
            Link.Dispose();
        }

        void OnDestroy()
        {
            Link.Dispose();
            if (Instance == this)
                Instance = null;
        }
    }
}
