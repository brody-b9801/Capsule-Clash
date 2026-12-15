public static class SoundId
{
    public const int FootstepVariants = 10;
    public const int PairVariants = 2;

    public const int ShotgunShot = 0;
    public const int SniperShot = 1;
    public const int ARShot = 2;
    public const int GunDown = 3;
    public const int GunUp = 4;
    public const int BulletImpact = 5;
    public const int MagRemove = 6;
    public const int MagInsert = 7;
    public const int CartridgeInsert = 8;
    public const int HitMarker = 9;
    public const int Kill = 10;
    public const int DryFire = 11;
    public const int Dash = 12;
    public const int BuildInProgress = 13;
    public const int BuildBroken = 14;
    public const int Heal = 15;
    public const int Death = 16;
    public const int Teleport = 17;
    public const int ButtonHover = 18;
    public const int ButtonClick = 19;
    public const int MenuOpen = 20;
    public const int MenuClose = 21;
    public const int UpgradePurchased = 22;

    public const int BuildPlaced = 23;
    public const int BuildFinished = BuildPlaced + PairVariants;
    public const int BuildDamaged = BuildFinished + PairVariants;

    public const int FootstepSnow = BuildDamaged + PairVariants;
    public const int FootstepSand = FootstepSnow + FootstepVariants;
    public const int JumpSnow = FootstepSand + FootstepVariants;
    public const int JumpSand = JumpSnow + FootstepVariants;
    public const int JumpConcrete = JumpSand + FootstepVariants;
    public const int LandSnow = JumpConcrete + FootstepVariants;
    public const int LandSand = LandSnow + FootstepVariants;
    public const int LandConcrete = LandSand + FootstepVariants;

    public const int Count = LandConcrete + FootstepVariants;
}
