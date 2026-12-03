using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AttributeUI : MonoBehaviour
{
    public int startPosition = 58;
    public int offset = 32;
    public GameObject starPrefab;

    List<GameObject> starList;
    int level;
    int maxLevel;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void Init(int l, int m)
    {
        starList = new List<GameObject>();
        level = l;
        maxLevel = m;

        for (int i = 0; i < m; i++)
        {
            starList.Add(Instantiate(starPrefab, transform));
            starList[i].transform.localPosition = new Vector3(startPosition + i * offset, 0, 0);
        }

        for (int i = 0; i < l; i++)
        {
            starList[i].GetComponent<Animator>().SetBool("Active", true);
        }
    }

    private void OnEnable()
    {
        for (int i = 0; i < level; i++)
        {
            starList[i].GetComponent<Animator>().SetBool("Active", true);
        }
    }

    public void Upgrade()
    {
        if (level < maxLevel)
        {
            starList[level].GetComponent<Animator>().SetBool("Active", true);
            level += 1;
        }
    }
}
