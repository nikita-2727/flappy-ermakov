using System.Collections.Generic;
using UnityEngine;

public class CarrotsGenerator : MonoBehaviour
{
    [Header("Префаб")]
    [SerializeField] private CarrotPair carrotPrefab;

    [Header("Механики: с какого счёта начинаются")]
    [Tooltip("С какого счёта могут появляться фантомные морковки. 0 — с самого начала.")]
    [Min(0f)] [SerializeField] private float phantomScoreThreshold = 100f;
    [Tooltip("С какого счёта начинается динамический проход. 0 — с самого начала.")]
    [Min(0f)] [SerializeField] private float dynamicGapScoreThreshold = 200f;
    [Tooltip("С какого счёта появляется одиночная летящая морковка. 0 — с самого начала.")]
    [Min(0f)] [SerializeField] private float flyingCarrotScoreThreshold = 300f;

    [Header("Позиция спавна")]
    [SerializeField] private float spawnX = 10f;
    [SerializeField] private float centerRange = 1.0f;

    [Header("Проход от музыки")]
    [SerializeField] private float wideGap = 3.45f;
    [SerializeField] private float narrowGap = 2.2f;
    [SerializeField] private float gapJitter = 0.12f;
    [SerializeField] private float difficultyGapReduction = 0.25f;
    [SerializeField] private float absoluteMinGap = 2.2f;
    [SerializeField] private float maxGapLimit = 3.6f;

    [Header("Расстояние между парами")]
    [SerializeField] private float minSpacing = 4.2f;
    [SerializeField] private float maxSpacing = 5.6f;
    [SerializeField] private float minInterval = 0.5f;
    [SerializeField] private float firstSpawnDelay = 0.9f;

    [Header("Рампа сложности")]
    [SerializeField] private float difficultyScore = 60f;
    [SerializeField] private float endSpacingMin = 3.2f;
    [SerializeField] private float endSpacingMax = 4.2f;

    [Header("Вертикальные режимы")]
    [SerializeField] private float verticalCenterRange = 2.2f;
    [SerializeField] private float verticalSpawnDistance = 11f;
    [SerializeField] private float verticalSpeedMultiplier = 0.6f;
    [SerializeField] private float verticalMaxSpeed = 5.2f;
    [SerializeField] private float verticalGapBonus = 0.5f;
    [SerializeField] private float verticalMinSpacing = 6.5f;
    [SerializeField] private float verticalMaxSpacing = 8.5f;
    [SerializeField] private float verticalMinInterval = 1f;

    [Header("Первый спавн после переворота")]
    [SerializeField] private float firstSpawnOffset = 1.2f;
    [SerializeField] private float verticalFirstSpawnOffset = 5.5f;

    [Header("Фантомная морковка")]
    [Range(0f, 1f)] [SerializeField] private float phantomChance = 0.25f;
    [SerializeField] private float phantomTriggerDistance = 3.5f;

    [Header("Динамический проход")]
    [SerializeField] private float dynamicCenterAmplitude = 0.9f;
    [SerializeField] private float dynamicGapAmplitude = 0.3f;
    [SerializeField] private float dynamicOscillationSpeed = 1.6f;

    [Header("Одиночная пролетающая морковка")]
    [SerializeField] private float flyingCarrotStartDelay = 1.4f;
    [SerializeField] private float flyingCarrotMinInterval = 4.5f;
    [SerializeField] private float flyingCarrotMaxInterval = 7f;
    [SerializeField] private float flyingCarrotSpeedMultiplier = 1.15f;
    [SerializeField] private float flyingCarrotMinSpeed = 6.2f;
    [SerializeField] private float flyingCarrotMaxSpeed = 10.5f;
    [SerializeField] private float flyingCarrotVerticalMinSpeed = 5f;
    [SerializeField] private float flyingCarrotVerticalMaxSpeed = 8f;
    [Tooltip("Зазор между летящей морковкой и кромкой целевого прохода.")]
    [SerializeField] private float flyingCarrotGapClearance = 0.25f;
    [Tooltip("Насколько глубже края спавна пар появляется летящая морковка в вертикали, чтобы догнать середину между парой и предыдущей.")]
    [SerializeField] private float flyingCarrotVerticalSpawnBehind = 2f;
    [SerializeField] private float flyingWorldX = 9f;
    [SerializeField] private float flyingWorldY = 5f;

    private readonly List<CarrotPair> activePairs = new List<CarrotPair>();
    private float timer;
    private bool spawning;
    private bool firstSpawn;
    private bool lastWasPhantom;
    private bool flyingArmed;
    private float flyingTimer;
    private GameObject activeFlyingCarrot;

    public void Begin()
    {
        BeginWithDelay(firstSpawnDelay);
    }

    /// <summary>
    /// Первая пара появляется сразу, ещё во время переворота.
    /// </summary>
    public void BeginImmediate()
    {
        BeginWithDelay(0f);
    }

    private void BeginWithDelay(float delay)
    {
        spawning = true;
        timer = Mathf.Max(0f, delay);
        firstSpawn = true;
        lastWasPhantom = false;
        flyingArmed = false;
        flyingTimer = flyingCarrotStartDelay;
    }

    public void Stop()
    {
        spawning = false;
    }

    public void ClearAll()
    {
        for (int i = 0; i < activePairs.Count; i++)
        {
            if (activePairs[i] != null) Destroy(activePairs[i].gameObject);
        }

        activePairs.Clear();

        if (activeFlyingCarrot != null)
        {
            Destroy(activeFlyingCarrot);
            activeFlyingCarrot = null;
        }
    }

    private void Update()
    {
        if (!spawning) return;
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnPair();
        }

        UpdateFlyingCarrot(Time.deltaTime);
    }

    private void UpdateFlyingCarrot(float deltaTime)
    {
        if (activeFlyingCarrot != null) return;
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.Score < flyingCarrotScoreThreshold) return;

        if (!flyingArmed)
        {
            flyingArmed = true;
            flyingTimer = flyingCarrotStartDelay;
        }

        flyingTimer -= deltaTime;
        // Сама морковка создаётся в момент спавна пары, чтобы рассчитать
        // траекторию относительно её движущегося целевого прохода.
    }

    private void TrySpawnFlyingCarrot(
        PerspectiveMode mode,
        CarrotPair newPair,
        CarrotPair previousPair,
        bool vertical)
    {
        if (activeFlyingCarrot != null || GameManager.Instance == null) return;
        if (GameManager.Instance.Score < flyingCarrotScoreThreshold) return;
        if (newPair == null || newPair.IsPhantomPending) return;

        if (!flyingArmed)
        {
            flyingArmed = true;
            flyingTimer = flyingCarrotStartDelay;
        }

        if (flyingTimer > 0f) return;
        if (vertical && previousPair == null) return;

        float currentSpeed = SpeedController.Instance != null
            ? Mathf.Max(0.1f, SpeedController.Instance.CurrentSpeed)
            : 4f;

        Vector2 startPosition;
        Vector2 velocity;
        float destroyDistance;

        if (vertical)
        {
            if (!ComputeVerticalTrajectory(newPair, previousPair, mode, currentSpeed,
                    out startPosition, out velocity, out destroyDistance))
            {
                return;
            }
        }
        else
        {
            ComputeHorizontalTrajectory(newPair, mode, currentSpeed,
                out startPosition, out velocity, out destroyDistance);
        }

        GameObject go = new GameObject("FlyingCarrot");
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();

        SpriteRenderer template = carrotPrefab != null ? carrotPrefab.GetComponentInChildren<SpriteRenderer>(true) : null;
        if (template != null)
        {
            renderer.sprite = template.sprite;
            renderer.sharedMaterial = template.sharedMaterial;
            renderer.sortingLayerID = template.sortingLayerID;
        }
        renderer.sortingOrder = 3;
        renderer.flipY = true;
        renderer.color = Color.white;

        go.transform.localScale = new Vector3(1.6f, 2.4f, 1f);
        float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        BoxCollider2D collider = go.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.size = new Vector2(0.40f, 0.9f);
        collider.offset = Vector2.zero;

        Rigidbody2D body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.useFullKinematicContacts = true;

        FlyingCarrot flying = go.AddComponent<FlyingCarrot>();
        flying.Configure(startPosition, velocity, destroyDistance);

        activeFlyingCarrot = go;
        flyingTimer = Random.Range(flyingCarrotMinInterval, flyingCarrotMaxInterval);
    }

    private void ComputeHorizontalTrajectory(
        CarrotPair newPair,
        PerspectiveMode mode,
        float currentSpeed,
        out Vector2 startPosition,
        out Vector2 velocity,
        out float destroyDistance)
    {
        const float flyerHalfThickness = 0.32f;

        float flowSign = mode == PerspectiveMode.Mirror ? 1f : -1f;
        float flyerSpeed = Mathf.Clamp(
            currentSpeed * flyingCarrotSpeedMultiplier,
            flyingCarrotMinSpeed,
            flyingCarrotMaxSpeed);
        float minDifferentSpeed = currentSpeed + Mathf.Max(0.8f, currentSpeed * 0.08f);
        if (flyerSpeed < minDifferentSpeed) flyerSpeed = minDifferentSpeed;

        float startX = -flowSign * (flyingWorldX + 2f);
        float playerX = 0f;

        // Кто из пар окажется у игрока, когда морковка долетит до линии игрока.
        float reachPlayerTime = Mathf.Abs(startX - playerX) / Mathf.Max(0.1f, flyerSpeed);
        CarrotPair targetPair = PickHorizontalTargetPair(newPair, flowSign, currentSpeed, reachPlayerTime);

        // Точное время встречи с выбранной парой при собственной скорости морковки.
        float pairX = targetPair.transform.position.x;
        float pairVx = flowSign * currentSpeed;
        float flyerVx = flowSign * flyerSpeed;
        float relativeVx = pairVx - flyerVx;
        float catchTime = Mathf.Abs(relativeVx) > 0.001f
            ? (startX - pairX) / relativeVx
            : reachPlayerTime;
        if (catchTime < 0.05f || catchTime > 8f)
        {
            targetPair = newPair;
        }

        // Высота вне зоны гэпа целевой пары: снаружи верхней или нижней кромки
        // с учётом динамического центра и динамического размера прохода.
        int side = Random.value < 0.5f ? 1 : -1;
        float targetY = targetPair.GetOutsideGapY(
            flyerHalfThickness,
            flyingCarrotGapClearance,
            side);

        startPosition = new Vector2(startX, targetY);
        velocity = new Vector2(flowSign * flyerSpeed, 0f);
        destroyDistance = Mathf.Abs(startX) + flyingWorldX + 2.8f;
    }

    private CarrotPair PickHorizontalTargetPair(
        CarrotPair fallback,
        float flowSign,
        float currentSpeed,
        float reachPlayerTime)
    {
        CarrotPair best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < activePairs.Count; i++)
        {
            CarrotPair candidate = activePairs[i];
            if (candidate == null || candidate.IsPhantomPending) continue;

            float predictedX = candidate.transform.position.x + flowSign * currentSpeed * reachPlayerTime;
            float distance = Mathf.Abs(predictedX);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best != null ? best : fallback;
    }

    private bool ComputeVerticalTrajectory(
        CarrotPair targetPair,
        CarrotPair neighborPair,
        PerspectiveMode mode,
        float currentSpeed,
        out Vector2 startPosition,
        out Vector2 velocity,
        out float destroyDistance)
    {
        float flowSign = mode == PerspectiveMode.Fall ? 1f : -1f;
        float pairSpeed = currentSpeed * verticalSpeedMultiplier;
        float flyerSpeed = Mathf.Clamp(
            currentSpeed,
            flyingCarrotVerticalMinSpeed,
            flyingCarrotVerticalMaxSpeed);
        flyerSpeed = Mathf.Max(flyerSpeed, pairSpeed * 1.5f);

        float startY = -flowSign * (verticalSpawnDistance + flyingCarrotVerticalSpawnBehind);
        float startX = targetPair.PredictCenterAt(Time.time);
        startPosition = new Vector2(startX, startY);

        // Целевая точка — середина между новой парой и предыдущей,
        // выровненная по центру прохода новой пары.
        float midpointY = (targetPair.transform.position.y + neighborPair.transform.position.y) * 0.5f;
        float pairVy = flowSign * pairSpeed;

        float time = Vector2.Distance(
            startPosition,
            new Vector2(targetPair.PredictCenterAt(Time.time), midpointY)) / Mathf.Max(0.1f, flyerSpeed);

        Vector2 targetPoint = new Vector2(startX, midpointY);
        for (int i = 0; i < 12; i++)
        {
            float targetTime = Time.time + time;
            targetPoint = new Vector2(
                targetPair.PredictCenterAt(targetTime),
                midpointY + pairVy * time);

            float nextTime = Vector2.Distance(startPosition, targetPoint) / Mathf.Max(0.1f, flyerSpeed);
            if (Mathf.Abs(nextTime - time) < 0.0005f)
            {
                time = nextTime;
                break;
            }

            time = nextTime;
        }

        if (time < 0.05f)
        {
            velocity = new Vector2(0f, flowSign * flyerSpeed);
            destroyDistance = Mathf.Abs(startY) + flyingWorldY + 2.8f;
            return false;
        }

        targetPoint = new Vector2(
            targetPair.PredictCenterAt(Time.time + time),
            midpointY + pairVy * time);
        Vector2 toTarget = targetPoint - startPosition;
        if (toTarget.sqrMagnitude < 0.0001f)
        {
            velocity = new Vector2(0f, flowSign * flyerSpeed);
            destroyDistance = Mathf.Abs(startY) + flyingWorldY + 2.8f;
            return false;
        }

        velocity = toTarget.normalized * flyerSpeed;
        destroyDistance = Mathf.Abs(startY) + flyingWorldY + 2.8f;
        return true;
    }

    private void SpawnPair()
    {
        PerspectiveMode mode = PerspectiveDirector.Instance != null
            ? PerspectiveDirector.Instance.CurrentMode
            : PerspectiveMode.Normal;

        float difficulty = 0f;
        if (GameManager.Instance != null && difficultyScore > 0.01f)
        {
            difficulty = Mathf.Clamp01(GameManager.Instance.Score / difficultyScore);
        }

        bool vertical = mode == PerspectiveMode.Fall || mode == PerspectiveMode.Rise;
        float gap = CalculateGap(difficulty, mode);
        Vector3 spawnPosition;
        CarrotDirection direction;
        float speedScale = 1f;

        bool wasFirstSpawn = firstSpawn;

        CarrotPair pair;
        if (vertical)
        {
            float centerX = firstSpawn ? 0f : Random.Range(-verticalCenterRange, verticalCenterRange);
            float distance = firstSpawn
                ? Mathf.Max(5.5f, verticalSpawnDistance - verticalFirstSpawnOffset)
                : verticalSpawnDistance;
            float spawnY = mode == PerspectiveMode.Fall ? -distance : distance;
            direction = mode == PerspectiveMode.Fall ? CarrotDirection.Up : CarrotDirection.Down;

            spawnPosition = new Vector3(centerX, spawnY, 0f);
            pair = Instantiate(carrotPrefab, spawnPosition, Quaternion.identity);
            pair.SetupVertical(gap, centerX, direction);
            speedScale = verticalSpeedMultiplier;
        }
        else
        {
            float centerY = firstSpawn ? 0f : Random.Range(-centerRange, centerRange);
            bool mirrored = mode == PerspectiveMode.Mirror;
            direction = mirrored ? CarrotDirection.Right : CarrotDirection.Left;

            float distance = firstSpawn ? Mathf.Max(7.5f, spawnX - firstSpawnOffset) : spawnX;
            spawnPosition = new Vector3(mirrored ? -distance : distance, centerY, 0f);
            pair = Instantiate(carrotPrefab, spawnPosition, Quaternion.identity);
            pair.Setup(gap, centerY, direction);
        }

        CarrotMover mover = pair.GetComponent<CarrotMover>();
        if (mover != null) mover.Configure(direction, speedScale);

        CarrotPair previousPair = null;
        if (vertical)
        {
            for (int i = activePairs.Count - 1; i >= 0; i--)
            {
                if (activePairs[i] != null)
                {
                    previousPair = activePairs[i];
                    break;
                }
            }
        }

        activePairs.Add(pair);

        bool dynamicGap = GameManager.Instance != null &&
                          GameManager.Instance.Score >= dynamicGapScoreThreshold;
        if (dynamicGap)
        {
            float centerAmp = vertical ? dynamicCenterAmplitude + 0.2f : dynamicCenterAmplitude;
            pair.EnableDynamicGap(centerAmp, dynamicGapAmplitude, dynamicOscillationSpeed, Random.value * Mathf.PI * 2f);
        }

        bool phantomScoreReached = GameManager.Instance != null &&
                                   GameManager.Instance.Score >= phantomScoreThreshold;
        bool phantom = !wasFirstSpawn && !lastWasPhantom && phantomScoreReached &&
                       Random.value < phantomChance;
        if (phantom)
        {
            pair.MakePhantom(vertical ? verticalCenterRange : centerRange, phantomTriggerDistance);
        }

        lastWasPhantom = phantom;
        firstSpawn = false;

        TrySpawnFlyingCarrot(mode, pair, previousPair, vertical);

        float speed = 4f;
        if (SpeedController.Instance != null)
        {
            speed = Mathf.Max(0.1f, SpeedController.Instance.CurrentSpeed);
        }

        if (vertical) speed = Mathf.Min(verticalMaxSpeed, speed * verticalSpeedMultiplier);

        float currentSpacingMin;
        float currentSpacingMax;
        float currentMinInterval;

        if (vertical)
        {
            currentSpacingMin = verticalMinSpacing;
            currentSpacingMax = verticalMaxSpacing;
            currentMinInterval = verticalMinInterval;
        }
        else
        {
            currentSpacingMin = Mathf.Lerp(minSpacing, endSpacingMin, difficulty);
            currentSpacingMax = Mathf.Lerp(maxSpacing, endSpacingMax, difficulty);
            currentMinInterval = minInterval;
        }

        float spacing = Random.Range(currentSpacingMin, currentSpacingMax);
        timer = Mathf.Max(currentMinInterval, spacing / Mathf.Max(0.1f, speed));
    }

    private float CalculateGap(float difficulty, PerspectiveMode mode)
    {
        float energy = 0.5f;
        if (MusicAnalyzer.Instance != null)
        {
            energy = Mathf.Clamp01(MusicAnalyzer.Instance.Energy01);
        }

        bool vertical = mode == PerspectiveMode.Fall || mode == PerspectiveMode.Rise;
        float gap = Mathf.Lerp(wideGap, narrowGap, energy);
        gap -= difficultyGapReduction * difficulty;
        gap += Random.Range(-gapJitter, gapJitter);

        float minGap = absoluteMinGap + (vertical ? verticalGapBonus : 0f);
        float maxGap = maxGapLimit + (vertical ? verticalGapBonus : 0f);

        // Первая пара всегда широкая: игрок должен освоиться после переворота.
        if (firstSpawn) gap = Mathf.Max(gap, wideGap - 0.25f);

        return Mathf.Clamp(gap, minGap, maxGap);
    }
}
