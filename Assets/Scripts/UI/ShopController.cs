using System;
using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// The SHOP screen (menu): category tabs (colours, trails, shapes, themes) of cards. Tapping an owned item equips
    /// it; tapping an affordable one buys and equips it; achievement-only items say which award unlocks them.
    /// </summary>
    public class ShopController : MonoBehaviour
    {
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [Tooltip("One tab per CosmeticCategory, in enum order.")]
        [SerializeField] private Button[] tabs;
        [Tooltip("One page per CosmeticCategory, in enum order.")]
        [SerializeField] private GameObject[] pages;
        [SerializeField] private ShopCard[] cards;
        [SerializeField] private Text coinsText;
        [Tooltip("Short message (bought, need more coins, which award unlocks it).")]
        [SerializeField] private Text messageText;
        [SerializeField] private GameObject menuPanel;

        private float messageAge = float.MaxValue;

        /// <summary>Raised when an item is bought (for the purchase sound).</summary>
        public static event Action<CosmeticItem> Purchased;

        public bool IsOpen => shopPanel.activeSelf;

        public void Initialize(GameManager game)
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i].onClick.AddListener(() => ShowCategory((CosmeticCategory)index));
            }

            foreach (ShopCard card in cards)
            {
                ShopCard c = card;
                card.Button.onClick.AddListener(() => OnCardTapped(c));
            }

            game.StateChanged += state =>
            {
                if (state != RunState.Menu && shopPanel.activeSelf)
                {
                    shopPanel.SetActive(false);
                }
            };
            shopPanel.SetActive(false);
        }

        // Subscribed only while the shop is showing: this component lives on the panel, which starts hidden, and a
        // never-enabled component gets no OnDestroy, so a subscription made at load would outlive the scene.
        private void OnEnable()
        {
            ProfileStore.Changed += Refresh;
        }

        private void OnDisable()
        {
            ProfileStore.Changed -= Refresh;
        }

        public void Open()
        {
            menuPanel.SetActive(false);
            shopPanel.SetActive(true);
            ShowCategory(CosmeticCategory.OrbColor);
            messageText.text = "";
            Refresh();
        }

        public void Close()
        {
            shopPanel.SetActive(false);
            menuPanel.SetActive(true);
        }

        public void ShowCategory(CosmeticCategory category)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].SetActive(i == (int)category);
                tabs[i].GetComponent<NeonButtonFx>().SetSelected(i == (int)category);
            }
        }

        /// <summary>What tapping a card does (public for tests).</summary>
        public void OnCardTapped(ShopCard card)
        {
            CosmeticItem item = card.Item;
            if (ProfileStore.Owns(item))
            {
                ProfileStore.Equip(item);
                ShowMessage(item.Name + " EQUIPPED");
            }
            else if (item.ExclusiveTo != null)
            {
                Achievement achievement = AchievementCatalog.Get(item.ExclusiveTo);
                ShowMessage(achievement != null ? "UNLOCK: " + achievement.Description.ToUpperInvariant() : "LOCKED");
            }
            else if (ProfileStore.TryBuy(item))
            {
                ProfileStore.Equip(item);
                Purchased?.Invoke(item);
                ShowMessage(item.Name + " UNLOCKED!");
            }
            else
            {
                ShowMessage("NEED " + (item.Price - ProfileStore.Coins) + " MORE COINS");
            }
        }

        private void ShowMessage(string text)
        {
            messageText.text = text;
            messageAge = 0f;
        }

        private void Refresh()
        {
            if (!shopPanel.activeSelf)
            {
                return;
            }

            coinsText.text = TextCache.Number(ProfileStore.Coins);
            foreach (ShopCard card in cards)
            {
                card.Refresh();
            }
        }

        private void Update()
        {
            if (messageAge < 2.5f)
            {
                messageAge += Time.unscaledDeltaTime;
                Color c = messageText.color;
                c.a = Mathf.Clamp01((2.5f - messageAge) * 2f);
                messageText.color = c;
            }
        }
    }
}
