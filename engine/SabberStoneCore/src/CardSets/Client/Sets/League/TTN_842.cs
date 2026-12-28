// 永恒者尤顿（TTN_842）单卡行为文件：战吼挂持续附魔 TTN_842t1，对敌人施放每回合抽到的第一张法术的复制。
// 挂钩点：LeagueCardAttribute 自动登记；附魔的行为在它自己的单卡文件 TTN_842t1.cs（数字行在 facts）。
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>永恒者尤顿（TTN_842）：战吼挂玩家级持续附魔 TTN_842t1，对敌人施放你每回合抽到的第一张法术的复制。</summary>
    internal static class JotuntheEternal
    {
        private const string EnchantId = "TTN_842t1";

        [LeagueCard("TTN_842", 97478, Version = "fadcef24bffe")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, SwiftnessEnchant, (IPlayable)s, c)) };
            // 持续附魔 TTN_842t1 的行为（抽到法术施放复制）在它自己的单卡文件 TTN_842t1.cs：按标准形态
            // 登记到卡表实例上——运行时 new Card 会造出第二个同 id 实例，快照序列化的 FromId 短路对不上它，
            // ContinuationRegistry 构造遍历（只走 Cards.All）也键不到它 Power 图里的委托（五发 seed 927000 实爆）。
        }

        // 持续附魔（TTN_842t1，dbf 101096）：抽到法术时施放它的复制（对敌人）；行为读点在 TTN_842t1.cs。
        private static Card SwiftnessEnchant => Cards.FromId(EnchantId);
    }
}
