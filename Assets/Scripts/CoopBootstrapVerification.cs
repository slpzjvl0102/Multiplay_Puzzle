using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        bool bootstrapVerification;

        IEnumerator WaitScene(int index)
        {
            float until = Time.realtimeSinceStartup + 30;
            while ((sessionManager.Transitioning || sessionManager.CurrentIndex != index) && Time.realtimeSinceStartup < until)
                yield return null;
            Check(!sessionManager.Transitioning && sessionManager.CurrentIndex == index, "Both players ready for Scene index " + index);
            yield return WaitAck();
        }

        IEnumerator VerifyBootstrapHost()
        {
            tests.Clear();
            float until = Time.realtimeSinceStartup + 45;
            while (!link.Connected && Time.realtimeSinceStartup < until)
                yield return null;
            if (!link.Connected)
            {
                Check(false, "Bootstrap peer timeout");
                FinishBootstrap();
                yield break;
            }
            yield return WaitScene(0);
            var manager = sessionManager;
            var connection = link;
            var runtimeBefore = this;
            var bodyBefore = controller;
            Check(GameSessionManager.Instance == manager && ReferenceEquals(link, manager.Link), "Singleton owns active TCP transport");
            var boot = manager.gameObject.scene;
            Check(boot.path == "Assets/Bootstrap.unity" && boot.isLoaded, "Bootstrap remains loaded beside first Stage");
            var duplicate = new GameObject("Duplicate singleton test").AddComponent<GameSessionManager>();
            yield return null;
            Check(!duplicate && GameSessionManager.Instance == manager && link.Connected, "Duplicate manager cannot replace or close active session");
            var oldScene = manager.CurrentScene;
            var oldCamera = cam;
            string oldRun = state.stageRunId;
            state.stagePhase = "Completed";
            state.won = true;
            NextStage();
            Check(manager.Transitioning && !CanEdit, "Transition freezes editing before asynchronous load");
            manager.Handle(new CoopWire { type = "stageReady", sceneIndex = 1, transitionId = "stale", transitionSequence = -1 });
            Check(manager.Transitioning, "Stale ready packet cannot release loading barrier");
            yield return WaitScene(1);
            Check(ReferenceEquals(connection, link) && link.Connected && ReferenceEquals(this, runtimeBefore) && ReferenceEquals(controller, bodyBefore), "Scene replacement preserves TCP, runtime and player identity");
            Check(!oldScene.isLoaded && !oldCamera && manager.CurrentScene.path == manager.stages[1].scenePath, "Previous Scene unloaded and Camera rebound to new Stage");
            Check(boot.isLoaded && SceneManager.sceneCount == 2, "Exactly Bootstrap and one Stage remain loaded");
            Check(state.stageRunId != oldRun && state.stageIndex == 1 && !state.won && state.collected.Length == 0 && undo.Count == 0 && redo.Count == 0, "New Stage resets run ID, objectives and history");
            Check(horizontalVelocity == Vector3.zero && vy == 0 && photo == null && pingBlock == null, "Stage clears momentum and communication state");
            ToggleControl();
            yield return WaitAck();
            Send(new CoopWire { type = "test", text = "photo" });
            until = Time.realtimeSinceStartup + 12;
            while (photoId == 0 && Time.realtimeSinceStartup < until)
                yield return null;
            Check(photoId > 0, "Screenshot transfer works after Scene switch");
            oldRun = state.stageRunId;
            string picture = photoHash;
            lastAck = -1;
            Send(new CoopWire { type = "test", text = "inventoryReconnect" });
            until = Time.realtimeSinceStartup + 20;
            while (link.Connected && Time.realtimeSinceStartup < until)
                yield return null;
            while ((!link.Connected || manager.Transitioning || lastAck != state.revision) && Time.realtimeSinceStartup < until)
                yield return null;
            yield return new WaitForSeconds(.5f);
            Check(link.Connected && !manager.Transitioning && manager.CurrentIndex == 1 && state.stageRunId == oldRun, "Reconnect resumes current Scene and run without reset");
            Check(photoHash == picture && tests.Any(t => t == "PASS Reconnect photo restored"), "Reconnect restores Screenshot on matching Scene");
            oldRun = state.stageRunId;
            ResetWorld();
            yield return WaitAck();
            Check(state.stageRunId != oldRun && manager.CurrentIndex == 1 && ReferenceEquals(connection, link) && link.Connected, "Reset resets current Stage without unloading Bootstrap or TCP");
            // Inject a local missing-scene config; no authored Scene or asset is modified.
            string validPath = manager.stages[2].scenePath;
            manager.stages[2].scenePath = "Assets/MissingVerificationStage.unity";
            oldScene = manager.CurrentScene;
            var exitOwner = Array.FindIndex(state.definitions, d => d.gimmicks.Any(g => g.kind == GimmickKind.Exit));
            var exit = state.definitions[exitOwner].gimmicks.First(g => g.kind == GimmickKind.Exit);
            state.signal = true;
            state.body = state.positions[exitOwner] + exit.position - Vector3.up * .2f;
            Interact();
            Check(state.won && state.stagePhase == "Completed", "Existing legacy Exit completes a Scene-based Stage");
            NextStage();
            yield return new WaitForSeconds(.5f);
            Check(manager.Transitioning && manager.CurrentIndex == 1 && oldScene.isLoaded && link.Connected, "Failed load preserves prior Stage and connection");
            manager.stages[2].scenePath = validPath;
            manager.Retry();
            yield return WaitScene(2);
            Check(manager.CurrentIndex == 2 && link.Connected && SceneManager.sceneCount == 2, "Retry completes transition without duplicate loaded Scenes");
            state.stagePhase = "Completed";
            NextStage();
            yield return WaitAck();
            Check(state.stagePhase == "SessionComplete" && link.Connected, "Final Stage completion preserves session connection");
            // Explicit old-run application packets pass through the real TCP receive path.
            Send(new CoopWire { type = "test", text = "bootstrapStale" });
            int revision = state.revision;
            yield return new WaitForSeconds(.4f);
            Check(state.revision == revision && state.stagePhase == "SessionComplete" && photo == null, "Previous Stage gameplay packets do not affect current Scene");
            FinishBootstrap();
        }

        void FinishBootstrap()
        {
            tests.Add("TOTAL: " + tests.Count + " checks; failures: " + tests.Count(t => t.StartsWith("FAIL")));
            File.WriteAllLines(Path.Combine(reportDir, "bootstrap-runtime.txt"), tests);
            Debug.Log(tests.Last());
        }

        void BootstrapClientTest(string action)
        {
            if (action == "bootstrapStale")
                foreach (string type in new[] { "pose", "interact", "photoRequest", "pingRequest" })
                    link.Send(new CoopWire { type = type, stageRunId = "old-stage", session = state.session, revision = state.revision, sequence = int.MaxValue, request = int.MaxValue, image = "invalid" });
        }
    }
}
