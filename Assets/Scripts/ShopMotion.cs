using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

internal sealed class ShopMotion : MonoBehaviour
{
    internal static bool WorldPress => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
        (!EventSystem.current || !EventSystem.current.IsPointerOverGameObject());

    private Tween movement;
    private Vector3 rest;
    private bool remove;
    private Action finished;

    internal static void Settle(Transform target, Vector3 destination, float seconds = .18f,
        float arc = .08f, bool removeAtEnd = false, Action onFinish = null)
    {
        var motion = target.GetComponent<ShopMotion>();
        if (!motion) motion = target.gameObject.AddComponent<ShopMotion>();
        motion.movement?.Kill();
        motion.rest = destination;
        motion.remove = removeAtEnd;
        motion.finished = onFinish;
        Vector3 start = target.position;
        motion.movement = DOVirtual.Float(0, 1, seconds, t =>
        {
            if (!removeAtEnd && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return;
            target.position = Vector3.LerpUnclamped(start, destination, t) + Vector3.up * (arc * Mathf.Sin(t * Mathf.PI));
        }).SetEase(Ease.OutCubic).SetUpdate(UpdateType.Late, true).SetLink(target.gameObject)
            .OnComplete(motion.Complete);
        motion.enabled = true;
    }

    private void LateUpdate()
    {
        if (remove || movement == null || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        movement.Kill();
        movement = null;
        if (finished != null) Complete();
        else enabled = false;
    }

    private void Complete()
    {
        movement = null;
        transform.position = rest;
        var callback = finished;
        finished = null;
        enabled = false;
        callback?.Invoke();
        if (remove) Destroy(gameObject);
    }

    private void OnDisable()
    {
        movement?.Kill();
        movement = null;
        finished = null;
    }
}
