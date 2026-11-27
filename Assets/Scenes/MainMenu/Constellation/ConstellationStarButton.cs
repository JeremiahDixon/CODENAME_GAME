using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Forwards hover and selection of one constellation star to the screen, and shows its selection ring.</summary>
public class ConstellationStarButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public StarNode Node { get; set; }
    /// <summary>Args: star, true if it came from keyboard/gamepad navigation (not the mouse).</summary>
    public Action<StarNode, bool> Focused;
    /// <summary>The mouse left this star.</summary>
    public Action<StarNode> Unhovered;
    /// <summary>Shown while this star is selected (keyboard/gamepad cursor).</summary>
    public Image marker;

    bool hovered;
    bool selected;

    /// <summary>Under the mouse or selected by keyboard/gamepad: the screen grows it slightly.</summary>
    public bool IsHighlighted => hovered || selected;

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Focused?.Invoke(Node, false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        Unhovered?.Invoke(Node);
    }

    public void OnSelect(BaseEventData eventData)
    {
        selected = true;
        if (marker != null) marker.enabled = true;
        // With the mouse, UIInputMode selects whatever is hovered: that's not navigation, so don't pan to it.
        Focused?.Invoke(Node, !hovered && UIInputMode.Navigating);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
        if (marker != null) marker.enabled = false;
    }

    void OnDisable() => hovered = selected = false;
}
