using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class CauldronVisuals : MonoBehaviour
{
    [SerializeField] private IngredientManager ingredients;
    [Header("Liquid")]
    [Min(0.01f)] [SerializeField] private float colorFadeSeconds = 0.85f;
    [Range(0.1f, 1f)] [SerializeField] private float surfaceWidth = 0.74f;
    [Range(0.1f, 1f)] [SerializeField] private float surfaceDepth = 0.48f;
    [Header("Bubbles")]
    [Min(0.08f)] [SerializeField] private float bubbleInterval = 0.42f;
    [Min(0.1f)] [SerializeField] private float bubbleLifetime = 1.05f;
    [Min(0.01f)] [SerializeField] private float bubbleSize = 0.27f;
    [Range(0f, 1f)] [SerializeField] private float bubbleOpacity = 0.64f;
    [Header("Steam")]
    [Min(0.2f)] [SerializeField] private float steamInterval = 1.45f;
    [Min(0.1f)] [SerializeField] private float steamLifetime = 2.35f;
    [Min(0.01f)] [SerializeField] private float steamSize = 0.74f;
    [Min(0f)] [SerializeField] private float steamRise = 0.72f;
    [Range(0f, 1f)] [SerializeField] private float steamOpacity = 0.21f;

    private const int BubbleCount = 7;
    private const int SteamCount = 4;
    private const int DropletCount = 3;

    private sealed class Bubble
    {
        public SpriteRenderer shell;
        public SpriteRenderer shine;
        public SpriteRenderer ripple;
        public readonly SpriteRenderer[] drops = new SpriteRenderer[DropletCount];
        public Vector3 origin;
        public float age;
        public float size;
        public float life;
        public float sway;
    }

    private sealed class Steam
    {
        public SpriteRenderer sprite;
        public Vector3 origin;
        public float age;
        public float scale;
        public float drift;
    }

    private readonly Bubble[] bubbles = new Bubble[BubbleCount];
    private readonly Steam[] steam = new Steam[SteamCount];
    private readonly Sprite[] shapes = new Sprite[5];
    private readonly System.Random random = new System.Random();
    private SpriteRenderer surface;
    private Color activePigment = new Color(.34f, .65f, .67f);
    private float colorFade;
    private float stirProgress;
    private const int WakeCount = 12;
    private readonly SpriteRenderer[] wake = new SpriteRenderer[WakeCount];
    private readonly Vector3[] wakePoints = new Vector3[WakeCount];
    private readonly float[] wakeTimes = new float[WakeCount];
    private int wakeIndex;
    private float nextWake;
    private SpriteRenderer dropHint;
    private int dropHintFrame = -1;
    private Vector3 contactPoint;
    private Vector3 pigmentPoint;
    private float pigmentLandedAt;
    private Color contactColor;
    private SpriteRenderer pigmentCloud;
    internal bool FillingBottle { get; set; }
    private AlchemyBatch decoratedBatch;
    private float lastAppliedProgress = -1f;
    private float lastMovement = float.NegativeInfinity;
    private float nextBubble;
    private float nextSteam;
    private float liquidEnergy;
    private float simmer;
    private AudioSource kettle;
    private void OnDisable()
    {
        if (kettle) kettle.Stop();
    }
    private float rotationSpeed, targetSpeed, spin, shear;
    private int shownIngredients;
    private int bubbleIndex;
    private int steamIndex;
    private Vector2 inverseScale;

    private void Awake()
    {
        surface = GetComponent<SpriteRenderer>();
        kettle = gameObject.AddComponent<AudioSource>();
        kettle.playOnAwake = false;
        kettle.clip = Resources.Load<AudioClip>("WitchyAudio/cauldron_bubble_loop");
        kettle.loop = true;
        kettle.volume = 0;
        for (int i = 0; i < shapes.Length; i++)
            shapes[i] = CreateShape(i);

        for (int i = 0; i < bubbles.Length; i++)
        {
            var bubble = new Bubble
            {
                shell = CreateRenderer("Bubble", shapes[0], 1),
                shine = CreateRenderer("Bubble reflection", shapes[1], 2),
                ripple = CreateRenderer("Surface ripple", shapes[2], 1),
                life = 1f,
                age = 2f
            };
            for (int drop = 0; drop < DropletCount; drop++)
                bubble.drops[drop] = CreateRenderer("Droplet", shapes[3], 2);
            bubbles[i] = bubble;
        }

        for (int i = 0; i < steam.Length; i++)
            steam[i] = new Steam { sprite = CreateRenderer("Steam", shapes[4], 2), age = float.PositiveInfinity };
        for (int i = 0; i < wake.Length; i++)
            wake[i] = CreateRenderer("Stirring ripple", shapes[2], 2);
        dropHint = CreateRenderer("Drop target", shapes[2], 1);
        pigmentCloud = CreateRenderer("Ingredient pigment", shapes[4], 1);
    }

    internal Vector3 SurfaceCenter => surface.bounds.center;

    internal Vector2 SurfaceCoordinates(Vector3 point)
    {
        Vector2 offset = point - SurfaceCenter;
        Vector2 radii = SurfaceRadii;
        return new Vector2(offset.x / radii.x, offset.y / radii.y);
    }

    private Vector2 SurfaceRadii => new Vector2(
        Mathf.Max(.001f, surface.sprite.bounds.extents.x * Mathf.Abs(transform.lossyScale.x) * surfaceWidth),
        Mathf.Max(.001f, surface.sprite.bounds.extents.y * Mathf.Abs(transform.lossyScale.y) * surfaceDepth));

    internal Vector3 SurfacePosition(Vector2 coordinates)
    {
        Vector2 offset = Vector2.Scale(Vector2.ClampMagnitude(coordinates, 1f), SurfaceRadii);
        return SurfaceCenter + (Vector3)offset;
    }

    internal void HintDrop() => dropHintFrame = Time.frameCount;

    internal void IngredientLanded(Vector3 point, Color pigment, bool herb)
    {
        contactPoint = SurfacePosition(SurfaceCoordinates(point) * .85f);
        pigmentPoint = contactPoint;
        pigmentLandedAt = Time.time;
        contactColor = pigment;
        if (herb)
            ShopJuice.Material(surface, contactPoint, pigment, 1.4f);
        else
            ShopJuice.Liquid(surface, contactPoint, pigment);
    }

    public void ReportStir(float progress, bool moving, Vector3 point, float degreesPerSecond = 0f)
    {
        if (progress >= 1f && stirProgress < 1f)
            ShopJuice.Steam(surface, SurfaceCenter);
        stirProgress = progress;
        if (!moving) return;
        targetSpeed = Mathf.Clamp(degreesPerSecond * .56f, -158f, 158f);
        lastMovement = Time.time;
        if (Time.time < nextWake) return;
        nextWake = Time.time + .075f;
        wakePoints[wakeIndex] = point;
        wakeTimes[wakeIndex] = Time.time + .38f;
        wakeIndex = (wakeIndex + 1) % wake.Length;
    }

    private void LateUpdate()
    {
        float delta = Time.deltaTime;
        if (kettle.clip)
        {
            if (!kettle.isPlaying) kettle.Play();
            float volume = !ingredients || ingredients.CauldronIngredientCount == 0 ? .055f : .15f;
            if (RecipeJournal.BlocksBrewingInput || SceneNavigation.BrewExitOpen || StreetFade.ChangingRoom)
                volume = .018f;
            else if (Time.time - lastMovement < .3f || FillingBottle) volume *= .45f;
            kettle.volume = Mathf.MoveTowards(kettle.volume, volume, Time.unscaledDeltaTime * .3f);
        }
        // The rim, colliders, foam and steam stay in world space. Only the liquid flows.
        bool driven = Time.time - lastMovement < .10f && stirProgress < 1f;
        float speed = driven ? targetSpeed : -2.5f;
        rotationSpeed = Mathf.Lerp(rotationSpeed, speed, 1f - Mathf.Exp(-(driven ? 8f : 2.55f) * delta));
        spin = Mathf.Repeat(spin + rotationSpeed * Mathf.Deg2Rad * delta, Mathf.PI * 2f);
        shear = Mathf.Lerp(shear, rotationSpeed * .0028f, 1f - Mathf.Exp(-4f * delta));
        PotionLiquidColor.SetMotion(surface, new Vector4(spin, shear, 0, 1));
        Vector3 scale = transform.lossyScale;
        inverseScale = new Vector2(1f / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
            1f / Mathf.Max(0.001f, Mathf.Abs(scale.y)));
        Vector2 radii = SurfaceRadii;
        Draw(dropHint, SurfaceCenter, radii.x * 2.8f, radii.y * 2.8f, new Color(1f, .88f, .58f),
            dropHintFrame == Time.frameCount ? .65f + .15f * Mathf.Sin(Time.time * 7f) : 0f);
        if (ingredients == null || ingredients.CauldronIngredientCount == 0)
        {
            simmer -= delta;
            if (simmer <= 0)
            {
                simmer = Range(1.45f, 2.9f);
                if (bubbleOpacity > 0) SpawnBubble();
                if (steamOpacity > 0) SpawnSteam();
            }
            foreach (Bubble bubble in bubbles) AnimateBubble(bubble, delta);
            foreach (Steam wisp in steam) AnimateSteam(wisp, delta);
            return;
        }
        if (shownIngredients != ingredients.CauldronIngredientCount)
        {
            shownIngredients = ingredients.CauldronIngredientCount;
            SpawnBubble();
        }
        AlchemyBatch batch = ingredients.Batch;
        if (batch != null)
        {
            if (stirProgress >= 1f && decoratedBatch != batch)
            {
                decoratedBatch = batch;
                var effect = AlchemyCatalog.Describe(batch.Main);
                AlchemyMotif.Add(surface, effect.tell, batch.Color, true);
            }
        }
        float mixtureProgress = stirProgress;
        if (colorFade < 1f || lastAppliedProgress != mixtureProgress)
        {
            colorFade = Mathf.MoveTowards(colorFade, 1f, delta / colorFadeSeconds);
            activePigment = IngredientPigment.Blend(ingredients.FirstPigment, ingredients.MixedPigment,
                Mathf.SmoothStep(0f, 1f, mixtureProgress));
            PotionLiquidColor.Apply(surface, activePigment, Mathf.SmoothStep(0f, 1f, colorFade));
            lastAppliedProgress = mixtureProgress;
        }

        bool stirring = Time.time - lastMovement < 0.2f && stirProgress < 1f;
        float landing = Mathf.Clamp01(1f - (Time.time - pigmentLandedAt) / .65f);
        Draw(pigmentCloud, pigmentPoint, radii.x * (.55f + stirProgress * .23f), radii.y * .65f,
            contactColor, .55f * landing * (1f - stirProgress));
        Color rippleColor = Color.Lerp(activePigment, new Color(.88f, .96f, .92f), .52f);
        for (int i = 0; i < wake.Length; i++)
        {
            float remaining = Mathf.Clamp01((wakeTimes[i] - Time.time) / .38f);
            float size = Mathf.Lerp(.58f, .15f, remaining);
            if (remaining <= 0) { wake[i].enabled = false; continue; }
            Vector2 origin = SurfaceCoordinates(wakePoints[i]);
            float arc = rotationSpeed * Mathf.Deg2Rad * delta * .67f;
            origin = origin * Mathf.Cos(arc) + Vector2.Perpendicular(origin) * Mathf.Sin(arc);
            wakePoints[i] = SurfacePosition(origin);
            float room = Mathf.Max(0f, 1.10f - origin.magnitude);
            size = Mathf.Min(size, room * 2f);
            Draw(wake[i], wakePoints[i], radii.x * size, radii.y * size * .90f,
                rippleColor, .88f * remaining);
        }
        liquidEnergy = Mathf.MoveTowards(liquidEnergy, stirring ? 1 : 0, delta * (stirring ? 3.6f : 1.5f));
        nextBubble -= delta;
        nextSteam -= delta;
        if (stirProgress < 1f && bubbleOpacity > 0f && nextBubble <= 0f)
        {
            SpawnBubble();
            nextBubble = bubbleInterval * Range(0.83f, 1.24f) *
                (stirring ? 1f : batch != null && batch.Side.HasValue ? 1.8f : 3.2f);
        }
        if (stirProgress < 1f && steamOpacity > 0f && nextSteam <= 0f)
        {
            SpawnSteam();
            nextSteam = steamInterval * Range(0.82f, 1.22f);
        }
        foreach (Bubble bubble in bubbles)
            AnimateBubble(bubble, delta);
        foreach (Steam wisp in steam)
            AnimateSteam(wisp, delta);
    }

    private void SpawnBubble()
    {
        Bubble bubble = bubbles[bubbleIndex++ % bubbles.Length];
        bubble.origin = SurfacePoint();
        bubble.age = 0f;
        bubble.size = bubbleSize * Range(0.64f, 1.37f);
        bubble.life = bubbleLifetime * Range(0.73f, 1.32f);
        bubble.sway = Range(-1f, 1f);
    }

    private void AnimateBubble(Bubble item, float delta)
    {
        const float popDuration = 0.53f;
        if (item.age >= item.life + popDuration)
            return;

        item.age += delta;
        float forward = Mathf.Clamp01(item.age / item.life);
        float pop = Mathf.Clamp01((item.age - item.life) / popDuration);
        Color tint = Color.Lerp(activePigment, new Color(0.87f, 0.92f, 0.84f), 0.31f);
        Vector3 lift = new Vector3(item.sway * item.size * (0.22f + .42f * liquidEnergy), item.size * (.55f + .30f * liquidEnergy), 0f);
        Vector3 center = item.origin + lift * forward;
        float size = item.size * Mathf.Lerp(0.42f, 1f, forward);
        float squeeze = 1f + 0.09f * Mathf.Sin(forward * 8f + item.sway);
        float visible = bubbleOpacity * Mathf.SmoothStep(0f, 1f, forward * 5f) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.88f, 1f, forward)));
        Draw(item.shell, center, size * squeeze, size / squeeze, tint, visible);
        Draw(item.shine, center, size * squeeze, size / squeeze, new Color(1f, 0.96f, 0.82f), visible * 0.9f);

        float release = pop > 0f ? 1f - pop : 0f;
        float waveSize = item.size * Mathf.Lerp(0.68f, 2.2f, pop);
        Draw(item.ripple, item.origin, waveSize, waveSize * 0.42f, tint, release * release * bubbleOpacity * 0.48f);
        for (int i = 0; i < item.drops.Length; i++)
        {
            float spread = (i - 1f) * item.size * 0.68f;
            Vector3 position = center + new Vector3(spread * pop, item.size * (0.54f + i * 0.06f) *
                4f * pop * (1f - pop), 0f);
            float dropSize = item.size * (0.16f + i * 0.03f);
            Draw(item.drops[i], position, dropSize, dropSize * 1.2f, tint, release * bubbleOpacity * 0.68f);
        }
    }

    private void SpawnSteam()
    {
        Steam wisp = steam[steamIndex++ % steam.Length];
        wisp.origin = SurfacePoint();
        wisp.age = 0f;
        wisp.scale = Range(0.76f, 1.21f);
        wisp.drift = Range(-0.24f, 0.24f);
    }

    private void AnimateSteam(Steam wisp, float delta)
    {
        if (wisp.age >= steamLifetime)
            return;
        wisp.age += delta;
        float progress = Mathf.Clamp01(wisp.age / steamLifetime);
        float fade = Mathf.Sin(progress * Mathf.PI);
        float size = steamSize * wisp.scale * Mathf.Lerp(0.52f, 1.35f, progress);
        Vector3 position = wisp.origin + new Vector3(wisp.drift * progress,
            steamSize * 0.27f + steamRise * progress, 0f);
        Draw(wisp.sprite, position, size, size * 1.3f,
            Color.Lerp(new Color(0.94f, 0.89f, 0.78f), activePigment, 0.18f), fade * steamOpacity);
    }

    private Vector3 SurfacePoint()
    {
        float x = Range(-0.84f, 0.84f);
        float y = Range(-0.68f, 0.62f) * Mathf.Sqrt(1f - x * x);
        return SurfacePosition(new Vector2(x, y));
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private SpriteRenderer CreateRenderer(string label, Sprite sprite, int offset)
    {
        var effect = new GameObject(label);
        effect.transform.SetParent(transform, false);
        var renderer = effect.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = surface.sharedMaterial;
        renderer.sortingLayerID = surface.sortingLayerID;
        renderer.sortingOrder = surface.sortingOrder + offset;
        renderer.enabled = false;
        return renderer;
    }

    private void Draw(SpriteRenderer sprite, Vector3 position, float width, float height, Color tint, float alpha)
    {
        sprite.enabled = alpha > 0.001f;
        if (!sprite.enabled)
            return;

        tint.a = alpha;
        sprite.color = tint;
        sprite.transform.position = position;
        sprite.transform.localScale = new Vector3(width * inverseScale.x, height * inverseScale.y, 1f);
    }

    private static Sprite CreateShape(int shape)
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Potion effect",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        for (int row = 0; row < size; row++)
        for (int col = 0; col < size; col++)
        {
            float x = (col + 0.5f) * 2f / size - 1f;
            float y = (row + 0.5f) * 2f / size - 1f;
            float radius = Mathf.Sqrt(x * x + y * y);
            float rim = Mathf.Exp(-Mathf.Pow((radius - 0.77f) / 0.085f, 2f));
            float alpha;
            switch (shape)
            {
                case 0:
                    alpha = rim * (0.56f + 0.3f * y) + 0.22f * Mathf.Clamp01(0.84f - radius);
                    break;
                case 1:
                    alpha = 0.88f * SoftSpot(x + 0.32f, y - 0.5f, 0.23f, 0.105f) +
                            0.52f * SoftSpot(x + 0.56f, y - 0.23f, 0.10f, 0.13f) +
                            0.30f * SoftSpot(x - 0.34f, y + 0.52f, 0.19f, 0.07f);
                    break;
                case 2:
                    alpha = rim * 0.75f;
                    break;
                case 3:
                    alpha = Mathf.Clamp01((0.78f - radius) * 4f) * 0.75f + SoftSpot(x + 0.2f, y - 0.25f, 0.17f, 0.19f) * 0.2f;
                    break;
                default:
                    alpha = 0.49f * SoftSpot(x + 0.17f, y + 0.36f, 0.32f, 0.33f) +
                            0.55f * SoftSpot(x - 0.13f, y + 0.02f, 0.39f, 0.38f) +
                            0.38f * SoftSpot(x + 0.2f, y - 0.43f, 0.29f, 0.33f);
                    alpha *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1f, radius));
                    break;
            }
            pixels[row * size + col] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static float SoftSpot(float x, float y, float width, float height)
    {
        return Mathf.Exp(-(x * x / (width * width) + y * y / (height * height)) * 1.8f);
    }

    private void OnDestroy()
    {
        foreach (Sprite sprite in shapes)
        {
            if (sprite == null)
                continue;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
    }
}
