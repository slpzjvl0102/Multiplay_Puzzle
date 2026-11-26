using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        void Check(bool ok, string name)
        {
            tests.Add((ok ? "PASS " : "FAIL ") + name);
        }

        IEnumerator WaitAck()
        {
            float end = Time.realtimeSinceStartup + 8;
            while (lastAck != state.revision && Time.realtimeSinceStartup < end)
                yield return null;
            Check(lastAck == state.revision, "TCP explorer acknowledges revision " + state.revision);
            if (lastAck == state.revision)
                Check(lastAckHash == GeometryHash(), "Two process geometry hashes match revision " + state.revision);
        }

        IEnumerator VerifyHost()
        {
            float end = Time.realtimeSinceStartup + 90;
            while (!link.Connected && Time.realtimeSinceStartup < end)
                yield return null;
            if (!link.Connected)
            {
                Check(false, "Explorer connection timeout");
                FinishTests();
                yield break;
            }
            yield return WaitAck();
            Check(peerStructures > 0 && peerClues > 0, "Explorer has interior structures and private clues");
            Check(clues.transform.childCount == 0 && root.GetComponentsInChildren<Renderer>().Count(r => r.enabled) == pieces.Count(p => p.shell), "Placer sees shell only and no private clues");
            var bs = new List<Block> { new Block(0, Vector3.zero), new Block(1, new Vector3(4, 1, 1)) };
            var pp = Geometry.Build(bs, new List<int> { 1, 0 });
            Check(pp.Any(p => p.owner == 1 && p.face == 2 && p.box.Contains(new Vector3(5, 1.08f, 2))), "Raised priority B floor preserved");
            Check(Mathf.Abs(Box.Subtract(new Box(Vector3.zero, Vector3.one * 4), new Box(Vector3.one, Vector3.one * 3)).Sum(b => b.Volume) - 56) < .001f, "Box subtraction exact volume");
            ResetWorld();
            state.body = new Vector3(7.5f, .21f, .65f);
            state.observer = BodyEye;
            state.poseEpoch++;
            state.revision++;
            Publish();
            yield return WaitAck();
            ToggleControl();
            yield return WaitAck();
            Check(state.locked.SequenceEqual(new[] { 0, 1 }), "ON snapshots every overlapping body-camera block");
            var locked = (int[])state.locked.Clone();
            var frozen = state.body;
            selected = new HashSet<int> { 0 };
            Check(!MoveGroup(Vector3.right), "Locked movement rejected");
            selected = new HashSet<int> { 2 };
            active = 2;
            MoveGroup(new Vector3(-6, 0, 0));
            yield return WaitAck();
            Check(state.locked.SequenceEqual(locked), "Newly overlapping moved block not added to session lock");
            Check(state.body == frozen, "Body remains frozen while blocks move");
            state.observer = BodyEye + Vector3.forward;
            Check(state.locked.SequenceEqual(locked), "Observer motion cannot change lock set");
            selected = new HashSet<int> { 2 };
            Save();
            state.positions[2] = new Vector3(5.1f, 0, -1.75f);
            state.order = new[] { 2, 0, 1 };
            state.revision++;
            Rebuild();
            Publish();
            yield return WaitAck();
            Check(BodyPenetrates(), "Highest-priority pillar penetrating body is red");
            ToggleControl();
            Check(state.control, "OFF refused while body penetrates");
            Undo();
            yield return WaitAck();
            Check(!BodyPenetrates(), "Undo clears body penetration without pushing body");
            Check(state.body == frozen, "Undo never teleports frozen body");
            state.positions[2] = new Vector3(3.5f, -2, -3.35f);
            state.order = new[] { 2, 0, 1 };
            state.revision++;
            Rebuild();
            Publish();
            yield return WaitAck();
            Check(!BodyPenetrates() && !Supported(), "No floor is not body penetration");
            ToggleControl();
            yield return WaitAck();
            Check(!state.control, "OFF allowed without floor");
            float oldY = state.body.y;
            Send(new CoopWire { type = "test", text = "gravity" });
            yield return new WaitForSeconds(1.2f);
            Check(state.body.y < oldY - .2f, "Real explorer process falls after OFF without floor");
            ResetWorld();
            ToggleControl();
            yield return WaitAck();
            Check(state.locked.SequenceEqual(new[] { 0 }), "Next ON recomputes locks from current body camera");
            Vector3 near = BodyEye;
            Vector3 escaped = InteriorNavigation.Fly(near, new Vector3(-10, 0, 0), blocks, pieces);
            Check(InteriorNavigation.Inside(escaped, blocks) && escaped.x > .15f, "Observer cannot fly through outer wall or outside union");
            var roomBlocks = new List<Block> { new Block(0, Vector3.zero), new Block(1, new Vector3(8, 0, 0)) };
            foreach (var b in roomBlocks)
                b.structures.Clear();
            var roomPieces = Geometry.Build(roomBlocks, new List<int> { 0, 1 });
            Vector3 a = new Vector3(7, 2, 2), bGoal = new Vector3(10, 2, 2);
            Check(InteriorNavigation.Connected(a, bGoal, roomBlocks, roomPieces), "Actual open connected rooms are reachable");
            roomPieces.Add(new Piece(new Box(new Vector3(7.8f, 0, 0), new Vector3(8.2f, 6, 9)), 0, false, -1));
            Check(!InteriorNavigation.Connected(a, bGoal, roomBlocks, roomPieces), "AABB overlap with solid dividing wall is not a passage");
            state.observer = new Vector3(12, 5.2f, 4.5f);
            state.revision++;
            Publish();
            yield return WaitAck();
            Check(InteriorNavigation.Connected(BodyEye, state.observer, blocks, pieces), "Observer can visit connected B above structures");
            selected = new HashSet<int> { 1 };
            active = 1;
            MoveGroup(new Vector3(0, 0, 20));
            yield return WaitAck();
            Check(Vector3.Distance(state.observer, BodyEye) < .01f, "Disconnecting observer room returns observer to frozen body");
            bool beforeSignal = state.signal;
            Send(new CoopWire { type = "test", text = "ghostInteract" });
            yield return new WaitForSeconds(.5f);
            Check(state.signal == beforeSignal && !state.won, "Ghost interaction cannot trigger objective or victory");
            int first = photoId;
            Send(new CoopWire { type = "test", text = "photo" });
            float photoEnd = Time.realtimeSinceStartup + 10;
            while (photoId == first && Time.realtimeSinceStartup < photoEnd)
                yield return null;
            Check(photoId > first, "Screenshot transferred from explorer over real TCP");
            yield return new WaitForSeconds(.7f);
            first = photoId;
            Send(new CoopWire { type = "test", text = "photo" });
            photoEnd = Time.realtimeSinceStartup + 10;
            while (photoId == first && Time.realtimeSinceStartup < photoEnd)
                yield return null;
            Check(photoId > first, "Repeated screenshot replaces latest without gameplay cooldown");
            ResetWorld();
            state.body = new Vector3(9 + .0005f, .21f, .65f);
            state.revision++;
            Publish();
            ToggleControl();
            Check(state.locked.Contains(0) && state.locked.Contains(1), "Camera boundary 0.001m tolerance is inclusive");
            state.control = false;
            state.body = new Vector3(35, 10, 35);
            state.lastSupport = 2;
            ToggleControl();
            Check(state.locked.SequenceEqual(new[] { 2 }), "Outside-all-blocks fallback locks last support");
            ResetWorld();
            ToggleControl();
            yield return WaitAck();
            yield return new WaitForSeconds(.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(reportDir, "host-screen.png"));
            Send(new CoopWire { type = "test", text = "screen" });
            yield return new WaitForSeconds(.7f);
            FinishTests();
        }

        IEnumerator ClientTest(string action)
        {
            if (prototype2Verification)
                Prototype2ClientTest(action);
            if (bootstrapVerification)
                BootstrapClientTest(action);
            if (action == "inventoryReconnect")
                yield return InventoryReconnectTest();
            if (action == "gravity")
                yield return new WaitForSeconds(.8f);
            if (action == "ghostInteract")
                Send(new CoopWire { type = "interact", request = ++requestId });
            if (action == "photo")
                yield return TakePhoto();
            if (action == "screen")
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(reportDir, "explorer-screen.png"));
            }
        }

        void FinishTests()
        {
            tests.Add("TOTAL: " + tests.Count + " checks; failures: " + tests.Count(t => t.StartsWith("FAIL")));
            File.WriteAllLines(Path.Combine(reportDir, "coop-verification.txt"), tests);
            notice = "협동 검증 완료 · " + tests.Last();
            Debug.Log(notice);
        }
    }
}
