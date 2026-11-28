using UnityEngine;
using UnityEngine.UI;

public class FoodScreenController : DefaultMenuButtonHandler
{
    [Header("References")]
    [SerializeField] private Text life;
    [SerializeField] private Text maxlife;
    [SerializeField] private Slider lifebar;
    [SerializeField] private AnimatedImage lifebarImage;
    [SerializeField] private Text mana;
    [SerializeField] private Text maxmana;
    [SerializeField] private Slider manabar;
    [SerializeField] private AnimatedImage manabarImage;
    [SerializeField] private Text eng;
    [SerializeField] private Text maxeng;
    [SerializeField] private Slider engbar;
    [SerializeField] private AnimatedImage engbarImage;
    [SerializeField] private Text gold;
    [SerializeField] private SelectionCallbackHandler[] buttons;
    [SerializeField] private GameObject[] descriptions;
    [SerializeField] private bool alwaysShowHints;

    void Start()
    {
        foreach (SelectionCallbackHandler button in buttons)
            button.OnSelectItem += OnButtonSelected;
    }

    public override void OnEnable()
    {
        Debug.Log("FoodScreenController.OnEnable()");
        base.OnEnable();
        UpdateValues();
    }

    void UpdateValues()
    {
        // Life
        float n = GameController.Life;
        float mn = GameController.MaxLife;
        life.text = n.ToString("F0");
        maxlife.text = mn.ToString("F0");
        lifebar.value = n / mn;
        // Mana
        n = GameController.Mana;
        mn = GameController.MaxMana;
        mana.text = n.ToString("F0");
        maxmana.text = mn.ToString("F0");
        manabar.value = n / mn;
        // Eng
        n = GameController.Eng;
        mn = GameController.MaxEng;
        eng.text = n.ToString("F0");
        maxeng.text = mn.ToString("F0");
        engbar.value = n / mn;
        // Gold
        gold.text = Localization.GetText(1296) + " " + GameController.Gold;
    }

    public void OnButtonSelected(int idx)
    {
        for (int i = 0; i < descriptions.Length; i++)
            descriptions[i].SetActive((idx == i)||alwaysShowHints);
    }

    public void OnButtonClicked(int idx)
    {
        OnButtonSelected(idx);
        if (!TouchConfirm.Ready(descriptions[idx]))
            return; // first tap on touch: show price and effect
        // price, energy, life, mana; names are texts 1305-1308 (Onigiri, Maki, Ramen, Sake)
        int[][] food = { new[] { 15, 50, 15, 15 }, new[] { 5, 20, 5, 5 }, new[] { 20, 60, 20, 20 }, new[] { 1, 2, 2, 2 } };
        if (idx < 0 || idx >= food.Length) return;
        int[] f = food[idx];
        GameController.ConfirmPurchase(Localization.GetText(1305 + idx), f[0], () => BuyFood(f[0], f[1], f[2], f[3]));
    }

    private void BuyFood(int price,int ep, int hp, int mp)
    {
        if(price <= GameController.Gold)
        {
            GameController.Gold -= price;
            GameController.Eng += ep;
            GameController.Life += hp;
            GameController.Mana += mp;
            UpdateValues();
            lifebarImage.Restart();
            manabarImage.Restart();
            engbarImage.Restart();
        }
    }
}
