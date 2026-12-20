using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 虚灵改装师（BT_724，dbf 57184）：1 费 1/4。
    /// 「战吼：对一个随从造成 1 点伤害，并使其获得法术伤害 +1。」
    /// 先打 1 点再上卡表里的 BT_724e 附魔（法术伤害 +1，沉默可去）。
    /// </summary>
    internal static class EtherealAugmerchant
    {
        internal const int DbfId = 57184;
        internal const int BuffDbfId = 59718;   // BT_724e：法术伤害 +1

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c1af59b8928f）。
        [LeagueCard("BT_724", 57184, Version = "c1af59b8928f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(1, EntityType.TARGET),
                    new AddEnchantmentTask("BT_724e", EntityType.TARGET))
            };
        }

        // BT_724e：法术伤害 +1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a8ebceadb182）。
        [LeagueCard("BT_724e", 59718, Version = "a8ebceadb182")]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1))
            };
        }
    }
}
