using System.Collections.Generic;
using UnityEngine;

public static class ShopActionAudio
{
    public enum Cue
    {
        Sale, WrongPotion, Infused, BottleHover, BottlePickUp, BottleSetDown, Cork,
        IngredientPlaced, CauldronSplash, PetalPulled, MushroomTorn, HerbGround,
        StirComplete, BottleFilled, Discard, StoryType, StoryPage, StoryChapter, StoryQuest, StoryComplete,
        AlchemyDiscovery, BookOpen, BookPage, MushroomPull,
        BookClose, Plant, Water, Harvest, Hover, Click, Purchase
    }

    private const int SampleRate = 24000;
    private static readonly Dictionary<Cue, AudioClip> Clips = new Dictionary<Cue, AudioClip>();
    private static AudioSource source, ingredientSource;
    private const string VolumeKey = "PotionShop.MasterVolume";
    private static readonly Dictionary<Cue, AudioClip> Recordings = new();
    private static readonly Dictionary<Cue, float> NextAllowed = new();
    private static int lastActionFrame = -1;
    internal static int Volume { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeVolume()
    {
        Volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 80), 0, 100);
        AudioListener.volume = Volume * .01f;
    }

    internal static void SetVolume(int percent)
    {
        Volume = Mathf.Clamp(percent, 0, 100);
        AudioListener.volume = Volume * .01f;
        PlayerPrefs.SetInt(VolumeKey, Volume);
        PlayerPrefs.Save();
    }

    // Gains are relative to the original recordings. Restrict fast repeat events separately.
    private static (string name, float gain, float interval) Recording(Cue cue) => cue switch
    {
        Cue.Sale or Cue.Purchase => ("collect_03_silver_coin", .37f, .14f),
        Cue.Cork => ("cancel_03_cork_back_in", .42f, .25f),
        Cue.Infused => ("notify_04_cauldron_ready", .23f, .75f),
        Cue.CauldronSplash => ("potion_ingredient_drop", .33f, .13f),
        Cue.MushroomTorn => ("mushroom_pop", .28f, .2f),
        Cue.StirComplete => ("confirm_02_potion_brewed", .33f, .45f),
        Cue.Discard => ("cancel_02_puff_of_smoke", .22f, .18f),
        Cue.StoryQuest => ("confirm_04_moon_chime", .17f, .9f),
        Cue.StoryComplete => ("success_04_moon_blessing", .34f, .6f),
        Cue.AlchemyDiscovery => ("success_03_spell_learned", .22f, .65f),
        Cue.BookOpen => ("menu_01_spellbook_open", .29f, .22f),
        Cue.BookClose => ("menu_02_spellbook_close", .26f, .22f),
        Cue.BookPage => ("menu_03_page_turn", .24f, .16f),
        Cue.Plant => ("collect_01_herb_pickup", .26f, .14f),
        Cue.Water => ("potion_pour", .24f, .45f),
        Cue.Harvest => ("herb_gather", .33f, .25f),
        Cue.Hover => ("hover_01_music_box_tick", .085f, .18f),
        Cue.Click => ("click_03_rune_tap", .22f, .09f),
        _ => default
    };
    private static float lastHover = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        foreach (AudioClip clip in Clips.Values)
        {
            if (clip != null)
                Object.Destroy(clip);
        }
        Clips.Clear();
        Recordings.Clear();
        NextAllowed.Clear();
        source = ingredientSource = null;
        lastActionFrame = -1;
        lastHover = float.NegativeInfinity;
    }

    public static void Play(Cue cue) => Play(cue, null);

    public static void PlayIngredient(Cue cue, IngredientData ingredient) => Play(cue, ingredient);

    private static void Play(Cue cue, IngredientData ingredient)
    {
        if (cue == Cue.BottleHover)
        {
            float now = Time.unscaledTime;
            if (now - lastHover < 0.15f)
                return;
            lastHover = now;
        }

        if (cue == Cue.Click && lastActionFrame == Time.frameCount) return;
        if (cue != Cue.Click && cue != Cue.Hover && cue != Cue.StoryType)
            lastActionFrame = Time.frameCount;

        var sound = Recording(cue);
        AudioClip clip = ingredient ? ingredient.processingSound : null;
        float gain = clip ? ingredient.soundVolume : 1f;
        if (!clip && sound.name != null)
        {
            if (NextAllowed.TryGetValue(cue, out float next) && Time.unscaledTime < next) return;
            NextAllowed[cue] = Time.unscaledTime + sound.interval;
            if (!Recordings.TryGetValue(cue, out clip) || !clip)
            {
                clip = Resources.Load<AudioClip>("WitchyAudio/" + sound.name);
                Recordings[cue] = clip;
            }
            if (clip) gain = sound.gain;
            else if (cue >= Cue.BookClose) return;
        }
        if (!clip)
        {
            if (!Clips.TryGetValue(cue, out clip))
            {
                clip = Render(cue);
                Clips.Add(cue, clip);
            }
            if (ingredient) gain = Mathf.Lerp(.55f, 1f, ingredient.soundVolume);
        }

        if (!source)
        {
            var player = new GameObject("Shop Action Audio");
            Object.DontDestroyOnLoad(player);
            source = player.AddComponent<AudioSource>();
            ingredientSource = player.AddComponent<AudioSource>();
            source.playOnAwake = ingredientSource.playOnAwake = false;
        }
        if (ingredient)
        {
            ingredientSource.pitch = ingredient.soundPitch * Random.Range(.95f, 1.05f);
            ingredientSource.PlayOneShot(clip, gain);
        }
        else source.PlayOneShot(clip, gain);
    }

    private readonly struct Layer
    {
        public readonly float Delay, Duration, StartHz, EndHz, Volume, Texture, Ring;

        public Layer(float delay, float duration, float startHz, float endHz,
            float volume, float texture = 0f, float ring = 0f)
        {
            Delay = delay;
            Duration = duration;
            StartHz = startHz;
            EndHz = endHz;
            Volume = volume;
            Texture = texture;
            Ring = ring;
        }
    }

    private static Layer[] Layers(Cue cue)
    {
        switch (cue)
        {
            case Cue.Sale:
                return new[] { new Layer(0f, .19f, 830f, 826f, .15f, .04f, .38f),
                    new Layer(.057f, .24f, 1137f, 1136f, .145f, .03f, .3f) };
            case Cue.WrongPotion:
                return new[] { new Layer(0f, .12f, 430f, 318f, .095f, .1f),
                    new Layer(.07f, .13f, 295f, 230f, .065f) };
            case Cue.Infused:
                return new[] { new Layer(0f, .30f, 520f, 520f, .093f, 0f, .12f),
                    new Layer(.092f, .34f, 778f, 778f, .088f, 0f, .11f) };
            case Cue.BottleHover:
                return new[] { new Layer(0f, .105f, 924f, 904f, .042f, .04f, .22f) };
            case Cue.BottlePickUp:
                return new[] { new Layer(0f, .13f, 691f, 712f, .082f, .10f, .33f) };
            case Cue.BottleSetDown:
                return new[] { new Layer(0f, .093f, 210f, 117f, .13f, .28f),
                    new Layer(.012f, .08f, 640f, 580f, .045f, 0f, .28f) };
            case Cue.Cork:
                return new[] { new Layer(0f, .095f, 530f, 132f, .22f, .40f),
                    new Layer(.014f, .12f, 149f, 102f, .10f, .52f) };
            case Cue.IngredientPlaced:
                return new[] { new Layer(0f, .11f, 198f, 119f, .11f, .49f) };
            case Cue.CauldronSplash:
                return new[] { new Layer(0f, .16f, 180f, 348f, .14f, .58f),
                    new Layer(.036f, .18f, 398f, 677f, .087f, .2f),
                    new Layer(.091f, .14f, 628f, 475f, .061f, .34f) };
            case Cue.PetalPulled:
                return new[] { new Layer(0f, .093f, 510f, 380f, .10f, .85f) };
            case Cue.MushroomTorn:
                return new[] { new Layer(0f, .13f, 240f, 143f, .14f, .7f),
                    new Layer(.028f, .083f, 385f, 245f, .08f, .8f) };
            case Cue.HerbGround:
                return new[] { new Layer(0f, .16f, 155f, 111f, .095f, .81f) };
            case Cue.StirComplete:
                return new[] { new Layer(0f, .19f, 355f, 486f, .076f, .32f),
                    new Layer(.055f, .19f, 550f, 650f, .061f, .17f) };
            case Cue.BottleFilled:
                return new[] { new Layer(0f, .13f, 310f, 548f, .098f, .23f) };
            case Cue.Discard:
                return new[] { new Layer(0f, .15f, 382f, 155f, .10f, .62f),
                    new Layer(.067f, .085f, 180f, 93f, .07f, .47f) };
            case Cue.StoryType:
                return new[] { new Layer(0f, .045f, 290f, 175f, .039f, .74f) };
            case Cue.StoryPage:
                return new[] { new Layer(0f, .085f, 422f, 326f, .058f, .47f) };
            case Cue.StoryChapter:
                return new[] { new Layer(0f, .61f, 392f, 392f, .081f, .06f, .25f),
                    new Layer(.12f, .64f, 587f, 587f, .064f, .04f, .22f) };
            case Cue.StoryQuest:
                return new[] { new Layer(0f, .19f, 523f, 523f, .065f, .06f, .2f),
                    new Layer(.07f, .22f, 698f, 698f, .055f, .05f, .2f) };
            case Cue.StoryComplete:
                return new[] { new Layer(0f, .50f, 392f, 392f, .082f, .07f, .20f),
                    new Layer(.10f, .52f, 523f, 523f, .068f, .06f, .24f),
                    new Layer(.20f, .62f, 784f, 784f, .055f, .04f, .14f) };
            case Cue.AlchemyDiscovery:
                return new[] { new Layer(0f, .30f, 290f, 201f, .064f, .82f),
                    new Layer(.08f, .41f, 600f, 600f, .059f, .16f, .42f),
                    new Layer(.19f, .44f, 801f, 801f, .047f, .11f, .33f) };
            case Cue.BookOpen:
                return new[] { new Layer(0f, .26f, 345f, 128f, .091f, .88f),
                    new Layer(.12f, .15f, 229f, 102f, .038f, .74f) };
            case Cue.BookPage:
                return new[] { new Layer(0f, .21f, 986f, 280f, .065f, .94f),
                    new Layer(.076f, .11f, 518f, 201f, .039f, .80f) };
            case Cue.MushroomPull:
                return new[] { new Layer(0f, .09f, 372f, 149f, .075f, .81f),
                    new Layer(.029f, .075f, 642f, 297f, .025f, .78f) };
            default:
                throw new System.ArgumentOutOfRangeException(nameof(cue));
        }
    }

    private static AudioClip Render(Cue cue)
    {
        Layer[] layers = Layers(cue);
        int length = 0;
        foreach (Layer layer in layers)
            length = Mathf.Max(length, Mathf.CeilToInt(layer.Delay * SampleRate) + Mathf.CeilToInt(layer.Duration * SampleRate));

        var samples = new float[length];
        var noise = new System.Random(9421 + (int)cue);
        foreach (Layer layer in layers)
        {
            int offset = Mathf.CeilToInt(layer.Delay * SampleRate);
            int count = Mathf.CeilToInt(layer.Duration * SampleRate);
            float phase = 0f;
            float lowNoise = 0f;
            for (int i = 0; i < count; i++)
            {
                float time = i / (float)SampleRate;
                float progress = i / (float)count;
                phase += Mathf.Lerp(layer.StartHz, layer.EndHz, Mathf.Sqrt(progress)) * (2f * Mathf.PI / SampleRate);
                float attack = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, time / 0.006f));
                float envelope = attack * (1f - progress) * (1f - progress);
                float grain = (float)(noise.NextDouble() * 2.0 - 1.0);
                lowNoise += 0.22f * (grain - lowNoise);
                float resonant = Mathf.Sin(phase) + layer.Ring * 0.45f * Mathf.Sin(phase * 2.67f);
                float material = Mathf.Lerp(resonant, lowNoise * 1.65f, layer.Texture);
                samples[offset + i] += envelope * layer.Volume * material;
            }
        }

        AudioClip clip = AudioClip.Create(cue.ToString(), length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
