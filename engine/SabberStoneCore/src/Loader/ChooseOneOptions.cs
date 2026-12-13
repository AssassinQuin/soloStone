using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;

namespace SabberStoneCore.Loader
{
    internal static class ChooseOneOptions
    {
        internal static EntityData OptionData(Controller controller, int parentId, Card parent)
        {
            var data = new EntityData { [GameTag.CREATOR] = parentId, [GameTag.PARENT_CARD] = parentId };
            if (parent.Id == "JAIL_EVENT_100t" && parent[GameTag.MODULAR_ENTITY_PART_1] != 0)
                parent = Cards.FromAssetId(parent[GameTag.MODULAR_ENTITY_PART_1]);
            if (EitherSideRules.Supports(parent)) data[Generic.PrivateDecisionOfferTag] = controller.PlayerId;
            switch (parent.Id)
            {
                case "CORE_AT_037": case "CORE_EX1_154": case "CORE_EX1_160": case "CORE_OG_047":
                case "CORE_ONY_018": case "CORE_TSC_650": case "Core_LOE_115":
                    data[Generic.PrivateDecisionOfferTag] = controller.PlayerId;
                    break;
            }
            return data;
        }

        internal static IPlayable[] Create(Controller controller, IPlayable parent, bool linkParent, bool legacySharedTags = false)
        {
            var definitions = Resolve(parent.Card);
            var branches = new IPlayable[definitions.Length];
            var sharedTags = linkParent && legacySharedTags ? OptionData(controller, parent.Id, parent.Card) : null;
            for (int i = 0; i < definitions.Length; i++)
                branches[i] = Entity.FromCard(controller, definitions[i],
                    linkParent ? sharedTags ?? OptionData(controller, parent.Id, parent.Card) : null, controller.SetasideZone);
            return branches;
        }

        internal static Card[] Resolve(Card parent)
        {
            if (parent.Id == "JAIL_EVENT_100t" && parent[GameTag.MODULAR_ENTITY_PART_1] != 0)
                parent = Cards.FromAssetId(parent[GameTag.MODULAR_ENTITY_PART_1]);
            // A card declares its own option cards (Card.ChooseOneOptions, in its own file). The table below is left to
            // the cards that have not been moved onto the declaration yet.
            if (parent.ChooseOneOptions != null) return parent.ChooseOneOptions.Select(Cards.FromId).ToArray();
            switch (parent.Id)
            {
                case "TRL_343": return new[] { Cards.FromId("TRL_343at1"), Cards.FromId("TRL_343ct1"), Cards.FromId("TRL_343dt1"), Cards.FromId("TRL_343bt1") };
                case "CORE_AT_037": return new[] { Cards.FromId("AT_037a"), Cards.FromId("AT_037b") };
                case "CORE_EX1_154": return new[] { Cards.FromId("EX1_154a"), Cards.FromId("EX1_154b") };
                case "CORE_EX1_160": return new[] { Cards.FromId("EX1_160a"), Cards.FromId("EX1_160b") };
                case "CORE_OG_047": return new[] { Cards.FromId("OG_047a"), Cards.FromId("OG_047b") };
                case "CORE_ONY_018": return new[] { Cards.FromId("ONY_018t"), Cards.FromId("ONY_018t2") };
                case "CORE_TSC_650": return new[] { Cards.FromId("TSC_650a"), Cards.FromId("TSC_650d") };
                case "Core_LOE_115": return new[] { Cards.FromId("LOE_115a"), Cards.FromId("LOE_115b") };
                case "EDR_525": return new[] { Cards.FromId("EDR_525A"), Cards.FromId("EDR_525B") };
                case "EDR_570": return new[] { Cards.FromId("EDR_570A"), Cards.FromId("EDR_570B") };
                case "EDR_872": return new[] { Cards.FromId("EDR_872A"), Cards.FromId("EDR_872B") };
                // 联赛卡（batch-13-druid）：卡表里这两张抉择的选项牌不是 <ID>a、<ID>b 这两个编号，按卡表实际的编号取。
                case "WON_014": return new[] { Cards.FromId("WON_014s"), Cards.FromId("WON_014s2") };
                case "TTN_955": return new[] { Cards.FromId("TTN_955A"), Cards.FromId("TTN_955B") };
                default: return new[] { Cards.FromId(parent.Id + "a"), Cards.FromId(parent.Id + "b") };
            }
        }
    }
}
