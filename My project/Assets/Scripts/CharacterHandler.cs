using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Enemies;

[RequireComponent(typeof(CharacterController))]
public class CharacterHandler : MonoBehaviour
{
    [SerializeField] Transform cameraTransform;
    [SerializeField] Transform characterModel;
    [SerializeField] Animator animator;

    [SerializeField] InputActionReference moveAction;
    [SerializeField] InputActionReference jumpAction;
    [SerializeField] InputActionReference attackAction;

    [Header("Movement")]
    [SerializeField, Min(0.1f)] float moveSpeed = 6f;
    [SerializeField, Min(0.1f)] float acceleration = 25f;
    [SerializeField, Min(0.1f)] float turnSpeed = 720f;
    [SerializeField, Range(0f, 1f)] float airControl = 0.6f;

    [Header("Jump stats")]
    [SerializeField, Min(0.1f)] float jumpHeight = 2f;
    [SerializeField, Min(0.1f)] float gravity = 25f;
    [SerializeField, Min(0f)] float coyoteTime = 0.15f;
    [SerializeField, Min(0f)] float jumpBufferTime = 0.15f;
    [SerializeField, Min(1f)] float terminalFallSpeed = 40f;
    [SerializeField, Min(0.01f)] float jumpStartDuration = 0.15f;
    [SerializeField, Min(0.01f)] float jumpToFallDuration = 0.12f;
    [SerializeField, Min(0.01f)] float landingDuration = 0.2f;
    [SerializeField, Min(0.01f)] float playerHitDuration = 0.45f;
    [SerializeField, Min(0f)] float animationBlendTime = 0.08f;

    [Header("Death")]
    [SerializeField] string gameOverScene = "GameOver";
    [SerializeField, Min(0.1f)] float deathAnimationTimeout = 5f;

    [Header("Attack")]
    [SerializeField, Min(0.1f)] float attack1Duration = 0.65f;
    [SerializeField, Min(0.1f)] float attack2Duration = 0.8f;
    [SerializeField, Range(0f, 1f)] float comboWindowStart = 0.25f;
    [SerializeField, Min(0.1f)] float attackRadius = 1f;
    [SerializeField, Min(1)] int attack1Damage = 25;
    [SerializeField, Min(1)] int attack2Damage = 40;

    [SerializeField, Range(0.01f, 0.99f)] float attack1HitTime = 0.45f;
    [SerializeField, Range(0.01f, 0.99f)] float attack2HitTime = 0.5f;

    [SerializeField] Transform attackPoint;
    [SerializeField] LayerMask enemyMask;
    [SerializeField] LayerMask coinMask = 1;

    [Header("Environment mask")]
    [SerializeField] LayerMask attackObstructionMask;



    CharacterController controller;

    InputAction moveInput;
    InputAction jumpInput;
    InputAction attackInput;

    Vector3 horizontalVelocity;

    float verticalVelocity;
    float lastGroundedTime = float.NegativeInfinity;
    float lastJumpPressedTime = float.NegativeInfinity;

    bool jumpConsumed;
    bool grounded;
    bool dead;
    bool comboQueued;
    bool attackDamageApplied;

    float hitTimer;
    float landingTimer;
    float attackTimer;

    int attackStep;

    readonly HashSet<EnemyHandler> hitEnemies = new HashSet<EnemyHandler>();

    enum AirPhase
    {
        None,
        Jump,
        JumpLoop,
        JumpToFall,
        FallLoop
    }

    AirPhase airPhase;

    float airPhaseTimer;
    string currentAnimation;

    public bool IsDead => dead;
    public bool IsHit => hitTimer > 0f;
    public bool IsAttacking => attackStep != 0;

    void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (!characterModel)
        {
            characterModel = transform;
        }

        if (!animator)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (!cameraTransform && Camera.main)
        {
            cameraTransform = Camera.main.transform;
        }

        if (!moveAction || moveAction.action == null || !jumpAction || jumpAction.action == null || !attackAction || attackAction.action == null)
        {
            Debug.LogError("Assign Move, Jump, and Attack actions.", this);

            enabled = false;
            return;
        }

        moveInput = moveAction.action.Clone();
        jumpInput = jumpAction.action.Clone();
        attackInput = attackAction.action.Clone();

        if (animator)
        {
            animator.applyRootMotion = false;
        }

        if (!attackPoint)
        {
            Debug.LogWarning("Assign an Attack Point to enable attack damage.", this);
        }

        Cursor.lockState = CursorLockMode.Locked;
    }

    void OnEnable()
    {
        moveInput?.Enable();
        jumpInput?.Enable();
        attackInput?.Enable();
    }

    void OnDisable()
    {
        moveInput?.Disable();
        jumpInput?.Disable();
        attackInput?.Disable();

        horizontalVelocity = Vector3.zero;

        lastGroundedTime = float.NegativeInfinity;
        lastJumpPressedTime = float.NegativeInfinity;

        hitTimer = 0f;
        landingTimer = 0f;

        CancelAttack();

        airPhase = AirPhase.None;
        currentAnimation = null;
    }

    void OnDestroy()
    {
        moveInput?.Dispose();
        jumpInput?.Dispose();
        attackInput?.Dispose();
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (dt <= 0f)
        {
            return;
        }

        hitTimer = Mathf.Max(0f, hitTimer - dt);
        landingTimer = Mathf.Max(0f, landingTimer - dt);

        grounded = controller.isGrounded && verticalVelocity <= 0f;

        bool groundedBeforeMove = grounded;

        if (grounded)
        {
            lastGroundedTime = Time.time;
            jumpConsumed = false;
            verticalVelocity = -2f;
        }

        bool jumpedThisFrame = false;

        if (!dead && !IsHit)
        {
            if (jumpInput.WasPressedThisFrame())
            {
                lastJumpPressedTime = Time.time;
            }

            UpdateAttack(dt);

            bool bufferedJump = Time.time - lastJumpPressedTime <= jumpBufferTime;

            bool canJump = !jumpConsumed && Time.time - lastGroundedTime <= coyoteTime;

            if (bufferedJump && canJump && !IsAttacking)
            {
                verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);

                jumpConsumed = true;
                jumpedThisFrame = true;
                grounded = false;
                landingTimer = 0f;

                lastGroundedTime = float.NegativeInfinity;
                lastJumpPressedTime = float.NegativeInfinity;

                SetAirPhase(AirPhase.Jump);
            }
        }

        bool controlLocked = dead || IsHit || IsAttacking;

        Vector2 input = controlLocked ? Vector2.zero : Vector2.ClampMagnitude(moveInput.ReadValue<Vector2>(), 1f);

        Vector3 direction = GetMovementDirection(input);

        if (controlLocked)
        {
            horizontalVelocity = Vector3.zero;
        }
        else
        {
            float control = grounded ? 1f : airControl;

            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, direction * moveSpeed, acceleration * control * dt);
        }

        if (direction.sqrMagnitude > 0.001f)
        {
            characterModel.rotation = Quaternion.RotateTowards(
                characterModel.rotation,
                Quaternion.LookRotation(direction, Vector3.up),
                turnSpeed * dt
            );
        }

        verticalVelocity = Mathf.Max(verticalVelocity - gravity * dt, -terminalFallSpeed);

        CollisionFlags collisions = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt
        );

        if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        grounded = (collisions & CollisionFlags.Below) != 0 && verticalVelocity <= 0f;

        if (grounded)
        {
            if (!groundedBeforeMove || jumpedThisFrame)
            {
                landingTimer = landingDuration;
            }

            lastGroundedTime = Time.time;
            jumpConsumed = false;
            verticalVelocity = -2f;
            airPhase = AirPhase.None;
        }
        else
        {
            landingTimer = 0f;

            CancelAttack();
            UpdateAirPhase(dt);
        }

        UpdateAnimation();
    }

    Vector3 GetMovementDirection(Vector2 input)
    {
        Vector3 forward = cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up) : Vector3.forward;

        if (forward.sqrMagnitude < 0.001f && cameraTransform)
        {
            forward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
        }

        forward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, forward);

        return forward * input.y + right * input.x;
    }

    void SetAirPhase(AirPhase phase)
    {
        airPhase = phase;
        airPhaseTimer = 0f;
    }

    void UpdateAirPhase(float dt)
    {
        airPhaseTimer += dt;

        switch (airPhase)
        {
            case AirPhase.None:
                SetAirPhase(AirPhase.FallLoop);
                break;

            case AirPhase.Jump:
                if (verticalVelocity <= 0f)
                {
                    SetAirPhase(AirPhase.JumpToFall);
                }
                else if (airPhaseTimer >= jumpStartDuration)
                {
                    SetAirPhase(AirPhase.JumpLoop);
                }
                break;

            case AirPhase.JumpLoop:
                if (verticalVelocity <= 0f)
                {
                    SetAirPhase(AirPhase.JumpToFall);
                }
                break;

            case AirPhase.JumpToFall:
                if (airPhaseTimer >= jumpToFallDuration)
                {
                    SetAirPhase(AirPhase.FallLoop);
                }
                break;
        }
    }

    void UpdateAttack(float dt)
    {
        bool pressed = attackInput.WasPressedThisFrame();

        if (!grounded)
        {
            CancelAttack();
            return;
        }

        if (!IsAttacking)
        {
            if (pressed)
            {
                StartAttack(1);
            }

            return;
        }

        attackTimer += dt;

        if (attackStep == 1 && pressed && attackTimer >= attack1Duration * comboWindowStart && attackTimer < attack1Duration)
        {
            comboQueued = true;
        }

        float duration = attackStep == 1 ? attack1Duration : attack2Duration;
        float hitTime = attackStep == 1 ? attack1HitTime : attack2HitTime;

        if (!attackDamageApplied && attackTimer >= duration * hitTime)
        {
            attackDamageApplied = true;
            ApplyAttackDamage();
        }

        if (attackTimer >= duration)
        {
            if (attackStep == 1 && comboQueued)
            {
                StartAttack(2);
            }
            else
            {
                CancelAttack();
            }
        }
    }

    void StartAttack(int step)
    {
        attackStep = step;
        attackTimer = 0f;

        comboQueued = false;
        attackDamageApplied = false;

        hitEnemies.Clear();

        landingTimer = 0f;
        lastJumpPressedTime = float.NegativeInfinity;
    }

    void CancelAttack()
    {
        attackStep = 0;
        attackTimer = 0f;

        comboQueued = false;
        attackDamageApplied = false;

        hitEnemies.Clear();
    }

    void ApplyAttackDamage()
    {
        if (dead || IsHit || !IsAttacking || !attackPoint)
        {
            return;
        }

        int damage = attackStep == 1 ? attack1Damage : attack2Damage;

        Collider[] hits = Physics.OverlapSphere(
            attackPoint.position,
            attackRadius,
            enemyMask | coinMask,
            QueryTriggerInteraction.Collide
        );

        Vector3 origin = controller.bounds.center;

        foreach (Collider hit in hits)
        {
            int layer = 1 << hit.gameObject.layer;
            CoinHandler coin = (coinMask.value & layer) != 0 ? hit.GetComponentInParent<CoinHandler>() : null;
            EnemyHandler enemy = (enemyMask.value & layer) != 0 ? hit.GetComponentInParent<EnemyHandler>() : null;

            if (!coin && (!enemy || hitEnemies.Contains(enemy)))
            {
                continue;
            }

            Vector3 target = hit.ClosestPoint(origin);

            if (Physics.Linecast(origin, target, attackObstructionMask, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            if (coin)
            {
                coin.Collect();
                continue;
            }

            hitEnemies.Add(enemy);
            enemy.TakeDamage(damage);
        }
    }

    void UpdateAnimation()
    {
        if (dead)
        {
            PlayAnimation("Death");
            return;
        }

        if (IsHit)
        {
            PlayAnimation("PlayerHit");
            return;
        }

        if (IsAttacking)
        {
            PlayAnimation(attackStep == 1 ? "Attack1" : "Attack2");
            return;
        }

        if (!grounded)
        {
            switch (airPhase)
            {
                case AirPhase.Jump:
                    PlayAnimation("Jump");
                    break;

                case AirPhase.JumpLoop:
                    PlayAnimation("JumpLoop");
                    break;

                case AirPhase.JumpToFall:
                    PlayAnimation("JumpToFallTransition");
                    break;

                default:
                    PlayAnimation("FallLoop");
                    break;
            }

            return;
        }

        if (landingTimer > 0f)
        {
            PlayAnimation("Landing");
            return;
        }

        PlayAnimation(horizontalVelocity.sqrMagnitude > 0.01f ? "Run" : "Idle");
    }

    void PlayAnimation(string stateName, bool restart = false)
    {
        if (!animator)
        {
            return;
        }

        if (!restart && currentAnimation == stateName)
        {
            return;
        }

        string fullStateName = "Base Layer." + stateName;

        animator.CrossFadeInFixedTime(fullStateName, animationBlendTime, 0, 0f);

        currentAnimation = stateName;
    }

    public void TakeHit()
    {
        if (dead)
        {
            return;
        }

        CancelAttack();

        landingTimer = 0f;
        hitTimer = playerHitDuration;

        horizontalVelocity = Vector3.zero;
        lastJumpPressedTime = float.NegativeInfinity;

        PlayAnimation("PlayerHit", true);
    }

    public void Die()
    {
        if (dead)
        {
            return;
        }

        dead = true;

        CancelAttack();

        hitTimer = 0f;
        landingTimer = 0f;

        horizontalVelocity = Vector3.zero;
        lastJumpPressedTime = float.NegativeInfinity;

        StartCoroutine(Death());
    }

    IEnumerator Death()
    {
        int deathState = Animator.StringToHash("Base Layer.Death");

        if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController &&
            animator.HasState(0, deathState))
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PlayAnimation("Death", true);

            float deadline = Time.unscaledTime + deathAnimationTimeout;

            while (Time.unscaledTime < deadline)
            {
                yield return null;

                if (!animator || !animator.isActiveAndEnabled)
                {
                    break;
                }

                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

                if (info.fullPathHash == deathState && info.normalizedTime >= 1f)
                {
                    break;
                }
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        if (!attackPoint)
        {
            return;
        }

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRadius);
    }
}