using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        bool prototype2Verification;

        IEnumerator VerifyPrototype2Host()
        {
            float until = Time.realtimeSinceStartup + 45;
            while (!link.Connected && Time.realtimeSinceStartup < until)
                yield return null;
            if (!link.Connected)
            {
                Check(false, "Prototype2 peer timeout");
                FinishPrototype2();
                yield break;
            }
            yield return WaitAck();
            Check(state.stageCount == 3 && state.stageIndex == 0, "Three-stage session starts at first fixture");
            VerifyPrototype2RuntimePolicy();
            yield return WaitAck();
            Check(hiddenSources.Count == 3 && hiddenSources.Keys.All(g => !g.activeSelf), "All authoring roots inactive during runtime");
            Send(new CoopWire { type = "test", text = "p2contact" });
            yield return new WaitForSeconds(.4f);
            Send(new CoopWire { type = "test", text = "p2ping" });
            yield return new WaitForSeconds(.4f);
            Check(!string.IsNullOrEmpty(pingBlock), "Valid Explorer surface Ping accepted over TCP");
            string markerOwner = pingBlock;
            Vector3 markerLocal = pingLocal;
            ToggleControl();
            yield return WaitAck();
            Send(new CoopWire { type = "test", text = "p2momentum" });
            yield return new WaitForSeconds(.4f);
            BeginPreview(0);
            previewPosition = new Vector3(51, 0, -10);
            previewPointValid = true;
            Check(ConfirmPlacement(), "Actual spawn Preview commits");
            yield return WaitAck();
            int spawned = state.positions.Length - 1;
            Check(state.positions[spawned] == new Vector3(60, 0, -20), "Preview, Host and Join agree on absolute Snap");
            selected = new HashSet<int> { 1, spawned };
            active = spawned;
            Vector3 offset = state.positions[1] - state.positions[spawned];
            Check(MoveGroup(new Vector3(11, 0, 0)), "Multi-selection movement accepted");
            yield return WaitAck();
            Check(state.positions[spawned].x == 80 && state.positions[1] - state.positions[spawned] == offset, "Anchor snaps; secondary relative offset survives");
            Check(MoveGroup(Vector3.up * 20), "Y-wheel equivalent uses grid step");
            yield return WaitAck();
            Check(state.positions[spawned].y == 20, "Y quantization applied");
            Undo();
            yield return WaitAck();
            Redo();
            yield return WaitAck();
            Undo();
            yield return WaitAck();
            Check(pingBlock == markerOwner && pingLocal == markerLocal, "Unchanged Ping owner retains local coordinates during other placement");
            Send(new CoopWire { type = "test", text = "photo" });
            until = Time.realtimeSinceStartup + 12;
            while (photoId == 0 && Time.realtimeSinceStartup < until)
                yield return null;
            Check(photo && photo.width == 960 && photo.height == 540, "960x540 PNG transferred and decoded");
            int capture = photoRevision;
            selected = new HashSet<int> { spawned };
            active = spawned;
            MoveGroup(Vector3.right * 20);
            yield return WaitAck();
            Check(photoRevision == capture && photoRevision < state.placementRevision, "Screenshot retains capture revision after layout edit");
            lastAck = -1;
            Send(new CoopWire { type = "test", text = "inventoryReconnect" });
            until = Time.realtimeSinceStartup + 15;
            while (link.Connected && Time.realtimeSinceStartup < until)
                yield return null;
            while ((!link.Connected || lastAck != state.revision) && Time.realtimeSinceStartup < until)
                yield return null;
            Check(link.Connected && lastAck == state.revision, "Reconnect preserves Stage and session");
            yield return new WaitForSeconds(.5f);
            ResetWorld();
            yield return WaitAck();
            Check(photo == null && pingBlock == null && state.collected.Length == 0, "Stage Reset clears objectives, Ping and Screenshot");
            Send(new CoopWire { type = "test", text = "p2duplicateKey" });
            yield return new WaitForSeconds(.5f);
            Check(state.signal && state.collected.Length == 1, "Duplicate Key interaction collected exactly once");
            Check(!clues.GetComponentsInChildren<BlockAttachment>().Any(a => a.objective == AttachedObjective.Key), "Collected Key has no runtime Renderer or Trigger");
            ToggleControl();
            yield return WaitAck();
            SetOrder(state.order.Reverse().ToArray());
            yield return WaitAck();
            Check(state.collected.Length == 1 && !clues.GetComponentsInChildren<BlockAttachment>().Any(a => a.objective == AttachedObjective.Key), "Priority change cannot resurrect collected Key");
            string run = state.stageRunId;
            int rev = state.revision;
            var position = state.body;
            Send(new CoopWire { type = "test", text = "p2stale" });
            yield return new WaitForSeconds(.5f);
            Check(state.stageRunId == run && state.revision == rev && state.body == position && photo == null && pingBlock == null, "Previous-run pose, interact, photo and Ping rejected");
            ToggleControl();
            yield return WaitAck();
            for (int stage = 0; stage < 3; stage++)
            {
                if (!state.signal)
                {
                    Send(new CoopWire { type = "test", text = "p2duplicateKey" });
                    yield return new WaitForSeconds(.4f);
                }
                state.body = new Vector3(0, .2f, 3);
                state.observer = BodyEye;
                state.poseEpoch++;
                state.revision++;
                Publish();
                yield return WaitAck();
                Send(new CoopWire { type = "test", text = "p2duplicateKey" });
                yield return new WaitForSeconds(.4f);
                Check(state.stagePhase == "Completed" && state.won, "Exit completes fixture Stage " + stage);
                run = state.stageRunId;
                NextStage();
                yield return WaitAck();
                if (stage < 2)
                    Check(state.stageIndex == stage + 1 && state.stageRunId != run && !state.signal && state.collected.Length == 0 && state.inventory.SequenceEqual(initialWorld.inventory), "Next Stage resets gameplay and stock without disconnect " + stage);
                else
                    Check(state.stagePhase == "SessionComplete" && link.Connected, "Third completion ends session progression without closing TCP");
            }
            Check(tests.Any(t => t == "PASS Ground surface uses final Ice, normal and airborne contact"), "Explorer ground contact result received");
            Check(tests.Any(t => t == "PASS World updates and Control toggles preserve both velocities"), "Explorer momentum result received");
            Check(tests.Any(t => t == "PASS Reconnect photo restored"), "Reconnect Screenshot hash restored");
            FinishPrototype2();
        }

        void FinishPrototype2()
        {
            tests.Add("TOTAL: " + tests.Count + " checks; failures: " + tests.Count(t => t.StartsWith("FAIL")));
            File.WriteAllLines(Path.Combine(reportDir, "prototype2-runtime.txt"), tests);
            Debug.Log(tests.Last());
        }

        void VerifyPrototype2RuntimePolicy()
        {
            var key = state.definitions[0].attachments.Single(a => a.objective == AttachedObjective.Key);
            state.order = new[] { 1, 0 };
            key.ignoreOverlap = false;
            Rebuild(false);
            Check(!AttachmentActive(0, key) && !clues.GetComponentsInChildren<BlockAttachment>().Any(a => a.objective == AttachedObjective.Key), "Suppressed objective removes visual, Trigger and interaction together");
            key.ignoreOverlap = true;
            Rebuild(false);
            var actual = clues.GetComponentsInChildren<BlockAttachment>().Single(a => a.objective == AttachedObjective.Key);
            Check(AttachmentActive(0, key) && actual.GetComponentsInChildren<Collider>().All(c => c.enabled) && actual.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "Exempt objective keeps Trigger while Host rendering remains private");
            state.positions[0] = Vector3.left * 20;
            Rebuild(false);
            actual = clues.GetComponentsInChildren<BlockAttachment>().Single(a => a.objective == AttachedObjective.Key);
            Check(actual.transform.position == state.positions[0] + key.position && AttachmentId(0, key).StartsWith(state.blockIds[0] + "/"), "Attached local pose follows original owner after priority and position changes");
            ResetWorld(false);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.layer = 8;
            wall.transform.position = new Vector3(-.5f, 1, .5f);
            wall.transform.localScale = new Vector3(3, 3, .1f);
            Physics.SyncTransforms();
            Interact();
            Check(!state.signal && state.collected.Length == 0, "Wall blocks Key interaction despite Overlap exemption");
            wall.SetActive(false);
            Destroy(wall);
            Physics.SyncTransforms();
            Interact();
            int rev = state.revision;
            Interact();
            Check(state.signal && state.collected.Length == 1 && state.revision == rev, "Direct duplicate interaction is idempotent after collection");
            ResetWorld(false);
            state.definitions[0] = state.catalog.Single(c => c.id == "prototype2/spike").block;
            state.body = new Vector3(-16, .2f, -16);
            state.positions[1] = new Vector3(100, 0, 0);
            Rebuild(false);
            Check(BodyTouchesHazard(), "Exposed generated spike Collider triggers hazard");
            state.positions[1] = Vector3.zero;
            state.order = new[] { 1, 0 };
            Rebuild(false);
            Check(!BodyTouchesHazard() && !pieces.Any(p => p.hazard), "Bridge removes generated hazard Collider as well as visible spike");
            ResetWorld(false);
            pingBlock = state.blockIds[1];
            pingSolid = state.definitions[1].solids[0].id;
            pingLocal = new Vector3(10, .18f, 0);
            pingUntil = Time.unscaledTime + 5;
            state.positions[1] += Vector3.right * 20;
            Rebuild(false);
            UpdatePing();
            Check(pingBlock == state.blockIds[1] && state.positions[1] + pingLocal == new Vector3(50, .18f, 0), "Ping remains attached to moved target surface");
            pingUntil = Time.unscaledTime - 1;
            UpdatePing();
            Check(pingBlock == null, "Ping expires at TTL");
            ResetWorld();
        }

        void Prototype2ClientTest(string action)
        {
            if (action == "p2duplicateKey")
            {
                var message = new CoopWire { type = "interact", request = ++requestId };
                Send(message);
                Send(message);
            }
            if (action == "p2contact")
            {
                var p = controller.transform.position;
                Teleport(new Vector3(0, .2f, 0));
                Physics.SyncTransforms();
                var ice = GroundSurface();
                Teleport(new Vector3(30, .2f, 0));
                Physics.SyncTransforms();
                var normal = GroundSurface();
                Teleport(new Vector3(0, 4, 0));
                Physics.SyncTransforms();
                var air = GroundSurface();
                Teleport(p);
                Send(new CoopWire { type = "testResult", text = (ice.steering == .2f && normal.steering == 1 && air.braking == 0 ? "PASS " : "FAIL ") + "Ground surface uses final Ice, normal and airborne contact" });
            }
            if (action == "p2momentum")
            {
                var old = state.Copy();
                var p = controller.transform.position;
                horizontalVelocity = new Vector3(2, 0, 1);
                vy = -3;
                var update = state.Copy();
                ReceiveWorld(update);
                bool kept = controller.transform.position == p && horizontalVelocity == new Vector3(2, 0, 1) && vy == -3;
                update = state.Copy();
                update.control = false;
                ReceiveWorld(update);
                kept &= horizontalVelocity == new Vector3(2, 0, 1) && vy == -3;
                old.revision = state.revision;
                old.control = true;
                ReceiveWorld(old);
                Send(new CoopWire { type = "testResult", text = (kept ? "PASS " : "FAIL ") + "World updates and Control toggles preserve both velocities" });
            }
            if (action == "p2ping")
            {
                Vector3 origin = BodyEye;
                RaycastHit hit;
                if (Physics.Raycast(origin, Vector3.down, out hit, 5, 1 << 8, QueryTriggerInteraction.Ignore))
                {
                    var p = hit.collider.GetComponent<CoopPieceOwner>();
                    Send(new CoopWire { type = "pingRequest", request = ++requestId, blockId = state.blockIds[p.id], solidId = p.solidId, localPoint = hit.point - state.positions[p.id], rayOrigin = origin, rayDirection = Vector3.down });
                }
            }
            if (action == "p2stale")
                foreach (string type in new[] { "pose", "interact", "photoRequest", "pingRequest" })
                    link.Send(new CoopWire { type = type, protocol = 2, stageRunId = "previous-run", session = state.session, revision = state.revision, sequence = int.MaxValue, request = int.MaxValue, body = Vector3.one * 999, blockId = state.blockIds[0], image = "invalid" });
        }
    }
}
