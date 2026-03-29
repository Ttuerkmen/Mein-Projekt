using UnityEngine;

public sealed class ArkanoidBall : MonoBehaviour
{
    private const float PaddleAttachDepthGap = 0.05f;
    private const float BallTravelHeight = 0.35f;

    private ArkanoidGameManager manager;
    private Vector2 direction = new Vector2(0.2f, 1f).normalized;
    private float radius;
    private float paddleOffsetX;
    private bool attachedToPaddle;
    private bool frozen;

    public Vector2 Direction => direction;
    public bool IsAttachedToPaddle => attachedToPaddle;
    public bool IsLaunched => !attachedToPaddle && !frozen;

    public void Initialize(ArkanoidGameManager gameManager, float ballRadius)
    {
        manager = gameManager;
        radius = ballRadius;
        transform.localScale = Vector3.one * (radius * 2f);

        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null)
        {
            ArkanoidRenderUtil.SetColor(renderer, new Color(1f, 0.96f, 0.92f));
        }
    }

    public void AttachToPaddle(float localOffsetX)
    {
        paddleOffsetX = localOffsetX;
        attachedToPaddle = true;
        frozen = false;
        SnapToPaddle();
    }

    public void LaunchFromPaddle()
    {
        attachedToPaddle = false;
        frozen = false;

        float normalizedX = 0f;
        if (manager.Paddle != null && manager.Paddle.HalfWidth > 0.001f)
        {
            normalizedX = Mathf.Clamp(paddleOffsetX / manager.Paddle.HalfWidth, -1f, 1f);
        }

        direction = NormalizeDirection(new Vector2(normalizedX * 0.9f, 1f));
    }

    public void Launch(Vector2 launchDirection)
    {
        attachedToPaddle = false;
        frozen = false;
        direction = NormalizeDirection(launchDirection);
    }

    public void Freeze()
    {
        frozen = true;
    }

    private void Update()
    {
        if (manager == null || frozen)
        {
            return;
        }

        if (attachedToPaddle)
        {
            SnapToPaddle();
            return;
        }

        MoveBall(Time.deltaTime);
    }

    private void MoveBall(float deltaTime)
    {
        float speed = manager.BaseBallSpeed * manager.CurrentBallSpeedMultiplier;
        Vector2 frameMovement = direction * speed * deltaTime;
        int steps = Mathf.Max(1, Mathf.CeilToInt(frameMovement.magnitude / 0.15f));
        Vector2 step = frameMovement / steps;

        for (int i = 0; i < steps; i++)
        {
            Vector2 position = GetXZPosition();
            position += step;

            if (position.x - radius < manager.LeftX)
            {
                position.x = manager.LeftX + radius;
                direction.x *= -1f;
                step.x *= -1f;
            }
            else if (position.x + radius > manager.RightX)
            {
                position.x = manager.RightX - radius;
                direction.x *= -1f;
                step.x *= -1f;
            }

            if (position.y + radius > manager.TopZ)
            {
                position.y = manager.TopZ - radius;
                direction.y *= -1f;
                step.y *= -1f;
            }

            SetXZPosition(position);

            if (TryBounceFromPaddle())
            {
                continue;
            }

            if (TryBounceFromBrick())
            {
                continue;
            }

            if (position.y - radius < manager.BottomZ)
            {
                manager.NotifyBallLost(this);
                return;
            }
        }
    }

    private bool TryBounceFromPaddle()
    {
        ArkanoidPaddle paddle = manager.Paddle;
        if (paddle == null || direction.y >= 0f)
        {
            return false;
        }

        Vector2 position = GetXZPosition();
        Vector2 min = new Vector2(paddle.transform.position.x - paddle.HalfWidth, paddle.transform.position.z - paddle.HalfDepth);
        Vector2 max = new Vector2(paddle.transform.position.x + paddle.HalfWidth, paddle.transform.position.z + paddle.HalfDepth);

        if (!CircleIntersectsRect(position, min, max, out _))
        {
            return false;
        }

        position.y = max.y + radius + 0.01f;
        SetXZPosition(position);

        float hitOffset = Mathf.Clamp((position.x - paddle.transform.position.x) / paddle.HalfWidth, -1f, 1f);

        if (manager.StickyModeActive)
        {
            AttachToPaddle(hitOffset * paddle.HalfWidth * 0.9f);
            return true;
        }

        direction = NormalizeDirection(new Vector2(hitOffset * 0.95f, 1f));
        return true;
    }

    private bool TryBounceFromBrick()
    {
        for (int i = 0; i < manager.Bricks.Count; i++)
        {
            ArkanoidBrick brick = manager.Bricks[i];
            if (brick == null)
            {
                continue;
            }

            Vector2 position = GetXZPosition();
            Vector2 min = new Vector2(brick.transform.position.x - brick.HalfWidth, brick.transform.position.z - brick.HalfDepth);
            Vector2 max = new Vector2(brick.transform.position.x + brick.HalfWidth, brick.transform.position.z + brick.HalfDepth);

            if (!CircleIntersectsRect(position, min, max, out Vector2 normal))
            {
                continue;
            }

            if (normal.sqrMagnitude < 0.001f)
            {
                normal = Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
                    ? new Vector2(Mathf.Sign(direction.x), 0f)
                    : new Vector2(0f, Mathf.Sign(direction.y));
            }

            Vector2 correctedPosition = position + normal * 0.06f;
            SetXZPosition(correctedPosition);
            direction = NormalizeDirection(Vector2.Reflect(direction, normal));
            brick.Hit();
            return true;
        }

        return false;
    }

    private bool CircleIntersectsRect(Vector2 position, Vector2 min, Vector2 max, out Vector2 normal)
    {
        float closestX = Mathf.Clamp(position.x, min.x, max.x);
        float closestY = Mathf.Clamp(position.y, min.y, max.y);
        Vector2 closestPoint = new Vector2(closestX, closestY);
        Vector2 delta = position - closestPoint;

        if (delta.sqrMagnitude > radius * radius)
        {
            normal = Vector2.zero;
            return false;
        }

        if (delta.sqrMagnitude > 0.0001f)
        {
            normal = delta.normalized;
            return true;
        }

        float leftDistance = Mathf.Abs(position.x - min.x);
        float rightDistance = Mathf.Abs(max.x - position.x);
        float bottomDistance = Mathf.Abs(position.y - min.y);
        float topDistance = Mathf.Abs(max.y - position.y);

        float smallestDistance = leftDistance;
        normal = Vector2.left;

        if (rightDistance < smallestDistance)
        {
            smallestDistance = rightDistance;
            normal = Vector2.right;
        }

        if (bottomDistance < smallestDistance)
        {
            smallestDistance = bottomDistance;
            normal = Vector2.down;
        }

        if (topDistance < smallestDistance)
        {
            normal = Vector2.up;
        }

        return true;
    }

    private void SnapToPaddle()
    {
        ArkanoidPaddle paddle = manager.Paddle;
        if (paddle == null)
        {
            return;
        }

        float clampedOffset = Mathf.Clamp(paddleOffsetX, -paddle.HalfWidth + radius, paddle.HalfWidth - radius);
        Vector3 paddlePosition = paddle.transform.position;
        transform.position = new Vector3(
            paddlePosition.x + clampedOffset,
            BallTravelHeight,
            paddlePosition.z + paddle.HalfDepth + radius + PaddleAttachDepthGap);
    }

    private Vector2 GetXZPosition()
    {
        Vector3 position = transform.position;
        return new Vector2(position.x, position.z);
    }

    private void SetXZPosition(Vector2 xz)
    {
        transform.position = new Vector3(xz.x, BallTravelHeight, xz.y);
    }

    private static Vector2 NormalizeDirection(Vector2 value)
    {
        Vector2 normalized = value.sqrMagnitude < 0.0001f ? new Vector2(0f, 1f) : value.normalized;

        if (Mathf.Abs(normalized.y) < 0.35f)
        {
            normalized.y = Mathf.Sign(normalized.y == 0f ? 1f : normalized.y) * 0.35f;
            normalized = normalized.normalized;
        }

        return normalized;
    }
}
