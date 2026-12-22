
using UnityEngine;
using UnityEngine.InputSystem;

public class DragIngredient : MonoBehaviour
{
    [Header("Ingredient")]
    public Collider2D mortarCollider;
    public IngredientManager ingredientManager;

    [Header("Bottle Filling")]
    public GrindIngredient grindIngredient;
    public Collider2D bottleCollider;
    public Transform bottleLiquid;
    public float fillingTime = 3f;
    [SerializeField] private AudioClip bottlePouringSound;
    [Range(0f, 1f)] [SerializeField] private float pouringVolume = 0.34f;
    private AudioSource pouringAudio;
    private bool pouringSoundRequested;
    private bool appliedLiquidColor;

    [Header("Liquid Surface")]
    public Transform liquidTop;

    [Tooltip("Adjust the wave position relative to liquid surface")]
    public float waveYOffset = 0f;

    [Tooltip("How far the wave gently moves up and down")]
    public float waveAmplitude = 0.008f;

    public float waveSpeed = 3f;
    public float waveRotation = 1.5f;

    [Header("Bottle Cork")]
    public Transform bottleCork;
    public Transform corkPoint;
    public float corkSnapDistance = 0.6f;

    private Camera mainCamera;
    private Collider2D ingredientCollider;

    private bool isDragging;
    private bool isInMortar;

    private Vector3 startPosition;
    private Vector3 offset;

    private bool isFilling;
    private bool bottleFilled;
    private float fillProgress, flow, wavePhase, nextPourSpark;

    private SpriteRenderer liquidRenderer;
    private SpriteRenderer topRenderer;
    private SpriteRenderer bottleRenderer;
    private BottleLight bottleLight;

    private Vector3 liquidFullScale;
    private Vector3 liquidFullPosition;

    private Vector3 topFullScale;
    private Vector3 topFullPosition;
    private Quaternion topOriginalRotation;

    private float liquidBottomY;
    private float liquidFullTopY;
    private float liquidBaseAlpha;
    private float topBaseAlpha;

    private bool isDraggingCork;
    private bool corkPlaced;

    private Vector3 corkStartPosition;
    private Vector3 corkOffset;
    private Collider2D corkCollider;

    public bool IsInMortar => isInMortar;
    public bool IsBottleFilled => bottleFilled;
    public bool IsCorkPlaced => corkPlaced;
    internal bool IsCorkSettled { get; private set; }
    internal bool IngredientOnly { get; set; }

    void Start()
    {
        mainCamera = Camera.main;

        ingredientCollider = GetComponent<Collider2D>();
        startPosition = transform.position;
        if (IngredientOnly) return;

        InitializeLiquid();
        if (bottleCollider && bottleCollider.TryGetComponent(out bottleRenderer))
            bottleLight = new BottleLight(bottleRenderer);
        if (bottlePouringSound != null)
        {
            pouringAudio = gameObject.AddComponent<AudioSource>();
            pouringAudio.playOnAwake = false;
            pouringAudio.loop = true;
            pouringAudio.clip = bottlePouringSound;
            pouringAudio.volume = pouringVolume;
        }

        if (bottleCork != null)
        {
            corkStartPosition = bottleCork.position;
            corkCollider =
                bottleCork.GetComponent<Collider2D>();
        }
    }

    void Update()
    {
        UpdatePouringVolume();
        if (RecipeJournal.BlocksBrewingInput)
        {
            isFilling = false;
            SetPouringSound(false);
            SetPourVisual(false, false);
            return;
        }
        if (Mouse.current == null || mainCamera == null)
        {
            SetPouringSound(false);
            SetPourVisual(false, false);
            return;
        }

        HandleIngredientDragging();
        if (!IngredientOnly)
        {
            HandleBottleFilling();
            if (fillProgress > 0) UpdateLiquidVisuals();
            HandleCorkDragging();
        }
    }

    // ==================================
    // INGREDIENT DRAGGING
    // ==================================

    void HandleIngredientDragging()
    {
        if (isInMortar || ingredientCollider == null)
            return;

        Vector3 mouse = GetMouseWorldPosition();

        if (ShopMotion.WorldPress &&
            ingredientCollider.OverlapPoint(mouse))
        {
            isDragging = true;
            offset = transform.position - mouse;
        }

        if (isDragging && Mouse.current.leftButton.isPressed)
        {
            Vector3 target = mouse + offset;
            target.z = transform.position.z;

            transform.position = target;
            ingredientManager?.DiscardBin?.GuideDrop(mortarCollider, transform.position);
        }

        if (isDragging &&
            Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDragging = false;

            if (mortarCollider != null &&
                mortarCollider.OverlapPoint(transform.position))
            {
                bool accepted =
                    ingredientManager != null &&
                    ingredientManager.TrySelectIngredient(name, GetComponent<SpriteRenderer>());

                if (accepted)
                {
                    Vector3 target = mortarCollider.bounds.center;

                    target.z = transform.position.z;
                    transform.position = target;

                    isInMortar = true;

                    Debug.Log("Herb placed in mortar!");
                }
                else
                {
                    ShopMotion.Settle(transform, startPosition);
                }
            }
            else
            {
                ShopMotion.Settle(transform, startPosition);
            }
        }
    }

    // ==================================
    // INITIAL LIQUID SETUP
    // ==================================

    // The herb also owns the shared bottle. A replacement must see the
    // authored sizes, even after repeatedly discarding herbs from the mortar.
    internal void RestoreStationVisuals()
    {
        if (liquidRenderer)
        {
            bottleLiquid.localScale = liquidFullScale;
            bottleLiquid.localPosition = liquidFullPosition;
            PotionLiquidColor.SetMotion(liquidRenderer, Vector4.zero);
            SetAlpha(liquidRenderer, liquidBaseAlpha);
        }
        if (topRenderer)
        {
            liquidTop.localScale = topFullScale;
            liquidTop.localPosition = topFullPosition;
            liquidTop.localRotation = topOriginalRotation;
            SetAlpha(topRenderer, topBaseAlpha);
        }
    }

    void InitializeLiquid()
    {
        if (bottleLiquid == null)
        {
            Debug.LogWarning("BottleLiquid is missing!");
            return;
        }

        liquidRenderer =
            bottleLiquid.GetComponent<SpriteRenderer>();

        if (liquidRenderer == null ||
            liquidRenderer.sprite == null)
        {
            Debug.LogWarning(
                "BottleLiquid needs a SpriteRenderer and sprite!"
            );
            return;
        }

        // Save the exact size and position
        // that you adjusted in the Inspector.
        liquidFullScale = bottleLiquid.localScale;
        liquidFullPosition = bottleLiquid.localPosition;

        liquidBaseAlpha = liquidRenderer.color.a;
        liquidRenderer.enabled = true;

        Sprite sprite = liquidRenderer.sprite;

        // Determine the visible bottom and top
        // using the original sprite dimensions.
        float bottomOffset =
            sprite.bounds.min.y * liquidFullScale.y;

        float topOffset =
            sprite.bounds.max.y * liquidFullScale.y;

        liquidBottomY =
            liquidFullPosition.y + bottomOffset;

        liquidFullTopY =
            liquidFullPosition.y + topOffset;

        if (liquidTop != null)
        {
            topRenderer =
                liquidTop.GetComponent<SpriteRenderer>();

            topFullScale = liquidTop.localScale;
            topFullPosition = liquidTop.localPosition;
            topOriginalRotation = liquidTop.localRotation;

            if (topRenderer != null)
            {
                topBaseAlpha = topRenderer.color.a;
                topRenderer.enabled = true;
            }
        }

        fillProgress = 0f;
        UpdateLiquidVisuals();
    }

    // ==================================
    // BOTTLE FILLING
    // ==================================

    void HandleBottleFilling()
    {
        if (grindIngredient == null ||
            !grindIngredient.IsPotionReady ||
            bottleCollider == null ||
            bottleLiquid == null ||
            liquidRenderer == null ||
            bottleFilled)
        {
            SetPouringSound(false);
            SetPourVisual(false, false);
            return;
        }

        Vector3 mouse = GetMouseWorldPosition();

        // Capture a valid press. A small sideways drift should not interrupt the pour.
        if (ShopMotion.WorldPress)
            isFilling = bottleCollider.OverlapPoint(mouse);
        if (!Mouse.current.leftButton.isPressed)
            isFilling = false;

        bool pouring = SetPourVisual(isFilling, !isFilling);
        SetPouringSound(pouring);
        float dt = Time.deltaTime;
        flow = Mathf.Lerp(flow, pouring ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));
        if (pouring)
        {
            if (!appliedLiquidColor && ingredientManager != null)
            {
                PotionLiquidColor.Apply(liquidRenderer, ingredientManager.MixedPigment);
                PotionLiquidColor.Apply(topRenderer, ingredientManager.MixedPigment);
                appliedLiquidColor = true;
            }

            float duration = Mathf.Max(.1f, fillingTime * .65f);
            fillProgress = Mathf.Min(1f, fillProgress + flow * dt / duration);
            if (fillProgress >= 1f)
            {
                bottleFilled = true;
                isFilling = false;
                SetPouringSound(false);
                SetPourVisual(false, false);

                ShopActionAudio.Play(ShopActionAudio.Cue.BottleFilled);
                ShopJuice.BottleMagic(bottleRenderer, false);
                Debug.Log("Potion bottled!");
            }
        }
    }

    private bool SetPourVisual(bool held, bool hint)
    {
        if (IngredientOnly) return false;
        bottleLight?.Show(hint, bottleFilled && isActiveAndEnabled && !RecipeJournal.BlocksBrewingInput);
        if (ingredientManager) ingredientManager.SetBottleFilling(held);
        return held;
    }

    private void SetPouringSound(bool pouring)
    {
        if (pouringAudio == null || pouringSoundRequested == pouring)
            return;

        pouringSoundRequested = pouring;
        if (pouring && !pouringAudio.isPlaying)
        {
            pouringAudio.volume = 0;
            // Skip the quiet lead-in so the stream starts with the first visible drop.
            pouringAudio.time = Mathf.Min(.45f, bottlePouringSound.length * .2f);
            pouringAudio.Play();
        }
    }

    private void UpdatePouringVolume()
    {
        if (!pouringAudio || !pouringAudio.isPlaying) return;
        pouringAudio.pitch = Mathf.Lerp(.84f, .96f, fillProgress);
        pouringAudio.volume = Mathf.MoveTowards(pouringAudio.volume, pouringSoundRequested ? pouringVolume : 0, Time.unscaledDeltaTime * 6);
        if (!pouringSoundRequested && pouringAudio.volume <= 0) pouringAudio.Stop();
    }

    private void OnDestroy()
    {
        bottleLight?.Dispose();
    }

    private void OnDisable()
    {
        pouringSoundRequested = false;
        if (pouringAudio) pouringAudio.Stop();
        bottleLight?.Show(false, false);
        if (!IngredientOnly && ingredientManager) ingredientManager.SetBottleFilling(false);
    }

    // ==================================
    // LIQUID GROWTH
    // ==================================

    void UpdateLiquidVisuals()
    {
        if (!liquidRenderer || !liquidRenderer.sprite) return;
        float alpha = Mathf.SmoothStep(0, 1, fillProgress / .09f);
        float level = Mathf.Lerp(.058f, .934f, fillProgress);
        if (bottleFilled)
            flow *= Mathf.Exp(-4.5f * Time.deltaTime);
        wavePhase += Time.deltaTime * waveSpeed * (1f + flow);
        float energy = (.12f + .88f * flow) * alpha;
        float wave = Mathf.Sin(wavePhase) * waveAmplitude * energy;
        float height = liquidFullTopY - liquidBottomY;
        float surfaceY = liquidBottomY + level * height + wave + waveYOffset;
        float cutoff = (surfaceY - liquidBottomY) / Mathf.Max(.01f, height);
        PotionLiquidColor.SetMotion(liquidRenderer, new Vector4(0, 0, cutoff, 2));
        SetAlpha(liquidRenderer, liquidBaseAlpha * alpha);

        if (!topRenderer || !topRenderer.sprite) return;
        // The rounded foot is narrower. Let the meniscus spread as the bottle fills.
        float foot = Mathf.SmoothStep(0f, 1f, fillProgress / .135f);
        liquidTop.localScale = Vector3.Scale(topFullScale, new Vector3(.74f + .26f * foot, .66f + .26f * flow, 1));
        float centerOffset = topRenderer.sprite.bounds.center.y * liquidTop.localScale.y;
        liquidTop.localPosition = new Vector3(topFullPosition.x, surfaceY - centerOffset, topFullPosition.z);
        liquidTop.localRotation = topOriginalRotation *
            Quaternion.Euler(0f, 0f, Mathf.Sin(wavePhase * .85f) * waveRotation * energy);
        SetAlpha(topRenderer, topBaseAlpha * alpha);
        if (isFilling && fillProgress > .06f && Time.time >= nextPourSpark)
        {
            nextPourSpark = Time.time + .21f;
            var b = topRenderer.bounds;
            ShopJuice.Glints(bottleRenderer, b.center, new Vector2(b.extents.x * .82f, .075f), 3, .18f);
        }
    }

    void SetAlpha(SpriteRenderer renderer, float alpha)
    {
        if (renderer == null)
            return;

        Color color = renderer.color;
        color.a = Mathf.Clamp01(alpha);
        renderer.color = color;
    }

    // ==================================
    // CORK DRAGGING
    // ==================================

    void HandleCorkDragging()
    {
        if (!bottleFilled ||
            corkPlaced ||
            bottleCork == null ||
            corkPoint == null ||
            corkCollider == null)
        {
            return;
        }

        Vector3 mouse = GetMouseWorldPosition();

        if (ShopMotion.WorldPress &&
            corkCollider.OverlapPoint(mouse))
        {
            isDraggingCork = true;
            corkOffset = bottleCork.position - mouse;
        }

        if (isDraggingCork && Mouse.current.leftButton.isPressed)
        {
            Vector3 target = mouse + corkOffset;

            bottleCork.position = new Vector3(
                target.x,
                target.y,
                corkStartPosition.z
            );
        }

        if (isDraggingCork &&
            Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDraggingCork = false;

            float distance = Vector2.Distance(
                bottleCork.position,
                corkPoint.position
            );

            if (distance <= corkSnapDistance)
            {
                ShopMotion.Settle(bottleCork, new Vector3(corkPoint.position.x, corkPoint.position.y,
                    corkStartPosition.z), .16f, .045f, onFinish: () =>
                {
                    ShopActionAudio.Play(ShopActionAudio.Cue.Cork);
                    ShopJuice.BottleMagic(bottleRenderer, true);
                    IsCorkSettled = true;
                    if (ingredientManager) AlchemySession.MarkBrewed(ingredientManager.Batch);
                });

                corkPlaced = true;
                NarrativeManager.PotionBrewed(ingredientManager.Batch);

                Debug.Log(
                    "Potion complete! Bottle sealed!"
                );
            }
            else
            {
                ShopMotion.Settle(bottleCork, corkStartPosition);
            }
        }
    }

    // ==================================
    // MOUSE
    // ==================================

    Vector3 GetMouseWorldPosition()
    {
        Vector2 screen =
            Mouse.current.position.ReadValue();

        return mainCamera.ScreenToWorldPoint(
            new Vector3(
                screen.x,
                screen.y,
                -mainCamera.transform.position.z
            )
        );
    }
}
