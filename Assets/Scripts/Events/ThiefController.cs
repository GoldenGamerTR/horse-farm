using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Horse;

namespace HorseFarm.Events
{
    public enum ThiefState
    {
        ApproachingHorse,
        StealingHorse,
        Fleeing
    }

    public class ThiefController : MonoBehaviour
    {
        public ThiefState State { get; private set; } = ThiefState.ApproachingHorse;
        public HorseController TargetHorse { get; private set; }
        public Vector3 EscapePosition { get; private set; }
        public bool HasEscapedWithHorse { get; private set; }

        // Matches PastureFences open south gate (x in [-3.2, 3.2], z = -10)
        private static readonly Vector3 GateInsidePoint = new Vector3(0f, 0f, -7.4f);
        private static readonly Vector3 GateOutsidePoint = new Vector3(0f, 0f, -13.2f);

        private Animator _animator;
        private LineRenderer _rope;
        private float _speed = 3.4f;
        private float _flinchTimer;
        private float _fleeLifetime;

        // Multi-stage gate routing so thief & stolen horse exit through the gate (never clip fences)
        private int _approachGateStage; // 0: detour around ranch sign, 1: outside gate, 2: inside gate, 3: direct to horse
        private int _escapeGateStage;   // 0: align inside gate, 1: exit through gate, 2: clear ranch sign, 3: run to escape point

        // Smooth fence-vaulting safety net (for fleeing or if ever crossing a fence directly)
        private bool _isJumpingFence;
        private float _jumpElapsed;
        private float _jumpDuration = 0.62f;
        private float _jumpPeakHeight = 1.6f;
        private float _jumpArcY;
        private float _jumpCooldown;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            SetupRope();
        }

        private void Update()
        {
            if (_jumpCooldown > 0f) _jumpCooldown -= Time.deltaTime;
            UpdateJumpArc(Time.deltaTime);

            // Continue sprinting away even after DangerEventManager releases ActiveThief reference
            if (State == ThiefState.Fleeing)
            {
                _fleeLifetime += Time.deltaTime;
                Vector3 fleeGoal = GetFleeWaypoint();
                MoveToward(fleeGoal, _speed, Time.deltaTime);

                float distToFinal = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(EscapePosition.x, EscapePosition.z)
                );
                if (distToFinal < 3.5f || _fleeLifetime > 12f)
                {
                    Destroy(gameObject);
                }
            }
        }

        private void SetupRope()
        {
            _rope = gameObject.AddComponent<LineRenderer>();
            _rope.positionCount = 2;
            _rope.startWidth = 0.05f;
            _rope.endWidth = 0.05f;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(sh);
            Color c = new Color(0.85f, 0.15f, 0.15f);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            _rope.material = mat;
            _rope.enabled = false;
        }

        public void Setup(HorseController targetHorse, Vector3 escapePos, float moveSpeed)
        {
            TargetHorse = targetHorse;
            EscapePosition = new Vector3(escapePos.x, 0f, escapePos.z);
            _speed = Mathf.Max(2.8f, moveSpeed);
            State = ThiefState.ApproachingHorse;
            HasEscapedWithHorse = false;
            _fleeLifetime = 0f;
            _isJumpingFence = false;
            _jumpArcY = 0f;

            // Ground cleanly on spawn
            Vector3 p = transform.position;
            p.y = 0f;
            transform.position = p;

            // Decide approach waypoints through the open south paddock gate
            bool thiefInside = IsInsidePasture(transform.position);
            bool horseInside = targetHorse != null && IsInsidePasture(targetHorse.transform.position);
            if (!thiefInside && horseInside)
            {
                _approachGateStage = transform.position.z < -16.5f ? 0 : 1;
            }
            else
            {
                _approachGateStage = 3;
            }

            Vector3 firstTarget = GetApproachWaypoint();
            Vector3 dir = firstTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir.normalized);
        }

        public void TriggerFlinch()
        {
            _flinchTimer = 0.65f;
            if (TargetHorse != null && TargetHorse.IsBeingStolen)
            {
                TargetHorse.SetStolenBy(null);
            }
            if (_rope != null) _rope.enabled = false;
            GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.2f, "Ürktü!", new Color(1f, 0.72f, 0.2f));
        }

        public void SetFleeing(Vector3 awayPosition)
        {
            State = ThiefState.Fleeing;
            EscapePosition = new Vector3(awayPosition.x, 0f, awayPosition.z);
            _speed = 8.2f;
            _flinchTimer = 0f;
            _fleeLifetime = 0f;
            if (TargetHorse != null)
            {
                TargetHorse.SetStolenBy(null);
            }
            if (_rope != null) _rope.enabled = false;
            GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.2f, "Hırsız Kaçıyor!", new Color(0.35f, 1f, 0.45f));
        }

        public void TickThief(float deltaTime)
        {
            if (State == ThiefState.Fleeing)
                return; // Handled autonomously in Update()

            if (_flinchTimer > 0f)
            {
                _flinchTimer -= deltaTime;
                Vector3 backDir = -transform.forward;
                backDir.y = 0f;
                if (backDir.sqrMagnitude > 0.001f)
                {
                    Vector3 p = transform.position + backDir.normalized * (1.8f * deltaTime);
                    p.y = _jumpArcY;
                    transform.position = p;
                }
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    _animator.SetFloat(HashSpeed, 0f);
                }
                return;
            }

            if (State == ThiefState.ApproachingHorse)
            {
                if (TargetHorse == null || TargetHorse.gameObject == null)
                {
                    SetFleeing(EscapePosition);
                    return;
                }

                Vector3 waypoint = GetApproachWaypoint();
                MoveToward(waypoint, _speed, deltaTime);

                float distToHorse = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(TargetHorse.transform.position.x, TargetHorse.transform.position.z)
                );

                if (distToHorse < 2.2f)
                {
                    State = ThiefState.StealingHorse;
                    TargetHorse.SetStolenBy(transform);
                    if (_rope != null) _rope.enabled = true;

                    // Plan clean exit through the open south gate if inside pasture
                    _escapeGateStage = IsInsidePasture(transform.position) ? 0 : 2;
                }
            }
            else if (State == ThiefState.StealingHorse)
            {
                if (TargetHorse == null || TargetHorse.gameObject == null)
                {
                    SetFleeing(EscapePosition);
                    return;
                }

                if (!TargetHorse.IsBeingStolen)
                    TargetHorse.SetStolenBy(transform);

                Vector3 escapeWaypoint = GetEscapeWaypoint();
                MoveToward(escapeWaypoint, _speed * 0.80f, deltaTime);

                if (_rope != null && _rope.enabled)
                {
                    _rope.SetPosition(0, transform.position + Vector3.up * 1.1f);
                    _rope.SetPosition(1, TargetHorse.GetHeadLeadWorldPosition());
                }

                float distToFinal = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(EscapePosition.x, EscapePosition.z)
                );

                if (_escapeGateStage >= 3 && distToFinal < 3.2f)
                {
                    HasEscapedWithHorse = true;
                    if (_rope != null) _rope.enabled = false;
                }
            }
        }

        private Vector3 GetApproachWaypoint()
        {
            Vector3 myPos = transform.position;
            if (TargetHorse == null) return EscapePosition;

            // If horse left pasture, chase directly
            if (!IsInsidePasture(TargetHorse.transform.position))
            {
                _approachGateStage = 3;
                return TargetHorse.transform.position;
            }

            if (_approachGateStage == 0)
            {
                float sideX = myPos.x >= 0f ? 5.0f : -5.0f;
                Vector3 signBypass = new Vector3(sideX, 0f, -15.2f);
                if (FlatDistance(myPos, signBypass) < 2.0f || myPos.z >= -16.0f)
                    _approachGateStage = 1;
                else
                    return signBypass;
            }

            if (_approachGateStage == 1)
            {
                if (FlatDistance(myPos, GateOutsidePoint) < 1.6f)
                    _approachGateStage = 2;
                else
                    return GateOutsidePoint;
            }

            if (_approachGateStage == 2)
            {
                if (FlatDistance(myPos, GateInsidePoint) < 1.8f || myPos.z > -8.2f)
                    _approachGateStage = 3;
                else
                    return GateInsidePoint;
            }

            return TargetHorse.transform.position;
        }

        private Vector3 GetEscapeWaypoint()
        {
            Vector3 myPos = transform.position;

            if (_escapeGateStage == 0)
            {
                // Align cleanly in front of the open south gate inside the pasture
                if (FlatDistance(myPos, GateInsidePoint) < 1.6f)
                    _escapeGateStage = 1;
                else
                    return GateInsidePoint;
            }

            if (_escapeGateStage == 1)
            {
                // Walk straight out through the open south gate until both thief and horse clear the fence line
                bool horseClearedGate = TargetHorse == null || TargetHorse.transform.position.z < -10.5f;
                if (FlatDistance(myPos, GateOutsidePoint) < 1.5f && (horseClearedGate || myPos.z < -12.6f))
                    _escapeGateStage = 2;
                else
                    return GateOutsidePoint;
            }

            if (_escapeGateStage == 2)
            {
                // Steer cleanly past the Ranch Sign (at 0, 0, -17.5) and between Merchant (-9) / Market (+9)
                float sideX = EscapePosition.x >= 0f ? 5.0f : -5.0f;
                Vector3 signBypass = new Vector3(sideX, 0f, -18.0f);
                if (FlatDistance(myPos, signBypass) < 2.2f || myPos.z < -19.0f)
                    _escapeGateStage = 3;
                else
                    return signBypass;
            }

            return EscapePosition;
        }

        private Vector3 GetFleeWaypoint()
        {
            Vector3 myPos = transform.position;
            // If fleeing from inside the pasture and near the south half, exit via the open gate;
            // otherwise the thief sprints straight out and leaps cleanly over the wooden fence!
            if (IsInsidePasture(myPos) && myPos.z < -2.0f && Mathf.Abs(myPos.x) < 8.5f)
            {
                return GateOutsidePoint;
            }
            return EscapePosition;
        }

        private void MoveToward(Vector3 target, float spd, float deltaTime)
        {
            Vector3 pos = transform.position;
            Vector3 flatTarget = new Vector3(target.x, 0f, target.z);
            Vector3 dir = flatTarget - new Vector3(pos.x, 0f, pos.z);
            dir.y = 0f;

            if (dir.sqrMagnitude > 0.02f)
            {
                Vector3 normDir = dir.normalized;

                // Safety net: if a fence is directly ahead, vault cleanly OVER it instead of clipping through!
                if (!_isJumpingFence && _jumpCooldown <= 0f && IsFenceAhead(pos, normDir, 1.3f))
                {
                    StartFenceJump();
                }

                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(normDir), deltaTime * 9f);
                Vector3 euler = transform.eulerAngles;
                transform.rotation = Quaternion.Euler(0f, euler.y, 0f);

                float stepSpeed = _isJumpingFence ? Mathf.Max(spd, 4.6f) : spd;
                Vector3 nextFlat = Vector3.MoveTowards(new Vector3(pos.x, 0f, pos.z), flatTarget, stepSpeed * deltaTime);
                transform.position = new Vector3(nextFlat.x, _jumpArcY, nextFlat.z);
            }
            else
            {
                transform.position = new Vector3(pos.x, _jumpArcY, pos.z);
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(HashSpeed, spd);
                _animator.speed = Mathf.Clamp(spd / 3.8f, 0.9f, 1.75f);
            }
        }

        private void StartFenceJump()
        {
            _isJumpingFence = true;
            _jumpElapsed = 0f;
            _jumpCooldown = 1.2f;
        }

        private void UpdateJumpArc(float deltaTime)
        {
            if (!_isJumpingFence)
            {
                _jumpArcY = 0f;
                return;
            }

            _jumpElapsed += deltaTime;
            float t = Mathf.Clamp01(_jumpElapsed / _jumpDuration);
            _jumpArcY = 4f * _jumpPeakHeight * t * (1f - t);
            if (t >= 1f)
            {
                _isJumpingFence = false;
                _jumpArcY = 0f;
            }
        }

        private static bool IsFenceAhead(Vector3 pos, Vector3 flatDir, float checkDist)
        {
            Vector3 origin = new Vector3(pos.x, 0.75f, pos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, flatDir, checkDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.gameObject.name.Contains("Fence") ||
                    (col.transform.parent != null && col.transform.parent.name.Contains("Fence")))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsInsidePasture(Vector3 pos)
        {
            return pos.x >= -15.8f && pos.x <= 15.8f && pos.z >= -9.8f && pos.z <= 13.8f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private void OnDestroy()
        {
            // Only release the horse if thief did NOT escape with it (if he escaped, GameManager permanently removes the horse!)
            if (!HasEscapedWithHorse && TargetHorse != null && TargetHorse.IsBeingStolen)
            {
                TargetHorse.SetStolenBy(null);
            }
        }
    }
}
