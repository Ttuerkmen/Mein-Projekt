using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ArkanoidPaddle : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 11f;

    private ArkanoidGameManager manager;
    private float baseWidth;
    private float currentWidth;
    private float depth;
    private float zPosition;

    public float HalfWidth => currentWidth * 0.5f;
    public float HalfHeight => transform.localScale.y * 0.5f;
    public float HalfDepth => depth * 0.5f;

    public void Initialize(ArkanoidGameManager gameManager, float width, float paddleDepth, float positionZ)
    {
        manager = gameManager;
        baseWidth = width;
        depth = paddleDepth;
        zPosition = positionZ;
        currentWidth = width;

        transform.position = new Vector3(0f, 0.35f, zPosition);
        transform.localScale = new Vector3(currentWidth, 0.5f, depth);

        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null)
        {
            ArkanoidRenderUtil.SetColor(renderer, new Color(0.9f, 0.92f, 0.3f));
        }
    }

    public void ResetState()
    {
        currentWidth = baseWidth;
        transform.position = new Vector3(0f, 0.35f, zPosition);
        transform.localScale = new Vector3(currentWidth, 0.5f, depth);
    }

    public void SetWidth(float width)
    {
        currentWidth = Mathf.Max(1.2f, width);
        transform.localScale = new Vector3(currentWidth, 0.5f, depth);

        Vector3 position = transform.position;
        float clampedX = Mathf.Clamp(position.x, manager.LeftX + HalfWidth, manager.RightX - HalfWidth);
        transform.position = new Vector3(clampedX, position.y, zPosition);
    }

    private void Update()
    {
        if (manager == null || manager.GameEnded || Keyboard.current == null)
        {
            return;
        }

        float input = 0f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
        {
            input -= 1f;
        }

        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
        {
            input += 1f;
        }

        if (Mathf.Abs(input) <= 0.001f)
        {
            return;
        }

        Vector3 position = transform.position;
        position.x += input * moveSpeed * Time.deltaTime;
        position.x = Mathf.Clamp(position.x, manager.LeftX + HalfWidth, manager.RightX - HalfWidth);
        position.z = zPosition;
        transform.position = position;
    }
}
