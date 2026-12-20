using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 女武神席瓦娜（RLK_816）：「战吼：将一张黑暗幻象永久置入你的手牌。」
    /// 黑暗幻象（RLK_816t3）：「发现一张暗影法术牌。（这张牌会留在你的手牌。）」
    /// 「留在手牌」是引擎法术结算的统一出口（CastSpell.RetireResolvedSpell）读的一张卡牌标签：
    /// 带着这个标签的法术结算完不进墓地，回到手里（手牌满时回不去，进墓地）；费用、附魔都还在原实体上，
    /// 所以可以一遍又一遍地施放——这就是「永久」的意思。
    /// 发现走上游的类型化发现（法术牌、派系标签=暗影），职业池没有暗影法术就退回中立的暗影法术
    /// （上游发现池的同一套规则），选中的照发现规矩进手牌。
    /// </summary>
    internal static class SisterSvalna
    {
        internal const int DbfId = 84207;
        internal const int VisionDbfId = 85059;
        internal const string VisionId = "RLK_816t3";
        /// <summary>「结算完回到手牌」的卡牌标签（决策内部标签，法术结算出口读）。</summary>
        public const GameTag ReturnToHand = (GameTag)32321;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1f4a707fb440）。
        [LeagueCard("RLK_816", 84207, Version = "1f4a707fb440")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddCardTo("RLK_816t3", EntityType.HAND) };
        }

        internal static void ConfigureVision(Card card)
        {
            card.Implemented = true;
            card.Tags[ReturnToHand] = 1;
            card.Power = new Power {
                PowerTask = new DiscoverTask(CardType.SPELL, CardClass.INVALID,
                    (GameTag.SPELL_SCHOOL, RelaSign.EQ, LeagueSpellSchool.Shadow), ChoiceAction.HAND)
            };
        }
    }
}
