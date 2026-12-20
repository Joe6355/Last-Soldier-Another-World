using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Each control owns one finger; dragging another control cannot release it.
public class TouchControl : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    // Preserve serialized value 1 used by the existing fire control.
    public enum Kind { Move, Fire, Hold, Toggle, Layout }
    [SerializeField] private Kind kind;
    [SerializeField] private RectTransform thumb;
    [SerializeField] private RectTransform baseVisual;
    [SerializeField] private MobileControls layoutOwner;
    [SerializeField] private bool floating;
    [SerializeField, Min(1f)] private float joystickRadius = 64f;
    [SerializeField, Range(0f, .5f)] private float deadZone = .15f;
    [SerializeField, Min(.1f)] private float manualAimHoldDelay = .2f;
    private int pointerId = int.MinValue;
    private bool pressQueued, layoutDrag;
    private Vector2 origin, basePosition, thumbPosition;
    private float pressedAt;
    private bool automaticPress, manualAim, queuedManualAim;
    private Vector2 queuedDirection;
    public bool IsHeld => pointerId != int.MinValue;
    public Vector2 Value { get; private set; }
    public Vector2 LastDirection { get; private set; } = Vector2.down;
    public bool HasQueuedPress => pressQueued;
    public bool IsManualAim => kind == Kind.Fire && IsHeld && manualAim && !layoutDrag;
    public bool QueuedManualAim => pressQueued && queuedManualAim;
    public Vector2 QueuedDirection => queuedDirection;
    public bool IsRepeating => kind == Kind.Fire && IsHeld && !layoutDrag && layoutOwner != null
        && automaticPress && layoutOwner.AutomaticSelected && Time.unscaledTime - pressedAt >= .18f;

#if LAST_SOLDIER_RUSTORE
    internal void BindLayout(MobileControls owner) { kind = Kind.Layout; layoutOwner = owner; }
#endif

    private void Awake()
    {
        if (baseVisual != null) basePosition = baseVisual.anchoredPosition;
        if (thumb != null) thumbPosition = thumb.anchoredPosition;
        if (kind == Kind.Fire && thumb != null) thumb.gameObject.SetActive(false);
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (!isActiveAndEnabled || IsHeld || data.button != PointerEventData.InputButton.Left) return;
        if (layoutOwner != null && layoutOwner.IsEditingLayout)
        {
            if (!layoutOwner.BeginControlDrag(transform, data.position)) return;
            pointerId = data.pointerId; layoutDrag = true;
            return;
        }
        var selectable = GetComponent<Selectable>();
        if (selectable != null && !selectable.IsInteractable()) return;
        if (kind == Kind.Layout || layoutOwner != null && !layoutOwner.CanControl
            || kind == Kind.Fire && (!TipsManager.Allows(TipsManager.GuideAction.Fire) || pressQueued)) return;
        pointerId = data.pointerId; pressedAt = Time.unscaledTime;
        if (kind == Kind.Fire)
        {
            if (!LocalPoint(data, out origin)) { ResetControl(); return; }
            automaticPress = layoutOwner != null && layoutOwner.AutomaticSelected;
            manualAim = false;
            if (layoutOwner != null) LastDirection = layoutOwner.ResolveShotDirection();
            // Одиночный выстрел ждёт отпускания, чтобы удержание не тратило стрелу.
            if (automaticPress) pressQueued = true;
        }
        if (kind == Kind.Move)
        {
            if (!LocalPoint(data, out var point)) { ResetControl(); return; }
            origin = floating ? point : ((RectTransform)transform).rect.center;
            if (floating && baseVisual != null) baseVisual.anchoredPosition = origin;
            UpdateValue(data);
        }
    }
    public void OnDrag(PointerEventData data)
    {
        if (data.pointerId != pointerId || !isActiveAndEnabled) return;
        if (layoutDrag) layoutOwner.DragControl(data.position);
        else UpdateValue(data);
    }
    public void OnPointerUp(PointerEventData data)
    {
        if (data.pointerId != pointerId) return;
        if (layoutDrag)
        {
            layoutOwner.EndControlDrag(); Release(true); return;
        }
        for (int i = 0; i < Input.touchCount; i++)
            if (Input.GetTouch(i).fingerId == pointerId && Input.GetTouch(i).phase == TouchPhase.Canceled) { ResetControl(); return; }
        if (layoutOwner != null && !layoutOwner.CanControl) { ResetControl(); return; }
        if (kind == Kind.Fire && !automaticPress)
        {
            UpdateValue(data);
            if (Time.unscaledTime - pressedAt >= manualAimHoldDelay) BeginManualAim();
            queuedManualAim = manualAim;
            queuedDirection = LastDirection;
            pressQueued = true;
        }
        if (kind == Kind.Toggle) pressQueued = true;
        Release(false);
    }
    private void Update()
    {
        if (kind != Kind.Fire || !IsHeld || layoutDrag) return;
        if (layoutOwner != null && !layoutOwner.CanControl) { ResetControl(); return; }
        if (!automaticPress && !manualAim && Time.unscaledTime - pressedAt >= manualAimHoldDelay) BeginManualAim();
    }
    private void BeginManualAim()
    {
        manualAim = true;
        if (thumb != null)
        {
            thumb.gameObject.SetActive(true);
            // Keep the marker on the rim so it cannot cover the arrowhead or caption.
            float radius = (((RectTransform)transform).rect.width - thumb.rect.width) * .5f;
            thumb.anchoredPosition = thumbPosition + LastDirection * radius;
        }
    }
    private bool LocalPoint(PointerEventData data, out Vector2 point) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
            data.position, data.pressEventCamera, out point);

    private void UpdateValue(PointerEventData data)
    {
        if ((kind != Kind.Move && kind != Kind.Fire) || !LocalPoint(data, out var local)) return;
        var raw = Vector2.ClampMagnitude((local - origin) / joystickRadius, 1f);
        // A small drift while holding automatic fire should not break the target lock.
        // Once steering, return close to the original touch to resume auto-aim.
        float threshold = automaticPress && !manualAim ? Mathf.Max(.30f, deadZone) : deadZone;
        Value = raw.sqrMagnitude <= threshold * threshold ? Vector2.zero : raw;
        if (Value != Vector2.zero)
        {
            LastDirection = Value.normalized;
            if (kind == Kind.Fire) BeginManualAim();
        }
        else if (automaticPress && manualAim)
        {
            manualAim = false;
            if (thumb != null) thumb.gameObject.SetActive(false);
        }
        if (kind == Kind.Fire) return;
        if (thumb != null) thumb.anchoredPosition = (floating ? origin : thumbPosition) + raw * joystickRadius * .58f;
    }
    public bool ConsumePress()
    {
        bool result = pressQueued; pressQueued = queuedManualAim = false; return result;
    }
    public void ResetControl() => Release(true);
    private void Release(bool cancelPress)
    {
        pointerId = int.MinValue; Value = Vector2.zero; layoutDrag = manualAim = automaticPress = false;
        if (cancelPress) { pressQueued = queuedManualAim = false; queuedDirection = Vector2.zero; }
        if (thumb != null) thumb.anchoredPosition = thumbPosition;
        if (kind == Kind.Fire && thumb != null) thumb.gameObject.SetActive(false);
        if (baseVisual != null) baseVisual.anchoredPosition = basePosition;
    }
    private void OnDisable() => ResetControl();
}
