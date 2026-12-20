using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 幻觉药水（SCH_352，dbf 59621）：4 费法术。
    /// 「将你的所有随从的 1/1 的复制置入你的手牌，并使其法力值消耗变为（1）点。」
    /// 按场上从左到右的顺序逐个复制进手牌（手牌满烧掉），复制身上上两张卡表附魔：
    /// SCH_352e（属性变成 1/1）、SCH_352e2（法力值消耗变成 1）。
    /// </summary>
    internal static class PotionOfIllusion
    {
        internal const int DbfId = 59621;
        internal const int StatBuffDbfId = 59846;   // SCH_352e：1/1
        internal const int CostBuffDbfId = 66896;   // SCH_352e2：费用 1

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 caea07762b00）。
        [LeagueCard("SCH_352", 59621, Version = "caea07762b00")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Illusion) };
        }

        private static void Illusion(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            foreach (Minion minion in controller.BoardZone.Interactable.ToArray())
            {
                var copy = Entity.FromCard(controller, minion.Card,
                    new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id },
                    controller.SetasideZone);
                if (!Generic.AddHandPhase(controller, copy)) continue;
                Generic.AddEnchantmentBlock(game, Cards.FromId("SCH_352e"), (IPlayable)source, copy);
                Generic.AddEnchantmentBlock(game, Cards.FromId("SCH_352e2"), (IPlayable)source, copy);
            }
        }

        // SCH_352e：1/1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 141522bfb3b0）。
        [LeagueCard("SCH_352e", 59846, Version = "141522bfb3b0")]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) };
        }

        // SCH_352e2：法力值消耗为（1）点。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 eed5833e014f）。
        [LeagueCard("SCH_352e2", 66896, Version = "eed5833e014f")]
        internal static void ConfigureCostBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) };
        }
    }
}
