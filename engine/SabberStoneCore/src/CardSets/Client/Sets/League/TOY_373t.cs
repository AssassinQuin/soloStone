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
    internal static partial class PuzzlemasterKhadgar
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 99c936cb1496）。
        [LeagueCard("TOY_373t", 103271, Version = "99c936cb1496")]
        internal static void ConfigureWisdomball(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, k) =>
                {
                    // 已不在装备（被缴械、换了武器）就不再施放。
                    if (!(s is Weapon ball) || c.Hero.Weapon != ball) return;
                    string spellId = HelpfulSpells[g.Random.Next(HelpfulSpells.Length)];
                    LeagueMageCasts.Cast(g, c, s, Cards.FromId(spellId), LeagueMageCasts.EnemyCandidates(c));
                    ball.Damage += 1;
                })
            } };
        }
    }
}
