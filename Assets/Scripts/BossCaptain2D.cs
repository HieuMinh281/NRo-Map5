using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class BossCaptain2D : MonoBehaviour, IDamageable2D, IStunnable2D
{
    private enum CaptainState
    {
        Idle,
        Chase,
        Attack,
        Dash,
        CastBlast,
        Transforming,
        Hurt,
        Stunned,
        Dead
    }

    private class SpriteSet
    {
        public Sprite[] idle;
        public Sprite[] move;
        public Sprite[] punch;
        public Sprite[] kick;
        public Sprite[] upper;
        public Sprite[] cast;
        public Sprite[] hurt;
        public Sprite[] dizzy;
    }

    [SerializeField] private string bossName = "TIỂU ĐỘI TRƯỞNG ZARBON";
    [SerializeField] private int maxHealth = 1800;
    [SerializeField] private int attackDamage = 22;
    [SerializeField] private int blastDamage = 26;
    [SerializeField] private float moveSpeed = 3.1f;
    [SerializeField] private float aggroRange = 10.5f;
    [SerializeField] private float leashRange = 14.0f;
    [SerializeField] private float attackRange = 1.45f;
    [SerializeField] private float attackCooldown = 1.0f;
    [SerializeField] private float dashSpeed = 12.0f;
    [SerializeField] private float dashDuration = 0.22f;
    [SerializeField] private float dashCooldownMin = 3.2f;
    [SerializeField] private float dashCooldownMax = 5.0f;
    [SerializeField] private float blastCooldownMin = 3.5f;
    [SerializeField] private float blastCooldownMax = 5.2f;
    [SerializeField] private float form2Threshold = 0.50f;
    [SerializeField] private float form2ScaleMultiplier = 1.24f;

    private const float CaptainPpu = 96f;
    private static readonly Vector2 CaptainPivot = new Vector2(0.5f, 12f / 96f);
    private static readonly Color TitleColor = new Color(0.28f, 0.92f, 1f, 1f);
    private static readonly Color Form2TitleColor = new Color(0.32f, 1f, 0.62f, 1f);

    private SpriteRenderer spriteRenderer;
    private Collider2D captainCollider;
    private SpriteRenderer mapBoundsRenderer;

    private SpriteSet baseSet;
    private SpriteSet form2Set;
    private SpriteSet activeSet;
    private Sprite[] swingFxFrames;
    private Sprite[] shockwaveFrames;
    private Sprite[] explosionFrames;
    private Sprite blastSprite;

    private SpriteRenderer auraRenderer;
    private SpriteRenderer stunRenderer;
    private Sprite[] stunIconFrames;

    private Vector3 spawnPosition;
    private Vector3 baseScale;
    private Vector3 baseHealthBarScale;
    private float minWorldX;
    private float maxWorldX;

    private int currentHealth;
    private CaptainState state = CaptainState.Idle;
    private bool IsAttacking => state == CaptainState.Attack || state == CaptainState.CastBlast;
    private float facingDirection = -1f;
    private float nextAttackTime;
    private float nextDashTime;
    private float nextBlastTime;
    private bool fanVolley;
    private float hurtUntil;
    private float stunnedUntil;
    private float animTimer;
    private bool isDashEvading;
    private bool isFormTwo;
    private Coroutine actionRoutine;

    private readonly GameObject[] ghostPool = new GameObject[4];
    private readonly SpriteRenderer[] ghostRenderers = new SpriteRenderer[4];
    private readonly float[] ghostTimers = new float[4];
    private const float GhostLifetime = 0.18f;

    private Transform playerTransform;
    private PlayerHealth2D playerHealth;

    private GameObject healthBarCanvas;
    private Text titleText;
    private Text healthText;
    private Image healthFill;

    public bool IsDead => state == CaptainState.Dead;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public Transform TargetTransform => transform;

    private void OnValidate()
    {
        if (!Application.isPlaying)
            RefreshPreviewSprite();
    }

    public void RefreshPreviewSprite()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null)
            return;
        sr.sortingOrder = 5;
        sr.flipX = true;
        Sprite preview = SpriteLoader2D.LoadSprite("Bosses/CaptainZarbon/idle_0", CaptainPpu, CaptainPivot, false);
        if (preview != null)
            sr.sprite = preview;
    }

    private void Awake()
    {
        baseScale = transform.localScale;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sortingOrder = 5;

        captainCollider = GetComponent<Collider2D>();
        if (captainCollider == null)
        {
            BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.46f, 0.68f);
            box.offset = new Vector2(0f, 0.34f);
            captainCollider = box;
        }
        captainCollider.isTrigger = true;

        LoadSprites();
        CreateAuraRenderer();
        CreateGhostPool();
    }

    private void LoadSprites()
    {
        baseSet = LoadSpriteSet("Bosses/CaptainZarbon");
        form2Set = LoadSpriteSet("Bosses/ZarbonForm2");
        activeSet = baseSet;

        swingFxFrames = SpriteLoader2D.LoadSequence("CombatFX/wind", 3, 64f, new Vector2(0.5f, 0.5f), false);
        shockwaveFrames = SpriteLoader2D.LoadSequence("Bosses/FriezaFX/shockwave", 3, 96f, new Vector2(0.5f, 0.5f), false);
        explosionFrames = SpriteLoader2D.LoadSequence("Bosses/FriezaFX/explosion", 4, 96f, new Vector2(0.5f, 0.5f), false);
        blastSprite = SpriteLoader2D.LoadSprite("Bosses/CaptainZarbon/elegant_blast", 48f, new Vector2(0.5f, 0.5f), false);
        if (blastSprite == null)
            blastSprite = SpriteLoader2D.LoadSprite("Skills/zarbon_ki_yellow_0", 48f, new Vector2(0.5f, 0.5f), false);
        if (baseSet.move.Length == 0)
        {
            Sprite step = SpriteLoader2D.LoadSprite("Bosses/CaptainZarbon/move_0", CaptainPpu, CaptainPivot, false);
            if (step != null) baseSet.move = new[] { step };
        }

        if (activeSet.idle.Length > 0 && spriteRenderer != null)
            spriteRenderer.sprite = activeSet.idle[0];
    }

    private static SpriteSet LoadSpriteSet(string dir)
    {
        return new SpriteSet
        {
            idle = SpriteLoader2D.LoadSequence($"{dir}/idle", 2, CaptainPpu, CaptainPivot, false),
            move = SpriteLoader2D.LoadSequence($"{dir}/move", 2, CaptainPpu, CaptainPivot, false),
            punch = SpriteLoader2D.LoadSequence($"{dir}/punch", 3, CaptainPpu, CaptainPivot, false),
            kick = SpriteLoader2D.LoadSequence($"{dir}/kick", 3, CaptainPpu, CaptainPivot, false),
            upper = SpriteLoader2D.LoadSequence($"{dir}/upper", 3, CaptainPpu, CaptainPivot, false),
            cast = SpriteLoader2D.LoadSequence($"{dir}/cast", 2, CaptainPpu, CaptainPivot, false),
            hurt = SpriteLoader2D.LoadSequence($"{dir}/hurt", 2, CaptainPpu, CaptainPivot, false),
            dizzy = SpriteLoader2D.LoadSequence($"{dir}/stun", 2, CaptainPpu, CaptainPivot, false)
        };
    }

    private void CreateAuraRenderer()
    {
        GameObject auraObj = new GameObject("ZarbonMonsterAura");
        auraObj.transform.SetParent(transform, false);
        auraObj.transform.localPosition = Vector3.zero;
        auraObj.transform.localScale = Vector3.one * 1.1f;
        auraRenderer = auraObj.AddComponent<SpriteRenderer>();
        auraRenderer.sortingOrder = 4;
        auraObj.SetActive(false);
    }

    private void CreateGhostPool()
    {
        for (int i = 0; i < ghostPool.Length; i++)
        {
            GameObject g = new GameObject($"CaptainDashGhost_{i}");
            if (transform.parent != null)
                g.transform.SetParent(transform.parent, false);
            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 4;
            g.SetActive(false);
            ghostPool[i] = g;
            ghostRenderers[i] = sr;
            ghostTimers[i] = 0f;
        }
    }

    private void Start()
    {
        MapColliderFromCsv activeMap = FindAnyObjectByType<MapColliderFromCsv>();
        if (activeMap != null)
            mapBoundsRenderer = activeMap.GetComponent<SpriteRenderer>();
        if (mapBoundsRenderer == null)
        {
            GameObject mapObj = GameObject.Find("Map5_Full") ?? GameObject.Find("Map0_Full");
            if (mapObj != null)
                mapBoundsRenderer = mapObj.GetComponent<SpriteRenderer>();
        }

        SnapToGround();
        spawnPosition = transform.position;
        minWorldX = spawnPosition.x - leashRange;
        maxWorldX = spawnPosition.x + leashRange;
        if (mapBoundsRenderer != null)
        {
            minWorldX = Mathf.Max(minWorldX, mapBoundsRenderer.bounds.min.x + 1.1f);
            maxWorldX = Mathf.Min(maxWorldX, mapBoundsRenderer.bounds.max.x - 1.1f);
        }

        SetFacing(-1f);
        currentHealth = maxHealth;
        nextDashTime = Time.time + 1.8f;
        nextBlastTime = Time.time + 2.5f;

        UIHelper2D.CreateWorldHealthBar(transform, bossName, new Vector3(0f, 0.96f, 0f), 0.74f,
            out healthBarCanvas, out healthText, out healthFill, TitleColor);
        if (healthBarCanvas != null)
        {
            baseHealthBarScale = healthBarCanvas.transform.localScale;
            Transform nameT = healthBarCanvas.transform.Find("UnitName");
            if (nameT != null)
                titleText = nameT.GetComponent<Text>();
        }
        RefreshHealthUI();

        stunIconFrames = SpriteLoader2D.LoadSequence("Skills/stun", 2, 90f, new Vector2(0.5f, 0.5f), false);
        GameObject stunObj = new GameObject("CaptainStunStars");
        stunObj.transform.SetParent(transform, false);
        stunObj.transform.localPosition = new Vector3(0f, 0.74f, 0f);
        stunObj.transform.localScale = Vector3.one * 0.55f;
        stunRenderer = stunObj.AddComponent<SpriteRenderer>();
        stunRenderer.sortingOrder = 18;
        stunObj.SetActive(false);

        FindPlayer();
    }

    private void SnapToGround()
    {
        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position + Vector3.up * 5f, Vector2.down, 24f);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger)
                continue;
            transform.position = new Vector3(transform.position.x, hit.point.y + 0.02f, transform.position.z);
            break;
        }
    }

    private void FindPlayer()
    {
        PlayerHealth2D ph = PlayerHealth2D.FindPlayer();
        if (ph != null)
        {
            playerHealth = ph;
            playerTransform = ph.transform;
        }
    }

    private void Update()
    {
        UpdateGhosts();
        UpdateAura();

        if (state == CaptainState.Dead)
            return;

        if (playerTransform == null)
            FindPlayer();

        if (state == CaptainState.Stunned)
        {
            if (Time.time >= stunnedUntil)
            {
                if (stunRenderer != null)
                    stunRenderer.gameObject.SetActive(false);
                state = CaptainState.Idle;
            }
            else
            {
                if (stunRenderer != null && stunIconFrames != null && stunIconFrames.Length > 0)
                    stunRenderer.sprite = stunIconFrames[Mathf.FloorToInt(Time.time * 10f) % stunIconFrames.Length];
                TickFrames(activeSet.dizzy, 6f);
                return;
            }
        }

        if (state == CaptainState.Hurt)
        {
            if (Time.time >= hurtUntil)
                state = Time.time < stunnedUntil ? CaptainState.Stunned : CaptainState.Chase;
            TickFrames(activeSet.hurt, 9f);
            return;
        }

        if (IsAttacking || state == CaptainState.Dash || state == CaptainState.Transforming)
            return;

        UpdateCombatAI();
    }

    private ThroneAura.Style AuraStyle => isFormTwo ? ThroneAura.Style.Azure : ThroneAura.Style.Jade;

    private void UpdateAura()
    {
        ThroneAura.Show(auraRenderer, AuraStyle,
            state != CaptainState.Dead && state != CaptainState.Stunned,
            state == CaptainState.Transforming || state == CaptainState.CastBlast);
    }

    private void UpdateCombatAI()
    {
        bool hasTarget = playerTransform != null && playerHealth != null && !playerHealth.IsDead;
        float dist = hasTarget ? Vector2.Distance(transform.position, playerTransform.position) : float.MaxValue;
        bool targetInTerritory = hasTarget &&
                                 playerTransform.position.x >= minWorldX - 1.5f &&
                                 playerTransform.position.x <= maxWorldX + 1.5f &&
                                 dist <= aggroRange;

        if (!targetInTerritory)
        {
            PlayerStatusHUD2D.HideBossBar();
            float homeDx = spawnPosition.x - transform.position.x;
            if (Mathf.Abs(homeDx) > 0.2f)
            {
                float dir = Mathf.Sign(homeDx);
                SetFacing(dir);
                MoveX(dir * moveSpeed * 0.85f);
                TickFrames(activeSet.idle, 4f);
            }
            else
            {
                SetFacing(-1f);
                TickFrames(activeSet.idle, 2.8f);
            }
            return;
        }

        PlayerStatusHUD2D.ShowBossBar(isFormTwo ? "ZARBON CUỒNG NỘ (MÀN 5)" : "ZARBON (ĐIỆN NGAI VÀNG)",
            currentHealth, maxHealth);
        state = CaptainState.Chase;
        float dx = playerTransform.position.x - transform.position.x;
        float absDx = Mathf.Abs(dx);
        float absDy = Mathf.Abs(playerTransform.position.y - transform.position.y);

        if (absDx > 0.05f)
            SetFacing(Mathf.Sign(dx));

        float activeRange = isFormTwo ? attackRange * 1.15f : attackRange;

        if (absDx >= activeRange * 1.6f && absDx <= 10.0f && absDy <= 3.2f && Time.time >= nextBlastTime)
        {
            BeginAction(CastElegantBlastRoutine());
            return;
        }

        if (absDx > activeRange * 1.4f && absDx <= 7.8f && Time.time >= nextDashTime)
        {
            BeginAction(DashAttackRoutine(Mathf.Sign(dx)));
            return;
        }

        if (absDx <= activeRange && absDy <= 1.55f)
        {
            if (Time.time >= nextAttackTime)
                BeginAction(AttackComboRoutine(playerTransform.position.y - transform.position.y > 0.45f));
            else
                TickFrames(activeSet.idle, 3.5f);
        }
        else if (absDx > activeRange * 0.75f)
        {
            float spd = isFormTwo ? moveSpeed * 1.2f : moveSpeed;
            MoveX(Mathf.Sign(dx) * spd);
            TickFrames(activeSet.idle, 5f);
        }
        else
        {
            TickFrames(activeSet.idle, 3.5f);
        }
    }

    private void BeginAction(IEnumerator routine)
    {
        if (actionRoutine != null)
            StopCoroutine(actionRoutine);
        actionRoutine = StartCoroutine(routine);
    }

    private IEnumerator TransformForm2Routine()
    {
        state = CaptainState.Transforming;
        isDashEvading = false;
        isFormTwo = true;

        FloatingText2D.Spawn(transform.position + Vector3.up * 1.8f, "HÌNH THÁI 2 — QUÁI VẬT ZARBON!!",
            Form2TitleColor, 24, 1.4f);

        StartCoroutine(PlayShockwaveBurst(transform.position + Vector3.up * 0.7f, new Color(0.28f, 1f, 0.72f, 0.95f), 2.4f));

        Vector3 startScale = transform.localScale;
        Vector3 targetScale = baseScale * form2ScaleMultiplier;
        float duration = 0.62f;
        float t = 0f;
        bool swapped = false;

        while (t < duration)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / duration);
            if (!swapped && p >= 0.45f)
            {
                swapped = true;
                if (form2Set != null && form2Set.idle.Length > 0)
                    activeSet = form2Set;
                SetSpriteArrayFrame(activeSet.upper, 1);
                if (titleText != null)
                {
                    titleText.text = "ZARBON QUÁI VẬT (FORM 2)";
                    titleText.color = Form2TitleColor;
                }
            }

            Vector3 cur = Vector3.Lerp(startScale, targetScale, Mathf.SmoothStep(0f, 1f, p));
            transform.localScale = cur;
            if (healthBarCanvas != null)
                healthBarCanvas.transform.localScale = baseHealthBarScale * (baseScale.x / Mathf.Max(0.1f, cur.x));
            yield return null;
        }

        transform.localScale = targetScale;
        if (healthBarCanvas != null)
            healthBarCanvas.transform.localScale = baseHealthBarScale * (baseScale.x / Mathf.Max(0.1f, targetScale.x));

        StartCoroutine(PlayShockwaveBurst(transform.position + Vector3.up * 0.7f, new Color(0.45f, 1f, 0.85f, 0.95f), 3.0f));
        nextBlastTime = Time.time + 0.5f;
        fanVolley = true;

        if (state == CaptainState.Transforming)
            state = CaptainState.Chase;
        actionRoutine = null;
    }

    private IEnumerator CastElegantBlastRoutine()
    {
        state = CaptainState.CastBlast;
        float cdScale = isFormTwo ? 0.75f : 1f;
        nextBlastTime = Time.time + Random.Range(blastCooldownMin, blastCooldownMax) * cdScale;

        bool fan = fanVolley;
        fanVolley = !fanVolley;
        int shots = fan ? 1 : isFormTwo ? 2 : 1;
        for (int s = 0; s < shots; s++)
        {
            if (state != CaptainState.CastBlast)
                yield break;

            if (playerTransform != null)
                SetFacing(Mathf.Sign(playerTransform.position.x - transform.position.x));

            SetSpriteArrayFrame(activeSet.cast, 0);
            if (s == 0)
            {
                FloatingText2D.Spawn(transform.position + Vector3.up * 1.6f,
                    fan ? "MƯA SAO BĂNG!" : isFormTwo ? "CUỒNG NỘ BẠO PHÁT!!" : "CẦU NĂNG LƯỢNG!",
                    ThroneAura.Tint(AuraStyle), 20, 0.7f);
            }

            yield return new WaitForSeconds(fan ? 0.55f : isFormTwo ? 0.18f : 0.28f);
            if (state != CaptainState.CastBlast)
                yield break;

            SetSpriteArrayFrame(activeSet.cast, 1);

            float scaleFactor = isFormTwo ? form2ScaleMultiplier : 1f;
            Vector3 origin = transform.position + new Vector3(facingDirection * 0.75f * scaleFactor, 0.85f * scaleFactor, 0f);
            Vector3 targetPos = playerTransform != null
                ? playerTransform.position + Vector3.up * 0.55f
                : origin + Vector3.right * (facingDirection * 8f);
            Vector3 dir = (targetPos - origin).normalized;
            if (dir.sqrMagnitude < 0.01f)
                dir = Vector3.right * facingDirection;

            int spread = fan ? (isFormTwo ? 2 : 1) : 0;
            int damage = Mathf.RoundToInt(blastDamage * (fan ? 0.8f : isFormTwo ? 1.2f : 1f));
            for (int i = -spread; i <= spread; i++)
            {
                var orb = new GameObject(fan ? "ZarbonStarVolley" : "ZarbonElegantBlast");
                orb.transform.position = origin;
                orb.transform.localScale = Vector3.one * (fan ? 1.15f : isFormTwo ? 1.55f : 1.25f);
                var sr = orb.AddComponent<SpriteRenderer>();
                sr.sprite = blastSprite != null ? blastSprite : UIHelper2D.GetWhiteSprite();
                sr.sortingOrder = 15;
                sr.color = ThroneAura.Tint(AuraStyle);
                Destroy(orb, 2f);
                StartCoroutine(FlyBlastRoutine(orb, Quaternion.Euler(0, 0, i * 18f) * dir, damage));
            }

            if (s < shots - 1)
                yield return new WaitForSeconds(0.16f);
        }

        yield return new WaitForSeconds(0.16f);
        if (state == CaptainState.CastBlast)
            state = CaptainState.Chase;
        actionRoutine = null;
    }

    private IEnumerator FlyBlastRoutine(GameObject orb, Vector3 dir, int damage)
    {
        float life = 0f;
        float speed = isFormTwo ? 11.0f : 9.5f;
        while (orb != null && life < 1.8f)
        {
            life += Time.deltaTime;
            orb.transform.position += dir * (speed * Time.deltaTime);

            if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
            {
                float d = Vector2.Distance(orb.transform.position, playerTransform.position + Vector3.up * 0.5f);
                if (d <= 0.8f)
                {
                    playerHealth.TakeDamage(damage);
                    StartCoroutine(PlayExplosionBurst(orb.transform.position, new Color(0.35f, 1f, 0.78f, 0.95f), 1.3f));
                    break;
                }
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(orb.transform.position, 0.25f);
            bool hitSolid = false;
            foreach (Collider2D col in hits)
            {
                if (col != null && !col.isTrigger)
                {
                    hitSolid = true;
                    break;
                }
            }
            if (hitSolid)
            {
                StartCoroutine(PlayExplosionBurst(orb.transform.position, new Color(0.35f, 1f, 0.78f, 0.95f), 1.1f));
                break;
            }

            yield return null;
        }
        if (orb != null)
            Destroy(orb);
    }

    private IEnumerator DashAttackRoutine(float dir)
    {
        state = CaptainState.Dash;
        isDashEvading = false;
        ScheduleNextDashCooldown();

        FloatingText2D.Spawn(transform.position + Vector3.up * 1.55f, "LƯỚT CÔNG!",
            isFormTwo ? Form2TitleColor : TitleColor, 19, 0.55f);

        yield return RunDashMotion(dir, dashDuration, true);
        if (state != CaptainState.Dash) yield break;

        // Finish braking before starting a combo, then check the target again.
        SetSpriteArrayFrame(activeSet.idle, 0);
        yield return new WaitForSeconds(0.12f);

        if (state == CaptainState.Dash && playerTransform != null && playerHealth != null && !playerHealth.IsDead)
        {
            float dx = playerTransform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
                SetFacing(Mathf.Sign(dx));

            float reach = (isFormTwo ? attackRange * 1.15f : attackRange) + 0.55f;
            float dy = playerTransform.position.y - transform.position.y;
            if (Time.time >= nextAttackTime && Mathf.Abs(dx) <= reach && Mathf.Abs(dy) <= 1.55f)
            {
                yield return AttackComboRoutine(dy > 0.45f);
                yield break;
            }
        }

        if (state == CaptainState.Dash)
            state = CaptainState.Chase;
        actionRoutine = null;
    }

    private IEnumerator DashEvadeRoutine(float awayDir)
    {
        state = CaptainState.Dash;
        isDashEvading = true;
        ScheduleNextDashCooldown();

        float testX = transform.position.x + awayDir * 2.2f;
        if (testX < minWorldX || testX > maxWorldX)
            awayDir = -awayDir;

        FloatingText2D.Spawn(transform.position + Vector3.up * 1.55f, "LƯỚT NÉ!",
            new Color(0.65f, 0.96f, 1f, 1f), 19, 0.55f);

        yield return RunDashMotion(awayDir, dashDuration * 0.9f, false);

        isDashEvading = false;
        if (playerTransform != null)
        {
            float dx = playerTransform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
                SetFacing(Mathf.Sign(dx));
        }

        if (state == CaptainState.Dash)
            state = CaptainState.Chase;
        actionRoutine = null;
    }

    private IEnumerator RunDashMotion(float dir, float duration, bool stopAtMeleeRange)
    {
        SetFacing(dir);
        float elapsed = 0f;
        float ghostTimer = 0f;

        while (elapsed < duration && state == CaptainState.Dash)
        {
            elapsed += Time.deltaTime;
            // The original dash sequence ends on a fully extended punch.
            SetSpriteArrayFrame(activeSet.move, elapsed < duration * 0.55f ? 0 : 1);
            ghostTimer -= Time.deltaTime;
            if (ghostTimer <= 0f)
            {
                SpawnGhost();
                ghostTimer = 0.045f;
            }

            MoveX(dir * dashSpeed);

            if (stopAtMeleeRange && playerTransform != null &&
                Mathf.Abs(playerTransform.position.x - transform.position.x) <= attackRange * 0.9f)
                break;

            yield return null;
        }
    }

    private IEnumerator AttackComboRoutine(bool preferUppercut)
    {
        state = CaptainState.Attack;
        nextAttackTime = Time.time + (isFormTwo ? attackCooldown * 0.78f : attackCooldown);

        Sprite[] comboFrames = ChooseComboFrames(preferUppercut);
        if (comboFrames != null && comboFrames.Length > 0)
        {
            for (int i = 0; i < comboFrames.Length; i++)
            {
                if (state != CaptainState.Attack)
                    yield break;

                if (spriteRenderer != null)
                    spriteRenderer.sprite = comboFrames[i];

                if (i == 1)
                {
                    if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
                    {
                        float reach = (isFormTwo ? attackRange * 1.15f : attackRange) + 0.45f;
                        float dx = Mathf.Abs(playerTransform.position.x - transform.position.x);
                        float dy = Mathf.Abs(playerTransform.position.y - transform.position.y);
                        if (dx <= reach && dy <= 1.7f)
                        {
                            int dmg = isFormTwo ? Mathf.RoundToInt(attackDamage * 1.3f) : attackDamage;
                            playerHealth.TakeDamage(dmg);
                        }
                    }
                    StartCoroutine(PlayAttackSlashFX());
                }

                yield return new WaitForSeconds(isFormTwo ? 0.085f : 0.105f);
            }
        }
        else
        {
            yield return new WaitForSeconds(0.24f);
        }

        if (state == CaptainState.Attack)
            state = CaptainState.Chase;
        actionRoutine = null;
    }

    private Sprite[] ChooseComboFrames(bool preferUppercut)
    {
        if (preferUppercut && activeSet.upper != null && activeSet.upper.Length > 0 && Random.value < 0.7f)
            return activeSet.upper;

        int roll = Random.Range(0, 3);
        if (roll == 0 && activeSet.punch != null && activeSet.punch.Length > 0)
            return activeSet.punch;
        if (roll == 1 && activeSet.kick != null && activeSet.kick.Length > 0)
            return activeSet.kick;
        if (activeSet.upper != null && activeSet.upper.Length > 0)
            return activeSet.upper;
        return activeSet.punch;
    }

    private IEnumerator PlayAttackSlashFX()
    {
        if (swingFxFrames == null || swingFxFrames.Length == 0)
            yield break;

        float scaleFactor = isFormTwo ? form2ScaleMultiplier : 1f;
        GameObject fx = new GameObject("CaptainAttackFX");
        fx.transform.position = transform.position + new Vector3(facingDirection * 0.78f * scaleFactor, 0.75f * scaleFactor, 0f);
        fx.transform.localScale = Vector3.one * (1.45f * scaleFactor);
        SpriteRenderer sr = fx.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 12;
        sr.flipX = facingDirection < 0f;
        sr.color = isFormTwo ? new Color(0.25f, 1f, 0.65f, 0.95f) : new Color(0.35f, 0.92f, 1f, 0.9f);

        for (int i = 0; i < swingFxFrames.Length; i++)
        {
            if (fx == null)
                yield break;
            sr.sprite = swingFxFrames[i];
            yield return new WaitForSeconds(0.045f);
        }
        Destroy(fx);
    }

    private IEnumerator PlayShockwaveBurst(Vector3 center, Color tint, float scale)
    {
        if (shockwaveFrames == null || shockwaveFrames.Length == 0)
            yield break;

        GameObject fx = new GameObject("CaptainShockwaveFX");
        fx.transform.position = center;
        fx.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = fx.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 16;
        sr.color = tint;

        for (int i = 0; i < shockwaveFrames.Length; i++)
        {
            if (fx == null)
                yield break;
            sr.sprite = shockwaveFrames[i];
            yield return new WaitForSeconds(0.065f);
        }
        Destroy(fx);
    }

    private IEnumerator PlayExplosionBurst(Vector3 center, Color tint, float scale)
    {
        if (explosionFrames == null || explosionFrames.Length == 0)
            yield break;

        GameObject fx = new GameObject("CaptainBlastExplosion");
        fx.transform.position = center;
        fx.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = fx.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 17;
        sr.color = tint;

        for (int i = 0; i < explosionFrames.Length; i++)
        {
            if (fx == null)
                yield break;
            sr.sprite = explosionFrames[i];
            yield return new WaitForSeconds(0.055f);
        }
        Destroy(fx);
    }

    public void Stun(float duration)
    {
        if (state == CaptainState.Dead || state == CaptainState.Transforming || duration <= 0f)
            return;

        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
            actionRoutine = null;
        }
        isDashEvading = false;

        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + duration);
        state = CaptainState.Stunned;
        if (stunRenderer != null)
        {
            stunRenderer.gameObject.SetActive(true);
            if (stunIconFrames != null && stunIconFrames.Length > 0)
                stunRenderer.sprite = stunIconFrames[0];
        }
        FloatingText2D.Spawn(transform.position + Vector3.up * 1.75f, "CHOÁNG!",
            new Color(1f, 0.96f, 0.35f, 1f), 22);
    }

    public void TakeDamage(int amount, Vector2 hitDirection)
    {
        if (state == CaptainState.Dead || state == CaptainState.Transforming || amount <= 0)
            return;

        if (isDashEvading)
            return;

        if (!IsAttacking && state != CaptainState.Stunned && Time.time >= nextDashTime && Random.value < 0.6f)
        {
            float awayDir = Mathf.Abs(hitDirection.x) > 0.01f
                ? Mathf.Sign(hitDirection.x)
                : (playerTransform != null ? Mathf.Sign(transform.position.x - playerTransform.position.x) : -facingDirection);
            if (Mathf.Approximately(awayDir, 0f))
                awayDir = 1f;
            BeginAction(DashEvadeRoutine(awayDir));
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);
        RefreshHealthUI();

        FloatingText2D.Spawn(transform.position + Vector3.up * 1.55f, $"-{amount}",
            new Color(1f, 0.92f, 0.25f, 1f), 24);

        if (!IsAttacking && Mathf.Abs(hitDirection.x) > 0.01f)
            MoveX(Mathf.Sign(hitDirection.x) * 0.07f, true);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        if (!isFormTwo && currentHealth <= maxHealth * form2Threshold)
        {
            BeginAction(TransformForm2Routine());
            StartCoroutine(HitFlashRoutine());
            return;
        }

        if (!IsAttacking && state != CaptainState.Stunned)
        {
            if (actionRoutine != null)
            {
                StopCoroutine(actionRoutine);
                actionRoutine = null;
            }
            state = CaptainState.Hurt;
            hurtUntil = Time.time + 0.15f;
        }
        StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        if (spriteRenderer != null)
            spriteRenderer.color = new Color(1f, 0.45f, 0.45f, 1f);
        yield return new WaitForSeconds(0.09f);
        if (spriteRenderer != null)
            spriteRenderer.color = Color.white;
    }

    private void OnDisable()
    {
        PlayerStatusHUD2D.HideBossBar();
    }

    private void Die()
    {
        PlayerStatusHUD2D.HideBossBar();
        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
            actionRoutine = null;
        }
        isDashEvading = false;

        state = CaptainState.Dead;
        stunnedUntil = 0f;
        if (stunRenderer != null)
            stunRenderer.gameObject.SetActive(false);
        if (auraRenderer != null)
            auraRenderer.gameObject.SetActive(false);
        if (captainCollider != null)
            captainCollider.enabled = false;
        if (spriteRenderer != null)
            spriteRenderer.enabled = false;
        if (healthBarCanvas != null)
            healthBarCanvas.SetActive(false);

        int gold = Random.Range(400, 601);
        LootDrop2D.Spawn(transform.position, LootDrop2D.LootType.Gold, gold);
        LootDrop2D.Spawn(transform.position + Vector3.right * 0.3f, LootDrop2D.LootType.SenzuBean, 1);
        FloatingText2D.Spawn(transform.position + Vector3.up * 1.65f, $"HẠ {bossName}!",
            TitleColor, 24, 1.4f);

        PlayerStats2D stats = FindAnyObjectByType<PlayerStats2D>();
        if (stats != null)
            stats.AddPower(220);

    }

    private void ScheduleNextDashCooldown()
    {
        float cdScale = isFormTwo ? 0.78f : 1f;
        nextDashTime = Time.time + Random.Range(dashCooldownMin, dashCooldownMax) * cdScale;
    }

    private void MoveX(float deltaOrSpeed, bool isDirectDelta = false)
    {
        float dx = isDirectDelta ? deltaOrSpeed : deltaOrSpeed * Time.deltaTime;
        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x + dx, minWorldX, maxWorldX);
        transform.position = pos;
    }

    private void SetFacing(float dir)
    {
        facingDirection = dir;
        if (spriteRenderer != null)
            spriteRenderer.flipX = facingDirection < 0f;
    }

    private void TickFrames(Sprite[] seq, float fps)
    {
        if (seq == null || seq.Length == 0 || spriteRenderer == null)
            return;
        animTimer += Time.deltaTime;
        spriteRenderer.sprite = seq[Mathf.FloorToInt(animTimer * fps) % seq.Length];
    }

    private void SetSpriteArrayFrame(Sprite[] seq, int index)
    {
        if (seq == null || seq.Length == 0 || spriteRenderer == null)
            return;
        spriteRenderer.sprite = seq[Mathf.Clamp(index, 0, seq.Length - 1)];
    }

    private void SpawnGhost()
    {
        if (spriteRenderer == null || spriteRenderer.sprite == null)
            return;

        for (int i = 0; i < ghostPool.Length; i++)
        {
            if (ghostPool[i] == null || ghostPool[i].activeSelf)
                continue;
            ghostPool[i].transform.position = transform.position;
            ghostPool[i].transform.localScale = transform.localScale;
            ghostRenderers[i].sprite = spriteRenderer.sprite;
            ghostRenderers[i].flipX = spriteRenderer.flipX;
            ghostRenderers[i].color = isFormTwo
                ? new Color(0.25f, 1f, 0.65f, 0.58f)
                : new Color(0.35f, 0.9f, 1f, 0.55f);
            ghostTimers[i] = GhostLifetime;
            ghostPool[i].SetActive(true);
            return;
        }
    }

    private void UpdateGhosts()
    {
        for (int i = 0; i < ghostPool.Length; i++)
        {
            if (ghostPool[i] == null || !ghostPool[i].activeSelf)
                continue;
            ghostTimers[i] -= Time.deltaTime;
            if (ghostTimers[i] <= 0f)
            {
                ghostPool[i].SetActive(false);
            }
            else
            {
                float a = (ghostTimers[i] / GhostLifetime) * 0.58f;
                Color c = ghostRenderers[i].color;
                ghostRenderers[i].color = new Color(c.r, c.g, c.b, a);
            }
        }
    }

    private void RefreshHealthUI()
    {
        if (healthText != null)
            healthText.text = $"{currentHealth}/{maxHealth}";
        if (healthFill != null)
            healthFill.fillAmount = maxHealth > 0 ? (float)currentHealth / maxHealth : 0f;
    }
}
