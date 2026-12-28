using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

public class SoundManager : NetworkBehaviour
{
    public static SoundManager Local { get; private set; }

    const string BossDimension = "Server";

    [SerializeField] AudioClip[] sounds;
    [SerializeField] float maxRequestRate = 30f;
    [SerializeField] float maxRequestDistance = 15f;
    [SerializeField, Range(0f, 0.5f)] float tokenPitchVariation = 0.1f;
    [SerializeField, Range(0f, 1f)] float tokenDistortion = 0f;
    [SerializeField, Range(0f, 1f)] float redTokenDistortion = 0.7f;
    [SerializeField] float tokenFullVolumeDistance = 10f;

    AudioSource tokenSource;
    AudioDistortionFilter tokenFilter;

    readonly Dictionary<NetworkConnection, Queue<float>> rateLimitMap = new Dictionary<NetworkConnection, Queue<float>>();

    static int RandomFrom(int start, int count)
    {
        return start + UnityEngine.Random.Range(0, count);
    }

    public int GetRandomFootstepSnow() => RandomFrom(SoundId.FootstepSnow, SoundId.FootstepVariants);
    public int GetRandomFootstepSand() => RandomFrom(SoundId.FootstepSand, SoundId.FootstepVariants);
    public int GetRandomFootstepConcrete() => RandomFrom(SoundId.FootstepConcrete, SoundId.FootstepVariants);
    public int GetRandomJumpSnow() => RandomFrom(SoundId.JumpSnow, SoundId.FootstepVariants);
    public int GetRandomJumpSand() => RandomFrom(SoundId.JumpSand, SoundId.FootstepVariants);
    public int GetRandomJumpConcrete() => RandomFrom(SoundId.JumpConcrete, SoundId.FootstepVariants);
    public int GetRandomLandSnow() => RandomFrom(SoundId.LandSnow, SoundId.FootstepVariants);
    public int GetRandomLandSand() => RandomFrom(SoundId.LandSand, SoundId.FootstepVariants);
    public int GetRandomLandConcrete() => RandomFrom(SoundId.LandConcrete, SoundId.FootstepVariants);
    public int GetRandomBuildPlaced() => RandomFrom(SoundId.BuildPlaced, SoundId.PairVariants);
    public int GetRandomBuildFinished() => RandomFrom(SoundId.BuildFinished, SoundId.PairVariants);
    public int GetRandomBuildDamaged() => RandomFrom(SoundId.BuildDamaged, SoundId.PairVariants);

    public int GetRandomFootstep(string dimension)
    {
        switch (dimension)
        {
            case "Snow": return GetRandomFootstepSnow();
            case "Desert": return GetRandomFootstepSand();
            default: return -1;
        }
    }

    public void PlayJump(Vector3 position, bool onSand, bool onIce)
    {
        if (onSand) Play(GetRandomJumpSand(), position);
        else if (onIce) Play(GetRandomJumpSnow(), position);
        else Play(GetRandomJumpConcrete(), position);
    }

    public void PlayLand(Vector3 position, bool onSand, bool onIce)
    {
        if (onSand) Play(GetRandomLandSand(), position);
        else if (onIce) Play(GetRandomLandSnow(), position);
        else Play(GetRandomLandConcrete(), position);
    }

#if UNITY_EDITOR
    const string LicensedRoot = "Assets/Sounds/Licensed Sounds/";
    const string WeaponRoot = LicensedRoot + "FreeWeaponSFX_v1.1/";
    const string UiRoot = LicensedRoot + "JDSherbert - Ultimate UI SFX Pack (FREE)/Stereo/wav (HD)/JDSherbert - Ultimate UI SFX Pack - ";
    const string SfxRoot = LicensedRoot + "SFX/";
    const string FootstepRoot = LicensedRoot + "JDSherbert - Footstep Foley SFX Pack (FULL)/Mono/wav (HD)/JDSherbert - Footstep Foley SFX Pack - Footstep (";

    [ContextMenu("Populate Sounds From SoundPlanning")]
    void PopulateSounds()
    {
        AudioClip[] entries = new AudioClip[SoundId.Count];
        void Set(int id, string path)
        {
            AudioClip clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"SoundManager: missing clip at {path}");
            entries[id] = clip;
        }
        void SetSurface(int start, string surface)
        {
            for (int i = 0; i < SoundId.FootstepVariants; i++)
                Set(start + i, $"{FootstepRoot}{surface} - {i + 1}).wav");
        }

        Set(SoundId.ShotgunShot, WeaponRoot + "Shotgun/Gunshots/sfx_wpn_sgn_gunshot_01.wav");
        Set(SoundId.SniperShot, SfxRoot + "SFX_Assault Single Shot.wav");
        Set(SoundId.ARShot, WeaponRoot + "AssaultRifle/Gunshots/sfx_wpn_ar_gunshot_01.wav");
        Set(SoundId.GunDown, WeaponRoot + "Shotgun/Foley/sfx_wpn_sgn_foley_equip_02.wav");
        Set(SoundId.GunUp, WeaponRoot + "Shotgun/Foley/sfx_wpn_sgn_foley_equip_01.wav");
        Set(SoundId.BulletImpact, UiRoot + "Cancel - 2.wav");
        Set(SoundId.MagRemove, WeaponRoot + "AssaultRifle/Reload/sfx_wpn_ar_reload_01_magOut.wav");
        Set(SoundId.MagInsert, WeaponRoot + "AssaultRifle/Reload/sfx_wpn_ar_reload_03_magIn.wav");
        Set(SoundId.CartridgeInsert, WeaponRoot + "Shotgun/Reload/sfx_wpn_sgn_reload_04_chambering.wav");
        Set(SoundId.HitMarker, LicensedRoot + "hitmark.mp3");
        Set(SoundId.Kill, LicensedRoot + "kill.ogg");
        Set(SoundId.DryFire, LicensedRoot + "dryfire.mp3");
        Set(SoundId.Dash, UiRoot + "Swipe - 2.wav");
        Set(SoundId.BuildInProgress, SfxRoot + "SFX_Logs In Progress.wav");
        Set(SoundId.BuildBroken, SfxRoot + "SFX_Wood Wall Build Destroyed.wav");
        Set(SoundId.Heal, LicensedRoot + "852189__hotpin7__status-effecthealing.wav");
        Set(SoundId.Death, LicensedRoot + "death.mp3");
        Set(SoundId.TeleportDeparture, LicensedRoot + "depart.mp3");
        Set(SoundId.TeleportArrival, LicensedRoot + "arrive.mp3");
        Set(SoundId.ServerToken, LicensedRoot + "token.wav");
        Set(SoundId.ButtonHover, UiRoot + "Swipe - 1.wav");
        Set(SoundId.ButtonClick, LicensedRoot + "click.mp3");
        Set(SoundId.MenuOpen, UiRoot + "Popup Open - 1.wav");
        Set(SoundId.MenuClose, UiRoot + "Popup Close - 1.wav");
        Set(SoundId.UpgradePurchased, LicensedRoot + "purchase.mp3");

        Set(SoundId.BuildPlaced, SfxRoot + "SFX_Wood Wall Place Panel.wav");
        Set(SoundId.BuildPlaced + 1, SfxRoot + "SFX_Wood Wall Spawn Panel.wav");
        Set(SoundId.BuildFinished, SfxRoot + "SFX_Wood Wall Build Complete.wav");
        Set(SoundId.BuildFinished + 1, SfxRoot + "SFX_placeLogAndFinish.wav");
        Set(SoundId.BuildDamaged, SfxRoot + "SFX_Wood Wall Build Damage.wav");
        Set(SoundId.BuildDamaged + 1, SfxRoot + "SFX_Wood Wall Hit.wav");

        SetSurface(SoundId.FootstepSnow, "Snow");
        SetSurface(SoundId.FootstepSand, "Sand");
        SetSurface(SoundId.FootstepConcrete, "Concrete");
        SetSurface(SoundId.JumpSnow, "Snow");
        SetSurface(SoundId.JumpSand, "Sand");
        SetSurface(SoundId.JumpConcrete, "Concrete");
        SetSurface(SoundId.LandSnow, "Snow");
        SetSurface(SoundId.LandSand, "Sand");
        SetSurface(SoundId.LandConcrete, "Concrete");

        UnityEditor.Undo.RecordObject(this, "Populate Sounds");
        sounds = entries;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    void Awake()
    {
        if (Local == null) Local = this;
        if (sounds == null) return;
        foreach (AudioClip clip in sounds)
            if (clip != null) clip.LoadAudioData();
    }

    void OnDestroy()
    {
        if (Local == this) Local = null;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        ServerManager.OnRemoteConnectionState -= HandleRemoteConnectionState;
        rateLimitMap.Clear();
    }

    void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
            rateLimitMap.Remove(conn);
    }

    public void PlayLocal(int soundId, Vector3 position)
    {
        if (!IsValidId(soundId)) return;
        AudioSource.PlayClipAtPoint(sounds[soundId], position, SoundId.VolumeOf(soundId));
    }

    public void PlayLocal(int soundId, Vector3 position, float volumeMultiplier)
    {
        if (!IsValidId(soundId) || !IsValidFootstepVolume(soundId, volumeMultiplier)) return;
        AudioSource.PlayClipAtPoint(sounds[soundId], position, SoundId.VolumeOf(soundId) * volumeMultiplier);
    }

    public void PlayUi(int soundId)
    {
        if (!IsValidId(soundId)) return;
        AudioClip clip = sounds[soundId];
        AudioSource source = new GameObject("UiSound").AddComponent<AudioSource>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(source.gameObject, gameObject.scene);
        source.spatialBlend = 0f;
        source.PlayOneShot(clip, SoundId.VolumeOf(soundId));
        Destroy(source.gameObject, clip.length);
    }

    public void PlayServerToken(bool isRed, Vector3? position = null)
    {
        if (!IsValidId(SoundId.ServerToken)) return;
        if (tokenSource == null)
        {
            tokenSource = new GameObject("ServerTokenSound").AddComponent<AudioSource>();
            tokenSource.transform.SetParent(transform, false);
            tokenSource.playOnAwake = false;
            tokenSource.dopplerLevel = 0f;
            tokenFilter = tokenSource.gameObject.AddComponent<AudioDistortionFilter>();
        }
        tokenSource.spatialBlend = position.HasValue ? 1f : 0f;
        tokenSource.minDistance = tokenFullVolumeDistance;
        if (position.HasValue) tokenSource.transform.position = position.Value;
        tokenFilter.distortionLevel = isRed ? redTokenDistortion : tokenDistortion;
        tokenSource.pitch = 1f + UnityEngine.Random.Range(-tokenPitchVariation, tokenPitchVariation);
        tokenSource.PlayOneShot(sounds[SoundId.ServerToken], SoundId.VolumeOf(SoundId.ServerToken));
    }

    public void Play(int soundId, Vector3 position)
    {
        Play(soundId, position, CurrentDimension());
    }

    public void Play(int soundId, Vector3 position, float volumeMultiplier)
    {
        Play(soundId, position, CurrentDimension(), volumeMultiplier);
    }

    public void PlayFootstep(Vector3 position, float volumeMultiplier)
    {
        if (PlayerMovement.Local.onSand())
        {
            Play(GetRandomFootstepSand(), position, volumeMultiplier);
        } else if (PlayerMovement.Local.onIce())
        {
            Play(GetRandomFootstepSnow(), position, volumeMultiplier);
        } else
        {
            Play(GetRandomFootstepConcrete(), position, volumeMultiplier);
        }
    }

    public void Play(int soundId, Vector3 position, string dimension)
    {
        PlayLocal(soundId, position);
        if (string.IsNullOrEmpty(dimension) || dimension == BossDimension) return;
        RequestSound(soundId, position, dimension);
    }

    public void Play(int soundId, Vector3 position, string dimension, float volumeMultiplier)
    {
        if (!IsValidFootstepVolume(soundId, volumeMultiplier)) return;
        PlayLocal(soundId, position, volumeMultiplier);
        if (string.IsNullOrEmpty(dimension) || dimension == BossDimension) return;
        RequestSound(soundId, position, dimension, volumeMultiplier);
    }

    [Server]
    public void PlayFromServer(int soundId, Vector3 position, string dimension, int excludeClientId = -1)
    {
        if (!IsValidId(soundId)) return;
        if (string.IsNullOrEmpty(dimension) || dimension == BossDimension) return;
        BroadcastSound(soundId, position, dimension, excludeClientId);
    }

    [Server]
    public void PlayBuildSound(int soundId, Vector3 position, string dimension, NetworkConnection builder)
    {
        if (dimension != BossDimension)
        {
            PlayFromServer(soundId, position, dimension);
            return;
        }
        if (IsValidId(soundId) && builder != null && builder.IsActive)
            TargetSound(builder, soundId, position);
    }

    [TargetRpc]
    void TargetSound(NetworkConnection conn, int soundId, Vector3 position)
    {
        PlayLocal(soundId, position);
    }

    public AudioSource PlayBuildProgress(Transform build, string dimension, int builderClientId, float duration)
    {
        if (!IsValidId(SoundId.BuildInProgress) || CurrentDimension() != dimension) return null;
        if (dimension == BossDimension && (LocalConnection == null || LocalConnection.ClientId != builderClientId)) return null;

        AudioSource source = new GameObject("BuildProgressSound").AddComponent<AudioSource>();
        source.transform.SetParent(build, false);
        source.spatialBlend = 1f;
        source.clip = sounds[SoundId.BuildInProgress];
        source.volume = SoundId.VolumeOf(SoundId.BuildInProgress);
        source.Play();
        Destroy(source.gameObject, duration);
        return source;
    }

    [ServerRpc(RequireOwnership = false)]
    void RequestSound(int soundId, Vector3 position, string dimension, NetworkConnection conn = null)
    {
        if (!IsValidId(soundId)) return;
        if (string.IsNullOrEmpty(dimension) || dimension == BossDimension) return;
        if (!IsValidPosition(conn, position)) return;
        if (!ValidRequest(conn)) return;
        BroadcastSound(soundId, position, dimension, conn.ClientId);
    }

    [ServerRpc(RequireOwnership = false)]
    void RequestSound(int soundId, Vector3 position, string dimension, float volumeMultiplier, NetworkConnection conn = null)
    {
        if (!IsValidId(soundId) || !IsValidFootstepVolume(soundId, volumeMultiplier)) return;
        if (string.IsNullOrEmpty(dimension) || dimension == BossDimension) return;
        if (!IsValidPosition(conn, position)) return;
        if (!ValidRequest(conn)) return;
        BroadcastSound(soundId, position, dimension, conn.ClientId, volumeMultiplier);
    }

    [ObserversRpc]
    void BroadcastSound(int soundId, Vector3 position, string dimension, int senderClientId, float volumeMultiplier = 1f)
    {
        if (LocalConnection != null && LocalConnection.ClientId == senderClientId) return;
        if (CurrentDimension() != dimension) return;
        if (volumeMultiplier == 1f) PlayLocal(soundId, position);
        else PlayLocal(soundId, position, volumeMultiplier);
    }

    static bool IsFootstep(int soundId)
    {
        return soundId >= SoundId.FootstepSnow && soundId < SoundId.FootstepConcrete + SoundId.FootstepVariants;
    }

    static bool IsValidFootstepVolume(int soundId, float volumeMultiplier)
    {
        return IsFootstep(soundId) && volumeMultiplier >= 0f && volumeMultiplier <= 1f;
    }

    static string CurrentDimension()
    {
        return PlayerMovement.Local != null ? PlayerMovement.Local.currDimension : null;
    }

    bool IsValidId(int soundId)
    {
        return sounds != null && soundId >= 0 && soundId < sounds.Length && sounds[soundId] != null;
    }

    bool IsValidPosition(NetworkConnection conn, Vector3 position)
    {
        if (conn.FirstObject == null) return false;
        return Vector3.Distance(conn.FirstObject.transform.position, position) <= maxRequestDistance;
    }

    bool ValidRequest(NetworkConnection conn)
    {
        if (!rateLimitMap.TryGetValue(conn, out Queue<float> times))
        {
            times = new Queue<float>();
            rateLimitMap[conn] = times;
        }
        while (times.Count > 0 && Time.time - times.Peek() > 1f)
            times.Dequeue();
        if (times.Count >= maxRequestRate) return false;
        times.Enqueue(Time.time);
        return true;
    }
}
