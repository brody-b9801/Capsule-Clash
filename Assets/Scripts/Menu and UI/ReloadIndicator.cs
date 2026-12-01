using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ReloadIndicator : MonoBehaviour
{
    public static Image ReloadBar;
    public static GameObject ReloadBarBg;
    [SerializeField] private Image HealBar;
    private bool healAnimStarted = false;

    void Awake()
    {
        transform.SetParent(null); //easier then rearranging prefabs and whatnot
    }
    void Start()
    {
        ReloadBar = SceneReferenceContainer.Local.reloadBar;
        ReloadBarBg = SceneReferenceContainer.Local.reloadBarBg;
        ReloadBar.gameObject.SetActive(false);
        ReloadBarBg.SetActive(false);
        HealBar.gameObject.SetActive(false);
    }

    void Update()
    {
        if (healParticles.healing && !healAnimStarted)
        {
            StartCoroutine(healBarAnim());
        }
    }

    public static void Reload()
    {
        ReloadBar.gameObject.SetActive(true);
        ReloadBarBg.SetActive(true);
        ReloadBar.rectTransform.sizeDelta = new Vector2(66.0f, ReloadBar.rectTransform.sizeDelta.y);
        ReloadBar.transform.parent.GetComponent<MonoBehaviour>().StartCoroutine(DecreaseWidthOverTime(Shooting.CurrentReloadDuration));
    }

    IEnumerator healBarAnim()
    {
        healAnimStarted = true;
        HealBar.gameObject.SetActive(true);
        ReloadBarBg.SetActive(true);
        float total = DamageControl.HealChannelTime / PlayerMovement.Local.Upgrades.regenSpeedMultiplier.Value;

        HealBar.rectTransform.sizeDelta = new Vector2(0.0f, HealBar.rectTransform.sizeDelta.y);
        while (PlayerMovement.Local != null && PlayerMovement.Local.elapsedHealTime < total && healParticles.healing)
        {
            float percent = PlayerMovement.Local.elapsedHealTime / total;
            float newWidth = Mathf.Lerp(0.0f, 66.0f, percent);
            HealBar.rectTransform.sizeDelta = new Vector2(newWidth, HealBar.rectTransform.sizeDelta.y);
            total = DamageControl.HealChannelTime / PlayerMovement.Local.Upgrades.regenSpeedMultiplier.Value;
            yield return null;
        }
        healAnimStarted = false;
        HealBar.gameObject.SetActive(false);
        ReloadBarBg.SetActive(false);
    }

    private static IEnumerator DecreaseWidthOverTime(float duration)
    {
        float elapsedTime = 0.0f;
        float initialWidth = ReloadBar.rectTransform.sizeDelta.x;

        while (elapsedTime < duration)
        {
            float t = elapsedTime / duration;
            float newWidth = Mathf.Lerp(initialWidth, 0.0f, t);

            ReloadBar.rectTransform.sizeDelta = new Vector2(newWidth, ReloadBar.rectTransform.sizeDelta.y);

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        ReloadBar.gameObject.SetActive(false);
        ReloadBarBg.SetActive(false);
    }
}
