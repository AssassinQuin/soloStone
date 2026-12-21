using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class AlexandrosMograine
    {
        internal const int DbfId = 127536;
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 336597312d33）。
        [SabberStoneCore.CardSets.Client.Sets.League.LeagueCard("RLK_706", 80644, Version = "336597312d33")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除（wiki Generate 页）：全场改变的战吼特殊卡不生成。
            card.Power = new Power { PowerTask = new AddEnchantmentTask("RLK_706e3", EntityType.CONTROLLER) };
        }

        internal static void ConfigureEffect(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new DamageTask(3, EntityType.OP_HERO)
            } };
        }
    }
}
