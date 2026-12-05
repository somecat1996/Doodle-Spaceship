using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class AttributeController : MonoBehaviour
{
    public AttributeUI health;
    public AttributeUI shield;
    // 原 speed / acceleration 两行改为墨水上限 / 墨水恢复，保留场景中的引用
    [FormerlySerializedAs("speed")] public AttributeUI ink;
    [FormerlySerializedAs("acceleration")] public AttributeUI inkRegen;

    public Button select;
    public Button buy;
    public Text priceText;

    bool avaliable;
    int price;
    bool selected;

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void Init(ShipSave settings)
    {
        avaliable = settings.unlocked;
        price = settings.price;
        if (avaliable)
        {
            select.gameObject.SetActive(true);
            buy.gameObject.SetActive(false);
        }
        else
        {

            select.gameObject.SetActive(false);
            buy.gameObject.SetActive(true);
            priceText.text = Loc.Format("ui.buy_price", price);
        }

        InitStat(health, settings.health);
        InitStat(shield, settings.shield);
        InitStat(ink, settings.ink);
        InitStat(inkRegen, settings.inkRegen);
    }

    static void InitStat(AttributeUI ui, StatSave stat)
    {
        if (ui == null || stat == null) return;
        ui.Init(stat.ClampedLevel, stat.max);
    }

    public void Selected()
    {
        selected = true;
        select.interactable = false;
    }

    public void UnSelected()
    {
        selected = false;
        select.interactable = true;
    }

    public void Buy()
    {
        select.gameObject.SetActive(true);
        buy.gameObject.SetActive(false);
    }

    public int Price()
    {
        return price;
    }
}
