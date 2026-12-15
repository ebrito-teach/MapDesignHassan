using UnityEngine;
using System.Collections;
using Unity.Cinemachine;
using Unity.VisualScripting;

public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance;

    [Header("Configuracion")]
    public LevelConfig startingLevel;
    public CinemachineCamera cinemachineCamera;
    public float defaultCameraSize = 6f; // Tamaño normal de camara para el laberinto
    public float bossCameraSize = 9f; // Tamaño mas amplio para enfocar mejor la arena del jefe
    public float zoomSpeed = 2f; // velocidad de transicion suave del zoom
    private Coroutine zoomCoroutine; // Guarda la rutina de zoom activa para evitar que se encimen
    private CinemachineConfiner2D confiner;
    private PolygonCollider2D levelConfiner; // guarda el confiner inicial del nivel para restaurarlo al terminar la pelea
    private LevelConfig currentConfig;
    private GameObject currentLevelInstance;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    void Start()
    {
        Checkpoint.hasCheckpoint = false;
        confiner = cinemachineCamera.GetComponent<CinemachineConfiner2D>();
        LoadLevel(startingLevel);
    }

    public void LoadLevel(LevelConfig config)
    {
        if (config == null)
        {
            Debug.Log("No hay mas niveles. Fin del juego.");
            return;
        }

        if (currentLevelInstance != null)
            Destroy(currentLevelInstance);

        currentConfig = config;
        currentLevelInstance = Instantiate(config.tilemapPrefab);

        StartCoroutine(MovePlayerAfterLoad());
    }

    private IEnumerator MovePlayerAfterLoad()
    {
        yield return null;

        var player = GameObject.FindWithTag("Player");

        if (player == null)
        {
            Debug.LogWarning("LevelManager: No se encontro objeto con tag 'Player'. " +
                             "Verifica que el jugador existe en la escena y tiene el tag asignado.");
            yield break;
        }

        player.SetActive(true);

        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        var controller = player.GetComponent<PlayerController>();
        if (controller != null) controller.enabled = true;

        var attack = player.GetComponent<PlayerAttack>();
        if (attack != null) attack.enabled = true;

        // Health System
        var health = player.GetComponent<HealthSystem>();
        if (health != null) health.ResetHealth();

        var death = player.GetComponent<PlayerDeath>();
        if (death != null) death.ResetState();

        if (Checkpoint.hasCheckpoint)
        {
            player.transform.position = Checkpoint.lastCheckpointPosition;
        }
        else
        {
            var spawn = GameObject.FindWithTag("PlayerSpawn");
            if (spawn != null)
            {
                player.transform.position = spawn.transform.position;
            }
            else
            {
                Debug.LogWarning("LevelManager: No se encontro 'PlayerSpawn' en el nivel '" +
                                 currentConfig.levelName + "'. " +
                                 "Verifica que el objeto PlayerSpawn existe dentro del Prefab " +
                                 "y tiene el tag PlayerSpawn asignado.");
            }
        }

        var playerHealth = player.GetComponent<HealthSystem>();
        if (playerHealth != null)
        {
            playerHealth.currentHealth = playerHealth.maxHealth;
            UIManager.Instance.UpdatePlayerHealth(playerHealth.currentHealth);
        }

        var cameraConfinerObject = GameObject.FindWithTag("CameraConfiner");
        if (cameraConfinerObject == null)
        {
            Debug.LogWarning("Objeto de confiner no se pudo encontrar");
        }

        var cameraConfiner = cameraConfinerObject.GetComponent<PolygonCollider2D>();
        if (confiner != null && cameraConfiner != null)
        {
            levelConfiner = cameraConfiner; // Guarda el confiner principal del nivel para poder volver a el
            confiner.BoundingShape2D = cameraConfiner;
            confiner.InvalidateBoundingShapeCache();
        }
        else
        {
            Debug.LogWarning("No se pudo encontrar el confiner");
        }

        SetCameraZoom(defaultCameraSize);

        Debug.Log("Nivel cargado: " + currentConfig.levelName);
    }

    public void RetryCurrentLevel()
    {
        if (UIManager.Instance.GameOverPanel != null) UIManager.Instance.GameOverPanel.SetActive(false);
        Checkpoint.hasCheckpoint = false;
        LoadLevel(currentConfig);
    }

    public void GoToNextLevel()
    {
        if (UIManager.Instance.VictoryPanel != null) UIManager.Instance.VictoryPanel.SetActive(false);
        Checkpoint.hasCheckpoint = false;
        LoadLevel(currentConfig.nextLevel);
    }

    public void SetCameraConfiner(PolygonCollider2D newConfiner)
    {
        if (confiner == null || newConfiner == null) return;
        confiner.BoundingShape2D = newConfiner;
        confiner.InvalidateBoundingShapeCache();
    }

    public void ResetCameraToDefault() // Restaura el confiner original del nivel y el tamaño normal de camara
    {
        if (levelConfiner != null)
            SetCameraConfiner(levelConfiner);

        SetCameraZoom(defaultCameraSize);
    }

    public void SetCameraZoom(float targetSize)
    {
        if (cinemachineCamera == null) return;
        if (zoomCoroutine != null) StopCoroutine(zoomCoroutine);
        zoomCoroutine = StartCoroutine(SmoothZoomRoutine(targetSize));
    }

    private IEnumerator SmoothZoomRoutine(float targetSize)
    {
        float startSize = cinemachineCamera.Lens.OrthographicSize;
        float elapsed = 0f;

        while (elapsed < 1f)
        {
            elapsed += Time.deltaTime * zoomSpeed;
            cinemachineCamera.Lens.OrthographicSize = Mathf.Lerp(startSize, targetSize, elapsed);
            if (confiner != null) confiner.InvalidateBoundingShapeCache();
            yield return null;
        }

        cinemachineCamera.Lens.OrthographicSize = targetSize;
        if (confiner != null) confiner.InvalidateBoundingShapeCache();
    }
}