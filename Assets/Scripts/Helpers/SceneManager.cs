using System;
using System.Collections;
using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

[DisallowMultipleComponent]
public class SceneManager : MonoBehaviour {
    public const string DesertScene = "DesertScene";
    public const string SnowScene = "SnowScene";
    public const string MazeScene = "MazeScene";
    public const string SpaceScene = "SpaceScene";
    public const string BossScene = "BossScene";
    private const float TransferTimeoutSeconds = 15f;
    private const float UnloadDelaySeconds = 1.5f;
    private static readonly string[] DimensionScenes = { DesertScene, SnowScene, MazeScene, SpaceScene, BossScene };

    public static SceneManager Instance { get; private set; }

    public string activeAdditiveScene;

    public bool InCombatScene { get; private set; }
    public bool Hosting { get; private set; }
    public bool HostScenesLoaded { get; private set; }
    private string pendingTransfer;
    private readonly Dictionary<string, Scene> loadedScenes = new Dictionary<string, Scene>();
    private readonly Dictionary<string, SceneVisuals> hostVisuals = new Dictionary<string, SceneVisuals>();
    private NetworkManager networkManager;
    private Coroutine hostLoadRoutine;
    private Transform portalContainer;
    private Transform bossPortal;
    private Scene portalHome;
    private bool quitting;

    private class SceneVisuals {
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly List<Light> lights = new List<Light>();
        private readonly List<Terrain> terrains = new List<Terrain>();

        public SceneVisuals(Scene scene) {
            foreach (GameObject root in scene.GetRootGameObjects()) {
                renderers.AddRange(root.GetComponentsInChildren<Renderer>(true));
                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                    if (light.enabled) lights.Add(light);
                foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
                    if (terrain.enabled) terrains.Add(terrain);
            }
        }

        public void SetVisible(bool visible) {
            foreach (Renderer r in renderers) if (r != null) r.forceRenderingOff = !visible;
            foreach (Light light in lights) if (light != null) light.enabled = visible;
            foreach (Terrain terrain in terrains) if (terrain != null) terrain.enabled = visible;
        }
    }

    void Start()
    {
        networkManager = InstanceFinder.NetworkManager;
        if (networkManager != null) {
            networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            if (networkManager.IsServerStarted) {
                BeginHosting();
                return;
            }
        }
        LoadScene(DesertScene);
    }

    public static event UnityAction<Scene, LoadSceneMode> SceneLoaded {
        add => UnitySceneManager.sceneLoaded += value;
        remove => UnitySceneManager.sceneLoaded -= value;
    }

    private void Awake() {
        if (Instance != null && Instance != this) {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        UnitySceneManager.sceneLoaded += OnDimensionLoaded;
        UnitySceneManager.sceneUnloaded += OnDimensionUnloaded;
    }

    private void OnApplicationQuit() {
        quitting = true;
    }

    private void OnDestroy() {
        if (Instance != this) return;
        Instance = null;
        UnitySceneManager.sceneLoaded -= OnDimensionLoaded;
        UnitySceneManager.sceneUnloaded -= OnDimensionUnloaded;
        if (networkManager == null) return;
        networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
        networkManager.TimeManager.OnPrePhysicsSimulation -= SimulateHostScenes;
    }

    private void OnServerConnectionState(ServerConnectionStateArgs args) {
        if (quitting) return;
        if (args.ConnectionState == LocalConnectionState.Started) BeginHosting();
        else if (args.ConnectionState == LocalConnectionState.Stopped && !networkManager.ServerManager.IsAnyServerStarted()) EndHosting();
    }

    private void BeginHosting() {
        if (Hosting) return;
        Hosting = true;
        HostScenesLoaded = false;
        if (string.IsNullOrEmpty(activeAdditiveScene)) activeAdditiveScene = DesertScene;
        UnloadDimensions();
        DetachPortals();
        networkManager.TimeManager.OnPrePhysicsSimulation += SimulateHostScenes;
        hostLoadRoutine = StartCoroutine(LoadHostScenes());
    }

    private void EndHosting() {
        if (!Hosting) return;
        Hosting = false;
        HostScenesLoaded = false;
        networkManager.TimeManager.OnPrePhysicsSimulation -= SimulateHostScenes;
        if (hostLoadRoutine != null) StopCoroutine(hostLoadRoutine);
        hostLoadRoutine = null;
        RestorePortals();
        UnloadDimensions();
        hostVisuals.Clear();
        string shown = activeAdditiveScene;
        activeAdditiveScene = null;
        LoadScene(shown);
    }

    private IEnumerator LoadHostScenes() {
        HashSet<string> remaining = new HashSet<string>(DimensionScenes);
        while (remaining.Count > 0) {
            string next = activeAdditiveScene;
            if (!remaining.Contains(next))
                foreach (string scene in DimensionScenes)
                    if (remaining.Contains(scene)) { next = scene; break; }
            remaining.Remove(next);
            if (loadedScenes.ContainsKey(next)) continue;
            if (!Application.CanStreamedLevelBeLoaded(next)) {
                Debug.LogError($"'{next}' cannot be loaded");
                continue;
            }
            yield return UnitySceneManager.LoadSceneAsync(next, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
        }
        hostLoadRoutine = null;
        HostScenesLoaded = true;
    }

    private void OnDimensionLoaded(Scene scene, LoadSceneMode mode) {
        if (!IsDimension(scene.name)) return;

        bool localPhysics = scene.GetPhysicsScene() != Physics.defaultPhysicsScene;
        bool wanted = localPhysics == Hosting
            && (Hosting || scene.name == activeAdditiveScene)
            && !loadedScenes.ContainsKey(scene.name);
        if (!wanted) {
            UnitySceneManager.UnloadSceneAsync(scene);
            return;
        }

        loadedScenes[scene.name] = scene;
        if (!Hosting) return;

        if (scene.name == DesertScene && portalContainer != null)
            UnitySceneManager.MoveGameObjectToScene(portalContainer.gameObject, scene);
        if (scene.name == BossScene && bossPortal != null)
            UnitySceneManager.MoveGameObjectToScene(bossPortal.gameObject, scene);

        networkManager.SceneManager.SceneConnections[scene] = new HashSet<NetworkConnection> { NetworkManager.EmptyConnection };

        SceneVisuals visuals = new SceneVisuals(scene);
        visuals.SetVisible(scene.name == activeAdditiveScene);
        hostVisuals[scene.name] = visuals;
    }

    private void OnDimensionUnloaded(Scene scene) {
        foreach (KeyValuePair<string, Scene> entry in loadedScenes) {
            if (entry.Value != scene) continue;
            loadedScenes.Remove(entry.Key);
            return;
        }
    }

    private void UnloadDimensions() {
        List<Scene> scenes = new List<Scene>(loadedScenes.Values);
        loadedScenes.Clear();
        foreach (Scene scene in scenes)
            if (scene.isLoaded) UnitySceneManager.UnloadSceneAsync(scene);
    }

    private void RetireDimensions() {
        foreach (Scene scene in loadedScenes.Values) {
            if (!scene.isLoaded) continue;
            foreach (GameObject root in scene.GetRootGameObjects()) root.SetActive(false);
            StartCoroutine(UnloadAfterArrival(scene));
        }
        loadedScenes.Clear();
    }

    private IEnumerator UnloadAfterArrival(Scene scene) {
        float waited = 0f;
        while (!Hosting && waited < TransferTimeoutSeconds
            && (string.IsNullOrEmpty(activeAdditiveScene) || !loadedScenes.ContainsKey(activeAdditiveScene))) {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(UnloadDelaySeconds);
        if (scene.isLoaded) UnitySceneManager.UnloadSceneAsync(scene);
    }

    private void DetachPortals() {
        SceneReferenceContainer references = SceneReferenceContainer.Local;
        if (references == null) return;
        portalContainer = references.portal1A.transform.parent;
        bossPortal = references.portal4B.transform;
        portalHome = portalContainer.gameObject.scene;
        foreach (GameObject portal in new[] { references.portal1A, references.portal2A, references.portal3A, references.portal4A, references.portal4B })
            portal.SetActive(true);
        bossPortal.SetParent(null, true);
    }

    private void RestorePortals() {
        if (portalContainer == null || bossPortal == null) return;
        foreach (SceneVisuals visuals in hostVisuals.Values) visuals.SetVisible(true);
        UnitySceneManager.MoveGameObjectToScene(portalContainer.gameObject, portalHome);
        UnitySceneManager.MoveGameObjectToScene(bossPortal.gameObject, portalHome);
        bossPortal.SetParent(portalContainer, true);
    }

    private void SimulateHostScenes(float delta) {
        foreach (Scene scene in loadedScenes.Values)
            if (scene.isLoaded) scene.GetPhysicsScene().Simulate(delta);
    }

    public bool TryGetHostScene(string sceneName, out Scene scene) {
        scene = default;
        return Hosting && loadedScenes.TryGetValue(sceneName, out scene) && scene.isLoaded;
    }

    public bool IsHostScene(Scene scene) {
        return Hosting && loadedScenes.TryGetValue(scene.name, out Scene loaded) && loaded == scene;
    }

    public bool IsShown(Scene scene) {
        return TryGetActiveScene(scene.name, out Scene loaded) && loaded == scene;
    }

    public SceneReferenceContainer ActiveReferences =>
        !string.IsNullOrEmpty(activeAdditiveScene) && TryGetActiveScene(activeAdditiveScene, out Scene scene) ? SceneReferenceContainer.For(scene) : null;

    public static bool IsDimension(string sceneName) {
        return Array.IndexOf(DimensionScenes, sceneName) >= 0;
    }

    public static bool IsShown(string sceneName) {
        return Instance != null && Instance.activeAdditiveScene == sceneName;
    }

    public bool LoadScene(string scene)
    {
        if (scene == activeAdditiveScene) return true;
        if (!Application.CanStreamedLevelBeLoaded(scene)) {
            Debug.LogError($"'{scene}' cannot be loaded");
            return false;
        }

        if (Hosting) {
            activeAdditiveScene = scene;
            foreach (KeyValuePair<string, SceneVisuals> entry in hostVisuals)
                entry.Value.SetVisible(entry.Key == scene);
            return true;
        }

        StartCoroutine(LoadSceneRoutine(scene));
        RetireDimensions();
        activeAdditiveScene = scene;
        return true;
    }

    public bool TryGetActiveScene(string scene, out Scene loaded) {
        return loadedScenes.TryGetValue(scene, out loaded) && scene == activeAdditiveScene && loaded.isLoaded;
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        AsyncOperation operation = UnitySceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);

        while (!operation.isDone)
        {
            float progress = Mathf.Clamp01(operation.progress / 0.9f);
            yield return null;
        }
    }

    public void Reset() {
        pendingTransfer = null;
        InCombatScene = activeAdditiveScene != BossScene;
    }

    public void BeginTransfer(string sceneName) {
        pendingTransfer = sceneName;
    }

    public bool CompleteTransfer(Scene scene) {
        if (scene.name != pendingTransfer) return false;
        pendingTransfer = null;
        InCombatScene = scene.name != BossScene;
        return true;
    }

    public IEnumerator TransferTimeout(string sceneName, Action onTimeout) {
        yield return new WaitForSecondsRealtime(TransferTimeoutSeconds);
        if (pendingTransfer != sceneName) yield break;
        Debug.LogWarning($"Transfer to '{sceneName}' never arrived");
        pendingTransfer = null;
        onTimeout?.Invoke();
    }
}
