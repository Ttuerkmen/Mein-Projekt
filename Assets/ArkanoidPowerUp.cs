using UnityEngine;

public sealed class ArkanoidPowerUp : MonoBehaviour
{
    [SerializeField] private float fallSpeed = 3.2f;
    [SerializeField] private float rotationSpeed = 120f;

    private ArkanoidGameManager manager;
    private ArkanoidPowerUpType powerUpType;
    private float width = 0.6f;
    private float depth = 0.6f;

    public void Initialize(ArkanoidGameManager gameManager, ArkanoidPowerUpType type)
    {
        manager = gameManager;
        powerUpType = type;
        transform.localScale = new Vector3(width, 0.4f, depth);

        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null)
        {
            ArkanoidRenderUtil.SetColor(renderer, GetColor(type));
        }

        manager.RegisterPowerUp(this);
    }

    private void Update()
    {
        if (manager == null || manager.GameEnded)
        {
            DestroySelf();
            return;
        }

        transform.position += new Vector3(0f, 0f, -fallSpeed * Time.deltaTime);
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.World);

        if (TryCollect())
        {
            manager.ApplyPowerUp(powerUpType);
            DestroySelf();
            return;
        }

        if (transform.position.z < manager.BottomZ - 1f)
        {
            DestroySelf();
        }
    }

    private bool TryCollect()
    {
        ArkanoidPaddle paddle = manager.Paddle;
        if (paddle == null)
        {
            return false;
        }

        Vector3 paddlePosition = paddle.transform.position;
        float minX = paddlePosition.x - paddle.HalfWidth;
        float maxX = paddlePosition.x + paddle.HalfWidth;
        float minZ = paddlePosition.z - paddle.HalfDepth;
        float maxZ = paddlePosition.z + paddle.HalfDepth + 0.4f;
        Vector3 position = transform.position;

        return position.x >= minX - width * 0.5f &&
               position.x <= maxX + width * 0.5f &&
               position.z >= minZ - depth * 0.5f &&
               position.z <= maxZ + depth * 0.5f;
    }

    private void DestroySelf()
    {
        if (manager != null)
        {
            manager.UnregisterPowerUp(this);
        }

        Destroy(gameObject);
    }

    private static Color GetColor(ArkanoidPowerUpType type)
    {
        switch (type)
        {
            case ArkanoidPowerUpType.WidePaddle:
                return new Color(0.3f, 0.95f, 0.42f);
            case ArkanoidPowerUpType.StickyPaddle:
                return new Color(1f, 0.76f, 0.22f);
            case ArkanoidPowerUpType.MultiBall:
                return new Color(0.32f, 0.92f, 1f);
            case ArkanoidPowerUpType.SlowBall:
                return new Color(1f, 0.38f, 0.62f);
            default:
                return Color.white;
        }
    }
}
