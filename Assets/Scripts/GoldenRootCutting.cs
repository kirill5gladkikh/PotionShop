
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GoldenRootCutting : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private SpriteRenderer mainRenderer;
    [SerializeField] private Collider2D rootCollider;
    [SerializeField] private Collider2D cuttingBoard;
    [SerializeField] private Collider2D cauldronCollider;
    [SerializeField] private IngredientManager ingredientManager;
    [SerializeField] private Transform cuttingKnife;
    [SerializeField] private SpriteRenderer cutGuide;
    [SerializeField] private AudioClip cuttingSound;
    [Range(0f, 1f)] [SerializeField] private float cuttingVolume = 0.68f;
    private AudioSource cuttingAudio;

    [Header("Knife Swipe Trail")]
    [SerializeField] private Color swipeColor = new Color(1f, .96f, .84f, .88f);
    [Min(.01f)] [SerializeField] private float swipeWidth = .30f;
    [Min(.02f)] [SerializeField] private float swipeFadeTime = .15f;
    [Range(0, 8)] [SerializeField] private int swipeSmoothing = 5;

    [Header("Sprites")]
    [SerializeField] private Sprite wholeSprite;

    [Tooltip("Two sprites after the first cut")]
    [SerializeField]
    private Sprite[] firstCutSprites =
        new Sprite[2];

    [Tooltip("Three sprites after the second cut")]
    [SerializeField]
    private Sprite[] secondCutSprites =
        new Sprite[3];

    [Tooltip("Four pieces before final rotation")]
    [SerializeField]
    private Sprite[] thirdCutSprites =
        new Sprite[4];

    [Tooltip("Four final sprites from the bottom row")]
    [SerializeField]
    private Sprite[] finalSliceSprites =
        new Sprite[4];

    [Header("Cut Guide Positions")]
    [Range(0f, 1f)]
    [SerializeField] private float firstCutX = 0.28f;

    [Range(0f, 1f)]
    [SerializeField] private float secondCutX = 0.49f;

    [Range(0f, 1f)]
    [SerializeField] private float thirdCutX = 0.71f;

    [SerializeField] private float guideYOffset = 0f;

    [Header("Guide Pulse")]
    [Range(0f, 1f)]
    [SerializeField] private float guideMinAlpha = 0.35f;

    [Range(0f, 1f)]
    [SerializeField] private float guideMaxAlpha = 1f;

    [SerializeField] private float guidePulseSpeed = 2.2f;

    [Header("Cut Detection")]
    [SerializeField] private float minimumCutDistance = 0.25f;

    [Range(0.01f, 0.25f)]
    [SerializeField] private float cutToleranceFraction = 0.08f;

    [Header("Piece Layout")]
    [SerializeField] private float firstCutSpread = 1.08f;
    [SerializeField] private float secondCutSpread = 1.12f;
    [SerializeField] private float thirdCutSpread = 1.18f;
    [SerializeField] private float finalCutSpread = 1.18f;
    [SerializeField] private float pieceGapFraction = 0.045f;

    [Header("Smooth Final Transition")]
    [SerializeField] private float finalTransitionDuration = 0.7f;

    [Range(0f, 1f)]
    [SerializeField] private float crossfadeStart = 0.25f;

    [Range(0f, 1f)]
    [SerializeField] private float crossfadeEnd = 0.85f;

    [SerializeField] private float finalOutwardOffset = 0.06f;
    [SerializeField] private float finalVerticalJitter = 0.02f;

    [Header("Final Piece Rotation")]
    [SerializeField] private float firstPieceRotation = -6f;
    [SerializeField] private float secondPieceRotation = -3f;
    [SerializeField] private float thirdPieceRotation = 4f;
    [SerializeField] private float fourthPieceRotation = 7f;

    private enum RootStage
    {
        Whole,
        FirstCut,
        SecondCut,
        AnimatingToFinal,
        FinalReady
    }

    private RootStage stage = RootStage.Whole;

    private Camera mainCamera;
    private SpriteRenderer knifeRenderer;

    private Vector3 startPosition;
    private Vector3 boardPosition;
    private Vector3 dragOffset;
    private Vector3 transferDragOffset;
    private Vector3 cutStartMouse;

    private bool isDraggingRoot;
    private bool isDraggingFinalGroup;
    private bool isSelected;
    private bool isAddedToCauldron;
    private bool isCutting;
    private bool finalTransitionFinished;

    private float knifeZ;
    private float rootWorldWidth;

    private readonly List<RootPiece> spawnedPieces =
        new List<RootPiece>();

    private class RootPiece
    {
        public GameObject objectRoot;
        public SpriteRenderer beforeRenderer;
        public SpriteRenderer afterRenderer;
        public Collider2D collider;
    }

    private struct LayoutData
    {
        public Vector3[] localPositions;
        public Vector3 localScale;
    }

    // =====================================
    // INITIALIZATION
    // =====================================

    internal void Configure(IngredientData data)
    {
        if (cutGuide)
        {
            var personalGuide = new GameObject("Cut guide").AddComponent<SpriteRenderer>();
            personalGuide.transform.SetParent(transform, false);
            Vector3 scale = transform.lossyScale;
            Vector3 guideScale = cutGuide.transform.lossyScale;
            personalGuide.transform.localScale = new Vector3(guideScale.x / scale.x, guideScale.y / scale.y, 1);
            personalGuide.sprite = cutGuide.sprite;
            personalGuide.sharedMaterial = cutGuide.sharedMaterial;
            personalGuide.sortingLayerID = cutGuide.sortingLayerID;
            personalGuide.sortingOrder = cutGuide.sortingOrder;
            personalGuide.color = cutGuide.color;
            personalGuide.enabled = false;
            cutGuide = personalGuide;
        }
        if (data.processed.Length < 13 || !data.whole) return;
        wholeSprite = data.whole;
        GetComponent<SpriteRenderer>().sprite = wholeSprite;
        firstCutSprites = new[] { data.processed[0], data.processed[1] };
        secondCutSprites = new[] { data.processed[2], data.processed[3], data.processed[4] };
        thirdCutSprites = new[] { data.processed[5], data.processed[6], data.processed[7], data.processed[8] };
        finalSliceSprites = new[] { data.processed[9], data.processed[10], data.processed[11], data.processed[12] };
        if (data.controlPoints.Length >= 3)
        {
            firstCutX = data.controlPoints[0].x;
            secondCutX = data.controlPoints[1].x;
            thirdCutX = data.controlPoints[2].x;
        }
        if (data.processingSound) cuttingSound = data.processingSound;
        cuttingVolume = data.soundVolume;
        finalTransitionDuration = Mathf.Max(.3f, data.animationSeconds * 8);
        cutPitch = data.soundPitch;
    }

    private float cutPitch = 1f;

    void Start()
    {
        mainCamera = Camera.main;
        if (cuttingSound != null)
        {
            cuttingAudio = gameObject.AddComponent<AudioSource>();
            cuttingAudio.playOnAwake = false;
        }

        if (mainRenderer == null)
            mainRenderer = GetComponent<SpriteRenderer>();

        if (rootCollider == null)
            rootCollider = GetComponent<Collider2D>();

        if (mainRenderer != null && wholeSprite != null)
        {
            mainRenderer.sprite = wholeSprite;
            mainRenderer.enabled = true;
        }

        if (cuttingKnife != null)
        {
            knifeRenderer =
                cuttingKnife.GetComponent<SpriteRenderer>();

            knifeZ = cuttingKnife.position.z;
            if (knifeRenderer && knifeRenderer.sprite)
            {
                Bounds art = knifeRenderer.sprite.bounds;
                knifePoint = new Vector3(art.max.x - .008f * art.size.x, art.min.y + .65f * art.size.y, 0);
            }
            HideKnife();
        }

        if (cutGuide != null)
        {
            cutGuide.enabled = false;
        }

        startPosition = transform.position;
    }

    void Update()
    {
        if (RecipeJournal.BlocksBrewingInput || Mouse.current == null ||
            mainCamera == null || isAddedToCauldron)
        {
            if (isCutting) HideKnife();
            isCutting = false;
            if (trail) trail.gameObject.SetActive(false);
            return;
        }

        if (!isSelected)
        {
            HandleDragToBoard();
            return;
        }

        UpdateGuidePulse();

        if (stage == RootStage.AnimatingToFinal)
            return;

        if (stage == RootStage.FinalReady)
        {
            if (finalTransitionFinished)
                HandleFinalTransfer();

            return;
        }

        HandleCutting();
    }

    // InputSystem may process down, motion and up before a single Update.
    // Preserve the press sample for drawing only. Hit testing still uses lastPoint.
    private InputAction swipePress;
    private Vector2? swipeStartScreen;

    private void OnEnable()
    {
        swipePress = new InputAction("Knife trail start", InputActionType.Button, "<Mouse>/leftButton");
        swipePress.performed += RememberSwipeStart;
        swipePress.Enable();
    }

    private void RememberSwipeStart(InputAction.CallbackContext context)
    {
        if (isSelected && context.control.device is Mouse mouse)
            swipeStartScreen = mouse.position.ReadValue();
    }

    void OnDisable()
    {
        swipePress?.Dispose();
        swipePress = null;
        swipeStartScreen = null;
        if (trail) trail.gameObject.SetActive(false);
        foreach (SwipeRibbon ribbon in swipeRibbons) ribbon.renderer.enabled = false;
        HideKnife();
        isCutting = false;
    }

    void OnDestroy()
    {
        if (swipeMaterial) Destroy(swipeMaterial);
        if (trail) Destroy(trail.gameObject);
    }

    // =====================================
    // DRAG TO CUTTING BOARD
    // =====================================

    void HandleDragToBoard()
    {
        if (rootCollider == null || cuttingBoard == null)
            return;

        Vector3 mouse = GetMouseWorldPosition();

        if (ShopMotion.WorldPress &&
            rootCollider.OverlapPoint(mouse))
        {
            isDraggingRoot = true;
            dragOffset = transform.position - mouse;
        }

        if (isDraggingRoot && Mouse.current.leftButton.isPressed)
        {
            Vector3 target = mouse + dragOffset;
            target.z = transform.position.z;

            transform.position = target;
            ingredientManager?.DiscardBin?.GuideDrop(cuttingBoard, transform.position);
        }

        if (isDraggingRoot &&
            Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDraggingRoot = false;

            bool onBoard =
                cuttingBoard.OverlapPoint(transform.position);

            if (onBoard &&
                ingredientManager != null &&
                ingredientManager.TrySelectIngredient(gameObject.name, mainRenderer))
            {
                isSelected = true;

                boardPosition = cuttingBoard.bounds.center;
                boardPosition.z = transform.position.z;

                transform.position = boardPosition;

                if (mainRenderer != null && wholeSprite != null)
                {
                    mainRenderer.sprite = wholeSprite;
                    mainRenderer.enabled = true;

                    rootWorldWidth =
                        mainRenderer.bounds.size.x;
                }

                stage = RootStage.Whole;
                ShowGuideAtCurrentCut();
            }
            else
            {
                ShopMotion.Settle(transform, startPosition);
            }
        }
    }

    // =====================================
    // CUTTING
    // =====================================

    private sealed class SwipeRibbon
    {
        public LineRenderer renderer;
        public readonly List<Vector3> points = new();
        public float fadeStarted;
        public readonly MaterialPropertyBlock tint = new();
    }

    private const float SwipeLength = 1.05f;
    private const float SwipeSpacing = .025f;
    private readonly List<SwipeRibbon> swipeRibbons = new();
    private SwipeRibbon activeSwipe;
    private Material swipeMaterial;
    private float lastTipMovement;

    private void EndSwipe()
    {
        if (activeSwipe == null) return;
        activeSwipe.fadeStarted = Mathf.Min(Time.unscaledTime, lastTipMovement + .025f);
        activeSwipe = null;
    }

    // BrewingStation uses a convex BoxCollider2D for the board.
    private Vector3 FindBoardEdge(Vector3 inside, Vector3 outside)
    {
        for (int step = 0; step < 12; step++)
        {
            Vector3 middle = (inside + outside) * .5f;
            if (cuttingBoard.OverlapPoint(middle)) inside = middle;
            else outside = middle;
        }
        return inside;
    }

    private void SampleSwipe(Vector3 from, Vector3 to)
    {
        bool startsOnBoard = cuttingBoard.OverlapPoint(from);
        bool endsOnBoard = cuttingBoard.OverlapPoint(to);
        if (!startsOnBoard) EndSwipe();
        if (!startsOnBoard && !endsOnBoard) return;
        if (!startsOnBoard) from = FindBoardEdge(to, from);
        else if (!endsOnBoard) to = FindBoardEdge(from, to);

        from.z = to.z = knifeZ;
        if ((to - from).sqrMagnitude > .00000001f)
        {
            if (activeSwipe == null)
            {
                activeSwipe = GetSwipeRibbon();
                if (activeSwipe == null) return;
                activeSwipe.points.Add(from);
            }
            if (Time.unscaledTime - lastTipMovement > .025f)
                activeSwipe.renderer.SetPropertyBlock(null);
            lastTipMovement = Time.unscaledTime;
            DrawSwipe(activeSwipe, to);
        }

        if (!endsOnBoard) EndSwipe();
    }

    private void DrawSwipe(SwipeRibbon ribbon, Vector3 tip)
    {
        // Keep a short tail by distance while moving. A slow stroke can accumulate
        // length even when its early samples are more than 0.15 seconds old.
        List<Vector3> points = ribbon.points;
        Vector3 last = points[points.Count - 1];
        float distance = Vector3.Distance(last, tip);
        if (distance > SwipeLength)
        {
            points.Clear();
            last = Vector3.MoveTowards(tip, last, SwipeLength);
            points.Add(last);
            distance = SwipeLength;
        }

        int steps = Mathf.FloorToInt(distance / SwipeSpacing);
        for (int i = 1; i <= steps; i++)
            points.Add(Vector3.LerpUnclamped(last, tip, i * SwipeSpacing / distance));

        float remaining = SwipeLength - Vector3.Distance(points[points.Count - 1], tip);
        int first = points.Count - 1;
        while (first > 0)
        {
            float segment = Vector3.Distance(points[first], points[first - 1]);
            if (segment > remaining)
            {
                points[first - 1] = Vector3.MoveTowards(points[first], points[first - 1], remaining);
                remaining = 0f;
                first--;
                break;
            }
            remaining -= segment;
            first--;
        }
        if (first > 0) points.RemoveRange(0, first);

        // The live tip is always represented. Intermediate vertices let the
        // width curve show its belly even on the first very short movement.
        LineRenderer line = ribbon.renderer;
        int vertices = 1 + (points.Count - 1) * 4 + (points[points.Count - 1] == tip ? 0 : 4);
        line.positionCount = vertices;
        line.SetPosition(0, tip);
        int index = 1;
        Vector3 newer = tip;
        for (int i = points.Count - 1; i >= 0; i--)
        {
            Vector3 older = points[i];
            if (older == newer) continue;
            for (int part = 1; part <= 4; part++)
                line.SetPosition(index++, Vector3.Lerp(newer, older, part * .25f));
            newer = older;
        }
        float length = SwipeLength - Mathf.Max(0f, remaining);
        line.widthMultiplier = Mathf.Min(swipeWidth, Mathf.Max(.03f, length * .65f));
        line.positionCount = index;
        line.enabled = index > 1;
    }

    private SwipeRibbon GetSwipeRibbon()
    {
        if (!swipeMaterial)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (!shader) return null;
            swipeMaterial = new Material(shader) { mainTexture = Texture2D.whiteTexture };
        }
        SwipeRibbon ribbon = swipeRibbons.Find(item => !item.renderer.enabled && item != activeSwipe);
        if (ribbon == null)
        {
            var owner = new GameObject("Knife Swipe");
            owner.transform.SetParent(transform, false);
            var line = owner.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.sharedMaterial = swipeMaterial;
            line.sortingLayerID = knifeRenderer.sortingLayerID;
            line.sortingOrder = knifeRenderer.sortingOrder - 1;
            line.widthCurve = new AnimationCurve(
                new Keyframe(0f, .12f), new Keyframe(.20f, 1f),
                new Keyframe(.65f, .64f), new Keyframe(1f, 0f));
            ribbon = new SwipeRibbon { renderer = line };
            swipeRibbons.Add(ribbon);
        }
        ribbon.points.Clear();
        ribbon.renderer.numCornerVertices = swipeSmoothing;
        ribbon.renderer.SetPropertyBlock(null);
        SetSwipeGradient(ribbon.renderer);
        return ribbon;
    }

    private void SetSwipeGradient(LineRenderer line)
    {
        float alpha = swipeColor.a;
        Gradient gradient = line.colorGradient;
        gradient.SetKeys(
            new[] { new GradientColorKey(swipeColor, 0f), new GradientColorKey(swipeColor, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, .4f),
                new GradientAlphaKey(alpha * .55f, .77f), new GradientAlphaKey(0f, 1f) });
        line.colorGradient = gradient;
    }

    private void LateUpdate()
    {
        swipeStartScreen = null;
        float now = Time.unscaledTime;
        // Slow, pixel-by-pixel motion can have gaps of several frames.
        // Retain the same path until the stopped stroke has actually faded.
        foreach (SwipeRibbon ribbon in swipeRibbons)
        {
            if (!ribbon.renderer.enabled) continue;
            float start = ribbon == activeSwipe ? lastTipMovement + .025f : ribbon.fadeStarted;
            if (now <= start) continue;
            float elapsed = (now - start) / Mathf.Max(.02f, swipeFadeTime);
            if (elapsed >= 1f)
            {
                ribbon.renderer.enabled = false;
                if (ribbon == activeSwipe) activeSwipe = null;
                continue;
            }
            ribbon.tint.SetColor("_Color", new Color(1, 1, 1, 1 - elapsed * elapsed));
            ribbon.renderer.SetPropertyBlock(ribbon.tint);
        }
    }

    private Vector3 knifePoint, lastPoint;
    private bool crossedGuide;
    private Transform trail;
    private SpriteRenderer glow, glimmer, tracer;
    private SpriteRenderer[] sparks = new SpriteRenderer[5];

    void HandleCutting()
    {
        if (!cuttingBoard) return;
        Vector3 mouse = GetMouseWorldPosition();
        var button = Mouse.current.leftButton;
        if (ShopMotion.WorldPress)
        {
            isCutting = cuttingBoard.OverlapPoint(mouse);
            EndSwipe();
            crossedGuide = false;
            cutStartMouse = lastPoint = mouse;
            if (swipeStartScreen.HasValue && cuttingKnife && knifeRenderer)
            {
                Vector2 down = swipeStartScreen.Value;
                Vector3 start = mainCamera.ScreenToWorldPoint(new Vector3(down.x, down.y, -mainCamera.transform.position.z));
                if (cuttingBoard.OverlapPoint(start)) SampleSwipe(start, mouse);
            }
        }
        if (!isCutting) return;

        if (knifeRenderer && cuttingKnife)
        {
            knifeRenderer.enabled = true;
            // The pointer is the cutting point on the painted blade, even while tilted.
            cuttingKnife.position = new Vector3(mouse.x, mouse.y, knifeZ) -
                cuttingKnife.TransformVector(knifePoint);

            if (button.isPressed || button.wasReleasedThisFrame)
                SampleSwipe(lastPoint, mouse);
            else
                EndSwipe();
        }

        // Track actual segments, not a chord from press to release on a curved stroke.
        var guide = GetCurrentGuideWorldPosition();
        float rise = mouse.y - lastPoint.y;
        if (Mathf.Abs(rise) > .0001f)
        {
            float t = (guide.y - lastPoint.y) / rise;
            if (t >= 0 && t <= 1 && Mathf.Abs(Mathf.Lerp(lastPoint.x, mouse.x, t) - guide.x)
                <= rootWorldWidth * cutToleranceFraction) crossedGuide = true;
        }
        lastPoint = mouse;
        if (button.isPressed) return;

        Vector2 movement = mouse - cutStartMouse;
        if (button.wasReleasedThisFrame && crossedGuide && Mathf.Abs(movement.y) >= minimumCutDistance &&
            Mathf.Abs(movement.y) >= Mathf.Abs(movement.x) * .7f)
        {
            var previous = stage;
            ApplyNextCut();
            if (stage != previous)
            {
                ShopJuice.Glints(mainRenderer, guide, new Vector2(.20f, .39f), 6, .19f);
                ShopJuice.Material(mainRenderer, guide, new Color32(229, 179, 111, 255), .63f);
                if (cuttingAudio)
                {
                    cuttingAudio.pitch = cutPitch * Random.Range(.94f, 1.06f);
                    cuttingAudio.PlayOneShot(cuttingSound, cuttingVolume);
                }
            }
        }
        isCutting = false;
        HideKnife();
    }

    void ApplyNextCut()
    {
        if (stage == RootStage.Whole)
        {
            if (!HasSprites(firstCutSprites, 2))
                return;

            ShowStagePieces(
                firstCutSprites,
                firstCutSpread
            );

            stage = RootStage.FirstCut;

            ShowGuideAtCurrentCut();
            Debug.Log("GoldenRoot: cut 1/3");

            return;
        }

        if (stage == RootStage.FirstCut)
        {
            if (!HasSprites(secondCutSprites, 3))
                return;

            ShowStagePieces(
                secondCutSprites,
                secondCutSpread
            );

            stage = RootStage.SecondCut;

            ShowGuideAtCurrentCut();
            Debug.Log("GoldenRoot: cut 2/3");

            return;
        }

        if (stage == RootStage.SecondCut)
        {
            if (!HasSprites(thirdCutSprites, 4) ||
                !HasSprites(finalSliceSprites, 4))
            {
                Debug.LogError(
                    "GoldenRoot: assign all third-cut " +
                    "and final slice sprites."
                );

                return;
            }

            ShowStagePieces(
                thirdCutSprites,
                thirdCutSpread
            );

            stage = RootStage.AnimatingToFinal;
            NarrativeManager.IngredientProcessed();

            if (cutGuide != null)
                cutGuide.enabled = false;
            if (trail) trail.gameObject.SetActive(false);

            StartCoroutine(AnimateIntoFinalState());

            Debug.Log("GoldenRoot: cut 3/3");
        }
    }

    // =====================================
    // CREATING STAGE PIECES
    // =====================================

    void ShowStagePieces(
        Sprite[] sprites,
        float spreadMultiplier)
    {
        ClearSpawnedPieces();

        if (mainRenderer != null)
            mainRenderer.enabled = false;

        LayoutData layout = CalculateLayout(
            sprites,
            spreadMultiplier
        );

        for (int i = 0; i < sprites.Length; i++)
        {
            GameObject root = new GameObject(
                "RootPiece_" + (i + 1)
            );

            root.transform.SetParent(transform, false);

            root.transform.localPosition =
                layout.localPositions[i];

            root.transform.localScale =
                layout.localScale;

            RootPiece piece = new RootPiece();

            piece.objectRoot = root;

            piece.beforeRenderer =
                CreateVisualRenderer(
                    root.transform,
                    "Before",
                    sprites[i],
                    1f
                );

            // No collider is needed before
            // the player completes cutting.
            spawnedPieces.Add(piece);
        }
    }

    SpriteRenderer CreateVisualRenderer(
        Transform parent,
        string objectName,
        Sprite sprite,
        float alpha)
    {
        GameObject visual =
            new GameObject(objectName);

        visual.transform.SetParent(parent, false);

        // Align the visible center instead of
        // relying on different sprite pivots.
        visual.transform.localPosition =
            -sprite.bounds.center;

        visual.transform.localRotation =
            Quaternion.identity;

        visual.transform.localScale =
            Vector3.one;

        SpriteRenderer renderer =
            visual.AddComponent<SpriteRenderer>();

        renderer.sprite = sprite;

        if (mainRenderer != null)
        {
            renderer.sortingLayerID =
                mainRenderer.sortingLayerID;

            renderer.sortingOrder =
                mainRenderer.sortingOrder + 1;

            Color color = mainRenderer.color;
            color.a *= alpha;

            renderer.color = color;
        }

        return renderer;
    }

    LayoutData CalculateLayout(
        Sprite[] sprites,
        float spreadMultiplier)
    {
        LayoutData result = new LayoutData();

        int count = sprites.Length;

        result.localPositions =
            new Vector3[count];

        float totalSpriteWidth = 0f;

        foreach (Sprite sprite in sprites)
        {
            if (sprite != null)
                totalSpriteWidth += sprite.bounds.size.x;
        }

        float availableWidth =
            rootWorldWidth * spreadMultiplier;

        float gap =
            rootWorldWidth * pieceGapFraction;

        float remainingWidth = Mathf.Max(
            0.01f,
            availableWidth - gap * (count - 1)
        );

        float worldScale =
            remainingWidth /
            Mathf.Max(0.001f, totalSpriteWidth);

        float parentScaleX = Mathf.Max(
            0.001f,
            Mathf.Abs(transform.lossyScale.x)
        );

        float parentScaleY = Mathf.Max(
            0.001f,
            Mathf.Abs(transform.lossyScale.y)
        );

        result.localScale = new Vector3(
            worldScale / parentScaleX,
            worldScale / parentScaleY,
            1f
        );

        float totalContentWidth =
            totalSpriteWidth * worldScale +
            gap * (count - 1);

        float cursor =
            -totalContentWidth * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float width =
                sprites[i].bounds.size.x *
                worldScale;

            float centerX =
                cursor + width * 0.5f;

            result.localPositions[i] = new Vector3(
                centerX / parentScaleX,
                0f,
                0f
            );

            cursor += width + gap;
        }

        return result;
    }

    bool HasSprites(Sprite[] sprites, int expectedCount)
    {
        if (sprites == null ||
            sprites.Length != expectedCount)
        {
            return false;
        }

        foreach (Sprite sprite in sprites)
        {
            if (sprite == null)
                return false;
        }

        return true;
    }

    // =====================================
    // SMOOTH FINAL ANIMATION
    // =====================================

    IEnumerator AnimateIntoFinalState()
    {
        finalTransitionFinished = false;

        int count = spawnedPieces.Count;

        LayoutData finalLayout =
            CalculateLayout(
                finalSliceSprites,
                finalCutSpread
            );

        Vector3[] startPositions =
            new Vector3[count];

        Vector3[] targetPositions =
            new Vector3[count];

        Vector3[] startScales =
            new Vector3[count];

        float[] targetRotations =
        {
            firstPieceRotation,
            secondPieceRotation,
            thirdPieceRotation,
            fourthPieceRotation
        };

        float parentScaleX = Mathf.Max(
            0.001f,
            Mathf.Abs(transform.lossyScale.x)
        );

        float parentScaleY = Mathf.Max(
            0.001f,
            Mathf.Abs(transform.lossyScale.y)
        );

        // Create transparent final sprites
        // without removing old sprites.
        for (int i = 0; i < count; i++)
        {
            RootPiece piece = spawnedPieces[i];

            Transform root =
                piece.objectRoot.transform;

            startPositions[i] =
                root.localPosition;

            startScales[i] =
                root.localScale;

            Vector3 target =
                finalLayout.localPositions[i];

            if (i == 0)
                target.x -= finalOutwardOffset / parentScaleX;

            if (i == count - 1)
                target.x += finalOutwardOffset / parentScaleX;

            if (i == 0)
                target.y -= finalVerticalJitter / parentScaleY;

            if (i == 1)
                target.y += finalVerticalJitter * 0.5f /
                    parentScaleY;

            if (i == 2)
                target.y -= finalVerticalJitter * 0.25f /
                    parentScaleY;

            if (i == 3)
                target.y -= finalVerticalJitter * 0.5f /
                    parentScaleY;

            targetPositions[i] = target;

            piece.afterRenderer =
                CreateVisualRenderer(
                    root,
                    "After",
                    finalSliceSprites[i],
                    0f
                );

            // Render the final sprite above the old one.
            piece.afterRenderer.sortingOrder =
                piece.beforeRenderer.sortingOrder + 1;
        }

        float elapsed = 0f;

        float duration = Mathf.Max(
            0.01f,
            finalTransitionDuration
        );

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsed / duration
            );

            // Smooth acceleration and deceleration.
            float movement = Mathf.SmoothStep(
                0f,
                1f,
                progress
            );

            // Crossfade runs during a portion
            // of the movement instead of
            // swapping images in one frame.
            float fade = Mathf.InverseLerp(
                crossfadeStart,
                Mathf.Max(
                    crossfadeStart + 0.01f,
                    crossfadeEnd
                ),
                progress
            );

            fade = Mathf.SmoothStep(
                0f,
                1f,
                fade
            );

            for (int i = 0; i < count; i++)
            {
                RootPiece piece = spawnedPieces[i];

                Transform root =
                    piece.objectRoot.transform;

                root.localPosition = Vector3.Lerp(
                    startPositions[i],
                    targetPositions[i],
                    movement
                );

                root.localScale = Vector3.Lerp(
                    startScales[i],
                    finalLayout.localScale,
                    movement
                );

                float angle = Mathf.Lerp(
                    0f,
                    targetRotations[i],
                    movement
                );

                root.localRotation =
                    Quaternion.Euler(
                        0f,
                        0f,
                        angle
                    );

                SetRendererAlpha(
                    piece.beforeRenderer,
                    1f - fade
                );

                SetRendererAlpha(
                    piece.afterRenderer,
                    fade
                );
            }

            yield return null;
        }

        // Final exact positions and sprites.
        for (int i = 0; i < count; i++)
        {
            RootPiece piece = spawnedPieces[i];

            Transform root =
                piece.objectRoot.transform;

            root.localPosition =
                targetPositions[i];

            root.localScale =
                finalLayout.localScale;

            root.localRotation =
                Quaternion.Euler(
                    0f,
                    0f,
                    targetRotations[i]
                );

            SetRendererAlpha(
                piece.afterRenderer,
                1f
            );

            // Remove the old image.
            if (piece.beforeRenderer != null)
            {
                Destroy(
                    piece.beforeRenderer.gameObject
                );
            }

            piece.beforeRenderer = null;

            // Add a collider for dragging
            // the finished slices to the cauldron.
            BoxCollider2D collider =
                piece.objectRoot.AddComponent<BoxCollider2D>();

            collider.isTrigger = true;

            // Use the finished sprite's visible bounds.
            Sprite finalSprite = finalSliceSprites[i];

            collider.size = finalSprite.bounds.size;
            collider.offset = Vector2.zero;

            piece.collider = collider;
        }

        stage = RootStage.FinalReady;
        finalTransitionFinished = true;

        Debug.Log(
            "GoldenRoot: smooth final transition complete!"
        );
    }

    void SetRendererAlpha(
        SpriteRenderer renderer,
        float alpha)
    {
        if (renderer == null)
            return;

        Color color = renderer.color;

        float baseAlpha = mainRenderer != null
            ? mainRenderer.color.a
            : 1f;

        color.a = Mathf.Clamp01(alpha) * baseAlpha;

        renderer.color = color;
    }

    // =====================================
    // FINAL TRANSFER TO CAULDRON
    // =====================================

    void HandleFinalTransfer()
    {
        if (spawnedPieces.Count == 0 ||
            cauldronCollider == null)
        {
            return;
        }

        Vector3 mouse = GetMouseWorldPosition();

        if (ShopMotion.WorldPress &&
            IsMouseOverFinalPiece(mouse))
        {
            isDraggingFinalGroup = true;

            transferDragOffset =
                transform.position - mouse;
        }

        if (isDraggingFinalGroup &&
            Mouse.current.leftButton.isPressed)
        {
            if (cauldronCollider && cauldronCollider.OverlapPoint(mouse))
                ingredientManager?.ShowCauldronDropTarget();
            Vector3 target =
                mouse + transferDragOffset;

            target.z = transform.position.z;

            transform.position = target;
        }

        if (isDraggingFinalGroup &&
            Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDraggingFinalGroup = false;
            if (ingredientManager != null && ingredientManager.TryDropInBin(gameObject, mouse))
                return;

            if (cauldronCollider.OverlapPoint(mouse))
            {
                AddToCauldron(mouse);
            }
            else
            {
                transform.position = boardPosition;
            }
        }
    }

    bool IsMouseOverFinalPiece(Vector3 mouse)
    {
        foreach (RootPiece piece in spawnedPieces)
        {
            if (piece.objectRoot == null)
                continue;

            // Check the actual visible sprite.
            SpriteRenderer renderer =
                piece.afterRenderer;

            if (renderer != null)
            {
                Bounds bounds = renderer.bounds;

                if (mouse.x >= bounds.min.x &&
                    mouse.x <= bounds.max.x &&
                    mouse.y >= bounds.min.y &&
                    mouse.y <= bounds.max.y)
                {
                    return true;
                }
            }
        }

        return false;
    }

    void AddToCauldron(Vector3 dropPoint)
    {
        if (isAddedToCauldron)
            return;

        isAddedToCauldron = true;

        if (ingredientManager != null)
        {
            ingredientManager.AddIngredientToCauldron(
                gameObject.name, dropPoint
            );
        }

        ClearSpawnedPieces();

        if (mainRenderer != null)
            mainRenderer.enabled = false;

        if (cutGuide != null)
            cutGuide.enabled = false;

        Debug.Log("GoldenRoot added to cauldron!");
    }

    // =====================================
    // PULSING CUT GUIDE
    // =====================================

    void ShowGuideAtCurrentCut() => UpdateGuidePulse();

    private void MakeTrail()
    {
        trail = new GameObject("Enchanted cutting path").transform;
        glow = Light("Honey glow", MarketingCanvas.Glow);
        glimmer = Light("Light on the blade", MarketingCanvas.Glow);
        tracer = Light("Moving glint", ShopJuice.Glint);
        for (int i = 0; i < sparks.Length; i++) sparks[i] = Light("Mote", ShopJuice.Glint);

        SpriteRenderer Light(string label, Sprite shape)
        {
            var part = ShopJuice.LightSprite(trail, label, shape);
            part.sortingLayerID = cutGuide.sortingLayerID;
            part.sortingOrder = knifeRenderer ? knifeRenderer.sortingOrder - 1 : cutGuide.sortingOrder;
            return part;
        }
    }

    void UpdateGuidePulse()
    {
        if (!cutGuide) return;
        cutGuide.enabled = false;
        if (!isSelected || isAddedToCauldron ||
            stage == RootStage.AnimatingToFinal || stage == RootStage.FinalReady)
        {
            if (trail) trail.gameObject.SetActive(false);
            return;
        }
        // The transient guide can outlive its component references after a domain reload.
        if (trail && (!glow || !glimmer || !tracer || !sparks[0]))
        {
            Destroy(trail.gameObject);
            trail = null;
        }
        if (!trail) MakeTrail();
        trail.gameObject.SetActive(true);
        trail.position = GetCurrentGuideWorldPosition();
        cutGuide.transform.position = trail.position;

        int section = stage == RootStage.FirstCut ? 1 : stage == RootStage.SecondCut ? 2 : 0;
        var piece = section > 0 && section < spawnedPieces.Count ? spawnedPieces[section].beforeRenderer : mainRenderer;
        float length = Mathf.Clamp(piece.bounds.size.y * .92f, .86f, 1.36f);
        float time = Time.time * guidePulseSpeed;
        float pulse = .5f + .5f * Mathf.Cos(time * 2);
        float chase = Mathf.SmoothStep(.5f, -.5f, Mathf.Repeat(time * .41f, 1));
        var gold = Color.Lerp(new Color(1,.66f,.08f), new Color(1,.93f,.5f), pulse);
        glow.transform.localScale = new Vector3(.26f + pulse * .12f, length * 1.60f, 1);
        glow.color = new Color(1f, .70f, .07f, .88f);
        glimmer.transform.localScale = Vector3.one * .52f;
        glimmer.transform.localPosition = Vector3.up * (length * chase);
        glimmer.color = gold;
        tracer.transform.localPosition = glimmer.transform.localPosition;
        tracer.transform.localScale = new Vector3(.19f, .36f, 1);
        tracer.color = new Color(1, 1, .88f, .98f);
        for (int i = 0; i < sparks.Length; i++)
        {
            float y = (float)i / (sparks.Length - 1) - .5f;
            float wave = Mathf.Sin(time * 2.3f + i);
            float size = (i == 0 || i == sparks.Length - 1 ? .19f : .10f) + .035f * wave;
            var spark = sparks[i];
            spark.transform.localPosition = new Vector3(.014f * wave, length * y, 0);
            spark.transform.localScale = new Vector3(size * .76f, size * 1.26f, 1);
            spark.color = new Color(1, .99f, .80f, Mathf.Lerp(guideMinAlpha, guideMaxAlpha, .72f + wave * .27f));
        }
    }

    Vector3 GetCurrentGuideWorldPosition()
    {
        SpriteRenderer section = mainRenderer;
        Sprite[] nextPieces = firstCutSprites;
        int splitIndex = 0;
        float fraction = firstCutX;
        if (stage == RootStage.FirstCut || stage == RootStage.SecondCut)
        {
            splitIndex = stage == RootStage.FirstCut ? 1 : 2;
            nextPieces = splitIndex == 1 ? secondCutSprites : thirdCutSprites;
            fraction = splitIndex == 1 ? secondCutX : thirdCutX;
            if (spawnedPieces.Count > splitIndex)
                section = spawnedPieces[splitIndex].beforeRenderer;
        }

        float z = cutGuide != null
            ? cutGuide.transform.position.z
            : transform.position.z;

        if (section == null)
            return new Vector3(boardPosition.x, boardPosition.y + guideYOffset, z);

        if (HasSprites(nextPieces, splitIndex + 2))
        {
            float leftWidth = nextPieces[splitIndex].bounds.size.x;
            float rightWidth = nextPieces[splitIndex + 1].bounds.size.x;
            fraction = Mathf.Clamp(leftWidth / Mathf.Max(0.001f, leftWidth + rightWidth), 0.15f, 0.85f);
        }

        Bounds bounds = section.bounds;
        return new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, fraction), bounds.center.y + guideYOffset, z);
    }

    // =====================================
    // HELPERS
    // =====================================

    void HideKnife()
    {
        EndSwipe();
        if (knifeRenderer != null)
            knifeRenderer.enabled = false;
    }

    void ClearSpawnedPieces()
    {
        foreach (RootPiece piece in spawnedPieces)
        {
            if (piece.objectRoot != null)
                Destroy(piece.objectRoot);
        }

        spawnedPieces.Clear();
    }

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
