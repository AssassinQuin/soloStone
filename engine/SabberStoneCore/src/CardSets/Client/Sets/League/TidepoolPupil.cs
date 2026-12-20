using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 潮池学徒（VAC_304，dbf 106306）：2 费 2/3 那伽。
    /// 「战吼：如果你在本牌在你手中时施放过 3 个法术，从中发现一张。」
    /// 手牌区激活的施法触发把施放过的法术记到自己身上：三个槽（两个显示标签加一张卡牌私有的标签）存卡牌编号，
    /// 记满为止；战吼时三个槽都占上了，就开出「在这三张里发现一张」的选择（ctx.Discover，
    /// 发现的复制进手牌）。记满之后就一直就绪（不重置）。
    /// </summary>
    internal static class TidepoolPupil
    {
        internal const int DbfId = 106306;

        // 第三个槽没有现成的显示标签，用一张卡牌私有的标签。
        private const GameTag SlotThree = (GameTag)32612;

        private static readonly GameTag[] Slots = {
            GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2, SlotThree
        };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5786ca24025a）。
        [LeagueCard("VAC_304", 106306, Version = "5786ca24025a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(Record)
                },
                PowerTask = new CustomTask(DiscoverOne)
            };
        }

        private static void Record(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (!(target is Spell spell) || source[Slots[0]] != 0 && source[Slots[1]] != 0 && source[Slots[2]] != 0)
                return;
            for (int i = 0; i < Slots.Length; i++)
                if (source[Slots[i]] == 0) {
                    source[Slots[i]] = spell.Card.AssetId;
                    return;
                }
        }

        private static void DiscoverOne(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (source[Slots[2]] == 0) return;   // 还没集齐 3 个
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            ctx.Discover(new[] {
                Cards.FromAssetId(source[Slots[0]]),
                Cards.FromAssetId(source[Slots[1]]),
                Cards.FromAssetId(source[Slots[2]])
            });
        }
    }
}
