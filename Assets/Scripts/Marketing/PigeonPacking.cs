using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using static MarketingCanvas;
using static MarketingSession;

public sealed partial class PigeonWorkshop
{
    enum Fold { Behind, Across, Tighten, Left, Right, Finished }
    Fold fold;
    RectTransform bundle;
    static readonly Vector2 tie = At(110, 80);
    static readonly Vector2 scrollCenter = At(133, 30);
    Image knot, leftTail, rightTail, leftLoop, rightLoop, halo;
    VelvetStrip back, front, loose, link;
    Image directionArrow;

    static Vector2 Gesture(Fold stage) => stage switch
    {
        Fold.Behind => At(0, 174),
        Fold.Across => At(0, -160),
        Fold.Tighten => At(94, 0),
        Fold.Left => At(-84, 0),
        Fold.Right => At(84, 0),
        _ => Vector2.zero
    };

    void ShowDirection(Vector2 start, Vector2 motion, Vector2 offset)
    {
        directionArrow.enabled = motion.sqrMagnitude > .01f;
        if (!directionArrow.enabled) return;
        float wave = .5f - .5f * Mathf.Cos(5 * Time.unscaledTime);
        var rect = directionArrow.rectTransform;
        var center = start + offset + motion.normalized * (57 + 24 * wave);
        rect.anchoredPosition = At(Mathf.Clamp(center.x, -525, 525), Mathf.Clamp(center.y, -267, 211));
        rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(motion.y, motion.x) * Mathf.Rad2Deg);
        directionArrow.color = new Color(1, 1, 1, .79f + wave * .21f);
    }
    Vector2 grip, origin, velocity, pulledEnd;
    float amount, tension, leftSize, rightSize;

    static Sprite Cloth(string name) => Resources.Load<Sprite>("CourierVelvet/" + name);

    static void ContactShadow(Graphic part, Vector2 offset)
    {
        var shade = part.gameObject.AddComponent<Shadow>();
        shade.effectDistance = offset;
        shade.effectColor = new Color(.22f, .05f, .03f, .31f);
    }

    Image Piece(string name, float width)
    {
        Sprite sprite = Cloth(name);
        var size = At(width, width * sprite.rect.height / sprite.rect.width);
        var img = street.ui.Pic(bundle, name, sprite, tie, size);
        ContactShadow(img, At(2, -4));
        return img;
    }

    VelvetStrip Strip(Transform parent, string label)
    {
        var r = ShopUi.Rect(parent, label, At(1200, 675), Vector2.zero);
        r.gameObject.AddComponent<CanvasRenderer>();
        var strip = r.gameObject.AddComponent<VelvetStrip>();
        strip.sprite = Cloth("Fabric");
        strip.raycastTarget = false;
        return strip;
    }

    void BeginTie()
    {
        step = Step.Tie;
        tension = leftSize = rightSize = 0;
        bundle = ShopUi.Rect(table, "Courier close-up", At(1200, 675), Vector2.zero);
        carrier.transform.SetParent(bundle, false);
        carrier.rectTransform.anchoredPosition = At(-277, 21);
        carrier.rectTransform.sizeDelta = At(534, 637);

        back = Strip(bundle, "Ribbon behind parchment");
        Vector2 paperSize = At(588, 181);
        var shadow = street.ui.Pic(bundle, "Parchment shadow", roll.sprite, scrollCenter + At(3, -6), paperSize);
        shadow.color = new Color(.19f, .10f, .25f, .28f);
        roll.transform.SetParent(bundle, false);
        roll.rectTransform.anchoredPosition = scrollCenter;
        roll.rectTransform.sizeDelta = paperSize;
        roll.preserveAspect = true;
        // Alpha clip just the fitted band to the actual rolled paper. The free end
        // and bow live outside this mask so the player can pull them over the edge.
        roll.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        front = Strip(roll.transform, "Ribbon around parchment");
        ContactShadow(front, At(4, -2));

        link = Strip(bundle, "Ribbon through ring");
        ContactShadow(link, At(1, -4));
        // Let the brass ring itself occlude the tucked end. A cropped overlay
        // would leave a visible seam where the paper meets the ring.
        carrier.transform.SetAsLastSibling();
        halo = Dot(bundle, "Loose end highlight", tie, 108, Color.clear);
        loose = Strip(bundle, "Free ribbon");
        ContactShadow(loose, At(2, -4));
        leftTail = Piece("TailLeft", 59);
        rightTail = Piece("TailRight", 59);
        leftLoop = Piece("LoopLeft", 158);
        rightLoop = Piece("LoopRight", 158);
        knot = Piece("Knot", 62);
        directionArrow.transform.SetParent(bundle, false);

        var reveal = bundle.gameObject.AddComponent<CanvasGroup>();
        reveal.alpha = 0;
        reveal.DOFade(1, .25f).SetLink(table.gameObject);
        bundle.localScale = Vector3.one * .88f;
        bundle.DOScale(1f, .36f).SetEase(Ease.OutCubic).SetLink(table.gameObject);
        velocity = Vector2.zero;
        ChangeFold(Fold.Behind);
        grip = Rest();
        Paint(grip);
        ShowDirection(grip, Gesture(fold), At(-75, 0));
    }

    void ChangeFold(Fold next)
    {
        fold=next; drag=false; amount=0; clock=0;
        street.Instruct(next switch {
            Fold.Behind=>L("Lift the loose end behind the scroll.","Поднимите свободный конец ленты за свитком."),
            Fold.Across=>L("Bring the ribbon down over the scroll.","Потяните ленту вниз поверх свитка."),
            Fold.Tighten=>L("Pull the end to the right to tighten.","Потяните конец вправо, чтобы затянуть узел."),
            Fold.Left=>L("Draw a loop out of the knot to the left.","Вытяните из узла петельку влево."),
            Fold.Right=>L("Draw the second loop to the right.","Теперь вытяните вторую петельку вправо."),
            _=>L("Ready to fly!","Можно лететь!")});
    }
    Vector2 Rest() => fold switch
    {
        Fold.Behind => At(56, -119),
        Fold.Across => tie + At(61, 101),
        Fold.Tighten => tie + At(43, -96),
        Fold.Left => tie + At(-19, 0),
        Fold.Right => tie + At(19, 0),
        _ => tie
    };

    void Pack(Vector2 p, Vector2 start, bool down, bool up, float move)
    {
        float dt = Time.unscaledDeltaTime;
        clock += dt;
        if (fold == Fold.Finished)
        {
            bundle.anchoredPosition = At(0, 8 * Mathf.Sin(Mathf.PI * Mathf.Clamp01(clock * 2)));
            bundle.GetComponent<CanvasGroup>().alpha = 1 - Mathf.SmoothStep(0, 1, (clock - 1.6f) / .45f);
            if (clock > 2.05f) { BeginAim(); return; }
        }
        bool hot = fold != Fold.Finished && Vector2.Distance(start, grip) < 75;
        if (down && hot && clock > .12f) { drag = true; origin = start; }
        var rest = Rest();
        var goal = rest;
        if (drag)
        {
            Vector2 d = p - origin;
            Vector2 motion = Gesture(fold);
            amount = motion == Vector2.zero ? 0 : Mathf.Clamp01(Vector2.Dot(d, motion) / motion.sqrMagnitude);
            float arc = Mathf.Sin(amount * Mathf.PI);
            float drift = Mathf.Clamp(d.x * .2f, -25, 25) * arc;
            goal = fold switch
            {
                Fold.Behind => Vector2.Lerp(rest, tie + At(61, 101), amount) + At(42 * arc + drift, 0),
                Fold.Across => Vector2.Lerp(rest, tie + At(43, -96), amount) + At(43 * arc + drift, 0),
                Fold.Tighten => rest + At(amount * 105, amount * 68 + Mathf.Clamp(d.y * .2f, -15, 15)),
                Fold.Left or Fold.Right => rest + At((fold == Fold.Left ? -1 : 1) * 105 * amount,
                    18 * amount + Mathf.Clamp(d.y * .2f, -10, 10)),
                _ => rest
            };
            if (move > .5f && fold < Fold.Finished) street.sound.Stroke(StreetCue.Twine);
            if (amount >= .96f)
            {
                if (fold == Fold.Right || fold == Fold.Tighten) street.sound.Play(StreetCue.Bow);
                if (fold == Fold.Right) street.sound.Play(StreetCue.Coo);
                if (fold == Fold.Tighten) pulledEnd = grip;
                ChangeFold(fold + 1);
                goal = Rest();
            }
            if (up || !UnityEngine.InputSystem.Mouse.current.leftButton.isPressed) drag = false;
        }
        else
        {
            amount = Mathf.MoveTowards(amount, 0, dt * 4);
            if (fold <= Fold.Tighten) goal.y += 3 * Mathf.Sin(clock * 3);
        }
        grip = Vector2.SmoothDamp(grip, goal, ref velocity, drag ? .04f : .09f, 5000, dt);
        halo.rectTransform.anchoredPosition = grip;
        halo.color = new Color(1, .82f, .35f, hot ? .83f : .49f + .17f * Mathf.Sin(clock * 3));
        halo.enabled = fold != Fold.Finished;
        Vector2 offset = fold switch
        {
            Fold.Behind => At(-75, 0),
            Fold.Across => At(85, 0),
            Fold.Tighten => At(0, -56),
            _ => At(0, 82)
        };
        ShowDirection(grip, Gesture(fold), offset);
        Paint(grip);
    }

    void Paint(Vector2 end)
    {
        float dt = Time.unscaledDeltaTime;
        float pull = fold > Fold.Tighten ? 1 : fold == Fold.Tighten ? amount : 0;
        tension = Mathf.Lerp(tension, pull, 1 - Mathf.Exp(-16 * dt));
        float sway = 1.8f * Mathf.Sin(Time.unscaledTime * 3) * (1 - tension);
        // Feed the strap under the knot, leaving enough overlap for the curved gold edges.
        link.Drape(At(-125, 116), At(-65, 72 - 8 * (1 - tension)), At(37, 65 + sway),
            tie + At(9, 1), 45);

        // The hand passes behind the roll before drawing the other end over the front.
        back.enabled = fold == Fold.Behind;
        if (back.enabled)
        {
            var anchor = tie + At(-3, -14);
            var span = end - anchor;
            back.Drape(anchor, anchor + span * .38f + At(25, 0),
                end - span * .32f + At(-18 + sway, 0), end, 49, true);
        }
        // The anchored strand stays wrapped while the other end passes behind the roll.
        // Start inside the knot and curl back under the lower edge of the paper mask.
        float x = tie.x - scrollCenter.x;
        front.Drape(At(x + 1, 55), At(x - 3, 30), At(x - 25 + 9 * tension, -42),
            At(x + 2, -63), 57 - 5 * tension, false, true);
        float settle = fold < Fold.Left ? 0 : fold == Fold.Left ? Mathf.SmoothStep(0, 1, clock * 5) : 1;
        loose.enabled = fold == Fold.Across || fold == Fold.Tighten || (fold == Fold.Left && settle < 1);
        if (loose.enabled)
        {
            // Follow the released end down to the tip of the finished tail.
            if (fold == Fold.Left) end = Vector2.Lerp(pulledEnd, tie + At(61, -82), settle);
            loose.color = new Color(1, 1, 1, 1 - settle * settle);
            Vector2 span = end - tie;
            Vector2 bend = At(-span.y * .19f, -15f * (1 - tension));
            loose.Drape(tie - span.normalized * 8, tie + span * .33f + bend, end - span * .33f - bend * .45f, end, 47, true);
        }

        // Keep each finished loop pinned under the knot. No switch to a second
        // illustration when the right loop settles.
        float response = 1 - Mathf.Exp(-20 * dt);
        leftSize = Mathf.Lerp(leftSize, fold > Fold.Left ? 1 : fold == Fold.Left ? amount : 0, response);
        rightSize = Mathf.Lerp(rightSize, fold > Fold.Right ? 1 : fold == Fold.Right ? amount : 0, response);
        float bounce = fold == Fold.Finished ? Mathf.Sin(clock * 16) * Mathf.Exp(-clock * 6) : 0;
        knot.rectTransform.localScale = Vector3.one * (.84f + .16f * tension + .065f * bounce);
        Tail(leftTail, -1, 1f);
        Tail(rightTail, 1, settle);
        Loop(leftLoop, -1, leftSize);
        Loop(rightLoop, 1, rightSize);

        void Tail(Image tail, int sign, float size)
        {
            tail.enabled = size > .005f;
            float angle = sign * (24 + tension * 12 + 4 * bounce) + sway;
            var rect = tail.rectTransform;
            rect.localRotation = Quaternion.Euler(0, 0, angle);
            rect.localScale = Vector3.one * size;
            // Pin the fabric inside the knot even when the tail swings or scales in.
            var attachment = At(sign * 4, rect.sizeDelta.y * .5f - 13);
            rect.anchoredPosition = tie + At(sign * 4, -1) - (Vector2)(rect.localRotation * attachment) * size;
        }
        void Loop(Image loop, int sign, float size)
        {
            loop.enabled = size > .01f;
            var rect = loop.rectTransform;
            float scale = size * (1 + .035f * bounce);
            rect.localScale = Vector3.one * scale;
            rect.localRotation = Quaternion.Euler(0, 0, sign * (-16 * (1 - size) + 3 * bounce));
            rect.anchoredPosition = tie + (Vector2)(rect.localRotation * At(sign * 72, 19)) * scale;
        }
    }
}
