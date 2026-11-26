using UnityEngine;
namespace PriorityVolumes
{
    public static class SurfaceMotor
    {
        // Heading turns at a rate, independently of speed acceleration/braking.
        public static Vector3 Step(Vector3 velocity, Vector3 input, float speed, SurfaceData surface, float dt)
        {
            if (dt <= 0)
                return velocity;
            input.y = 0;
            float magnitude = velocity.magnitude;
            if (input.sqrMagnitude < .0001f)
                return Vector3.MoveTowards(velocity, Vector3.zero, 18 * surface.braking * dt);
            Vector3 desired = input.normalized;
            if (magnitude < .001f)
                return desired * Mathf.MoveTowards(0, speed * surface.maxSpeed, 20 * surface.acceleration * dt);
            float current = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg, target = Mathf.Atan2(desired.x, desired.z) * Mathf.Rad2Deg;
            float heading = Mathf.MoveTowardsAngle(current, target, 720 * surface.steering * dt) * Mathf.Deg2Rad;
            float next = Mathf.MoveTowards(magnitude, speed * surface.maxSpeed, 20 * surface.acceleration * dt);
            return new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading)) * next;
        }
    }

    public partial class CoopPrototype
    {
        Vector3 horizontalVelocity;
        static readonly SurfaceData NormalSurface = new SurfaceData();

        SurfaceData GroundSurface()
        {
            if (vy > 0 || !Physics.SphereCast(controller.transform.position + Vector3.up * .32f, .24f, Vector3.down, out var hit, .22f, 1 << 8, QueryTriggerInteraction.Ignore) || hit.normal.y < .6f)
                return Rules.airSurface;
            var piece = hit.collider.GetComponent<CoopPieceOwner>();
            return piece && piece.surface != null ? piece.surface : NormalSurface;
        }

        void StepExplorer(Vector3 input, bool jump, bool sprint)
        {
            if (state.control || state.stagePhase != "Playing" || !link.Connected)
                return;
            var surface = GroundSurface();
            horizontalVelocity = SurfaceMotor.Step(horizontalVelocity, input, sprint ? Rules.sprintSpeed : Rules.walkSpeed, surface, Time.deltaTime);
            if (controller.isGrounded && vy < 0)
                vy = -Rules.groundedStickSpeed;
            if (controller.isGrounded && jump)
                vy = Rules.jumpSpeed;
            vy -= Rules.gravity * Time.deltaTime;
            var flags = controller.Move((horizontalVelocity + Vector3.up * vy) * Time.deltaTime);
            if ((flags & CollisionFlags.Above) != 0 && vy > 0)
                vy = 0;
            state.body = controller.transform.position;
            observer = state.body + Vector3.up * Eye;
        }

        bool BodyTouchesHazard()
        {
            foreach (var c in Physics.OverlapCapsule(state.body + Vector3.up * .27f, state.body + Vector3.up * 1.4f, .29f, 1 << 8, QueryTriggerInteraction.Ignore))
            {
                var p = c.GetComponent<CoopPieceOwner>();
                if (p && p.hazard)
                    return true;
            }
            return false;
        }
    }
}
