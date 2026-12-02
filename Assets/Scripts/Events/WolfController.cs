using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Horse;
using HorseFarm.Audio;

namespace HorseFarm.Events
{
    public class WolfController : MonoBehaviour
    {
        public HorseController TargetHorse { get; private set; }
        public int AttacksCompleted { get; private set; }
        public bool HasFinishedAssault => AttacksCompleted >= MaxAttacksBeforeRetreat;

        private const int MaxAttacksBeforeRetreat = 3;
        private const float AttackRange = 2.35f;
        private const float AttackCooldownDuration = 3.2f;

        private Animator _animator;
        private bool _hasAttackParam;
        private Transform _baseJoint;
        private Transform _rootJoint;
        private Transform _ikRootJoint;
        private Transform _hipJoint;

        private Vector3 _baseBindLocalPos;
        private Vector3 _rootBindLocalPos;
        private Vector3 _ikRootBindLocalPos;
        private Vector3 _hipBindLocalPos;
        private float _hipMinLocalY = 0.48f;

        private Vector3 _fallbackTargetPos;
        private Vector3 _fleeTargetPos;
        private float _baseSpeed = 3.2f;
        private float _trustPenaltyPerBite = 12f;
        private float _panicDuration = 90f;

        private bool _isFleeing;
        private float _flinchTimer;
        private float _fleeLifetime;
        private float _attackCooldown;
        private float _attackLungeTimer;
        private float _retargetTimer;

        // Smooth parabolic jump over pasture fences
        private bool _isJumpingFence;
        private float _jumpElapsed;
        private float _jumpDuration = 0.62f;
        private float _jumpPeakHeight = 1.55f;
        private float _jumpArcY;
        private float _jumpCooldown;

        private static readonly int HashFlinch = Animator.StringToHash("Flinch");
        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashAttack = Animator.StringToHash("Attack");

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                CheckAnimatorParameters();
            }
            CacheRootJoints();
        }

        private void CheckAnimatorParameters()
        {
            _hasAttackParam = false;
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            foreach (var p in _animator.parameters)
            {
                if (p.nameHash == HashAttack)
                {
                    _hasAttackParam = true;
                    break;
                }
            }
        }

        private void CacheRootJoints()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            foreach (Transform t in all)
            {
                if (t.name == "base_joint")
                {
                    _baseJoint = t;
                    _baseBindLocalPos = t.localPosition;
                }
                else if (t.name == "root_joint")
                {
                    _rootJoint = t;
                    _rootBindLocalPos = t.localPosition;
                }
                else if (t.name == "IK_root_joint")
                {
                    _ikRootJoint = t;
                    _ikRootBindLocalPos = t.localPosition;
                }
                else if (t.name == "spine_C0_hip_joint")
                {
                    _hipJoint = t;
                    _hipBindLocalPos = t.localPosition;
                    _hipMinLocalY = Mathf.Max(0.48f, _hipBindLocalPos.y * 0.72f);
                }
            }
        }

        public void Setup(HorseController targetHorse, Vector3 fallbackBarnPos, float moveSpeed, float trustPenalty = 20f, float panicDurationSec = 90f)
        {
            TargetHorse = targetHorse;
            _fallbackTargetPos = new Vector3(fallbackBarnPos.x, 0f, fallbackBarnPos.z);
            _baseSpeed = Mathf.Max(3.0f, moveSpeed);
            _trustPenaltyPerBite = Mathf.Max(8f, trustPenalty * 0.6f);
            _panicDuration = panicDurationSec;
            _isFleeing = false;
            AttacksCompleted = 0;
            _attackCooldown = 0f;
            _attackLungeTimer = 0f;
            _isJumpingFence = false;
            _jumpArcY = 0f;

            // Ensure strictly grounded on spawn
            Vector3 p = transform.position;
            p.y = 0f;
            transform.position = p;

            if (TargetHorse == null)
                AcquireNearestHorseTarget();

            Vector3 initialGoal = GetCurrentHuntPoint();
            Vector3 dir = initialGoal - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir.normalized);

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                CheckAnimatorParameters();
                _animator.SetFloat(HashSpeed, _baseSpeed);
                _animator.speed = Mathf.Clamp(_baseSpeed / 3.0f, 0.95f, 1.5f);
            }
        }

        public void SetFleeing(Vector3 awayPosition)
        {
            _isFleeing = true;
            _fleeTargetPos = new Vector3(awayPosition.x, 0f, awayPosition.z);
            _baseSpeed = 8.5f;
            _flinchTimer = 0f;
            _fleeLifetime = 0f;
        }

        private void Update()
        {
            // Keep running away autonomously after DangerEventManager releases ActiveWolf
            if (_isFleeing)
            {
                _fleeLifetime += Time.deltaTime;
                TickWolf(Time.deltaTime);
                if (_fleeLifetime > 12f)
                    Destroy(gameObject);
            }
        }

        public void TriggerFlinch()
        {
            _flinchTimer = 0.55f;
            _attackCooldown = Mathf.Max(_attackCooldown, 1.2f);
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.speed = 1.15f;
                _animator.SetTrigger(HashFlinch);
            }
        }

        public Vector3 GetCurrentHuntPoint()
        {
            if (TargetHorse != null && TargetHorse.Data != null && TargetHorse.gameObject != null)
            {
                Vector3 hp = TargetHorse.transform.position;
                return new Vector3(hp.x, 0f, hp.z);
            }
            return _fallbackTargetPos;
        }

        private void AcquireNearestHorseTarget()
        {
            if (GameManager.Instance == null || GameManager.Instance.SpawnedHorses.Count == 0)
            {
                TargetHorse = null;
                return;
            }

            HorseController best = null;
            float bestDistSq = float.MaxValue;
            Vector3 myPos = transform.position;

            for (int i = 0; i < GameManager.Instance.SpawnedHorses.Count; i++)
            {
                HorseController h = GameManager.Instance.SpawnedHorses[i];
                if (h == null || h.Data == null || h.gameObject == null) continue;
                // Prefer unridden horses, fall back to any horse if all are ridden
                Vector3 diff = h.transform.position - myPos;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude + (h.IsRidden ? 400f : 0f);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = h;
                }
            }

            TargetHorse = best;
        }

        public void TickWolf(float deltaTime)
        {
            if (_jumpCooldown > 0f) _jumpCooldown -= deltaTime;
            if (_attackCooldown > 0f) _attackCooldown -= deltaTime;
            UpdateJumpArc(deltaTime);

            if (_flinchTimer > 0f)
            {
                _flinchTimer -= deltaTime;
                Vector3 backDir = -transform.forward;
                backDir.y = 0f;
                if (backDir.sqrMagnitude > 0.001f)
                {
                    Vector3 p = transform.position + backDir.normalized * (1.2f * deltaTime);
                    p.y = _jumpArcY;
                    transform.position = p;
                }
                EnforceFlatRotationAndGround();
                return;
            }

            if (_isFleeing)
            {
                MoveHorizontallyToward(_fleeTargetPos, _baseSpeed, deltaTime, true);
                Vector2 curXZ = new Vector2(transform.position.x, transform.position.z);
                Vector2 tgtXZ = new Vector2(_fleeTargetPos.x, _fleeTargetPos.z);
                if (Vector2.Distance(curXZ, tgtXZ) < 2.8f)
                {
                    Destroy(gameObject);
                }
                return;
            }

            // Actively hunt and attack horses (never wander randomly!)
            _retargetTimer -= deltaTime;
            if (TargetHorse == null || TargetHorse.Data == null || TargetHorse.gameObject == null || _retargetTimer <= 0f)
            {
                AcquireNearestHorseTarget();
                _retargetTimer = 1.5f;
            }

            if (_attackLungeTimer > 0f)
            {
                _attackLungeTimer -= deltaTime;
                Vector3 goal = GetCurrentHuntPoint();
                Vector3 toGoal = goal - transform.position;
                toGoal.y = 0f;
                if (toGoal.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toGoal.normalized), deltaTime * 14f);
                }
                EnforceFlatRotationAndGround();
                return;
            }

            Vector3 huntTarget = GetCurrentHuntPoint();
            float distToTarget = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(huntTarget.x, huntTarget.z)
            );

            // If we have a live horse target and are within bite range, attack it!
            if (TargetHorse != null && TargetHorse.Data != null && distToTarget <= AttackRange)
            {
                Vector3 faceDir = huntTarget - transform.position;
                faceDir.y = 0f;
                if (faceDir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(faceDir.normalized);

                if (_attackCooldown <= 0f)
                {
                    PerformHorseAttack(TargetHorse);
                }
                EnforceFlatRotationAndGround();
                return;
            }

            // Ramp chase speed inside paddock/hunt range so wolf genuinely catches fleeing horses
            float effectiveSpeed = distToTarget < 18f
                ? Mathf.Max(_baseSpeed * 1.52f, 5.15f)
                : Mathf.Max(_baseSpeed * 1.1f, 3.5f);

            MoveHorizontallyToward(huntTarget, effectiveSpeed, deltaTime, true);
        }

        private void PerformHorseAttack(HorseController victim)
        {
            AttacksCompleted++;
            _attackCooldown = AttackCooldownDuration;
            _attackLungeTimer = 0.42f;

            if (_animator != null && _animator.runtimeAnimatorController != null && _hasAttackParam)
            {
                _animator.speed = 1.25f;
                _animator.SetTrigger(HashAttack);
            }

            AudioManager.Instance?.PlayWolfHowl();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.ApplyWolfHorseAttack(victim, _trustPenaltyPerBite, _panicDuration);
            }

            // Pick a target again soon (may switch to another nearby horse if available)
            _retargetTimer = 0.4f;
        }

        private void MoveHorizontallyToward(Vector3 target, float moveSpeed, float deltaTime, bool jumpOverFences)
        {
            Vector3 pos = transform.position;
            Vector3 flatTarget = new Vector3(target.x, 0f, target.z);
            Vector3 dir = flatTarget - new Vector3(pos.x, 0f, pos.z);
            dir.y = 0f;

            if (dir.sqrMagnitude > 0.02f)
            {
                Vector3 normDir = dir.normalized;
                if (jumpOverFences && !_isJumpingFence && _jumpCooldown <= 0f && IsFenceAhead(pos, normDir, 1.45f))
                {
                    StartFenceJump();
                }

                Quaternion targetRot = Quaternion.LookRotation(normDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, deltaTime * 10f);

                float stepSpeed = _isJumpingFence ? Mathf.Max(moveSpeed, 5.4f) : moveSpeed;
                Vector3 nextFlat = Vector3.MoveTowards(new Vector3(pos.x, 0f, pos.z), flatTarget, stepSpeed * deltaTime);
                transform.position = new Vector3(nextFlat.x, _jumpArcY, nextFlat.z);
            }
            else
            {
                transform.position = new Vector3(pos.x, _jumpArcY, pos.z);
            }

            EnforceFlatRotationAndGround();

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(HashSpeed, moveSpeed);
                _animator.speed = Mathf.Clamp(moveSpeed / 3.2f, 0.95f, 1.7f);
            }
        }

        private void StartFenceJump()
        {
            _isJumpingFence = true;
            _jumpElapsed = 0f;
            _jumpCooldown = 1.15f;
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
            Vector3 origin = new Vector3(pos.x, 0.65f, pos.z);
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

        private void EnforceFlatRotationAndGround()
        {
            Vector3 euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, euler.y, 0f);

            Vector3 p = transform.position;
            float targetY = Mathf.Max(0f, _jumpArcY);
            if (!Mathf.Approximately(p.y, targetY))
                transform.position = new Vector3(p.x, targetY, p.z);
        }

        private void LateUpdate()
        {
            // Strictly lock Wolf rig root bones so animations (Running, Cower, Attack) NEVER sink the wolf underground or slide/stutter!
            if (_baseJoint != null)
            {
                _baseJoint.localPosition = _baseBindLocalPos;
            }
            if (_rootJoint != null)
            {
                Vector3 lp = _rootJoint.localPosition;
                _rootJoint.localPosition = new Vector3(_rootBindLocalPos.x, Mathf.Max(_rootBindLocalPos.y, lp.y), _rootBindLocalPos.z);
            }
            if (_ikRootJoint != null)
            {
                Vector3 lp = _ikRootJoint.localPosition;
                _ikRootJoint.localPosition = new Vector3(_ikRootBindLocalPos.x, Mathf.Max(_ikRootBindLocalPos.y, lp.y), _ikRootBindLocalPos.z);
            }
            if (_hipJoint != null)
            {
                Vector3 lp = _hipJoint.localPosition;
                if (lp.y < _hipMinLocalY)
                {
                    _hipJoint.localPosition = new Vector3(lp.x, _hipMinLocalY, lp.z);
                }
            }

            EnforceFlatRotationAndGround();
        }
    }
}
