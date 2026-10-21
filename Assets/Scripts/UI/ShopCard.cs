using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>One item in the shop: preview, name and a status line (price, OWNED, EQUIPPED or the achievement that unlocks it).</summary>
    public class ShopCard : MonoBehaviour
    {
        [SerializeField] private string itemId;
        [SerializeField] private Button button;
        [SerializeField] private Text statusText;
        [SerializeField] private Image frame;
        [SerializeField] private Color accent = Color.cyan;

        private static readonly Color Locked = new Color(0.62f, 0.68f, 0.82f, 1f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);

        public string ItemId => itemId;
        public CosmeticItem Item => CosmeticCatalog.Get(itemId);
        public Button Button => button;
        public string Status => statusText.text;

        public void Refresh()
        {
            CosmeticItem item = Item;
            bool equipped = ProfileStore.Equipped(item.Category) == item.Id;
            bool owned = ProfileStore.Owns(item);
            if (equipped)
            {
                statusText.text = "EQUIPPED";
                statusText.color = accent;
            }
            else if (owned)
            {
                statusText.text = "TAP TO EQUIP";
                statusText.color = Color.white;
            }
            else if (item.ExclusiveTo != null)
            {
                Achievement achievement = AchievementCatalog.Get(item.ExclusiveTo);
                statusText.text = "AWARD: " + (achievement != null ? achievement.Name : "?");
                statusText.color = Locked;
            }
            else
            {
                statusText.text = TextCache.Number(item.Price) + " COINS";
                statusText.color = ProfileStore.Coins >= item.Price ? Gold : Locked;
            }

            Color frameColor = equipped ? accent : new Color(1f, 1f, 1f, owned ? 0.3f : 0.12f);
            frame.color = frameColor;
        }
    }
}
