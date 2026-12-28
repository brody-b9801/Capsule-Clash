using System.Collections.Generic;

public readonly struct Sound
{
    public readonly int Id;
    public readonly float Volume;

    public Sound(int id, float volume)
    {
        Id = id;
        Volume = volume;
    }

    public static implicit operator int(Sound sound) => sound.Id;
}

public static class SoundId
{
    static readonly Dictionary<int, float> volumes = new();

    public const int FootstepVariants = 10;
    public const int PairVariants = 2;

    static Sound S(int id, float volume, int variants = 1)
    {
        for (int i = 0; i < variants; i++)
            volumes[id + i] = volume;
        return new Sound(id, volume);
    }

    public static float VolumeOf(int id)
    {
        return volumes.TryGetValue(id, out float volume) ? volume : 1f;
    }

    public static readonly Sound ShotgunShot = S(0, 1f);
    public static readonly Sound SniperShot = S(1, 1f);
    public static readonly Sound ARShot = S(2, 1f);
    public static readonly Sound GunDown = S(3, 1f);
    public static readonly Sound GunUp = S(4, 1f);
    public static readonly Sound BulletImpact = S(5, 1f);
    public static readonly Sound MagRemove = S(6, 1f);
    public static readonly Sound MagInsert = S(7, 1f);
    public static readonly Sound CartridgeInsert = S(8, 1f);
    public static readonly Sound HitMarker = S(9, 1f);
    public static readonly Sound Kill = S(10, 1f);
    public static readonly Sound DryFire = S(11, 1f);
    public static readonly Sound Dash = S(12, 1f);
    public static readonly Sound BuildInProgress = S(13, 1f);
    public static readonly Sound BuildBroken = S(14, 1f);
    public static readonly Sound Heal = S(15, 1f);
    public static readonly Sound Death = S(16, 1f);
    public static readonly Sound TeleportDeparture = S(17, 1f);
    public static readonly Sound ButtonHover = S(18, 1f);
    public static readonly Sound ButtonClick = S(19, 1f);
    public static readonly Sound MenuOpen = S(20, 1f);
    public static readonly Sound MenuClose = S(21, 1f);
    public static readonly Sound UpgradePurchased = S(22, 1f);

    public static readonly Sound BuildPlaced = S(23, 1f, PairVariants);
    public static readonly Sound BuildFinished = S(BuildPlaced + PairVariants, 1f, PairVariants);
    public static readonly Sound BuildDamaged = S(BuildFinished + PairVariants, 1f, PairVariants);

    public static readonly Sound FootstepSnow = S(BuildDamaged + PairVariants, 0.5f, FootstepVariants);
    public static readonly Sound FootstepSand = S(FootstepSnow + FootstepVariants, 0.5f, FootstepVariants);
    public static readonly Sound FootstepConcrete = S(FootstepSand + FootstepVariants, 0.5f, FootstepVariants);
    public static readonly Sound JumpSnow = S(FootstepConcrete + FootstepVariants, 1f, FootstepVariants);
    public static readonly Sound JumpSand = S(JumpSnow + FootstepVariants, 1f, FootstepVariants);
    public static readonly Sound JumpConcrete = S(JumpSand + FootstepVariants, 1f, FootstepVariants);
    public static readonly Sound LandSnow = S(JumpConcrete + FootstepVariants, 1f, FootstepVariants);
    public static readonly Sound LandSand = S(LandSnow + FootstepVariants, 1f, FootstepVariants);
    public static readonly Sound LandConcrete = S(LandSand + FootstepVariants, 1f, FootstepVariants);

    public static readonly Sound TeleportArrival = S(LandConcrete + FootstepVariants, 1f);
    public static readonly Sound ServerToken = S(TeleportArrival + 1, 0.25f);

    public static readonly int Count = ServerToken + 1;
}
