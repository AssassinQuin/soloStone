// 法老祝福（ULD_143）只指定随从。圣盾可被单独消耗，增加攻血和嘲讽的附魔继续保留。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class PharaohsBlessing
    {
        [LeagueCard("ULD_143", 53827, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new AddEnchantmentTask("ULD_143e", EntityType.TARGET),
                new ApplyEffectTask(EntityType.TARGET, new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1))) };
        }

        [LeagueCard("ULD_143e", 53828, UsesLegacy = true)]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4), Effects.TauntEff) };
        }
    }
}
