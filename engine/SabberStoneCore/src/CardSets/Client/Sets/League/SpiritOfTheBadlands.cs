using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 荒芜之地的精魂（WW_337）：「战吼：如果你的套牌里没有相同的牌，则获取一张永久的幻象牌。」
    /// 「套牌里没有相同的牌」看开局的那副牌表（Controller.DeckCards），不是此刻的牌库：同一张卡的两个版本算同一张
    /// （Card.Identity，引擎判「同一张卡」的办法）。符合条件的往手里加一张幻象（衍生 WW_337t）。
    /// 幻象（WW_337t）：「在你的回合开始时，变形成为你牌库中一个随从的复制。（本牌会保留在你手中。）」
    /// 在手里时挂 TURN_START 触发：自己回合开始，从牌库的随从里随机挑一张，走引擎的手牌变形（ChangeEntityBlock）
    /// 把这个实体换成那张随从牌；牌库里没有随从就这次不变。
    /// 「永久的」：它变成的那张随从被打出后，一张新的幻象回到手里。做法是变形之后给这个实体挂一个附属触发器
    /// （AFTER_PLAY_CARD，来源是自己）：不占实体的 ActivatedTrigger，所以离手时引擎不会把它移掉，打出后触发一次就移除。
    /// 已知局限：附属触发器只在它的实体上，实体的快照和克隆不带它（模拟器现在不用快照和克隆）；
    /// 变形后的随从不是被打出而是用别的方式离开手牌（弃掉、被烧），幻象不回来，那个触发器留到对局结束也不会再触发。
    /// 幻象本身不能当法术打出去（「本牌会保留在你手中」）。
    /// </summary>
    internal static class SpiritOfTheBadlands
    {
        internal const int DbfId = 100124;
        internal const string MirageId = "WW_337t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ea0bfd8bc0fc）。
        [LeagueCard("WW_337", 100124, Version = "ea0bfd8bc0fc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new ConditionTask(EntityType.SOURCE, new SelfCondition(StartedWithNoDuplicates)),
                new FlagTask(true, new AddCardTo(MirageId, EntityType.HAND))) };
        }

        [LeagueCard("WW_337t", 101422, Version = "e4dce1c442cf")]
        internal static void ConfigureMirage(Card card)
        {
            card.Implemented = true;
            card.PlayAvailabilityPredicate = (c, _) => false;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask(TransformIntoDeckMinion)
                }
            };
        }

        private static bool StartedWithNoDuplicates(IPlayable source) => DeckbuildingRules.StartedWithNoDuplicates(source.Controller);

        // 变形后的随从被打出后：一张新的幻象回到手里。
        private static readonly Trigger MirageReturnsAfterPlay = new Trigger(TriggerType.AFTER_PLAY_CARD) {
            TriggerSource = TriggerSource.SELF,
            SingleTask = new AddCardTo(MirageId, EntityType.HAND),
            RemoveAfterTriggered = true,
            IsAncillaryTrigger = true
        };

        private static void TransformIntoDeckMinion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var mirage = (IPlayable)source;
            var minions = controller.DeckZone.OfType<Minion>().ToArray();
            if (minions.Length == 0) return;
            var pick = minions[game.Random.Next(minions.Length)];
            if (minions.Length > 1) game.OnRandomHappened(true);
            var transformed = Generic.ChangeEntityBlock.Invoke(controller, mirage, pick.Card, true);
            MirageReturnsAfterPlay.Activate(transformed);
        }
    }
}
