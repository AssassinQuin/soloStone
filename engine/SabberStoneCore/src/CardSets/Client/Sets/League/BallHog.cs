using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 球霸野猪人（TOY_642，dbf 104511）：4 费 4/5 野猪人，吸血（吸血随卡表，伤害来源是本随从，
    /// 引擎的伤害结算会照吸血规则给控制者回血）。「战吼，亡语：对生命值最低的敌人造成3点伤害。」
    /// 战吼和亡语共用同一结算块：敌人 = 敌方随从 + 敌方英雄，生命值最低的一個挨 3 点
    /// （并列取场上顺序在前的那一个）。
    /// </summary>
    internal static class BallHog
    {
        internal const int DbfId = 104511;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 09ac0852ec07）。
        [LeagueCard("TOY_642", 104511, Version = "09ac0852ec07")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = Strike, DeathrattleTask = Strike };
        }

        private static readonly ISimpleTask Strike = new CustomTask((g, c, s, t, k) => {
            var enemies = c.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                .Append(c.Opponent.Hero).ToArray();
            if (enemies.Length == 0) return;
            ICharacter lowest = enemies.OrderBy(e => e.Health).First();
            new EffectContext(g, c.Id, s.Id, lowest.Id, k).Damage(lowest.Id, 3);
        });
    }
}
