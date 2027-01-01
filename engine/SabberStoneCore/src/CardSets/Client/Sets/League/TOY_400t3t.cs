using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{

    // 第二刀（TOY_400t3t，dbf 102326）：0 费恶魔猎手法术，卡表行原样；效果同主卡的前一半。
    // 原先行缺失时在本文件里构造定义（2026-12-19），行进了 tokens.txt 后转正规登记。
    internal static class SecondSlice
    {
        [LeagueCard("TOY_400t3t", 102326, Version = "b1d13898b615")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("HERO_10bpe", EntityType.HERO) };
        }
    }
}
