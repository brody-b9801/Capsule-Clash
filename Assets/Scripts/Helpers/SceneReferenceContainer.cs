using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
[DefaultExecutionOrder(-100)]

public class SceneReferenceContainer : MonoBehaviour
{
    public GameObject staminaBar;
    public GameObject staminaBlack;

    [Header("Camera Gun")]
    public GameObject camAKM;
    public GameObject camCasing;
    public GameObject camMagazine;
    public MeshRenderer camQuad;
    public Transform camBulletHole;
    public GameObject bulletSpawn;
    public Transform casingSpawn;
    public Camera cameraTwo;
    public Transform gunThing;

    [Header("HUD")]
    public Image reloadBar;
    public GameObject reloadBarBg;
    public TextMeshProUGUI dashText;
    public RectTransform dashIcon;
    public TextMeshProUGUI maskText;

    [Header("Portals")]
    public GameObject portal1A;
    public GameObject portal2A;
    public GameObject portal3A;
    public GameObject portal4A;
    public GameObject portal4B;
    public GameObject serverPortal;
    
    [Header("Upgrades")]
    public TextMeshProUGUI killPointText;
    public TextMeshProUGUI upgradeText;
    public GameObject upgradeWindow;
    public Transform upgradeBarContainer;
    public TextMeshProUGUI keyCountText;
    public TextMeshProUGUI capsuleCountText;
    public GameObject inventoryWindow;

    [Header("Dimension Scenes")]
    public GameObject portal1B;
    public GameObject portal2B;
    public GameObject portal3B;
    public GameObject maskMaze;
    public GameObject maskSpace;
    public GameObject maskIce;
    public GameObject bossArrival;
    public GameObject sceneLight;
    public GameObject spawnContainer;
    public TextMeshPro serverRoomText;

    public static SceneReferenceContainer Local { get; private set; }

    private static readonly Dictionary<UnityEngine.SceneManagement.Scene, SceneReferenceContainer> dimensions = new Dictionary<UnityEngine.SceneManagement.Scene, SceneReferenceContainer>();
    private UnityEngine.SceneManagement.Scene dimension;

    public static SceneReferenceContainer For(UnityEngine.SceneManagement.Scene scene) {
        return dimensions.TryGetValue(scene, out SceneReferenceContainer references) ? references : null;
    }

    void Awake()
    {
        if (SceneManager.IsDimension(gameObject.scene.name)) {
            dimension = gameObject.scene;
            dimensions[dimension] = this;
            return;
        }
        Local = this;
    }

    void OnDestroy()
    {
        if (Local == this) Local = null;
        if (For(dimension) == this) dimensions.Remove(dimension);
    }
}
