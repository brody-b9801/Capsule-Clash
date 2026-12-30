using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TMPro;
using Unity.VisualScripting;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using System;

public class upgradeManager : NetworkBehaviour
{
    private TextMeshProUGUI killPointText;
    private TextMeshProUGUI upgradeText;
    private GameObject upgradeWindow;
    private Transform upgradeBarContainer;
    private TextMeshProUGUI keyCountText;
    private TextMeshProUGUI capsuleCountText;
    private GameObject inventoryWindow;

    private const float upgradeFactor = 0.125f;
    private readonly float upgradeCost = 3;

    public static float MaxMultiplier => 1f + 4 * upgradeFactor;

    public bool UpgradeWindowOpen => upgradeWindow != null && upgradeWindow.activeSelf;

    public readonly SyncVar<int> killPoints = new();
    public readonly SyncVar<int> upgradePoints = new();

    public readonly SyncVar<float> speedMultiplier = new(1f); // Done
    public readonly SyncVar<float> jumpMultiplier = new(1f); // Done
    public readonly SyncVar<float> dashForceMultiplier = new(1f); // Done
    public readonly SyncVar<float> dashRegenMultiplier = new(1f); // Done
    public readonly SyncVar<float> regenSpeedMultiplier = new(1f); // Done
    public readonly SyncVar<float> staminaRegenMultiplier = new(1f); // Done
    public readonly SyncVar<float> fireRateMultiplier = new(1f); // Done
    public readonly SyncVar<float> damageMultiplier = new(1f); // Done
    public readonly SyncVar<float> reloadSpeedMultiplier = new(1f); // Done

    private bool openingWindow = false;
    private bool openingWindowInv = false;
    private RectTransform upgradeWindowRect;
    private RectTransform inventoryWindowRect;
    private Coroutine upgradeToggleCoroutine;
    private Coroutine inventoryToggleCoroutine;

    public readonly SyncList<int> upgradesPurchased = new();
    private RectTransform[] upgradeRects = new RectTransform[9];
    private bool saveReady;

    public int getKillPoints() => killPoints.Value;

    public int getUpgradePoints() => upgradePoints.Value;

    public int[] getUpgradesPurchased() => upgradesPurchased.ToArray();

    public float getDamageMulti() => damageMultiplier.Value;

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
    private void setUP(int up)
    {
        upgradePoints.Value = up;
        MarkSaveReady(Owner);
    }

    [TargetRpc]
    private void MarkSaveReady(NetworkConnection conn) => saveReady = true;

    public void setUpgradesPurchased(int[] up)
    {
       setUpPu(up); 
    }

    [ServerRpc]
    private void setUpPu(int[] up)
    {
        upgradesPurchased.Clear();
        upgradesPurchased.AddRange(up);
    }

    public readonly SyncVar<int> keysFed = new();
    public readonly SyncVar<int> keysRewarded = new();

    public void setKeyProgress(int fed, int rewarded) => setKeys(fed, rewarded);

    [ServerRpc]
    private void setKeys(int fed, int rewarded)
    {
        keysFed.Value = Mathf.Clamp(fed, 0, ServerController.KeyTotal);
        keysRewarded.Value = Mathf.Clamp(rewarded, 0, keysFed.Value);
    }

    [Server]
    public void ServerAwardKill() => killPoints.Value++;

    public bool CanFeed => killPoints.Value >= ServerController.EssenceCost && keysFed.Value < ServerController.KeyTotal;

    [ServerRpc]
    public void RequestFeed()
    {
        if (!CanFeed) return;
        killPoints.Value -= ServerController.EssenceCost;
        keysFed.Value++;
    }

    [ServerRpc]
    public void RequestKeyReward()
    {
        if (keysRewarded.Value >= keysFed.Value) return;
        keysRewarded.Value++;
        upgradePoints.Value += ServerController.TokenReward;
    }

    private void SyncDamageMultiplier()
    {
        if (DamageControl.Local != null)
            DamageControl.Local.SetDamageMultiplier(getDamageMulti());
    }

    void Awake()
    {
        killPointText = SceneReferenceContainer.Local.killPointText;
        upgradeText = SceneReferenceContainer.Local.upgradeText;
        upgradeWindow = SceneReferenceContainer.Local.upgradeWindow;
        upgradeBarContainer = SceneReferenceContainer.Local.upgradeBarContainer;
        keyCountText = SceneReferenceContainer.Local.keyCountText;
        capsuleCountText = SceneReferenceContainer.Local.capsuleCountText;
        inventoryWindow = SceneReferenceContainer.Local.inventoryWindow;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        killPoints.OnChange += OnPointsChanged;
        upgradePoints.OnChange += OnPointsChanged;
        upgradesPurchased.OnChange += OnUpgradesPurchasedChanged;
        damageMultiplier.OnChange += OnDamageMultiplierChanged;
        if (!IsOwner) return;
        SaveSystem.ApplyPendingUpgradeData(this);
        InitializeOwnerUI();
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        killPoints.OnChange -= OnPointsChanged;
        upgradePoints.OnChange -= OnPointsChanged;
        upgradesPurchased.OnChange -= OnUpgradesPurchasedChanged;
        damageMultiplier.OnChange -= OnDamageMultiplierChanged;
    }

    private void OnDamageMultiplierChanged(float prev, float next, bool asServer)
    {
        if (asServer || !IsOwner) return;
        SyncDamageMultiplier();
    }

    private void OnPointsChanged(int prev, int next, bool asServer) => SaveIfReady(asServer);

    private void OnUpgradesPurchasedChanged(SyncListOperation op, int index, int oldItem, int newItem, bool asServer) => SaveIfReady(asServer);

    private void SaveIfReady(bool asServer)
    {
        if (asServer || !IsOwner || !saveReady) return;
        SaveSystem.SavePlayerData();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (upgradesPurchased.Count == 0)
            upgradesPurchased.AddRange(new int[9]);
    }

    private void InitializeOwnerUI()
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
        if (!IsOwner || ServerController.serverAnimationPlaying) return;

        if (Input.GetKeyDown(KeyCode.T))
        {
            openingWindow = !openingWindow;
            PlayMenuSound(openingWindow);

            if (upgradeToggleCoroutine != null)
                StopCoroutine(upgradeToggleCoroutine);

            upgradeToggleCoroutine = StartCoroutine(ToggleUpgradeWindow());
        }
        if (Input.GetKeyDown(KeyCode.I))
        {
            openingWindowInv = !openingWindowInv;
            PlayMenuSound(openingWindowInv);

            if (inventoryToggleCoroutine != null)
                StopCoroutine(inventoryToggleCoroutine);

            inventoryToggleCoroutine = StartCoroutine(ToggleInventoryWindow());
        }

        if (upgradeWindow.activeSelf) {
            killPointText.text = upgradePoints.Value.ToString() + "x";  
            
            // if (upgradesPurchased[0] < 4 && Input.GetKeyDown(KeyCode.Alpha1)) {
            //     if (SufficientPoints()) {
            //         speedMultiplier += upgradeFactor * .75f;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[0]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[1] < 4 && Input.GetKeyDown(KeyCode.Alpha2)) {
            //     if (SufficientPoints()) {
            //         jumpMultiplier += upgradeFactor;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[1]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[2] < 4 && Input.GetKeyDown(KeyCode.Alpha3)) {
            //     if (SufficientPoints()) {
            //         dashForceMultiplier += upgradeFactor;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[2]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[3] < 4 && Input.GetKeyDown(KeyCode.Alpha4)) {
            //     if (SufficientPoints()) {
            //         dashRegenMultiplier += upgradeFactor * 2;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[3]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[4] < 4 && Input.GetKeyDown(KeyCode.Alpha5)) {
            //     if (SufficientPoints()) {
            //         regenSpeedMultiplier += upgradeFactor;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[4]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[5] < 4 && Input.GetKeyDown(KeyCode.Alpha6)) {
            //     if (SufficientPoints()) {
            //         staminaRegenMultiplier += upgradeFactor;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[5]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[6] < 4 && Input.GetKeyDown(KeyCode.Alpha7)) {
            //     if (SufficientPoints()) {
            //         fireRateMultiplier += upgradeFactor;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[6]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[7] < 4 && Input.GetKeyDown(KeyCode.Alpha8)) {
            //     if (SufficientPoints()) {
            //         damageMultiplier += upgradeFactor;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[7]++;
            //         SyncDamageMultiplier();
            //         SaveSystem.SavePlayerData();
            //     }
            // } else if (upgradesPurchased[8] < 4 && Input.GetKeyDown(KeyCode.Alpha9)) {
            //     if (SufficientPoints()) {
            //         reloadSpeedMultiplier += upgradeFactor;
            //         upgradePoints -= (int)upgradeCost;
            //         upgradesPurchased[8]++;
            //         SaveSystem.SavePlayerData();
            //     }
            // }
            if (Input.GetKeyDown(KeyCode.Alpha1) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha1);
            }

            if (Input.GetKeyDown(KeyCode.Alpha2) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha2);
            }

            if (Input.GetKeyDown(KeyCode.Alpha3) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha3);
            }

            if (Input.GetKeyDown(KeyCode.Alpha4) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha4);
            }

            if (Input.GetKeyDown(KeyCode.Alpha5) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha5);
            }

            if (Input.GetKeyDown(KeyCode.Alpha6) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha6);
            }

            if (Input.GetKeyDown(KeyCode.Alpha7) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha7);
            }

            if (Input.GetKeyDown(KeyCode.Alpha8) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha8);
            }

            if (Input.GetKeyDown(KeyCode.Alpha9) && SufficientPoints()) {
                BuyUpgrade(KeyCode.Alpha9);
            }
            
            for (int i = 0; i < upgradesPurchased.Count; i++) {
                float fillAmount = upgradesPurchased[i] / 4f;
                RectTransform fillBar = upgradeRects[i].GetChild(2).GetComponent<RectTransform>();
                fillBar.sizeDelta = new Vector2(180 * fillAmount, fillBar.sizeDelta.y);
            }
        }

        if (inventoryWindow.activeSelf) {
            if (ServerController.Local != null)
                keyCountText.text = ServerController.Local.keyCount.ToString();
            capsuleCountText.text = killPoints.Value.ToString();
        }
    }

    [ServerRpc]
    private void BuyUpgrade(KeyCode input)
    {
        if (upgradePoints.Value >= upgradeCost) {  
            if (upgradesPurchased[0] < 4 && input == KeyCode.Alpha1) {
                speedMultiplier.Value += upgradeFactor * .75f;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[0]++;
            } else if (upgradesPurchased[1] < 4 && input == KeyCode.Alpha2) {
                jumpMultiplier.Value += upgradeFactor;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[1]++;
            } else if (upgradesPurchased[2] < 4 && input == KeyCode.Alpha3) {
                dashForceMultiplier.Value += upgradeFactor;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[2]++;
            } else if (upgradesPurchased[3] < 4 && input == KeyCode.Alpha4) {
                dashRegenMultiplier.Value += upgradeFactor * 2;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[3]++;
            } else if (upgradesPurchased[4] < 4 && input == KeyCode.Alpha5) {
                regenSpeedMultiplier.Value += upgradeFactor;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[4]++;
            } else if (upgradesPurchased[5] < 4 && input == KeyCode.Alpha6) {
                staminaRegenMultiplier.Value += upgradeFactor;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[5]++;
            } else if (upgradesPurchased[6] < 4 && input == KeyCode.Alpha7) {
                fireRateMultiplier.Value += upgradeFactor;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[6]++;
            } else if (upgradesPurchased[7] < 4 && input == KeyCode.Alpha8) {
                damageMultiplier.Value += upgradeFactor;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[7]++;
            } else if (upgradesPurchased[8] < 4 && input == KeyCode.Alpha9) {
                reloadSpeedMultiplier.Value += upgradeFactor;
                upgradePoints.Value -= (int)upgradeCost;
                upgradesPurchased[8]++;
            } else {
                return;
            }
            PlayUpgradeSound(Owner);
        }
    }

    [TargetRpc]
    private void PlayUpgradeSound(NetworkConnection conn)
    {
        if (SoundManager.Local != null) SoundManager.Local.PlayLocal(SoundId.UpgradePurchased, transform.position);
    }

    private void PlayMenuSound(bool opening)
    {
        if (SoundManager.Local == null || Camera.main == null) return;
        SoundManager.Local.PlayUi(opening ? SoundId.MenuOpen : SoundId.MenuClose);
    }

    private bool SufficientPoints() => upgradePoints.Value >= upgradeCost;

    public void ResumeAfterSceneMove()
    {
        if (upgradeToggleCoroutine != null) upgradeToggleCoroutine = StartCoroutine(ToggleUpgradeWindow());
        if (inventoryToggleCoroutine != null) inventoryToggleCoroutine = StartCoroutine(ToggleInventoryWindow());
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