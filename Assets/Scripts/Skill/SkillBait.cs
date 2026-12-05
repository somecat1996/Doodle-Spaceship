using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SkillBait : MonoBehaviour, SkillController
{
    public Image coolingMask;

    public GameObject bait;

    float coolingTime;
    float coolingTimer;
    bool available;
    GameObject player;
    int health;
    // Start is called before the first frame update
    void Start()
    {
        player = TargetService.Player; // 飞船预制体的根和子物体 Sprite 都是 Player 标签：按标签找可能拿到子物体

        coolingTimer = 0;
        available = true;
    }

    // Update is called once per frame
    void Update()
    {
        if (!available)
        {
            coolingTimer += Time.deltaTime;

            coolingMask.fillAmount = 1 - coolingTimer / coolingTime;

            if (coolingTimer >= coolingTime)
            {
                coolingTimer = 0;
                available = true;
            }
        }
    }

    public void Enable()
    {
        if (player == null) player = TargetService.Player; // Start 时飞船可能还没生成
        if (available && player != null)
        {
            GameObject newBait = Instantiate(bait, player.transform.position, player.transform.rotation);
            PlayerController pc = player.GetComponent<PlayerController>();
            Vector3 currentSpeed = pc != null ? pc.CurrentSpeed() : Vector3.zero;
            Vector3 targetSpeed;
            if (Random.Range(0, 2) == 0)
                targetSpeed = new Vector3(currentSpeed.y, -currentSpeed.x, 0);
            else
                targetSpeed = new Vector3(-currentSpeed.y, currentSpeed.x, 0);
            newBait.GetComponent<Bait>().Init(targetSpeed, health, coolingTime);

            available = false;
        }
    }

    public void Init(SkillSave settings)
    {
        coolingTime = settings.GetStat("cooling", coolingTime);
        health = Mathf.RoundToInt(settings.GetStat("health", health));
    }

    public bool Available()
    {
        return available;
    }
}
