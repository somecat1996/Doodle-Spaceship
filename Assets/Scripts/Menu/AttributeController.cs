using System.Collections;
using System.Collections.Generic;
using System.Xml;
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

    public void Init(XmlNode settings)
    {
        avaliable = ((XmlElement)settings).GetAttribute("available") == "true";
        price = int.Parse(settings.SelectSingleNode("price").InnerText);
        if (avaliable)
        {
            select.gameObject.SetActive(true);
            buy.gameObject.SetActive(false);
        }
        else
        {

            select.gameObject.SetActive(false);
            buy.gameObject.SetActive(true);
            priceText.text = "BUY: " + price.ToString();
        }

        health.Init(int.Parse(((XmlElement)settings.SelectSingleNode("health")).GetAttribute("level")), int.Parse(((XmlElement)settings.SelectSingleNode("health")).GetAttribute("max")));
        shield.Init(int.Parse(((XmlElement)settings.SelectSingleNode("shield")).GetAttribute("level")), int.Parse(((XmlElement)settings.SelectSingleNode("shield")).GetAttribute("max")));
        int level, max;
        ShipSaveData.ReadLevel((XmlElement)settings, ShipSaveData.InkNode, out level, out max);
        ink.Init(level, max);
        ShipSaveData.ReadLevel((XmlElement)settings, ShipSaveData.InkRegenNode, out level, out max);
        inkRegen.Init(level, max);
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
