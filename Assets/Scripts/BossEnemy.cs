using UnityEngine;
using System.Collections;
using UnityEngine.AI;

public class BossEnemy : MonoBehaviour
{
    private enum State {Idle, Patrol, Wait, Chase, Return, Attack, HeavyAttack, Panic, Death}
    private State currentState = State.Idle;

    [Header("Stats")]
    public int maxHealth = 200;
    private int currentHealth;
    private bool hasPanicked = false;

    [Header("Route")]
    public Transform[] waypoints;
    private int currentIndex = 0;

    [Header("Movement")]
    public float moveSpeed = 3f;
    public float chaseSpeed = 4.5f;
    public float returnSpeed = 2.5f;
    public float arrivalRadius = 0.15f;
    public float stopChaseDistance = 2.2f;
    public float hurtReturnSpeed = 6f;
    private float activeReturnSpeed;

    [Header("Wait")]
    public float waitTime = 2f;
    private float waitTimer = 0f;

    [Header("Detection")]
    public float detectionRadius = 6f;
    public float loseRadius = 10f;
    public LayerMask playerLayer;
    public float roomDetectionRadius = 12f;
    public PolygonCollider2D bossConfiner;

    [Header("Basic Attack")]
    public int basicAttackDamage = 10;
    public float basicAttackRange = 2f;
    public float basicAttackCooldown = 3f;
    private float basicAttackTimer = 0f;

    [Header("Heavy Attack")]
    public int heavyAttackDamage = 30;
    public float heavyAttackCooldown = 10f;
    public float heavyAttackAirTime = 2f;
    public float heavyAttackHitRadius = 3f;
    private float heavyAttackTimer = 0f;

    [Header("Panic")]
    public float panicDuration = 10f;
    public int panicTouchDamage = 10;
    private float panicTimer = 0f;

    [Header("Damage")]
    public int damageAmount = 1;

    [Header("Wall Detection")]
    public float detectionDistance = 0.5f;
    public LayerMask wallLayer;

    [Header("Internal Components")]
    private Vector2 originPosition;
    private Transform playerTarget;
    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Animator animator;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();

        originPosition = transform.position;
        currentHealth = maxHealth;
        activeReturnSpeed = returnSpeed;
    }

    void FixedUpdate()
    {
        if (currentState == State.Death) return;

        if (basicAttackTimer > 0f) basicAttackTimer -= Time.fixedDeltaTime;
        if (heavyAttackTimer > 0f) heavyAttackTimer -= Time.fixedDeltaTime;

        CheckForPlayer();

        switch (currentState)
        {
            case State.Idle: TickIdle(); break;
            case State.Patrol: TickPatrol(); break;
            case State.Wait: TickWait(); break;
            case State.Chase: TickChase(); break;
            case State.Return: TickReturn(); break;
            case State.Panic: TickPanic(); break;
        }

        UpdateAnimations();
    }

    void CheckForPlayer()
    {
        if (
            currentState == State.Chase || currentState == State.Idle || currentState == State.Attack ||
            currentState == State.HeavyAttack || currentState == State.Panic || currentState == State.Death
        ) return;

        Collider2D hit = Physics2D.OverlapCircle(transform.position, detectionRadius, playerLayer);
        if (hit != null)
        {
            playerTarget = hit.transform;
            currentState = State.Chase;
        }
    }

    void TickIdle()
    {
        rb.linearVelocity = Vector2.zero;

        Collider2D hit = Physics2D.OverlapCircle(transform.position, roomDetectionRadius, playerLayer);
        if (hit != null)
        {
            if (LevelManager.Instance != null)
            {
                if (bossConfiner != null) LevelManager.Instance.SetCameraConfiner(bossConfiner);
                LevelManager.Instance.SetCameraZoom(LevelManager.Instance.bossCameraSize);
            }

            currentState = State.Patrol;
        }
    }

    void TickPatrol()
    {
        if (waypoints == null || waypoints.Length == 0) return;

        MoveTowards(waypoints[currentIndex].position, moveSpeed);

        float dist = Vector2.Distance(transform.position, waypoints[currentIndex].position);
        if (dist < arrivalRadius)
        {
            currentIndex = (currentIndex + 1) % waypoints.Length;
            rb.linearVelocity = Vector2.zero;
            waitTimer = waitTime;
            currentState = State.Wait;
        }
    }

    void TickWait()
    {
        rb.linearVelocity = Vector2.zero;

        waitTimer -= Time.fixedDeltaTime;
        if (waitTimer <= 0f) currentState = State.Patrol;
    }

    void TickChase()
    {
        if (playerTarget == null)
        {
            activeReturnSpeed = returnSpeed;
            currentState = State.Return;
            return;
        }

        float dist = Vector2.Distance(transform.position, playerTarget.position);
        if (dist > loseRadius)
        {
            playerTarget = null;
            activeReturnSpeed = returnSpeed;
            currentState = State.Return;
            return;
        }

        if (heavyAttackTimer <= 0)
        {
            StartCoroutine(PerformHeavyAttack());
            return;
        }

        if (dist <= basicAttackRange && basicAttackTimer <= 0)
        {
            StartCoroutine(PerformBasicAttack());
            return;
        }

        if (dist <= stopChaseDistance)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        MoveTowards(playerTarget.position, chaseSpeed);
    }

    void TickReturn()
    {
        float dist = Vector2.Distance(transform.position, originPosition);
        if (dist < 0.1f)
        {
            rb.linearVelocity = Vector2.zero;
            waitTimer = waitTime;
            currentState = State.Wait;
            return;
        }

        MoveTowards(originPosition, activeReturnSpeed);
    }

    void TickPanic()
    {
        if (waypoints == null || waypoints.Length == 0) return;

        MoveTowards(waypoints[currentIndex].position, chaseSpeed);

        float dist = Vector2.Distance(transform.position, waypoints[currentIndex].position);
        if (dist < arrivalRadius)
        {
            currentIndex = Random.Range(0, waypoints.Length);
        }

        panicTimer -= Time.fixedDeltaTime;
        if (panicTimer <= 0f)
        {
            moveSpeed += 1f;
            chaseSpeed += 1f;
            returnSpeed += 1f;
            waitTime -= 0.5f;
            activeReturnSpeed = returnSpeed;
            currentState = State.Return;
        }
    }

    IEnumerator PerformBasicAttack()
    {
        currentState = State.Attack;

        rb.linearVelocity = Vector2.zero;
        basicAttackTimer = basicAttackCooldown;

        if (playerTarget != null)
            sr.flipX = playerTarget.position.x > transform.position.x;

        animator.SetTrigger("Attack");

        yield return new WaitForSeconds(0.4f);

        if (playerTarget != null && Vector2.Distance(transform.position, playerTarget.position) <= basicAttackRange + 0.5f)
        {
            var dmg = playerTarget.GetComponent<HealthSystem>();
            if (dmg != null) dmg.TakeDamage(basicAttackDamage);
        }

        yield return new WaitForSeconds(0.5f);

        if (currentState != State.Death && currentState != State.Panic) currentState = State.Chase;
    }

    IEnumerator PerformHeavyAttack()
    {
        currentState = State.HeavyAttack;

        rb.linearVelocity = Vector2.zero;
        heavyAttackTimer = heavyAttackCooldown;

        animator.SetTrigger("HeavyAttack");

        Collider2D bossCol = GetComponent<Collider2D>();
        if (bossCol != null) bossCol.enabled = false;

        Vector2 startPos = transform.position;
        Vector2 targetPos = playerTarget != null ? (Vector2)playerTarget.position : startPos;

        float elapsed = 0f;
        while (elapsed < heavyAttackAirTime)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / heavyAttackAirTime;
            transform.position = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }

        transform.position = targetPos;
        animator.SetTrigger("HeavyLand");

        yield return new WaitForSeconds(0.2f);

        if (bossCol != null) bossCol.enabled = true;

        Collider2D hit = Physics2D.OverlapCircle(transform.position, heavyAttackHitRadius, playerLayer);
        if (hit != null)
        {
            var dmg = hit.GetComponent<HealthSystem>();
            if (dmg != null) dmg.TakeDamage(heavyAttackDamage);
        }

        yield return new WaitForSeconds(0.6f);

        if (currentState != State.Death && currentState != State.Panic) currentState = State.Chase;
    }

    public void TakeDamage(int amount)
    {
        if (currentState == State.Death) return;

        currentHealth -= amount;

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        if (currentHealth <= 50 && !hasPanicked)
        {
            hasPanicked = true;
            StopAllCoroutines();
            panicTimer = panicDuration;
            currentState = State.Panic;

            return;
        }

        if (currentState == State.Chase)
        {
            activeReturnSpeed = hurtReturnSpeed;
            currentState = State.Return;
        }
    }

    void Die()
    {
        StopAllCoroutines();

        currentState = State.Death;
        rb.linearVelocity = Vector2.zero;

        animator.SetTrigger("Death");

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        RestoreCameraAfterBossDeath(); // devuelve la camara y el confiner al estado normal cuando muere el jefe

        // Aquí se puede llamar el método de abrir la puerta
    }

    void RestoreCameraAfterBossDeath() // Llama a LevelManager para regresar al encuadre normal del nivel
    {
        if (LevelManager.Instance != null)
            LevelManager.Instance.ResetCameraToDefault();
    }

    void UpdateAnimations()
    {
        bool isMoving = rb.linearVelocity.sqrMagnitude > 0.01f;
        animator.SetBool("IsMoving", isMoving);

        if (isMoving)
        {
            Vector2 dir = rb.linearVelocity.normalized;
            animator.SetFloat("MoveX", dir.x);
            animator.SetFloat("MoveY", dir.y);
        }
    }

    void MoveTowards(Vector2 target, float speed)
    {
        Vector2 dir = (target - (Vector2)transform.position).normalized;
        rb.linearVelocity = dir * speed;

        if (dir.x > 0.01f) sr.flipX = true;
        if (dir.x < -0.01f) sr.flipX = false;
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (currentState == State.Death) return;
        if (!other.CompareTag("Player")) return;

        var dmg = other.GetComponent<HealthSystem>();
        if (dmg != null)
        {
            int dmgToDeal = (currentState == State.Panic) ? panicTouchDamage : damageAmount;
            dmg.TakeDamage(dmgToDeal);
        }
    }

    bool IsWallNear()
    {
        Vector2 facingDirection = sr.flipX ? Vector2.right : Vector2.left;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, facingDirection, detectionDistance, wallLayer);

        Debug.DrawRay(transform.position, facingDirection * detectionDistance, hit.collider != null ? Color.green : Color.red);

        return hit.collider != null;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, loseRadius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, roomDetectionRadius);

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, basicAttackRange);
    }
}