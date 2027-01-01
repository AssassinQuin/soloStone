using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BlacksmithingHammer
    {

        // 锻造（DED_527e，dbf 80585）：附魔「+2耐久度。」（卡面「+2 Durability.」，dbf 80585，fp 57d2cdf4bfc3）。
        // 武器的耐久是 DURABILITY 标签（卡表行的 HEALTH=1 装载时复制成 DURABILITY，Loader/CardLoader），
        // +2 走效果系统（同海盗藏品 BT_124e 的写法）。
        [LeagueCard("DED_527e", 80585, Version = "57d2cdf4bfc3")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.DURABILITY, EffectOperator.ADD, 2)) };
        }
    }
}
