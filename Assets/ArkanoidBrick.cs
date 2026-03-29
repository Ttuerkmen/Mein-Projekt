using UnityEngine;

public sealed class ArkanoidBrick : MonoBehaviour
{
    private ArkanoidGameManager manager;
    private Renderer cachedRenderer;
    private ArkanoidPowerUpType dropType;
    private int hitPoints;
    private bool destroyed;

    public float HalfWidth => transform.localScale.x * 0.5f;
    public float HalfDepth => transform.localScale.z * 0.5f;

    public void Initialize(ArkanoidGameManager gameManager, int maxHitPoints, ArkanoidPowerUpType powerUpType, Vector3 scale)
    {
        manager = gameManager;
        hitPoints = Mathf.Clamp(maxHitPoints, 1, 3);
        dropType = powerUpType;
        transform.localScale = scale;
        gameObject.name = $"Brick_{hitPoints}HP";

        cachedRenderer = GetComponent<Renderer>();
        UpdateColor();
    }

    public void Hit()
    {
        if (destroyed)
        {
            return;
        }

        hitPoints--;

        if (hitPoints > 0)
        {
            manager.AddScore(25);
            UpdateColor();
            return;
        }

        destroyed = true;
        manager.AddScore(100);
        manager.SpawnPowerUp(dropType, transform.position);
        manager.NotifyBrickDestroyed(this);
        Destroy(gameObject);
    }

    private void UpdateColor()
    {
        if (cachedRenderer == null)
        {
            cachedRenderer = GetComponent<Renderer>();
        }

        if (cachedRenderer == null)
        {
            return;
        }

        Color color;
        switch (hitPoints)
        {
            case 1:
                color = new Color(1f, 0.43f, 0.28f);
                break;
            case 2:
                color = new Color(0.24f, 0.78f, 0.95f);
                break;
            default:
                color = new Color(0.82f, 0.36f, 0.98f);
                break;
        }

        ArkanoidRenderUtil.SetColor(cachedRenderer, color);
    }
}
