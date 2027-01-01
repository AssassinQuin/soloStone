// 喇叭（TTN_920t8）单卡行为文件：1 费法术，一个随从获得嘲讽与圣盾。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97693）；本体天才米米尔隆（TTN_920）随机获取它。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>喇叭（TTN_920t8）：1 费法术，一个随从获得嘲讽与圣盾（ApplyEffectTask 的 Give 口径）。</summary>
    internal static class MimironsHorn
    {
        [LeagueCard("TTN_920t8", 97693, Version = "0a32321afc78")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new ApplyEffectTask(EntityType.TARGET, Effects.TauntEff,
                new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)) };
            // 目标需求（卡表行不导出 reqs）：限任意随从（字典与交换/倒带器共用，在 TTN_920.cs internal 共享）。
            card.SetPlayRequirements(MimirontheMastermind.AnyMinionTarget);
        }
    }
}
