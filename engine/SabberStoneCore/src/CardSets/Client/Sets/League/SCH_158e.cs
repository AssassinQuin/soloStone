using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DemonicStudies
    {

        // SCH_158e「你的下一张恶魔牌法力值消耗减少（1）点」：手牌光环，挂减费附魔；打出恶魔时撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bcc21eed6f2e）。
        [LeagueCard("SCH_158e", 60182, Version = "110d659bd3cc")]
        internal static void ConfigureAura(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, "SCH_158e2") {
                Condition = new SelfCondition(p => p.Card.IsRace(Race.DEMON)),
                RemoveTrigger = (TriggerType.PLAY_MINION, new SelfCondition(p => p.Card.IsRace(Race.DEMON))) } };
        }
    }
}
