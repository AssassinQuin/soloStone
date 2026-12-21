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
    /// 第 25 步：引擎抽 1、记录抽 2）。行为代码住在本文件；登记留在 BE/BECards.cs 的 register 行（标准模块
    /// 登记，StandardSets.Record 在那一侧做），按反射登记表的一卡一份口径这里不再挂 [LeagueCard]。
    /// 卡表改版时基文件刷新跟着改行（fp 记在行上），league-versions 不钉这个文件。
    /// 连击计数读 PlayCard 记的当回合用牌清单，Game 在回合结束清掉。
    /// </summary>
    internal static class AqirGoliath
    {
        internal const int DbfId = 130115;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { // PlayCard records printed cards; Game clears the list at turn end.
                Aura = new AdaptiveCostEffect(p => 2 * p.Controller.CardsPlayedThisTurn.Count(c => c.Combo)),
                PowerTask = new DrawTask(2) };
        }
    }
}
