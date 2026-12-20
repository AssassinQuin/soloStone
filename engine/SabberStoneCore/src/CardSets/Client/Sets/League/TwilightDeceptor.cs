using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 暮光欺诈者（SW_444）：「战吼：如果有英雄在本回合中受到伤害，抽一张暗影法术牌。」
    /// 「本回合中受到伤害」从对局历史事实里查（引擎的 HeroTookDamage，和 END_019 同一个办法），双方的英雄有一个算就算。
    /// 「抽一张暗影法术牌」用引擎的 DrawWhere：从牌库的暗影法术里随机抽一张原实体（上游 TLC_223「抽一张火焰法术牌」
    /// 同一个办法）；牌库里没有暗影法术就什么都不抽，也不吃疲劳。
    /// </summary>
    internal static class TwilightDeceptor
    {
        internal const int DbfId = 64419;

        private static bool AnyHeroTookDamageThisTurn(IPlayable source)
        {
            var history = source.Game.HistoryFacts.Query;
            return history.HeroTookDamage(source.Controller.Id, history.ThisTurn)
                || history.HeroTookDamage(source.Controller.Opponent.Id, history.ThisTurn);
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 abad1f73a5f5）。
        [LeagueCard("SW_444", 64419, Version = "abad1f73a5f5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.PoweredUpWhen(AnyHeroTookDamageThisTurn);
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) => {
                    if (!AnyHeroTookDamageThisTurn((IPlayable)s)) return;
                    new EffectContext(g, c.Id, s.Id, t?.Id, stack).DrawWhere(LeagueSpellSchool.IsShadow);
                })
            };
        }
    }
}
