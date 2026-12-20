using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 化石狂热者（TID_704，dbf 75072）：2 费 2/3。「在你的英雄攻击后，抽一张邪能法术牌。」
    /// AFTER_ATTACK 触发（TriggerSource.HERO 限定攻击者是己方英雄），按条件抽牌：
    /// 牌库里的邪能学派（SPELL_SCHOOL 7）法术抽一张，牌库里没有就不抽、也不吃疲劳。
    /// </summary>
    internal static class FossilFanatic
    {
        internal const int DbfId = 75072;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 80baeca7bb12）。
        [LeagueCard("TID_704", 75072, Version = "80baeca7bb12")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                    ctx.DrawWhere(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 7);
                })
            } };
        }
    }
}
