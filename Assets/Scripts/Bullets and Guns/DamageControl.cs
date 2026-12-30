using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FishNet.Object;
using FishNet.Object.Synchronizing;

public class DamageControl : NetworkBehaviour
{
    public const float MaxHealth = 180f;
    public const float HealAmount = 45f;
    public const float HealChannelTime = 3f;
    public const float MigrationRestoreWindow = 60f;
    public const float TeleportProtectionTime = 3f;

    private const float HealIntervalTolerance = 0.8f;
    private const float RespawnRevealDelay = 0.25f;

    private struct MigrationSnapshot
    {
        public float health;
        public float buildNum;
        public float time;
    }

    private static readonly Dictionary<string, MigrationSnapshot> migrationSnapshots = new Dictionary<string, MigrationSnapshot>();

    public readonly SyncVar<string> steamId = new SyncVar<string>(
        "", new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.Observers));

    public readonly SyncVar<float> health = new SyncVar<float>(
        MaxHealth, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.Observers));

    public readonly SyncVar<bool> spawnProtected = new SyncVar<bool>(
        false, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.Observers));

    public readonly SyncVar<float> damageMultiplier = new SyncVar<float>(
        1f, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.Observers));

    public readonly SyncVar<bool> teleportProtected = new SyncVar<bool>(
        false, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.Observers));

    public bool IsInvulnerable => spawnProtected.Value || teleportProtected.Value;

    [SerializeField] private int damage = 18;
    [SerializeField] private float maxSpawnProtectionTime = 15f;
    [SerializeField] private ParticleSystem deathParticles;

    private Coroutine spawnProtectionFailsafe;
    private Coroutine teleportProtectionRoutine;
    private Coroutine blinkRoutine;
    private const float BlinkInterval = 0.1f;
    private Coroutine revealRoutine;
    private Collider damageCollider;
    private bool bodyAlive = true;
    private float lastHealTime = float.NegativeInfinity;

    public static DamageControl Local { get; private set; }

    private void Awake()
    {
        health.OnChange += OnHealthChanged;
        spawnProtected.OnChange += OnProtectionChanged;
        teleportProtected.OnChange += OnProtectionChanged;

        foreach (Collider col in GetComponentsInChildren<Collider>(true))
        {
            if (!col.CompareTag("DamageCollider")) continue;
            damageCollider = col;
            break;
        }
    }

    private void OnDestroy()
    {
        health.OnChange -= OnHealthChanged;
        spawnProtected.OnChange -= OnProtectionChanged;
        teleportProtected.OnChange -= OnProtectionChanged;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        GrantSpawnProtection();
        if (Owner.IsValid) steamId.Value = Owner.GetAddress();
        RestoreMigrationSnapshot();
    }

    private void RestoreMigrationSnapshot()
    {
        string id = steamId.Value;
        if (string.IsNullOrEmpty(id) || !migrationSnapshots.TryGetValue(id, out MigrationSnapshot snapshot)) return;
        migrationSnapshots.Remove(id);

        float now = Time.realtimeSinceStartup;
        if (now - NetworkHudCanvases.LastMigrationTime > MigrationRestoreWindow) return;
        if (now - snapshot.time > MigrationRestoreWindow || snapshot.health <= 0f) return;

        health.Value = Mathf.Min(snapshot.health, MaxHealth);
        ObjectSpawner spawner = GetComponent<ObjectSpawner>();
        if (spawner != null) spawner.RestoreBuildNum(snapshot.buildNum);
    }

    private void CaptureMigrationSnapshot()
    {
        if (string.IsNullOrEmpty(steamId.Value)) return;

        ObjectSpawner spawner = GetComponent<ObjectSpawner>();
        migrationSnapshots[steamId.Value] = new MigrationSnapshot
        {
            health = health.Value,
            buildNum = spawner != null ? spawner.buildNum : 25f,
            time = Time.realtimeSinceStartup
        };
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (IsOwner)
        {
            Local = this;
            SetDamageMultiplier((PlayerMovement.Local != null && PlayerMovement.Local.Upgrades != null) ? PlayerMovement.Local.Upgrades.getDamageMulti() : 1f);
            HealthController.updateHealth();
        }
    }

    [ServerRpc]
    public void SetDamageMultiplier(float multiplier)
    {
        damageMultiplier.Value = Mathf.Clamp(multiplier, 1f, upgradeManager.MaxMultiplier);
    }

    public override void OnStopClient()
    {
        CaptureMigrationSnapshot();
        if (Local == this) Local = null;
        base.OnStopClient();
    }

    private void OnHealthChanged(float prev, float next, bool asServer)
    {
        UpdateBodyState(next > 0f);

        if (asServer || !IsOwner) return;
        HealthController.updateHealth();
    }

    private void UpdateBodyState(bool alive)
    {
        if (alive == bodyAlive) return;
        bodyAlive = alive;

        if (revealRoutine != null)
        {
            StopCoroutine(revealRoutine);
            revealRoutine = null;
        }

        if (alive) revealRoutine = StartCoroutine(RevealBody());
        else SetBodyVisible(false);
    }

    IEnumerator RevealBody()
    {
        yield return new WaitForSeconds(RespawnRevealDelay);
        revealRoutine = null;
        SetBodyVisible(true);
    }

    public void RefreshBodyVisibility() => SetBodyVisible(bodyAlive && revealRoutine == null);

    private void SetBodyVisible(bool visible)
    {
        if (damageCollider != null) damageCollider.enabled = visible;
        if (IsOwner) return;

        foreach (Renderer bodyRenderer in GetComponentsInChildren<Renderer>(true))
            bodyRenderer.forceRenderingOff = !visible;
    }

    public bool ControlDamage(NetworkObject shooter, Shooting.currGun gun, float dist)
    {
        if (!IsServerInitialized || !CanBeDamaged()) return false;

        DamageControl shooterDamage = shooter != null ? shooter.gameObject.GetComponent<DamageControl>() : null;
        float damageMultiplier = shooterDamage != null ? shooterDamage.damageMultiplier.Value : 1f;

        float damageDealt;
        if (gun == Shooting.currGun.Sniper) {
            damageDealt = 90 * damageMultiplier;
        } else if (gun != Shooting.currGun.Shotgun) {
            damageDealt = 18 * damageMultiplier;
        } else {
            if (dist < 3) {
                damageDealt = 17 * damageMultiplier;
            } else {
                damageDealt = Mathf.Clamp((17 * damageMultiplier - ((dist-3)*0.6f)), 1, 15 * damageMultiplier);
            }
        }

        PlayerMovement shooterMovement = shooter != null ? shooter.GetComponent<PlayerMovement>() : null;
        if (shooterMovement != null) damageDealt *= shooterMovement.GetGunDamageModifier(gun);

        ApplyDamage(damageDealt, shooter);
        return true;
    }

    private bool CanBeDamaged() => health.Value > 0f && !IsInvulnerable;

    private void ApplyDamage(float amount, NetworkObject shooter)
    {
        health.Value -= amount;

        bool died = health.Value <= 0;
        if (died && shooter != null) {
            DamageControl shooterDamage = shooter.GetComponent<DamageControl>();
            if (shooterDamage != null && shooterDamage != this && shooterDamage.health.Value > 0f)
                shooterDamage.health.Value = MaxHealth;

            upgradeManager shooterUpgrades = shooter.GetComponent<upgradeManager>();
            if (shooterUpgrades != null && shooterUpgrades != GetComponent<upgradeManager>())
                shooterUpgrades.ServerAwardKill();

            PlayerMovement victimMovement = GetComponent<PlayerMovement>();
            if (victimMovement != null) victimMovement.killHealSync(shooter);
        }

        if (died) PlayDeathSound();
        ApplyDamageFeedback(died);
    }

    private void PlayDeathSound()
    {
        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement == null || SoundManager.Local == null) return;
        SoundManager.Local.PlayFromServer(SoundId.Death, transform.position, movement.currDimension, Owner.ClientId);
    }

    [ObserversRpc]
    private void ApplyDamageFeedback(bool died)
    {
        ChangeMat changeMat = GetComponent<ChangeMat>();
        if (changeMat != null) changeMat.FlashDamaged();

        if (died)
        {
            Instantiate(deathParticles, transform.position, Quaternion.identity);
            PlayerMovement victimMovement = GetComponent<PlayerMovement>();
            if (victimMovement != null) victimMovement.Die();
        }
    }

    public void Hit(float damageTaken)
    {
        if (!IsServerInitialized || !CanBeDamaged()) return;
        ApplyDamage(damageTaken, null);
    }

    [ServerRpc]
    public void ServerApplyFallDamage(float amount)
    {
        if (amount <= 0f || health.Value <= 0f) return;
        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null && !movement.TakesFallDamage) return;
        ApplyDamage(Mathf.Min(amount, MaxHealth), null);
    }

    [ServerRpc]
    public void ServerKillSelf()
    {
        if (health.Value <= 0f) return;
        health.Value = 0f;
    }

    [ServerRpc]
    public void ServerHeal()
    {
        if (health.Value <= 0f || health.Value >= MaxHealth) return;

        float minInterval = HealChannelTime / upgradeManager.MaxMultiplier * HealIntervalTolerance;
        if (Time.time - lastHealTime < minInterval) return;

        lastHealTime = Time.time;
        health.Value = Mathf.Min(health.Value + HealAmount, MaxHealth);
    }

    [ServerRpc]
    public void ServerRespawn()
    {
        if (health.Value > 0f) return;
        health.Value = MaxHealth;
        GrantSpawnProtection();

        ObjectSpawner spawner = GetComponent<ObjectSpawner>();
        if (spawner != null) spawner.buildNum = 25;
    }

    [ServerRpc]
    public void ServerEndSpawnProtection()
    {
        EndSpawnProtection();
    }

    private void GrantSpawnProtection()
    {
        spawnProtected.Value = true;
        if (spawnProtectionFailsafe != null) StopCoroutine(spawnProtectionFailsafe);
        spawnProtectionFailsafe = StartCoroutine(SpawnProtectionFailsafe());
    }

    private void EndSpawnProtection()
    {
        if (spawnProtectionFailsafe != null)
        {
            StopCoroutine(spawnProtectionFailsafe);
            spawnProtectionFailsafe = null;
        }
        spawnProtected.Value = false;
    }

    IEnumerator SpawnProtectionFailsafe()
    {
        yield return new WaitForSeconds(maxSpawnProtectionTime);
        spawnProtectionFailsafe = null;
        spawnProtected.Value = false;
    }

    [Server]
    public void GrantTeleportProtection()
    {
        if (teleportProtectionRoutine != null) StopCoroutine(teleportProtectionRoutine);
        teleportProtected.Value = true;
        teleportProtectionRoutine = StartCoroutine(EndTeleportProtection());
    }

    IEnumerator EndTeleportProtection()
    {
        yield return new WaitForSeconds(TeleportProtectionTime);
        teleportProtectionRoutine = null;
        teleportProtected.Value = false;
    }

    public void ResumeAfterSceneMove()
    {
        if (IsServerInitialized)
        {
            spawnProtectionFailsafe = null;
            teleportProtectionRoutine = null;
            if (spawnProtected.Value) GrantSpawnProtection();
            if (teleportProtected.Value) GrantTeleportProtection();
        }
        if (revealRoutine != null) revealRoutine = StartCoroutine(RevealBody());
        if (blinkRoutine != null) blinkRoutine = StartCoroutine(BlinkWhileProtected());
    }

    private void OnProtectionChanged(bool prev, bool next, bool asServer)
    {
        if (asServer || IsOwner) return;
        if (IsInvulnerable && blinkRoutine == null) blinkRoutine = StartCoroutine(BlinkWhileProtected());
    }

    IEnumerator BlinkWhileProtected()
    {
        Renderer[] bodyRenderers = GetComponentsInChildren<Renderer>(true);
        bool hidden = false;
        while (IsInvulnerable && bodyAlive)
        {
            if (revealRoutine == null)
            {
                hidden = !hidden;
                foreach (Renderer bodyRenderer in bodyRenderers)
                    if (bodyRenderer != null) bodyRenderer.forceRenderingOff = hidden;
            }
            yield return new WaitForSeconds(BlinkInterval);
        }
        blinkRoutine = null;
        if (revealRoutine == null) SetBodyVisible(bodyAlive);
    }
}
