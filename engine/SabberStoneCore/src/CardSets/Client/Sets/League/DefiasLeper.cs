using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 迪菲亚麻风侏儒（DED_513）：「战吼：如果你的手牌中有暗影法术牌，造成 2 点伤害。」
    /// 卡表文本没写打谁；真实游戏（United in Stormwind）是随机打一个敌方角色（随从或英雄），不指定目标。
    /// 「手牌中有暗影法术牌」看法术派系标签（LeagueSpellSchool.IsShadow，和暮光欺诈者共用）。
    /// </summary>
    internal static class DefiasLeper
    {
        internal const int DbfId = 65677;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d4455f5a726f）。
        [LeagueCard("DED_513", 65677, Version = "d4455f5a726f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (!c.HandZone.Any(p => LeagueSpellSchool.IsShadow(p))) return;
                var enemies = new List<ICharacter>(c.Opponent.BoardZone.Interactable);
                enemies.Add(c.Opponent.Hero);
                var victim = enemies[g.Random.Next(enemies.Count)];
                victim.TakeDamage((IPlayable)s, 2);
            }) };
        }
    }
}
