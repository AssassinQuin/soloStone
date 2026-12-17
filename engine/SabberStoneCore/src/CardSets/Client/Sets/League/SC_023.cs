using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 脊针爬虫（SC_023，dbf 113673）：2 费 1/6 的术士普通随从，异虫，嘲讽，无法攻击。卡表文本「嘲讽。无法攻击。
    /// 如果你控制着地标，则拥有+3攻击力。」
    /// 规则出处（Hearthstone Wiki 的 Spine Crawler 页，2026-12-15 下载原页读过）：卡面「Taunt. Can't attack. Has +3
    /// Attack if you control a location.」；补丁记录只有一行「Patch 31.4.0.214839 (2025-01-21): Added.」，此后没有
    /// 改动；页面没有备注一节。页外的一条规则（页面 Ban lists 一节）：星际阵营牌不得进入构筑的随机生成池，除非
    /// 牌组原来就带该阵营的牌——引擎的离线池和随机池的口径由池清单管，这里只按异虫申报（FamilyRules.Declare，
    /// 卡表没有阵营标签，同坑道虫 SC_015）。
    /// 嘲讽和无法攻击都是定义行带来的标签（mechanics 里的 TAUNT、CANT_ATTACK 进生成行），卡自己不用写；无法攻击
    /// 就是 CANT_ATTACK 标签，引擎在列攻击动作时认它。「如果你控制着地标」是挂在它自己身上的自身光环
    /// （AuraType.SELF，+3 攻击用类型化效果 Effects.Attack_N），条件读 BoardZone.GetLocations()（控制的地标都在
    /// 槽位里，Medivh, the Hallowed 的读法同款）；Restless = true 让光环在每次光环更新时重判条件——地标进场、退场
    /// 都会当场涨落攻击力（潜影行者 TLC_101 的 Restless 写法）。
    /// </summary>
    internal static class SpineCrawler
    {
        internal const int DbfId = 113673;

        [LeagueCard("SC_023", DbfId, Version = "84c528b641f6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { Aura = new Aura(AuraType.SELF, Effects.Attack_N(3)) {
                Condition = new SelfCondition(p => p.Controller.BoardZone.GetLocations().Length > 0),
                Restless = true } };
        }
    }
}
