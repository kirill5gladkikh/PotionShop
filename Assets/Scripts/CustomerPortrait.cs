using System;
using UnityEngine;

public sealed class CustomerPortrait : MonoBehaviour
{
    [Serializable]
    private struct Portrait
    {
        public Sprite open;
    }

    [SerializeField] private SpriteRenderer target;
    [SerializeField] private Portrait[] portraits;

    private Vector3 position;
    private Vector3 scale;
    private Vector3 bottom;
    private float height;
    private float appearedAt;
    private float reactionAt = -10f;
    private float reactionTilt;
    private bool relieved;
    private bool watchingBottle;
    private float attention;

    internal void WatchBottle(bool visible) => watchingBottle = visible;

    internal void ReactToSale(bool pleased)
    {
        reactionAt = Time.unscaledTime + .19f;
        relieved = pleased;
        reactionTilt = pleased ? -8f : 10f;
    }
    private int shown = -1;
    internal Vector2 AlchemyScale { get; set; } = Vector2.one;

    private void Awake()
    {
        position = target.transform.localPosition;
        scale = target.transform.localScale;
        Bounds bounds = target.sprite.bounds;
        bottom = position + Vector3.Scale(scale, new Vector3(bounds.center.x, bounds.min.y, 0f));
        height = bounds.size.y * scale.y;
    }

    public void Show(int index)
    {
        if (index < 0 || index >= portraits.Length || portraits[index].open == null)
            return;

        shown = index;
        watchingBottle = false;
        reactionAt = -10f;
        appearedAt = Time.unscaledTime;
        ApplyPose(appearedAt, portraits[index].open);
    }

    private void LateUpdate()
    {
        if (shown < 0)
            return;

        ApplyPose(Time.unscaledTime, portraits[shown].open);
    }

    private void ApplyPose(float now, Sprite frame)
    {
        target.sprite = frame;
        Bounds bounds = frame.bounds;
        float breath = Mathf.Sin((now - appearedAt) * 1.9f);
        float age = now - reactionAt;
        float reaction = Mathf.Sin(Mathf.Clamp01(age / .88f) * Mathf.PI);
        float glance = watchingBottle ? 1f : Mathf.Sin(now * 1.42f) > .94f ? .34f : 0f;
        attention = Mathf.MoveTowards(attention, glance, Time.unscaledDeltaTime * 4);
        target.transform.localRotation = Quaternion.Euler(0, 0, reactionTilt * reaction + attention * 3.1f);
        float fit = height / bounds.size.y;
        float recoil = relieved ? -.025f : .07f;
        var animatedScale = new Vector3(fit * (1f + breath * .004f - recoil * reaction * .8f) * AlchemyScale.x,
            fit * (1f + breath * .012f + recoil * reaction) * AlchemyScale.y, scale.z);
        target.transform.localScale = animatedScale;
        float pleasedLift = relieved ? .07f * reaction : 0f;
        target.transform.localPosition = bottom + Vector3.up * pleasedLift - target.transform.localRotation *
            Vector3.Scale(animatedScale, new Vector3(bounds.center.x, bounds.min.y, 0f));
    }
}
