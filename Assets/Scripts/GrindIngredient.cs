
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

[RequireComponent(typeof(AudioSource))]
public class GrindIngredient : MonoBehaviour
{
    [Header("Grinding")]
    public float requiredMovement = 8f;
    public float movementThreshold = 1f;
    [SerializeField] private HerbGrindingVisual herbVisual;

    [Header("Ingredients")]
    public IngredientManager ingredientManager;

    [Header("Cauldron")]
    public Collider2D cauldronCollider;
    [SerializeField] private CauldronVisuals cauldronVisuals;

    [Header("Stirring")]
    public Transform stirringSpoon;
    public float requiredRotations = 3f;
    [Min(.1f)] public float minimumStirSeconds = 3.25f;
    public AudioSource stirringAudio;

    private float grindProgress;
    private bool dustRaised;
    private Vector2 lastMousePosition;
    private bool isGrinding;
    private bool isFinished;
    private bool isTransferring;
    private bool isAddedToCauldron;

    private bool isStirring;
    private bool potionReady;
    private float totalRotation, activeStirTime;
    private Vector2 lastStirPosition;
    private Vector2 spoonPosition;
    private float lastStroke = float.NegativeInfinity;
    private float spoonHintStarted = -1f;

    private SpriteRenderer spoonRenderer;
    private Quaternion spoonRest;
    private Vector3 spoonContact;
    private Vector3 spoonHandle;
    private Vector3 gripOffset;
    private SpriteRenderer spriteRenderer;
    private Vector3 originalScale;
    private DragIngredient drag;
    private Camera mainCamera;
    private AudioSource grindingAudio;
    private float grindVolume, stirVolume, grindTarget, stirTarget;

    private List<GameObject> herbPieces =
        new List<GameObject>();

    private List<Vector3> pieceStartPositions =
        new List<Vector3>();

    private Vector3 transferOffset;

    public bool IsFinished => isFinished;
    public bool IsPotionReady => potionReady;
    internal bool IngredientOnly { get; set; }

    internal void Configure(IngredientData data)
    {
        requiredMovement = data.actions;
        variety = data;
    }

    private IngredientData variety;

    void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        originalScale = transform.localScale;
        drag = GetComponent<DragIngredient>();
        mainCamera = Camera.main;
        grindingAudio = GetComponent<AudioSource>();

        grindingAudio.playOnAwake = false;
        grindingAudio.loop = true;
        grindingAudio.spatialBlend = 0f;
        if (variety && variety.processingSound)
        {
            grindingAudio.clip = variety.processingSound;
            grindingAudio.volume = variety.soundVolume;
            grindingAudio.pitch = variety.soundPitch * Random.Range(.96f, 1.04f);
        }

        if (!IngredientOnly && stirringAudio != null)
        {
            stirringAudio.playOnAwake = false;
            stirringAudio.loop = true;
            stirringAudio.spatialBlend = 0f;
        }

        grindVolume = grindingAudio.volume;
        if (stirringAudio) stirVolume = stirringAudio.volume;

        if (!IngredientOnly && stirringSpoon != null)
        {
            spoonRenderer =
                stirringSpoon.GetComponent<SpriteRenderer>();
            if (spoonRenderer != null && spoonRenderer.sprite != null)
            {
                var artwork = Resources.Load<Sprite>("Followup/StirringSpoon");
                if (artwork) spoonRenderer.sprite = artwork;
                var bounds = spoonRenderer.sprite.bounds;
                stirringSpoon.localScale = Vector3.one * (2.58f / bounds.size.x);
                spoonRest = stirringSpoon.localRotation;
                spoonContact = bounds.center + Vector3.right * (bounds.size.x * .35f);
                spoonHandle = bounds.center - Vector3.right * (bounds.size.x * .39f);
                if (cauldronVisuals)
                    spoonRenderer.sharedMaterial = cauldronVisuals.GetComponent<SpriteRenderer>().sharedMaterial;
            }

            HideSpoon();
        }
    }

    private void OnDisable()
    {
        StopGrindingSound();
        StopStirringSound();
        if (!IngredientOnly && stirringAudio) stirringAudio.Stop();
        isGrinding = false;
        isStirring = false;
    }

    void Update()
    {
        if (StreetFade.ChangingRoom ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "BrewingStation")
        {
            OnDisable();
            return;
        }

        FadeLoop(grindingAudio, grindTarget);
        if (!IngredientOnly) FadeLoop(stirringAudio, stirTarget);
        if (RecipeJournal.BlocksBrewingInput)
        {
            StopGrindingSound();
            StopStirringSound();
            if (!IngredientOnly)
            {
                isStirring = false;
                lastStirPosition = Vector2.zero;
                HideSpoon();
            }
            return;
        }
        if (Mouse.current == null || mainCamera == null)
        {
            StopGrindingSound();
            StopStirringSound();
            HideSpoon();
            return;
        }

        // Stirring begins only after TWO ingredients
        // have been added to the cauldron.
        if (ingredientManager != null &&
            ingredientManager.IsReadyToStir())
        {
            StopGrindingSound();
            if (!IngredientOnly) HandleStirring();
            return;
        }

        // Herb has been added, but we still need
        // another ingredient.
        if (isAddedToCauldron)
        {
            StopGrindingSound();
            StopStirringSound();
            HideSpoon();
            return;
        }

        if (isFinished)
        {
            StopGrindingSound();
            HandleTransfer();
            return;
        }

        HandleGrinding();
    }

    void HandleGrinding()
    {
        if (drag == null ||
            !drag.IsInMortar ||
            drag.mortarCollider == null)
        {
            StopGrindingSound();
            return;
        }

        Vector2 screenPosition =
            Mouse.current.position.ReadValue();

        Vector3 worldPosition = GetMouseWorldPosition();

        bool insideMortar =
            drag.mortarCollider.OverlapPoint(worldPosition);

        if (ShopMotion.WorldPress)
        {
            isGrinding = insideMortar && ingredientManager.IsNearest(name, worldPosition);
            lastMousePosition = screenPosition;
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            isGrinding = false;

        if (isGrinding && Mouse.current.leftButton.isPressed)
        {
            float movement = Vector2.Distance(
                screenPosition,
                lastMousePosition
            );

            // Use a common reference height, including for fine movements on small displays.
            movement *= 1080f / Mathf.Max(1, Screen.height);
            if (insideMortar && movement > movementThreshold * .2f)
            {
                grindProgress += Mathf.Min(movement, 95f) * 0.01f;

                float progress = Mathf.Clamp01(
                    grindProgress / requiredMovement
                );

                if (!dustRaised && progress > .52f)
                {
                    dustRaised = true;
                    ShopJuice.PlantDust(spriteRenderer, transform.position);
                }
                if (herbVisual != null && herbVisual.HasStages)
                    herbVisual.SetProgress(progress);
                else
                {
                    transform.localScale = Vector3.Lerp(originalScale, originalScale * 0.4f, progress);
                    spriteRenderer.color = Color.Lerp(
                        new Color(0.44f, 0.65f, 0.35f), new Color(0.15f, 0.35f, 0.12f), progress);
                }

                grindTarget = grindVolume * Mathf.Lerp(.44f, 1f, Mathf.Clamp01(movement * .13f));
                StartLoop(grindingAudio);

                if (progress >= 1f)
                {
                    isFinished = true;
                    NarrativeManager.IngredientProcessed();
                    StopGrindingSound();
                    ShopActionAudio.Play(ShopActionAudio.Cue.HerbGround);

                    if (herbVisual != null && herbVisual.HasStages)
                    {
                        GameObject paste = herbVisual.CreatePaste();
                        paste.transform.SetParent(transform, true);
                        herbPieces.Add(paste);
                        pieceStartPositions.Add(paste.transform.position);
                    }
                    else
                        CreateHerbPieces();
                    spriteRenderer.enabled = false;

                    Debug.Log("Herb fully ground!");
                }
            }
            else
            {
                StopGrindingSound();
            }

            lastMousePosition = screenPosition;
        }
        else
        {
            StopGrindingSound();
        }
    }

    void HandleTransfer()
    {
        if (herbPieces.Count == 0)
            return;

        Vector3 mousePosition = GetMouseWorldPosition();

        if (ShopMotion.WorldPress)
        {
            if (IsMouseOverPieces(mousePosition))
            {
                isTransferring = true;

                transferOffset =
                    herbPieces[0].transform.position -
                    mousePosition;
            }
        }

        if (isTransferring &&
            Mouse.current.leftButton.isPressed)
        {
            if (cauldronCollider && cauldronCollider.OverlapPoint(mousePosition))
                ingredientManager?.ShowCauldronDropTarget();
            Vector3 target =
                mousePosition + transferOffset;

            Vector3 movement =
                target - herbPieces[0].transform.position;

            foreach (GameObject piece in herbPieces)
            {
                if (piece != null)
                    piece.transform.position += movement;
            }
        }

        if (isTransferring &&
            Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isTransferring = false;
            if (ingredientManager != null && ingredientManager.TryDropInBin(gameObject, mousePosition))
                return;

            if (cauldronCollider != null &&
                cauldronCollider.OverlapPoint(mousePosition))
            {
                AddToCauldron(mousePosition);
            }
            else
            {
                ResetPiecesPosition();
            }
        }
    }

    void AddToCauldron(Vector3 dropPoint)
    {
        isAddedToCauldron = true;

        foreach (GameObject piece in herbPieces)
        {
            if (piece != null)
                Destroy(piece);
        }

        herbPieces.Clear();
        pieceStartPositions.Clear();

        // Register Herb in the shared ingredient system.
        if (ingredientManager != null)
        {
            ingredientManager.AddIngredientToCauldron(
                gameObject.name, dropPoint
            );
        }

        Debug.Log("Herb added to cauldron!");
    }

    void HandleStirring()
    {
        if (potionReady ||
            cauldronVisuals == null ||
            stirringSpoon == null)
        {
            HideSpoon();
            StopStirringSound();
            return;
        }

        Vector3 mouse = GetMouseWorldPosition();
        Vector2 pointer = cauldronVisuals.SurfaceCoordinates(mouse);
        Vector3 grip = stirringSpoon.TransformPoint(spoonHandle);
        bool nearGrip = spoonRenderer && spoonRenderer.enabled &&
            Vector2.Distance(mouse, grip) <= .55f;
        if (!isStirring && ShopMotion.WorldPress && (pointer.sqrMagnitude <= 1.25f || nearGrip))
        {
            isStirring = true;
            gripOffset = nearGrip && pointer.sqrMagnitude > 1f
                ? cauldronVisuals.SurfacePosition(spoonPosition) - mouse : Vector3.zero;
            lastStirPosition = Vector2.zero;
            lastStroke = Time.time;
        }
        if (!Mouse.current.leftButton.isPressed) isStirring = false;

        if (spoonHintStarted < 0f) spoonHintStarted = Time.time;
        if (!isStirring)
        {
            StopStirringSound();
            float lift = .12f * Mathf.Sin(Mathf.Clamp01((Time.time - spoonHintStarted) * 2f) * Mathf.PI);
            PlaceSpoon(new Vector2(.41f, .21f + lift));
            return;
        }

        // Keep the end in the liquid if a stroke overshoots the painted rim.
        Vector2 position = cauldronVisuals.SurfaceCoordinates(mouse + gripOffset);
        PlaceSpoon(Vector2.ClampMagnitude(position, .69f));
        bool usable = position.sqrMagnitude > .018f && position.sqrMagnitude < 2.25f;
        float turn = usable && lastStirPosition != Vector2.zero
            ? Vector2.SignedAngle(lastStirPosition, position) : 0f;
        lastStirPosition = usable ? position : Vector2.zero;
        bool moving = Mathf.Abs(turn) > .005f && Mathf.Abs(turn) < 110f;
        float degrees = 360f * Mathf.Max(.1f, requiredRotations);
        if (moving)
        {
            // Pointer samples may be less frequent than frames. Count the arc and
            // motion time independently, excluding pauses between strokes.
            float elapsed = Time.time - lastStroke;
            activeStirTime += elapsed <= .08f ? elapsed : Mathf.Min(.08f, Time.deltaTime);
            totalRotation += Mathf.Abs(turn);
            lastStroke = Time.time;
            PlayStirringSound();
        }
        else if (Time.time - lastStroke > .12f) StopStirringSound();

        float progress = Mathf.Clamp01(Mathf.Min(totalRotation / degrees, activeStirTime / Mathf.Max(.1f, minimumStirSeconds)));
        cauldronVisuals.ReportStir(progress, moving, cauldronVisuals.SurfacePosition(spoonPosition),
            turn / Mathf.Max(Time.deltaTime, .001f));

        if (progress >= 1f)
        {
            potionReady = true;
            isStirring = false;

            StopStirringSound();
            HideSpoon();

            ShopActionAudio.Play(ShopActionAudio.Cue.StirComplete);
            Debug.Log("Potion is ready!");
        }
    }

    private void PlaceSpoon(Vector2 desired)
    {
        if (!spoonRenderer) return;
        float follow = !spoonRenderer.enabled ? 1 : 1 - Mathf.Exp(-(isStirring ? 30f : 9f) * Time.deltaTime);
        spoonPosition = Vector2.Lerp(spoonPosition, desired, follow);
        stirringSpoon.localRotation = spoonRest * Quaternion.Euler(0, 0, -9f * spoonPosition.x + 5f * spoonPosition.y);
        PotionLiquidColor.Apply(spoonRenderer, ingredientManager.MixedPigment, 0f);
        PotionLiquidColor.SetMotion(spoonRenderer, new Vector4(Time.time * 3.8f, isStirring ? 1 : .35f, 0, 3));
        spoonRenderer.enabled = true;
        Vector3 origin = cauldronVisuals.SurfacePosition(spoonPosition) - stirringSpoon.TransformVector(spoonContact);
        origin.z = stirringSpoon.position.z;
        stirringSpoon.position = origin;
    }

    void CreateHerbPieces()
    {
        for (int i = 0; i < 8; i++)
        {
            GameObject piece =
                new GameObject("HerbPiece");

            SpriteRenderer pieceRenderer =
                piece.AddComponent<SpriteRenderer>();

            pieceRenderer.sprite = spriteRenderer.sprite;

            pieceRenderer.color = new Color(
                Random.Range(0.12f, 0.28f),
                Random.Range(0.25f, 0.45f),
                0.10f
            );

            pieceRenderer.sortingLayerID =
                spriteRenderer.sortingLayerID;

            pieceRenderer.sortingOrder =
                spriteRenderer.sortingOrder + 1;

            Vector2 offset =
                Random.insideUnitCircle * 0.18f;

            piece.transform.position =
                transform.position +
                new Vector3(offset.x, offset.y, 0);

            float size =
                Random.Range(0.08f, 0.18f);

            piece.transform.localScale =
                new Vector3(size, size, 1);
            piece.transform.SetParent(transform, true);

            herbPieces.Add(piece);
            pieceStartPositions.Add(piece.transform.position);
        }
    }

    bool IsMouseOverPieces(Vector3 mousePosition)
    {
        foreach (GameObject piece in herbPieces)
        {
            if (piece == null)
                continue;

            if (piece.TryGetComponent<SpriteRenderer>(out var part) &&
                part.bounds.Contains(new Vector3(mousePosition.x, mousePosition.y, part.bounds.center.z)))
                return true;
        }

        return false;
    }

    void ResetPiecesPosition()
    {
        for (int i = 0; i < herbPieces.Count; i++)
        {
            if (herbPieces[i] != null)
            {
                herbPieces[i].transform.position =
                    pieceStartPositions[i];
            }
        }
    }

    Vector3 GetMouseWorldPosition()
    {
        Vector2 screenPosition =
            Mouse.current.position.ReadValue();

        Vector3 mousePosition = new Vector3(
            screenPosition.x,
            screenPosition.y,
            -mainCamera.transform.position.z
        );

        return mainCamera.ScreenToWorldPoint(mousePosition);
    }

    void PlayStirringSound()
    {
        if (IngredientOnly) return;
        stirTarget = stirVolume;
        StartLoop(stirringAudio);
    }

    void StopStirringSound() => stirTarget = 0;

    void StopGrindingSound()
    {
        grindTarget = 0;
        if (grindingAudio && grindingAudio.isPlaying) grindingAudio.Stop();
    }

    private static void StartLoop(AudioSource audio)
    {
        if (!audio || !audio.clip || audio.isPlaying) return;
        audio.volume = 0;
        audio.Play();
    }

    private static void FadeLoop(AudioSource audio, float target)
    {
        if (!audio || !audio.isPlaying) return;
        audio.volume = Mathf.MoveTowards(audio.volume, target, Time.unscaledDeltaTime * 5);
        if (target <= 0 && audio.volume <= 0) audio.Stop();
    }

    void HideSpoon()
    {
        if (spoonRenderer != null)
            spoonRenderer.enabled = false;
    }
}
