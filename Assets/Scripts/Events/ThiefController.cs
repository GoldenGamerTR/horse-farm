using UnityEngine;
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

        private Animator _animator;
        private LineRenderer _rope;
        private float _speed = 3.4f;
        private float _flinchTimer;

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
            EscapePosition = escapePos;
            _speed = Mathf.Max(2.8f, moveSpeed);
            State = ThiefState.ApproachingHorse;
            HasEscapedWithHorse = false;

            if (targetHorse != null)
            {
                Vector3 dir = targetHorse.transform.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
        }

        public void TriggerFlinch()
        {
            _flinchTimer = 0.65f;
            // Temporarily drops the horse when startled by a scream
            if (TargetHorse != null && TargetHorse.IsBeingStolen)
            {
                TargetHorse.SetStolenBy(null);
            }
            if (_rope != null) _rope.enabled = false;
        }

        public void SetFleeing(Vector3 awayPosition)
        {
            State = ThiefState.Fleeing;
            EscapePosition = awayPosition;
            _speed = 7.5f;
            _flinchTimer = 0f;
            if (TargetHorse != null)
            {
                TargetHorse.SetStolenBy(null);
            }
            if (_rope != null) _rope.enabled = false;
        }

        public void TickThief(float deltaTime)
        {
            if (_flinchTimer > 0f)
            {
                _flinchTimer -= deltaTime;
                transform.position -= transform.forward * (1.4f * deltaTime);
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    _animator.SetFloat(HashSpeed, 0f);
                }
                return;
            }

            if (State == ThiefState.ApproachingHorse)
            {
                if (TargetHorse == null)
                {
                    SetFleeing(EscapePosition);
                    return;
                }

                Vector3 horsePos = TargetHorse.transform.position;
                MoveToward(horsePos, _speed, deltaTime);

                if (Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z),
                                     new Vector3(horsePos.x, 0f, horsePos.z)) < 2.2f)
                {
                    State = ThiefState.StealingHorse;
                    TargetHorse.SetStolenBy(transform);
                    if (_rope != null) _rope.enabled = true;
                }
            }
            else if (State == ThiefState.StealingHorse)
            {
                if (TargetHorse == null)
                {
                    SetFleeing(EscapePosition);
                    return;
                }

                if (!TargetHorse.IsBeingStolen)
                    TargetHorse.SetStolenBy(transform);

                // Slightly slower while pulling a resisting horse so player has time to intercept
                MoveToward(EscapePosition, _speed * 0.78f, deltaTime);

                if (_rope != null && _rope.enabled)
                {
                    _rope.SetPosition(0, transform.position + Vector3.up * 1.1f);
                    _rope.SetPosition(1, TargetHorse.transform.position + Vector3.up * 1.35f + TargetHorse.transform.forward * 0.6f);
                }

                if (Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z),
                                     new Vector3(EscapePosition.x, 0f, EscapePosition.z)) < 3.0f)
                {
                    HasEscapedWithHorse = true;
                    TargetHorse.SetStolenBy(null);
                    if (_rope != null) _rope.enabled = false;
                }
            }
            else if (State == ThiefState.Fleeing)
            {
                MoveToward(EscapePosition, _speed, deltaTime);
                if (Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z),
                                     new Vector3(EscapePosition.x, 0f, EscapePosition.z)) < 3.0f)
                {
                    Destroy(gameObject);
                }
            }
        }

        private void MoveToward(Vector3 target, float spd, float deltaTime)
        {
            Vector3 pos = transform.position;
            target.y = pos.y;
            Vector3 dir = target - pos;
            dir.y = 0f;

            if (dir.sqrMagnitude > 0.02f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), deltaTime * 8f);
                transform.position = Vector3.MoveTowards(pos, target, spd * deltaTime);
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(HashSpeed, spd);
                _animator.speed = Mathf.Clamp(spd / 3.8f, 0.85f, 1.55f);
            }
        }

        private void OnDestroy()
        {
            if (TargetHorse != null && TargetHorse.IsBeingStolen)
            {
                TargetHorse.SetStolenBy(null);
            }
        }
    }
}
