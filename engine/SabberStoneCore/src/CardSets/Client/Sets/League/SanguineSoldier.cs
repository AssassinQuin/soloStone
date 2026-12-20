using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 血色士兵（RLK_921）：「圣盾。战吼：对你的英雄造成2点伤害。」圣盾来自卡表。
    /// 2 点伤害打自己的英雄（EntityType.HERO），是随从的战吼不是法术，不吃法强；英雄有圣盾、免疫时照引擎的规则挡掉。
    /// </summary>
    internal static class SanguineSoldier
    {
        internal const int DbfId = 84737;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d494a98a4085）。
        [LeagueCard("RLK_921", 84737, Version = "d494a98a4085")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DamageTask(2, EntityType.HERO) };
        }
    }
}
