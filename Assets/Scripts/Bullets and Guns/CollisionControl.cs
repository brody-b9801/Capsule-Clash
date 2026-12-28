using UnityEngine;
using FishNet.Object;
using FishNet.Object.Synchronizing;

public class CollisionControl : NetworkBehaviour
{
    public readonly SyncVar<bool> serverSpawned = new SyncVar<bool>();

    public GameObject bulletOne;
    public GameObject Visual;
    [SerializeField] private float showDistance = 0.5f;

    private Vector3 bulletStartPos;
    private bool visualEnabled = false;
    private bool rotationApplied = false;
    private Rigidbody rb;

    private bool          isLocal;
    private NetworkObject localShooter;
    private Vector3       localOrigin;
    private Vector3       localPrevPos;
    private float         localMaxRange;
    private float         localTime;
    private int           localMask;

    public void InitLocal(NetworkObject shooter, Vector3 origin, float maxRange)
    {
        isLocal       = true;
        localShooter  = shooter;
        localOrigin   = origin;
        localPrevPos  = origin;
        localMaxRange = maxRange;
        localMask     = BulletManager.BulletLayerMask;

        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            c.enabled = false;
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        bulletStartPos = transform.position;
        Visual.SetActive(false);
        bulletOne.SetActive(false);
    }

    void Update()
    {
        if (!rotationApplied && rb != null && rb.linearVelocity != Vector3.zero)
        {
            rb.rotation = Quaternion.LookRotation(rb.linearVelocity.normalized);
            rotationApplied = true;
        }

        if (isLocal && StepLocal()) return;

        if (visualEnabled || IsOwner) return;
        if ((transform.position - bulletStartPos).magnitude < showDistance) return;

        visualEnabled = true;
        Visual.SetActive(true);
        bulletOne.SetActive(true);
    }

    private bool StepLocal()
    {
        PhysicsScene physics = (localShooter != null ? localShooter.gameObject : gameObject).scene.GetPhysicsScene();
        Vector3 pos   = transform.position;
        Vector3 delta = pos - localPrevPos;
        float   dist  = delta.magnitude;
        localTime += Time.deltaTime;

        bool hit = dist > 0f && BulletManager.RaycastSkippingShooter(physics, localPrevPos, delta / dist, dist, localMask, localShooter, out _);
        localPrevPos = pos;

        if (hit || localTime > BulletManager.MaxBulletLifetime || (pos - localOrigin).magnitude > localMaxRange)
        {
            Destroy(gameObject);
            return true;
        }
        return false;
    }
}
