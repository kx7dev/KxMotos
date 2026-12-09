using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
        // Os valores são usados nos quatro bits altos do estado a pé da rede.
        enum FootAction : byte
        {
            Grounded, Jump, Fall, LandSoft, LandHard, Vault, Climb,
            TurnLeft90, TurnRight90, TurnLeft180, TurnRight180
        }

        const float FootGravity = 13f;
        const float FootJumpSpeed = 4.65f;
        const float FootStepHeight = 0.35f;
        const float FootSnapDistance = 0.22f;
        const float VaultDuration = 0.68f, ClimbDuration = 1.05f;
        readonly RaycastHit[] footMotionHits = new RaycastHit[16];
        readonly Collider[] footMotionOverlaps = new Collider[12];
        FootAction footAction;
        float footActionPhase, footActionTime, footAirPeakY;
        bool footGrounded;
        float footTurnFrom, footTurnDelta, footTurnDuration;
        Vector3 footTraverseFrom, footTraverseTo;
        float footTraverseTop, footTraverseYaw;

        bool FootActionInAir => footAction == FootAction.Jump || footAction == FootAction.Fall;
        bool FootActionTraversal => footAction == FootAction.Vault || footAction == FootAction.Climb;
        bool FootActionTurn => footAction >= FootAction.TurnLeft90;

        public bool PodeInteragirAPe => state == State.Walking && !FootActionInAir && !FootActionTraversal;

        void ResetFootMotion()
        {
            SetFootAction(FootAction.Grounded);
            footGrounded = false;
            footAirPeakY = walker != null ? walker.position.y : 0f;
            vy = 0f;
        }

        void SetFootAction(FootAction next)
        {
            footAction = next;
            footActionPhase = 0f;
            footActionTime = 0f;
        }

        bool TryFootTurn(float deltaYaw)
        {
            if (!footGrounded || walkSpeed > 0.35f || Mathf.Abs(deltaYaw) < 67f ||
                footAction != FootAction.Grounded) return false;
            bool halfTurn = Mathf.Abs(deltaYaw) >= 135f;
            bool rightTurn = deltaYaw > 0f;
            SetFootAction(halfTurn
                ? (rightTurn ? FootAction.TurnRight180 : FootAction.TurnLeft180)
                : (rightTurn ? FootAction.TurnRight90 : FootAction.TurnLeft90));
            footTurnFrom = walkYaw;
            footTurnDelta = deltaYaw;
            footTurnDuration = halfTurn ? 0.58f : 0.39f;
            return true;
        }

        void AdvanceFootTurn(float dt, ref float targetSpeed)
        {
            footActionTime += dt;
            footActionPhase = Mathf.Clamp01(footActionTime / footTurnDuration);
            walkYaw = footTurnFrom + footTurnDelta * Mathf.SmoothStep(0f, 1f, footActionPhase);
            targetSpeed *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1f, footActionPhase));
            if (footActionPhase >= 1f) SetFootAction(FootAction.Grounded);
        }

        bool IsFootSurface(Collider candidate)
        {
            if (candidate == null || candidate == cc || candidate.transform.IsChildOf(transform)) return false;
            return candidate.attachedRigidbody == null || candidate.attachedRigidbody.isKinematic;
        }

        bool ProbeFootGround(Vector3 at, float above, float below, out RaycastHit floor)
        {
            floor = default;
            float nearest = float.PositiveInfinity;
            float minUp = Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad);
            int hits = Physics.RaycastNonAlloc(at + Vector3.up * above, Vector3.down, footMotionHits,
                above + below, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = footMotionHits[i];
                if (hit.distance >= nearest || !IsFootSurface(hit.collider)) continue;
                nearest = hit.distance;
                floor = hit;
            }
            return floor.collider != null && floor.normal.y >= minUp;
        }

        bool FootJumpAvailable => footGrounded || (!FootActionInAir &&
            ProbeFootGround(walker.position, 0.10f, 0.08f, out _));

        void StartFootJump()
        {
            SetFootAction(FootAction.Jump);
            footGrounded = false;
            footAirPeakY = walker.position.y;
            vy = FootJumpSpeed;
        }

        void MoveFootBody(float dt, bool auto)
        {
            bool airborne = FootActionInAir;
            cc.stepOffset = airborne || !footGrounded ? 0f : FootStepHeight;
            vy = footGrounded && !airborne ? -2f : Mathf.Max(-30f, vy - FootGravity * dt);
            CollisionFlags flags = cc.Move((planarVel + Vector3.up * vy) * dt);
            if ((flags & CollisionFlags.Above) != 0 && vy > 0f) vy = 0f;

            bool grounded = vy <= 0f && (flags & CollisionFlags.Below) != 0;
            // Descidas de degrau e rampa: alcance curto, insuficiente para puxar o piloto ao chão durante um salto.
            if (!grounded && vy <= 0f && !airborne && footGrounded &&
                ProbeFootGround(walker.position, 0.03f, FootSnapDistance, out var step))
            {
                float drop = walker.position.y - step.point.y;
                if (drop >= 0f)
                {
                    flags = cc.Move(Vector3.down * (drop + 0.02f));
                    grounded = (flags & CollisionFlags.Below) != 0;
                }
            }

            if (grounded)
            {
                if (airborne && !auto)
                {
                    bool hard = -vy > 5.1f || footAirPeakY - walker.position.y > 0.85f;
                    SetFootAction(hard ? FootAction.LandHard : FootAction.LandSoft);
                }
                else if (airborne) SetFootAction(FootAction.Grounded);
                else if (footAction == FootAction.LandSoft || footAction == FootAction.LandHard)
                {
                    footActionTime += dt;
                    footActionPhase = Mathf.Clamp01(footActionTime / (footAction == FootAction.LandHard ? 0.43f : 0.24f));
                    if (footActionPhase >= 1f) SetFootAction(FootAction.Grounded);
                }
                vy = -2f;
            }
            else
            {
                if (!airborne)
                {
                    if (footGrounded) footAirPeakY = walker.position.y;
                    if (footAirPeakY - walker.position.y > 0.12f || vy < -3f) SetFootAction(FootAction.Fall);
                }
                else if (footAction == FootAction.Jump)
                {
                    footAirPeakY = Mathf.Max(footAirPeakY, walker.position.y);
                    footActionTime += dt;
                    footActionPhase = Mathf.Clamp01(footActionTime / (FootJumpSpeed / FootGravity));
                    if (vy <= 0f) SetFootAction(FootAction.Fall);
                }
                else
                {
                    footActionTime += dt;
                    footActionPhase = Mathf.Clamp01(footActionTime / 0.58f);
                }
            }
            footGrounded = grounded;
        }

        bool TryFootTraversal(Vector3 heading)
        {
            Vector3 start = walker.position;
            float radius = cc.radius;
            int hits = Physics.SphereCastNonAlloc(start + Vector3.up * 0.48f, 0.13f, heading,
                footMotionHits, radius + 0.58f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit face = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = footMotionHits[i];
                if (!IsFootSurface(hit.collider) || hit.distance >= nearest) continue;
                face = hit;
                nearest = hit.distance;
            }
            if (face.collider == null || Mathf.Abs(face.normal.y) > 0.28f || Vector3.Dot(-face.normal, heading) < 0.63f)
                return false;

            Vector3 edge = new Vector3(face.point.x, start.y, face.point.z);
            if (!ProbeFootGround(edge + heading * 0.14f, 1.68f, 0f, out var top) || top.collider != face.collider)
                return false;
            float wallHeight = top.point.y - start.y;
            if (wallHeight < 0.40f || wallHeight > 1.48f) return false;

            float apex = top.point.y + 0.12f;
            // Um obstáculo baixo e estreito permite cruzar e aterrissar no outro lado.
            if (wallHeight <= 0.92f)
                for (float depth = 0.64f; depth < 1.52f; depth += 0.20f)
                {
                    Vector3 beyond = edge + heading * depth;
                    if (!ProbeFootGround(beyond, 1.64f, 0.68f, out var landing) ||
                        top.point.y - landing.point.y < 0.27f || !ValidFootLanding(landing)) continue;
                    if (StartFootTraversal(FootAction.Vault, landing.point + Vector3.up * 0.04f, apex, heading)) return true;
                }

            // Degrau largo ou alto: o piloto precisa caber em pé e ter apoio suficiente no topo.
            Vector3 over = edge + heading * (radius + 0.19f);
            if (!ProbeFootGround(over, 1.64f, 0f, out var support) || support.collider != face.collider ||
                Mathf.Abs(support.point.y - top.point.y) > 0.14f || !ValidFootLanding(support)) return false;
            return StartFootTraversal(FootAction.Climb, support.point + Vector3.up * 0.04f, apex, heading);
        }

        bool ValidFootLanding(RaycastHit center)
        {
            // Testa a pegada à frente/atrás e aos lados antes de aceitar uma beirada estreita.
            float margin = cc.radius * 0.62f;
            Vector3 p = center.point;
            return HasFootprint(p + Vector3.forward * margin, p.y) && HasFootprint(p - Vector3.forward * margin, p.y) &&
                HasFootprint(p + Vector3.right * margin, p.y) && HasFootprint(p - Vector3.right * margin, p.y);
        }

        bool HasFootprint(Vector3 at, float floorY) => ProbeFootGround(at, 0.15f, 0.17f, out var sample) &&
            Mathf.Abs(sample.point.y - floorY) <= 0.13f;

        bool StartFootTraversal(FootAction action, Vector3 to, float apexY, Vector3 heading)
        {
            Vector3 from = walker.position;
            Vector3 raised = new Vector3(from.x, apexY, from.z);
            Vector3 across = new Vector3(to.x, apexY, to.z);
            if (!FootCapsuleClear(to) || !FootSweepClear(from, raised) || !FootSweepClear(raised, across) ||
                !FootSweepClear(across, to)) return false;

            SetFootAction(action);
            footTraverseFrom = from;
            footTraverseTo = to;
            footTraverseTop = apexY;
            footTraverseYaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
            footGrounded = false;
            planarVel = Vector3.zero;
            walkSpeed = vy = 0f;
            return true;
        }

        void FootCapsule(Vector3 at, out Vector3 bottom, out Vector3 top, out float radius)
        {
            // O centro do raio sobe 1 cm para que um piso plano já em contato não bloqueie a sondagem.
            radius = cc.radius - 0.02f;
            Vector3 center = at + cc.center;
            float extent = cc.height * 0.5f - cc.radius;
            bottom = center - Vector3.up * extent;
            top = center + Vector3.up * extent;
        }

        bool FootSweepClear(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.001f) return true;
            FootCapsule(from, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, delta / distance,
                footMotionHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= footMotionHits.Length) return false;
            for (int i = 0; i < count; i++)
                if (footMotionHits[i].collider != null && footMotionHits[i].collider != cc &&
                    !footMotionHits[i].collider.transform.IsChildOf(transform)) return false;
            return true;
        }

        bool FootCapsuleClear(Vector3 at)
        {
            FootCapsule(at, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, footMotionOverlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= footMotionOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (footMotionOverlaps[i] != null && footMotionOverlaps[i] != cc &&
                    !footMotionOverlaps[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        void AdvanceFootTraversal(float dt)
        {
            bool climb = footAction == FootAction.Climb;
            footActionTime += dt;
            footActionPhase = Mathf.Clamp01(footActionTime / (climb ? ClimbDuration : VaultDuration));
            float liftUntil = climb ? 0.55f : 0.32f;
            float acrossUntil = climb ? 0.94f : 0.72f;
            float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(liftUntil, acrossUntil, footActionPhase));
            Vector3 next = Vector3.Lerp(footTraverseFrom, footTraverseTo, over);
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, liftUntil, footActionPhase));
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(acrossUntil, 1f, footActionPhase));
            next.y = Mathf.Lerp(Mathf.Lerp(footTraverseFrom.y, footTraverseTop, lift), footTraverseTo.y, settle);
            walkYaw = Mathf.MoveTowardsAngle(walkYaw, footTraverseYaw, 420f * dt);
            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
            cc.stepOffset = 0f;
            cc.Move(next - walker.position);

            if ((walker.position - next).sqrMagnitude > 0.10f * 0.10f)
            {
                // A trajetória deixa de ser válida se algo entrar nela depois do início.
                footAirPeakY = walker.position.y;
                SetFootAction(FootAction.Fall);
                return;
            }
            if (footActionPhase >= 1f)
            {
                cc.Move(Vector3.down * 0.10f);
                footGrounded = cc.isGrounded;
                footAirPeakY = walker.position.y;
                SetFootAction(footGrounded ? (climb ? FootAction.Grounded : FootAction.LandSoft) : FootAction.Fall);
            }
        }
    }
}
