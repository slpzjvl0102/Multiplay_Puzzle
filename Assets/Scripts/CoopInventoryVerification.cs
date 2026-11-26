using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        bool inventoryVerification;

        IEnumerator VerifyInventoryHost()
        {
            float until = Time.realtimeSinceStartup + 45;
            while (!link.Connected && Time.realtimeSinceStartup < until)
                yield return null;
            if (!link.Connected)
            {
                Check(false, "Inventory peer connection timeout");
                FinishInventoryTests();
                yield break;
            }
            yield return WaitAck();
            var baseline = state.Copy();
            Check(Layout.host && Layout.started && Layout.inventory.width > 0, "Inventory visible with Control OFF");
            BeginPreview(0);
            Check(!HasPreview, "Control OFF rejects preview");
            ToggleControl();
            yield return WaitAck();
            var locks = (int[])state.locked.Clone();
            var body = state.body;
            int revision = state.revision, history = undo.Count;
            string geometry = GeometryHash();
            BeginPreview(0);
            Check(HasPreview && placementPreview.GetComponentsInChildren<Collider>().Length == 0 && placementPreview.GetComponentsInChildren<MeshRenderer>().Length == 0, "Preview contains only outer lines, no colliders or interior meshes");
            Check(state.revision == revision && undo.Count == history && GeometryHash() == geometry, "Preview leaves network world, geometry and history unchanged");
            CancelPreview();
            Check(state.inventory[0] == baseline.inventory[0], "Cancel consumes no inventory");
            BeginPreview(0);
            previewPosition = new Vector3(24, 0, 0);
            previewPointValid = true;
            Check(ConfirmPlacement(), "Confirm appends block");
            yield return WaitAck();
            int first = state.positions.Length - 1;
            Check(first == baseline.positions.Length && state.order.SequenceEqual(new[] { 0, first, 1, 2 }) && state.inventory[0] == baseline.inventory[0] - 1, "New ID inserted at authored priority after ties; exactly one item consumed");
            Check(colors.Length == state.positions.Length && mats.Length == state.positions.Length, "Host palette grows with spawned instances");
            Undo();
            yield return WaitAck();
            Check(state.positions.Length == baseline.positions.Length && state.inventory[0] == baseline.inventory[0], "Creation Undo restores definition count and stock");
            Check(state.body == body && state.locked.SequenceEqual(locks) && state.control, "Creation Undo preserves body, control and locks");
            Redo();
            yield return WaitAck();
            Check(state.positions.Length == baseline.positions.Length + 1 && state.inventory[0] == baseline.inventory[0] - 1, "Creation Redo restores instance and stock");
            BeginPreview(0);
            previewPosition = new Vector3(34, 0, 0);
            previewPointValid = true;
            ConfirmPlacement();
            yield return WaitAck();
            int second = state.positions.Length - 1;
            var previous = state.positions[first];
            selected.Clear();
            selected.Add(second);
            active = second;
            MoveGroup(Vector3.right);
            yield return WaitAck();
            Check(state.positions[first] == previous && state.positions[second].x == 35, "Same-type instances move independently");
            var order = (int[])state.order.Clone();
            Array.Reverse(order);
            SetOrder(order);
            yield return WaitAck();
            Check(state.order.SequenceEqual(order), "Spawned instances retain explicit runtime priority edits");
            BeginPreview(3);
            previewPosition = new Vector3(45, 0, 0);
            previewPointValid = true;
            Check(ConfirmPlacement(), "New Prefab catalog type works without runtime code changes");
            yield return WaitAck();
            Check(state.definitions.Last().bounds.Size == state.catalog[3].block.bounds.Size, "New catalog geometry dimensions retained");
            Check(root.GetComponentsInChildren<Collider>().Length == pieces.Count, "Only clipped piece colliders are active");
            Check(state.locked.SequenceEqual(locks), "New instances do not change current-session lock set");
            BeginPreview(4);
            Check(!HasPreview, "Zero-stock type cannot start preview");
            Undo();
            yield return WaitAck();
            BeginPreview(1);
            previewPosition = new Vector3(48, 0, 0);
            previewPointValid = true;
            ConfirmPlacement();
            yield return WaitAck();
            Check(redo.Count == 0 && state.typeIndices.Last() == 1 && state.inventory[3] == baseline.inventory[3], "New edit discards Redo without stock duplication or ID collision");
            BeginPreview(0);
            ToggleControl();
            yield return WaitAck();
            Check(!HasPreview && !state.control && Layout.host, "Control OFF cancels preview but keeps inventory");
            ToggleControl();
            yield return WaitAck();
            Send(new CoopWire { type = "test", text = "photo" });
            until = Time.realtimeSinceStartup + 12;
            while (photoId == 0 && Time.realtimeSinceStartup < until)
                yield return null;
            Check(photoId > 0, "Photo received before reconnect");
            yield return new WaitForSeconds(.4f);
            BeginPreview(0);
            lastAck = -1;
            Send(new CoopWire { type = "test", text = "inventoryReconnect" });
            until = Time.realtimeSinceStartup + 12;
            while (link.Connected && Time.realtimeSinceStartup < until)
                yield return null;
            yield return null;
            Check(!HasPreview && Layout.host && Layout.started, "Disconnect cancels Preview; inventory stays visible");
            until = Time.realtimeSinceStartup + 15;
            while ((!link.Connected || lastAck != state.revision) && Time.realtimeSinceStartup < until)
                yield return null;
            Check(link.Connected && lastAck == state.revision && lastAckHash == GeometryHash(), "Reconnect restores spawned world and matching geometry");
            until = Time.realtimeSinceStartup + 6;
            while (!tests.Any(t => t.Contains("Reconnect photo restored")) && Time.realtimeSinceStartup < until)
                yield return null;
            Check(tests.Any(t => t == "PASS Reconnect photo restored"), "Reconnect restores latest photo on Join");
            BeginPreview(0);
            ResetWorld();
            yield return WaitAck();
            Check(!HasPreview && state.positions.SequenceEqual(baseline.positions) && state.inventory.SequenceEqual(baseline.inventory), "Reset restores Scene layout and initial inventory");
            // Capture actual IMGUI at several sizes; no authoring or gameplay data is changed.
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1024, 768), new Vector2Int(1600, 900) })
            {
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
                yield return new WaitForSeconds(.5f);
                popover = CoopPopover.Blocks;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(reportDir, "inventory-" + size.x + "x" + size.y + ".png"));
            }
            popover = CoopPopover.None;
            FinishInventoryTests();
        }

        void FinishInventoryTests()
        {
            tests.Add("TOTAL: " + tests.Count + " checks; failures: " + tests.Count(t => t.StartsWith("FAIL")));
            File.WriteAllLines(Path.Combine(reportDir, "inventory-runtime-verification.txt"), tests);
            Debug.Log(tests.Last());
        }

        IEnumerator InventoryReconnectTest()
        {
            string expected = photoHash;
            int expectedId = photoId;
            link.Dispose();
            yield return new WaitForSeconds(1.2f);
            if (photo)
                Destroy(photo);
            photo = null;
            photoHash = "";
            photoBytes = null;
            StartJoin();
            float until = Time.realtimeSinceStartup + 10;
            while ((!link.Connected || photoHash != expected || photoId != expectedId) && Time.realtimeSinceStartup < until)
                yield return null;
            Send(new CoopWire { type = "testResult", text = (photoHash == expected && photoId == expectedId && photo ? "PASS " : "FAIL ") + "Reconnect photo restored" });
        }
    }
}
