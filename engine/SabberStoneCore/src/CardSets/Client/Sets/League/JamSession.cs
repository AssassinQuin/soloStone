using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 即兴演奏（JAM_013，dbf 96628）：2 费法术。「使一个友方随从获得+3/+3。对所有其他随从造成$1点伤害。过载：（1）」
    /// 先给目标挂附魔 JAM_013e（+3/+3），再给场上其余所有随从（两边的都算，目标除外）造成 1 点
    /// 伤害，伤害吃法强（EffectContext.Damage 的 spellDamage），死亡的统一在出牌流程里结算；
    /// 过载（1）由出牌流程按卡表的 OVERLOAD 标签自动结算，卡里不用另写。
    /// </summary>
    internal static class JamSession
    {
        internal const int DbfId = 96628;
        internal const int EnchantDbfId = 102169;
        internal const string EnchantId = "JAM_013e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e9f6ce77de6c）。
        [LeagueCard("JAM_013", 96628, Version = "e9f6ce77de6c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (!(t is Minion chosen) || chosen.Zone != c.BoardZone) return;
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, chosen);
                var ctx = new EffectContext(g, c.Id, s.Id, chosen.Id, stack);
                foreach (var minion in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToArray())
                    if (minion != chosen)
                        ctx.Damage(minion.Id, 1, spellDamage: true);
            }) };
        }

        // 衍生附魔：+3/+3。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9dc95e6a5e0e）。
        [LeagueCard("JAM_013e", 102169, Version = "9dc95e6a5e0e")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
        }
    }
}
