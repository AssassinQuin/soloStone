using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 光鳐（TID_077）：「嘲讽。在本局对战中，你每使用过一张圣骑士牌，本牌的法力值消耗便减少（1）点。」
    /// 费用是手牌里的自适应费用光环（AdaptiveCostEffect），每次算费用时从对局历史事实里数本方打出过的圣骑士牌
    /// （引擎自己的「本局打出过什么」途径，不另存计数器）：单职业是圣骑士的，和多职业里列了圣骑士的都算，中立牌不算。
    /// 打出别的牌之后费用随之变化；历史是公平视角、看不到某张打出的牌是什么时不数那一张。
    /// </summary>
    internal static class Lightray
    {
        internal const int DbfId = 76258;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6a35c32d2c09）。
        [LeagueCard("TID_077", 76258, Version = "6a35c32d2c09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                .Count(f => f.ControllerId == p.Controller.Id && f.DefinitionKnown
                    && IsPaladinCard(f.Definition.ReadDefinition()))) };
        }

        // 圣骑士牌：职业是圣骑士，或者多职业标签里有圣骑士（中立的和别的职业的不算）。
        private static bool IsPaladinCard(Card card) => card.Class != CardClass.NEUTRAL
            && CardClassRules.IsAllowedInDeck(card, CardClass.PALADIN);
    }
}
