using System.Collections;
using System.Collections.Generic;
using UnityEngine;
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

    public void Init(SkillSave settings)
    {
        avaliable = settings.unlocked;
        price = settings.price; // 解锁价格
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
