using UnityEngine;
using Newtonsoft.Json;
using FishNet.Managing;
using FishNet.Managing.Transporting;

[System.Serializable]
public class PlayerData
{
    public float volume;
    public float rotationSpeed;
    public bool mazeKeyAcquired;
    public bool spaceKeyAcquired;
    public bool iceKeyAcquired;
    public int capsuleEssence;
    public int killPoints;
    [System.Serializable]
    public struct BuildKeys
    {
        public KeyCode floorKey;
        public KeyCode wallKey;
        public KeyCode rampKey;
        public KeyCode breakKey;
    }
    public BuildKeys buildKeys;

    public int[] upgradeLevels;
    public int lifetimeKills;
    public int keysDelivered;
    public bool introDone;

    public PlayerData(float volume, float rotationSpeed, bool mazeKeyAcquired, bool spaceKeyAcquired, bool iceKeyAcquired, int capsuleEssence, int killPoints, BuildKeys buildKeys, int[] upgradeLevels, int lifetimeKills, int keysDelivered, bool introDone)
    {
        this.volume = volume;
        this.rotationSpeed = rotationSpeed;
        this.mazeKeyAcquired = mazeKeyAcquired;
        this.spaceKeyAcquired = spaceKeyAcquired;
        this.iceKeyAcquired = iceKeyAcquired;
        this.capsuleEssence = capsuleEssence;
        this.killPoints = killPoints;
        this.buildKeys = buildKeys;
        this.upgradeLevels = upgradeLevels;
        this.lifetimeKills = lifetimeKills;
        this.keysDelivered = keysDelivered;
        this.introDone = introDone;
    }
}
public class SaveSystem : MonoBehaviour
{
    static bool loaded;

    static int pendingKillPoints = 100;
    static int pendingUpgradePoints = 0;
    static int[] pendingUpgradesPurchased;
    static int pendingLifetimeKills = 0;
    public static bool testingLocal = false;

    public static void ApplyPendingKillData(PlayerMovement player)
    {
        player.killCount = pendingLifetimeKills;
    }

    public static void ApplyPendingUpgradeData(upgradeManager manager)
    {
        manager.setKillPoints(pendingKillPoints);
        manager.setUpgradePoints(pendingUpgradePoints);
        if (pendingUpgradesPurchased != null)
            manager.setUpgradesPurchased(pendingUpgradesPurchased);
        int keysFed = (pendingMazeKeyAcquired ? 1 : 0) + (pendingSpaceKeyAcquired ? 1 : 0) + (pendingIceKeyAcquired ? 1 : 0);
        manager.setKeyProgress(keysFed, pendingKeysDelivered);
    }

    static bool pendingMazeKeyAcquired;
    static bool pendingSpaceKeyAcquired;
    static bool pendingIceKeyAcquired;
    static int pendingKeysDelivered;
    static bool pendingIntroDone;

    public static void CaptureSessionData()
    {
        upgradeManager manager = PlayerMovement.Local != null ? PlayerMovement.Local.Upgrades : null;
        if (manager != null)
        {
            pendingKillPoints = manager.getKillPoints();
            pendingUpgradePoints = manager.getUpgradePoints();
            pendingUpgradesPurchased = manager.getUpgradesPurchased();
        }

        ServerController server = ServerController.Local;
        if (server != null)
        {
            pendingMazeKeyAcquired = server.mazeKeyAcquired;
            pendingSpaceKeyAcquired = server.spaceKeyAcquired;
            pendingIceKeyAcquired = server.iceKeyAcquired;
            pendingKeysDelivered = server.keysDelivered;
            pendingIntroDone = server.serverIntroDone;
        }

        if (PlayerMovement.Local != null)
            pendingLifetimeKills = PlayerMovement.Local.killCount;
    }

    public static void ApplyPendingServerData(ServerController server)
    {
        server.mazeKeyAcquired = pendingMazeKeyAcquired;
        server.spaceKeyAcquired = pendingSpaceKeyAcquired;
        server.iceKeyAcquired = pendingIceKeyAcquired;
        server.keysDelivered = pendingKeysDelivered;
        server.serverIntroDone = pendingIntroDone;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        loaded = false;
        LoadPlayerData();
        loaded = true;
    }

    void Awake()
    {
        if (!loaded)
            LoadPlayerData();
        testingLocal = FindObjectOfType<NetworkManager>().GetComponent<TransportManager>().localTesting;
    }

    private static void LoadPlayerData()
    {   
        if (testingLocal) return;
        string path = Application.persistentDataPath + "/playerdata.json";
        if (!System.IO.File.Exists(path))
            return;

        PlayerData playerData;
        try
        {
            string json = System.IO.File.ReadAllText(path);
            playerData = JsonConvert.DeserializeObject<PlayerData>(json);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"Failed to load player data, using defaults: {e.Message}");
            return;
        }

        if (playerData == null)
            return;

        SettingsController.volumePercent = playerData.volume;
        AudioListener.volume = SettingsController.volumePercent;
        SettingsController.rs = playerData.rotationSpeed;
        pendingMazeKeyAcquired = playerData.mazeKeyAcquired;
        pendingSpaceKeyAcquired = playerData.spaceKeyAcquired;
        pendingIceKeyAcquired = playerData.iceKeyAcquired;
        pendingKeysDelivered = playerData.keysDelivered;
        pendingKillPoints = playerData.capsuleEssence;
        pendingUpgradePoints = playerData.killPoints;
        SettingsController.buildKeys = new SettingsController.Keys
        {
            floorKey = playerData.buildKeys.floorKey,
            wallKey  = playerData.buildKeys.wallKey,
            rampKey  = playerData.buildKeys.rampKey,
            breakKey = playerData.buildKeys.breakKey
        };
        if (playerData.upgradeLevels != null)
            pendingUpgradesPurchased = playerData.upgradeLevels;
        pendingLifetimeKills = playerData.lifetimeKills;
        pendingIntroDone = playerData.introDone;

        if ((PlayerMovement.Local != null && PlayerMovement.Local.Upgrades != null))
            ApplyPendingUpgradeData(PlayerMovement.Local.Upgrades);
        if (ServerController.Local != null)
            ApplyPendingServerData(ServerController.Local);
        if (PlayerMovement.Local != null)
            ApplyPendingKillData(PlayerMovement.Local);
    }
    public static void SavePlayerData()
    {
        if (testingLocal) return;
        upgradeManager manager = PlayerMovement.Local != null ? PlayerMovement.Local.Upgrades : null;
        int savedKillPoints = manager != null ? manager.getKillPoints() : pendingKillPoints;
        int savedUpgradePoints = manager != null ? manager.getUpgradePoints() : pendingUpgradePoints;
        int[] savedUpgradesPurchased = manager != null ? manager.getUpgradesPurchased() : pendingUpgradesPurchased;

        ServerController server = ServerController.Local;
        bool savedMazeKey = server != null ? server.mazeKeyAcquired : pendingMazeKeyAcquired;
        bool savedSpaceKey = server != null ? server.spaceKeyAcquired : pendingSpaceKeyAcquired;
        bool savedIceKey = server != null ? server.iceKeyAcquired : pendingIceKeyAcquired;
        int savedKeysDelivered = server != null ? server.keysDelivered : pendingKeysDelivered;
        bool introDone = server != null ? server.serverIntroDone : pendingIntroDone;

        PlayerData playerData = new PlayerData(
            SettingsController.volumePercent,
            SettingsController.rs,
            savedMazeKey,
            savedSpaceKey,
            savedIceKey,
            savedKillPoints,
            savedUpgradePoints,
            new PlayerData.BuildKeys
            {
                floorKey = SettingsController.buildKeys.floorKey,
                wallKey = SettingsController.buildKeys.wallKey,
                rampKey = SettingsController.buildKeys.rampKey,
                breakKey = SettingsController.buildKeys.breakKey
            },
            savedUpgradesPurchased,
            PlayerMovement.Local != null ? PlayerMovement.Local.killCount : pendingLifetimeKills,
            savedKeysDelivered,
            introDone
        );
        string json = JsonConvert.SerializeObject(playerData);
        string path = Application.persistentDataPath + "/playerdata.json";
        string tempPath = path + ".tmp";
        try
        {
            System.IO.File.WriteAllText(tempPath, json);
            if (System.IO.File.Exists(path))
                System.IO.File.Replace(tempPath, path, null);
            else
                System.IO.File.Move(tempPath, path);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"Failed to save player data: {e.Message}");
        }
    }
}
