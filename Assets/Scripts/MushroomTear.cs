
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class MushroomTear : MonoBehaviour
{
    [Header("Mushroom Sprites")]
    [SerializeField]
    private Sprite[] tearSprites = new Sprite[5];
    private IngredientData variety;
    private float tearEffort;
    private float pullSide, pullBend;

    [Header("Final Mushroom Halves")]
    [SerializeField] private Sprite leftHalf;
    [SerializeField] private Sprite rightHalf;

    [Header("Half Positions")]
    [SerializeField] private float halfDistance = 0.5f;

    [Header("Tear Settings")]
    [SerializeField] private float progressPerPress = 12f;
    [SerializeField] private float recoveryDelay = 0.15f;

    [Header("Recovery Speed")]
    [SerializeField] private float fastRecovery = 150f;
    [SerializeField] private float slowRecovery = 55f;

    [Header("Smooth Stretching")]
    [SerializeField] private float maxStretchX = 1.18f;
    [SerializeField] private float minStretchY = 0.94f;
    [SerializeField] private float stretchSmoothness = 12f;

    [Header("Final Tear")]
    [SerializeField] private float finalReturnSpeed = 18f;

    [Header("Potion Shop Integration")]
    [SerializeField] private Collider2D processingArea;
    [SerializeField] private IngredientManager ingredientManager;
    [SerializeField] private Collider2D cauldronCollider;

    private Camera mainCamera;
    private Collider2D mushroomCollider;

    private SpriteRenderer spriteRenderer;
    private readonly Vector3[] cutPositions = new Vector3[2];

    private float tearProgress;
    private float lastPressTime;

    private bool isSelected;
    private bool isTorn;
    private bool isAddedToCauldron;

    private bool isDraggingIngredient;
    private bool isDraggingHalves;

    private Vector3 originalScale;
    private Vector3 originalPosition;
    private Vector3 dragOffset;

    private Vector3 localGrip;

    private readonly List<Transform> halves =
        new List<Transform>();

    public bool IsSelected => isSelected;
    public bool IsTorn => isTorn;
    public bool IsAddedToCauldron => isAddedToCauldron;

    // ======================================
    // INITIALIZATION
    // ======================================

    internal void Configure(IngredientData data)
    {
        variety = data;
        if (data.processed.Length < 7 || !data.whole) return;
        tearSprites = new[] { data.processed[0], data.processed[1], data.processed[2], data.processed[3], data.processed[4] };
        leftHalf = data.processed[5];
        rightHalf = data.processed[6];
        progressPerPress = 100f / Mathf.Max(2, data.actions);

        GetComponent<SpriteRenderer>().sprite = data.whole;
    }

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        mushroomCollider = GetComponent<Collider2D>();

        originalScale = transform.localScale;
        originalPosition = transform.position;

        lastPressTime = Time.time;
    }

    void Start()
    {
        mainCamera = Camera.main;

        if (mushroomCollider == null)
        {
            Debug.LogError(
                name + ": Collider2D is missing!"
            );
        }

        if (processingArea == null)
        {
            Debug.LogError(
                name + ": Processing Area is not assigned!"
            );
        }

        if (ingredientManager == null)
        {
            Debug.LogError(
                name + ": IngredientManager is not assigned!"
            );
        }
    }

    // ======================================
    // UPDATE
    // ======================================

    void Update()
    {
        if (RecipeJournal.BlocksBrewingInput)
        {
            return;
        }
        if (Mouse.current == null ||
            mainCamera == null ||
            isAddedToCauldron)
        {
            return;
        }

        // Before selection, only dragging works.
        if (!isSelected)
        {
            HandleIngredientDragging();
            return;
        }

        // The mouse and Space use the same stretch animation.
        if (!isTorn)
        {
            HandleTearing();
            if (isTorn) return;
            UpdateSprite();
            UpdateStretch();
            return;
        }

        // After tearing, finish the visual
        // transition and allow transferring.
        UpdateFinalTear();
        HandleHalvesTransfer();
    }

    // ======================================
    // DRAG WHOLE MUSHROOM TO BOARD
    // ======================================

    void HandleIngredientDragging()
    {
        if (processingArea == null ||
            mushroomCollider == null)
        {
            return;
        }

        Vector3 mouse = GetMouseWorldPosition();

        if (ShopMotion.WorldPress &&
            mushroomCollider.OverlapPoint(mouse))
        {
            isDraggingIngredient = true;

            dragOffset =
                transform.position - mouse;
        }

        if (isDraggingIngredient &&
            Mouse.current.leftButton.isPressed)
        {
            Vector3 target = mouse + dragOffset;

            target.z = originalPosition.z;

            transform.position = target;
            ingredientManager?.DiscardBin?.GuideDrop(processingArea, transform.position);
        }

        if (isDraggingIngredient &&
            Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDraggingIngredient = false;

            bool insideBoard =
                processingArea.OverlapPoint(
                    transform.position
                );

            if (insideBoard &&
                ingredientManager != null &&
                ingredientManager.TrySelectIngredient(name, spriteRenderer))
            {
                isSelected = true;

                // The mushroom is centered
                // on its own working surface.
                Vector3 boardCenter =
                    processingArea.bounds.center;

                transform.position = new Vector3(
                    boardCenter.x,
                    boardCenter.y,
                    originalPosition.z
                );

                lastPressTime = Time.time;

                Debug.Log(
                    name + " placed on cutting board!"
                );
            }
            else
            {
                ShopMotion.Settle(transform, originalPosition);
            }
        }
    }

    // ======================================
    // ORIGINAL TEAR MECHANIC
    // ======================================

    void HandleTearing()
    {
        bool click = ShopMotion.WorldPress &&
            mushroomCollider.OverlapPoint(GetMouseWorldPosition());
        bool key = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        if (click || key)
        {
            ingredientManager?.DiscardBin?.ReleasePreview(gameObject);
            pullSide = click ? Mathf.Clamp((GetMouseWorldPosition().x - spriteRenderer.bounds.center.x) /
                Mathf.Max(.12f, spriteRenderer.bounds.extents.x), -1, 1) : 0;
            tearEffort = Mathf.Min(tearEffort + progressPerPress, 100f);
            tearProgress = tearEffort;
            lastPressTime = Time.time;

            if (tearEffort >= 100f)
            {
                if (leftHalf == null ||
                    rightHalf == null)
                {
                    Debug.LogError(
                        name +
                        ": Assign both mushroom halves!"
                    );

                    tearProgress = 99f;
                    return;
                }

                tearProgress = 100f;

                // Keep the current bend and stretch when switching to the two pieces.
                CreateHalves();

                isTorn = true;
                ShopJuice.Material(spriteRenderer, transform.position, new Color32(204,175,221,255), .8f);
                NarrativeManager.IngredientProcessed();
                ShopActionAudio.PlayIngredient(ShopActionAudio.Cue.MushroomTorn, variety);

                Debug.Log(
                    name + ": mushroom torn! 1/1"
                );

                return;
            }
            ShopActionAudio.PlayIngredient(ShopActionAudio.Cue.MushroomPull, variety);
        }

        // The stalk springs back between pulls while the tear retains its progress.
        if (Time.time - lastPressTime > recoveryDelay)
        {
            float recoverySpeed = Mathf.Lerp(
                fastRecovery,
                slowRecovery,
                tearProgress / 100f
            );

            tearProgress = Mathf.Max(
                tearEffort * .34f,
                tearProgress -
                recoverySpeed * Time.deltaTime
            );
        }
    }

    // ======================================
    // ORIGINAL SPRITE ANIMATION
    // ======================================

    void UpdateSprite()
    {
        if (isTorn || tearEffort <= 0 || tearSprites == null || tearSprites.Length < 2) return;
        // Recovery flexes the stalk but cannot close a cut. Draw exactly one frame.
        int index = Mathf.Clamp(Mathf.CeilToInt(tearEffort * (tearSprites.Length - 1) / 100f),
            1, tearSprites.Length - 1);
        spriteRenderer.sprite = tearSprites[index];
    }

    // ======================================
    // ORIGINAL STRETCH ANIMATION
    // ======================================

    void UpdateStretch()
    {
        float progress =
            tearProgress / 100f;

        Vector3 targetScale =
            new Vector3(
                originalScale.x *
                    Mathf.Lerp(
                        1f,
                        maxStretchX,
                        progress
                    ),

                originalScale.y *
                    Mathf.Lerp(
                        1f,
                        minStretchY,
                        progress
                    ),

                originalScale.z
            );

        float factor =
            1f - Mathf.Exp(
                -stretchSmoothness *
                Time.deltaTime
            );

        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, factor);
        float bend = (Time.time - lastPressTime) < .17f ? pullSide * (4 + progress * 7) : 0;
        pullBend = Mathf.Lerp(pullBend, bend, factor);
        transform.localRotation = Quaternion.Euler(0, 0, pullBend);
    }

    // ======================================
    // FINAL TEAR ANIMATION
    // ======================================

    void UpdateFinalTear()
    {
        float factor =
            1f - Mathf.Exp(
                -finalReturnSpeed *
                Time.deltaTime
            );

        transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.identity, factor);
        transform.localScale =
            Vector3.Lerp(
                transform.localScale,
                originalScale,
                factor
            );

        if (Vector3.Distance(
            transform.localScale,
            originalScale
        ) < 0.001f)
        {
            transform.localScale =
                originalScale;
        }
    }

    // ======================================
    // CREATE TWO MUSHROOM HALVES
    // ======================================

    void CreateHalves()
    {
        spriteRenderer.enabled = false;

        // Whole mushroom is no longer clickable.
        if (mushroomCollider != null)
            mushroomCollider.enabled = false;

        halves.Clear();

        CreateHalf("Mushroom_Left", leftHalf, -1);
        CreateHalf("Mushroom_Right", rightHalf, 1);
    }

    void CreateHalf(string objectName, Sprite sprite, int side)
    {
        GameObject half = new GameObject(objectName);
        half.transform.SetParent(transform, false);

        // Dreamcap halves are slices of the same 468x320 drawing as the last tear frame.
        // Preserve each slice's actual pivot, including the slight asymmetric cut.
        Sprite last = tearSprites[tearSprites.Length - 1];
        Vector2 at = new Vector2(side * halfDistance, 0);
        if (last && leftHalf.texture == rightHalf.texture)
            at = (sprite.rect.position + sprite.pivot - last.pivot) / sprite.pixelsPerUnit;
        else if (last)
            at.x = side * (last.bounds.extents.x - sprite.bounds.extents.x);
        cutPositions[halves.Count] = at;
        half.transform.localPosition = at;

        half.transform.localRotation =
            Quaternion.identity;

        half.transform.localScale =
            Vector3.one;

        SpriteRenderer sr =
            half.AddComponent<SpriteRenderer>();

        sr.sprite = sprite;

        sr.sortingLayerID =
            spriteRenderer.sortingLayerID;

        sr.sortingOrder =
            spriteRenderer.sortingOrder;

        sr.color =
            spriteRenderer.color;

        half.AddComponent<PolygonCollider2D>();

        halves.Add(half.transform);
    }

    // ======================================
    // DRAG BOTH HALVES TO CAULDRON
    // ======================================

    void HandleHalvesTransfer()
    {
        if (halves.Count != 2 ||
            cauldronCollider == null)
        {
            return;
        }

        Vector3 mouse =
            GetMouseWorldPosition();

        if (ShopMotion.WorldPress)
        {
            if (IsMouseOverHalf(mouse))
            {
                isDraggingHalves = true;

                // Track the grabbed point as the stretched parent relaxes under the cursor.
                localGrip = transform.InverseTransformPoint(mouse);
            }
        }

        if (isDraggingHalves &&
            Mouse.current.leftButton.isPressed)
        {
            if (cauldronCollider && cauldronCollider.OverlapPoint(mouse))
                ingredientManager?.ShowCauldronDropTarget();
            Vector3 movement = mouse - transform.TransformPoint(localGrip);

            Vector3 delta = transform.InverseTransformVector(movement);
            localGrip += delta;
            foreach (Transform half in halves)
                half.localPosition += delta;
        }

        if (isDraggingHalves &&
            Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDraggingHalves = false;
            if (ingredientManager != null && ingredientManager.TryDropInBin(gameObject, mouse))
                return;

            if (cauldronCollider.OverlapPoint(mouse))
            {
                AddToCauldron(mouse);
            }
            else
            {
                ResetHalvesToBoard();
            }
        }
    }

    bool IsMouseOverHalf(Vector3 mouse)
    {
        foreach (Transform half in halves)
        {
            if (half == null)
                continue;

            Collider2D col =
                half.GetComponent<Collider2D>();

            if (col != null &&
                col.OverlapPoint(mouse))
            {
                return true;
            }
        }

        return false;
    }

    void ResetHalvesToBoard()
    {
        if (processingArea == null ||
            halves.Count != 2)
        {
            return;
        }

        for (int i = 0; i < halves.Count; i++)
            halves[i].localPosition = cutPositions[i];
    }

    // ======================================
    // ADD MUSHROOM TO CAULDRON
    // ======================================

    void AddToCauldron(Vector3 dropPoint)
    {
        if (isAddedToCauldron)
            return;

        isAddedToCauldron = true;

        // Register the same ingredient name
        // used by the existing recipe system.
        if (ingredientManager != null)
        {
            ingredientManager.AddIngredientToCauldron(
                gameObject.name, dropPoint
            );
        }

        foreach (Transform half in halves)
        {
            if (half != null)
                Destroy(half.gameObject);
        }

        halves.Clear();

        Debug.Log(
            name + " added to cauldron!"
        );
    }

    // ======================================
    // NEW INPUT SYSTEM
    // ======================================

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
