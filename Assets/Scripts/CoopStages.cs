using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        readonly Dictionary<GameObject, bool> hiddenSources = new Dictionary<GameObject, bool>();
        int lastPoseSequence, lastInteractionRequest;
        bool joiningFresh = true;

        void HideSources()
        {
            var roots = authoring.stages.Length > 0 ? authoring.stages.Select(s => s.blocksRoot.gameObject) : new[] { authoring.blocksRoot.gameObject };
            foreach (var g in roots)
            {
                hiddenSources[g] = g.activeSelf;
                g.SetActive(false);
            }
        }

        void RestoreSources()
        {
            foreach (var entry in hiddenSources)
                if (entry.Key)
                    entry.Key.SetActive(entry.Value);
            hiddenSources.Clear();
        }

        void Send(CoopWire m)
        {
            m.protocol = 2;
            m.stageRunId = state.stageRunId;
            m.session = state.session;
            if (m.revision == 0)
                m.revision = state.revision;
            link.Send(m);
        }

        bool CurrentPacket(CoopWire m) => m.protocol == 2 && m.stageRunId == state.stageRunId && m.session == state.session;

        void ClearStageCommunication()
        {
            CancelPreview();
            if (photo)
                Destroy(photo);
            photo = null;
            photoBytes = null;
            photoHash = "";
            photoCanonical = "";
            photoId = 0;
            photoRevision = 0;
            photoPending = false;
            photoStatus = "아직 공유된 사진이 없습니다";
            pingBlock = null;
            pingUntil = 0;
            lastPoseSequence = 0;
            lastInteractionRequest = 0;
            lastPhotoRequest = 0;
            pingRequestId = 0;
        }

        void NextStage()
        {
            if (!host || !link.Connected || state.stagePhase != "Completed")
                return;
            if (state.stageIndex + 1 >= state.stageCount)
            {
                state.stagePhase = "SessionComplete";
                state.revision++;
                Publish();
                return;
            }
            if (sessionManager)
            {
                sessionManager.NextStage();
                return;
            }
            initialWorld = authoring.CaptureStage(state.stageIndex + 1);
            ResetWorld();
        }

        void RefreshInitialStage()
        {
            if (sessionManager)
            {
                initialWorld = sessionManager.CaptureCurrent(authoring);
                return;
            }
            if (authoring.stages.Length > 0)
                initialWorld = authoring.CaptureStage(initialWorld.stageIndex);
        }

        void ReceiveWorld(CoopWorld incoming)
        {
            var before = state;
            bool reset = joiningFresh || before.stageRunId != incoming.stageRunId || before.poseEpoch != incoming.poseEpoch;
            if (!reset && incoming.revision < before.revision)
                return;
            Vector3 localBody = controller.transform.position, velocity = horizontalVelocity;
            float vertical = vy;
            bool modeChanged = before.control != incoming.control;
            state = incoming;
            if (reset)
            {
                ClearStageCommunication();
                Teleport(state.body);
                horizontalVelocity = state.horizontalVelocity;
                vy = state.verticalVelocity;
                lookYaw = state.yaw;
                lookPitch = state.pitch;
            }
            else
            {
                // Ordinary world updates do not teleport, reset gravity, or brake Ice.
                state.body = localBody;
                horizontalVelocity = velocity;
                vy = vertical;
                if (modeChanged && state.control)
                {
                    horizontalVelocity = velocity;
                    vy = vertical;
                }
            }
            observer = state.control ? state.observer : state.body + Vector3.up * Eye;
            joiningFresh = false;
            Rebuild(false);
            Send(new CoopWire { type = "ack", revision = state.revision, hash = GeometryHash(), visibleStructures = pieces.Count(p => !p.shell), visibleClues = clues.transform.childCount });
        }

        bool MoveSelection(Vector3 delta, bool save)
        {
            NormalizeSelection();
            if (!CanEdit)
                return false;
            switch (CoopWorldRules.CheckMove(state, selected, active, delta, out var actual))
            {
                case MoveCheck.Rejected:
                    return false;
                case MoveCheck.NoChange:
                    return true;
                case MoveCheck.OutOfBounds:
                    notice = "Stage 배치 범위를 벗어났습니다";
                    return false;
            }
            if (save)
                Save();
            CoopWorldRules.ApplyMove(state, selected, actual);
            Rebuild();
            Publish();
            SyncFields();
            return true;
        }

        string AttachmentId(int owner, AttachedDefinition a) => CoopWorldRules.AttachmentId(state, owner, a);

        bool AttachmentActive(int owner, AttachedDefinition a) => CoopWorldRules.AttachmentActive(state, blocks, owner, a);

        void BuildAttachments()
        {
            for (int owner = 0; owner < state.definitions.Length; owner++)
                foreach (var a in state.definitions[owner].attachments)
                {
                    if (!AttachmentActive(owner, a))
                        continue;
                    var registry = AttachedPrefabRegistry.Default;
                    if (!registry)
                    {
                        notice = "Missing attached Prefab registry";
                        continue;
                    }
                    var go = Instantiate(registry.Resolve(a.prefabId), clues.transform);
                    go.name = "Attached " + AttachmentId(owner, a);
                    go.SetActive(true);
                    go.transform.SetPositionAndRotation(state.positions[owner] + a.position, a.rotation);
                    go.transform.localScale = a.scale;
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                        t.gameObject.layer = 9;
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled = !host;
                        if (a.objective == AttachedObjective.Exit)
                        {
                            var props = new MaterialPropertyBlock();
                            props.SetColor("_BaseColor", state.signal ? Color.green : Color.red);
                            r.SetPropertyBlock(props);
                        }
                    }
                    // Trigger/collision and interaction share AttachmentActive. These objects
                    // never receive clipping-result ownership from another block.
                }
        }

        bool TryAttachedInteraction()
        {
            var outcome = CoopWorldRules.TryAttachedInteraction(state, blocks, OccludedFromEye);
            switch (outcome)
            {
                case InteractionOutcome.None:
                    return false;
                case InteractionOutcome.KeyRequired:
                    notice = "Key가 필요합니다";
                    return true;
                case InteractionOutcome.Completed:
                    CancelPreview();
                    break;
            }
            BuildClues();
            Publish();
            return true;
        }
    }
}
