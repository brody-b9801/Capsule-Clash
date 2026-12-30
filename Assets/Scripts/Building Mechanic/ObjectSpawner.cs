using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FishNet;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using GameKit.Dependencies.Utilities;

public class ObjectSpawner : NetworkBehaviour
{
    [SerializeField] private GameObject rampPrefab;
    [SerializeField] private GameObject wallPrefab;
    [SerializeField] private GameObject floorPrefab;

    [SerializeField] private Transform player;
    public GameObject breakParticlesRef;
    public GameObject ground;

    private const float ResetSoundAreaSize = 15f;

    private float gridSize = 5f;
    private readonly SyncVar<float> _buildNum = new SyncVar<float>(25f);
    private readonly SyncVar<float> _buildTime = new SyncVar<float>(0f);

    public float buildNum
    {
        get => _buildNum.Value;
        set { if (IsServerStarted) _buildNum.Value = value; }
    }

    public float buildTime => _buildTime.Value;

    private static float _serverBuildTime;
    private static int _serverBuildTimeFrame = -1;
    public static List<GameObject> playerSpawnedObjects = new List<GameObject>();

    private static bool checkSupportBool = true;
    private List<GameObject> unsupportedObjects = new List<GameObject>();
    private static ObjectSpawner _supportLoopOwner;

    public static ObjectSpawner Local { get; private set; }

    private static readonly Collider[] _overlapHits = new Collider[128];
    private PhysicsScene LocalPhysics => gameObject.scene.GetPhysicsScene();

    private enum BuildType : byte { Floor = 0, Wall = 1, Ramp = 2 }

    private void Awake()
    {
        _buildNum.OnChange += OnBuildNumChanged;
    }

    private void OnDestroy()
    {
        _buildNum.OnChange -= OnBuildNumChanged;
    }

    private void OnBuildNumChanged(float prev, float next, bool asServer)
    {
        Debug.Log($"[ObjectSpawner] buildNum {prev} -> {next} asServer={asServer} IsOwner={IsOwner} " +
                  $"IsServerStarted={IsServerStarted} obj={gameObject.name} " +
                  $"isHudSpawner={BuildUI.objectSpawner == this}");
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (!_claimSetInitialized)
        {
            _claimedCells.Clear();
            playerSpawnedObjects.Clear();
            checkSupportBool = true;
            _serverBuildTime = 0f;
            _serverBuildTimeFrame = -1;
            _claimSetInitialized = true;
        }

        if (_supportLoopOwner == null)
        {
            _supportLoopOwner = this;
            StartCoroutine(CheckSupportLoop());
        }
    }

    public override void OnStopServer()
    {
        if (_supportLoopOwner == this)
        {
            _supportLoopOwner = null;
            foreach (ObjectSpawner candidate in FindObjectsByType<ObjectSpawner>(FindObjectsSortMode.None))
            {
                if (candidate == this || !candidate.IsServerStarted) continue;
                _supportLoopOwner = candidate;
                candidate.StartCoroutine(candidate.CheckSupportLoop());
                break;
            }
        }
        base.OnStopServer();
    }

    public void ResumeAfterSceneMove()
    {
        if (_supportLoopOwner == this) StartCoroutine(CheckSupportLoop());
    }

    private static bool _claimSetInitialized;

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (IsOwner)
        {
            Local = this;
            BuildUI.objectSpawner = this;

            BuildUI.started = true;
        }
    }

    public override void OnStopClient()
    {
        if (Local == this) Local = null;
        if (BuildUI.objectSpawner == this) BuildUI.objectSpawner = null;
        base.OnStopClient();
    }

    [Server]
    private GameObject SpawnBuild(GameObject prefab, Vector3 pos, Quaternion rot, Vector3 scale, string tag)
    {
        if (prefab == null) return null;

        GameObject go = Instantiate(prefab, pos, rot);
        go.transform.localScale = scale;
        go.tag = tag;

        if (go.GetComponent<NetworkObject>() != null)
            ServerManager.Spawn(go, null, gameObject.scene);

        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null && go.TryGetComponent(out BuildHealth buildHealth) && buildHealth.IsSpawned)
            buildHealth.StartBuildSounds(movement.currDimension, Owner);

        return go;
    }

    [Server]
    private void DespawnBuild(GameObject obj, bool playSound = true)
    {
        if (obj == null) return;

        _claimedCells.Remove(new BuildCell(obj.scene, obj.transform.position, obj.tag, obj.transform.eulerAngles.y));

        BoxCollider buildBox = obj.GetComponent<BoxCollider>();
        Vector3 meshBoundCenter = obj.transform.TransformPoint(buildBox.center);
        Vector3 meshScale = Vector3.Scale(buildBox.size, obj.transform.lossyScale);

        ObjectSpawner sender = SpawnerInScene(obj.scene);
        if (sender != null) sender.RpcBreakParticles(meshBoundCenter, obj.transform.rotation, meshScale, obj.scene.name);
        if (playSound && obj.TryGetComponent(out BuildHealth buildHealth))
            buildHealth.PlayBrokenSound(meshBoundCenter);

        if (obj.TryGetComponent(out NetworkObject nob) && nob.IsSpawned)
            ServerManager.Despawn(obj);
        else
            Destroy(obj);

        checkSupportBool = true;
    }

    [Server]
    private ObjectSpawner SpawnerInScene(UnityEngine.SceneManagement.Scene scene)
    {
        if (gameObject.scene == scene) return this;
        foreach (var conn in ServerManager.Clients.Values)
        {
            if (conn.FirstObject == null || conn.FirstObject.gameObject.scene != scene) continue;
            if (conn.FirstObject.TryGetComponent(out ObjectSpawner spawner)) return spawner;
        }
        return null;
    }

    [ObserversRpc(RunLocally = true)]
    private void RpcBreakParticles(Vector3 pos, Quaternion rot, Vector3 scale, string sceneName)
    {
        if (!global::SceneManager.IsShown(sceneName)) return;
        if (breakParticlesRef == null) return;
        GameObject particles = Instantiate(breakParticlesRef, pos, rot);

        foreach (ParticleSystem ps in particles.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.ShapeModule shape = ps.shape;

            if (!shape.enabled || (shape.shapeType != ParticleSystemShapeType.Box && shape.shapeType != ParticleSystemShapeType.BoxShell && shape.shapeType != ParticleSystemShapeType.BoxEdge)) continue;

            ps.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.View;
            Vector3 psScale = ps.transform.lossyScale;
            shape.rotation = (Quaternion.Inverse(ps.transform.rotation) * rot * Quaternion.Euler(new Vector3(0, 0, 0))).eulerAngles;
            shape.scale = new Vector3(scale.x / psScale.x, scale.y / psScale.y, shape.scale.z / psScale.z);
            //Debug.LogError($"Break particles paused: {ps.name} | Shape rotation: {shape.rotation} | Shape scale: {shape.scale}", ps);
        }
    }

    private void Update()
    {
        if (IsServerStarted)
        {
            if (_serverBuildTimeFrame != Time.frameCount)
            {
                _serverBuildTimeFrame = Time.frameCount;
                _serverBuildTime += Time.deltaTime;
            }
            _buildTime.Value = _serverBuildTime;
        }

        if (!IsOwner) return;
        if (PlayerMovement.Local == null || PlayerMovement.Local.dead || !PlayerMovement.Local.CanBuild) return;
        if (ServerController.serverAnimationPlaying) return;
        if (Camera.main == null) return;

        Vector3 camPos = Camera.main.transform.position;
        Vector3 camFwd = Camera.main.transform.forward;

        if (buildNum > 0)
        {
            if (Input.GetKey((KeyCode)SettingsController.buildKeys.floorKey))
                CmdSpawnBuild(BuildType.Floor, camPos, camFwd);
            else if (Input.GetKey((KeyCode)SettingsController.buildKeys.wallKey))
                CmdSpawnBuild(BuildType.Wall, camPos, camFwd);
            else if (Input.GetKey((KeyCode)SettingsController.buildKeys.rampKey))
                CmdSpawnBuild(BuildType.Ramp, camPos, camFwd);
        }

        if (Input.GetKeyDown((KeyCode)SettingsController.buildKeys.breakKey))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (LocalPhysics.Raycast(ray.origin, ray.direction, out RaycastHit hit, 5))
            {
                BuildHealth buildHealth = hit.collider.GetComponentInParent<BuildHealth>();
                if (buildHealth != null)
                {
                    for (int i = 0; i < 4; i++)
                        buildHealth.TakeDamage(Shooting.currGun.AR, 0);
                }
            }
        }
    }

    [ServerRpc]
    public void RequestBuildReset()
    {
        if (_skipNextBuildReset)
        {
            _skipNextBuildReset = false;
            return;
        }
        buildNum = 25;
    }

    private bool _skipNextBuildReset;

    [Server]
    public void RestoreBuildNum(float value)
    {
        buildNum = Mathf.Clamp(value, 0f, 25f);
        _skipNextBuildReset = true;
    }

    [ServerRpc]
    public void RequestBuildRegen()
    {
        Debug.Log("request received");
        if (buildNum < 25) buildNum++;
    }

    [ServerRpc]
    private void CmdSpawnBuild(BuildType type, Vector3 cameraPosition, Vector3 cameraForward)
    {
        if (buildNum <= 0) return;

        DamageControl damageControl = GetComponent<DamageControl>();
        if (damageControl != null && damageControl.health.Value <= 0f) return;

        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null && !movement.CanBuild) return;

        switch (type)
        {
            case BuildType.Floor: SpawnFloor(cameraPosition, cameraForward); break;
            case BuildType.Wall: SpawnWall(cameraPosition, cameraForward); break;
            case BuildType.Ramp: SpawnRamp(cameraPosition, cameraForward); break;
        }
    }

    Vector3 GetGridPosition(Vector3 position, string type)
    {
        float x = Mathf.Round(position.x / gridSize) * gridSize;
        float y = Mathf.Round(position.y / gridSize) * gridSize;
        float z = Mathf.Round(position.z / gridSize) * gridSize;

        if (type == "Floor")
        {
            y = Mathf.Floor(position.y / gridSize) * gridSize + gridSize / 2;
        }

        return new Vector3(x, y, z);
    }

    bool IsPositionOccupied(Vector3 position, string type, Vector3? offset = null)
    {
        Vector3 finalPosition = position;
        if (offset.HasValue)
        {
            finalPosition += offset.Value;
        }

        foreach (var obj in playerSpawnedObjects)
        {
            if (obj != null && obj.scene == gameObject.scene && obj.transform.position == finalPosition && obj.tag == type)
            {
                return true;
            }
        }
        return false;
    }
    private static readonly HashSet<BuildCell> _claimedCells = new HashSet<BuildCell>();

    private readonly struct BuildCell : System.IEquatable<BuildCell>
    {
        private readonly int _x, _y, _z, _yaw;
        private readonly UnityEngine.SceneManagement.Scene _scene;
        private readonly string _type;

        public BuildCell(UnityEngine.SceneManagement.Scene scene, Vector3 worldPos, string type, float yawDegrees)
        {
            _scene = scene;
            _x = Mathf.RoundToInt(worldPos.x * 100f);
            _y = Mathf.RoundToInt(worldPos.y * 100f);
            _z = Mathf.RoundToInt(worldPos.z * 100f);
            _yaw = ((Mathf.RoundToInt(yawDegrees / 90f) * 90) % 360 + 360) % 360;
            _type = type;
        }

        public bool Equals(BuildCell other) =>
            _x == other._x && _y == other._y && _z == other._z &&
            _yaw == other._yaw && _type == other._type && _scene == other._scene;

        public override bool Equals(object obj) => obj is BuildCell other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + _x;
                hash = hash * 31 + _y;
                hash = hash * 31 + _z;
                hash = hash * 31 + _yaw;
                hash = hash * 31 + _scene.GetHashCode();
                hash = hash * 31 + (_type?.GetHashCode() ?? 0);
                return hash;
            }
        }
    }

    [Server]
    private bool TryClaimCell(Vector3 worldPos, string type, float yawDegrees)
    {
        return _claimedCells.Add(new BuildCell(gameObject.scene, worldPos, type, yawDegrees));
    }

    [Server]
    private void ReleaseCell(Vector3 worldPos, string type, float yawDegrees)
    {
        _claimedCells.Remove(new BuildCell(gameObject.scene, worldPos, type, yawDegrees));
    }

[Server]
void SpawnFloor(Vector3 cameraPosition, Vector3 cameraForward)
{
        var spawned = playerSpawnedObjects;
        RaycastHit hit;
        Vector3 spawnPosition;

        if (LocalPhysics.Raycast(cameraPosition, cameraForward, out hit, gridSize * 0.8f))
        {
            if (!(hit.transform.gameObject.tag == "Ramp")) {
                spawnPosition = GetGridPosition(hit.point + hit.normal * 0.05f, "Floor");
            } else {
                spawnPosition = GetGridPosition(cameraPosition + cameraForward * (gridSize * 0.8f), "Floor");
            }
        }
        else
        {
            spawnPosition = GetGridPosition(cameraPosition + cameraForward * (gridSize * 0.8f), "Floor");
        }

        if (!IsPositionOccupied(spawnPosition, "Floor") && IsValidPlacement(spawnPosition, new Vector3(gridSize, 0.2f, gridSize), Quaternion.identity, "Floor"))
        {
            if (!TryClaimCell(spawnPosition, "Floor", 0f)) return;

            Quaternion spawnRotation = Quaternion.LookRotation(cameraForward);
            spawnRotation.eulerAngles = new Vector3(90f, 0f, 0f);

            GameObject floor = SpawnBuild(floorPrefab, spawnPosition, spawnRotation, new Vector3(gridSize, gridSize, gridSize), "Floor");
            //CollisionControl.addScript(floor);
            if (floor == null)
            {
                ReleaseCell(spawnPosition, "Floor", 0f);
                return;
            }

            buildNum--;
            spawned.Add(floor);
            checkSupportBool = true;
        }
}

[Server]
void SpawnWall(Vector3 cameraPosition, Vector3 cameraForward)
{

        var spawned = playerSpawnedObjects;
        RaycastHit hit;
        Vector3 spawnPosition;

        if (LocalPhysics.Raycast(cameraPosition, cameraForward, out hit, gridSize * 0.25f))
        {
            if (!(hit.transform.gameObject.tag == "Ramp")) {
                spawnPosition = GetGridPosition(hit.point + hit.normal * 0.05f, "Wall");
            } else {
                spawnPosition = GetGridPosition(hit.point + hit.normal * 0f, "Wall");
            }

        }
        else
        {
            spawnPosition = GetGridPosition(cameraPosition + cameraForward * (gridSize * 0.25f), "Wall");
        }

        Quaternion spawnRotation = Quaternion.LookRotation(cameraForward);
        spawnRotation.eulerAngles = new Vector3(0, Mathf.Round(spawnRotation.eulerAngles.y / 90) * 90, 0);

        Vector3 spawnOffset = spawnRotation * new Vector3(0f, 0f, gridSize / 2);
        Vector3 finalPosition = spawnPosition + spawnOffset;

        if (!IsPositionOccupied(spawnPosition, "Wall", spawnOffset) && IsValidPlacement(finalPosition, new Vector3(gridSize, gridSize, 0.2f), spawnRotation, "Wall"))
        {
            float yaw = spawnRotation.eulerAngles.y;
            if (!TryClaimCell(finalPosition, "Wall", yaw)) return;

            GameObject wall = SpawnBuild(wallPrefab, finalPosition, spawnRotation, new Vector3(gridSize, gridSize, gridSize), "Wall");
            //CollisionControl.addScript(wall);
            if (wall == null)
            {
                ReleaseCell(finalPosition, "Wall", yaw);
                return;
            }

            buildNum--;
            spawned.Add(wall);
            checkSupportBool = true;
        }

}

[Server]
void SpawnRamp(Vector3 cameraPosition, Vector3 cameraForward)
{

        var spawned = playerSpawnedObjects;
        RaycastHit hit;
        Vector3 spawnPosition;

        Vector3 rayOrigin = cameraPosition;
        Vector3 rayDirection = cameraForward;

        if (LocalPhysics.Raycast(rayOrigin, rayDirection, out hit, gridSize * 0.5f))
        {
            if (!(hit.transform.gameObject.tag == "Ramp")) {
                spawnPosition = GetGridPosition(hit.point + hit.normal * 0.05f, "Ramp");
            } else {
                spawnPosition = GetGridPosition(cameraPosition + cameraForward * (gridSize * 0.5f), "Ramp");
            }
        }
        else
        {
            spawnPosition = GetGridPosition(cameraPosition + cameraForward * (gridSize * 0.5f), "Ramp");
        }

        Quaternion spawnRotation = Quaternion.LookRotation(cameraForward);
        spawnRotation.eulerAngles = new Vector3(45f, Mathf.Round(spawnRotation.eulerAngles.y / 90) * 90, 0);

        Vector3 spawnOffset = spawnRotation * new Vector3(0f, 0f, gridSize / 2);

        if (!IsPositionOccupied(spawnPosition, "Ramp") && IsValidPlacement(spawnPosition, new Vector3(gridSize, gridSize * Mathf.Sqrt(2), 0.2f), spawnRotation, "Ramp"))
        {
            float yaw = spawnRotation.eulerAngles.y;
            if (!TryClaimCell(spawnPosition, "Ramp", yaw)) return;

            GameObject ramp = SpawnBuild(rampPrefab, spawnPosition, spawnRotation, new Vector3(gridSize, gridSize * Mathf.Sqrt(2), gridSize), "Ramp");
            //CollisionControl.addScript(ramp);
            if (ramp == null)
            {
                ReleaseCell(spawnPosition, "Ramp", yaw);
                return;
            }

            buildNum--;
            spawned.Add(ramp);
            checkSupportBool = true;
        }
    
}

[Server]
bool IsValidPlacement(Vector3 spawnPosition, Vector3 size, Quaternion rot, String type)
{
    int overlapCount = LocalPhysics.OverlapBox(spawnPosition, size / 2, _overlapHits, rot, LayerMask.GetMask("Default", "BuildNoColPlayer"));
    if (overlapCount > 0)
    {
        return true;
    }
    float yHeight = 0;
    if (type == "Ramp") {
        yHeight = gridSize/2;
    } else if (type == "Wall") {
        yHeight = gridSize/2;
    } else if (type == "Floor") {
        yHeight = 0f;
    }
    RaycastHit hit;
    if (LocalPhysics.Raycast(spawnPosition, Vector3.down, out hit, yHeight+gridSize/100f, LayerMask.GetMask("Default", "BuildNoColPlayer"))) {
        if (!IsBuildable(hit.transform.gameObject)) {
            return true;
        }
    }

    if (overlapCount == 0) {
        return false;
    }

    return true;

}

[Server]
IEnumerator CheckSupportLoop() {
  WaitForSeconds wait = new WaitForSeconds(0.2f);

  while (true) {
    yield return wait;

    if (_supportLoopOwner != this) yield break;

    if (checkSupportBool && playerSpawnedObjects != null) {
        playerSpawnedObjects.Clear();
        playerSpawnedObjects.AddRange(GameObject.FindGameObjectsWithTag("Ramp"));
        playerSpawnedObjects.AddRange(GameObject.FindGameObjectsWithTag("Wall"));
        playerSpawnedObjects.AddRange(GameObject.FindGameObjectsWithTag("Floor"));

        HashSet<GameObject> supported = new HashSet<GameObject>();
        Queue<GameObject> frontier = new Queue<GameObject>();

        foreach (var obj in playerSpawnedObjects) {
            if (obj == null) continue;
            if (IsTouchingGround(obj)) {
                supported.Add(obj);
                frontier.Enqueue(obj);
            }
        }

        HashSet<GameObject> allPieces = new HashSet<GameObject>(playerSpawnedObjects);

        while (frontier.Count > 0) {
            GameObject current = frontier.Dequeue();
            if (current == null) continue;

            float yDim = (current.CompareTag("Ramp")) ? gridSize * Mathf.Sqrt(2) : gridSize;
            int neighborCount = current.scene.GetPhysicsScene().OverlapBox(
                current.transform.position,
                new Vector3(gridSize, yDim, 0.2f) / 2,
                _overlapHits,
                current.transform.rotation,
                LayerMask.GetMask("Default", "BuildNoColPlayer"));

            for (int i = 0; i < neighborCount; i++) {
                GameObject neighbor = ResolveBuildRoot(_overlapHits[i].gameObject, allPieces);
                if (neighbor != null && neighbor != current && !supported.Contains(neighbor)) {
                    supported.Add(neighbor);
                    frontier.Enqueue(neighbor);
                }
            }
        }

        unsupportedObjects = new List<GameObject>();
        foreach (var obj in playerSpawnedObjects) {
            if (obj != null && !supported.Contains(obj) && IsSettled(obj))
                unsupportedObjects.Add(obj);
        }

        if (unsupportedObjects.Count > 0) {
            yield return DestroyObjectsSequentially(unsupportedObjects);
        } else {
            checkSupportBool = false;
        }
    }
  }
}

[Server]
bool IsSettled(GameObject obj) {
    WallFinished wf = obj.GetComponent<WallFinished>();
    if (wf == null) wf = obj.GetComponentInChildren<WallFinished>(true);
    if (wf == null) return true;
    return wf.IsSettled;
}

[Server]
GameObject ResolveBuildRoot(GameObject hit, HashSet<GameObject> allPieces) {
    Transform t = hit.transform;
    while (t != null) {
        if (allPieces.Contains(t.gameObject))
            return t.gameObject;
        t = t.parent;
    }
    return null;
}

[Server]
bool IsTouchingGround(GameObject obj) {
    float yHeight = 0;
    if (obj.CompareTag("Ramp") || obj.CompareTag("Wall"))
        yHeight = gridSize / 2;

    PhysicsScene physics = obj.scene.GetPhysicsScene();
    RaycastHit hit;
    if (physics.Raycast(obj.transform.position, Vector3.down, out hit, yHeight + gridSize / 100f, LayerMask.GetMask("Default", "BuildNoColPlayer"))) {
        if (!IsBuildable(hit.transform.gameObject))
            return true;
    }
    float yDim = (obj.CompareTag("Ramp")) ? gridSize * Mathf.Sqrt(2) : gridSize;
    int overlapCount = physics.OverlapBox(obj.transform.position, new Vector3(gridSize, yDim, 0.2f) / 2, _overlapHits, obj.transform.rotation, LayerMask.GetMask("Default", "BuildNoColPlayer"));
    for (int i = 0; i < overlapCount; i++) {
        Collider col = _overlapHits[i];
        if (col.gameObject != obj && !IsBuildable(col.gameObject))
            return true;
    }
    return false;
}

[Server]
public void DestroyAllBuildsSync() {
    DestroyAllBuilds();
}

[Server]
public void DestroyAllBuilds()
{
    List<GameObject> toDestroy = new List<GameObject>(playerSpawnedObjects);
    toDestroy.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

    HashSet<(string, Vector3Int)> soundAreas = new HashSet<(string, Vector3Int)>();
    foreach (var obj in toDestroy)
    {
        if (obj == null) continue;
        string dimension = obj.TryGetComponent(out BuildHealth buildHealth) ? buildHealth.Dimension : null;
        Vector3Int area = Vector3Int.RoundToInt(obj.transform.position / ResetSoundAreaSize);
        DespawnBuild(obj, soundAreas.Add((dimension, area)));
    }

    playerSpawnedObjects.Clear();
    checkSupportBool = true;
}

[Server]
IEnumerator DestroyObjectsSequentially(List<GameObject> toDestroy) {
    WaitForSeconds wait = new WaitForSeconds(0.2f);
    toDestroy.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

    foreach (GameObject obj in toDestroy) {
        if (obj == null) continue;
        DespawnBuild(obj);
        playerSpawnedObjects.Remove(obj);
        yield return wait;
    }
    checkSupportBool = true;
}

public static void DespawnObject(GameObject obj) {
    if (obj == null) return;
    if (!InstanceFinder.IsServerStarted) return;

    ObjectSpawner spawner = Local != null
        ? Local
        : FindAnyObjectByType<ObjectSpawner>();
    if (spawner == null) return;

    spawner.DespawnBuild(obj);
    playerSpawnedObjects.Remove(obj);
}

[Server]
bool IsBuildable(GameObject obj)
{
    return obj.CompareTag("Ramp") || obj.CompareTag("Wall") || obj.CompareTag("Floor") || obj.CompareTag("Lava");
}


}

[Serializable]
public class GameObjectState
{
    public string name;
    public Vector3 position;
    public Quaternion rotation;
    public Vector3 scale;
    public String tag;
    public int layer;

    public GameObjectState(GameObject obj)
    {
        name = obj.name;
        position = obj.transform.position;
        rotation = obj.transform.rotation;
        scale = obj.transform.localScale;
        tag = obj.tag;
        layer = obj.layer;
    }
}

[Serializable]
public class SerializationWrapper<T>
{
    public List<T> items;

    public SerializationWrapper(List<T> items)
    {
        this.items = items;
    }
}
