using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class GoWithTheFlow
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1815933399b3）。
        [LeagueCard("VAC_428", 107776, Version = "34a7e49d0800")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                if (!(t is Minion target) || target.Zone != target.Controller.BoardZone) return;
                if (target.Controller == c.Opponent) target[GameTag.FROZEN] = 1;
                else Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_428e"), (IPlayable)s, target);
            }) };
        }
    }
}
