using System.Collections.Generic;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 精神灼烧（NX2_019）：「对一个随从造成 $2 点伤害。如果该随从死亡，则对敌方英雄造成 $3 点伤害。」
    /// 「死亡」看的是这 2 点打完的当下（致命一击就算，之后被别的效果救回来也一样）；先把死亡阶段走完
    /// （它死了、亡语结算掉，写法和 BE_302 的「打一下、走死亡阶段、再打一下」相同），再对敌方英雄打 3 点。
    /// 两段伤害都是法术伤害，吃法强。
    /// </summary>
    internal static class MindSear
    {
        internal const int DbfId = 86621;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 06ffc0505bbc）。
        [LeagueCard("NX2_019", 86621, Version = "06ffc0505bbc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) => {
                    if (!(t is Minion minion)) return;
                    new EffectContext(g, c.Id, s.Id, minion.Id, stack).Damage(minion.Id, 2, spellDamage: true);
                    bool died = minion.ToBeDestroyed;
                    if (!died) return;
                    g.DeathProcessingAndAuraUpdate();
                    if (g.State != State.COMPLETE)
                        new EffectContext(g, c.Id, s.Id, stack: stack).Damage(c.Opponent.Hero.Id, 3, spellDamage: true);
                })
            };
        }
    }
}
