using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Unity.VisualScripting;
using FishNet.Object;
using FishNet.Object.Synchronizing;

public class upgradeManager : NetworkBehaviour
{
    private TextMeshProUGUI killPointText;
    private TextMeshProUGUI upgradeText;
    private GameObject upgradeWindow;
    private Transform upgradeBarContainer;
    private TextMeshProUGUI keyCountText;
    private TextMeshProUGUI capsuleCountText;
    private GameObject inventoryWindow;

    private readonly float upgradeFactor = 0.125f;
    private readonly float upgradeCost = 3;

    public static upgradeManager Local { get; private set; }

    public static float MaxMultiplier => Local != null ? 1f + 4 * Local.upgradeFactor : 2f;

    public bool UpgradeWindowOpen => upgradeWindow != null && upgradeWindow.activeSelf;

    public SyncVar<int> killPoints;
    public SyncVar<int> upgradePoints;

    public SyncVar<float> speedMultiplier; // Done
    public SyncVar<float> jumpMultiplier; // Done
    public SyncVar<float> dashForceMultiplier; // Done
    public SyncVar<float> dashRegenMultiplier; // Done
    public SyncVar<float> regenSpeedMultiplier; // Done
    public SyncVar<float> staminaRegenMultiplier; // Done
    public SyncVar<float> fireRateMultiplier; // Done
    public SyncVar<float> damageMultiplier; // Done
    public SyncVar<float> reloadSpeedMultiplier; // Done

    private bool openingWindow = false;
    private bool openingWindowInv = false;
    private RectTransform upgradeWindowRect;
    private RectTransform inventoryWindowRect;
    private Coroutine upgradeToggleCoroutine;
    private Coroutine inventoryToggleCoroutine;

    public SyncVar<int[]> upgradesPurchased;
    private RectTransform[] upgradeRects = new RectTransform[9];

    public int getKillPoints()
    {
        return RequestKP();    
    }

    [ServerRpc]
    private int RequestKP() => killPoints.Value;

    public int getUpgradePoints()
    {
        return RequestUP();    
    }

    [ServerRpc]
    private int RequestUP() => upgradePoints.Value;

    public int[] getUpgradesPurchased()
    {
        return RequestUpPu();    
    }

    [ServerRpc]
    private int[] RequestUpPu() => upgradesPurchased.Value;

    public float getDamageMulti()
    {
        return RequestDM();
    }

    [ServerRpc]
    private float RequestDM() => damageMultiplier.Value;

    public void setKillPoints(int kp)
    {
       setKP(kp); 
    }

    [ServerRpc]
    private void setKP(int kp) => killPoints.Value = kp;

    public void setUpgradePoints(int up)
    {
       setUP(up); 
    }

    [ServerRpc]
    private void setUP(int up) => upgradePoints.Value = up;

    public void setUpgradesPurchased(int[] up)
    {
       setUpPu(up); 
    }

    [ServerRpc]
    private void setUpPu(int[] up) => upgradesPurchased.Value = up;

    private void SyncDamageMultiplier()
    {
        if (DamageControl.Local != null)
            DamageControl.Local.SetDamageMultiplier(getDamageMulti());
    }

    void Awake()
    {
        Local = this;
        SaveSystem.ApplyPendingUpgradeData(this);
        killPointText = SceneReferenceContainer.Local.killPointText;
        upgradeText = SceneReferenceContainer.Local.upgradeText;
        upgradeWindow = SceneReferenceContainer.Local.upgradeWindow;
        upgradeBarContainer = SceneReferenceContainer.Local.upgradeBarContainer;
        keyCountText = SceneReferenceContainer.Local.keyCountText;
        capsuleCountText = SceneReferenceContainer.Local.capsuleCountText;
        inventoryWindow = SceneReferenceContainer.Local.inventoryWindow;
    }

    void OnDestroy()
    {
        if (Local == this) Local = null;
    }

    void Start()
    {
        SyncDamageMultiplier();

        upgradeWindowRect = upgradeWindow.GetComponent<RectTransform>();
        if (inventoryWindow != null)
            inventoryWindowRect = inventoryWindow.GetComponent<RectTransform>();
        int tracker = 0;
        foreach (Transform child in upgradeBarContainer)
        {
            Debug.Log(child.name);
            upgradeRects[tracker] = child.GetComponent<RectTransform>();
            tracker++;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.T))
        {
            openingWindow = !openingWindow;

            if (upgradeToggleCoroutine != null)
                StopCoroutine(upgradeToggleCoroutine);

            upgradeToggleCoroutine = StartCoroutine(ToggleUpgradeWindow());
        }
        if (Input.GetKeyDown(KeyCode.I))
        {
            openingWindowInv = !openingWindowInv;

            if (inventoryToggleCoroutine != null)
                StopCoroutine(inventoryToggleCoroutine);

            inventoryToggleCoroutine = StartCoroutine(ToggleInventoryWindow());
        }

        if (upgradeWindow.activeSelf) {
            killPointText.text = upgradePoints.ToString() + "x";  
            if (upgradePoints >= upgradeCost) {  
                if (upgradesPurchased[0] < 4 && Input.GetKeyDown(KeyCode.Alpha1)) {
                    speedMultiplier += upgradeFactor * .75f;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[0]++;
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[1] < 4 && Input.GetKeyDown(KeyCode.Alpha2)) {
                    jumpMultiplier += upgradeFactor;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[1]++;
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[2] < 4 && Input.GetKeyDown(KeyCode.Alpha3)) {
                    dashForceMultiplier += upgradeFactor;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[2]++;
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[3] < 4 && Input.GetKeyDown(KeyCode.Alpha4)) {
                    dashRegenMultiplier += upgradeFactor * 2;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[3]++;
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[4] < 4 && Input.GetKeyDown(KeyCode.Alpha5)) {
                    regenSpeedMultiplier += upgradeFactor;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[4]++;
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[5] < 4 && Input.GetKeyDown(KeyCode.Alpha6)) {
                    staminaRegenMultiplier += upgradeFactor;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[5]++;
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[6] < 4 && Input.GetKeyDown(KeyCode.Alpha7)) {
                    fireRateMultiplier += upgradeFactor;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[6]++;
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[7] < 4 && Input.GetKeyDown(KeyCode.Alpha8)) {
                    damageMultiplier += upgradeFactor;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[7]++;
                    SyncDamageMultiplier();
                    SaveSystem.SavePlayerData();
                } else if (upgradesPurchased[8] < 4 && Input.GetKeyDown(KeyCode.Alpha9)) {
                    reloadSpeedMultiplier += upgradeFactor;
                    upgradePoints -= (int)upgradeCost;
                    upgradesPurchased[8]++;
                    SaveSystem.SavePlayerData();
                }
            }
            
            for (int i = 0; i < upgradesPurchased.Length; i++) {
                float fillAmount = upgradesPurchased[i] / 4f;
                RectTransform fillBar = upgradeRects[i].GetChild(2).GetComponent<RectTransform>();
                fillBar.sizeDelta = new Vector2(180 * fillAmount, fillBar.sizeDelta.y);
            }
        }

        if (inventoryWindow.activeSelf) {
            if (ServerController.Local != null)
                keyCountText.text = ServerController.Local.keyCount.ToString();
            capsuleCountText.text = killPoints.ToString();
        }
    }

    IEnumerator ToggleUpgradeWindow()
    {
        upgradeWindow.SetActive(true);

        float startXPos = upgradeWindowRect.anchoredPosition.x;
        float endXPos = openingWindow ? 75f : -160f;

        float elapsedTime = 0f;
        float duration = 0.25f;

        while (elapsedTime < duration)
        {
            float t = elapsedTime / duration;
            float newXPos = Mathf.Lerp(startXPos, endXPos, t);
            upgradeWindowRect.anchoredPosition =
                new Vector2(newXPos, upgradeWindowRect.anchoredPosition.y);

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        upgradeWindowRect.anchoredPosition =
            new Vector2(endXPos, upgradeWindowRect.anchoredPosition.y);

        upgradeWindow.SetActive(openingWindow);
        upgradeToggleCoroutine = null;
    }
        IEnumerator ToggleInventoryWindow()
    {
        if (inventoryWindow == null) yield break;
        
        inventoryWindow.SetActive(true);

        float startXPos = inventoryWindowRect.anchoredPosition.x;
        float endXPos = openingWindowInv ? -29f : 120f;

        float elapsedTime = 0f;
        float duration = 0.25f;

        while (elapsedTime < duration)
        {
            float t = elapsedTime / duration;
            float newXPos = Mathf.Lerp(startXPos, endXPos, t);
            inventoryWindowRect.anchoredPosition =
                new Vector2(newXPos, inventoryWindowRect.anchoredPosition.y);

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        inventoryWindowRect.anchoredPosition =
            new Vector2(endXPos, inventoryWindowRect.anchoredPosition.y);

        inventoryWindow.SetActive(openingWindowInv);
        inventoryToggleCoroutine = null;
    }
}