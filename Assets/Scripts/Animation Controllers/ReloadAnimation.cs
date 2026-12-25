using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ReloadAnimation : MonoBehaviour
{
    private static Animator animator;
    public static bool ShootState = false;
    private GameObject camCasing;
    private MeshRenderer casingRenderer;

    private const float SkipToFrame = 100f;
    private const float ClipFrameCount = 120f;
    private const int SkipLayer = 0;
    private bool pendingSkip;

    void OnEnable()
    {
        Animator ownAnimator = GetComponent<Animator>();
        if (ownAnimator == null) return;

        animator = ownAnimator;
        animator.SetTrigger("NoReload");

        camCasing = SceneReferenceContainer.Local.camCasing;
        if (camCasing != null)
            casingRenderer = camCasing.GetComponent<MeshRenderer>();
    }
    private static string ReloadTrigger =>
        Shooting.Local != null && Shooting.Local.currentGun == Shooting.currGun.Sniper ? "SniperReload" : "Reload";

    public static void PlayReload()
    {
        if (animator == null) return;

        ShootState = false;
        animator.ResetTrigger("Shoot");
        animator.ResetTrigger("NoReload");
        float dimensionModifier = PlayerMovement.Local != null ? PlayerMovement.Local.ReloadSpeedModifier : 1f;
        animator.speed = ((PlayerMovement.Local != null && PlayerMovement.Local.Upgrades != null) ? PlayerMovement.Local.Upgrades.reloadSpeedMultiplier.Value : 1f) * dimensionModifier;
        animator.SetTrigger(ReloadTrigger);
    }

    public void EndReload()
    {
        ShootState = false;
        PlayerMovement.lerpingWalkDone = false;
        animator.speed = 1f;
        animator.SetTrigger("NoReload");
    }

    public static void PlayAnim()
    {
        if (animator == null) return;

        animator.SetTrigger("Shoot");
        ShootState = true;
    }

    public void EndAnim()
    {
        if (ShootState)
        {
            animator.SetTrigger("NoReload");
            ShootState = false;
        }
        else if (Shooting.Local != null && !Shooting.Local.reloading)
        {
            animator.SetTrigger(ReloadTrigger);
        }
    }

    private void SetCasingVisible(bool visible)
    {
        if (casingRenderer != null)
            casingRenderer.enabled = visible;
    }

    public void enable()
    {
        if (Shooting.Local != null && Shooting.Local.currentGun == Shooting.currGun.Shotgun)
            SetCasingVisible(true);
    }

    public void enable2()
    {
        if (Shooting.Local == null) return;

        if (Shooting.Local.currentGun == Shooting.currGun.Shotgun && Shooting.Local.shottieNum == 0)
            SetCasingVisible(true);
        else if (Shooting.Local.currentGun == Shooting.currGun.Shotgun)
            pendingSkip = true;
    }

    public void disable1()
    {
        SetCasingVisible(false);
    }

    public void disable2()
    {
        SetCasingVisible(false);
    }

    public void disable3()
    {
        SetCasingVisible(false);
    }

    public void MagOut()
    {
        if (Shooting.Local == null || Shooting.Local.currentGun == Shooting.currGun.Shotgun) return;
        PlayReloadSound(SoundId.MagRemove);
    }

    public void MagIn()
    {
        if (Shooting.Local == null || Shooting.Local.currentGun == Shooting.currGun.Shotgun) return;
        PlayReloadSound(SoundId.MagInsert);
    }

    public void LoadCapsule()
    {
        if (Shooting.Local == null || Shooting.Local.currentGun != Shooting.currGun.Shotgun) return;
        PlayReloadSound(SoundId.CartridgeInsert);
    }

    private void PlayReloadSound(int soundId)
    {
        if (SoundManager.Local == null) return;
        SoundManager.Local.Play(soundId, Shooting.Local.transform.position);
    }

    void LateUpdate()
    {
        if (!pendingSkip) return;
        pendingSkip = false;
        if (animator == null) return;

        AnimatorStateInfo state = animator.IsInTransition(SkipLayer)
            ? animator.GetNextAnimatorStateInfo(SkipLayer)
            : animator.GetCurrentAnimatorStateInfo(SkipLayer);

        animator.Play(state.fullPathHash, SkipLayer, SkipToFrame / ClipFrameCount);

        SetCasingVisible(false);
    }
}