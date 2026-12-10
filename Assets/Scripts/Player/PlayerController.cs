using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>玩家飞船：开局按存档设置血量、护盾、速度、加速度。</summary>
interface Player
{
    public void Init(int h, int s, float sp, float ac);
}

/// <summary>
/// 飞船（Rocket / Plane / UFO）的抽象基类：每种飞船是一个子类，挂在各自的飞船预制体根上。
///
/// 负责所有飞船共用的部分：
///  - 移动：默认实时跟随鼠标（followMouseDirectly，限制在镜头内，用不含震屏的镜头位置换算）；关掉时用旧的惯性移动。
///  - 胶水减速（Glue / IsGlued / IsLagging）：被胶水粘住时限速，离开后按 glueCatchUpSpeed 追上鼠标。
///  - 登记：OnEnable / OnDisable 向 TargetService 登记玩家；血量显示交给 HealthManager。
///  - 朝向：根据平滑后的移动速度 currentSpeedVector 转动贴图 playerSprite。
///
/// 扩展点（新增一种飞船）：
///  - Turning()：贴图朝向。默认机头朝移动方向；UFO 覆写成左右倾斜。
///  - 飞船的数值（血量、速度、墨水上限 / 恢复）在存档默认值（SaveSystem、ShipSaveData）里按飞船名配置；
///    飞船自带的特性（例如 UFO 的受击判定缩小）在 RunLoadout 里按飞船名处理。
/// 新飞船的步骤见 HANDOFF "代码架构 / 如何扩展"。
/// </summary>
public abstract class PlayerController : MonoBehaviour, Player
{
    [Tooltip("惯性移动模式：离鼠标多近开始减速")]
    public float decelerateRange = 1f;

    [Tooltip("飞船贴图（子物体，带 PlayerCollider），朝向由 Turning 控制")]
    public GameObject playerSprite;
    [Tooltip("坠毁时的烟雾预制体")]
    public GameObject smoke;
    public HealthManager healthManager;
    
    Rigidbody2D rigidbody2D;

    Vector2 direction;
    Vector2 targetSpeedVector;
    protected Vector2 currentSpeedVector;

    int health = 5;
    int shield = 0;
    float speed = 5f;
    float acceleration = 5f;

    // ===== T13：胶水减速 =====
    float glueMaxSpeed = -1f;
    float glueUntil = -1f;

    /// <summary>
    /// 胶水怪的胶水痕：duration 秒内飞船最快只能以 maxSpeed（世界单位/秒）移动（实时跟随模式下限制每帧位移）。
    /// 持续调用即可保持；同时有多个时取最慢的。
    /// </summary>
    public void Glue(float maxSpeed, float duration)
    {
        bool active = Time.time < glueUntil;
        glueMaxSpeed = active ? Mathf.Min(glueMaxSpeed, maxSpeed) : maxSpeed;
        glueUntil = Mathf.Max(glueUntil, Time.time + duration);
    }

    public bool IsGlued { get { return Time.time < glueUntil; } }

    [Tooltip("离开胶水后追上鼠标的速度（世界单位/秒）；不再一下跳过去（会穿过子弹、被老师算作移动）")]
    public float glueCatchUpSpeed = 18f;
    bool catchingUp;

    /// <summary>飞船落后于鼠标（被胶水粘住，或离开胶水后正在追上）。</summary>
    public bool IsLagging { get { return followMouseDirectly && (IsGlued || catchingUp); } } // 惯性移动模式下没有"落后鼠标"的概念
    /// <summary>不受胶水影响时飞船应该在的位置（鼠标位置，限制在镜头内）。老师判定移动时用它，追赶的位移不算玩家在动。</summary>
    public Vector2 IntendedPosition { get; private set; }

    // 目标服务：子弹和敌人通过 TargetService 找玩家
    void OnEnable()
    {
        TargetService.RegisterPlayer(gameObject);
    }

    void OnDisable()
    {
        TargetService.UnregisterPlayer(gameObject);
    }

    void Awake()
    {
        rigidbody2D = GetComponent<Rigidbody2D>();
        healthManager = GameObject.FindGameObjectWithTag("HealthManager").GetComponent<HealthManager>();
    }

    /// <summary>开局设置：血量、护盾、速度、加速度（同时初始化 HealthManager 的显示）。</summary>
    public void Init(int h, int s, float sp, float ac)
    {
        health = h;
        shield = s;
        speed = sp;
        acceleration = ac;
        healthManager.Initiate(health, shield);
    }

    // 每帧：实时跟随鼠标，或旧的惯性移动
    void Update()
    {
        if (followMouseDirectly)
            FollowMouse();
        else
            Move();
    }

    void Move()
    {
        direction = Camera.main.ScreenToWorldPoint(Input.mousePosition + new Vector3(0, 0, 10)) - transform.position;
        if (direction.magnitude > 0.1f)
        {
            Turning();
            targetSpeedVector = direction.normalized;
        }
        else
        {
            targetSpeedVector = new Vector2(0, 0);
        }

        if (direction.magnitude < decelerateRange)
            targetSpeedVector *= Mathf.Pow(direction.magnitude / decelerateRange, 2);

        //Change Speed Dircetion
        if ((targetSpeedVector - currentSpeedVector).magnitude < acceleration / speed * Time.deltaTime)
        {
            currentSpeedVector = targetSpeedVector;
        }
        else
        {
            currentSpeedVector += (targetSpeedVector - currentSpeedVector).normalized * acceleration / speed * Time.deltaTime;
        }

        rigidbody2D.linearVelocity = currentSpeedVector * speed;
        if (IsGlued) rigidbody2D.linearVelocity = Vector2.ClampMagnitude(rigidbody2D.linearVelocity, Mathf.Max(0.1f, glueMaxSpeed));
    }

    /// <summary>
    /// 实时跟随：飞船位置每帧直接等于鼠标位置（限制在镜头内），没有惯性和加速度。
    /// currentSpeedVector 仍按"实际移动速度 / speed"平滑计算（长度不超过 1），
    /// 供朝向（Turning）和诱饵技能（CurrentSpeed）使用。
    /// </summary>
    void FollowMouse()
    {
        if (Time.timeScale <= 0f || Time.deltaTime <= 0f) return; // 暂停时不动

        Camera cam = Camera.main;
        Vector2 target = cam.ScreenToWorldPoint(Input.mousePosition + new Vector3(0, 0, 10));

        if (cam.orthographic)
        {
            // 用"未震动"的镜头位置换算鼠标坐标：Cinemachine 受伤震动会移动摄像机，
            // 直接用 ScreenToWorldPoint 会让飞船跟着镜头抖动、画出的线也歪掉
            Vector2 c = StableCameraPosition(cam);
            Vector3 vp = cam.ScreenToViewportPoint(Input.mousePosition);
            target = c + new Vector2((vp.x - 0.5f) * 2f * cam.orthographicSize * cam.aspect,
                                     (vp.y - 0.5f) * 2f * cam.orthographicSize);

            // 限制在镜头可见范围内（鼠标移出窗口时飞船不会飞出屏幕）
            float h = cam.orthographicSize - screenMargin;
            float w = cam.orthographicSize * cam.aspect - screenMargin;
            target.x = Mathf.Clamp(target.x, c.x - w, c.x + w);
            target.y = Mathf.Clamp(target.y, c.y - h, c.y + h);
        }

        if (DebugSteer.Active) target = DebugSteer.Target; // 自动测试（压力测试）代替鼠标控制飞船

        IntendedPosition = target;
        Vector2 delta = target - rigidbody2D.position;
        if (IsGlued)
        {
            // T13：粘在胶水里，每帧最多移动 glueMaxSpeed × dt
            delta = Vector2.ClampMagnitude(delta, Mathf.Max(0.1f, glueMaxSpeed) * Time.deltaTime);
            target = rigidbody2D.position + delta;
            catchingUp = true;
        }
        else if (catchingUp)
        {
            // 离开胶水：按 glueCatchUpSpeed 追上鼠标，追上后恢复实时跟随
            float maxStep = Mathf.Max(1f, glueCatchUpSpeed) * Time.deltaTime;
            if (delta.magnitude <= maxStep) catchingUp = false;
            else
            {
                delta = Vector2.ClampMagnitude(delta, maxStep);
                target = rigidbody2D.position + delta;
            }
        }
        rigidbody2D.position = target;
        transform.position = new Vector3(target.x, target.y, transform.position.z);
        rigidbody2D.linearVelocity = Vector2.zero;

        // 平滑估算移动方向/速度，避免朝向抖动
        Vector2 measured = Vector2.ClampMagnitude(delta / Time.deltaTime / Mathf.Max(0.01f, speed), 1f);
        currentSpeedVector = Vector2.Lerp(currentSpeedVector, measured, 1f - Mathf.Exp(-turnSmoothing * Time.deltaTime));
        if (currentSpeedVector.magnitude > 0.05f)
            Turning();
    }

    Cinemachine.CinemachineBrain cachedBrain;

    /// <summary>镜头不含震动的位置：有 CinemachineBrain 时取当前虚拟相机的 RawPosition（不含 Impulse 修正）。</summary>
    Vector2 StableCameraPosition(Camera cam)
    {
        if (cachedBrain == null || cachedBrain.gameObject != cam.gameObject)
            cachedBrain = cam.GetComponent<Cinemachine.CinemachineBrain>();
        if (cachedBrain != null && cachedBrain.ActiveVirtualCamera != null)
            return cachedBrain.ActiveVirtualCamera.State.RawPosition;
        return cam.transform.position;
    }

    [Header("实时跟随")]
    [Tooltip("true：飞船实时跟随鼠标（无惯性）；false：使用原来的惯性移动")]
    public bool followMouseDirectly = true;
    [Tooltip("飞船离屏幕边缘的最小距离")]
    public float screenMargin = 0.3f;
    [Tooltip("朝向平滑系数，越大转向越跟手")]
    public float turnSmoothing = 15f;

    /// <summary>根据当前移动速度 currentSpeedVector 转动贴图（扩展点）。默认机头朝移动方向。</summary>
    protected virtual void Turning()
    {
        if (currentSpeedVector.x > 0)
            playerSprite.transform.rotation = Quaternion.Euler(0, 0, -Vector2.Angle(Vector2.up, currentSpeedVector));
        else
            playerSprite.transform.rotation = Quaternion.Euler(0, 0, Vector2.Angle(Vector2.up, currentSpeedVector));
    }

    /// <summary>平滑后的移动方向 / 速度（长度不超过 1）。诱饵技能用它决定飞出方向。</summary>
    public Vector3 CurrentSpeed()
    {
        return currentSpeedVector;
    }

    /// <summary>坠毁：放烟雾并销毁飞船。</summary>
    public void Die()
    {
        ObjectPool.Spawn(smoke, transform.position, transform.rotation);
        Destroy(gameObject);
    }
}
