using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雪莲幼苗（TTN_930，dbf 97627）：3 费德鲁伊法术。「抽一张牌。获得5点护甲值。（在3回合后绽放。）」
    /// 绽放（Blossom）是手里变形的一种进度（Actions/HandProgressRules 的 OwnerTurnEnds，同再造林 Reforestation）：
    /// 在手里每经过自己的一个回合结束数一次，数到 0 换成雪莲成株 TTN_930t。
    /// </summary>
    internal static class FrostLotusSeedling
    {
        private static ISimpleTask DrawAndArmor(int draw, int armor) => new CustomTask((g, c, s, t, k) => {
            new DrawTask(draw).Process(g, c, s, null, k);
            new ArmorTask(armor).Process(g, c, s, null, k);
        });

        [LeagueCard("TTN_930", 97627, Version = "1c133c19e8fe")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = 3;
            card.HandProgress = new HandProgressDefinition("TTN_930t", 3, HandProgressMode.OwnerTurnEnds);
            card.Power = new Power { PowerTask = DrawAndArmor(1, 5) };
        }

        // 雪莲成株（TTN_930t）：抽两张牌，获得 10 点护甲值。
        [LeagueCard("TTN_930t", 97628, Version = "a245871d2b4d")]
        internal static void ConfigureBlossom(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = DrawAndArmor(2, 10) };
        }
    }
}
