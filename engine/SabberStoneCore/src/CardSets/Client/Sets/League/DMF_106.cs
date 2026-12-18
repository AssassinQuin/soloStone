using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 隐秘咒术师（DMF_106，dbf 61584）：4 费 4/4 的法师史诗随从，卡表文本「战吼：如果你控制一个奥秘，便召唤一个本随从的复制。」
    /// 规则出处（Hearthstone Wiki 的 Occult Conjurer 页，2026-12-18 下载原页读过）：卡面「Battlecry: If you control a Secret,
    /// summon a copy of this.」；补丁记录读到最后一条是 Patch 19.0.0.65614（2020-11-12）Added，之后没有改动；页面没有备注一节。
    /// 「控制一个奥秘」= 自己的奥秘区有奥秘（引擎现成的 SelfCondition.IsControllingSecret）。复制走 SummonCopyTask
    /// （带着复制当时的攻血，落在战场默认位置）；复制是召唤进场，不带战吼（再叠一只要再打出一只本体，页面的成就
    /// 「Hall of Mirrors」以四个在场收尾，就是本体一只一只打的叠法）。满场时 SummonCopyTask 返回 STOP，不召唤。
    /// </summary>
    internal static class OccultConjurer
    {
        internal const int DbfId = 61584;

        [LeagueCard("DMF_106", DbfId, Version = "5ea8f8f817f9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Conditional(SelfCondition.IsControllingSecret,
                    new SummonCopyTask(EntityType.SOURCE))
            };
        }
    }
}
