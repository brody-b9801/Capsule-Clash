using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ButtonSounds : MonoBehaviour
{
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

    private void PlayClick()
    {
        if (playClick && SoundManager.Local != null)
            SoundManager.Local.PlayUi(isCloseButton ? SoundId.MenuClose : SoundId.ButtonClick);
    }
}
