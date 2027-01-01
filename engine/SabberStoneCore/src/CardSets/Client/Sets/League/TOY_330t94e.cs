using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ZilliaxDeluxe3000
    {

        // 能量模块的附魔（TOY_330t94e）：攻击力翻倍。挂在随从身上，沉默一起去掉。翻倍要用引擎带类型的攻击力效果
        // （ATK.Effect，写法同上游的 AzsharasTriumph）：普通 Effect 直接写标签，随从的攻击力不读它。
        [LeagueCard("TOY_330t94e", 104952, Version = "6b009ef3c3c9")]
        internal static void ConfigureDoubled(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, 2)) };
        }
    }
}
