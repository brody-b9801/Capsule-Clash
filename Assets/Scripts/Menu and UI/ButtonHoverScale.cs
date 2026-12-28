using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public class ButtonHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float lerpSpeed = 15f;

    private Button button;
    private Vector3 baseScale;
    private bool hovered;
    private bool nested;

    void Awake()
    {
        button = GetComponent<Button>();
        baseScale = transform.localScale;
        nested = transform.parent != null && transform.parent.GetComponentInParent<Button>(true) != null;
    }

    void OnDisable()
    {
        hovered = false;
        transform.localScale = baseScale;
    }

    void Update()
    {
        if (nested) return;

        Vector3 target = hovered && button.IsInteractable() ? baseScale * hoverScale : baseScale;
        if (transform.localScale == target) return;
        transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-lerpSpeed * Time.unscaledDeltaTime));
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
    }
}
