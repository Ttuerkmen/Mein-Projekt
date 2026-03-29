using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum ArkanoidPowerUpType
{
    None,
    WidePaddle,
    StickyPaddle,
    MultiBall,
    SlowBall
}

[ExecuteAlways]
public sealed class ArkanoidGameManager : MonoBehaviour
{
    private const float CameraPitch = 60f;
    private const float CameraFieldOfView = 52f;
    private const float CameraPaddingX = 1.15f;
    private const float CameraPaddingFront = 2.9f;
    private const float CameraPaddingBack = 1.2f;
    private const float CameraMinY = -0.7f;
    private const float CameraMaxY = 1.25f;
    private const float CameraDistancePadding = 0.75f;

    private enum RoundState
    {
        WaitingForLaunch,
        Playing,
        Won,
        Lost
    }

    public static ArkanoidGameManager Instance { get; private set; }

    [Header("Board")]
    [SerializeField] private float leftX = -8.5f;
    [SerializeField] private float rightX = 8.5f;
    [SerializeField] private float topZ = 8f;
    [SerializeField] private float bottomZ = -4.8f;
    [SerializeField] private float paddleZ = -3.7f;
    [SerializeField] private float topBrickWallGap = 1.8f;

    [Header("Ball")]
    [SerializeField] private float ballRadius = 0.28f;
    [SerializeField] private float baseBallSpeed = 11.5f;

    [Header("Paddle")]
    [SerializeField] private float paddleWidth = 2.3f;
    [SerializeField] private float paddleDepth = 0.7f;
    [SerializeField] private float widePaddleWidth = 3.6f;

    [Header("Power-Ups")]
    [SerializeField] private float wideDuration = 12f;
    [SerializeField] private float stickyDuration = 12f;
    [SerializeField] private float slowDuration = 10f;
    [SerializeField] private float slowMultiplier = 0.68f;

    [Header("Layout")]
    [SerializeField] private int brickRows = 6;
    [SerializeField] private int brickColumns = 10;
    [SerializeField] private Vector3 brickScale = new Vector3(1.35f, 0.7f, 0.65f);
    [SerializeField] private float brickGapX = 0.15f;
    [SerializeField] private float brickGapZ = 0.22f;
    [SerializeField] private float bricksStartZ = 9f;

    private readonly List<ArkanoidBall> balls = new List<ArkanoidBall>();
    private readonly List<ArkanoidBrick> bricks = new List<ArkanoidBrick>();
    private readonly List<ArkanoidPowerUp> powerUps = new List<ArkanoidPowerUp>();

    private ArkanoidPaddle paddle;
    private Transform staticRoot;
    private Transform bricksRoot;
    private Transform ballsRoot;
    private Transform powerUpsRoot;

    private RoundState roundState;
    private int score;
    private int lives;

    private float wideTimer;
    private float stickyTimer;
    private float slowTimer;
    private float infoTimer;
    private float currentBallSpeedMultiplier = 1f;

    private string infoMessage = string.Empty;
    private Vector2Int lastKnownScreenSize = new Vector2Int(-1, -1);

    public float LeftX => leftX;
    public float RightX => rightX;
    public float TopZ => GetEffectiveTopZ();
    public float BottomZ => bottomZ;
    public float BallRadius => ballRadius;
    public float BaseBallSpeed => baseBallSpeed;
    public float CurrentBallSpeedMultiplier => currentBallSpeedMultiplier;
    public ArkanoidPaddle Paddle => paddle;
    public IReadOnlyList<ArkanoidBrick> Bricks => bricks;
    public bool StickyModeActive => stickyTimer > 0f;
    public bool RoundIsWaitingForLaunch => roundState == RoundState.WaitingForLaunch;
    public bool GameEnded => roundState == RoundState.Won || roundState == RoundState.Lost;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (FindAnyObjectByType<ArkanoidGameManager>() != null)
        {
            return;
        }

        GameObject managerObject = new GameObject("Arkanoid_GameManager");
        managerObject.AddComponent<ArkanoidGameManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            DestroyUnityObject(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            EditorBuildPreviewIfNeeded();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall += SafeDelayedEditorPreviewBuild;
        }
    }

    public void EditorForceBuildPreview()
    {
        EditorBuildPreviewIfNeeded();
    }

    private void SafeDelayedEditorPreviewBuild()
    {
        if (this == null || Application.isPlaying)
        {
            return;
        }

        EditorBuildPreviewIfNeeded();
    }
#endif

    private void Start()
    {
        if (!Application.isPlaying)
        {
            EditorBuildPreviewIfNeeded();
            return;
        }

        BuildSceneIfNeeded();
        StartFreshGame();
    }

    private void Update()
    {
        RefreshCameraIfNeeded();

        if (!Application.isPlaying)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && GameEnded)
        {
            StartFreshGame();
            return;
        }

        if (infoTimer > 0f)
        {
            infoTimer -= Time.deltaTime;
            if (infoTimer <= 0f && !GameEnded)
            {
                infoMessage = string.Empty;
            }
        }

        UpdateTemporaryEffects();

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && HasAttachedBalls())
        {
            LaunchAttachedBalls();
        }

        CleanupNullEntries();
    }

    private void OnGUI()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        float horizontalMargin = Mathf.Clamp(Screen.width * 0.02f, 16f, 28f);
        float topMargin = Mathf.Clamp(Screen.height * 0.018f, 14f, 24f);
        float bottomMargin = Mathf.Clamp(Screen.height * 0.02f, 14f, 26f);
        float hudBlockWidth = Mathf.Clamp(Screen.width * 0.22f, 140f, 240f);
        float hudLineHeight = Mathf.Clamp(Screen.height * 0.035f, 28f, 40f);
        float headerX = horizontalMargin + hudBlockWidth;
        float headerWidth = Mathf.Max(0f, Screen.width - (horizontalMargin + hudBlockWidth) * 2f);
        float headerY = topMargin;

        GUIStyle smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.03f), 18, 24),
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };

        GUIStyle rightStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperRight
        };

        GUIStyle centerStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.032f), 18, 26),
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };

        GUIStyle titleStyle = new GUIStyle(centerStyle)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.055f), 28, 42)
        };

        GUI.Label(new Rect(horizontalMargin, topMargin, hudBlockWidth, hudLineHeight), $"Score: {score}", smallStyle);
        GUI.Label(
            new Rect(Screen.width - horizontalMargin - hudBlockWidth, topMargin, hudBlockWidth, hudLineHeight),
            $"Leben: {lives}",
            rightStyle);

        string headerMessage = infoMessage;
        if (string.IsNullOrEmpty(headerMessage) && HasAttachedBalls())
        {
            headerMessage = roundState == RoundState.WaitingForLaunch
                ? "Leertaste zum Starten"
                : "Leertaste zum Loesen";
        }
        else if (roundState == RoundState.Won)
        {
            headerMessage = "YOU WIN - Drücke R zum Neustart";
        }
        else if (roundState == RoundState.Lost)
        {
            headerMessage = "GAME OVER - Drücke R zum Neustart";
        }

        if (headerWidth < 240f)
        {
            headerX = horizontalMargin;
            headerY += hudLineHeight;
            headerWidth = Screen.width - horizontalMargin * 2f;
        }

        if (!string.IsNullOrEmpty(headerMessage))
        {
            GUI.Label(new Rect(headerX, headerY, headerWidth, hudLineHeight), headerMessage, centerStyle);
        }

        GUIStyle controlsStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.02f), 12, 16),
            wordWrap = true,
            normal = { textColor = new Color(0.85f, 0.9f, 1f) }
        };

        const string controlsText = "Steuerung: A/D oder Pfeile bewegen, Leertaste startet, R startet neu";
        float controlsWidth = Mathf.Min(Screen.width - horizontalMargin * 2f, 720f);
        float controlsHeight = controlsStyle.CalcHeight(new GUIContent(controlsText), controlsWidth);
        float controlsY = Screen.height - bottomMargin - controlsHeight;

        GUI.Label(new Rect(horizontalMargin, controlsY, controlsWidth, controlsHeight), controlsText, controlsStyle);

        if (roundState == RoundState.Won)
        {
            GUI.Label(new Rect(0f, Screen.height * 0.35f, Screen.width, 60f), "YOU WIN", titleStyle);
        }
        else if (roundState == RoundState.Lost)
        {
            GUI.Label(new Rect(0f, Screen.height * 0.35f, Screen.width, 60f), "GAME OVER", titleStyle);
        }
    }

    public void AddScore(int amount)
    {
        score += Mathf.Max(0, amount);
    }

    public void RegisterBall(ArkanoidBall ball)
    {
        if (ball != null && !balls.Contains(ball))
        {
            balls.Add(ball);
        }
    }

    public void RegisterPowerUp(ArkanoidPowerUp powerUp)
    {
        if (powerUp != null && !powerUps.Contains(powerUp))
        {
            powerUps.Add(powerUp);
        }
    }

    public void UnregisterPowerUp(ArkanoidPowerUp powerUp)
    {
        if (powerUp != null)
        {
            powerUps.Remove(powerUp);
        }
    }

    public void NotifyBallLost(ArkanoidBall ball)
    {
        if (ball != null)
        {
            balls.Remove(ball);
            DestroyUnityObject(ball.gameObject);
        }

        if (GameEnded || balls.Count > 0)
        {
            return;
        }

        if (lives <= 1)
        {
            lives = 0;
            roundState = RoundState.Lost;
            infoMessage = "GAME OVER - Drücke R zum Neustart";
            StopAllBalls();
            ClearActivePowerUps();
            return;
        }

        lives--;
        ShowInfo("Ball verloren - neue Runde", 1.5f);
        BeginServe();
    }

    public void NotifyBrickDestroyed(ArkanoidBrick brick)
    {
        if (brick != null)
        {
            bricks.Remove(brick);
        }

        if (GameEnded)
        {
            return;
        }

        if (bricks.Count == 0)
        {
            roundState = RoundState.Won;
            infoMessage = "YOU WIN - Drücke R zum Neustart";
            StopAllBalls();
            ClearActivePowerUps();
        }
    }

    public void SpawnPowerUp(ArkanoidPowerUpType powerUpType, Vector3 position)
    {
        if (powerUpType == ArkanoidPowerUpType.None || powerUpsRoot == null)
        {
            return;
        }

        GameObject powerUpObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        RemoveDefaultCollider(powerUpObject);
        powerUpObject.name = $"PowerUp_{powerUpType}";
        powerUpObject.transform.SetParent(powerUpsRoot, false);
        powerUpObject.transform.position = new Vector3(position.x, 0.5f, position.z);

        ArkanoidPowerUp powerUp = powerUpObject.AddComponent<ArkanoidPowerUp>();
        powerUp.Initialize(this, powerUpType);
    }

    public void ApplyPowerUp(ArkanoidPowerUpType powerUpType)
    {
        switch (powerUpType)
        {
            case ArkanoidPowerUpType.WidePaddle:
                wideTimer = wideDuration;
                if (paddle != null)
                {
                    paddle.SetWidth(widePaddleWidth);
                }

                ShowInfo("Power-Up: Grosses Paddle", 2f);
                break;

            case ArkanoidPowerUpType.StickyPaddle:
                stickyTimer = stickyDuration;
                ShowInfo("Power-Up: Sticky Paddle", 2f);
                break;

            case ArkanoidPowerUpType.MultiBall:
                SpawnMultiBall();
                ShowInfo("Power-Up: Multi Ball", 2f);
                break;

            case ArkanoidPowerUpType.SlowBall:
                slowTimer = slowDuration;
                currentBallSpeedMultiplier = slowMultiplier;
                ShowInfo("Power-Up: Slow Ball", 2f);
                break;
        }
    }

    private void BuildSceneIfNeeded()
    {
        HideDefaultScenePrimitives();
        EnsureCamera();
        EnsureLight();
        EnsureRoots();
        EnsureBoardVisuals();
        EnsurePaddle();
    }

    private void EditorBuildPreviewIfNeeded()
    {
        BuildSceneIfNeeded();
        SyncSceneReferences();

        if (bricksRoot != null && bricksRoot.childCount == 0)
        {
            BuildBricks();
        }

        if (paddle != null)
        {
            ResetPaddle();
        }

        if (ballsRoot != null && ballsRoot.childCount == 0)
        {
            SpawnAttachedBall(0f);
        }
    }

    private void StartFreshGame()
    {
        score = 0;
        lives = 3;
        roundState = RoundState.WaitingForLaunch;
        ResetTemporaryEffects();
        ClearDynamicObjects();
        BuildBricks();
        ResetPaddle();
        BeginServe();
    }

    private void BeginServe()
    {
        ClearBallsAndPowerUps();
        ResetPaddle();
        SpawnAttachedBall(0f);
        roundState = RoundState.WaitingForLaunch;
        ShowInfo("Leertaste zum Starten", 10f);
    }

    private void SyncSceneReferences()
    {
        if (staticRoot == null)
        {
            GameObject staticObject = GameObject.Find("Arkanoid_Static");
            if (staticObject != null)
            {
                staticRoot = staticObject.transform;
            }
        }

        if (bricksRoot == null)
        {
            GameObject bricksObject = GameObject.Find("Arkanoid_Bricks");
            if (bricksObject != null)
            {
                bricksRoot = bricksObject.transform;
            }
        }

        if (ballsRoot == null)
        {
            GameObject ballsObject = GameObject.Find("Arkanoid_Balls");
            if (ballsObject != null)
            {
                ballsRoot = ballsObject.transform;
            }
        }

        if (powerUpsRoot == null)
        {
            GameObject powerUpsObject = GameObject.Find("Arkanoid_PowerUps");
            if (powerUpsObject != null)
            {
                powerUpsRoot = powerUpsObject.transform;
            }
        }

        if (paddle == null && staticRoot != null)
        {
            Transform paddleTransform = staticRoot.Find("Arkanoid_Paddle");
            if (paddleTransform != null)
            {
                paddle = paddleTransform.GetComponent<ArkanoidPaddle>();
            }
        }

        bricks.Clear();
        if (bricksRoot != null)
        {
            ArkanoidBrick[] existingBricks = bricksRoot.GetComponentsInChildren<ArkanoidBrick>(true);
            for (int i = 0; i < existingBricks.Length; i++)
            {
                bricks.Add(existingBricks[i]);
            }
        }

        balls.Clear();
        if (ballsRoot != null)
        {
            ArkanoidBall[] existingBalls = ballsRoot.GetComponentsInChildren<ArkanoidBall>(true);
            for (int i = 0; i < existingBalls.Length; i++)
            {
                balls.Add(existingBalls[i]);
            }
        }
    }

    private void LaunchAttachedBalls()
    {
        bool launchedAnyBall = false;

        for (int i = 0; i < balls.Count; i++)
        {
            ArkanoidBall ball = balls[i];
            if (ball != null && ball.IsAttachedToPaddle)
            {
                ball.LaunchFromPaddle();
                launchedAnyBall = true;
            }
        }

        if (launchedAnyBall)
        {
            roundState = RoundState.Playing;
            infoMessage = string.Empty;
            infoTimer = 0f;
        }
    }

    private void SpawnAttachedBall(float localOffsetX)
    {
        if (ballsRoot == null)
        {
            return;
        }

        GameObject ballObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        RemoveDefaultCollider(ballObject);
        ballObject.name = "Arkanoid_Ball";
        ballObject.transform.SetParent(ballsRoot, false);

        ArkanoidBall ball = ballObject.AddComponent<ArkanoidBall>();
        ball.Initialize(this, ballRadius);
        ball.AttachToPaddle(localOffsetX);
        RegisterBall(ball);
    }

    private void SpawnExtraBall(Vector3 worldPosition, Vector2 direction)
    {
        if (ballsRoot == null)
        {
            return;
        }

        GameObject ballObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        RemoveDefaultCollider(ballObject);
        ballObject.name = "Arkanoid_Ball_Extra";
        ballObject.transform.SetParent(ballsRoot, false);
        ballObject.transform.position = worldPosition;

        ArkanoidBall ball = ballObject.AddComponent<ArkanoidBall>();
        ball.Initialize(this, ballRadius);
        ball.Launch(direction);
        RegisterBall(ball);
    }

    private void SpawnMultiBall()
    {
        ArkanoidBall sourceBall = null;

        for (int i = 0; i < balls.Count; i++)
        {
            if (balls[i] != null)
            {
                sourceBall = balls[i];
                break;
            }
        }

        if (sourceBall == null)
        {
            return;
        }

        if (!sourceBall.IsLaunched)
        {
            sourceBall.LaunchFromPaddle();
            roundState = RoundState.Playing;
        }

        Vector2 baseDirection = sourceBall.Direction;
        if (baseDirection.sqrMagnitude < 0.01f)
        {
            baseDirection = new Vector2(0.2f, 1f).normalized;
        }

        SpawnExtraBall(sourceBall.transform.position + new Vector3(0.18f, 0f, 0f), Rotate(baseDirection, 25f));
        SpawnExtraBall(sourceBall.transform.position + new Vector3(-0.18f, 0f, 0f), Rotate(baseDirection, -25f));
    }

    private void BuildBricks()
    {
        if (bricksRoot == null)
        {
            return;
        }

        float totalWidth = brickColumns * brickScale.x + (brickColumns - 1) * brickGapX;
        float startX = -totalWidth * 0.5f + brickScale.x * 0.5f;
        int powerUpCursor = 0;
        ArkanoidPowerUpType[] pattern =
        {
            ArkanoidPowerUpType.WidePaddle,
            ArkanoidPowerUpType.StickyPaddle,
            ArkanoidPowerUpType.MultiBall,
            ArkanoidPowerUpType.SlowBall
        };

        for (int row = 0; row < brickRows; row++)
        {
            for (int column = 0; column < brickColumns; column++)
            {
                GameObject brickObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                RemoveDefaultCollider(brickObject);
                brickObject.transform.SetParent(bricksRoot, false);

                float x = startX + column * (brickScale.x + brickGapX);
                float z = bricksStartZ - row * (brickScale.z + brickGapZ);
                brickObject.transform.position = new Vector3(x, 0.4f, z);

                ArkanoidBrick brick = brickObject.AddComponent<ArkanoidBrick>();

                int hitPoints;
                if (row <= 1)
                {
                    hitPoints = 1;
                }
                else if (row <= 3)
                {
                    hitPoints = 2;
                }
                else
                {
                    hitPoints = 3;
                }

                ArkanoidPowerUpType drop = ArkanoidPowerUpType.None;
                bool shouldDrop = (row + column) % 5 == 0;
                if (shouldDrop)
                {
                    drop = pattern[powerUpCursor % pattern.Length];
                    powerUpCursor++;
                }

                brick.Initialize(this, hitPoints, drop, brickScale);
                bricks.Add(brick);
            }
        }
    }

    private void EnsureCamera()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            camera = cameraObject.AddComponent<Camera>();
        }

        camera.fieldOfView = CameraFieldOfView;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.06f, 0.09f, 0.15f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;

        FitCameraToBoard(camera);
        lastKnownScreenSize = new Vector2Int(Screen.width, Screen.height);
    }

    private void EnsureLight()
    {
        Light light = FindAnyObjectByType<Light>();
        if (light == null)
        {
            GameObject lightObject = new GameObject("Directional Light");
            light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
        }

        light.transform.position = new Vector3(0f, 10f, 0f);
        light.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        light.intensity = 1.6f;
        light.color = new Color(1f, 0.97f, 0.92f);
    }

    private void EnsureRoots()
    {
        staticRoot = FindOrCreateRoot("Arkanoid_Static");
        bricksRoot = FindOrCreateRoot("Arkanoid_Bricks");
        ballsRoot = FindOrCreateRoot("Arkanoid_Balls");
        powerUpsRoot = FindOrCreateRoot("Arkanoid_PowerUps");
    }

    private void EnsureBoardVisuals()
    {
        float effectiveTopZ = GetEffectiveTopZ();
        float wallThickness = 0.45f;
        float wallHeight = 0.9f;
        float boardCenterZ = (effectiveTopZ + bottomZ) * 0.5f;

        GameObject boardBase = GetOrCreateStaticPrimitive("BoardBase", PrimitiveType.Cube);
        boardBase.transform.position = new Vector3(0f, -0.22f, boardCenterZ);
        boardBase.transform.localScale = new Vector3(rightX - leftX + 2f, 0.35f, effectiveTopZ - bottomZ + 2f);
        ArkanoidRenderUtil.SetColor(boardBase.GetComponent<Renderer>(), new Color(0.11f, 0.14f, 0.2f));

        CreateWallVisual(
            "WallLeft",
            new Vector3(leftX - wallThickness * 0.5f, 0.45f, boardCenterZ),
            new Vector3(wallThickness, wallHeight, effectiveTopZ - bottomZ + wallThickness));
        CreateWallVisual(
            "WallRight",
            new Vector3(rightX + wallThickness * 0.5f, 0.45f, boardCenterZ),
            new Vector3(wallThickness, wallHeight, effectiveTopZ - bottomZ + wallThickness));
        CreateWallVisual(
            "WallTop",
            new Vector3(0f, 0.45f, effectiveTopZ + wallThickness * 0.5f),
            new Vector3(rightX - leftX + wallThickness * 2f, wallHeight, wallThickness));

        GameObject panel = GetOrCreateStaticPrimitive("BackPanel", PrimitiveType.Cube);
        panel.transform.position = new Vector3(0f, -0.55f, effectiveTopZ + 1.45f);
        panel.transform.localScale = new Vector3(rightX - leftX + 2f, 0.05f, 2.6f);
        ArkanoidRenderUtil.SetColor(panel.GetComponent<Renderer>(), new Color(0.08f, 0.11f, 0.17f));
    }

    private void EnsurePaddle()
    {
        if (paddle != null)
        {
            return;
        }

        Transform existing = staticRoot.Find("Arkanoid_Paddle");
        GameObject paddleObject = existing != null ? existing.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
        RemoveDefaultCollider(paddleObject);
        paddleObject.name = "Arkanoid_Paddle";
        paddleObject.transform.SetParent(staticRoot, false);

        paddle = paddleObject.GetComponent<ArkanoidPaddle>();
        if (paddle == null)
        {
            paddle = paddleObject.AddComponent<ArkanoidPaddle>();
        }

        paddle.Initialize(this, paddleWidth, paddleDepth, paddleZ);
    }

    private void ResetPaddle()
    {
        if (paddle == null)
        {
            return;
        }

        paddle.ResetState();
        paddle.SetWidth(wideTimer > 0f ? widePaddleWidth : paddleWidth);
    }

    private void ResetTemporaryEffects()
    {
        wideTimer = 0f;
        stickyTimer = 0f;
        slowTimer = 0f;
        currentBallSpeedMultiplier = 1f;
        infoMessage = string.Empty;
        infoTimer = 0f;
    }

    private void ClearDynamicObjects()
    {
        ClearChildren(bricksRoot);
        ClearChildren(ballsRoot);
        ClearChildren(powerUpsRoot);
        bricks.Clear();
        balls.Clear();
        powerUps.Clear();
    }

    private void ClearBallsAndPowerUps()
    {
        ClearChildren(ballsRoot);
        ClearChildren(powerUpsRoot);
        balls.Clear();
        powerUps.Clear();
    }

    private void ClearActivePowerUps()
    {
        ClearChildren(powerUpsRoot);
        powerUps.Clear();
        wideTimer = 0f;
        stickyTimer = 0f;
        slowTimer = 0f;
        currentBallSpeedMultiplier = 1f;

        if (paddle != null)
        {
            paddle.SetWidth(paddleWidth);
        }
    }

    private void UpdateTemporaryEffects()
    {
        if (wideTimer > 0f)
        {
            wideTimer -= Time.deltaTime;
            if (wideTimer <= 0f && paddle != null)
            {
                paddle.SetWidth(paddleWidth);
            }
        }

        if (stickyTimer > 0f)
        {
            stickyTimer -= Time.deltaTime;
        }

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f)
            {
                currentBallSpeedMultiplier = 1f;
            }
        }
    }

    private void StopAllBalls()
    {
        for (int i = 0; i < balls.Count; i++)
        {
            if (balls[i] != null)
            {
                balls[i].Freeze();
            }
        }
    }

    private void CleanupNullEntries()
    {
        balls.RemoveAll(ball => ball == null);
        bricks.RemoveAll(brick => brick == null);
        powerUps.RemoveAll(powerUp => powerUp == null);
    }

    private bool HasAttachedBalls()
    {
        for (int i = 0; i < balls.Count; i++)
        {
            if (balls[i] != null && balls[i].IsAttachedToPaddle)
            {
                return true;
            }
        }

        return false;
    }

    private void HideDefaultScenePrimitives()
    {
        GameObject cube = GameObject.Find("Cube");
        if (cube != null)
        {
            cube.SetActive(false);
        }

        GameObject plane = GameObject.Find("Plane");
        if (plane != null)
        {
            plane.SetActive(false);
        }
    }

    private Transform FindOrCreateRoot(string rootName)
    {
        GameObject existing = GameObject.Find(rootName);
        if (existing != null)
        {
            return existing.transform;
        }

        GameObject root = new GameObject(rootName);
        return root.transform;
    }

    private void CreateWallVisual(string name, Vector3 position, Vector3 scale)
    {
        GameObject wall = GetOrCreateStaticPrimitive(name, PrimitiveType.Cube);
        wall.transform.position = position;
        wall.transform.localScale = scale;
        ArkanoidRenderUtil.SetColor(wall.GetComponent<Renderer>(), new Color(0.16f, 0.23f, 0.35f));
    }

    private GameObject GetOrCreateStaticPrimitive(string name, PrimitiveType primitiveType)
    {
        Transform existing = staticRoot.Find(name);
        GameObject gameObject = existing != null ? existing.gameObject : GameObject.CreatePrimitive(primitiveType);

        gameObject.name = name;
        gameObject.transform.SetParent(staticRoot, false);
        RemoveDefaultCollider(gameObject);
        return gameObject;
    }

    private static void ClearChildren(Transform root)
    {
        if (root == null)
        {
            return;
        }

        for (int i = root.childCount - 1; i >= 0; i--)
        {
            DestroyUnityObject(root.GetChild(i).gameObject);
        }
    }

    private static void RemoveDefaultCollider(GameObject gameObject)
    {
        Collider collider = gameObject.GetComponent<Collider>();
        if (collider != null)
        {
            DestroyUnityObject(collider);
        }
    }

    private float GetEffectiveTopZ()
    {
        float topBrickFront = bricksStartZ + brickScale.z * 0.5f;
        return Mathf.Max(topZ, topBrickFront + topBrickWallGap);
    }

    private void RefreshCameraIfNeeded()
    {
        Vector2Int currentScreenSize = new Vector2Int(Screen.width, Screen.height);
        if (currentScreenSize == lastKnownScreenSize)
        {
            return;
        }

        EnsureCamera();
    }

    private void FitCameraToBoard(Camera camera)
    {
        float effectiveTopZ = GetEffectiveTopZ();
        float centerZ = (bottomZ + effectiveTopZ) * 0.5f;
        Vector3 focusPoint = new Vector3(0f, 0.3f, centerZ);
        Quaternion rotation = Quaternion.Euler(CameraPitch, 0f, 0f);
        Quaternion inverseRotation = Quaternion.Inverse(rotation);

        float minX = leftX - CameraPaddingX;
        float maxX = rightX + CameraPaddingX;
        float minZ = bottomZ - CameraPaddingBack;
        float maxZ = effectiveTopZ + CameraPaddingFront;

        Vector3[] fitPoints =
        {
            new Vector3(minX, CameraMinY, minZ),
            new Vector3(minX, CameraMinY, maxZ),
            new Vector3(minX, CameraMaxY, minZ),
            new Vector3(minX, CameraMaxY, maxZ),
            new Vector3(maxX, CameraMinY, minZ),
            new Vector3(maxX, CameraMinY, maxZ),
            new Vector3(maxX, CameraMaxY, minZ),
            new Vector3(maxX, CameraMaxY, maxZ)
        };

        float verticalHalfFov = camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float horizontalHalfFov = Mathf.Atan(Mathf.Tan(verticalHalfFov) * Mathf.Max(camera.aspect, 0.01f));
        float tanVertical = Mathf.Tan(verticalHalfFov);
        float tanHorizontal = Mathf.Tan(horizontalHalfFov);
        float requiredDistance = 0f;

        for (int i = 0; i < fitPoints.Length; i++)
        {
            Vector3 localPoint = inverseRotation * (fitPoints[i] - focusPoint);
            float distanceForHeight = Mathf.Abs(localPoint.y) / tanVertical - localPoint.z;
            float distanceForWidth = Mathf.Abs(localPoint.x) / tanHorizontal - localPoint.z;
            requiredDistance = Mathf.Max(requiredDistance, distanceForHeight, distanceForWidth);
        }

        requiredDistance = Mathf.Max(requiredDistance + CameraDistancePadding, 1f);
        Vector3 forward = rotation * Vector3.forward;

        camera.transform.rotation = rotation;
        camera.transform.position = focusPoint - forward * requiredDistance;
    }

    private static void DestroyUnityObject(Object target)
    {
        if (target == null)
        {
            return;
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            DestroyImmediate(target);
            return;
        }
#endif

        Destroy(target);
    }

    private void ShowInfo(string message, float duration)
    {
        infoMessage = message;
        infoTimer = duration;
    }

    private static Vector2 Rotate(Vector2 vector, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float sin = Mathf.Sin(radians);
        float cos = Mathf.Cos(radians);
        return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos).normalized;
    }
}
