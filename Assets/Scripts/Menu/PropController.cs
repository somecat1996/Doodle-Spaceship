using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Xml;
using UnityEngine.UI;

public class PropController : MonoBehaviour
{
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
        price = int.Parse(((XmlElement)settings).GetAttribute("price"));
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
