using UnityEngine;
using TMPro;
using UnityEngine.EventSystems;
 
public class LinkHandler : MonoBehaviour, IPointerClickHandler {
    public void OnPointerClick(PointerEventData eventData) {
        if (eventData.pointerPress.GetComponent<TextMeshProUGUI>() != null) {
            Application.OpenURL("https://brody-b9801.github.io/Capsule-Clash/assets.html");
        }
    }
}