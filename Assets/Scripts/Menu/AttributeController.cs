using System.Collections;
using System.Collections.Generic;
using System.Xml;
using UnityEngine;
using UnityEngine.UI;

public class AttributeController : MonoBehaviour
{
    public AttributeUI health;
    public AttributeUI shield;
    public AttributeUI speed;
    public AttributeUI acceleration;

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
        speed.Init(int.Parse(((XmlElement)settings.SelectSingleNode("speed")).GetAttribute("level")), int.Parse(((XmlElement)settings.SelectSingleNode("speed")).GetAttribute("max")));
        acceleration.Init(int.Parse(((XmlElement)settings.SelectSingleNode("acceleration")).GetAttribute("level")), int.Parse(((XmlElement)settings.SelectSingleNode("acceleration")).GetAttribute("max")));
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
