using System;
using System.Linq;
using UnityEngine;
namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        int photoRevision, lastPhotoRequest, poseSequence, pingRequestId;
        string pingBlock, pingSolid;
        Vector3 pingLocal;
        float pingUntil;

        void RestoreCommunication()
        {
            Publish();
            if (photoBytes != null)
                Send(new CoopWire { type = "photo", image = photoCanonical, hash = photoHash, photoId = photoId, captureRevision = photoRevision });
            else
                Send(new CoopWire { type = "photoClear" });
            UpdatePing();
            if (!string.IsNullOrEmpty(pingBlock))
                Send(new CoopWire { type = "ping", blockId = pingBlock, solidId = pingSolid, localPoint = pingLocal, lifetime = pingUntil - Time.unscaledTime });
        }

        void RequestPing()
        {
            if (host || !link.Connected || state.stagePhase != "Playing")
                return;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.Raycast(ray, out var hit, 250, 1 << 8, QueryTriggerInteraction.Ignore))
                return;
            var p = hit.collider.GetComponent<CoopPieceOwner>();
            if (!p)
                return;
            Send(new CoopWire { type = "pingRequest", request = ++requestId, blockId = state.blockIds[p.id], solidId = p.solidId, localPoint = hit.point - state.positions[p.id], rayOrigin = ray.origin, rayDirection = ray.direction });
        }

        void AcceptPing(CoopWire m)
        {
            if (state.stagePhase != "Playing" || m.revision != state.revision || m.request <= pingRequestId || !CoopInventoryRules.Finite(m.localPoint) || !CoopInventoryRules.Finite(m.rayOrigin) || !CoopInventoryRules.Finite(m.rayDirection))
                return;
            int owner = Array.IndexOf(state.blockIds, m.blockId);
            if (owner < 0)
                return;
            Vector3 eye = state.control ? state.observer : BodyEye;
            if (Vector3.Distance(eye, m.rayOrigin) > .6f || m.rayDirection.sqrMagnitude < .9f || m.rayDirection.sqrMagnitude > 1.1f)
                return;
            if (!Physics.Raycast(m.rayOrigin, m.rayDirection, out var hit, 250, 1 << 8, QueryTriggerInteraction.Ignore))
                return;
            var piece = hit.collider.GetComponent<CoopPieceOwner>();
            if (!piece || piece.id != owner || piece.solidId != m.solidId || Vector3.Distance(hit.point, state.positions[owner] + m.localPoint) > .08f)
                return;
            pingRequestId = m.request;
            pingBlock = m.blockId;
            pingSolid = m.solidId;
            pingLocal = m.localPoint;
            pingUntil = Time.unscaledTime + state.pingLifetime;
            Send(new CoopWire { type = "ping", blockId = pingBlock, solidId = pingSolid, localPoint = pingLocal, lifetime = state.pingLifetime });
        }

        void ReceivePing(CoopWire m)
        {
            pingBlock = m.blockId;
            pingSolid = m.solidId;
            pingLocal = m.localPoint;
            pingUntil = Time.unscaledTime + Mathf.Clamp(m.lifetime, 0, state.pingLifetime);
        }

        void UpdatePing()
        {
            if (string.IsNullOrEmpty(pingBlock))
                return;
            int owner = Array.IndexOf(state.blockIds, pingBlock);
            if (owner < 0 || Time.unscaledTime >= pingUntil)
            {
                pingBlock = null;
                return;
            }
            var point = state.positions[owner] + pingLocal;
            if (!pieces.Any(p => p.owner == owner && p.solidId == pingSolid && point.x >= p.box.min.x - .001f && point.x <= p.box.max.x + .001f && point.y >= p.box.min.y - .001f && point.y <= p.box.max.y + .001f && point.z >= p.box.min.z - .001f && point.z <= p.box.max.z + .001f))
                pingBlock = null;
        }

        void DrawPing()
        {
            if (string.IsNullOrEmpty(pingBlock))
                return;
            int owner = Array.IndexOf(state.blockIds, pingBlock);
            if (owner >= 0)
                DrawWorldMarker(state.positions[owner] + pingLocal, Color.yellow, "PING [G]");
        }
    }
}
