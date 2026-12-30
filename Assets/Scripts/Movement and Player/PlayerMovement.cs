using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FishNet;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Object.Synchronizing;
using FishNet.Managing;
using UnityEngine.SceneManagement;
using TMPro;
using FishNet.Component.Observing;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;

[RequireComponent(typeof(ServerController))]
public class PlayerMovement : TickNetworkBehaviour {
    [SerializeField] private float jumpForce = 8.0f;
    [SerializeField] private float jumpBufferTime = 0.1f; 
    public static float rotationSpeed = 10.0f;
    [SerializeField] private float maxLookUpAngle = 80.0f;
    [SerializeField] private float maxLookDownAngle = 80.0f;
    private Camera playerCamera;
    [SerializeField] private Transform gun;
    public static Vector3 gunRotation;
    public bool isGrounded = false;
    public bool fastAir = false;
    public static float currentCameraRotationX = 0.0f;
    private float currentCameraRotationY = 0.0f;
    public bool isAiming = false;
    public bool isSprinting = false;
    private StaminaController sc;
    public Vector3 newPosition;
    public Vector3 movement = Vector3.zero;
    private Vector3 slideMovement = Vector3.zero;
    private float _horizontal;
    private float _vertical;
    private bool _jump;
    private bool _dash;
    private bool _respawn;
    public static bool started = false;
    [SerializeField] private GameObject capsuleCollider;
    [SerializeField] private Transform playerTransform;
    private Vector3 lastPosition;
    private Vector3 velocityTransform;
    [SerializeField] private Transform bulletHole;
    private float newAlpha = 0.0f;
    private float newAlpha1 = 0.0f;
    private Vector3 spawn;
    [SerializeField] private GameObject borderPrefab;
    private Transform borderInstance;
    private float rotationX;
    private float rotationY;
    private Transform akm;
    private Vector3 akmBaseLocalPos;
    private Vector3 akmBaseLocalRot;
    [SerializeField] private float forceMod;
    public bool onSlope;
    private GameObject portal1A;
    private GameObject portal1B;
    private GameObject portal2A;
    private GameObject portal2B;
    private GameObject portal3A;
    private GameObject portal3B;
    private GameObject portal4A;
    [HideInInspector] public GameObject portal4B;
    private Transform bossArrival;
    private bool firstBossEntry;
    private GameObject combatSceneLight;
    [SerializeField] private float launchForce;
    [SerializeField] private float dashForce = 10.0f;
    private int dashes = 0;
    private const float DashRegenTime = 10f;
    private readonly SyncVar<bool> canDash = new SyncVar<bool>(
        true, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
    private readonly SyncVar<float> dashReloadModifier = new SyncVar<float>(
        1f, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
    public bool jumpedLast = false;
    public bool isTeleporting = false;
    public float newVelocityY;
    private bool groundedPrev; 
    private bool pendingLanding; 
    private float airTime;
    private const float MinLandSoundAirTime = 0.2f;
    private float jumpBufferTimer;
    private ServerOutput simState;
    private float SimDelta => (float)TimeManager.TickDelta;
    private Vector3 _camPrevTickPos;
    private Vector3 _camCurrTickPos;
    private const float CameraSnapDistance = 5f;
    private Transform _renderedBody;
    private Vector3 _renderedBodyLocalPos;
    private uint _simTick;
    private bool _simReplaying;
    private readonly List<(uint tick, System.Action apply)> _pendingServerChanges = new List<(uint tick, System.Action apply)>();
    private CharacterController characterController;
    private bool resetPrev = false;
    private Transform gunThing;
    [SerializeField] private float targetWalkXPos;
    [SerializeField] private float targetWalkYPos;
    [SerializeField] private float targetWalkZPos;
    [SerializeField] private float targetWalkXRot;
    [SerializeField] private float targetWalkYRot;
    [SerializeField] private float targetWalkZRot;
    private bool lerpingWalk = false;
    public static bool lerpingWalkDone = false;
    private bool lerpingWalkEnd = false;
    private bool lerpingWalkDoneEnd = true;
    private bool SprintGunPose => isSprinting && !CameraZoom.isAiming;
    private static bool SprintKeyHeld => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    public static float jumpOffset;
    private float jumpOffsetTwo;
    private bool lerpingJump = false;
    private bool lerpingJumpTwo = false;

    private static int _groundMask = -1;
    private static int GroundMask { get { if (_groundMask == -1) _groundMask = LayerMask.GetMask("Default", "BuildNoColPlayer"); return _groundMask; } }
    private static int _defaultMask = -1;
    private static int DefaultMask { get { if (_defaultMask == -1) _defaultMask = LayerMask.GetMask("Default"); return _defaultMask; } }
    private static int _slopeMask = 0;
    private static int SlopeMask { get { if (_slopeMask == 0) _slopeMask = ~LayerMask.GetMask("Player", "Bullet", "FiredBullet", "DCSelf", "DamageCollide", "IgnoreRaycast", "BuildNoColPlayer"); return _slopeMask; } }
    private readonly List<string> _hitNames = new List<string>();
    private RaycastHit[] _capsuleHits = new RaycastHit[16];
    private Collider[] _stuckHits = new Collider[32];
    private readonly Collider[] _capsuleCheck = new Collider[1];
    private readonly RaycastHit[] _groundHits = new RaycastHit[32];
    private PhysicsScene LocalPhysics => gameObject.scene.GetPhysicsScene();
    private Coroutine placeRoutine;
    private bool arrivalPending;
    private bool transferring;
    private float teleportReadyTime;
    private Coroutine transferTimeout;
    private bool CanTeleport => !transferring && Time.time >= teleportReadyTime;
    private readonly SyncVar<bool> hostScenesLoaded = new SyncVar<bool>();
    private Renderer[] _borderRenderers;
    private Material[] _borderMaterials;
    private static float _cachedBaseFOV = -1f;
    private const float JumpOffsetMax = 0.0075f;
    private const float GunSwayReferenceDelta = 1f / 60f; //mouse deltas are already per-frame, so sway uses a fixed scale instead of Time.deltaTime
    private float baseGroundAcceleration;
    private float baseGroundDeceleration;
    private float baseFriction;

    private float gunXRot;
    private float gunYRot;
    [SerializeField] private Vector3 arAimPos = new Vector3(0.12f, 0.085f, 0.05f);
    [SerializeField] private Vector3 shotgunAimPos = new Vector3(0.12f, 0f, 0.05f);
    [SerializeField] private Vector3 sniperAimPos = new Vector3(0.12f, -0.13f, 0.05f);
    [SerializeField] private Vector3 arAimRot = new Vector3(-3f, 0f, 0f);
    [SerializeField] private Vector3 shotgunAimRot = new Vector3(-3f, 0f, 0f);
    [SerializeField] private Vector3 sniperAimRot = new Vector3(-3f, 0f, 0f);
    private bool lerpingAim = false;
    private bool lerpingAimDone = false;
    private bool lerpingAimEnd = false;
    private bool lerpingAimDoneEnd = true;
    private Vector3 aimVectorPos = Vector3.zero;
    private Vector3 aimVectorRot = Vector3.zero;
    private Vector3 walkVectorPos = Vector3.zero;
    private Vector3 walkVectorRot = Vector3.zero;
    public Vector3 dashVector;
    public static float dashFOV = 0;
    private TextMeshProUGUI dt;
    private Coroutine dashRoutine;
    private RectTransform dashIcon;
    public bool canTakeDamage = true;
    private Coroutine invulnerableRoutine;
    [SerializeField] private LayerMask collisionMask;
    [SerializeField] private LayerMask collisionMask2;
    public float unstuckDistance = 0.1f;
    private int maxUnstuckAttempts = 30;
    private List<Vector3> spawnVectors = new List<Vector3>();
    public int hitCount = 0;
    public GameObject respawnScreen;
    public bool dead => simState.dead;
    public bool onSand() => simState.onSand;
    public bool onIce() => simState.onIce;
    private bool unstuckFail = false;
    private float lastGroundedHeight;
    private float sideTilt;
    private float targetSideTilt;
    public string username;
    public int killCount = 0;
    [SerializeField] private float walkAnimTuneGun = 1f;
    [SerializeField] private float walkAnimTune = 1f;
    [SerializeField] private float jumpAnimTune = 1f;
    [SerializeField] private float shootAnimTune = 1f;
    [SerializeField] private float shootShakeMultiplier = 1.25f;
    [SerializeField] private float kickbackMultiplier = 1.5f;
    [SerializeField] private float turnAnimTune = 1f;
    [SerializeField] private float sidewaysAnimTune = 1f;
    [SerializeField] private float breatheAnimTune = 1f;
    [SerializeField] private float aimBreatheScale = 0f;
    private float breatheAimScale = 1f;
    [SerializeField] private Material selfMaterial;
    public float elapsedHealTime;

    public GameObject usernameDisplay;
    [Header("Movement Physics")]
    [SerializeField] private float groundAcceleration = 20f;
    [SerializeField] private float groundDeceleration = 25f;
    [SerializeField] private float airAcceleration = 3f;
    [SerializeField] private float slideAcceleration = 10f;
    [SerializeField] private float slideSpeed = 10f;
    [SerializeField] private float airDeceleration = 2f;
    [SerializeField] private float friction = 8f;
    [SerializeField] private float iceFriction = 0.4f;
    [SerializeField] private float sprintAccelerationMultiplier = 1.5f;
    [SerializeField] private float airControlMultiplier = 0.5f;
    [SerializeField] private float overspeedDamping = 10f;

    private Vector3 wishDir = Vector3.zero;
    public static float percentAccelerated;

    [Header("Visual Effects")]
    [SerializeField] private float speedFOVBoost = 10f;
    [SerializeField] private float sprintFOVBoost = 5f;
    [SerializeField] private float landingCameraShake = 0.15f;
    [SerializeField] private float velocityBasedTilt = 2f;
    [SerializeField] private float momentumCameraSway = 0.5f;
    [SerializeField] private float maxFOVBoost = 25f;

    private float baseFOV = 70f;
    private float targetFOV = 70f;
    private float currentFOV = 70f;
    private float velocityFOVBoost = 0f;
    private float currentSprintFOV = 0f;
    private Vector3 landingCameraOffset = Vector3.zero;


    public string currDimension = "Desert";
    private readonly SyncVar<float> gravity = new SyncVar<float>(
        9.81f, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
    private readonly SyncVar<bool> canBuild = new SyncVar<bool>(
        true, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
    public bool CanBuild => hostScenesLoaded.Value && canBuild.Value;
    private readonly SyncVar<bool> canJump = new SyncVar<bool>(
        true, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
    private readonly SyncVar<bool> boostOnGunshot = new SyncVar<bool>(
        false, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
    private readonly SyncVar<float> reloadSpeedModifier = new SyncVar<float>(
        1f, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
    public float ReloadSpeedModifier => reloadSpeedModifier.Value;
    [SerializeField] private float shotgunBoost = 24f;
    [SerializeField] private float arBoost = 3.5f;
    [SerializeField] private float sniperBoost = 16f;
    [SerializeField] private float shotBoostDecay = 0.8f;
    [SerializeField] private float maxShotBoost = 45f;
    private ServerController serverController;
    public bool onScreenPlatform = false;
    private Material desertSky;
    public Material spaceSky;
    public Material iceSky;
    public Material serverSky;
    public Vector3 shotBoost;
    private GunThingAnim gunRenderer;
    private MeshRenderer usernameRenderer;
    private int displayedDashes = -1;
    private bool displayedDashDisabled;
    private Color dashTextColor = Color.white;

    public static PlayerMovement Local {get; private set;}
    public upgradeManager Upgrades { get; private set; }
    private Shooting localShooting;
    private ObjectSpawner localSpawner;
    NetworkManager networkManager;
    private const int SharedMatch = 69420;
    private const int NoMatch = -1;
    private int currentMatch = NoMatch;

    private float _getHorizontal() => Input.GetAxisRaw("Horizontal");
    private float _getVertical() => Input.GetAxisRaw("Vertical");
    private bool _getJump() => Input.GetKeyDown(KeyCode.Space);
    private bool _getDash() => Input.GetKeyDown(KeyCode.Space);

    private void CacheInputs() {
        _horizontal = _getHorizontal();
        _vertical = _getVertical();
        _jump |= _getJump();
        _dash = _getDash();
        _respawn |= Input.GetKeyDown(KeyCode.R);
    }

    private MoveInput BuildMoveInput() {
        bool frozen = ServerController.serverAnimationPlaying;
        if (frozen) {
            _horizontal = 0f;
            _vertical = 0f;
            _jump = false;
        }
        MoveInput input = new MoveInput(_horizontal, _vertical, _jump,
            !frozen && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)), !frozen && isAiming,
            !frozen && Input.GetKey(KeyCode.Q), _respawn, currentCameraRotationY, currentCameraRotationX);
        input.Frozen = frozen;
        input.SpeedMultiplier = PlayerMovement.Local.Upgrades.speedMultiplier.Value;
        input.JumpMultiplier = PlayerMovement.Local.Upgrades.jumpMultiplier.Value;
        input.DashForceMultiplier = PlayerMovement.Local.Upgrades.dashForceMultiplier.Value;
        input.DashRegenMultiplier = PlayerMovement.Local.Upgrades.dashRegenMultiplier.Value;
        input.StaminaRegenMultiplier = PlayerMovement.Local.Upgrades.staminaRegenMultiplier.Value;
        input.CanSprint = StaminaController.Local.canSprint;
        if (input.Respawn && dead) input.RespawnPosition = ChooseRespawnPosition();
        _jump = false;
        _respawn = false;
        return input;
    }

    public Vector3 GetVelocity() => new Vector3(simState.movement.x, simState.verticalVelocity, simState.movement.z);

    public static Vector3 getVelocity() { return Local != null ? Local.velocityTransform : Vector3.zero; }
    public int getKills() { return killCount; }
    public string getUsername() { return username; }

    protected override void TimeManager_OnTick() {
        if (IsServerInitialized && !hostScenesLoaded.Value) {
            simState.controllerEnabled = false;
            hostScenesLoaded.Value = global::SceneManager.Instance.HostScenesLoaded;
        }
        PerformReplicate(IsOwner ? BuildMoveInput() : default);
        CreateReconcile();
    }

    [Replicate]
    private void PerformReplicate(MoveInput input, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
    {
        if (state.ContainsReplayed() && (simState.teleporting || transferring)) return;
        _simTick = input.GetTick();
        _simReplaying = state.ContainsReplayed();
        simState = MovementLoop(input, state);
        _simReplaying = false;
        if (IsServerInitialized) ApplyPendingServerChanges(_simTick);
    }

    public override void CreateReconcile() {
        PerformReconcile(simState);
    }

    [Reconcile]
    private void PerformReconcile(ServerOutput data, Channel channel = Channel.Unreliable)
    {
        if (simState.teleporting || transferring) return;

        simState = data;

        characterController.enabled = false;
        transform.position = data.position;
        characterController.enabled = data.controllerEnabled;
    }

    private struct DimensionInfo {
        public string name;
        public string materialName;
        public Material skybox;
        public float farClip;
        public float accel;
        public float decel;
        public float fric;
        public bool snow;
        public string scene;
    }

    private struct DimensionRules {
        public bool canDash;
        public float dashReloadModifier;
        public float shotgunDamageModifier;
        public float sniperDamageModifier;
        public float arDamageModifier;
        public float gravity;
        public bool fallDamage;
        public bool canBuild;
        public bool canJump;
        public bool boostOnGunshot;
        public float reloadSpeedModifier;
    }

    private static readonly Dictionary<string, DimensionRules> rulesByScene = new Dictionary<string, DimensionRules> {
        { global::SceneManager.DesertScene, new DimensionRules { canDash = true, dashReloadModifier = 1f, shotgunDamageModifier = 1f, sniperDamageModifier = 1f, arDamageModifier = 1f, gravity = 9.81f, fallDamage = true, canBuild = true, canJump = true, boostOnGunshot = false, reloadSpeedModifier = 1f } },
        { global::SceneManager.MazeScene, new DimensionRules { canDash = false, dashReloadModifier = 0f, shotgunDamageModifier = 1.5f, sniperDamageModifier = 1f, arDamageModifier = 1f, gravity = 9.81f, fallDamage = true, canBuild = false, canJump = true, boostOnGunshot = false, reloadSpeedModifier = 1f } },
        { global::SceneManager.SpaceScene, new DimensionRules { canDash = true, dashReloadModifier = 4f, shotgunDamageModifier = 1f, sniperDamageModifier = 1.5f, arDamageModifier = 1f, gravity = 6f, fallDamage = false, canBuild = true, canJump = true, boostOnGunshot = false, reloadSpeedModifier = 1f } },
        { global::SceneManager.SnowScene, new DimensionRules { canDash = true, dashReloadModifier = 1f, shotgunDamageModifier = 1f, sniperDamageModifier = 1f, arDamageModifier = 1.5f, gravity = 9.81f, fallDamage = true, canBuild = false, canJump = false, boostOnGunshot = true, reloadSpeedModifier = 1.5f } },
        { global::SceneManager.BossScene, new DimensionRules { canDash = false, dashReloadModifier = 1f, shotgunDamageModifier = 1f, sniperDamageModifier = 1f, arDamageModifier = 1f, gravity = 9.81f, fallDamage = true, canBuild = true, canJump = true, boostOnGunshot = false, reloadSpeedModifier = 1f } }
    };
    private DimensionRules serverRules = rulesByScene[global::SceneManager.DesertScene];

    public float GetGunDamageModifier(Shooting.currGun gun) {
        switch (gun) {
            case Shooting.currGun.Shotgun: return serverRules.shotgunDamageModifier;
            case Shooting.currGun.Sniper: return serverRules.sniperDamageModifier;
            case Shooting.currGun.AR: return serverRules.arDamageModifier;
            default: return 1f;
        }
    }

    public bool TakesFallDamage => serverRules.fallDamage;

    private DimensionInfo desertInfo;
    private DimensionInfo mazeInfo;
    private DimensionInfo spaceInfo;
    private DimensionInfo iceInfo;
    private DimensionInfo serverInfo;
    private DimensionInfo[] allDimensions;
    private DimensionInfo pendingDimension;
    private string pendingArrival;
    Vector3 floorNormal = Vector3.up;
    Collider floorCollider;
    [SerializeField] private float ledgeSupportFraction = 0.5f;
    [SerializeField] private float ledgeDropTolerance = 0.6f;
    [SerializeField] private float ledgeSlipSpeed = 4f;
    private void InitializeDimensions() {
        desertInfo = new DimensionInfo {
            name = "Desert",
            materialName = "Desert",
            skybox = desertSky,
            farClip = 1000f,
            accel = baseGroundAcceleration,
            decel = baseGroundDeceleration,
            fric = baseFriction,
            snow = false,
            scene = global::SceneManager.DesertScene
        };
        mazeInfo = new DimensionInfo {
            name = "Maze",
            materialName = "Maze",
            skybox = null,
            farClip = 10f,
            accel = baseGroundAcceleration,
            decel = baseGroundDeceleration,
            fric = baseFriction,
            snow = false,
            scene = global::SceneManager.MazeScene
        };
        spaceInfo = new DimensionInfo {
            name = "Space",
            materialName = "Void",
            skybox = spaceSky,
            farClip = 400f,
            accel = baseGroundAcceleration,
            decel = baseGroundDeceleration,
            fric = baseFriction,
            snow = false,
            scene = global::SceneManager.SpaceScene
        };
        iceInfo = new DimensionInfo {
            name = "Ice",
            materialName = "Ice",
            skybox = iceSky,
            farClip = 400f,
            accel = 5f,
            decel = 4f,
            fric = iceFriction,
            snow = true,
            scene = global::SceneManager.SnowScene
        };
        serverInfo = new DimensionInfo {
            name = "Server",
            materialName = "Server",
            skybox = serverSky,
            farClip = 200f,
            accel = baseGroundAcceleration,
            decel = baseGroundDeceleration,
            fric = baseFriction,
            snow = false,
            scene = global::SceneManager.BossScene
        };
        allDimensions = new DimensionInfo[] { desertInfo, mazeInfo, spaceInfo, iceInfo, serverInfo };
    }

    private DimensionInfo GetDimensionInfo(string dimensionName) {
        foreach (DimensionInfo dimension in allDimensions) {
            if (dimension.name == dimensionName) return dimension;
        }
        return desertInfo;
    }

    private void ApplyDimensionPhysics(DimensionInfo target, ref ServerOutput result) {
        result.groundAcceleration = target.accel;
        result.groundDeceleration = target.decel;
        result.friction = target.fric;
    }


    private void Awake() {
        Upgrades = GetComponent<upgradeManager>();
        baseGroundAcceleration = groundAcceleration;
        baseGroundDeceleration = groundDeceleration;
        baseFriction = friction;
    }

    public override void OnStartNetwork() {
        base.OnStartNetwork();
        characterController = GetComponent<CharacterController>();
        sc = GetComponent<StaminaController>();
        InitializeDimensions();
        ResetSimState();
        TimeManager.OnTick += TimeManager_OnTick;
        TimeManager.OnPostTick += TimeManager_OnPostTick;
        _camPrevTickPos = _camCurrTickPos = transform.position;
        _renderedBody = transform.Find("RenderedBody");
        if (_renderedBody != null) _renderedBodyLocalPos = _renderedBody.localPosition;
    }
    
    public override void OnStopNetwork()
    {
        base.OnStopNetwork();
        TimeManager.OnTick -= TimeManager_OnTick;
        TimeManager.OnPostTick -= TimeManager_OnPostTick;
    }

    private void TimeManager_OnPostTick() {
        Vector3 pos = transform.position;
        _camPrevTickPos = (pos - _camCurrTickPos).sqrMagnitude > CameraSnapDistance * CameraSnapDistance ? pos : _camCurrTickPos;
        _camCurrTickPos = pos;
    }

    private Vector3 SmoothedTickPosition() {
        float t = (float)TimeManager.GetTickPercentAsDouble();
        return Vector3.Lerp(_camPrevTickPos, _camCurrTickPos, t);
    }

    private void ResetSimState() {
        simState = FreshSimState();
    }

    private ServerOutput FreshSimState() {
        ServerOutput fresh = default;
        fresh.dashNum = 3;
        fresh.timeToNextDash = DashRegenTime;
        fresh.lastGroundedHeight = -13;
        fresh.currDimension = currDimension;
        fresh.position = transform.position;
        fresh.controllerEnabled = true;
        fresh.canSprint = true;
        fresh.stamina = sc.MaxStamina;
        return fresh;
    }

    private (bool respawned, ServerOutput newSimState) CheckRespawn(MoveInput input, ServerOutput result, ReplicateState state) {
        if (!input.Respawn || !result.dead) return (false, result);
        Respawn(input.RespawnPosition, IsOwner && !state.ContainsReplayed());
        return (true, FreshSimState());
    }


    [ServerRpc]
    public void TransferToScene(string sceneName) {
        PlayerSceneTransfer.MovePlayerToScene(GetComponent<NetworkObject>(), sceneName);
    }

    public override void OnStartClient() {
        base.OnStartClient();
        networkManager = InstanceFinder.NetworkManager;
        Application.targetFrameRate = -1;

        if (IsOwner) {
            Local = this;
            SaveSystem.ApplyPendingKillData(this);
            gunRenderer = GameObject.FindObjectsByType<GunThingAnim>(FindObjectsSortMode.None)[0];
            gunRenderer.enableGun();
            serverController = GetComponent<ServerController>();
            localShooting = GetComponent<Shooting>();
            localSpawner = GetComponent<ObjectSpawner>();
            if (localShooting != null) localShooting.canShoot = true;
            Shooting.lockCursor = true;
            dt = SceneReferenceContainer.Local.dashText;
            dashTextColor = dt.color;
            playerCamera = Camera.main;
            PersistentObjects.Ensure(playerCamera);

            PersistentSceneObject.Keep(SceneReferenceContainer.Local.upgradeWindow.transform.root.gameObject, "UpgradeUI");
            sc = GetComponent<StaminaController>();

            global::SceneManager.Instance.Reset();
            global::SceneManager.SceneLoaded += OnSceneLoadedAsOwner;
            if (_cachedBaseFOV < 0f) _cachedBaseFOV = playerCamera.fieldOfView;
            baseFOV = _cachedBaseFOV;
            currentFOV = baseFOV;
            gunThing = SceneReferenceContainer.Local.gunThing;
            akm = SceneReferenceContainer.Local.camAKM.transform;
            akmBaseLocalPos = akm.localPosition;
            akmBaseLocalRot = akm.localEulerAngles;
            ResolveSceneReferences(global::SceneManager.Instance.ActiveReferences);
            if (portal4B != null && !global::SceneManager.Instance.Hosting) portal4B.SetActive(false);
            characterController = GetComponent<CharacterController>();
            Cursor.lockState = CursorLockMode.Locked;
            lastPosition = playerTransform.position;
            capsuleCollider.layer = 10;
            transform.GetComponent<Renderer>().material = selfMaterial;
            borderInstance = Instantiate(borderPrefab, Vector3.zero, Quaternion.identity).transform;
            PersistentSceneObject.Keep(borderInstance.gameObject, "PlayerBorder");
            _borderRenderers = borderInstance.GetComponentsInChildren<Renderer>();
            _borderMaterials = new Material[_borderRenderers.Length];
            for (int i = 0; i < _borderRenderers.Length; i++) _borderMaterials[i] = _borderRenderers[i].material;
            spawn = transform.position;
            dashIcon = SceneReferenceContainer.Local.dashIcon;
            CacheSpawnPositions();
            canTakeDamage = false;
            HealthController.updateHealth();
            if (localShooting != null) localShooting.reloadNum = 30;
            GunThingAnim.movingState = false;
            dashes = 0;
            if (localSpawner != null) localSpawner.RequestBuildReset();
            lastGroundedHeight = -13;
            currentCameraRotationX = 0;
            currentCameraRotationY = 0;
            playerCamera.transform.localEulerAngles = Vector3.zero;
            rotationSpeed = SettingsController.rs;

            RetroDither.isTeleporting = true;
            serverController.Initialize(playerCamera);
            Camera.main.GetComponent<FogShader>().ChangeDimension("Desert");

            desertSky = RenderSettings.skybox;
            InitializeDimensions();
            usernameRenderer = usernameDisplay.GetComponent<MeshRenderer>();
            GetComponent<MeshRenderer>().enabled = false;
            Transform playerBody = transform.Find("PlayerBody");
            if (playerBody != null) playerBody.GetComponent<MeshRenderer>().enabled = false;
            started = true;
            bool resuming = MigrationPositionPending() && global::SceneManager.Instance.activeAdditiveScene == global::SceneManager.DesertScene;
            if (resuming) {
                StartCoroutine(ResumeAfterMigration());
            } else {
                migrationPositionTime = float.NegativeInfinity;
                StartCoroutine(LoadDesertThenEnterBoss());
            }
            ShowMigrationPopup();
        } else {
            foreach (Transform child in transform) {
                if (child.name == "RenderedBody") child.gameObject.SetActive(false);
            }
        }
        if (!IsOwner && !IsServerInitialized) GetComponent<PlayerMovement>().enabled = false;

    }
    private IEnumerator WaitForDesert() {
        float waited = 0f;
        while (!global::SceneManager.Instance.TryGetActiveScene(global::SceneManager.DesertScene, out _) && waited < 15f) {
            simState.controllerEnabled = false;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        simState.controllerEnabled = true;
    }

    private IEnumerator ResumeAfterMigration() {
        if (!global::SceneManager.Instance.TryGetActiveScene(global::SceneManager.DesertScene, out _)) yield return WaitForDesert();
        ChangeScene(global::SceneManager.DesertScene, desertInfo);
        restoringMigration = true;
        StartCoroutine(FinishMigration());
    }

    private IEnumerator FinishMigration() {
        do yield return null; while (arrivalPending);
        restoringMigration = false;
        RestoreMigrationPosition();
    }

    private IEnumerator LoadDesertThenEnterBoss() {
        if (global::SceneManager.Instance.LoadScene(global::SceneManager.DesertScene)) yield return WaitForDesert();
        firstBossEntry = true;
        ChangeScene(serverInfo.scene, serverInfo);
    }

    private void CacheSpawnPositions()
    {
        spawnVectors.Clear();
        if (!global::SceneManager.Instance.InCombatScene) return;

        SceneReferenceContainer references = global::SceneManager.Instance.ActiveReferences;
        if (references == null || references.spawnContainer == null) {
            Debug.LogWarning($"could not cache spawn positions for '{simState.currDimension}'");
            return;
        }

        float heightOffset = simState.currDimension == "Desert" || simState.currDimension == "Ice" ? 0f : 5f;
        foreach (Transform s in references.spawnContainer.transform)
            spawnVectors.Add(s.position + Vector3.up * heightOffset);
    }
    public static bool getAvatarBool(NetworkObject avatar1) {
        return Local != null && avatar1 == Local.NetworkObject && Local.canTakeDamage;
    }

    private void UpdateVelocityEstimate() {
        Vector3 currentPosition = playerTransform.position;
        if (Time.deltaTime > 0f) velocityTransform = (currentPosition - lastPosition) / Time.deltaTime;
        lastPosition = currentPosition;
    }

    private void OnSceneLoadedAsOwner(Scene scene, LoadSceneMode mode) {
        if (!IsOwner || !global::SceneManager.Instance.IsShown(scene)) return;

        simState.controllerEnabled = true;

        simState.dashVector = Vector3.zero;
        simState.position = playerTransform.position;
        simState.lastGroundedHeight = transform.position.y;
        SceneLoadServer(simState.position);

        if (!global::SceneManager.Instance.CompleteTransfer(scene)) return;
        if (transferTimeout != null) StopCoroutine(transferTimeout);
        transferTimeout = null;
        ArriveInScene(scene);
    }

    [ServerRpc]
    private void SceneLoadServer(Vector3 position)
    {
        characterController.enabled = false;
        transform.position = position;
        characterController.enabled = simState.controllerEnabled;
        simState.dashVector = Vector3.zero;
        simState.position = position;
        simState.lastGroundedHeight = position.y;
    }

    private void ArriveInScene(Scene scene) {
        SceneReferenceContainer references = SceneReferenceContainer.For(scene);
        if (references == null) {
            Debug.LogError($"'{scene.name}' has no SceneReferenceContainer");
            return;
        }
        ResolveSceneReferences(references);
        ResolveHudReferences();
        if (serverController != null) {
            serverController.CacheMasks(references);
            serverController.CacheTextOutput(references);
        }
        bool inCombatScene = global::SceneManager.Instance.InCombatScene;
        if (borderInstance != null) borderInstance.gameObject.SetActive(inCombatScene);

        Transform destination;
        if (pendingArrival != null) {
            GameObject arrival = GetArrivalPortal(pendingArrival);
            destination = arrival != null ? arrival.transform : null;
        } else {
            destination = inCombatScene
                ? (portal4A != null ? portal4A.transform : null)
                : (firstBossEntry && bossArrival != null ? bossArrival : portal4B != null ? portal4B.transform : null);
        }

        bool firstSpawn = firstBossEntry && destination == bossArrival;
        if (!HandleTeleportation(destination, pendingDimension, destination == bossArrival ? 0f : 3f)) {
            StartCoroutine(ArriveWhenHostReady(scene));
            return;
        }
        pendingArrival = null;
        firstBossEntry = false;
        AddOwnerToScene(scene.name);
        SetMatchCondition(!inCombatScene);
        if (destination == bossArrival) FaceDirection(bossArrival.eulerAngles.y);
        if (firstSpawn) StartCoroutine(PlaySpawnTeleportAnimation());
        else if (SoundManager.Local != null) SoundManager.Local.PlayUi(SoundId.TeleportArrival);
    }

    private IEnumerator ArriveWhenHostReady(Scene scene) {
        arrivalPending = true;
        while (!hostScenesLoaded.Value) {
            simState.controllerEnabled = false;
            yield return null;
        }
        arrivalPending = false;
        ArriveInScene(scene);
    }

    private IEnumerator PlaySpawnTeleportAnimation() {
        int stableFrames = 0;
        float waited = 0f;
        while (stableFrames < 3 && waited < 5f) {
            yield return null;
            waited += Time.unscaledDeltaTime;
            stableFrames = Time.unscaledDeltaTime < 0.1f ? stableFrames + 1 : 0;
        }
        RetroDither.isTeleporting = true;
        HealthController.tpAnim = true;
        if (SoundManager.Local != null) SoundManager.Local.PlayUi(SoundId.TeleportArrival);
    }

    private GameObject GetArrivalPortal(string portalName) {
        switch (portalName) {
            case "portal1A": return portal1B;
            case "portal1B": return portal1A;
            case "portal2A": return portal2B;
            case "portal2B": return portal2A;
            case "portal3A": return portal3B;
            case "portal3B": return portal3A;
            default: return null;
        }
    }

    private void ResolveSceneReferences(SceneReferenceContainer references) {
        portal1A = references?.portal1B;
        portal1B = SceneReferenceContainer.Local.portal1A;
        portal2A = references?.portal2B;
        portal2B = SceneReferenceContainer.Local.portal2A;
        portal3A = references?.portal3B;
        portal3B = SceneReferenceContainer.Local.portal3A;
        portal4A = SceneReferenceContainer.Local.portal4A;
        portal4B = SceneReferenceContainer.Local.portal4B;
        GameObject arrival = references?.bossArrival;
        bossArrival = arrival != null ? arrival.transform : null;
        combatSceneLight = references?.sceneLight;
    }

    private void ResolveHudReferences() {
        if (dt == null) {
            dt = SceneReferenceContainer.Local.dashText;
            if (dt != null) dashTextColor = dt.color;
            displayedDashes = -1;
        }
        if (dashIcon == null) dashIcon = SceneReferenceContainer.Local.dashIcon;
    }

    private void FaceDirection(float yaw) {
        currentCameraRotationY = yaw;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private void OnDestroy() {
        global::SceneManager.SceneLoaded -= OnSceneLoadedAsOwner;
    }

    private bool restoringMigration;
    private static Vector3 migrationPosition;
    private static float migrationYaw;
    private static float migrationPositionTime = float.NegativeInfinity;

    private static bool MigrationPositionPending() {
        float now = Time.realtimeSinceStartup;
        return now - NetworkHudCanvases.LastMigrationTime <= DamageControl.MigrationRestoreWindow
            && now - migrationPositionTime <= DamageControl.MigrationRestoreWindow;
    }

    private void RestoreMigrationPosition() {
        float now = Time.realtimeSinceStartup;
        float savedAt = migrationPositionTime;
        migrationPositionTime = float.NegativeInfinity;
        if (now - NetworkHudCanvases.LastMigrationTime > DamageControl.MigrationRestoreWindow) return;
        if (now - savedAt > DamageControl.MigrationRestoreWindow) return;

        Vector3 target = migrationPosition;
        if (!LocalPhysics.Raycast(target + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 500f, GroundMask, QueryTriggerInteraction.Ignore)) return;
        if (hit.distance > 2f)
            target.y = hit.point.y - characterController.center.y + characterController.height * 0.5f + 0.1f;

        characterController.enabled = false;
        transform.position = target;
        FaceDirection(migrationYaw);
        characterController.enabled = simState.controllerEnabled;
        simState.position = transform.position;
        simState.lastGroundedHeight = transform.position.y;
        SetServerPosition(simState.position, simState.lastGroundedHeight);
        lastPosition = playerTransform.position;
    }

    private void ShowMigrationPopup() {
        if (!NetworkHudCanvases.ConsumeMigrationNotice(out bool hostChanged)) return;

        if (!hostChanged) MenuHandler.ShowPopup("Connection lost,\nreconnected to the host");
        else if (IsServerStarted) MenuHandler.ShowPopup("Host disconnected,\nyou are now the host");
        else MenuHandler.ShowPopup("Host disconnected,\nmoved to a new host");
    }

    public override void OnStopClient()
    {
        if (Local == this) {
            if (NetworkHudCanvases.InLobby) SaveSystem.CaptureSessionData();
            if (!dead && global::SceneManager.Instance.InCombatScene && simState.currDimension == "Desert") {
                migrationPosition = transform.position;
                migrationYaw = currentCameraRotationY;
                migrationPositionTime = Time.realtimeSinceStartup;
            } else {
                migrationPositionTime = float.NegativeInfinity;
            }
            healParticles.healing = false;
            Local = null;
            started = false;
        }
        global::SceneManager.SceneLoaded -= OnSceneLoadedAsOwner;
        base.OnStopClient();
        if (borderInstance != null) Destroy(borderInstance.gameObject);
        if (_borderMaterials != null) {
            for (int i = 0; i < _borderMaterials.Length; i++)
                if (_borderMaterials[i] != null) Destroy(_borderMaterials[i]);
            _borderMaterials = null;
        }
    }
    
    private const float GroundProbeInset = 0.01f;
    private const float EdgeProbeInset = 0.02f;
    private const float EdgeProbeHeight = 0.05f;

    public (bool isGrounded, Vector3 floorNormal) isGround() {
        float castDist = characterController.height/4 + 0.025f + GroundProbeInset;
        Vector3 origin = transform.position;
        float radius = characterController.radius + characterController.skinWidth - GroundProbeInset;

        RaycastHit[] hits = _groundHits;
        int hitTotal = LocalPhysics.SphereCast(origin, radius, Vector3.down, hits, castDist, GroundMask, QueryTriggerInteraction.Ignore);
        RaycastHit lowestHit = default;
        bool found = false;
        for (int i = 0; i < hitTotal; i++)
        {
            if (hits[i].distance <= 0f) continue;
            if (!found || hits[i].point.y < lowestHit.point.y)
            {
                lowestHit = hits[i];
                found = true;
            }
        }
        if (found) {
            floorNormal = lowestHit.normal;
            floorCollider = lowestHit.collider;
            if (Vector3.Angle(Vector3.up, floorNormal) <= characterController.slopeLimit) return (true, floorNormal);

            Vector3 inward = -Vector3.ProjectOnPlane(floorNormal, Vector3.up);
            if (inward.sqrMagnitude < 1e-6f) return (false, floorNormal);
            Vector3 probeOrigin = lowestHit.point + inward.normalized * EdgeProbeInset + Vector3.up * EdgeProbeHeight;
            if (LocalPhysics.Raycast(probeOrigin, Vector3.down, out RaycastHit edgeHit, EdgeProbeHeight * 2f, GroundMask, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(Vector3.up, edgeHit.normal) <= characterController.slopeLimit) {
                floorNormal = edgeHit.normal;
                floorCollider = edgeHit.collider;
                return (true, floorNormal);
            }
            return (false, floorNormal);
        }
        floorNormal = Vector3.up;
        floorCollider = null;
        return (false, floorNormal);
    }

    private void OnDrawGizmos()
    {
        if (characterController == null) return;
        Vector3 origin = transform.position + Vector3.down * (characterController.height/4 + GroundProbeInset);
        float radius = characterController.radius + characterController.skinWidth - GroundProbeInset;
        Gizmos.color = Color.red;
        Vector3 pos = origin;
        Gizmos.DrawWireSphere(origin, radius);
    }

    private bool CanJump() { return isGrounded; }

    private void Update() {
        if (ServerController.serverAnimationPlaying || !started
            || (PlayerMovement.Local == null || PlayerMovement.Local.Upgrades == null) || Shooting.Local == null || StaminaController.Local == null) {
            lastPosition = playerTransform.position;
            velocityTransform = Vector3.zero;
            return;
        }
        CacheInputs();

        CheckIfStuckAndMoveUp();
        bool dashDisabled = !canDash.Value;
        if (dt != null && (dashes != displayedDashes || dashDisabled != displayedDashDisabled)) {
            displayedDashes = dashes;
            displayedDashDisabled = dashDisabled;
            dt.text = dashDisabled ? "X" : dashes.ToString();
            dt.color = dashDisabled ? Color.red : dashTextColor;
        }

        if (usernameRenderer != null) usernameRenderer.enabled = false;
        HandleCameraRotation();

        UpdateVelocityEstimate();
        SetAimRotSpeed();
        BorderWarning();
        UpdateDynamicFOV();
    }

    private float GetBaseSpeed(MoveInput input, ServerOutput state)
    {
        if (input.Aim && state.isGrounded) return 2.5f;
        if (state.isSprinting && state.isGrounded) return 12.0f;
        if (state.isSprinting && state.fastAir) return 10.0f;
        if (!state.isGrounded) return 7.5f;
        return 8.5f;
    }

    private float SetTargetSpeed(MoveInput input, ServerOutput state) => GetBaseSpeed(input, state) * input.SpeedMultiplier;
   public struct ServerOutput : IReconcileData {
        public Vector3 position;
        public Vector3 movement;
        public float verticalVelocity;
        public Vector3 slideMovement;
        public Vector3 dashVector;
        public Vector3 shotBoost;
        public bool jumpedLast;
        public bool fastAir;
        public bool isSprinting;
        public bool isHealing;
        public bool groundedPrev;
        public bool isGrounded;
        public bool onIce;
        public bool onSand;
        public Vector3 floorNormal;
        public bool sprintingPrev;
        public bool sprintInputPrev;
        public bool launch;
        public bool dead;
        public bool controllerEnabled;
        public float lastGroundedHeight;
        public float jumpBufferTimer;
        public int dashNum;
        public float timeToNextDash;
        public Vector3 dashStartVector;
        public float dashElapsed;
        public float stamina;
        public bool canSprint;
        public float stepOffset;
        public float groundAcceleration;
        public float groundDeceleration;
        public float friction;
        public string currDimension;
        public bool teleporting;

        private uint _tick;

        public ServerOutput(Vector3 position, Vector3 movement, float verticalVelocity, Vector3 slideMovement, Vector3 dashVector, Vector3 shotBoost,
            bool jumpedLast, bool fastAir, bool isSprinting, bool isHealing, float jumpBufferTimer, int dashNum, float stamina, float stepOffset, string currDimension, bool teleporting) {
            this = default;
            this.currDimension = currDimension;
            this.position = position;
            this.movement = movement;
            this.verticalVelocity = verticalVelocity;
            this.slideMovement = slideMovement;
            this.dashVector = dashVector;
            this.shotBoost = shotBoost;
            this.jumpedLast = jumpedLast;
            this.fastAir = fastAir;
            this.isSprinting = isSprinting;
            this.isHealing = isHealing;
            this.jumpBufferTimer = jumpBufferTimer;
            this.dashNum = dashNum;
            this.stamina = stamina;
            this.stepOffset = stepOffset;
            this.teleporting = teleporting;
            _tick = 0;
        }

        public void Dispose() { }
        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
    }

    public struct MoveInput : IReplicateData {
        public float Horizontal;
        public float Vertical;
        public bool Space;
        public bool Sprint;
        public bool Aim;
        public bool Heal;
        public bool Respawn;
        public Vector3 RespawnPosition;
        public float Yaw;
        public float Pitch;
        public float SpeedMultiplier;
        public float JumpMultiplier;
        public float DashForceMultiplier;
        public float DashRegenMultiplier;
        public float StaminaRegenMultiplier;
        public bool CanSprint;
        public bool Frozen;

        private uint _tick;

        public MoveInput(float horizontal, float vertical, bool space, bool sprint, bool aim, bool heal, bool respawn, float yaw, float pitch) {
            this = default;
            Pitch = pitch;
            Horizontal = horizontal;
            Vertical = vertical;
            Space = space;
            Sprint = sprint;
            Aim = aim;
            Heal = heal;
            Respawn = respawn;
            Yaw = yaw;
            _tick = 0;
        }

        public void Dispose() { }
        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
    }

    private void ApplyServerUpgrades(ref MoveInput input)
    {
        if (Upgrades == null) return;
        input.SpeedMultiplier = Upgrades.speedMultiplier.Value;
        input.JumpMultiplier = Upgrades.jumpMultiplier.Value;
        input.DashForceMultiplier = Upgrades.dashForceMultiplier.Value;
        input.DashRegenMultiplier = Upgrades.dashRegenMultiplier.Value;
        input.StaminaRegenMultiplier = Upgrades.staminaRegenMultiplier.Value;
    }

    private ServerOutput MovementLoop(MoveInput input, ReplicateState state)
    {
        if (IsServerStarted) ApplyServerUpgrades(ref input);
        ServerOutput result = simState;

        var respawnCheck = CheckRespawn(input, result, state);
        if (respawnCheck.respawned) return respawnCheck.newSimState;

        if (input.Frozen) {
            result.movement = Vector3.zero;
            result.dashVector = Vector3.zero;
            result.shotBoost = Vector3.zero;
            result.jumpBufferTimer = 0f;
            result.verticalVelocity = Mathf.Min(result.verticalVelocity, 0f);
        }

        result.position = transform.position;
        result.groundedPrev = result.isGrounded;
        result.sprintingPrev = result.isSprinting;
        result.onIce = false;
        result.onSand = false;


        var groundedPair = isGround();
        result.isGrounded = groundedPair.Item1;
        result.floorNormal = groundedPair.Item2;
        onSlope = result.isGrounded && Vector3.Angle(Vector3.up, result.floorNormal) > 1f;

        if (input.Space) result.jumpBufferTimer = jumpBufferTime;
        else result.jumpBufferTimer = Mathf.Max(result.jumpBufferTimer - SimDelta, 0f);

        wishDir = ComputeWishDir(input, result);
        SetExtraneousStates(input, ref result);
        LandSoundCheck(result);
        if (result.currDimension == "Ice") setFrictionIce(ref result);
        else ApplyDimensionPhysics(desertInfo, ref result); 
        UpdateMovementVector(input, ref result);
        KeyEvents(input, ref result);
        GetJumpAndGravityVector(input, ref result);
        HandleLaunch(ref result);
        HandleDashing(input, ref result);
        HandleDashRegen(input, ref result);
        HandleShotBoost(ref result);
        ManageSprintState(input, ref result);
        sc.UpdateStamina(input, ref result, SimDelta, IsOwner);
        characterController.enabled = result.controllerEnabled;
        characterController.stepOffset = result.stepOffset;
        simState = result;
        if (result.controllerEnabled) {
            characterController.Move((result.movement + result.slideMovement + Vector3.up * result.verticalVelocity + input.DashForceMultiplier * result.dashVector - result.shotBoost) * SimDelta);
            isGrounded = simState.isGrounded;
            groundedPrev = simState.groundedPrev;
            fastAir = simState.fastAir;
            isSprinting = simState.isSprinting;
            movement = simState.movement;
            slideMovement = simState.slideMovement;
            jumpedLast = simState.jumpedLast;
            jumpBufferTimer = simState.jumpBufferTimer;
            dashVector = simState.dashVector;
            lastGroundedHeight = simState.lastGroundedHeight;
            currDimension = simState.currDimension;
            shotBoost = simState.shotBoost;
        }
        return simState;
    }

    private static Vector3 ComputeWishDir(MoveInput input, ServerOutput result)
    {
        Vector3 inputDirection = new Vector3(input.Horizontal, 0, input.Vertical);
        Quaternion yawRotation = Quaternion.Euler(0f, input.Yaw, 0f);
        Vector3 moveDirection = yawRotation * inputDirection;
        return moveDirection.sqrMagnitude > 1e-6f ? moveDirection.normalized : new Vector3(result.movement.x, 0f, result.movement.z).normalized;
    }

    private void UpdateMovementVector(MoveInput input, ref ServerOutput result)
    {
        if (Vector3.Angle(Vector3.up, result.floorNormal) > characterController.slopeLimit)
        {
            Vector3 targetSlide = Vector3.ProjectOnPlane(Vector3.down, result.floorNormal).normalized * slideSpeed;
            result.slideMovement = Vector3.MoveTowards(result.slideMovement, targetSlide, SimDelta * slideAcceleration);

            Vector3 intoFloor = Vector3.Project(result.movement, result.floorNormal);
            Vector3 alongFloor = result.movement - intoFloor;
            if (Vector3.Dot(result.movement, result.floorNormal) < 0f) result.movement = alongFloor;
        }
        else
        {
            result.slideMovement = Vector3.zero;
        }
        
        Vector3 inputDirection = new Vector3(input.Horizontal, 0, input.Vertical);
        if (inputDirection.magnitude > 1f) inputDirection.Normalize();

        Quaternion yawRotation = Quaternion.Euler(0f, input.Yaw, 0f);
        Vector3 forward = yawRotation * Vector3.forward;
        Vector3 right = yawRotation * Vector3.right;

        Vector3 moveDirection = forward * inputDirection.z + right * inputDirection.x;
        if (result.isGrounded) {
            moveDirection = Vector3.ProjectOnPlane(moveDirection, result.floorNormal);
        } else {
            moveDirection.y = 0f;
        }
        moveDirection = moveDirection.magnitude > 1e-6f ? moveDirection.normalized : Vector3.zero;

        float targetSpeed = SetTargetSpeed(input, result);
        Vector3 targetMovement = moveDirection * targetSpeed;
        Vector3 targetHorizontal = new Vector3(targetMovement.x, 0f, targetMovement.z);
        Vector3 movementHorizontal = new Vector3(result.movement.x, 0f, result.movement.z);
        float accelFactor;
        if (targetHorizontal.sqrMagnitude < 0.0001f)
        {
            if (result.isGrounded) accelFactor = result.friction;
            else accelFactor = airDeceleration;
        } else if (Vector3.Dot(targetHorizontal, movementHorizontal) < 0f)
        {
            if (result.isGrounded) accelFactor = result.groundDeceleration;
            else accelFactor = airDeceleration;
        } else
        {
            if (result.isGrounded) accelFactor = result.groundAcceleration;
            else accelFactor = airAcceleration;
        }
        result.movement = Vector3.MoveTowards(result.movement, targetMovement, SimDelta * accelFactor);
        if (IsOwner) percentAccelerated = Mathf.Clamp01(new Vector3(result.movement.x, 0, result.movement.z).magnitude / (targetSpeed * 0.8f));
    }

    private void LandSoundCheck(ServerOutput result) {
        if (!IsOwner || _simReplaying) return;
        if (!result.isGrounded) {
            airTime += SimDelta;
            return;
        }
        if (airTime >= MinLandSoundAirTime && !dead && SoundManager.Local != null)
            SoundManager.Local.PlayLand(transform.position, result.onSand, result.onIce);
        airTime = 0f;
    }

    private void GetJumpAndGravityVector(MoveInput input, ref ServerOutput result) {
        //if (input.Space) serverController.TryFeed();
        float newVelocityY;
        if (result.jumpBufferTimer > 0f && result.isGrounded && canJump.Value) {
            result.jumpBufferTimer = 0f;
            if (IsOwner && !_simReplaying && SoundManager.Local != null)
                SoundManager.Local.PlayJump(transform.position, result.onSand, result.onIce);

            float slopeCarry = result.movement.y > 0f ? result.movement.y / 1.5f : result.movement.y / 6f;
            if (simState.currDimension == "Maze")
                newVelocityY = Mathf.Clamp(slopeCarry + jumpForce, 0, Mathf.Infinity);
            else if (simState.currDimension == "Space")
                newVelocityY = Mathf.Clamp(slopeCarry + 1.5f * jumpForce * input.JumpMultiplier, 0, Mathf.Infinity);
            else
                newVelocityY = Mathf.Clamp(slopeCarry + jumpForce * input.JumpMultiplier, 0, Mathf.Infinity);
            result.verticalVelocity = newVelocityY;
            result.movement.y = 0f;
            result.jumpedLast = true;
            resetPrev = false;
            if (result.isSprinting) result.fastAir = true;
        }
        bool onSteepSlope = Vector3.Angle(result.floorNormal, Vector3.up) > characterController.slopeLimit;
        float groundingForce = 0;
        if (((result.isGrounded && !result.jumpedLast) || onSteepSlope) && result.verticalVelocity <= 0f) {
            newVelocityY = -2;
        } else {
            if (result.groundedPrev && result.verticalVelocity <= 0 && !characterController.isGrounded && !result.jumpedLast) groundingForce = SetTargetSpeed(input, result) * Mathf.Tan(characterController.slopeLimit * Mathf.Deg2Rad);
            newVelocityY = Mathf.Max(result.verticalVelocity - gravity.Value * SimDelta, -50f);
        }

        result.verticalVelocity = newVelocityY + groundingForce * SimDelta;
    }

    private void HandleCameraRotation() {
        if (dead || Cursor.lockState != CursorLockMode.Locked) {
            rotationX = 0f;
            rotationY = 0f;
            return;
        }
        float mouseX = Input.GetAxisRaw("Mouse X");
        float mouseY = Input.GetAxisRaw("Mouse Y");
        rotationX = -(mouseY * rotationSpeed);
        rotationY = mouseX * rotationSpeed;

        currentCameraRotationX += rotationX;
        currentCameraRotationX = Mathf.Clamp(currentCameraRotationX, -maxLookUpAngle, maxLookDownAngle);
        currentCameraRotationY += rotationY;
        transform.localEulerAngles = new Vector3(0.0f, currentCameraRotationY, 0.0f);
    }

    private void SetExtraneousStates(MoveInput input, ref ServerOutput result) {
        RaycastHit hit;
        if (result.isGrounded) {
            result.stepOffset = (simState.currDimension != "Maze" && simState.currDimension != "Ice") ? 0.55f : 0f;
            if (simState.currDimension == "Desert") {
                Vector3 p1 = result.position + Vector3.up * 0.5f;
                Vector3 p2 = result.position + Vector3.down * 0.5f;
                int capsuleHitCount = LocalPhysics.CapsuleCast(p1, p2, 0.55f, wishDir, _capsuleHits, 0.5f, DefaultMask);

                _hitNames.Clear();
                bool noStep = false;
                for (int chi = 0; chi < capsuleHitCount; chi++) {
                    RaycastHit collision = _capsuleHits[chi];
                    string hitName = collision.transform.gameObject.name;
                    _hitNames.Add(hitName);
                    if (hitName.Contains("Tree")) {
                        noStep = true;
                    } else if (hitName.Contains("Building")) {
                        int outVal = 0;
                        if (hitName.Length > 9) int.TryParse(hitName.Substring(9, 1), out outVal);
                        if ((outVal < 5 && outVal > 0) || outVal == 8) noStep = true;
                    } else if (hitName.Contains("MarketplaceTop")) {
                        noStep = true;
                    }
                }
                if (_hitNames.Contains("Sand") && noStep) result.stepOffset = 0;
                result.onSand = floorCollider != null && floorCollider.name.StartsWith("Sand");
            } else if (simState.currDimension == "Ice") {
                bool onBuild = floorCollider != null
                    && (floorCollider.CompareTag("Ramp") || floorCollider.CompareTag("Floor") || floorCollider.CompareTag("Wall"));
                result.onIce = !onBuild;
                result.stepOffset = result.onIce ? 0f : 0.55f;
            } else if (simState.currDimension == "Server" && onScreenPlatform)
            {
                if (IsOwner) {
                    if (LocalPhysics.Raycast(transform.position, Vector3.down, out hit, 3f))
                    {
                        onScreenPlatform = IsOnScreenPlatform(hit.transform.gameObject.name, hit.normal);
                    }
                }
            }
        } else {
            result.stepOffset = 0f;
            pendingLanding = true;
            if (result.groundedPrev) {
                result.lastGroundedHeight = result.position.y;
            }
            if (IsOwner) onScreenPlatform = false;
        }
        if (!canTakeDamage && invulnerableRoutine == null) invulnerableRoutine = StartCoroutine(Invulnerable());
        if (IsOwner) CameraZoom.moving = (Mathf.Abs(input.Horizontal) > 0.01f || Mathf.Abs(input.Vertical) > 0.01f);
    }

    private void HandleDashing(MoveInput input, ref ServerOutput result) {
        if (input.Space && canDash.Value && result.dashNum > 0 && !result.isGrounded) {
            HealthController.noFDAnim = true;
            if (IsOwner && !_simReplaying && SoundManager.Local != null)
                SoundManager.Local.Play(SoundId.Dash, transform.position);
            result.dashNum--;
            Vector3 lookForward = Quaternion.Euler(input.Pitch, input.Yaw, 0f) * Vector3.forward;
            result.dashVector = Vector3.Project(result.dashVector, lookForward * dashForce)
                         + (lookForward * dashForce);
            result.verticalVelocity = 0;
            result.jumpedLast = true;
            result.jumpBufferTimer = 0f;
            dashFOV = Mathf.Max(dashFOV, 20f);
            result.lastGroundedHeight = -30;
            result.dashStartVector = result.dashVector;
            result.dashElapsed = 0f;
        } else {
            dashFOV = Mathf.Lerp(dashFOV, 0f, Time.deltaTime * 5f);
            DecayDash(input, ref result);
        }
    }

    private void DecayDash(MoveInput input, ref ServerOutput result) {
        if (result.dashVector == Vector3.zero) return;
        float duration = 2f * (1 + (input.DashForceMultiplier - 1) * 0.5f);
        result.dashElapsed += SimDelta;
        if (result.dashElapsed >= duration || result.isGrounded) {
            result.dashVector = Vector3.zero;
            return;
        }
        result.dashVector = Vector3.Lerp(result.dashStartVector, Vector3.zero, result.dashElapsed / duration);
    }

    private void HandleLaunch(ref ServerOutput result)
    {
        if (result.launch) {
            result.launch = false;
            if (IsOwner && !_simReplaying && SoundManager.Local != null)
                SoundManager.Local.Play(SoundId.Dash, transform.position);
            result.verticalVelocity = launchForce;
            result.jumpedLast = true;
            resetPrev = false;
            HealthController.noFDAnim = true;
        }
    }
    private void KeyEvents(MoveInput input, ref ServerOutput result)
    {


        if (IsOwner && input.Heal && !Shooting.Local.reloading && !CameraZoom.moving && !Shaker.shooting
            && result.isGrounded && !result.isHealing && DamageControl.Local != null && DamageControl.Local.health.Value < 180.0f)
            StartCoroutine(stationaryHealing());

        if (input.Sprint && result.isGrounded && result.canSprint && !input.Aim) {
            result.isSprinting = true;
        } else {
            if (!result.fastAir) result.isSprinting = false;
        }

        if (!input.Sprint && result.sprintInputPrev && !input.Aim) {
            result.isSprinting = false;
            result.fastAir = false;
        }
        result.sprintInputPrev = input.Sprint;
        
        if (Input.GetKeyUp(KeyCode.Escape)) {
            Cursor.lockState = CursorLockMode.None;
            Shooting.lockCursor = false;
        }
    }

    private void ManageSprintState(MoveInput input, ref ServerOutput result) {
        if (!input.CanSprint) result.fastAir = false;

        if (result.sprintingPrev && result.groundedPrev && !result.isGrounded) {
            result.fastAir = true;
            result.isSprinting = true;
        }
    }

    private void HandleShotBoost(ref ServerOutput result) {
        if (!boostOnGunshot.Value) {
            result.shotBoost = Vector3.zero;
            return;
        }
        result.shotBoost *= Mathf.Exp(-shotBoostDecay * SimDelta);
    }

    public void ApplyShotBoost(Shooting.currGun gun, Vector3 aimDirection) {
        if (!boostOnGunshot.Value) return;
        Vector3 flatAim = new Vector3(aimDirection.x, 0f, aimDirection.z);
        if (flatAim.sqrMagnitude < 1e-4f) return;

        float strength;
        switch (gun) {
            case Shooting.currGun.Shotgun: strength = shotgunBoost; break;
            case Shooting.currGun.Sniper: strength = sniperBoost; break;
            default: strength = arBoost; break;
        }
        simState.shotBoost = Vector3.ClampMagnitude(simState.shotBoost + flatAim.normalized * strength, maxShotBoost);
        SetServerShotBoost(simState.shotBoost);
    }

    public float BaseFOV => baseFOV;

    public void SnapToBaseFOV() {
        velocityFOVBoost = 0f;
        currentSprintFOV = 0f;
        currentFOV = baseFOV;
    }

    private void UpdateDynamicFOV() {
        float horizontalSpeed = new Vector3(velocityTransform.x, 0, velocityTransform.z).magnitude;
        velocityFOVBoost = Mathf.Lerp(velocityFOVBoost, isTeleporting ? 0f : (horizontalSpeed / 15f) * speedFOVBoost, Time.deltaTime * 5f);

        bool sprintingAndMoving = isSprinting && movement.magnitude > 0.1f && !isAiming;
        float sprintFOVTarget = sprintingAndMoving ? sprintFOVBoost : 0f;
        currentSprintFOV = Mathf.Lerp(currentSprintFOV, sprintFOVTarget, Time.deltaTime * 8f);
        float aimOffset = CameraZoom.aimZoomOffset;

        targetFOV = isAiming
            ? baseFOV + aimOffset + Mathf.Min(dashFOV, maxFOVBoost)
            : baseFOV + Mathf.Min(velocityFOVBoost + currentSprintFOV + dashFOV, maxFOVBoost) + aimOffset;

        currentFOV = Mathf.Lerp(currentFOV, targetFOV, Time.deltaTime * 8f);
        if (playerCamera != null) playerCamera.fieldOfView = currentFOV + Shaker.FOVModRef;
    }

    private void SetAimRotSpeed()
    {
        if (Input.GetMouseButton(1) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) {
            isAiming = true;
            rotationSpeed = SettingsController.rs * (1.5f / 4.0f);
        } else {
            rotationSpeed = SettingsController.rs;
            isAiming = false;
        }
    }
    private void HandleDashRegen(MoveInput input, ref ServerOutput result) {
        if (result.dashNum >= 3) {
            result.timeToNextDash = DashRegenTime;
            return;
        }
        result.timeToNextDash -= SimDelta * input.DashRegenMultiplier * dashReloadModifier.Value;
        if (result.timeToNextDash <= 0f) {
            result.dashNum++;
            result.timeToNextDash = DashRegenTime;
        }
        if (IsOwner && dashIcon != null) {
            float fill = result.dashNum >= 3 ? 1f : 1f - result.timeToNextDash / DashRegenTime;
            dashIcon.sizeDelta = new Vector2(75, fill * 72);
        }
    }

    void OnControllerColliderHit(ControllerColliderHit hit) {
        if (!IsOwner) return;
        
        string hitTag = hit.gameObject.tag;
        if (simState.isGrounded) {
            if (pendingLanding) {
                pendingLanding = false;
                HandleFallDamage(hitTag);
            }
            if (simState.jumpedLast || simState.fastAir) {
                simState.jumpedLast = false;
                simState.fastAir = false;
                SetServerLanded();
            }
            resetPrev = false;
        }

        onScreenPlatform = IsOnScreenPlatform(hit.gameObject.name, hit.normal);
        VelocityResetCheck(hit.normal);
        if (hit.gameObject.CompareTag("Launchpad") && !simState.launch) {
            simState.launch = true;
            SetServerLaunch(true);
        }
        TeleportationCheck(hit.gameObject);
    }

    bool IsOnScreenPlatform(string colliderName, Vector3 hitNormal)
    {
        if (colliderName != "ScreenPlatform") return false;
        if (Vector3.Dot(hitNormal, Vector3.up) < 0.95f) return false;
        return true;
    }

    [ServerRpc]
    private void SetTeleporting(bool teleporting) => simState.teleporting = teleporting;  
    private void TeleportationCheck(GameObject hitObject) {      
        if (CanTeleport && (ServerController.Local.serverIntroDone || SaveSystem.testingLocal)) {
            if (hitObject == portal1A) ChangeScene(desertInfo.scene, desertInfo, "portal1A");
            else if (hitObject == portal1B) ChangeScene(mazeInfo.scene, mazeInfo, "portal1B");
            else if (hitObject == portal2A) ChangeScene(desertInfo.scene, desertInfo, "portal2A");
            else if (hitObject == portal2B) ChangeScene(spaceInfo.scene, spaceInfo, "portal2B");
            else if (hitObject == portal3A) ChangeScene(desertInfo.scene, desertInfo, "portal3A");
            else if (hitObject == portal3B) ChangeScene(iceInfo.scene, iceInfo, "portal3B");
            else if (hitObject == portal4A) ChangeScene(serverInfo.scene, serverInfo);
            else if (hitObject == portal4B) ChangeScene(desertInfo.scene, desertInfo);
        }
    }

    private void ChangeScene(string name, DimensionInfo target, string arrival = null) {
        if (!IsOwner) return;
        global::SceneManager sceneManager = global::SceneManager.Instance;
        transferring = true;
        pendingDimension = target;
        pendingArrival = arrival;
        sceneManager.BeginTransfer(name);
        if (sceneManager.Hosting) sceneManager.LoadScene(name);

        if (sceneManager.TryGetActiveScene(name, out Scene loaded)) {
            PlayDepartureSound();
            if (sceneManager.Hosting) StartCoroutine(ArriveNextFrame(loaded));
            else OnSceneLoadedAsOwner(loaded, LoadSceneMode.Additive);
            return;
        }
        if (!sceneManager.LoadScene(name)) {
            sceneManager.Reset();
            pendingArrival = null;
            transferring = false;
            return;
        }

        PlayDepartureSound();
        RetroDither.isTeleporting = true;
        simState.controllerEnabled = false;
        transferTimeout = StartCoroutine(sceneManager.TransferTimeout(name, () => {
            pendingArrival = null;
            transferring = false;
            simState.controllerEnabled = true;
        }));
    }

    private IEnumerator ArriveNextFrame(Scene scene) {
        arrivalPending = true;
        simState.controllerEnabled = false;
        yield return null;
        arrivalPending = false;
        OnSceneLoadedAsOwner(scene, LoadSceneMode.Additive);
    }
  
    private void PlayDepartureSound() {
        if (SoundManager.Local != null) SoundManager.Local.PlayUi(SoundId.TeleportDeparture);
    }

    private void VelocityResetCheck(Vector3 hitNormal) {
        if (simState.dashVector != Vector3.zero && Vector3.Angle(simState.dashVector, hitNormal) > 90f) { //check to reset dash if hit wall
            simState.dashVector = Vector3.zero;
            SetServerDashVector(Vector3.zero);
        }
        if (Vector3.Dot(simState.shotBoost, hitNormal) > 0f && Vector3.Angle(hitNormal, Vector3.up) > characterController.slopeLimit) {
            Vector3 projected = Vector3.ProjectOnPlane(simState.shotBoost, hitNormal);
            projected.y = 0f;
            simState.shotBoost = projected;
            SetServerShotBoost(projected);
        }
        if  (simState.verticalVelocity > 0f && Vector3.Angle(hitNormal, Vector3.down) < characterController.slopeLimit) { //check to reset vertical velocity if hit ceiling
            simState.verticalVelocity = 0f;
            SetServerVertVelo(0);
        }

    }

    private void HandleFallDamage(string hitTag)
    {
        if (hitTag == "Launchpad" || hitTag == "Portal") return;
        float heightChange = simState.lastGroundedHeight - transform.position.y - 8;
        if (heightChange > 0) {
            float shakeMagnitude = Mathf.Min(heightChange / 20f, 1f);
            StartCoroutine(ApplyLandingShake(shakeMagnitude));

            int fallDamage = ((int)(heightChange / 4)) * 12;
            if (fallDamage > 0 && DamageControl.Local != null) DamageControl.Local.ServerApplyFallDamage(fallDamage);
        }
    }
    private void setFrictionIce(ref ServerOutput result) {
        result.groundAcceleration = result.onIce ? iceInfo.accel : desertInfo.accel;
        result.groundDeceleration = result.onIce ? iceInfo.decel : desertInfo.decel;
        result.friction = result.onIce ? iceInfo.fric : desertInfo.fric;
        if (result.isGrounded) result.stepOffset = result.onIce ? 0f : 0.55f;
    }

    private void BorderWarning() {
        if (_borderMaterials == null) return;
        if (!global::SceneManager.Instance.InCombatScene) return;
        float horizontalDistanceFromOrigin;
        float absX = Mathf.Abs(transform.position.x) - 60; //60 = x size of bounds
        float absZ = Mathf.Abs(transform.position.z) - 90; //90 = z size of bounds

        float yDistanceFromOrigin = transform.position.y;
        if (simState.currDimension == "Space") {
            absX = Mathf.Abs(transform.position.x) - 55;
            absZ = Mathf.Abs(transform.position.z - 2000) - 55;//2000 = z pos of void container
        } else if (simState.currDimension == "Ice") {
            absX = Mathf.Abs(transform.position.x + 2500) - 55;
            absZ = Mathf.Abs(transform.position.z) - 55;
        }
        
        horizontalDistanceFromOrigin = Mathf.Max(absX, absZ);

        if (simState.currDimension == "Desert") {
            newAlpha = horizontalDistanceFromOrigin > 0f ? (horizontalDistanceFromOrigin / 20f) * 255f : 0f;
            newAlpha1 = yDistanceFromOrigin > 55f ? ((yDistanceFromOrigin - 55f) / 20f) * 255f : 0f;
        } else if (simState.currDimension == "Space") {
            newAlpha = horizontalDistanceFromOrigin > 0f ? (horizontalDistanceFromOrigin / 20f) * 255f : 0f;
            newAlpha1 = Mathf.Abs(yDistanceFromOrigin) > 50f ? ((Mathf.Abs(yDistanceFromOrigin) - 50f) / 20f) * 255f : 0f;
        } else if (simState.currDimension == "Ice") {
            newAlpha = horizontalDistanceFromOrigin > 0f ? (horizontalDistanceFromOrigin / 20f) * 255f : 0f;
            newAlpha1 = yDistanceFromOrigin > 55f ? ((yDistanceFromOrigin - 55f) / 20f) * 255f : 0f;
        } else {
            newAlpha = 0f;
            newAlpha1 = 0f;
        }

        float alphaToUse = Mathf.Clamp(Mathf.Max(newAlpha, newAlpha1), 0, 30f);
        Color borderColor = new Color(1f, 0f, 0f, alphaToUse / 255f);
        for (int i = 0; i < _borderMaterials.Length; i++)
            _borderMaterials[i].color = borderColor;
    }

    [ServerRpc]
    private void ServerSetDead() {
        simState.dead = true;
        simState.controllerEnabled = false;
    }

    public void Die() {
        if (!IsOwner || dead) return;
        if (SoundManager.Local != null) SoundManager.Local.PlayUi(SoundId.Death);
        simState.controllerEnabled = false;
        simState.dead = true;
        ServerSetDead();
        if (DamageControl.Local != null) DamageControl.Local.ServerKillSelf();
        Instantiate(respawnScreen);
        Cursor.lockState = CursorLockMode.None;
        Shooting.lockCursor = false;
        transform.position = new Vector3(0, -30, 0);
    }

    public void EnterDataCenter() => Die();
    private bool RespawnAtBossArrival => !global::SceneManager.Instance.InCombatScene && bossArrival != null;

    private Vector3 ChooseRespawnPosition() {
        if (RespawnAtBossArrival) return bossArrival.position;
        if (spawnVectors.Count > 0) return spawnVectors[Random.Range(0, spawnVectors.Count)];
        Debug.LogWarning("no spawn points found");
        return spawn;
    }

    public void Respawn(Vector3 position, bool applyEffects) {
        characterController.enabled = false;
        transform.position = position;
        characterController.enabled = true;

        if (!applyEffects) return;

        float spawnYaw = RespawnAtBossArrival
            ? bossArrival.eulerAngles.y
            : Quaternion.LookRotation(new Vector3(17f - 13.94f, -9f, -27f + 3.89f) - position).eulerAngles.y;

        if (DamageControl.Local != null) DamageControl.Local.ServerRespawn();
        canTakeDamage = false;
        if (invulnerableRoutine != null) {
            StopCoroutine(invulnerableRoutine);
            invulnerableRoutine = null;
        }
        if (localShooting != null) localShooting.reloadNum = 30;
        GunThingAnim.movingState = false;
        transform.localEulerAngles = Vector3.zero;
        if (dashRoutine != null) {
            StopCoroutine(dashRoutine);
            dashRoutine = null;
        }
        dashFOV = 0f;
        pendingLanding = false;
        airTime = 0f;
        currentCameraRotationX = 0f;
        FaceDirection(spawnYaw);

        if (localShooting != null) localShooting.canShoot = true;

        lastPosition = playerTransform.position;
        velocityTransform = Vector3.zero;
        velocityFOVBoost = 0f;

        foreach (var obj in GameObject.FindGameObjectsWithTag("Respawn"))
            Destroy(obj);
        Cursor.lockState = CursorLockMode.Locked;
    }

    [ObserversRpc]
    public void killHealSync(NetworkObject shooter) {
        if (Local == null || Local.NetworkObject != shooter) return;

        if (Local.killCount == 0 && Local.serverController != null)
            Local.StartCoroutine(Local.serverController.StartFirstKillScene());

        Local.killCount++;
        if (SoundManager.Local != null) SoundManager.Local.PlayUi(SoundId.Kill);
        HealthController.healAnim = true;
        SaveSystem.SavePlayerData();
    }

    IEnumerator Invulnerable() {
        yield return new WaitForSeconds(0.1f);
        while (!isGrounded) yield return null;
        canTakeDamage = true;
        invulnerableRoutine = null;
        if (DamageControl.Local != null) DamageControl.Local.ServerEndSpawnProtection();
    }

    private bool HandleTeleportation(Transform destination, DimensionInfo target, float heightOffset = 3f) {
        if (!hostScenesLoaded.Value) return false;
        Vector3 departure = transform.position;
        string departureDimension = simState.currDimension;
        characterController.enabled = false;
        if (global::SceneManager.Instance.InCombatScene && combatSceneLight != null)
            combatSceneLight.transform.localScale = (target.name == "Desert") ? Vector3.one * 150f : Vector3.zero;
        teleportReadyTime = Time.time + 2f + DamageControl.TeleportProtectionTime;
        transferring = false;
        RetroDither.isTeleporting = true;
        if (IsServerInitialized && global::SceneManager.Instance.TryGetHostScene(target.scene, out Scene hostScene)) EnterHostScene(hostScene);
        StartCoroutine(teleTrue());
        simState.position = destination.position + new Vector3(0f, heightOffset, 0f);
        transform.position = simState.position;
        characterController.enabled = true;
        simState.controllerEnabled = true;
        simState.lastGroundedHeight = simState.position.y;

        simState.currDimension = target.name;
        simState.currDimension = target.name;
        TeleportServer(simState.position, target.name, departure, departureDimension);
        playerCamera.farClipPlane = target.farClip;
        if (target.skybox != null) {
            RenderSettings.skybox = target.skybox;
            playerCamera.clearFlags = CameraClearFlags.Skybox;
        } else {
            playerCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        serverController.DisplayDimension();
        GetComponent<ChangeMat>().dimensionMaterialChange(target.materialName);
        Camera.main.GetComponent<SnowParticles>().toggleParticles(target.snow);
        Camera.main.GetComponent<FogShader>().ChangeDimension(target.name);

        if (!global::SceneManager.Instance.Hosting) TogglePortals();
        CacheSpawnPositions();
        return true;
    }

    private void TogglePortals() {
        SetActiveIfPresent(portal1A, global::SceneManager.Instance.InCombatScene);
        SetActiveIfPresent(portal1B, global::SceneManager.Instance.InCombatScene);
        SetActiveIfPresent(portal2A, global::SceneManager.Instance.InCombatScene);
        SetActiveIfPresent(portal2B, global::SceneManager.Instance.InCombatScene);
        SetActiveIfPresent(portal3A, global::SceneManager.Instance.InCombatScene);
        SetActiveIfPresent(portal3B, global::SceneManager.Instance.InCombatScene);
        SetActiveIfPresent(portal4A, global::SceneManager.Instance.InCombatScene);
        SetActiveIfPresent(portal4B, !global::SceneManager.Instance.InCombatScene);
    }

    [ServerRpc]
    private void TeleportServer(Vector3 position, string dimensionName, Vector3 departure, string departureDimension)
    {
        if (placeRoutine != null) StopCoroutine(placeRoutine);
        placeRoutine = null;
        string sceneName = GetDimensionInfo(dimensionName).scene;
        bool sceneReady = global::SceneManager.Instance.TryGetHostScene(sceneName, out Scene hostScene);

        if (SoundManager.Local != null)
        {
            SoundManager.Local.PlayFromServer(SoundId.TeleportDeparture, departure, departureDimension, Owner.ClientId);
            SoundManager.Local.PlayFromServer(SoundId.TeleportArrival, position, dimensionName, Owner.ClientId);
        }
        characterController.enabled = false;
        transform.position = position;
        if (sceneReady) EnterHostScene(hostScene);
        characterController.enabled = sceneReady;
        currDimension = dimensionName;
        simState.currDimension = dimensionName;
        simState.position = position;
        simState.controllerEnabled = sceneReady;
        simState.lastGroundedHeight = position.y;
        if (!sceneReady) placeRoutine = StartCoroutine(EnterHostSceneWhenLoaded(sceneName));
    }

    private IEnumerator EnterHostSceneWhenLoaded(string sceneName) {
        Scene hostScene;
        while (!global::SceneManager.Instance.TryGetHostScene(sceneName, out hostScene)) yield return null;
        placeRoutine = null;
        EnterHostScene(hostScene);
        simState.controllerEnabled = !simState.dead;
        characterController.enabled = simState.controllerEnabled;
    }

    private void EnterHostScene(Scene scene) {
        Scene previous = gameObject.scene;
        if (previous == scene) return;

        SceneManager.AddConnectionToScene(Owner, scene);
        bool controllerWasEnabled = characterController.enabled;
        characterController.enabled = false;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gameObject, scene);
        characterController.enabled = controllerWasEnabled;
        ServerManager.Objects.RebuildObservers(NetworkObject);
        if (global::SceneManager.Instance.IsHostScene(previous))
            SceneManager.RemoveConnectionsFromScene(new[] { Owner }, previous);
        ResumeAfterSceneMove();
    }

    private void ResumeAfterSceneMove() {
        GetComponent<DamageControl>().ResumeAfterSceneMove();
        GetComponent<ObjectSpawner>().ResumeAfterSceneMove();
        GetComponent<ChangeMat>().ResumeAfterSceneMove();
        GetComponent<Shooting>().ResumeAfterSceneMove();
        if (!IsOwner) return;

        sc.ResumeAfterSceneMove();
        serverController.ResumeAfterSceneMove();
        Upgrades.ResumeAfterSceneMove();

        invulnerableRoutine = null;
        healParticles.healing = false;
        landingCameraOffset = Vector3.zero;
        ResetGunPoseLerps();
        if (restoringMigration) StartCoroutine(FinishMigration());
    }

    private void ResetGunPoseLerps() {
        lerpingWalk = false;
        lerpingWalkDone = false;
        lerpingWalkEnd = false;
        lerpingWalkDoneEnd = false;
        lerpingAim = false;
        lerpingAimDone = false;
        lerpingAimEnd = false;
        lerpingAimDoneEnd = false;
        lerpingJump = false;
        lerpingJumpTwo = false;
        jumpOffsetTwo = 0f;
    }

    [ServerRpc]
    private void SetMatchCondition(bool enteringBossScene)
    {
        bool hasUniqueMatch = currentMatch != SharedMatch && currentMatch != NoMatch;
        if (enteringBossScene && hasUniqueMatch) return;
        if (!enteringBossScene && currentMatch == SharedMatch) return;
        if (hasUniqueMatch) MatchManager.Instance.AddMatch(currentMatch);
        int newMatch = enteringBossScene ? MatchManager.Instance.GetUniqueMatch() : SharedMatch;
        MatchCondition.AddToMatch(newMatch, Owner, NetworkManager, true);
        currentMatch = newMatch;
    }

    [ServerRpc]
    private void AddOwnerToScene(string sceneName)
    {
        ApplyDimensionRules(sceneName);
        DamageControl damageControl = GetComponent<DamageControl>();
        if (damageControl != null) damageControl.GrantTeleportProtection();
    }

    [ServerRpc]
    private void ApplyDimensionRules(string sceneName)
    {
        rulesByScene.TryGetValue(sceneName, out DimensionRules rules);
        serverRules = rules;
        canDash.Value = rules.canDash;
        dashReloadModifier.Value = rules.canDash ? rules.dashReloadModifier : 0f;
        gravity.Value = rules.gravity;
        canBuild.Value = rules.canBuild;
        canJump.Value = rules.canJump;
        boostOnGunshot.Value = rules.boostOnGunshot;
        reloadSpeedModifier.Value = rules.reloadSpeedModifier;
    }

    public override void OnStopServer() {
        base.OnStopServer();
        if (currentMatch == SharedMatch || currentMatch == NoMatch || MatchManager.Instance == null) return;
        MatchManager.Instance.AddMatch(currentMatch);
        currentMatch = NoMatch;
    }

    private static void SetActiveIfPresent(GameObject go, bool active) {
        if (go != null) go.SetActive(active);
    }

    IEnumerator teleTrue() {
        HealthController.tpAnim = true;
        isTeleporting = true;
        simState.teleporting = true;
        yield return new WaitForSeconds(2f);
        simState.teleporting = false;
        isTeleporting = false;
    }
    
    private static bool IsBuildCollider(Collider col) {
        return col.CompareTag("Build") || col.CompareTag("Ramp") || col.CompareTag("Wall") || col.CompareTag("Floor");
    }

    void CheckIfStuckAndMoveUp() {
        if (dead || !simState.controllerEnabled) return;

        Vector3 capsuleBottom = transform.position + characterController.center - Vector3.up * (characterController.height / 2 - characterController.radius);
        Vector3 capsuleTop = transform.position + characterController.center + Vector3.up * (characterController.height / 2 - characterController.radius);

        int stuckCount = LocalPhysics.OverlapCapsule(capsuleBottom, capsuleTop, characterController.radius, _stuckHits, collisionMask, QueryTriggerInteraction.UseGlobal);
        if (stuckCount == 0) return;

        bool isBuildCollision = false;
        for (int i = 0; i < stuckCount; i++) {
            if (IsBuildCollider(_stuckHits[i])) {
                isBuildCollision = true;
                break;
            }
        }
        if (!isBuildCollision) return;

        Vector3 start = transform.position;
        Dictionary<Collider, int> originalLayers = new Dictionary<Collider, int>();
        for (int i = 0; i < stuckCount; i++) {
            Collider col = _stuckHits[i];
            if (col.tag == "Ramp") {
                originalLayers[col] = col.gameObject.layer;
                col.gameObject.layer = 2;
            }
        }

        RaycastHit hit;
        if (!LocalPhysics.Raycast(transform.position + new Vector3(0, 0.5f, 0), Vector3.up, out hit, 3.5f, collisionMask2)) {
            foreach (var entry in originalLayers) entry.Key.gameObject.layer = entry.Value;

            for (int i = 0; i < maxUnstuckAttempts; i++) {
                characterController.enabled = false;
                transform.position += Vector3.up * unstuckDistance;
                characterController.enabled = true;
                capsuleBottom = transform.position + characterController.center - Vector3.up * (characterController.height / 2 - characterController.radius);
                capsuleTop = transform.position + characterController.center + Vector3.up * (characterController.height / 2 - characterController.radius);
                if (LocalPhysics.OverlapCapsule(capsuleBottom, capsuleTop, characterController.radius, _capsuleCheck, collisionMask, QueryTriggerInteraction.UseGlobal) == 0) { unstuckFail = false; break; }
                else unstuckFail = true;
            }

            if (unstuckFail) {
                simState.verticalVelocity = 0;
                SetServerVertVelo(0);
                for (int i = 0; i < stuckCount; i++)
                    if (IsBuildCollider(_stuckHits[i])) _stuckHits[i].transform.gameObject.layer = 11;
                characterController.enabled = false;
                transform.position = start;
                characterController.enabled = true;
            }
            if (transform.position != start) {
                simState.position = transform.position;
                SetServerPosition(simState.position, simState.lastGroundedHeight);
            }
            lastPosition = playerTransform.position;
        } else {
            foreach (var entry in originalLayers) entry.Key.gameObject.layer = entry.Value;
            for (int i = 0; i < stuckCount; i++)
                if (IsBuildCollider(_stuckHits[i])) _stuckHits[i].transform.gameObject.layer = 11;
        }
    }

    private void QueueServerChange(uint tick, System.Action apply) {
        _pendingServerChanges.Add((tick, apply));
    }

    private void ApplyPendingServerChanges(uint simulatedTick) {
        for (int i = 0; i < _pendingServerChanges.Count; i++) {
            if (_pendingServerChanges[i].tick > simulatedTick) continue;
            _pendingServerChanges[i].apply();
            _pendingServerChanges.RemoveAt(i);
            i--;
        }
    }

    private void SetServerVertVelo(float val) { if (!_simReplaying) RpcSetVertVelo(_simTick, val); }
    private void SetServerDashVector(Vector3 val) { if (!_simReplaying) RpcSetDashVector(_simTick, val); }
    private void SetServerShotBoost(Vector3 val) { if (!_simReplaying) RpcSetShotBoost(_simTick, val); }
    private void SetServerLanded() { if (!_simReplaying) RpcSetLanded(_simTick); }
    private void SetServerLaunch(bool val) { if (!_simReplaying) RpcSetLaunch(_simTick, val); }
    private void SetServerPosition(Vector3 position, float lastGroundedHeight) { if (!_simReplaying) RpcSetPosition(_simTick, position, lastGroundedHeight); }

    [ServerRpc]
    private void RpcSetVertVelo(uint tick, float val) => QueueServerChange(tick, () => simState.verticalVelocity = val);

    [ServerRpc]
    private void RpcSetDashVector(uint tick, Vector3 val) => QueueServerChange(tick, () => simState.dashVector = val);

    [ServerRpc]
    private void RpcSetShotBoost(uint tick, Vector3 val) => QueueServerChange(tick, () => simState.shotBoost = val);

    [ServerRpc]
    private void RpcSetLanded(uint tick) => QueueServerChange(tick, () => {
        simState.jumpedLast = false;
        simState.fastAir = false;
    });

    [ServerRpc]
    private void RpcSetLaunch(uint tick, bool val) => QueueServerChange(tick, () => simState.launch = val);

    [ServerRpc]
    private void RpcSetPosition(uint tick, Vector3 position, float lastGroundedHeight) => QueueServerChange(tick, () => {
        characterController.enabled = false;
        transform.position = position;
        characterController.enabled = simState.controllerEnabled;
        simState.position = position;
        simState.lastGroundedHeight = lastGroundedHeight;
    });

    IEnumerator ApplyLandingShake(float magnitude) {
        float duration = 0.2f;
        float elapsed = 0f;
        while (elapsed < duration) {
            float strength = (1f - (elapsed / duration)) * magnitude * landingCameraShake;
            landingCameraOffset = new Vector3(
                Random.Range(-strength, strength),
                Random.Range(-strength, strength),
                0f);
            elapsed += Time.deltaTime;
            yield return null;
        }
        landingCameraOffset = Vector3.zero;
    }

    IEnumerator stationaryHealing() {
        elapsedHealTime = 0f;
        while (elapsedHealTime < DamageControl.HealChannelTime / PlayerMovement.Local.Upgrades.regenSpeedMultiplier.Value) {
            healParticles.healing = true;
            if (!(Input.GetKey(KeyCode.Q) && !CameraZoom.moving && !Shaker.shooting
                  && DamageControl.Local != null && DamageControl.Local.health.Value < 180.0f && isGrounded && !Shooting.Local.reloading)) {
                healParticles.healing = false;
                yield break;
            }
            elapsedHealTime += Time.deltaTime;
            yield return null;
        }
        healParticles.healing = false;
        if (DamageControl.Local != null) DamageControl.Local.ServerHeal();
        if (SoundManager.Local != null) SoundManager.Local.PlayUi(SoundId.Heal);
        HealthController.healAnim = true;
    }

    public void ReplayAimLerp() {
        if (CameraZoom.isAiming && !lerpingAim)
            lerpingAimDone = false;
    }

    private Vector3 GetAimPos() => Shooting.Local.currentGun switch {
        Shooting.currGun.Shotgun => shotgunAimPos,
        Shooting.currGun.Sniper => sniperAimPos,
        _ => arAimPos
    };

    private Vector3 GetAimRot() => Shooting.Local.currentGun switch {
        Shooting.currGun.Shotgun => shotgunAimRot,
        Shooting.currGun.Sniper => sniperAimRot,
        _ => arAimRot
    };

    IEnumerator lerpAimStart() {
        lerpingAim = true;
        Vector3 startAimVectorPos = aimVectorPos;
        Vector3 startAimVectorRot = aimVectorRot;
        Vector3 targetPos = GetAimPos();
        Vector3 targetRot = GetAimRot();
        float duration = 0.25f;
        float elapsedTime = 0f;

        while (elapsedTime < duration) {
            if (CameraZoom.isAiming) {
                targetPos = GetAimPos();
                targetRot = GetAimRot();
                aimVectorPos = Vector3.Lerp(startAimVectorPos, targetPos, elapsedTime / duration);
                aimVectorRot = Vector3.Lerp(startAimVectorRot, targetRot, elapsedTime / duration);
                elapsedTime += Time.deltaTime;
                yield return null;
            } else {
                lerpingAim = false;
                lerpingAimDone = true;
                lerpingAimDoneEnd = false;
                yield break;
            }
        }
        aimVectorPos = targetPos;
        aimVectorRot = targetRot;
        lerpingAim = false;
        lerpingAimDone = true;
        lerpingAimDoneEnd = false;
    }

    IEnumerator lerpWalkStart() {
        lerpingWalk = true;
        Vector3 walkVectorPosStart = walkVectorPos;
        Vector3 walkVectorRotStart = walkVectorRot;
        float duration = 0.25f;
        float elapsedTime = 0f;

        while (elapsedTime < duration) {
            if (SprintGunPose && !Shaker.shooting && !Shooting.Local.reloading && CameraZoom.moving) {
                walkVectorPos = Vector3.Lerp(walkVectorPosStart, new Vector3(targetWalkXPos, targetWalkYPos, targetWalkZPos), elapsedTime / duration);
                walkVectorRot = Vector3.Lerp(walkVectorRotStart, new Vector3(targetWalkXRot, targetWalkYRot, targetWalkZRot), elapsedTime / duration);
                elapsedTime += Time.deltaTime;
                yield return null;
            } else {
                lerpingWalk = false;
                lerpingWalkDone = true;
                lerpingWalkDoneEnd = false;
                yield break;
            }
        }
        walkVectorPos = new Vector3(targetWalkXPos, targetWalkYPos, targetWalkZPos);
        walkVectorRot = new Vector3(targetWalkXRot, targetWalkYRot, targetWalkZRot);
        lerpingWalk = false;
        lerpingWalkDone = true;
        lerpingWalkDoneEnd = false;
    }

    IEnumerator lerpAimEnd() {
        lerpingAimEnd = true;
        Vector3 startAimVectorPos = aimVectorPos;
        Vector3 startAimVectorRot = aimVectorRot;
        float duration = 0.25f;
        float elapsedTime = 0f;

        while (elapsedTime < duration) {
            if (!CameraZoom.isAiming) {
                aimVectorPos = Vector3.Lerp(startAimVectorPos, Vector3.zero, elapsedTime / duration);
                aimVectorRot = Vector3.Lerp(startAimVectorRot, Vector3.zero, elapsedTime / duration);
                elapsedTime += Time.deltaTime;
                yield return null;
            } else {
                lerpingAimEnd = false;
                lerpingAimDoneEnd = true;
                yield break;
            }
        }
        aimVectorPos = Vector3.zero;
        aimVectorRot = Vector3.zero;
        lerpingAimEnd = false;
        lerpingAimDoneEnd = true;
    }

    IEnumerator lerpWalkEnd(float speed) {
        lerpingWalkEnd = true;
        Vector3 walkVectorPosStart = walkVectorPos;
        Vector3 walkVectorRotStart = walkVectorRot;
        float duration = speed;
        float elapsedTime = 0f;

        while (elapsedTime < duration) {
            if (!SprintGunPose || !SprintKeyHeld || Shaker.shooting || Shooting.Local.reloading || !CameraZoom.moving) {
                walkVectorPos = Vector3.Lerp(walkVectorPosStart, Vector3.zero, elapsedTime / duration);
                walkVectorRot = Vector3.Lerp(walkVectorRotStart, Vector3.zero, elapsedTime / duration);
                elapsedTime += Time.deltaTime;
                yield return null;
            } else {
                walkVectorPos = Vector3.zero;
                walkVectorRot = Vector3.zero;
                lerpingWalkEnd = false;
                lerpingWalkDoneEnd = true;
                yield break;
            }
        }
        walkVectorPos = Vector3.zero;
        walkVectorRot = Vector3.zero;
        lerpingWalkEnd = false;
        lerpingWalkDoneEnd = true;
    }

    IEnumerator jumpLerp() {
        lerpingJump = true;
        if (jumpOffset > 0) {
            while (jumpOffset > 0) {
                jumpOffset = Mathf.Clamp(jumpOffset - 0.025f * Time.deltaTime, 0, JumpOffsetMax);
                yield return null;
            }
        } else {
            while (jumpOffset < 0) {
                jumpOffset = Mathf.Clamp(jumpOffset + 0.025f * Time.deltaTime, -JumpOffsetMax, 0);
                yield return null;
            }
        }
        lerpingJump = false;
        jumpOffset = 0;
    }

    IEnumerator jumpLerpTwo() {
        lerpingJumpTwo = true;
        float time = 0;
        while (time < 0.175f) {
            jumpOffsetTwo = Mathf.Sin(Mathf.PI * time / 0.175f);
            time += Time.deltaTime;
            yield return null;
        }
        lerpingJumpTwo = false;
        jumpOffsetTwo = 0;
    }


    private void SideMovementCameraTilt()
    {
        Vector3 horizontalMovement = new Vector3(movement.x, 0, movement.z);
        float horizontalSpeed = horizontalMovement.magnitude;

        if (horizontalSpeed > 2f) {
            Vector3 flatCameraRight = new Vector3(playerCamera.transform.right.x, 0, playerCamera.transform.right.z).normalized;
            float sidewaysMovement = -Vector3.Dot(horizontalMovement.normalized, flatCameraRight);
            targetSideTilt = sidewaysMovement * velocityBasedTilt * Mathf.Clamp01(horizontalSpeed / 8f);
        } else {
            targetSideTilt = 0f;
        }

        float lerpSpeed = (horizontalSpeed > 2f) ? 5f : 8f;
        sideTilt = Mathf.Lerp(sideTilt, targetSideTilt, Time.deltaTime * lerpSpeed);
    }
    private void LateUpdate() {
        if (IsOwner && _renderedBody != null) _renderedBody.position = SmoothedTickPosition() + transform.rotation * _renderedBodyLocalPos;
        if (!IsOwner || ServerController.serverAnimationPlaying || Shooting.Local == null) return;
        bool sniperAiming = CameraZoom.isAiming && Shooting.Local.currentGun == Shooting.currGun.Sniper;
        breatheAimScale = Mathf.Lerp(breatheAimScale, sniperAiming ? aimBreatheScale : 1f, Time.deltaTime * 8f);
        float breatheTune = breatheAnimTune * breatheAimScale;
        if (!Shooting.Local.reloading) {
            akm.localPosition = akmBaseLocalPos;
            akm.localEulerAngles = akmBaseLocalRot;
        }
        if (!dead && !ServerController.serverAnimationPlaying) {
            //playerCamera.gameObject.transform.position = transform.position + new Vector3(.5f * Mathf.Sin(Camera.main.transform.eulerAngles.y * Mathf.Deg2Rad), .75f, .5f * Mathf.Cos(Camera.main.transform.eulerAngles.y * Mathf.Deg2Rad)) + landingCameraOffset;
            playerCamera.gameObject.transform.position = SmoothedTickPosition() + new Vector3(0, .75f, 0) + landingCameraOffset + 0.4f * transform.forward;
            if (!Shooting.Local.reloading) {
                Vector3 shootOffset = new Vector3((-Shaker.yRot - Shaker.zRot) / 500 * shootShakeMultiplier, Shaker.easedRotationChange / 125 * shootShakeMultiplier, -Shaker.easedRotationChange / 250 * kickbackMultiplier) * shootAnimTune;
                akm.localPosition += akm.parent.InverseTransformVector(playerCamera.transform.TransformDirection(shootOffset));
            }
        } else if (dead) {
            playerCamera.gameObject.transform.position = new Vector3(0, -5, 0);
            akm.position = new Vector3(0, -30, 0);
        }

        SideMovementCameraTilt();

        if (!Shaker.shooting && isGrounded) {
                playerCamera.gameObject.transform.localEulerAngles = new Vector3(
                    jumpOffsetTwo * jumpAnimTune + BreathingAnim.yVal * -6 * breatheTune + currentCameraRotationX - Shaker.easedRotationChange - Mathf.Abs(walkingShake.newY) * 10f * walkAnimTune,
                    currentCameraRotationY + Shaker.yRot + 2.5f * walkingShake.newX * walkAnimTune,
                    turnAnimTune * -1.2f * gunYRot + 2.1f * sideTilt * sidewaysAnimTune);
        } else {
                playerCamera.gameObject.transform.localEulerAngles = new Vector3(
                    breatheTune * BreathingAnim.yVal * -10 + currentCameraRotationX - Shaker.easedRotationChange - Mathf.Abs(walkingShake.newY) * 10f * walkAnimTune,
                    currentCameraRotationY + Shaker.yRot * shootAnimTune + 2.5f * walkingShake.newX * walkAnimTune,
                    shootAnimTune * Shaker.zRot + -1.2f * gunYRot * turnAnimTune + 2.1f * sideTilt * sidewaysAnimTune);
        }

        if ((Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && SprintGunPose && !Shaker.shooting && !Shaker.noSprintLerp &&!Shooting.Local.reloading && !lerpingWalk && !lerpingWalkDone && CameraZoom.moving)
            StartCoroutine(lerpWalkStart());
        else if (SprintGunPose && (Shaker.shooting || Shooting.Local.reloading) && !lerpingWalkEnd && !lerpingWalkDoneEnd)
            StartCoroutine(lerpWalkEnd(0.05f));
        else if (!lerpingWalkEnd && !lerpingWalkDoneEnd && (!CameraZoom.moving || !SprintGunPose || !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))))
            StartCoroutine(lerpWalkEnd(0.25f));

        if (!CameraZoom.moving || Shaker.shooting || CameraZoom.isAiming || !isSprinting)
            lerpingWalkDone = false;

            playerCamera.gameObject.transform.localPosition +=
                playerCamera.transform.right * ((walkingShake.newX / -10f) * walkAnimTune) +
                playerCamera.transform.up * (0.25f * BreathingAnim.yVal * breatheTune + Mathf.Abs((walkingShake.newY / 2.5f) * walkAnimTune));

        if (!CameraZoom.isAiming && !lerpingAimEnd && !lerpingAimDoneEnd)
            StartCoroutine(lerpAimEnd());
        else if (CameraZoom.isAiming && !lerpingAim && !lerpingAimDone)
            StartCoroutine(lerpAimStart());

        if (!CameraZoom.isAiming) {
            lerpingAimDone = false;

                gunThing.localPosition = new Vector3(
                    Mathf.Clamp((Shaker.yRot + Shaker.zRot) * 1000000000f, -0.00125f, 0.00125f) * shootShakeMultiplier * shootAnimTune - aimVectorPos.x,
                    Shaker.easedRotationChange / 100f * shootShakeMultiplier * shootAnimTune - aimVectorPos.y,
                    -Shaker.easedRotationChange / 75f * kickbackMultiplier * shootAnimTune - aimVectorPos.z);
        } else {
                gunThing.localPosition = new Vector3(-aimVectorPos.x, -aimVectorPos.y, -aimVectorPos.z);
        }

        if (Shooting.Local.currentGun == Shooting.currGun.Sniper) {
            float aimBlend = Mathf.Clamp01(aimVectorPos.magnitude / Mathf.Max(sniperAimPos.magnitude, 0.0001f));
            Quaternion flatRot = Quaternion.Inverse(gunThing.parent.rotation) * Quaternion.LookRotation(Camera.main.transform.forward, Camera.main.transform.up);
            gunThing.localRotation = Quaternion.Slerp(Quaternion.identity, flatRot, aimBlend);
        } else {
            gunThing.localEulerAngles = aimVectorRot;
        }

        if (!Shaker.shooting) {
            Vector3 posOffset;
            if (!SprintGunPose) {
                posOffset = new Vector3(
                    walkingShake.newX * 0.015f * walkAnimTuneGun + walkVectorPos.x,
                    -0.01f * Mathf.Abs(jumpOffsetTwo) * jumpAnimTune + BreathingAnim.yVal * 0.025f * breatheTune + Mathf.Abs(walkingShake.newY) * 0.03f * walkAnimTuneGun + walkVectorPos.y + jumpOffset * jumpAnimTune + Shooting.changeOffset * shootAnimTune,
                    Mathf.Abs(walkingShake.newY) * 0.03f * walkAnimTuneGun + walkVectorPos.z);
            } else {
                posOffset = new Vector3(
                    walkingShake.newX * 0.06f * walkAnimTuneGun + walkVectorPos.x,
                    -0.01f * Mathf.Abs(jumpOffsetTwo) * jumpAnimTune + BreathingAnim.yVal * 0.025f * breatheTune + Mathf.Abs(walkingShake.newY) * 0.045f * walkAnimTuneGun + walkVectorPos.y + jumpOffset * jumpAnimTune + Shooting.changeOffset * shootAnimTune,
                    Mathf.Abs(walkingShake.newY) * 0.03f * walkAnimTuneGun + walkVectorPos.z);
            }
                akm.localPosition += posOffset;

            Vector3 rotOffset = new Vector3(
                2f * Mathf.Sin(jumpOffset / JumpOffsetMax * Mathf.PI / 2f) * jumpAnimTune + BreathingAnim.yVal * 3.5f * breatheTune + Shooting.changeRotOffset * shootAnimTune - Mathf.Abs(walkingShake.newY) * -16.5f * walkAnimTuneGun + walkVectorRot.x * walkAnimTuneGun - gunXRot * turnAnimTune * 0.6f + 0.4f * Mathf.Abs(jumpOffsetTwo) * jumpAnimTune,
                -walkingShake.newX * 5.25f * walkAnimTuneGun + walkVectorRot.y * walkAnimTuneGun + gunYRot * turnAnimTune * 0.6f,
                walkingShake.newX * 2.25f * walkAnimTuneGun + walkVectorRot.z * walkAnimTuneGun + sideTilt * sidewaysAnimTune * 1.5f);
                akm.localEulerAngles += rotOffset;
        } else {
            akm.localPosition += new Vector3(
                walkingShake.newX * (SprintGunPose ? 0.06f : 0.015f) * walkAnimTuneGun,
                Mathf.Abs(walkingShake.newY) * (SprintGunPose ? 0.045f : 0.03f) * walkAnimTuneGun,
                Mathf.Abs(walkingShake.newY) * 0.03f * walkAnimTuneGun);
            akm.localEulerAngles += new Vector3(
                Mathf.Abs(walkingShake.newY) * 16.5f * walkAnimTuneGun,
                -walkingShake.newX * 5.25f * walkAnimTuneGun,
                walkingShake.newX * 2.25f * walkAnimTuneGun + sideTilt * sidewaysAnimTune * 1.5f);
        }

        if (rotationX != 0)
            gunXRot += Mathf.Clamp(rotationX * -3.75f, -25f, 25f) * GunSwayReferenceDelta;
        if (rotationY != 0)
            gunYRot += Mathf.Clamp(rotationY * 3.75f, -40f, 40f) * GunSwayReferenceDelta;

        gunXRot = Mathf.Lerp(gunXRot, 0f, Time.deltaTime * 5f);
        gunYRot = Mathf.Lerp(gunYRot, 0f, Time.deltaTime * 5f);

        if (isGrounded) {
            if (jumpOffset != 0 && !lerpingJump) {
                StartCoroutine(jumpLerp());
                StartCoroutine(jumpLerpTwo());
            }
        } else {
            jumpOffset = Mathf.Clamp(jumpOffset + Mathf.Sign(characterController.velocity.y) * 0.01f * Time.deltaTime, -JumpOffsetMax, JumpOffsetMax);
        }
        if (transform.position.y < -58.5f) {
            transform.position = new Vector3(transform.position.x, 0, transform.position.z);
            Die();
        }
    }
}