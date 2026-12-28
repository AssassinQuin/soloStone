// 因扎（ETC_371）单卡行为文件：战吼挂玩家级持续附魔，本局剩余时间里你的过载牌费用减 1。
// 挂钩点：LeagueCardAttribute 自动登记；附魔的行为在它自己的单卡文件 ETC_371e1.cs（数字行在 facts）。
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 因扎（ETC_371，dbf 92338）：5 费 5/5 传说随从。
    /// 卡面文本「战吼：在本局对战的剩余时间内，你的过载牌法力值消耗减少（1）点。」。
    /// 规则出处（Hearthstone Wiki 的 Inzah 页）：页面没有备注一节，按卡面文本实现；卡面机制标签
    /// Playerbound（效果随玩家，不随本体）与零售卡表里的附魔行 ETC_371e1（dbf 102180，
    /// 「For the rest of the game, your Overload cards cost (1) less.」）一致。
    /// 读法：挂一张玩家级持续附魔（Generic.AddEnchantmentBlock 挂在控制者身上，写法同深岩矿工布莱恩），
    /// 手牌费用光环 Aura(HAND) 条件 SelfCondition.IsOverloadCard（卡表行带 OVERLOAD 即算过载牌），
    /// 没有失效条件——本局一直减，本体死了也在（Playerbound）。光环挂在手牌：上场的瞬间就在手的所有
    /// 过载牌一起降价，之后进手的也一样（引擎手牌光环的既有口径）。
    /// </summary>
    internal static class Inzah
    {
        private const string EnchantId = "ETC_371e1";

        [LeagueCard("ETC_371", 92338, Version = "49dfca5bcf52")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, OverloadEnchant, (IPlayable)s, c)) };
            // 持续附魔 ETC_371e1 的行为（手牌费用光环）在它自己的单卡文件 ETC_371e1.cs：按标准形态登记到
            // 卡表实例上——运行时 new Card 会造出第二个同 id 实例，快照序列化的 FromId 短路对不上它，
            // ContinuationRegistry 构造遍历（只走 Cards.All）也键不到它 Power 图里的委托。
        }

        // 持续附魔（ETC_371e1，dbf 102180）：你的过载牌费用减 1；行为读点在 ETC_371e1.cs。
        private static Card OverloadEnchant => Cards.FromId(EnchantId);
    }
}
