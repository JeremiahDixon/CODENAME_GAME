using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Forwards hover and selection of one Reliquary web node to the screen, and shows its selection marker.</summary>
public class ReliquaryNodeButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public int Index { get; set; }
    /// <summary>Args: node index, true if it came from keyboard/gamepad navigation (not the mouse).</summary>
    public Action<int, bool> Focused;
    public Action<int> Unhovered;
    public Image marker;

    bool hovered;
    bool selected;

    public bool IsHighlighted => hovered || selected;

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Focused?.Invoke(Index, false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        Unhovered?.Invoke(Index);
    }

    public void OnSelect(BaseEventData eventData)
    {
        selected = true;
        if (marker != null) marker.enabled = true;
        Focused?.Invoke(Index, !hovered && UIInputMode.Navigating);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
        if (marker != null) marker.enabled = false;
    }

    void OnDisable() => hovered = selected = false;
}
