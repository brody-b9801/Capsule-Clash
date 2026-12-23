using UnityEngine;

public class walkingShake : MonoBehaviour
{
    public float walkAmplitude = 0.05f; 
    public float walkFrequency = 2.0f;
    public float sprintAmplitude = 0.0666f;
    public float sprintFrequency = 4.33333f;
    public float aimAmplitude = 0.03f;
    public float aimFrequency = 2f;

    public static float newY;
    public static float newX;

    private enum ShakeState { Resting, Walking, Stopping }

    private const float GroundedThreshold = 0.05f;
    private const float StepPoint = 0.5f;
    private const float FirstStepHeight = 0.666666f;
    private const float FirstStepVolume = 0.5f;
    private const float MinStepSpacing = 0.75f;
    private const float EaseOutLength = 0.5f;
    private const float BlendLength = 0.5f;
    private const float TravellingThreshold = 0.5f;

    private ShakeState state = ShakeState.Resting;
    private float amplitude;
    private float frequency;
    private float size;
    private float phase;
    private bool firstStep = true;
    private float groundedTime;
    private float stepsSinceFootstep = 1f;

    private Vector2 pose;
    private Vector2 blendOffset;
    private float blendElapsed;

    private Vector2 stopPose;
    private float stopSize;
    private float stopElapsed;
    private float stopLength;
    private bool finishingStep;
    private float lastSide = 1f;

    private bool keepRhythm;
    private bool owesStep;

    void Start()
    {
        amplitude = walkAmplitude;
        frequency = walkFrequency;
    }

    void Update()
    {
        PlayerMovement player = PlayerMovement.Local;
        if (player == null) return;

        UpdateGait(player);

        float speedUpgrade = player.Upgrades.speedMultiplier.Value - 1f;
        float speed = PlayerMovement.percentAccelerated > 0f ? PlayerMovement.percentAccelerated : 0f;
        size = amplitude * (1f + speedUpgrade * 0.05f) * speed;
        float stepDelta = Mathf.Max(frequency * (1f + speedUpgrade * 0.1f), 0.01f) * Time.deltaTime;

        groundedTime = player.isGrounded ? groundedTime + Time.deltaTime : 0f;
        bool moving = GunThingAnim.movingState && groundedTime >= GroundedThreshold;
        bool travelling = player.isGrounded && speed >= TravellingThreshold;

        if (moving && state != ShakeState.Walking) StartWalking();
        else if (!moving && state == ShakeState.Walking) StartStopping(player.isGrounded);

        if (state != ShakeState.Walking && !travelling) keepRhythm = false;

        stepsSinceFootstep += stepDelta;
        blendElapsed += stepDelta;
        stopElapsed += stepDelta;
        if (state != ShakeState.Resting || keepRhythm) AdvancePhase(stepDelta, player.isGrounded, travelling);

        if (state == ShakeState.Stopping && stopElapsed >= stopLength)
        {
            state = ShakeState.Resting;
            blendOffset = Vector2.zero;
        }

        pose = TargetPose() + blendOffset * (1f - Mathf.SmoothStep(0f, 1f, blendElapsed / BlendLength));
        newX = pose.x;
        newY = pose.y;
    }

    private void UpdateGait(PlayerMovement player)
    {
        if (player.isSprinting && !CameraZoom.isAiming && amplitude != sprintAmplitude)
        {
            amplitude = sprintAmplitude;
            frequency = sprintFrequency;
        }
        else if (!player.isSprinting && !CameraZoom.isAiming && amplitude != walkAmplitude)
        {
            amplitude = walkAmplitude;
            frequency = walkFrequency;
        }
        else if (CameraZoom.isAiming && !Shaker.shooting && amplitude != aimAmplitude)
        {
            amplitude = aimAmplitude;
            frequency = aimFrequency;
        }
        else if (Shaker.shooting)
        {
            amplitude = 0f;
        }
    }

    private void StartWalking()
    {
        if (state == ShakeState.Resting)
        {
            if (keepRhythm)
            {
                if (owesStep) PlayStep(1f);
            }
            else
            {
                firstStep = true;
                phase = lastSide > 0f ? 0f : 1f;
            }
        }

        owesStep = false;
        state = ShakeState.Walking;
        blendOffset = pose - TargetPose();
        blendElapsed = 0f;
    }

    private void StartStopping(bool grounded)
    {
        float progress = phase % 1f;
        finishingStep = grounded && progress < StepPoint;
        stopLength = finishingStep ? 1f - progress : EaseOutLength;
        stopElapsed = 0f;
        stopPose = pose;
        stopSize = size;
        if (pose.x != 0f) lastSide = Mathf.Sign(pose.x);

        keepRhythm = true;
        owesStep = false;
        state = ShakeState.Stopping;
        blendOffset = pose - TargetPose();
        blendElapsed = 0f;
    }

    private Vector2 TargetPose()
    {
        if (state == ShakeState.Resting) return Vector2.zero;

        float height = Mathf.Abs(Mathf.Sin(phase * Mathf.PI)) * (firstStep ? FirstStepHeight : 1f);

        if (state == ShakeState.Stopping)
        {
            float progress = Mathf.Clamp01(stopElapsed / stopLength);
            if (finishingStep) return new Vector2(stopPose.x * Mathf.Cos(progress * 0.5f * Mathf.PI), height * stopSize);
            return stopPose * (1f - Mathf.SmoothStep(0f, 1f, progress));
        }

        if (!firstStep) return new Vector2(Mathf.Cos(phase * Mathf.PI), height) * size;

        float side = phase < 1f ? -1f : 1f;
        return new Vector2(Mathf.Sin(phase % 1f * 0.5f * Mathf.PI) * side, height) * size;
    }

    private void AdvancePhase(float stepDelta, bool grounded, bool travelling)
    {
        int previousSide = Mathf.FloorToInt(phase);
        int previousStep = Mathf.FloorToInt(phase - StepPoint);
        phase += stepDelta;

        if (Mathf.FloorToInt(phase - StepPoint) > previousStep)
        {
            if (state == ShakeState.Resting) owesStep = true;
            else if (firstStep && grounded) PlayStep(FirstStepVolume);
            else if (!firstStep && (state == ShakeState.Walking || travelling)) PlayStep(1f);
        }

        if (Mathf.FloorToInt(phase) > previousSide) firstStep = false;
        phase %= 2f;
    }

    private void PlayStep(float volumeMultiplier)
    {
        if (stepsSinceFootstep < MinStepSpacing || SoundManager.Local == null) return;
        if (Shaker.shooting && !firstStep) return;
        stepsSinceFootstep = 0f;
        SoundManager.Local.PlayFootstep(transform.position, volumeMultiplier);
    }
}
