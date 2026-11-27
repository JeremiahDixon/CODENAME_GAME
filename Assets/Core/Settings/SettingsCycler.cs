using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A selectable "&lt; value &gt;" row for the settings menu. Left/right (keyboard, d-pad, stick) steps
/// through the options; up/down navigates as usual. Submit / click steps forward.
/// </summary>
public class SettingsCycler : Selectable, ISubmitHandler, IPointerClickHandler
{
    /// <summary>Called with -1 or +1 when the player steps the value.</summary>
    public Action<int> Step;

    public override void OnMove(AxisEventData eventData)
    {
        if (eventData.moveDir == MoveDirection.Left || eventData.moveDir == MoveDirection.Right)
        {
            if (IsInteractable()) Step?.Invoke(eventData.moveDir == MoveDirection.Left ? -1 : 1);
            eventData.Use();
            return;
        }
        base.OnMove(eventData);
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (IsInteractable()) Step?.Invoke(1);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !IsInteractable()) return;
        // Clicking the left half steps back, the right half steps forward.
        RectTransform rect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out Vector2 local);
        Step?.Invoke(local.x < rect.rect.center.x ? -1 : 1);
    }
}
