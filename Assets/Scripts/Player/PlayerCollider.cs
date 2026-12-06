using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerCollider : MonoBehaviour, Damage
{
    public HealthManager healthManager;
    public int damage = 1;
    public float invensibleTime = 1f;

    bool invensible = false;
    float invensibleTimer;

    Cinemachine.CinemachineCollisionImpulseSource MyInpulse;

    // Start is called before the first frame update
    void Start()
    {
        healthManager = GameObject.FindGameObjectWithTag("HealthManager").GetComponent<HealthManager>();
        MyInpulse = GetComponent<Cinemachine.CinemachineCollisionImpulseSource>();
        if (MyInpulse != null) impulseBaseGain = MyInpulse.m_ImpulseDefinition.m_AmplitudeGain;
    }

    float impulseBaseGain = 1f;

    void Update()
    {
        // 设置里的震屏强度（T11）：受伤震动（包括 Cinemachine 自动触发的碰撞震动）统一乘系数
        if (MyInpulse != null) MyInpulse.m_ImpulseDefinition.m_AmplitudeGain = impulseBaseGain * GameSettings.ShakeScale;
        if (invensible)
        {
            invensibleTimer -= Time.deltaTime;
            if (invensibleTimer <= 0)
            {
                invensible = false;
                invensibleTimer = invensibleTime;
                GetComponent<SpriteRenderer>().color = new Color(1, 1, 1, 1);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if ((collision.CompareTag("Bullet") || collision.CompareTag("Enemy")) && CombatRules.IsFriendlyToPlayer(collision))
            return; // 策反子弹 / 策反敌人的身体不伤玩家
        if (!invensible && (collision.CompareTag("Bullet") || collision.CompareTag("Enemy")))
        {
            int d = collision.gameObject.GetComponent<Damage>().Damage();
            CombatEvents.RaisePlayerDamaged(d, collision.CompareTag("Bullet") ? "Bullet" : "Collision", collision.gameObject);
            healthManager.Damage(d);
            invensible = true;
            invensibleTimer = invensibleTime;
            GetComponent<SpriteRenderer>().color = new Color(1, 1, 1, 0.5f);
            MyInpulse.GenerateImpulse();
        }
        else if (collision.CompareTag("Shield"))
        {
            healthManager.AddShield(collision.gameObject.GetComponent<Shield>().healPoint);
        }
    }

    /// <summary>非碰撞类伤害（如激光）调用；与被子弹击中的处理相同，无敌期间无效。
    /// kind / source 只用于统计（CombatEvents.OnPlayerDamaged），不影响伤害。</summary>
    public void TakeHit(int d, string kind = null, GameObject source = null)
    {
        if (invensible) return;
        CombatEvents.RaisePlayerDamaged(d, string.IsNullOrEmpty(kind) ? "Other" : kind, source);
        healthManager.Damage(d);
        invensible = true;
        invensibleTimer = invensibleTime;
        GetComponent<SpriteRenderer>().color = new Color(1, 1, 1, 0.5f);
        if (MyInpulse != null) MyInpulse.GenerateImpulse();
    }

    public int Damage()
    {
        return damage;
    }

    public void SetInvensible(float time)
    {
        invensible = true;
        invensibleTimer = time;
        GetComponent<SpriteRenderer>().color = new Color(1, 1, 1, 0.5f);
    }
}
