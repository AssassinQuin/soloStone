using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 亚基巨怪（BE_721，dbf 130115）：8 费 4/5 的野兽，8 费稀有随从，卡表文本「在本回合中每使用过一张
    /// 连击牌，本牌的法力值消耗便减少（2）点。战吼：抽两张牌。」
    /// 规则出处（Hearthstone Wiki 的 Aqir Goliath 页，诊断代理 2026-12-18 下载原页读过）：补丁 37.0.2 把
    /// 战吼从「抽一张牌」改成「抽两张牌」——实战重演也抓到了这个差（2026-12-18 库 game-2026_12_12_10_50_39-08
    /// 第 25 步：引擎抽 1、记录抽 2）。原来的登记在 BE/AqirGoliath.cs（旧抽 1），按标准形式转到本文件；
    /// 卡表带了校正行（wild-patch，fp 1ea4c8005581），挂 Corrected。连击计数读 PlayCard 记的当回合用牌清单，
    /// Game 在回合结束清掉（原文件同一写法）。
    /// </summary>
    internal static class AqirGoliath
    {
        internal const int DbfId = 130115;

        [LeagueCard("BE_721", DbfId, Version = "1ea4c8005581", Corrected = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { // PlayCard records printed cards; Game clears the list at turn end.
                Aura = new AdaptiveCostEffect(p => 2 * p.Controller.CardsPlayedThisTurn.Count(c => c.Combo)),
                PowerTask = new DrawTask(2) };
        }
    }
}
