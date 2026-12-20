using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class GhostAttackAnimationDriver : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GhostAIController _ghostAI;
    [SerializeField] private Animator _animator;

    [Header("Attack animation")]
    [SerializeField] private string _attackTrigger = "Attack";
    [SerializeField] private string _attackStateName = "attack1";
    [Min(0.1f)] [SerializeField] private float _attackRange = 1.6f;
    [Min(0.1f)] [SerializeField] private float _attackCooldown = 1.5f;
    [SerializeField] private bool _requirePlayerVisible = true;
    [Min(0f)] [SerializeField] private float _damageDelay = 0.6f;
    [Min(0f)] [SerializeField] private float _attackCrossFade = 0.08f;
    [Range(0f, 1f)] [SerializeField] private float _closeRangeVisibilityGrace = 0.9f;

    [Header("Optional proximity fallback")]
    [SerializeField] private bool _useProximityDeathFallback = false;
    [Min(0.1f)] [SerializeField] private float _proximityDeathRange = 0.55f;

    [Header("Kill Camera")]
    [SerializeField] private bool _useKillCamera = true;
    [Min(0f)] [SerializeField] private float _cameraTransitionDuration = 0.8f;
    [Min(0f)] [SerializeField] private float _killCameraHoldDuration = 1.2f;
    [SerializeField] private Vector3 _killCameraLookOffset = new Vector3(0f, 1.4f, 0f);
    [SerializeField] private bool _freezeGhostDuringKillCamera = true;

    [Header("Lost Player - Despawn")]
    [Min(0f)] [SerializeField] private float _despawnDelay = 3f;

    private NavMeshAgent _agent;
    private int _triggerHash, _stateHash;
    private bool _hasTrigger, _hasState;
    private bool _attackActive, _deathRequested, _deathCompleted, _despawnRequested;
    private bool _hasSeenPlayer, _lostSightTimerRunning;
    private bool _agentLocked, _agentWasStopped, _rootMotionChanged, _animatorFrozen;
    private float _attackEndTime, _nextAttackTime, _lostSightTime;
    private bool _rootMotionBeforeAttack;
    private float _animatorSpeedBeforeFreeze;
    private PlayerCharacter _attackTarget;
    private Coroutine _killCameraRoutine;

    private void Awake()
    {
        if (_ghostAI == null) _ghostAI = GetComponent<GhostAIController>();
        if (_animator == null) _animator = GetComponentInChildren<Animator>(true);
        if (_ghostAI == null)
        {
            Debug.LogError("GhostAttackAnimationDriver requires GhostAIController on the same GameObject.", this);
            enabled = false;
            return;
        }

        _agent = _ghostAI.NavMeshAgent;
        CacheAttackAnimation();
    }

    private void OnEnable()
    {
        RestoreAnimator();
        RestoreRootMotion();
        _attackActive = _deathRequested = _deathCompleted = _despawnRequested = false;
        _hasSeenPlayer = _lostSightTimerRunning = _agentLocked = false;
        _attackTarget = null;
        _killCameraRoutine = null;
        _attackEndTime = _nextAttackTime = _lostSightTime = 0f;
    }

    private void OnDisable()
    {
        if (!_deathCompleted)
        {
            RestoreAnimator();
            RestoreRootMotion();
            UnlockAgent();
        }
        _killCameraRoutine = null;
    }

    private void Update()
    {
        if (_ghostAI == null || _deathRequested || _despawnRequested) return;

        PlayerCharacter target = _ghostAI.Target;
        if (target == null) { CancelAttack(); return; }

        bool canSee = _ghostAI.SightPerception != null && _ghostAI.SightPerception.CanSeePlayer;
        if (UpdateLostSight(canSee)) return;

        float distance = PlanarDistance(transform.position, target.transform.position);
        if (_attackActive)
        {
            if (target != _attackTarget || target.IsHiding || distance > _attackRange * 1.5f)
                CancelAttack();
            else if (Time.time >= _attackEndTime)
                StartDeathSequence(target);
            return;
        }

        if (target.IsHiding || distance > _attackRange || Time.time < _nextAttackTime) return;
        if (_requirePlayerVisible && !canSee && distance > _attackRange * _closeRangeVisibilityGrace) return;

        bool canPlay = _animator != null && _animator.isActiveAndEnabled && (_hasState || _hasTrigger);
        bool canFallback = _useProximityDeathFallback && distance <= _proximityDeathRange;
        if (canPlay || canFallback) BeginAttack(target, canPlay);
    }

    private void CacheAttackAnimation()
    {
        if (_animator == null)
        {
            Debug.LogWarning("Animator not found. Attack animation cannot play.", this);
            return;
        }

        _triggerHash = Animator.StringToHash(_attackTrigger);
        foreach (AnimatorControllerParameter p in _animator.parameters)
            if (p.nameHash == _triggerHash && p.type == AnimatorControllerParameterType.Trigger)
            { _hasTrigger = true; break; }

        string path = string.IsNullOrWhiteSpace(_attackStateName) ? "" :
            (_attackStateName.Contains(".") ? _attackStateName : $"Base Layer.{_attackStateName}");
        if (path.Length > 0)
        {
            _stateHash = Animator.StringToHash(path);
            _hasState = _animator.HasState(0, _stateHash);
        }
        if (!_hasTrigger) Debug.LogWarning($"Animator has no Trigger named '{_attackTrigger}'.", _animator);
        if (!_hasState && path.Length > 0) Debug.LogWarning($"Animator does not contain state '{path}'.", _animator);
    }

    private bool UpdateLostSight(bool canSee)
    {
        if (_attackActive)
        {
            if (canSee) _hasSeenPlayer = true;
            _lostSightTimerRunning = false;
            return false;
        }
        if (canSee)
        {
            _hasSeenPlayer = true;
            _lostSightTimerRunning = false;
            return false;
        }
        if (!_hasSeenPlayer) return false;
        if (!_lostSightTimerRunning) { _lostSightTimerRunning = true; _lostSightTime = Time.time; }
        if (Time.time - _lostSightTime < _despawnDelay) return false;

        _despawnRequested = true;
        CancelAttack();
        _ghostAI.Despawn();
        return true;
    }

    private void BeginAttack(PlayerCharacter target, bool playAnimation)
    {
        LockAgent();
        LockRootMotion(); // Keeps attack animation from moving the Ghost into the Player.
        if (playAnimation) PlayAttackAnimation();
        _attackTarget = target;
        _attackActive = true;
        _attackEndTime = Time.time + Mathf.Max(0.1f, _damageDelay);
        _nextAttackTime = Time.time + _attackCooldown;
        _lostSightTimerRunning = false;
    }

    private void PlayAttackAnimation()
    {
        if (_animator == null || !_animator.isActiveAndEnabled) return;
        if (_hasTrigger) { _animator.ResetTrigger(_triggerHash); _animator.SetTrigger(_triggerHash); }
        if (_hasState)
        {
            _animator.CrossFadeInFixedTime(_stateHash, _attackCrossFade, 0, 0f);
            if (_hasTrigger) _animator.ResetTrigger(_triggerHash);
        }
    }

    private void StartDeathSequence(PlayerCharacter target)
    {
        _attackActive = false;
        _attackTarget = null;
        _deathRequested = true;
        if (_killCameraRoutine == null) _killCameraRoutine = StartCoroutine(KillCameraThenDeath(target));
    }

    private IEnumerator KillCameraThenDeath(PlayerCharacter target)
    {
        LockAgent();
        if (_freezeGhostDuringKillCamera) FreezeAnimator();

        CameraManager camera = target != null ? target.Camera : null;
        if (_useKillCamera && camera != null)
        {
            camera.SetCameraInputEnabled(false);
            Vector2 start = camera.GetPanTiltValues();
            Vector2 end = camera.GetPanTiltAnglesTowards(transform.position + _killCameraLookOffset);
            float duration = Mathf.Max(0f, _cameraTransitionDuration), elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                t *= t * (3f - 2f * t);
                float pan = camera.PanAxisWraps ? Mathf.LerpAngle(start.x, end.x, t) : Mathf.Lerp(start.x, end.x, t);
                camera.SetPanTiltValues(pan, Mathf.Lerp(start.y, end.y, t));
                yield return null;
            }
            camera.SetPanTiltValues(end.x, end.y);
            if (_killCameraHoldDuration > 0f) yield return new WaitForSecondsRealtime(_killCameraHoldDuration);
        }
        else if (_useKillCamera)
            Debug.LogWarning("Kill Camera is enabled, but PlayerCharacter.Camera is not assigned.", this);

        _deathCompleted = true;
        _killCameraRoutine = null;
        if (target != null) target.Death();
    }

    private void LockAgent()
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
        if (!_agentLocked) { _agentWasStopped = _agent.isStopped; _agentLocked = true; }
        _agent.isStopped = true;
        _agent.velocity = Vector3.zero;
    }

    private void UnlockAgent()
    {
        if (_agentLocked && _agent != null && _agent.enabled && _agent.isOnNavMesh)
            _agent.isStopped = _agentWasStopped;
        _agentLocked = false;
    }

    private void LockRootMotion()
    {
        if (_animator == null || _rootMotionChanged) return;
        _rootMotionBeforeAttack = _animator.applyRootMotion;
        _animator.applyRootMotion = false;
        _rootMotionChanged = true;
    }

    private void RestoreRootMotion()
    {
        if (_rootMotionChanged && _animator != null) _animator.applyRootMotion = _rootMotionBeforeAttack;
        _rootMotionChanged = false;
    }

    private void FreezeAnimator()
    {
        if (_animator == null || !_animator.isActiveAndEnabled || _animatorFrozen) return;
        _animatorSpeedBeforeFreeze = _animator.speed;
        _animator.speed = 0f;
        _animatorFrozen = true;
    }

    private void RestoreAnimator()
    {
        if (_animatorFrozen && _animator != null) _animator.speed = _animatorSpeedBeforeFreeze;
        _animatorFrozen = false;
    }

    private void CancelAttack()
    {
        _attackActive = false;
        _attackTarget = null;
        RestoreAnimator();
        RestoreRootMotion();
        UnlockAgent();
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
