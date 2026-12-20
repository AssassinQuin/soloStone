using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 飞行员帕奇斯（VAC_933，dbf 106620）：1 费 1/1。「战吼：将六张降落伞洗入你的牌库。
    /// 当抽到降落伞时，召唤一个1/1并具有冲锋的海盗。」
    /// 战吼把六张衍生法术 VAC_933t（降落伞）逐张洗进牌库（Generic.ShuffleIntoDeck）。
    /// 降落伞是「抽到时施放」：引擎的抽牌路径（Draw.cs）看到 TopdeckTask 就让它离手并结算
    /// （写法同 VibrantSquirrel），降落伞的 TopdeckTask 就是召唤冲锋海盗。
    /// 近似：卡表里没有「1/1 并具有冲锋的海盗」这张代币，用卡表现有的 CAP_105t
    /// （携刃凶手，1/1 突袭海盗）顶替：身材、种族、张数都一致，冲锋退化为突袭
    /// （突袭当回合只能打随从，不能打脸）。
    /// </summary>
    internal static class PatchesThePilot
    {
        internal const int DbfId = 106620;
        internal const string ParachuteId = "VAC_933t";
        // 近似：代币缺席，用 1/1 突袭海盗顶替 1/1 冲锋海盗。
        internal const string PirateId = "CAP_105t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cd737ed8db59）。
        [LeagueCard("VAC_933", 106620, Version = "cd737ed8db59")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                for (int i = 0; i < 6; i++)
                    Generic.ShuffleIntoDeck(c, (IPlayable)s, Entity.FromCard(c, Cards.FromId(ParachuteId)));
            }) };
        }

        // 衍生法术降落伞（VAC_933t）：抽到时施放，召唤近似的海盗代币。
        [LeagueCard("VAC_933t", 106621, Version = "56b3421c36c3")]
        internal static void ConfigureParachute(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { TopdeckTask = new SummonTask(PirateId) };
        }
    }
}
