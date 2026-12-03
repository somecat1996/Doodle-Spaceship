using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Xml;
using System.IO;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuController : MonoBehaviour
{
    public Text wallet;
    public Ships shipsPanel;
    public Props propsPanel;

    XmlDocument xml;
    int money;
    private void Start()
    {
        LoadXml();
    }

    void LoadXml()
    {
        // string path = Application.dataPath + "/data.xml";
        string path = Path.Combine(Application.streamingAssetsPath, "data.xml");
        xml = new XmlDocument();
        xml.Load(path);
        ShipSaveData.Migrate(xml); // 旧存档（speed/acceleration）在内存中迁移为 ink/inkRegen，之后保存时写入新结构
        XmlNode root = xml.SelectSingleNode("data");
        XmlNode activeSettings = root.SelectSingleNode("ActiveSettings");
        XmlNode shipSettings = root.SelectSingleNode("ShipSettings");
        shipsPanel.InitShip(shipSettings);
        XmlNode skillSettings = root.SelectSingleNode("SkillSettings");
        propsPanel.InitProp(skillSettings);

        string activeShip = activeSettings.SelectSingleNode("ActiveShip").InnerText;
        shipsPanel.SetActiveShip(activeShip);
        shipsPanel.SetSelectedShip(activeShip);
        string activeSkill = activeSettings.SelectSingleNode("ActiveSkill").InnerText;
        propsPanel.SetActiveProp(activeSkill);
        propsPanel.SetSelectedProp(activeSkill);
        money = (int.Parse(activeSettings.SelectSingleNode("Money").InnerText));
        wallet.text = money.ToString();
    }

    void SaveWallet()
    {
        string path = Application.dataPath + "/data.xml";
        XmlNode root = xml.SelectSingleNode("data");
        XmlNode activeSettings = root.SelectSingleNode("ActiveSettings");
        activeSettings.SelectSingleNode("Money").InnerText = money.ToString();

        xml.Save(path);
    }

    public void StartGame()
    {
        SceneManager.LoadScene(1);
    }

    public void Quit()
    {
        Application.Quit();
    }

    public void SelectShip(string name)
    {

        XmlNode root = xml.SelectSingleNode("data");
        XmlNode activeSettings = root.SelectSingleNode("ActiveSettings");
        activeSettings.SelectSingleNode("ActiveShip").InnerText = name;

        string path = Application.dataPath + "/data.xml";
        xml.Save(path);
    }


    public void BuyShip(string name)
    {
        if (money >= shipsPanel.GetPrice(name))
        {
            money -= shipsPanel.GetPrice(name);
            wallet.text = money.ToString();
            SaveWallet();
            shipsPanel.Buy(name);

            XmlNode root = xml.SelectSingleNode("data");
            XmlNode shipSettings = root.SelectSingleNode("ShipSettings");
            ((XmlElement)shipSettings.SelectSingleNode(name)).SetAttribute("available", "true");

            string path = Application.dataPath + "/data.xml";
            xml.Save(path);
        }
        else
        {

        }
    }

    public void SelectSkill(string name)
    {

        XmlNode root = xml.SelectSingleNode("data");
        XmlNode activeSettings = root.SelectSingleNode("ActiveSettings");
        activeSettings.SelectSingleNode("ActiveSkill").InnerText = name;

        string path = Application.dataPath + "/data.xml";
        xml.Save(path);
    }


    public void BuySkill(string name)
    {
        if (money >= propsPanel.GetPrice(name))
        {
            money -= propsPanel.GetPrice(name);
            wallet.text = money.ToString();
            SaveWallet();
            propsPanel.Buy(name);

            XmlNode root = xml.SelectSingleNode("data");
            XmlNode shipSettings = root.SelectSingleNode("SkillSettings");
            ((XmlElement)shipSettings.SelectSingleNode(name)).SetAttribute("available", "true");

            string path = Application.dataPath + "/data.xml";
            xml.Save(path);
        }
        else
        {

        }
    }
}
