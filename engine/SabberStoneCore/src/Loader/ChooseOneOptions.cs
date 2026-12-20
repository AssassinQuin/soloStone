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
            if (parent.ModularPartIsDefinition && parent[GameTag.MODULAR_ENTITY_PART_1] != 0)
                parent = Cards.FromAssetId(parent[GameTag.MODULAR_ENTITY_PART_1]);
            if (EitherSideRules.Supports(parent) || parent.PrivateChooseOneOffer)
                data[Generic.PrivateDecisionOfferTag] = controller.PlayerId;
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
            if (parent.ModularPartIsDefinition && parent[GameTag.MODULAR_ENTITY_PART_1] != 0)
                parent = Cards.FromAssetId(parent[GameTag.MODULAR_ENTITY_PART_1]);
            // 卡在自己的文件里声明选项牌（Card.ChooseOneOptions）；没有声明的照 <ID>a、<ID>b 的约定取。
            if (parent.ChooseOneOptions != null) return parent.ChooseOneOptions.Select(Cards.FromId).ToArray();
            return new[] { Cards.FromId(parent.Id + "a"), Cards.FromId(parent.Id + "b") };
        }
    }
}
