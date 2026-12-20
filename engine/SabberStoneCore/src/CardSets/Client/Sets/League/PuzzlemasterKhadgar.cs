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
    /// <summary>
    /// 益智大师卡德加（TOY_373，dbf 108515）：6 费随从。「战吼：装备一个会施放有用的法师法术的
    /// 0/6的魔法智慧之球！」装备武器 TOY_373t（WeaponTask）。球的行为是近似：每回合结束时从
    /// 一份「有用法师法术」的固定清单（奥术智慧、奥术爆炸、火球、寒冰箭）随机施放一个，
    /// 目标尽量给敌方角色，然后磨 1 点耐久（Weapon.Damage，磨完按武器的路子销毁）。
    /// </summary>
    internal static class PuzzlemasterKhadgar
    {
        internal const int DbfId = 108515;
        internal const int WisdomballDbfId = 103271;   // TOY_373t 0/6 魔法智慧之球

        /// <summary>智慧之球会施放的法师法术（近似清单）。</summary>
        internal static readonly string[] HelpfulSpells = { "CS2_023", "CS2_025", "CS2_029", "CS2_024" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1162b0a8e51e）。
        [LeagueCard("TOY_373", 108515, Version = "1162b0a8e51e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new WeaponTask("TOY_373t") };
        }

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
