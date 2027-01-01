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
    internal static partial class BobTheBartender
    {

        // 冻结商店（BG31_BOBt）：冻结所有敌方随从（SetGameTagTask 对 FROZEN 走冻结自己的事实和触发）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6cd240b6aaf7）。
        [LeagueCard("BG31_BOBt", 117724, Version = "7f2a2438d08d")]
        internal static void ConfigureFreeze(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new SetGameTagTask(GameTag.FROZEN, 1, EntityType.OP_MINIONS) };
        }
    }
}
