using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class BossFrieza2D : MonoBehaviour, IDamageable2D, IStunnable2D
{
    private enum BossState
    {
        Idle,
        Chase,
        Attack,
        Dash,
        CastBeam,
        CastSaucer,
        CastDeathBall,
        CastPillar,
        Transforming,
        Hurt,
        Stunned,
        Dead
    }

    private class SpriteSet
    {
        public Sprite[] idle;
        public Sprite[] move;
        public Sprite[] dash;
        public Sprite[] punch;
        public Sprite[] kick;
        public Sprite[] upper;
        public Sprite[] cast;
        public Sprite[] hurt;
        public Sprite[] dizzy;
    }

    [SerializeField] private string bossName = "ĐẾ VƯƠNG FRIEZA";
    [SerializeField] private int maxHealth = 4500;
    [SerializeField] private int attackDamage = 32;
    [SerializeField] private int deathBeamDamage = 38;
    [SerializeField] private int deathSaucerDamage = 36;
    [SerializeField] private int deathBallDamage = 55;
    [SerializeField] private float moveSpeed = 3.25f;
    [SerializeField] private float aggroRange = 14.5f;
    [SerializeField] private float leashRange = 26.0f;
    [SerializeField] private float attackRange = 1.65f;
    [SerializeField] private float attackCooldown = 0.95f;
    [SerializeField] private float dashSpeed = 13.0f;
    [SerializeField] private float dashDuration = 0.22f;
    [SerializeField] private float dashCooldownMin = 2.6f;
    [SerializeField] private float dashCooldownMax = 4.2f;
    [SerializeField] private float beamCooldownMin = 3.6f;
    [SerializeField] private float beamCooldownMax = 5.4f;
    [SerializeField] private float saucerCooldown = 5.5f;
    [SerializeField] private float deathBallCooldown = 7.5f;
    [SerializeField] private float form2Threshold = 0.75f;
    [SerializeField] private float form2ScaleMultiplier = 1.18f;
    [SerializeField] private float form3Threshold = 0.50f;
    [SerializeField] private float form3ScaleMultiplier = 1.28f;
    [SerializeField] private float goldenThreshold = 0.25f;
    [SerializeField] private float goldenScaleMultiplier = 1.38f;

    private const float BossPpu = 96f;
    private static readonly Vector2 BossPivot = new Vector2(0.5f, 12f / 96f);
    private static readonly Color BossTitleColor = new Color(0.86f, 0.32f, 1f, 1f);
    private static readonly Color Form2TitleColor = new Color(1f, 0.28f, 0.68f, 1f);
    private static readonly Color GoldenTitleColor = new Color(1f, 0.85f, 0.22f, 1f);

    private SpriteRenderer spriteRenderer;
    private Collider2D bossCollider;
    private SpriteRenderer mapBoundsRenderer;

    private SpriteSet form1Set;
    private SpriteSet form2Set;
    private SpriteSet form3Set;
    private SpriteSet goldenSet;
    private SpriteSet activeSet;

    private Sprite[] swingFxFrames;
    private Sprite[] goldSlashFrames;
    private Sprite[] lightningFrames;
    private Sprite[] shockwaveFrames;
    private Sprite[] explosionFrames;
    private Sprite[] saucerFrames;
    private Sprite deathBeamSprite;
    private Sprite[] deathBallFrames;

    private SpriteRenderer auraRenderer;
    private SpriteRenderer lightningRenderer;
    private SpriteRenderer stunRenderer;
    private Sprite[] stunIconFrames;

    private Vector3 spawnPosition;
    private Vector3 baseScale;
    private Vector3 baseHealthBarScale;
    private float minWorldX;
    private float maxWorldX;
    private float minWorldY;
    private float maxWorldY;

    private int currentHealth;
    private BossState state = BossState.Idle;
    private float facingDirection = -1f;
    private float nextAttackTime;
    private float nextDashTime;
    private float nextBeamTime;
    private float nextSaucerTime;
    private float nextDeathBallTime;
    private float nextPillarTime;
    private float nextSparkTime;
    private float hurtUntil;
    private float stunnedUntil;
    private float animTimer;
    private bool isDashEvading;
    private int form = 1;
    private bool isTransformed => form >= 2;
    private bool isGoldenForm => form == 4;
    private string FormTitle => isGoldenForm ? "GOLDEN FRIEZA (FORM 4)" :
        form == 1 ? "ĐẾ VƯƠNG FRIEZA" : $"FRIEZA HÌNH THÁI {form}";
    private bool hasEngagedPlayer;
    private Coroutine actionRoutine;
    private GameObject activeTelegraphObj;

    private readonly GameObject[] ghostPool = new GameObject[6];
    private readonly SpriteRenderer[] ghostRenderers = new SpriteRenderer[6];
    private readonly float[] ghostTimers = new float[6];
    private const float GhostLifetime = 0.20f;

    private Transform playerTransform;
    private PlayerHealth2D playerHealth;

    private GameObject healthBarCanvas;
    private Text titleText;
    private Text healthText;
    private Image healthFill;

    public bool IsDead => state == BossState.Dead;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsInCombat => !IsDead && hasEngagedPlayer;
    public event System.Action OnDefeated;

    private Color BodyColor => Color.white;
    public Transform TargetTransform => transform;

    private float CurrentScaleFactor => isGoldenForm
        ? goldenScaleMultiplier
        : form == 3 ? form3ScaleMultiplier
        : (isTransformed ? form2ScaleMultiplier : 1f);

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
        Sprite preview = SpriteLoader2D.LoadSprite("Bosses/Frieza/idle_0", BossPpu, BossPivot, false);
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

        bossCollider = GetComponent<Collider2D>();
        if (bossCollider == null)
        {
            BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.46f, 0.68f);
            box.offset = new Vector2(0f, 0.34f);
            bossCollider = box;
        }
        bossCollider.isTrigger = true;

        LoadSprites();
        CreateAuraAndLightningRenderers();
        CreateGhostPool();
    }

    private void LoadSprites()
    {
        form1Set = LoadSpriteSet("Bosses/Frieza");
        form2Set = LoadSpriteSet("Bosses/FriezaForm2");
        form3Set = LoadSpriteSet("Bosses/FriezaForm3");
        goldenSet = LoadSpriteSet("Bosses/FriezaGolden");
        Sprite idle = SpriteLoader2D.LoadSprite("Bosses/Frieza/idle_0", BossPpu, BossPivot, false);
        if (idle != null)
        {
            var still = new[] { idle };
            var attack = new[] { idle, idle, idle };
            if (form1Set.idle.Length == 0) form1Set.idle = still;
            if (form1Set.move.Length == 0) form1Set.move = still;
            if (form1Set.dash.Length == 0) form1Set.dash = still;
            if (form1Set.hurt.Length == 0) form1Set.hurt = still;
            if (form1Set.dizzy.Length == 0) form1Set.dizzy = still;
            if (form1Set.punch.Length == 0) form1Set.punch = attack;
            if (form1Set.cast.Length == 0) form1Set.cast = attack;
        }
        if (form2Set.idle.Length == 0) form2Set = form1Set;
        if (goldenSet.idle.Length == 0) goldenSet = form1Set;
        activeSet = form1Set;

        swingFxFrames = SpriteLoader2D.LoadSequence("CombatFX/wind", 3, 64f, new Vector2(0.5f, 0.5f), false);
        goldSlashFrames = SpriteLoader2D.LoadSequence("Bosses/FriezaFX/slash_gold", 3, 64f, new Vector2(0.5f, 0.5f), false);
        lightningFrames = SpriteLoader2D.LoadSequence("Bosses/FriezaFX/lightning", 3, 96f, new Vector2(0.5f, 12f / 96f), false);
        shockwaveFrames = SpriteLoader2D.LoadSequence("Bosses/FriezaFX/shockwave", 3, 96f, new Vector2(0.5f, 0.5f), false);
        explosionFrames = SpriteLoader2D.LoadSequence("Bosses/FriezaFX/explosion", 4, 96f, new Vector2(0.5f, 0.5f), false);
        saucerFrames = SpriteLoader2D.LoadSequence("Bosses/FriezaFX/death_saucer", 2, 64f, new Vector2(0.5f, 0.5f), false);
        deathBeamSprite = SpriteLoader2D.LoadSprite("Bosses/Frieza/death_beam", 64f, new Vector2(0f, 0.5f), false);
        deathBallFrames = SpriteLoader2D.LoadSequence("Bosses/Frieza/death_ball", 2, 64f, new Vector2(0.5f, 0.5f), false);

        if (saucerFrames.Length == 0)
            saucerFrames = SpriteLoader2D.LoadSequence("Skills/zarbon_ki_purple", 2, 48f, new Vector2(0.5f, 0.5f), false);
        if (deathBallFrames.Length == 0)
            deathBallFrames = SpriteLoader2D.LoadSequence("Skills/kame_ball", 2, 64f, new Vector2(0.5f, 0.5f), false);
        if (activeSet.idle.Length > 0 && spriteRenderer != null)
            spriteRenderer.sprite = activeSet.idle[0];
    }

    private static SpriteSet LoadSpriteSet(string dir)
    {
        return new SpriteSet
        {
            idle = SpriteLoader2D.LoadSequence($"{dir}/idle", 2, BossPpu, BossPivot, false),
            move = SpriteLoader2D.LoadSequence($"{dir}/move", 2, BossPpu, BossPivot, false),
            dash = SpriteLoader2D.LoadSequence($"{dir}/dash", 2, BossPpu, BossPivot, false),
            punch = SpriteLoader2D.LoadSequence($"{dir}/punch", 3, BossPpu, BossPivot, false),
            kick = SpriteLoader2D.LoadSequence($"{dir}/kick", 3, BossPpu, BossPivot, false),
            upper = SpriteLoader2D.LoadSequence($"{dir}/upper", 3, BossPpu, BossPivot, false),
            cast = SpriteLoader2D.LoadSequence($"{dir}/cast", 3, BossPpu, BossPivot, false),
            hurt = SpriteLoader2D.LoadSequence($"{dir}/hurt", 2, BossPpu, BossPivot, false),
            dizzy = SpriteLoader2D.LoadSequence($"{dir}/stun", 2, BossPpu, BossPivot, false)
        };
    }

    private void CreateAuraAndLightningRenderers()
    {
        GameObject auraObj = new GameObject("FriezaEmperorAura");
        auraObj.transform.SetParent(transform, false);
        auraObj.transform.localPosition = Vector3.zero;
        auraObj.transform.localScale = Vector3.one * 1.18f;
        auraRenderer = auraObj.AddComponent<SpriteRenderer>();
        auraRenderer.sortingOrder = 4;
        auraObj.SetActive(false);

        GameObject lightObj = new GameObject("FriezaBioLightning");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        lightObj.transform.localScale = Vector3.one * 1.12f;
        lightningRenderer = lightObj.AddComponent<SpriteRenderer>();
        lightningRenderer.sortingOrder = 7;
        lightObj.SetActive(false);
    }

    private void CreateGhostPool()
    {
        for (int i = 0; i < ghostPool.Length; i++)
        {
            GameObject g = new GameObject($"FriezaDashGhost_{i}");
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
        minWorldY = -8.5f;
        maxWorldY = 6.5f;

        if (mapBoundsRenderer != null)
        {
            minWorldX = Mathf.Max(minWorldX, mapBoundsRenderer.bounds.min.x + 1.1f);
            maxWorldX = Mathf.Min(maxWorldX, mapBoundsRenderer.bounds.max.x - 1.1f);
            minWorldY = mapBoundsRenderer.bounds.min.y + 1.0f;
            maxWorldY = mapBoundsRenderer.bounds.max.y - 1.5f;
        }

        SetFacing(-1f);
        currentHealth = maxHealth;
        nextDashTime = Time.time + 1.6f;
        nextBeamTime = Time.time + 2.8f;
        nextSaucerTime = Time.time + 3.8f;
        nextDeathBallTime = Time.time + 4.5f;

        UIHelper2D.CreateWorldHealthBar(transform, bossName, new Vector3(0f, 1.02f, 0f), 0.80f,
            out healthBarCanvas, out healthText, out healthFill, BossTitleColor);
        if (healthBarCanvas != null)
        {
            baseHealthBarScale = healthBarCanvas.transform.localScale;
            Transform nameT = healthBarCanvas.transform.Find("UnitName");
            if (nameT != null)
                titleText = nameT.GetComponent<Text>();
        }
        RefreshHealthUI();

        stunIconFrames = SpriteLoader2D.LoadSequence("Skills/stun", 2, 90f, new Vector2(0.5f, 0.5f), false);
        GameObject stunObj = new GameObject("BossStunStars");
        stunObj.transform.SetParent(transform, false);
        stunObj.transform.localPosition = new Vector3(0f, 0.80f, 0f);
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

    private float SampleFloorY(float x, float fallbackY)
    {
        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, fallbackY + 4.5f), Vector2.down, 16f);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger)
                continue;
            return hit.point.y + 0.02f;
        }
        return fallbackY;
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
        UpdateAuraAndLightning();

        if (state == BossState.Dead)
            return;

        if (playerTransform == null)
            FindPlayer();

        if (state == BossState.Stunned)
        {
            if (Time.time >= stunnedUntil)
            {
                if (stunRenderer != null)
                    stunRenderer.gameObject.SetActive(false);
                state = BossState.Idle;
            }
            else
            {
                if (stunRenderer != null && stunIconFrames != null && stunIconFrames.Length > 0)
                    stunRenderer.sprite = stunIconFrames[Mathf.FloorToInt(Time.time * 10f) % stunIconFrames.Length];
                TickFrames(activeSet.dizzy, 6f);
                return;
            }
        }

        if (state == BossState.Hurt)
        {
            if (Time.time >= hurtUntil)
                state = Time.time < stunnedUntil ? BossState.Stunned : BossState.Chase;
            TickFrames(activeSet.hurt, 9f);
            return;
        }

        if (state == BossState.Attack || state == BossState.Dash ||
            state == BossState.CastBeam || state == BossState.CastSaucer ||
            state == BossState.CastDeathBall || state == BossState.CastPillar || state == BossState.Transforming)
            return;

        UpdateCombatAI();
    }

    private ThroneAura.Style AuraStyle => form switch
    {
        1 => ThroneAura.Style.Violet,
        2 => ThroneAura.Style.Rose,
        3 => ThroneAura.Style.Crimson,
        _ => ThroneAura.Style.Gold
    };

    private void UpdateAuraAndLightning()
    {
        bool visible = state != BossState.Dead && state != BossState.Stunned;
        ThroneAura.Show(auraRenderer, AuraStyle, visible, state == BossState.Transforming ||
            state == BossState.CastDeathBall || state == BossState.CastPillar);
        bool active = isTransformed && visible;

        if (lightningRenderer != null)
        {
            bool showBolts = active && lightningFrames != null && lightningFrames.Length > 0 &&
                             (isGoldenForm || Mathf.FloorToInt(Time.time * 9f) % 3 == 0);
            if (lightningRenderer.gameObject.activeSelf != showBolts)
                lightningRenderer.gameObject.SetActive(showBolts);
            if (showBolts)
            {
                lightningRenderer.sprite = lightningFrames[Mathf.FloorToInt(Time.time * 18f) % lightningFrames.Length];
                lightningRenderer.color = ThroneAura.Tint(AuraStyle);
            }
        }

        if (active && Time.time >= nextSparkTime)
        {
            nextSparkTime = Time.time + (isGoldenForm ? 0.16f : 0.34f);
            SpawnRisingKiSpark();
        }
    }

    private void SpawnRisingKiSpark()
    {
        float sf = CurrentScaleFactor;
        Vector3 pos = transform.position + new Vector3(Random.Range(-0.85f, 0.85f) * sf, Random.Range(0.15f, 1.35f) * sf, 0f);
        Color col = ThroneAura.Tint(AuraStyle);
        StartCoroutine(AnimateSparkRoutine(pos, col, isGoldenForm ? 0.16f : 0.12f));
    }

    private static IEnumerator AnimateSparkRoutine(Vector3 pos, Color col, float size)
    {
        GameObject sp = new GameObject("FriezaKiSpark");
        sp.transform.position = pos;
        sp.transform.localScale = Vector3.one * size;
        SpriteRenderer sr = sp.AddComponent<SpriteRenderer>();
        sr.sprite = UIHelper2D.GetWhiteSprite();
        sr.sortingOrder = 13;
        sr.color = col;

        float life = 0f;
        float speedY = Random.Range(1.8f, 3.2f);
        while (sp != null && life < 0.36f)
        {
            life += Time.deltaTime;
            sp.transform.position += Vector3.up * (speedY * Time.deltaTime);
            float a = Mathf.Lerp(col.a, 0f, life / 0.36f);
            sr.color = new Color(col.r, col.g, col.b, a);
            yield return null;
        }
        if (sp != null)
            Destroy(sp);
    }

    private void UpdateCombatAI()
    {
        bool hasTarget = playerTransform != null && playerHealth != null && !playerHealth.IsDead;
        float dist = hasTarget ? Vector2.Distance(transform.position, playerTransform.position) : float.MaxValue;
        bool targetInTerritory = hasTarget && playerTransform.position.x >= minWorldX - 2.0f && dist <= aggroRange;

        if (!targetInTerritory)
        {
            float homeDx = spawnPosition.x - transform.position.x;
            float homeDy = spawnPosition.y - transform.position.y;
            if (Mathf.Abs(homeDx) > 0.25f || Mathf.Abs(homeDy) > 0.35f)
            {
                float dir = Mathf.Abs(homeDx) > 0.1f ? Mathf.Sign(homeDx) : facingDirection;
                SetFacing(dir);
                MoveToward(spawnPosition, moveSpeed * 0.9f);
                TickFrames(activeSet.move, 7f);
            }
            else
            {
                SetFacing(-1f);
                TickFrames(activeSet.idle, 3f);
            }
            return;
        }

        hasEngagedPlayer = true;
        RefreshHealthUI();
        state = BossState.Chase;
        float dx = playerTransform.position.x - transform.position.x;
        float dy = playerTransform.position.y - transform.position.y;
        float absDx = Mathf.Abs(dx);
        float absDy = Mathf.Abs(dy);

        if (absDx > 0.05f)
            SetFacing(Mathf.Sign(dx));

        float activeAttackRange = attackRange * (isGoldenForm ? 1.32f : (isTransformed ? 1.15f : 1f));

        if (form >= 3 && absDx <= 12f && Time.time >= nextPillarTime)
        {
            BeginAction(PillarRoutine());
            return;
        }

        // Forms 2–4: Death Ball
        if (isTransformed && absDx >= 2.2f && absDx <= 13.5f && Time.time >= nextDeathBallTime)
        {
            BeginAction(DeathBallRoutine());
            return;
        }

        // Forms 2–4: Death Saucer (Đĩa Tử Thần)
        if (isTransformed && absDx >= 2.0f && absDx <= 12.5f && Time.time >= nextSaucerTime)
        {
            BeginAction(DeathSaucerRoutine());
            return;
        }

        // Death Beam
        if (absDx >= activeAttackRange * 1.4f && absDx <= 11.8f && absDy <= 3.8f && Time.time >= nextBeamTime)
        {
            BeginAction(DeathBeamRoutine());
            return;
        }

        // Dash Ambush
        if (absDx > activeAttackRange * 1.35f && absDx <= 8.8f && Time.time >= nextDashTime)
        {
            BeginAction(DashAttackRoutine(Mathf.Sign(dx)));
            return;
        }

        if (absDx <= activeAttackRange && absDy <= 1.85f)
        {
            if (Time.time >= nextAttackTime)
                BeginAction(AttackComboRoutine(dy > 0.45f));
            else
                TickFrames(activeSet.idle, 4f);
        }
        else
        {
            float desiredY = playerTransform.position.y;
            float floorY = SampleFloorY(transform.position.x + Mathf.Sign(dx) * 0.45f, transform.position.y);
            if (desiredY < floorY)
                desiredY = floorY;
            Vector3 targetPos = new Vector3(playerTransform.position.x, desiredY, transform.position.z);
            float spd = isGoldenForm ? moveSpeed * 1.32f : (isTransformed ? moveSpeed * 1.15f : moveSpeed);
            MoveToward(targetPos, spd);
            TickFrames(activeSet.move, 9f);
        }
    }

    private void OnDestroy()
    {
        ClearActiveTelegraph();
    }

    private void ClearActiveTelegraph()
    {
        if (activeTelegraphObj != null)
        {
            Destroy(activeTelegraphObj);
            activeTelegraphObj = null;
        }
    }

    private void BeginAction(IEnumerator routine)
    {
        ClearActiveTelegraph();
        if (actionRoutine != null)
            StopCoroutine(actionRoutine);
        actionRoutine = StartCoroutine(routine);
    }

    private IEnumerator TransformRoutine()
    {
        state = BossState.Transforming;
        isDashEvading = false;
        form++;
        string shout = isGoldenForm ? "HÌNH THÁI 4 — GOLDEN FRIEZA!!" :
            form == 3 ? "HÌNH THÁI 3 — SỨC MẠNH BÙNG NỔ!!" : "HÌNH THÁI 2 — ĐẾ VƯƠNG CUỒNG NỘ!!";
        Color burstCol = isGoldenForm ? GoldenTitleColor : Form2TitleColor;

        FloatingText2D.Spawn(transform.position + Vector3.up * 2.2f, shout, burstCol, 26, 1.6f);
        PlayerStatusHUD2D.TriggerScreenFlash(isGoldenForm ? 2 : 1);

        // Multi-ring transformation shockwaves & explosion burst!
        StartCoroutine(PlayShockwaveBurst(transform.position + Vector3.up * 0.85f, burstCol, isGoldenForm ? 3.8f : 2.8f));
        StartCoroutine(PlayExplosionBurst(transform.position + Vector3.up * 0.85f, burstCol, isGoldenForm ? 2.8f : 2.0f));

        Vector3 startScale = transform.localScale;
        Vector3 targetScale = baseScale * CurrentScaleFactor;
        float duration = isGoldenForm ? 0.85f : 0.65f;
        float t = 0f;
        bool swapped = false;

        while (t < duration)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / duration);
            if (!swapped && p >= 0.42f)
            {
                swapped = true;
                activeSet = isGoldenForm ? goldenSet : form == 3 ? form3Set : form2Set;
                if (spriteRenderer != null)
                    spriteRenderer.color = BodyColor;
                SetSpriteArrayFrame(activeSet.cast, 2);
                RefreshHealthUI();
                if (titleText != null)
                {
                    titleText.text = FormTitle;
                    titleText.color = burstCol;
                }
                if (isGoldenForm)
                {
                    StartCoroutine(PlayShockwaveBurst(transform.position + Vector3.up * 1.0f, new Color(1f, 0.96f, 0.55f, 1f), 4.8f));
                    for (int k = 0; k < 10; k++)
                        SpawnRisingKiSpark();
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

        nextBeamTime = Time.time + 0.4f;
        nextSaucerTime = Time.time + 0.9f;
        nextDeathBallTime = Time.time + 1.5f;
        nextPillarTime = Time.time + 2.4f;

        if (state == BossState.Transforming)
            state = BossState.Chase;
        actionRoutine = null;
    }

    private IEnumerator DeathBeamRoutine()
    {
        state = BossState.CastBeam;
        float cdScale = isGoldenForm ? 0.65f : (isTransformed ? 0.8f : 1f);
        nextBeamTime = Time.time + Random.Range(beamCooldownMin, beamCooldownMax) * cdScale;

        int burstCount = isGoldenForm ? 3 : form == 3 ? 2 : 1;
        for (int b = 0; b < burstCount; b++)
        {
            if (state != BossState.CastBeam)
                yield break;

            if (playerTransform != null)
                SetFacing(Mathf.Sign(playerTransform.position.x - transform.position.x));

            SetSpriteArrayFrame(activeSet.cast, 0);
            if (b == 0)
            {
                string shout = isGoldenForm ? "HOÀNG KIM TỬ THẦN TIÊN!!" : "TIA TỬ THẦN!";
                FloatingText2D.Spawn(transform.position + Vector3.up * 1.75f, shout,
                    isGoldenForm ? GoldenTitleColor : new Color(1f, 0.35f, 0.85f, 1f), 21, 0.7f);
            }

            float sf = CurrentScaleFactor;
            Vector3 origin = transform.position + new Vector3(facingDirection * 0.72f * sf, 0.85f * sf, 0f);
            Vector3 targetPos = playerTransform != null
                ? playerTransform.position + Vector3.up * 0.55f
                : origin + Vector3.right * (facingDirection * 9f);
            Vector2 dir = ((Vector2)(targetPos - origin)).normalized;
            if (dir.sqrMagnitude < 0.01f)
                dir = Vector2.right * facingDirection;

            GameObject lineObj = new GameObject("DeathBeamTelegraph");
            activeTelegraphObj = lineObj;
            LineRenderer lr = lineObj.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.09f;
            lr.endWidth = 0.06f;
            lr.sortingOrder = 14;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = isGoldenForm ? new Color(1f, 0.9f, 0.25f, 0.95f) : new Color(1f, 0.25f, 0.65f, 0.92f);
            lr.endColor = new Color(1f, 0.35f, 0.65f, 0.28f);
            lr.SetPosition(0, origin);
            lr.SetPosition(1, origin + (Vector3)(dir * 12.8f));

            GameAudio2D.Play(GameSfx2D.Warning, 0.72f);
            float wait = isGoldenForm ? 0.26f : (isTransformed ? 0.34f : 0.44f);
            float wt = 0f;
            while (wt < wait)
            {
                if (state != BossState.CastBeam)
                {
                    ClearActiveTelegraph();
                    yield break;
                }
                wt += Time.deltaTime;
                float pulse = 0.5f + 0.5f * Mathf.Sin(wt * 36f);
                lr.startWidth = Mathf.Lerp(0.06f, 0.13f, pulse);
                yield return null;
            }
            ClearActiveTelegraph();

            if (state != BossState.CastBeam)
                yield break;

            SetSpriteArrayFrame(activeSet.cast, 1);
            StartCoroutine(PlayShockwaveBurst(origin, isGoldenForm ? GoldenTitleColor : Form2TitleColor, 0.9f));

            float beamLen = 12.8f;
            GameObject beamObj = new GameObject("FriezaDeathBeam");
            beamObj.transform.position = origin;
            beamObj.transform.rotation = Quaternion.FromToRotation(Vector3.right, dir);
            SpriteRenderer bsr = beamObj.AddComponent<SpriteRenderer>();
            bsr.sprite = deathBeamSprite != null ? deathBeamSprite : UIHelper2D.GetWhiteSprite();
            bsr.sortingOrder = 16;
            bsr.color = isGoldenForm ? new Color(1f, 0.9f, 0.35f, 1f) : new Color(1f, 0.52f, 0.92f, 1f);
            float baseW = Mathf.Max(0.2f, bsr.sprite.bounds.size.x);
            if (deathBeamSprite == null)
                beamObj.transform.position = origin + (Vector3)dir * (beamLen * 0.5f);
            float beamHeight = deathBeamSprite != null ? (isGoldenForm ? 1.8f : 1.4f) : 0.18f;
            beamObj.transform.localScale = new Vector3(beamLen / baseW, beamHeight, 1f);

            if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
            {
                Vector2 pCenter = (Vector2)playerTransform.position + Vector2.up * 0.55f;
                float distToLine = DistancePointToRay(pCenter, origin, dir, beamLen);
                if (distToLine <= 0.68f)
                {
                    int dmg = isGoldenForm ? Mathf.RoundToInt(deathBeamDamage * 0.88f)
                        : (isTransformed ? Mathf.RoundToInt(deathBeamDamage * 1.15f) : deathBeamDamage);
                    playerHealth.TakeDamage(dmg);
                    StartCoroutine(PlayExplosionBurst(pCenter, isGoldenForm ? GoldenTitleColor : Form2TitleColor, 1.35f));
                }
            }

            StartCoroutine(FadeAndDestroyBeam(beamObj, bsr));
            if (b < burstCount - 1)
                yield return new WaitForSeconds(0.13f);
        }

        yield return new WaitForSeconds(0.14f);
        if (state == BossState.CastBeam)
            state = BossState.Chase;
        actionRoutine = null;
    }

    private IEnumerator DeathSaucerRoutine()
    {
        state = BossState.CastSaucer;
        nextSaucerTime = Time.time + (isGoldenForm ? saucerCooldown * 0.72f : saucerCooldown);

        if (playerTransform != null)
            SetFacing(Mathf.Sign(playerTransform.position.x - transform.position.x));

        SetSpriteArrayFrame(activeSet.cast, 2);
        FloatingText2D.Spawn(transform.position + Vector3.up * 1.85f, "ĐĨA TỬ THẦN!!",
            isGoldenForm ? GoldenTitleColor : Form2TitleColor, 22, 0.9f);
        GameAudio2D.Play(GameSfx2D.Warning, 0.72f);

        float teleSf = CurrentScaleFactor;
        Vector3 teleOrigin = transform.position + new Vector3(facingDirection * 0.5f * teleSf, 1.15f * teleSf, 0f);
        Vector3 teleTarget = playerTransform != null
            ? playerTransform.position + Vector3.up * 0.5f
            : teleOrigin + Vector3.right * (facingDirection * 8f);
        Vector3 teleDir = (teleTarget - teleOrigin).normalized;
        if (teleDir.sqrMagnitude < 0.01f)
            teleDir = Vector3.right * facingDirection;

        GameObject saucerTele = new GameObject("SaucerTelegraph");
        activeTelegraphObj = saucerTele;
        LineRenderer saucerLr = saucerTele.AddComponent<LineRenderer>();
        saucerLr.positionCount = 2;
        saucerLr.startWidth = 0.07f;
        saucerLr.endWidth = 0.04f;
        saucerLr.sortingOrder = 14;
        saucerLr.material = new Material(Shader.Find("Sprites/Default"));
        saucerLr.startColor = isGoldenForm ? new Color(1f, 0.9f, 0.25f, 0.9f) : new Color(0.95f, 0.4f, 1f, 0.9f);
        saucerLr.endColor = new Color(1f, 0.6f, 0.2f, 0.2f);
        saucerLr.SetPosition(0, teleOrigin);
        saucerLr.SetPosition(1, teleOrigin + teleDir * 9.5f);

        float st = 0f;
        const float saucerTeleTime = 0.40f;
        while (st < saucerTeleTime)
        {
            if (state != BossState.CastSaucer)
            {
                ClearActiveTelegraph();
                yield break;
            }
            st += Time.deltaTime;
            float p = 0.5f + 0.5f * Mathf.Sin(st * 30f);
            saucerLr.startWidth = Mathf.Lerp(0.05f, 0.11f, p);
            yield return null;
        }
        ClearActiveTelegraph();

        int count = isGoldenForm ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            float sf = CurrentScaleFactor;
            Vector3 origin = transform.position + new Vector3(facingDirection * 0.5f * sf, (1.15f + i * 0.45f) * sf, 0f);
            Vector3 targetPos = playerTransform != null
                ? playerTransform.position + Vector3.up * 0.5f
                : origin + Vector3.right * (facingDirection * 8f);
            Vector3 dir = (targetPos - origin).normalized;
            if (dir.sqrMagnitude < 0.01f)
                dir = Vector3.right * facingDirection;

            GameObject disc = new GameObject($"DeathSaucer_{i}");
            disc.transform.position = origin;
            disc.transform.localScale = Vector3.one * (isGoldenForm ? 1.65f : 1.35f);
            SpriteRenderer sr = disc.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 16;
            sr.sprite = saucerFrames != null && saucerFrames.Length > 0 ? saucerFrames[0] : UIHelper2D.GetWhiteSprite();
            sr.color = isGoldenForm ? new Color(1f, 0.92f, 0.45f, 1f) : new Color(0.95f, 0.55f, 1f, 1f);

            int dmg = isGoldenForm ? Mathf.RoundToInt(deathSaucerDamage * 1.2f) : deathSaucerDamage;
            StartCoroutine(FlySaucerRoutine(disc, sr, dir, dmg));
            if (i < count - 1)
                yield return new WaitForSeconds(0.18f);
        }

        yield return new WaitForSeconds(0.18f);
        if (state == BossState.CastSaucer)
            state = BossState.Chase;
        actionRoutine = null;
    }

    private IEnumerator FlySaucerRoutine(GameObject disc, SpriteRenderer sr, Vector3 dir, int damage)
    {
        float life = 0f;
        float speed = isGoldenForm ? 12.2f : 10.2f;
        while (disc != null && life < 2.1f)
        {
            life += Time.deltaTime;
            disc.transform.position += dir * (speed * Time.deltaTime);
            if (saucerFrames != null && saucerFrames.Length > 0)
                sr.sprite = saucerFrames[Mathf.FloorToInt(life * 20f) % saucerFrames.Length];

            if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
            {
                float d = Vector2.Distance(disc.transform.position, playerTransform.position + Vector3.up * 0.5f);
                if (d <= 0.95f)
                {
                    playerHealth.TakeDamage(damage);
                    StartCoroutine(PlayExplosionBurst(disc.transform.position, GoldenTitleColor, 1.5f));
                    break;
                }
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(disc.transform.position, 0.3f);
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
                StartCoroutine(PlayShockwaveBurst(disc.transform.position, GoldenTitleColor, 1.4f));
                break;
            }
            yield return null;
        }
        if (disc != null)
            Destroy(disc);
    }

    private static IEnumerator FadeAndDestroyBeam(GameObject beamObj, SpriteRenderer bsr)
    {
        float elapsed = 0f;
        Color baseCol = bsr.color;
        while (beamObj != null && elapsed < 0.22f)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / 0.22f);
            bsr.color = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
            yield return null;
        }
        if (beamObj != null)
            Destroy(beamObj);
    }

    private IEnumerator PillarRoutine()
    {
        state = BossState.CastPillar;
        nextPillarTime = Time.time + (isGoldenForm ? 7f : 9f);
        SetSpriteArrayFrame(activeSet.cast, 0);
        Color tint = ThroneAura.Tint(AuraStyle);
        FloatingText2D.Spawn(transform.position + Vector3.up * 2f,
            isGoldenForm ? "THIÊN PHẠT HOÀNG KIM!" : "CỘT TỬ THẦN!", tint, 22, .85f);
        GameAudio2D.Play(GameSfx2D.Warning, .75f);

        // Lock the lane before the warning starts so a sideways dodge always works.
        float x = playerTransform.position.x;
        float radius = isGoldenForm ? 1.05f : .85f;
        var lane = new GameObject("FriezaPillar");
        activeTelegraphObj = lane;
        lane.transform.position = new Vector3(x, 0, 0);
        SpriteRenderer Strip(float offset, float width, int order)
        {
            var sr = new GameObject("Ray").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(lane.transform, false);
            sr.transform.localPosition = Vector3.right * offset;
            sr.transform.localScale = new Vector3(width, 24f, 1);
            sr.sortingOrder = order;
            sr.sprite = UIHelper2D.GetWhiteSprite();
            sr.color = tint;
            return sr;
        }
        var body = Strip(0, radius * 2, 8);
        var left = Strip(-radius, .045f, 9);
        var right = Strip(radius, .045f, 9);
        float delay = isGoldenForm ? .78f : .95f;
        for (float t = 0; t < delay; t += Time.deltaTime)
        {
            body.color = new Color(tint.r, tint.g, tint.b, .09f + .2f * t / delay);
            left.color = right.color = Color.Lerp(tint, Color.white, Mathf.PingPong(t * 5f, 1f));
            yield return null;
        }
        SetSpriteArrayFrame(activeSet.cast, 1);
        GameAudio2D.Play(GameSfx2D.BossBeamFire, .8f);
        var core = Strip(0, radius * .68f, 10);
        if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
        {
            var center = new Vector3(x, playerTransform.position.y + .55f, 0);
            StartCoroutine(PlayShockwaveBurst(center, tint, 2.6f));
            if (Mathf.Abs(playerTransform.position.x - x) <= radius)
                playerHealth.TakeDamage(Mathf.RoundToInt(deathBeamDamage * (isGoldenForm ? 1.25f : 1f)));
        }
        for (float t = 0; t < .22f; t += Time.deltaTime)
        {
            float alpha = 1 - t / .22f;
            left.color = right.color = body.color = new Color(tint.r, tint.g, tint.b, alpha * .8f);
            core.color = new Color(1, 1, 1, alpha);
            yield return null;
        }
        ClearActiveTelegraph();
        yield return new WaitForSeconds(.32f);
        state = BossState.Chase;
        actionRoutine = null;
    }

    private IEnumerator DeathBallRoutine()
    {
        state = BossState.CastDeathBall;
        nextDeathBallTime = Time.time + (isGoldenForm ? deathBallCooldown * 0.72f : deathBallCooldown);

        if (playerTransform != null)
            SetFacing(Mathf.Sign(playerTransform.position.x - transform.position.x));

        SetSpriteArrayFrame(activeSet.cast, 2);
        FloatingText2D.Spawn(transform.position + Vector3.up * 2.15f,
            isGoldenForm ? "SIÊU CẦU HỦY DIỆT HOÀNG KIM!!" : "QUẢ CẦU HỦY DIỆT!!",
            new Color(1f, 0.35f, 0.25f, 1f), 24, 1.0f);
        GameAudio2D.Play(GameSfx2D.BossBeamCharge, 0.78f);

        Vector3 startPos = transform.position;
        Vector3 risePos = new Vector3(startPos.x, Mathf.Min(maxWorldY - 1f, startPos.y + 1.4f), startPos.z);

        GameObject orb = new GameObject("FriezaDeathBall");
        float sf = CurrentScaleFactor;
        orb.transform.position = transform.position + Vector3.up * (1.75f * sf);
        SpriteRenderer orbSr = orb.AddComponent<SpriteRenderer>();
        orbSr.sortingOrder = 17;
        if (deathBallFrames != null && deathBallFrames.Length > 0)
            orbSr.sprite = deathBallFrames[0];
        else
        {
            orbSr.sprite = UIHelper2D.GetWhiteSprite();
            orbSr.color = new Color(1f, 0.25f, 0.35f, 1f);
        }

        GameObject ballTele = new GameObject("DeathBallTelegraph");
        activeTelegraphObj = ballTele;
        LineRenderer ballLr = ballTele.AddComponent<LineRenderer>();
        ballLr.positionCount = 2;
        ballLr.startWidth = 0.08f;
        ballLr.endWidth = 0.14f;
        ballLr.sortingOrder = 14;
        ballLr.material = new Material(Shader.Find("Sprites/Default"));
        ballLr.startColor = new Color(1f, 0.35f, 0.2f, 0.85f);
        ballLr.endColor = new Color(1f, 0.15f, 0.15f, 0.45f);

        float chargeTime = isGoldenForm ? 0.56f : 0.68f;
        float t = 0f;
        float ringTimer = 0f;
        while (t < chargeTime)
        {
            if (state != BossState.CastDeathBall)
            {
                ClearActiveTelegraph();
                Destroy(orb);
                yield break;
            }
            t += Time.deltaTime;
            ringTimer -= Time.deltaTime;
            float p = Mathf.Clamp01(t / chargeTime);
            transform.position = Vector3.Lerp(startPos, risePos, Mathf.SmoothStep(0f, 1f, p));
            orb.transform.position = transform.position + new Vector3(facingDirection * 0.15f, 1.85f * sf, 0f);
            orb.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, isGoldenForm ? 2.85f : 2.25f, p);
            Vector3 previewAim = playerTransform != null
                ? playerTransform.position + Vector3.up * 0.4f
                : orb.transform.position + new Vector3(facingDirection * 8f, -2f, 0f);
            ballLr.SetPosition(0, orb.transform.position);
            ballLr.SetPosition(1, previewAim);
            if (deathBallFrames != null && deathBallFrames.Length > 0)
                orbSr.sprite = deathBallFrames[Mathf.FloorToInt(t * 14f) % deathBallFrames.Length];
            if (ringTimer <= 0f)
            {
                ringTimer = 0.22f;
                StartCoroutine(PlayShockwaveBurst(orb.transform.position, isGoldenForm ? GoldenTitleColor : Form2TitleColor, 1.4f));
            }
            yield return null;
        }
        ClearActiveTelegraph();

        Vector3 aimTarget = playerTransform != null
            ? playerTransform.position + Vector3.up * 0.4f
            : orb.transform.position + new Vector3(facingDirection * 8f, -2f, 0f);
        Vector3 travelDir = (aimTarget - orb.transform.position).normalized;
        if (travelDir.sqrMagnitude < 0.01f)
            travelDir = new Vector3(facingDirection, -0.35f, 0f).normalized;

        int dmg = isGoldenForm ? Mathf.RoundToInt(deathBallDamage * 1.3f) : deathBallDamage;
        StartCoroutine(FlyDeathBallProjectile(orb, orbSr, travelDir, dmg));

        yield return new WaitForSeconds(0.18f);
        if (state == BossState.CastDeathBall)
            state = BossState.Chase;
        actionRoutine = null;
    }

    private IEnumerator FlyDeathBallProjectile(GameObject orb, SpriteRenderer orbSr, Vector3 dir, int damage)
    {
        float speed = 10.8f;
        float life = 0f;
        bool exploded = false;

        while (orb != null && life < 2.2f)
        {
            life += Time.deltaTime;
            orb.transform.position += dir * (speed * Time.deltaTime);
            orb.transform.Rotate(0f, 0f, 260f * Time.deltaTime);
            if (deathBallFrames != null && deathBallFrames.Length > 0)
                orbSr.sprite = deathBallFrames[Mathf.FloorToInt(life * 14f) % deathBallFrames.Length];

            if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
            {
                float d = Vector2.Distance(orb.transform.position, playerTransform.position + Vector3.up * 0.5f);
                if (d <= 1.35f)
                {
                    ExplodeDeathBall(orb.transform.position, damage);
                    exploded = true;
                    break;
                }
            }

            Collider2D[] cols = Physics2D.OverlapCircleAll(orb.transform.position, 0.55f);
            foreach (Collider2D col in cols)
            {
                if (col != null && !col.isTrigger)
                {
                    ExplodeDeathBall(orb.transform.position, damage);
                    exploded = true;
                    break;
                }
            }
            if (exploded)
                break;

            yield return null;
        }

        if (orb != null)
            Destroy(orb);
    }

    private void ExplodeDeathBall(Vector3 center, int damage)
    {
        FloatingText2D.Spawn(center + Vector3.up * 0.9f, "HỦY DIỆT BÙM!!", new Color(1f, 0.55f, 0.2f, 1f), 28, 0.8f);
        StartCoroutine(PlayExplosionBurst(center, Color.white, isGoldenForm ? 3.8f : 3.0f));
        StartCoroutine(PlayShockwaveBurst(center, isGoldenForm ? GoldenTitleColor : new Color(1f, 0.45f, 0.25f, 1f), isGoldenForm ? 4.4f : 3.4f));

        if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
        {
            float d = Vector2.Distance(center, playerTransform.position + Vector3.up * 0.5f);
            if (d <= (isGoldenForm ? 2.65f : 2.3f))
                playerHealth.TakeDamage(damage);
        }
    }

    private static float DistancePointToRay(Vector2 point, Vector2 origin, Vector2 dir, float maxLen)
    {
        float proj = Mathf.Clamp(Vector2.Dot(point - origin, dir), 0f, maxLen);
        Vector2 closest = origin + dir * proj;
        return Vector2.Distance(point, closest);
    }

    private IEnumerator DashAttackRoutine(float dir)
    {
        state = BossState.Dash;
        isDashEvading = false;
        ScheduleNextDashCooldown();

        FloatingText2D.Spawn(transform.position + Vector3.up * 1.65f, "ÁNH SÁNG TỬ THẦN!",
            isGoldenForm ? GoldenTitleColor : new Color(0.92f, 0.42f, 1f, 1f), 20, 0.6f);

        yield return RunDashMotion(dir, dashDuration, true);

        if (state == BossState.Dash && playerTransform != null && playerHealth != null && !playerHealth.IsDead)
        {
            float dx = playerTransform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
                SetFacing(Mathf.Sign(dx));

            float reach = attackRange * CurrentScaleFactor + 0.6f;
            if (Mathf.Abs(dx) <= reach)
            {
                actionRoutine = StartCoroutine(AttackComboRoutine(playerTransform.position.y - transform.position.y > 0.45f));
                yield break;
            }
        }

        if (state == BossState.Dash)
            state = BossState.Chase;
        actionRoutine = null;
    }

    private IEnumerator DashEvadeRoutine(float awayDir)
    {
        state = BossState.Dash;
        isDashEvading = true;
        ScheduleNextDashCooldown();

        float testX = transform.position.x + awayDir * 2.5f;
        if (testX < minWorldX || testX > maxWorldX)
            awayDir = -awayDir;

        FloatingText2D.Spawn(transform.position + Vector3.up * 1.65f, "TỨC THỜI NÉ!",
            new Color(0.75f, 0.9f, 1f, 1f), 20, 0.55f);

        yield return RunDashMotion(awayDir, dashDuration * 0.9f, false);

        isDashEvading = false;
        if (playerTransform != null)
        {
            float dx = playerTransform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
                SetFacing(Mathf.Sign(dx));
        }

        if (state == BossState.Dash)
            state = BossState.Chase;
        actionRoutine = null;
    }

    private IEnumerator RunDashMotion(float dir, float duration, bool stopAtMeleeRange)
    {
        SetFacing(dir);
        float elapsed = 0f;
        float ghostTimer = 0f;

        while (elapsed < duration && state == BossState.Dash)
        {
            elapsed += Time.deltaTime;
            ghostTimer -= Time.deltaTime;
            if (ghostTimer <= 0f)
            {
                SpawnGhost();
                ghostTimer = 0.032f;
            }

            SetSpriteArrayFrame(activeSet.dash, elapsed < duration * 0.55f ? 0 : 1);
            MoveX(dir * dashSpeed);

            if (stopAtMeleeRange && playerTransform != null &&
                Mathf.Abs(playerTransform.position.x - transform.position.x) <= attackRange * 0.9f)
                break;

            yield return null;
        }
    }

    private IEnumerator AttackComboRoutine(bool preferUppercut)
    {
        state = BossState.Attack;
        float cdScale = isGoldenForm ? 0.65f : (isTransformed ? 0.78f : 1f);
        nextAttackTime = Time.time + attackCooldown * cdScale;

        Sprite[] comboFrames = ChooseComboFrames(preferUppercut);
        if (comboFrames != null && comboFrames.Length > 0)
        {
            for (int i = 0; i < comboFrames.Length; i++)
            {
                if (state != BossState.Attack)
                    yield break;

                if (spriteRenderer != null)
                    spriteRenderer.sprite = comboFrames[i];

                if (i == 1)
                {
                    if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
                    {
                        float sf = CurrentScaleFactor;
                        float reach = attackRange * sf + 0.45f;
                        float dx = Mathf.Abs(playerTransform.position.x - transform.position.x);
                        float dy = Mathf.Abs(playerTransform.position.y - transform.position.y);
                        if (dx <= reach && dy <= 1.95f)
                        {
                            float mult = isGoldenForm ? 1.4f : (isTransformed ? 1.2f : 1f);
                            playerHealth.TakeDamage(Mathf.RoundToInt(attackDamage * mult));
                        }
                    }
                    StartCoroutine(PlayAttackSlashFX());
                    if (isGoldenForm)
                        StartCoroutine(PlayShockwaveBurst(transform.position + new Vector3(facingDirection * 0.9f, 0.85f, 0f), GoldenTitleColor, 1.45f));
                }

                yield return new WaitForSeconds(isGoldenForm ? 0.075f : 0.092f);
            }
        }
        else
        {
            yield return new WaitForSeconds(0.24f);
        }

        if (state == BossState.Attack)
            state = BossState.Chase;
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
        Sprite[] seq = isGoldenForm && goldSlashFrames != null && goldSlashFrames.Length > 0
            ? goldSlashFrames
            : swingFxFrames;
        if (seq == null || seq.Length == 0)
            yield break;

        float sf = CurrentScaleFactor;
        GameObject fx = new GameObject("FriezaAttackFX");
        fx.transform.position = transform.position + new Vector3(facingDirection * 0.85f * sf, 0.75f * sf, 0f);
        fx.transform.localScale = Vector3.one * (1.65f * sf);
        SpriteRenderer sr = fx.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 12;
        sr.flipX = facingDirection < 0f;
        sr.color = isGoldenForm
            ? new Color(1f, 0.92f, 0.45f, 0.95f)
            : new Color(0.92f, 0.32f, 1f, 0.92f);

        for (int i = 0; i < seq.Length; i++)
        {
            if (fx == null)
                yield break;
            sr.sprite = seq[i];
            yield return new WaitForSeconds(0.04f);
        }
        Destroy(fx);
    }

    private IEnumerator PlayShockwaveBurst(Vector3 center, Color tint, float scale)
    {
        if (shockwaveFrames == null || shockwaveFrames.Length == 0)
            yield break;

        GameObject fx = new GameObject("FriezaShockwaveFX");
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
            yield return new WaitForSeconds(0.06f);
        }
        Destroy(fx);
    }

    private IEnumerator PlayExplosionBurst(Vector3 center, Color tint, float scale)
    {
        if (explosionFrames == null || explosionFrames.Length == 0)
            yield break;

        GameObject fx = new GameObject("FriezaExplosionFX");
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
        if (state == BossState.Dead || state == BossState.Transforming || duration <= 0f)
            return;

        ClearActiveTelegraph();
        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
            actionRoutine = null;
        }
        isDashEvading = false;

        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + duration);
        state = BossState.Stunned;
        if (stunRenderer != null)
        {
            stunRenderer.gameObject.SetActive(true);
            if (stunIconFrames != null && stunIconFrames.Length > 0)
                stunRenderer.sprite = stunIconFrames[0];
        }
        FloatingText2D.Spawn(transform.position + Vector3.up * 1.9f, "CHOÁNG!",
            new Color(1f, 0.96f, 0.35f, 1f), 22);
    }

    public void TakeDamage(int amount, Vector2 hitDirection)
    {
        if (state == BossState.Dead || state == BossState.Transforming || amount <= 0)
            return;

        hasEngagedPlayer = true;

        if (isDashEvading)
            return;

        if (state != BossState.Stunned && state != BossState.CastDeathBall && state != BossState.CastPillar &&
            Time.time >= nextDashTime && Random.value < 0.58f)
        {
            float awayDir = Mathf.Abs(hitDirection.x) > 0.01f
                ? Mathf.Sign(hitDirection.x)
                : (playerTransform != null ? Mathf.Sign(transform.position.x - playerTransform.position.x) : -facingDirection);
            if (Mathf.Approximately(awayDir, 0f))
                awayDir = 1f;
            BeginAction(DashEvadeRoutine(awayDir));
            return;
        }

        float threshold = form == 1 ? form2Threshold : form == 2 ? form3Threshold :
            form == 3 ? goldenThreshold : 0f;
        int phaseFloor = Mathf.CeilToInt(maxHealth * threshold);
        int healthBeforeHit = currentHealth;
        currentHealth = Mathf.Max(phaseFloor, currentHealth - amount);
        int damageTaken = healthBeforeHit - currentHealth;
        RefreshHealthUI();

        FloatingText2D.Spawn(transform.position + Vector3.up * 1.65f, $"-{damageTaken}",
            new Color(1f, 0.92f, 0.25f, 1f), 24);

        if (Mathf.Abs(hitDirection.x) > 0.01f)
            MoveX(Mathf.Sign(hitDirection.x) * 0.06f, true);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        if (!isGoldenForm && currentHealth <= phaseFloor)
        {
            BeginAction(TransformRoutine());
            StartCoroutine(HitFlashRoutine());
            return;
        }

        if (state != BossState.Stunned && state != BossState.Attack &&
            state != BossState.CastBeam && state != BossState.CastSaucer && state != BossState.CastDeathBall && state != BossState.CastPillar)
        {
            if (actionRoutine != null)
            {
                StopCoroutine(actionRoutine);
                actionRoutine = null;
            }
            state = BossState.Hurt;
            hurtUntil = Time.time + 0.14f;
        }
        StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        if (spriteRenderer != null)
            spriteRenderer.color = new Color(1f, 0.42f, 0.55f, 1f);
        yield return new WaitForSeconds(0.08f);
        if (spriteRenderer != null)
            spriteRenderer.color = BodyColor;
    }

    private void OnDisable()
    {
        if (state == BossState.CastPillar)
        {
            if (actionRoutine != null) StopCoroutine(actionRoutine);
            actionRoutine = null;
            ClearActiveTelegraph();
            state = BossState.Chase;
        }
        PlayerStatusHUD2D.HideBossBar();
    }

    private void Die()
    {
        PlayerStatusHUD2D.HideBossBar();
        ClearActiveTelegraph();
        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
            actionRoutine = null;
        }
        isDashEvading = false;

        state = BossState.Dead;
        stunnedUntil = 0f;
        if (stunRenderer != null)
            stunRenderer.gameObject.SetActive(false);
        if (auraRenderer != null)
            auraRenderer.gameObject.SetActive(false);
        if (lightningRenderer != null)
            lightningRenderer.gameObject.SetActive(false);
        if (bossCollider != null)
            bossCollider.enabled = false;
        if (spriteRenderer != null)
            spriteRenderer.enabled = false;
        if (healthBarCanvas != null)
            healthBarCanvas.SetActive(false);

        StartCoroutine(PlayExplosionBurst(transform.position + Vector3.up * 0.9f, GoldenTitleColor, 3.6f));
        StartCoroutine(PlayShockwaveBurst(transform.position + Vector3.up * 0.9f, GoldenTitleColor, 4.2f));

        int gold = Random.Range(900, 1201);
        LootDrop2D.Spawn(transform.position, LootDrop2D.LootType.Gold, gold);
        LootDrop2D.Spawn(transform.position + Vector3.right * 0.35f, LootDrop2D.LootType.SenzuBean, 1);
        LootDrop2D.Spawn(transform.position + Vector3.left * 0.35f, LootDrop2D.LootType.SenzuBean, 1);

        FloatingText2D.Spawn(transform.position + Vector3.up * 2.1f, "CHIẾN THẮNG GOLDEN FRIEZA!",
            GoldenTitleColor, 28, 2.2f);

        PlayerStats2D stats = FindAnyObjectByType<PlayerStats2D>();
        if (stats != null)
            stats.AddPower(500);

        OnDefeated?.Invoke();

    }

    private void ScheduleNextDashCooldown()
    {
        float cdScale = isGoldenForm ? 0.65f : (isTransformed ? 0.78f : 1f);
        nextDashTime = Time.time + Random.Range(dashCooldownMin, dashCooldownMax) * cdScale;
    }

    private void MoveToward(Vector3 target, float speed)
    {
        Vector3 pos = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        pos.x = Mathf.Clamp(pos.x, minWorldX, maxWorldX);
        pos.y = Mathf.Clamp(pos.y, minWorldY, maxWorldY);
        transform.position = pos;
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
            ghostRenderers[i].color = isGoldenForm
                ? new Color(1f, 0.85f, 0.25f, 0.65f)
                : new Color(0.82f, 0.35f, 1f, 0.58f);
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
                float a = (ghostTimers[i] / GhostLifetime) * 0.62f;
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
        if (hasEngagedPlayer && !IsDead)
        {
            PlayerStatusHUD2D.ShowBossBar(FormTitle, currentHealth, maxHealth);
        }
    }
}
