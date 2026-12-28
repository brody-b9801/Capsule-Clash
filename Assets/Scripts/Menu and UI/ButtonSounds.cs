using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ButtonSounds : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private bool playHover = true;
    [SerializeField] private bool playClick = true;
    [SerializeField] private bool isCloseButton = false;

    private Button button;

    void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(PlayClick);
    }

    void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(PlayClick);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (playHover && button.IsInteractable() && SoundManager.Local != null)
            SoundManager.Local.PlayUi(SoundId.ButtonHover);
    }

    private void PlayClick()
    {
        if (playClick && SoundManager.Local != null)
            SoundManager.Local.PlayUi(isCloseButton ? SoundId.MenuClose : SoundId.ButtonClick);
    }
}
