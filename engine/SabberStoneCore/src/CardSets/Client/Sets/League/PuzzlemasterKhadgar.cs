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
    internal static partial class PuzzlemasterKhadgar
    {
        internal const int DbfId = 108515;
   // TOY_373t 0/6 魔法智慧之球

        /// <summary>智慧之球会施放的法师法术（近似清单）。</summary>
        internal static readonly string[] HelpfulSpells = { "CS2_023", "CS2_025", "CS2_029", "CS2_024" };
    }
}
