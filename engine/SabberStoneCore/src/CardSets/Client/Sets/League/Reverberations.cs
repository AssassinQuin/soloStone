using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 回荡混响（JAM_031，dbf 98417）：「召唤一个随从的复制。复制和本体都会在受到伤害后死亡。」
    /// 目标可以是任一方场上的随从；复制的召唤走引擎现成的 SummonCopyTask（召到施法者这一边），
    /// 回声附魔（JAM_031e「受到伤害后死亡」）挂到复制和本体两张身上：附魔上的触发收全场伤害事件，
    /// 由触发源的 ENCHANTMENT_TARGET 过滤只认自己附着的随从，被打了（伤害结算完）就销毁。
    /// </summary>
    internal static class Reverberations
    {
        internal const int DbfId = 98417;
        internal const int EchoEnchantDbfId = 98418;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 efc15f119b06）。
        [LeagueCard("JAM_031", 98417, Version = "efc15f119b06")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new SummonCopyTask(EntityType.TARGET, addToStack: true),
                new AddEnchantmentTask("JAM_031e", EntityType.TARGET),
                new AddEnchantmentTask("JAM_031e", EntityType.STACK)) };
        }
    }

    /// <summary> 回荡混响的附魔（JAM_031e）：「受到伤害后死亡。」附着随从每次伤害结算后立刻销毁。</summary>
    internal static class ReverbEcho
    {
        internal const int DbfId = 98418;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9c79e3924156）。
        [LeagueCard("JAM_031e", 98418, Version = "9c79e3924156")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE) {
                TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                SingleTask = new DestroyTask(EntityType.TARGET) } };
        }
    }
}
