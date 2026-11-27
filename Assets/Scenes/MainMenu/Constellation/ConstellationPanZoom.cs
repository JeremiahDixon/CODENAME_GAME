using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Drag to pan and scroll to zoom the constellation map. Sits on the viewport; drags that start on a
/// star bubble up to here too (and then don't count as a click). Also eases to a target when asked.
/// </summary>
public class ConstellationPanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    public RectTransform content;
    public float minZoom = 0.35f;
    public float maxZoom = 1.4f;
    [Tooltip("How far (in map units) the view may move from the centre in any direction.")]
    public float mapExtent = 1350f;
    public float zoomStep = 0.1f;

    Canvas canvas;
    Vector2? easeTarget;

    public bool IsDragging { get; private set; }

    void Awake()
    {
        canvas = GetComponentInParent<Canvas>();
    }

    public void SetView(Vector2 mapPoint, float zoom)
    {
        easeTarget = null;
        content.localScale = Vector3.one * Mathf.Clamp(zoom, minZoom, maxZoom);
        content.anchoredPosition = Clamp(-mapPoint * content.localScale.x);
    }

    /// <summary>Smoothly moves the view so <paramref name="mapPoint"/> is centred.</summary>
    public void EaseTo(Vector2 mapPoint) => easeTarget = mapPoint;

    void Update()
    {
        if (easeTarget == null || IsDragging) return;
        Vector2 target = Clamp(-easeTarget.Value * content.localScale.x);
        content.anchoredPosition = Vector2.Lerp(content.anchoredPosition, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        if ((content.anchoredPosition - target).sqrMagnitude < 1f) easeTarget = null;
    }

    /// <summary>Pans by <paramref name="screenDelta"/> canvas units (gamepad stick / keys).</summary>
    public void Nudge(Vector2 screenDelta)
    {
        if (screenDelta == Vector2.zero) return;
        easeTarget = null;
        content.anchoredPosition = Clamp(content.anchoredPosition + screenDelta);
    }

    /// <summary>Zooms around the centre of the view by <paramref name="factor"/> (1.1 = 10% closer).</summary>
    public void ZoomBy(float factor)
    {
        float oldZoom = content.localScale.x;
        float newZoom = Mathf.Clamp(oldZoom * factor, minZoom, maxZoom);
        if (Mathf.Approximately(oldZoom, newZoom)) return;
        // The view centre is at map point -position/zoom; keep it there.
        Vector2 centre = -content.anchoredPosition / oldZoom;
        content.localScale = Vector3.one * newZoom;
        content.anchoredPosition = Clamp(-centre * newZoom);
    }

    public float Zoom => content.localScale.x;

    public void OnBeginDrag(PointerEventData eventData)
    {
        IsDragging = true;
        easeTarget = null;
    }

    public void OnDrag(PointerEventData eventData)
    {
        float scaleFactor = canvas != null ? canvas.scaleFactor : 1f;
        content.anchoredPosition = Clamp(content.anchoredPosition + eventData.delta / scaleFactor);
    }

    public void OnEndDrag(PointerEventData eventData) => IsDragging = false;

    public void OnScroll(PointerEventData eventData)
    {
        if (Mathf.Approximately(eventData.scrollDelta.y, 0f)) return;
        easeTarget = null;

        // Zoom around the cursor: keep the map point under it in place.
        var viewport = (RectTransform)transform;
        Camera eventCamera = eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(content, eventData.position, eventCamera, out Vector2 before);

        float oldZoom = content.localScale.x;
        float newZoom = Mathf.Clamp(oldZoom * (1f + Mathf.Sign(eventData.scrollDelta.y) * zoomStep), minZoom, maxZoom);
        if (Mathf.Approximately(oldZoom, newZoom)) return;
        content.localScale = Vector3.one * newZoom;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(content, eventData.position, eventCamera, out Vector2 after);
        content.anchoredPosition = Clamp(content.anchoredPosition + (after - before) * newZoom);
    }

    Vector2 Clamp(Vector2 position)
    {
        float limit = mapExtent * content.localScale.x;
        return new Vector2(Mathf.Clamp(position.x, -limit, limit), Mathf.Clamp(position.y, -limit, limit));
    }
}
